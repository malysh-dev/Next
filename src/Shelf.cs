using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Cdz {
  public class BookPick {
    public string subject="",author="",code="",year="2025–2026";
  }

  // This is a per-profile selection. Only trusted catalogue codes can enable a download.
  public class Bookshelf {
    public int grade=8;
    public bool configured,practice=true,review;
    public List<BookPick> picks=new List<BookPick>();
    const string Course="практикум по математике";
    static string Key(string input){return Notes.Clean(input).ToLowerInvariant().Replace('ё','е');}
    static bool Safe(string value,int length){
      return value.Length>=2&&value.Length<=length&&Regex.IsMatch(value,@"^[а-яА-ЯёЁa-zA-Z\d .,’'«»()№\-–—]+\z")&&
        Regex.IsMatch(value,@"[а-яА-ЯёЁa-zA-Z]{2}")&&!Regex.IsMatch(value,@"\d{5}|(?:[a-zа-яё]{2,}\.)+(?:ru|com|org|net|рф|io)\b",RegexOptions.IgnoreCase)&&!Notes.Private(value);
    }
    static bool MathBook(string key){return key=="математика"||key=="алгебра";}
    public static Bookshelf Validate(Bookshelf raw){
      if(raw==null||raw.grade<1||raw.grade>11||raw.picks==null||raw.picks.Count<1||raw.picks.Count>40)return null;
      var result=new Bookshelf{grade=raw.grade,configured=true,practice=raw.practice,review=raw.review};
      var seen=new HashSet<string>();
      foreach(var p in raw.picks){
        if(p==null)return null;
        var name=Notes.Clean(p.subject);
        var key=Key(name);
        if(!seen.Add(key)||!Safe(name,60))return null;
        var pick=new BookPick{subject=name,code=p.code??""};
        if(pick.code!=""){
          var b=Books.All.FirstOrDefault(x=>x.code==pick.code);
          if(b==null||b.grade>raw.grade||b.through<raw.grade||Key(b.subject)!=key&&!(key==Course&&MathBook(Key(b.subject))))return null;
          pick.subject=key==Course?"Практикум по математике":b.subject;
          pick.author=b.author;
        }else{
          pick.year=p.year;pick.author=Notes.Clean(p.author);
          if(!Safe(pick.author,100)||!Regex.IsMatch(pick.year??"",@"^(?:2025–2026|19[5-9]\d|20[0-2]\d)\z"))return null;
        }
        result.picks.Add(pick);
      }
      if(seen.Contains(Course)||!seen.Any(MathBook))result.practice=false;
      return result;
    }
    // Older builds stored the old catalogue code on each note. Offer those choices for confirmation once.
    public static Bookshelf Previous(IEnumerable<Note> notes){
      var s=new Bookshelf();
      foreach(var b in Books.All.Where(b=>b.grade<=8&&b.through>=8&&notes.Any(n=>n.book==b.code))){
        if(!s.picks.Any(p=>p.subject==b.subject))s.picks.Add(new BookPick{code=b.code,subject=b.subject,author=b.author});
      }
      return s;
    }
    public BookPick For(string subject,string task){
      string key=Key(subject);
      if(Regex.IsMatch(key,@"^практикум по математике\b"))key=Course;
      if(key==Course&&practice)key=picks.Any(x=>Key(x.subject)=="алгебра")?"алгебра":"математика";
      else if(Regex.IsMatch(key,@"^история(?:\s|$)")){
        var hint=key+" "+Key(task);
        bool world=Regex.IsMatch(hint,@"всеобщ|чубарьян|нового времени|средни[хе] век");
        bool local=Regex.IsMatch(hint,@"истори[ияю] россии|торкунов|отечественн[а-я]+ истори");
        if(local&&world)return null;
        if(world||local)key=world?"всеобщая история":"история россии";
        else{
          var options=picks.Where(x=>new[]{"история","всеобщая история","история россии"}.Contains(Key(x.subject))).ToList();
          return options.Count==1?options[0]:null;
        }
      }
      if(key=="иностранный (английский) язык")key="английский язык";
      var exact=picks.FirstOrDefault(x=>Key(x.subject)==key);
      if(exact!=null)return exact;
      var options2=picks.Where(x=>key.StartsWith(Key(x.subject)+" (")||key.StartsWith(Key(x.subject)+". ")||key.StartsWith(Key(x.subject)+" · ")).ToList();
      return options2.Count==1?options2[0]:null;
    }
    public string Code(string subject,string task){
      var pick=For(subject,task);
      return pick==null?"":pick.code;
    }
    public static bool Sourced(Note n){
      return n.links!=null&&n.links.Any(l=>l!=null&&
        Regex.IsMatch(l.url??"",@"^https://(?:budu5\.com|gdz\.top|www\.euroki\.org)/"));
    }
    public void Bind(Note n){
      if(!configured)return;
      var code=Code(n.subject,n.task);
      if(n.book==code)return;
      if(n.answer.Length>0){
        if(n.state!="own"&&Sourced(n)&&String.IsNullOrEmpty(n.bookOrigin))n.bookOrigin=n.book;
      }else if(!n.maySend&&!n.transferred&&n.state!="own"&&Books.Parse(n.task,code).Any){
        n.condition=n.diagram=n.source="";
        n.links.Clear();
        if(n.state=="needs"||n.state=="waiting"){
          n.reason="";
          n.state=n.requested?"waiting":"new";
          n.queued=n.requested;
        }
      }
      n.book=code;
    }
    public string Query(Note row){
      if(!configured||row==null||Notes.Private(row.task))return "";
      var b=For(row.subject,row.task);
      if(b==null)return "";
      var r=Books.Parse(row.task,b.code);
      if((r.page==0&&r.paragraph==0&&r.numbers.Count==0)||r.numbers.Count>8)return "";
      var book=Books.All.FirstOrDefault(x=>x.code==b.code);
      string name=book!=null?book.subject:b.subject;
      if(Key(name)==Course)name="Математика";
      return name+" "+grade+" класс "+b.author+" учебник "+b.year+(r.page>0?" стр. "+r.page:"")+
        (r.paragraph>0?" § "+r.paragraph:"")+(r.numbers.Count>0?" № "+String.Join(", ",r.numbers):"");
    }
  }
}
