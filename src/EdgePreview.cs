using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orion;
public partial class MainWindow {
    bool refining,edgeReset;
    byte[] edgeResult;
    CancellationTokenSource pendingEdges;
    static readonly BitmapPalette edgeTint=new(Enumerable.Range(0,256).Select(i=>Color.FromArgb((byte)i,73,240,211)).ToList());
    void OpenEdges(object sender,RoutedEventArgs e){
        if(busy||refining||mask==null||drag!="")return;
        if(!mask.Any(v=>v!=0)){status.Text=L("Sélectionnez une zone avant de régler les contours.");return;}
        edgeReset=true;
        edgeOffset.Value=edgeSoft.Value=0;
        showInitial.IsChecked=maskAlone.IsChecked=false;
        edgeReset=false;
        refining=true;
        brushBar.Visibility=cursor.Visibility=samMarks.Visibility=Visibility.Collapsed;
        edgePanel.Visibility=Visibility.Visible;
        edgeResult=mask;
        showInitial.IsEnabled=true;
        applyEdges.IsEnabled=false;
        edgeState.Text="";
        preview.IsEnabled=run.IsEnabled=false;
        viewport.Cursor=System.Windows.Input.Cursors.Hand;
        status.Text=L("Contours · Ajustez le masque puis appliquez ou annulez.");
        edgeOffset.Focus();
        DisplayEdges();
    }
    void DisplayEdges(){
        if(!refining)return;
        var pixels=showInitial.IsChecked==true?mask:edgeResult;
        if(pixels==null)return;
        bool gray=maskAlone.IsChecked==true;
        paint.Opacity=gray?1:.52;
        paint.Source=BitmapSource.Create(mw,mh,96,96,gray?PixelFormats.Gray8:PixelFormats.Indexed8,gray?null:edgeTint,pixels,mw);
    }
    void EdgeView(object s,RoutedEventArgs e)=>DisplayEdges();
    async void EdgeChange(object s,RoutedPropertyChangedEventArgs<double> e){
        if(!refining||edgeReset)return;
        pendingEdges?.Cancel();
        using var request=new CancellationTokenSource();
        pendingEdges=request;
        var token=request.Token;
        int offset=(int)edgeOffset.Value,softness=(int)edgeSoft.Value,w=mw,h=mh;
        var source=mask;
        edgeResult=null;
        applyEdges.IsEnabled=showInitial.IsEnabled=false;
        showInitial.IsChecked=false;
        edgeState.Text="…";
        try{
            await Task.Delay(45,token);
            var result=await Task.Run(()=>MaskEdges.Process(source,w,h,offset,softness,token),token);
            if(token.IsCancellationRequested||!refining||source!=mask)return;
            edgeResult=result;
            bool empty=!result.Any(v=>v!=0);
            showInitial.IsEnabled=true;
            applyEdges.IsEnabled=!empty&&!result.AsSpan().SequenceEqual(source);
            edgeState.Text=empty?L("Masque vide"):"";
            DisplayEdges();
        }catch(OperationCanceledException){}
        catch(Exception ex){if(!token.IsCancellationRequested)Alert(ex.Message);}
        finally{if(pendingEdges==request)pendingEdges=null;}
    }
    void ResetEdges(object s,RoutedEventArgs e){
        edgeOffset.Value=edgeSoft.Value=0;
        showInitial.IsChecked=false;
        DisplayEdges();
    }
    void EndEdges(bool apply){
        if(!refining)return;
        pendingEdges?.Cancel();pendingEdges=null;
        refining=false;
        if(apply&&edgeResult!=null&&applyEdges.IsEnabled){
            Remember();ResetSam();mask=edgeResult;RefreshMask();
            status.Text=L("Contours appliqués · Ctrl+Z pour annuler");
        }else status.Text=L("Masque inchangé");
        edgeResult=null;
        paint.Source=overlay;paint.Opacity=.52;
        samMarks.Visibility=Visibility.Visible;
        brushBar.Visibility=VisibleIf(tool!="move");
        edgePanel.Visibility=Visibility.Collapsed;
        viewport.Cursor=System.Windows.Input.Cursors.Cross;
        viewport.Focus();Draw();
    }
    void ApplyEdges(object s,RoutedEventArgs e)=>EndEdges(true);
    void DiscardEdges(object s,RoutedEventArgs e)=>EndEdges(false);
}
