using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Json=System.Collections.Generic.Dictionary<string,object>;

partial class App {
    Preferencias defaults=new Preferencias();
    static string configFile { get{return Path.Combine(Path.GetDirectoryName(settings),"descargas.json");} }
    ComboBox audioType,sourceAudio,rate;
    CheckBox tags,art,album;
    Button audioMode,videoMode,tracks,cut,subSettings;
    bool audio;
    int start,end,delivery;
    List<Pista> entries=new List<Pista>();
    HashSet<int> selected=new HashSet<int>();
    List<string> languages=new List<string>();
    Dictionary<string,string> available=new Dictionary<string,string>();
    static Visibility Visible(bool show){return show?Visibility.Visible:Visibility.Collapsed;}
    static Brush PaintColor(string color){return (Brush)new BrushConverter().ConvertFromString(color);}
    void InitOptions(){
        try {
            if(File.Exists(configFile)){
                var read=new JavaScriptSerializer().Deserialize<Preferencias>(File.ReadAllText(configFile));
                if(read!=null&&read.Valid())defaults=read;
            }
        }catch(Exception){}
        audioType=Find<ComboBox>("AudioType");sourceAudio=Find<ComboBox>("SourceAudio");rate=Find<ComboBox>("Rate");
        tags=Find<CheckBox>("Tags");art=Find<CheckBox>("Art");album=Find<CheckBox>("Album");
        audioMode=Find<Button>("AudioMode");videoMode=Find<Button>("VideoMode");
        tracks=Find<Button>("Tracks");cut=Find<Button>("Cut");subSettings=Find<Button>("SubSettings");
        format.ItemsSource=Preferencias.Videos;
        audioType.ItemsSource=Preferencias.Tipos;
        rate.ItemsSource=Preferencias.Labels(Preferencias.Tasas," kb/s","Automático");
        audioMode.Click+=(s,e)=>{audio=true;RefreshMode();};
        videoMode.Click+=(s,e)=>{audio=false;album.IsChecked=false;RefreshMode();};
        audioType.SelectionChanged+=(s,e)=>RefreshMode();
        album.Click+=(s,e)=>{
            if(album.IsChecked==true){audio=true;tags.IsChecked=art.IsChecked=true;}
            RefreshMode();
        };
        tracks.Click+=(s,e)=>PickTracks();
        cut.Click+=(s,e)=>TrimDialog();
        subSettings.Click+=(s,e)=>PickLanguages();
        Find<Button>("Preferences").Click+=(s,e)=>PreferencesDialog();
    }
    void ResetOptions(){
        entries.Clear();selected.Clear();available.Clear();languages.Clear();
        album.IsChecked=false;start=end=0;
        audio=defaults.Audio;
        format.SelectedIndex=defaults.Video;
        audioType.SelectedIndex=defaults.Tipo;
        rate.SelectedIndex=defaults.Bitrate;
        metadata.IsChecked=defaults.JSON;cover.IsChecked=defaults.Imagen;
        tags.IsChecked=defaults.Etiquetas;art.IsChecked=defaults.Arte;
        sourceAudio.ItemsSource=new[]{new Sonido()};sourceAudio.SelectedIndex=0;
        delivery=defaults.Entrega;
        RefreshMode();
    }
    void PreviewOptions(List<Calidad> resolutions){
        entries=Motor.Tracks(info);
        selected=new HashSet<int>(Enumerable.Range(0,entries.Count));
        if(entries.Count>0){
            quality.ItemsSource=Preferencias.Labels(Preferencias.Alturas,"p","Mejor disponible");
            quality.SelectedIndex=defaults.Alto;
            sourceAudio.ItemsSource=Preferencias.Labels(Preferencias.Limites," kb/s","Máxima disponible");
            sourceAudio.SelectedIndex=defaults.Limite;
            available=LanguageList();
            if(defaults.Subtitulos)languages=defaults.Idiomas.Split(',').ToList();
            if(Motor.Value(info,"thumbnail")=="")info["thumbnail"]="https://i.ytimg.com/vi/"+entries[0].Id+"/hqdefault.jpg";
        }else{
            if(Motor.Value(info,"vcodec")=="none")audio=true;
            int h=Preferencias.Alturas[defaults.Alto],limit=Preferencias.Limites[defaults.Limite];
            quality.ItemsSource=resolutions;
            quality.SelectedIndex=h==0?0:Math.Max(0,resolutions.FindIndex(c=>c.H>0&&(c.W>0?Math.Min(c.W,c.H):c.H)<=h));
            var sounds=Motor.Sounds(info);
            sourceAudio.ItemsSource=sounds;
            sourceAudio.SelectedIndex=limit==0?0:Math.Max(0,sounds.FindIndex(c=>c.Tasa>0 && c.Tasa<=limit));
            available=Motor.Languages(info);
            if(defaults.Subtitulos)languages=Motor.MatchLanguages(defaults.Idiomas.Split(','),available.Keys);
        }
        RefreshMode();
    }
    void RefreshMode(){
        bool list=entries.Count>0;
        foreach(var b in new[]{audioMode,videoMode}){
            bool current=audio==(b==audioMode);
            b.Background=current?(Brush)Window.Resources["lilac"]:PaintColor("#25263D");
            b.Foreground=PaintColor(current?"#1D153B":"#D6D9EF");
        }
        videoMode.IsEnabled=info==null||Motor.Value(info,"vcodec")!="none";
        Find<TextBlock>("SourceLabel").Text=audio?"Audio de origen":"Calidad";
        Find<StackPanel>("SoundSettings").Visibility=Visible(audio);
        Find<DockPanel>("Playlist").Visibility=Visible(list);
        Find<DockPanel>("Conversion").Visibility=Visible(audioType.SelectedIndex>0);
        Find<TextBlock>("Suggested").Visibility=Visible(audioType.SelectedIndex==0);
        quality.Visibility=format.Visibility=Visible(!audio);
        sourceAudio.Visibility=audioType.Visibility=Visible(audio);
        sourceAudio.IsEnabled=sourceAudio.Items.Count>1;
        tags.IsEnabled=album.IsChecked!=true;
        tracks.Content="Pistas   "+selected.Count+" / "+entries.Count;
        cut.IsEnabled=info!=null&&!list;
        cut.Content=list?"Solo individual":end==0?"Recortar":Pedido.Reloj(start)+" – "+Pedido.Reloj(end);
        cut.FontSize=end>0?11:13;
        subSettings.IsEnabled=info!=null&&available.Count>0;
        Find<TextBlock>("SubSummary").Text=info!=null&&available.Count==0?"Sin subtítulos":
            languages.Count==0?"Subtítulos":languages.Count+" subt. · "+(delivery==1?"VTT":delivery==2&&!audio?"Incrustar":"SRT");
        Find<TextBlock>("DownloadText").Text=list?"Descargar "+selected.Count+" pistas":audio?"Descargar audio":"Descargar video";
    }
    Pedido ReadRequest(){
        bool list=entries.Count>0;
        var p=new Pedido{Audio=audio,JSON=metadata.IsChecked==true,Imagen=cover.IsChecked==true,Etiquetas=tags.IsChecked==true,
            Arte=art.IsChecked==true,Album=album.IsChecked==true,Formato=format.SelectedIndex,Tipo=audioType.SelectedIndex,
            Tasa=Preferencias.Tasas[rate.SelectedIndex],Inicio=start,Fin=end,Entrega=audio&&delivery==2?0:delivery,
            Sesion=defaults.Sesion,Cookies=defaults.Cookies,OverrideCookies=sessionCookieFile,
            Idiomas=languages.ToList(),Pistas=selected.OrderBy(i=>i).Select(i=>entries[i]).ToList()};
        if(list){
            if(p.Pistas.Count==0)throw new ArgumentException("Selecciona al menos una pista.");
            int h=Preferencias.Alturas[quality.SelectedIndex],kb=Preferencias.Limites[sourceAudio.SelectedIndex];
            string f="[height<="+h+"]";
            p.Selector=audio?(kb==0?"ba/b":"ba[abr<="+kb+"]/wa/b"):
                (h==0?"bv*+ba/b/bv":"bv*"+f+"+ba/b"+f+"/bv"+f+"/wv+ba/w");
        }else p.Selector=audio?((Sonido)sourceAudio.SelectedItem).Selector:((Calidad)quality.SelectedItem).Selector;
        return p;
    }
    static TextBlock Label(string label){
        return new TextBlock{Text=label,Foreground=PaintColor("#C7C9E1"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,6)};
    }
    static TextBox Entry(string value){
        return new TextBox{Text=value,Background=PaintColor("#121425"),Foreground=Brushes.White,CaretBrush=Brushes.White,
            BorderBrush=PaintColor("#514C73"),Padding=new Thickness(10,8,10,8),VerticalContentAlignment=VerticalAlignment.Center};
    }
    static ComboBox Pick(string[] values,int i){
        return new ComboBox{ItemsSource=values,SelectedIndex=i,Height=38};
    }
    static CheckBox Check(string label,bool value){
        return new CheckBox{Content=label,IsChecked=value,Margin=new Thickness(0,2,12,0)};
    }
    static void Pair(StackPanel body,string left,Control one,string right,Control two){
        var grid=new Grid();
        for(int i=0;i<2;i++){
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            var col=new StackPanel{Margin=i==0?new Thickness(0,0,7,0):new Thickness(7,0,0,0)};
            col.Children.Add(Label(i==0?left:right));col.Children.Add(i==0?one:two);
            Grid.SetColumn(col,i);grid.Children.Add(col);
        }
        body.Children.Add(grid);
    }
    void Dialog(string heading,StackPanel body,Func<string> accept,string ok="Aplicar"){
        var win=new Window{Owner=Window,Title="Rifapru",Icon=Window.Icon,WindowStartupLocation=WindowStartupLocation.CenterOwner,
            ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Width=Math.Min(550,SystemParameters.WorkArea.Width),
            MaxHeight=SystemParameters.WorkArea.Height-20,SizeToContent=SizeToContent.Height,FontFamily=Window.FontFamily,FontSize=14,
            Background=PaintColor("#191B30"),Foreground=Brushes.White};
        win.Resources.MergedDictionaries.Add(Window.Resources);
        var panel=new DockPanel{Margin=new Thickness(24,18,24,20)};
        var header=new TextBlock{Text=heading,FontSize=22,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,8)};
        DockPanel.SetDock(header,Dock.Top);panel.Children.Add(header);
        var footer=new StackPanel();
        DockPanel.SetDock(footer,Dock.Bottom);panel.Children.Add(footer);
        var warning=Label("");warning.Foreground=PaintColor("#FFBABB");warning.Visibility=Visibility.Collapsed;
        footer.Children.Add(warning);
        var actions=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0)};
        var no=new Button{Content="Cancelar",IsCancel=true,Margin=new Thickness(0,0,10,0)};
        var yes=new Button{Content=ok,Style=(Style)Window.Resources["primary"],IsDefault=true};
        yes.Click+=(s,e)=>{
            string issue=accept();
            if(string.IsNullOrEmpty(issue))win.DialogResult=true;
            else{warning.Text=issue;warning.Visibility=Visibility.Visible;}
        };
        actions.Children.Add(no);actions.Children.Add(yes);footer.Children.Add(actions);
        panel.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
        win.Content=panel;win.ShowDialog();
        RefreshMode();
    }
    void TrimDialog(){
        int duration=(int)Math.Ceiling(Motor.Number(info,"duration"));
        var box=new StackPanel();
        box.Children.Add(Label("MM:SS o HH:MM:SS"+(duration>0?"   ·   Duración "+Pedido.Reloj(duration):"")));
        var from=Entry(Pedido.Reloj(start));var to=Entry(end>0?Pedido.Reloj(end):duration>0?Pedido.Reloj(duration):"");
        Pair(box,"Inicio",from,"Fin",to);
        box.Children.Add(Label("El corte se realiza en tu PC tras descargar el archivo. Los subtítulos se ajustan al fragmento."));
        var clear=Check("Guardar el archivo completo",false);box.Children.Add(clear);
        Dialog("Recortar fragmento",box,()=>{
            if(clear.IsChecked==true){start=end=0;return null;}
            int a=Pedido.Tiempo(from.Text),b=Pedido.Tiempo(to.Text);
            if(a<0||b<0)return "Usa MM:SS o HH:MM:SS.";
            if(b<=a)return "El fin debe ser posterior al inicio.";
            if(duration>0&&b>duration)return "El fin supera la duración del archivo.";
            start=a;end=b;return null;
        });
    }
    static Dictionary<string,string> LanguageList(){
        var result=new Dictionary<string,string>();
        foreach(var c in CultureInfo.GetCultures(CultureTypes.NeutralCultures)){
            string k=c.TwoLetterISOLanguageName;
            if(k.Length==2&&k!="iv"&&!result.ContainsKey(k))result[k]=c.DisplayName+" · "+k;
        }
        return result;
    }
    static HashSet<int> Checklist(StackPanel body,string[] labels,IEnumerable<int> initial){
        var choices=new HashSet<int>(initial);
        var list=new StackPanel();
        var bar=new DockPanel{Margin=new Thickness(0,8,0,8)};
        var count=Label("");var all=new Button{Content="Todas",Padding=new Thickness(11,6,11,6)};
        var none=new Button{Content="Ninguna",Margin=new Thickness(8,0,0,0),Padding=new Thickness(11,6,11,6)};
        DockPanel.SetDock(none,Dock.Right);DockPanel.SetDock(all,Dock.Right);
        bar.Children.Add(none);bar.Children.Add(all);bar.Children.Add(count);body.Children.Add(bar);
        var panel=new ScrollViewer{MaxHeight=270,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=list,Background=PaintColor("#131528"),Padding=new Thickness(10)};
        body.Children.Add(panel);
        Action update=()=>count.Text=choices.Count+" de "+labels.Length;
        Action<bool> toggle=on=>{
            choices.Clear();
            for(int i=0;i<labels.Length;i++){
                ((CheckBox)list.Children[i]).IsChecked=on;
                if(on)choices.Add(i);
            }
            update();
        };
        for(int i=0;i<labels.Length;i++){
            int index=i;
            var cb=Check(labels[i],choices.Contains(i));
            cb.Content=new TextBlock{Text=labels[i],TextWrapping=TextWrapping.Wrap,MaxWidth=375};
            cb.Click+=(s,e)=>{if(cb.IsChecked==true)choices.Add(index);else choices.Remove(index);update();};
            list.Children.Add(cb);
        }
        all.Click+=(s,e)=>toggle(true);none.Click+=(s,e)=>toggle(false);
        update();return choices;
    }
    void PickTracks(){
        var body=new StackPanel();
        body.Children.Add(Label("Al guardar como álbum se conserva la posición original de cada pista."));
        var items=Checklist(body,entries.Select(p=>p.ToString()).ToArray(),selected);
        Dialog("Seleccionar pistas",body,()=>{
            if(items.Count==0)return "Selecciona al menos una pista.";
            selected=items;return null;
        });
    }
    void PickLanguages(){
        var box=new StackPanel();
        var types=audio?Preferencias.Salidas.Take(2).ToArray():Preferencias.Salidas;
        var combo=Pick(types,audio&&delivery==2?0:delivery);box.Children.Add(combo);
        box.Children.Add(Label(entries.Count>0?"Se priorizan los subtítulos manuales y, si faltan, se buscan automáticos.":"Elige idiomas. Selecciona Ninguna para quitar los subtítulos."));
        var keys=available.Keys.OrderBy(x=>languages.Contains(x)?0:x.StartsWith("m:")?1:2).ThenBy(x=>available[x]).ToList();
        var items=Checklist(box,keys.Select(x=>available[x]).ToArray(),Enumerable.Range(0,keys.Count).Where(i=>languages.Contains(keys[i])));
        Dialog("Subtítulos",box,()=>{languages=items.Select(i=>keys[i]).ToList();delivery=combo.SelectedIndex;return null;});
    }
    void PreferencesDialog(){
        var p=defaults;
        var body=new StackPanel();
        var verRow=new DockPanel{Margin=new Thickness(0,4,0,2)};
        var checkUpdate=new Button{Content="Buscar actualizaciones",Padding=new Thickness(11,5,11,5),FontSize=12};
        DockPanel.SetDock(checkUpdate,Dock.Right);
        verRow.Children.Add(checkUpdate);
        var ver=Label("Rifapru versión "+Actualizador.CurrentVersion());
        ver.Foreground=PaintColor("#C8B8FF");
        ver.FontWeight=FontWeights.SemiBold;
        ver.Margin=new Thickness(0,0,8,0);
        ver.VerticalAlignment=VerticalAlignment.Center;
        verRow.Children.Add(ver);
        var updateMsg=Label("");
        updateMsg.FontSize=12;
        updateMsg.Margin=new Thickness(0,2,0,4);
        updateMsg.Visibility=Visibility.Collapsed;
        checkUpdate.Click+=async (s,e)=>{
            checkUpdate.IsEnabled=false;
            updateMsg.Foreground=PaintColor("#C7C9E1");
            updateMsg.Text="Buscando actualizaciones en GitHub…";
            updateMsg.Visibility=Visibility.Visible;
            try {
                var rel=await Actualizador.CheckAsync(true);
                if(rel!=null){
                    updateMsg.Text="Nueva versión disponible: "+rel.Version;
                    updateMsg.Foreground=PaintColor("#81E4CB");
                    Actualizador.ShowUpdateDialog(Window,rel,()=>Window.Close());
                }else{
                    updateMsg.Text="Ya tienes la última versión ("+Actualizador.CurrentVersion()+").";
                    updateMsg.Foreground=PaintColor("#81E4CB");
                }
            }catch{
                updateMsg.Text="No se pudo comprobar actualizaciones. Revisa tu conexión.";
                updateMsg.Foreground=PaintColor("#FFBABB");
            }finally{
                checkUpdate.IsEnabled=true;
            }
        };
        body.Children.Add(verRow);
        body.Children.Add(updateMsg);
        body.Children.Add(Label("Valores para nuevos enlaces. Puedes modificarlos en cada vista previa."));
        var mode=Pick(new[]{"Video","Audio"},p.Audio?1:0);
        var type=Pick(Preferencias.Tipos,p.Tipo);
        Pair(body,"Modo preferido",mode,"Formato de audio",type);
        var limit=Pick(Preferencias.Labels(Preferencias.Limites," kb/s","Máxima disponible"),p.Limite);
        var bitrate=Pick(Preferencias.Labels(Preferencias.Tasas," kb/s","Automático"),p.Bitrate);
        Pair(body,"Audio de origen",limit,"Bitrate de conversión",bitrate);
        bitrate.IsEnabled=p.Tipo!=0;type.SelectionChanged+=(s,e)=>bitrate.IsEnabled=type.SelectedIndex>0;
        var height=Pick(Preferencias.Labels(Preferencias.Alturas,"p","Mejor disponible"),p.Alto);
        var video=Pick(Preferencias.Videos,p.Video);Pair(body,"Resolución de video",height,"Formato de video",video);
        var options=new WrapPanel{Margin=new Thickness(0,12,0,0)};
        var t=Check("Título y artista",p.Etiquetas);var a=Check("Carátula",p.Arte);
        var j=Check("JSON",p.JSON);var c=Check("Miniatura",p.Imagen);
        foreach(var cb in new[]{t,a,j,c})options.Children.Add(cb);
        body.Children.Add(options);
        var captions=Check("Descargar subtítulos",p.Subtitulos);body.Children.Add(captions);
        var quickRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,0)};
        var uncheckAll=new Button{Content="Desmarcar todo",Padding=new Thickness(11,6,11,6),Margin=new Thickness(0,0,8,0)};
        var checkAll=new Button{Content="Marcar todo",Padding=new Thickness(11,6,11,6)};
        uncheckAll.Click+=(s,e)=>{foreach(var cb in new[]{t,a,j,c,captions})cb.IsChecked=false;};
        checkAll.Click+=(s,e)=>{foreach(var cb in new[]{t,a,j,c,captions})cb.IsChecked=true;};
        quickRow.Children.Add(uncheckAll);quickRow.Children.Add(checkAll);
        body.Children.Add(quickRow);
        body.Children.Add(Label("Estas casillas quedarán así cada vez que abras Rifapru o pegues un enlace nuevo. Puedes cambiarlas en cada descarga."));
        var languagesBox=Entry(p.Idiomas);var subFormat=Pick(Preferencias.Salidas,p.Entrega);
        Pair(body,"Idiomas (es, en, pt…)",languagesBox,"Subtítulos",subFormat);
        body.Children.Add(Label("Si eliges incrustar y descargas audio, los subtítulos se guardan en SRT."));
        var sesion=Pick(Preferencias.Sesiones,p.Sesion);
        var cookiesBox=Entry(p.Cookies??"");
        cookiesBox.IsEnabled=p.Sesion==6;
        sesion.SelectionChanged+=(s,e)=>cookiesBox.IsEnabled=sesion.SelectedIndex==6;
        Pair(body,"Sesión / cookies",sesion,"Archivo cookies.txt",cookiesBox);
        body.Children.Add(Label("La sesión integrada de Rifapru guarda tu inicio de sesión para descargar videos con restricción de edad sin volver a iniciar sesión."));
        Dialog("Preferencias",body,()=>{
            var draft=new Preferencias{Audio=mode.SelectedIndex==1,Tipo=type.SelectedIndex,Limite=limit.SelectedIndex,Bitrate=bitrate.SelectedIndex,
                Alto=height.SelectedIndex,Video=video.SelectedIndex,Etiquetas=t.IsChecked==true,Arte=a.IsChecked==true,
                JSON=j.IsChecked==true,Imagen=c.IsChecked==true,Subtitulos=captions.IsChecked==true,Entrega=subFormat.SelectedIndex,
                Idiomas=Regex.Replace(languagesBox.Text,@"\s+",""),
                Sesion=sesion.SelectedIndex,Cookies=cookiesBox.Text.Trim()};
            if(!draft.Valid())return "Escribe códigos de idioma separados por comas, por ejemplo es,en.";
            if(draft.Sesion==6 && (draft.Cookies.Length==0 || !File.Exists(draft.Cookies)))
                return "Indica la ruta a un archivo cookies.txt existente.";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(configFile));
                File.WriteAllText(configFile,new JavaScriptSerializer().Serialize(draft));
            }catch(Exception ex){return "No se pudo guardar. "+ex.Message;}
            defaults=draft;if(info==null)ResetOptions();
            return null;
        },"Guardar");
    }
}
