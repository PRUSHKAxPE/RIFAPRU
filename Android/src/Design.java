package app.rifapru.video;
import android.app.*;
import android.content.*;
import android.content.res.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.os.*;
import android.view.*;
import android.widget.*;
import android.text.*;
import java.util.Random;

abstract class Design extends Activity {
    static final int PAPER=0xfff8f7ff,MUTED=0xffb7bad5,INK=0xff201838,LILAC=0xffc6b6ff,
        LINE=0xff393951,BOX=0xff121425,CARD=0xf51c1e32;
    int dp(float f){return Math.round(getResources().getDisplayMetrics().density*f);}
    int width(){return getResources().getConfiguration().screenWidthDp;}
    boolean tight(){return width()<375;}
    GradientDrawable box(int fill,int border,int radius){
        GradientDrawable d=new GradientDrawable();d.setColor(fill);d.setCornerRadius(dp(radius));
        if(border!=0)d.setStroke(dp(1),border);return d;
    }
    void face(View v,int fill,int border,int radius){
        v.setBackground(new RippleDrawable(ColorStateList.valueOf(0x40b6a4ff),box(fill,border,radius),null));
    }
    TextView text(String s,float size,int color,boolean bold){
        TextView v=new TextView(this);v.setText(s);v.setTextColor(color);v.setTextSize(size);
        v.setIncludeFontPadding(false);v.setTypeface(Typeface.create(bold?"sans-serif-medium":"sans-serif",Typeface.NORMAL));
        return v;
    }
    void line(TextView v){v.setSingleLine();v.setEllipsize(TextUtils.TruncateAt.END);}
    TextView button(String s,boolean primary){
        TextView v=text(s,primary?16:14,primary?INK:LILAC,true);v.setGravity(Gravity.CENTER);
        v.setClickable(true);v.setFocusable(true);v.setMinHeight(dp(primary?50:40));
        face(v,primary?LILAC:0xff302e4b,primary?0:0xff454262,primary?15:11);
        int p=dp(12);v.setPadding(p,0,p,0);return v;
    }
    LinearLayout row(){
        LinearLayout r=new LinearLayout(this);r.setOrientation(LinearLayout.HORIZONTAL);
        r.setGravity(Gravity.CENTER_VERTICAL);return r;
    }
    LinearLayout column(){LinearLayout v=row();v.setOrientation(LinearLayout.VERTICAL);v.setGravity(Gravity.TOP);return v;}
    LinearLayout.LayoutParams lp(int w,int h,float weight,float start,float top){
        LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(w,h,weight);params.leftMargin=dp(start);params.topMargin=dp(top);return params;
    }
    void add(LinearLayout parent,View v,int top){parent.addView(v,lp(-1,-2,0,0,top));}
    void padded(View v,int h,int y){v.setPadding(dp(h),dp(y),dp(h),dp(y));}
    void alert(String title,String desc){
        new AlertDialog.Builder(this).setTitle(title).setMessage(desc).setPositiveButton("Aceptar",null).show();
    }
    void insets(View base){
        getWindow().setStatusBarColor(Color.TRANSPARENT);
        getWindow().setNavigationBarColor(Color.TRANSPARENT);
        if(Build.VERSION.SDK_INT>=30)getWindow().setDecorFitsSystemWindows(false);
        else getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LAYOUT_STABLE|View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN);
        base.setOnApplyWindowInsetsListener((v,in)->{
            if(Build.VERSION.SDK_INT>=30){
                Insets i=in.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                v.setPadding(i.left,i.top,i.right,i.bottom);
            }else v.setPadding(in.getSystemWindowInsetLeft(),in.getSystemWindowInsetTop(),in.getSystemWindowInsetRight(),in.getSystemWindowInsetBottom());
            return in;
        });
    }
    class Glyph extends View {
        final String type;int color=LILAC;
        Glyph(String t,String label){super(Design.this);type=t;setContentDescription(label);setFocusable(true);face(this,0xaf2a2b44,0x604e506d,12);}
        protected void onDraw(Canvas c){
            super.onDraw(c);float side=Math.min(getWidth(),getHeight())*.55f;
            c.save();c.translate((getWidth()-side)/2,(getHeight()-side)/2);c.scale(side/24,side/24);
            Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(1.8f);
            p.setStrokeJoin(Paint.Join.ROUND);p.setStrokeCap(Paint.Cap.ROUND);p.setColor(color);
            Path a=new Path();
            if(type.equals("folder")){
                a.moveTo(2,19);a.lineTo(2,5);a.lineTo(9,5);a.lineTo(11,7);a.lineTo(20,7);a.lineTo(20,10);a.moveTo(2,19);a.lineTo(5,10);a.lineTo(23,10);a.lineTo(20,19);a.close();
            }else if(type.equals("full")){
                for(int i=0;i<4;i++){c.drawLine(3,3,9,3,p);c.drawLine(3,3,3,9,p);c.rotate(90,12,12);}
            }else if(type.equals("spark")){
                for(int j=0;j<2;j++){
                    Path t=new Path();t.moveTo(10,4);t.quadTo(11,12,18,13);t.quadTo(11,14,10,22);t.quadTo(9,14,2,13);t.quadTo(9,12,10,4);
                    t.close();c.drawPath(t,p);c.translate(14,-1);c.scale(.45f,.45f);
                }
            }else if(type.equals("link")){
                c.rotate(45,12,12);c.drawRoundRect(8,1,16,11,4,4,p);c.drawRoundRect(8,13,16,23,4,4,p);c.drawLine(12,8,12,16,p);
            }else if(type.equals("sliders")){
                c.drawLine(2,6,5,6,p);c.drawCircle(8,6,3,p);c.drawLine(11,6,22,6,p);
                c.drawLine(2,18,13,18,p);c.drawCircle(16,18,3,p);c.drawLine(19,18,22,18,p);
            }
            c.drawPath(a,p);c.restore();
        }
    }
    Glyph icon(String id){
        Glyph icon=new Glyph(id,"");icon.setFocusable(false);icon.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);icon.setBackground(null);return icon;
    }
    class Sky extends FrameLayout{
        boolean motion; float x,y,tx,ty,power,goal; Paint p=new Paint(Paint.ANTI_ALIAS_FLAG);
        View photo;
        Sky(boolean on){super(Design.this);setWillNotDraw(false);motion=on;}
        public boolean dispatchTouchEvent(MotionEvent e){
            if(motion){
                tx=e.getX();ty=e.getY();
                if(power<.01f){x=tx;y=ty;}
                goal=e.getActionMasked()==MotionEvent.ACTION_UP||e.getActionMasked()==MotionEvent.ACTION_CANCEL?0:1;
                postInvalidateOnAnimation();
            }
            return super.dispatchTouchEvent(e);
        }
        void motion(boolean on){motion=on;goal=0;power=0;if(photo!=null){photo.setTranslationX(0);photo.setTranslationY(0);}invalidate();}
        protected void onDraw(Canvas c){
            float w=getWidth(),h=getHeight();
            if(w<1||h<1)return;
            p.setStyle(Paint.Style.FILL);
            p.setShader(new LinearGradient(0,0,w*.72f,h,new int[]{0xff2b214e,0xff111222,0xff0b1926},null,Shader.TileMode.CLAMP));
            c.drawRect(0,0,w,h,p);p.setShader(null);
            Random random=new Random(73);p.setColor(0x5ac9befe);
            for(int i=0;i<96;i++)c.drawCircle(random.nextFloat()*w,random.nextFloat()*h,random.nextFloat()*dp(1),p);
            p.setStyle(Paint.Style.STROKE);p.setStrokeWidth(.7f*getResources().getDisplayMetrics().density);p.setColor(0x247670d0);
            for(int i=0;i<18;i++){
                Path a=new Path();a.moveTo(0,dp(134+i*2));a.cubicTo(w*.55f,dp(206+i*2),w*.68f,dp(4+i*5),w,dp(42+i*6));c.drawPath(a,p);
            }
            if(motion){
                x+=(tx-x)*.21f;y+=(ty-y)*.21f;power+=(goal-power)*(goal==0?.065f:.21f);
                p.setStyle(Paint.Style.FILL);p.setShader(new RadialGradient(x,y,dp(242),0x909880ff,0x006e58f1,Shader.TileMode.CLAMP));p.setAlpha((int)(power*150));
                c.drawCircle(x,y,dp(242),p);p.setAlpha(255);p.setShader(null);
                if(photo!=null){photo.setTranslationX((.5f-x/w)*dp(12)*power);photo.setTranslationY((.5f-y/h)*dp(9)*power);}
                if(Math.abs(goal-power)>.008||Math.abs(x-tx)>1||Math.abs(y-ty)>1)postInvalidateOnAnimation();
            }
        }
    }
}
