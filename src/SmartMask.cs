using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text.Json;
using System.Threading.Tasks;
namespace Orion;
public partial class MainWindow {
    readonly List<double[]> samPoints=new();
    byte[] samBase;
    bool samPending;
    string samKey;
    void NewObject(object s,RoutedEventArgs e){
        if(busy)return;
        SetTool("sam");
        status.Text=L("SAM · Cliquez sur un objet");
    }
    void ResetSam(){
        samPoints.Clear();samBase=null;samPending=false;
        samMarks.Children.Clear();
    }
    void DrawPoints(){
        samMarks.Children.Clear();
        if(tool!="sam")return;
        foreach(var point in samPoints){
            var dot=new System.Windows.Shapes.Ellipse{Width=12,Height=12,Fill=point[2]>0?Mint:ColorOf("#FF866F"),Stroke=Brushes.Black,StrokeThickness=2};
            At(dot,ox+point[0]*W*zoom-6,oy+point[1]*H*zoom-6);
            samMarks.Children.Add(dot);
        }
    }
    async void SelectSam(Point p,bool negative){
        double x=(p.X-ox)/(W*zoom),y=(p.Y-oy)/(H*zoom);
        if(busy||x<0||x>=1||y<0||y>=1)return;
        if(negative&&samPoints.Count==0){status.Text=L("SAM · Cliquez d’abord sur l’objet à garder");return;}
        if(samPoints.Count>=128){status.Text=L("SAM · Limite de 128 points");return;}
        try{
            if(!RequireModels(12))return;
            StartEngine();var process=worker;if(process==null)return;
            samBase??=(byte[])mask.Clone();
            samPending=true;samPoints.Add(new[]{x,y,negative?0d:1d});DrawPoints();Busy(true);
            var source=Path.Combine(temp,"sam-source.png");
            var target=Path.Combine(temp,"sam-result.png");
            if(samKey==null){
                var rgb=new FormatConvertedBitmap((BitmapSource)original.Source,PixelFormats.Bgr24,null,0);rgb.Freeze();
                await Task.Run(()=>WriteBitmap(rgb,source));
                if(process!=worker)return;
                samKey=Guid.NewGuid().ToString();
            }
            var json=JsonSerializer.Serialize(new{action="sam",source,target,key=samKey,size=new[]{mw,mh},selection=new{points=samPoints,boxes=Array.Empty<int[]>()}});
            await process.StandardInput.WriteLineAsync(json);await process.StandardInput.FlushAsync();
        }catch(Exception ex){Busy(false);Alert(ex.Message);}
    }
    void ReceiveSam(JsonElement msg){
        if(!samPending)return;
        using var stream=File.OpenRead(msg.GetProperty("path").GetString());
        var bmp=new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
        if(bmp.PixelWidth!=mw||bmp.PixelHeight!=mh)throw new IOException("SAM mask size mismatch");
        var data=new byte[mw*mh];
        new FormatConvertedBitmap(bmp,PixelFormats.Gray8,null,0).CopyPixels(data,mw,0);
        Remember();
        for(int i=0;i<mask.Length;i++)mask[i]=Math.Max(samBase[i],data[i]);
        RefreshMask();samPending=false;Busy(false);
        status.Text=L("Sélection SAM prête")+" · "+msg.GetProperty("device").GetString().ToUpperInvariant()+" · "+samPoints.Count+" pt";
    }
    void RollbackPoint(){
        if(!samPending)return;
        samPending=false;
        if(samPoints.Count>0)samPoints.RemoveAt(samPoints.Count-1);
        DrawPoints();
    }
    void LocalChanged(object sender,RoutedEventArgs e){
        if(editArea==null)return;
        bool on=localEdit.IsChecked==true;
        if(on){editArea.SelectedIndex=2;if(editSize.SelectedIndex==2)editSize.SelectedIndex=4;}
        editArea.IsEnabled=!on;
        contextRow.Visibility=VisibleIf(on);
    }
}
