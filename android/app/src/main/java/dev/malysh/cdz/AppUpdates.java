package dev.malysh.cdz;

import android.app.*;
import android.app.job.*;
import android.content.*;
import android.content.pm.*;
import android.net.Uri;
import android.os.*;
import android.provider.Settings;
import java.io.*;
import java.lang.ref.WeakReference;
import java.nio.charset.StandardCharsets;
import java.security.*;
import java.text.SimpleDateFormat;
import java.util.*;
import java.util.concurrent.*;
import org.json.JSONObject;

// This service has no access to the diary WebView, homework or API credentials.
public final class AppUpdates extends JobService {
    private static final int JOB=80321, NOTICE=80322;
    private static final long INTERVAL=6*60*60*1000L;
    private static final String CHANNEL="cdz.updates";
    private static Manager singleton;
    static synchronized Manager get(Context c){
        if(singleton==null)singleton=new Manager(c.getApplicationContext());
        return singleton;
    }
    static void replaced(Context c){
        Manager updates=get(c);
        updates.schedule();
        if(updates.mock)android.util.Log.i("CDZMock","Update package replaced "+updates.code);
    }
    @Override public boolean onStartJob(JobParameters p){
        if(getPackageName().endsWith(".mock"))return false;
        android.net.Network network=Build.VERSION.SDK_INT>=28?p.getNetwork():null;
        if(Build.VERSION.SDK_INT>=28&&network==null)return false;
        return get(this).check(false,false,()->jobFinished(p,false),
            network==null?java.net.URL::openConnection:network::openConnection);
    }
    @Override public boolean onStopJob(JobParameters p){
        get(this).stopJob();return false;
    }
    public static final class Result extends BroadcastReceiver {
        @Override public void onReceive(Context ctx,Intent i){get(ctx).result(i);}
    }

    private static int version(PackageInfo info){
        return Build.VERSION.SDK_INT>=28?(int)info.getLongVersionCode():info.versionCode;
    }
    private static byte[] signer(PackageInfo info) throws GeneralSecurityException {
        android.content.pm.Signature[] signatures=Build.VERSION.SDK_INT>=28?
            info.signingInfo.getApkContentsSigners():info.signatures;
        if(signatures==null||signatures.length!=1)throw new GeneralSecurityException();
        return signatures[0].toByteArray();
    }
    static final class Manager {
        final Context app;
        final SharedPreferences prefs;
        final boolean mock;
        final File apk,metadata;
        final String current;
        final int code;
        final ExecutorService worker=Executors.newSingleThreadExecutor();
        final Handler main=new Handler(Looper.getMainLooper());
        WeakReference<MainActivity> screen=new WeakReference<>(null);
        volatile boolean foreground,canRestart=true;
        boolean running,fixture;
        int progress;
        String phase="idle",when="";
        volatile int sequence;
        volatile boolean auto;
        UpdateFeed pending;
        Future<?> request;
        Runnable jobDone;

