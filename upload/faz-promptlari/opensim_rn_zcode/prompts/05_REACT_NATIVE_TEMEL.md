# FAZ 05 — React Native Mobil Uygulama Temeli

## Hedef

Android öncelikli, iOS uyumlu, Türkçe mobil uygulama iskeletini hazırla.

## Görevler

1. Faz 00/01 teknik kararına göre RN + TypeScript native build ortamını tamamla.
2. Navigation, theme, typography, spacing, i18n (tr-TR default), safe area ve responsive layout kur.
3. Ekranları oluştur: Splash, Login/Account Connect, Home/Lobby, World Loading, Profile, Friends, Settings.
4. Auth API client ve secure token storage ekle. OpenSim grid parolası/token/capability gibi bilgileri AsyncStorage'a düz metin koyma.
5. API state ve realtime state'i ayır. Server state için seçilen query library, client state için tek store kullan.
6. Connection status component oluştur: disconnected, connecting, connected, reconnecting, failed.
7. Error boundary, crash reporting adapter interface ve privacy-safe logging ekle.
8. Storybook RN uygunsa component katalogu oluştur.

## UI beklentisi

Modern, özgün sosyal oyun arayüzü; sade ve kaliteli. İlk sürümde gerçek 3D renderer bağlanmasa bile World Screen için net bir placeholder alanı bulunabilir; placeholder mock olduğu açıkça belirtilsin.

## Testler

- Login ekranı validation test.
- Navigation smoke tests.
- Token storage tests.
- Loading/error/offline state tests.
- Android debug build ve gerçek cihaz smoke test.

## Kabul

- Uygulama açılır, login akışı çalışır veya test auth ile açıkça mock olarak gösterilir.
- Türkçe localization hazır.
- Secret/token loglanmaz.
- Faz raporu oluşturulur.
