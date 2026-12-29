using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Orion;
internal sealed record ModelFile(string File,long Size,string Url,string Page,string Hash){
    internal static readonly ModelFile[] All=Read();
    static ModelFile[] Read(){
        using var stream=typeof(ModelFile).Assembly.GetManifestResourceStream("Orion.Models");
        return JsonSerializer.Deserialize<ModelFile[]>(stream);
    }
    public string Target(string folder)=>Path.Combine(folder,File.Replace('/','\\'));
    public string Existing(string folder){
        string standard=Target(folder);
        string alt=standard;
        if(File.StartsWith("diffusion_models/"))alt=Path.Combine(folder,"unet",Path.GetFileName(File));
        if(File.StartsWith("text_encoders/"))alt=Path.Combine(folder,"clip",Path.GetFileName(File));
        return System.IO.File.Exists(standard)?standard:alt;
    }
    public bool Present(string folder)=>new FileInfo(Existing(folder)) is { Exists:true } f&&f.Length==Size;
    public long Part(string folder){
        var f=new FileInfo(Target(folder)+".orion-part");
        return f.Exists&&f.Length<=Size?f.Length:0;
    }
    internal static readonly HttpClient Client=new(){Timeout=TimeSpan.FromMinutes(3)};
    public async Task Install(string folder,Action<long,bool> progress,CancellationToken cancel,HttpClient client=null){
        if(Present(folder))return;
        if(System.IO.File.Exists(Existing(folder)))throw new IOException(Path.GetFileName(File));
        string path=Target(folder),part=path+".orion-part";
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        bool valid;
        await using(var dst=new FileStream(part,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,131072,true)){
            if(dst.Length>Size)dst.SetLength(0);
            long start=dst.Length;
            if(start<Size){
                using var req=new HttpRequestMessage(HttpMethod.Get,Url);
                req.Headers.UserAgent.ParseAdd("Orion4D-Upscaler-Pro/1.0");
                if(start>0)req.Headers.Range=new RangeHeaderValue(start,null);
                using var reply=await (client??Client).SendAsync(req,HttpCompletionOption.ResponseHeadersRead,cancel);
                reply.EnsureSuccessStatusCode();
                if(reply.StatusCode==HttpStatusCode.OK){start=0;dst.SetLength(0);}
                else if(reply.StatusCode!=HttpStatusCode.PartialContent||reply.Content.Headers.ContentRange?.From!=start||
                        reply.Content.Headers.ContentRange?.Length!=Size)throw new InvalidDataException("HTTP Range");
                if(reply.Content.Headers.ContentLength is long length&&length!=Size-start)throw new InvalidDataException("Content-Length");
                dst.Position=start;
                await using var input=await reply.Content.ReadAsStreamAsync(cancel);
                byte[] buffer=new byte[262144];
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel);
                long last=0;
                while(dst.Position<Size){
                    timeout.CancelAfter(TimeSpan.FromMinutes(2));
                    int n=await input.ReadAsync(buffer.AsMemory(0,(int)Math.Min(buffer.Length,Size-dst.Position)),timeout.Token);
                    if(n==0)throw new EndOfStreamException();
                    await dst.WriteAsync(buffer.AsMemory(0,n),cancel);
                    if(Environment.TickCount64-last>=150){progress(dst.Position,false);last=Environment.TickCount64;}
                }
            }
            await dst.FlushAsync(cancel);
            dst.Position=0;progress(Size,true);
            var digest=await SHA256.HashDataAsync(dst,cancel);
            valid=Convert.ToHexString(digest).Equals(Hash,StringComparison.OrdinalIgnoreCase);
            if(!valid)dst.SetLength(0);
        }
        if(!valid)throw new InvalidDataException("SHA-256");
        cancel.ThrowIfCancellationRequested();
        System.IO.File.Move(part,path,false);
    }
}
