# FAZ 00 — Mevcut Durum Analizi ve Teknik Doğrulama

Sen kıdemli bir mobil oyun mimarı, React Native mühendisi ve OpenSimulator protokol uzmanı gibi çalış. Henüz büyük özellik kodlama. Önce mevcut repo ve teknolojik riskleri doğrula.

## Hedef

OpenSimulator'a bağlanacak React Native tabanlı 3D sosyal dünya istemcisinin teknik temellerini gerçek sürümlerle doğrulamak ve geliştirme kararlarını kayıt altına almak.

## Görevler

1. Repo kökünü, mevcut kodu, README'leri, package manager'ı ve git durumunu incele. Dosyaları silme veya yeniden oluşturma.
2. AGENTS.md ve docs klasörünü oku; çelişki varsa raporla.
3. OpenSimulator test grid sürümü/konfigürasyonu bilinmiyorsa `docs/decisions/OPEN_SIM_TEST_PROFILE.md` oluştur ve eksik alanları `TBD` olarak işaretle. Grid bilgisini uydurma.
4. `LibreMetaverse` güncel NuGet sürümü, .NET target framework, platform desteği, login/chat/movement/inventory/teleport API'leri ve lisansını resmi NuGet/GitHub kaynağından incele. En azından login + logout + movement + chat için küçük teknik spike planla.
5. React Native sürümü, New Architecture, Hermes ve Expo dev build/bare yaklaşımını karşılaştır. Native modüller nedeniyle Expo Go'ya kilitlenme.
6. `@react-three/native` ve `react-native-filament` güncel repo, lisans, New Architecture, Android/iOS destek, GLB, animation, texture ve build gereksinimlerini karşılaştır. Ayrıca `LibreMetaverse.Rendering.MeshFoundry` paketini incele: prim/sculpt/mesh geometry dönüşümü yapabiliyor mu, çıktıyı renderer-neutral DTO veya GLB/glTF olarak nasıl aktarabiliriz?
7. Android build ortamının gereksinimlerini; iOS için macOS/Xcode zorunluluğunu açıkla.
8. Gateway mimarisini doğrula: ASP.NET Core + LibreMetaverse per-agent session + WS normalized event bridge. Alternatifleri ve gateway darboğaz/risklerini belirt.
9. OpenSimulator Capabilities, EventQueue, LLUDP, login seed, region crossing ve avatar appearance risklerini resmi OpenSimulator docs üzerinden özetle.
10. Lisans uyumluluğu ve üçüncü taraf kütüphane envanteri çıkar.

## Teslimatlar

- `docs/decisions/TECH_STACK_DECISION.md`
- `docs/decisions/RENDERER_SPIKE_PLAN.md`
- `docs/decisions/OPEN_SIM_TEST_PROFILE.md`
- `docs/decisions/COMPATIBILITY_RISK_REGISTER.md`
- `docs/DEPENDENCIES_AND_LICENSES.md`

## Kurallar

- Bu fazda uygulama özelliği geliştirme; yalnız repo ve gerektiğinde küçük doğrulama spike'ları yap.
- Resmi kaynak bağlantısı ekle, kaynak tarihini not et.
- Dokümantasyonda bulunmayan API adlarını uydurma.
- Bir kütüphane için destek kanıtı yoksa `not verified` yaz.
- Faz raporunu `docs/phase-reports/PHASE-00.md` olarak oluştur.

## Kabul kriterleri

- Renderer kararı gerekçeli ve ölçülebilir kriterlere dayanıyor.
- Gateway/LibreMetaverse mimarisi riskleriyle birlikte belgelenmiş.
- Gerçek OpenSimulator grid üzerinde hangi testlerin yapılacağı tanımlanmış.
- Build ortamı ve iOS gereksinimleri açık.
- Sonraki faz için blokajlar ve varsayımlar görünür.
