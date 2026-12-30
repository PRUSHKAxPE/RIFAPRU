package app.rifapru.video;
import android.os.*;
import android.content.*;
import android.net.Uri;
import android.view.*;
import android.widget.*;
import android.webkit.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.CopyOnWriteArrayList;
import java.util.regex.*;
import org.json.*;

public class XActivity extends Design {
    String targetUrl,post,id;
    boolean isX;
    WebView web;
    TextView hint;
    final List<String> media=new CopyOnWriteArrayList<>();

    static boolean isHttp(Uri u){
        return u!=null&&("https".equalsIgnoreCase(u.getScheme())||"http".equalsIgnoreCase(u.getScheme()))&&u.getHost()!=null&&u.getUserInfo()==null;
    }
    static boolean trustedX(Uri u){
        return u!=null&&"https".equals(u.getScheme())&&(u.getPort()==-1||u.getPort()==443)&&u.getUserInfo()==null&&
            Arrays.asList("x.com","twitter.com","www.x.com","www.twitter.com","mobile.x.com").contains(u.getHost());
    }
    static String key(String s,boolean poster){
        if(s==null)return "";
        Uri u=Uri.parse(s);
        if(!"https".equals(u.getScheme())||!(poster?"pbs.twimg.com":"video.twimg.com").equals(u.getHost())||u.getUserInfo()!=null||u.getPort()!=-1)return "";
        String p=u.getPath();
        if(p==null||(!poster&&!p.matches(".*\\.(mp4|m3u8)")))return "";
        Matcher m=Pattern.compile(poster
            ?"^/(ext_tw_video_thumb|amplify_video_thumb|tweet_video_thumb)/(\\d{5,20})/"
            :"^/(ext_tw_video|amplify_video|tweet_video)/(\\d{5,20})/").matcher(p);
        return m.find()?m.group(2):"";
    }
    static String sanitizeCookie(String v){
        if(v==null)return "";
        return v.replace("\t"," ").replace("\r","").replace("\n","").trim();
    }
    String exportCookies(){
        try{
            CookieManager cm=CookieManager.getInstance();
            cm.flush();
            String dom=Engine.domainKey(targetUrl);
            List<String> probes;
            if(isX)probes=Arrays.asList("https://x.com","https://twitter.com");
            else if("youtube.com".equals(dom))probes=Arrays.asList("https://www.youtube.com","https://youtube.com","https://accounts.google.com");
            else probes=Arrays.asList(targetUrl,"https://"+dom);

            LinkedHashMap<String,String[]> entries=new LinkedHashMap<>();
            for(String probe:probes){
                String raw=cm.getCookie(probe);
                if(raw==null||raw.trim().isEmpty())continue;
                String host=Uri.parse(probe).getHost();
                if(host==null)continue;
                String cookieDom=host.startsWith("www.")?host.substring(3):host;
                if(!cookieDom.startsWith("."))cookieDom="."+cookieDom;
                for(String pair:raw.split(";")){
                    int eq=pair.indexOf('=');
                    if(eq<=0)continue;
                    String name=sanitizeCookie(pair.substring(0,eq));
                    String val=sanitizeCookie(pair.substring(eq+1));
                    if(name.isEmpty())continue;
                    entries.put(cookieDom+"\t"+name,new String[]{cookieDom,name,val});
                }
            }
            if(entries.isEmpty())return null;
            if(isX){
                boolean hasAuth=false;
                for(String[] e:entries.values()){
                    if("auth_token".equals(e[1])||"twid".equals(e[1])){hasAuth=true;break;}
                }
                if(!hasAuth)return null;
            }
            StringBuilder sb=new StringBuilder();
            sb.append("# Netscape HTTP Cookie File\n");
            sb.append("# Generado por Rifapru desde la sesion integrada\n");
            for(String[] e:entries.values()){
                sb.append(e[0]).append("\tTRUE\t/\tTRUE\t0\t").append(e[1]).append('\t').append(e[2]).append('\n');
            }
            File dest=Engine.cookieFile(this,targetUrl);
            File tmp=new File(dest.getParentFile(),dest.getName()+".tmp");
            try(FileOutputStream out=new FileOutputStream(tmp)){
                out.write(sb.toString().getBytes(StandardCharsets.UTF_8));
            }
            if(dest.exists())dest.delete();
            if(!tmp.renameTo(dest)){
                try(FileInputStream in=new FileInputStream(tmp);FileOutputStream out=new FileOutputStream(dest)){
                    byte[] buf=new byte[8192];int n;
                    while((n=in.read(buf))!=-1)out.write(buf,0,n);
                }
                tmp.delete();
            }
            return dest.getAbsolutePath();
        }catch(Exception ignored){return null;}
    }

