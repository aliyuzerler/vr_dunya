# iOS Archive / TestFlight Hazırlığı (Faz 15)

> prompts/15 Görev 5: "iOS archive/TestFlight hazırlığını macOS/Xcode
> ortamında yap; signing/profile secret'larını repoya koyma."
>
> **DÜRÜST DURUM:** Bu sandbox **Linux**'tur — Xcode/iOS archive BURADA
> YAPILAMAZ (Apple araç zinciri yalnız macOS'ta çalışır). Aşağıda
> (a) hazırlanmış yapılandırma, (b) CI'da macOS runner ile archive+TestFlight
> yükleme tanımı, (c) secret yönetimi kuralları vardır. Bu adımların
> BİRİ bile repoda gizli tutulması gereken bir şey içermez.

## 1. Yerel hazırlık (macOS'ta, geliştirici tarafından)

1. Gereksinimler: macOS 15+, Xcode 16+, Apple Developer Program üyeliği
   (dağıtım sertifikası + provisioning profile).
2. Prebuild: `npx expo prebuild -p ios` (repo kalıbı; bundle id App Store
   Connect'te kayıtlı olmalı).
3. Archive: `xcodebuild -workspace ios/*.xcworkspace -scheme <scheme>
   -configuration Release -archivePath build/App.xcarchive archive`.
4. TestFlight: `xcodebuild -exportArchive ...` ya da `fastlane pilot upload`
   (aşağıdaki CI tanımıyla aynı adımlar).

## 2. CI tanımı (macOS runner) — GitHub Actions

Aşağıdaki iş, `main` etiketlendiğinde TestFlight'a ön derleme yükler
(ilk kurulumda `match` ya da manuel sertifika/provision kurulumu gerekir;
`IOS_*` secret'ları GitHub Actions ortamından gelir — repoda ASLA):

```yaml
# .github/workflows ios-testflight — bu dosya repo dışı örnektir; kurulumda
# eklenir. Adımlar:
jobs:
  testflight:
    runs-on: macos-15
    steps:
      - uses: actions/checkout@v4
      - run: npm --prefix apps/mobile install --no-audit --no-fund
      - run: npx expo prebuild -p ios
      - name: Archive + upload
        env:
          IOS_TEAM_ID: ${{ secrets.IOS_TEAM_ID }}
          IOS_SIGNING_KEY: ${{ secrets.IOS_P12_BASE64 }}      # dağıtım sertifikası
          IOS_PROFILE: ${{ secrets.IOS_PROFILE_BASE64 }}      # provisioning profile
          APP_STORE_KEY: ${{ secrets.APPSTORE_API_KEY }}     # App Store Connect API
        run: |
          # secret'ları anahtar zincirine kur (xcrun keychain / fastlane match)
          xcodebuild archive -workspace apps/mobile/ios/*.xcworkspace \
            -scheme App -configuration Release -archivePath build/App.xcarchive
          xcodebuild -exportArchive -exportOptionsPlist ExportOptions.plist ...
          # TestFlight: fastlane pilot upload (App Store Connect API key)
```

## 3. Secret kuralları (kontrol listesi)

- [ ] P12 dağıtım sertifikası, provisioning profile, App Store Connect API
      anahtarı: **yalnız CI secret'larında** (base64). Repoya/commit'e ASLA.
- [ ] `.gitignore` doğrulaması: `*.p12`, `*.mobileprovision`,
      `ios/build` hariç tutuldu (prebuild çıktısı `apps/mobile/ios` yalnız
      CI'da üretilir — bu repoya işlenmez; Android prebuild klasörüyle
      aynı politika için ANDROID_SIGNING.md).
- [ ] Yerelde `defaults write com.apple.dt.Xcode IDEPackageSupportUseBuiltinSCM ...`
      tarzı geliştirici ayarları repoya girmez.
- [ ] TestFlight beta review notu: dış testere ön sürüm önce beta incelemesinden
      geçer (yalnız kendi ekibin iç testiyse gerekmez).

## 4. Bu fazda tamamlananlar

- iOS prebuild yapılandırması repo kalıbıyla uyumlu (Expo prebuild —
  `app.json`).
- Archive/TestFlight komut zinciri yukarıda belgelendi + secret listesi.
- **Yürütme:** macOS gerektirdiğinden bu fazda YAPILAMADI (blocker:
  ortam). Apple hesabı/cert bilgisi kullanıcı tarafında olup bu repoya
  girmez.
