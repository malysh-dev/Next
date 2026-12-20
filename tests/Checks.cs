using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using Cdz;
using System.IO;
using System.Net;
using System.Threading.Tasks;

static class Checks {
  static int n;
  static void Assert(bool t,string why){if(!t)throw new Exception(why);n++;}
  static void Main(string[] args) {
    var today=new DateTime(2030,12,26);
    CheckPreferences();
    CheckShelf();
    CheckPages();
    CheckBookTimeout();
    CheckBackup();
    CheckNotes(args);
    Assert(Data.Due("27 декабря",today)==today.AddDays(1),"tomorrow");
    Assert(Data.Due("1 января",today).Year==2031,"next year");
    Assert(Data.Due("30 декабря",new DateTime(2031,1,1)).Year==2030,"prev year");
    foreach(var k in new[]{"Видео","Видеоурок","Видеолекция","Тест по видео. Фильм","Сценарий темы","Видеотест","Видео к тесту","Приложение","Конспект"})Assert(!Data.IsTest(k),k);
    var c=new Card{subject="История",count=4,date="27 декабря",url=Data.Home+"/123_normal?active_tab=homework&sidebar=homeworks_456"};
    var detail=new Snapshot{count=4,materials=new List<Material>{
      new Material{kind="Видео",title="Тест",status="todo",index=0},
      new Material{kind="Видеоурок",title="Тест",status="todo",index=1},
      new Material{kind="Тематический тест",title="Повторение",status="done",index=2},
      new Material{kind="Кратковременный тест",title="Урок",status="todo",index=3}}};
    var s=Data.FromCard(c,detail,today);
    Assert(s.Count==1&&s[0].title=="Урок"&&s[0].index==3,"mixed");
    Assert(Data.Merge(s,new Item[0],new HashSet<string>(),true,today).Single().stale,"partial");
    Assert(!Data.Merge(s,new Item[0],new HashSet<string>(),false,today).Any(),"empty");
    var q=new Question{body="Реши 3(x-2)=15. Выбери ответ.",mode="one",options=new List<string>{"3","5","7","9"}};
    Assert(Models.Same(q,"5")=="","invalid index");
    Assert(Models.Same(q,"1,2")=="","one only");
    var mq=new Question{mode="many",options=q.options};
    Assert(Models.Same(mq,"3, 1")=="1,3"&&Models.Same(mq,"1,1")=="","multi");
    var d=new Draft{question=q};
    foreach(var id in new[]{Models.Mimo,Models.Hy}) {
      var line=Data.Pack(new {type="text",part=new {text=Data.Pack(new{answer="3",why="3x = 21"})}});
      var answer=Models.Parse(line,id,q); d.answers.Add(answer);
      Assert(answer.answer=="3","parse");
      Assert(!Models.Free("",id),"blank");
      var info=new {id,providerID="opencode",status="active",api=new {id,url="https://opencode.ai/inference/openai/v1"},cost=new {input=0,output=0},capabilities=new {attachment=true,input=new {text=true,image=true}}};
      string line2="opencode/"+id+"\n"+Data.Pack(info);
      Assert(Models.Free(line2,id),"free");
      Assert(!Models.Free(line2.Replace("\"output\":0","\"output\":1"),id),"price");
      Assert(!Models.Free(line2+line2,id),"other provider");
      var api=new Dictionary<string,object>{{"chat-completions",new {base_url="https://opencode.ai/inference/openai/v1"}}};
      var free=new {id,owned_by="opencode",type="chat",api,modalities=new {input=new[]{"text","image/png"}},cost=new {text=new{input=new {price=0,cache=new {read=0}},output=new {price=0}}}};
      var catalog=Data.Pack(new {data=new[]{free}});
      Assert(Models.ApiFree(catalog,id),"zero-price API entry");
      Assert(!Models.ApiFree(catalog.Replace("\"read\":0","\"read\":1"),id),"cache charge rejected");
      Assert(!Models.ApiFree(catalog.Replace("opencode.ai","elsewhere.invalid"),id),"API URL mismatch");
      Assert(!Models.ApiFree(catalog.Replace("\"price\":0","\"amount\":0"),id),"missing price rejected");
      Assert(!Models.ApiFree(Data.Pack(new {data=new[]{free,free}}),id),"ambiguous price rejected");
      var chat=Data.Pack(new {choices=new[]{new {finish_reason="stop",message=new {content=Data.Pack(new{answer="3",why="3x = 21"})}}}});
      Assert(Models.FromChat(chat,id,new[]{q})[0].answer=="3","direct chat roundtrip");
      if(args.Contains("--api"))Assert(Models.CheckApi(id,CancellationToken.None),"live catalog publicly lists a zero price");
      if(args.Contains("--catalog")||args.Contains("--online")){
        var result=Models.Ask(id,q,CancellationToken.None,!args.Contains("--online"));
        Console.WriteLine(id+" "+(result.answer??result.error));
        if(!args.Contains("--online"))Assert(result.answer=="free","catalog check");
      }
    }
    Assert(Models.Consensus(d)=="3","consensus");
    var lines=new[]{new{n=2,answer="2",why="Второй"},new{n=1,answer="3",why="Первый"}};
    Func<object,string> wrap=rows=>Data.Pack(new {type="text",part=new {text=Data.Pack(rows)}});
    var pair=new[]{q,q};
    var answers=Models.ParseGroup(wrap(lines),Models.Hy,pair);
    Assert(answers[0].answer=="3"&&answers[1].answer=="2","group order");
    var omitted=Models.ParseGroup(wrap(lines.Take(1).ToArray()),Models.Mimo,pair);
    Assert(omitted[0].error=="unclear"&&omitted[1].answer=="2","missing answer");
    bool dup=false;
    try{Models.ParseGroup(wrap(new[]{lines[0],lines[0]}),Models.Mimo,pair);}catch(System.IO.InvalidDataException){dup=true;}
    Assert(dup,"duplicate question numbers rejected");
    bool refused=false;
    try{Models.Validate(new Question{body="https://school.mos.ru/homework?token=example"});}catch(System.IO.InvalidDataException){refused=true;}
    Assert(refused,"block pasted links");
    Assert(!Data.Link.IsMatch(Data.Home+"/123_normal?active_tab=homework&sidebar=homeworks_456&token=example"),"no secret query data");
    bool hit=false;
    try{Models.Parse(Data.Pack(new {type="error",error="Free usage limit reached"}),Models.Hy,q);}catch(ApplicationException ex){hit=ex.Message=="limit";}
    Assert(hit,"quota classified");
    d.answers[1].answer="2";Assert(Models.Consensus(d)=="","disagreement");
    Assert(!Models.Approved("auto")&&!Models.Approved("deepseek-v4.1-flash-free")&&!Models.Approved("mimo-v2.6-flash")&&!Models.Approved("gemini"),"model restriction");
    Console.WriteLine("OK "+n);
  }
  static void CheckPreferences(){
    Assert(!new Cache().prepare&&new Cache().provider=="disabled","fresh installs do not send homework");
    var before=Data.Restore("{\"prepare\":true,\"theme\":\"forest\"}");
    Assert(before.provider=="free"&&before.prepare&&before.theme=="forest","old profiles retain opted-in free preparation");
    Assert(!Data.Restore("{\"prepare\":true,\"provider\":\"disabled\"}").prepare,"explicit opt-out");
    Assert(!Data.Restore("{\"prepare\":true,\"provider\":\"key\"}").prepare,"no AI without a configured key");
    Assert(!Models.KeyValid("short")&&!Models.KeyValid(new string('x',28)+"\r\n")&&Models.KeyValid(new string('x',32)),"API key validation");
    Assert(Models.Selected("both").SequenceEqual(new[]{Models.Mimo,Models.Hy})&&Models.Selected("hy").Single()==Models.Hy&&Models.Selected("mimo").Single()==Models.Mimo,"choices");
    var a=new Alerts{reminder=true};
    var day=new DateTime(2030,3,7);
    Assert(a.Muted(day.AddHours(22))&&a.Muted(day.AddHours(7))&&!a.Muted(day.AddHours(8)),"quiet hours cross midnight");
    Assert(!a.Due(day.AddHours(15),"")&&a.Due(day.AddHours(16),"")&&!a.Due(day.AddHours(17),"2030-03-07"),"daily reminder once");
    a.quietFrom="09:00";a.quietTo="15:15";
    Assert(a.Muted(day.AddHours(10))&&!a.Muted(day.AddHours(15).AddMinutes(15)),"daytime quiet hours");
    a.quietFrom=a.quietTo;
    Assert(!a.Muted(day.AddHours(15))&&Alerts.Time("00:00")&&!Alerts.Time("24:00")&&!Alerts.Time("00:60"),"valid time boundaries");
  }
  static void CheckBackup(){
    string price="| GLM-4.7-Flash | Free | Free | Free | Free |";
    string vision="> | glm-4.6v-flash | Free | Free | Free | Free |";
    Assert(Models.ZaiFree(price+"\r\n"+vision,Models.ZaiText)&&Models.ZaiFree(vision,Models.ZaiVision),"verified text and vision pricing");
    Assert(!Models.ZaiFree(price+"\n"+price,Models.ZaiText)&&!Models.ZaiFree(price.Replace("Flash","FlashX"),Models.ZaiText),"unknown and duplicate price rows");
    Assert(!Models.ZaiFree(price.Replace("Free","$0.1"),Models.ZaiText)&&!Models.ZaiFree(price+" Free |",Models.ZaiText)&&!Models.ZaiFree(price,Models.Mimo),"price table fails closed");
    Assert(!Models.Approved(Models.ZaiText)&&!Models.ZaiModel(Models.Hy)&&Models.ZaiFor(new Question{image="image"})==Models.ZaiVision&&Models.ZaiFor(new Question())==Models.ZaiText,"distinct providers");
    var q=new Question{mode="one",body="2 + 2",options=new List<string>{"3","4"}};
    var answer=Data.Pack(new {model=Models.ZaiText,choices=new[]{new {finish_reason="stop",message=new {content="{\"answer\":\"2\",\"why\":\"OK\"}"}}}});
    var single=Models.FromChat(answer,Models.ZaiText,new[]{q});
    var d=new Draft{question=q,answers=single};
    Assert(single.Count==1&&Models.Display(d)=="Вариант 2 — 4"&&Models.Consensus(d)=="","single result visible but never auto-filled");
    d.pending=true;Assert(Models.Display(d)==""&&Models.Consensus(d)=="","do not show incomplete review");
    d.pending=false;d.answers.Add(new Answer{model=Models.Hy,answer="2"});
    Assert(Models.Display(d)==""&&Models.Consensus(d)=="","a backup cannot pose as the second model");
    bool rejected=false;
    try{Models.FromChat(answer,Models.ZaiVision,new[]{q});}catch(InvalidDataException){rejected=true;}
    Assert(rejected,"verify model name returned by Z.ai");
    var cache=new Cache{provider="free",prepare=true,zaiBackup=true,zaiKey=new string('t',26),zaiAttempts=2,ocAttempts=1,zaiCooldown=DateTime.UtcNow.AddMinutes(2)};
    var restored=Data.Restore(Data.Pack(cache));
    Assert(restored.zaiBackup&&restored.zaiAttempts==2&&restored.ocAttempts==1&&restored.zaiCooldown>DateTime.UtcNow&&restored.cooldown<DateTime.UtcNow,"independent service clocks");
    cache.zaiKey="";cache.provider="zai";restored=Data.Restore(Data.Pack(cache));
    Assert(!restored.prepare&&!restored.zaiBackup,"no provider actions without key");
  }
  static void CheckBookTimeout(){
    int calls=0;
    var data=Books.RetryRead(()=>{
      if(++calls==1)throw new WebException("test",WebExceptionStatus.Timeout);
      return Task.FromResult(new byte[]{1});
    },CancellationToken.None).GetAwaiter().GetResult();
    Assert(calls==2&&data[0]==1,"one retry after a book timeout");
    foreach(var status in new[]{WebExceptionStatus.Timeout,WebExceptionStatus.ProtocolError,WebExceptionStatus.TrustFailure}){
      calls=0;
      try{
        Books.RetryRead(()=>{calls++;throw new WebException("test",status);},CancellationToken.None).GetAwaiter().GetResult();
        throw new Exception("failure should be reported");
      }catch(WebException e){Assert(e.Status==status&&calls==(status==WebExceptionStatus.Timeout?2:1),"bounded read attempts");}
    }
    using(var stop=new CancellationTokenSource()){
      calls=0;
      try{
        Books.RetryRead(()=>{calls++;stop.Cancel();throw new WebException("test",WebExceptionStatus.RequestCanceled);},stop.Token).GetAwaiter().GetResult();
        throw new Exception("retry after cancellation");
      }catch(OperationCanceledException){Assert(calls==1,"cancel stops retry");}
    }
  }
  static void CheckPages(){
    var before=Books.Parse("Стр 24 №81б стр25 №83","math");
    Assert(before.problem==""&&before.sections.Count==2&&before.numbers.SequenceEqual(new[]{81,83}),"page lists remain separate");
    Assert(before.Reference()=="стр. 24 № 81б, стр. 25 № 83","subpart and its page");
    var after=Books.Parse("№81(б) (стр. 24), №83 (с. 25)","math");
    Assert(after.problem==""&&after.Reference()==before.Reference(),"trailing page references");
    var ranges=Books.Parse("с. 24 № 81б, 82; стр. 25 № 83–85","math");
    Assert(ranges.problem==""&&ranges.Reference()=="стр. 24 № 81б, 82, стр. 25 № 83, 84, 85","ranges on a second page");
    var history=Books.Parse("стр. 31 вопросы 1, 2, стр. 32 вопрос 1","b355");
    Assert(history.problem==""&&history.sections.Count==2&&history.sections[1].numbers.Single()==1,"repeated numbering on different pages");
    var mixed=Books.Parse("Стр. 24 № 81 устно, стр. 25 № 83 письменно","math");
    Assert(mixed.problem==""&&mixed.Reference()=="стр. 25 № 83","only written page");
    foreach(var task in new[]{"стр. 24 № 1–7 стр. 25 № 8, 9","Стр. 24 № 1 стр. 25","стр. 0 № 7",
        "Стр. 24 № 1 стр. 25 № 2 из сборника","№ 1 стр. 24 № 2 стр. 25 № 3","стр. 24 № 1, стр. 25 № 2 Мерзляк"}){
      Assert(Books.Parse(task,"math").problem!="","reject incomplete, ambiguous or mismatched pages");
    }
    var shelf=Bookshelf.Validate(new Bookshelf{grade=8,picks=new List<BookPick>{new BookPick{subject="Алгебра",code="math"}}});
    string query=shelf.Query(new Note{subject="Алгебра",task="Решить стр 24 №81б стр25 №83, записать в тетрадь"});
    Assert(query.EndsWith(before.Reference())&&!query.Contains("записать"),"search includes each page, excludes comments");
    Assert(Books.Parse("Выполнить № 9(в) на стр. 40","math").Reference()=="стр. 40 № 9в","bracketed subpart");
    Assert(Books.Parse("№ 9(а, в), 10б, г, 12","math").Reference()=="№ 9(а, в), 10(б, г), 12","several selected subparts");
    Assert(Books.Parse("Стр 24 № 81 и 82 в тетрадь","math").Reference()=="стр. 24 № 81, 82","preposition is not a subpart");
  }
  static void CheckShelf(){
    var algebra=new BookPick{subject="Алгебра",code="b154",author="ignored"};
    var world=new BookPick{subject="Всеобщая история",code="b356"};
    var local=new BookPick{subject="История России",code="b355"};
    var practice=new BookPick{subject="Практикум по математике",code="math"};
    var other=new BookPick{subject="Физика",author="Автор примера",year="2025"};
    var raw=new Bookshelf{grade=8,review=true,practice=true,picks=new List<BookPick>{algebra,world,local,other}};
    var s=Bookshelf.Validate(raw);
    Assert(s.configured&&s.review&&s.picks.First().author.Contains("Мерзляк")&&s.Code("Практикум по математике","9")=="b154","practice follows chosen algebra book");
    Assert(s.Code("История","Стр. 19")==""&&s.Code("История","История России. Стр. 19")=="b355"&&s.Code("История","Всеобщая история. Стр. 19")=="b356","avoid ambiguous history");
    Assert(s.Query(new Note{subject="Физика",task="Стр. 44 № 8, запишите вывод"} )=="Физика 8 класс Автор примера учебник 2025 стр. 44 № 8","custom author, no question text in search");
    Assert(s.Query(new Note{subject="Физика",task="№ 8 https://example.invalid"})=="","private query excluded");
    raw.picks.Add(practice);s=Bookshelf.Validate(raw);
    Assert(!s.practice&&s.Code("Практикум по математике","9")=="math"&&s.Code("Алгебра","9")=="b154","different practice edition");
    raw.grade=9;Assert(Bookshelf.Validate(raw)==null,"no other grade");
    raw.grade=8;raw.picks.Add(algebra);Assert(Bookshelf.Validate(raw)==null,"no duplicate courses");
    raw.picks.RemoveAt(raw.picks.Count-1);other.author="https://example.invalid";
    Assert(Bookshelf.Validate(raw)==null,"no website in custom book");
    Assert(Books.Parse("№ 26, Мерзляк","b154").problem==""&&Books.Parse("№ 26, Мерзляк","math").problem!="","conflicting authors");
    Assert(Books.Parse("Рабочая тетрадь № 7","math").problem!=""&&Books.Parse("Вопросы для повторения № 3","geo").problem!="","workbook and revision questions are different");
    Assert(!Notes.NeedsMaterial("Выписать из текста упр. 71 два слова")&&Notes.NeedsMaterial("Выписать из текста два слова")&&Notes.NeedsMaterial("Упр. 71 во вложении"),"known exercise with a source");
    var n=new Note{subject="Алгебра",book="math",task="№ 45",state="waiting",queued=true,condition="before",diagram="old"};
    n.links.Add(new SourceLink{url="https://budu5.com/gdztask/view/123"});
    s.Bind(n);
    Assert(n.book=="b154"&&n.condition==""&&!n.queued&&n.links.Count==0&&n.diagram==""&&n.state=="new","queued conditions cleared on change");
    n.answer="Верное решение";n.state="ready";n.book="math";
    n.links.Add(new SourceLink{url="https://budu5.com/gdztask/view/123"});
    s.Bind(n);Assert(n.answer!=""&&n.bookOrigin=="math"&&n.book=="b154","preserve completed answers and flag old book");
    var old=Data.Restore("{\"notes\":[{\"book\":\"math\"},{\"book\":\"math\"},{\"book\":\"ru\"}]}");
    Assert(!old.shelf.configured&&old.shelf.picks.Count==2,"review previous suggestions only once");
    var card=new Card{subject="Алгебра",date="8 сентября",task="Упр. 28",url=Data.Home+"/42_normal?active_tab=homework&sidebar=homeworks_42"};
    var date=new DateTime(2030,9,7);
    var saved=Notes.FromCard(card,date);saved.state="ready";saved.answer="Запись";
    var library=new Agenda{notes=new List<Note>{saved}};
    Assert(Notes.Merge(new List<Note>(),new[]{card},library,false,date,s).Single().answer=="","reject saved answer from wrong book");
    saved.book="b154";
    Assert(Notes.Merge(new List<Note>(),new[]{card},library,false,date,s).Single().answer=="Запись","reuse an exact match");
    var lesson=new Note{book="math",subject="Алгебра",task="№ 11",state="ready",answer="Цитата",links=new List<SourceLink>{new SourceLink{url="https://ru.wikisource.org/wiki/Текст"}}};
    s.Bind(lesson);Assert(lesson.bookOrigin=="","literature independent from textbook");
  }
  static void CheckNotes(string[] args){
    VerifyDiagrams();
    var match="Выпишите из текста А. С. Пушкина «Пиковая дама» 4 коротких предложения.";
    Assert(Literature.Identify(match)=="Пиковая дама"&&Literature.WantsQuotes(match)&&Literature.Amount(match)==4,"requested work and number");
    Assert(Notes.Caption(match).Contains("Пушкина"),"initials kept");
    Assert(Literature.Amount("Найти три цитаты о герое")==3,"number word");
    var ex=new Passage {target=2,candidates=new List<string>{"Один.","Два.","Три."}};
    Assert(ex.Verbatim("3,1")=="1. Три.\n2. Один.","verbatim quotes by index");
    Assert(ex.Verbatim("2,2")==""&&ex.Verbatim("4,1")==""&&ex.Verbatim("1")==""&&ex.Verbatim("Ответ")==""&&ex.Verbatim(null)=="","invalid selections");
    if(args.Contains("--read")){
      try{
        string url=Literature.Url("Шинель_(Гоголь)/СС_1967_(СО)");
        string text=Books.Get(url,CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine("Fetched "+text.Length+" chars. Found "+Literature.Extract(text,"Шинель").Count+" passages.");
      }catch(Exception fault){Console.WriteLine(fault.GetBaseException().ToString());}
      foreach(string name in new[]{"Шинель","Ревизор, действие 1","Капитанская дочка","Мцыри","После бала","Бедная Лиза","Пиковая дама","Смерть чиновника","Капитанская дочка, глава 2"}){
        var book=Literature.Read("Выписать 3 предложения. "+name,CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine(name+" "+book.candidates.Count+" "+book.problem+" links="+book.links.Count);
      }
    }
    foreach(var task in new[]{"Готовимся к письменной работе. Решаем ЦДЗ","Подготовиться к написанию изложения","Выполнить ЦДЗ, если есть тех сложности, то решить на листочке","Знать признаки подлежащего, повторить записи в тетради","§ 12 вопросы 1, 2 устно","Посмотреть видео","Повторить признаки частей речи","ЦДЗ, словарный диктант","Письменно не нужно","Выучить § 13","Прочитать текст, отвечать устно","Не задано"}){
      Assert(!Notes.Written("Русский язык",task),"oral: "+task);
    }
    foreach(var task in new[]{"Выполнить задание, записанное в тетради","Д/з записано в тетради!","Задание в тетради","Сделать то, что записано в тетради","Выполните задания, которые мы записали в тетради в классе."})
      Assert(!Notes.Written("Русский язык",task),"notebook hint: "+task);
    foreach(var task in new[]{"Стр 24 номера 81 и 82","98","Параграф 12 вопросы 1,3 устно. Вопрос 2 письменно","Выписать 5 предложений","Составить и записать 5 предложений с ПГС","Составить схему по файлу.","Выполнить задание в тетради № 33","Задание в тетради. Написать три предложения.","Упр. 252","№134, 135","Заполните таблицу","Составьте план","Списать текст. Посмотреть видео"}){
      Assert(Notes.Written("Алгебра",task),"written: "+task);
    }
    var card=new Card{subject="Алгебра",date="27 декабря",url=Data.Home+"/456_normal?active_tab=homework&sidebar=homeworks_456",task="Решить пример 4 + 8"};
    var now=new DateTime(2030,12,26);
    var geography=new Card{subject="География",date="27 декабря",url=card.url,task="Посмотреть видео. Сделать дневник погоды."};
    var weather=Notes.FromCard(geography,now);
    Assert(weather!=null&&weather.due=="2030-12-27"&&weather.summary=="Сделать дневник погоды.","weather diary appears under written geography");
    Assert(Notes.Written("География","Начните вести «дневник наблюдений за погодой»."),"weather observations count as written work");
    Assert(!Notes.Written("География","Посмотреть видео «Как сделать дневник погоды»."),"weather diary video is not written work");
    Assert(!Notes.Written("География","Не нужно делать дневник погоды."),"skip cancelled weather diary");
    var final=Notes.FromCard(card,now);
    final.state="ready";final.answer="4 + 8 = 12";
    var seeds=new Agenda{notes=new List<Note>{final}};
    var waiting=Notes.FromCard(card,now);
    waiting.queued=waiting.done=true;waiting.state="waiting";waiting.reason="quota";
    var cache=new Cache{imported=true,notes=new List<Note>{waiting}};
    Notes.Restore(cache,seeds);
    var restored=cache.notes.Single();
    Assert(restored.answer==final.answer&&restored.done&&!restored.queued&&restored.reason==""&&!restored.stale,"fill waiting, preserve local mark");
    Assert(waiting.answer==""&&seeds.notes[0].stale&&!seeds.notes[0].done,"no aliasing");
    foreach(var state in new[]{"own","stopped","waiting","draft","new"}){
      var local=Notes.FromCard(card,now);local.state=state;
      if(state=="own"||state=="draft")local.answer="Свой ответ";
      if(state=="waiting")local.requested=true;
      if(state=="new")local.supplement="Уточнение";
      cache.notes[0]=local;
      Notes.Restore(cache,seeds);
      Assert(Object.ReferenceEquals(local,cache.notes.Single()),"preserve "+state);
    }
    card.subject="Геометрия";
    Assert(Notes.Merge(cache.notes,new[]{card},seeds,false,now).Single().answer=="","changed subject invalidates prepared entry");
    Assert(Books.Identify("Практикум по математике")=="math","course book");
    Assert(Books.Identify("Естественно-научный практикум")=="","not math");
    var spec=Books.Parse("Стр 24 номера 81 и 82","math");
    Assert(spec.page==24&&spec.numbers.SequenceEqual(new int[]{81,82}),"numbers with page");
    var g=Books.Parse("Параграф 12 вопросы 1,3 устно. Вопрос 2 письменно","earth");
    Assert(g.paragraph==12&&g.numbers.SequenceEqual(new int[]{2}),"written question only");
    Assert(Books.Parse("Упр. 110-112 и 114","ru").numbers.SequenceEqual(new[]{110,111,112,114}),"number range");
    Assert(Books.Parse("Стр. 108, № 211, 213","math").numbers.SequenceEqual(new[]{211,213}),"numbers");
    Assert(!Books.Parse("Составить и записать 5 предложений","ru").Any,"not textbook number");
    Assert(Books.Parse("98","math").numbers.Single()==98,"plain number");
    Assert(!Books.ApprovedUrl("https://budu5.com/gdztask/view/1?auth=123")&&!Books.ApprovedUrl("file:///C:/"),"source restrictions");
    Assert(Notes.Private("контакты test@example.com")&&!Notes.Private("Выписать 5 примеров из рассказа"),"private text");
    var w=new Question{mode="written",body="Решить пример"};
    Models.Validate(w);
    Assert(Models.Same(w,"1. x = 1\n2. x = 2").Contains("\n"),"retains linebreaks");
    if(args.Contains("--books")){
      foreach(var req in new[]{"math|№ 98","geo|№ 400","geo|№ 401","ru|Упр. 120","earth|Параграф 12 вопросы 1,3 устно. Вопрос 2 письменно"}){
        var k=req.Split('|');var lookup=Books.Lookup(k[0],Books.Parse(k[1],k[0]),CancellationToken.None).GetAwaiter().GetResult();
        Console.WriteLine(k[0]+" "+k[1]+" "+lookup.problem+" chars="+lookup.text.Length+" picture="+lookup.diagram.Length+" refs="+String.Join(", ",lookup.links.Select(x=>x.url)));
        Assert(lookup.problem==""&&lookup.text.Length>10&&lookup.links.Count>=1,"exercise from "+req);
        Assert((lookup.diagram.Length>22)==lookup.text.Contains("[Фрагмент А]")&&!lookup.text.Contains("Подсказка"),"correct image scope "+req);
      }
    }
  }
  static void VerifyDiagrams(){
    string path="/files/panelimage/1/2000/0/2430.jpg",domain="https://budu5.com";
    Assert(Diagrams.Allowed(domain+path)&&!Diagrams.Allowed(domain+path+"?x=5")&&!Diagrams.Allowed("https://other.invalid"+path)&&!Diagrams.Allowed(domain+path+".svg"),"only public textbook figures");
    string image="<img class=\"w-response\" src=\""+path+"\"/>";
    var demo="<h1>Алгебра 8 класс. Макарычев, Миндюк</h1><a href=\"/gdz/view/322\">Книга</a>№81 учебника 2023-2026 (стр. 24):</b><div data-audit-panel-participants=\"abc\">Выберите точку (рис. 16)."+image+image+"</div><hr class=\"edition-element\"><h3>Ответ</h3>";
    var refs=new List<string>();
    var book=Books.All.Single(x=>x.code=="math");
    Assert(Books.Exercise(book,demo,81,79,0,refs)==""&&refs.Count==0,"wrong page blocks diagrams");
    Assert(Books.Exercise(book,demo.Replace(path,"//example.invalid/a.png"),81,24,0,refs)==""&&refs.Count==0,"skip untrusted figure");
    Assert(Books.Exercise(book,demo.Replace(image,""),81,24,0,refs)==""&&refs.Count==0,"require a referenced figure");
    var t=Books.Exercise(book,demo,81,24,0,refs);
    Assert(refs.Count==1&&refs[0]==domain+path&&t.Contains("[Фрагмент А]")&&!t.Contains("Ответ"),"one request for repeated symbol");
    using(var p=new System.Drawing.Bitmap(15,9))using(var stream=new MemoryStream()){
      p.Save(stream,System.Drawing.Imaging.ImageFormat.Png);
      var first=stream.ToArray();stream.SetLength(0);
      p.Save(stream,System.Drawing.Imaging.ImageFormat.Jpeg);
      var second=stream.ToArray();
      Assert(Diagrams.Bundle(new List<byte[]>{first,second}).StartsWith("data:image/png;base64,"),"PNG and JPEG in one upload");
      first[16]=1;bool rejected=false;
      try{Diagrams.Bundle(new List<byte[]>{first});}catch(InvalidDataException){rejected=true;}
      Assert(rejected,"oversized PNG refused before decoding");
    }
  }
}
