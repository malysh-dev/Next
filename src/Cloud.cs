using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Threading;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Cdz {
  public static partial class Models {
    const string Api="https://opencode.ai/inference/openai/v1";
    public static bool KeyValid(string key){
      return Regex.IsMatch(key??"",@"\A[A-Za-z0-9._~-]{12,512}\z");
    }
    public static string[] Selected(string mode){
      return mode=="mimo"?new[]{Mimo}:mode=="hy"?new[]{Hy}:new[]{Mimo,Hy};
    }
    static string Request(string route,string body,string key,CancellationToken cancel){
      cancel.ThrowIfCancellationRequested();
      var request=(HttpWebRequest)WebRequest.Create(Api+route);
      request.AllowAutoRedirect=false;
      request.ReadWriteTimeout=request.Timeout=body==null?18000:140000;
      request.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
      request.Accept="application/json";
      using(cancel.Register(request.Abort)){
        if(body!=null){
          request.Method="POST";
          request.Headers[HttpRequestHeader.Authorization]="Bearer "+key;
          request.ContentType="application/json; charset=utf-8";
          var bytes=Encoding.UTF8.GetBytes(body);
          request.ContentLength=bytes.Length;
          using(var output=request.GetRequestStream())output.Write(bytes,0,bytes.Length);
        }
        using(var response=(HttpWebResponse)request.GetResponse()){
          if(response.StatusCode!=HttpStatusCode.OK)throw new ApplicationException("unavailable");
          using(var input=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
            var text=new StringBuilder();var buffer=new char[4096];int read;
            while((read=input.Read(buffer,0,buffer.Length))>0){
              cancel.ThrowIfCancellationRequested();
              if(text.Length+read>(body==null?6000000:400000))throw new InvalidDataException();
              text.Append(buffer,0,read);
            }
            return text.ToString();
          }
        }
      }
    }
    static Dictionary<string,object> Obj(object entry){return (Dictionary<string,object>)entry;}
    public static bool ApiFree(string raw,string id){
      if(!Approved(id))return false;
      try{
        var rows=ReadModels(raw);
        var row=rows.Single(x=>(string)x["id"]==id);
        var prices=Obj(row["cost"]);var text=Obj(prices["text"]);
        var inputs=(System.Collections.IEnumerable)Obj(row["modalities"])["input"];
        var chat=Obj(Obj(row["api"])["chat-completions"]);
        return (string)row["owned_by"]=="opencode"&&(string)row["type"]=="chat"&&(string)chat["base_url"]==Api
          && Obj(text["input"]).ContainsKey("price")&&Obj(text["output"]).ContainsKey("price")
          && PriceZero(prices)&&inputs.Cast<string>().Contains("text")&&inputs.Cast<string>().Contains("image/png");
      }catch{return false;}
    }
    static IEnumerable<Dictionary<string,object>> ReadModels(string json){
      var parsed=Data.Read<Dictionary<string,object>>(json);
      return ((System.Collections.IEnumerable)parsed["data"]).Cast<Dictionary<string,object>>();
    }
    public static bool CheckApi(string id,CancellationToken cancel){
      return Approved(id)&&ApiFree(Request("/models",null,null,cancel),id);
    }
    static object MakeContent(IList<Question> qs){
      if(qs.Count>1)return GroupPrompt(qs);
      var q=qs[0];var prompt=Prompt(q);
      if(q.image.Length==0)return prompt;
      if(!q.image.StartsWith("data:image/png;base64,",StringComparison.Ordinal))throw new InvalidDataException();
      using(var stream=new MemoryStream(Convert.FromBase64String(q.image.Substring(22))))
      using(var src=Image.FromStream(stream)){
        if(src.Width>2400||src.Height>2400)throw new InvalidDataException();
        using(var b=new Bitmap(src))using(var png=new MemoryStream()){
          b.Save(png,System.Drawing.Imaging.ImageFormat.Png);
          return new object[]{new {type="text",text=prompt},new {type="image_url",image_url=new {url="data:image/png;base64,"+Convert.ToBase64String(png.ToArray())}}};
        }
      }
    }
    public static List<Answer> FromChat(string raw,string id,IList<Question> qs){
      var response=Data.Read<Dictionary<string,object>>(raw);
      var choice=Obj(((System.Collections.IList)response["choices"])[0]);
      var message=Obj(choice["message"]);
      if((string)choice["finish_reason"]!="stop"||message.ContainsKey("tool_calls")&&message["tool_calls"]!=null)throw new InvalidDataException();
      string text=(string)message["content"];
      var row=Data.Pack(new {type="text",part=new {text}});
      return qs.Count>1?ParseGroup(row,id,qs):new List<Answer>{Parse(row,id,qs[0])};
    }
    public static List<Answer> ViaKey(string id,IList<Question> qs,string key,CancellationToken cancel){
      Func<string,List<Answer>> error=msg=>qs.Select(x=>new Answer{model=id,error=msg}).ToList();
      try{
        if(!Approved(id)||qs.Count==0||qs.Count>25||qs.Count>1&&qs.Any(x=>x.image!=""||x.mode=="written"))return error("invalid");
        if(!KeyValid(key))return error("auth");
        foreach(var q in qs)Validate(q);
        if(!CheckApi(id,cancel))return error("price");
        var options=new {model=id,messages=new[]{new {role="user",content=MakeContent(qs)}},stream=false};
        string raw=Request("/chat/completions",Data.Pack(options),key,cancel);
        if(raw.Contains(key))return error("invalid");
        return FromChat(raw,id,qs);
      }catch(OperationCanceledException){return error("cancelled");}
       catch(WebException ex){
        using(var response=ex.Response as HttpWebResponse){
          int status=response==null?0:(int)response.StatusCode;
          return error(cancel.IsCancellationRequested?"cancelled":status==429?"limit":status==401||status==403?"auth":status==402?"price":ex.Status==WebExceptionStatus.Timeout?"timeout":"unavailable");
        }
      }catch(ApplicationException){return error("unavailable");}
       catch(Exception){return error("invalid");}
    }
  }
}
