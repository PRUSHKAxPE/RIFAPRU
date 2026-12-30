package app.rifapru.video;
import android.app.*;
import android.os.*;
import android.content.*;
import android.content.pm.ServiceInfo;
public class DownloadService extends Service {
    static final String ID="descargas";
    static Notification note(Context c,String text,int percent){
        PendingIntent go=PendingIntent.getActivity(c,1,new Intent(c,MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_SINGLE_TOP),PendingIntent.FLAG_IMMUTABLE);
        PendingIntent stop=PendingIntent.getService(c,2,new Intent(c,DownloadService.class).setAction("cancel"),PendingIntent.FLAG_IMMUTABLE);
        return new Notification.Builder(c,ID).setSmallIcon(android.R.drawable.stat_sys_download)
            .setContentTitle("Rifapru").setContentText(text).setOnlyAlertOnce(true).setOngoing(true)
            .setProgress(100,Math.max(0,percent),percent<0).setContentIntent(go)
            .addAction(new Notification.Action.Builder(null,"Cancelar",stop).build()).build();
    }
    public void onCreate(){
        super.onCreate();
        getSystemService(NotificationManager.class).createNotificationChannel(new NotificationChannel(ID,"Descargas",NotificationManager.IMPORTANCE_LOW));
        startForeground(40,note(this,"Preparando descarga…",-1),ServiceInfo.FOREGROUND_SERVICE_TYPE_DATA_SYNC);
    }
    static void report(Context c,String txt,int pct){
        NotificationManager manager=c.getSystemService(NotificationManager.class);
        if(manager.getNotificationChannel(ID)!=null&&manager.areNotificationsEnabled())manager.notify(40,note(c,txt,pct));
    }
    public int onStartCommand(Intent i,int flags,int id){
        RifapruApp app=(RifapruApp)getApplication();
        if(!app.saving)stopSelf();
        else if(i!=null&&"cancel".equals(i.getAction()))app.cancel();
        return START_NOT_STICKY;
    }
    public void onTimeout(int startId,int type){((RifapruApp)getApplication()).cancel();stopSelf();}
    public IBinder onBind(Intent intent){return null;}
    public void onDestroy(){stopForeground(STOP_FOREGROUND_REMOVE);super.onDestroy();}
}
