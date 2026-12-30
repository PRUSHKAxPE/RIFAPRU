using System;
using System.Collections.Generic;
using System.Threading;
using Json=System.Collections.Generic.Dictionary<string,object>;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
class Prueba {
    static string folder;
    static async Task Server(TcpListener listener) {
        while (true) {
            using (var client=await listener.AcceptTcpClientAsync().ConfigureAwait(false))
            using (var stream=client.GetStream())
            using (var reader=new StreamReader(stream)) {
                try {
                    string line=reader.ReadLine();
                    if (line==null) continue;
                    string name=line.Split(' ')[1].TrimStart('/');
                    if (!new[]{"demo.m3u8","360.m3u8","alta.m3u8","3600.ts","alta0.ts","audio.m3u8","audio0.ts","audio1.ts"}.Contains(name)) continue;
                    while(!string.IsNullOrEmpty(reader.ReadLine())) {}
                    byte[] bytes=File.ReadAllBytes(Path.Combine(folder,name));
                    string type=name.EndsWith(".ts")?"video/MP2T":"application/vnd.apple.mpegurl";
                    byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: "+type+"\r\nContent-Length: "+bytes.Length+"\r\nConnection: close\r\n\r\n");
                    stream.Write(head,0,head.Length);
                    if(line.StartsWith("GET")) stream.Write(bytes,0,bytes.Length);
                } catch(IOException) {}
            }
        }
    }
    static void Capture(Window win,string path,int width=1164,int height=747) {
        var view=(FrameworkElement)win.Content;
        var size=new Size(width,height);
        view.Width=width;
        view.Height=height;
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.UpdateLayout();
        view.Measure(size); view.Arrange(new Rect(size)); view.UpdateLayout();
        var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()) {
            dc.DrawRectangle(win.Background,null,new Rect(size));
            var brush=new VisualBrush(view) { ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect(size) };
            dc.DrawRectangle(brush,null,new Rect(size));
        }
        bitmap.Render(visual);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using(var f=File.Create(path)) encoder.Save(f);
    }
    [STAThread]
    public static int Main(string[] args) {
        if(args.Length>0 && args[0]=="--pantalla") return ProbarPantalla();
        if(args.Length>1 && args[0]=="--visor") return ProbarVisor(args[1]);
        if(args.Length==1 && args[0]=="--youtube"){
            var list=Motor.Analyze("https://www.youtube.com/playlist?list=PLsyeobzWxl7poL9JTVyndKe62ieoN-MZ3",CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine("Pistas "+Motor.Tracks(list).Count);
            var media=Motor.Analyze("https://youtu.be/jNQXAC9IVRw",CancellationToken.None).GetAwaiter().GetResult();
            Console.WriteLine("Subtítulos "+Motor.Languages(media).Count);
            foreach(var f in Motor.Sounds(media))Console.WriteLine(f.Label);
            return Motor.Tracks(list).Count>1 && Motor.Sounds(media).Count>1?0:1;
        }
        const string key="1234567890123456789";
        const string post="https://x.com/prueba/status/"+key;
        const string poster="https://pbs.twimg.com/ext_tw_video_thumb/"+key+"/pu/img/prueba.jpg";
        const string video="https://video.twimg.com/ext_tw_video/"+key+"/pu/pl/video.m3u8?tag=1";
        const string mp4Video="https://video.twimg.com/ext_tw_video/"+key+"/pu/vid/avc1/1280x720/video.mp4?tag=1";
        const string tweetVideo="https://video.twimg.com/tweet_video/"+key+"/pu/vid/video.mp4";
        if(Motor.XPost("https://mobile.twitter.com/prueba/status/"+key+"?s=20")!=post ||
           Motor.XPost("https://fxtwitter.com/prueba/status/"+key)!=post ||
           Motor.XPost("https://vxtwitter.com/prueba/status/"+key)!=post ||
           Motor.XPost("https://fixupx.com/prueba/status/"+key)!=post ||
           Motor.XPost(post+"/video/2?s=3")!=post+"/video/2" ||
           Motor.XPost("https://x.com.example.org/prueba/status/"+key)!=null ||
           VisorX.SelectVideo(new [] {video.Replace(key,"999999999"),video.Replace("pl/","pl/avc1/"),video},poster,"blob:https://x.com/123")!=video ||
           VisorX.SelectVideo(new [] {video,mp4Video},poster,"blob:https://x.com/123")!=mp4Video ||
           VisorX.SelectVideo(new [] {tweetVideo},"",tweetVideo)!=tweetVideo ||
           VisorX.SelectVideo(new [] {video.Replace("video.twimg.com","video.twimg.com.example.org")},poster,"")!=null ||
           VisorX.SelectVideo(new [] {video},poster.Replace(key,"1111111"),"")!=null) throw new Exception("Error de selección en X");
        if(Motor.DomainKey("https://mobile.twitter.com/user/status/1")!="x.com" ||
           Motor.DomainKey("https://fxtwitter.com/user/status/1")!="x.com" ||
           Motor.DomainKey("https://youtu.be/jNQXAC9IVRw")!="youtube.com" ||
           Motor.DomainKey("https://www.reddit.com/r/aww/comments/1")!="reddit.com") throw new Exception("Error en DomainKey");
        if(new Calidad{MaxHeight=1080}.Selector!="b[protocol^=http][height>=1080]/bv*+ba/b/bv" ||
           new Calidad{W=1280,H=720}.Selector!="b[protocol^=http][width=1280][height=720]/bv[width=1280][height=720]+ba/b[width=1280][height=720]/bv[width=1280][height=720]")
           throw new Exception("Error en Selector");
        Console.WriteLine("OK: filtros de enlaces, DomainKey, Selector y video de X (prioridad MP4)");
        folder=args[0];
        Console.WriteLine(folder);
        int rc=1;
        var listener=new TcpListener(IPAddress.Loopback,0);
        listener.Start();
        var server=Server(listener);
        var wpf=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        wpf.Startup+=async (s,e)=>{
            try {
                var app=new App();
                var win=app.Window;
                var logo=(System.Windows.Controls.Image)win.FindName("BrandLogo");
                if(win.Title!="Rifapru" || ((TextBlock)win.FindName("BrandName")).Text!="Rifapru" ||
                    win.Icon==null || logo.Source==null || ((BitmapSource)logo.Source).PixelWidth!=256)
                    throw new Exception("Nombre o logotipo de Rifapru incorrecto");
                Console.WriteLine("OK: Rifapru, logotipo e icono de ventana");
                var notice=(DockPanel)win.FindName("Notice");
                if(notice.Visibility!=Visibility.Collapsed) throw new Exception("Aviso inesperado al iniciar");
                await app.Work(false);
                if(notice.Visibility!=Visibility.Visible) throw new Exception("Falta el mensaje de enlace inválido");
                ((TextBox)win.FindName("Link")).Text="https://example.org";
                ((TextBox)win.FindName("Link")).Clear();
                if(notice.Visibility!=Visibility.Collapsed) throw new Exception("Aviso inesperado al borrar el enlace");
                foreach (var shape in new [] {new Size(1920,1080),new Size(460,740),new Size(1280,630),new Size(850,680)}) {
                    Capture(win,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pruebas","vista"+shape.Width+".png"),(int)shape.Width,(int)shape.Height);
                }
                Capture(win,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pruebas","inicio.png"));
                app.SetMotion(true,false);
                app.FollowPointer(new Point(880,125));
                var glow=(FrameworkElement)win.FindName("Glow");
                for(int tick=0; tick<40 && glow.Opacity<.93;tick++) await Task.Delay(50);
                Console.WriteLine("Fondo: opacidad {0}, x {1}, ancho {2}",glow.Opacity,((TranslateTransform)glow.RenderTransform).X,((Grid)win.Content).ActualWidth);
                if(glow.Opacity<.5 || Math.Abs(((TranslateTransform)glow.RenderTransform).X-490)>2) throw new Exception("El fondo no sigue al puntero");
                Capture(win,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pruebas","fondo.png"));
                app.SetMotion(false,false);
                if(glow.Opacity!=0) throw new Exception("El fondo sigue activo");
                Console.WriteLine("OK: fondo interactivo y modo estático");
                var quality=(ComboBox)win.FindName("Quality");
                var status=(TextBlock)win.FindName("Status");
                var detail=typeof(App).GetField("error",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic);
                ((TextBlock)win.FindName("Folder")).Text=folder;
                ((TextBox)win.FindName("Link")).Text="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/demo.m3u8";
                await app.Work(false);
                Console.WriteLine(status.Text+" "+detail.GetValue(app));
                foreach (var item in quality.Items) Console.WriteLine(item);
                if(quality.Items.Count!=3) throw new Exception("Error de análisis");
                quality.SelectedIndex=2;
                ((ComboBox)win.FindName("Format")).SelectedIndex=1;
                Capture(win,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pruebas","interfaz.png"));
                await app.Work(true);
                Console.WriteLine(status.Text+" "+detail.GetValue(app));
                var results=Directory.GetFiles(folder,"*.mp4");
                if (results.Length!=1 || !File.Exists(Path.ChangeExtension(results[0],".json"))) throw new Exception("No hay video o JSON");
                Console.WriteLine(File.ReadAllText(Path.ChangeExtension(results[0],".json")));
                quality.SelectedIndex=0;
                ((ComboBox)win.FindName("Format")).SelectedIndex=0;
                string demo=((TextBox)win.FindName("Link")).Text;
                ((TextBox)win.FindName("Link")).Text=post+"?s=20";
                await app.Work(false,demo);
                if(quality.Items.Count!=3 || !((Button)win.FindName("Download")).IsEnabled) throw new Exception("Fallo tras elegir video de X");
                await app.Work(true);
                Console.WriteLine(status.Text+" "+detail.GetValue(app));
                if(Directory.GetFiles(folder,"*.mp4").Length!=2 || Directory.GetFiles(folder,"*.json").Length!=2) throw new Exception("Error de descarga automática");
                var meta=File.ReadAllText(Directory.GetFiles(folder,"X *.json").Single());
                if(!meta.Contains(post) || meta.Contains("127.0.0.1")) throw new Exception("Origen incorrecto en JSON");
                ((TextBox)win.FindName("Link")).Text=demo;
                await app.Work(false);
                ((Button)win.FindName("AudioMode")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ((ComboBox)win.FindName("AudioType")).SelectedIndex=0;
                Capture(win,Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pruebas","audio.png"));
                ((ComboBox)win.FindName("AudioType")).SelectedIndex=1;
                ((ComboBox)win.FindName("Rate")).SelectedIndex=3;
                await app.Work(true);
                Console.WriteLine(status.Text+" "+detail.GetValue(app));
                if(Directory.GetFiles(folder,"*.mp3").Length!=1)throw new Exception("Falta el MP3");
                if(Pedido.Tiempo("12:54")!=774||Pedido.Tiempo("01:00:02")!=3602||Pedido.Tiempo("20:60")!=-1)throw new Exception("Validación de tiempos");
                var data=new Json{{"title","Uno = #1"},{"artist","Prueba"}};
                for(int i=0;i<6;i++){
                    var dir=Directory.CreateDirectory(Path.Combine(folder,"media"+i)).FullName;
                    File.Copy(Path.Combine(folder,"silencio.opus"),Path.Combine(dir,"source.opus"));
                    File.Copy(Path.Combine(folder,"imagen.jpg"),Path.Combine(dir,"source.jpg"));
                    File.Copy(results[0],Path.Combine(dir,"source.mp4"));
                    File.WriteAllText(Path.Combine(dir,"source.es.vtt"),"WEBVTT\n\n00:00:00.500 --> 00:00:01.500\nHola\n\n");
                    var req=new Pedido{Audio=i<4,Tipo=i%4,Arte=true,Etiquetas=true,Album=true,Inicio=1,Fin=2,
                        Entrega=i>=4?2:i%2,Formato=i==4?1:2,Idiomas=new List<string>{"m:es"}};
                    var notes=new List<string>();
                    var actual=new Json();
                    string output=Motor.ProcessMedia(dir,i<4?"source.opus":"source.mp4",data,actual,req,"Álbum de prueba",4,notes,CancellationToken.None);
                    Console.WriteLine("Salida "+output+" "+string.Join(",",notes));
                    if(notes.Count>0||!File.Exists(Path.Combine(dir,output)))throw new Exception("Falló "+output);
                }
                rc=0;
            } catch(Exception ex) { Console.WriteLine(ex.ToString()); }
            finally { wpf.Shutdown(); }
        };
        wpf.Run();
        listener.Stop();
        GC.KeepAlive(server);
        return rc;
    }
    static int ProbarPantalla() {
        int result=1;
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        app.Startup+=async (s,e)=>{
            try {
                var ui=new App();
                var win=ui.Window;
                win.Opacity=0;win.ShowActivated=false;win.ShowInTaskbar=false;win.Show();
                var full=(Button)win.FindName("Full");
                var root=(Grid)win.Content;
                var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(win).Handle);
                foreach(var mode in new[]{WindowState.Normal,WindowState.Maximized}) {
                    win.WindowState=mode;await Task.Delay(280);
                    double w=root.ActualWidth,h=root.ActualHeight;
                    Console.WriteLine("{0}: {1} x {2}",mode,w,h);
                    full.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(340);
                    var pixels=PresentationSource.FromVisual(win).CompositionTarget.TransformToDevice.Transform(new Vector(root.ActualWidth,root.ActualHeight));
                    Console.WriteLine("F11: {0} x {1}, monitor {2}",pixels.X,pixels.Y,screen.Bounds);
                    if(Math.Abs(pixels.X-screen.Bounds.Width)>2 || Math.Abs(pixels.Y-screen.Bounds.Height)>2) throw new Exception("No cubre la pantalla");
                    full.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));await Task.Delay(300);
                    if(win.WindowState!=mode || Math.Abs(root.ActualWidth-w)>2 || Math.Abs(root.ActualHeight-h)>2) throw new Exception("No se restauró el tamaño de la ventana");
                }
                Console.WriteLine("Pantalla completa y restauración correctas");
                win.Close();result=0;
            } catch(Exception ex) {Console.WriteLine(ex);}
            finally {app.Shutdown();}
        };
        app.Run();return result;
    }
    static int ProbarVisor(string post) {
        int result=1;
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        app.Startup+=async (s,e)=>{
            try {
                var visor=new VisorX(null,post){ShowInTaskbar=false,ShowActivated=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual,Left=-3000};
                var web=((DockPanel)visor.Content).Children.OfType<Microsoft.Web.WebView2.Wpf.WebView2>().Single();
                var label=((DockPanel)visor.Content).Children.OfType<DockPanel>().Single().Children.OfType<TextBlock>().Single();
                visor.Show();
                for(int n=0;n<90;n++) {
                    await Task.Delay(300);
                    if(label.Text.StartsWith("No se pudo")) break;
                    if(web.CoreWebView2!=null && !label.Text.StartsWith("Abriendo") && !label.Text.StartsWith("Cargando")) break;
                }
                Console.WriteLine(label.Text);
                if(web.CoreWebView2==null) throw new Exception("No se inicializó WebView2");
                if(web.CoreWebView2.Profile.IsInPrivateModeEnabled) throw new Exception("Se esperaba perfil persistente de Rifapru");
                Console.WriteLine("Perfil persistente confirmado. Host: "+new Uri(web.CoreWebView2.Source).Host);
                if(!label.Text.Contains("x.com")) throw new Exception("Navegación no completada");
                visor.Close();
                await Task.Delay(500);
                Console.WriteLine("Visor cerrado limpiamente sin congelamiento");
                result=0;
            } catch(Exception ex) { Console.WriteLine(ex); }
            finally { app.Shutdown(); }
        };
        app.Run();
        return result;
    }
}
