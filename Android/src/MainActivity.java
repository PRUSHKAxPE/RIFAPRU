package app.rifapru.video;
import android.app.*;
import android.os.*;
import android.content.*;
import android.content.res.Configuration;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.graphics.drawable.*;
import android.net.Uri;
import android.provider.DocumentsContract;
import android.text.*;
import android.content.ClipboardManager;
import android.content.res.ColorStateList;
import android.view.*;
import android.view.inputmethod.*;
import android.widget.*;
import java.io.*;
import java.net.*;
import java.util.*;
import java.util.regex.*;

public class MainActivity extends Design {
    RifapruApp app;
    SharedPreferences prefs;
    Sky sky;
    Glyph motion,full;
    EditText link;
    TextView paste,destination,change,action,status,details,site,title,byline;
    ImageView photo;
    ConfigPanel config;
    TextView preferences;
    ProgressBar bar;
    ScrollView scroll;
    Engine.Video showing;
    boolean immersive,building;

    public void onCreate(Bundle b){
        super.onCreate(b);
        app=(RifapruApp)getApplication();
        prefs=getSharedPreferences("rifapru",0);
        app.screen=this;
        build();
        if(b==null){
            shared(getIntent());
            new Handler(Looper.getMainLooper()).postDelayed(()->{
                if(!isFinishing()&&!isDestroyed())Updater.checkAsync(this,false);
            },2000);
        }
    }
    public void onNewIntent(Intent i){super.onNewIntent(i);setIntent(i);shared(i);}
    void shared(Intent i){
        if(!Intent.ACTION_SEND.equals(i.getAction()))return;
        if(app.busy){toast("Espera a que termine la operación actual.");return;}
        String s=i.getStringExtra(Intent.EXTRA_TEXT);
        if(s!=null)put(s);
    }
    void put(String s){
        Matcher m=Pattern.compile("https?://[^\\s<>\"\\u200B]+",Pattern.CASE_INSENSITIVE).matcher(s);
        link.setText(m.find()?m.group().replaceAll("[.,;!]+$",""):s.trim());
        link.setSelection(link.length());dismissKeyboard();scroll.smoothScrollTo(0,0);
    }
    public void onConfigurationChanged(Configuration c){super.onConfigurationChanged(c);build();}
    public void onDestroy(){if(app.screen==this)app.screen=null;super.onDestroy();}
    void toast(String s){Toast.makeText(this,s,Toast.LENGTH_SHORT).show();}
    void dismissKeyboard(){
        getSystemService(InputMethodManager.class).hideSoftInputFromWindow(link.getWindowToken(),0);link.clearFocus();
    }
    void build(){
        building=true;
        boolean wide=width()>=690;
        sky=new Sky(prefs.getBoolean("movimiento",android.animation.ValueAnimator.areAnimatorsEnabled()));
        insets(sky);
        scroll=new ScrollView(this);scroll.setFillViewport(true);scroll.setVerticalScrollBarEnabled(false);
        sky.addView(scroll,new FrameLayout.LayoutParams(-1,-1));
        LinearLayout page=column();
        int pad=dp(wide?26:tight()?14:19);
        page.setPadding(pad,dp(14),pad,dp(14));
        page.setFocusableInTouchMode(true);
        scroll.addView(page,new ScrollView.LayoutParams(-1,-2));
        LinearLayout header=row();add(page,header,0);
        ImageView brand=new ImageView(this);brand.setImageResource(R.drawable.logo);
        header.addView(brand,lp(dp(43),dp(43),0,0,0));
        TextView name=text("Rifapru",23,PAPER,true);name.setTypeface(Typeface.DEFAULT_BOLD);
        header.addView(name,lp(0,-2,1,10,0));
        Glyph open=new Glyph("folder","Abrir carpeta");open.setOnClickListener(v->openFolder());
        motion=new Glyph("spark","Fondo interactivo");motion.setOnClickListener(v->{
            sky.motion(!sky.motion);prefs.edit().putBoolean("movimiento",sky.motion).apply();syncMotion();
            toast(sky.motion?"Fondo interactivo activado":"Fondo interactivo desactivado");
        });
        full=new Glyph("full","Pantalla completa");full.setOnClickListener(v->{immersive=!immersive;fullscreen();});
        for(Glyph g:new Glyph[]{open,motion,full})header.addView(g,lp(dp(40),dp(40),0,tight()?5:8,0));
        syncMotion();
        LinearLayout headline=row();add(page,headline,14);
        headline.addView(text("Nueva descarga",tight()?19:22,PAPER,true),lp(0,-2,1,0,0));
        preferences=button("Preferencias",false);preferences.setTextSize(13);
        preferences.setOnClickListener(v->ConfigPanel.preferences(this));
        headline.addView(preferences,lp(-2,-2,0,4,0));
        LinearLayout input=row();input.setBackground(box(0xf6191b2e,0xff655986,15));padded(input,6,6);
        add(page,input,11);
        input.addView(icon("link"),lp(dp(35),dp(38),0,0,0));
        link=new EditText(this);link.setHint("Enlace de video o lista");link.setHintTextColor(0xffa7a7c3);link.setTextSize(15);link.setTextColor(PAPER);
        link.setBackground(null);link.setSingleLine(true);link.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_URI|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        link.setImeOptions(EditorInfo.IME_ACTION_GO);link.setText(app.link);link.setPadding(dp(3),0,dp(3),0);
        link.setOnEditorActionListener((v,id,event)->{if(id==EditorInfo.IME_ACTION_GO){dismissKeyboard();app.run(false,null,null);return true;}return false;});
        link.addTextChangedListener(new TextWatcher(){
            public void beforeTextChanged(CharSequence s,int a,int b,int c){}
            public void onTextChanged(CharSequence s,int a,int b,int c){}
            public void afterTextChanged(Editable s){if(!building&&!app.busy)app.reset(s.toString());}
        });
        input.addView(link,lp(0,dp(42),1,0,0));
        paste=button("Pegar",false);
        paste.setOnClickListener(v->{
            if(link.length()>0){link.setText("");link.requestFocus();return;}
            ClipboardManager clip=getSystemService(ClipboardManager.class);
            ClipData data=clip.getPrimaryClip();
            if(data==null||data.getItemCount()==0||data.getItemAt(0).getText()==null){toast("Copia primero un enlace.");return;}
            put(data.getItemAt(0).getText().toString());
        });
        input.addView(paste,lp(-2,dp(40),0,3,0));
        LinearLayout panels=wide?row():column();
        panels.setGravity(Gravity.TOP);
        add(page,panels,16);
        FrameLayout frame=new FrameLayout(this);frame.setBackground(box(CARD,0,18));frame.setClipToOutline(true);
        panels.addView(frame,wide?lp(0,dp(288),1,0,0):lp(-1,dp(Math.min(253,Math.max(155,(int)(width()*.46)))),0,0,0));
        photo=new ImageView(this);photo.setScaleType(ImageView.ScaleType.CENTER_CROP);
        photo.setImageResource(R.drawable.landscape);photo.setScaleX(1.07f);photo.setScaleY(1.07f);
        frame.addView(photo,new FrameLayout.LayoutParams(-1,-1));sky.photo=photo;
        View shade=new View(this);shade.setBackground(new GradientDrawable(GradientDrawable.Orientation.TOP_BOTTOM,new int[]{0x200d1024,0x080d1024,0xfa090b20}));
        frame.addView(shade,new FrameLayout.LayoutParams(-1,-1));
        site=text("Vista previa",11,PAPER,true);line(site);site.setMaxWidth(dp(230));site.setBackground(box(0xb513112c,0x39ffffff,16));padded(site,11,6);
        FrameLayout.LayoutParams tag=new FrameLayout.LayoutParams(-2,-2,Gravity.TOP|Gravity.LEFT);tag.setMargins(dp(14),dp(13),0,0);frame.addView(site,tag);
        LinearLayout captions=column();padded(captions,17,16);
        title=text("",19,PAPER,true);title.setMaxLines(2);title.setEllipsize(TextUtils.TruncateAt.END);
        byline=text("",12,0xffdbdaf3,false);line(byline);
        add(captions,title,0);add(captions,byline,5);
        frame.addView(captions,new FrameLayout.LayoutParams(-1,-2,Gravity.BOTTOM));
        LinearLayout settings=column();settings.setBackground(box(CARD,LINE,18));
        padded(settings,tight()||wide?14:17,16);
        panels.addView(settings,wide?lp(0,-2,1.12f,16,0):lp(-1,-2,0,0,14));
        config=new ConfigPanel(this,settings,null);
        add(settings,text("Guardar en",13,PAPER,true),7);
        LinearLayout dest=row();dest.setBackground(box(BOX,LINE,11));padded(dest,5,4);add(settings,dest,7);
        destination=text("",13,MUTED,false);line(destination);destination.setEllipsize(TextUtils.TruncateAt.MIDDLE);
        dest.addView(destination,lp(0,-2,1,7,0));destination.setOnClickListener(v->openFolder());
        change=button("Cambiar",false);change.setTextSize(12);change.setMinHeight(dp(34));change.setOnClickListener(v->pickFolder());
        dest.addView(change,lp(-2,dp(34),0,5,0));
        page.addView(new Space(this),lp(-1,0,1,0,0));
        bar=new ProgressBar(this,null,android.R.attr.progressBarStyleHorizontal);bar.setMax(100);
        page.addView(bar,lp(-1,dp(8),0,0,12));
        status=text("",13,MUTED,false);add(page,status,10);
        details=text("",13,LILAC,true);details.setPadding(0,dp(5),0,dp(6));
        details.setOnClickListener(v->{if(app.saved)openLast();else alert("Detalles",app.error);});add(page,details,0);
        action=button("Analizar enlace   →",true);
        action.setOnClickListener(v->{
            dismissKeyboard();
            if(app.busy){app.cancel();return;}
            if(app.offerX){
                String raw=app.link.trim();
                String target=Engine.post(raw)!=null?Engine.post(raw):raw;
                Intent i=new Intent(this,XActivity.class).putExtra("post",target);
                startActivityForResult(i,502);return;
            }
            if(app.video!=null && Build.VERSION.SDK_INT>=33 && checkSelfPermission("android.permission.POST_NOTIFICATIONS")!=PackageManager.PERMISSION_GRANTED && !prefs.getBoolean("asked",false)){
                prefs.edit().putBoolean("asked",true).apply();requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"},503);return;
            }
            app.run(app.video!=null,null,null);
        });
        add(page,action,12);
        setContentView(sky);page.requestFocus();showing=null;building=false;fullscreen();render();
    }
    void syncMotion(){motion.color=sky.motion?LILAC:0xff77788a;motion.invalidate();}
    void fullscreen(){
        if(Build.VERSION.SDK_INT>=30){
            WindowInsetsController controller=getWindow().getInsetsController();
            if(controller!=null){
                controller.setSystemBarsBehavior(WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
                if(immersive)controller.hide(WindowInsets.Type.systemBars());else controller.show(WindowInsets.Type.systemBars());
            }
        }else getWindow().getDecorView().setSystemUiVisibility(immersive?5894:1280);
        full.setContentDescription(immersive?"Salir de pantalla completa":"Pantalla completa");
    }
    public void onRequestPermissionsResult(int request,String[] names,int[] grants){
        super.onRequestPermissionsResult(request,names,grants);
        if(request==503&&app.video!=null)app.run(true,null,null);
    }
    void pickFolder(){
        new AlertDialog.Builder(this).setTitle("Guardar en").setItems(new String[]{"Descargas / Rifapru","Elegir otra carpeta…"},(d,i)->{
            if(i==0)setFolder(null);else startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE).addFlags(67),501);
        }).show();
    }
    void setFolder(Uri u){
        Uri old=app.options.folder;
        if(old!=null&&!old.equals(u))try{getContentResolver().releasePersistableUriPermission(old,3);}catch(Exception ignored){}
        app.options.folder=u;
        prefs.edit().putString("folder",u==null?null:u.toString()).apply();render();
    }
    protected void onActivityResult(int code,int result,Intent data){
        super.onActivityResult(code,result,data);
        if(result!=RESULT_OK||data==null)return;
        if(code==501&&data.getData()!=null){
            try{
                getContentResolver().takePersistableUriPermission(data.getData(),data.getFlags()&3);
                setFolder(data.getData());
            }catch(Exception ex){toast("No se pudo usar la carpeta.");}
        }else if(code==502){
            String cookies=data.getStringExtra("cookies");
            String media=data.getStringExtra("media");
            if(cookies!=null||(media!=null&&media.startsWith("https://video.twimg.com/")))
                app.run(false,media,data.getStringExtra("poster"),cookies);
        }
    }
    void openFolder(){
        Uri dest=app.options.folder;
        Uri folder=dest==null?DocumentsContract.buildDocumentUri("com.android.externalstorage.documents","primary:"+Storage.PATH):DocumentsContract.buildDocumentUriUsingTree(dest,DocumentsContract.getTreeDocumentId(dest));
        try{startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(folder,DocumentsContract.Document.MIME_TYPE_DIR).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));}
        catch(Exception e){try{startActivity(new Intent(android.app.DownloadManager.ACTION_VIEW_DOWNLOADS));}catch(Exception ex){alert("Carpeta de destino",Storage.label(dest));}}
    }
    void openLast(){
        String u=prefs.getString("ultimo",null);if(u==null)return;
        try{startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(Uri.parse(u),prefs.getString("mime","video/*")).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));}
        catch(Exception e){openFolder();}
    }
    void render(){
        if(building)return;
        boolean busy=app.busy;
        Engine.Video v=app.video;
        for(View c:new View[]{link,paste,change,preferences})c.setEnabled(!busy);
        paste.setText(link.length()==0?"Pegar":"Borrar");
        config.sync();
        destination.setText(Storage.label(app.options.folder));
        bar.setVisibility(busy?View.VISIBLE:View.GONE);bar.setIndeterminate(app.progress<0);if(app.progress>=0)bar.setProgress(app.progress);
        status.setText(app.status);status.setVisibility(app.status.isEmpty()?View.GONE:View.VISIBLE);
        status.setTextColor(app.saved?0xff88e3cb:app.error.isEmpty()?MUTED:0xffffb0b4);
        details.setText(app.saved?"Abrir último archivo":"Ver detalles");details.setVisibility(app.saved||!app.error.isEmpty()?View.VISIBLE:View.GONE);
        boolean isXLink=Engine.post(app.link.trim())!=null;
        action.setText(busy?"Cancelar":app.offerX?(isXLink?"Abrir en X":"Iniciar sesión en el sitio"):v==null?"Analizar enlace   →" :v.list()?"↓   Descargar selección ("+app.options.selection.cardinality()+")":app.options.audio?"↓   Descargar audio":"↓   Descargar video");
        face(action,busy?0xff4b293d:LILAC,0,15);action.setTextColor(busy?0xffffb9c5:INK);
        if(v==null){
            if(showing!=null)photo.setImageResource(R.drawable.landscape);
            showing=null;
            site.setText(app.offerX?(isXLink?"X.COM":"SESIÓN"):"Vista previa");
            title.setText(app.offerX?(isXLink?"Video de X":"Contenido con sesión"):"Tu vista previa aparecerá aquí");
            byline.setText(app.offerX?"Inicia sesión una vez; quedará guardada para videos +18.":"YouTube, Instagram, Facebook, X y más sitios");
        }else if(showing!=v){
            showing=v;
            site.setText(Uri.parse(v.source).getHost().toUpperCase(Locale.ROOT));
            title.setText(v.info.optString("title","Video sin título"));
            List<String> fields=new ArrayList<>();
            String author=Engine.value(v.info,"uploader");if(author.isEmpty())author=Engine.value(v.info,"channel");
            if(!author.isEmpty())fields.add(author);
            String duration=Engine.value(v.info,"duration_string");if(!duration.isEmpty())fields.add(duration.contains(":")?duration:duration+" s");
            if(v.list())fields.add(0,v.tracks.size()+" pistas");
            if(v.choices.size()>1)fields.add(v.choices.size()==2?"1 resolución":(v.choices.size()-1)+" resoluciones");
            byline.setText(TextUtils.join("  ·  ",fields));
            thumbnail(v,photo);
            scroll.post(()->scroll.smoothScrollTo(0,Math.max(0,dp(122))));
        }
    }
    void thumbnail(Engine.Video video,ImageView view){
        String address=Engine.value(video.info,"thumbnail");
        if(!address.startsWith("https://"))return;
        new Thread(()->{
            try{
                URLConnection c=new URL(address).openConnection();
                c.setConnectTimeout(8500);c.setReadTimeout(8500);
                try(InputStream in=c.getInputStream();ByteArrayOutputStream out=new ByteArrayOutputStream()){
                    byte[] buf=new byte[16384];int n;
                    while((n=in.read(buf))!=-1){if(out.size()+n>6000000)return;out.write(buf,0,n);}
                    byte[] b=out.toByteArray();
                    BitmapFactory.Options opt=new BitmapFactory.Options();opt.inJustDecodeBounds=true;
                    BitmapFactory.decodeByteArray(b,0,b.length,opt);opt.inJustDecodeBounds=false;
                    opt.inSampleSize=1;while(Math.max(opt.outWidth,opt.outHeight)/opt.inSampleSize>1800)opt.inSampleSize*=2;
                    Bitmap img=BitmapFactory.decodeByteArray(b,0,b.length,opt);
                    if(img!=null)runOnUiThread(()->{if(showing==video&&view==photo&&!isDestroyed())view.setImageBitmap(img);});
                }
            }catch(Exception ignored){}
        }).start();
    }
}