        Manager(Context ctx){
            app=ctx;prefs=ctx.getSharedPreferences("updates",Context.MODE_PRIVATE);
            mock=ctx.getPackageName().endsWith(".mock");
            auto=prefs.getBoolean("enabled",true);
            apk=new File(ctx.getCacheDir(),"cdz-next.apk");
            metadata=new File(ctx.getCacheDir(),"cdz-next.txt");
            try{
                PackageInfo installed=ctx.getPackageManager().getPackageInfo(ctx.getPackageName(),0);
                current=installed.versionName;code=version(installed);
            }catch(PackageManager.NameNotFoundException e){throw new IllegalStateException(e);}
            if(prefs.getInt("target",0)<=code){
                apk.delete();metadata.delete();
                app.getSystemService(NotificationManager.class).cancel(NOTICE);
                if(prefs.contains("session"))clearSession();
            }
            long last=prefs.getLong("last",0);
            if(last>0)when=stamp(last);
        }
        private String stamp(long time){
            SimpleDateFormat f=new SimpleDateFormat("dd.MM.yyyy HH:mm",Locale.US);
            f.setTimeZone(TimeZone.getTimeZone("Europe/Moscow"));return f.format(new Date(time));
        }
        void attach(MainActivity a){
            screen=new WeakReference<>(a);foreground=true;canRestart=false;
            if(phase.equals("permission")||phase.equals("ready"))phase=allowed()?"ready":"permission";
            send();
        }
        void ready(MainActivity a,boolean probe){
            screen=new WeakReference<>(a);
            fixture=mock&&probe;
            if(fixture){
                canRestart=false;
                a.milestone("Update fixture start "+code+" auto="+auto+" running="+running);
            }
            schedule();
            send();
            if(auto)check(false,false,null);
        }
        void background(MainActivity a){
            if(screen.get()!=a)return;
            foreground=false;
            if(fixture)a.milestone("Update background "+phase+" safe="+canRestart);
            tryAuto();
        }
        void idle(MainActivity a,boolean safe){
            if(screen.get()!=a)return;
            canRestart=safe;
            if(fixture)a.milestone("Update idle "+safe);
            if(!foreground)tryAuto();
        }
        void detach(MainActivity a){
            if(screen.get()!=a)return;
            screen.clear();foreground=false;
            if(a.isFinishing()){canRestart=true;tryAuto();}
        }
        private void schedule(){
            try{
                JobScheduler jobs=app.getSystemService(JobScheduler.class);
                if(!auto)jobs.cancel(JOB);
                else if(jobs.getPendingJob(JOB)==null)
                    jobs.schedule(new JobInfo.Builder(JOB,new ComponentName(app,AppUpdates.class))
                        .setRequiredNetworkType(JobInfo.NETWORK_TYPE_UNMETERED)
                        .setPersisted(true).setPeriodic(INTERVAL).build());
                if(mock)android.util.Log.i("CDZMock","Update scheduler enabled="+(jobs.getPendingJob(JOB)!=null));
            }catch(RuntimeException e){
                if(mock)android.util.Log.i("CDZMock","Update scheduler failed "+e.getClass().getSimpleName());
            }
        }
        void toggle(boolean value){
            if(phase.equals("installing")||auto==value){send();return;}
            if(!prefs.edit().putBoolean("enabled",value).remove("last").commit()){set("storage");return;}
            auto=value;
            cancel();schedule();pending=null;progress=0;
            set("idle");
            if(value)check(false,false,null);
            else{
                app.getSystemService(NotificationManager.class).cancel(NOTICE);
                worker.execute(()->{if(!auto){metadata.delete();apk.delete();}});
            }
        }
        private void send(){
            MainActivity a=screen.get();
            if(a==null||a.stopped||!a.initialData)return;
            a.send(MainActivity.object("type","update","supported",true,"current",current,"enabled",auto,
                "phase",phase,"latest",pending==null?"":pending.version,"when",when,"percent",progress));
        }
        private void set(String state){phase=state;send();}
        private void cancel(){
            sequence++;
            if(request!=null)request.cancel(true);
            finish();
        }
        void stopJob(){
            if(jobDone!=null){jobDone=null;cancel();set("idle");}
        }
        private void finish(){
            running=false;request=null;
            Runnable end=jobDone;jobDone=null;
            if(end!=null)end.run();
        }
        private void live(int id) throws InterruptedIOException {
            if(id!=sequence||Thread.currentThread().isInterrupted())throw new InterruptedIOException();
        }
        private boolean allowed(){
            try{return app.getPackageManager().canRequestPackageInstalls();}
            catch(RuntimeException ignored){return false;}
        }
        private String key() throws IOException {
            return new String(UpdateFeed.read(app.getAssets().open("verify.txt"),1024),StandardCharsets.US_ASCII).trim();
        }
        private UpdateFeed latest(UpdateFeed.Connection connection) throws Exception {
            ByteArrayOutputStream data=new ByteArrayOutputStream();
            if(mock){
                if(!fixture)throw new IOException();
                data.write(UpdateFeed.read(app.getAssets().open("test-update.txt"),2048));
            }else UpdateFeed.fetch(UpdateFeed.ADDRESS,data,2048,null,connection);
            return UpdateFeed.verify(data.toByteArray(),key());
        }
        private void validate(UpdateFeed info,File file)throws Exception{
            info.verifyFile(file);
            int flags=Build.VERSION.SDK_INT>=28?PackageManager.GET_SIGNING_CERTIFICATES:PackageManager.GET_SIGNATURES;
            PackageManager pm=app.getPackageManager();
            PackageInfo incoming=pm.getPackageArchiveInfo(file.getAbsolutePath(),flags);
            PackageInfo installed=pm.getPackageInfo(app.getPackageName(),flags);
            if(incoming==null||!app.getPackageName().equals(incoming.packageName)||version(incoming)!=info.code||
               !info.version.equals(incoming.versionName)||info.code<=version(installed)||
               !MessageDigest.isEqual(signer(incoming),signer(installed)))throw new GeneralSecurityException();
        }
        private void download(UpdateFeed info,int id,UpdateFeed.Connection connection)throws Exception{
            if(apk.isFile()&&metadata.isFile()){
                try{validate(info,apk);return;}catch(Exception invalid){metadata.delete();apk.delete();}
            }
            File file=File.createTempFile("update-",".apk",app.getCacheDir());
            try{
                UpdateFeed.Watch watch=percent->{
                    live(id);
                    main.post(()->{if(sequence==id&&running){progress=percent;set("download");}});
                };
                try(FileOutputStream out=new FileOutputStream(file)){
                    if(mock){
                        try(InputStream in=app.getAssets().open("test-update.apk")){UpdateFeed.transfer(in,out,info.size,watch);}
                    }else UpdateFeed.fetch(info.address(),out,info.size,watch,connection);
                    out.getFD().sync();
                }
                live(id);validate(info,file);live(id);
                if(!file.renameTo(apk))throw new IOException();
                try(FileOutputStream out=new FileOutputStream(metadata)){out.write(info.signed);out.getFD().sync();}
            }finally{file.delete();}
        }
        boolean check(boolean manual,boolean fetch,Runnable done){
            return check(manual,fetch,done,java.net.URL::openConnection);
        }
        boolean check(boolean manual,boolean fetch,Runnable done,UpdateFeed.Connection connection){
            if(running||phase.equals("installing")||!manual&&!auto){send();return false;}
            if(mock&&!fixture){
                when=stamp(System.currentTimeMillis());set("latest");return false;
            }
            long age=System.currentTimeMillis()-prefs.getLong("last",0);
            boolean recent=!manual&&age>=0&&age<INTERVAL;
            boolean cached=recent&&prefs.getInt("target",0)>code&&metadata.isFile()&&apk.isFile();
            if(fixture)android.util.Log.i("CDZMock","Update check recent="+recent+" cached="+cached);
            if(recent&&prefs.getInt("target",0)<=code){pending=null;set("latest");return false;}
            if(cached&&pending!=null&&phase.matches("ready|permission")){tryAuto();return false;}
            final UpdateFeed before=pending;
            final boolean transfer=auto||fetch;
            running=true;jobDone=done;progress=0;set("checking");
            final int id=++sequence;
            request=worker.submit(()->{
                try{
                    UpdateFeed info;
                    if(cached){
                        try{info=UpdateFeed.verify(UpdateFeed.read(new FileInputStream(metadata),2048),key());}
                        catch(Exception invalid){metadata.delete();throw new GeneralSecurityException();}
                    }else info=latest(connection);
                    live(id);
                    final UpdateFeed result=info;
                    boolean newer=info.code>code;
                    boolean get=newer&&transfer&&(!fetch||before!=null&&before.code==info.code);
                    if(get){
                        main.post(()->{if(sequence==id){pending=result;set("download");}});
                        download(info,id,connection);
                    }
                    if(!newer){metadata.delete();apk.delete();}
                    live(id);
                    main.post(()->{
                        if(sequence!=id)return;
                        finish();
                        pending=newer?result:null;
                        if(!cached){
                            long time=System.currentTimeMillis();
                            when=stamp(time);prefs.edit().putLong("last",time).putInt("target",result.code).apply();
                        }
                        if(!get){set(newer?"available":"latest");return;}
                        progress=100;set(allowed()?"ready":"permission");
                        MainActivity a=screen.get();
                        if(fixture&&a!=null)a.milestone("Update fixture ready "+result.code+" "+phase);
                        if(!tryAuto())notifyOnce();
                    });
                }catch(Exception|LinkageError e){
                    if(fixture)android.util.Log.i("CDZMock","Update fixture failed "+e.getClass().getSimpleName());
                    main.post(()->{
                        if(sequence!=id)return;
                        finish();pending=null;
                        set(e instanceof GeneralSecurityException?"invalid":e instanceof FileNotFoundException?"storage":"network");
                        if(fixture&&screen.get()!=null)screen.get().milestone("Update fixture failed "+phase);
                    });
                }
            });
            return true;
        }
        private void notifyOnce(){
            if(mock||!auto||pending==null||prefs.getInt("notified",0)==pending.code)return;
            try{
                if(!Reminders.permitted(app))return;
                JSONObject alerts=Vault.summary(app).optJSONObject("alerts");
                if(alerts!=null&&Reminders.quiet(alerts,java.time.LocalTime.now(DayWidget.MSK)))return;
                NotificationManager manager=app.getSystemService(NotificationManager.class);
                manager.createNotificationChannel(new NotificationChannel(CHANNEL,"Обновления Next",NotificationManager.IMPORTANCE_LOW));
                PendingIntent open=PendingIntent.getActivity(app,NOTICE,new Intent(app,MainActivity.class).putExtra("showUpdates",true),
                    PendingIntent.FLAG_IMMUTABLE|PendingIntent.FLAG_UPDATE_CURRENT);
                manager.notify(NOTICE,new Notification.Builder(app,CHANNEL).setSmallIcon(R.drawable.notify)
                    .setContentTitle("Next "+pending.version).setContentText("Обновление готово. Откройте настройки Next для установки.")
                    .setContentIntent(open).setAutoCancel(true).build());
                prefs.edit().putInt("notified",pending.code).apply();
            }catch(Exception ignored){}
        }
        void manual(MainActivity a){
            if(a!=screen.get()||!foreground||running||pending==null)return;
            if(phase.equals("available")){check(true,true,null);return;}
            if(!allowed()){
                try{a.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,Uri.parse("package:"+app.getPackageName())));}
                catch(Exception e){a.toast("Разрешите установку из Next в настройках Android.");}
                return;
            }
            if(phase.equals("ready")&&!a.showing())install(true);
        }
        private boolean tryAuto(){
            if(!auto||running||pending==null||!phase.equals("ready")||foreground||!canRestart||
                Build.VERSION.SDK_INT<31||!allowed()||prefs.getInt("confirmation",0)==pending.code)return false;
            install(false);return true;
        }
        private void install(boolean manual){
            final UpdateFeed info=pending;int id=++sequence;
            running=true;set("installing");
            request=worker.submit(()->{
                PackageInstaller installer=app.getPackageManager().getPackageInstaller();
                int session=-1;
                try{
                    UpdateFeed verified=UpdateFeed.verify(UpdateFeed.read(new FileInputStream(metadata),2048),key());
                    if(!verified.hash.equals(info.hash)||info.code!=verified.code)throw new GeneralSecurityException();
                    validate(verified,apk);
                    PackageInstaller.SessionParams options=new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
                    options.setAppPackageName(app.getPackageName());options.setSize(info.size);
                    if(Build.VERSION.SDK_INT>=31)options.setRequireUserAction(manual?
                        PackageInstaller.SessionParams.USER_ACTION_REQUIRED:PackageInstaller.SessionParams.USER_ACTION_NOT_REQUIRED);
                    session=installer.createSession(options);
                    try(PackageInstaller.Session update=installer.openSession(session)){
                        try(InputStream in=new FileInputStream(apk);OutputStream out=update.openWrite("base.apk",0,info.size)){
                            UpdateFeed.transfer(in,out,info.size,p->live(id));
                            update.fsync(out);
                        }
                        live(id);
                        String action=app.getPackageName()+".UPDATE."+UUID.randomUUID();
                        Intent result=new Intent(app,Result.class).setAction(action);
                        int flags=PendingIntent.FLAG_UPDATE_CURRENT|(Build.VERSION.SDK_INT>=31?PendingIntent.FLAG_MUTABLE:0);
                        PendingIntent receiver=PendingIntent.getBroadcast(app,session,result,flags);
                        if(!manual&&(!auto||foreground||!canRestart))throw new InterruptedIOException();
                        if(!prefs.edit().putInt("session",session).putString("action",action).putBoolean("manual",manual).commit())
                            throw new IOException();
                        update.commit(receiver.getIntentSender());
                        if(mock)android.util.Log.i("CDZMock","Update submitted to Android");
                    }
                }catch(Exception e){
                    if(session>=0)try{installer.abandonSession(session);}catch(Exception ignored){}
                    main.post(()->{
                        if(id!=sequence)return;
                        clearSession();finish();
                        if(!(e instanceof InterruptedIOException))prefs.edit().putInt("confirmation",info.code).apply();
                        set(e instanceof GeneralSecurityException?"invalid":e instanceof InterruptedIOException?"ready":"failed");
                        if(fixture&&screen.get()!=null)screen.get().milestone("Update install failed "+e.getClass().getSimpleName());
                    });
                }
            });
        }
        private void clearSession(){
            prefs.edit().remove("session").remove("action").remove("manual").apply();
        }
        void result(Intent intent){
            int session=prefs.getInt("session",-1);
            if(session<0||session!=intent.getIntExtra(PackageInstaller.EXTRA_SESSION_ID,-2)||
                !prefs.getString("action","").equals(intent.getAction()))return;
            int status=intent.getIntExtra(PackageInstaller.EXTRA_STATUS,PackageInstaller.STATUS_FAILURE);
            MainActivity a=screen.get();
            if(mock)android.util.Log.i("CDZMock","Update status "+status);
            if(status==PackageInstaller.STATUS_PENDING_USER_ACTION){
                Intent confirm=intent.getParcelableExtra(Intent.EXTRA_INTENT);
                if(confirm!=null&&prefs.getBoolean("manual",false)&&a!=null&&foreground){
                    try{a.startActivity(confirm);return;}catch(RuntimeException ignored){}
                }
                try{app.getPackageManager().getPackageInstaller().abandonSession(session);}catch(Exception ignored){}
            }
            clearSession();finish();
            if(status==PackageInstaller.STATUS_SUCCESS){
                metadata.delete();apk.delete();pending=null;
                app.getSystemService(NotificationManager.class).cancel(NOTICE);
                set("latest");
            }else{
                prefs.edit().putInt("confirmation",prefs.getInt("target",0)).apply();
                if(status==PackageInstaller.STATUS_PENDING_USER_ACTION){set("ready");notifyOnce();}
                else set(status==PackageInstaller.STATUS_FAILURE_ABORTED?"cancelled":"failed");
            }
        }
    }
}
