using System;
using System.IO;
using System.Linq;
using System.Windows;

namespace Orion;
public partial class MainWindow {
    string PortablePath(string path){
        string relative=Path.GetRelativePath(home,path);
        return relative==".."||relative.StartsWith(".."+Path.DirectorySeparatorChar)?path:relative;
    }
    static bool IsLibrary(string folder)=>new[]{"diffusion_models","unet","text_encoders","vae","sam2","facexlib"}
        .Any(name=>Directory.Exists(Path.Combine(folder,name)));
    void ShowModels(){
        var models=ModelFile.All;
        var missing=models.Where(m=>!m.Present(root)).ToArray();
        modelButton.Content=L("Modèles")+"  "+(models.Length-missing.Length)+"/"+models.Length;
        modelButton.ToolTip=root+"\n"+(missing.Length==0?L("Tous les modèles sont disponibles"):L("Fichiers absents")+"\n"+string.Join("\n",missing.Select(m=>m.File)));
    }
    void EngineSettings(object s,RoutedEventArgs e)=>ManageModels();
    bool RequireModels(params int[] ids){
        if(ids.All(i=>ModelFile.All[i].Present(root)))return true;
        ManageModels(ids);
        return ids.All(i=>ModelFile.All[i].Present(root));
    }
    void ManageModels(int[] required=null){
        if(busy)return;
        var dialog=new LibraryWindow(this,root,english,required);
        dialog.ShowDialog();
        bool changed=dialog.Folder!=root;
        root=dialog.Folder;
        ShowModels();SavePrefs();
        if(changed||dialog.Installed||dialog.Refreshed)Stop();
        if(IsLibrary(root)&&ModelFile.All.Any(m=>m.Present(root)))StartEngine();
        else status.Text=L("Cliquez sur Modèles pour choisir votre bibliothèque.");
    }
}
