using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;

namespace Orion;

// Grayscale disk morphology. Each source row supplies one span to each row
// touched by the disk. Widen that span incrementally as we approach its centre.
internal static class MaskEdges {
    static void Merge(ReadOnlySpan<byte> a,ReadOnlySpan<byte> b,Span<byte> result){
        int n=Vector<byte>.Count,i=0;
        for(;i<=result.Length-n;i+=n)
            Vector.Max(new Vector<byte>(a.Slice(i)),new Vector<byte>(b.Slice(i))).CopyTo(result.Slice(i));
        for(;i<result.Length;i++)result[i]=Math.Max(a[i],b[i]);
    }
    static byte[] Disk(byte[] src,int w,int h,int radius,CancellationToken token){
        int r=Math.Abs(radius);
        var dst=new byte[src.Length];
        var row=new byte[w+2];
        var next=new byte[w+2];
        var spans=new int[r+1];
        for(int dy=0;dy<=r;dy++)spans[dy]=(int)Math.Sqrt(r*r-dy*dy);
        for(int y=0;y<h;y++){
            token.ThrowIfCancellationRequested();
            var line=src.AsSpan(y*w,w);
            if(radius<0){
                for(int x=0;x<w;x++)row[x+1]=(byte)(255-line[x]);
            }else line.CopyTo(row.AsSpan(1));
            int width=0;
            for(int dy=r;dy>=0;dy--){
                while(width<spans[dy]){
                    // One-sided passes include the centre even at the image boundary.
                    Merge(row.AsSpan(0,w),row.AsSpan(1,w),next.AsSpan(1,w));
                    Merge(next.AsSpan(1,w),row.AsSpan(2,w),row.AsSpan(1,w));
                    width++;
                }
                if(y>=dy){
                    var top=dst.AsSpan((y-dy)*w,w);
                    Merge(top,row.AsSpan(1,w),top);
                }
                if(dy>0&&y+dy<h){
                    var bottom=dst.AsSpan((y+dy)*w,w);
                    Merge(bottom,row.AsSpan(1,w),bottom);
                }
            }
        }
        if(radius<0)for(int i=0;i<dst.Length;i++)dst[i]=(byte)(255-dst[i]);
        return dst;
    }
    // Sliding box filter with replicated borders. Three passes approximate a Gaussian.
    static void Blur(byte[] src,byte[] dst,int w,int h,int r,bool vertical,CancellationToken token){
        int length=vertical?h:w,step=vertical?w:1,n=2*r+1;
        Parallel.For(0,vertical?w:h,new ParallelOptions{CancellationToken=token,MaxDegreeOfParallelism=6},i=>{
            int start=vertical?i:i*w;
            int sum=0;
            for(int k=-r;k<=r;k++)sum+=src[start+Math.Clamp(k,0,length-1)*step];
            for(int j=0;j<length;j++){
                dst[start+j*step]=(byte)((sum+r)/n);
                sum+=src[start+Math.Min(length-1,j+r+1)*step]-src[start+Math.Max(0,j-r)*step];
            }
        });
    }
    public static byte[] Process(byte[] src,int w,int h,int offset,int softness,CancellationToken token){
        token.ThrowIfCancellationRequested();
        var result=offset==0?(byte[])src.Clone():Disk(src,w,h,offset,token);
        if(softness>0){
            var temp=new byte[src.Length];
            for(int i=0;i<3;i++){
                int r=Math.Max(1,softness-(i==0?1:0));
                Blur(result,temp,w,h,r,false,token);
                Blur(temp,result,w,h,r,true,token);
            }
        }
        return result;
    }
}
