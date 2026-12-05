# OpenSimulator Uyumluluk Stratejisi

## Temel protokol

OpenSimulator viewer iletişimi LLUDP ve HTTP tabanlı Capabilities/Event Queue kanallarını birlikte kullanır. Login servisinden region bilgisi ve seed capability edinilir; client circuit kurar, capability listesi ister ve desteklenen endpoint'leri kullanır. Bölge geçişi/teleport yeni region bilgisi ve yeni capability akışı gerektirebilir.

## Uyumluluk matrisi

Her özellik için `supported`, `partial`, `unsupported`, `not-tested` değerlerinden biri tutulmalı. Özelliğin grid ve OpenSimulator sürümüne bağlı olup olmadığı yazılmalı.

| Alan | İlk hedef | Not |
|---|---|---|
| Authentication / login | P0 | Gerçek test grid şart |
| Logout / session cleanup | P0 | Token ve agent session birlikte kapatılmalı |
| Region info | P0 | Sim name, handle, dimensions |
| Agent position/rotation | P0 | Authoritative state + interpolation |
| Basic primitive updates | P0 | Desteklenen shape alt kümesi |
| Chat | P1 | Kanal ve permission davranışını doğrula |
| Avatar presence | P1 | Placeholder GLB + UUID/transform |
| Inventory | P2 | Folder/item/capability desteği sürüme göre |
| Wearables / baked textures | P3 | Çok adımlı ve kırılgan görünüm pipeline'ı |
| Mesh / texture assets | P2 | Asset format, permissions ve caps doğrula |
| Animations / gestures | P2 | Animation state ve asset erişimi gerekir |
| Teleport / region crossing | P2 | Session state machine zorunlu |
| Voice | P4 | Ayrı voice service / viewer compatibility |
| Hypergrid | P4 | Ayrı test matrisi |

## Avatar appearance uyarısı

OpenSimulator avatar görünümü; wearable listesinin alınması, visual parameters, baked texture cache kontrolü, texture baking ve upload, diğer viewer'lara görünümün dağıtılması gibi çok aşamalı bir akış içerir. Bu nedenle yalnızca avatar UUID'si veya inventory öğelerini çekmek tam avatar görüntüleme anlamına gelmez.

MVP'de placeholder GLB avatar kullan. Sonraki fazda classic avatar pipeline için gerekli paket/capability ve asset formatlarını ayrı spike ile doğrula.

## Güvenilir kaynaklar

- OpenSimulator Capabilities: https://opensimulator.dev/wiki/Capabilities
- OpenSimulator Compatible Viewers: https://opensimulator.dev/wiki/Compatible_Viewers
- OpenSimulator Communication Protocols: https://opensimulator.dev/wiki/Communication_Protocols
- OpenSimulator Appearance Troubleshooting: https://opensimulator.dev/wiki/Appearance_Troubleshooting
- OpenSimulator Codebase Overview: https://opensimulator.dev/wiki/Codebase_overview
- LibreMetaverse: https://github.com/cinderblocks/libremetaverse (repo adresini ve aktif bakım durumunu Faz 00'da doğrula)
- NuGet LibreMetaverse: https://www.nuget.org/packages/LibreMetaverse

Not: Grid yöneticisinin kurduğu OpenSimulator sürümü ve etkin modüller desteklenen özellikleri etkiler. Resmi uyumluluk sayfası üçüncü taraf viewer yazılımlarının desteğinin OpenSimulator ekibi tarafından garanti edilmediğini belirtir.
