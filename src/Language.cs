using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Orion;
public partial class MainWindow {
    static string DefaultOutput=>Path.Combine(AppContext.BaseDirectory,"output_orion");
    string PrefFile=>Path.Combine(data,"settings.txt");
    bool english,localising;
    void LoadPreferences(){
        try{
            if(!File.Exists(PrefFile))return;
            var a=File.ReadAllLines(PrefFile);
            if(a.Length>=1&&!string.IsNullOrWhiteSpace(a[0]))root=Path.GetFullPath(a[0],home);
            var old=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"Orion4D Magnific");
            if(a.Length>=2&&!string.IsNullOrWhiteSpace(a[1])&&
                (a.Length>=3||!string.Equals(a[1],old,StringComparison.OrdinalIgnoreCase)))output=Path.GetFullPath(a[1],home);
            english=a.Length>=3&&a[2]=="GB";
        }catch(Exception ex){Alert(ex.Message);}
    }
    void SavePrefs(){
        try{
            File.WriteAllLines(PrefFile,new[]{PortablePath(root),string.Equals(output,DefaultOutput,StringComparison.OrdinalIgnoreCase)?"":PortablePath(output),english?"GB":"FR"});
        }catch(Exception ex){Alert(ex.Message);}
    }
    void ShowOutput(){
        outputLabel.Text=Path.GetFileName(output.TrimEnd('\\','/'));
        if(outputLabel.Text=="")outputLabel.Text=output;
        outputLabel.ToolTip=chooseOutput.ToolTip=output;
    }
    void ChooseFolder(string folder){
        if(busy)return;
        output=folder;latest=null;ShowOutput();status.Text=output;SavePrefs();
    }
    void DefaultFolder(object sender,RoutedEventArgs e)=>ChooseFolder(DefaultOutput);
    readonly List<Action> refreshLanguage=new();
    string L(string fr)=>english&&translations.TryGetValue(fr,out var en)?en:fr;
    void CollectLabels(DependencyObject node){
        if(node is FrameworkElement element&&element.ToolTip is string tip)
            refreshLanguage.Add(()=>element.ToolTip=L(tip));
        if(node is TextBlock block&&block!=status&&block!=vramInfo&&block!=referenceName&&block!=outputLabel){
            var originalText=block.Text;
            if(translations.ContainsKey(originalText))refreshLanguage.Add(()=>block.Text=L(originalText));
        }
        if(node is ContentControl ctrl&&ctrl.Content is string label&&ctrl!=run)
            refreshLanguage.Add(()=>ctrl.Content=L(label));
        if(node is ComboBox combo&&combo!=language&&combo.ItemsSource is string[] labels){
            refreshLanguage.Add(()=>{
                int index=combo.SelectedIndex;
                combo.ItemsSource=labels.Select(L).ToArray();
                combo.SelectedIndex=index;
            });
            return;
        }
        foreach(var child in LogicalTreeHelper.GetChildren(node).OfType<DependencyObject>())CollectLabels(child);
    }
    void InitLanguage(){
        language.ItemsSource=new[]{"FR","GB"};
        language.SelectedIndex=english?1:0;
        CollectLabels((DependencyObject)Content);
        ApplyLanguage();
        language.SelectionChanged+=(_,_)=>{
            english=language.SelectedIndex==1;
            ApplyLanguage();SavePrefs();
        };
    }
    void ApplyLanguage(){
        changing=localising=true;
        try{
            foreach(var refresh in refreshLanguage)refresh();
            run.Content=L(editing?"Retoucher  →":"Générer  →");
            panelTitle.Text=L(editing?"Édition IA":"Réglages");
            if(reference==null)referenceName.Text=L("＋  Image de référence");
            if(processed.Source!=null)resultLabel.Text=L(lastResult==null?"APERÇU":"APRÈS");
            if(!gpu.Text.StartsWith("●"))gpu.Text=english?L(gpu.Text):translations.FirstOrDefault(x=>x.Value==gpu.Text).Key??gpu.Text;
            if(vramInfo.Tag is string summary)vramInfo.Text=TranslateMetrics(L(summary));
            else vramInfo.Text=L("VRAM automatique · Mesure au lancement du rendu");
            status.Text=L(W==0?"Prêt à ouvrir une photo":"B · Pinceau     R · Cadre     E · Gomme     Molette · Zoom");
            ShowOutput();ShowModels();
        }finally{changing=localising=false;}
    }
    string TranslateMetrics(string message){
        if(!english)return message;
        foreach(var pair in metricTerms)message=message.Replace(pair.Key,pair.Value);
        return message;
    }
    static readonly Dictionary<string,string> metricTerms=new(){
        {"IA réduite de ","AI reduced from "},{"Mémoire insuffisante à ","Insufficient memory at "},
        {" à "," to "},{"IA ","AI "},{"Essai ","Attempt "},{"Gio libres","GiB free"},{"Gio","GiB"},
        {"Cache auto","Auto cache"},{" sur CPU"," on CPU"},{"Tuiles VAE","VAE tiles"},{"VAE direct","Direct VAE"},
        {"essai(s)","attempt(s)"},{"Pic carte","GPU peak"},{"Mémoire insuffisante • nouvelle tentative","Low memory • retrying"},
        {"Seulement ","Only "},{" Mio libres. Fermez une application GPU et relancez."," MiB free. Close a GPU application and retry."},
        {"VRAM insuffisante après les essais.","Insufficient VRAM after retries."}
    };
    static readonly Dictionary<string,string> translations=BuildTranslations();
    static Dictionary<string,string> BuildTranslations(){
        var table=new Dictionary<string,string>();
        foreach(var line in Labels.Split('\n',StringSplitOptions.RemoveEmptyEntries)){
            var parts=line.TrimEnd('\r').Split('|');
            table[parts[0]]=parts[1];
            table[parts[0].ToUpperInvariant()]=parts[1].ToUpperInvariant();
        }
        return table;
    }
    const string Labels="""
＋  Ouvrir une photo|＋  Open photo
Dossier de sortie|Output folder
Mes rendus  ↗|My renders  ↗
Localiser le dossier contenant main.py et venv|Find the folder containing main.py and venv
Revenir à output_orion|Restore output_orion
Pinceau|Brush
Peindre le masque (B)|Paint mask (B)
Cadre|Rectangle
Cadre (R) · Glisser pour ajouter, clic droit pour retirer|Rectangle (R) · Drag to add, right-drag to remove
Glisser pour ajouter · Clic droit pour retirer|Drag to add · Right-drag to remove
Gomme|Eraser
Déplacer|Pan
Avant|Before
Après|After
Comparer|Compare
Déposez une photo ici|Drop a photo here
PNG, JPEG, TIFF ou BMP  ·  Traitement local|PNG, JPEG, TIFF or BMP  ·  Local processing
Choisir une image|Choose image
Taille|Size
Annuler|Undo
Inverser|Invert
Effacer|Clear
Ajuster|Fit
Agrandir|Upscale
Éditer  ·  Qwen|Edit  ·  Qwen
Réinitialiser|Reset
Réglages|Settings
Édition IA|AI editing
Rendu|Render
Retouche|Retouch
Avancé|Advanced
Qwen Image 2.1 Turbo   /   8 étapes|Qwen Image 2.1 Turbo   /   8 steps
Consigne de retouche|Edit prompt
Décris la modification et ce qui doit rester intact.|Describe the change and what to preserve.
Enlever la référence|Remove reference
Ajouter une deuxième image pour guider le modèle|Add another image to guide the model
＋  Image de référence|＋  Reference image
APPLICATION|AREA
Peindre|Paint
Auto applique la retouche à la zone peinte, ou à toute la photo si le masque est vide.|Auto edits the selection, or the whole photo if the mask is empty.
Intensité|Strength
Bord doux|Feather
CALCUL|PROCESSING
Résolution IA|AI resolution
Cache Qwen|Qwen cache
Réduire la résolution IA si nécessaire|Reduce AI resolution if needed
Après deux échecs mémoire à la taille choisie, essayer des tailles inférieures. Les dimensions du fichier final sont conservées.|After two memory failures, try smaller sizes. The final image dimensions stay the same.
VRAM automatique · Mesure au lancement du rendu|Auto VRAM · Checked when rendering starts
Libérer la VRAM d’Orion|Release Orion VRAM
Ferme le moteur privé. Il redémarrera au prochain rendu.|Stop the private engine until the next render.
Graine|Seed
Nouvelle graine|Random seed
La sortie conserve les dimensions de la source. Pour agrandir ensuite, choisis « Utiliser ce résultat ».|The output keeps its original size. To upscale it, choose “Use result”.
Utiliser ce résultat|Use result
Source initiale|Original source
PSD à calques|Layered PSD
Aperçu|Preview
Essai réduit, jusqu’à 1 024 px|Small preview up to 1,024 px
Générer  →|Generate  →
Retoucher  →|Edit  →
Arrêter|Stop
Prêt à ouvrir une photo|Ready to open a photo
B · Pinceau     R · Cadre     E · Gomme     Molette · Zoom|B · Brush     R · Rectangle     E · Eraser     Wheel · Zoom
Agrandissement|Upscaling
Restauration|Restoration
Optimisé pour|Optimised for
Création|Creation
Créativité|Creativity
Ressemblance|Resemblance
Fractalité|Fractality
Réinvention|Reimagine
Auto dès +8|Auto from +8
Toujours|Always
Jamais|Never
Consigne facultative|Optional prompt
20 mots maximum pour les tuiles. Au-delà, seule la réinvention globale utilise le texte.|Tiles accept up to 20 words. Longer prompts only apply to global reimagining.
Finition|Finishing
Doux|Soft
Équilibré|Balanced
Net|Sharp
Photo ancienne|Old photo
Réparer rayures, poussières et plis|Repair scratches, dust and creases
Réparation|Repair
Partout|Everywhere
Zone peinte|Selected area
Hors peinture|Outside selection
Débruiter avant agrandissement|Denoise before upscaling
Masque peint|Selection mask
Détails créatifs|Creative details
Bord doux (px)|Feather (px)
En Auto, la création couvre toute l’image ou seulement la zone peinte si un masque existe. La réparation utilise le même dessin avec son propre réglage.|Auto applies creative details to the selection, or to the whole image if there is no mask. Repair uses the same mask with its own setting.
Protéger les visages|Protect faces
Détails du visage|Facial detail
Texture de peau|Skin texture
Réduisez les détails pour privilégier la restauration fidèle.|Reduce detail for a more faithful restoration.
Génération|Generation
Tuiles FLUX.2 Klein|FLUX.2 Klein tiles
Taille (px)|Size (px)
Recouvrement (%)|Overlap (%)
Correction couleur|Colour correction
Couleur globale|Global colour
La fractalité ajuste la taille de base de ±25 %. Si la mémoire manque, essayez 768 puis 512 px.|Fractality adjusts the base size by ±25%. If memory runs low, try 768 then 512 px.
Couleurs|Colours
Ondelettes|Wavelets
Aucune|None
Recouvrement|Overlap
Tuile VAE|VAE tile
Bord VAE|VAE overlap
Les tuiles SeedVR2 sont utilisées au-delà de 8 Mpx. La sortie est limitée à 17 Mpx.|SeedVR2 uses tiles above 8 MP. Output is limited to 17 MP.
Personnalisé|Custom
Photo équilibrée|Balanced photo
Précision · fidèle|Precise · faithful
Portrait naturel|Natural portrait
Réinvention créative|Creative reimagining
Consigne libre|Custom prompt
Supprimer un élément|Remove an object
Restaurer une photographie|Restore a photograph
Coloriser|Colourise
Retoucher un portrait|Retouch a portrait
Remplacer le fond|Replace background
Changer la lumière|Change lighting
Changer une couleur|Change a colour
Retrouver de la netteté|Sharpen
Style de la référence|Match reference style
Image entière|Whole image
Hors zone peinte|Outside selection
512 · Rapide|512 · Fast
768 · Léger|768 · Light
1 024 · Standard|1,024 · Standard
1 280 · Détaillé|1,280 · Detailed
1 536 · Haute qualité|1,536 · High quality
2 048 · Très exigeant|2,048 · Very demanding
Photographies|Photos
Destination des images|Output folder
Dossier de ComfyUI contenant main.py et venv|ComfyUI folder containing main.py and venv
Cliquez sur ComfyUI pour localiser son dossier.|Click ComfyUI to locate its folder.
Sélectionnez le dossier ComfyUI qui contient main.py et venv.|Select the ComfyUI folder containing main.py and venv.
Choisissez le dossier ComfyUI avec le bouton en haut à droite.|Select the ComfyUI folder using the top right button.
ComfyUI   ·   Initialisation|ComfyUI   ·   Starting
ComfyUI arrêté|ComfyUI stopped
Le moteur s’est arrêté. Journal disponible dans|Engine stopped. Log file
Moteur en pause|Engine paused
Moteur en pause · Redémarrage au prochain rendu|Engine paused · Restarts on the next render
Arrêt du moteur privé demandé|Engine shutdown requested
ComfyUI prêt   ·   Calcul local|ComfyUI ready   ·   Local processing
Aperçu réduit|Scaled preview
Enregistré|Saved
Préparation…|Preparing…
Démarrage du moteur…|Starting engine…
Calcul arrêté. Le moteur redémarrera au prochain rendu.|Processing stopped. The engine will restart on the next render.
Retouche limitée à 17 Mpx. Essayez l’aperçu ou une photo plus petite.|Editing is limited to 17 MP. Try a preview or a smaller photo.
Le rendu dépasse 17 Mpx. Choisissez ×2 ou une source plus petite. L’aperçu reste disponible.|Output exceeds 17 MP. Choose ×2 or a smaller source. Preview is still available.
Arrêter ce rendu et fermer Orion ?|Stop rendering and close Orion?
Écris une consigne ou choisis une retouche prédéfinie.|Enter a prompt or choose an editing preset.
Graine invalide.|Invalid seed.
Ajoute une deuxième image comme référence.|Add a second image as a reference.
Peins la zone à modifier ou choisis Image entière.|Select the area to edit or choose Whole image.
La peinture protège toute l’image.|The mask protects the whole image.
La graine doit être un nombre positif ou nul.|The seed must be zero or a positive number.
Nouvelle source chargée   ·   Retouchez-la ou passez à Agrandir.|New source loaded   ·   Edit it or switch to Upscale.
Chargement de ComfyUI…|Loading ComfyUI…
Lecture de la photo|Reading image
Chargement de Qwen|Loading Qwen
VAE de Klein|Klein VAE
Chargement de FLUX.2|Loading FLUX.2
Masque|Mask
Préparation et réparation|Preparing and repairing
Analyse du rendu|Analysing render
Réinvention globale|Global reimagining
Analyse de la compression|Analysing compression
Agrandissement SeedVR2|SeedVR2 upscaling
Chargement de SeedVR2|Loading SeedVR2
Restauration SeedVR2|SeedVR2 restoration
Correction LAB|LAB correction
Découpage des tuiles|Splitting tiles
Détails FLUX.2 Klein|FLUX.2 Klein details
Fusion des tuiles|Blending tiles
Contours|Edges
Protection des visages|Protecting faces
Finitions|Finishing
Écriture des fichiers|Writing files
Qwen • Modèle Turbo|Qwen • Turbo model
Qwen • Encodeur visuel 8B|Qwen • 8B vision encoder
Qwen • Mémoire|Qwen • Memory
Qwen • Analyse de la consigne|Qwen • Analysing prompt
Qwen • Retouche en 8 étapes|Qwen • 8-step edit
Qwen • Décodage|Qwen • Decoding
Qwen • Fusion du masque|Qwen • Blending mask
Le module natif nodes_qwen.py est indisponible.|Native module nodes_qwen.py is missing.
Peignez une zone ou choisissez le mode Auto.|Select an area or choose Auto.
Limite de 17 Mpx pour la retouche.|Editing is limited to 17 MP.
Rendu interrompu|Render interrupted
Fichier de sortie introuvable|Output file not found
Sélection intelligente (S) · Cliquez pour commencer un nouvel objet|Smart selection (S) · Click to start a new object
Clic +  ·  Clic droit −|Click +  ·  Right-click −
Objet suivant|Next object
Contexte|Context
Concentre Qwen sur la sélection. Les pixels extérieurs sont conservés.|Focus Qwen on the selection. Pixels outside it stay unchanged.
SAM • Sélection intelligente|SAM • Smart selection
SAM · Cliquez sur un objet|SAM · Click an object
SAM · Cliquez d’abord sur l’objet à garder|SAM · Click the object to keep first
SAM · Limite de 128 points|SAM · Maximum 128 points
Sélection SAM prête|SAM selection ready
Modèles|Models
Choisir la racine des modèles|Choose the models root folder
Choisissez le dossier contenant diffusion_models, vae, text_encoders ou sam2.|Choose the folder containing diffusion_models, vae, text_encoders or sam2.
Cliquez sur Modèles pour choisir votre bibliothèque.|Click Models to select your library.
Moteur portable incomplet. Extrayez toute l’archive.|Portable engine incomplete. Extract the entire archive.
Fichiers absents|Missing files
Tous les modèles sont disponibles|All models available
Contours…|Edges…
Ajuster les contours du masque (M)|Refine mask edges (M)
Érosion  −   /   +  Dilatation|Erode  −   /   +  Dilate
Adoucissement|Feather
Masque initial|Original mask
Noir et blanc|Black and white
Masque vide|Empty mask
Appliquer|Apply
Fermer|Close
Abandonner les modifications (Échap)|Discard changes (Esc)
Sélectionnez une zone avant de régler les contours.|Select an area before refining edges.
Contours · Ajustez le masque puis appliquez ou annulez.|Edges · Adjust the mask, then apply or cancel.
Contours appliqués · Ctrl+Z pour annuler|Edges applied · Ctrl+Z to undo
Masque inchangé|Mask unchanged
""";
}
