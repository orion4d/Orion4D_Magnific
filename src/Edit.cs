using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Orion;

public partial class MainWindow {
    bool editing;
    string reference,initial,current,lastResult;
    readonly (string label,string prompt)[] edits={
        ("Consigne libre",""),
        ("Supprimer un élément","Remove the unwanted object from <image_1>. Reconstruct the background naturally, matching texture, light and perspective. Keep the rest unchanged."),
        ("Restaurer une photographie","Restore <image_1>. Remove dust, scratches, stains and creases. Recover natural detail while preserving faces, film texture, framing and original tones."),
        ("Coloriser","Colorize <image_1> with realistic, historically plausible colors. Preserve every detail, the lighting, faces and composition."),
        ("Retoucher un portrait","Retouch <image_1> subtly. Reduce temporary blemishes while retaining pores, expression, age, facial features, hair and natural skin tones."),
        ("Remplacer le fond","Replace the background of <image_1> with a neutral warm grey studio backdrop. Preserve the subject, hair edges, scale and framing. Match contact shadows."),
        ("Changer la lumière","Relight <image_1> with soft warm evening light from the left. Keep all objects, facial features, materials and framing unchanged."),
        ("Changer une couleur","In <image_1>, change the color of the main object's surface to deep blue. Preserve its texture, reflections, shadows, geometry and surroundings."),
        ("Retrouver de la netteté","Deblur <image_1> gently. Restore crisp detail without halos or extra objects. Preserve all shapes, text, identity and framing."),
        ("Style de la référence","Transfer only the palette, lighting and surface treatment of <image_2> to <image_1>. Preserve the composition, geometry, objects and faces of <image_1>.")
    };
    void EditControls(){
        editPreset.ItemsSource=edits.Select(x=>x.label).ToArray();
        editArea.ItemsSource=new[]{"Auto","Image entière","Zone peinte","Hors zone peinte"};
        editSize.ItemsSource=new[]{"512 · Rapide","768 · Léger","1 024 · Standard","1 280 · Détaillé","1 536 · Haute qualité","2 048 · Très exigeant"};
        editCache.ItemsSource=new[]{"Auto","INT8","INT4"};
        ResetEdit();SwitchMode(upMode,null);
    }
    void ResetEdit(){
        localEdit.IsChecked=false;contextSize.Value=25;editPreset.SelectedIndex=0;instruction.Clear();editArea.SelectedIndex=0;
        editSize.SelectedIndex=2;editCache.SelectedIndex=0;editSeed.Text="42";reduceVRAM.IsChecked=true;
        amount.Value=100;soft.Value=3;ClearReference(null,null);
    }
    void EditPreset(object sender,SelectionChangedEventArgs e){
        if(localising)return;
        int i=editPreset.SelectedIndex;
        if(i>=0)instruction.Text=edits[i].prompt;
    }
    void SwitchMode(object sender,RoutedEventArgs e){
        if(busy)return;
        editing=sender==editMode;
        Mark(editMode,editing);Mark(upMode,!editing);
        preset.Visibility=tabs.Visibility=VisibleIf(!editing);
        editPanel.Visibility=VisibleIf(editing);
        panelTitle.Text=editing?L("Édition IA"):L("Réglages");
        run.Content=editing?L("Retoucher  →"):L("Générer  →");
        if(editing)mainPanel.Visibility=fixPanel.Visibility=proPanel.Visibility=Visibility.Collapsed;
        else SelectTab(tabMain);
        scroller.ScrollToTop();UpdateSize();
    }
    void NewSeed(object s,RoutedEventArgs e)=>editSeed.Text=random.Next(1,int.MaxValue).ToString();
    void ClearReference(object s,RoutedEventArgs e){
        reference=null;referenceName.Text=L("＋  Image de référence");
        referenceImage.Source=null;referenceImage.Visibility=Visibility.Collapsed;
    }
    void Reference(object s,RoutedEventArgs e){
        var dialog=new OpenFileDialog{Filter=L("Photographies")+"|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp"};
        if(dialog.ShowDialog()!=true)return;
        try{
            referenceImage.Source=ReadBitmap(dialog.FileName,96);
            reference=dialog.FileName;referenceImage.Visibility=Visibility.Visible;
            referenceName.Text=Path.GetFileName(reference);
        }catch(Exception ex){Alert(ex.Message);}
    }
    object EditRequest(){
        string prompt=instruction.Text.Trim();
        if(prompt.Length==0)throw new Exception(L("Écris une consigne ou choisis une retouche prédéfinie."));
        if(!long.TryParse(editSeed.Text,out var n)||n<0)throw new Exception(L("Graine invalide."));
        if((reference!=null||prompt.Contains("<image_2>"))&&!File.Exists(reference))throw new Exception(L("Ajoute une deuxième image comme référence."));
        if(editArea.SelectedIndex>=2&&!mask.Any(x=>x>0))throw new Exception(L("Peins la zone à modifier ou choisis Image entière."));
        if(editArea.SelectedIndex==3&&mask.All(x=>x==255))throw new Exception(L("La peinture protège toute l’image."));
        return new{prompt,reference,local=localEdit.IsChecked==true,context=(int)contextSize.Value,area=new[]{"auto","all","paint","outside"}[editArea.SelectedIndex],
            amount=amount.Value/100,feather=soft.Value,resolution=new[]{512,768,1024,1280,1536,2048}[editSize.SelectedIndex],
            allow_reduce=reduceVRAM.IsChecked==true,cache=new[]{"default","int8","int4"}[editCache.SelectedIndex]};
    }
    void ChainButtons(){
        bool result=File.Exists(lastResult),canBack=initial!=current;
        chain.Visibility=VisibleIf(result||canBack);useResult.IsEnabled=result;restoreSource.IsEnabled=canBack;
    }
    void UseResult(object s,RoutedEventArgs e){
        if(busy||!File.Exists(lastResult))return;
        LoadFile(lastResult,true);
        status.Text=L("Nouvelle source chargée   ·   Retouchez-la ou passez à Agrandir.");
    }
    void RestoreSource(object s,RoutedEventArgs e){
        if(!busy&&initial!=null)LoadFile(initial);
    }
}
