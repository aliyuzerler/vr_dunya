# AGENTS.md — ZCode Proje Kuralları

## 1. Proje amacı

OpenSimulator ile uyumlu, Club Cooee benzeri sosyal sanal dünya deneyimi sağlayan, React Native tabanlı Android/iOS istemcisi ve bu istemciyi OpenSimulator'a bağlayan güvenli backend gateway geliştirmek.

Ürün; avatar, 3D mekân, çok oyunculu hareket, sohbet, arkadaşlık, envanter, etkileşim, animasyon ve ilerleyen aşamalarda mağaza/sanal ekonomi özelliklerini hedefler.

## 2. Değişmez mimari kararlar

1. OpenSimulator sunucusu oyun istemcisi değildir; mobil uygulama ayrı geliştirilir.
2. React Native uygulaması OpenSimulator LLUDP protokolünü doğrudan TypeScript'te uygulamak zorunda bırakılmayacak. İlk tercih, ASP.NET Core Gateway içinde LibreMetaverse ile viewer-protokol adaptasyonudur.
3. Mobil istemci Gateway ile HTTPS ve WebSocket üzerinden konuşur. OpenSimulator UDP/HTTP viewer protokolü gateway tarafında kalır.
4. Gateway kullanıcı oturumlarını güvenli biçimde OpenSimulator agent oturumlarına bağlar. Kullanıcı OpenSimulator parolasını uygulama loglarına, analytics'e veya düz metin depoya yazma.
5. 3D motor, `WorldRenderer` / renderer adapter arkasında soyutlanır. İlk teknik fazda `@react-three/native` (Three.js) ve `react-native-filament` karşılaştırılır. Karşılaştırma yapılmadan bağımlılığı tüm uygulamaya yayma.
6. İlk MVP tam Firestorm/Second Life viewer uyumluluğu iddiasında bulunmaz. Sadece doğrulanmış protokol ve içerik alt kümesini destekler.
7. OpenSimulator'ın avatar appearance/wearables/baked texture akışı karmaşıktır. MVP'de önce yerel GLB avatar ve server'dan alınan agent transform/animasyon durumu kullan; tam wearables uyumluluğu ayrı fazdır.
8. OpenSimulator para modülü ile uygulama cüzdanını aynı sistem kabul etme. Uygulama ekonomisi ayrı servis ve ledger olarak tasarlanır; çift kayıt ve idempotency zorunludur.
9. İlk sürümde gerçek paraya dönüşüm, oyuncular arası nakit çekimi veya blockchain/token özelliği ekleme.
10. Oyun içi dijital ürün ödemeleri için Apple/Google mağaza politikaları ve yerel mevzuat ayrıca doğrulanmadan ödeme entegrasyonu yapma.

## 3. Teknoloji tercihleri

