package dev.malysh.cdz;

import java.io.*;
import java.util.zip.ZipFile;
import java.net.URL;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.security.GeneralSecurityException;

public final class UpdateFeedTest {
    private static int count;
    private static void require(boolean valid){
        if(!valid)throw new AssertionError("Android update check "+(count+1));
        count++;
    }
    private static void reject(byte[] data,String key) throws Exception{
        try{UpdateFeed.verify(data,key);throw new AssertionError("Accepted invalid update");}
        catch(GeneralSecurityException expected){count++;}
    }
    public static void main(String[] args) throws Exception {
        String key;
        byte[] manifest;
        File apk;
        if(args.length==1){
            try(ZipFile sample=new ZipFile(args[0])){
                key=new String(UpdateFeed.read(sample.getInputStream(sample.getEntry("assets/verify.txt")),1024),StandardCharsets.US_ASCII).trim();
                manifest=UpdateFeed.read(sample.getInputStream(sample.getEntry("assets/test-update.txt")),2048);
                apk=Files.createTempFile("cdz-fixture-",".apk").toFile();
                apk.deleteOnExit();
                try(InputStream in=sample.getInputStream(sample.getEntry("assets/test-update.apk"));FileOutputStream out=new FileOutputStream(apk)){
                    UpdateFeed.transfer(in,out,70*1024*1024,null);
                }
            }
        }else{
            key=new String(Files.readAllBytes(new File("updates/verify.txt").toPath()),StandardCharsets.US_ASCII).trim();
            apk=new File(args[1]);
            if(args[0].equals("--online")){
                ByteArrayOutputStream data=new ByteArrayOutputStream();
                UpdateFeed.fetch(UpdateFeed.ADDRESS,data,2048,null);
                manifest=data.toByteArray();
            }else manifest=Files.readAllBytes(new File(args[0]).toPath());
        }
        UpdateFeed release=UpdateFeed.verify(manifest,key);
        require(release.code>30100&&release.address().equals("https://github.com/malysh-dev/Next/releases/download/v"+release.version+"/CDZ-Android.apk"));
        require(UpdateFeed.ADDRESS.equals("https://github.com/malysh-dev/Next/releases/latest/download/CDZ-Update.txt"));
        require(UpdateFeed.allowed(new URL(UpdateFeed.ADDRESS)));
        require(UpdateFeed.allowed(new URL(release.address())));
        require(!UpdateFeed.allowed(new URL("https://github.com/malysh-dev/CDZ/releases/latest/download/CDZ-Update.txt")));
        for(String bad:new String[]{"https://example.com","http://github.com/malysh-dev/Next/releases/a","https://github.com/elsewhere/releases/","https://github.com:123/malysh-dev/Next/releases/","https://a@github.com/malysh-dev/Next/releases/","file:///example"}){
            require(!UpdateFeed.allowed(new URL(bad)));
        }
        reject(new byte[0],key);reject(new byte[2500],key);
        String text=new String(manifest,StandardCharsets.US_ASCII);
        for(String prefix:new String[]{"version=","windows=","android=","signature="}){
            byte[] copy=manifest.clone();
            int index=text.indexOf(prefix)+prefix.length();
            copy[index]=(byte)(copy[index]=='5'?'6':'5');
            reject(copy,key);
        }
        if(args.length==2&&args[0].equals("--online")){
            try(FileOutputStream file=new FileOutputStream(apk)){
                UpdateFeed.fetch(release.address(),file,release.size,p->{});
            }
        }
        release.verifyFile(apk);count++;
        if(args.length==1){
            try(RandomAccessFile out=new RandomAccessFile(apk,"rw")){
                int initial=out.read();out.seek(0);out.write(initial^1);
            }
            try{release.verifyFile(apk);throw new AssertionError("Accepted modified APK");}
            catch(GeneralSecurityException expected){count++;}
        }
        System.out.println("PASS "+count+" Android update checks for "+release.version);
    }
}
