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
    static final String DESKTOP_UA="Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
    String targetUrl,post,id,dom,loginUrl,defaultMobileUa;
    boolean isX,desktopMode;
    WebView web;
    TextView hint,modeBtn;
    final List<String> media=new CopyOnWriteArrayList<>();

    static boolean isHttp(Uri u){
        return u!=null&&("https".equalsIgnoreCase(u.getScheme())||"http".equalsIgnoreCase(u.getScheme()))&&u.getHost()!=null&&u.getUserInfo()==null;
    }
    static boolean isStoreOrAppRedirect(Uri u){
        if(u==null)return true;
        String scheme=u.getScheme();
        if(scheme==null||(!scheme.equalsIgnoreCase("https")&&!scheme.equalsIgnoreCase("http")))return true;
        String host=u.getHost();
        if(host==null)return true;
        host=host.toLowerCase(Locale.ROOT);
        if(host.equals("play.google.com")||host.endsWith(".play.google.com")
            ||host.equals("market.android.com")||host.equals("apps.apple.com")
            ||host.equals("itunes.apple.com")||host.equals("onelink.me")||host.endsWith(".onelink.me"))return true;
        String path=u.getPath();
        if(path!=null){
            String lp=path.toLowerCase(Locale.ROOT);
            if((host.equals("tiktok.com")||host.endsWith(".tiktok.com"))&&(lp.equals("/download")||lp.startsWith("/download/")))return true;
        }
        return false;
    }
    static String loginUrlFor(String url,String dom){
        if("tiktok.com".equals(dom))return "https://www.tiktok.com/login/phone-or-email/email";
        if("instagram.com".equals(dom))return "https://www.instagram.com/accounts/login/";
        if("reddit.com".equals(dom))return "https://www.reddit.com/login/";
        return url;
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
    static boolean hasRequiredSessionCookie(String dom,Collection<String[]> values){
        if("x.com".equals(dom)){
            for(String[] e:values)if("auth_token".equals(e[1])||"twid".equals(e[1]))return true;
            return false;
        }
        if("tiktok.com".equals(dom)){
            for(String[] e:values)if("sessionid".equals(e[1])||"sessionid_ss".equals(e[1])||"sid_tt".equals(e[1]))return true;
            return false;
        }
        if("instagram.com".equals(dom)){
            for(String[] e:values)if("sessionid".equals(e[1])||"ds_user_id".equals(e[1]))return true;
            return false;
        }
        if("reddit.com".equals(dom)){
            for(String[] e:values)if("reddit_session".equals(e[1])||"token_v2".equals(e[1]))return true;
            return false;
        }
        return !values.isEmpty();
    }
    String exportCookies(){
        try{
            CookieManager cm=CookieManager.getInstance();
            cm.flush();
            List<String> probes;
            if(isX)probes=Arrays.asList("https://x.com","https://twitter.com");
            else if("tiktok.com".equals(dom))probes=Arrays.asList("https://www.tiktok.com","https://tiktok.com","https://m.tiktok.com");
            else if("instagram.com".equals(dom))probes=Arrays.asList("https://www.instagram.com","https://instagram.com");
            else if("reddit.com".equals(dom))probes=Arrays.asList("https://www.reddit.com","https://reddit.com","https://old.reddit.com");
            else if("youtube.com".equals(dom))probes=Arrays.asList("https://www.youtube.com","https://youtube.com","https://accounts.google.com");
            else probes=Arrays.asList(targetUrl,"https://"+dom);

            LinkedHashMap<String,String[]> entries=new LinkedHashMap<>();
            for(String probe:probes){
                String raw=cm.getCookie(probe);
                if(raw==null||raw.trim().isEmpty())continue;
                String host=Uri.parse(probe).getHost();
                if(host==null)continue;
                String cookieDom=host.startsWith("www.")?host.substring(3):host;
                if(cookieDom.startsWith("m.")&&cookieDom.length()>4)cookieDom=cookieDom.substring(2);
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
            if(!hasRequiredSessionCookie(dom,entries.values()))return null;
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

    void applyUserAgent(WebSettings s){
        if(desktopMode){
            s.setUserAgentString(DESKTOP_UA);
            s.setUseWideViewPort(true);
            s.setLoadWithOverviewMode(true);
        }else{
            String clean=defaultMobileUa==null?"":defaultMobileUa.replace("; wv","").replace("Version/4.0 ","");
            if(!clean.isEmpty())s.setUserAgentString(clean);
            s.setUseWideViewPort(true);
            s.setLoadWithOverviewMode(true);
        }
        if(modeBtn!=null)modeBtn.setText(desktopMode?"PC":"Móvil");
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
        dom=Engine.domainKey(targetUrl);
        loginUrl=loginUrlFor(targetUrl,dom);
        id=isX?post.split("/status/")[1].split("/")[0]:"";
        desktopMode=!isX;

        LinearLayout panel=column();insets(panel);setContentView(panel);
        LinearLayout top=row();padded(top,10,8);
        TextView head=text(isX?"Rifapru · X":"Rifapru · Sesión",16,PAPER,true);top.addView(head,lp(0,-2,1,0,0));
        modeBtn=button(desktopMode?"PC":"Móvil",false);
        modeBtn.setTextSize(12);
        modeBtn.setOnClickListener(v->{
            desktopMode=!desktopMode;
            applyUserAgent(web.getSettings());
            String cur=web.getUrl();
            web.loadUrl(cur!=null&&isHttp(Uri.parse(cur))?cur:targetUrl);
            hint.setText(desktopMode?"Modo web de escritorio activo.":"Modo móvil activo.");
        });
        top.addView(modeBtn);
        if(!loginUrl.equals(targetUrl)){
            TextView loginBtn=button("Login",false);
            loginBtn.setTextSize(12);
            loginBtn.setOnClickListener(v->web.loadUrl(loginUrl));
            top.addView(loginBtn,lp(-2,-2,0,4,0));
        }
        TextView logout=button("Salir",false);logout.setTextSize(12);logout.setOnClickListener(v->clearSession());
        top.addView(logout,lp(-2,-2,0,4,0));
        TextView again=button("Volver",false);again.setTextSize(12);again.setOnClickListener(v->web.loadUrl(targetUrl));
        top.addView(again,lp(-2,-2,0,4,0));
        TextView close=button("Cerrar",false);close.setTextSize(12);close.setOnClickListener(v->finish());
        top.addView(close,lp(-2,-2,0,4,0));
        add(panel,top,0);

        String initialHint;
        if(isX)initialHint="Inicia sesión en X si te lo pide (se guarda en Rifapru para videos +18). Luego pulsa «Usar este video».";
        else if("tiktok.com".equals(dom))initialHint="Inicia sesión en modo web (correo, usuario o teléfono). Se bloquean desvíos a Play Store.";
        else initialHint="Inicia sesión en el sitio si te lo pide (se guarda en Rifapru). Luego pulsa «Usar sesión y analizar».";
        hint=text(initialHint,13,MUTED,false);
        padded(hint,13,8);add(panel,hint,0);

        web=new WebView(this);panel.addView(web,lp(-1,0,1,0,0));
        TextView choose=button(isX?"Usar este video":"Usar sesión y analizar",true);
        choose.setOnClickListener(v->pick());
        LinearLayout.LayoutParams p=lp(-1,-2,0,12,10);p.rightMargin=dp(12);p.bottomMargin=dp(12);panel.addView(choose,p);

        WebSettings s=web.getSettings();
        defaultMobileUa=s.getUserAgentString();
        s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);s.setAllowContentAccess(false);
        s.setSupportZoom(true);s.setBuiltInZoomControls(true);s.setDisplayZoomControls(false);
        s.setSupportMultipleWindows(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        applyUserAgent(s);

        CookieManager.getInstance().setAcceptCookie(true);
        CookieManager.getInstance().setAcceptThirdPartyCookies(web,true);
        web.setWebViewClient(new WebViewClient(){
            public boolean shouldOverrideUrlLoading(WebView w,WebResourceRequest r){
                Uri u=r.getUrl();
                if(isStoreOrAppRedirect(u)){
                    if(r.isForMainFrame()){
                        hint.setText("Desvío a tienda bloqueado. Inicia sesión aquí en modo web.");
                    }
                    return true;
                }
                if(r.isForMainFrame()&&!isHttp(u))return true;
                return false;
            }
            public WebResourceResponse shouldInterceptRequest(WebView w,WebResourceRequest r){
                if(!isX)return null;
                Uri u=r.getUrl();
                if("video.twimg.com".equals(u.getHost())&&!key(u.toString(),false).isEmpty()&&media.size()<150)
                    media.add(u.toString());
                return null;
            }
        });

        boolean hasSession=Engine.savedCookies(this,targetUrl)!=null;
        String startUrl=("tiktok.com".equals(dom)&&!hasSession)?loginUrl:targetUrl;
        web.loadUrl(startUrl);
    }

    void clearSession(){
        media.clear();
        Engine.deleteSavedCookies(this,targetUrl);
        WebStorage.getInstance().deleteAllData();
        CookieManager.getInstance().removeAllCookies(ok->{
            CookieManager.getInstance().flush();
            if(!isFinishing()&&!isDestroyed()){
                hint.setText("Sesión cerrada.");
                web.loadUrl("tiktok.com".equals(dom)?loginUrl:targetUrl);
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
                hint.setText("Todavía no has iniciado sesión en "+dom+". Inicia sesión arriba (con correo, usuario o teléfono) y luego pulsa «Usar sesión y analizar».");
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
