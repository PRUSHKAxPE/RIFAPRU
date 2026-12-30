package app.rifapru.video;

import android.content.SharedPreferences;
import android.net.Uri;
import org.json.*;
import java.util.*;

final class Options {
    static final String[] AUDIO={"Original","MP3","M4A (MP4)","Opus"};
    static final String[] TYPES={"","mp3","m4a","opus"};
    static final String[] VIDEO={"Automático","MP4","MKV"};
    static final int[] RATES={0,64,96,128,160,192,256,320};
    static final int[] HEIGHTS={0,2160,1440,1080,720,480,360};
    static final int[] LIMITS={0,256,192,160,128,96,64};
    static final String[] SUB={"SRT separado","VTT separado","Incrustar en video"};
    boolean audio,meta,cover,subs,tags,art,album,trim;
    int format,type,rate,limit,height,subtype,index,sound,start,end;
    Uri folder;
    LinkedHashSet<String> langs=new LinkedHashSet<>();
    BitSet selection=new BitSet();

    Options(SharedPreferences p){
        String dest=p.getString("folder",null);
        if(dest!=null)folder=Uri.parse(dest);
        audio=p.getBoolean("audio",false);meta=p.getBoolean("meta",true);
        cover=p.getBoolean("cover",false);subs=p.getBoolean("subs",false);
        tags=p.getBoolean("tags",true);art=p.getBoolean("art",true);
        format=p.getInt("format",0);type=p.getInt("type",0);
        rate=p.getInt("rate",0);limit=p.getInt("limit",0);
        height=p.getInt("height",0);subtype=p.getInt("subtype",0);
        langs.addAll(p.getStringSet("langs",new HashSet<>(Arrays.asList("es","en"))));
    }
    void save(SharedPreferences p){
        p.edit().putBoolean("audio",audio).putBoolean("meta",meta).putBoolean("cover",cover)
            .putBoolean("subs",subs).putBoolean("tags",tags).putBoolean("art",art)
            .putInt("format",format).putInt("type",type).putInt("rate",rate).putInt("limit",limit)
            .putInt("height",height).putInt("subtype",subtype).putStringSet("langs",new HashSet<>(langs)).apply();
    }
    void prepare(Engine.Video v){
        if(v.list()){
            selection.set(0,v.tracks.size());
            return;
        }
        if("none".equals(Engine.value(v.info,"vcodec")))audio=true;
        if(height>0)for(int i=1;i<v.choices.size();i++){
            Engine.Choice c=v.choices.get(i);
            if((c.w>0?Math.min(c.w,c.h):c.h)<=HEIGHTS[height]){index=i;break;}
        }
        if(limit>0)for(int i=1;i<v.sounds.size();i++){
            int kb=v.sounds.get(i).kb;
            if(kb>0&&kb<=LIMITS[limit]){sound=i;break;}
        }
        LinkedHashSet<String> matches=new LinkedHashSet<>();
        for(String lang:langs){
            String match=preferredLanguage(v.languages.keySet(),lang);
            if(match!=null)matches.add(match);
        }
        langs=matches;
        if(langs.isEmpty())subs=false;
    }
    static String preferredLanguage(Set<String> available,String lang){
        for(String prefix:new String[]{"m:","a:"}){
            String key=prefix+lang;
            if(available.contains(key))return key;
            for(String code:available)if(code.startsWith(key+"-"))return code;
        }
        return null;
    }
    String validate(Engine.Video v){
        if(v.list()&&selection.isEmpty())return "Selecciona al menos una pista.";
        if(subs&&langs.isEmpty())return "Elige un idioma para los subtítulos.";
        if(trim&&(start<0||end<=start))return "El fin debe ser posterior al inicio.";
        if(trim&&v.info.optDouble("duration",0)>0&&end>Math.ceil(v.info.optDouble("duration")))return "El corte supera la duración.";
        return null;
    }
    String selector(Engine.Video v){
        if(audio){
            if(sound>0)return v.sounds.get(sound).id;
            if(v.list()&&limit>0)return "ba[abr<="+LIMITS[limit]+"]/wa/b";
            return "ba/b";
        }
        if(v.list()&&height>0){
            String f="[height<="+HEIGHTS[height]+"]";
            return "bv*"+f+"+ba/b"+f+"/bv"+f+"/wv+ba/w";
        }
        return v.choices.get(index).selector();
    }
    JSONObject job(Engine.Video v,int number)throws JSONException{
        return new JSONObject().put("audio",audio).put("selector",selector(v)).put("format",format)
            .put("audioType",TYPES[type]).put("rate",type==0?0:RATES[rate])
            .put("tags",tags).put("art",audio&&art).put("cover",cover)
            .put("album",album?v.name():"").put("number",album?number:0)
            .put("langs",subs?new JSONArray(langs):new JSONArray()).put("subtype",subtype==1?"vtt":"srt")
            .put("embed",!audio&&subtype==2).put("start",trim?start:0).put("end",trim?end:0);
    }
    static String time(int seconds){
        return String.format(Locale.ROOT,"%02d:%02d:%02d",seconds/3600,seconds/60%60,seconds%60);
    }
    static int seconds(String text){
        String s=text.trim();
        if(!s.matches("(?:[0-9]{1,3}:)?[0-5]?[0-9]:[0-5][0-9]"))return -1;
        int total=0;
        for(String part:s.split(":"))total=total*60+Integer.parseInt(part);
        return total;
    }
}
