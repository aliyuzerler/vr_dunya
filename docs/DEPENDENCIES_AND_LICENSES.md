# Bağımlılıklar ve Lisanslar Envanteri (DEPENDENCIES_AND_LICENSES.md)

- Doküman tarihi: 2026-12-05 (Faz 00)
- Doğrulama yöntemi: Tüm sürümler ve lisanslar 2026-12-05 tarihinde NuGet kayıt API'si, npm registry API'si veya doğrudan kaynak repo lisans dosyalarından okundu; her satırın "Kanıt" sütununda bağlantı ve kontrol tarihi yazılıdır. Kaynakta doğrulanamayan bilgi `not verified` olarak işaretlenir.
- Kural (AGENTS.md §3): Sürümler lockfile ile sabitlenir; yükseltme ayrı bir karar ve test gerektirir.

## 1. Backend (gateway) bağımlılıkları

| Paket | Sürüm | Lisans | Kanıt (erişim 2026-12-05) | Not |
|---|---|---|---|---|
| LibreMetaverse | 3.5.0 | BSD-3-Clause | NuGet nuspec: https://www.nuget.org/packages/LibreMetaverse | İstemci ailesi: Assets, Protocol, Transport, Types, StructuredData, Imaging.Abstractions (hepsi 3.5.0) + CoreJ2K 2.4.2.112 bağımlılığı; TFMs: net8.0/net9.0/net10.0/net481/netstandard2.1; net10.0 spike ile derlendi/çalıştı |
| LibreMetaverse.Rendering.MeshFoundry | 3.5.0 | BSD-3-Clause | NuGet nuspec: https://www.nuget.org/packages/LibreMetaverse.Rendering.MeshFoundry | `IRendering` implementasyonu; FacetedMesh üretimi spike'ta doğrulandı |
| LibreMetaverse.ModelFormats | 3.5.0 | BSD-3-Clause | NuGet: https://www.nuget.org/packages/LibreMetaverse.ModelFormats | `GltfExporter.ToGlb()` spike'ta doğrulandı; glTF 2.0/OBJ/Collada export, glTF/OBJ/Collada loader; bağımlılık: CoreJ2K |
| ASP.NET Core | .NET 10 (10.0.15 runtime) | MIT | https://github.com/dotnet/aspnetcore (LGPL olmayan MIT); .NET destek tablosu: https://dotnet.microsoft.com/en-us/platform/support/policy | .NET 10 LTS desteği 2028-11-14'e kadar; .NET 8/9 destek dışı (2026-11-10 itibarıyla, resmi tablo) |
| PostgreSQL | Sürüm Faz 02'de sabitlenir | PostgreSQL License (BSD benzeri permissive) | https://www.postgresql.org/about/licence/ | Sunucu; sürüm seçimi kurulum anında resmi kaynakla sabitlenir |
| Redis (opsiyonel) | Faz 02'de değerlendirilir | RSALv2/SSPL — **dikkat**: lisans OSS değil | https://redis.io/legal/licenses/ | AGENTS.md "gerekiyorsa Redis" — kullanılacaksa alternatifler (ör. Valkey, BSD-3) ile karşılaştırılıp Faz 02'de karar verilir; **not verified: seçim açık** |

## 2. Mobil (React Native) bağımlılıkları

