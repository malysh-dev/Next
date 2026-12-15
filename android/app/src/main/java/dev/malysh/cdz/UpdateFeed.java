package dev.malysh.cdz;

import java.io.*;
import java.util.Base64;
import java.math.BigInteger;
import java.net.*;
import java.security.*;
import java.security.spec.RSAPublicKeySpec;
import java.nio.charset.StandardCharsets;
import java.util.regex.*;
import javax.net.ssl.HttpsURLConnection;

// The only channel is the latest public release. The signed contents are not executable instructions.
final class UpdateFeed {
    private static final String RELEASE_PATH="/malysh-dev/Next/releases/";
    static final String ROOT="https://github.com"+RELEASE_PATH;
    static final String ADDRESS=ROOT+"latest/download/CDZ-Update.txt";
    private static final Pattern FORMAT=Pattern.compile("\\ACDZ Update 1\\nversion=([1-9][0-9]{0,2}\\.(?:0|[1-9][0-9]?)\\.(?:0|[1-9][0-9]?))\\nwindows=([1-9][0-9]{0,8}) ([a-f0-9]{64})\\nandroid=([1-9][0-9]{0,8}) ([a-f0-9]{64})\\nsignature=([A-Za-z0-9+/]{512})\\n\\z");
    final int code,size;
    final String version,hash;
    final byte[] signed;
    private UpdateFeed(Matcher fields,byte[] file) throws GeneralSecurityException {
        version=fields.group(1);
        String[] parts=version.split("\\.");
        code=Integer.parseInt(parts[0])*10000+Integer.parseInt(parts[1])*100+Integer.parseInt(parts[2]);
        size=Integer.parseInt(fields.group(4));
        int win=Integer.parseInt(fields.group(2));
        if(win<10*1024*1024||win>180*1024*1024||size<102400||size>70*1024*1024)throw new GeneralSecurityException();
        hash=fields.group(5);
        signed=file;
    }
    String address(){return ROOT+"download/v"+version+"/CDZ-Android.apk";}
    static UpdateFeed verify(byte[] bytes,String key) throws GeneralSecurityException {
        if(bytes==null||bytes.length>2048)throw new GeneralSecurityException();
        String text=new String(bytes,StandardCharsets.US_ASCII);
        Matcher fields=FORMAT.matcher(text);
        if(!fields.matches())throw new GeneralSecurityException();
        BigInteger n=new BigInteger(1,Base64.getDecoder().decode(key));
        if(n.bitLength()!=3072)throw new GeneralSecurityException();
        Signature sig=Signature.getInstance("SHA256withRSA");
        sig.initVerify(KeyFactory.getInstance("RSA").generatePublic(new RSAPublicKeySpec(n,BigInteger.valueOf(65537))));
        sig.update(text.substring(0,text.indexOf("signature=")).getBytes(StandardCharsets.US_ASCII));
        if(!sig.verify(Base64.getDecoder().decode(fields.group(6))))throw new GeneralSecurityException();
        return new UpdateFeed(fields,bytes);
    }
    interface Watch {
        void progress(int percent) throws IOException;
    }
    interface Connection {
        URLConnection open(URL url) throws IOException;
    }
    static boolean allowed(URL u){
        if(!u.getProtocol().equals("https")||u.getUserInfo()!=null||u.getRef()!=null||u.getPort()!=-1&&u.getPort()!=443)return false;
        switch(u.getHost()){
            case "github.com":return u.getPath().startsWith(RELEASE_PATH)&&!u.getPath().contains("/../");
            case "release-assets.githubusercontent.com":
            case "objects.githubusercontent.com":
            case "github-releases.githubusercontent.com":return true;
            default:return false;
        }
    }
    static byte[] read(InputStream source,int limit) throws IOException {
        try(InputStream in=source;ByteArrayOutputStream bytes=new ByteArrayOutputStream()){
            transfer(in,bytes,limit,null);
            return bytes.toByteArray();
        }
    }
    static void transfer(InputStream in,OutputStream out,int limit,Watch watch) throws IOException {
        byte[] buffer=new byte[Math.min(65536,limit)];
        int n,total=0,previous=-1;
        while((n=in.read(buffer))!=-1){
            total+=n;
            if(total>limit||Thread.currentThread().isInterrupted())throw new IOException();
            out.write(buffer,0,n);
            int pct=(int)(total*100L/limit);
            if(watch!=null&&pct/4>previous){previous=pct/4;watch.progress(pct);}
        }
        if(total==0||watch!=null&&total!=limit)throw new EOFException();
    }
    static void fetch(String uri,OutputStream out,int limit,Watch watch) throws IOException,GeneralSecurityException {
        fetch(uri,out,limit,watch,URL::openConnection);
    }
    static void fetch(String uri,OutputStream out,int limit,Watch watch,Connection connection) throws IOException,GeneralSecurityException {
        URL address=new URL(uri);
        for(int i=0;i<5&&allowed(address);i++){
            HttpsURLConnection con=(HttpsURLConnection)connection.open(address);
            try{
                con.setInstanceFollowRedirects(false);con.setConnectTimeout(18000);con.setReadTimeout(25000);
                con.setUseCaches(false);
                con.setRequestProperty("User-Agent","CDZ-Update");
                con.setRequestProperty("Accept-Encoding","identity");
                int code=con.getResponseCode();
                if(code==301||code==302||code==303||code==307||code==308){
                    String location=con.getHeaderField("Location");
                    if(location==null)throw new IOException();
                    address=new URL(address,location);continue;
                }
                if(code!=200)throw new IOException();
                if(con.getContentLengthLong()>limit)throw new GeneralSecurityException();
                try(InputStream in=con.getInputStream()){transfer(in,out,limit,watch);}
                return;
            }finally{con.disconnect();}
        }
        throw new GeneralSecurityException();
    }
    void verifyFile(File apk) throws IOException,GeneralSecurityException {
        if(!apk.isFile()||apk.length()!=size)throw new GeneralSecurityException();
        MessageDigest sha=MessageDigest.getInstance("SHA-256");
        try(InputStream in=new FileInputStream(apk)){
            byte[] buf=new byte[65536];
            int n;
            while((n=in.read(buf))!=-1)sha.update(buf,0,n);
        }
        if(!new BigInteger(hash,16).equals(new BigInteger(1,sha.digest())))throw new GeneralSecurityException();
    }
}
