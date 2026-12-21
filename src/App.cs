using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32;

namespace Cdz {
  static class Program {
    internal static Action AfterExit;
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int id,IntPtr wp,IntPtr lp);
    [DllImport("user32.dll")] public static extern int RegisterWindowMessage(string name);
    public static readonly int Wake=RegisterWindowMessage("CdzDesk.Activate.821F0D8.2");
    [STAThread] static void Main(string[] args) {
      bool first;
#if TESTS
      using(var m=new Mutex(true,null,out first)) {
#else
      using(var m=new Mutex(true,@"Local\CdzDesk_821F0D8_v2",out first)) {
#endif
        if(!first){PostMessage(new IntPtr(0xffff),Wake,IntPtr.Zero,IntPtr.Zero);return;}
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try {Application.Run(new Desk(args.Contains("--background")));}
        catch(Exception ex){MessageBox.Show("Не удалось открыть приложение. "+ex.GetType().Name,"Next",MessageBoxButtons.OK,MessageBoxIcon.Error);}
      }
      if(AfterExit!=null)AfterExit();
    }
  }
  public class MessageIn {
    public List<Note> rows;
    public Bookshelf shelf;
    public string action,id,stamp,text,date,subject,image;
    public int number;
    public int[] numbers;
    public Question question;
    public bool value,anonymous;
  }
  public class Reading:Question { public int before,total; public string state; public bool editable; }

