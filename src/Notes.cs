using System;
using System.IO;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Linq;

namespace Cdz {
  public class SourceLink {
    public string title="", url="";
  }

  public class Note {
    public string id="", subject="", due="", task="", summary="", url="";
    // The local check mark never changes anything in the diary.
    public bool done, stale, manual, queued, requested;
    public bool transferred;
    public string answer="", why="", source="", extra="", condition="", state="new", reason="", model="";
    public List<SourceLink> links=new List<SourceLink>();
    public string supplement="", picture="", diagram="";
    public bool maySend;
    public string book="",bookOrigin="",mark="";
  }

  public class Agenda {
    public string captured="";
    public List<string> days=new List<string>();
    public List<Note> notes=new List<Note>();
    public List<Item> items=new List<Item>();
  }

  public static class Notes {
    const RegexOptions I=RegexOptions.IgnoreCase;
    static readonly Regex WeatherDiary=new Regex(
      @"(?:^|[.!?;]\s*)(?:сдела(?:ть|йте)|вести|ведите|завести|заведите|состав(?:ить|ьте)|(?:начать|начните)\s+вести)\s+[«""„“]?\s*дневник\s+(?:погоды|наблюдений\s+за\s+погодой)\b");
    public static string Clean(string s){return Regex.Replace((s??"").Trim(),@"\s+"," ");}
    static string Normal(string text){
      return Regex.Replace(Clean(text).ToLowerInvariant().Replace('ё','е'),@"[\s«»„“”""'.,!]+"," ").Trim();
    }
    public static string Id(string url,string date,string task) {
      return Data.Key(url+"|"+date+"|"+Normal(task));
    }
    public static bool IsMath(string subject){
      return Regex.IsMatch(subject,@"математик|геометри|алгебр|статистик|вероятност",I);
    }
    // The card itself may still contain a test. Ignore only empty notebook references.
    static bool NotebookOnly(string task){
      if(!task.Contains("тетрад"))return false;
      var t=Clean(Regex.Replace(task,@"[.,!?:;…«»""()–—-]+"," "));
      return Regex.IsMatch(t,@"^(?:(?:выполнить|выполните|выполни|сделать|сделайте|решить|решите|см|смотреть|смотри(?:те)?|повторить|доделать|доделайте)\s+)?(?:(?:все\s+)?(?:домашн(?:ее|ие)\s+)?(?:задани[ея]|дз|д/з|упражнени[ея]|пример[ы]?|номера?|задач[уиа])\s+)?(?:(?:то\s+)?(?:котор[а-я]+|что)\s+)?(?:(?:мы\s+)?(?:записа[а-я]+|задал[аи]?|даны?|данн[а-я]+|отмечен[а-я]+|указан[а-я]+|смотр[а-я]+|см)\s+)?(?:в|из|по)\s+(?:рабочей\s+)?тетрад[ьи](?:\s+в классе)?$");
    }
    public static bool Written(string subject,string text) {
      var t=Clean(text).ToLowerInvariant().Replace('ё','е');
      if(String.IsNullOrEmpty(t)||NotebookOnly(t)||Regex.IsMatch(t,@"^(?:нет|не задано|без (?:д/з|дз)|не задавалось)[\s.!]*$"))return false;
      t=Regex.Replace(t,@"(?:не надо|не нужно|не требуется|необязательно)\s+(?:выполнять\s+)?(?:письменно|записывать|писать)|(?:письменно|записывать|писать)\s+(?:не надо|не нужно|не требуется|необязательно)","");
      t=Regex.Replace(t,@"(?:при (?:наличии )?(?:тех\w* )?(?:трудностях|проблемах)|если (?:есть )?(?:тех\w* )?(?:сложности|проблемы|не получается|не открыва\w*)).*$","");
      if(WeatherDiary.IsMatch(t)||Literature.WantsQuotes(t))return true;
      if(Regex.IsMatch(t,@"\b(?:составьте|выполните|сделайте|решите|решить|напиши|подготовьте|подберите|расставить|подчеркнуть|расставьте|подчеркните|вычислить|вычислите|найдите)\s+(?!цдз|тест|задание онлайн|работу в мэш|устно)(?:в тетради |письменно )?(?:(?:\d+|кратк[а-я]+|письменн[а-я]+)\s+)?(?:предложени\w*|разбор\w*|задани\w*|задач\w*|упражнени\w*|уравнени\w*|пример\w*|схем\w*|таблиц\w*|цитат\w*|текст\w*|знаки|подлежащ\w*|сказуем\w*|грамматическ\w*|математическ\w*|значени\w*|корни)\b")&&!t.Contains("устно"))return true;
      if(Regex.IsMatch(t,@"\b(?:письменно|письменн(?:ый|ые|ого|ых)\s+(?:ответ|упражнен|задан)|выпис\w*|записать|запишите|переписать|перепишите|списать|спишите|напи(?:сать|шите)|сочинить|построить|постройте|заполнить|заполните|начертить|начертите|зарисовать|нарисовать|сделать\s+записи|законспектировать|состав(?:ить|ьте)\s+(?:и записать\s+)?(?:\d+\s+)?(?:таблиц\w*|схем\w*|план\w*|предложени\w*|уравнени\w*|конспект|диалог\w*|текст\w*|кроссворд\w*)|подготовить\s+(?:реферат|эссе|презентаци\w*)|оформить|выполнить\s+(?:задание|упражнение|анализ|разбор|практическую|проект|лабораторную)|разобр(?:ать|ать по составу)|перевести\s+текст|сделать\s+(?:упр\w*|таблиц\w*|конспект|разбор))\b"))return true;
      if(Regex.IsMatch(t,@"устно|наизусть")&&!Regex.IsMatch(t,@"(?:№|упр|номер\w*|задач\w*)\s*\.?\s*\d+[^.;]*в тетрад"))return false;
      if(Regex.IsMatch(t,@"(?:^|[\s,;])(?:упр(?:ажн(?:ение|ения|ений)?)?\.?|номер(?:а|ов)?|задач[иауы]?|примеры?|задани[еяй]|решить|решите|ex(?:ercise)?\.?|№)\s*(?:№\s*)?\d")&&!Regex.IsMatch(t,@"^(?:прочита\w*|повтори\w*|просмотр\w*|посмотр\w*|выучи\w*)\s+(?:задание|задач\w*|видео|пример\w*|упражнение|№)"))return true;
      if(Regex.IsMatch(t,@"в (?:рабочей |рабочую )?тетрад[ьи]|(?:р\.?\s?т\.?|рабочая тетрадь)\s+(?:с(?:тр)?\.?\s*)?\d")&&!Regex.IsMatch(t,@"записи в тетради|(?:повтори|учи|выучи|изучи|чита|см\.|посмотри)\w*\s+.*тетрад"))return true;
      if(IsMath(subject)&&Regex.IsMatch(t,@"^(?:(?:ст\.?|с\.|стр(?:аница)?\.?)\s*\d{1,3}\s*[,.;\-]?\s*)?(?:№\s*)?\d{1,4}[-–—,.()а-я№\s\d]*[.!]?$")&&!Regex.IsMatch(t,@"цдз|видео|повтор|учить|параграф"))return true;
      return false;
    }

