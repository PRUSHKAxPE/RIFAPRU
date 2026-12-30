using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Path=System.IO.Path;

partial class App {
    bool full, motion;
    Rect normalBounds;
    WindowState previous;
    ImageBrush landscape;
    readonly DispatcherTimer fade=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(20)};
    double targetX=.5,targetY=.5,currentX=.5,currentY=.5,amount;
    bool hovering;
    Grid root,board;
    Ellipse glow;
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr handle,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr handle,int key,ref int value,int size);

    void InitDesign() {
        root=Find<Grid>("Root"); board=Find<Grid>("Board");
        glow=Find<Ellipse>("Glow");
        landscape=Paisaje.Ilustracion();
        Find<Border>("Artwork").Background=landscape;
        Find<Border>("Waves").Background=Paisaje.Ondas();
        Find<Button>("Full").Click+=(s,e)=>ToggleScreen();
        Find<Button>("Motion").Click+=(s,e)=>SetMotion(!motion,true);
        Find<Button>("Clear").Click+=(s,e)=>{link.Clear();link.Focus();};
        Window.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.F11 || (full && e.Key==Key.Escape && !quality.IsDropDownOpen && !format.IsDropDownOpen && !audioType.IsDropDownOpen && !sourceAudio.IsDropDownOpen && !rate.IsDropDownOpen)) {
                if(!e.IsRepeat) ToggleScreen();
                e.Handled=true;
            }
        };
        Window.SourceInitialized+=(s,e)=>{
            int yes=1;
            try {DwmSetWindowAttribute(new WindowInteropHelper(Window).Handle,20,ref yes,4);} catch (DllNotFoundException) {}
        };
        root.SizeChanged+=(s,e)=>ArrangePanels(e.NewSize);
        ArrangePanels(new Size(Window.Width-16,Window.Height-39));
        root.MouseMove+=(s,e)=>FollowPointer(e.GetPosition(root));
        root.MouseLeave+=(s,e)=>{ if(motion) {hovering=false;targetX=targetY=.5;fade.Start();} };
        fade.Tick+=(s,e)=>{
            currentX+=(targetX-currentX)*.21;
            currentY+=(targetY-currentY)*.21;
            amount+=((hovering?1:0)-amount)*.19;
            if(Math.Abs(currentX-targetX)+Math.Abs(currentY-targetY)+Math.Abs(amount-(hovering?1:0))<.002) {
                fade.Stop();currentX=targetX;currentY=targetY;amount=hovering?1:0;
            }
            Paint();
        };
        Window.Closed+=(s,e)=>fade.Stop();
        string flag=PreferencePath("efectos.txt");
        bool enabled=SystemParameters.ClientAreaAnimation;
        try { if(File.Exists(flag)) enabled=File.ReadAllText(flag)=="1"; }catch(IOException){}catch(UnauthorizedAccessException){}
        SetMotion(enabled,false);
    }
    internal void FollowPointer(Point p) {
        if(!motion) return;
        targetX=p.X/Math.Max(root.ActualWidth,1);
        targetY=p.Y/Math.Max(root.ActualHeight,1);
        hovering=true;
        if(amount<.001){currentX=targetX;currentY=targetY;}
        fade.Start();
    }
    void Paint() {
        var t=(TranslateTransform)glow.RenderTransform;
        t.X=currentX*root.ActualWidth-glow.Width/2; t.Y=currentY*root.ActualHeight-glow.Height/2;
        glow.Opacity=amount;
        landscape.RelativeTransform=new MatrixTransform(1.05,0,0,1.05,-.025+(.5-currentX)*.039,-.025+(.5-currentY)*.039);
    }
    internal void SetMotion(bool on,bool save) {
        motion=on;
        if(!on) {fade.Stop();hovering=false;currentX=currentY=.5;amount=0;Paint();}
        var color=new SolidColorBrush(on?Color.FromRgb(201,181,255):Color.FromRgb(156,161,190));
        var icon=Find<System.Windows.Shapes.Path>("Spark");
        icon.Stroke=color; icon.Fill=on?color:Brushes.Transparent;
        Find<Button>("Motion").ToolTip=on?"Desactivar fondo interactivo":"Activar fondo interactivo";
        if(save) try {
            var dir=Path.GetDirectoryName(settings);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"efectos.txt"),on?"1":"0");
        } catch(IOException){} catch(UnauthorizedAccessException){}
    }
    void ArrangePanels(Size size) {
        double w=size.Width,h=size.Height;
        if(w<1 || h<1) return;
        bool compact=h<690;
        double scale=Math.Max(.89,Math.Min(1.65,Math.Min(w/1110,h/(compact?642:735))));
        if(w<840) scale=w<520?.90:1;
        var pad=Math.Max(18,Math.Min(w/scale*.046,120));
        double py=compact?16:Math.Max(24,Math.Min(50,h/scale*.04));
        board.LayoutTransform=new ScaleTransform(scale,scale);
        board.Margin=new Thickness(pad*scale,py*scale,pad*scale,py*scale);
        double available=w/scale-pad*2;
        bool single=available<855;
        bool small=available<590;
        var grid=Find<Grid>("Panels"); var options=Find<Border>("Settings"); var scene=Find<Border>("Scene");
        grid.ColumnDefinitions[0].Width=new GridLength(54,GridUnitType.Star);
        grid.ColumnDefinitions[1].Width=single?new GridLength(0):new GridLength(46,GridUnitType.Star);
        Grid.SetColumn(options,single?0:1);Grid.SetRow(options,single?1:0);
        options.Padding=available<965?new Thickness(18,18,18,18):new Thickness(26,23,26,23);
        scene.Margin=single?new Thickness(0,0,0,16):new Thickness(0,0,22,0);
        scene.Height=single?Math.Min(310,available*.50):Double.NaN;
        grid.MinHeight=single?0:(compact?306:341);
        Find<DockPanel>("Header").Margin=new Thickness(0,0,0,compact?13:28);
        Find<StackPanel>("Intro").Margin=new Thickness(0,0,0,compact?16:24);
        Find<TextBlock>("Heading").FontSize=compact || small?26:33;
        Find<TextBlock>("Heading").Margin=new Thickness(0,0,0,compact?9:14);
        Find<TextBlock>("PreferencesText").Visibility=small?Visibility.Collapsed:Visibility.Visible;
        Find<TextBlock>("OpenText").Visibility=small?Visibility.Collapsed:Visibility.Visible;
        Find<FrameworkElement>("ClipboardIcon").Visibility=small?Visibility.Collapsed:Visibility.Visible;
        Find<FrameworkElement>("Arrow").Visibility=small?Visibility.Collapsed:Visibility.Visible;
        analyze.Padding=small?new Thickness(14,8,14,8):new Thickness(25,12,25,12);
        var actions=Find<Grid>("Actions");
        Grid.SetRow(actions,small?1:0); Grid.SetColumn(actions,small?0:1);
        actions.Margin=small?new Thickness(0,12,0,0):new Thickness(18,0,0,0);
        title.FontSize=small?19:24;
        Find<TextBlock>("Hint").Text=small?"Pega el enlace":"Pega el enlace de un video, audio o lista";
    }
    void ToggleScreen() {
        var handle=new WindowInteropHelper(Window).Handle;
        if(!full) {
            var screen=Forms.Screen.FromHandle(handle).Bounds;
            previous=Window.WindowState;
            normalBounds=Window.RestoreBounds;
            Window.WindowState=WindowState.Normal;
            Window.WindowStyle=WindowStyle.None;
            Window.ResizeMode=ResizeMode.NoResize;
            SetWindowPos(handle,IntPtr.Zero,screen.X,screen.Y,screen.Width,screen.Height,0x0020|0x0004);
        } else {
            Window.WindowStyle=WindowStyle.SingleBorderWindow;
            Window.ResizeMode=ResizeMode.CanResize;
            if(!normalBounds.IsEmpty) {
                Window.Left=normalBounds.Left;Window.Top=normalBounds.Top;
                Window.Width=normalBounds.Width;Window.Height=normalBounds.Height;
            }
            Window.WindowState=previous;
        }
        full=!full;
        Find<Button>("Full").ToolTip=full?"Salir de pantalla completa (Esc)":"Pantalla completa (F11)";
        Find<System.Windows.Shapes.Path>("FullIcon").Data=Geometry.Parse(full?
            "M1,7 H7 V1 M13,1 V7 H19 M19,13 H13 V19 M7,19 V13 H1":
            "M1,7 V1 H7 M13,1 H19 V7 M19,13 V19 H13 M7,19 H1 V13");
    }
}
