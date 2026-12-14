using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Net;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Cdz {
  public class Passage {
    public string title="",problem="";
    public int target;
    public List<string> candidates=new List<string>();
    public List<SourceLink> links=new List<SourceLink>();
    public string Text(){
      return String.Join("\n",candidates.Select((s,i)=>"["+(i+1)+"] "+s));
    }
    public string Verbatim(string result){
      if(!Regex.IsMatch(result??"", @"^\d{1,3}(?:\s*,\s*\d{1,3}){0,29}$"))return "";
      var ids=result.Split(',').Select(s=>Int32.Parse(s.Trim())).ToList();
      if(ids.Any(i=>i<1||i>candidates.Count)||ids.Distinct().Count()!=ids.Count||target>0&&ids.Count!=target)return "";
      return String.Join("\n",ids.Select((v,i)=>(i+1)+". "+candidates[v-1]));
    }
  }
  public static class Literature {
    const string Wiki="https://ru.wikisource.org/wiki/";
    const RegexOptions I=RegexOptions.IgnoreCase;
    static readonly string[] roman={"","I","II","III","IV","V","VI","VII","VIII","IX","X","XI","XII","XIII","XIV"};
    static readonly Dictionary<string,string> works=new Dictionary<string,string>{
      {"Шинель","Шинель_(Гоголь)/СС_1967_(СО)"},
      {"Ревизор","Ревизор_(Гоголь)/Действие_"},
      {"Капитанская дочка","Капитанская_дочка_(Пушкин)/1978_(СО)"},
      {"Пиковая дама","Пиковая_дама_(Пушкин)"},
      {"После бала","После_бала_(Толстой)"},
      {"Бедная Лиза","Бедная_Лиза_(Карамзин)"},
      {"Мцыри","Мцыри_(Лермонтов)"},
      {"Смерть чиновника","Смерть_чиновника_(Чехов)"}
    };
    public static bool WantsQuotes(string task){
      return Regex.IsMatch(task,@"выпи(?:сать|шите)|подберит[еь].*цитат|подобрать.*цитат|найти.*цитат|привести.*цитат|цитат[уы].*из\s|приведите.*цитат",I);
    }
    public static string Identify(string task){
      var t=Notes.Clean(task);
      foreach(var title in works.Keys)if(t.IndexOf(title,StringComparison.OrdinalIgnoreCase)>=0)return title;
      if(Regex.IsMatch(t,@"\bШинел[ия]\b",I))return "Шинель";
      if(Regex.IsMatch(t,@"\bПиков(?:ой|ую) дам[ыу]",I))return "Пиковая дама";
      if(Regex.IsMatch(t,@"\bКапитанск(?:ой|ую) дочк[иуе]",I))return "Капитанская дочка";
      return "";
    }
    static int Part(string t,string pattern) {
      var m=Regex.Match(t,@"(?:\b"+pattern+@"\w*\s*(?:№\s*)?(\d{1,2}|[IVX]{1,5})\b|\b(\d{1,2}|[IVX]{1,5})(?:-?(?:го|е|й|я|ой))?\s*"+pattern+@"\w*)",I);
      if(!m.Success)return 0;
      int part;string n=m.Groups[1].Value+m.Groups[2].Value;
      return Int32.TryParse(n,out part)?part:Array.IndexOf(roman,n.ToUpperInvariant());
    }
    public static int Amount(string task){
      var m=Regex.Match(task,@"\b(\d{1,2}|одн[оу]|дв[ае]|три|четыре|пять|шесть|семь|восемь|девять|десять)\s+(?:любых\s+|разных\s+|коротких\s+|простых\s+|сложных\s+)?(?:предложени|цитат|пример|отрывк|высказывани|реплик)",I);
      if(!m.Success)return 0;
      string n=m.Groups[1].Value.ToLowerInvariant();int value;
      if(Int32.TryParse(n,out value))return value;
      if(n.StartsWith("одн"))return 1;
      if(n.StartsWith("дв"))return 2;
      return Array.IndexOf(new[]{"","","","три","четыре","пять","шесть","семь","восемь","девять","десять"},n);
    }
    public static string Url(string path){return Wiki+String.Join("/",path.Split('/').Select(Uri.EscapeDataString));}
    public static List<string> Extract(string html,string title){
      var list=new List<string>();
      var head=Regex.Match(html,@"(?is)<title>([^<]+)</title>");
      if(!head.Success||!WebUtility.HtmlDecode(head.Groups[1].Value).StartsWith(title,StringComparison.OrdinalIgnoreCase))return list;
      bool started=!html.Contains("Если произведение является переводом")&&html.Contains("mw-parser-output");
      foreach(Match m in Regex.Matches(html,@"(?is)<p>(.{1,36000}?)</p>")){
        string raw=m.Groups[1].Value;
        if(!started){
          if(raw.Contains("Если произведение является переводом"))started=true;
          continue;
        }
        if(Regex.IsMatch(raw,@"Впервые напечатано|Публичная Электронная Библиотека|Сверка произведена|^<i>Версия |^<i>Примечания",I))break;
        if(Regex.IsMatch(raw,@"<table|<script|<style|<iframe|\.org/|<img|проверена участниками",I))continue;
        raw=Regex.Replace(raw,@"(?is)<sup\b[^>]*>.*?</sup>","");
        raw=Regex.Replace(raw,@"<br\s*/?>"," ",I);
        string p=Notes.Clean(WebUtility.HtmlDecode(Regex.Replace(raw,@"<[^>]*>","")));
        if(p.Length<7||p.Contains("http")||p.Contains("Викитека"))continue;
        foreach(string piece in Regex.Split(p,@"(?<=[!?…\.])\s+(?=[А-ЯЁ«—])")){
          string t=piece.Trim();
          if(t.Length<9||t.Length>340||!Regex.IsMatch(t,@"[!.?…][»”]?$")||!Regex.IsMatch(t,@"^[«—\s]*[А-ЯЁ]")||
            Regex.IsMatch(t,@"\b(?:[А-Я]\.){1,3}$|[\[\]{}@<>]|сочинени[йя].{0,25}\d{4}|редакци\w*\s+\d{4}"))continue;
          if(t.Count(c=>c=='«')!=t.Count(c=>c=='»'))continue;
          if(!list.Contains(t))list.Add(t);
        }
      }
      return list;
    }
    public static List<string> Select(IList<string> list,string task){
      var terms=Regex.Matches(task.ToLowerInvariant(),@"[а-яё]{5,}").Cast<Match>()
        .Select(m=>m.Value.Substring(0,m.Length>7?m.Length-2:m.Length-1)).Distinct().Take(15).ToArray();
      var scored=list.Select((text,i)=>new{text,i,
        score=terms.Count(term=>text.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0)*1000
          +(Regex.IsMatch(task,"(?:сложн|причаст|оборот)",I)&&text.Contains(",")?150:0)
          -Math.Abs(text.Length-48)-Math.Max(0,text.Length-70)*4});
      var selected=new List<string>();int size=0;
      foreach(var row in scored.OrderByDescending(x=>x.score).ThenBy(x=>x.i)){
        if(size+row.text.Length+9>7200||selected.Count>=100)continue;
        size+=row.text.Length+9;selected.Add(row.text);
      }
      return selected;
    }
    public static async Task<Passage> Read(string task,CancellationToken cancel){
      var p=new Passage{title=Identify(task),target=Amount(task)};
      if(p.title==""||p.target>30){p.problem="Добавьте нужный фрагмент произведения.";return p;}
      var urls=new List<string>();string path=works[p.title];
      int act=Part(task,"действи"),chapter=Part(task,"глав");
      if(p.title=="Ревизор"&&act>=0&&act<=5&&chapter==0){
        for(int i=1;i<=5;i++)if(act==0||act==i)urls.Add(Url(path+roman[i]));
      }else if(p.title=="Капитанская дочка"&&chapter>=1&&chapter<=14){
        urls.Add(Url("Капитанская_дочка_(Пушкин)/1960_(СО)/Глава_"+roman[chapter]));
      }else if(chapter==0&&act==0)urls.Add(Url(path));
      if(urls.Count==0||Regex.IsMatch(task,@"\b(?:явлени\w*|строф\w*|страниц\w*)\s*\d|\d+\s*[-–—]\s*\d+\s*(?:глав|действ)",I)){
        p.problem="Чтобы выбрать цитаты из нужной части, добавьте этот фрагмент.";return p;
      }
      var full=new List<string>();
      try{
        foreach(var url in urls){
          string raw=await Books.Get(url,cancel);
          var sentences=Extract(raw,p.title);
          if(sentences.Count==0)throw new IOException();
          full.AddRange(sentences);
          p.links.Add(new SourceLink{url=url,title=urls.Count==1?"Текст":"Действие "+(p.links.Count+1)});
        }
        p.candidates=Select(full.Distinct().ToList(),task);
        if(p.candidates.Count<Math.Max(1,p.target))p.problem="В тексте мало подходящих предложений. Добавьте отрывок.";
      }catch(OperationCanceledException){throw;}
       catch(Exception){cancel.ThrowIfCancellationRequested();p.problem="Не удалось загрузить произведение. Добавьте фрагмент из учебника.";}
      return p;
    }
  }
}