| Paket | Sürüm | Lisans | Kanıt (erişim 2026-12-05) | Not |
|---|---|---|---|---|
| react-native | 0.88.1 | MIT | npm: https://registry.npmjs.org/react-native (2026-10-27) | New Architecture only (0.82+), Hermes V1 varsayılan (0.84+) |
| expo | SDK 58.1.1 | MIT | npm: https://registry.npmjs.org/expo (2026-12-02) | Development build + CNG/prebuild yaklaşımı (TECH_STACK_DECISION.md D2) |
| @react-three/fiber | 9.8.2 | MIT | npm: https://registry.npmjs.org/@react-three/fiber (2026-10-14) | Renderer aday A; peer: react-native ≥0.78, expo-gl ≥11, three ≥0.156 |
| three | 0.187.0 | MIT | npm + https://raw.githubusercontent.com/mrdoob/three.js/dev/LICENSE (2026-10-30) | Renderer aday A'nın motoru |
| react-native-filament | 1.11.0 | MIT | npm: https://registry.npmjs.org/react-native-filament (2026-05-27) | Renderer aday B; GLB doğrudan; eski+yeni mimari desteği (repo README) |
| react-native-worklets-core | 1.6.3 | MIT | npm: https://registry.npmjs.org/react-native-worklets-core | Aday B'nin zorunlu bağımlılığı |
| Google Filament (aday B'nin native motoru) | filament'a gömülü | Apache-2.0 | https://raw.githubusercontent.com/google/filament/main/LICENSE | native bağımlılık |
| bullet3 (aday B'nin fiziği) | react-native-filament'a gömülü | zlib (Extras/ThirdPartyLibs hariç) | https://raw.githubusercontent.com/bulletphysics/bullet3/master/LICENSE.txt | native bağımlılık; MVP'de fizik kullanımı planlı değil |
| ~~@react-three/native~~ | — | — | npm registry: **404**; repo pmndrs/native son push 2026-01-25 | **KULLANILMIYOR** — paket yayında değil (R12 riskinde kapatıldı) |

## 3. Test ve araç bağımlılıkları (planlanan; Faz 01'de sabitlenir)

| Araç | Sürüm politikası | Lisans | Not |
|---|---|---|---|
| Jest / React Native Testing Library | Faz 01/05'te sabitlenir | MIT | Birim + UI testleri |
| xUnit | .NET projesi ile birlikte | Apache-2.0 | Gateway birim testleri; `FakeGridClient` ile (ad alanı test yazımında doğrulanacak — `not verified`) |
| Maestro | Mobil E2E | Apache-2.0 | Login/connect/move/chat/reconnect senaryoları (docs/06) |
| Storybook for React Native | Kurulabilirse | MIT | UI bileşen kataloğu; kurulamazsa not edilir |
| TanStack/React Query, Zustand | Faz 01'de sabitlenir | MIT | D4 kararı |

## 4. Doğrulanamayan / `not verified` maddeler

- `FakeGridClient`'ın tam ad alanı ve ctor imzası: QUICK_REFERENCE.md'de belgeli, spike kapsamında derlenmedi → Faz 02'de test yazımında kaynak koddan doğrulanır.
- `react-native-filament` Animator API'sinin kesin imzaları: docs kılavuz adı doğrulandı (`Animator`), imzalar Faz 06 spike'ında kaynaktan çıkarılır.
- Redis/Valkey seçimi: Faz 02'de karşılaştırmalı karar.
- PostgreSQL kesin sürümü: Faz 02'de kurulum anında sabitlenir.
- `@react-three/fiber` + `expo-gl` kombinasyonunun gerçek cihaz performansı: Faz 06 spike ölçümü (tahmin yazılmaz).

## 5. Lisans uyumluluk analizi

- Projede kullanılan/planlanan tüm doğrudan bağımlılıklar **permissive** lisanslıdır: MIT, BSD-3-Clause, Apache-2.0, zlib, PostgreSQL License. Copyleft (GPL/AGPL/SSPL) zorunluluğu taşıyan doğrudan bağımlılık yoktur.
- Dikkat edilecek noktalar:
  - Redis lisansı (RSALv2/SSPL) OSS tanımlarıyla uyumlu sayılmaz; seçim Faz 02'de yapılır ve gerekirse Valkey (BSD-3-Clause) alternatifi değerlendirilir.
  - BSD-3-Clause ve Apache-2.0 NOTICE/attribution yükümlülükleri: dağıtımda lisans metinleri ve copyright notları korunmalı (üçüncü taraf lisans dosyası, Faz 15 release adımı).
  - LibreMetaverse telif notu: "Copyright © OpenMetaverse Developers 2008, 2017. Copyright © Sjofn LLC 2018-2026" — BSD-3-Clause'ın "isimle tanıtım yasağı" maddesi (nuspec'te de var) uyulacak.
  - Apache-2.0 (Filament): NOTICE dosyası korunmalı; patent hükümleri otomatik feragat sağlar.
- OpenSimulator wiki içeriği CC BY-SA 4.0 lisanslıdır; projede yalnızca **teknik bilgi** olarak kullanılır, wiki metni doğrudan koda/dokümana kopyalanmaz.
- Bu analiz hukuki görüş değildir; dağıtımdan önce Faz 14/15'te lisans taraması (`dotnet list package --vulnerable`, lisans denetim aracı) tekrarlanır.

## 6. Güvenlik notları

- Zafiyet taraması bağımlılıklar eklendikçe çalıştırılır: `dotnet list package --vulnerable` / `npm audit` (Faz 01'de otomasyona bağlanır).
- CoreJ2K 2.4.2.112 (JPEG2000 kodlayıcı/çözücü, LibreMetaverse'in bağımlılığı) görüntü çözme yüzeyindedir; asset indirme boyut/MIME limitleri docs/04 kurallarıyla uygulanır.
