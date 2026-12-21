using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Cdz {
  public partial class Desk {
    CancellationTokenSource job;
    string QuestionStamp(Question q) {return Data.Key(q.body+"|"+Data.Pack(q.options)+"|"+q.mode+"|"+Browser.Source.AbsolutePath);}
    bool OnExam(){return split&&Host(Browser)=="uchebnik.mos.ru"&&Browser.Source.AbsolutePath.StartsWith("/exam/");}
    async Task ReadQuestion(){
      if(!OnExam()){Toast("Откройте вопрос теста в Библиотеке МЭШ или вставьте условие слева.");return;}
      var view=Browser;int revision=reviewRevision;
      var q=Data.Read<Reading>(await view.CoreWebView2.ExecuteScriptAsync(Data.FileText("question")));
      if(revision!=reviewRevision||view!=Browser||!OnExam()||q==null)return;
      if(q.state!="ok"){
        sourceStamp="";
        Toast(q.state=="blocked"?"МЭШ ограничила чтение. Вопрос не извлечён.":q.state=="image"?"В вопросе есть графика. Вставьте снимок области задания.":"Не удалось выделить вопрос. Вставьте текст или фрагмент экрана.");Send();return;
      }
      sourceStamp=q.editable?QuestionStamp(q):"";q.stamp=sourceStamp;
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="question",question=q}));
      Send();
    }
    void ShowDraft(string key){
      var draft=data.drafts.Find(x=>x.key==key);if(draft==null)return;
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="question",question=draft.question,draft=draft.key}));
    }
    static string DraftKey(Question q){return Data.Key(q.body+"\n"+Data.Pack(q.options)+"\n"+q.mode+"\n"+q.image);}
    async Task Solve(Question q){
      if(working||closed||q==null||q.mode=="written"||!RequireAI())return;
      Models.Validate(q);
      if(!OnExam()||String.IsNullOrEmpty(q.stamp)||q.stamp!=sourceStamp||q.stamp!=QuestionStamp(q)||q.image.Length>0)q.stamp="";
      string key=DraftKey(q);
      Draft draft=data.drafts.Find(d=>d.key==key);
      if(draft!=null){
        draft.question.stamp=q.stamp;lastDraft=draft.key;
        ShowDraft(draft.key);Send();Toast("Этот вопрос уже есть в истории.");return;
      }
      if(data.drafts.Count>=28){
        int pos=data.drafts.FindLastIndex(d=>!d.pending);
        if(pos<0){Toast("Очередь заполнена. Удалите ненужный вопрос.");return;}
        data.drafts.RemoveAt(pos);
      }
      var name=(q.body??"").Trim().Replace("\n"," ");
      if(name.Length>68)name=name.Substring(0,66)+"…";
      draft=new Draft{key=key,question=q,created=Data.Now,label=name.Length==0?"Снимок задания":name,pending=true};
      data.drafts.Insert(0,draft);lastDraft=key;Save();
      if(NextAI>DateTime.UtcNow){Send();Toast("Вопрос сохранён до следующей проверки лимита.");return;}
      await RunDraft(draft);
    }
    async Task RetryOne(){
      var d=data.drafts.LastOrDefault(x=>x.pending);
      if(d!=null)await RunGroup(PendingGroup(d),true);
    }
    static bool ZaiDenied(Draft d){
      return d.answers.Count>0&&d.answers.All(a=>a.error=="auth"&&Models.ZaiModel(a.model));
    }
    void RecoverAccess(){
      foreach(var d in data.drafts){
        if(ZaiDenied(d)&&(ReserveConfigured||data.provider=="zai"&&!data.zaiRejected)
          ||data.provider!="zai"&&d.answers.Count>0&&d.answers.All(a=>a.error=="auth"&&Models.Approved(a.model)))d.pending=true;
      }
    }
    List<Draft> PendingGroup(Draft d,bool manual=false){
      return String.IsNullOrEmpty(d.group)?new List<Draft>{d}:
        data.drafts.Where(row=>row==d||row.group==d.group&&(row.pending||manual&&row.answers.Count>0&&row.answers.All(a=>!String.IsNullOrEmpty(a.error)))).ToList();
    }
    async Task RunDraft(Draft d,bool automatic=false){
      await RunGroup(new List<Draft>{d},automatic);
    }
    Func<string,IList<Question>,CancellationToken,List<Answer>> askGroup;
    async Task<bool> RunGroup(List<Draft> jobs,bool automatic=false){
      if(working||closed||!HasAI||jobs.Count==0)return false;
      if(NextAI>DateTime.UtcNow){Toast("Следующая бесплатная попытка будет доступна позже.");return false;}
      working=true;
      if(!automatic)lastDraft=jobs[0].key;
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var token=job.Token;
      try{
        var models=PickModels(jobs[0].question);
        foreach(var d in jobs){
          d.question.grade=data.shelf.grade;Models.Validate(d.question);d.pending=true;
          d.answers.RemoveAll(a=>!String.IsNullOrEmpty(a.error)||!models.Contains(a.model)&&!UsingZai);
        }
        var plan=new Queue<string>(models);
        while(plan.Count>0){
          string id=plan.Dequeue();
          bool zai=Models.ZaiModel(id);
          var need=jobs.Where(d=>!d.answers.Any(a=>(a.model==id||zai)&&String.IsNullOrEmpty(a.error))).ToList();
          if(!need.Any())continue;
          waitText=Models.ModelName(id)+(id==Models.Hy&&data.mode=="both"?" проверяет независимо…":" решает…");
          CountAttempt(id);Send();
          var ask=askGroup??RequestAnswers;
          var results=await Task.Run(()=>ask(id,need.Select(d=>d.question).ToList(),token),token);
          token.ThrowIfCancellationRequested();
          if(closed)return false;
          for(int i=0;i<need.Count;i++){
            need[i].answers.RemoveAll(a=>a.model==id||zai&&!String.IsNullOrEmpty(a.error));
            need[i].answers.Add(results[i]);
          }
          var transient=results.FirstOrDefault(a=>Retryable(a.error));
          if(transient!=null){
            PauseService(zai,transient.error);plan.Clear();
            if(CanFallBack(id,transient.error))plan.Enqueue(Models.ZaiFor(jobs[0].question));
          }
          if(zai&&results.Any(a=>a.error=="auth"))data.zaiRejected=true;
          Save();Send();
          if(results.Any(a=>a.error=="auth"))break;
        }
        foreach(var d in jobs){
          if(d.answers.Any(a=>String.IsNullOrEmpty(a.error)))d.answers.RemoveAll(a=>!String.IsNullOrEmpty(a.error));
          d.pending=(d.answers.Any(a=>Retryable(a.error))||ReserveConfigured&&ZaiDenied(d))&&!token.IsCancellationRequested;
        }
        if(jobs.Any(d=>d.pending)){
          if(automatic)Notify("Часть ответов пока недоступна. Вопросы остались в очереди.",true);
        }else if(!token.IsCancellationRequested){
          if(jobs.All(d=>d.answers.Count>0&&d.answers.All(a=>a.error==null))){
            Notify(jobs.Any(d=>d.answers.Count==1)?"Разбор готов. Проверьте ответ модели.":"Разбор готов. Ответы совпали в "+jobs.Count(d=>Models.Consensus(d)!="")+" из "+jobs.Count+" вопросов.",true);
          }
        }
        return !token.IsCancellationRequested;
      }catch(OperationCanceledException){foreach(var d in jobs)d.pending=false;return false;}
       catch(Exception){foreach(var d in jobs)d.pending=false;Toast("Запрос прерван. Проверьте условие.");return false;}
      finally {
        working=false;waitText="";job.Dispose();job=null;
        if(!closed){Save();Send();}
      }
    }
    async Task<string> SaveExamAnswer(Question q,string answer,CancellationToken cancel){
      string page=ExamKey(),script=Data.FileText("question");
      var view=Browser;
      string phase="select";int before=0,total=0;
      var timer=System.Diagnostics.Stopwatch.StartNew();
      while(timer.ElapsedMilliseconds<(phase=="check"?9000:3000)){
        cancel.ThrowIfCancellationRequested();
        if(closed||page==""||view!=Browser||ExamKey()!=page||q.stamp!=QuestionStamp(q))return "changed";
        var args=Data.Pack(new {q.body,q.mode,q.options,answer,phase,before,total});
        var result=Data.Read<Reading>(await view.CoreWebView2.ExecuteScriptAsync(script.Replace("/*FILL*/null",args)));
        if(result==null)return "changed";
        if(phase=="select"&&result.state=="filled")phase="confirm";
        else if(phase=="confirm"&&result.state=="clicked"){
          phase="check";before=result.before;total=result.total;timer.Restart();
        }else if(result.state!="waiting")return result.state;
        await Task.Delay(timer.ElapsedMilliseconds<600?55:160,cancel);
      }
      return phase=="check"?"unconfirmed":"missing";
    }
    static string SaveIssue(string status){
      if(status=="missing")return "Кнопка «Ответить» недоступна.";
      if(status=="unconfirmed"||status=="failed")return "МЭШ не подтвердила сохранение. Проверьте текущий ответ.";
      if(status=="different")return "Уже выбран другой ответ. Он оставлен без изменений.";
      return "Вопрос изменился. Проверьте его в МЭШ.";
    }
    async Task Fill(string key){
      if(working||closed)return;
      if(!CanCompare){Toast("Подстановка доступна при проверке двумя моделями.");return;}
      var draft=data.drafts.Find(d=>d.key==key);
      string answer=Models.Consensus(draft);
      if(!OnExam()||answer.Length==0||String.IsNullOrEmpty(sourceStamp)||draft.question.stamp!=sourceStamp||QuestionStamp(draft.question)!=sourceStamp){Toast("Заново прочитайте этот вопрос. Заполнение отменено.");return;}
      working=true;sourceStamp="";waitText="Сохраняем ответ в МЭШ…";Send();
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      try{
        string status=await SaveExamAnswer(draft.question,answer,job.Token);
        if(!closed)Toast(status=="saved"?"МЭШ приняла ответ.":SaveIssue(status));
      }catch(OperationCanceledException){}
      finally{working=false;waitText="";job.Dispose();job=null;if(!closed)Send();}
    }
  }
}
