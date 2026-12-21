package dev.malysh.cdz;

import android.content.Context;
import android.net.Uri;
import android.util.Base64;
import android.util.Xml;
import java.io.*;
import java.util.*;
import java.util.zip.ZipEntry;
import java.util.zip.ZipInputStream;
import java.nio.charset.StandardCharsets;
import javax.net.ssl.HttpsURLConnection;
import java.net.*;
import org.json.*;
import org.xmlpull.v1.XmlPullParser;

/** Direct HTTPS only. Public book requests and model requests share no cookies. */
final class Services {
    static final String API="https://opencode.ai/inference/openai/v1";
    static final String GREX="https://www.grexlabs.in/api/v1/chat/completions";
    static final String ZAPI="https://api.z.ai/api/paas/v4/chat/completions";
    static final String ZPRICE="https://docs.z.ai/guides/overview/pricing.md";
    static final String ZTEXT="glm-4.7-flash",ZVISION="glm-4.6v-flash";
    static final String MIMO="mimo-v2.6-flash-free", HY="hy4-flash-free";
    static final String KEY="[A-Za-z0-9._~-]{12,512}";
    static final String IMG="https://budu5\\.com/files/panelimage/(?:[0-9]{1,9}/){3}[0-9]{1,10}\\.(?:png|jpe?g)";
    volatile HttpsURLConnection active;
    volatile int generation;
    static final class Problem extends Exception {
        final String code;
        Problem(String code){super(code);this.code=code;}
    }
    void cancel(){
        generation++;
        HttpsURLConnection h=active;
        if(h!=null)new Thread(h::disconnect).start();
    }
    static boolean source(String url){
        return url.length()<550&&url.matches("https://(?:budu5\\.com/gdztask/view/[0-9]+|gdz\\.top/8-klass/geografiya/alekseev-poljarnaja-zvezda-uchebnik/[0-9]+-[0-9]+|ru\\.wikisource\\.org/wiki/[А-Яа-яЁёA-Za-z0-9%()/_-]+)");
    }
    static byte[] read(InputStream is,int limit)throws IOException{
        ByteArrayOutputStream out=new ByteArrayOutputStream();
        byte[] buff=new byte[16384];
        for(int n;(n=is.read(buff))>=0;){
            if(out.size()+n>limit)throw new IOException();
            out.write(buff,0,n);
        }
        return out.toByteArray();
    }
    private byte[] fetch(String url,int limit,String mime,String body,String key,int generation)throws Exception{
        if(generation!=this.generation)throw new Problem("cancelled");
        HttpsURLConnection h=(HttpsURLConnection)new URL(url).openConnection();
        active=h;
        try{
            h.setConnectTimeout(16000);h.setReadTimeout(body==null?21000:130000);
            h.setInstanceFollowRedirects(false);h.setUseCaches(false);
            h.setRequestProperty("User-Agent","CdzDesk/3.2 (Android)");
            h.setRequestProperty("Accept",mime);
            if(body!=null){
                if(GREX.equals(url)){
                    if(key!=null)throw new Problem("invalid");
                }else if(!(ZAPI.equals(url)||(API+"/chat/completions").equals(url))||key==null||!key.matches(KEY))throw new Problem("invalid");
                h.setRequestMethod("POST");h.setDoOutput(true);
                if(key!=null)h.setRequestProperty("Authorization","Bearer "+key);
                h.setRequestProperty("Content-Type","application/json; charset=utf-8");
                byte[] data=body.getBytes(StandardCharsets.UTF_8);
                h.setFixedLengthStreamingMode(data.length);
                if(generation!=this.generation)throw new Problem("cancelled");
                try(OutputStream out=h.getOutputStream()){out.write(data);}
            }
            int status=h.getResponseCode();
            if(status!=200)throw new Problem(status==429?"limit":status==401||status==403?"auth":status==402?"price":"unavailable");
            String actual=h.getContentType();
            if(actual==null||!actual.split(";")[0].trim().equalsIgnoreCase(mime)||h.getContentLengthLong()>limit)throw new Problem("invalid");
            try(InputStream is=h.getInputStream()){return read(is,limit);}
        }catch(SocketTimeoutException e){throw new Problem("timeout");}
        finally{h.disconnect();active=null;}
    }
    private byte[] readPage(String url,String mime,int g)throws Exception{
        try{return fetch(url,2500000,mime,null,null,g);}
        catch(Problem e){
            if(!"timeout".equals(e.code)||generation!=g)throw e;
            Thread.sleep(700);
            return fetch(url,2500000,mime,null,null,g);
        }
    }
    String page(String url,int g)throws Exception{
        if(url.matches(IMG)){
            boolean png=url.endsWith(".png");
            String type=png?"image/png":"image/jpeg";
            byte[] raw=readPage(url,type,g);
            android.graphics.BitmapFactory.Options op=new android.graphics.BitmapFactory.Options();op.inJustDecodeBounds=true;
            android.graphics.BitmapFactory.decodeByteArray(raw,0,raw.length,op);
            if(op.outWidth<=0||op.outWidth>4096||op.outHeight<=0||op.outHeight>4096||op.outWidth*op.outHeight>8000000)throw new IOException();
            return "data:"+type+";base64,"+Base64.encodeToString(raw,Base64.NO_WRAP);
        }
        if(!source(url)&&!url.matches("https://budu5\\.com/gdz/view/(?:322|160|63|154|74|87|135|22|37|61|102|73|82|84|93|106|117|119|236|296|342|332|341|345|348|352|355|356|358|359|366|365|371|370)"))throw new IOException();
        return new String(readPage(url,"text/html",g),StandardCharsets.UTF_8);
    }
    static boolean zero(Object value)throws Exception{
        if(value instanceof Number)return ((Number)value).doubleValue()==0;
        if(!(value instanceof JSONObject))return false;
        JSONObject prices=(JSONObject)value;
        for(Iterator<String> it=prices.keys();it.hasNext();)if(!zero(prices.get(it.next())))return false;
        return prices.length()>0;
    }
    static boolean free(JSONObject catalog,String id)throws Exception{
        if(!(MIMO.equals(id)||HY.equals(id)))return false;
        JSONArray list=catalog.getJSONArray("data");
        int found=0;
        for(int i=0;i<list.length();i++){
            JSONObject row=list.getJSONObject(i);
            if(!id.equals(row.optString("id")))continue;
            JSONObject prices=row.getJSONObject("cost"),text=prices.getJSONObject("text");
            if(!"opencode".equals(row.optString("owned_by"))||!"chat".equals(row.optString("type"))||
               !API.equals(row.getJSONObject("api").getJSONObject("chat-completions").optString("base_url"))||
               !text.getJSONObject("input").has("price")||!text.getJSONObject("output").has("price")||!zero(prices))return false;
            JSONArray types=row.getJSONObject("modalities").getJSONArray("input");
            boolean plain=false,png=false;
            for(int j=0;j<types.length();j++){
                if("text".equals(types.optString(j)))plain=true;
                if("image/png".equals(types.optString(j)))png=true;
            }
            if(!plain||!png)return false;
            found++;
        }
        return found==1;
    }
    static boolean zaiFree(String table,String id){
        if(!(ZTEXT.equals(id)||ZVISION.equals(id))||table==null||table.length()>512000)return false;
        int matches=0;
        for(String line:table.split("\n")){
            String row=line.trim().replaceFirst("^>+","").trim();
            if(!row.startsWith("|"))continue;
            String[] fields=row.split("\\|",-1);
            if(fields.length<2||!fields[1].trim().equalsIgnoreCase(id))continue;
            if(++matches!=1||fields.length!=7||!fields[6].trim().isEmpty())return false;
            for(int i=2;i<=5;i++)if(!fields[i].trim().equals("Free"))return false;
        }
        return matches==1;
    }
    String answer(Context ctx,JSONObject args,int g)throws Exception{
        String id=args.getString("model"),text=args.getString("text"),img=args.optString("image");
        boolean zai=ZTEXT.equals(id)||ZVISION.equals(id);
        boolean anonymous=("google/gemma-4-31b-it:free".equals(id)||"google/gemma-4-26b-a4b-it:free".equals(id))&&img.isEmpty();
        if(zai&&!(img.isEmpty()?ZTEXT:ZVISION).equals(id))throw new Problem("invalid");
        if(!(MIMO.equals(id)||HY.equals(id)||zai||anonymous)||text.length()>85000||text.length()==0||img.length()>3400000)throw new Problem("invalid");
        String key=anonymous?null:Vault.read(ctx,zai?"zai":"access");
        if(!anonymous&&!key.matches(KEY))throw new Problem("auth");
        if(zai){
            String prices=new String(fetch(ZPRICE,512000,"text/markdown",null,null,g),StandardCharsets.UTF_8);
            if(!zaiFree(prices,id))throw new Problem("price");
        }else if(!anonymous){
            JSONObject catalog=new JSONObject(new String(fetch(API+"/models",6000000,"application/json",null,null,g),StandardCharsets.UTF_8));
            if(!free(catalog,id))throw new Problem("price");
        }
        JSONObject user=new JSONObject().put("role","user").put("content",text);
        if(!img.isEmpty()){
            if(!img.startsWith("data:image/png;base64,"))throw new Problem("invalid");
            JSONArray parts=new JSONArray().put(new JSONObject().put("type","text").put("text",text));
            parts.put(new JSONObject().put("type","image_url").put("image_url",new JSONObject().put("url",img)));
            user.put("content",parts);
        }
        JSONObject request=new JSONObject().put("model",id).put("stream",false).put("messages",new JSONArray().put(user));
        if(zai)request.put("thinking",new JSONObject().put("type","disabled")).put("max_tokens",args.optBoolean("group")?8192:4096);
        String raw=new String(fetch(anonymous?GREX:zai?ZAPI:API+"/chat/completions",400000,"application/json",request.toString(),key,g),StandardCharsets.UTF_8);
        if(key!=null&&raw.contains(key))throw new Problem("invalid");
        JSONObject response=new JSONObject(raw);
        if(zai&&!id.equalsIgnoreCase(response.optString("model")))throw new Problem("invalid");
        JSONObject choice=response.getJSONArray("choices").getJSONObject(0);
        JSONObject message=choice.getJSONObject("message");
        if(!"stop".equals(choice.optString("finish_reason"))||!message.isNull("tool_calls"))throw new Problem("invalid");
        return message.getString("content");
    }
    static JSONObject document(Context ctx,Uri uri)throws Exception{
        byte[] bytes;
        try(InputStream in=ctx.getContentResolver().openInputStream(uri)){bytes=read(in,8000000);}
        byte[] text=null;boolean images=false;
        try(ZipInputStream zip=new ZipInputStream(new ByteArrayInputStream(bytes))){
            ZipEntry entry;int count=0,total=0;
            while((entry=zip.getNextEntry())!=null){
                if(++count>300)throw new IOException();
                byte[] part=read(zip,entry.getName().equals("word/document.xml")?1000000:12000000);
                total+=part.length;
                if(total>22000000)throw new IOException();
                if(entry.getName().equals("word/document.xml"))text=part;
                if(entry.getName().startsWith("word/media/"))images=true;
            }
        }
        if(text==null)throw new IOException();
        XmlPullParser p=Xml.newPullParser();p.setFeature(XmlPullParser.FEATURE_PROCESS_DOCDECL,false);
        p.setInput(new ByteArrayInputStream(text),"UTF-8");
        StringBuilder b=new StringBuilder();boolean sub=false,sup=false;
        for(int event=p.next();event!=XmlPullParser.END_DOCUMENT;event=p.next()){
            if(event==XmlPullParser.START_TAG){
                String name=p.getName();
                if("vertAlign".equals(name)){
                    String value=p.getAttributeValue("http://schemas.openxmlformats.org/wordprocessingml/2006/main","val");
                    sub="subscript".equals(value);sup="superscript".equals(value);
                }
                if("t".equals(name)){
                    String t=p.nextText();
                    if(sub||sup)for(int j=0;j<t.length();j++){
                        char ch=t.charAt(j);b.append(ch>='0'&&ch<='9'?(sub?"₀₁₂₃₄₅₆₇₈₉":"⁰¹²³⁴⁵⁶⁷⁸⁹").charAt(ch-'0'):ch);
                    }else b.append(t);
                }
                if("br".equals(name))b.append('\n');
                if("tab".equals(name))b.append(' ');
            }else if(event==XmlPullParser.END_TAG){
                if("r".equals(p.getName())){sub=false;sup=false;}
                if("p".equals(p.getName()))b.append('\n');
            }
            if(b.length()>7500)throw new IOException();
        }
        if(b.toString().trim().isEmpty())throw new IOException();
        return new JSONObject().put("content",b.toString().trim()).put("images",images);
    }
}
