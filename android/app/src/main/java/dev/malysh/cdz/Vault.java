package dev.malysh.cdz;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
import java.io.File;
import java.io.FileOutputStream;
import java.nio.charset.StandardCharsets;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;
import org.json.JSONObject;

/** The native key never crosses the message port. Snapshots survive interrupted writes. */
final class Vault {
    private static final String ALIAS="cdz.device.3";
    private static SecretKey cached;
    private static SecretKey secret() throws Exception {
        if(cached!=null)return cached;
        KeyStore store=KeyStore.getInstance("AndroidKeyStore");
        store.load(null);
        cached=(SecretKey)store.getKey(ALIAS,null);
        if(cached==null){
            KeyGenerator gen=KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES,"AndroidKeyStore");
            gen.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM).setKeySize(256)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            cached=gen.generateKey();
        }
        return cached;
    }
    private static AtomicFile path(Context ctx,String key){
        return new AtomicFile(new File(ctx.getNoBackupFilesDir(),key+".bin"));
    }
    static synchronized void write(Context ctx,String key,String text)throws Exception{
        AtomicFile target=path(ctx,key);
        Cipher aes=Cipher.getInstance("AES/GCM/NoPadding");
        aes.init(Cipher.ENCRYPT_MODE,secret());
        aes.updateAAD(key.getBytes(StandardCharsets.UTF_8));
        byte[] iv=aes.getIV();
        if(iv.length!=12)throw new IllegalStateException();
        byte[] sealed=aes.doFinal(text.getBytes(StandardCharsets.UTF_8));
        FileOutputStream stream=target.startWrite();
        try{
            stream.write(iv);stream.write(sealed);target.finishWrite(stream);
        }catch(Exception e){target.failWrite(stream);throw e;}
    }
    static synchronized String read(Context ctx,String key)throws Exception{
        AtomicFile target=path(ctx,key);
        if(!target.getBaseFile().exists()&&!new File(target.getBaseFile().getPath()+".bak").exists())return "";
        byte[] sealed=target.readFully();
        if(sealed.length<28)throw new IllegalStateException();
        Cipher aes=Cipher.getInstance("AES/GCM/NoPadding");
        aes.init(Cipher.DECRYPT_MODE,secret(),new GCMParameterSpec(128,Arrays.copyOf(sealed,12)));
        aes.updateAAD(key.getBytes(StandardCharsets.UTF_8));
        return new String(aes.doFinal(sealed,12,sealed.length-12),StandardCharsets.UTF_8);
    }
    static synchronized void forget(Context c,boolean zai){path(c,zai?"zai":"access").delete();}
    static JSONObject summary(Context c){
        try{return new JSONObject(read(c,"summary"));}catch(Exception e){return new JSONObject();}
    }
}
