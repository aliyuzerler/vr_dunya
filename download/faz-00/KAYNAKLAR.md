# Teknik Kaynaklar

Araştırma tarihi: 05 Aralık 2026. Paketleri kullanmadan önce sayfaların güncel durumunu tekrar kontrol edin.

## Faz 00 doğrulama düzeltmeleri (2026-12-05)

- **`@react-three/native` KULLANILAMAZ:** npm registry'de paket yok (HTTP 404); GitHub repo `pmndrs/native` son push 2026-01-25 itibarıyla durmuş. Three.js yolu için geçerli paket `@react-three/fiber` 9.8.2'dir (peer: `react-native >=0.78`, `expo-gl >=11`). Bkz. `docs/decisions/TECH_STACK_DECISION.md`.
- **LibreMetaverse sürümü:** güncel sürüm 3.5.0'dır (NuGet, 2026-12-05 kontrolü) — aşağıdaki tüm LibreMetaverse paket ailesi 3.5.0 olarak sabitlendi; `LibreMetaverse.Rendering.MeshFoundry` da 3.5.0 (aşağıdaki "3.3.x sürüm ailesi" notu bayattır).
- **MeshFoundry çıktısı:** GLB export'u doğrudan MeshFoundry'de değil, `LibreMetaverse.ModelFormats` paketindeki `GltfExporter` (`ToGlb()`) ile yapılır; Faz 00 spike'ında uçtan uca doğrulandı (`docs/phase-reports/PHASE-00.md`).

## OpenSimulator

- Capabilities: https://opensimulator.dev/wiki/Capabilities
- Communication Protocols: https://opensimulator.dev/wiki/Communication_Protocols
- Codebase Overview: https://opensimulator.dev/wiki/Codebase_overview
- Compatible Viewers: https://opensimulator.dev/wiki/Compatible_Viewers
- Appearance Troubleshooting: https://opensimulator.dev/wiki/Appearance_Troubleshooting
- Developer Documentation: https://opensimulator.dev/wiki/Developer_Documentation

## Protokol ve istemci kütüphanesi

- LibreMetaverse NuGet: https://www.nuget.org/packages/LibreMetaverse — 05.12.2026 kontrolünde 3.5.0; BSD-3-Clause; .NET 8+ ve .NET Standard 2.1 hedefleri listeleniyor.
- LibreMetaverse repo: https://github.com/cinderblocks/libremetaverse
- LibreMetaverse.Rendering.MeshFoundry: https://www.nuget.org/packages/LibreMetaverse.Rendering.MeshFoundry — prim, sculpt, mesh asset geometri çözümleme; 3.3.x sürüm ailesi. Export formatı/API ayrıca doğrulanmalı.
- LibreMetaverse geçmiş LibOpenMetaverse kökenli .NET istemci kütüphanesidir; grid ile gerçek login ve event akışlarını test etmeden bütün viewer işlevlerini desteklediğini varsayma.

## .NET destek durumu

- Microsoft .NET destek politikası: https://dotnet.microsoft.com/en-us/platform/support/policy
- .NET 8 ve .NET 9 desteği 10.11.2026 tarihinde sona erdi; .NET 10 LTS 14.11.2028 tarihine kadar destekleniyor. Yeni backend için .NET 10 LTS tercih et.

## React Native 3D

- React Three Native: https://github.com/pmndrs/native
- React Three Fiber docs: https://r3f.docs.pmnd.rs/getting-started/installation
- React Native Filament: https://github.com/margelo/react-native-filament
- Google Filament: https://github.com/google/filament

## Önemli notlar

- React Native 3D paketlerinin kurulum ve mimari uyumluluğu sürüme bağlıdır. New Architecture, Expo prebuild/dev client, Hermes, Android NDK, Xcode ve iOS minimum sürümünü Faz 00'da doğrulayın.
- React Three Native ve React Native Filament birer renderer'dır; OpenSimulator viewer protokolünü uygulamaz.
- OpenSimulator'ın resmi compatible viewer listesi mobilde tam 3D OpenSim viewer sunmaz; Mobile Grid Client metin tabanlı istemci olarak listelenir.
