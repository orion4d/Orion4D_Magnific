using System;
using System.Linq;
using System.Threading;
using System.Diagnostics;
namespace Orion;
internal static class EdgeChecks {
    public static string Run(){
        var rng=new Random(14);
        foreach(int w in new[]{1,17,32,67,133}){
            int h=28;
            var a=new byte[w*h];rng.NextBytes(a);
            foreach(int offset in new[]{-12,-3,-1,0,1,6,16}){
                var actual=MaskEdges.Process(a,w,h,offset,0,CancellationToken.None);
                int r=Math.Abs(offset);
                for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                    byte best=a[y*w+x];
                    for(int i=Math.Max(0,y-r);i<=Math.Min(y+r,h-1);i++)
                    for(int j=Math.Max(0,x-r);j<=Math.Min(x+r,w-1);j++){
                        if((i-y)*(i-y)+(j-x)*(j-x)>r*r)continue;
                        best=offset>0?Math.Max(best,a[i*w+j]):Math.Min(best,a[i*w+j]);
                    }
                    if(actual[y*w+x]!=best)throw new Exception($"Disk {w} {offset} {x} {y}");
                }
            }
        }
        var src=new byte[2048*2048];
        Array.Fill(src,(byte)255,1024*2048,1024*2048);
        var t=Stopwatch.StartNew();
        var result=MaskEdges.Process(src,2048,2048,8,3,CancellationToken.None);
        long ms=t.ElapsedMilliseconds;
        if(result[1016*2048]==255||result[1016*2048]==0||result[0]!=0||result[^1]!=255||src[1016*2048]!=0)throw new Exception("blur");
        return $"Disk comparisons passed. 2048 px, +8 / 3 px in {ms} ms.";
    }
}
