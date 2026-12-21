using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;

namespace Cdz {
  public class ExamLayout {public int width;}
  public class Pager {public int total,current;public bool started;}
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
      for(int i=0;i<24;i++){
        await Task.Delay(i<5?45:135,cancel);
        if(ExamKey()!=page)return false;
        var now=await PagerRead();
        if(now.current==target&&now.total==count)return true;
        if(now.current!=start.current&&now.current!=0)break;
      }
      return false;
    }
    async Task<Reading> ReadStable(string page,int n,CancellationToken cancel) {
      string previous="";
      for(int i=0;i<13;i++) {
        await Task.Delay(i<4?70:150,cancel);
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
    string openedExam="";
    async void WatchExam(string page,int revision){
      try{
        // МЭШ сначала показывает правила. Ждём, пока пользователь сам начнёт тест.
        for(int i=0;i<180&&!closed&&revision==reviewRevision&&openedExam!=page;i++){
          await Task.Delay(i<12?400:1500,lifetime.Token);
          if(closed||revision!=reviewRevision||openedExam==page||page!=ExamKey())return;
          if(working||scanning||!Visible||focusReview)continue;
          var pager=await PagerRead();
          if(closed||revision!=reviewRevision||openedExam==page||page!=ExamKey())return;
          if(working||pager.current<1||pager.total<2||pager.total>25)continue;
          if(pager.started)return;
          await Collect();
          return;
        }
      }catch(OperationCanceledException){}
       catch(Exception){if(!closed&&revision==reviewRevision)Toast("Не удалось прочитать тест автоматически. Нажмите «Разобрать тест».");}
    }
    async Task Collect(){
      if(working||!OnExam())return;
      collected.Clear();collectedPage=openedExam=ExamKey();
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
    // A shuffled choice may be shown for review, never used as a fresh consensus.
    static Answer Reordered(IEnumerable<Draft> history,Question q){
      if(q.mode!="one"||q.image!=""||q.options.Distinct().Count()!=q.options.Count)return null;
      foreach(var d in history){
        var old=d.question;
        if(old.mode!=q.mode||old.body!=q.body||old.image!=""||old.options.Count!=q.options.Count||
           old.options.Except(q.options).Any()||old.options.Distinct().Count()!=q.options.Count||
           old.options.SequenceEqual(q.options)||Models.Display(d)=="")continue;
        int n=Int32.Parse(Models.Same(old,d.answers[0].answer));
        return new Answer{model="saved-choice",answer=(1+q.options.IndexOf(old.options[n-1])).ToString(),
          why="Варианты поменялись местами. Проверьте сохранённый ответ по тексту."};
      }
      return null;
    }
    Func<string,IList<Question>,CancellationToken,List<Answer>> askAnonymous=Models.AnonymousBatch;
    async Task<bool> TryAnonymous(List<Draft> jobs){
      string issue="unavailable";
      var missing=jobs.Where(d=>d.answers.All(a=>!String.IsNullOrEmpty(a.error))).ToList();
      if(missing.Count==0)return true;
      working=true;waitText="GrexLabs решает оставшиеся вопросы…";Send();
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var token=job.Token;
      try{
        var page=ExamKey();
        for(int pass=0;pass<2;pass++){
          var model=pass==0?Models.Grex:Models.GrexSmall;
          var todo=missing.Where(d=>d.answers.All(a=>!String.IsNullOrEmpty(a.error))).ToList();
          if(todo.Count==0)break;
          if(pass>0){
            waitText="Другая модель Gemma · осталось "+todo.Count;Save();Send();
            await Task.Delay(1500,token);
          }
          if(closed||page==""||ExamKey()!=page)return false;
          bool splitRetry=pass>0&&(issue=="invalid"||issue=="unclear");
          int size=splitRetry?4:todo.Count;
          for(int offset=0;offset<todo.Count;offset+=size){
            token.ThrowIfCancellationRequested();
            if(closed||page!=ExamKey())return false;
            var chunk=todo.Skip(offset).Take(size).ToList();
            List<Answer> replies;
            try{replies=await Task.Run(()=>askAnonymous(model,chunk.Select(d=>d.question).ToList(),token),token);}
            catch(System.Net.WebException ex){
              using(var response=ex.Response as System.Net.HttpWebResponse){
                if(response==null){issue=ex.Status==System.Net.WebExceptionStatus.Timeout?"timeout":"unavailable";break;}
                int status=(int)response.StatusCode;
                issue=status==429?"limit":status==503?"busy":status==401||status==403?"guestDenied":"unavailable";
                if(status<500)break;
              }
              break;
            }
            catch(System.IO.InvalidDataException){issue="invalid";continue;}
            catch(ArgumentException){issue="invalid";continue;}
            catch(InvalidOperationException){issue="invalid";continue;}
            token.ThrowIfCancellationRequested();
            issue="unclear";
            if(closed||replies.Count!=chunk.Count)return false;
            for(int i=0;i<chunk.Count;i++){
              var d=chunk[i];var answer=replies[i];
              if(answer.model!=model||!String.IsNullOrEmpty(answer.error)||Models.Same(d.question,answer.answer)=="")continue;
              d.answers.Clear();d.answers.Add(answer);d.pending=false;
            }
          }
          if(issue=="limit"||issue=="guestDenied"||issue=="timeout")break;
        }
      }catch(OperationCanceledException){return false;}
       catch(Exception){if(token.IsCancellationRequested)return false;}
      finally{
        working=false;waitText="";job.Dispose();job=null;
        foreach(var d in missing)if(d.answers.All(a=>!String.IsNullOrEmpty(a.error))){
          d.answers.RemoveAll(a=>Models.GuestModel(a.model));
          d.answers.Add(new Answer{model=Models.Grex,error=token.IsCancellationRequested?"cancelled":issue});
          d.pending=!token.IsCancellationRequested&&HasAI&&NextAI>DateTime.UtcNow;
        }
        if(!closed){Save();Send();}
      }
      return true;
    }
    string guestGroup="",guestPage="";
    DateTime guestAt=DateTime.MinValue;
    int guestPass;
    bool guestFill;
    void ScheduleGuest(string group,string page,bool fill,int pass){
      guestGroup="";
      if(pass>=2||group==""||page==""||ExamKey()!=page||!data.hourly)return;
      if(!data.drafts.Any(d=>d.group==group&&d.answers.Any(a=>Models.GuestModel(a.model)&&
         (a.error=="busy"||a.error=="unavailable"||a.error=="timeout"))))return;
      guestAt=DateTime.UtcNow.AddSeconds(pass==0?90:240);
      guestPage=page;guestGroup=group;guestFill=fill;guestPass=pass+1;
      Send();
    }
    async Task GuestTick(){
      if(guestGroup==""||closed||working||scanning)return;
      if(guestPage!=ExamKey()||!data.hourly){guestGroup="";Send();return;}
      if(DateTime.UtcNow>=guestAt)await RetryGuest(guestGroup,guestFill,guestPass);
    }
    async Task RetryGuest(string group,bool fill,int pass=0){
      if(working||closed||!OnExam()||String.IsNullOrEmpty(group))return;
      var page=ExamKey();
      guestGroup="";
      var rows=data.drafts.Where(d=>d.group==group&&d.question.number>0&&d.question.stamp==QuestionStamp(d.question)
        &&d.question.image==""&&d.question.mode!="written"&&d.answers.All(a=>!String.IsNullOrEmpty(a.error))).ToList();
      if(rows.Count==0||rows.Count>25)return;
      if(!await TryAnonymous(rows)||closed||page!=ExamKey())return;
      var numbers=rows.Where(d=>Models.BatchAnswer(d)!="").Select(d=>d.question.number).ToArray();
      ScheduleGuest(group,page,fill,pass);
      if(fill&&numbers.Length>0)await FillBatch(group,numbers);
      else if(numbers.Length==0)Toast("Резерв пока не дал ответов.");
    }
    async Task SubmitBatch(int[] numbers,bool fill=false,bool anonymous=false){
      if(!anonymous&&!RequireAI())return;
      if(working||collectedPage==""||collected.Count==0||numbers==null||ExamKey()!=collectedPage){Toast("Откройте исходную работу и соберите вопросы заново.");return;}
      guestGroup="";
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
        if(existing==null){
          var saved=Reordered(data.drafts,q);
          if(saved!=null)d.answers.Add(saved);
        }
        d.pending=d.pending||d.answers.Count==0||d.answers.Any(a=>!String.IsNullOrEmpty(a.error)||Models.Same(q,a.answer)=="");
        d.question=q;d.group=group;rows.Add(d);
      }
      collected.Clear();
      while(data.drafts.Count+rows.Count>28)data.drafts.RemoveAt(data.drafts.FindLastIndex(d=>!d.pending));
      data.drafts.InsertRange(0,rows);
      var jobs=rows.Where(d=>d.pending).ToList();
      lastDraft=rows[0].key;Save();ShowDraft(lastDraft);Send();
      var page=collectedPage;
      if(jobs.Count>0&&HasAI&&NextAI<=DateTime.UtcNow&&!await RunGroup(jobs,true))return;
      if(closed||ExamKey()!=page)return;
      if(anonymous&&!await TryAnonymous(jobs))return;
      if(closed||ExamKey()!=page)return;
      if(anonymous)ScheduleGuest(group,page,fill,0);
      int[] ready=rows.Where(d=>Models.BatchAnswer(d)!="").Select(d=>d.question.number).ToArray();
      if(fill&&ready.Length>0)await FillBatch(group,ready);
      else if(jobs.Count==0)Toast("Открыли сохранённые ответы.");
      else if(ready.Length==0)Toast(rows.Any(d=>d.pending)?"Вопросы остались в очереди.":"Нет готовых ответов. Проверьте разбор.");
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
      if(working||closed||!OnExam()||String.IsNullOrEmpty(group)||numbers==null||numbers.Length==0||numbers.Length>25)return;
      var rows=data.drafts.Where(d=>d.group==group&&numbers.Contains(d.question.number))
        .OrderBy(d=>d.question.number).ToList();
      if(rows.Count!=numbers.Distinct().Count()||rows.Select(d=>d.question.number).Distinct().Count()!=rows.Count||
         rows.Any(d=>Models.BatchAnswer(d)==""||d.pending||d.question.stamp!=QuestionStamp(d.question))){
        Toast("Список вопросов изменился. Откройте разбор заново.");return;
      }
      var page=ExamKey();
      int filled=0;bool interrupted=false;string reason="";
      working=true;sourceStamp="";waitText="Сверяем вопросы с тестом";Send();
      job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var token=job.Token;
      var view=Browser;
      double zoom=view.ZoomFactor;
      try{
        // В узком окне МЭШ иногда полностью убирает счётчик из страницы.
        var layout=Data.FileText("question").Replace("/*FILL*/null","{phase:'layout'}");
        var size=Data.Read<ExamLayout>(await view.CoreWebView2.ExecuteScriptAsync(layout));
        if(size!=null&&size.width>0&&size.width<900&&zoom>0.4){
          view.ZoomFactor=Math.Max(0.4,zoom*size.width/960.0);
          await Task.Delay(180,token);
        }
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
          string answer=Models.BatchAnswer(draft);
          string status=await SaveExamAnswer(q,answer,token);
          if(status=="different")continue;
          if(status!="saved"){reason=SaveIssue(status);interrupted=true;break;}
          filled++;
        }
        if(!interrupted&&page==ExamKey())await NavigateNumber(page,first.current,first.total,token);
      }catch(OperationCanceledException){interrupted=true;}
       catch{interrupted=true;}
      finally{
        if(!closed&&!view.IsDisposed&&view.ZoomFactor!=zoom)view.ZoomFactor=zoom;
        working=false;waitText="";sourceStamp="";job.Dispose();job=null;
        if(!closed){
          Send();
          Toast((interrupted?"Остановлено. ":"")+"МЭШ приняла "+filled+" из "+rows.Count+". "+reason);
        }
      }
    }
  }
}
