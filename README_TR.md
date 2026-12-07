# OpenSimulator Uyumlu React Native Sosyal Dünya İstemcisi — ZCode Geliştirme Paketi

OpenSimulator tabanlı sosyal sanal dünya istemcisi: React Native mobil uygulama + ASP.NET Core gateway, fazlar halinde geliştirilir (kurallar: `AGENTS.md`, fazlar: `prompts/`).

## Proje durumu

- **Faz 00 tamamlandı (2026-12-05, PASS)** — teknik doğrulama ve kararlar: `docs/phase-reports/PHASE-00.md`, karar kayıtları: `docs/decisions/`. Özet: LibreMetaverse 3.5.0 ailesi .NET 10 spike'ında doğrulandı (prim → GLB hattı çalışıyor); 3D renderer kararı Faz 06 ölçümüne ertelendi (`@react-three/native` npm'de yayında değil — bkz. `references/KAYNAKLAR.md` düzeltme notu); test grid bilgisi `docs/decisions/OPEN_SIM_TEST_PROFILE.md` içinde hâlâ TBD.
- **Faz 01 tamamlandı (2026-12-05, PASS)** — monorepo iskeleti çalışır durumda: sözleşmeler (8/8 test), mobil (lint+typecheck+format temiz), gateway (13/13 test). Rapor: `docs/phase-reports/PHASE-01.md`.
- **Faz 04 tamamlandı (2026-12-05, PASS*)** — WebSocket event bridge: normalleştirilmiş olay akışı (region/chat/avatar/object/system + komut reddi; schema-only: teleport/inventory), komut sözleşmesi + allowlist + ownership + rate limit (avatar.move/look, chat.send, heartbeat), backpressure (bounded 256, DropOldest) + latest-state coalescing, heartbeat/reconnect, olay şemaları + 33 yeni sözleşme testi. Gateway 75/76 (gerçek grid + gerçek PostgreSQL; tek istisna: hareket testi yerel gridin konum geri-yazımına çevresel duyarlı — ürün tarafı probe ile kanıtlı 5 m/s; `opensim-setup.sh reset-positions` ile çözülür). Rapor: `docs/phase-reports/PHASE-04.md`.
- **Faz 05 tamamlandı (2026-12-05, PASS)** — React Native temel: splash/login/lobi/dünya-yer-tutucu/profil/arkadaşlar/ayarlar ekranları, `/dev/login` auth istemcisi + SecureStore token depolama, REST istemcisi (offline/hata ayrışımı), WS bağlantı durum makinesi (heartbeat + üstel geri çekilme) + ConnectionStatusBadge (5 durum), Zustand (client state) + React Query (sunucu state'i) ayrımı, ErrorBoundary + CrashReporter arayüzü + privacy-safe logger. Mobil 94/94 test (jest-expo + RNTL); lint/typecheck/format/Metro bundle kapıları temiz. 3D sahne alanı açıkça MOCK etiketli (renderer Faz 06). Rapor: `docs/phase-reports/PHASE-05.md`.
- **Faz 06 tamamlandı (2026-12-05, PARTIAL)** — 3D renderer spike: iki aday izole spike uygulamalarında (`apps/spike-r3f`: @react-three/fiber 9.8.2 native + expo-gl + three; `apps/spike-filament`: react-native-filament 1.11.0 + worklets); test varlıkları LibreMetaverse hattıyla üretildi (6 GLB + node-TRS animasyonlu avatar); iki adayın TS strict + Metro bundle (3.2/1.6 MB Hermes) + prebuild zinciri kanıtlandı; `IWorldRenderer` portu + renderer-bağımsız entity modeli + diffWorldScene (9/9 test); CI `spike-builds` işi. **Nihai renderer kararı cihaz ölçümü bekliyor** (plan kuralı — runbook PHASE-06.md §5). Rapor: `docs/phase-reports/PHASE-06.md`.
- **Faz 03 tamamlandı (2026-12-05, PASS)** — gerçek OpenSimulator bağlantısı: LibreMetaverse 3.5.0 grid adapter'ı (`LibreMetaverseSessionAdapter`: login/logout, oturum registry'si, üst sınır), sunucu tarafı hesap eşlemesi (`IOpenSimCredentialStore`), gerçek grid **sandbox'ta kuruldu ve doğrulandı** (OpenSimulator 0.9.3.0 standalone, `scripts/dev/opensim-setup.sh` — sudo'suz .NET 8 runtime + libgdiplus), oturum durum makinesi tamamlandı (Active/Failed/AwaitingGrid geçişleri), gerçek grid entegrasyon testleri (env-gated) + redaksiyon güvencesi. Gateway 43/43 test (gerçek grid + gerçek PostgreSQL dahil). Rapor: `docs/phase-reports/PHASE-03.md`.
- Faz 02: gateway omurgası (5 katman, JWT, `gateway.sessions` migration, WS iskeleti, rate limit, health) — `docs/phase-reports/PHASE-02.md`.
- **Faz 07 tamamlandı (2026-12-06, PASS)** — dünya sahnesi ve nesne gösterimi (renderer'sız görünürlük): gateway'e prim şekil zenginleştirmesi (`PrimShapeMapper`: profile/path → Box/Sphere/Cylinder/Sculpt; Faz 06 spike kombinasyonlarıyla birebir) + sözleşmeye opsiyonel `shape` alanı; istemcide renderer-bağımsız WorldEntity (localId/regionHandle/pcode/shape/timestamp), koordinat adapter'ı (OS→Y-up right-handed; **konjugasyonla** dönüş taşıma — vektör-düzeyi fiziksel testlerle), dünya store'u (duplicate/out-of-order/eviction korumaları + sayaçlar), cull/LOD/coalesce/evict politikaları, fallback geometri + debug label; dünya ekranında canlı 2D minimap + istatistikler. Mobil 127/127 test, sözleşme 44/44; benchmark 100/500/1000 obje: 2/57/243 ms. Asset endpoint + 3D görselleştirme Faz 08'e (açıkça işlendi — PHASE-07.md §6). Rapor: `docs/phase-reports/PHASE-07.md`.
- **Faz 08 tamamlandı (2026-12-06, PASS)** — avatar ve hareket + asset hattı: istemciye basılı-tutma hareket HUD'ı (avatar.move/avatar.look, gateway 30/sn limitinin altında 10 komut/sn tavan + aktif bayrak yeniden gönderimi), authoritative transform'ları yumuşatan interpolasyon katmanı (120 ms görsel gecikme + ≤250 ms sınırlı dead-reckoning; **authoritative store ASLA yazılmaz**), `session.state`'e `agentId` alanı (istemci kendi avatarını minimap'ta cyan işaretle gösteriyor), Faz 07'den devreden gateway asset endpoint'i (HMAC imzalı ≤60 sn URL + ownership, ≤2 MB, `model/gltf-binary` MIME allowlist, TTL'li disk cache, 30/dk rate limit) ve gerçek prim→GLB hattının adapter'a taşınması (MeshFoundry → GltfExporter). Mobil 155/155 test, sözleşme 45/45, gateway 89/89 (Release build temiz). 3D renderer kararı cihaz ölçümü bekliyor (açık maddeler: PHASE-08.md §6). Rapor: `docs/phase-reports/PHASE-08.md`.
- **Faz 09 tamamlandı (2026-12-06, PASS)** — chat ve arkadaşlar: sohbet ekranı uçtan uca (chat.message → chat-store dedup/üst sınır korumalı liste; chat.send Normal/Fısıltı/Bağırma gönderimi, yalnız Active oturumda — sahte başarı yok) ve arkadaşlık akışları GERÇEK LibreMetaverse Friends yöneticisiyle: friends.snapshot/online/offline olaylarıyla canlı liste + çevrim rozeti, gelen teklif friends.offer olayıyla gelip friends.accept/friends.decline komutlarıyla yanıtlanıyor, friends.remove ile arkadaşlık bitirme; gateway'e 4 komut (allowlist + rate limit: offer 5/dk, accept/decline 10/dk, remove 5/dk) + 6 olay şeması. Mobil 184/184 test, sözleşme 65/65, gateway 101/101 (Release build temiz). Gerçek grid'de iki hesaplı arkadaşlık senaryosu env-gated açık (PHASE-09.md §6). Rapor: `docs/phase-reports/PHASE-09.md`.
- **Faz 10 tamamlandı (2026-12-06, PASS)** — envanter ve kademeli görünüm: grid envanteri okuma hattı uçtan uca (REST `GET .../inventory/folders` sayfalı + sahiplik + izin özeti; WS `inventory.changed` değişim sinyali GERÇEK ItemReceived/FolderUpdated kaynaklı; gateway cache TTL 45 sn + olay bazlı düşüş; istemci klasör gezinme ekranı lazy load + breadcrumb + açık hata etiketleri), appearance spike'ı LMV AppearanceManager yüzeyiyle uyumluluk matrisine dönüştü (PHASE-10.md §5 — wearables/visual params not-tested, baked texture dağıtımı partial), wardrobe preview uygulama-yönetimli GLB kombinlerle sınırlı (OpenSim envanteriyle eşleşmediği açık etiketli). Mobil 207/207 test, sözleşme 65/65, gateway 116/116 (Release temiz). Envanter gerçek-grid doğrulaması env-gated açık (PHASE-10.md §7). Rapor: `docs/phase-reports/PHASE-10.md`.
- **Faz 11 tamamlandı (2026-12-06, PASS — sandbox kapsamı)** — etkileşimler, animasyonlar ve gesture: 6 yeni WS komutu GERÇEK LMV çağrılarına bağlı (object.touch→Self.Touch, avatar.sit→RequestSit/SitOnGround, avatar.stand→Stand, avatar.animation.start/stop→AnimationStart/Stop izinli katalog: wave/dance, dialog.reply→ReplyToScriptDialog), 2 yeni olay (world.object.dialog←ScriptDialog, world.avatar.animation←AnimationsChanged), optimistic UI dürüst onayı (commandId izleme; onay yalnız gerçek grid delta'sıyla, red command.rejected ile geri alınır — sunucu yanıtı gelmeden başarı gösterilmez), mobil Etkileşim paneli (yakındaki nesneler mesafe sıralı + gesture düğmeleri + script diyalog kartı — mesaj düz metin, URL'ler bağlantıya dönüşmez; LSL/OSSL mobilde native kod ÇALIŞTIRAMAZ), rate limit'ler (touch 10/dk, sit/stand 10/dk, animasyon 12/dk, dialog 20/dk). Gateway 127/127 Debug+Release, mobil 222/222, sözleşme 73/73. Gerçek grid senaryosu env-gated (PHASE-11.md §7). Rapor: `docs/phase-reports/PHASE-11.md`.
- **Faz 12 tamamlandı (2026-12-06, PASS — kabul kriteri sağlandı: GERÇEK OpenSimulator grid'inde uçtan uca teleport Requested→Finished doğrulandı, PHASE-12 §7)** — region geçişleri, teleport ve reconnect: teleport.request komutu GERÇEK Self.TeleportAsync'ya bağlı (30 sn komut tavanı; komut kabulü varış değildir), teleport.state olayı GERÇEK Self.TeleportProgress faz makinesiyle (Requested/Progress/Finished/Failed+errorCode/Cancelled), hata sınıflaması sözleşmeli katalog (DESTINATION_FULL/ACCESS_DENIED/DESTINATION_NOT_FOUND/TELEPORT_TIMEOUT/TELEPORT_UNSUPPORTED/GRID_UNAVAILABLE/TELEPORT_FAILED), region epoch (her login/region değişiminde artar; aynı epoch'ta reset yok — eski region entity'leri yeni scene'e KARIŞMAZ), WS resume (kopus anında askı + 45 sn grace içinde aynı sessionId sorgusuyla grid bağlantısı KORUNUR — logout yok; grace dışı güvenli re-login; sahiplik denetimli), mobil teleport UI'ı (loading curtain + hata kartı + retry + lobiye dönüş). Gateway 154/154 Debug+Release, mobil 237/237, sözleşme 75/75. Rapor: `docs/phase-reports/PHASE-12.md`.
- **Faz 13 tamamlandı (2026-12-06, PASS)** — uygulama cüzdanı, sanal mağaza ve ürün sahipliği: OpenSim para modülünden BAĞIMSIZ immutable double-entry ledger (tekil reference + idempotency key, check constraint'ler, bakiye yazımı defterle aynı DB transaction'ında; balance EF concurrency token ile double-spend'e kapalı — paralel test gerçek yarışı yakalayıp kapattı), fiyat/sahiplik/bakiye YALNIZ backend (satın alma isteğinde price alanı katı red), mağaza/cüzdan REST uçları (rate limit 20/dk) + mobil Mağaza/Cüzdan ekranları (React Query), satın alma sağlayıcı adaptörü arkasında (AÇIK ETİKETLİ SandboxPurchaseProvider — gerçek ödeme entegre DEĞİL, üretim duvarı Store:SandboxTopupEnabled=false default kapalı), refund/chargeback/revoke idempotent, kreator payout kapsam dışı kararı. Gateway 171/171 Debug+Release, mobil 250/250, sözleşme 75/75. Rapor: `docs/phase-reports/PHASE-13.md`.
- **Faz 14 tamamlandı (2026-12-07, PASS)** — moderasyon, gizlilik ve kullanıcı güvenliği: şikâyet raporlama (sözleşmeli gerekçe kataloğu; kanıt referansı ham veri değil işaretçidir), block/mute (WS olay hattında ANINDA etkili: block → chat mesajı iletilmez + friends.offer POLICY_VIOLATION reddi + DM kesilir; mute → yalnız chat görünürlüğü), ban (tam ban: login 403 USER_BANNED + WS 403; Mute yaptırımı = süreli sohbet yasağı — giriş serbest), itiraz akışı (Appealed), moderatör RBAC (JWT app_role claim → moderator/admin policy'leri; normal kullanıcı 403) + değişmez audit trail (her yaptırım bir VAKADAN doğar — keyfi işlem yok; zorunlu gerekçe notu), kullanıcı gizlilik ayarları (DM izni/çevrimiçi durum/arkadaş görünürlüğü/konum; showOnlineStatus=false → presence olayları iletilmez), veri dışa aktarma + 7 gün bekleme süreli hesap silme (anonimleştirme; ekonomi kayıtları değişmez ledger'da saklanır — testte doğrulandı); rapor/block/silme yazma uçları 20/dk. **docs/PRIVACY_RETENTION.md** (retention süreleri + çocuk güvenliği/yaş/UGC/ses riskleri — ⚖️ HUKUK işaretli). Gateway 180/180 Debug+Release, mobil 260/260, sözleşme 75/75. Rapor: `docs/phase-reports/PHASE-14.md`.
- **Faz 15 tamamlandı (2026-12-07, PASS with blockers)** — uçtan uca QA, performans hazırlığı ve release adayları: tüm test stratejisi koşuldu (gateway 182/182 Debug+Release [180 + 2 gözlemlenebilirlik], mobil 260/260, sözleşme 75/75; gizlenen başarısız yok), gözlemlenebilirlik katmanı (GET /metrics Prometheus ucu + WS/komut/olay/login sayaçları + alert/dashboard kataloğu — docs/release/OBSERVABILITY.md), güvenlik denetimleri (gitleaks tüm geçmiş: temiz — bilinçli test sabitleri allowlist; npm audit 0 high/critical; NuGet 0 savunmasız; CI security işi), Maestro kritik E2E flow'ları (6 flow: login/connect+region/move/chat/inventory/reconnect + CI emülatör işi), iki kullanıcılı gerçek grid multiplayer smoke TESTİ (GridMultiplayerSmokeTests: iki avatarın çapraz chat görünürlüğü; env-gated — bu denemede grid açılışı başarısız olduğundan koşulamadı, blokaj raporda), release doküman paketi (ANDROID_SIGNING / IOS_TESTFLIGHT / PERF_RUNBOOK / STORE_LISTING / KNOWN_LIMITATIONS). **Bloklar dürüstçe raporlandı:** Android AAB yerel üretilemedi (NDK 27.1 unzip peak ~3.2GB > disk 2.2GB — CI android-build işinde üretilir), Maestro flow'lar cihaz gerektirir (CI'da koşar), iOS archive macOS gerekli, gerçek cihaz performans ölçümleri alınmadı (runbook hazır). Rapor: `docs/phase-reports/PHASE-15.md`.
- Sıradaki adım: CI işlerinin ilk koşumu (android-build + maestro-e2e + security) + cihaz erişimiyle performans ölçümleri. NOT: Faz 06 nihai renderer kararı cihaz ölçümüyle kapanacak (PHASE-06.md §5 runbook); gerçek ödeme sağlayıcısı (App Store Server API / Play Billing 8) ürün kararı olarak ayrı değerlendirilir (PHASE-13 §5).


## Ekran Görüntüleri

> **Not:** Bunlar uygulamanın gerçek ekranlarının (gerçek tema, metin ve bileşen düzeniyle) hazırlanmış **taslak HTML önizlemeleridir** — cihaz/emülatör ekran görüntüsü DEĞİLDİR (sandbox'ta cihaz yok). Her görüntüde "TASLAK ÖNİZLEME" etiketi bulunur. 3D sahne ve cihaz ekran görüntüleri cihaz çalışmalarıyla gelir (renderer kararı: PHASE-06 §5 runbook).

| Splash | Giriş | Lobi |
|---|---|---|
| ![Splash](screenshots/01-splash.png) | ![Giriş](screenshots/02-login.png) | ![Lobi](screenshots/03-lobi.png) |

| Dünya (Faz 07: minimap + istatistik) | **Dünya (Faz 08: hareket HUD + self avatar)** | **Sohbet (Faz 09)** |
|---|---|---|
| ![Dünya](screenshots/04-dunya.png) | ![Dünya Hareket](screenshots/08-dunya-hareket.png) | ![Sohbet](screenshots/09-sohbet.png) |

| **Envanter (Faz 10: klasör gezinme + lazy load)** | **Dolap (Faz 10: GLB kombin önizleme — etiketli)** | **Dünya (Faz 11: etkileşim paneli + diyalog)** | **Teleport (Faz 12: form + perde + hata)** |
|---|---|---|---|
| ![Envanter](screenshots/10-envanter.png) | ![Dolap](screenshots/11-dolap.png) | ![Etkileşim](screenshots/12-etkilesim.png) | ![Teleport](screenshots/13-teleport-curtain.png) |

| **Mağaza (Faz 13)** | **Cüzdan (Faz 13: bakiye + işlem geçmişi)** |
|---|---|
| ![Mağaza](screenshots/14-magaza.png) | ![Cüzdan](screenshots/16-cuzdan.png) |

| **Gizlilik (Faz 14: ayarlar + engellenenler)** | **Gizlilik (Faz 14: şikâyet + durum)** | **Gizlilik (Faz 14: verilerim + hesap silme)** |
|---|---|---|
| ![Gizlilik](screenshots/17-gizlilik.png) | ![Şikâyet](screenshots/18-gizlilik-sikayet.png) | ![Hesap](screenshots/19-gizlilik-hesap.png) |

| **Arkadaşlar (Faz 09: canlı liste + teklifler)** | Profil |
|---|---|
| ![Arkadaşlar](screenshots/06-arkadaslar.png) | ![Profil](screenshots/05-profil.png) |
## Depo yapısı

```
apps/mobile/             React Native 0.88 + Expo SDK 58 (dev build/CNG), TypeScript strict, Expo Router
services/gateway/        ASP.NET Core (.NET 10 LTS) — 5 katmanlı tek servis + PostgreSQL (EF Core migration)
packages/contracts/     Versiyonlu JSON Schema (v1) + TS tipleri — WS olayları ve REST hata zarfının tek kaynağı
tests/gateway/          Gateway xUnit testleri (WebApplicationFactory + test double'lar açıkça etiketli)
docs/                   Mimari, kurallar, faz raporları, karar kayıtları, sözleşme dokümantasyonu (docs/contracts/)
prompts/                Faz promptları (MASTER_PROMPT.md ile yönetilir)
scripts/                Yerel geliştirme scriptleri (scripts/dev/check-all.sh)
.github/workflows/      CI (contracts + mobile + gateway + postgres service + android-build)
```

## Hızlı başlangıç (yeni geliştirici)

Gerekenler: Node ≥ 22.11, JDK 17 + Android SDK (mobil için; Android 15/API 35), .NET 10 SDK (gateway için), PostgreSQL 16 (gateway kalıcılığı), macOS+Xcode (iOS build).

```bash
# Mobil: kurulup lint/typecheck ile doğrulanır
npm --prefix apps/mobile install
cp apps/mobile/.env.example apps/mobile/.env
npm --prefix apps/mobile run lint
npm --prefix apps/mobile run typecheck
npm --prefix apps/mobile run start        # Metro geliştirme sunucusu

# Gateway (PostgreSQL'e bağlan; yoksa readiness 503 döner, liveness çalışır):
dotnet run --project services/gateway/src/OpenSimGateway.Api
#   GET /health · GET /health/ready · POST /dev/login (Development) · GET /api/v1/sessions (Bearer) · GET /ws

# Sözleşmeler:
npm --prefix packages/contracts install
npm --prefix packages/contracts test

# Tüm kapılar (CI ile aynı adımlar):
npm run check
```

## Önemli mimari kararı

Bu ürün, OpenSimulator'ın kendisini React Native'e çevirmek değildir. OpenSimulator sunucu tarafında kalır. Mobil uygulama React Native ile geliştirilir. React Native uygulaması, kendi ASP.NET Core Gateway servisine WebSocket/HTTPS üzerinden bağlanır. Gateway, OpenSimulator viewer protokolünü LibreMetaverse gibi .NET istemci kütüphanesiyle yürütür.

**Önerilen ilk mimari:**

- Mobil istemci: React Native + TypeScript, Android ve iOS.
- 3D katmanı: Renderer Adapter arayüzü. İlk teknik kanıtlamada `@react-three/native` / Three.js ile `react-native-filament` karşılaştırılır. Tek bir renderer'a erken kilitlenilmez.
- Gateway: ASP.NET Core, C#/.NET 10 LTS (05.12.2026 itibarıyla önerilen destekli LTS); Faz 00’da güncel destek tablosunu yeniden doğrula.
- OpenSimulator bağlantısı: LibreMetaverse; gerçek paket ve sürüm uyumluluğu ilk fazda doğrulanır.
- Gerçek zamanlı mobil iletişim: WebSocket; kimlik doğrulama ve yönetim API'leri HTTPS.
- Veri katmanı: PostgreSQL; kısa ömürlü oturum / cache için gerektiği ölçüde Redis.
- İlk sürümde uygulama içi cüzdan, OpenSimulator'ın varsayılan para modülüyle aynı şey değildir. Ayrı, sunucu kontrollü bir ekonomi servisi olarak tasarlanır.

## OpenSimulator uyumluluk sınırı

OpenSimulator bir 3D viewer uygulaması değildir. Standart OpenSimulator uyumlu viewer'lar masaüstü odaklıdır. React Native ile mobil viewer geliştirmek mümkündür ancak protokol, sahne oluşturma, prim/mesh/texture yükleme, avatar görünümü, animasyon ve bölge geçişleri ayrıca uygulanmalıdır.

OpenSimulator viewer trafiği LLUDP ve HTTP Capabilities/Event Queue bileşimidir. Bazı grid'lerde desteklenen capabilities farklı olabilir. Avatar görünümü (wearables, baked textures, avatar appearance) çok adımlıdır ve MVP'nin ilk teslimatına dahil edilmemelidir.

Bu nedenle paket, tam Second Life/Firestorm viewer eşdeğerliği vaat etmez. Kademeli uyumluluk hedefler:

1. Login / logout / session lifecycle.
2. Region bilgisi ve avatar konumu.
3. Basit dünya nesneleri ve GLB tabanlı prototip avatar.
4. Hareket ve temel senkronizasyon.
5. Yerel/global sohbet ve arkadaşlık gibi desteklenen işlevler.
6. Envanter ve kademeli avatar görünümü.
7. Animasyonlar, etkileşimler, teleport, mağaza ve ekonomi.

## Kullanım

1. ZIP'i çıkar.
2. `AGENTS.md` dosyasını proje köküne koy veya mevcut kök talimat dosyanla birleştir.
3. `docs/` klasörünü proje kökünde tut.
4. ZCode'da önce `prompts/00_ANALIZ_VE_TEKNIK_DOGRULAMA.md` promptunu çalıştır.
5. Her fazı sırayla ve ayrı bir ZCode görevi olarak çalıştır. Bir fazın kabul kriterleri geçmeden sonraki faza geçme.
6. ZCode her faz sonunda `templates/PHASE_REPORT_TEMPLATE.md` biçiminde rapor üretmeli.

## ZCode'a verilecek ana talimat

`AGENTS.md` içindeki kuralları uygula. Çalışmaya başlamadan önce mevcut repo yapısını incele. Mevcut çalışan kodu sebepsiz yere yeniden yazma. Her fazda önce plan çıkar, sonra küçük ve test edilebilir adımlarla uygula. Varsayım veya uyumluluk belirsizliğini gizleme; doğrula ve raporla.

## Paket dizini

- `AGENTS.md` — ZCode için kalıcı proje kuralları.
- `docs/` — Ürün kapsamı, mimari, uyumluluk, güvenlik, UI/UX ve test stratejisi.
- `prompts/` — Sıralı geliştirme fazları.
- `templates/` — Faz sonu rapor şablonu.
- `references/` — Doğrulanması gereken birincil kaynaklar ve teknik bağlantılar.

## Gerçekçi beklenti

Bu çalışma paketinin amacı, ZCode'un projeyi fazlar halinde kurmasına rehberlik etmektir. Promptlar, OpenSimulator'ın tüm protokolünü veya bütün avatar sistemini otomatik olarak tamamlanmış kabul etmez. Çalışan protokol kapsamı, seçilen OpenSimulator sürümü ve kullanılan grid ile gerçek test ortamında doğrulanmalıdır.
