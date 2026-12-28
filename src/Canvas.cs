using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Collections.Generic;
using Microsoft.Win32;
namespace Orion;
public partial class MainWindow {
    int W,H,mw,mh;
    double zoom=1,ox,oy,split=.5;
    bool fitted=true;
    string tool="move",view="both",drag="";
    Point last,anchor;
    bool framing=>drag is "box" or "unbox";
    void FrameTool(object s,RoutedEventArgs e)=>SetTool("box");
    void LostDrag(object s,MouseEventArgs e){
        drag="";frame.Visibility=Visibility.Collapsed;
    }
    void CancelDrag(){
        drag="";frame.Visibility=Visibility.Collapsed;
        if(viewport.IsMouseCaptured)viewport.ReleaseMouseCapture();
    }
    Rect Box(Point p){
        var r=new Rect(anchor,p);
        r.Intersect(new Rect(ox,oy,W*zoom,H*zoom));
        return r;
    }
    void ShowBox(Point p){
        var r=Box(p);
        frame.Visibility=VisibleIf(!r.IsEmpty);
        if(r.IsEmpty)return;
        frame.Stroke=drag=="box"?Mint:ColorOf("#FF967D");
        frame.Fill=ColorOf(drag=="box"?"#3399EAD5":"#33FF967D");
        At(frame,r.X,r.Y);frame.Width=r.Width;frame.Height=r.Height;
    }
    void ApplyBox(Point p){
        var r=Box(p);
        if(r.IsEmpty||r.Width<1||r.Height<1||busy)return;
        int Pixel(double v,int limit)=>Math.Clamp((int)Math.Round(v),0,limit);
        int x=Pixel((r.Left-ox)*mw/(W*zoom),mw),right=Pixel((r.Right-ox)*mw/(W*zoom),mw);
        int y=Pixel((r.Top-oy)*mh/(H*zoom),mh),bottom=Pixel((r.Bottom-oy)*mh/(H*zoom),mh);
        if(right<=x||bottom<=y)return;
        Remember();
        for(int j=y;j<bottom;j++)Array.Fill(mask,(byte)(drag=="box"?255:0),j*mw+x,right-x);
        RefreshMask(x,y,right-x,bottom-y);
    }
    byte[] mask;
    WriteableBitmap overlay;
    readonly List<byte[]> undo=new();
    static Visibility VisibleIf(bool yes)=>yes?Visibility.Visible:Visibility.Collapsed;
    void Mark(Button b,bool yes){
        b.Background=ColorOf(yes?"#263F3F":"#262A32");b.Foreground=yes?Mint:ColorOf("#E1E5ED");
        b.BorderBrush=ColorOf(yes?"#4E8479":"#363B44");
    }
    static BitmapSource ReadBitmap(string path,int thumb=0){
        using var s=File.OpenRead(path);
        var b=new BitmapImage();
        b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.StreamSource=s;
        if(thumb>0)b.DecodePixelWidth=thumb;
        b.EndInit();b.Freeze();
        int orientation=1;
        try{var meta=BitmapFrame.Create(new Uri(path),BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Metadata as BitmapMetadata;
        orientation=Convert.ToInt32(meta?.GetQuery("/app1/ifd/{ushort=274}")??meta?.GetQuery("/ifd/{ushort=274}")??1);}catch{}
        if(orientation>1){
            var tr=new TransformGroup();
            if(orientation is 2 or 4 or 5 or 7)tr.Children.Add(new ScaleTransform(-1,1));
            tr.Children.Add(new RotateTransform(orientation switch{3 or 4=>180,5 or 8=>270,6 or 7=>90,_=>0}));
            var t=new TransformedBitmap(b,tr);t.Freeze();return t;
        }
        return b;
    }
    static void WriteBitmap(BitmapSource src,string path){
        var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(src));
        using var f=File.Create(path);encoder.Save(f);
    }
    void Open(object sender,RoutedEventArgs e){
        if(busy)return;
        var d=new OpenFileDialog{Filter=L("Photographies")+"|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp"};
        if(d.ShowDialog()==true)LoadFile(d.FileName);
    }
    void DropFile(object sender,DragEventArgs e){
        if(!busy && e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length>0)LoadFile(files[0]);
    }
    void LoadFile(string file,bool reuse=false){
        try{
            var b=ReadBitmap(Path.GetFullPath(file));
            EndEdges(false);
            if(!reuse)initial=Path.GetFullPath(file);
            samKey=null;current=Path.GetFullPath(file);lastResult=null;ChainButtons();
            W=b.PixelWidth;H=b.PixelHeight;
            original.Source=b;processed.Source=null;history.Children.Clear();undo.Clear();
            fileLabel.Text=Path.GetFileName(file);dimensions.Text=$"{W} × {H} px";empty.Visibility=Visibility.Collapsed;
            double scale=Math.Min(1,4096.0/Math.Max(W,H));
            mw=Math.Max(1,(int)Math.Round(W*scale));mh=Math.Max(1,(int)Math.Round(H*scale));
            mask=new byte[mw*mh];overlay=new WriteableBitmap(mw,mh,96,96,PixelFormats.Bgra32,null);
            paint.Source=overlay;
            split=.5;view="both";fitted=true;SetTool("move");UpdateSize();Draw();
            status.Text=L("B · Pinceau     R · Cadre     E · Gomme     Molette · Zoom");
        }catch(Exception ex){Alert(ex.Message);}
    }
    void SetTool(string t){
        if(samPending)return;
        EndEdges(false);
        CancelDrag();
        ResetSam();
        Mark(samButton,t=="sam");
        samHelp.Visibility=nextObject.Visibility=VisibleIf(t=="sam");
        Mark(frameButton,t=="box");
        radius.Visibility=sizeLabel.Visibility=VisibleIf(t!="box"&&t!="sam");
        frameHelp.Visibility=VisibleIf(t=="box");
        tool=t;bool painting=t!="move";brushBar.Visibility=VisibleIf(painting);paint.Visibility=VisibleIf(painting);
        if(painting&&!editing)SelectTab(tabFix);
        Mark(brushButton,t=="paint");Mark(eraseButton,t=="erase");Mark(moveButton,!painting);
        viewport.Cursor=painting?Cursors.Cross:Cursors.Hand;cursor.Visibility=Visibility.Collapsed;Draw();
    }
    void BrushMode(object s,RoutedEventArgs e)=>SetTool("paint");
    void Eraser(object s,RoutedEventArgs e)=>SetTool("erase");
    void MoveMode(object s,RoutedEventArgs e)=>SetTool("move");
    void Before(object s,RoutedEventArgs e){view="before";SetTool("move");}
    void Compare(object s,RoutedEventArgs e){view="both";split=.5;SetTool("move");}
    void After(object s,RoutedEventArgs e){view="after";SetTool("move");}
    void ResizeView(object s,SizeChangedEventArgs e)=>Draw();
    void Fit(object s,RoutedEventArgs e){fitted=true;Draw();}
    Point Center=>new(viewport.ActualWidth/2,viewport.ActualHeight/2);
    void Actual(object s,RoutedEventArgs e)=>Scale(1,Center);
    void Plus(object s,RoutedEventArgs e)=>Scale(zoom*1.25,Center);
    void Minus(object s,RoutedEventArgs e)=>Scale(zoom/1.25,Center);
    void Wheel(object s,MouseWheelEventArgs e)=>Scale(zoom*Math.Pow(1.16,e.Delta/120.0),e.GetPosition(viewport));
    void Scale(double z,Point at){
        if(W==0)return;
        if(framing)return;
        fitted=false;z=Math.Clamp(z,.005,16);
        ox=at.X+(ox-at.X)*z/zoom;oy=at.Y+(oy-at.Y)*z/zoom;zoom=z;Draw();
    }
    static void At(UIElement el,double x,double y){Canvas.SetLeft(el,x);Canvas.SetTop(el,y);}
    void Draw(){
        if(viewport==null||before==null||zoomLabel==null)return;
        bool ready=W>0,result=processed.Source!=null;
        before.IsEnabled=ready;both.IsEnabled=after.IsEnabled=result;
        if(!busy){preview.IsEnabled=run.IsEnabled=ready&&!refining;}
        bool compare=result&&view=="both"&&tool=="move";
        Mark(before,view=="before"||!result);Mark(both,compare);Mark(after,result&&view=="after");
        divider.Visibility=grip.Visibility=VisibleIf(compare);
        badgeLeft.Visibility=VisibleIf(ready&&(!result||view!="after"||tool!="move"));
        badgeRight.Visibility=processed.Visibility=VisibleIf(result&&view!="before"&&tool=="move");
        if(!ready||Center.X<1||Center.Y<1)return;
        if(fitted){zoom=Math.Min(Center.X*2/W,Center.Y*2/H);ox=Center.X-W*zoom/2;oy=Center.Y-H*zoom/2;}
        double w=W*zoom,h=H*zoom;
        ox=Math.Clamp(ox,-w+Math.Min(w,48),Math.Max(0,Center.X*2-48));oy=Math.Clamp(oy,-h+Math.Min(h,48),Math.Max(0,Center.Y*2-48));
        foreach(var im in new[]{original,processed,paint}){At(im,ox,oy);im.Width=w;im.Height=h;}
        var x=Math.Clamp(Center.X*2*split,Math.Max(0,ox),Math.Min(Center.X*2,ox+w));
        double clip=Math.Clamp(x-ox,0,w);
        processed.Clip=compare?new RectangleGeometry(new Rect(clip,0,w-clip,h)):null;
        divider.Height=h;At(divider,x-1,oy);At(grip,x-17,(Math.Max(oy,0)+Math.Min(oy+h,2*Center.Y))/2-17);
        DrawPoints();
        zoomLabel.Content=$"{zoom*100:0.#} %";
    }
    void Down(object s,MouseButtonEventArgs e){
        if(W==0)return;
        if(drag!="")return;
        viewport.Focus();
        last=e.GetPosition(viewport);
        if(refining||e.ChangedButton==MouseButton.Middle||Keyboard.IsKeyDown(System.Windows.Input.Key.Space))drag="pan";
        else if(tool=="sam"&&!busy){SelectSam(last,e.ChangedButton==MouseButton.Right);return;}
        else if(tool=="box"&&!busy){anchor=last;drag=e.ChangedButton==MouseButton.Right?"unbox":"box";}
        else if(tool!="move"&&!busy){drag=e.ChangedButton==MouseButton.Right?"erase":tool;Remember();Stroke(last,last);}
        else if(view=="both"&&processed.Source!=null&&Math.Abs(last.X-Canvas.GetLeft(divider))<22)drag="split";
        else drag="pan";
        viewport.CaptureMouse();
    }
    void Motion(object s,MouseEventArgs e){
        if(W==0)return;
        var p=e.GetPosition(viewport);
        if(refining)viewport.Cursor=Cursors.Hand;
        else if(tool=="box"||tool=="sam")viewport.Cursor=Cursors.Cross;
        else if(tool!="move"){cursor.Visibility=Visibility.Visible;cursor.Width=cursor.Height=radius.Value;At(cursor,p.X-radius.Value/2,p.Y-radius.Value/2);}
        else viewport.Cursor=(grip.Visibility==Visibility.Visible&&Math.Abs(p.X-Canvas.GetLeft(divider))<22)?Cursors.SizeWE:Cursors.Hand;
        if(drag=="")return;
        if(drag=="pan"){fitted=false;ox+=p.X-last.X;oy+=p.Y-last.Y;Draw();}
        else if(drag=="split"){split=Math.Clamp(p.X/viewport.ActualWidth,0,1);Draw();}
        else if(framing)ShowBox(p);
        else Stroke(last,p);
        last=p;
    }
    void Up(object s,MouseButtonEventArgs e){
        if(framing)ApplyBox(e.GetPosition(viewport));
        CancelDrag();
    }
    void Remember(){
        if(mask==null)return;
        if(undo.Count>=Math.Min(16,Math.Max(2,64000000/mask.Length)))undo.RemoveAt(0);
        undo.Add((byte[])mask.Clone());
    }
    void Stroke(Point a,Point b){
        double sx=mw/(zoom*W),sy=mh/(zoom*H),r=radius.Value/2;
        int n=(int)Math.Ceiling((b-a).Length/Math.Max(1,r*.35))+1;
        int left=mw,top=mh,right=-1,bottom=-1;
        for(int i=1;i<=n;i++){
            var p=a+(b-a)*((double)i/n);double x=(p.X-ox)*sx,y=(p.Y-oy)*sy;
            int x0=Math.Max(0,(int)(x-r*sx)),x1=Math.Min(mw-1,(int)Math.Ceiling(x+r*sx));
            int y0=Math.Max(0,(int)(y-r*sy)),y1=Math.Min(mh-1,(int)Math.Ceiling(y+r*sy));
            if(x0>x1||y0>y1)continue;
            for(int j=y0;j<=y1;j++)for(int k=x0;k<=x1;k++){
                double dx=(k-x)/sx,dy=(j-y)/sy;
                if(dx*dx+dy*dy<=r*r)mask[j*mw+k]=(byte)(drag=="erase"?0:255);
            }
            left=Math.Min(left,x0);right=Math.Max(right,x1);top=Math.Min(top,y0);bottom=Math.Max(bottom,y1);
        }
        if(right>=left)RefreshMask(left,top,right-left+1,bottom-top+1);
    }
    void RefreshMask(int x=0,int y=0,int w=0,int h=0){
        if(mask==null)return;
        if(w==0){w=mw;h=mh;}
        var pixels=new byte[w*h*4];
        for(int j=0;j<h;j++)for(int k=0;k<w;k++){
            int i=(j*w+k)*4;
            pixels[i]=211;pixels[i+1]=240;pixels[i+2]=73;pixels[i+3]=mask[(j+y)*mw+k+x];
        }
        overlay.WritePixels(new Int32Rect(x,y,w,h),pixels,w*4,0);
    }
    void Undo(object s,RoutedEventArgs e){if(undo.Count>0&&!busy){ResetSam();mask=undo[^1];undo.RemoveAt(undo.Count-1);RefreshMask();}}
    void ClearMask(object s,RoutedEventArgs e){if(mask==null||busy)return;ResetSam();Remember();Array.Clear(mask);RefreshMask();}
    void Invert(object s,RoutedEventArgs e){if(mask==null||busy)return;ResetSam();Remember();for(int i=0;i<mask.Length;i++)mask[i]=(byte)(255-mask[i]);RefreshMask();}
    void Key(object sender,KeyEventArgs e){
        if(busy||e.OriginalSource is TextBox)return;
        if(refining){
            if(e.Key==System.Windows.Input.Key.Escape){EndEdges(false);e.Handled=true;}
            return;
        }
        if(e.Key==System.Windows.Input.Key.M&&e.KeyboardDevice.Modifiers==ModifierKeys.None&&W>0){
            if(tool=="move")SetTool("paint");
            OpenEdges(sender,e);e.Handled=true;return;
        }
        if(e.KeyboardDevice.Modifiers==ModifierKeys.Control){
            if(e.Key==System.Windows.Input.Key.O)Open(sender,e);
            if(e.Key==System.Windows.Input.Key.Z)Undo(sender,e);
        }else if(e.Key==System.Windows.Input.Key.S&&!busy)NewObject(sender,e);
        else if(e.Key==System.Windows.Input.Key.R&&!busy)FrameTool(sender,e);
        else if(e.Key==System.Windows.Input.Key.Escape&&framing)CancelDrag();
        else if(e.Key==System.Windows.Input.Key.B&&!busy)BrushMode(sender,e);
        else if(e.Key==System.Windows.Input.Key.E&&!busy)Eraser(sender,e);
        else if(e.Key==System.Windows.Input.Key.Escape)MoveMode(sender,e);
    }
}

