using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Text.RegularExpressions;
using Json=System.Collections.Generic.Dictionary<string,object>;

class Preferencias {
    public bool Audio, JSON=true, Imagen, Subtitulos, Etiquetas=true, Arte=true;
    public int Video, Tipo, Bitrate, Alto, Limite, Entrega, Sesion;
    public string Idiomas="es,en", Cookies="";
    public static readonly string[] Tipos={"Original","MP3","M4A (MP4)","Opus"};
    public static readonly string[] Videos={"Automático","MP4","MKV"};
    public static readonly string[] Salidas={"SRT separado","VTT separado","Incrustar en video"};
    public static readonly string[] Sesiones={"Sesión de Rifapru (Recomendado)","Sin cookies","Firefox","Microsoft Edge","Google Chrome","Brave","Archivo cookies.txt"};
    public static readonly string[] Navegadores={"","","firefox","edge","chrome","brave",""};
    public static readonly int[] Tasas={0,64,96,128,160,192,256,320};
    public static readonly int[] Alturas={0,2160,1440,1080,720,480,360};
    public static readonly int[] Limites={0,256,192,160,128,96,64};
    public static string[] Labels(int[] list,string unit,string auto){
        return list.Select(n=>n==0?auto:n+unit).ToArray();
    }
    public bool Valid(){
        return Video>=0 && Video<Videos.Length && Tipo>=0 && Tipo<Tipos.Length && Bitrate>=0 && Bitrate<Tasas.Length
            && Alto>=0 && Alto<Alturas.Length && Limite>=0 && Limite<Limites.Length && Entrega>=0 && Entrega<Salidas.Length
            && Sesion>=0 && Sesion<Sesiones.Length
            && Idiomas!=null && Regex.IsMatch(Idiomas,@"^[a-zA-Z0-9_-]+(,[a-zA-Z0-9_-]+)*$");
    }
}
class Pedido {
    public bool Audio,JSON,Imagen,Etiquetas,Arte,Album;
    public int Formato,Tipo,Tasa,Inicio,Fin,Entrega,Sesion;
    public string Selector,Cookies,OverrideCookies;
    public List<string> Idiomas=new List<string>();
    public List<Pista> Pistas=new List<Pista>();
    public static int Tiempo(string text) {
        string s=text.Trim();
        if(!Regex.IsMatch(s,@"^(?:[0-9]{1,3}:)?[0-5]?[0-9]:[0-5][0-9]$")) return -1;
        return s.Split(':').Aggregate(0,(total,x)=>total*60+int.Parse(x));
    }
    public static string Reloj(int seconds){
        return string.Format("{0:00}:{1:00}:{2:00}",seconds/3600,seconds/60%60,seconds%60);
    }
}
class Pista {
    public string Id,Titulo;
    public int Numero;
    public override string ToString(){return Numero+".  "+Titulo;}
}
class Sonido {
    public string Selector="ba/b", Label="Máxima disponible";
    public int Tasa;
    public override string ToString(){return Label;}
}
partial class Motor {
    public static IEnumerable<Json> Rows(Json info,string key) {
        object items;
        if(info!=null && info.TryGetValue(key,out items) && items is System.Collections.IEnumerable)
            return ((System.Collections.IEnumerable)items).OfType<Json>();
        return Enumerable.Empty<Json>();
    }
    public static List<Pista> Tracks(Json info) {
        var result=new List<Pista>();
        int i=0;
        foreach(var f in Rows(info,"entries")){
            i++;
            var id=Value(f,"id");
            if(!Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{11}$"))continue;
            int n=Integer(f,"playlist_index");
            result.Add(new Pista{Id=id,Titulo=Value(f,"title"),Numero=n>0?n:i});
        }
        return result;
    }
    public static double Number(Json info,string key) {
        object raw;
        if(info==null || !info.TryGetValue(key,out raw) || raw==null)return 0;
        double n;
        return double.TryParse(Convert.ToString(raw,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)?n:0;
    }
    public static List<Sonido> Sounds(Json info) {
        var sounds=new List<Sonido>();
        foreach(var f in Rows(info,"formats")){
            string id=Value(f,"format_id"),codec=Value(f,"acodec"),lang=Value(f,"language");
            if(Value(f,"vcodec")!="none" || codec=="none" || Value(f,"has_drm")=="True" || !Regex.IsMatch(id,@"^[\p{L}0-9_.-]+$"))continue;
            if(codec.StartsWith("mp4a"))codec="AAC";
            if(codec=="")codec=Value(f,"ext");
            double rate=Number(f,"abr");
            int kb=(int)Math.Round(rate>0?rate:Number(f,"tbr"));
            sounds.Add(new Sonido{Selector=id,Tasa=kb,Label=codec.ToUpperInvariant()+(kb>0?" · "+kb+" kb/s":" · "+id)
                +(id.Contains("-drc")?" · DRC":"")+(lang==""?"":" · "+lang)});
        }
        sounds=sounds.OrderByDescending(x=>x.Tasa).ToList();
        sounds.Insert(0,new Sonido());
        return sounds;
    }
    public static Dictionary<string,string> Languages(Json info){
        var result=new Dictionary<string,string>();
        foreach(string source in new[]{"subtitles","automatic_captions"}){
            object map;
            if(!info.TryGetValue(source,out map)||!(map is Json))continue;
            foreach(var pair in (Json)map){
                if(pair.Key=="live_chat" || !Regex.IsMatch(pair.Key,@"^[a-zA-Z0-9_-]{1,48}$"))continue;
                var track=Rows((Json)map,pair.Key).LastOrDefault();
                if(track==null)continue;
                bool manual=source=="subtitles";
                string label=Value(track,"name");
                result[(manual?"m:":"a:")+pair.Key]=(label==""?pair.Key:label+" · "+pair.Key)+(manual?"  ·  Manual":"  ·  Automático");
            }
        }
        return result;
    }
    public static List<string> MatchLanguages(IEnumerable<string> codes, IEnumerable<string> available){
        var result=new List<string>();
        foreach(var code in codes){
            foreach(var prefix in new[]{"m:","a:"}){
                string k=prefix+code;
                string found=available.FirstOrDefault(x=>x==k)??available.FirstOrDefault(x=>x.StartsWith(k+"-"));
                if(found!=null){result.Add(found);break;}
            }
        }
        return result.Distinct().ToList();
    }
}
