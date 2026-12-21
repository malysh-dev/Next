using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Cdz {
  public class Card {
    public string url, date, subject, task="";
    public bool done;
    public int count;
  }
  public class Material {
    public string kind, title, status;
    public int index;
  }
  public class Snapshot {
    public string state;
    public List<Card> cards;
    public List<Material> materials;
    public int count, missing;
  }
  public class Item {
    public string id, subject, due, title, kind, url, status;
    public int index;
    public bool stale;
  }
  public class Question {
    public string body="", image="", mode="text", stamp="";
    public int number,grade=8;
    public bool quoteSelection;
    public List<string> options=new List<string>();
  }
  public class Answer {
    public string model, answer, why, error;
  }
  public class Draft {
    public Question question;
    public List<Answer> answers=new List<Answer>();
    public string key, label, created, group="";
    public bool pending;
  }
  public class Alerts {
    public bool newAlerts=true,solutionAlerts=true,reminder,quiet=true;
    public string remindAt="16:00",quietFrom="22:00",quietTo="08:00";
    public static bool Time(string value){
      return Regex.IsMatch(value??"", @"^(?:[01][0-9]|2[0-3]):[0-5][0-9]\z");
    }
    public bool Muted(DateTime moscow){
      if(!quiet||!Time(quietFrom)||!Time(quietTo)||quietFrom==quietTo)return false;
      string t=moscow.ToString("HH':'mm");
      bool after=String.CompareOrdinal(t,quietFrom)>=0, before=String.CompareOrdinal(t,quietTo)<0;
      return String.CompareOrdinal(quietFrom,quietTo)<0?after&&before:after||before;
    }
    public bool Due(DateTime moscow,string last){
      if(!reminder||!Time(remindAt)||last==moscow.ToString("yyyy-MM-dd")||Muted(moscow))return false;
      return String.CompareOrdinal(moscow.ToString("HH':'mm"),remindAt)>=0;
    }
  }
  public class Cache {
    public List<Item> items=new List<Item>();
    public List<Draft> drafts=new List<Draft>();
    public string lastCheck="", lastGood="", lastProbe="", lastStatus="";
    public bool hourly=true,autoUpdate=true;
    public List<Note> notes=new List<Note>();
    public List<string> days=new List<string>();
    public bool prepare, imported;
    public Bookshelf shelf=new Bookshelf();
    public Alerts alerts=new Alerts();
    public string lastReminder="",provider="disabled",mode="both",apiKey="";
    public string zaiKey="",attemptDay="";
    public bool zaiBackup,zaiRejected;
    public int ocAttempts,zaiAttempts;
    public DateTime zaiCooldown=DateTime.MinValue;
    public int version=3;
    public Dictionary<string,string> memos=new Dictionary<string,string>();
    public string theme="glass";
    public int fontSize=19;
    public int reviewWidth; // Logical pixels. Zero uses the adaptive default.
    public DateTime cooldown=DateTime.MinValue;
  }
  public static class Data {
    public const string Home="https://school.mos.ru/diary/homeworks/homeworks";
    public const string UiHost="cdz2.localhost";
    public const string Ui="https://"+UiHost+"/";
    public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
#if TESTS
    public static readonly string Profile=Path.Combine(Path.GetTempPath(),"CdzDesk-tests-"+Guid.NewGuid().ToString("N"));
#else
    public static readonly string Profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CdzDesk");
#endif
    public static readonly string State=Path.Combine(Profile,"cache-v2.dat");
    public static readonly string Prior=Path.Combine(Profile,"cache.dat");
    public static readonly string StudyFile=Path.Combine(Profile,"prepared.dat");
    public static readonly Regex Link=new Regex(@"^https://school\.mos\.ru/diary/homeworks/homeworks/\d+_[a-zA-Z]+\?active_tab=homework&sidebar=homeworks_\d+\z");
    public static DateTime Today {get{return DateTime.UtcNow.AddHours(3).Date;}}
    public static string Now {get{return DateTime.UtcNow.AddHours(3).ToString("dd.MM.yyyy HH:mm");}}
    public static JavaScriptSerializer Json(){return new JavaScriptSerializer {MaxJsonLength=120000000,RecursionLimit=30};}
    public static string Pack(object value){return Json().Serialize(value);}
    public static T Read<T>(string text){return Json().Deserialize<T>(text);}
    public static string FileText(string name){return File.ReadAllText(Path.Combine(Root,"scripts",name+".js"),Encoding.UTF8);}
    public static string Key(string value) {
      using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value)),0,16).Replace("-","");
    }
    public static DateTime Due(string label,DateTime today) {
      string[] months="января февраля марта апреля мая июня июля августа сентября октября ноября декабря".Split(' ');
      string[] pieces=label.Trim().ToLowerInvariant().Split(' ');
      int day;
      if(pieces.Length!=2||!Int32.TryParse(pieces[0],out day))return DateTime.MinValue;
      int month=Array.IndexOf(months,pieces[1])+1;
      int year=today.Year+(today.Month-month>6?1:month-today.Month>6?-1:0);
      if(month<1||day<1||day>DateTime.DaysInMonth(year,month))return DateTime.MinValue;
      return new DateTime(year,month,day);
    }
    public static bool IsTest(string kind) {
      return Regex.IsMatch(kind??"", @"^(?:(?:тематический|кратковременный|диагностический|итоговый|интерактивный|тренировочный|контрольный|проверочный)\s+)?тест(?:овое задание)?\z",RegexOptions.IgnoreCase);
    }
    public static List<Item> FromCard(Card c,Snapshot page,DateTime today) {
      if(!Link.IsMatch(c.url)||Due(c.date,today)==DateTime.MinValue||page.materials==null||page.count!=c.count) throw new InvalidDataException();
      var list=new List<Item>();
      foreach(var m in page.materials) {
        if(!IsTest(m.kind)||m.status=="done")continue;
        if(m.index<0||m.index>=c.count||String.IsNullOrWhiteSpace(m.title))throw new InvalidDataException();
        list.Add(new Item { id=Key(c.url+"|"+m.index+"|"+m.title),subject=c.subject,due=Due(c.date,today).ToString("yyyy-MM-dd"),title=m.title,kind=m.kind,url=c.url,index=m.index,status=m.status=="todo"?"todo":"unknown"});
      }
      return list;
    }
    public static List<Item> Merge(IEnumerable<Item> prior,IEnumerable<Item> current,HashSet<string> ok,bool partial,DateTime today){
      var list=new List<Item>(current);
      if(partial) foreach(var item in prior){
        if(!ok.Contains(item.url)&&String.CompareOrdinal(item.due,today.ToString("yyyy-MM-dd"))>=0&&!list.Any(x=>x.id==item.id)){
          item.stale=true; list.Add(item);
        }
      }
      return list.OrderBy(x=>x.due).ThenBy(x=>x.subject).ThenBy(x=>x.index).ToList();
    }
    public static T Decrypt<T>(string file){
      var raw=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
      return Read<T>(Encoding.UTF8.GetString(raw));
    }
    public static Cache Load(){
      Directory.CreateDirectory(Profile);
      string path=File.Exists(State)?State:Prior;
      if(!File.Exists(path))return new Cache();
      var raw=ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser);
      return Restore(Encoding.UTF8.GetString(raw));
    }
    public static Cache Restore(string raw){
      var cache=Read<Cache>(raw);
      var saved=Read<Dictionary<string,object>>(raw);
      if(!saved.ContainsKey("shelf"))cache.shelf=Bookshelf.Previous(cache.notes);
      else if(cache.shelf==null||cache.shelf.configured)cache.shelf=Bookshelf.Validate(cache.shelf)??new Bookshelf();
      // v2 profiles already set up to prepare notes keep the free provider.
      if(cache.prepare&&!saved.ContainsKey("provider"))cache.provider="free";
      if(cache.provider!="key"&&cache.provider!="free"&&cache.provider!="zai")cache.provider="disabled";
      if(cache.mode!="mimo"&&cache.mode!="hy")cache.mode="both";
      if(cache.provider=="disabled"||cache.provider=="key"&&!Models.KeyValid(cache.apiKey)||cache.provider=="zai"&&!Models.KeyValid(cache.zaiKey))cache.prepare=false;
      if(!Models.KeyValid(cache.zaiKey)||cache.provider=="disabled"||cache.provider=="zai")cache.zaiBackup=false;
      if(cache.memos==null)cache.memos=new Dictionary<string,string>();
      if(cache.alerts==null)cache.alerts=new Alerts();
      return cache;
    }
    public static void Save(Cache cache){
      var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(Pack(cache)),null,DataProtectionScope.CurrentUser);
      File.WriteAllBytes(State+".new",bytes);
      if(File.Exists(State))File.Replace(State+".new",State,null);
      else File.Move(State+".new",State);
    }
  }
}
