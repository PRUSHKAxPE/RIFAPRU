using System;
using System.Windows;
using System.Windows.Media;

// Ilustración vectorial de la vista previa. Se dibuja una vez y se reutiliza al redimensionar.
static class Paisaje {
    static Color ColorDe(string hex) {return (Color)ColorConverter.ConvertFromString("#"+hex);}
    static SolidColorBrush Tinta(string hex) {return new SolidColorBrush(ColorDe(hex));}
    static LinearGradientBrush Cielo(params string[] colors) {
        var b=new LinearGradientBrush{StartPoint=new Point(.5,0),EndPoint=new Point(.5,1)};
        for(int i=0;i<colors.Length;i++) b.GradientStops.Add(new GradientStop(ColorDe(colors[i]),(double)i/(colors.Length-1)));
        return b;
    }
    static void Forma(DrawingContext d,Brush b,string data) {d.DrawGeometry(b,null,Geometry.Parse(data));}
    static void Lucero(DrawingContext d,double x,double y,double r,Brush color) {
        d.DrawEllipse(color,null,new Point(x,y),r,r);
    }
    static void Pino(DrawingContext d,double x,double y,double h,Brush color,Random rnd) {
        var tree=new StreamGeometry();
        using(var p=tree.Open()) {
            p.BeginFigure(new Point(x,y-h),true,true);
            for(int i=1;i<10;i++) {
                double a=i*.096, w=h*(.024+a*.15)*(1+rnd.NextDouble()*.24);
                p.LineTo(new Point(x-w,y-h+a*h),false,false);
                p.LineTo(new Point(x-w*.48,y-h+(a-.025)*h),false,false);
            }
            p.LineTo(new Point(x-h*.022,y),false,false);
            p.LineTo(new Point(x+h*.022,y),false,false);
            for(int i=9;i>0;i--) {
                double a=i*.096, w=h*(.024+a*.15)*(1+rnd.NextDouble()*.24);
                p.LineTo(new Point(x+w*.48,y-h+(a-.025)*h),false,false);
                p.LineTo(new Point(x+w,y-h+a*h),false,false);
            }
        }
        d.DrawGeometry(color,null,tree);
    }
    public static ImageBrush Ilustracion() {
        var g=new DrawingGroup();
        var random=new Random(1935);
        using(var d=g.Open()) {
            d.DrawRectangle(Cielo("28286D","6744A9","C068B4","FF9992","FFCB94"),null,new Rect(0,0,1100,444));
            var glow=new RadialGradientBrush(ColorDe("F5FFCA8F"),ColorDe("00FF8F96"));
            d.DrawEllipse(glow,null,new Point(646,303),372,303);
            var stars=Tinta("A7FFEEFE");
            for(int i=0;i<175;i++) Lucero(d,random.Next(1100),random.Next(215),.32+random.NextDouble()*1.36,stars);
            foreach(var pt in new []{new Point(286,170),new Point(422,84),new Point(807,148),new Point(942,65),new Point(577,134)}) {
                d.DrawEllipse(stars,null,pt,.85,6); d.DrawEllipse(stars,null,pt,4,.85);
            }
            var tail=new LinearGradientBrush(ColorDe("00FFF0DE"),ColorDe("E9FFF0DE"),new Point(1,0),new Point(0,1));
            Forma(d,tail,"M323,175 L510,86 L326,177Z");
            Lucero(d,323,176,2,Tinta("FFF9EA"));
            var ring=new Pen(Tinta("43FFF7EB"),1.4);
            d.DrawEllipse(null,ring,new Point(644,300),126,126);
            d.DrawEllipse(null,new Pen(Tinta("30FFEDD1"),1),new Point(644,300),160,160);
            d.DrawEllipse(Cielo("FFFBD9","FFE393","FFAC79"),null,new Point(644,300),101,101);
            Forma(d,Tinta("7FFFBDAD"),"M0,246 L155,236 222,243 239,237 405,251 221,250 108,254 0,251Z M376,268 L494,256 523,261 620,266 448,271Z M693,228 L810,218 839,221 908,208 1100,216 1100,229 870,226Z");
            Forma(d,Tinta("9CF795A8"),"M414,311 L574,297 694,300 559,305Z M672,321 L861,310 923,320Z M12,182 L96,173 280,186Z");
            // Cumbres lejanas, riscos y laderas orientados a la luz.
            Forma(d,Cielo("B769A9","FAB0A4"),"M0,348 L245,244 340,315 419,290 469,320 507,304 528,315 550,304 580,337 601,333 630,342 681,313 700,320 765,270 805,295 935,222 1100,313 1100,465 0,465Z");
            Forma(d,Cielo("6B4CAB","CE76A9","FCAD99"),"M0,300 L84,281 157,212 203,244 220,236 276,281 322,298 345,287 375,313 415,325 461,352 480,348 531,380 582,387 668,435 0,455Z");
            Forma(d,Tinta("E996B1"),"M158,212 L202,244 220,236 276,281 319,298 274,293 245,278 230,287 209,258 192,254 189,241Z M345,287 L375,313 417,325 375,320Z");
            Forma(d,Cielo("64449E","BA64A7","F299A2"),"M515,438 L644,367 704,348 736,339 769,302 799,310 864,236 878,241 926,187 962,202 985,199 1100,268 1100,452Z");
            Forma(d,Tinta("FFB19B"),"M926,187 L887,246 858,265 852,282 812,302 836,278 864,236 878,241Z M769,302 L762,329 711,353 736,339Z");
            Forma(d,Tinta("9357AA"),"M926,187 L923,231 897,277 921,264 883,323 986,238 985,199 962,202Z");
            Forma(d,Cielo("48378D","8B54A2","E482A2"),"M0,211 L74,250 105,273 147,281 190,323 252,334 294,364 349,367 390,392 520,413 593,440 0,457Z");
            Forma(d,Cielo("483580","9353A1","E88DA1"),"M670,435 L724,403 765,393 828,354 870,353 915,312 950,293 964,267 987,270 1040,225 1100,207 1100,450Z");
            // El lago refleja el sol y las montañas.
            d.DrawRectangle(Cielo("FFC49A","DF7DA2","7754AB","35357E","272754"),null,new Rect(0,429,1100,345));
            var reflection=new RadialGradientBrush(ColorDe("BEFFDD91"),ColorDe("00FFE38B"));
            d.DrawEllipse(reflection,null,new Point(644,462),143,150);
            var water=new[]{Tinta("6AF99FB3"),Tinta("537756AB"),Tinta("5F523D8C"),Tinta("63FFDDAC")};
            for(int i=0;i<440;i++) {
                double y=random.Next(430,684),x=random.Next(1100);
                d.DrawRectangle(water[random.Next(4)],null,new Rect(x,y,random.Next(5,88),.4+random.NextDouble()*2.5));
            }
            var gold=Tinta("CDFFF2BE");
            for(int i=0;i<113;i++) {
                double t=random.NextDouble(),x=644+(random.NextDouble()-.5)*(160-80*t);
                d.DrawEllipse(gold,null,new Point(x,430+t*151),random.Next(3,26),.4+random.NextDouble()*1.4);
            }
            Forma(d,Cielo("322873","5F4691"),"M0,286 Q105,328 238,387 T443,427 L522,449 0,464Z M1100,263 Q1028,308 976,350 T824,406 L717,434 1100,448Z");
            var far=Tinta("413577");
            for(int i=0;i<230;i++) {
                double x=random.Next(317);
                Pino(d,1100-x,332+x*.335,(8+random.Next(42))*(1-x/425),far,random);
            }
            Forma(d,far,"M1100,322 L780,428 748,443 1100,455Z");
            var ink=Tinta("242459");
            for(int i=0;i<290;i++) {
                double x=random.Next(385);
                Pino(d,x,370+.241*x,(16+random.Next(70))*(1-x/450),ink,random);
            }
            Forma(d,ink,"M0,356 L375,451 493,472 270,477 380,485 0,495Z");
            // Velero en silueta.
            var boat=Tinta("30204C");
            Forma(d,boat,"M684,505 L742,505 731,515 696,515Z M711,501 L711,429 714,429 714,501Z M708,441 L708,498 680,498 Q701,475 708,441Z");
            Forma(d,Tinta("FFF0CE"),"M718,445 L718,499 742,499 Q737,474 718,445Z");
            d.DrawEllipse(Tinta("80523064"),null,new Point(713,520),33,1.6);
            d.DrawEllipse(Tinta("60523064"),null,new Point(716,525),21,1.4);
            for(int side=0;side<2;side++) {
                var woods=Tinta(side==0?"171838":"1D1944");
                for(int i=0;i<135;i++) {
                    double x=random.Next(298), h=(25+random.Next(177))*(1-x/310);
                    Pino(d,side==0?x:1100-x,460+x*.27,h,woods,random);
                }
                Forma(d,woods,side==0?"M0,428 L295,526 426,570 580,684 1100,739 1100,774 0,774Z":"M1100,420 L945,486 824,529 728,558 630,613 395,728 1100,774Z");
            }
            var birds=new Pen(Tinta("4D2C62"),2.8);
            d.DrawGeometry(null,birds,Geometry.Parse("M403,233 Q412,230 422,241 Q427,230 437,228 M459,204 Q468,202 474,210 Q478,202 486,202 M461,254 Q469,252 474,259 Q477,251 485,249"));
        }
        g.ClipGeometry=new RectangleGeometry(new Rect(0,0,1100,774));
        g.Freeze();
        return new ImageBrush(new DrawingImage(g)){Stretch=Stretch.UniformToFill};
    }
    public static Brush Ondas() {
        var g=new DrawingGroup();
        using(var d=g.Open()) {
            d.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,1400,820));
            for(int i=0;i<24;i++) {
                var wave=new StreamGeometry();
                using(var c=wave.Open()) {
                    c.BeginFigure(new Point(0,168+i*4),false,false);
                    c.BezierTo(new Point(310,232+i*5),new Point(533,18-i*2),new Point(819,112+i*3),true,true);
                    c.BezierTo(new Point(1124,217+i*5),new Point(1249,110+i*5),new Point(1400,5+i*9),true,true);
                }
                var col=new LinearGradientBrush(ColorDe("009476F8"),ColorDe("2D9288FF"),0);
                d.DrawGeometry(null,new Pen(col,.85),wave);
            }
            var r=new Random(6);
            for(int i=0;i<183;i++) Lucero(d,r.Next(1400),r.Next(820),r.NextDouble()+.35,Tinta("54D4C6FF"));
        }
        g.Freeze(); return new DrawingBrush(g);
    }
}
