using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Windows.Forms;
using System.Collections.Generic;

namespace Cdz {
  public partial class Desk {
    // This boundary lets the integration tests exercise quota and review paths offline.
    Func<string,Question,CancellationToken,Answer> askWritten;
    readonly Agenda library=Notes.Library();
    string activeNote="";
    string dayKey=Data.Today.ToString("yyyy-MM-dd");
    int MoscowHour{
      get{
#if TESTS && !PRIVATE
        return 16;
#else
        return DateTime.UtcNow.AddHours(3).Hour;
#endif
      }
    }
    Note Find(string id){return data.notes.Find(n=>n.id==id);}
    void ShowDiagram(Note row){
      if(row==null||String.IsNullOrEmpty(row.diagram)||!row.diagram.StartsWith("data:image/png;base64,")||row.diagram.Length>1400000)return;
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="diagram",row.id,row.diagram}));
    }
    void SendNotes(){
      var result=data.notes.Select(x=>new {
        x.id,x.due,x.subject,x.task,x.summary,x.done,x.stale,x.manual,x.answer,x.extra,x.why,x.source,
        x.condition,x.state,x.reason,x.links,x.book,x.model,x.mark,x.supplement,hasPhoto=x.picture.Length>0,hasDiagram=!String.IsNullOrEmpty(x.diagram),hasDiary=Data.Link.IsMatch(x.url)
      });
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="work",notes=result.ToList(),data.days,books=Books.All,data.theme,data.fontSize,data.prepare,today=dayKey,moscowHour=MoscowHour,activeNote}));
    }
    void AddNote(MessageIn m){
      if(working||scanning)return;
      string name=Notes.Clean(m.subject),task=Notes.Clean(m.text);
      DateTime d;
      if(name.Length<1||name.Length>75||task.Length<1||task.Length>3500||!DateTime.TryParseExact(m.date,"yyyy-MM-dd",null,System.Globalization.DateTimeStyles.None,out d)||d<Data.Today.AddDays(-14)||d>Data.Today.AddYears(1)){
        Toast("Проверьте предмет, дату и задание.");return;
      }
      string key=Data.Key("manual|"+name+"|"+m.date+"|"+task);
      if(Find(key)!=null){Toast("Такое задание уже есть.");return;}
      var n=new Note{id=key,subject=name,task=task,summary=Notes.Caption(task),manual=true,due=m.date,book=Books.Identify(name)};
      data.notes.Add(n);Save();Send();
      ui.CoreWebView2.PostWebMessageAsJson(Data.Pack(new {type="added",id=n.id,date=n.due}));
    }
    void GoSource(string key,int number){
      var n=Find(key);
      if(n==null||number<0||number>=n.links.Count||!Books.ApprovedUrl(n.links[number].url))return;
      Process.Start(new ProcessStartInfo(n.links[number].url){UseShellExecute=true});
    }
    async Task ManualNote(MessageIn m){
      var n=Find(m.id);
      if(n==null||scanning||working||!RequireAI())return;
      if(m.value){
        string extra=(m.text??"").Trim();
        string image=m.image??"";
        if(extra.Length>7500||image.Length>3400000||image.Length>0&&!image.StartsWith("data:image/png;base64,"))throw new InvalidDataException("Сократите текст или выберите снимок поменьше.");
        if(extra.Length==0&&image.Length==0)throw new InvalidDataException("Вставьте условие или снимок задания.");
        n.supplement=extra;n.picture=image;n.maySend=true;
      }
      n.requested=true;
      await Prepare(n);
    }
    void SaveWriting(Note n,string text){
      if(n==null||working||scanning||n.answer.Length>0&&n.state!="own")return;
      var value=(text??"").Trim();
      if(value.Length<1||value.Length>6200){Toast("Введите запись до 6200 знаков.");return;}
      n.answer=value;n.state="own";n.model="";n.mark="";n.reason="";n.why="";
      n.picture="";n.supplement="";n.maySend=false;n.queued=false;n.requested=false;
      Save();Send();Toast("Запись сохранена на компьютере.");
    }
    async Task NextNote(){
      if(working||scanning||closed||!ready||!HasAI)return;
      var n=data.notes.Where(x=>!x.done&&String.CompareOrdinal(x.due,dayKey)>=0&&
        ((data.prepare&&connected&&!x.stale&&x.state=="new"&&!x.manual)||(x.queued&&DateTime.UtcNow>=data.cooldown&&(x.requested||data.prepare&&connected&&!x.stale))))
        .OrderBy(x=>x.due==dayKey&&MoscowHour>=9?1:0).ThenBy(x=>x.due).ThenBy(x=>x.subject).FirstOrDefault();
      if(n!=null)await Prepare(n);
    }
    static string ExplainError(string id){
      switch(id){
        case "limit":return "Бесплатный лимит OpenCode исчерпан. Программа повторит запрос позже.";
        case "unavailable":case "timeout":return "Модель не ответила. Запрос сохранён для повтора.";
        case "price":return "Бесплатный тариф модели не подтвердился. Запрос не отправлен.";
        case "auth":return "Проверьте ключ и доступ к моделям в настройках OpenCode.";
        case "invalid":return "Не удалось прочитать ответ OpenCode. Проверьте условие и повторите.";
        case "missing":return "Файл OpenCode не найден. Проверьте папку приложения.";
        default:return "Не хватает данных для ответа. Добавьте точное условие или фото.";
      }
    }
    void SetIssue(Note n,string reason,string state) {
      n.state=state;n.reason=reason;n.queued=state=="waiting";
    }
    async Task Prepare(Note n){
      if(working||scanning||closed||!HasAI)return;
      working=true;activeNote=n.id;job=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
      var cancel=job.Token;
      string earlier=n.state;string previousIssue=n.reason;
      try{
        waitText="Проверяем условие";n.state="loading";n.reason="";n.queued=true;Send();
        if(Notes.Private(n.task+" "+n.subject+" "+n.supplement)){
          SetIssue(n,"Похоже, в условии есть личные данные или ссылки. Создайте задание без них.","needs");return;
        }
        bool added=n.maySend&&(n.supplement.Length>0||n.picture.Length>0);
        string context="",source="",diagram="";Passage passage=null;
        var sources=new List<SourceLink>();
        if(!added){
          if(Literature.WantsQuotes(n.task)&&Literature.Identify(n.task)!=""){
            waitText="Ищем фрагменты в Викитеке";Send();
            passage=await Literature.Read(n.task,cancel);
            if(passage.problem!=""){SetIssue(n,passage.problem,"needs");return;}
            source="Викитека · «"+passage.title+"»";context=passage.Text();sources=passage.links;
          }else if(Notes.NeedsMaterial(n.task)){
            SetIssue(n,"Для точного ответа добавьте текст задания или снимок нужного фрагмента.","needs");return;
          }else{
            var spec=Books.Parse(n.task,n.book);
            if(spec.Any){
              if(n.condition.Length>0&&n.links.Count>0&&n.state=="loading"&&earlier=="waiting"){
                context=n.condition;source=n.source;sources=n.links;diagram=n.diagram??"";
              }else{
                waitText="Сверяем номер с учебником";Send();
                var result=await Books.Lookup(n.book,spec,cancel);
                if(result.problem!=""){SetIssue(n,result.problem,"needs");return;}
                context=result.text;diagram=result.diagram;source=Books.All.Single(x=>x.code==n.book).author+" · 2025–2026";sources=result.links;
              }
            }else if(Regex.IsMatch(n.task,@"\b(?:упр\.|упражнение|задание из|из учебника|в учебнике|рабочая тетрадь|задача из|на с\.)|№\s*\d",RegexOptions.IgnoreCase)){
              SetIssue(n,"Уточните условие задания по учебнику.","needs");return;
            }
          }
        }else{context=n.supplement;source=n.picture.Length>0?"Снимок задания":"Текст задания";}
        cancel.ThrowIfCancellationRequested();
        string statement=n.subject+"\n"+n.task+(context!=""?"\nУсловие и материалы\n"+context:"");
        string img=added?n.picture:diagram;
        var first=new Question{mode="written",body=statement,image=img};
        Models.Validate(first);
        if(!added&&String.IsNullOrEmpty(n.answer)){
          n.condition=passage==null?context:"";n.diagram=diagram;n.source=source;n.links=sources;
        }
        if(data.cooldown>DateTime.UtcNow){
          SetIssue(n,"Запрос сохранён до следующей бесплатной попытки.","waiting");return;
        }
        Answer draft=null,issue=null; bool checkedTwice=false;
        foreach(string model in Models.Selected(data.mode)) {
          waitText=model==Models.Mimo?"MiMo готовит запись":draft==null?"Hy4 готовит запись":"Hy4 проверяет решение";Send();
          var q=new Question{mode="written",body=statement,image=img,quoteSelection=passage!=null};
          if(draft!=null&&statement.Length+draft.answer.Length<17900)q.body+="\nЧерновик для проверки\n"+draft.answer;
          var result=await Task.Run(()=>askWritten(model,q,cancel),cancel);
          cancel.ThrowIfCancellationRequested();
          if(passage!=null&&result.error==null&&passage.Verbatim(result.answer)=="")result.error="unclear";
          if(result.error!=null){
            if(issue==null||result.error=="limit"||result.error=="auth")issue=result;
            if(result.error=="limit"||result.error=="auth")break;
            continue;
          }
          checkedTwice=draft!=null&&q.body!=statement;
          draft=result;
        }
        if(issue!=null&&issue.error=="limit")data.cooldown=DateTime.UtcNow.AddHours(6);
        if(draft==null){
          string error=issue==null?"unclear":issue.error;
          bool repeat=error=="limit"||error=="unavailable"||error=="timeout";
          if(repeat&&data.cooldown<DateTime.UtcNow)data.cooldown=DateTime.UtcNow.AddHours(1);
          SetIssue(n,ExplainError(error),repeat?"waiting":"needs");return;
        }
        n.condition=passage==null?context:"";n.diagram=diagram;n.source=source;n.links=sources;n.answer=passage==null?draft.answer:passage.Verbatim(draft.answer);n.why=draft.why;n.extra="";n.mark="";
        n.reason="";n.model=checkedTwice?"MiMo и Hy4":(draft.model==Models.Mimo?"MiMo":"Hy4");
        n.queued=false;n.state="draft";n.supplement="";n.picture="";n.maySend=false;
        Notify("Готова запись в тетрадь по предмету «"+n.subject+"».",true);
      }catch(OperationCanceledException){
        n.state=earlier=="new"||earlier=="waiting"?"stopped":earlier;n.reason=previousIssue;n.queued=false;
      }catch(InvalidDataException ex){SetIssue(n,ex.Message,"needs");}
       catch(Exception){SetIssue(n,"Не удалось подготовить запись. Повторите попытку.","stopped");}
      finally{
        if(!n.queued){n.picture="";n.maySend=false;n.requested=false;}
        activeNote="";working=false;waitText="";job.Dispose();job=null;
        if(!closed){Save();Send();}
      }
    }
  }
}
