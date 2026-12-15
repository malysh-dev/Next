using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;

namespace Cdz {
  public class Pager {public int total,current;}
  public partial class Desk {
    List<Question> collected=new List<Question>();
    string collectedPage="";
    string ExamKey(){return OnExam()?Data.Key(Browser.Source.AbsolutePath):"";}
    async Task<Pager> PagerRead(int from=0,int to=0,int total=0){
      if(!OnExam())return new Pager();
      string js=Data.FileText("numbers");
      if(to>0)js=js.Replace("/*REQUEST*/null",Data.Pack(new {from,to,total}));
      return Data.Read<Pager>(await Browser.CoreWebView2.ExecuteScriptAsync(js))??new Pager();
    }
    async Task<bool> NavigateNumber(string page,int target,int count,CancellationToken cancel){
      if(!OnExam()||ExamKey()!=page)return false;
      var start=await PagerRead();
      if(start.total!=count||target<1||target>count||ExamKey()!=page)return false;
      if(start.current==target)return true;
      if((await PagerRead(start.current,target,count)).total!=count)return false;
      for(int i=0;i<15;i++){
        await Task.Delay(180,cancel);
        if(ExamKey()!=page)return false;
        var now=await PagerRead();
        if(now.current==target&&now.total==count)return true;
        if(now.current!=start.current&&now.current!=0)break;
      }
      return false;
    }
    async Task<Reading> ReadStable(string page,int n,CancellationToken cancel) {
      string previous="";
      for(int i=0;i<6;i++) {
        await Task.Delay(250,cancel);
        if(ExamKey()!=page)return null;
        var raw=await Browser.CoreWebView2.ExecuteScriptAsync(Data.FileText("question"));
        var q=Data.Read<Reading>(raw);
        if(q!=null&&q.state=="blocked")throw new InvalidDataException("Чтение ограничено этой страницей.");
        if(q!=null&&q.state=="image")return null;
        if(q!=null&&q.state=="ok"&&raw==previous&&ExamKey()==page&&(await PagerRead()).current==n) {
          if(!q.editable)return null;
          q.number=n;q.stamp=QuestionStamp(q);
          try{Models.Validate(q);}catch{return null;}
          return q;
        }
        previous=raw;
      }
      return null;
    }
    async Task Collect(){
      if(working||!OnExam())return;
      collected.Clear();collectedPage=ExamKey();
      sourceStamp="";working=true;waitText="Ищем номера вопросов…";Send();
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var cancel=job.Token;
      try{
        var original=await PagerRead();
        if(original.total<2||original.total>25){Toast("Нет доступной панели номеров. Разберите вопрос отдельно.");return;}
        int totalChars=0;
        for(int i=1;i<=original.total;i++){
          cancel.ThrowIfCancellationRequested();
          if(ExamKey()!=collectedPage)break;
          waitText="Читаем вопрос "+i+" из "+original.total;Send();
          if(!await NavigateNumber(collectedPage,i,original.total,cancel))break;
          var q=await ReadStable(collectedPage,i,cancel);
          if(q==null)continue;
          totalChars+=q.body.Length+q.options.Sum(s=>s.Length);
          if(totalChars>28000)break;
          collected.Add(q);
        }
        if(ExamKey()==collectedPage)await NavigateNumber(collectedPage,original.current,original.total,cancel);
        if(collected.Count<1||ExamKey()!=collectedPage){Toast("Нет доступных пустых текстовых вопросов. Используйте отдельный разбор.");return;}
        ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="preview",questions=collected,total=original.total}));
      }catch(OperationCanceledException){collected.Clear();Toast("Сбор остановлен. Ничего не отправлено.");}
       finally{working=false;waitText="";job.Dispose();job=null;Send();}
    }
    async Task SubmitBatch(int[] numbers){
      if(!RequireAI())return;
      if(working||collected.Count==0||numbers==null||ExamKey()!=collectedPage){Toast("Откройте исходную работу и соберите вопросы заново.");return;}
      var selectedQs=collected.Where(q=>numbers.Contains(q.number)).GroupBy(DraftKey).Select(g=>g.First()).ToList();
      if(selectedQs.Count==0)return;
      foreach(var q in selectedQs)Models.Validate(q);
      var newKeys=new HashSet<string>(selectedQs.Select(DraftKey));
      if(data.drafts.Count(d=>d.pending&&!newKeys.Contains(d.key))+newKeys.Count>28){Toast("Недостаточно места в очереди. Снимите часть отметок.");return;}
      string group=Guid.NewGuid().ToString("N");
      var rows=new List<Draft>();
      foreach(var q in selectedQs) {
        string key=DraftKey(q);
        var existing=data.drafts.Find(row=>row.key==key);
        if(existing!=null)data.drafts.Remove(existing);
        string label=q.body.Replace("\n"," ").Trim();
        if(label.Length>68)label=label.Substring(0,66)+"…";
        var d=existing??new Draft{key=key,created=Data.Now,label=label};
        d.pending=d.pending||d.answers.Count==0||d.answers.Any(a=>!String.IsNullOrEmpty(a.error)||Models.Same(q,a.answer)=="");
        d.question=q;d.group=group;rows.Add(d);
      }
      collected.Clear();
      while(data.drafts.Count+rows.Count>28)data.drafts.RemoveAt(data.drafts.FindLastIndex(d=>!d.pending));
      data.drafts.InsertRange(0,rows);
      var jobs=rows.Where(d=>d.pending).ToList();
      lastDraft=rows[0].key;Save();ShowDraft(lastDraft);Send();
      if(jobs.Count==0){Toast("Открыли сохранённые ответы. Новых запросов к ИИ не было.");return;}
      if(NextAI>DateTime.UtcNow){Toast("Вопросы сохранены до повтора.");return;}
      await RunGroup(jobs,true);
    }
    async Task FindQuestion(string key){
      var draft=data.drafts.Find(d=>d.key==key);
      if(working||draft==null||!OnExam()||draft.question.number<=0||draft.question.stamp!=QuestionStamp(draft.question))return;
      var current=await PagerRead();
      string page=ExamKey();
      int n=draft.question.number;
      if(await NavigateNumber(page,n,current.total,lifetime.Token)){
        var q=await ReadStable(page,n,lifetime.Token);
        if(q!=null&&q.stamp==draft.question.stamp){
          sourceStamp=q.stamp;ShowDraft(key);Send();return;
        }
      }
      sourceStamp="";Send();Toast("Вопрос изменился или уже заполнен. Сверьте ответ вручную.");
    }
    // The preview sends the selected numbers only. All answers and page fingerprints
    // are re-derived from the encrypted drafts and checked again on the current page.
    async Task FillBatch(string group,int[] numbers){
      if(!CanCompare){Toast("Подстановка доступна при проверке двумя моделями.");return;}
      if(working||closed||!OnExam()||String.IsNullOrEmpty(group)||numbers==null||numbers.Length==0||numbers.Length>25)return;
      var rows=data.drafts.Where(d=>d.group==group&&numbers.Contains(d.question.number))
        .OrderBy(d=>d.question.number).ToList();
      if(rows.Count!=numbers.Distinct().Count()||rows.Select(d=>d.question.number).Distinct().Count()!=rows.Count||
         rows.Any(d=>Models.Consensus(d)==""||d.pending||d.question.stamp!=QuestionStamp(d.question))){
        Toast("Список вопросов изменился. Откройте разбор заново.");return;
      }
      var page=ExamKey();
      int filled=0;bool interrupted=false;
      working=true;sourceStamp="";waitText="Сверяем вопросы с тестом";Send();
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var token=job.Token;
      try{
        var first=await PagerRead();
        if(first.current<1||first.total<2||first.total>25||rows.Any(d=>d.question.number>first.total))throw new InvalidDataException();
        foreach(var draft in rows){
          token.ThrowIfCancellationRequested();
          var q=draft.question;
          waitText="Сверяем вопрос "+q.number+" из "+first.total;Send();
          if(!await NavigateNumber(page,q.number,first.total,token)){interrupted=true;break;}
          var fresh=await ReadStable(page,q.number,token);
          if(fresh==null||q.stamp!=fresh.stamp||fresh.mode!=q.mode||q.body!=fresh.body||!q.options.SequenceEqual(fresh.options))continue;
          token.ThrowIfCancellationRequested();
          if(ExamKey()!=page||q.stamp!=QuestionStamp(q)){interrupted=true;break;}
          string answer=Models.Consensus(draft);
          string script=Data.FileText("question").Replace("/*FILL*/null",Data.Pack(new {q.body,q.mode,q.options,answer}));
          var result=Data.Read<Reading>(await Browser.CoreWebView2.ExecuteScriptAsync(script));
          if(result==null||result.state!="filled"){interrupted=true;break;}
          filled++;await Task.Delay(350,token);
        }
        if(!interrupted&&page==ExamKey())await NavigateNumber(page,first.current,first.total,token);
      }catch(OperationCanceledException){interrupted=true;}
       catch{interrupted=true;}
      finally{
        working=false;waitText="";sourceStamp="";job.Dispose();job=null;
        if(!closed){
          Send();
          Toast((interrupted?"Остановлено. ":"")+"Заполнено "+filled+" из "+rows.Count+". Проверьте поля в МЭШ. Работа не отправлена.");
        }
      }
    }
  }
}
