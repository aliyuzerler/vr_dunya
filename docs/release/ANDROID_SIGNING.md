# Android Release Signing ve Secret Yönetimi (Faz 15)

> prompts/15 Görev 4: "Keystore ve signing bilgilerini güvenli dış secret
> olarak yönet." **Kural: keystore, şifreler, parmak izleri repoya girmez.**

## 1. Yapılandırma şekli

Play Store yükleme imzası **upload keystore** ile yapılır; uygulama anahtarı
Play App Signing'te Google tarafında tutulur (önerilen yol).

Yerel/CI derleme, `apps/mobile/android/gradle.properties` üzerinden değil,
**ortam değişkenlerinden** okur (repo kalıbı):

```properties
# gradle.properties İÇİNE YAZILMAZ — yalnız ortam/CI secret'ları:
# ANDROID_STORE_FILE (CI'da base64 keystore dosyaya çözülür)
# ANDROID_STORE_PASSWORD
# ANDROID_KEY_ALIAS
# ANDROID_KEY_PASSWORD
```

`app/build.gradle` signingConfig'i bu değişkenler TANIMLIYSA etkinleşir;
tanımsızsa derleme **imzasız (debug-key'li değil) bundle** üretir — bu fazın
sandbox AAB derlemesi böyledir (görev 4 teslimatı: üretim imza anahtarı yoktur).

Not — sandbox deneyiminden (4 GB RAM makineler için, prebuild sonrası
`apps/mobile/android/gradle.properties`'e):

```properties
org.gradle.jvmargs=-Xmx1024m -XX:MaxMetaspaceSize=384m
kotlin.compiler.execution.strategy=in-process
org.gradle.workers.max=1
```
(aksi halde gradle daemon'u OOM ile ölür — "daemon disappeared").

## 2. CI örneği (GitHub Actions)

```yaml
- name: Keystore'u çöz (secret'tan)
  env:
    ANDROID_KEYSTORE: ${{ secrets.ANDROID_KEYSTORE_BASE64 }}
    ANDROID_STORE_PASSWORD: ${{ secrets.ANDROID_STORE_PASSWORD }}
    ANDROID_KEY_ALIAS: ${{ secrets.ANDROID_KEY_ALIAS }}
    ANDROID_KEY_PASSWORD: ${{ secrets.ANDROID_KEY_PASSWORD }}
  run: |
    echo "$ANDROID_KEYSTORE" | base64 -d > apps/mobile/android/app/upload.jks
    cd apps/mobile/android && ./gradlew bundleRelease
```

## 3. Kontrol listesi

- [ ] Keystore yedeklendi (kaybolursa Play'de kayıt geri alınamaz — upload
      anahtarı sıfırlanabilir, ama yine destek süreci).
- [ ] Şifreler parola yöneticisinde; ekip paylaşımı CI secret'larıyla.
- [ ] `git status`/gitleaks taramasında keystore/şifre YOK (Faz 15
      taraması temiz — .gitleaks.toml).
- [ ] Keystore parmak izi Play Console'a (upload) kayıtlı.
