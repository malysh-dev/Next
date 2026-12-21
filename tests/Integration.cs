#if TESTS
using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Cdz {
  public partial class Desk {
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern IntPtr SendMessage(IntPtr window,int message,IntPtr keys,IntPtr position);
    void CheckDivider(){
      var bounds=ClientSize;
      var left=ui.Width;
      Action<int,int> mouse=(message,x)=>SendMessage(divider.Handle,message,new IntPtr(message==0x202?0:1),new IntPtr((100<<16)|(x&65535)));
      Expect(divider.Visible&&divider.Left==left&&divider.Right==test.Left&&test.Right==ClientSize.Width,"divider separates native webviews");
      mouse(0x201,4);mouse(0x200,94);mouse(0x202,4);
      Expect(Math.Abs(ui.Width-left-90)<=2&&Data.Load().reviewWidth==data.reviewWidth&&data.reviewWidth>0,"drag right persists width on release");
      int wide=ui.Width;
      ClientSize=new System.Drawing.Size(790,560);Arrange();
      Expect(ui.Width<wide&&test.Width>=ClientSize.Width/2&&diary.Bounds==test.Bounds,"compact window keeps both panes usable");
      ClientSize=bounds;Arrange();
      Expect(ui.Width==wide,"restore width after growing window");
      mouse(0x201,4);mouse(0x200,-2000);mouse(0x202,4);
      Expect(ui.Width<left&&ui.Width>=319&&test.Right==ClientSize.Width,"left limit");
      mouse(0x201,4);mouse(0x200,3000);mouse(0x202,4);
      Expect(ui.Width>left&&test.Width>=399,"right limit");
      mouse(0x203,4);mouse(0x202,4);
      Expect(ui.Width==left&&Data.Load().reviewWidth==0,"double click resets adaptive width");
    }
    bool fail, login;
    int passed;
    static string Link(int n){return Data.Home+"/"+n+"_normal?active_tab=homework&sidebar=homeworks_"+n;}
    static string DateLabel(int d){return Data.Today.AddDays(d).ToString("dd MMMM",new System.Globalization.CultureInfo("ru-RU"));}
    static string CardFor(string sub,int count,int n,int day,string task="Материал к уроку"){
      return "<div><div>Понедельник, "+DateLabel(day)+"</div><div class='stub-homeworksForDay'><div class='stub-homeworkCard'><h6>"+sub+"</h6><div class='stub-homeworksList'><a href='"+Link(n)+"'>"+task+(count==0?"":"<br>"+count+" "+(count==1?"материал":"материала")+" к ДЗ")+"</a></div></div></div></div>";
    }
    static string Mat(string kind,string title,bool done=false){
      return "<div><div class='stub-header'><p>Библиотека МЭШ</p><p>"+kind+"</p><p>"+title+"</p></div><p>"+(done?"Выполнено 5 дек":"Не выполнено")+"</p><button>Перейти</button>"+(done?"<button>Результат</button>":"")+"</div>";
    }
    string Fixture(string url) {
      if(login)return "<div>Войти в МЭШ</div>";
      if(url==Data.Home)return CardFor("Английский язык",4,1,1)+CardFor("Литература",2,2,2,"Посмотреть видео")+CardFor("Химия",1,3,2)+CardFor("Геометрия",1,4,2)+
        CardFor("Алгебра",0,10,1,"Решить уравнение 3(x + 2) = 24")+CardFor("Русский язык",1,11,1,"Записать два примера предложений с обращением")+
        CardFor("Обществознание",0,14,2,"Выполнить задание, записанное в тетради.")+
        CardFor("История",0,15,2,"Задание в тетради")+
        CardFor("Физика",0,16,2,"Д/з записано в тетради!")+
        CardFor("География",0,12,1,"Записать названия материков")+
        CardFor("Биология",0,13,1,"Письменно сравнить клетки растений и животных");
      if(url==Data.Home+"?view=past")return CardFor("Информатика",1,5,0,"Выполнить задание, записанное в тетради")+CardFor("Русский язык",1,6,-1);
      if(url.Contains("/exam/"))return @"<div>УЧЕНИК Профиль</div>
        <nav><button id='player_onboard_run_task_number_button' onclick='pick(1)'>1</button><button onclick='pick(2)'>2</button><button onclick='pick(3)'>3</button><button onclick='pick(4)'>4</button></nav>
        <section></section><footer id='counter'>0 / 4 отвечено</footer>
        <button onclick='document.title=123'>Завершить досрочно</button>
        <script>
        const saved={};let last=0,waiting=false,early=false,clicks=0;
        function resetTest(){
          delete saved[1];delete saved[2];counter.hidden=false;counter.textContent='0 / 4 отвечено';pick(1);
        }
        function answer(btn){
          if(waiting)early=true;
          clicks++;waiting=true;btn.disabled=true;
          const n=last,input=document.querySelector('section input');
          const val=input.type==='radio'?document.querySelector('section input:checked')?.nextSibling.textContent:input.value;
          setTimeout(()=>{
            if(n!==last)early=true;
            saved[n]=val;
            document.querySelector('#warning')?.remove();
            if(counter.hidden&&counter.textContent==='')btn.textContent='Изменить ответ';
            else counter.textContent=Object.keys(saved).length+' / 4 отвечено';
            waiting=false;
          },240);
        }
        function pick(n){
        if(waiting)early=true;
        last=n;document.querySelector('section').innerHTML='<h3>ЗАДАНИЕ '+n+'</h3><div>Сколько будет два плюс два?</div>'+
        (n===1?'<label><input type=radio name=a>3</label><label><input type=radio name=a>4</label>':
         n===2?'<input type=text>':n===3?'<canvas width=200 height=100></canvas><input>':'<input type=text value=готово>')+
        '<button onclick=""answer(this)"">Ответить</button><button onclick=""document.title=123"">Проверить</button>';
        if(saved[n]&&n===2)document.querySelector('section input').value=saved[n];
        if(saved[n]&&n===1)document.querySelectorAll('section input')[saved[n]==='3'?0:1].checked=true;
        }pick(1);
        </script>";
      if(fail&&url==Link(3))return "<h6>Не удалось загрузить</h6>";
      string h="<div><div><h6>Материалы к ДЗ</h6></div><div class='stub-materialList'>";
      if(url==Link(1))h+=Mat("Видео","Тест по грамматике")+Mat("Видеоурок","Задание")+Mat("Тематический тест","Времена глагола")+Mat("Кратковременный тест","Вопросы",true);
      if(url==Link(2))h+=Mat("Видео","Видео")+Mat("Сценарий темы","Проверочный тест");
      if(url==Link(3))h+=Mat("Кратковременный тест","Периодическая таблица элементов");
      if(url==Link(4))h+=Mat("Тест","Свойства треугольников");
      if(url==Link(5))h+=Mat("Тест","Алгоритмы и исполнители");
      if(url==Link(11))h+=Mat("Кратковременный тест","Вводные слова");
      return h+"</div></div>";
    }
    void Mocks(CoreWebView2Environment env){
      data.prepare=false;
      data.provider="free";
#if PRIVATE
      login=true;
#endif
      foreach(var v in new[]{scanner,diary,test}) {
        v.CoreWebView2.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
        v.CoreWebView2.WebResourceRequested+=(s,e)=>{
          var body=new MemoryStream(Encoding.UTF8.GetBytes("<!doctype html><meta charset=utf-8><body>"+Fixture(e.Request.Uri)+"</body>"));
          e.Response=env.CreateWebResourceResponse(body,200,"OK","Content-Type: text/html; charset=utf-8\r\nCache-Control: no-store");
        };
      }
    }
    void Expect(bool x,string label){if(!x)throw new Exception("FAIL "+label);Console.WriteLine("OK "+label);passed++;}
    async Task SavePreview(string name){
      await Task.Delay(350);
      using(var f=File.Create(Path.Combine(Data.Root,name+".png")))await ui.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
    }
    Task<string> Js(string js){return ui.CoreWebView2.ExecuteScriptAsync(js);}
    void CheckDocuments(){
      using(var stream=new MemoryStream()){
        using(var doc=new ZipArchive(stream,ZipArchiveMode.Create,true)){
          var entry=doc.CreateEntry("word/document.xml");
          using(var w=new StreamWriter(entry.Open()))w.Write("<w:document xmlns:w='http://schemas.openxmlformats.org/wordprocessingml/2006/main'><w:body><w:p><w:r><w:t>Допишите </w:t></w:r><w:r><w:t>уравнения</w:t></w:r></w:p><w:p><w:r><w:t>H₂</w:t></w:r></w:p></w:body></w:document>");
          doc.CreateEntry("word/media/assignment.png");
        }
        bool image;stream.Position=0;string value=ReadDocx(stream,out image);
        Expect(value.Replace("\r","")=="Допишите уравнения\nH₂"&&image,"DOCX text, line breaks, indices and image notice");
      }
    }
    async Task VerifyApplication(){
#if PRIVATE
      await PersonalPreview();return;
#else
      Console.WriteLine("Scan: "+stage+" "+data.items.Count);
      CheckDocuments();
      Expect(stage=="ok"&&data.items.Count==5,"scan both tabs, mixed materials");
      Expect(data.items[0].subject=="Информатика"&&data.items[1].index==2,"today, order, original index");
      Expect(data.items.All(x=>x.kind.Contains("тест")||x.kind=="Тест"),"videos excluded");
      Expect(Data.Load().items.Count==5,"cache roundtrip");
      Expect(data.notes.Count==4&&data.notes.Any(n=>n.subject=="Русский язык"),"written without materials, mixed card and oral exclusion");
      Expect(data.items.Any(x=>x.subject=="Информатика")&&!data.notes.Any(n=>n.task.Contains("записано в тетради")||n.task.Contains("записанное в тетради")||n.task=="Задание в тетради"),"skip generic notebook reminders, keep attached tests");
      foreach(var row in data.notes){
        switch(row.subject){
          case "Алгебра":
            row.answer="3(x + 2) = 24\nx + 2 = 8\nx = 6\nОтвет. 6.";
            row.why="Разделим обе части уравнения на три, затем вычтем два. Проверка при x = 6 даёт 3 · 8 = 24.";break;
          case "Биология":
            row.answer="У клеток растений и животных есть ядро, цитоплазма и мембрана. У растительной клетки есть клеточная стенка и крупная вакуоль.";break;
          case "Русский язык":
            row.answer="1. Друзья, пойдём на каток!\n2. Как ты себя чувствуешь, Миша?";break;
          default:row.answer="Евразия, Африка, Северная Америка, Южная Америка, Антарктида и Австралия.";break;
        }
        row.state="ready";
      }
      Expect(!Encoding.UTF8.GetString(File.ReadAllBytes(Data.State)).Contains("Информатика"),"protected cache");
      Expect(!Allowed("https://school.mos.ru.bad.test")&&!Allowed("https://user@mos.ru/")&&!Allowed("javascript:alert(1)"),"untrusted destination");
      ShowInTaskbar=false;Opacity=.01;Show();Arrange();Send();
      await CheckShelf();
      if(Environment.GetCommandLineArgs().Contains("--reserve-only")){
        pulse.Stop();
        await Js("$('prefs').click();document.querySelector('[data-pref=ai]').click()");
        await WaitJs("$('settingsModal').open&&state.ai.provider==='free'","open AI settings");
        await CheckFallback();
        Console.WriteLine("PASS "+passed);Close();return;
      }
      await SavePreview("agenda");
      if(!Environment.GetCommandLineArgs().Contains("--exam-only"))await CheckStudio();
      var info=await ui.CoreWebView2.ExecuteScriptAsync("({title:document.title,items:document.querySelectorAll('.task').length,status:document.querySelector('#notice')?.innerText,width:document.documentElement.scrollWidth})");
      Console.WriteLine(info);
      Expect(info.Contains("\"items\":6"),"nearest day with both lists");
      Expect(await Js("new Set([...document.querySelectorAll('[id]')].map(e=>e.id)).size===document.querySelectorAll('[id]').length")=="true","no duplicate IDs in shell or SVG symbols");
      await Js("$('expandAll').click()");
      Expect(await Js("document.querySelectorAll('.solution').length===4")=="true","expand all");
      await SavePreview("expanded");
      await Js("document.querySelector('.solBar button').click()");
      await SavePreview("reader");
      Expect(await Js("$('reader').open")=="true","open reader");
      await Js("$('reader').close();$('expandAll').click();$('designBtn').click()");
      await SavePreview("themes");
      foreach(string theme in new[]{"dark","paper","forest","glass"}){
        await Js("document.querySelector('[data-theme-choice="+theme+"]').click();$('themes').close()");
        await Task.Delay(150);
        Expect(data.theme==theme&&Data.Load().theme==theme,"theme persists "+theme);
        if(theme!="glass")await SavePreview(theme);
      }
      await Js("document.querySelector('.check').click()");
      await Task.Delay(200);
      Expect(data.notes.Count(n=>n.done)==1&&Data.Load().notes.Count(n=>n.done)==1,"local completion persisted");
      await Js("$('allBtn').click()");
      Expect(await Js("document.querySelectorAll('.task').length===9")=="true","all dates");
      await Js("setDay(jump(todayIso(),5))");
      Expect(await Js("!$('empty').hidden && !$('empty').querySelector('img')")=="true","empty date and no blank previews");
      await Js("$('nearest').click();view('booksPage')");
      await SavePreview("books");
      await Js("view('agenda')");
      var bounds=ClientSize;ClientSize=new System.Drawing.Size(790,560);Arrange();await SavePreview("narrow");
      Expect(await Js("document.documentElement.scrollWidth<=window.innerWidth&&$('canvas').scrollWidth<=$('canvas').clientWidth")=="true","compact layout");
      ClientSize=bounds;Arrange();
      await Js("$('addBtn').click();$('newSubject').value='Биология';$('newTask').value='Составить схему по фото';$('addForm').requestSubmit()");
      await Task.Delay(180);
      var manual=data.notes.Find(n=>n.manual);
      Expect(manual!=null&&!manual.queued,"manual addition is local");
      data.cooldown=DateTime.UtcNow.AddHours(2);
      await ManualNote(new MessageIn{id=manual.id,value=true,text="Составить схему цепи питания"});
      Expect(manual.queued&&manual.state=="waiting"&&Data.Load().notes.Find(n=>n.manual).maySend,"manual request saved during quota");
      await Task.Delay(150);
      Expect(await Js("!!state.retry && document.querySelector('.bottomline [role=status]').innerText.includes(state.retry)")=="true","quota retry time visible on dashboard");
      data.cooldown=DateTime.MinValue;
      RefreshTime();await Task.Delay(150);
      Expect(await Js("!state.retry && $('note').innerText.includes('Видео')")=="true","expired quota clears without manual refresh");
      await Js("document.querySelector('.entryTools .outline').click()");
      await Task.Delay(220);
      Expect(!manual.queued&&manual.supplement==""&&manual.picture==""&&manual.state=="stopped","cancel pending notebook request");
      int requests=0;
      askWritten=(id,request,cancel)=>{
        requests++;return new Answer{model=id,error="limit"};
      };
      await ManualNote(new MessageIn{id=manual.id,value=true,text="Составить схему цепи питания"});
      Expect(requests==1&&manual.queued&&manual.state=="waiting"&&data.cooldown>DateTime.UtcNow.AddMinutes(13)&&data.cooldown<DateTime.UtcNow.AddMinutes(16),"stop on first quota response and queue for 15 minutes");
      requests=0;
      data.cooldown=DateTime.MinValue;
      bool review=false,anonymous=false;
      askWritten=(id,request,cancel)=>{
        requests++;
        if(id==Models.Mimo)anonymous=!request.body.Contains("mos.ru")&&!request.body.Contains(manual.due)&&!request.body.Contains(manual.id)&&request.body.Contains("цепи питания");
        if(id==Models.Hy)review=request.body.Contains("Трава → Заяц");
        return new Answer{model=id,answer=id==Models.Hy?"Трава → Заяц → Лиса":"Трава → Заяц",why="Сначала растение."};
      };
      await NextNote();
      Expect(requests==2&&anonymous&&review&&manual.answer=="Трава → Заяц → Лиса"&&!manual.queued&&manual.state=="draft","textbook-free task, minimum data and second pass");
      await ManualNote(new MessageIn{id=manual.id,value=true,text="контакты test@example.com"});
      Expect(requests==2&&manual.state=="needs"&&manual.answer.Contains("Лиса"),"do not send identifying content or discard existing answer");
      SaveWriting(manual,"Не заменять уже полученное");
      Expect(manual.answer.StartsWith("Трава"),"late result cannot be overwritten");
      manual.answer="";
      SaveWriting(manual,"Растение → Заяц → Лиса");
      Expect(requests==2&&Data.Load().notes.Single(n=>n.manual).state=="own"&&manual.supplement==""&&!manual.queued,"manual answer stays local");
      data.notes.Remove(manual);
      var queued=new Note{id=Data.Key("figure"),subject="Геометрия",book="geo",due=dayKey,task="№ 123",state="waiting",queued=true,requested=true,condition="На рисунке дана прямая [Фрагмент А]."};
      queued.links.Add(new SourceLink{title="№ 123",url="https://budu5.com/gdztask/view/1234"});
      using(var bmp=new System.Drawing.Bitmap(24,22))using(var stream=new MemoryStream()){
        bmp.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
        queued.diagram=Diagrams.Bundle(new List<byte[]>{stream.ToArray()});
      }
      data.notes.Add(queued);
      int withImage=0;
      askWritten=(model,question,cancel)=>{
        if(question.image==queued.diagram&&question.body.Contains("Фрагмент А")&&!question.body.Contains("https://"))withImage++;
        return new Answer{model=model,answer="Решение на рисунке",why="Проверка"};
      };
      await NextNote();
      Expect(withImage==2&&queued.state=="draft"&&Data.Load().notes.Single(n=>n.id==queued.id).diagram==queued.diagram,"diagram reaches both models on retry without sending URLs");
      data.notes.Remove(queued);
      fail=true;await Scan();
      Expect(stage=="partial"&&data.items.Count==5&&data.items.Single(x=>x.subject=="Химия").stale,"partial failure keeps data");
      fail=false;login=true;await Scan();
      Expect(stage=="login"&&data.items.All(x=>x.stale),"signed out");
      await SavePreview("login");
      split=true;Arrange();Send();
      await Task.Delay(150);
      Expect(await Js("!$('loginGuide').hidden && $('panel').hidden")=="true","sign-in shows focused instructions");
      await SavePreview("login-guide");
      login=false;
      inTest=true;split=true;Arrange();
      test.CoreWebView2.Navigate("https://uchebnik.mos.ru/exam/fixture");
      for(int i=0;i<30&&(!OnExam()||!await Loaded());i++)await Task.Delay(100);
      await WaitJs("!$('batchReady').hidden&&!state.working","open test collects automatically",12);
      Expect(collected.Count==2&&collected[0].number==1&&collected[1].number==2,"batch skips graphics and existing answers");
      Expect((await PagerRead()).current==1,"restored starting number");
      Expect(!data.drafts.Any(),"collect is preview only");
      Expect(await Js("!document.querySelector('dialog[open]')&&!$('batchOptions').open&&$('sendBatch').offsetWidth>0&&!$('sendBatch').disabled&&$('collect').hidden")=="true","inline action without modal or expanded question list");
      await SavePreview("batch");
      await Js("$('batchCount').click()");
      await Js("window.normalCopy=copy;window.copiedTest='';copy=async text=>{window.copiedTest=text;return true};$('questions').querySelectorAll('input')[1].click();$('copyBatch').click()");
      Expect(await Js("window.copiedTest.includes('ЗАДАНИЕ 1') && window.copiedTest.includes('2. 4') && !window.copiedTest.includes('ЗАДАНИЕ 2') && !window.copiedTest.includes('mos.ru') && !$('batchReady').hidden")=="true"&&data.drafts.Count==0,"copy only checked questions, no submission or screen change");
      await Js("copy=window.normalCopy;$('questions').querySelector('input').click()");
      Expect(await Js("$('copyBatch').disabled && $('sendBatch').disabled")=="true","empty preview disables both buttons");
      data.cooldown=DateTime.UtcNow.AddHours(4);
      collectedPage="";
      await Js("$('questions').querySelectorAll('input')[1].click();$('batchGrex').click();$('batchFill').click();$('sendBatch').click()");
      await WaitJs("!$('batchReady').hidden&&!$('sendBatch').disabled&&$('questions').querySelector('input:checked').value==='2'","rejected batch keeps launch button and selection");
      collectedPage=ExamKey();
      await Js("$('sendBatch').click()");
      await WaitJs("$('batchReady').hidden&&state.drafts.length===1","inline action submits only checked questions");
      await Js("$('batchGrex').click();$('batchFill').click()");
      Expect(data.drafts.Count==1&&data.drafts[0].pending&&data.drafts[0].question.number==2,"only approved questions queued");
      Expect(Data.Load().drafts[0].pending,"queue survives restart");
      data.drafts.Clear();data.cooldown=DateTime.MinValue;
      await ReadQuestion();await Task.Delay(250);
      Expect(!String.IsNullOrEmpty(sourceStamp),"read selectable question");
      var q=Data.Read<Reading>(await test.CoreWebView2.ExecuteScriptAsync(Data.FileText("question")));
      Expect(q.options.Count==2&&q.body=="ЗАДАНИЕ 1\nСколько будет два плюс два?","only question and choices");
      q.stamp=sourceStamp;
      var draft=new Draft{key="sample",label="Проверка",created=Data.Now,question=q,answers=new List<Answer>{
        new Answer{model=Models.Mimo,answer="2",why="Два плюс два равно четырём."},
        new Answer{model=Models.Hy,answer="2",why="Складываем две двойки."}}};
      data.drafts.Add(draft);lastDraft=draft.key;Send();await SavePreview("review");
      Expect(await ui.CoreWebView2.ExecuteScriptAsync("document.documentElement.scrollWidth<=window.innerWidth")=="true","no horizontal overflow");
      CheckDivider();
      await Js("$('focusReview').click()");
      await WaitJs("state.focusReview&&$('tabs').hidden&&!$('editor').open","focus mode hides test and collapses editor");
      Expect(!divider.Visible,"no divider in full review");
      Expect(!test.Visible&&ui.Width==ClientSize.Width,"focused review uses whole window");
      await SavePreview("focus-review");
      await Js("$('focusReview').click()");
      await WaitJs("!state.focusReview&&!$('tabs').hidden","return to same test");
      draft.answers[1].answer="1";await Fill(draft.key);
      Expect(await test.CoreWebView2.ExecuteScriptAsync("!document.querySelector('input:checked')")=="true","no fill on disagreement");
      await test.CoreWebView2.ExecuteScriptAsync("counter.hidden=true");
      draft.answers[1].answer="2";await Fill(draft.key);
      Expect(await test.CoreWebView2.ExecuteScriptAsync("saved[1]==='4'&&clicks===1&&!early&&document.title!=='123'")=="true","save exactly once with hidden counter without finishing");
      await ReadQuestion();Expect(sourceStamp=="","never overwrite answer");
      await test.CoreWebView2.ExecuteScriptAsync("resetTest()");
      await Collect();
      await Js("clearBatch()");
      data.cooldown=DateTime.UtcNow.AddMinutes(1);data.drafts.Clear();
      await SubmitBatch(new int[]{1,2});
      foreach(var row in data.drafts){
        row.pending=false;
        row.answers=new List<Answer>{new Answer{model=Models.Mimo,answer=row.question.number==1?"2":"4"},new Answer{model=Models.Hy,answer=row.question.number==1?"2":"4"}};
      }
      data.cooldown=DateTime.MinValue;Send();await Task.Delay(150);
      Expect(data.drafts.Count==2&&Models.Display(data.drafts[0])=="Вариант 2 — 4","matching answers preview");
      var oldCalls=askGroup;int sentAgain=0;
      askGroup=(model,qs,token)=>{sentAgain+=qs.Count;return qs.Select(v=>new Answer{model=model,answer="4",why="OK"}).ToList();};
      collected=data.drafts.Select(d=>d.question).ToList();
      await SubmitBatch(new[]{1,2});
      Expect(sentAgain==0&&data.drafts.Count==2&&data.drafts.All(d=>!d.pending&&Models.Consensus(d)!=""),"reuse the exact set with no network calls");
      collected=data.drafts.Select(d=>d.question).ToList();
      data.drafts[1].answers.Clear();
      await SubmitBatch(new[]{1,2});await Task.Delay(150);
      Expect(sentAgain==2&&data.drafts.Select(d=>d.group).Distinct().Count()==1&&data.drafts.All(d=>!d.pending&&Models.Consensus(d)!=""),"only new questions go to both models, completed answers stay visible");
      askGroup=oldCalls;
      await Js("$('batchSummary').querySelector('.outline').click()");
      Expect(await Js("$('fillModal').open && $('agreedQuestions').children.length===2")=="true","explicit confirmation required for batch fill");
      await SavePreview("fill-list");await Js("$('fillModal').close()");
      var partial=data.drafts.Select(d=>new Draft{question=d.question,pending=true}).ToList();
      var counts=new List<int>();
      askAnonymous=(model,questions,ct)=>{
        if(model!=(counts.Count==0?Models.Grex:Models.GrexSmall))throw new InvalidOperationException();
        counts.Add(questions.Count);
        return questions.Select((v,i)=>new Answer{model=model,answer=v.mode=="one"?"2":"4",error=i>0?"unclear":null}).ToList();
      };
      Expect(await TryAnonymous(partial)&&counts.SequenceEqual(new[]{2,1})&&partial.All(d=>Models.BatchAnswer(d)!=""),"retry only missing answer from partial guest response");
      var dozen=Enumerable.Range(1,12).Select(n=>new Draft{question=new Question{body="Пример "+n},pending=true}).ToList();
      counts.Clear();
      askAnonymous=(model,questions,ct)=>{
        counts.Add(questions.Count);
        if(model==Models.Grex)throw new System.IO.InvalidDataException();
        return questions.Select(v=>new Answer{model=model,answer="4",why="OK"}).ToList();
      };
      Expect(await TryAnonymous(dozen)&&counts.SequenceEqual(new[]{12,4,4,4})&&dozen.All(d=>Models.BatchAnswer(d)=="4"),"recover twelve questions in small groups");
      var selectedGroup=data.drafts[0].group;
      await FillBatch(selectedGroup,new[]{1,3});
      Expect(await test.CoreWebView2.ExecuteScriptAsync("!document.querySelector('input:checked')")=="true","unknown number stops batch");
      await test.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('section input')[1].checked=true;document.querySelector('section').insertAdjacentHTML('afterbegin','<div>Вы не сохранили ответ</div>')");
      await test.CoreWebView2.ExecuteScriptAsync("counter.hidden=true;counter.textContent='';const warning=document.querySelector('section div');warning.id='warning';document.querySelector('section button').before(warning)");
      double originalZoom=test.ZoomFactor;
      await FillBatch(selectedGroup,new[]{1,2});
      Expect(Math.Abs(test.ZoomFactor-originalZoom)<0.001,"restore test zoom after compact layout");
      Expect(await test.CoreWebView2.ExecuteScriptAsync("saved[1]==='4'&&saved[2]==='4'&&!early&&last===1&&document.title!=='123'")=="true","save without a counter before navigating, never finish the test");
      await test.CoreWebView2.ExecuteScriptAsync("resetTest()");
      await Collect();await Js("clearBatch()");
      int guestCount=0;
      askAnonymous=(model,questions,ct)=>{
        guestCount+=questions.Count;
        return questions.Select(v=>new Answer{model=model,answer="4",why="OK"}).ToList();
      };
      data.drafts[0].answers.RemoveAt(1);
      data.drafts[1].answers.Clear();
      data.cooldown=DateTime.UtcNow.AddMinutes(10);
      var goodGuest=askAnonymous;
      askAnonymous=(model,questions,ct)=>{throw new System.Net.WebException();};
      await SubmitBatch(new[]{1,2},true,true);
      Expect(guestGroup==data.drafts[0].group&&guestAt>DateTime.UtcNow&&guestPass==1,"provider failure keeps separate retry while exam open");
      askAnonymous=goodGuest;
      guestAt=DateTime.UtcNow.AddSeconds(-1);
      await GuestTick();
      Expect(guestCount==1&&data.drafts.All(d=>Models.BatchAnswer(d)!=""&&Models.Consensus(d)=="")&&
        !working,"backup only receives missing row while OpenCode paused");
      Expect(await test.CoreWebView2.ExecuteScriptAsync("saved[1]==='4'&&saved[2]==='4'&&!early&&last===1&&document.title!=='123'")=="true","one confirmation fills saved and anonymous answers together");
      await test.CoreWebView2.ExecuteScriptAsync("resetTest();window.beforeFailure=clicks;document.querySelector('section button').onclick=()=>{clicks++;counter.textContent='Не удалось сохранить ответ'}");
      await FillBatch(data.drafts[0].group,new[]{1,2});
      Expect(await test.CoreWebView2.ExecuteScriptAsync("clicks===beforeFailure+1&&last===1&&!saved[2]")=="true","failed save stops on current question without a second click");
      await test.CoreWebView2.ExecuteScriptAsync("document.querySelector('section').innerHTML='<p>Доступ ограничен</p>'");
      var denied=Data.Read<Reading>(await test.CoreWebView2.ExecuteScriptAsync(Data.FileText("question")));
      Expect(denied.state=="blocked"&&(await PagerRead()).total==0,"site warning stops extraction");
      int historyCount=data.drafts.Count;
      ShowDraft(data.drafts[0].key);
      await WaitJs("!!current&&!$('batchSummary').hidden","first test review visible");
      await Js("reviewList(state.drafts[0].group)");
      await test.CoreWebView2.ExecuteScriptAsync("history.pushState(null,'','#question2')");
      await Task.Delay(250);
      Expect(await Js("!!current&&$('reviewModal').open")=="true","same test navigation keeps review");
      await test.CoreWebView2.ExecuteScriptAsync("history.pushState(null,'','/exam/chemistry')");
      await WaitJs("!current&&!$('body').value&&!$('results').childElementCount&&$('batchSummary').hidden&&!$('reviewModal').open&&!$('collect').hidden","new exam clears previous review and offers collection");
      Expect(lastDraft==""&&collectedPage==""&&data.drafts.Count==historyCount,"new exam invalidates preview without deleting history");
      Send();await Task.Delay(150);
      Expect(await Js("!current&&$('batchSummary').hidden")=="true","refresh does not restore stale results");
      await test.CoreWebView2.ExecuteScriptAsync("pick(1)");
      await WaitJs("!$('batchReady').hidden&&!state.working","second test collects after delayed start",12);
      Expect(await test.CoreWebView2.ExecuteScriptAsync("clicks===beforeFailure+1&&last===1")=="true"&&data.drafts.Count==historyCount,"automatic collection never submits or solves");
      await Js("clearBatch()");
      await test.CoreWebView2.ExecuteScriptAsync("pick(2);history.pushState(null,'','#question2')");
      await Task.Delay(900);
      Expect(!working&&await Js("$('batchReady').hidden")=="true","no repeated preview after question change");
      data.drafts.Clear();
      for(int i=1;i<=28;i++)data.drafts.Add(new Draft{key="queued"+i,pending=true,question=new Question{body="Ранний вопрос "+i}});
      collected.Clear();collectedPage=ExamKey();
      for(int i=1;i<=12;i++)collected.Add(new Question{number=i,body="Тестовый пример "+i+" плюс два"});
      data.cooldown=DateTime.UtcNow.AddHours(1);
      await SubmitBatch(Enumerable.Range(1,12).ToArray());
      Expect(data.drafts.Count==40&&data.drafts.Take(12).All(d=>d.group==data.drafts[0].group&&d.pending)&&Data.Load().drafts.Count==40,"12 new questions with 28 pending survive reload");
      await Solve(new Question{body="Дополнительный вопрос про сложение"});
      Expect(data.drafts.Count==41&&data.drafts.All(d=>d.pending),"single question also bypasses completed history limit");
      foreach(var row in data.drafts.Skip(1))row.pending=false;
      TrimHistory();
      Expect(data.drafts.Count==29&&data.drafts[0].pending,"keep pending and 28 latest completed");
      Console.WriteLine("PASS "+passed);Close();
#endif
    }
    async Task<bool> Loaded(){return await test.CoreWebView2.ExecuteScriptAsync("!!document.querySelector('h3')")=="true";}
  }
}
#endif
