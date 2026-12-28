using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Globalization;
namespace Orion;
public partial class MainWindow {
    static Brush ColorOf(string s)=>new BrushConverter().ConvertFromString(s) as Brush;
    static readonly Brush Mint=ColorOf("#99EAD5"),Muted=ColorOf("#9CA6B7");
    readonly Dictionary<string,Func<object>> read=new();
    readonly Dictionary<string,Action<object>> set=new();
    readonly Dictionary<string,object> defaults=new();
    readonly Random random=new();
    bool changing;
    void Heading(StackPanel parent,string title){
        parent.Children.Add(new TextBlock{Text=title.ToUpperInvariant(),FontWeight=FontWeights.SemiBold,Foreground=Mint,FontSize=11,Margin=new Thickness(0,17,0,6)});
    }
    void Note(StackPanel p,string msg)=>p.Children.Add(new TextBlock{Text=msg,TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=Muted,Margin=new Thickness(0,5,0,6)});
    DockPanel Row(StackPanel p,string title){
        var r=new DockPanel{Margin=new Thickness(0,5,0,4)};
        r.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,Width=136});
        p.Children.Add(r);return r;
    }
    void Changed(){
        if(changing)return;
        if(preset.SelectedIndex!=0)preset.SelectedIndex=0;
        UpdateSize();
    }
    void Choice(StackPanel p,string id,string label,string opts,int index=0,string translations=null){
        var a=opts.Split('|');var c=new ComboBox{ItemsSource=(translations??opts).Split('|'),SelectedIndex=index};
        Row(p,label).Children.Add(c);
        defaults[id]=a[index];read[id]=()=>a[Math.Max(0,c.SelectedIndex)];
        set[id]=v=>c.SelectedIndex=Math.Max(0,Array.IndexOf(a,v.ToString()));
        c.SelectionChanged+=(_,_)=>Changed();
    }
    void Check(StackPanel p,string id,string label,bool v=false){
        var c=new CheckBox{Content=label,IsChecked=v};p.Children.Add(c);
        read[id]=()=>c.IsChecked==true;set[id]=o=>c.IsChecked=(bool)o;defaults[id]=v;
        c.Click+=(_,_)=>Changed();
    }
    void Range(StackPanel p,string id,string label,double val,double lo,double hi,double step=1){
        var r=Row(p,label);
        var num=new TextBlock{TextAlignment=TextAlignment.Right,Foreground=Mint,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center};
        r.Children.Add(num);
        var s=new Slider{Minimum=lo,Maximum=hi,TickFrequency=step,IsSnapToTickEnabled=true,SmallChange=step,LargeChange=step*2,Value=val};
        void Show(){num.Text=id=="47.grain"&&s.Value<0?"Auto":s.Value.ToString("0.##");}
        p.Children.Add(s);Show();
        defaults[id]=val;read[id]=()=>Math.Round(s.Value,3);set[id]=o=>s.Value=Convert.ToDouble(o);
        s.ValueChanged+=(_,_)=>{Show();Changed();};
    }
    TextBox seed,hint;
    void Controls(){
        changing=true;
        var a=mainPanel;var b=fixPanel;var c=proPanel;
        Choice(a,"9.scale","Agrandissement","x2|x4",0,"×2|×4");
        Choice(a,"9.restorer","Restauration","Auto|SeedVR2|Kandinsky");
        Choice(a,"9.kind","Optimisé pour","Photo|Illustration");
        Heading(a,"Création");
        Range(a,"9.creativity","Créativité",0,-10,10);
        Range(a,"9.resemblance","Ressemblance",0,-10,10);
        Range(a,"fractality","Fractalité",0,-10,10);
        Choice(a,"9.reimagine","Réinvention","Auto|On|Off",0,"Auto dès +8|Toujours|Jamais");
        hint=new TextBox{Height=56,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxLength=500};
        Heading(a,"Consigne facultative");a.Children.Add(hint);Note(a,"20 mots maximum pour les tuiles. Au-delà, seule la réinvention globale utilise le texte.");
        Heading(a,"Finition");
        Choice(a,"47.style","Style","Auto|Doux|Equilibre|Net",0,"Auto|Doux|Équilibré|Net");
        Range(a,"47.hdr","HDR",0,-10,10,.5);Range(a,"47.grain","Grain",-1,-1,100);
        Heading(b,"Photo ancienne");
        Check(b,"8.repair","Réparer rayures, poussières et plis");
        Range(b,"8.strength","Intensité",1,0,1,.05);
        Choice(b,"8.region","Réparation","Partout|Zone peinte|Proteger la zone peinte",0,"Partout|Zone peinte|Hors peinture");
        Check(b,"9.denoise_source","Débruiter avant agrandissement");
        Heading(b,"Masque peint");
        Choice(b,"7.mode","Détails créatifs","Auto|Partout|Zone peinte|Proteger la zone peinte",0,"Auto|Partout|Zone peinte|Hors peinture");
        Range(b,"47.feather","Bord doux (px)",2,0,16,.5);
        Note(b,"En Auto, la création couvre toute l’image ou seulement la zone peinte si un masque existe. La réparation utilise le même dessin avec son propre réglage.");
        Heading(b,"Portrait");
        Check(b,"46.protect","Protéger les visages",true);
        Range(b,"46.face_detail","Détails du visage",.8,0,1,.05);
        Range(b,"46.skin_detail","Texture de peau",.5,0,1,.05);
        Note(b,"Réduisez les détails pour privilégier la restauration fidèle.");
        Heading(c,"Génération");
        var sr=Row(c,"Graine");
        seed=new TextBox{Text="42",MaxLength=15};
        var dice=new Button{Content="↻",ToolTip="Nouvelle graine"};
        dice.Click+=(_,_)=>seed.Text=random.Next(1,int.MaxValue).ToString();
        DockPanel.SetDock(dice,Dock.Right);sr.Children.Add(dice);sr.Children.Add(seed);
        Range(c,"22.level","Kandinsky",4,0,8);
        Heading(c,"Tuiles FLUX.2 Klein");
        Range(c,"34.tile","Taille (px)",1024,384,1536,64);
        Range(c,"overlap","Recouvrement (%)",20,0,50);
        Range(c,"43.strength","Correction couleur",1,0,1,.05);
        Range(c,"19.strength","Couleur globale",1,0,1,.05);
        Note(c,"La fractalité ajuste la taille de base de ±25 %. Si la mémoire manque, essayez 768 puis 512 px.");
        Heading(c,"SeedVR2");
        Choice(c,"31.color_correction_method","Couleurs","lab|wavelet|adain|none",0,"LAB|Ondelettes|AdaIN|Aucune");
        Range(c,"23.tile","Taille (px)",2048,512,3072,128);
        Range(c,"23.overlap","Recouvrement",192,0,256,16);
        Range(c,"27.tile_size","Tuile VAE",1024,512,1536,64);
        Range(c,"27.overlap","Bord VAE",128,32,256,32);
        Note(c,"Les tuiles SeedVR2 sont utilisées au-delà de 8 Mpx. La sortie est limitée à 17 Mpx.");
        preset.ItemsSource=new[]{"Personnalisé","Photo équilibrée","Précision · fidèle","Portrait naturel","Photo ancienne","Illustration","Réinvention créative"};
        preset.SelectedIndex=1;
        changing=false;SelectTab(tabMain);
    }
    void Preset(object sender,SelectionChangedEventArgs e){
        if(changing||preset.SelectedIndex<=0)return;
        changing=true;
        foreach(var pair in defaults)set[pair.Key](pair.Value);
        void S(string key,object v)=>set[key](v);
        switch(preset.SelectedIndex){
            case 2:S("9.creativity",-6);S("9.reimagine","Off");break;
            case 3:S("9.creativity",-2);S("9.resemblance",5);S("9.restorer","SeedVR2");S("47.style","Doux");S("46.skin_detail",.3);break;
            case 4:S("8.repair",true);S("8.strength",.7);S("9.creativity",-6);S("9.reimagine","Off");S("9.restorer","SeedVR2");break;
            case 5:S("9.kind","Illustration");S("47.style","Doux");S("9.resemblance",3);break;
            case 6:S("9.creativity",8);S("9.resemblance",-4);S("47.hdr",3);S("47.style","Net");break;
        }
        changing=false;UpdateSize();
    }
    void Reset(object sender,RoutedEventArgs e){if(editing){ResetEdit();return;}preset.SelectedIndex=0;preset.SelectedIndex=1;seed.Text="42";hint.Clear();psd.IsChecked=true;}
    void SelectTab(Button b){
        mainPanel.Visibility=VisibleIf(b==tabMain);fixPanel.Visibility=VisibleIf(b==tabFix);proPanel.Visibility=VisibleIf(b==tabPro);
        foreach(var t in new[]{tabMain,tabFix,tabPro})Mark(t,t==b);
        scroller.ScrollToTop();
    }
    void Tab(object s,RoutedEventArgs e)=>SelectTab((Button)s);
    void UpdateSize(){
        if(original?.Source==null||!read.ContainsKey("9.scale"))return;
        int n=(string)read["9.scale"]()=="x2"?2:4;
        int w=editing?W:Target(W,n),h=editing?H:Target(H,n);
        estimate.Text=$"{w} × {h}  ·  {w*(double)h/1e6:0.#} Mpx";
        estimate.Foreground=(long)w*h>17000000?ColorOf("#FFAB88"):Muted;
    }
    static int Target(int x,int n)=>Math.Max(16,(int)Math.Round(x*n/16.0)*16);
    Dictionary<string,object> Settings(){
        var values=read.ToDictionary(p=>p.Key,p=>p.Value());
        var tile=Convert.ToDouble(values["34.tile"]);
        var f=Convert.ToDouble(values["fractality"]);
        values["34.tile"]=(int)Math.Clamp(64*Math.Round(tile*(1-.025*f)/64),384,1920);
        values.Remove("fractality");
        if(!long.TryParse(seed.Text,NumberStyles.None,CultureInfo.InvariantCulture,out long v))throw new Exception("La graine doit être un nombre positif ou nul.");
        values["9.seed_base"]=v;values["9.hint"]=hint.Text.Trim();values["48.export_psd"]=psd.IsChecked==true;
        values["30.tile_size"]=values["27.tile_size"];values["30.overlap"]=values["27.overlap"];
        return values;
    }
}
