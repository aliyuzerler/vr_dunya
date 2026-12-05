# Teknik Mimari

## Önerilen bileşenler

```text
React Native Mobile App
  ├─ Presentation / Navigation
  ├─ App State + Query Cache
  ├─ Auth & Account API Client
  ├─ Realtime WebSocket Client
  ├─ World State Adapter
  ├─ Renderer Adapter
  │    ├─ React Three Native prototype
  │    └─ Filament prototype (benchmark sonrası seçim)
  └─ Local cache / secure storage
          │ HTTPS + WebSocket
          ▼
ASP.NET Core (.NET 10 LTS) Gateway
  ├─ Auth / Account mapping
  ├─ OpenSim Session Manager
  ├─ LibreMetaverse Adapter (per agent session)
  ├─ World Event Normalizer
  ├─ Realtime WebSocket Hub
  ├─ Inventory / Friends / Chat adapters
  ├─ Wallet / Marketplace (later; separate bounded context)
  ├─ Rate limit / Moderation
  └─ PostgreSQL + optional Redis
          │ LLUDP + HTTP Capabilities / Event Queue
          ▼
OpenSimulator Grid
  ├─ Login service
  ├─ Region simulator(s)
  ├─ Asset service
  ├─ Inventory service
  └─ Grid services
```

## Neden Gateway?

OpenSimulator istemci protokolü UDP tabanlı viewer mesajları yanında HTTP Capabilities/Event Queue kullanır. Bu protokolü React Native JavaScript katmanında baştan yazmak güvenilirlik, circuit management, packet reliability, capability discovery ve reconnect bakımından yüksek risk taşır. Gateway'de .NET istemci kütüphanesi kullanmak protokol riskini tek yerde toplar.

## Session modeli

- Her authenticated mobile user için backend'de bir app session açılır.
- Kullanıcının izin verilen OpenSimulator hesabı/grid bilgisi server-side mapping ile bulunur.
- Gateway LibreMetaverse client/session oluşturur; login, circuit, region ve event akışını yönetir.
- Mobil istemciye OpenSimulator credential, seed capability URL, session key veya circuit code gönderilmez.
- Mobil istemci gateway access token'ı ve kendi session ID'si ile WebSocket açar.
- Gateway her inbound command için session ownership kontrolü yapar.
- Logout/revoke/timeout/reconnect işlemleri state machine ile yönetilir.

## Event sözleşmesi

Mobil uygulama OpenSimulator'ın düşük seviye paketlerini bilmez. Normalleştirilmiş event'leri alır:

- `session.state`
- `world.region.joined`
- `world.region.left`
- `world.object.upsert`
- `world.object.remove`
- `world.avatar.upsert`
- `world.avatar.remove`
- `world.avatar.transform`
- `chat.message`
- `inventory.snapshot` / `inventory.changed`
- `interaction.result`
- `teleport.state`
- `system.warning` / `system.error`

Komut örnekleri:

- `avatar.move`
- `avatar.look`
- `chat.send`
- `inventory.request`
- `interaction.request`
- `teleport.request`

Tüm event'lerde `eventId`, `sessionId`, `occurredAt`, `schemaVersion` bulunmalı. Mesajlar versiyonlanmalı.

## 3D renderer kararı

`WorldRenderer` arayüzü tanımla. Renderer implementasyonu dünya event'lerini renderable entity'lere dönüştürür.

Teknik spike'da şunları karşılaştır:

- `@react-three/native` / Three.js: ekosistem ve GLTF/GLB loader esnekliği; RN native GL entegrasyonunun sürüm uyumu doğrulanmalı.
- `react-native-filament`: native C++ renderer ve glb desteği; Fabric/New Architecture, Expo prebuild ve iOS/Android build uyumu gerçek cihazda denenmeli.

Seçim kriterleri: Android orta sınıf cihaz FPS, iPhone FPS, memory, loading time, glb animation, texture, touch picking, camera controls, native build reliability, contributor activity/license.

## OpenSimulator nesne temsili

LibreMetaverse ekosisteminde `LibreMetaverse.Rendering.MeshFoundry` paketi prim, sculpt ve mesh asset'lerinden yüz/normal/UV/skin-weight verisi içeren renderable geometry üretebildiğini belirtir. Faz 00'da güncel paket, API ve bağımlılıkları doğrula.

İlk prototip:
- `MeshFoundry` ile OpenSimulator prim/sculpt/mesh verisini çözümlemeyi dene.
- Üretilen geometriyi React Native renderer'a doğrudan .NET tipleri olarak taşımak yerine renderer-neutral mesh DTO veya cache'lenebilir GLB/glTF asset pipeline tasarla. MeshFoundry tek başına GLB export ediyor varsayma; mevcut export API'lerini doğrula, yoksa güvenli bir dönüştürme katmanı yaz.
- Temel box/sphere/cylinder gibi primleri procedural render etmek, ilk login/scene prototipi için fallback olabilir.
- Avatarları ilk sürümde GLB placeholder ile göster; OpenSim agent UUID ve transform ile eşleştir.
- Unsupported sculpt/texture/material için crash yerine fallback material kullan.
- Object updates birleştirilsin; uzak nesneler LOD/culling ile azaltılsın.

## Veri sorumluluğu

- OpenSimulator: dünya, agent, region, primitive/mesh asset ve grid-native inventory'nin otoritatif kaynağı.
- Uygulama DB: uygulama profili, session mapping, moderasyon, bildirim, uygulama tercihleri.
- Ekonomi servisi (sonraki faz): kendi wallet ledger/entitlement kayıtlarının otoritatif kaynağı. OpenSim money transfer ile çift yazma yapılacaksa reconciliation ve idempotency tasarlanmalı.
