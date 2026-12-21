using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;

namespace Cdz {
  public partial class Desk {
    string connection="";
    bool connectionError;
    Form widget;
    Label widgetDay,widgetText,widgetSubjects;
    string widgetDate;
    bool HasAI {get{return data.provider=="free"||data.provider=="key"&&Models.KeyValid(data.apiKey)||data.provider=="zai"&&Models.KeyValid(data.zaiKey);}}
    bool CanCompare {get{return HasAI&&!UsingZai&&data.mode=="both";}}
    bool Backup {get{return ReserveConfigured&&!data.zaiRejected;}}
    bool ReserveConfigured {get{return HasAI&&data.provider!="zai"&&data.zaiBackup&&Models.KeyValid(data.zaiKey);}}
    bool UsingZai {get{return data.provider=="zai"||Backup&&data.cooldown>DateTime.UtcNow;}}
    DateTime NextAI {get{
      if(!HasAI)return DateTime.MinValue;
      if(data.provider=="zai")return data.zaiCooldown;
      return Backup&&data.zaiCooldown<data.cooldown?data.zaiCooldown:data.cooldown;
    }}
    static string PauseLabel(DateTime t){return t>DateTime.UtcNow?t.AddHours(3).ToString("dd.MM HH:mm"):"";}
    string PauseStatus {get{return PauseLabel(data.cooldown)+"|"+PauseLabel(data.zaiCooldown);}}
    static bool Retryable(string code){return code=="limit"||code=="timeout"||code=="unavailable";}
    void PauseService(bool zai,string issue){
      if(!Retryable(issue))return;
      var until=DateTime.UtcNow.AddMinutes(issue=="limit"?15:5);
      if(zai){if(until>data.zaiCooldown)data.zaiCooldown=until;}
      else if(until>data.cooldown)data.cooldown=until;
    }
    void CountAttempt(string id){
      string today=Data.Today.ToString("yyyy-MM-dd");
      if(data.attemptDay!=today){data.attemptDay=today;data.ocAttempts=data.zaiAttempts=0;}
      if(Models.ZaiModel(id))data.zaiAttempts++;else data.ocAttempts++;
    }
    string[] PickModels(Question q){return UsingZai?new[]{Models.ZaiFor(q)}:Models.Selected(data.mode);}
    bool CanFallBack(string id,string issue){return Backup&&!Models.ZaiModel(id)&&Retryable(issue)&&data.zaiCooldown<=DateTime.UtcNow;}
    object AIState(){
      bool today=data.attemptDay==Data.Today.ToString("yyyy-MM-dd");
      return new {data.provider,data.mode,hasKey=Models.KeyValid(data.apiKey),status=connection,error=connectionError,
        hasZaiKey=Models.KeyValid(data.zaiKey),data.zaiRejected,backup=data.zaiBackup,usingZai=UsingZai,
        ocRetry=PauseLabel(data.cooldown),zaiRetry=PauseLabel(data.zaiCooldown),
        ocAttempts=today?data.ocAttempts:0,zaiAttempts=today?data.zaiAttempts:0};
    }
    void Post(object message){
      if(!closed&&ui.CoreWebView2!=null&&Host(ui)==Data.UiHost)ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(message));
    }
    bool RequireAI(){
      if(HasAI)return true;
      Post(new {type="setupAI"});return false;
    }
    void ConnectionOption(MessageIn m){
      if(working){Send();return;}
      if(m.action=="aiProvider"&&new[]{"disabled","free","key","zai"}.Contains(m.text)){
        data.provider=m.text;
        if(m.text=="disabled"||m.text=="zai")data.zaiBackup=false;
      }
      else if(m.action=="aiMode"&&new[]{"both","mimo","hy"}.Contains(m.text))data.mode=m.text;
      else if(m.action=="zaiBackup"&&(data.provider=="free"||data.provider=="key")){
        data.zaiBackup=m.value&&Models.KeyValid(data.zaiKey);
      }else if(m.action=="zaiKey"&&data.provider!="disabled"){
        if(!Models.KeyValid(m.text)||m.text==data.apiKey){Toast("Введите отдельный ключ Z.ai.");return;}
        bool connectReserve=m.value&&!Models.KeyValid(data.zaiKey)&&(data.provider=="free"||data.provider=="key");
        if(data.zaiKey!=m.text)data.zaiRejected=false;
        data.zaiKey=m.text;
        if(connectReserve)data.zaiBackup=true;
        Toast(connectReserve?"Резерв Z.ai включён.":"Ключ Z.ai сохранён на устройстве.");
      }else if(m.action=="forgetZai"){
        data.zaiKey="";data.zaiBackup=false;
        if(data.provider=="zai")data.provider="disabled";
      }
      else if(m.action=="aiKey"&&data.provider=="key"){
        if(!Models.KeyValid(m.text)||m.text==data.zaiKey){Toast("Проверьте ключ OpenCode.");return;}
        data.apiKey=m.text;Toast("Ключ сохранён в профиле Windows.");
      }else if(m.action=="forgetKey"){
        data.apiKey="";
        if(data.provider=="key"){data.provider="disabled";data.zaiBackup=false;}
      }else return;
      if(!HasAI)data.prepare=false;
      if((m.action=="zaiKey"||m.action=="zaiBackup"||m.action=="aiProvider"||m.action=="aiKey")&&HasAI)RecoverAccess();
      connection="";connectionError=false;
      Save();Send();
    }
    List<Answer> RequestAnswers(string id,IList<Question> qs,CancellationToken cancel){
      if(Models.ZaiModel(id)){
        if(!Models.KeyValid(data.zaiKey)||data.provider=="disabled"||!(data.provider=="zai"||Backup||checkingZai))throw new InvalidOperationException();
        return Models.ViaZai(id,qs,data.zaiKey,cancel);
      }
      if(!HasAI||data.provider=="zai"||!Models.Selected(data.mode).Contains(id))throw new InvalidOperationException();
      return data.provider=="key"?Models.ViaKey(id,qs,data.apiKey,cancel):Models.AskMany(id,qs,cancel);
    }
    bool checkingZai;
    async Task TestConnection(bool reserve=false){
      if(working||scanning||data.provider=="disabled")return;
      if(reserve?!Models.KeyValid(data.zaiKey):!RequireAI())return;
      bool direct=reserve||data.provider=="zai";
      if((direct?data.zaiCooldown:data.cooldown)>DateTime.UtcNow){Toast("Дождитесь следующей бесплатной попытки.");return;}
      checkingZai=direct;
      working=true;job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var token=job.Token;
      var models=direct?new[]{Models.ZaiText}:Models.Selected(data.mode);
      int ok=0;string issue="";
      try{
        connection="Проверяем подключение…";connectionError=false;
        foreach(var id in models){
          waitText="Подключение · "+Models.ModelName(id);CountAttempt(id);Send();
          var q=new Question{body="Сколько будет 2 + 2? Ответь одной цифрой."};
          var result=await Task.Run(()=>askWritten(id,q,token),token);
          token.ThrowIfCancellationRequested();
          if(Retryable(result.error)){PauseService(direct,result.error);issue=result.error;break;}
          if(result.error=="auth"){issue="auth";break;}
          if(result.error==null&&result.answer=="4")ok++;
          else issue=result.error??"invalid";
        }
        connectionError=ok<models.Length;
        if(direct&&issue=="auth")data.zaiRejected=true;
        if(direct&&!connectionError){data.zaiRejected=false;if(UsingZai||Backup)RecoverAccess();}
        string service=direct?"Z.ai":"OpenCode";
        connection=!connectionError?(direct?"Z.ai ответил верно":ok==2?"Обе модели ответили верно":"Модель ответила верно"):
          issue=="auth"?"Проверьте ключ и доступ "+service:issue=="price"?"Бесплатный доступ не подтверждён":
          issue=="limit"?"Временный лимит "+service:ok>0?"Ответила одна из двух моделей":"Нет верного ответа. Повторите позже.";
      }catch(OperationCanceledException){connection="Проверка отменена";}
       catch{connection=direct?"Проверьте доступ к Z.ai":"Проверьте доступ к OpenCode";connectionError=true;}
      finally{
        checkingZai=false;working=false;waitText="";job.Dispose();job=null;
        if(!closed){Save();Send();}
      }
    }
    void Memo(MessageIn m){
      DateTime d;
      if(!DateTime.TryParseExact(m.date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d))return;
      if(m.action=="saveMemo"){
        var value=(m.text??"").Trim();
        if(value.Length>800){Toast("Сократите заметку до 800 знаков.");return;}
        if(value.Length==0)data.memos.Remove(m.date);else data.memos[m.date]=value;
        Save();
      }
      string note;
      data.memos.TryGetValue(m.date,out note);
      Post(new {type="memo",m.date,text=note??""});
    }
    void ChangeAlerts(MessageIn msg){
      var a=data.alerts;
      switch(msg.id){
        case "newAlerts":a.newAlerts=msg.value;break;
        case "solutionAlerts":a.solutionAlerts=msg.value;break;
        case "reminder":a.reminder=msg.value;break;
        case "quiet":a.quiet=msg.value;break;
        case "remindAt":if(Alerts.Time(msg.text))a.remindAt=msg.text;break;
        case "quietFrom":if(Alerts.Time(msg.text))a.quietFrom=msg.text;break;
        case "quietTo":if(Alerts.Time(msg.text))a.quietTo=msg.text;break;
      }
      Save();Send();
    }
    void Notify(string msg,bool solution=false,bool direct=false){
      if(closed)return;
      if(!direct&&(ContainsFocus||data.alerts.Muted(DateTime.UtcNow.AddHours(3))||!(solution?data.alerts.solutionAlerts:data.alerts.newAlerts)))return;
#if !TESTS
      tray.ShowBalloonTip(6000,"Next",msg,ToolTipIcon.Info);
#endif
    }
    string Nearest(){
      var now=Data.Today.ToString("yyyy-MM-dd");
      var all=data.notes.Select(x=>x.due).Concat(data.items.Select(x=>x.due)).Distinct().OrderBy(x=>x).ToList();
      if(MoscowHour<9&&all.Contains(now))return now;
      return all.FirstOrDefault(x=>String.CompareOrdinal(x,now)>0)??(all.Contains(now)?now:Data.Today.AddDays(1).ToString("yyyy-MM-dd"));
    }
    void Reminder(){
      var moscow=DateTime.UtcNow.AddHours(3);
      if(scanning||!data.alerts.Due(moscow,data.lastReminder))return;
      var d=Nearest();
      int notes=data.notes.Count(x=>x.due==d&&!x.done),tests=data.items.Count(x=>x.due==d&&x.status=="todo");
      if(notes+tests==0)return;
      data.lastReminder=moscow.ToString("yyyy-MM-dd");Save();
      Notify("На "+NiceDay(d)+" осталось письменных заданий — "+notes+", тестов — "+tests+".",false,true);
    }
    static string NiceDay(string iso){
      return DateTime.ParseExact(iso,"yyyy-MM-dd",CultureInfo.InvariantCulture).ToString("d MMMM",new CultureInfo("ru-RU"));
    }
    void RefreshWidget(){
      if(widget==null||widget.IsDisposed)return;
      var date=widgetDate=Nearest();
      var notes=data.notes.Where(x=>x.due==date&&!x.done).Select(x=>x.subject);
      var items=data.items.Where(x=>x.due==date).Select(x=>x.subject);
      widgetDay.Text=NiceDay(date);
      widgetText.Text="Письменных   "+notes.Count()+"      ЦДЗ   "+items.Count();
      var subjects=notes.Concat(items).Distinct().ToList();
      widgetSubjects.Text=subjects.Count==0?"Нет незавершённых заданий":String.Join("  ·  ",subjects.Take(4))+(subjects.Count>4?"  +"+(subjects.Count-4):"");
      widget.BackColor=DarkTheme?Color.FromArgb(22,28,39):Color.FromArgb(243,246,253);
      widget.ForeColor=DarkTheme?Color.White:Color.FromArgb(24,36,55);
      widgetText.ForeColor=DarkTheme?Color.FromArgb(149,219,255):Color.FromArgb(21,90,178);
    }
    void OpenWidget(){
      if(widget!=null&&!widget.IsDisposed){widget.Show();widget.Activate();RefreshWidget();return;}
      var bounds=Screen.FromControl(this).WorkingArea;
      widget=new Form{Text="Next",Icon=Icon,FormBorderStyle=FormBorderStyle.FixedToolWindow,ShowInTaskbar=false,TopMost=true,
        StartPosition=FormStartPosition.Manual,ClientSize=new Size(305,144),Font=new Font("Segoe UI",10.5f)};
      widget.Location=new Point(bounds.Right-widget.Width-18,bounds.Bottom-widget.Height-18);
      widgetDay=new Label{Bounds=new Rectangle(16,10,277,35),Font=new Font("Segoe UI",16,FontStyle.Bold)};
      widgetText=new Label{Bounds=new Rectangle(17,49,275,28),Font=new Font("Segoe UI",11,FontStyle.Bold)};
      widgetSubjects=new Label{Bounds=new Rectangle(17,81,270,54),AutoEllipsis=true};
      foreach(var label in new[]{widgetDay,widgetText,widgetSubjects}){
        label.Cursor=Cursors.Hand;label.Click+=(s,e)=>{RestoreDesk();split=false;Arrange();Send();Post(new {type="openDate",date=widgetDate});};
        widget.Controls.Add(label);
      }
      RefreshWidget();widget.Show();
    }
  }
}
