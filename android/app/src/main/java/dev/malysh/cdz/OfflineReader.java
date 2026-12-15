package dev.malysh.cdz;

import android.app.AlertDialog;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.RippleDrawable;
import android.content.res.ColorStateList;
import android.net.Uri;
import android.text.*;
import android.text.style.UnderlineSpan;
import android.view.*;
import android.widget.*;
import java.io.InputStream;
import java.time.*;
import java.util.*;
import org.json.*;

/**
 * A read-only native desk for devices where the system WebView failed to start.
 * A file is opened in memory. This view cannot replace the saved diary snapshot.
 */
final class OfflineReader {
    private static final int PAPER=0xff121a29, INK=0xfff0f4fc, SUB=0xffb6c4d9, LIME=0xffc4fa68;
    private static final int TILE=0xff1e2b40,BLUE=0xffa4d6ff;
    private final MainActivity app;
    private final LinearLayout column;
    private final ScrollView scroll;
    private JSONArray localNotes=new JSONArray(),localTests=new JSONArray(),preview;
    private final TreeMap<String,List<JSONObject>> byDay=new TreeMap<>();
    private boolean failed;
    private String selected="";
    private int request;
    private int dp(int n){return app.dp(n);}
    private LinearLayout box(boolean row){
        LinearLayout l=new LinearLayout(app);l.setOrientation(row?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        if(row)l.setGravity(Gravity.CENTER_VERTICAL);
        return l;
    }
    private GradientDrawable shape(int color,int r){
        GradientDrawable bg=new GradientDrawable();bg.setColor(color);bg.setCornerRadius(dp(r));return bg;
    }
    private TextView label(CharSequence s,int size,int color,boolean bold){
        TextView t=new TextView(app);
        t.setText(s);t.setTextColor(color);t.setTextSize(size);t.setIncludeFontPadding(false);
        t.setTypeface(Typeface.create(bold?"sans-serif-medium":"sans-serif",Typeface.NORMAL));
        t.setLineSpacing(dp(2),1);return t;
    }
    private Button action(String s,boolean primary,View.OnClickListener tap){
        Button b=new Button(app);
        b.setMinWidth(0);b.setMinimumWidth(0);b.setMinimumHeight(dp(48));b.setMinHeight(dp(48));
        b.setPadding(dp(13),dp(10),dp(13),dp(10));b.setTextSize(15);b.setAllCaps(false);
        b.setText(s);b.setTextColor(primary?PAPER:INK);b.setStateListAnimator(null);
        b.setBackground(new RippleDrawable(ColorStateList.valueOf(0x447e96bf),shape(primary?LIME:TILE,15),null));
        b.setOnClickListener(tap);return b;
    }
    private void add(LinearLayout parent,View view,int top){
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(-1,-2);lp.topMargin=dp(top);
        parent.addView(view,lp);
    }
    private void message(String text){
        if(!app.stopped)Toast.makeText(app,text,Toast.LENGTH_LONG).show();
    }
    OfflineReader(MainActivity app){
        this.app=app;app.tone("offline");
        column=box(false);column.setPadding(dp(19),dp(18),dp(19),dp(32));
        scroll=new ScrollView(app);scroll.setBackgroundColor(PAPER);
        scroll.addView(column,new ScrollView.LayoutParams(-1,-2));
        app.root.removeAllViews();app.root.addView(scroll,new FrameLayout.LayoutParams(-1,-1));
        add(column,label("Открываем записи…",18,SUB,false),16);
        app.io.execute(()->{
            JSONArray notes=new JSONArray(),tests=new JSONArray();
            boolean error=false;
            try{
                String data=Vault.read(app,"data");
                if(!data.isEmpty()){
                    JSONObject stored=new JSONObject(data);
                    notes=stored.optJSONArray("notes");tests=stored.optJSONArray("items");
                }else if(app.mock()){
                    try(InputStream s=app.getAssets().open("reader-sample.txt")){
                        String example=new String(Services.read(s,40000),java.nio.charset.StandardCharsets.US_ASCII);
                        String[] lines=example.trim().split("\\n");
                        byte[] file=lines[1].getBytes(java.nio.charset.StandardCharsets.US_ASCII);
                        boolean rejected=false;
                        try{NoteFile.read(file,lines[0].startsWith("0")?"1"+lines[0].substring(1):"0"+lines[0].substring(1));}
                        catch(Exception expected){rejected=true;}
                        if(!rejected)throw new IllegalStateException();
                        notes=NoteFile.read(file,lines[0]);
                        app.milestone("Offline authenticated transfer passed");
                    }
                }
            }catch(Exception e){error=true;}
            final JSONArray n=notes,t=tests;final boolean bad=error;
            app.main.post(()->{
                if(app.stopped)return;
                localNotes=n;localTests=t;failed=bad;home();
                app.milestone("Offline desk ready "+byDay.size());
            });
        });
    }
    private void collect(JSONArray records){
        if(records==null)return;
        for(int i=0;i<records.length();i++){
            JSONObject row=records.optJSONObject(i);if(row==null)continue;
            String date=row.optString("due");
            try{LocalDate.parse(date);}catch(Exception bad){continue;}
            byDay.computeIfAbsent(date,d->new ArrayList<>()).add(row);
        }
    }
    void home(){
        preview=null;group();
    }
    private void group(){
        byDay.clear();
        if(preview!=null)collect(preview);
        else{collect(localNotes);collect(localTests);}
        if(!byDay.isEmpty()){
            String day=LocalDate.now(DayWidget.MSK).toString();
            String next=byDay.higherKey(day);
            selected=byDay.containsKey(day)&&LocalTime.now(DayWidget.MSK).getHour()<9?day:next==null?byDay.lastKey():next;
        }else selected="";
        draw();
    }
    boolean back(){
        if(preview==null)return false;
        home();return true;
    }
    private void step(LinearLayout bar,boolean fwd){
        String date=fwd?byDay.higherKey(selected):byDay.lowerKey(selected);
        Button b=action(fwd?"›":"‹",false,v->{selected=date;draw();});
        b.setTextSize(25);b.setPadding(0,0,0,dp(2));b.setEnabled(date!=null);
        b.setAlpha(date==null?0.35f:1f);
        b.setContentDescription(fwd?"Следующая дата":"Предыдущая дата");
        LinearLayout.LayoutParams lp=new LinearLayout.LayoutParams(dp(48),dp(48));lp.leftMargin=dp(6);
        bar.addView(b,lp);
    }
    private void draw(){
        column.removeAllViews();
        LinearLayout brand=box(true);
        ImageView mark=new ImageView(app);
        mark.setImageResource(R.drawable.ic_launcher_flat);mark.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
        brand.addView(mark,new LinearLayout.LayoutParams(dp(40),dp(40)));
        TextView title=label(preview==null?"Next":"Записи из файла",20,INK,true);title.setPadding(dp(10),0,0,0);
        brand.addView(title,new LinearLayout.LayoutParams(0,-2,1));
        if(preview!=null)brand.addView(action("Закрыть",false,v->home()));
        else brand.addView(label("Только чтение",13,LIME,true));
        add(column,brand,0);
        if(byDay.isEmpty()){
            add(column,label("Задания",30,INK,true),28);
            add(column,label(failed?"Не удалось прочитать данные на телефоне. Записи остались на месте.":"На телефоне пока нет сохранённых заданий. Откройте файл .cdz с другого устройства.",16,SUB,false),12);
        }else{
            LinearLayout bar=box(true);
            String date=LocalDate.parse(selected).format(DayWidget.RUS);
            bar.addView(label(date,25,INK,true),new LinearLayout.LayoutParams(0,-2,1));
            if(byDay.size()>1){step(bar,false);step(bar,true);}
            add(column,bar,23);
            if(preview!=null)add(column,label("После закрытия файла на телефоне останутся только прежние записи.",14,SUB,false),12);
            for(JSONObject row:byDay.get(selected))card(row);
        }
        add(column,action("Открыть файл .cdz",true,v->choose()),22);
        add(column,label("МЭШ и настройки временно недоступны",16,INK,true),24);
        add(column,label("Обновите Android System WebView или Chrome, затем попробуйте открыть полную версию.",14,SUB,false),7);
        add(column,action("Открыть полную версию",false,v->app.recreate()),14);
        scroll.scrollTo(0,0);
    }
    private CharSequence marked(String s,String mark){
        if(mark.isEmpty()||!s.contains("**"))return s;
        String[] parts=s.split("\\*\\*",-1);
        if(parts.length%2==0||parts.length>401)return s;
        SpannableStringBuilder out=new SpannableStringBuilder();
        for(int i=0;i<parts.length;i++){
            int start=out.length();out.append(parts[i]);
            if(i%2==1&&out.length()>start)out.setSpan(new UnderlineSpan(),start,out.length(),Spanned.SPAN_EXCLUSIVE_EXCLUSIVE);
        }
        return out;
    }
    private void card(JSONObject row){
        boolean test=row.has("title");
        String subject=row.optString("subject"),task=row.optString(test?"title":"task"),answer=row.optString("answer");
        LinearLayout wrap=box(false);wrap.setBackground(shape(TILE,19));wrap.setPadding(dp(16),dp(15),dp(16),dp(14));
        LinearLayout line=box(true);
        line.addView(label(subject,18,INK,true),new LinearLayout.LayoutParams(0,-2,1));
        String state=test?"ЦДЗ":row.optBoolean("done")?"Готово":answer.isEmpty()?"Письменно":"Есть запись";
        line.addView(label(state,12,test?BLUE:LIME,true));add(wrap,line,0);
        add(wrap,label(task,15,SUB,false),7);
        if(!answer.isEmpty()){
            LinearLayout detail=box(false);detail.setVisibility(View.GONE);
            TextView sheet=label(marked(answer,row.optString("mark")),19,INK,false);sheet.setTextIsSelectable(true);
            add(detail,sheet,8);
            for(String part:new String[]{"why","extra"}){
                String text=row.optString(part);
                if(!text.isEmpty())add(detail,label(text,15,SUB,false),10);
            }
            Button b=action("Показать запись",false,null);
            b.setTextColor(BLUE);b.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);b.setPadding(0,dp(5),0,0);
            b.setOnClickListener(v->{
                boolean open=detail.getVisibility()!=View.VISIBLE;
                detail.setVisibility(open?View.VISIBLE:View.GONE);b.setText(open?"Свернуть":"Показать запись");
                if(open)app.milestone("Offline expanded");
            });
            add(wrap,b,0);add(wrap,detail,0);
        }
        add(column,wrap,12);
    }
    private void choose(){
        Intent intent=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE).setType("*/*");
        try{app.startActivityForResult(intent,MainActivity.READER);}
        catch(Exception e){message("Не удалось открыть список файлов.");}
    }
    void selectedFile(Uri uri){
        if(uri==null)return;
        EditText code=new EditText(app);
        code.setHint("Код из Next");code.setSingleLine(true);code.setTextSize(16);
        code.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        code.setFilters(new InputFilter[]{new InputFilter.LengthFilter(60)});
        code.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
        AlertDialog d=new AlertDialog.Builder(app).setTitle("Открыть записи").setMessage("Введите код, который появился в Next при сохранении файла.")
            .setView(code).setNegativeButton("Отмена",null).setPositiveButton("Открыть",null).show();
        Button unlock=d.getButton(AlertDialog.BUTTON_POSITIVE);
        d.setOnDismissListener(x->{code.setText("");request++;});
        unlock.setOnClickListener(v->{
            String password=code.getText().toString();
            if(!password.replaceAll("[-\\s]","").matches("(?i)[a-f0-9]{32}")){code.setError("Проверьте код");return;}
            int generation=++request;unlock.setEnabled(false);
            app.io.execute(()->{
                try(InputStream s=app.getContentResolver().openInputStream(uri)){
                    JSONArray rows=NoteFile.read(Services.read(s,NoteFile.LIMIT),password);
                    app.main.post(()->{
                        if(app.stopped||request!=generation||!d.isShowing())return;
                        d.dismiss();preview=rows;group();
                    });
                }catch(Exception e){
                    app.main.post(()->{
                        if(app.stopped||request!=generation||!d.isShowing())return;
                        code.setError("Проверьте код и файл .cdz");unlock.setEnabled(true);
                    });
                }
            });
        });
    }
}