    public static string Caption(string task){
      string s=Clean(task);
      var pieces=Regex.Split(s,@"(?<!\b[А-ЯЁ]\.)(?<=[.!?])\s+(?=[А-ЯЁ])");
      if(pieces.Length>1){
        string written=String.Join(" ",pieces.Where(p=>Written("",p)));
        if(written.Length>3) {
          var para=Regex.Match(s,@"(?:параграф|§)\s*(\d{1,3})",I);
          if(para.Success&&!written.Contains(para.Value))written="§ "+para.Groups[1].Value+" · "+written;
          s=written;
        }
      }
      if(Regex.IsMatch(s,@"^\d+$"))s="№ "+s;
      return s.Length<=105?s:s.Substring(0,102).TrimEnd()+"…";
    }
    public static Note FromCard(Card c,DateTime today){
      if(c==null||c.url==null||!Data.Link.IsMatch(c.url)||String.IsNullOrEmpty(c.subject)||!Written(c.subject,c.task))return null;
      var day=Data.Due(c.date,today);if(day==DateTime.MinValue)return null;
      var date=day.ToString("yyyy-MM-dd");
      var note=new Note {id=Id(c.url,date,c.task),url=c.url,due=date,subject=c.subject,task=Clean(c.task),summary=Caption(c.task),done=c.done,book=Books.Identify(c.subject)};
      return note;
    }
    public static Agenda Library(){
      try{
        if(File.Exists(Data.StudyFile))return Data.Decrypt<Agenda>(Data.StudyFile);
      }catch{}
      return new Agenda();
    }
    static Note Prepared(Agenda library,Note current,Bookshelf shelf=null){
      if(shelf!=null)shelf.Bind(current);
      if(current.manual||current.requested||current.maySend||!String.IsNullOrEmpty(current.picture)||!String.IsNullOrEmpty(current.supplement))return current;
      bool addDiagram=current.state=="ready"&&String.IsNullOrEmpty(current.condition)&&String.IsNullOrEmpty(current.diagram);
      if(!addDiagram&&(!String.IsNullOrEmpty(current.answer)||!(current.state=="new"||current.state=="waiting"||current.state=="needs")))return current;
      var saved=library.notes.Find(n=>n.id==current.id&&n.url==current.url&&n.due==current.due&&n.subject==current.subject&&
        n.state=="ready"&&!String.IsNullOrWhiteSpace(n.answer)&&!n.manual);
      if(saved==null)return current;
      if(shelf!=null&&shelf.configured&&current.book!=saved.book&&
        (Books.Parse(current.task,current.book).Any||Bookshelf.Sourced(saved)))return current;
      if(addDiagram){
        if(current.answer==saved.answer&&!String.IsNullOrEmpty(saved.diagram)&&!String.IsNullOrEmpty(saved.condition)&&
           current.links.Select(x=>x.url).SequenceEqual(saved.links.Select(x=>x.url))){
          current.condition=saved.condition;current.diagram=saved.diagram;
        }
        return current;
      }
      var merged=Data.Read<Note>(Data.Pack(saved));
      merged.task=current.task;merged.stale=current.stale;merged.done=current.done;
      merged.requested=merged.queued=merged.maySend=false;
      merged.picture=merged.supplement=merged.reason="";
      if(shelf!=null)shelf.Bind(merged);
      return merged;
    }
    public static void Restore(Cache data,Agenda library){
      foreach(var row in library.notes){
        row.id=Id(row.url,row.due,row.task);
        if(String.IsNullOrEmpty(row.book))row.book=Books.Identify(row.subject);
        row.stale=true;
      }
      if(!data.imported&&library.notes.Count+library.items.Count>0){
        foreach(var n in library.notes){
          if(!Data.Link.IsMatch(n.url)||!Written(n.subject,n.task)||data.notes.Any(x=>x.url==n.url))continue;
          data.notes.Add(Data.Read<Note>(Data.Pack(n)));
        }
        if(String.IsNullOrEmpty(data.lastGood)){
          foreach(var i in library.items){
            if(!Data.Link.IsMatch(i.url)||!Data.IsTest(i.kind)||data.items.Any(x=>x.url==i.url&&x.title==i.title))continue;
            i.stale=true;i.id=Data.Key(i.url+"|"+i.index+"|"+i.title);data.items.Add(i);
          }
          data.days=library.days;
          if(String.IsNullOrEmpty(data.lastCheck))data.lastCheck=library.captured;
        }
        data.imported=true;
      }
      data.notes.RemoveAll(x=>!x.manual&&!x.requested&&!x.maySend&&String.IsNullOrEmpty(x.supplement)&&String.IsNullOrEmpty(x.picture)&&
        String.IsNullOrEmpty(x.answer)&&NotebookOnly(Clean(x.task).ToLowerInvariant().Replace('ё','е')));
      for(int i=0;i<data.notes.Count;i++){
        var row=data.notes[i];
        if(row.state=="loading")row.state=row.queued?"waiting":"new";
        data.notes[i]=Prepared(library,row,data.shelf);
      }
    }
    public static List<Note> Merge(List<Note> previous,IEnumerable<Card> cards,Agenda library,bool partial,DateTime today,Bookshelf shelf=null) {
      var rows=new List<Note>();var present=new HashSet<string>();
      foreach(var c in cards) {
        present.Add(c.url);
        var row=FromCard(c,today);
        if(row==null)continue;
        var old=previous.Find(n=>n.id==row.id&&n.subject==row.subject);
        if(old==null){
          var local=previous.Find(n=>n.transferred&&n.manual&&n.due==row.due&&n.subject==row.subject&&n.task==row.task);
          if(local!=null){
            local.id=row.id;local.url=row.url;local.manual=false;old=local;
          }
        }
        if(old!=null) {old.stale=false;old.task=row.task;row=old;}
        rows.Add(Prepared(library,row,shelf));
      }
      foreach(var existing in previous){
        if(rows.Any(n=>n.id==existing.id))continue;
        var past=String.CompareOrdinal(existing.due,today.ToString("yyyy-MM-dd"))<0;
        if((existing.manual||past)&&String.CompareOrdinal(existing.due,today.AddDays(-14).ToString("yyyy-MM-dd"))>=0)rows.Add(existing);
        else if(partial&&!present.Contains(existing.url)&&!past){existing.stale=true;rows.Add(existing);}
      }
      return rows.OrderBy(x=>x.due).ThenBy(x=>x.subject).ToList();
    }

