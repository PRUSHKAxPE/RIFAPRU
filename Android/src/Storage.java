package app.rifapru.video;
import android.content.*;
import android.net.Uri;
import android.os.Environment;
import android.provider.*;
import android.webkit.MimeTypeMap;
import org.json.*;
import java.io.*;
import java.time.Instant;
import java.util.*;

final class Storage {
    static final String PATH=Environment.DIRECTORY_DOWNLOADS+"/Rifapru";
    static String label(Uri uri){
        if(uri==null)return "Descargas / Rifapru";
        String last=DocumentsContract.getTreeDocumentId(uri);
        return last.substring(last.lastIndexOf(':')+1).replace("/"," / ");
    }
    static String mime(String name){
        String ext=name.substring(name.lastIndexOf('.')+1).toLowerCase(Locale.ROOT);
        if(ext.equals("mp3"))return "audio/mpeg";
        if(ext.equals("m4a"))return "audio/mp4";
        if(ext.equals("opus"))return "audio/opus";
        if(ext.equals("mka"))return "audio/x-matroska";
        if(ext.equals("mkv"))return "video/x-matroska";
        if(ext.equals("json"))return "application/json";
        if(ext.equals("srt")||ext.equals("vtt"))return "text/plain";
        String mime=MimeTypeMap.getSingleton().getMimeTypeFromExtension(ext);
        return mime==null?"application/octet-stream":mime;
    }
    static String clean(String title){
        title=title.replaceAll("[\\p{Cntrl}\\\\/:*?\"<>|]"," ").replaceAll("\\s+"," ").trim().replaceAll("^\\.+|\\.+$","");
        if(title.isEmpty())return "Rifapru";
        return title.substring(0,title.offsetByCodePoints(0,Math.min(48,title.codePointCount(0,title.length()))));
    }
    static String destination(Engine.Video v,Options opts){
        return label(opts.folder)+(opts.album?" / "+clean(v.name()):"");
    }
    static Uri folder(ContentResolver resolver,Options o,Engine.Video v)throws IOException{
        Uri tree=o.folder;
        String id=DocumentsContract.getTreeDocumentId(tree);
        Uri root=DocumentsContract.buildDocumentUriUsingTree(tree,id);
        if(!o.album)return root;
        String name=clean(v.name());
        Uri children=DocumentsContract.buildChildDocumentsUriUsingTree(tree,id);
        try(android.database.Cursor c=resolver.query(children,new String[]{DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                DocumentsContract.Document.COLUMN_DISPLAY_NAME,DocumentsContract.Document.COLUMN_MIME_TYPE},null,null,null)){
            while(c!=null&&c.moveToNext())if(name.equals(c.getString(1))&&DocumentsContract.Document.MIME_TYPE_DIR.equals(c.getString(2)))
                return DocumentsContract.buildDocumentUriUsingTree(tree,c.getString(0));
        }
        Uri added=DocumentsContract.createDocument(resolver,root,DocumentsContract.Document.MIME_TYPE_DIR,name);
        if(added==null)throw new IOException("No se pudo crear la carpeta del álbum.");
        return added;
    }
    static String publish(Context ctx,File dir,File main,Engine.Video v,JSONObject result,Options opts,Engine engine,Engine.Video group,int number)throws Exception{
        String title=clean(v.name());
        String base=(opts.album?String.format(Locale.ROOT,"%02d - ",number):"")+title+" - "+UUID.randomUUID().toString().substring(0,8);
        String notice=result.optString("notices","");
        String fileName=base+main.getName().substring(5);
        ArrayList<File> files=new ArrayList<>();files.add(main);
        
        File[] list=dir.listFiles();
        if(list!=null)for(File f:list){
            if(f.equals(main)||!f.isFile()||!f.getName().startsWith("video."))continue;
            String name=f.getName().toLowerCase(Locale.ROOT);
            if(opts.cover&&name.matches(".*\\.(png|jpg|jpeg|webp|avif|gif)")){files.add(f);}
            if(opts.subs&&name.matches(".*\\.(vtt|srt|ttml|ass|srv[123]|json3)")){files.add(f);}
        }
        if(opts.meta){
            JSONObject data=new JSONObject();
            for(String key:"title artist track album id extractor uploader uploader_id channel channel_id upload_date timestamp description duration view_count like_count comment_count tags categories license language".split(" "))
                if(!v.info.isNull(key))data.put(key,v.info.get(key));
            String source=v.source.split("[?#]",2)[0];
            if("youtube".equalsIgnoreCase(v.info.optString("extractor")))source="https://www.youtube.com/watch?v="+Uri.encode(v.info.optString("id"));
            result.put("filepath",fileName).put("bytes",main.length());
            data.put("source",source).put("saved_utc",Instant.now().toString()).put(opts.audio?"audio":"video",result);
            if(opts.album)data.put("album",group.name()).put("track_number",number);
            if(opts.trim)data.put("start",opts.start).put("end",opts.end);
            File jf=new File(dir,"video.json");
            try(FileOutputStream out=new FileOutputStream(jf)){out.write(data.toString(2).getBytes("UTF-8"));}
            files.add(jf);
        }
        ContentResolver resolver=ctx.getContentResolver();
        Uri parent=opts.folder==null?null:folder(resolver,opts,group);
        ArrayList<Uri> created=new ArrayList<>();
        try{
            for(File f:files){
                engine.check();
                String name=base+f.getName().substring(5);
                Uri dest;
                if(opts.folder==null){
                    ContentValues row=new ContentValues();
                    row.put(MediaStore.MediaColumns.DISPLAY_NAME,name);
                    row.put(MediaStore.MediaColumns.MIME_TYPE,mime(name));
                    row.put(MediaStore.MediaColumns.RELATIVE_PATH,PATH+(opts.album?"/"+clean(group.name()):""));
                    row.put(MediaStore.MediaColumns.IS_PENDING,1);
                    dest=resolver.insert(MediaStore.Downloads.EXTERNAL_CONTENT_URI,row);
                }else{
                    dest=DocumentsContract.createDocument(resolver,parent,mime(name),name);
                }
                if(dest==null)throw new IOException("No se pudo guardar. Elige otra carpeta.");
                created.add(dest);
                try(InputStream in=new FileInputStream(f);OutputStream out=resolver.openOutputStream(dest,"w")){
                    if(out==null)throw new IOException("Revisa el permiso de la carpeta.");
                    engine.copy(in,out);
                }
            }
            engine.check();
            if(opts.folder==null){
                ContentValues done=new ContentValues();done.put(MediaStore.MediaColumns.IS_PENDING,0);
                for(Uri u:created)if(resolver.update(u,done,null,null)!=1)throw new IOException("No se pudo publicar la descarga.");
            }
        }catch(Exception ex){
            for(Uri u:created)try{
                if(opts.folder!=null)DocumentsContract.deleteDocument(resolver,u);else resolver.delete(u,null,null);
            }catch(Exception ignored){}
            throw ex;
        }
        ctx.getSharedPreferences("rifapru",0).edit().putString("ultimo",created.get(0).toString()).putString("mime",mime(fileName)).apply();
        return (opts.audio?"Audio":"Video")+" guardado en "+destination(group,opts)+"."+(notice.isEmpty()?"":" · "+notice);
    }
}
