using Microsoft.Win32;
using System;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
namespace Orion;
public partial class MainWindow:Window {
    readonly string home=AppContext.BaseDirectory;
    readonly string data=Path.Combine(AppContext.BaseDirectory,"Data");
    readonly string temp=Path.Combine(Path.GetTempPath(),"Orion4D_"+Guid.NewGuid().ToString("N"));
    string root=Path.Combine(AppContext.BaseDirectory,"models"),output=DefaultOutput;
    string phase="",latest;
    Process worker;
    bool busy,closing,ready;
    DateTime started;
    DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly string[] args=Environment.GetCommandLineArgs();
    public MainWindow(){
        InitializeComponent();
        Directory.CreateDirectory(data);Directory.CreateDirectory(temp);
        LoadPreferences();
        Controls();EditControls();SetTool("move");InitLanguage();ShowOutput();
        if(args.Length==2&&args[1]=="--diagnostic"){
            ShowInTaskbar=false;Opacity=0;ShowActivated=false;
            Loaded+=(_,_)=>{
                var runtime=typeof(object).Assembly.Location;
                var desktop=typeof(Window).Assembly.Location;
                var local=new[]{runtime,desktop}.All(path=>path.StartsWith(Path.Combine(home,"dotnet")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase));
                File.WriteAllLines(Path.Combine(data,"interface.log"),new[]{runtime,desktop,Python,root,modelButton.Content.ToString(),local?"OK":"External runtime"});
                Application.Current.Shutdown(local&&File.Exists(Python)?0:1);
            };
            return;
        }
        timer.Tick+=(_,_)=>{if(busy)status.Text=phase+"    ·    "+(DateTime.Now-started).ToString(@"mm\:ss");};
        viewport.MouseLeave+=(_,_)=>cursor.Visibility=Visibility.Collapsed;
        Loaded+= (_,_)=>{
            if(args.Length>1&&File.Exists(args[1]))LoadFile(args[1]);
            if(ModelFile.All.Any(m=>m.Present(root)))StartEngine();
            else EngineSettings(this,null);
        };
    }
    string Python=>Path.Combine(home,"python","python.exe");

