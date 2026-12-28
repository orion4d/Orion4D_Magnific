using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Orion;
internal sealed class LibraryWindow:Window {
    public string Folder {get;private set;}
    public bool Installed {get;private set;}
    public bool Refreshed {get;private set;}
    readonly bool gb;
    readonly StackPanel options=new(),rows=new();
    readonly TextBlock destination=new(){VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    readonly TextBlock summary=new(){FontSize=15,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
    readonly TextBlock message=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,0)};
    readonly ProgressBar progress=new(){Height=5,Minimum=0,Maximum=1,Visibility=Visibility.Collapsed,Margin=new Thickness(0,8,0,0)};
    readonly Button get,close;
    readonly List<CheckBox> checks=new();
    readonly HashSet<int> selected=new();
    readonly HashSet<int> verified=new();
    readonly string[] groups;
    static ModelFile[] Items=>ModelFile.All;
    static Brush Colour(string c)=>new BrushConverter().ConvertFromString(c) as Brush;
    static readonly Brush mint=Colour("#99EAD5"),light=Colour("#E6EBF5"),muted=Colour("#B2BDCD"),amber=Colour("#FFBF8A");
    CancellationTokenSource active;
    bool building;
    string T(string fr,string en)=>gb?en:fr;
    string Units(long size)=>size>=1000000000?$"{size/1e9:0.00} "+T("Go","GB"):$"{size/1e6:0.0} "+T("Mo","MB");
    TextBlock Label(string s,Brush color,int size=13)=>new(){Text=s,Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    Button ActionButton(string caption,RoutedEventHandler handler){
        var b=new Button{Content=caption,Style=(Style)Owner.FindResource(typeof(Button)),Padding=new Thickness(10,6,10,6)};
        b.Click+=handler;
        return b;
    }
    static void Right(DockPanel panel,FrameworkElement child){
        DockPanel.SetDock(child,Dock.Right);panel.Children.Add(child);
    }
    public LibraryWindow(Window owner,string root,bool english,int[] required=null){
        Owner=owner;gb=english;
        Folder=Directory.Exists(root)?root:Path.Combine(AppContext.BaseDirectory,"models");
        groups=new[]{"Qwen 2.1 Turbo","Qwen 2.1 Turbo","Qwen 2.1 Turbo","Kandinsky","Kandinsky","SeedVR2","SeedVR2","FLUX.2 Klein","FLUX.2 Klein","FLUX.2 Klein","FaceXLib","FaceXLib","SAM 2.1"};
        Title=T("Orion4D · Bibliothèque de modèles","Orion4D · Model library");
        Width=Math.Min(970,SystemParameters.WorkArea.Width);Height=Math.Min(830,SystemParameters.WorkArea.Height);
        MinWidth=780;MinHeight=590;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=Colour("#15181E");Foreground=light;FontFamily=new FontFamily("Segoe UI");FontSize=13;
        var body=new DockPanel{Margin=new Thickness(22,16,22,18)};Content=body;
        DockPanel.SetDock(options,Dock.Top);body.Children.Add(options);
        var title=Label(T("Installer les modèles","Install models"),light,23);title.FontWeight=FontWeights.SemiBold;
        options.Children.Add(title);
        var intro=Label(T("Déjà équipé ? Choisissez votre dossier de modèles. Sinon, sélectionnez un usage pour cocher les fichiers nécessaires.","Already have models? Choose your folder. Otherwise select a task to tick the files you need."),muted);
        intro.Margin=new Thickness(0,5,0,10);options.Children.Add(intro);
        var path=new DockPanel();
        Right(path,ActionButton(T("Actualiser","Refresh"),(_,_)=>{Refreshed=true;Rebuild();}));
        Right(path,ActionButton(T("Changer de dossier…","Change folder…"),Pick));
        destination.Foreground=mint;path.Children.Add(destination);
        options.Children.Add(new Border{Background=Colour("#20252E"),CornerRadius=new CornerRadius(7),Padding=new Thickness(12,7,5,7),Child=path});
        var presets=new WrapPanel{Margin=new Thickness(0,12,0,8)};
        void Preset(string label,params int[] ids)=>presets.Children.Add(ActionButton(label,(_,_)=>Choose(ids)));
        Preset(T("Retoucher · Qwen + SAM","Edit · Qwen + SAM"),0,1,2,12);
        Preset(T("Agrandir · SeedVR2 + FLUX","Upscale · SeedVR2 + FLUX"),5,6,7,8,9,10,11);
        Preset(T("Agrandir · Kandinsky + FLUX","Upscale · Kandinsky + FLUX"),3,4,7,8,9,10,11);
        Preset(T("Tout","All"),Enumerable.Range(0,Items.Length).ToArray());
        Preset(T("Aucun","None"));
        options.Children.Add(presets);
        var help=Label(T("SAM sélectionne les objets. FaceXLib protège les visages. Pour agrandir avec un seul moteur de restauration, choisissez-le aussi dans Réglages.","SAM selects objects. FaceXLib protects faces. If you install one restoration engine, select it in Settings as well."),muted,12);
        help.Margin=new Thickness(0,0,0,10);options.Children.Add(help);
        var footer=new StackPanel{Margin=new Thickness(0,10,0,0)};
        DockPanel.SetDock(footer,Dock.Bottom);body.Children.Add(footer);
        var line=new DockPanel();
        close=ActionButton(T("Fermer","Close"),(_,_)=>Close());
        get=ActionButton(T("Télécharger","Download"),Download);
        get.Background=mint;get.Foreground=Colour("#102620");get.FontWeight=FontWeights.SemiBold;
        Right(line,close);Right(line,get);line.Children.Add(summary);
        footer.Children.Add(line);footer.Children.Add(progress);footer.Children.Add(message);
        var note=Label(T("Sources : Hugging Face et GitHub. Consultez les licences via « Source ». Aucune photo n’est envoyée.","Hosted on Hugging Face and GitHub. Review licences via Source. No photos are sent."),muted,12);
        note.Margin=new Thickness(0,6,0,0);footer.Children.Add(note);
        body.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
        Closing+=(_,e)=>{if(active!=null){e.Cancel=true;active.Cancel();}};
        Rebuild();
        if(required!=null){
            Choose(required);
            if(selected.Count>0)ShowMessage(T("Les fichiers manquants pour cette action sont cochés. Téléchargez-les ou choisissez une bibliothèque existante.","Missing files for this action are selected. Download them or choose an existing library."));
        }
    }
    void Pick(object sender,RoutedEventArgs e){
        var d=new OpenFolderDialog{Title=T("Choisir la bibliothèque ou un dossier vide","Choose your library or an empty folder"),InitialDirectory=Directory.Exists(Folder)?Folder:""};
        if(d.ShowDialog(this)!=true)return;
        Folder=d.FolderName;
        if(!IsRoot(Folder)&&IsRoot(Path.Combine(Folder,"models")))Folder=Path.Combine(Folder,"models");
        verified.Clear();selected.Clear();Refreshed=true;Rebuild();
    }
    static bool IsRoot(string path)=>new[]{"diffusion_models","unet","text_encoders","vae","sam2","facexlib"}.Any(s=>Directory.Exists(Path.Combine(path,s)));
    void ShowMessage(string text,bool warn=false){message.Text=text;message.Foreground=warn?amber:mint;}
    void Choose(int[] ids){
        selected.Clear();foreach(int i in ids)if(checks[i].IsEnabled)selected.Add(i);
        building=true;for(int i=0;i<checks.Count;i++)if(checks[i].IsEnabled)checks[i].IsChecked=selected.Contains(i);
        building=false;UpdateTotal();
    }
    void Rebuild(){
        building=true;checks.Clear();rows.Children.Clear();
        destination.Text=Folder;destination.ToolTip=Folder;
        int found=0,bad=0;
        for(int i=0;i<Items.Length;i++){
            int index=i;
            var model=Items[i];
            bool ok=model.Present(Folder),conflict=!ok&&File.Exists(model.Existing(Folder));
            if(ok)found++;if(conflict)bad++;
            if(ok||conflict)selected.Remove(i);
            var row=new DockPanel{Margin=new Thickness(4,4,6,4)};
            var link=ActionButton(T("Source ↗","Source ↗"),(_,_)=>{
                try{Process.Start(new ProcessStartInfo(model.Page){UseShellExecute=true});}catch(Exception ex){ShowMessage(ex.Message,true);}
            });
            link.ToolTip=model.Page;Right(row,link);
            string state=ok?(verified.Contains(i)?T("Vérifié","Verified"):T("Présent","Present")):conflict?T("À vérifier","Check file"):model.Part(Folder)>0?T("Reprendre","Resume"):T("Manquant","Missing");
            var badge=Label(state,ok?mint:conflict?amber:muted,12);badge.Width=85;Right(row,badge);
            var size=Label(Units(model.Size),light);size.Width=82;Right(row,size);
            var desc=new StackPanel();
            desc.Children.Add(Label(groups[i],light,14));
            var filename=Label(model.File,muted,12);
            filename.ToolTip=ok||conflict?model.Existing(Folder):model.Target(Folder);
            desc.Children.Add(filename);
            var check=new CheckBox{Content=desc,IsEnabled=!ok&&!conflict,IsChecked=ok||selected.Contains(i),VerticalContentAlignment=VerticalAlignment.Center,Padding=new Thickness(8,0,0,0)};
            check.Click+=(_,_)=>{if(building)return;if(check.IsChecked==true)selected.Add(index);else selected.Remove(index);UpdateTotal();};
            checks.Add(check);row.Children.Add(check);
            rows.Children.Add(new Border{Child=row,Background=Colour(i%2==0?"#1D222B":"#191D25"),Padding=new Thickness(7,2,4,2)});
        }
        building=false;UpdateTotal();
        ShowMessage(bad>0?T("Taille inattendue. Déplacez le fichier indiqué « À vérifier » puis actualisez. Aucun fichier existant ne sera remplacé.","Unexpected size. Move the file marked Check file and refresh. Existing files are never replaced."):
            found==Items.Length?T("Bibliothèque complète. Aucun téléchargement nécessaire.","Library complete. No download needed."):
            T("Choisissez un usage ou cochez les fichiers à installer. Les fichiers présents sont conservés.","Choose a task or tick individual files to install. Existing files are kept."),bad>0);
    }
    long Needed()=>selected.Sum(i=>Items[i].Size-Items[i].Part(Folder));
    void UpdateTotal(){
        summary.Text=$"{selected.Count} "+T("fichier(s)","file(s)")+"  ·  "+Units(Needed());
        get.IsEnabled=selected.Count>0;
    }
    async void Download(object sender,RoutedEventArgs e){
        if(active!=null){active.Cancel();return;}
        if(selected.Count==0)return;
        var queue=selected.OrderBy(i=>i).ToArray();
        using var cts=new CancellationTokenSource();active=cts;
        options.IsEnabled=rows.IsEnabled=close.IsEnabled=false;
        get.Content=T("Suspendre","Pause");progress.Visibility=Visibility.Visible;
        string result;bool warn=false;string current="";
        try{
            Directory.CreateDirectory(Folder);
            var volume=Path.GetPathRoot(Folder);
            if(!volume.StartsWith(@"\\")&&new DriveInfo(volume).AvailableFreeSpace<Needed()+16777216){
                throw new IOException(T("Espace disque insuffisant.","Not enough free disk space."));
            }
            int k=0;
            foreach(int i in queue){
                var item=Items[i];current=Path.GetFileName(item.File);k++;
                void Report(long bytes,bool verification){
                    progress.Value=bytes/(double)item.Size;
                    summary.Text=$"{k}/{queue.Length}  ·  "+(verification?T("Vérification SHA-256","Checking SHA-256"):$"{progress.Value:P0}  ·  {Units(bytes)} / {Units(item.Size)}");
                    ShowMessage(current);
                }
                Report(item.Part(Folder),false);
                await item.Install(Folder,Report,cts.Token);
                verified.Add(i);Installed=true;selected.Remove(i);
            }
            result=T("Installation terminée. Fermez cette fenêtre pour utiliser les modèles.","Installation complete. Close this window to use the models.");
        }catch(OperationCanceledException) when(cts.IsCancellationRequested){
            result=T("En pause. Cliquez sur Télécharger pour reprendre.","Paused. Click Download to resume.");
        }catch(Exception ex){
            result=current+" · "+ex.Message+" "+T("Réessayez ou utilisez le lien Source.","Retry or use the Source link.");warn=true;
        }finally{
            active=null;options.IsEnabled=rows.IsEnabled=close.IsEnabled=true;
            get.Content=T("Télécharger","Download");progress.Visibility=Visibility.Collapsed;
        }
        Rebuild();ShowMessage(result,warn);
    }
}

