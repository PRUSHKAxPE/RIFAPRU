using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Text;
using System.Text.RegularExpressions;
using System.Globalization;
using Json=System.Collections.Generic.Dictionary<string,object>;

partial class Motor {
    // Se ejecuta en el trabajador de descarga, nunca en el hilo de WPF.
    static string Tool(string dir,CancellationToken token,string file,params string[] args){
        token.ThrowIfCancellationRequested();
        using(var proc=new Process()){
            proc.StartInfo=new ProcessStartInfo(Path.Combine(Bin,file),string.Join(" ",args.Select(Quote))){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            proc.Start();
            using(token.Register(()=>Stop(proc))){
                var err=proc.StandardError.ReadToEndAsync();
                var output=proc.StandardOutput.ReadToEnd();
                proc.WaitForExit();
                token.ThrowIfCancellationRequested();
                if(proc.ExitCode!=0)throw new InvalidOperationException("FFmpeg · "+err.Result.Trim());
                return output;
            }
        }
    }
    static void FF(string dir,CancellationToken token,params string[] args){
        Tool(dir,token,"ffmpeg.exe",new[]{"-nostdin","-v","error","-y"}.Concat(args).ToArray());
    }
    static Json Probe(string dir,CancellationToken token,string name){
        return JsonReader().Deserialize<Json>(Tool(dir,token,"ffprobe.exe","-v","error","-show_entries",
          "stream=codec_type,codec_name,width,height,bit_rate:format=duration","-of","json",name));
    }
    static string Picture(string dir,CancellationToken token,Pedido o,List<string> notes){
        if(!(o.Imagen || (o.Audio&&o.Arte)))return null;
        string path=Directory.GetFiles(dir,"source.*").FirstOrDefault(p=>Regex.IsMatch(p,@"\.(jpe?g|png|gif|webp|avif)$",RegexOptions.IgnoreCase));
        if(path!=null){
            try {
                FF(dir,token,"-i",Path.GetFileName(path),"-frames:v","1","-vf",@"scale=min(1000\,iw):-2","-q:v","3","art.jpg");
                if(o.Imagen)File.Copy(Path.Combine(dir,"art.jpg"),Path.Combine(dir,"video.jpg"));
                return "art.jpg";
            }catch(InvalidOperationException){}
        }
        notes.Add("Sin miniatura disponible.");
        return null;
    }
    static string PictureBlock(string dir,CancellationToken token,string cover){
        // Opus usa el bloque PICTURE de FLAC como comentario Vorbis.
        var stream=Rows(Probe(dir,token,cover),"streams").First();
        byte[] image=File.ReadAllBytes(Path.Combine(dir,cover));
        using(var b=new MemoryStream()){
            Action<int> write=v=>{var bytes=BitConverter.GetBytes(System.Net.IPAddress.HostToNetworkOrder(v));b.Write(bytes,0,4);};
            write(3);write(10);b.Write(Encoding.ASCII.GetBytes("image/jpeg"),0,10);write(0);
            write(Integer(stream,"width"));write(Integer(stream,"height"));write(24);write(0);
            write(image.Length);b.Write(image,0,image.Length);
            return Convert.ToBase64String(b.ToArray());
        }
    }
    static string AudioFile(string dir,string source,Json info,Pedido o,string album,int number,string cover,CancellationToken token){
        var stream=Rows(Probe(dir,token,source),"streams").FirstOrDefault(s=>Value(s,"codec_type")=="audio");
        if(stream==null)throw new ArgumentException("Este archivo no tiene una pista de audio.");
        string codec=Value(stream,"codec_name");
        string original=codec=="aac"||codec=="alac"?"m4a":codec=="vorbis"?"ogg":
            new[]{"mp3","opus","flac"}.Contains(codec)?codec:"mka";
        string ext=new[]{original,"mp3","m4a","opus"}[o.Tipo];
        string output="video."+ext;
        bool copy=o.Tipo==0 || (ext==original && o.Tasa==0 && o.Fin==0);
        bool art=o.Arte && cover!=null;
        bool ogg=ext=="opus" || ext=="ogg" || ext=="flac";
        var args=new List<string>{"-i",source};
        var tags=new StringBuilder(";FFMETADATA1\n");
        Action<string,string> field=(key,value)=>{
            if(string.IsNullOrWhiteSpace(value))return;
            value=value.Replace("\0","").Replace("\r"," ").Replace("\n"," ");
            tags.Append(key+"="+Regex.Replace(value,@"[\\=;#]",m=>"\\"+m.Value)+"\n");
        };
        if(o.Etiquetas || o.Album){
            field("title",Value(info,"track")==""?Value(info,"title"):Value(info,"track"));
            field("artist",new[]{"artist","creator","uploader","channel"}.Select(k=>Value(info,k)).FirstOrDefault(x=>x!=""));
            field("album",o.Album?album:Value(info,"album"));
            field("track",o.Album?number.ToString():Value(info,"track_number"));
        }
        if(art && ogg)tags.AppendLine("METADATA_BLOCK_PICTURE="+PictureBlock(dir,token,cover));
        File.WriteAllText(Path.Combine(dir,"tags.txt"),tags.ToString(),new UTF8Encoding(false));
        args.AddRange(new[]{"-f","ffmetadata","-i","tags.txt"});
        if(art&&!ogg&&ext!="mka"){
            if(o.Fin>0)args.AddRange(new[]{"-itsoffset",o.Inicio.ToString()});
            args.AddRange(new[]{"-i",cover});
        }
        args.AddRange(new[]{"-map","0:a:0","-map_metadata","-1","-map_metadata:s:a:0","-1",ogg?"-map_metadata:s:a:0":"-map_metadata","1:g"});
        if(o.Fin>0)args.AddRange(new[]{"-ss",o.Inicio.ToString(),"-t",(o.Fin-o.Inicio).ToString()});
        if(copy)args.AddRange(new[]{"-c:a","copy"});
        else{
            string enc=ext=="mp3"?"libmp3lame":ext=="opus"?"libopus":"aac";
            int rate=o.Tasa>0?o.Tasa:ext=="opus"?160:192;
            args.AddRange(new[]{"-c:a",enc,"-b:a",rate+"k","-ac","2"});
        }
        if(art&&!ogg){
            if(ext=="mka")args.AddRange(new[]{"-attach",cover,"-metadata:s:t","mimetype=image/jpeg"});
            else args.AddRange(new[]{"-map","2:v:0","-c:v","copy","-disposition:v:0","attached_pic"});
        }
        args.Add(output);
        FF(dir,token,args.ToArray());
        return output;
    }
    static string Stamp(long ms){
        return string.Format("{0:00}:{1:00}:{2:00},{3:000}",ms/3600000,ms/60000%60,ms/1000%60,ms%1000);
    }
    static long Millis(string s){
        var p=s.Split(':',',').Select(long.Parse).ToArray();
        return ((p[0]*60+p[1])*60+p[2])*1000+p[3];
    }
    internal static string ClipSrt(string text,long start,long end){
        var output=new StringBuilder();
        int i=0;
        foreach(Match m in Regex.Matches(text.Replace("\r",""),@"(?ms)^\d+\n([\d:,]+) --> ([\d:,]+)[^\n]*\n(.+?)(?:\n\n|\z)")){
            long a=Math.Max(start,Millis(m.Groups[1].Value)), b=Math.Min(end,Millis(m.Groups[2].Value));
            if(b>a)output.Append((++i)+"\n"+Stamp(a-start)+" --> "+Stamp(b-start)+"\n"+m.Groups[3].Value.Trim()+"\n\n");
        }
        return output.ToString();
    }
    static List<string> Captions(string dir,Pedido o,List<string> notes,CancellationToken token){
        var files=new List<string>();
        if(o.Idiomas.Count==0)return files;
        foreach(string path in Directory.GetFiles(dir)){
            string name=Path.GetFileName(path);
            var match=Regex.Match(name,@"^(source|auto)\.([a-zA-Z0-9_-]+)\.(vtt|srt|ass|ttml)$");
            if(!match.Success)continue;
            string lang=match.Groups[2].Value+(match.Groups[1].Value=="auto"?"-auto":"");
            string ext=o.Entrega==1?".vtt":".srt";
            string dest=(o.Entrega==2?"embed.":"video.")+lang+ext;
            try{
                if(o.Fin>0){
                    FF(dir,token,"-i",name,"-map","0:s:0","timed.srt");
                    string clipped=ClipSrt(File.ReadAllText(Path.Combine(dir,"timed.srt")),o.Inicio*1000L,o.Fin*1000L);
                    if(clipped=="")continue;
                    name="shifted.srt";
                    File.WriteAllText(Path.Combine(dir,name),clipped,new UTF8Encoding(false));
                }
                if(Path.GetExtension(name)==ext)File.Move(Path.Combine(dir,name),Path.Combine(dir,dest));
                else FF(dir,token,"-i",name,"-map","0:s:0",dest);
                files.Add(dest);
            }catch(InvalidOperationException){
                File.Delete(Path.Combine(dir,dest));
                notes.Add("No se pudo convertir el subtítulo "+lang+".");
            }
        }
        if(files.Count<o.Idiomas.Count)notes.Add("Faltan subtítulos solicitados.");
        if(o.Entrega!=2)files.Clear();
        return files;
    }
    static string VideoFile(string dir,string source,Pedido o,List<string> subtitles,CancellationToken token){
        string ext=Path.GetExtension(source);
        if(o.Fin==0&&subtitles.Count==0){
            File.Move(Path.Combine(dir,source),Path.Combine(dir,"video"+ext));return "video"+ext;
        }
        ext=o.Formato==1?".mp4":o.Formato==2?".mkv":ext==".mp4"?ext:".mkv";
        var args=new List<string>();
        if(o.Fin>0)args.AddRange(new[]{"-ss",o.Inicio.ToString()});
        args.AddRange(new[]{"-i",source});
        foreach(string sub in subtitles)args.AddRange(new[]{"-i",sub});
        args.AddRange(new[]{"-map","0:v:0","-map","0:a?"});
        if(o.Fin>0)args.AddRange(new[]{"-t",(o.Fin-o.Inicio).ToString(),"-c:v","libx264","-preset","veryfast","-crf","18","-pix_fmt","yuv420p","-c:a","aac","-b:a","192k"});
        else args.AddRange(new[]{"-c:v","copy","-c:a","copy"});
        if(subtitles.Count>0)args.AddRange(new[]{"-c:s",ext==".mp4"?"mov_text":"srt"});
        for(int i=0;i<subtitles.Count;i++){
            string code=subtitles[i].Split('.')[1],iso=code.Split('-')[0];
            try{iso=CultureInfo.GetCultureInfo(iso).ThreeLetterISOLanguageName;}catch(CultureNotFoundException){iso="und";}
            string tag="-metadata:s:s:"+i;
            args.AddRange(new[]{"-map",(i+1)+":s:0",tag,"language="+iso,tag,"title="+code,tag,"handler_name="+code});
        }
        args.Add("video"+ext);
        FF(dir,token,args.ToArray());return "video"+ext;
    }
    internal static string ProcessMedia(string dir,string source,Json info,Json actual,Pedido o,string album,int number,List<string> notes,CancellationToken token){
        var subs=Captions(dir,o,notes,token);
        string cover=Picture(dir,token,o,notes);
        string output=o.Audio?AudioFile(dir,source,info,o,album,number,cover,token):VideoFile(dir,source,o,subs,token);
        actual["ext"]=Path.GetExtension(output).TrimStart('.');
        if(o.Audio||o.Fin>0){
            var final=Probe(dir,token,output);
            if(o.Audio)foreach(string key in new[]{"width","height","fps","vcodec"})actual.Remove(key);
            foreach(var s in Rows(final,"streams")){
                if(Value(s,"codec_type")=="audio"){
                    actual["acodec"]=Value(s,"codec_name");
                    if(s.ContainsKey("bit_rate"))actual["bit_rate"]=s["bit_rate"];
                }else if(!o.Audio&&Value(s,"codec_type")=="video")actual["vcodec"]=Value(s,"codec_name");
            }
            actual["duration"]=Number((Json)final["format"],"duration");
        }
        return output;
    }
}
