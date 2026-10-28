// Secure storage for SatsangSpark.Core.AndroidKeystoreStore (refresh token, queued daily time).
// Values are encrypted with AES-256-GCM; the key is created inside the Android Keystore and never leaves it.
// The encrypted values live in this app's private SharedPreferences ("satsang_spark_secure"). If the key is gone
// (backup restored to another phone, Keystore reset), the value cannot be read: it is dropped and the user logs in again.
// Plain Android APIs only (min SDK 26): no third-party code.
package org.loyadham.satsangspark.secure;

import android.content.Context;
import android.content.SharedPreferences;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyPermanentlyInvalidatedException;
import android.security.keystore.KeyProperties;
import android.util.Base64;

import java.nio.charset.StandardCharsets;
import java.security.Key;
import java.security.KeyStore;
import java.security.UnrecoverableKeyException;

import javax.crypto.AEADBadTagException;
import javax.crypto.Cipher;
import javax.crypto.KeyGenerator;
import javax.crypto.SecretKey;
import javax.crypto.spec.GCMParameterSpec;

public final class SatsangSecureStore {
    private static final String KEYSTORE = "AndroidKeyStore";
    private static final String KEY_ALIAS = "satsang_spark_secure_v1";
    private static final String PREFS = "satsang_spark_secure";
    private static final String TRANSFORMATION = "AES/GCM/NoPadding";
    private static final int TAG_BITS = 128;

    private SatsangSecureStore() { }

    /** Encrypts and saves the value. False if it could not be saved (nothing is written in plain text). */
    public static synchronized boolean set(Context context, String name, String value) {
        try {
            Cipher cipher = Cipher.getInstance(TRANSFORMATION);
            cipher.init(Cipher.ENCRYPT_MODE, key());   // the Keystore picks a fresh random IV
            byte[] iv = cipher.getIV();
            byte[] sealed = cipher.doFinal(value.getBytes(StandardCharsets.UTF_8));
            String packed = Base64.encodeToString(iv, Base64.NO_WRAP) + ":" + Base64.encodeToString(sealed, Base64.NO_WRAP);
            return prefs(context).edit().putString(name, packed).commit();
        } catch (Exception e) {
            return false;
        }
    }

    /** The saved value, or null when there is none or it cannot be read any more. */
    public static synchronized String get(Context context, String name) {
        SharedPreferences prefs = prefs(context);
        String packed = prefs.getString(name, null);
        if (packed == null) return null;
        try {
            int split = packed.indexOf(':');
            if (split <= 0) throw new IllegalArgumentException("bad format");
            byte[] iv = Base64.decode(packed.substring(0, split), Base64.NO_WRAP);
            byte[] sealed = Base64.decode(packed.substring(split + 1), Base64.NO_WRAP);
            Cipher cipher = Cipher.getInstance(TRANSFORMATION);
            cipher.init(Cipher.DECRYPT_MODE, key(), new GCMParameterSpec(TAG_BITS, iv));
            return new String(cipher.doFinal(sealed), StandardCharsets.UTF_8);
        } catch (AEADBadTagException | KeyPermanentlyInvalidatedException | UnrecoverableKeyException | IllegalArgumentException e) {
            prefs.edit().remove(name).commit();   // sealed with a key this phone no longer has: it can never be read
            return null;
        } catch (Exception e) {
            return null;                          // a passing Keystore problem: keep it for the next start
        }
    }

    public static synchronized boolean delete(Context context, String name) {
        return prefs(context).edit().remove(name).commit();
    }

    public static synchronized boolean clear(Context context) {
        return prefs(context).edit().clear().commit();
    }

    private static SharedPreferences prefs(Context context) {
        return context.getApplicationContext().getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    private static SecretKey key() throws Exception {
        KeyStore keyStore = KeyStore.getInstance(KEYSTORE);
        keyStore.load(null);
        Key existing = keyStore.getKey(KEY_ALIAS, null);
        if (existing instanceof SecretKey) return (SecretKey) existing;
        KeyGenerator generator = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, KEYSTORE);
        generator.init(new KeyGenParameterSpec.Builder(KEY_ALIAS, KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .setKeySize(256)
                .build());
        return generator.generateKey();
    }
}