    public static bool NeedsMaterial(string t){
      if(Regex.IsMatch(t,@"записан\w*\s+в\s+тетрад|во?\s+вложени|прикрепл|по\s+(?:фото|картинк|образц)|\bфайл\w*|на лист(?:е|ке|очк\w*)|из (?:рабочей )?тетради|см\.\s*тетрад|из\s+произведени\w*|цитат\w*|(?:смотреть|посмотри\w*|после просмотра)\s+видео",I))return true;
      if(Regex.IsMatch(t,@"(?:упр(?:ажнени[яеи])?\.?|№|задани[яе]|задач[иауы]?)\s*№?\s*\d",I))return false;
      return Regex.IsMatch(t,@"по\s+рисунк|выпис\w*\s+из|по (?:данному|прочитанному|предложенному) тексту",I);
    }
    public static bool Private(string t){
      return Regex.IsMatch(t,@"(?:https?://|www\.|[\w.%-]+@|телефон|адрес|соцсети|фио|почт[ау]|телеграм|(?:учител|классн\w* руководител|преподавател)\w*\s*\:|[А-ЯЁ][а-яё]{2,}\s+[А-ЯЁ][а-яё]+(?:ович|евич|овна|евна)\b|\b\d{9,}\b|\b\d{1,2}\s*[А-ЯЁ]\s+класс)",RegexOptions.IgnoreCase);
    }
  }
}
