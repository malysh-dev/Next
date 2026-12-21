package dev.malysh.cdz;

import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.content.pm.PackageInfo;
import android.content.res.Configuration;
import android.graphics.Color;
import android.graphics.Insets;
import android.net.Uri;
import android.os.*;
import android.view.*;
import android.webkit.*;
import android.widget.*;
import java.util.concurrent.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import org.json.*;

@SuppressWarnings("deprecation")
public final class MainActivity extends Activity {
    static final String ORIGIN="https://dev.malysh.cdz";
    static final String INDEX=ORIGIN+"/index.html";
    static final String HOME="https://school.mos.ru/diary/homeworks/homeworks";
    static final String DETAIL="https://school\\.mos\\.ru/diary/homeworks/homeworks/[0-9]+_[a-zA-Z]+\\?active_tab=homework&sidebar=homeworks_[0-9]+";
    static final int WALL=12,DOC=15,ALERT=22,EXPORT=23,READER=24;
    OfflineReader offline;
    String exportText;
    int exportTicket;
    final Handler main=new Handler(Looper.getMainLooper());
    final ExecutorService io=Executors.newSingleThreadExecutor();
    final ExecutorService web=Executors.newSingleThreadExecutor();
    final Services services=new Services();
    FrameLayout root;
    LinearLayout browserPane;
    WebView local,diary,exam,scanner,current;
    WebMessagePort port;
    TextView server;
    Button question,back,tabs;
    ValueCallback<Uri[]> choose;
    int docTicket,scanToken;
    boolean stopped,foreground,near,showTestNotice,initialData;
    String theme="glass";
    boolean mock(){return getPackageName().endsWith(".mock");}
    AppUpdates.Manager updates;
    void showUpdates(){
        if(initialData&&getIntent().getBooleanExtra("showUpdates",false)){
            getIntent().removeExtra("showUpdates");
            send(object("type","showUpdates"));
        }
    }
    void milestone(String event){if(mock())android.util.Log.i("CDZMock",event);}
    boolean showing(){return browserPane!=null&&browserPane.getVisibility()==View.VISIBLE;}
    int dp(int value){return Math.round(value*getResources().getDisplayMetrics().density);}
    static JSONObject object(Object... pairs){
        JSONObject out=new JSONObject();
        try{for(int j=0;j<pairs.length;j+=2)out.put((String)pairs[j],pairs[j+1]);}catch(Exception ignore){}
        return out;
    }
    void send(JSONObject m){
        if(Looper.myLooper()!=Looper.getMainLooper()){main.post(()->send(m));return;}
        if(!stopped&&port!=null)try{port.postMessage(new WebMessage(m.toString()));}catch(Exception ignored){}
    }
    void reply(int ticket,Object value){send(object("type","reply","ticket",ticket,"result",value));}
    void fail(int ticket,String code){send(object("type","reply","ticket",ticket,"problem",code));}
    void toast(String message){send(object("type","toast","content",message));}
    void visible(){send(object("type","visibility","foreground",foreground,"visible",foreground&&!showing()));}
    void requestDate(){
        if(near&&initialData&&!stopped){near=false;send(object("type","nearest"));}
    }
    @Override public void onNewIntent(Intent i){
        super.onNewIntent(i);setIntent(i);near=i.getBooleanExtra("nearest",false);
        if(near&&offline!=null){offline.home();return;}
        if(near){showDesk();requestDate();}
        showUpdates();
    }
    @Override public void onCreate(Bundle saved){
        super.onCreate(saved);
        updates=AppUpdates.get(this);
        near=getIntent().getBooleanExtra("nearest",false);
        root=new FrameLayout(this);root.setBackgroundColor(Color.rgb(15,27,48));setContentView(root);
        if(Build.VERSION.SDK_INT>=30){
            getWindow().setDecorFitsSystemWindows(false);
            root.setOnApplyWindowInsetsListener((v,insets)->{
                Insets x=insets.getInsets(WindowInsets.Type.systemBars()|WindowInsets.Type.displayCutout()|WindowInsets.Type.ime());
                v.setPadding(x.left,x.top,x.right,x.bottom);return WindowInsets.CONSUMED;
            });
        }
        try{
            PackageInfo info=WebView.getCurrentWebViewPackage();
            if(info==null||Integer.parseInt(info.versionName.split("\\.")[0])<91){webviewIssue();return;}
            local=new WebView(this);settings(local);
            local.setBackgroundColor(Color.rgb(15,27,48));
            local.getSettings().setMediaPlaybackRequiresUserGesture(false);
            if(Build.VERSION.SDK_INT>=33)local.getSettings().setAlgorithmicDarkeningAllowed(false);
            else if(Build.VERSION.SDK_INT>=29)local.getSettings().setForceDark(WebSettings.FORCE_DARK_OFF);
            local.setWebViewClient(new WebViewClient(){
                @Override public boolean onRenderProcessGone(WebView view,RenderProcessGoneDetail detail){
                    milestone("Local renderer stopped. Crash = "+detail.didCrash());
                    detach(view);local=null;port=null;
                    if(!stopped)webviewIssue();
                    return true;
                }
                @Override public boolean shouldOverrideUrlLoading(WebView v,WebResourceRequest r){
                    if(!r.isForMainFrame())return false;
                    return !INDEX.equals(r.getUrl().toString());
                }
                @Override public void onPageFinished(WebView v,String url){
                    if(stopped||offline!=null||v!=local||!INDEX.equals(url)||!INDEX.equals(v.getUrl()))return;
                    milestone("Page ready");
                    if(port!=null)try{port.close();}catch(Exception ignored){}
                    WebMessagePort[] channel=v.createWebMessageChannel();port=channel[0];
                    port.setWebMessageCallback(new WebMessagePort.WebMessageCallback(){
                        @Override public void onMessage(WebMessagePort p,WebMessage m){
                            if(p!=port||!INDEX.equals(local.getUrl())||m.getData()==null||m.getData().length()>20000000)return;
                            try{handle(new JSONObject(m.getData()));}catch(Exception e){toast("Не получилось выполнить действие.");}
                        }
                    });
                    v.postWebMessage(new WebMessage("cdz-android-3",new WebMessagePort[]{channel[1]}),Uri.parse(ORIGIN));
                }
                @Override public WebResourceResponse shouldInterceptRequest(WebView v,WebResourceRequest r){
                    Uri u=r.getUrl();
                    if(!"dev.malysh.cdz".equals(u.getHost()))return r.isForMainFrame()?missing():null;
                    String path=u.getPath();
                    if(!"https".equals(u.getScheme())||u.getPort()!=-1||u.getUserInfo()!=null||path==null||
                        !path.matches("/[a-zA-Z0-9-]+\\.(?:html|css|js|png|svg|woff2)"))return missing();
                    String mime=path.endsWith(".js")?"application/javascript":path.endsWith(".css")?"text/css":
                        path.endsWith(".png")?"image/png":path.endsWith(".svg")?"image/svg+xml":path.endsWith(".woff2")?"font/woff2":"text/html";
                    try{
                        WebResourceResponse page=new WebResourceResponse(mime,mime.startsWith("text")||path.endsWith(".js")?"utf-8":null,getAssets().open(path.substring(1)));
                        page.setResponseHeaders(java.util.Collections.singletonMap("Cache-Control","no-store"));
                        return page;
                    }catch(Exception e){return missing();}
                }
                @Override public void onReceivedError(WebView v,WebResourceRequest r,WebResourceError e){if(r.isForMainFrame())webviewIssue();}
            });
            local.setWebChromeClient(new WebChromeClient(){
                @Override public boolean onConsoleMessage(ConsoleMessage m){
                    if(mock()&&m.messageLevel()==ConsoleMessage.MessageLevel.ERROR)
                        milestone("Script error in "+Uri.parse(m.sourceId()).getLastPathSegment()+" at "+m.lineNumber());
                    if(mock()&&m.message().matches("Device checks (passed|failed) [0-9]{1,2} step [0-9]{1,3}"))milestone(m.message());
                    return true;
                }
                @Override public boolean onShowFileChooser(WebView view,ValueCallback<Uri[]> callback,FileChooserParams params){
                    if(!INDEX.equals(view.getUrl()))return false;
                    if(choose!=null)choose.onReceiveValue(null);
                    choose=callback;
                    Intent i=new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE);
                    String accepts=java.util.Arrays.toString(params.getAcceptTypes());
                    boolean media=accepts.contains("video"),archive=accepts.contains("octet-stream")||accepts.contains(".cdz");
                    i.setType(media?"*/*":"image/*").putExtra(Intent.EXTRA_MIME_TYPES,media?
                        new String[]{"image/png","image/jpeg","image/webp","video/mp4","video/webm"}:new String[]{"image/png","image/jpeg","image/webp"});
                    if(archive){i.setType("*/*");i.removeExtra(Intent.EXTRA_MIME_TYPES);}
                    try{startActivityForResult(i,WALL);}catch(Exception e){choose.onReceiveValue(null);choose=null;}
                    return true;
                }
            });
            root.addView(local,new FrameLayout.LayoutParams(-1,-1));
            makePane();local.loadUrl(INDEX);
            main.postDelayed(()->{if(!stopped&&!initialData&&offline==null)webviewIssue();},55000);
        }catch(Exception|LinkageError error){webviewIssue();}
    }
    static WebResourceResponse missing(){
        return new WebResourceResponse("text/plain","utf-8",404,"Not Found",null,new ByteArrayInputStream(new byte[0]));
    }
    void detach(WebView view){
        if(view.getParent() instanceof ViewGroup)((ViewGroup)view.getParent()).removeView(view);
        view.destroy();
    }
    void webviewIssue(){
        if(stopped||offline!=null)return;
        scanToken++;services.cancel();
        if(port!=null)try{port.close();}catch(Exception ignored){}
        port=null;current=null;
        for(WebView w:new WebView[]{local,diary,exam,scanner}){
            if(w!=null)try{detach(w);}catch(Exception ignored){}
        }
        local=null;diary=null;exam=null;scanner=null;browserPane=null;
        offline=new OfflineReader(this);
    }
    void settings(WebView v){
        WebSettings s=v.getSettings();
        s.setJavaScriptEnabled(true);s.setDomStorageEnabled(true);
        s.setAllowFileAccess(false);s.setAllowContentAccess(false);s.setGeolocationEnabled(false);
        s.setMixedContentMode(WebSettings.MIXED_CONTENT_NEVER_ALLOW);
        s.setJavaScriptCanOpenWindowsAutomatically(false);s.setSupportMultipleWindows(false);
        CookieManager.getInstance().setAcceptThirdPartyCookies(v,false);
    }
    Button item(LinearLayout line,String label,View.OnClickListener listen){
        Button b=new Button(this);
        b.setMinWidth(0);b.setMinimumWidth(0);b.setAllCaps(false);b.setTextSize(14);
        b.setTextColor(Color.rgb(173,220,255));b.setText(label);b.setPadding(dp(9),0,dp(9),0);
        b.setBackgroundColor(Color.TRANSPARENT);b.setOnClickListener(listen);
        line.addView(b,new LinearLayout.LayoutParams(-2,dp(50)));
        return b;
    }
    void makePane(){
        browserPane=new LinearLayout(this);
        browserPane.setOrientation(LinearLayout.VERTICAL);browserPane.setBackgroundColor(Color.rgb(18,30,51));
        LinearLayout row=new LinearLayout(this);row.setGravity(Gravity.CENTER_VERTICAL);
        item(row,"‹ Next",v->showDesk());
        server=new TextView(this);server.setTextSize(12);server.setSingleLine();server.setTextColor(Color.WHITE);
        server.setEllipsize(android.text.TextUtils.TruncateAt.END);
        row.addView(server,new LinearLayout.LayoutParams(0,-2,1));
        tabs=item(row,"Вкладка",v->showSite(current==exam?diary:exam));
        question=item(row,"Взять вопрос",v->{showDesk();send(object("type","takeQuestion"));});
        back=item(row,"Обновить",v->{if(current!=null)current.reload();});
        browserPane.addView(row,new LinearLayout.LayoutParams(-1,dp(50)));
        browserPane.setVisibility(View.GONE);root.addView(browserPane,new FrameLayout.LayoutParams(-1,-1));
    }
    static boolean permitted(String url){
        if(url==null||url.contains("\\")||url.length()>8192)return false;
        try{
            java.net.URI u=new java.net.URI(url);String host=u.getHost();
            if(!"https".equals(u.getScheme())||u.getUserInfo()!=null||u.getPort()!=-1&&u.getPort()!=443||host==null)return false;
            return host.equals("mos.ru")||host.endsWith(".mos.ru")||host.equals("gosuslugi.ru")||host.endsWith(".gosuslugi.ru");
        }catch(Exception e){return false;}
    }
    boolean isExam(){
        return current!=null&&permitted(current.getUrl())&&current.getUrl().startsWith("https://uchebnik.mos.ru/exam/");
    }
    void site(){
        if(current==null)return;
        String link=current.getUrl();
        String host=permitted(link)?Uri.parse(link).getHost():"";
        String page=isExam()?Uri.parse(link).getPath():"";
        server.setText(host);question.setVisibility(isExam()?View.VISIBLE:View.GONE);
        back.setVisibility(isExam()?View.GONE:View.VISIBLE);
        tabs.setVisibility(exam==null?View.GONE:View.VISIBLE);tabs.setText(exam==current?"Дневник":"Тест");
        send(object("type","site","host",host,"exam",exam!=null,"page",page,"inTest",current==exam));
    }
    WebView online(boolean hidden){
        WebView v=new WebView(this);settings(v);v.setBackgroundColor(Color.WHITE);
        v.getSettings().setSupportMultipleWindows(true);
        v.getSettings().setUseWideViewPort(true);v.getSettings().setLoadWithOverviewMode(true);
        v.getSettings().setBuiltInZoomControls(true);v.getSettings().setDisplayZoomControls(false);
        v.setWebViewClient(new WebViewClient(){
            @Override public boolean onRenderProcessGone(WebView view,RenderProcessGoneDetail detail){
                if(view==scanner){scanner=null;scanToken++;}
                if(view==diary)diary=null;
                if(view==exam)exam=null;
                if(view==current)current=null;
                detach(view);
                if(!stopped&&local!=null){
                    showDesk();
                    send(object("type","site","host","","page","","exam",exam!=null,"inTest",false));
                    toast("Страница МЭШ закрылась. Откройте её ещё раз.");
                }
                return true;
            }
            @Override public boolean shouldOverrideUrlLoading(WebView view,WebResourceRequest r){
                return r.isForMainFrame()&&!permitted(r.getUrl().toString())&&!"about:blank".equals(r.getUrl().toString());
            }
            @Override public void onPageStarted(WebView host,String url,android.graphics.Bitmap icon){
                if(host==current)site();
            }
            @Override public void onPageFinished(WebView host,String url){
                if(host==current){site();CookieManager.getInstance().flush();}
            }
            @Override public void doUpdateVisitedHistory(WebView host,String url,boolean reload){if(host==current)site();}
        });
        v.setWebChromeClient(new WebChromeClient(){
            @Override public boolean onCreateWindow(WebView view,boolean dialog,boolean gesture,Message result){
                if(hidden||!gesture||view!=diary)return false;
                if(exam!=null){showSite(exam);return false;}
                exam=online(false);showSite(exam);
                ((WebView.WebViewTransport)result.obj).setWebView(exam);result.sendToTarget();return true;
            }
            @Override public void onCloseWindow(WebView w){if(w==exam)closeExam();}
        });
        if(hidden){
            root.addView(v,0,new FrameLayout.LayoutParams(-1,-1));v.setVisibility(View.INVISIBLE);
        }else{
            browserPane.addView(v,new LinearLayout.LayoutParams(-1,0,1));v.setVisibility(View.GONE);
        }
        return v;
    }
    void closeExam(){
        if(exam==null)return;
        WebView old=exam;exam=null;browserPane.removeView(old);old.destroy();
        current=diary;
        if(showing())showSite(diary);else site();
    }
    void showSite(WebView next){
        if(next==null)return;
        if(current!=null&&current!=next)current.setVisibility(View.GONE);
        current=next;current.setVisibility(View.VISIBLE);browserPane.setVisibility(View.VISIBLE);
        local.setVisibility(View.INVISIBLE);current.requestFocus();site();visible();tone(theme);
    }
    void showDesk(){
        if(local==null||browserPane==null)return;
        browserPane.setVisibility(View.GONE);local.setVisibility(View.VISIBLE);local.requestFocus();visible();tone(theme);
        site();
        if(current!=null)send(object("type","backToDesk"));
    }
    String script(String id)throws Exception{
        try(InputStream s=getAssets().open("scan-"+id+".txt")){return new String(Services.read(s,90000),StandardCharsets.UTF_8);}
    }
    void visit(int t,String url){
        if(!(HOME.equals(url)||(HOME+"?view=past").equals(url)||url.matches(DETAIL))||mock()){fail(t,"denied");return;}
        if(scanner==null)scanner=online(true);
        int session=++scanToken;
        scanner.stopLoading();scanner.loadUrl(url);
        long deadline=SystemClock.elapsedRealtime()+35000;
        main.postDelayed(()->inspect(t,url,session,deadline),650);
    }
    void inspect(int t,String url,int session,long deadline){
        if(stopped||session!=scanToken){fail(t,"cancelled");return;}
        if(SystemClock.elapsedRealtime()>deadline){fail(t,"timeout");return;}
        Runnable retry=()->main.postDelayed(()->inspect(t,url,session,deadline),510);
        String real=scanner.getUrl();
        if(real==null||scanner.getProgress()<90){retry.run();return;}
        if(!permitted(real)||!real.startsWith(HOME)){
            if("about:blank".equals(real)){retry.run();return;}
            reply(t,object("state","login"));return;
        }
        if(!Uri.parse(url).getPath().equals(Uri.parse(real).getPath())){retry.run();return;}
        if(HOME.equals(Uri.parse(real).buildUpon().clearQuery().fragment(null).build().toString())&&
           url.endsWith("?view=past")!=real.contains("view=past")){retry.run();return;}
        try{
            scanner.evaluateJavascript(script("diary"),r->{
                try{
                    if(scanner==null||session!=scanToken||!real.equals(scanner.getUrl())){fail(t,"changed");return;}
                    JSONObject o=new JSONObject(r);
                    if("loading".equals(o.optString("state"))){retry.run();return;}
                    reply(t,o);
                }catch(Exception problem){retry.run();}
            });
        }catch(Exception e){fail(t,"unavailable");}
    }
    void examRead(int t,JSONObject a,boolean numbers)throws Exception{
        if(!isExam()||!Uri.parse(current.getUrl()).getPath().equals(a.optString("page"))){fail(t,"changed");return;}
        WebView tab=current;String page=tab.getUrl();
        String js=script(numbers?"numbers":"question");
        if(a.has("set"))js=js.replace(numbers?"/*REQUEST*/null":"/*FILL*/null",a.getJSONObject("set").toString());
        tab.evaluateJavascript(js,r->{
            if(tab!=current||!page.equals(tab.getUrl())){fail(t,"changed");return;}
            try{reply(t,new JSONObject(r));}catch(Exception problem){fail(t,"invalid");}
        });
    }
    void handle(JSONObject a)throws Exception{
        int t=a.optInt("ticket");String op=a.optString("op"),text=a.optString("text");
        switch(op){
            case "boot":
                milestone("Handshake");
                io.execute(()->{
                    try{
                        String raw=Vault.read(this,"data");
                        reply(t,object("data",raw.isEmpty()?new JSONObject():new JSONObject(raw),
                            "hasKey",!Vault.read(this,"access").isEmpty(),"hasZaiKey",!Vault.read(this,"zai").isEmpty()));
                    }catch(Exception e){fail(t,"storage");}
                });
                break;
            case "ready":
                milestone("Desk ready");initialData=true;visible();requestDate();
                updates.ready(this,mock()&&getIntent().getIntExtra("runChecks",0)==3);
                showUpdates();
                if(mock()&&getIntent().hasExtra("runChecks")){
                    for(String id:new String[]{"diary","numbers","question"}){
                        if(script(id).trim().isEmpty())throw new IOException();
                    }
                    milestone("Diary assets ready");
                    int round=getIntent().getIntExtra("runChecks",0);
                    if(round!=3)local.evaluateJavascript("window.checkPhone("+round+")",null);
                }
                break;
            case "save":{
                JSONObject snapshot=a.getJSONObject("snapshot"),summary=a.getJSONObject("summary");
                io.execute(()->{
                    try{
                        Vault.write(this,"data",snapshot.toString());
                        String snap=summary.toString();
                        if(!snap.equals(Vault.read(this,"summary"))){
                            Vault.write(this,"summary",snap);DayWidget.refresh(this);Reminders.schedule(this);
                        }
                        reply(t,true);
                    }catch(Exception e){fail(t,"storage");}
                });
                break;
            }
            case "findBook":
                if(!mock()&&text.length()<=300&&text.matches("[а-яА-ЯёЁa-zA-Z0-9 .,’'«»()№§–—-]+")){
                    Uri address=Uri.parse("https://yandex.ru/search/").buildUpon().appendQueryParameter("text",text).build();
                    try{startActivity(new Intent(Intent.ACTION_VIEW,address).addCategory(Intent.CATEGORY_BROWSABLE));}
                    catch(ActivityNotFoundException missing){toast("Откройте поиск в браузере.");}
                }
                break;
            case "openZai":
                if(!mock())try{startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse("https://z.ai/manage-apikey/apikey-list")));}
                catch(ActivityNotFoundException missing){toast("Откройте z.ai в браузере и выберите API Keys.");}
                break;
            case "key":case "zaiKey":
                if(mock()){fail(t,"invalid");break;}
                io.execute(()->{
                    try{
                        boolean zai=op.equals("zaiKey");
                        if(text.isEmpty())Vault.forget(this,zai);
                        else if(text.matches(Services.KEY)&&!text.equals(Vault.read(this,zai?"access":"zai")))Vault.write(this,zai?"zai":"access",text);
                        else {fail(t,"invalid");return;}
                        reply(t,true);
                    }catch(Exception e){fail(t,"storage");}
                });
                break;
            case "ask":case "resource":{
                int g=services.generation;
                if(mock()){fail(t,"unavailable");return;}
                web.execute(()->{
                    try{
                        String value=op.equals("ask")?services.answer(this,a,g):services.page(text,g);
                        if(services.generation==g)reply(t,value);else fail(t,"cancelled");
                    }catch(Services.Problem problem){fail(t,problem.code);}
                    catch(Exception e){fail(t,services.generation==g?"unavailable":"cancelled");}
                });
                break;
            }
            case "visit":visit(t,text);break;
            case "open":
                if(mock())break;
                if(!(HOME.equals(text)||text.matches(DETAIL)))return;
                if(diary==null)diary=online(false);
                showSite(diary);
                if(!text.equals(diary.getUrl()))diary.loadUrl(text);
                break;
            case "reviewExam":
                if(foreground&&isExam()&&Uri.parse(current.getUrl()).getPath().equals(a.optString("page")))showDesk();
                break;
            case "tab":showSite(a.optBoolean("value")&&exam!=null?exam:diary);break;
            case "read":case "numbers":examRead(t,a,op.equals("numbers"));break;
            case "closeTest":closeExam();break;
            case "cancel":services.cancel();break;
            case "autoUpdate":updates.toggle(a.optBoolean("value",false));break;
            case "checkUpdate":updates.check(true,false,null);break;
            case "installUpdate":updates.manual(this);break;
            case "updateIdle":updates.idle(this,a.optBoolean("value",false));break;
            case "hide":moveTaskToBack(true);break;
            case "copy":
                if(!text.isEmpty()&&text.length()<=110000){
                    getSystemService(ClipboardManager.class).setPrimaryClip(ClipData.newPlainText("Next",text));reply(t,true);
                }else fail(t,"invalid");
                break;
            case "notify":
                if(!Reminders.notify(this,a.optInt("number"),text,false)&&a.optInt("number")==9)enableAlerts(true);
                break;
            case "permission":enableAlerts(false);break;
            case "testAlert":enableAlerts(true);break;
            case "focus":Reminders.focus(this,a.optLong("end",0));break;
            case "timerFinished":Reminders.finishFocus(this);break;
            case "widget":
                if(!DayWidget.pin(this))toast("На главном экране удерживайте свободное место и выберите виджет Next.");
                break;
            case "source":
                if(Services.source(text)&&!text.contains("%2e")&&!text.contains("%2E"))
                    startActivity(new Intent(Intent.ACTION_VIEW,Uri.parse(text)).addCategory(Intent.CATEGORY_BROWSABLE));
                break;
            case "savePackage":
                if(text.length()>2500000||!text.matches("CDZ3\\.[A-Za-z0-9+/]{16}\\.[A-Za-z0-9+/]+={0,2}")){
                    fail(t,"invalid");break;
                }
                exportText=text;exportTicket=t;
                try{startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("application/octet-stream").putExtra(Intent.EXTRA_TITLE,"Записи.cdz"),EXPORT);}
                catch(Exception e){exportTicket=0;exportText=null;fail(t,"invalid");}
                break;
            case "document":
                docTicket=t;
                try{startActivityForResult(new Intent(Intent.ACTION_OPEN_DOCUMENT).addCategory(Intent.CATEGORY_OPENABLE)
                    .setType("application/vnd.openxmlformats-officedocument.wordprocessingml.document"),DOC);}
                catch(Exception e){docTicket=0;fail(t,"invalid");}
                break;
            case "tone":tone(a.optString("shade","glass"));break;
            default:fail(t,"unknown");
        }
    }
    static int chromeColor(String shade){
        switch(shade){
            case "ink":return Color.BLACK;
            case "forest":return 0xff0e2524;
            case "dark":return 0xff15161a;
            case "plum":return 0xff241731;
            case "paper":return 0xfff4f5f9;
            case "ice":return 0xffe6f3ff;
            case "mint":return 0xffe3f7ef;
            case "dune":return 0xfff6eddf;
            case "lilac":return 0xfff1eaff;
            case "offline":return 0xff121a29;
            default:return 0xff111a2f;
        }
    }
    void tone(String shade){
        theme=shade;
        int bg=showing()?0xff121e33:chromeColor(shade);
        boolean light=Color.luminance(bg)>0.5f;
        root.setBackgroundColor(bg);
        if(local!=null&&!showing())local.setBackgroundColor(bg);
        if(Build.VERSION.SDK_INT>=29)getWindow().setNavigationBarContrastEnforced(false);
        getWindow().setStatusBarColor(bg);getWindow().setNavigationBarColor(bg);
        if(Build.VERSION.SDK_INT>=30){
            WindowInsetsController c=getWindow().getInsetsController();
            int flags=WindowInsetsController.APPEARANCE_LIGHT_STATUS_BARS|WindowInsetsController.APPEARANCE_LIGHT_NAVIGATION_BARS;
            if(c!=null)c.setSystemBarsAppearance(light?flags:0,flags);
        }else root.setSystemUiVisibility(light?View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR|View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR:0);
    }
    void enableAlerts(boolean test){
        if(Build.VERSION.SDK_INT>=33&&checkSelfPermission("android.permission.POST_NOTIFICATIONS")!=PackageManager.PERMISSION_GRANTED){
            showTestNotice=test;
            requestPermissions(new String[]{"android.permission.POST_NOTIFICATIONS"},ALERT);return;
        }
        if(!Reminders.permitted(this)||test&&!Reminders.notify(this,9,"Уведомления включены. Это проверка.",true)){
            toast("Разрешите уведомления Next в настройках Android.");return;
        }
        Reminders.schedule(this);
    }
    @Override public void onRequestPermissionsResult(int code,String[] names,int[] grant){
        super.onRequestPermissionsResult(code,names,grant);
        if(code!=ALERT)return;
        if(grant.length>0&&grant[0]==PackageManager.PERMISSION_GRANTED)enableAlerts(showTestNotice);
        else toast("Уведомления отключены в Android.");
        showTestNotice=false;
    }
    @Override public void onActivityResult(int code,int result,Intent i){
        super.onActivityResult(code,result,i);
        Uri uri=result==RESULT_OK&&i!=null?i.getData():null;
        if(uri!=null&&!"content".equals(uri.getScheme()))uri=null;
        if(code==READER&&offline!=null){offline.selectedFile(uri);return;}
        if(code==WALL&&choose!=null){choose.onReceiveValue(uri==null?null:new Uri[]{uri});choose=null;}
        if(code==EXPORT&&exportTicket!=0){
            int t=exportTicket;String data=exportText;
            exportText=null;exportTicket=0;Uri to=uri;
            if(uri==null){fail(t,"cancelled");return;}
            io.execute(()->{
                try{
                    try(OutputStream out=getContentResolver().openOutputStream(to,"wt")){
                        out.write(data.getBytes(StandardCharsets.US_ASCII));
                    }
                    reply(t,true);
                }catch(Exception e){fail(t,"invalid");}
            });
        }
        if(code==DOC&&docTicket!=0){
            int t=docTicket;docTicket=0;Uri source=uri;
            if(uri==null){fail(t,"cancelled");return;}
            io.execute(()->{
                try{reply(t,Services.document(this,source));}catch(Exception e){fail(t,"invalid");}
            });
        }
    }
    @Override public void onBackPressed(){
        if(offline!=null&&offline.back())return;
        if(showing()){if(current!=null&&current.canGoBack())current.goBack();else showDesk();}
        else if(port==null)super.onBackPressed();
        else send(object("type","androidBack"));
    }
    @Override public void onResume(){
        super.onResume();foreground=true;
        updates.attach(this);
        if(local!=null)local.onResume();
        if(current!=null)current.onResume();
        if(scanner!=null)scanner.onResume();
        visible();
    }
    @Override public void onPause(){
        foreground=false;visible();
        if(local!=null)local.onPause();
        if(current!=null)current.onPause();
        if(scanner!=null)scanner.onPause();
        super.onPause();
    }
    @Override public void onStop(){
        super.onStop();
        updates.background(this);
    }
    @Override public void onDestroy(){
        updates.detach(this);
        stopped=true;services.cancel();scanToken++;main.removeCallbacksAndMessages(null);
        if(choose!=null)choose.onReceiveValue(null);
        if(port!=null)try{port.close();}catch(Exception ignored){}
        for(WebView w:new WebView[]{local,diary,exam,scanner}){
            if(w==null)continue;
            detach(w);
        }
        web.shutdownNow();io.shutdown();super.onDestroy();
    }
}