    public void onCreate(Bundle saved){
        super.onCreate(saved);
        String raw=getIntent().getStringExtra("post");
        if(raw==null)raw=getIntent().getStringExtra("url");
        if(raw==null||!Engine.valid(raw.trim())){finish();return;}
        raw=raw.trim();
        post=Engine.post(raw);
        isX=post!=null;
        targetUrl=isX?post:raw;
        id=isX?post.split("/status/")[1].split("/")[0]:"";

        LinearLayout panel=column();insets(panel);setContentView(panel);
        LinearLayout top=row();padded(top,12,10);
        TextView head=text(isX?"Rifapru  ·  X":"Rifapru  ·  Sesión",18,PAPER,true);top.addView(head,lp(0,-2,1,0,0));
        TextView logout=button("Salir",false);logout.setOnClickListener(v->clearSession());
        top.addView(logout);
        TextView again=button("Volver",false);again.setOnClickListener(v->web.loadUrl(targetUrl));
        top.addView(again,lp(-2,-2,0,6,0));
        TextView close=button("Cerrar",false);close.setOnClickListener(v->finish());
        top.addView(close,lp(-2,-2,0,6,0));
        add(panel,top,0);

        hint=text(isX
            ?"Inicia sesión en X si te lo pide (se guarda en Rifapru para videos +18). Luego pulsa «Usar este video»."
            :"Inicia sesión en el sitio si te lo pide (se guarda en Rifapru). Luego pulsa «Usar sesión y analizar».",
            13,MUTED,false);
        padded(hint,13,8);add(panel,hint,0);

        web=new WebView(this);panel.addView(web,lp(-1,0,1,0,0));
        TextView choose=button(isX?"Usar este video":"Usar sesión y analizar",true);
        choose.setOnClickListener(v->pick());
        LinearLayout.LayoutParams p=lp(-1,-2,0,12,10);p.rightMargin=dp(12);p.bottomMargin=dp(12);panel.addView(choose,p);

        WebSettings s=web.getSettings();
        s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);s.setAllowContentAccess(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        CookieManager.getInstance().setAcceptCookie(true);
        CookieManager.getInstance().setAcceptThirdPartyCookies(web,true);
        web.setWebViewClient(new WebViewClient(){
            public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){
                return r.isForMainFrame()&&!isHttp(r.getUrl());
            }
            public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
                if(!isX)return null;
                Uri u=r.getUrl();
                if("video.twimg.com".equals(u.getHost())&&!key(u.toString(),false).isEmpty()&&media.size()<150)
                    media.add(u.toString());
                return null;
            }
        });
        web.loadUrl(targetUrl);
    }

    void clearSession(){
        media.clear();
        Engine.deleteSavedCookies(this,targetUrl);
        WebStorage.getInstance().deleteAllData();
        CookieManager.getInstance().removeAllCookies(ok->{
            CookieManager.getInstance().flush();
            if(!isFinishing()&&!isDestroyed()){
                hint.setText("Sesión cerrada.");
                web.loadUrl(targetUrl);
            }
        });
    }

    void pick(){
        String cookiePath=exportCookies();
        if(!isX){
            if(cookiePath!=null){
                setResult(RESULT_OK,new Intent().putExtra("cookies",cookiePath));
                finish();
            }else{
                hint.setText("Inicia sesión en el sitio y pulsa «Usar sesión y analizar».");
            }
            return;
        }
        String u=web.getUrl();
        boolean onPost=u!=null&&trustedX(Uri.parse(u))&&Uri.parse(u).getPath().matches(".*/status/"+id+"(/.*)?");
        if(!onPost){
            if(cookiePath!=null){
                setResult(RESULT_OK,new Intent().putExtra("cookies",cookiePath));
                finish();
            }else{
                hint.setText("Inicia sesión en X o pulsa «Volver» y reproduce el video de esa publicación.");
            }
            return;
        }
        String js="(()=>{const a=Array.from(document.querySelectorAll('article')).find(b=>Array.from(b.querySelectorAll('time')).some(t=>{const an=t.closest('a');return an&&an.pathname&&an.pathname.endsWith('/status/"+id+"');}));"+
            "const vs=Array.from((a||document).querySelectorAll('video')).filter(v=>{const r=v.getBoundingClientRect();return r.width>0&&r.height>0&&r.bottom>0&&r.top<innerHeight&&(v.readyState>=1||v.currentTime>0)&&!v.mediaKeys&&(a||!v.closest('article'));});"+
            "const ps=vs.filter(v=>!v.paused),v=ps.length>=1?ps[0]:vs.length>=1?vs[0]:null;if(!v)return null;"+
            "const pl=v.closest('[data-testid=videoPlayer]');const im=pl?pl.querySelector('img'):null;"+
            "return [v.poster||(im?im.src:'')||'',v.currentSrc||'',...performance.getEntriesByType('resource').map(r=>r.name).filter(n=>n&&n.startsWith('https://video.twimg.com/')).slice(-90)];})()";
        web.evaluateJavascript(js,r->{
            String selected=null,poster=null;
            try{
                if(r!=null&&!"null".equals(r)){
                    JSONArray pair=new JSONArray(r);
                    poster=pair.getString(0);
                    String match=key(poster,true);
                    if(match.isEmpty())match=key(pair.getString(1),false);
                    if(!match.isEmpty()){
                        List<String> all=new ArrayList<>(media);
                        for(int i=1;i<pair.length();i++)all.add(pair.getString(i));
                        int score=Integer.MAX_VALUE;
                        for(String url:all)if(match.equals(key(url,false))){
                            Uri path=Uri.parse(url);
                            int value=path.getPathSegments().size()+(path.getPath().toLowerCase(Locale.ROOT).endsWith(".mp4")?0:100);
                            if(value<score){score=value;selected=url;}
                        }
                    }
                }
            }catch(Exception ignored){}
            if(cookiePath!=null||selected!=null){
                Intent result=new Intent();
                if(cookiePath!=null)result.putExtra("cookies",cookiePath);
                if(selected!=null)result.putExtra("media",selected);
                if(poster!=null&&!key(poster,true).isEmpty())result.putExtra("poster",poster);
                setResult(RESULT_OK,result);
                finish();
            }else{
                hint.setText("Inicia sesión en X o deja visible el video antes de pulsar «Usar este video».");
            }
        });
    }
    public void onDestroy(){
        if(web!=null){
            CookieManager.getInstance().flush();
            web.stopLoading();
            ((ViewGroup)web.getParent()).removeView(web);
            web.destroy();
            media.clear();
        }
        super.onDestroy();
    }
}