  public partial class Desk:Form {
    readonly ReviewDivider divider=new ReviewDivider();
    readonly WebView2 ui=new WebView2(), diary=new WebView2(), scanner=new WebView2(), test=new WebView2();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer pulse=new System.Windows.Forms.Timer {Interval=30000};
    readonly CancellationTokenSource lifetime=new CancellationTokenSource();
    readonly Cache data;
    readonly bool background;
    bool focusReview,ready,split,inTest,scanning,working,closed,scanAfterLogin,connected;
    DateTime nextScan=DateTime.MaxValue,lastAttempt=DateTime.MinValue;
    string notice="Подключаем дневник…",stage="scan",selected="",sourceStamp="",lastDraft="",waitText="";
    int progress,total;
    const string StartupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int id,ref int value,int size);
    bool DarkTheme {get{return new[]{"dark","glass","forest","ink","plum"}.Contains(data.theme);}}
    void ApplyTheme(){
      bool dark=DarkTheme;
      BackColor=dark?Color.FromArgb(21,27,36):Color.FromArgb(247,248,251);
      divider.ForeColor=dark?Color.FromArgb(164,178,197):Color.FromArgb(104,118,137);
      if(!IsHandleCreated)return;
      try{
        int value=dark?1:0;
        DwmSetWindowAttribute(Handle,20,ref value,4);
        value=ColorTranslator.ToWin32(BackColor);
        DwmSetWindowAttribute(Handle,35,ref value,4);
      }catch(EntryPointNotFoundException){}
    }
    public Desk(bool startHidden) {
      Text="Next · Задания из МЭШ";BackColor=Color.FromArgb(248,249,250);
      Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
      StartPosition=FormStartPosition.CenterScreen;
      ClientSize=new Size(1170,792); MinimumSize=new Size(790,560);
      background=startHidden;
      if(background){Opacity=0;ShowInTaskbar=false;}
      try {data=Data.Load();}catch {
        if(File.Exists(Data.State))File.Move(Data.State,Data.State+"."+DateTime.Now.Ticks+".bak");
        data=new Cache();notice="Сохранённые данные не открылись. Обновите список.";
      }
      askWritten=(model,q,cancel)=>RequestAnswers(model,new[]{q},cancel)[0];
      askGroup=RequestAnswers;
      if(data.cooldown>DateTime.UtcNow.AddMinutes(15))data.cooldown=DateTime.UtcNow.AddMinutes(15);
      if(ReserveConfigured&&data.drafts.Any(ZaiDenied)){
        if(!data.drafts.Any(d=>d.pending&&ZaiDenied(d)))data.zaiRejected=true;
        RecoverAccess();
      }
      Notes.Restore(data,library);ApplyTheme();
      foreach(var view in new[]{scanner,diary,test,ui}){view.Visible=view==ui;Controls.Add(view);}
      divider.Visible=false;
      divider.MoveTo=ResizeReview;
      divider.Commit=Save;
      Controls.Add(divider);
      divider.BringToFront();
      ui.DefaultBackgroundColor=BackColor;
      tray.Icon=Icon;tray.Text="Next";tray.DoubleClick+=(s,e)=>RestoreDesk();tray.BalloonTipClicked+=(s,e)=>RestoreDesk();
      var menu=new ContextMenuStrip();
      menu.Items.Add("Открыть Next",null,(s,e)=>RestoreDesk());
      menu.Items.Add("Показать виджет",null,(s,e)=>OpenWidget());
      menu.Items.Add("Проверить дневник",null,async(s,e)=>{RestoreDesk();if(ready)await Scan();});
      menu.Items.Add("Выход",null,(s,e)=>Close());
      tray.ContextMenuStrip=menu;tray.Visible=true;
      Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized&&ready){Hide();return;}Arrange();};
      Shown+=Initialize;
      VisibleChanged+=(s,e)=>{if(!Visible)hiddenSince=DateTime.UtcNow;if(ready)Post(new {type="visibility",visible=Visible});};
      FormClosing+=(s,e)=>FinishUpdate(e.CloseReason);
      FormClosing+=(s,e)=>{closed=true;lifetime.Cancel();pulse.Stop();tray.Visible=false;tray.Dispose();if(widget!=null&&!widget.IsDisposed)widget.Close();};
      Arrange();
    }
    protected override void WndProc(ref Message msg) {
      if(msg.Msg==Program.Wake){RestoreDesk();return;}
      base.WndProc(ref msg);
    }
    void RestoreDesk(){Opacity=1;ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();Arrange();if(ready)RefreshTime();}
    int displayedHour=-1;
    string displayedPause="";
    void RefreshTime(){
      var d=Data.Today.ToString("yyyy-MM-dd");
      if(dayKey==d&&displayedHour==MoscowHour&&displayedPause==PauseStatus)return;
      dayKey=d;Send();
    }
    int ReviewWidth(int w,int gap){
      int preferred=data.reviewWidth>0&&data.reviewWidth<=32768
        ?(int)Math.Round(data.reviewWidth*divider.ScaleFactor):Math.Min((int)(w*.44),720);
      int minimum=Math.Min((int)(320*divider.ScaleFactor),(int)(w*.44));
      int rightMinimum=Math.Min((int)(400*divider.ScaleFactor),w/2);
      return Math.Max(1,Math.Max(minimum,Math.Min(preferred,w-gap-rightMinimum)));
    }
    void ResizeReview(int x){
      if(!split||focusReview)return;
      if(x==ReviewDivider.DefaultWidthRequest)data.reviewWidth=0;
      else{
        data.reviewWidth=Math.Max(1,(int)Math.Round(x/divider.ScaleFactor));
        data.reviewWidth=(int)Math.Round(ReviewWidth(ClientSize.Width,divider.Width)/divider.ScaleFactor);
      }
      Arrange();
    }
    void Arrange(){
      int w=ClientSize.Width,h=ClientSize.Height;
      int gap=(int)Math.Round(10*divider.ScaleFactor);
      int left=split?ReviewWidth(w,gap):w;
      divider.Visible=split&&!focusReview;
      divider.SetBounds(left,0,gap,h);
      ui.SetBounds(0,0,focusReview?w:left,h);
      scanner.SetBounds(0,0,1200,820);
      int right=left+gap;
      diary.SetBounds(right,0,Math.Max(1,w-right),h);test.Bounds=diary.Bounds;
      diary.Visible=split&&!focusReview&&!inTest;test.Visible=split&&!focusReview&&inTest;
    }
    WebView2 Browser {get{return inTest?test:diary;}}
    string Host(WebView2 view){
      if(view==null||view.Source==null||view.Source.Scheme!="https")return "";
      return view.Source.Host;
    }
    static bool Allowed(string address){
      Uri u;
      if(!Uri.TryCreate(address,UriKind.Absolute,out u)||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo.Length!=0)return false;
      return new[]{"mos.ru","gosuslugi.ru"}.Any(d=>u.Host==d||u.Host.EndsWith("."+d,StringComparison.Ordinal));
    }
    void Wire(WebView2 v) {
      var core=v.CoreWebView2;
      core.Settings.IsWebMessageEnabled=false;
      core.Settings.AreHostObjectsAllowed=false;
      core.NavigationStarting+=(s,e)=>{
        if(e.Uri!="about:blank"&&!Allowed(e.Uri)){e.Cancel=true;if(v!=scanner)Toast("Ссылка ведёт за пределы МЭШ. Откройте её в своём браузере.");}
        if(v!=scanner){sourceStamp="";Send();}
      };
      core.SourceChanged+=(s,e)=>{if(v!=scanner)Send();};
      core.DocumentTitleChanged+=(s,e)=>{if(v!=scanner&&scanAfterLogin)CheckLogin();};
      core.NavigationCompleted+=(s,e)=>{if(v!=scanner){Send();if(scanAfterLogin)CheckLogin();}};
      core.WindowCloseRequested+=(s,e)=>{if(v==test){focusReview=false;inTest=false;sourceStamp="";Arrange();Send();}};
      core.NewWindowRequested+=(s,e)=>{
        e.Handled=true;
        if(v==scanner||!e.IsUserInitiated||(!Allowed(e.Uri)&&e.Uri!="about:blank"&&!String.IsNullOrEmpty(e.Uri)))return;
        if(v==diary&&test.CoreWebView2!=null&&(test.Source==null||test.Source.AbsoluteUri=="about:blank")){
          e.NewWindow=test.CoreWebView2;inTest=true;split=true;Arrange();Send();
        }else if(Allowed(e.Uri)){
          if(v==diary&&test.Source!=null&&test.Source.AbsoluteUri!="about:blank"){
            Toast("Окно задания уже занято. Завершите работу с открытой вкладкой или закройте её.");inTest=true;Arrange();Send();
          }else v.CoreWebView2.Navigate(e.Uri);
        }
      };
    }
    async void Initialize(object sender,EventArgs args){
      try{
        ApplyTheme();
        string folder=Path.Combine(Data.Profile,"Browser");
        var env=await CoreWebView2Environment.CreateAsync(null,folder);
        await ui.EnsureCoreWebView2Async(env);
        var shell=ui.CoreWebView2;
        shell.SetVirtualHostNameToFolderMapping(Data.UiHost,Path.Combine(Data.Root,"ui"),CoreWebView2HostResourceAccessKind.Deny);
        shell.NavigationStarting+=(s,e)=>{if(e.Uri!=Data.Ui&&e.Uri!=Data.Ui+"index.html")e.Cancel=true;};
        shell.NewWindowRequested+=(s,e)=>e.Handled=true;
        shell.WebMessageReceived+=OnMessage;
        shell.Settings.AreHostObjectsAllowed=false;
        shell.NavigationCompleted+=(s,e)=>{if(e.IsSuccess)Send();};
        shell.Navigate(Data.Ui+"index.html");
        foreach(var v in new[]{diary,test,scanner}){await v.EnsureCoreWebView2Async(env);Wire(v);}
#if TESTS
        Mocks(env);
#endif
        ready=true;
        if(background)Hide();
        UpdateTick();
        pulse.Tick+=async(s,e)=>{
          UpdateTick();
          RefreshTime();
          CheckLogin();
          if(!scanning&&!working&&data.hourly&&DateTime.UtcNow>=nextScan)await Scan();
          Reminder();
          await GuestTick();
          if(!scanning&&!working&&HasAI&&data.hourly&&data.drafts.Any(d=>d.pending)&&DateTime.UtcNow>=NextAI)await RetryOne();
          await NextNote();
        };
        pulse.Start();Send();await Scan();
#if TESTS
        await VerifyApplication();
#endif
      }catch(Exception ex){
#if TESTS
        Console.WriteLine(ex.ToString());Environment.ExitCode=1;Close();
#else
        if(!closed){RestoreDesk();MessageBox.Show("Проверьте установку Microsoft Edge WebView2 и файлы программы. Ошибка "+ex.GetType().Name,"Next");Close();}
#endif
      }
    }
    void CheckLogin() {
      if(!ready||!scanAfterLogin||scanning||working||Host(diary)!="school.mos.ru"||!diary.Source.AbsolutePath.StartsWith("/diary/"))return;
      if((DateTime.UtcNow-lastAttempt).TotalSeconds<8)return;
      SoonAfterLogin();
    }
    async void SoonAfterLogin(){
      scanAfterLogin=false;
      try{await Task.Delay(1800,lifetime.Token);if(!scanning&&!closed)await Scan();}catch(OperationCanceledException){}
    }
    bool AutoStart {
      get {using(var key=Registry.CurrentUser.OpenSubKey(StartupKey))return key!=null&&(string)key.GetValue("CdzDesk")=="\""+Application.ExecutablePath+"\" --background";}
      set {using(var key=Registry.CurrentUser.CreateSubKey(StartupKey)){
        if(value)key.SetValue("CdzDesk","\""+Application.ExecutablePath+"\" --background");
        else key.DeleteValue("CdzDesk",false);
      }}
    }
    string reviewPage="";
    int reviewRevision;
    void Send(){
      if(closed||ui.CoreWebView2==null||Host(ui)!=Data.UiHost)return;
      string page=ExamKey();
      if(page!=reviewPage){
        reviewPage=page;reviewRevision++;
        lastDraft="";sourceStamp="";guestGroup="";collectedPage="";collected.Clear();
        if(page!="")WatchExam(page,reviewRevision);
      }
      displayedHour=MoscowHour;
      displayedPause=PauseStatus;
      SendNotes();RefreshWidget();
      var drafts=data.drafts.Select(d=>new {d.key,d.label,d.created,d.pending,d.answers,d.group,d.question.number,agreed=Models.Consensus(d),canFill=CanCompare&&Models.Consensus(d)!=""&&d.question.stamp!=""&&d.question.stamp==sourceStamp&&OnExam(),
        displayAnswer=Models.Display(d),canFind=OnExam()&&d.question.number>0&&d.question.stamp==QuestionStamp(d.question)});
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="state",reviewRevision,ready,notice,stage,connected,split,focusReview,inTest,scanning,working,selected,progress,total,lastDraft,waitText,
        host=Host(Browser),openTab=test.Source!=null&&test.Source.AbsoluteUri!="about:blank",hourly=data.hourly,autoStart=AutoStart,
        guestGroup,guestRetry=PauseLabel(guestAt),retry=PauseLabel(NextAI),update=UpdateState(),
        data.alerts,ai=AIState(),visible=Visible,data.lastGood,data.lastCheck,items=data.items,drafts=drafts.ToList()}));
    }
    void Toast(string content){
      if(!closed&&ui.CoreWebView2!=null)ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="toast",content}));
    }
    void Save(){try{Data.Save(data);}catch{Toast("Не получилось сохранить изменения на компьютере.");}}
    void OpenDiary(Item row){
      if(!ready)return;
      string address=row==null?Data.Home:row.url;
      if(address!=Data.Home&&!Data.Link.IsMatch(address))return;
      selected=row==null?"":row.id;sourceStamp="";
      split=true;inTest=false;Arrange();
      if(!connected)scanAfterLogin=true;
      if(diary.Source==null||diary.Source.AbsoluteUri!=address)diary.CoreWebView2.Navigate(address);
      Send();
    }
    async void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs e){
      if(closed||!e.Source.StartsWith(Data.Ui,StringComparison.Ordinal))return;
      try{
        var msg=Data.Read<MessageIn>(e.WebMessageAsJson);
        if(!ready){Send();return;}
        var note=Find(msg.id);
        switch(msg.action) {
          case "init":Send();break;
          case "open":OpenDiary(null);break;
          case "select":var row=data.items.FirstOrDefault(x=>x.id==msg.id);if(row!=null)OpenDiary(row);break;
          case "focusReview":if(split){focusReview=msg.value;Arrange();Send();}break;
          case "list":guestGroup="";focusReview=false;split=false;sourceStamp="";Arrange();Send();break;
          case "tab":guestGroup="";focusReview=false;inTest=msg.value;split=true;sourceStamp="";Arrange();Send();break;
          case "closeTest":guestGroup="";focusReview=false;test.CoreWebView2.Navigate("about:blank");sourceStamp="";inTest=false;Arrange();Send();break;
          case "scan":await Scan();break;
          case "hourly":data.hourly=msg.value;nextScan=DateTime.UtcNow.AddHours(1);Save();Send();break;
          case "startup":AutoStart=msg.value;Send();break;
          case "autoUpdate":SetAutoUpdate(msg.value);break;
          case "checkUpdate":CheckUpdate(true);break;
          case "installUpdate":InstallUpdateNow();break;
          case "theme":if(new[]{"dark","paper","glass","forest","ink","plum","ice","dune","mint","lilac"}.Contains(msg.text)){data.theme=msg.text;ApplyTheme();Save();Send();}break;
          case "alerts":ChangeAlerts(msg);break;
          case "testAlert":Notify("Уведомления включены. Это проверка.",false,true);Toast("Отправлено пробное уведомление Windows.");break;
          case "timerFinished":if(!data.alerts.Muted(DateTime.UtcNow.AddHours(3)))Notify("Время вышло. Сделайте перерыв.",false,true);break;
          case "widget":OpenWidget();break;
          case "savePackage":SavePackage(msg);break;
          case "loadPackage":LoadPackage(msg);break;
          case "saveMemo":case "getMemo":Memo(msg);break;
          case "aiProvider":case "aiMode":case "aiKey":case "forgetKey":case "zaiKey":case "forgetZai":case "zaiBackup":
            ConnectionOption(msg);
            if((msg.action=="zaiKey"||msg.action=="zaiBackup")&&HasAI&&NextAI<=DateTime.UtcNow&&data.hourly&&!scanning)
              await RetryOne();
            break;
          case "openZai":System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://z.ai/manage-apikey/apikey-list"){UseShellExecute=true});break;
          case "checkAI":await TestConnection();break;
          case "checkZai":await TestConnection(true);break;
          case "font":data.fontSize=Math.Max(15,Math.Min(30,msg.number));Save();Send();break;
          case "prepare":data.prepare=msg.value&&RequireAI();Save();Send();if(data.prepare)await NextNote();break;
          case "done":if(note!=null){note.done=msg.value;Save();Send();}break;
          case "stopNote":if(note!=null&&note.queued&&activeNote!=note.id){SetIssue(note,"","stopped");note.supplement=note.picture="";note.maySend=false;note.requested=false;Save();Send();}break;
          case "saveWriting":SaveWriting(note,msg.text);break;
          case "write":await ManualNote(msg);break;
          case "document":LoadDocument(msg.id);break;
          case "addNote":AddNote(msg);break;
          case "deleteNote":if(note!=null&&note.manual&&!working){data.notes.Remove(note);Save();Send();}break;
          case "shelf":SelectBooks(msg.shelf);break;
          case "findBook":FindBook(note);break;
          case "source":GoSource(msg.id,msg.number);break;
          case "diagram":ShowDiagram(note);break;
          case "diaryNote":if(note!=null&&Data.Link.IsMatch(note.url))OpenDiary(new Item{id=note.id,url=note.url});break;
          case "hide":Hide();break;
          case "read":await ReadQuestion();break;
          case "collect":await Collect();break;
          case "retryGuest":await RetryGuest(msg.id,msg.value);break;
          case "batch":
            try{await SubmitBatch(msg.numbers,msg.value,msg.anonymous);}
            finally{Post(new {type="batchFinished"});}
            break;
          case "fillBatch":await FillBatch(msg.id,msg.numbers);break;
          case "find":await FindQuestion(msg.id);break;
          case "solve":await Solve(msg.question);break;
          case "fill":await Fill(msg.id);break;
          case "draft":ShowDraft(msg.id);break;
          case "remove":if(!working){data.drafts.RemoveAll(d=>d.key==msg.id);Save();lastDraft="";Send();}break;
          case "cancel":guestGroup="";if(job!=null)job.Cancel();else Send();break;
          case "retry":if(!working&&RequireAI()){var d=data.drafts.Find(x=>x.key==msg.id);if(d!=null)await RunGroup(PendingGroup(d,true));}break;
        }
      }catch(OperationCanceledException){}catch(InvalidDataException ex){Toast(ex.Message);}catch(Exception){Toast("Операция не завершена. Проверьте открытую вкладку и повторите.");}
    }
  }
}