- Mobil: React Native, TypeScript, React Navigation veya Expo Router (kararı Faz 00'da teknik uygunlukla ver), React Query/TanStack Query, Zustand veya Redux Toolkit (tek state çözümü seç).
- Native build: Expo Go'ya bağımlı kalma. Native modül gereksinimleri nedeniyle Development Build / prebuild veya bare React Native kullan. Seçimi Faz 00'da raporla.
- 3D: `@react-three/native` + Three.js veya `react-native-filament`; ölçüm ve cihaz testi olmadan nihai karar verme.
- Backend: ASP.NET Core, C#, OpenAPI, WebSocket. Paket hazırlanma tarihi 05.12.2026 itibarıyla .NET 10 LTS tercih edilir; Microsoft .NET 8 ve .NET 9 desteği 10.11.2026 tarihinde sona ermiştir. ZCode Faz 00’da güncel destek tablosunu tekrar doğrulamalı.
- OpenSimulator protokol adaptörü: LibreMetaverse. Güncel NuGet sürümünün .NET hedefleri ve bağımlılıkları Faz 00’da doğrulanır.
- DB: PostgreSQL. Cache/pub-sub gerekiyorsa Redis.
- Test: Jest, React Native Testing Library, .NET xUnit, integration tests, Maestro (mobil E2E). Storybook for React Native kullanılabiliyorsa UI component kataloğu kur. Playwright yalnızca varsa web yönetim paneli/API dokümantasyonu için.

Sürüm numaralarını prompt içinde sabit varsayma. Başlamadan önce resmi dokümantasyon ve uyumluluk matrisini kontrol et; çalışan sürümleri lockfile ile sabitle.

## 4. Repo ve kod standardı

- TypeScript strict açık olmalı.
- C# nullable reference types açık olmalı.
- ESLint, Prettier, EditorConfig ve .NET format/analyzer kullan.
- Her modülün tek sorumluluğu olsun.
- UI bileşenleri API, OpenSimulator ve 3D engine ayrıntılarını doğrudan bilmesin.
- `apps/mobile`, `services/gateway`, `packages/contracts`, `docs`, `tests` gibi açık klasör sınırları kullan.
- DTO ve event sözleşmelerini `packages/contracts` veya eşdeğer tek kaynakta tut.
- Generated code'u elle değiştirme.
- Gizli anahtar, token, parola veya gerçek kullanıcı verisi repoya koyma.
- `.env.example` ekle; gerçek `.env` dosyalarını gitignore'a al.
- Her kritik akışta structured logging, correlation ID ve hata kodu kullan.

## 5. OpenSimulator uyumluluk kuralları

- Login response içindeki sim/region bilgisi ve seed capability URL'leri geçici oturum verisidir; herkese açık loglara yazma.
- Capabilities adreslerini hardcode etme. Login/seed akışında grid'in sağladığı capability listesini keşfet ve yalnız desteklenenleri kullan.
- UDP paket kaybı, reliable message retransmission, sequence/ack ve circuit/session lifecycle konularını LibreMetaverse'in sağladığı mekanizma üzerinden yönet; elle ikinci bir UDP stack kurma.
- Gateway reconnect, teleport ve region-crossing olaylarını ayrı state machine olarak modelle.
- Her OpenSimulator grid'in aynı capability setini desteklediğini varsayma.
- Her özellik için destek matrisi tut: `supported`, `partial`, `unsupported`, `not-tested`.
- Bilinmeyen paket veya capability geldiğinde uygulamayı çökertme; logla, ignore/fallback uygula.
- Asset/texture/mesh indirmelerinde boyut sınırı, timeout, cache ve MIME doğrulaması uygula.
- Kullanıcıdan gelen LSL/OSSL script veya avatar asset'ini güvenilir backend komutu olarak çalıştırma.

## 6. Güvenlik

- JWT veya kısa ömürlü access token + refresh token kullan; refresh rotation ve revoke destekle.
- WebSocket handshake kimlik doğrulaması yap; her event için authorization kontrol et.
- Kullanıcı yalnız kendi OpenSimulator agent session'ını yönetebilmeli.
- Wallet/marketplace işlemleri sunucuda doğrulanmalı; istemci bakiyesi güvenilir değildir.
- Ledger değişmez olmalı; debit/credit işlemleri transaction içinde, idempotency key ile yürütülmeli.
- Rate limit: login, chat, friend request, movement commands, wallet ve marketplace.
- XSS, injection, IDOR, replay, mass assignment ve websocket flood senaryolarını test et.
- Chat moderation: block, mute, report, spam detection ve audit trail.
- Kişisel veriyi asgari topla; retention ve account deletion akışını tasarla.

## 7. Performans

- Hedef cihaz sınıflarını tanımla; düşük/orta/yüksek profil benchmark yap.
- 3D sahneye her OpenSim primini sınırsız yükleme. Mesafe tabanlı görünürlük, LOD, texture cache, object batching ve update coalescing değerlendir.
- Ağ event'lerini UI render döngüsüne doğrudan bağlama; state store ve interpolation katmanı kullan.
- Avatar hareketini tahmin/ interpolation ile yumuşat; authoritative state gateway/OpenSim kaynaklı olsun.
- JS thread'de uzun süren mesh decode, texture processing veya packet parse çalıştırma.
- Hedef FPS, memory, startup time ve network latency ölçülmeden performans iddiasında bulunma.

## 8. UI/UX

- Türkçe ilk dil; tüm metinler i18n anahtarlarıyla tanımlansın.
- Mobil tek elle kullanım, güvenli alanlar, landscape/portrait davranışı ve erişilebilir dokunma alanları dikkate alınsın.
- 3D dünyada HUD sade olsun: hareket kontrolü, etkileşim, sohbet, profil, envanter ve harita.
- Görsel tasarım modern, özgün ve telif açısından temiz olsun. Club Cooee/Second Life marka görsellerini veya assetlerini kopyalama.
- Loading, empty, offline, reconnect, permission denied ve error state'leri tasarla.

## 9. ZCode çalışma disiplini

Her fazda:
1. İlgili dokümanları ve mevcut repo kodunu oku.
2. Mevcut durum / açıklar / bağımlılıklar raporu çıkar.
3. Faz için küçük uygulanabilir planı göster.
4. Uygula; sadece ilgili kapsamda dosya değiştir.
5. Test, lint, typecheck, build çalıştır.
6. Testleri geçemeyen fazı tamamlandı olarak işaretleme.
7. `docs/phase-reports/PHASE-XX.md` raporu üret.
8. Bir sonraki faza geçme; kullanıcı veya proje akışı sonraki promptu başlatana kadar dur.

Eksik bilgi varsa önce repo, resmi kaynak ve çalışan testlerle doğrula. Sahte API, uydurma OpenSimulator paketi, placeholder başarı mesajı veya mock veriyi gerçek entegrasyon gibi sunma. Demo için mock kullanılıyorsa açıkça `mock` olarak etiketle ve gerçek entegrasyon testini ayrı tut.

## 10. Her fazın zorunlu teslimatı

- Kod ve yapılandırma.
- Testler ve test çıktısı özeti.
- Güncellenen README / mimari doküman.
- Bilinen sorunlar ve uyumluluk notları.
- `docs/phase-reports/PHASE-XX.md`.
- Çalıştırma / doğrulama komutları.
