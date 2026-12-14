package dev.malysh.cdz;

import android.util.Base64;
import java.io.IOException;
import java.nio.charset.StandardCharsets;
import java.time.LocalDate;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.spec.GCMParameterSpec;
import javax.crypto.spec.SecretKeySpec;
import org.json.JSONArray;
import org.json.JSONObject;

/** Read the portable format without a functioning WebView. Never imports executable content. */
final class NoteFile {
    static final int LIMIT=2500000;
    private static String text(JSONObject value,String name,int max)throws Exception{
        Object item=value.opt(name);
        if(item==null)return "";
        if(!(item instanceof String))throw new IOException();
        String s=((String)item).trim();
        if(s.length()>max||java.util.regex.Pattern.compile("[\\x00\\u202A-\\u202E\\u2066-\\u2069]").matcher(s).find())throw new IOException();
        return s;
    }
    static JSONArray read(byte[] file,String code)throws Exception{
        String raw=new String(file,StandardCharsets.US_ASCII);
        String digits=code.replaceAll("[-\\s]","");
        if(file.length>LIMIT||!digits.matches("(?i)[a-f0-9]{32}")||
           !raw.matches("CDZ3\\.[A-Za-z0-9+/]{16}\\.[A-Za-z0-9+/]+={0,2}"))throw new IOException();
        byte[] key=new byte[16];
        for(int i=0;i<16;i++)key[i]=(byte)Integer.parseInt(digits.substring(2*i,2*i+2),16);
        byte[] iv=Base64.decode(raw.substring(5,21),Base64.NO_WRAP);
        byte[] encrypted=Base64.decode(raw.substring(22),Base64.NO_WRAP);
        Cipher aes=Cipher.getInstance("AES/GCM/NoPadding");
        try{
            aes.init(Cipher.DECRYPT_MODE,new SecretKeySpec(key,"AES"),new GCMParameterSpec(128,iv));
        }finally{Arrays.fill(key,(byte)0);}
        aes.updateAAD("CDZ3.".getBytes(StandardCharsets.US_ASCII));
        byte[] decoded=aes.doFinal(encrypted);
        JSONObject data;
        try{data=new JSONObject(new String(decoded,StandardCharsets.UTF_8));}
        finally{Arrays.fill(decoded,(byte)0);}
        if(data.getInt("version")!=1)throw new IOException();
        JSONArray input=data.getJSONArray("rows"),rows=new JSONArray();
        if(input.length()==0||input.length()>75)throw new IOException();
        for(int j=0;j<input.length();j++){
            JSONObject in=input.getJSONObject(j);
            String date=text(in,"due",10),subject=text(in,"subject",100),task=text(in,"task",6000),
                answer=text(in,"answer",18000),mark=text(in,"mark",12);
            if(!LocalDate.parse(date).toString().equals(date)||subject.isEmpty()||task.isEmpty()||answer.isEmpty()||
                !(mark.isEmpty()||mark.equals("subject")||mark.equals("predicate")))throw new IOException();
            rows.put(new JSONObject().put("due",date).put("subject",subject).put("task",task).put("answer",answer)
                .put("mark",mark).put("why",text(in,"why",9000)).put("extra",text(in,"extra",9000)));
        }
        return rows;
    }
}
