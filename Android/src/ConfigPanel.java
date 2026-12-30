package app.rifapru.video;

import android.app.AlertDialog;
import android.graphics.Typeface;
import android.text.*;
import android.view.*;
import android.widget.*;
import java.util.*;
import java.util.function.*;
import static app.rifapru.video.Design.*;
import static app.rifapru.video.Options.*;

final class ConfigPanel {
    final MainActivity a;
    final LinearLayout body;
    final boolean defaults;
    Options o;
    Engine.Video v;
    boolean locked;
    ConfigPanel(MainActivity a,LinearLayout parent,Options edited){
        this.a=a;
        body=a.column();
        a.add(parent,body,0);
        defaults=edited!=null;
        o=edited;
        if(defaults)draw();
    }
    static void preferences(MainActivity a){
        Options draft=a.app.defaults();
        ScrollView scroll=new ScrollView(a);
        LinearLayout wrapper=a.column();a.padded(wrapper,20,12);scroll.addView(wrapper);
        new ConfigPanel(a,wrapper,draft);
        new AlertDialog.Builder(a).setTitle("Preferencias").setView(scroll)
            .setPositiveButton("Guardar",(d,i)->{
                draft.save(a.prefs);
                if(a.app.video==null){a.app.options=a.app.defaults();a.render();}
                a.toast("Se aplicarán al próximo enlace.");
            }).setNegativeButton("Cancelar",null).show();
    }
    void sync(){
        if(o==a.app.options&&v==a.app.video&&locked==a.app.busy)return;
        o=a.app.options;v=a.app.video;locked=a.app.busy;draw();
    }
    void refresh(){
        draw();
        if(!defaults){
            a.app.saved=false;
            a.app.status=a.app.error="";
            a.render();
        }
    }
    void hint(String s){a.add(body,a.text(s,12,MUTED,false),8);}
    void section(String s){a.add(body,a.text(s,15,PAPER,true),12);}
    TextView control(String label,String value,Runnable click){
        LinearLayout row=a.row();
        a.face(row,BOX,LINE,12);a.padded(row,12,10);row.setMinimumHeight(a.dp(46));
        row.addView(a.text(label,13,PAPER,true),a.lp(-2,-2,0,0,0));
        TextView t=a.text(value,13,LILAC,false);t.setGravity(Gravity.END);t.setMaxLines(2);t.setEllipsize(TextUtils.TruncateAt.END);
        row.addView(t,a.lp(0,-2,1,10,0));
        row.addView(a.text("›",18,MUTED,false),a.lp(-2,-2,0,8,0));
        row.setOnClickListener(view->click.run());row.setFocusable(true);row.setEnabled(!locked);
        a.add(body,row,7);return t;
    }
    void choose(String title,String[] values,int current,IntConsumer apply){
        control(title,values[current],()->new AlertDialog.Builder(a).setTitle(title)
            .setSingleChoiceItems(values,current,(d,i)->{apply.accept(i);d.dismiss();refresh();})
            .setNegativeButton("Cancelar",null).show());
    }
    void toggle(String title,boolean checked,Consumer<Boolean> f){
        Switch t=new Switch(a);t.setText(title);t.setTextSize(14);t.setTextColor(PAPER);
        t.setSwitchPadding(a.dp(7));t.setMinHeight(a.dp(42));t.setChecked(checked);t.setEnabled(!locked);
        t.setOnCheckedChangeListener((b,c)->{f.accept(c);refresh();});a.add(body,t,1);
    }
    String[] values(int[] numbers,String unit,String first){
        String[] labels=new String[numbers.length];labels[0]=first;
        for(int i=1;i<labels.length;i++)labels[i]=numbers[i]+unit;
        return labels;
    }
    void draw(){
        body.removeAllViews();
        if(!defaults&&v==null){
            a.add(body,a.text("Opciones de descarga",17,PAPER,true),0);
            hint("Analiza el enlace para elegir audio, video, subtítulos o un fragmento.");
            return;
        }
        boolean list=v!=null&&v.list();
        if(defaults){
            String ver="1.3.0";
            try{ver=a.getPackageManager().getPackageInfo(a.getPackageName(),0).versionName;}catch(Exception ignored){}
            a.add(body,a.text("Rifapru versión "+ver,14,LILAC,true),0);
            TextView check=a.button("Buscar actualizaciones",false);
            check.setTextSize(13);check.setMinHeight(a.dp(40));
            check.setOnClickListener(w->Updater.checkAsync(a,true));
            a.add(body,check,7);
            hint("Valores para nuevos enlaces. Puedes cambiarlos en cada vista previa.");
        }
        if(list){
            control("Pistas",o.selection.cardinality()+" de "+v.tracks.size(),this::tracks);
            toggle("Guardar como álbum",o.album,on->{
                o.album=on;
                if(on){o.audio=true;o.tags=true;o.art=true;}
            });
            if(o.album)hint("Carpeta «"+v.name()+"» con la numeración original de la lista.");
        }
        if(!o.album){
            LinearLayout modes=a.row();a.add(body,modes,defaults||list?10:0);
            for(int i=0;i<2;i++){
                boolean audio=i==1,selected=o.audio==audio;
                TextView b=a.button(audio?"Audio":"Video",selected);
                b.setTextSize(15);b.setMinHeight(a.dp(44));b.setSelected(selected);
                b.setEnabled(!locked&&(audio||v==null||!"none".equals(Engine.value(v.info,"vcodec"))));
                b.setOnClickListener(w->{o.audio=audio;refresh();});
                modes.addView(b,a.lp(0,-2,1,i*8,0));
            }
        }
        if(o.audio){
            choose("Formato de audio",AUDIO,o.type,i->o.type=i);
            if(o.type==0){
                TextView badge=a.text("✦  Sugerido · Original sin recodificar",12,0xff8ce8d4,true);
                badge.setBackground(a.box(0xff193637,0,9));a.padded(badge,10,8);a.add(body,badge,7);
            }else{
                choose("Bitrate de salida",values(RATES," kb/s","Automático"),o.rate,i->o.rate=i);
                hint("La conversión no mejora la calidad de origen.");
            }
            if(defaults||list)choose("Calidad de origen",values(LIMITS," kb/s","Máxima disponible"),o.limit,i->o.limit=i);
            else{
                String[] labels=new String[v.sounds.size()];
                for(int i=0;i<labels.length;i++)labels[i]=v.sounds.get(i).label;
                choose("Audio de origen",labels,o.sound,i->o.sound=i);
            }
        }else{
            if(defaults||list)choose("Resolución",values(HEIGHTS,"p","Mejor disponible"),o.height,i->o.height=i);
            else{
                String[] labels=new String[v.choices.size()];
                for(int i=0;i<labels.length;i++)labels[i]=v.choices.get(i).toString();
                choose("Resolución",labels,o.index,i->o.index=i);
            }
            choose("Formato de video",VIDEO,o.format,i->o.format=i);
        }
        if(defaults||o.audio){
            if(!o.album)toggle("Título y artista en el audio",o.tags,on->o.tags=on);
            toggle("Incrustar carátula",o.art,on->o.art=on);
        }
        if(defaults||list||!v.languages.isEmpty()){
            toggle("Subtítulos",o.subs,on->{
                o.subs=on;
                if(on&&o.langs.isEmpty())o.langs.add(v==null||list?"es":v.languages.keySet().iterator().next());
            });
            if(o.subs){
                control("Idiomas",String.join(", ",o.langs).replace("m:","").replace("a:","auto "),this::languages);
                boolean onlyFiles=!defaults&&o.audio;
                choose("Entrega",onlyFiles?Arrays.copyOf(SUB,2):SUB,onlyFiles&&o.subtype==2?0:o.subtype,i->o.subtype=i);
                if(list)hint("Se buscará primero la versión manual y luego la automática de cada pista.");
                if(!o.audio&&o.subtype==2&&o.format==0)hint("Se usará MP4 o MKV para incluir los subtítulos.");
            }
        }else hint("Este enlace no ofrece subtítulos.");
        if(!defaults&&!list){
            control("Recortar",o.trim?time(o.start)+" – "+time(o.end):"Archivo completo",this::trim);
            if(o.trim)hint(o.audio?"En audio original, los límites se ajustan a los paquetes de audio.":"El video se recodificará para que el corte sea preciso.");
        }
        control("Extras",o.meta&&o.cover?"JSON + miniatura":o.meta?"Datos JSON":o.cover?"Miniatura":"Ninguno",()->{
            boolean[] items={o.meta,o.cover};
            new AlertDialog.Builder(a).setTitle("Archivos adicionales")
                .setMultiChoiceItems(new String[]{"Datos JSON","Miniatura aparte"},items,(d,i,b)->items[i]=b)
                .setPositiveButton("Aceptar",(d,i)->{o.meta=items[0];o.cover=items[1];refresh();})
                .setNegativeButton("Cancelar",null).show();
        });
        if(defaults){
            LinearLayout quick=a.row();a.add(body,quick,10);
            TextView off=a.button("Desmarcar todo",false);
            off.setTextSize(13);off.setMinHeight(a.dp(40));
            off.setOnClickListener(w->{o.tags=false;o.art=false;o.meta=false;o.cover=false;o.subs=false;refresh();});
            TextView on=a.button("Marcar todo",false);
            on.setTextSize(13);on.setMinHeight(a.dp(40));
            on.setOnClickListener(w->{o.tags=true;o.art=true;o.meta=true;o.cover=true;o.subs=true;if(o.langs.isEmpty())o.langs.add("es");refresh();});
            quick.addView(off,a.lp(0,-2,1,0,0));
            quick.addView(on,a.lp(0,-2,1,8,0));
            hint("Estas opciones quedarán así cada vez que abras Rifapru o pegues un enlace nuevo.");
        }
        if(locked)body.setAlpha(.67f);else body.setAlpha(1);
    }
    void tracks(){
        String[] names=new String[v.tracks.size()];
        boolean[] chosen=new boolean[names.length];
        for(int i=0;i<names.length;i++){names[i]=v.tracks.get(i).title;chosen[i]=o.selection.get(i);}
        AlertDialog d=new AlertDialog.Builder(a).setTitle("Seleccionar pistas")
            .setMultiChoiceItems(names,chosen,(dlg,i,b)->chosen[i]=b)
            .setNeutralButton("Todas / ninguna",null).setNegativeButton("Cancelar",null)
            .setPositiveButton("Listo",null).show();
        d.getButton(-3).setOnClickListener(w->{
            boolean check=false;for(boolean b:chosen)if(!b)check=true;
            for(int i=0;i<chosen.length;i++){chosen[i]=check;d.getListView().setItemChecked(i,check);}
        });
        d.getButton(-1).setOnClickListener(w->{
            BitSet selected=new BitSet();
            for(int i=0;i<chosen.length;i++)selected.set(i,chosen[i]);
            if(selected.isEmpty()){a.toast("Selecciona al menos una pista.");return;}
            o.selection=selected;d.dismiss();refresh();
        });
    }
    void languages(){
        Map<String,String> languages=new LinkedHashMap<>();
        if(v==null||v.list()){
            for(String code:Locale.getISOLanguages()){
                String name=Locale.forLanguageTag(code).getDisplayLanguage(Locale.forLanguageTag("es"));
                languages.put(code,name+" · "+code);
            }
        }else languages.putAll(v.languages);
        List<String> keys=new ArrayList<>(languages.keySet());
        keys.sort(Comparator.comparingInt((String k)->o.langs.contains(k)?0:k.startsWith("m:")?1:2)
            .thenComparing(k->languages.get(k),String.CASE_INSENSITIVE_ORDER));
        String[] labels=new String[keys.size()];
        boolean[] checked=new boolean[keys.size()];
        for(int i=0;i<keys.size();i++){labels[i]=languages.get(keys.get(i));checked[i]=o.langs.contains(keys.get(i));}
        new AlertDialog.Builder(a).setTitle("Idiomas de subtítulos")
            .setMultiChoiceItems(labels,checked,(d,i,b)->checked[i]=b)
            .setPositiveButton("Aceptar",(d,index)->{
                o.langs.clear();
                for(int i=0;i<keys.size();i++)if(checked[i])o.langs.add(keys.get(i));
                o.subs=!o.langs.isEmpty();refresh();
            }).setNegativeButton("Cancelar",null).show();
    }
    EditText clock(LinearLayout col,String title,String value){
        a.add(col,a.text(title,13,MUTED,true),12);
        EditText field=new EditText(a);field.setSingleLine();field.setHint("MM:SS");
        field.setInputType(InputType.TYPE_CLASS_DATETIME|InputType.TYPE_DATETIME_VARIATION_TIME);
        field.setText(value);field.setSelectAllOnFocus(true);a.add(col,field,3);
        return field;
    }
    void trim(){
        LinearLayout col=a.column();a.padded(col,24,12);
        int duration=(int)Math.ceil(v.info.optDouble("duration",0));
        a.add(col,a.text("MM:SS o HH:MM:SS"+(duration>0?"  ·  "+time(duration):""),13,MUTED,false),0);
        EditText start=clock(col,"Inicio",time(o.start)),end=clock(col,"Fin",o.trim?time(o.end):duration>0?time(duration):"");
        a.add(col,a.text("El corte se hace en el teléfono y necesita espacio temporal para el archivo completo.",13,MUTED,false),10);
        AlertDialog d=new AlertDialog.Builder(a).setTitle("Recortar fragmento").setView(col)
            .setNeutralButton("Quitar",(dlg,i)->{o.trim=false;o.start=o.end=0;refresh();})
            .setNegativeButton("Cancelar",null).setPositiveButton("Aplicar",null).show();
        d.getButton(-1).setOnClickListener(w->{
            int from=seconds(start.getText().toString()),to=seconds(end.getText().toString());
            if(from<0){start.setError("Usa MM:SS o HH:MM:SS");return;}
            if(to<=from){end.setError("Indica un fin posterior al inicio");return;}
            if(duration>0&&to>duration){end.setError("Supera la duración");return;}
            o.start=from;o.end=to;o.trim=true;d.dismiss();refresh();
        });
    }
}
