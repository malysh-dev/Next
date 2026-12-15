using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Cdz {
  public class Book {
    public string code,subject,author,series,pattern,index,kind;
    public int grade,through;
  }
  public class BookRef {
    public int paragraph,page;
    public List<int> numbers=new List<int>();
    public readonly Dictionary<int,string> parts=new Dictionary<int,string>();
    public readonly List<BookRef> sections=new List<BookRef>();
    public string problem="";
    public bool Any {get{return sections.Count>0||paragraph!=0||page!=0||numbers.Count>0||problem!="";}}
    public string Number(int n){return n.ToString()+(parts.ContainsKey(n)?parts[n]:"");}
    public string Reference(){
      if(sections.Count>0)return String.Join(", ",sections.Select(s=>s.Reference()));
      return ((page>0?" стр. "+page:"")+(paragraph>0?" § "+paragraph:"")+
        (numbers.Count>0?" № "+String.Join(", ",numbers.Select(Number)):"")).Trim();
    }
  }
  public class Extract {
    public string text="",problem="",diagram="";
    public List<SourceLink> links=new List<SourceLink>();
  }
  public static class Books {
    static Books(){ServicePointManager.SecurityProtocol=SecurityProtocolType.SystemDefault;}
    const RegexOptions I=RegexOptions.IgnoreCase;
    const string GeoBase="https://gdz.top/8-klass/geografiya/alekseev-poljarnaja-zvezda-uchebnik/";
    const string Base="https://budu5.com";
    public static readonly Book[] All=Catalog();
    static Book[] Catalog(){
      using(var stream=typeof(Books).Assembly.GetManifestResourceStream("CdzCatalog"))
      using(var reader=new StreamReader(stream,Encoding.UTF8)){
        string raw=reader.ReadToEnd();
        int start=raw.IndexOf('[');
        return Data.Read<Book[]>(raw.Substring(start,raw.LastIndexOf(']')-start+1));
      }
    }
    static bool OtherAuthor(string task,string code) {
      string a=(All.FirstOrDefault(b=>b.code==code)??new Book()).author??"";
      foreach(Match m in Regex.Matches(task,@"макарычев|миндюк|бархударов|крючков|атанасян|бутузов|алексеев|николин|мерзляк|полонск|тростенцов|разумовск|ладыженск|рыбченков|торкунов|чубарьян|мединск|баранов",I))
        if(a.IndexOf(m.Value,StringComparison.OrdinalIgnoreCase)<0)return true;
      return false;
    }
    public static string Identify(string subject) {
      string s=Notes.Clean(subject);
      if(Regex.IsMatch(s,@"^(?:алгебра|практикум по математике)\b",I))return "math";
      if(Regex.IsMatch(s,@"^геометрия\b",I))return "geo";
      if(Regex.IsMatch(s,@"^русский язык\b",I))return "ru";
      if(Regex.IsMatch(s,@"^география\b",I))return "earth";
      return "";
    }
    const string NumberList=@"(\d{1,4}(?:(?:\s*(?:[,;–—-]|\bи\b)\s*(?:№\s*)?|\s+№\s*)\d{1,4})*)";
    const string PageMark=@"(?<![\p{L}\d_])с(?:тр(?:аниц[аеуы])?)?\.?\s*(\d{1,3})(?![\p{L}\d_])";
    const string PartMark=@"(?<!\d)(\d{1,4})(?:\s*\(\s*([а-яё](?:\s*,\s*[а-яё]){0,7})\s*\)|([а-яё](?:\s*,\s*[а-яё](?=[,;.)]|$)){0,7})\)?(?![а-яё\d])|\s+([абвгдежз])(?=[),;.]|$)\)?)";
    static bool HasNumber(string s){
      return Regex.IsMatch(s,@"(?:№+|\b(?:номера?|упр(?:ажнени[яе])?|задани[яе]|задач[иауы]?|вопрос[аы]?|решить|решите|ex(?:ercise)?|письменно)\s*[.:]?|^\s*[,:\-–]?)\s*№?\s*\d");
    }
    public static BookRef Parse(string task,string book){
      string t=Notes.Clean(task).ToLowerInvariant().Replace('ё','е');
      var pages=Regex.Matches(t,PageMark).Cast<Match>().ToArray();
      if(pages.Length<2)return ParsePage(task,t,book);
      var all=new BookRef();
      if(pages.Length>8){all.problem="В одном разборе можно использовать до восьми страниц.";return all;}
      // Some teachers put the page before its exercise list, others after it.
      bool trailing=HasNumber(t.Substring(0,pages[0].Index));
      var last=pages.Last();
      if(trailing&&HasNumber(t.Substring(last.Index+last.Length))){
        all.problem="Уточните, к какой странице относится каждый номер.";return all;
      }
      bool byPage=All.Any(b=>b.code==book&&b.kind=="page");
      int total=0;
      for(int i=0;i<pages.Length;i++){
        int start=i==0?0:trailing?pages[i-1].Index+pages[i-1].Length:pages[i].Index;
        int end=i==pages.Length-1?t.Length:trailing?pages[i].Index+pages[i].Length:pages[i+1].Index;
        string part=t.Substring(start,end-start).Trim();
        if(part.Contains("устн")&&!part.Contains("письмен"))continue;
        var s=ParsePage(task,part,book);
        if(s.problem!=""&&book!=""){all.problem=s.problem;return all;}
        if(s.page==0||(!byPage&&book!=""&&s.numbers.Count==0)){
          all.problem="Уточните номера на каждой странице.";return all;
        }
        total+=Math.Max(1,s.numbers.Count);
        if(total>8){all.problem="В одном разборе можно использовать до восьми номеров.";return all;}
        all.sections.Add(s);
        all.numbers.AddRange(s.numbers);
      }
      if(all.sections.Count==0)all.problem="Уточните номера для письменной части.";
      else all.page=all.sections[0].page;
      return all;
    }
    static BookRef ParsePage(string task,string t,string book){
      var info=new BookRef();
      var page=Regex.Match(t,PageMark);
      if(page.Success){
        info.page=Int32.Parse(page.Groups[1].Value);
        if(info.page==0){info.problem="Уточните страницу учебника.";return info;}
        t=t.Remove(page.Index,page.Length).Insert(page.Index," ").Trim();
      }
      var para=Regex.Match(t,@"(?:параграф(?:а|у)?|§)\s*\.?\s*(\d{1,3})\b");
      if(para.Success){info.paragraph=Int32.Parse(para.Groups[1].Value);t=t.Replace(para.Value," ").Trim();}
      // Oral and written questions are often listed in two separate clauses.
      bool mixed=t.Contains("устн")&&t.Contains("письмен");
      if(mixed){
        var chunks=Regex.Split(t,@"[.;]|(?<=устно)\s*,?\s*|(?<=письменно)\s*,?\s*");
        t=String.Join(" ",chunks.Where(x=>!x.Contains("устно")&&x.Contains("письмен")));
        if(String.IsNullOrWhiteSpace(t)){info.problem="Уточните номера для письменной части.";return info;}
      }
      t=Regex.Replace(t,PartMark,m=>{
        int n=Int32.Parse(m.Groups[1].Value);
        string part=m.Groups[2].Value+m.Groups[3].Value+m.Groups[4].Value;
        if(info.parts.ContainsKey(n))part=info.parts[n]+part;
        string letters=String.Join(", ",Regex.Matches(part,"[а-яё]").Cast<Match>().Select(c=>c.Value).Distinct());
        info.parts[n]=letters.Length>1?"("+letters+")":letters;
        return m.Groups[1].Value;
      });
      var list=Regex.Matches(t,@"(?:№+|\b(?:номера?|упр(?:ажнени[яе])?|задани[яе]|задач[иауы]?|вопрос[аы]?|решить|решите|ex(?:ercise)?|письменно)\s*[\.:]?)\s*№?\s*"+NumberList);
      if(list.Count==0&&Regex.IsMatch(t,@"^\s*[,:\-–]?\s*\d"))list=Regex.Matches(t,@"^\s*[,:\-–]?\s*"+NumberList);
      foreach(Match m in list){
        var part=m.Groups[1].Value;
        int n0=0;
        foreach(Match n in Regex.Matches(part,@"([\-–—]?)\s*(\d{1,4})")){
          int v=Int32.Parse(n.Groups[2].Value);
          if(v<=0||v>2500||n.Groups[1].Length>0&&(n0<=0||n0>=v||v-n0>7)){
            info.problem="Проверьте диапазон номеров.";return info;
          }
          if(n.Groups[1].Length>0)for(int j=n0+1;j<v;j++)if(!info.numbers.Contains(j))info.numbers.Add(j);
          if(!info.numbers.Contains(v))info.numbers.Add(v);
          n0=v;
        }
      }
      if(book=="geo"&&Regex.IsMatch(task,@"вопрос[а-я]*\s+(?:для|к|по|№|\d)",I))info.problem="Уточните вопрос для повторения.";
      if(info.numbers.Count>8)info.problem="В одном разборе можно использовать до восьми номеров.";
      if(Regex.IsMatch(task,@"\b(?:упр(?:ажнение)?\.?|№|номер|задача|задачи|вопрос(?:ы)?)\s*№?\s*\d",I)&&info.numbers.Count==0)info.problem="Нужен текст упражнения.";
      if(info.Any&&(String.IsNullOrEmpty(book)||OtherAuthor(task,book)||Regex.IsMatch(task,@"из сборника|дидактич|рабоч[а-яё]+\s+тетрад|\bр\.?\s?т\.?\b|карточк|вариант\s*\d|другой учебник|мордкович|разумеев|погорелов",I)))info.problem="Нужен текст из указанного пособия.";
      return info;
    }
    static string Plain(string html){
      html=Regex.Replace(html,@"(?is)<(?:script|style|noscript)\b[^>]*>.*?</(?:script|style|noscript)>"," ");
      html=Regex.Replace(html,@"(?i)<(?:br|/p|/li)\b[^>]*>","\n");
      html=Regex.Replace(html,@"(?i)<sup>([1234567])</sup>","^$1");
      html=Regex.Replace(html,@"<[^>]+>","");
      return Regex.Replace(WebUtility.HtmlDecode(html),@"[ \t\r\u00a0]+"," ").Replace("\n ","\n").Trim();
    }
    static bool HasBook(Book b,string html){
      var head=Regex.Match(html,@"(?is)<h1\b[^>]*>(.*?)</h1>");
      return head.Success&&Regex.IsMatch(Notes.Clean(Plain(head.Value)),b.pattern,I);
    }
    public static string FindUrl(Book book,string index,int n) {
      if(!HasBook(book,index))return "";
      var label=book.kind=="page"?"Страница":"(?:Упражнение|Задание|Номер)";
      var matches=Regex.Matches(index,@"href\s*=\s*""(/gdztask/view/\d+)""[^>]{0,250}title="""+label+@"\s+"+n+@"(?:\. Страница \d{1,3})?"">\s*"+n+@"\s*</a>",I);
      var pages=matches.Cast<Match>().Where(m=>book.code!="geo"||!m.Value.Contains("gid=")).Select(m=>m.Groups[1].Value).Distinct().ToList();
      return pages.Count==1?Base+pages[0]:"";
    }
    static string CleanExercise(string fragment,List<string> images=null) {
      if(Regex.IsMatch(fragment,@"<svg\b|<canvas\b|<iframe\b|<math\b|<picture\b|\bsrcset\s*=|url\s*\(",I))return "";
      bool illustrated=fragment.IndexOf("<img",StringComparison.OrdinalIgnoreCase)>=0;
      if(illustrated){
        if(images==null)return "";
        var known=new List<string>(images);
        fragment=Regex.Replace(fragment,@"<img\s+class=""w-response""\s+src=""([^""<>]{1,140})""\s*/?>",m=>{
          var url=Base+m.Groups[1].Value;
          if(!Diagrams.Allowed(url))return m.Value;
          if(!known.Contains(url))known.Add(url);
          int index=known.IndexOf(url);
          if(index>=Diagrams.Limit)return m.Value;
          return " ["+Diagrams.Label(index)+"] ";
        },I);
        if(Regex.IsMatch(fragment,@"<img\b",I))return "";
        images.Clear();images.AddRange(known);
      }
      var text=Regex.Replace(Plain(fragment),@"\n{2,}","\n").Trim();
      if(text.Length<7||text.Length>6500||Regex.IsMatch(text,@"(?:схема на странице|см\. образец|www\.|https?://|@\w)",I))return "";
      if(!illustrated&&Regex.IsMatch(text,@"(?:\bрис\.|по рисунку|\bчерт[её]ж|рассмотрите иллюстрацию|по таблице|по графику)",I))return "";
      return text;
    }
    // On single-edition pages, stop at the very next panel, advertisement or script.
    // A history page may mix unnumbered captions with a numbered list of questions.
    static string Single(Book b,string html,int n,int page,List<string> images,List<int> numbers){
      string title=Notes.Clean(Plain(Regex.Match(html,@"(?is)<h1\b.*?</h1>").Value));
      bool byPage=b.kind=="page";
      string prefix=byPage?"Страница":"(?:Задание|Номер|Упражнение)";
      if(!Regex.IsMatch(title,"^"+prefix+" "+n+@"\s+-\s+",I)||!html.Contains("/gdz/view/"+b.index+"\""))return "";
      if(byPage?page!=n:page>0&&!title.EndsWith("Страница "+page))return "";
      var parts=new List<string>();
      foreach(Match panel in Regex.Matches(html,@"(?is)<div class=""panel panel-warning""[^>]*>\s*<div class=""panel-heading"">\s*<h3[^>]*>\s*Вопрос\s*</h3>\s*</div>\s*<div class=""panel-body"">\s*<div data-audit-panel-participants=""[^""]*"">")){
        int start=panel.Index+panel.Length;
        string slice=html.Substring(start,Math.Min(25001,html.Length-start));
        var end=Regex.Match(slice,@"<div\s+(?:class=""panel panel-|id=""ads)|<script\b|<h3\b",I);
        if(!end.Success)return "";
        string fragment=slice.Substring(0,end.Index);
        if(Regex.IsMatch(fragment,@"(?:Подсказка|Ответ|Решение)\s*</|№\s*\d+ учебника \d{4}",I))return "";
        parts.Add(fragment);
      }
      if(parts.Count<1||!byPage&&parts.Count!=1)return "";
      if(byPage&&numbers!=null&&numbers.Count>0){
        var selected=new List<string>();
        foreach(int k in numbers){
          var hits=parts.Where(p=>Regex.IsMatch(Plain(p),@"(?m)^\s*"+k+@"[.)]\s*")).ToList();
          if(hits.Count!=1)return "";
          var chunk=hits[0];
          if(Regex.Matches(Plain(chunk),@"(?m)^\s*\d{1,3}[.)]\s*").Count>1){
            var lines=Regex.Matches(chunk,@"(?is)<p\b.*?</p>").Cast<Match>().Where(m=>Regex.IsMatch(Plain(m.Value),"^"+k+@"[.)]\s*")).ToList();
            if(lines.Count!=1||Regex.IsMatch(chunk,@"<img\b",I))return "";
            chunk=lines[0].Value;
          }
          selected.Add(chunk);
        }
        parts=selected;
      }
      return CleanExercise(String.Join("<br>",parts),images);
    }
    public static string Exercise(Book book,string html,int n,int page,int para,List<string> images=null,List<int> numbers=null){
      if(!HasBook(book,html))return "";
      if(book.code=="earth"){
        if(para<1||!html.Contains("rel=\"canonical\" href=\""+GeoBase+para+"-"+n+"\"")||!Regex.IsMatch(html,@"2023\s*[-–]\s*2026"))return "";
        var h=Notes.Clean(Plain(Regex.Match(html,@"(?is)<h1\b.*?</h1>").Value));
        if(!h.StartsWith("Номер "+n+", страница ")||page!=0&&!h.StartsWith("Номер "+n+", страница "+page+" -"))return "";
        var q=Regex.Match(html,@"(?is)<div class=""exercisetool""\s*>(.{1,18000}?)</div>");
        if(!q.Success||!q.Value.Contains("<strong>"))return "";
        return CleanExercise(q.Groups[1].Value);
      }
      if(book.kind=="single"||book.kind=="page")return Single(book,html,n,page,images,numbers);
      var header=Regex.Match(html,@"№\s*"+n+@"\s+учебника\s+20(?:22|23|24|25)\s*[-–]\s*2026\s*\(стр\.\s*(\d+)\):</b>",I);
      if(!header.Success||(page>0&&Int32.Parse(header.Groups[1].Value)!=page)||!html.Contains("/gdz/view/"+book.index+"\""))return "";
      int start=html.IndexOf("data-audit-panel-participants=",header.Index+header.Length,StringComparison.Ordinal);
      if(start<0||start>header.Index+800)return "";
      start=html.IndexOf(">",start,StringComparison.Ordinal)+1;
      int end=html.IndexOf("<hr class=\"edition-element\"",start,StringComparison.Ordinal);
      int alternative=html.IndexOf("<h3",start,StringComparison.Ordinal);
      if(end<0||alternative>0&&alternative<end)end=alternative;
      if(start<1||end<start||end-start>25000)return "";
      string part=html.Substring(start,end-start);
      if(Regex.IsMatch(part,@"\b(?:Подсказка|Ответ|Решение)\s*</|№\s*\d+ учебника \d{4}",I))return "";
      return CleanExercise(part,images);
    }
    public static bool ApprovedUrl(string url){
      return !String.IsNullOrEmpty(url)&&Regex.IsMatch(url,@"\Ahttps://(?:budu5\.com/gdztask/view/\d+|gdz\.top/8-klass/geografiya/alekseev-poljarnaja-zvezda-uchebnik/\d+-\d+|www\.euroki\.org/gdz/ru/geografiya/8_klass/otvety-po-geografii-8-klass-alekseev-871/\d+|ru\.wikisource\.org/wiki/[\w%()/_-]+|ilibrary\.ru/text/\d+/p\.\d+/index\.html|obrazavr\.ru/literatura/teksty/shinel/|gogol-lit\.ru/gogol/text/shinel\.htm)\z");
    }
    static readonly Dictionary<string,string> indexes=new Dictionary<string,string>();
    // Only the book, paragraph and exercise numbers enter the public URL.
    public static async Task<string> Get(string url,CancellationToken cancel){
      if(!ApprovedUrl(url)&&!All.Any(b=>b.index!=""&&url==Base+"/gdz/view/"+b.index))throw new InvalidDataException();
      return Encoding.UTF8.GetString(await Download(url,false,cancel).ConfigureAwait(false));
    }
    static Task<byte[]> Download(string url,bool diagram,CancellationToken cancel){
      return RetryRead(()=>ReadOnce(url,diagram,cancel),cancel);
    }
    // Only public material GETs retry. A rejected request or an invalid page is final.
    internal static async Task<byte[]> RetryRead(Func<Task<byte[]>> read,CancellationToken cancel){
      cancel.ThrowIfCancellationRequested();
      try{return await read().ConfigureAwait(false);}
      catch(WebException e){
        cancel.ThrowIfCancellationRequested();
        if(e.Status!=WebExceptionStatus.Timeout&&e.Status!=WebExceptionStatus.RequestCanceled&&
           e.Status!=WebExceptionStatus.ConnectionClosed&&e.Status!=WebExceptionStatus.ReceiveFailure)throw;
      }
      await Task.Delay(700,cancel).ConfigureAwait(false);
      return await read().ConfigureAwait(false);
    }
    static async Task<byte[]> ReadOnce(string url,bool diagram,CancellationToken cancel){
      if(diagram&&!Diagrams.Allowed(url))throw new InvalidDataException();
      var req=WebRequest.CreateHttp(url);
      req.AllowAutoRedirect=false;
      req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
      req.UserAgent="CdzDesk/3.2 (textbook lookup)";
      req.Timeout=13000;
      using(var guard=CancellationTokenSource.CreateLinkedTokenSource(cancel)){
        guard.CancelAfter(15000);
        using(guard.Token.Register(req.Abort))
        using(var response=(HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false)){
          string mime=(response.ContentType??"").Split(';')[0].Trim().ToLowerInvariant();
          string expected=!diagram?"text/html":url.EndsWith(".png")?"image/png":"image/jpeg";
          if(response.StatusCode!=HttpStatusCode.OK||mime!=expected||response.ContentLength>2500000)throw new IOException();
          using(var s=response.GetResponseStream())using(var bytes=new MemoryStream()){
            var buf=new byte[16384];int n;
            while((n=await s.ReadAsync(buf,0,buf.Length,guard.Token).ConfigureAwait(false))>0){
              bytes.Write(buf,0,n);if(bytes.Length>2500000)throw new IOException();
            }
            return bytes.ToArray();
          }
        }
      }
    }
    public static async Task<Extract> Lookup(string code,BookRef spec,CancellationToken token){
      var result=new Extract();
      var b=All.FirstOrDefault(x=>x.code==code);
      if(spec.problem!=""){result.problem=spec.problem;return result;}
      if(b==null){result.problem="Выберите учебник для этого предмета или добавьте точное условие.";return result;}
      bool page=b.kind=="page";
      var sections=spec.sections.Count>0?spec.sections:new List<BookRef>{spec};
      if(sections.Any(s=>(!page&&s.numbers.Count==0)||(page&&s.page==0)||(b.code=="earth")!=(s.paragraph>0))){
        result.problem="Чтобы найти точное условие, нужен текст или снимок задания.";return result;
      }
      try{
        string index="";
        if(b.code!="earth"){
          lock(indexes)indexes.TryGetValue(code,out index);
          if(String.IsNullOrEmpty(index)){
            index=await Get(Base+"/gdz/view/"+b.index,token);
            if(!HasBook(b,index)||!Regex.IsMatch(index,@"20(?:[01]\d|2[0-5])\s*[-–]\s*2026\s+год"))throw new InvalidDataException();
            lock(indexes)indexes[code]=index;
          }
        }
        var images=new List<string>();
        foreach(var section in sections)
        foreach(int n in page?new List<int>{section.page}:section.numbers){
          token.ThrowIfCancellationRequested();
          string url=b.code=="earth"?GeoBase+section.paragraph+"-"+n:FindUrl(b,index,n);
          if(!ApprovedUrl(url))throw new InvalidDataException();
          string text=Exercise(b,await Get(url,token),n,section.page,section.paragraph,images,section.numbers);
          string label=page?"С. "+n:(sections.Count>1?"С. "+section.page+" · ":"")+
            (b.code=="earth"?"§ "+section.paragraph+" · ":"")+"№ "+section.Number(n);
          if(text==""||result.text.Length+label.Length+text.Length+3>7800){
            return new Extract{problem="Проверьте "+label+". Условие, издание или рисунок не удалось сверить. Добавьте фото страницы."};
          }
          result.text+=(result.text.Length>0?"\n\n":"")+label+"\n"+text;
          result.links.Add(new SourceLink{title=label,url=url});
        }
        if(images.Count>0){
          var pages=new List<byte[]>();
          try{
            foreach(var address in images){
              token.ThrowIfCancellationRequested();
              pages.Add(await Download(address,true,token));
            }
            result.diagram=await Task.Run(()=>Diagrams.Bundle(pages),token);
          }catch(OperationCanceledException){throw;}
           catch{token.ThrowIfCancellationRequested();result.problem="Рисунок не загрузился. Добавьте фото задания со страницы учебника.";}
        }
      }catch(OperationCanceledException){throw;}
       catch(Exception){token.ThrowIfCancellationRequested();return new Extract{problem="Сайт с условием недоступен. Повторите позже или добавьте снимок."};}
      return result;
    }
  }
}
