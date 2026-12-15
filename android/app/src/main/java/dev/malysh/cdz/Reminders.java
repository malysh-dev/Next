package dev.malysh.cdz;

import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.os.Build;
import java.time.*;
import java.util.TimeZone;
import org.json.JSONObject;

public final class Reminders extends BroadcastReceiver {
    static final String CHANNEL="cdz.school.3";
    static final String WAKE="dev.malysh.cdz.REMINDER";
    static final String TIMER="dev.malysh.cdz.FOCUS";
    static boolean permitted(Context c){
        return (Build.VERSION.SDK_INT<33 || c.checkSelfPermission("android.permission.POST_NOTIFICATIONS")==PackageManager.PERMISSION_GRANTED)
            && c.getSystemService(NotificationManager.class).areNotificationsEnabled();
    }
    static LocalTime time(JSONObject cfg,String key,String fallback){
        try{return LocalTime.parse(cfg.optString(key,fallback));}catch(Exception e){return LocalTime.parse(fallback);}
    }
    static boolean quiet(JSONObject a,LocalTime now){
        if(!a.optBoolean("quiet",true))return false;
        LocalTime start=time(a,"quietFrom","22:00"),end=time(a,"quietTo","08:00");
        return start.isBefore(end)?!now.isBefore(start)&&now.isBefore(end):!start.equals(end)&&(!now.isBefore(start)||now.isBefore(end));
    }
    static boolean notify(Context ctx,int id,String body,boolean direct){
        if(!permitted(ctx))return false;
        if(!direct){
            JSONObject cfg=Vault.summary(ctx).optJSONObject("alerts");
            if(cfg!=null&&(quiet(cfg,LocalTime.now(DayWidget.MSK))||(id==2&&!cfg.optBoolean("newAlerts",true))||
                (id==3&&!cfg.optBoolean("solutionAlerts",true))))return false;
        }
        NotificationManager m=ctx.getSystemService(NotificationManager.class);
        m.createNotificationChannel(new NotificationChannel(CHANNEL,"Задания и напоминания",NotificationManager.IMPORTANCE_DEFAULT));
        if(m.getNotificationChannel(CHANNEL).getImportance()==NotificationManager.IMPORTANCE_NONE)return false;
        Notification n=new Notification.Builder(ctx,CHANNEL).setContentTitle("Next").setSmallIcon(R.drawable.notify)
            .setContentText(body).setStyle(new Notification.BigTextStyle().bigText(body)).setAutoCancel(true)
            .setVisibility(Notification.VISIBILITY_PRIVATE).setContentIntent(DayWidget.launch(ctx,true)).build();
        m.notify(id,n);
        return true;
    }
    static PendingIntent pending(Context c,String action){
        return PendingIntent.getBroadcast(c,action.equals(TIMER)?7:6,new Intent(c,Reminders.class).setAction(action),PendingIntent.FLAG_UPDATE_CURRENT|PendingIntent.FLAG_IMMUTABLE);
    }
    static synchronized void schedule(Context c){
        AlarmManager alarms=c.getSystemService(AlarmManager.class);
        PendingIntent p=pending(c,WAKE);alarms.cancel(p);
        JSONObject snap=Vault.summary(c),a=snap.optJSONObject("alerts");
        if(a==null||!a.optBoolean("reminder")||!permitted(c))return;
        ZonedDateTime now=ZonedDateTime.now(DayWidget.MSK);
        ZonedDateTime next=now.toLocalDate().atTime(time(a,"remindAt","16:00")).atZone(DayWidget.MSK);
        if(quiet(a,next.toLocalTime())){
            LocalTime end=time(a,"quietTo","08:00");
            if(end.isBefore(next.toLocalTime()))next=next.plusDays(1);
            next=next.toLocalDate().atTime(end).atZone(DayWidget.MSK);
        }
        if(!next.isAfter(now))next=next.plusDays(1);
        alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,next.toInstant().toEpochMilli(),p);
    }
    static synchronized void focus(Context c,long end){
        AlarmManager alarms=c.getSystemService(AlarmManager.class);
        PendingIntent p=pending(c,TIMER);alarms.cancel(p);
        long now=System.currentTimeMillis();
        if(end>now&&end<=now+46*60000L&&permitted(c))alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP,end,p);
    }
    static synchronized void finishFocus(Context c){
        focus(c,0);
        SharedPreferences local=c.getSharedPreferences("alarm",Context.MODE_PRIVATE);
        long now=System.currentTimeMillis();
        if(now-local.getLong("last",0)<60000)return;
        local.edit().putLong("last",now).apply();
        notify(c,4,"Время вышло. Сделайте перерыв.",false);
    }
    @Override public void onReceive(Context ctx,Intent i){
        if(Intent.ACTION_MY_PACKAGE_REPLACED.equals(i.getAction()))AppUpdates.replaced(ctx);
        if(TIMER.equals(i.getAction())){finishFocus(ctx);return;}
        if(WAKE.equals(i.getAction())){
            JSONObject s=Vault.summary(ctx),a=s.optJSONObject("alerts");
            String date=DayWidget.nearest(s);
            if(!date.isEmpty()&&a!=null&&a.optBoolean("reminder")){
                JSONObject row=s.optJSONObject("days").optJSONObject(date);
                if(row!=null&&row.optInt("notes")+row.optInt("tests")>0)
                    notify(ctx,1,"На "+LocalDate.parse(date).format(DayWidget.RUS)+" осталось письменных заданий — "+row.optInt("notes")+", тестов — "+row.optInt("tests")+".",false);
            }
        }
        DayWidget.refresh(ctx);schedule(ctx);
    }
}
