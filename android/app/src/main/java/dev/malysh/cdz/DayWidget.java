package dev.malysh.cdz;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.widget.RemoteViews;
import java.time.*;
import java.time.format.DateTimeFormatter;
import java.util.*;
import org.json.*;

public final class DayWidget extends AppWidgetProvider {
    static final ZoneId MSK=ZoneId.of("Europe/Moscow");
    static final DateTimeFormatter RUS=DateTimeFormatter.ofPattern("d MMMM",new Locale("ru"));
    static String nearest(JSONObject data){
        JSONObject days=data.optJSONObject("days");
        if(days==null)return "";
        String today=LocalDate.now(MSK).toString();
        String next="";
        for(Iterator<String> it=days.keys();it.hasNext();){
            String key=it.next();
            if(key.compareTo(today)>0&&(next.isEmpty()||key.compareTo(next)<0))next=key;
        }
        if(days.has(today)&&(LocalTime.now(MSK).getHour()<9||next.isEmpty()))return today;
        return next;
    }
    static PendingIntent launch(Context ctx,boolean home){
        Intent i=new Intent(ctx,MainActivity.class).setFlags(Intent.FLAG_ACTIVITY_CLEAR_TOP|Intent.FLAG_ACTIVITY_SINGLE_TOP);
        if(home)i.putExtra("nearest",true);
        return PendingIntent.getActivity(ctx,home?1:0,i,PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
    }
    static void refresh(Context ctx){
        AppWidgetManager manager=AppWidgetManager.getInstance(ctx);
        int[] ids=manager.getAppWidgetIds(new ComponentName(ctx,DayWidget.class));
        if(ids.length!=0)update(ctx,manager,ids);
    }
    static boolean pin(Context ctx){
        AppWidgetManager manager=AppWidgetManager.getInstance(ctx);
        return manager.isRequestPinAppWidgetSupported()&&manager.requestPinAppWidget(new ComponentName(ctx,DayWidget.class),null,null);
    }
    static void update(Context ctx,AppWidgetManager manager,int[] ids){
        JSONObject d=Vault.summary(ctx);
        RemoteViews view=new RemoteViews(ctx.getPackageName(),R.layout.day_widget);
        String date=nearest(d);
        if(!date.isEmpty()){
            JSONObject row=d.optJSONObject("days").optJSONObject(date);
            if(row!=null){
                view.setTextViewText(R.id.date,LocalDate.parse(date).format(RUS));
                view.setTextViewText(R.id.remaining,"Письменных   "+row.optInt("notes")+"      ЦДЗ   "+row.optInt("tests"));
                view.setTextViewText(R.id.subjects,row.optString("subjects"));
            }
        }else if(d.has("days")){
            view.setTextViewText(R.id.remaining,"Нет ближайших заданий");
            view.setTextViewText(R.id.subjects,"Открыть дневник");
        }
        view.setOnClickPendingIntent(R.id.panel,launch(ctx,true));
        manager.updateAppWidget(ids,view);
    }
    @Override public void onUpdate(Context ctx,AppWidgetManager manager,int[] ids){update(ctx,manager,ids);}
}
