using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace Cdz {
  public partial class Desk {
    async Task<Snapshot> Visit(string address,int count=0) {
      if(address!=Data.Home&&address!=Data.Home+"?view=past"&&!Data.Link.IsMatch(address))throw new InvalidDataException();
      var token=lifetime.Token;
      var nav=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
      var core=scanner.CoreWebView2;
      EventHandler<CoreWebView2NavigationCompletedEventArgs> onNav=(s,e)=>nav.TrySetResult(e.IsSuccess);
      core.NavigationCompleted+=onNav;
      try{
        core.Navigate(address);
        if(await Task.WhenAny(nav.Task,Task.Delay(24000,token))!=nav.Task) {core.Stop();return new Snapshot{state="error"};}
        if(!await nav.Task)return new Snapshot{state="error"};
      }finally{core.NavigationCompleted-=onNav;}
      var watch=Stopwatch.StartNew();
      string js=Data.FileText("diary"),last="";
      while(watch.Elapsed.TotalSeconds<16){
        await Task.Delay(390,token);
        var uri=scanner.Source;
        if(uri==null||uri.Scheme!="https")continue;
        if(Host(scanner)!="school.mos.ru"||!uri.AbsolutePath.StartsWith("/diary/homeworks/")){
          if(watch.Elapsed.TotalSeconds>3)return new Snapshot{state="login"};
          continue;
        }
        if(uri.AbsolutePath!=new Uri(address).AbsolutePath)continue;
        if(count>0&&!uri.Query.Contains("sidebar="+address.Split('=').Last()))continue;
        if((address.EndsWith("?view=past")!=uri.Query.Contains("view=past"))&&count==0)continue;
        string raw=await core.ExecuteScriptAsync(js);
        var snap=Data.Read<Snapshot>(raw);
        if(snap==null||snap.state=="loading")continue;
        if(snap.state=="login"||snap.state=="error")return snap;
        if(count>0&&(snap.state!="detail"||snap.count!=count))continue;
        if(count==0&&snap.state!="list")continue;
        if(raw==last)return snap;
        last=raw;
      }
      return new Snapshot{state="error"};
    }
    void SignIn(){
      connected=false;stage="login";
      notice="Войдите в МЭШ в окне приложения. Пароль остаётся на странице входа.";
      foreach(var item in data.items)item.stale=true;
      foreach(var note in data.notes)if(!note.manual)note.stale=true;
      if(background&&!Visible&&data.lastStatus!="login")Notify("Откройте приложение и войдите в дневник.");
    }
    async Task Scan(){
      if(scanning||working||closed||!ready)return;
      scanning=true;stage="scan";notice="Загружаем ближайшие задания…";progress=0;total=0;
      lastAttempt=DateTime.UtcNow;
      Send();
      try{
        DateTime day=Data.Today;
        var upcoming=await Visit(Data.Home);
        if(upcoming.state=="login"){SignIn();return;}
        if(upcoming.state!="list"||upcoming.cards==null)throw new IOException();
        connected=true;scanAfterLogin=false;
        var cards=upcoming.cards;
        int missing=upcoming.missing;
        // На сайте задания на сегодня находятся во вкладке «Прошедшие».
        notice="Проверяем задания на сегодня…";Send();
        var past=await Visit(Data.Home+"?view=past");
        if(past.state=="login"){SignIn();return;}
        if(past.state=="list"&&past.cards!=null){
          missing+=past.missing;
          cards.AddRange(past.cards.Where(c=>Data.Due(c.date,day)==day));
        }else missing++;
        if(cards.Any(c=>Data.Due(c.date,day)==DateTime.MinValue))missing++;
        cards=cards.Where(c=>Data.Due(c.date,day)>=day).GroupBy(c=>c.url).Select(g=>g.First()).OrderBy(c=>Data.Due(c.date,day)).ToList();
        if(cards.Count>180){missing+=cards.Count-180;cards=cards.Take(180).ToList();}
        var oldIds=new HashSet<string>(data.notes.Select(n=>n.id));
        data.notes=Notes.Merge(data.notes,cards,library,missing>0,day,data.shelf);
        data.days=cards.Select(x=>Data.Due(x.date,day).ToString("yyyy-MM-dd")).Distinct().OrderBy(x=>x).ToList();
        int written=data.notes.Count(n=>!n.done&&!oldIds.Contains(n.id));
        var withMaterial=cards.Where(c=>c.count>0).ToList();
        total=withMaterial.Count;
        Send();
        var items=new List<Item>();
        var ok=new HashSet<string>();
        int consecutive=0;
        foreach(var card in withMaterial){
          lifetime.Token.ThrowIfCancellationRequested();
          notice="Смотрим вложения · "+card.subject;Send();
          try {
            var detail=await Visit(card.url,card.count);
            if(detail.state=="login"){SignIn();return;}
            if(detail.state!="detail")throw new InvalidDataException();
            items.AddRange(Data.FromCard(card,detail,day));ok.Add(card.url);consecutive=0;
          }catch(OperationCanceledException){throw;}catch{missing++;if(++consecutive>=3)break;}
          progress++;
        }
        int fresh=items.Count(x=>x.status=="todo"&&!data.items.Any(y=>y.id==x.id||y.url==x.url&&y.title==x.title));
        data.items=Data.Merge(data.items,items,ok,missing>0,day);
        data.lastCheck=Data.Now;
        if(missing==0)data.lastGood=Data.Now;
        stage=missing>0?"partial":"ok";
        notice=missing>0?"Не все вложения загрузились. Старые записи отмечены отдельно.":"Список обновлён";
        if(fresh+written>0)Notify("Новых письменных заданий — "+written+", тестов — "+fresh+".");
      }catch(OperationCanceledException){}catch{
        stage="error";notice="МЭШ не загрузила список. Предыдущие данные сохранены.";
        foreach(var row in data.items)row.stale=true;
        foreach(var row in data.notes)if(!row.manual)row.stale=true;
      }finally{
        scanning=false;
        data.lastStatus=stage;data.lastProbe=Data.Now;
        nextScan=DateTime.UtcNow.AddMinutes(stage=="error"||stage=="partial"?20:60);
        if(!closed){Save();Send();}
      }
      if((stage=="ok"||stage=="partial")&&!closed)await NextNote();
    }
  }
}
