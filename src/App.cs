using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;
using Json=System.Collections.Generic.Dictionary<string,object>;

[assembly: AssemblyTitle("Rifapru")]
[assembly: AssemblyProduct("Rifapru")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
[assembly: AssemblyDescription("Descargador de audio y video para Windows")]

partial class App {
    public readonly Window Window;
    readonly TextBox link;
    readonly Button analyze,download,paste,browse,cancel,details,useX;
    readonly TextBlock title,site,byline,folder,status;
    readonly ComboBox quality,format;
    readonly CheckBox metadata,cover;
    readonly ProgressBar progress;
    readonly Border preview;
    Json info;
    string error, mediaUrl, sessionCookieFile;
    bool offerX;
    VisorX activeVisor;
    CancellationTokenSource active;
    static readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rifapru","carpeta.txt");
    static readonly HttpClient http=new HttpClient {Timeout=TimeSpan.FromSeconds(9),MaxResponseContentBufferSize=6000000};
    T Find<T>(string name) where T:class { return (T)Window.FindName(name); }

    // Reutiliza las preferencias anteriores hasta guardar una elección nueva.
    static string PreferencePath(string fileName) {
        string current=Path.Combine(Path.GetDirectoryName(settings),fileName);
        if(File.Exists(current)) return current;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Save Videos",fileName);
    }

    [STAThread]
    public static void Main() {
        try {
            var app=new Application();
            var ui=new App();
            app.Run(ui.Window);
        } catch (Exception e) { MessageBox.Show(e.GetBaseException().Message,"Rifapru",MessageBoxButton.OK,MessageBoxImage.Error); }
    }

    public App() {
        using(var xml=Assembly.GetExecutingAssembly().GetManifestResourceStream("Ventana.xaml"))
            Window=(Window)XamlReader.Load(xml);
        using (var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Rifapru.ico")) {
            var logo=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad)
                .Frames.OrderByDescending(f=>f.PixelWidth).First();
            Window.Icon=logo;
            Find<Image>("BrandLogo").Source=logo;
        }
        Window.Height=Math.Min(Window.Height,SystemParameters.WorkArea.Height);
        Window.Width=Math.Min(Window.Width,SystemParameters.WorkArea.Width);
        link=Find<TextBox>("Link");
        analyze=Find<Button>("Analyze"); paste=Find<Button>("Paste"); browse=Find<Button>("Browse");
        download=Find<Button>("Download"); cancel=Find<Button>("Cancel"); details=Find<Button>("Details");
        useX=Find<Button>("UseX");
        title=Find<TextBlock>("VideoTitle"); site=Find<TextBlock>("Site"); byline=Find<TextBlock>("Byline");
        folder=Find<TextBlock>("Folder"); status=Find<TextBlock>("Status"); progress=Find<ProgressBar>("Progress");
        preview=Find<Border>("Preview"); quality=Find<ComboBox>("Quality"); format=Find<ComboBox>("Format");
        metadata=Find<CheckBox>("Metadata"); cover=Find<CheckBox>("Cover");
        folder.Text=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),"Rifapru");
        try {
            string savedPath=PreferencePath("carpeta.txt");
            if (File.Exists(savedPath)) {
                var saved=File.ReadAllText(savedPath);
                if(Directory.Exists(saved)) folder.Text=saved;
            }
        } catch {}
        folder.ToolTip=folder.Text;
        InitOptions();
        InitDesign();
        Reset();
        Window.Loaded+=(s,e)=>{ link.Focus(); CheckUpdatesInBackground(); };
        link.TextChanged+=(s,e)=>Reset();
        paste.Click+=(s,e)=>{
            try {
                string t=Clipboard.GetText().Trim();
                if(t.Length==0) { Message("Copia primero un enlace al portapapeles.",true); return; }
                link.Text=t; link.Focus(); link.SelectAll();
            } catch { Message("No se pudo leer el portapapeles. Pega el enlace con Ctrl + V.",true); }
        };
        analyze.Click+=async (s,e)=>await Work(false);
        useX.Click+=(s,e)=>{
            try {
                if (activeVisor != null) {
                    if (activeVisor.WindowState == WindowState.Minimized) activeVisor.WindowState = WindowState.Normal;
                    activeVisor.Activate();
                    return;
                }
                var visor = new VisorX(Window, link.Text.Trim(), OnVisorPicked);
                activeVisor = visor;
                visor.Closed += (s2, e2) => { if (activeVisor == visor) activeVisor = null; };
                visor.Show();
            } catch(Exception ex) { Message("No se pudo abrir el visor de sesión. Verifica que la carpeta motor esté junto al programa.",true,ex.GetBaseException().Message); }
        };
        download.Click+=async (s,e)=>await Work(true);
        cancel.Click+=(s,e)=>Cancel();
        browse.Click+=(s,e)=>{
            using (var f=new Forms.FolderBrowserDialog {Description="Selecciona dónde guardar los videos",SelectedPath=folder.Text}) {
                if(f.ShowDialog()!=Forms.DialogResult.OK) return;
                folder.Text=f.SelectedPath;
                folder.ToolTip=folder.Text;
                try {
                    Directory.CreateDirectory(Path.GetDirectoryName(settings));
                    File.WriteAllText(settings,folder.Text);
                } catch { Message("La carpeta se usará solo en esta sesión.",true); }
            }
        };
        Find<Button>("Open").Click+=(s,e)=>{
            try {
                Directory.CreateDirectory(folder.Text);
                Process.Start(new ProcessStartInfo(folder.Text){UseShellExecute=true});
            } catch(Exception ex) { Fail(ex); }
        };
        details.Click+=(s,e)=>MessageBox.Show(Window,error,"Detalles de la operación",MessageBoxButton.OK,MessageBoxImage.Information);
        Window.Closing+=(s,e)=>{
            if(activeVisor!=null) { try { activeVisor.Close(); } catch {} }
            if(active==null) return;
            e.Cancel=true;
            if(cancel.IsEnabled && MessageBox.Show(Window,"¿Cancelar la operación y cerrar Rifapru?","Rifapru",
                MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes) {
                closeAfterCancel=true;
                Cancel();
            }
        };
    }
    bool closeAfterCancel;
    async void CheckUpdatesInBackground() {
        try {
            await Task.Delay(2000);
            var rel = await Actualizador.CheckAsync(false);
            if (rel != null && Window.IsLoaded)
                Actualizador.ShowUpdateDialog(Window, rel, () => Window.Close());
        } catch {}
    }
    void Cancel() {
        var c=active;
        if(c==null) return;
        cancel.IsEnabled=false;
        Message("Cancelando…");
        Task.Run(()=>{try {c.Cancel();} catch(ObjectDisposedException) {}});
    }
    void Reset() {
        offerX=false; mediaUrl=null; sessionCookieFile=null;
        useX.Content="Abrir en X";
        info=null;
        preview.Background=null;
        title.Text="Tu vista previa aparecerá aquí";
        title.ToolTip=null;
        byline.Text="YouTube, Instagram, Facebook, X y más sitios";
        site.Text="Vista previa";
        Find<Button>("Clear").Visibility=link.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
        Find<TextBlock>("Hint").Visibility=link.Text.Length==0 ? Visibility.Visible : Visibility.Collapsed;
        quality.ItemsSource=new [] {new Calidad()}; quality.SelectedIndex=0;
        ResetOptions();
        progress.Value=0;
        Busy(false);
        Message(string.Empty);
    }
    void Busy(bool busy) {
        foreach(Control item in new Control[] {link,paste,browse,analyze,Find<Button>("Preferences")}) item.IsEnabled=!busy;
        Find<Button>("Clear").IsEnabled=!busy;
        Find<Border>("Settings").IsEnabled=!busy;
        quality.IsEnabled=!busy && quality.Items.Count>1;
        download.IsEnabled=!busy && info!=null;
        cancel.IsEnabled=busy;
        download.Visibility=busy || offerX ? Visibility.Collapsed : Visibility.Visible;
        useX.Visibility=!busy && offerX ? Visibility.Visible : Visibility.Collapsed;
        cancel.Visibility=busy? Visibility.Visible : Visibility.Collapsed;
        progress.IsIndeterminate=busy;
    }
    void Message(string text,bool warning=false,string more=null) {
        Find<DockPanel>("Notice").Visibility=string.IsNullOrEmpty(text)?Visibility.Collapsed:Visibility.Visible;
        status.Text=text;
        bool done=progress.Value==100 && !warning;
        status.Foreground=new SolidColorBrush(warning ? Color.FromRgb(255,163,170) : done?Color.FromRgb(122,234,202):Color.FromRgb(180,185,213));
        Find<TextBlock>("StatusIcon").Text=warning?"!":done?"✓":"i";
        error=more;
        details.Visibility=string.IsNullOrEmpty(error)?Visibility.Collapsed:Visibility.Visible;
    }
    void Fail(Exception ex) {
        var raw=ex.Message;
        var t=raw.ToLowerInvariant();
        string m="No se pudo procesar el enlace. Revisa el enlace y la conexión.";
        if(ex is ArgumentException || ex is FileNotFoundException) m=raw;
        else if(ex is IOException || ex is UnauthorizedAccessException) m="Revisa la carpeta de destino y el espacio disponible.";
        else if(Motor.IsCookieDbError(raw))
            m="El navegador bloqueó el acceso a sus cookies. Cierra ese navegador o usa «Sesión de Rifapru» en Preferencias.";
        else if(t.Contains("drm")) m="Este contenido está protegido por DRM.";
        else if(Motor.IsAuthOrAgeError(raw))
            m="El sitio pide iniciar sesión o restringe el contenido por edad. Inicia sesión en el visor integrado o ajusta cookies en Preferencias.";
        else if(t.Contains("unsupported url")) m="Enlace incompatible. Prueba con la página del video individual.";
        else if(t.Contains("video is unavailable") || t.Contains("video unavailable")) m="El sitio indica que este video no está disponible.";
        else if(t.Contains("requested format")) m="Esa calidad ya no está disponible. Vuelve a analizar el enlace.";
        else if(t.Contains("ffmpeg") || t.Contains("postprocessing")) m="FFmpeg no pudo convertir o recortar el archivo. Revisa el formato y los tiempos.";
        else if(t.Contains("subtitle")) m="No se pudo obtener el subtítulo. Prueba con otro idioma.";
        else if(t.Contains("403") || t.Contains("429")) m="El sitio ha rechazado la solicitud. Inténtalo más tarde.";
        Message(m,true,m==raw?null:raw);
    }
    async void ShowThumbnailInBackground(Json current) {
        try {
            Uri url;
            if(!Uri.TryCreate(Motor.Value(current,"thumbnail"),UriKind.Absolute,out url) || url.Scheme!="https") return;
            byte[] bytes=await http.GetByteArrayAsync(url);
            if(info!=current) return;
            using(var stream=new MemoryStream(bytes)) {
                var image=new BitmapImage();
                image.BeginInit(); image.CacheOption=BitmapCacheOption.OnLoad; image.DecodePixelWidth=1280;
                image.StreamSource=stream; image.EndInit(); image.Freeze();
                preview.Background=new ImageBrush(image){Stretch=Stretch.UniformToFill};
            }
        } catch {}
    }
    async void OnVisorPicked(VisorX visor) {
        try {
            if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
            Window.Activate();
            if (visor.CookieFile != null)
                await Work(false, null, visor.Poster, visor.CookieFile, visor.Selected);
            else if (visor.Selected != null)
                await Work(false, visor.Selected, visor.Poster, null, null);
        } catch (Exception ex) { Fail(ex); }
    }
    public async Task Work(bool save,string selected=null,string poster=null,string cookieFile=null,string fallbackMedia=null) {
        if(active!=null || (save && info==null)) return;
        string url=link.Text.Trim();
        if (!Motor.Valid(url)) { Message("Pega un enlace completo que empiece por https:// o http://.",true); link.Focus(); return; }
        var post=Motor.XPost(url);
        if(!save && info!=null) Reset();
        string effectiveCookies = cookieFile ?? sessionCookieFile;
        var job=new CancellationTokenSource();
        active=job; progress.Value=0; Busy(true);
        try {
            if (!save) {
                Message("Consultando formatos, pistas y subtítulos…");
                var reporter = new Progress<string>(msg=>{
                    if(job==active && cancel.IsEnabled) Message(msg);
                });
                string usedSelected = selected;
                InvalidOperationException analyzeErr = null;
                try {
                    info=await Motor.Analyze(selected??url,job.Token,reporter,defaults.Sesion,defaults.Cookies,effectiveCookies);
                } catch (InvalidOperationException firstEx) {
                    if (post != null && selected == null && !string.IsNullOrEmpty(fallbackMedia)) {
                        analyzeErr = firstEx;
                    } else throw;
                }
                if (analyzeErr != null) {
                    Message("Probando la fuente de video detectada en X…");
                    info=await Motor.Analyze(fallbackMedia,job.Token,reporter,defaults.Sesion,defaults.Cookies,effectiveCookies);
                    usedSelected=fallbackMedia;
                }
                sessionCookieFile = effectiveCookies;
                if(usedSelected!=null && post!=null) {
                    mediaUrl=usedSelected;
                    info["title"]="Video de X · "+post.Split(new [] {"/status/"},StringSplitOptions.None)[1].Split('/')[0];
                    if(poster!=null) info["thumbnail"]=poster;
                }
                string name=Motor.Value(info,"title");
                title.Text=string.IsNullOrWhiteSpace(name)?"Video sin título":name;
                title.ToolTip=title.Text;
                site.Text=new Uri(url).Host.ToUpperInvariant();
                string author=Motor.Value(info,"uploader");
                if(author=="") author=Motor.Value(info,"channel");
                var fields=new List<string>();
                if(author!="") fields.Add(author);
                string duration=Motor.Value(info,"duration_string");
                if(duration!="") fields.Add(duration.Contains(":") ? duration : duration+" s");
                var choices=Motor.Choices(info);
                PreviewOptions(choices);
                if(entries.Count>0)fields.Insert(0,entries.Count+" pistas");
                if(choices.Count>1) fields.Add(choices.Count==2?"1 resolución":(choices.Count-1)+" resoluciones");
                byline.Text=fields.Count==0?"Video disponible":string.Join("   ·   ",fields);
                Message(entries.Count>0?"Selecciona las pistas o guarda la lista como álbum.":"Revisa las opciones y confirma la descarga.");
                ShowThumbnailInBackground(info);
            } else {
                var request=ReadRequest();
                string prefix="";
                Message("Preparando la descarga…");
                var report=new Progress<string>(line=>{
                    if(active!=job || !cancel.IsEnabled) return;
                    var parts=line.Split('|');
                    if(parts[0]=="ITEM"){prefix=parts[1]+"   ·   ";progress.IsIndeterminate=true;Message(prefix+"Preparando pista…");return;}
                    if(parts.Length<4) {progress.IsIndeterminate=true; Message(prefix+"Preparando el archivo final…"); return;}
                    double pct;
                    if(double.TryParse(parts[1].Trim().TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out pct)) {
                        progress.IsIndeterminate=false;
                        progress.Value=Math.Max(0,Math.Min(pct,100));
                    }
                    var msg="Descargando   "+parts[1].Trim();
                    if(parts[2].Trim()!="NA" && !parts[2].Contains("Unknown")) msg+="   ·   "+parts[2].Trim();
                    if(parts[3].Trim()!="NA" && !parts[3].Contains("Unknown")) msg+="   ·   Quedan "+parts[3].Trim();
                    Message(prefix+msg);
                });
                var result=await Motor.Save(mediaUrl??url,folder.Text,request,info,report,job.Token,mediaUrl!=null?post:null);
                progress.Value=100;
                Message((entries.Count>0?"":audio?"Audio guardado. ":"Video guardado. ")+result.Note.Trim(),false,result.FilePath);
            }
        } catch(OperationCanceledException) { progress.Value=0; Message(save?"Descarga cancelada. Se conservan los archivos terminados.":"Análisis cancelado."); }
          catch(Exception ex) {
            progress.Value=0;
            bool isDrm = ex.Message.ToLowerInvariant().Contains("drm");
            if(post!=null && ex is InvalidOperationException && !isDrm && (!save || mediaUrl!=null || ex.Message.Contains("[twitter]") || Motor.IsAuthOrAgeError(ex.Message))) {
                offerX=true; info=null;
                useX.Content="Abrir en X";
                title.Text="Video de X";
                site.Text="X.COM";
                byline.Text="Inicia sesión una vez en el visor integrado para descargar videos +18.";
                Message(selected!=null || mediaUrl!=null
                    ? "No se pudo usar esa fuente de video. Prueba a seleccionarla otra vez en X."
                    : "X restringió este video (posible restricción de edad o sesión). Pulsa «Abrir en X» para iniciar sesión.",true,ex.Message);
            } else if(post==null && ex is InvalidOperationException && !isDrm && Motor.IsAuthOrAgeError(ex.Message) && !Motor.IsCookieDbError(ex.Message)) {
                offerX=true; info=null;
                useX.Content="Iniciar sesión en el sitio";
                title.Text="Contenido con sesión";
                site.Text=new Uri(url).Host.ToUpperInvariant();
                byline.Text="Requiere iniciar sesión o confirmar edad en el sitio.";
                Message("El sitio pide iniciar sesión o restringe el contenido por edad. Inicia sesión una vez en Rifapru o elige tu navegador en Preferencias.",true,ex.Message);
            } else {if(!save)info=null; Fail(ex);}
          }
        finally {
            active=null; job.Dispose(); Busy(false);
            if(closeAfterCancel) Window.Close();
        }
    }
}
