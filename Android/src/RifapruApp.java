package app.rifapru.video;
import android.app.*;
import android.content.*;
import android.os.*;
import android.webkit.WebView;
import java.util.*;
import java.util.concurrent.*;

public class RifapruApp extends Application {
    final Handler ui=new Handler(Looper.getMainLooper());
    final ExecutorService queue=Executors.newSingleThreadExecutor();
    Engine engine;
    Engine.Video video;
    Options options;
    String link="",status="",error="";
    int progress=-1;
    boolean busy, saving,offerX,saved;
    MainActivity screen;
    int generation;
    public void onCreate(){
        super.onCreate();
        if(getProcessName().endsWith(":visor")){WebView.setDataDirectorySuffix("visor");return;}
        engine=new Engine(this);
        options=defaults();
    }
    Options defaults(){return new Options(getSharedPreferences("rifapru",0));}
    void render(){if(screen!=null)screen.render();}
    void reset(String s){
        link=s;video=null;offerX=saved=false;options=defaults();error=status="";progress=-1;render();
    }
    void run(boolean download,String direct,String poster){run(download,direct,poster,null);}
    void run(boolean download,String direct,String poster,String cookies){
        if(busy)return;
        final String raw=link.trim();
        if(!Engine.valid(raw)){status="Pega un enlace completo que empiece por https:// o http://.";render();return;}
        if(!download)reset(raw);else if(video==null)return;
        if(download){String issue=options.validate(video);if(issue!=null){status=issue;render();return;}}
        final int ticket=++generation;
        busy=true;saving=download;saved=false;engine.cancelled=false;offerX=false;
        progress=-1;error="";status=download?"Preparando la descarga…":"Analizando el enlace…";
        render();
        if(download){
            try{startForegroundService(new Intent(this,DownloadService.class));}
            catch(RuntimeException e){busy=saving=false;status="Abre Rifapru y vuelve a intentarlo.";render();return;}
        }
        queue.execute(()->{
            Engine.Report report=(s,p)->ui.post(()->{
                if(ticket!=generation||!busy||engine.cancelled)return;
                status=s;progress=p;render();
                if(download)DownloadService.report(this,s,p);
            });
            try{
                Engine.Video result=download?video:engine.analyze(raw,direct,poster,cookies,report);
                String note=download?engine.download(result,options,report):
                    result.list()?"Selecciona las pistas que quieres guardar.":"Revisa las opciones antes de descargar.";
                ui.post(()->{
                    if(!download)options.prepare(result);
                    video=result;saved=download;status=note;progress=download?100:-1;
                    finish();
                });
            }catch(Exception ex){
                ui.post(()->{
                    progress=-1;
                    if(engine.cancelled||ex instanceof CancellationException)status=download?"Descarga cancelada.":"Análisis cancelado.";
                    else{
                        String msg=ex.getMessage()==null?ex.toString():ex.getMessage();
                        error=msg.replaceAll("https?://[^\\s]+","[enlace]");
                        String lower=msg.toLowerCase(Locale.ROOT);
                        if(!download&&!lower.contains("drm")&&(Engine.post(raw)!=null||Engine.isAuthOrAgeError(msg))){
                            offerX=true;
                            status=Engine.post(raw)!=null
                                ?"X restringió este video (posible restricción de edad o sesión). Pulsa «Abrir en X» para iniciar sesión una vez."
                                :"El sitio pide iniciar sesión o restringe por edad. Pulsa «Iniciar sesión en el sitio» para guardar tu sesión.";
                        }else if(lower.contains("drm"))status="El contenido está protegido por DRM.";
                        else if(ex instanceof SecurityException||lower.contains("permission denied"))status="Elige otra carpeta de destino y vuelve a intentarlo.";
                        else if(lower.contains("login")||lower.contains("sign in")||lower.contains("cookie")||lower.contains("private"))status="El sitio ha restringido el acceso o pide iniciar sesión.";
                        else if(lower.contains("unsupported url"))status="Enlace incompatible. Prueba con la página del video.";
                        else if(lower.contains("no space"))status="No hay espacio suficiente en el teléfono.";
                        else if(lower.contains("ffmpeg"))status=lower.contains("falta")||lower.contains("no está disponible")?"Falta FFmpeg. Reinstala el APK completo.":"FFmpeg no pudo procesar el archivo. Revisa el formato o el corte.";
                        else if(lower.contains("directo")||lower.contains("solo contiene")||lower.contains("lista está")||lower.contains("tiene pista"))status=msg;
                        else if(lower.contains("requested format"))status="La calidad elegida no está disponible. Prueba con la máxima disponible.";
                        else if(lower.contains("subtitle"))status="No se pudo obtener el subtítulo. Prueba otro idioma.";
                        else if(lower.contains("403")||lower.contains("429")||lower.contains("forbidden"))status="El sitio rechazó temporalmente la solicitud (403/429). Intenta descargar de nuevo en unos segundos.";
                        else status=download?"No se pudo descargar. Prueba otra calidad o el formato automático.":"No se pudo analizar el enlace. Revisa el acceso al video y la conexión.";
                    }
                    finish();
                });
            }
        });
    }
    void finish(){
        boolean wasSaving=saving;
        busy=saving=false;
        if(wasSaving)stopService(new Intent(this,DownloadService.class));
        render();
    }
    void cancel(){
        if(busy){engine.cancel();status="Cancelando…";render();}
    }
}
