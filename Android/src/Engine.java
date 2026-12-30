package app.rifapru.video;

import android.content.Context;
import android.os.Build;
import android.system.Os;
import org.json.*;
import java.io.*;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.CancellationException;
import java.util.regex.*;
import java.util.zip.*;

final class Engine {
    final Context app;
    final File home,bin;
    final String abi;
    volatile Process active;
    volatile boolean cancelled;
    final static Pattern X=Pattern.compile("^https?://(?:(?:mobile|m|www)\\.)?(?:x|twitter|fxtwitter|vxtwitter|fixupx|fixvx|twittpr)\\.com/([a-zA-Z0-9_]{1,30}|i/web)/status(?:es)?/(\\d{5,20})(/(?:video|photo)/[1-4])?/?(?:[?#].*)?$",Pattern.CASE_INSENSITIVE);
    static String post(String raw){
        if(raw==null)return null;
        Matcher m=X.matcher(raw.trim());
        if(!m.matches())return null;
        String user=m.group(1);
        if("i/web".equalsIgnoreCase(user))user="i";
        String tail=m.group(3);
        if(tail==null||!tail.toLowerCase(Locale.ROOT).startsWith("/video/"))tail="";
        else tail=tail.toLowerCase(Locale.ROOT);
        return "https://x.com/"+user+"/status/"+m.group(2)+tail;
    }
    static boolean valid(String raw){
        try{
            java.net.URI uri=new java.net.URI(raw);
            return ("https".equalsIgnoreCase(uri.getScheme())||"http".equalsIgnoreCase(uri.getScheme())) && uri.getHost()!=null && uri.getUserInfo()==null && raw.length()<16000;
        }catch(Exception e){return false;}
    }
    static String domainKey(String url){
        try{
            java.net.URI uri=new java.net.URI(url);
            String host=uri.getHost();
            if(host==null)return "sitio";
            host=host.toLowerCase(Locale.ROOT).replaceAll("\\.+$","");
            if(host.matches("(?:.+\\.)?(?:twitter|x|fxtwitter|vxtwitter|fixupx|fixvx|twittpr)\\.com"))return "x.com";
            if(host.equals("youtu.be")||host.equals("youtube.com")||host.endsWith(".youtube.com"))return "youtube.com";
            if(host.equals("redd.it")||host.equals("reddit.com")||host.endsWith(".reddit.com"))return "reddit.com";
            if(host.equals("fb.watch")||host.equals("facebook.com")||host.endsWith(".facebook.com"))return "facebook.com";
            String[] parts=host.split("\\.");
            String key=host;
            if(parts.length>=3){
                String lastTwo=parts[parts.length-2]+"."+parts[parts.length-1];
                List<String> compound=Arrays.asList("co.uk","com.mx","com.br","com.ar","com.pe","com.co","com.es","org.uk","com.au");
                key=compound.contains(lastTwo)?parts[parts.length-3]+"."+lastTwo:lastTwo;
            }
            key=key.replaceAll("[^a-z0-9.-]+","");
            return key.isEmpty()?"sitio":key;
        }catch(Exception e){return "sitio";}
    }
    static File cookieFile(Context ctx,String url){
        File dir=new File(ctx.getNoBackupFilesDir(),"cookies");
        ensureQuiet(dir);
        return new File(dir,domainKey(url)+".txt");
    }
    static File savedCookies(Context ctx,String url){
        File f=cookieFile(ctx,url);
        return (f.isFile()&&f.length()>30)?f:null;
    }
    static void deleteSavedCookies(Context ctx,String url){
        try{File f=cookieFile(ctx,url);if(f.exists())f.delete();}catch(Exception ignored){}
    }
    static void ensureQuiet(File dir){
        if(!dir.isDirectory())dir.mkdirs();
    }
    static boolean isAuthOrAgeError(String msg){
        if(msg==null||msg.isEmpty())return false;
        String t=msg.toLowerCase(Locale.ROOT);
        for(String k:new String[]{
            "login","sign in","age","nsfw","sensitive","cookies",
            "authentication","confirm your age","verify your","inappropriate",
            "logged-in","18+","protected","private","no video could be found"
        }){
            if(t.contains(k))return true;
        }
        return false;
    }
    Engine(Context c){
        app=c.getApplicationContext();
        home=new File(c.getNoBackupFilesDir(),"engine-1");
        bin=new File(c.getApplicationInfo().nativeLibraryDir);
        String arch=bin.getName();
        abi=arch.contains("arm64")?"arm64-v8a":arch.equals("arm")?"armeabi-v7a":arch.equals("x86_64")?"x86_64":Build.SUPPORTED_ABIS[0];
    }
    void check(){if(cancelled)throw new CancellationException();}
    void cancel(){
        cancelled=true;
        Process p=active;
        if(p!=null) p.destroyForcibly();
    }
    static void rm(File f){
        if(f.isDirectory()&&!java.nio.file.Files.isSymbolicLink(f.toPath())){
            File[] list=f.listFiles();if(list!=null)for(File child:list)rm(child);
        }
        f.delete();
    }
    static void ensure(File dir)throws IOException{
        if(!dir.isDirectory()&&!dir.mkdirs())throw new IOException("No se pudo crear la carpeta. Revisa el espacio disponible.");
    }
    void unpack(File root,String name)throws Exception{
        String asset=abi+"/lib"+name+".zip.so";
        String prefix=root.getCanonicalPath()+File.separator;
        Set<String> syms=new HashSet<>();
        Map<File,String> links=new LinkedHashMap<>();
        try(BufferedReader r=new BufferedReader(new InputStreamReader(app.getAssets().open(asset+".links")))){
            String line;while((line=r.readLine())!=null)syms.add(line);
        }
        try(ZipInputStream zip=new ZipInputStream(new BufferedInputStream(app.getAssets().open(asset),131072))){
            ZipEntry entry;
            while((entry=zip.getNextEntry())!=null){
                check();
                String path=entry.getName();
                File f=new File(root,path);
                if(!f.getCanonicalPath().startsWith(prefix))throw new IOException("Ruta de componente no válida");
                if(entry.isDirectory()){ensure(f);continue;}
                ensure(f.getParentFile());
                if(syms.contains(path)){
                    ByteArrayOutputStream line=new ByteArrayOutputStream();copy(zip,line);
                    String dest=line.toString("UTF-8");
                    if(new File(dest).isAbsolute()||!new File(f.getParentFile(),dest).getCanonicalPath().startsWith(prefix))throw new IOException("Enlace de componente no válido");
                    links.put(f,dest);
                }else try(OutputStream out=new FileOutputStream(f)){copy(zip,out);}
            }
        }
        for(Map.Entry<File,String> e:links.entrySet())Os.symlink(e.getValue(),e.getKey().getAbsolutePath());
    }
    private final byte[] buffer=new byte[65536];
    void copy(InputStream in,OutputStream out)throws IOException{
        int n;while((n=in.read(buffer))!=-1){check();out.write(buffer,0,n);}
    }
    void init() throws Exception{
        if(new File(home,"ready-"+abi).isFile())return;
        rm(home);ensure(home);
        unpack(new File(home,"python"),"python");
        unpack(new File(home,"ffmpeg"),"ffmpeg");
        try(InputStream in=app.getAssets().open("yt-dlp");OutputStream out=new FileOutputStream(new File(home,"yt-dlp"))){copy(in,out);}
        if(!new File(bin,"libpython.so").canExecute())throw new IOException("La arquitectura de este teléfono no es compatible.");
        new File(home,"ready-"+abi).createNewFile();
    }
    interface Report {void update(String text,int progress);}
    String run(String url,boolean alternate,JSONObject options,String cookiePath,String directUrl,JSONObject directMeta,String infoJson,File dir,Report report)throws Exception{
        check();
        if(!valid(url))throw new IOException("Enlace no válido.");
        File bridge=new File(home,"media.py");
        try(InputStream in=app.getAssets().open("media.py");OutputStream out=new FileOutputStream(bridge)){copy(in,out);}
        JSONObject job=new JSONObject().put("url",url).put("alternate",alternate).put("options",options);
        if(cookiePath!=null&&!cookiePath.isEmpty())job.put("cookies",cookiePath);
        if(directUrl!=null&&!directUrl.isEmpty()){
            job.put("direct_url",directUrl);
            job.put("referer","https://x.com/");
        }
        if(directMeta!=null)job.put("direct_meta",directMeta);
        if(infoJson!=null&&!infoJson.isEmpty())job.put("info_json",infoJson);
        ProcessBuilder pb=new ProcessBuilder(bin+"/libpython.so",bridge.toString(),home+"/yt-dlp",bin.toString())
                .directory(dir).redirectErrorStream(true);
        Map<String,String> env=pb.environment();
        env.put("LD_LIBRARY_PATH",home+"/python/usr/lib:"+home+"/ffmpeg/usr/lib:"+bin);
        env.put("PYTHONHOME",home+"/python/usr");env.put("PYTHONDONTWRITEBYTECODE","1");
        env.put("SSL_CERT_FILE",home+"/python/usr/etc/tls/cert.pem");
        env.put("HOME",home.toString());env.put("TMPDIR",dir.toString());
        env.put("PATH",bin+":"+env.get("PATH"));
        Process p=pb.start();
        active=p;
        String result=null,last="El sitio no devolvió un video disponible.";
        try(BufferedReader r=new BufferedReader(new InputStreamReader(p.getInputStream(),StandardCharsets.UTF_8),65536)){
            check();
            try(OutputStream input=p.getOutputStream()){input.write(job.toString().getBytes(StandardCharsets.UTF_8));}
            String line;
            while((line=r.readLine())!=null){
                check();
                if(line.startsWith("{"))result=line;
                else if(line.startsWith("RFP|")){
                    String[] v=line.split("\\|",-1);
                    if(v.length<4){report.update("Preparando el archivo final…",-1);continue;}
                    int percent=-1;
                    try{percent=(int)Float.parseFloat(v[1].replace("%","").trim());}catch(Exception ignore){}
                    String speed=v[2].contains("NA")?"":"  ·  "+v[2].trim();
                    String eta=v[3].contains("NA")?"":"  ·  "+v[3].trim();
                    report.update("Descargando "+(percent<0?"":percent+" %")+speed+eta,percent);
                }else if(!line.trim().isEmpty()) last=line.trim();
            }
            int rc=p.waitFor();check();
            if(rc!=0||result==null)throw new IOException(last.substring(0,Math.min(500,last.length())));
            return result;
        }finally{if(p.isAlive())p.destroyForcibly();active=null;}
    }
    static String value(JSONObject info,String key){
        return info==null||info.isNull(key)?"":info.optString(key,"");
    }
    static String formatDuration(double secs){
        if(secs<=0)return "";
        int total=(int)Math.round(secs);
        if(total>=3600)return String.format(Locale.ROOT,"%d:%02d:%02d",total/3600,total/60%60,total%60);
        return String.format(Locale.ROOT,"%d:%02d",total/60,total%60);
    }
    static String fetchJson(String endpoint){
        HttpURLConnection conn=null;
        try{
            conn=(HttpURLConnection)new URL(endpoint).openConnection();
            conn.setConnectTimeout(6000);
            conn.setReadTimeout(6000);
            conn.setRequestProperty("User-Agent","Rifapru/1.2");
            if(conn.getResponseCode()!=200)return null;
            try(InputStream in=conn.getInputStream();ByteArrayOutputStream out=new ByteArrayOutputStream()){
                byte[] buf=new byte[8192];int n;
                while((n=in.read(buf))!=-1){
                    if(out.size()+n>2000000)return null;
                    out.write(buf,0,n);
                }
                return out.toString("UTF-8");
            }
        }catch(Exception e){return null;}
        finally{if(conn!=null)conn.disconnect();}
    }
    static JSONObject buildXApiResult(String videoUrl,String thumb,int w,int h,double dur,
            String id,String title,String uploader,String uploaderId,String desc,
            Object likes,Object replies,Object ts)throws JSONException{
        if(videoUrl==null||!videoUrl.startsWith("https://video.twimg.com/"))return null;
        JSONObject fmt=new JSONObject().put("format_id","vx-mp4").put("ext","mp4")
            .put("width",w).put("height",h).put("vcodec","h264").put("acodec","aac").put("protocol","https");
        JSONObject info=new JSONObject()
            .put("title",(title==null||title.trim().isEmpty())?"Video de X · "+id:title)
            .put("uploader",uploader==null?"":uploader)
            .put("uploader_id",uploaderId==null?"":uploaderId)
            .put("id",id==null?"":id)
            .put("extractor","twitter")
            .put("thumbnail",thumb==null?"":thumb)
            .put("duration",dur)
            .put("duration_string",formatDuration(dur))
            .put("description",desc==null?"":desc)
            .put("formats",new JSONArray().put(fmt))
            .put("_directUrl",videoUrl);
        if(likes!=null)info.put("like_count",likes);
        if(replies!=null)info.put("comment_count",replies);
        if(ts!=null)info.put("timestamp",ts);
        return info;
    }
    static JSONObject tryPublicXApi(String post){
        Matcher m=Pattern.compile("^https://x\\.com/([A-Za-z0-9_]+)/status/([0-9]+)(?:/video/([1-4]))?$",Pattern.CASE_INSENSITIVE).matcher(post==null?"":post);
        if(!m.matches())return null;
        String user=m.group(1),id=m.group(2);
        int idx=0;
        if(m.group(3)!=null)try{idx=Math.max(0,Integer.parseInt(m.group(3))-1);}catch(Exception ignored){}
        // 1. VxTwitter
        try{
            String raw=fetchJson("https://api.vxtwitter.com/"+URLEncoder.encode(user,"UTF-8")+"/status/"+id);
            if(raw!=null&&raw.trim().startsWith("{")){
                JSONObject data=new JSONObject(raw);
                JSONArray media=data.optJSONArray("media_extended");
                if(media!=null){
                    List<JSONObject> vids=new ArrayList<>();
                    for(int i=0;i<media.length();i++){
                        JSONObject item=media.optJSONObject(i);
                        if(item==null)continue;
                        String tp=item.optString("type","").toLowerCase(Locale.ROOT);
                        String u=item.optString("url","");
                        if(("video".equals(tp)||"gif".equals(tp))&&u.startsWith("https://video.twimg.com/"))vids.add(item);
                    }
                    if(!vids.isEmpty()){
                        JSONObject p=vids.get(idx<vids.size()?idx:0);
                        JSONObject sz=p.optJSONObject("size");
                        int w=sz==null?0:sz.optInt("width"),h=sz==null?0:sz.optInt("height");
                        double dur=p.optDouble("duration_millis",0)/1000.0;
                        String text=data.optString("text","");
                        String author=data.optString("user_name","");
                        String handle=data.optString("user_screen_name","");
                        String title=handle.isEmpty()?text:handle+" - "+text;
                        if(title.length()>110)title=title.substring(0,110).trim();
                        return buildXApiResult(p.optString("url"),p.optString("thumbnail_url"),w,h,dur,
                            id,title,author,handle,text,data.opt("likes"),data.opt("replies"),data.opt("date_epoch"));
                    }
                }
            }
        }catch(Exception ignored){}
        // 2. FxTwitter
        try{
            String raw=fetchJson("https://api.fxtwitter.com/"+URLEncoder.encode(user,"UTF-8")+"/status/"+id);
            if(raw!=null&&raw.trim().startsWith("{")){
                JSONObject root=new JSONObject(raw);
                JSONObject tweet=root.optJSONObject("tweet");
                JSONObject media=tweet==null?null:tweet.optJSONObject("media");
                JSONArray videos=media==null?null:media.optJSONArray("videos");
                if(videos!=null){
                    List<JSONObject> vids=new ArrayList<>();
                    for(int i=0;i<videos.length();i++){
                        JSONObject item=videos.optJSONObject(i);
                        if(item!=null&&item.optString("url","").startsWith("https://video.twimg.com/"))vids.add(item);
                    }
                    if(!vids.isEmpty()){
                        JSONObject p=vids.get(idx<vids.size()?idx:0);
                        String text=tweet.optString("text","");
                        JSONObject a=tweet.optJSONObject("author");
                        String author=a==null?"":a.optString("name","");
                        String handle=a==null?"":a.optString("screen_name","");
                        String title=handle.isEmpty()?text:handle+" - "+text;
                        if(title.length()>110)title=title.substring(0,110).trim();
                        return buildXApiResult(p.optString("url"),p.optString("thumbnail_url"),
                            p.optInt("width"),p.optInt("height"),p.optDouble("duration",0),
                            id,title,author,handle,text,tweet.opt("likes"),tweet.opt("replies"),tweet.opt("created_timestamp"));
                    }
                }
            }
        }catch(Exception ignored){}
        return null;
    }
    static class Choice {
        final int w,h,maxH;
        Choice(int a,int b){this(a,b,0);}
        Choice(int a,int b,int m){w=a;h=b;maxH=m;}
        public String toString(){return h==0?"Mejor disponible":w==0?h+"p":Math.min(w,h)+"p · "+w+" × "+h;}
        String selector(){
            if(h==0)return maxH>0?"b[protocol^=http][height>="+maxH+"]/bv*+ba/b/bv":"bv*+ba/b/bv";
            String f=(w>0?"[width="+w+"]":"")+"[height="+h+"]";
            return "b[protocol^=http]"+f+"/bv"+f+"+ba/b"+f+"/bv"+f;
        }
    }
    static class Audio {
        final String id,label;
        final int kb;
        Audio(){id="";kb=0;label="Máxima disponible";}
        Audio(JSONObject f){
            id=value(f,"format_id");
            kb=(int)Math.round(f.optDouble("abr",f.optDouble("tbr",0)));
            String codec=value(f,"acodec");
            if(codec.startsWith("mp4a"))codec="AAC";
            if(codec.isEmpty())codec=value(f,"ext");
            String lang=value(f,"language");
            label=codec.toUpperCase(Locale.ROOT)+(kb>0?" · "+kb+" kb/s":" · "+id)+(lang.isEmpty()?"":" · "+lang)+(id.contains("-drc")?" · DRC":"");
        }
    }
    static class Track {
        final String url,title;
        final int number;
        Track(JSONObject item){
            url="https://www.youtube.com/watch?v="+value(item,"id");
            number=item.optInt("number");
            int secs=item.optInt("duration");
            title=number+".  "+item.optString("title","Sin título")+(secs>0?"  ·  "+Options.time(secs):"");
        }
    }
    static class Video {
        final JSONObject info;
        final String source,url,directUrl,cookies,infoJson;
        final boolean alternate;
        final List<Choice> choices=new ArrayList<>();
        final List<Audio> sounds=new ArrayList<>();
        final List<Track> tracks=new ArrayList<>();
        final Map<String,String> languages=new TreeMap<>();
        String name(){return info.optString("title","Sin título");}
        boolean list(){return !tracks.isEmpty();}
        Video(JSONObject data,String original,String actual,boolean alt){
            this(data,original,actual,alt,null,null,null);
        }
        Video(JSONObject data,String original,String actual,boolean alt,String directUrl,String cookies){
            this(data,original,actual,alt,directUrl,cookies,null);
        }
        Video(JSONObject data,String original,String actual,boolean alt,String directUrl,String cookies,String infoJson){
            source=original;url=actual;info=data;alternate=alt;this.directUrl=directUrl;this.cookies=cookies;this.infoJson=infoJson;
            JSONArray entries=data.optJSONArray("entries");
            if(entries!=null)for(int i=0;i<entries.length();i++)tracks.add(new Track(entries.optJSONObject(i)));
            JSONObject langs=data.optJSONObject("languages");
            if(langs!=null)for(Iterator<String> it=langs.keys();it.hasNext();){
                String key=it.next();
                languages.put(key,langs.optString(key)+"  ·  "+key.substring(2)+(key.startsWith("a:")?"  ·  Automático":"  ·  Manual"));
            }
            JSONArray formats=data.optJSONArray("formats");
            Set<String> seen=new HashSet<>();
            int maxH=0;
            boolean hasDirectMax=false;
            if(formats!=null){
                for(int i=0;i<formats.length();i++){
                    JSONObject f=formats.optJSONObject(i);
                    if(f==null||f.optBoolean("has_drm"))continue;
                    if("none".equals(value(f,"vcodec"))){
                        if(!"none".equals(value(f,"acodec"))&&value(f,"format_id").matches("[\\p{L}0-9_.-]+"))sounds.add(new Audio(f));
                        continue;
                    }
                    int w=f.optInt("width"),h=f.optInt("height");
                    if(h>maxH)maxH=h;
                    if(h>0&&seen.add(w+"x"+h))choices.add(new Choice(w,h));
                }
                if(maxH>0)for(int i=0;i<formats.length();i++){
                    JSONObject f=formats.optJSONObject(i);
                    if(f==null||f.optBoolean("has_drm"))continue;
                    if(!"none".equals(value(f,"vcodec"))&&!"none".equals(value(f,"acodec"))&&f.optInt("height")>=maxH
                        &&value(f,"protocol").toLowerCase(Locale.ROOT).startsWith("http")){
                        hasDirectMax=true;break;
                    }
                }
            }
            sounds.sort((a,b)->Integer.compare(b.kb,a.kb));sounds.add(0,new Audio());
            choices.sort((a,b)->Long.compare((long)b.w*b.h,(long)a.w*a.h));
            choices.add(0,new Choice(0,0,hasDirectMax?maxH:0));
        }
    }
    Video analyze(String raw,String direct,String poster,String cookieOverride,Report report)throws Exception{
        report.update(home.exists()?"Consultando el video…":"Preparando el motor por primera vez…",-1);
        init();check();
        String post=post(raw),source=post==null?raw:post;
        String cookiePath=(cookieOverride!=null&&!cookieOverride.isEmpty())?cookieOverride
            :(savedCookies(app,source)!=null?savedCookies(app,source).getAbsolutePath():null);
        String url=(cookieOverride!=null&&post!=null)?source:(direct!=null?direct:source);
        String usedDirect=(cookieOverride!=null&&post!=null)?null:direct;
        boolean alt=false;
        report.update("Consultando formatos y subtítulos…",-1);
        String json=null;
        try{
            json=run(url,false,null,cookiePath,null,null,null,app.getCacheDir(),report);
        }catch(IOException e){
            check();
            String err=e.getMessage()==null?"":e.getMessage();
            if(post==null||err.contains("429")||err.contains("DRM"))throw e;
            if(cookieOverride!=null&&direct!=null){
                report.update("Probando el video detectado en X…",-1);
                json=run(direct,false,null,cookiePath,null,null,null,app.getCacheDir(),report);
                url=direct;usedDirect=direct;
            }else{
                report.update("Probando fuente pública alternativa de X…",-1);
                JSONObject apiData=tryPublicXApi(post);
                check();
                if(apiData!=null){
                    String apiDirect=value(apiData,"_directUrl");
                    apiData.remove("_directUrl");
                    return new Video(apiData,source,source,false,apiDirect,cookiePath,null);
                }
                throw e;
            }
        }
        JSONObject data=new JSONObject(json);
        if(data.optBoolean("is_live"))throw new IOException("El enlace es una emisión en directo.");
        String savedInfoJson=data.optString("_info_json",null);
        data.remove("_info_json");
        if(usedDirect!=null){
            data.put("title","Video de X · "+source.split("/status/")[1].split("/")[0]);
            if(poster!=null)data.put("thumbnail",poster);
        }
        return new Video(data,source,url,alt,null,cookiePath,savedInfoJson);
    }
    String download(Video v,Options o,Report report)throws Exception{
        if(!v.list())return one(v,v.url,0,o,report);
        int total=o.selection.cardinality(),done=0,missed=0,warnings=0;
        String last="";
        for(int i=o.selection.nextSetBit(0);i>=0;i=o.selection.nextSetBit(i+1)){
            check();
            Track t=v.tracks.get(i);
            String prefix=(done+missed+1)+" de "+total+"  ·  ";
            Report progress=(text,p)->report.update(prefix+text,p);
            progress.update(t.title,-1);
            try{
                String note=one(v,t.url,t.number,o,progress);
                if(note.contains(" · "))warnings++;
                done++;
            }catch(IOException e){
                check();
                last=e.getMessage();
                if(last==null||last.contains("space")||last.contains("carpeta")||last.contains("Falta FFmpeg"))throw e;
                missed++;
            }
        }
        if(done==0)throw new IOException(last);
        return done+" de "+total+" guardados en "+Storage.destination(v,o)+"."
            +(missed>0?" Fallaron "+missed+" pistas.":"")+(warnings>0?" "+warnings+" con extras incompletos.":"");
    }
    String one(Video v,String link,int number,Options o,Report report)throws Exception{
        File dir=new File(app.getCacheDir(),"descarga");
        try{
            JSONObject meta=(v.directUrl!=null)?v.info:null;
            String useInfo=(!v.list()&&v.directUrl==null)?v.infoJson:null;
            String rawOut=null;
            for(int attempt=0;attempt<3;attempt++){
                rm(dir);ensure(dir);
                try{
                    rawOut=run(link,v.alternate,o.job(v,number),v.cookies,v.directUrl,meta,attempt==0?useInfo:null,dir,report);
                    break;
                }catch(IOException ex){
                    check();
                    String low=(ex.getMessage()==null?"":ex.getMessage()).toLowerCase(Locale.ROOT);
                    boolean retryable=low.contains("403")||low.contains("forbidden")||low.contains("unable to download webpage")||low.contains("challenge");
                    if(!retryable||attempt==2)throw ex;
                    report.update("Reintentando descarga ("+(attempt+2)+"/3)…",-1);
                    try{Thread.sleep(1500);}catch(InterruptedException ie){check();}
                }
            }
            JSONObject result=new JSONObject(rawOut);
            File main=new File(result.getString("filepath"));
            if(!dir.getCanonicalFile().equals(main.getCanonicalFile().getParentFile())||!main.isFile()||main.length()==0)
                throw new IOException("No se encontró el archivo final.");
            report.update("Guardando en tu teléfono…",-1);
            JSONObject details=(JSONObject)result.remove("details");
            Video item=v.list()?new Video(details,link,link,false):v;
            return Storage.publish(app,dir,main,item,result,o,this,v,number);
        }finally{rm(dir);}
    }
}