    void Alert(string msg){
        if(closing)return;
        msg=TranslateMetrics(L(msg));status.Text=msg;
        MessageBox.Show(this,msg,"Orion4D Upscaler Pro",MessageBoxButton.OK,MessageBoxImage.Information);
    }
    void Folder(object s,RoutedEventArgs e){
        if(busy)return;
        var d=new OpenFolderDialog{Title=L("Destination des images"),InitialDirectory=Directory.Exists(output)?output:""};
        if(d.ShowDialog()==true)ChooseFolder(d.FolderName);
    }
    void Explore(object s,RoutedEventArgs e){
        try{
            Directory.CreateDirectory(output);
            var psi=new ProcessStartInfo("explorer.exe"){UseShellExecute=true};
            psi.Arguments=File.Exists(latest)?"/select,\""+latest+"\"":"\""+output+"\"";Process.Start(psi);
        }catch(Exception ex){Alert(ex.Message);}
    }
    void StartEngine(){
        if(worker!=null&&!worker.HasExited)return;
        if(!IsLibrary(root)){Alert(L("Cliquez sur Modèles pour choisir votre bibliothèque."));return;}
        string core=Path.Combine(home,"Core");
        if(!File.Exists(Python)||!File.Exists(Path.Combine(core,"nodes.py"))||!File.Exists(Path.Combine(home,"Engine","worker.py"))){
            Alert(L("Moteur portable incomplet. Extrayez toute l’archive."));return;
        }
        var p=new Process();
        var info=new ProcessStartInfo(Python){WorkingDirectory=core,CreateNoWindow=true,UseShellExecute=false,
            RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardInputEncoding=new UTF8Encoding(false),StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
        info.Environment.Remove("PYTHONHOME");info.Environment.Remove("PYTHONPATH");
        info.Environment["PATH"]=Path.GetDirectoryName(Python)+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        info.Environment["PYTHONNOUSERSITE"]="1";
        foreach(var v in new[]{"-s","-X","utf8","-B","-u",Path.Combine(home,"Engine","worker.py"),core,root})info.ArgumentList.Add(v);
        worker=p;p.StartInfo=info;ready=false;
        gpu.Text=L("ComfyUI   ·   Initialisation");
        var log=Path.Combine(data,"moteur.log");
        try{File.WriteAllText(log,"");}catch{}
        p.ErrorDataReceived+=(_,e)=>{if(e.Data!=null)try{File.AppendAllText(log,e.Data+"\n");}catch{}};
        p.OutputDataReceived+=(_,e)=>{if(e.Data!=null&&!closing)Dispatcher.InvokeAsync(()=>{if(p==worker)Message(e.Data);});};
        p.EnableRaisingEvents=true;
        p.Exited+=(_,_)=>{if(!closing)Dispatcher.InvokeAsync(()=>{
            if(worker!=p)return;
            worker=null;ready=false;Busy(false);gpu.Text=L("ComfyUI arrêté");
            Alert(L("Le moteur s’est arrêté. Journal disponible dans")+" "+log);
        });};
        try{p.Start();p.BeginOutputReadLine();p.BeginErrorReadLine();}
        catch(Exception ex){worker=null;Alert(ex.Message);}
    }
    void Stop(){
        var p=worker;worker=null;ready=false;
        if(p!=null){
            try{if(!p.HasExited)p.Kill(true);}catch{}
            p.Dispose();
        }
        gpu.Text=L("Moteur en pause");
    }
    void ShowMemory(string summary){
        vramInfo.Tag=summary;vramInfo.Text=TranslateMetrics(L(summary));
    }
    void ReleaseGPU(object s,RoutedEventArgs e){
        if(busy)return;
        Stop();
        ShowMemory("Moteur en pause · Redémarrage au prochain rendu");
        status.Text=L("Arrêt du moteur privé demandé");
    }
    void Message(string line){
        try{
            using var doc=JsonDocument.Parse(line);var msg=doc.RootElement;
            string text=msg.TryGetProperty("text",out var field)?field.GetString():"";
            switch(msg.GetProperty("event").GetString()){
                case "sam":ReceiveSam(msg);break;
                case "ready":ready=true;gpu.Text="●   "+text;if(!busy)status.Text=L("ComfyUI prêt   ·   Calcul local");break;
                case "status":text=TranslateMetrics(L(text));phase=text;status.Text=text;progress.IsIndeterminate=true;break;
                case "step":progress.IsIndeterminate=false;progress.Maximum=Math.Max(1,msg.GetProperty("total").GetInt32());progress.Value=msg.GetProperty("value").GetInt32();break;
                case "vram":
                    int tile=msg.GetProperty("tile").GetInt32();
                    var cache=msg.GetProperty("cache").GetString();
                    ShowMemory($"Essai {msg.GetProperty("attempt")} · IA {msg.GetProperty("resolution")} px · {msg.GetProperty("free").GetInt32()/1024.0:F1} Gio libres\n"+
                        (cache=="default"?"Cache auto":cache.ToUpperInvariant())+
                        (tile>0?$" sur CPU · Tuiles VAE {tile} px":" · VAE direct"));
                    break;
                case "oom":
                    ShowMemory("Mémoire insuffisante à "+msg.GetProperty("resolution")+" px");
                    break;
                case "error":Busy(false);Alert(text);break;
                case "done":
                    var path=msg.GetProperty("path").GetString();bool small=msg.GetProperty("preview").GetBoolean();
                    Busy(false);Present(path,small,true);
                    status.Text=(small?L("Aperçu réduit"):L("Enregistré")+"   ·   "+Path.GetFileName(path)+(File.Exists(Path.ChangeExtension(path,"psd"))?" + PSD":""))+"    ·    "+msg.GetProperty("seconds")+" s";
                    if(msg.TryGetProperty("resolution",out var actual)){
                        int wanted=msg.GetProperty("requested").GetInt32(),board=msg.GetProperty("board").GetInt32();
                        var detail=actual.GetInt32()==wanted?$"IA {actual} px":$"IA réduite de {wanted} à {actual} px";
                        status.Text=TranslateMetrics(detail)+"   ·   "+msg.GetProperty("elapsed")+" s   ·   "+(small?L("Aperçu"):Path.GetFileName(path)+(File.Exists(Path.ChangeExtension(path,"psd"))?" + PSD":""));
                        ShowMemory(detail+" · "+msg.GetProperty("attempts")+" essai(s)\n"+
                            (board>0?$"Pic carte {board/1024.0:F1} Gio · ":"")+$"PyTorch {msg.GetProperty("allocated").GetInt32()/1024.0:F1} Gio");
                    }
                    break;
            }
        }catch(JsonException){}catch(Exception ex){Busy(false);Alert(ex.Message);}
    }
    void Present(string path,bool small,bool remember){
        var b=ReadBitmap(path);
        if(!small)latest=path;lastResult=small?null:path;ChainButtons();
        processed.Source=b;resultLabel.Text=small?L("APERÇU"):L("APRÈS");
        dimensions.Text=$"{W} × {H}   →   {b.PixelWidth} × {b.PixelHeight} px";
        view="both";split=.5;SetTool("move");
        if(!remember)return;
        var t=new Button{Content=new Image{Source=ReadBitmap(path,144),Width=89,Height=54,Stretch=Stretch.UniformToFill},Margin=new Thickness(3,0,3,10),Padding=new Thickness(3),ToolTip=(small?L("Aperçu"):L("Rendu"))+"  ·  "+Path.GetFileName(path)};
        t.Click+=(_,_)=>{if(!busy&&File.Exists(path))Present(path,small,false);};
        history.Children.Insert(0,t);
        if(history.Children.Count>18)history.Children.RemoveAt(18);
    }
    void Busy(bool on){
        if(!on)RollbackPoint();
        busy=on;preview.IsEnabled=!on&&W>0;run.IsEnabled=on||W>0;
        run.Content=on?L("Arrêter"):editing?L("Retoucher  →"):L("Générer  →");run.Background=ColorOf(on?"#FFB6A2":"#99EAD5");
        progress.IsIndeterminate=on;progress.Value=0;
        foreach(var item in new UIElement[]{language,modelButton,chooseOutput,preset,scroller,psd,samButton,moveButton,frameButton,brushButton,eraseButton,brushBar,modes,resetAll,chain})item.IsEnabled=!on;
        if(on){started=DateTime.Now;phase=ready?L("Préparation…"):L("Démarrage du moteur…");status.Text=phase;timer.Start();}
        else timer.Stop();
    }
    void Preview(object s,RoutedEventArgs e)=>Submit(true);
    void Run(object s,RoutedEventArgs e){
        if(busy){Stop();Busy(false);status.Text=L("Calcul arrêté. Le moteur redémarrera au prochain rendu.");return;}
        Submit(false);
    }
    async void Submit(bool small){
        if(W==0||busy||refining)return;
        try{
            var edit=editing?EditRequest():null;
            var settings=editing?new Dictionary<string,object>{{"9.seed_base",long.Parse(editSeed.Text)},{"48.export_psd",psd.IsChecked==true},{"overlap",20}}:Settings();
            int n=editing?1:(string)settings["9.scale"]=="x2"?2:4;
            if(!small&&editing&&(long)W*H>17000000)throw new Exception(L("Retouche limitée à 17 Mpx. Essayez l’aperçu ou une photo plus petite."));
            if(!small&&!editing&&(long)Target(W,n)*Target(H,n)>17000000)throw new Exception(L("Le rendu dépasse 17 Mpx. Choisissez ×2 ou une source plus petite. L’aperçu reste disponible."));
            if(editing){
                if(!RequireModels(0,1,2))return;
            }else{
                string restorer=(string)settings["9.restorer"];
                bool has(int i)=>ModelFile.All[i].Present(root);
                if(restorer=="Auto"&&(!has(5)||!has(6))&&has(3)&&has(4))
                    settings["9.restorer"]=restorer="Kandinsky";
                var ids=new List<int>{7,8,9};
                ids.AddRange(restorer=="Kandinsky"?new[]{3,4}:new[]{5,6});
                if((bool)settings["46.protect"])ids.AddRange(new[]{10,11});
                if(!RequireModels(ids.ToArray()))return;
            }
            if(!small)Directory.CreateDirectory(output);
            StartEngine();var p=worker;if(p==null)return;
            Busy(true);SetTool("move");
            var source=Path.Combine(temp,"photo.png");var matte=Path.Combine(temp,"mask.png");
            var rgb=new FormatConvertedBitmap((BitmapSource)original.Source,PixelFormats.Bgr24,null,0);rgb.Freeze();
            var gray=BitmapSource.Create(mw,mh,96,96,PixelFormats.Gray8,null,mask,mw);gray.Freeze();
            var overlap=settings["overlap"];settings.Remove("overlap");
            var line=JsonSerializer.Serialize(new{source,mask=matte,output=small?temp:output,preview=small,settings,overlap,edit});
            await Task.Run(()=>{WriteBitmap(rgb,source);WriteBitmap(gray,matte);});
            if(p!=worker)return;
            await p.StandardInput.WriteLineAsync(line);await p.StandardInput.FlushAsync();
        }catch(Exception ex){Busy(false);Alert(ex.Message);}
    }
    void ClosingApp(object sender,CancelEventArgs e){
        if(busy&&MessageBox.Show(this,L("Arrêter ce rendu et fermer Orion ?"),"Orion4D",MessageBoxButton.YesNo)!=MessageBoxResult.Yes){e.Cancel=true;return;}
        closing=true;Stop();
        try{
            foreach(var path in Directory.EnumerateFiles(temp,"*.png"))File.Delete(path);
            Directory.Delete(temp,false);
        }catch{}
    }
}
