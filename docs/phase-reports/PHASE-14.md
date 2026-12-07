# Faz 14 — Moderasyon, Gizlilik ve Kullanıcı Güvenliği (PHASE-14)

## 1. Özet

Sosyal dünya için minimum güvenli topluluk yönetimi ve gizlilik kontrolleri kuruldu:
şikâyet raporlama (kataloglu gerekçelerle), block/mute (olay hattında ANINDA etkili),
ban (giriş + WS reddi; süresiz tam ban / süreli sohbet yasağı), itiraz akışı,
moderatör RBAC'lı vaka işleme + değişmez audit trail (her yaptırım bir vakadan doğar),
kullanıcı gizlilik ayarları (DM izni / çevrimiçi durum / arkadaş görünürlüğü / konum),
veri dışa aktarma ve 7 gün bekleme süreli hesap silme (anonimleştirme; ledger saklanır).
Gizlilik/retention ürün politikası ve çocuk güvenliği/yaş/UGC/ses riskleri — hukuki
inceleme işaretleriyle — `docs/PRIVACY_RETENTION.md`'de tanımlandı.

## 2. Yapılanlar (görev eşlemesi — prompts/14)

| Görev | Yapılan |
|---|---|
| 1. Report/block/mute/ban/appeal | REST: `POST /api/v1/moderation/reports` (katalog: Harassment/Hate/Spam/InappropriateContent/Cheating/PrivacyViolation/Other), blocks/mutes uçları, `POST .../cases/{id}/appeal` (yalnız yaptırım hedefi; Actioned vakaya). Ban: tam ban (login 403 `USER_BANNED` + WS 403) ve `Mute` yaptırımı = süreli sohbet yasağı (`BanScope.ChatOnly`; giriş serbest). Moderatör: Claim/Note/Mute/Unmute/Ban/Unban/Dismiss/Resolve. |
| 2. Case/status/reason/evidence/audit tabloları | `moderation_cases` (durum makinesi Open→UnderReview→Actioned/Dismissed/Resolved; Actioned→Appealed), `moderation_actions` (değişmez audit: kim/ne zaman/ne/hangi gerekçeyle; index'ler), `bans` (Scope: Full/ChatOnly + süre + iptal), `user_blocks`/`user_mutes` (tekil çift index'leri), `privacy_settings`, `account_deletion_requests`. Migration: `20261206142024_Faz14ModerationPrivacy`. Kanıt referansı HAM VERİ değil işaretçidir (log correlation id / UUID). |
| 3. Chat spam/flood + repeated friend requests + abusive interaction rate limits | Mevcutlar korundu: chat.send 20/dk, friends.offer 5/dk (Faz 09), touch/sit/anim/dialog (Faz 11). Yeni: `moderation` rate limit politikası 20/dk (rapor/block/mute/itiraz/silme yazma uçları — rapor spam'i testte 429). friends.offer'a per-target BLOCK denetimi eklendi (POLICY_VIOLATION). |
| 4. Gizlilik ayarları | `privacy_settings`: DM izni (Everyone/Friends/None), çevrimiçi durum, arkadaş görünürlüğü, konum. WS köprüsünde UYGULANIR: `showOnlineStatus=false` → presence olayları düşürülür; block → chat mesajı engelleyene iletilmez + friends.offer reddi. Varsayılan güvenli taraf: DM=Friends, konum kapalı. |
| 5. Retention/export/deletion | `docs/PRIVACY_RETENTION.md` (süre tablosu + gerekçeler). `GET /api/v1/account/export` (JSON; KVKK/GDPR taşınabilirlik). Silme akışı: talep → 7 gün bekleme (erken uygulama 409) → anonimleştirme (gizlilik sıfır + block/mute temiz; **ledger/orders 10 yıl yasal saklama — testte doğrulandı**) → vazgeçme. |
| 6. RBAC + least privilege | DevAuth kullanıcılarına `Role` (user/moderator/admin) → JWT `app_role` claim → authorization policy'leri (`ModerationPolicies.Moderator/Admin`). Moderatör uçları: yalnız vaka listesi/eylem/audit — kullanıcı verisini okuyan/yazan moderatör ucu YOKTUR. Normal kullanıcı token'ı 403 (test edildi). |
| 7. Çocuk güvenliği/yaş/UGC/ses | `PRIVACY_RETENTION.md` §7: 13+ hedefi, yaş DOĞRULAMASI yok (⚖️ işaretli), notice-and-takedown UGC politikası, otomatik tarama YOK (⚖️), sesli iletişim bu fazda yok (ekleneceği fazda ZORUNLU risk değerlendirmesi), ödeme sandbox duvarı hatırlatması. |
| 8. Moderatör logları + keyfi erişim engeli | Her eylem `moderation_actions`'a ZORUNLU notla yazılır (notsuz eylem 400); yaptırım vaka DIŞI uygulanamaz (yaptırım yolu yalnız vaka eyleminden geçer); audit zinciri değişmez (update API yok). |

## 3. Testler

- **Gateway: 180/180** (171 mevcut + 9 yeni `ModerationTests`), Debug + Release.
  Yeni kapsamlar: rapor gönderme+durum+takip; katalog dışı gerekçe 400; moderatör rol
  izolasyonu (normal kullanıcı 403); eylem notsuz 400 + kapatılmış vakada 409; tam ban →
  login 403 `USER_BANNED` + WS reddi (token'lı) + Unban ile düzelme; block →
  chat görünürlüğü + arkadaşlık teklifi + DM reddi (tek yönlülük dahil) + unblock; ayar
  saklama + presence gizleme; Mute yaptırımı = ChatOnly (login serbest, sohbet yasağı
  `IsChatSuppressedAsync=true`) + itiraz + başkasının vakasına itiraz 404; silme talebi
  (erken uygulama 409; retention: ledger durur/privacy sıfır/block temiz); rapor spam 429.
- **Mobil: 260/260** (+10 yeni: privacy ekranı 6 + client moderasyon uçları 4) +
  TS/lint/format temiz. Mevcut flaky wallet assert'i timing'e dayanıklı hale getirildi
  (bakiye içeriği `waitFor` içine alındı — bu fazın değişikliği değildir, sağlamlaştırmadır).
- **Sözleşme: 75/75** + REST DTO tipleri (ModerationReportSummary, PrivacySettingsView,
  AccountExportView, DeletionRequestView, BlockedUserEntry vb.).
- Test altyapısı notu: WS ban denetimi testlerde EF'e dokunduğundan `GatewayTestAppFactory`
  SQLite dosya + `IStartupFilter` ile şema kurar (`UseSqliteDatabase=false` bayrağı:
  readiness'ın DB'siz senaryosu korunur — HealthTests). SQLite DateTimeOffset
  karşılaştırma/sıralamaları repo tarafında bellek-taraflı çözülür; Postgres yolu
  env-gated MigrationTests'te ayrıca güvencede kalır.

## 4. Değişen dosyalar (özet)

- **Domain:** `OpenSimGateway.Domain/Moderation/Moderation.cs` (ModerationCase/Action,
  UserBlock/Mute, BanRecord+Scope, PrivacySettings, AccountDeletionRequest + enum'lar).
- **Application:** `Moderation/IModerationRepository.cs` (+`IModerationPolicy` hot-path
  portu), `ModerationService.cs`, `PrivacyService.cs`, `AccountService.cs`,
  `Ports/IWorldEventModerationFilter.cs`, `Ports/IAgentDirectory.cs`;
  `WorldEvents/WorldCommandService.cs` (friends.offer block denetimi).
- **Infrastructure:** `Repositories/ModerationRepository.cs`,
  `Moderation/ModerationPolicyCache.cs` (TTL 30 sn + anında invalidation),
  Persistence (DbContext + migration), Auth (DevAuthOptions.Role + JWT `app_role`).
- **Api:** `Endpoints/ModerationEndpoints.cs`, `Endpoints/PrivacyEndpoints.cs`,
  `Authorization/ModerationPolicies.cs`, `Moderation/WorldEventModerationFilter.cs`,
  DevAuth (ban reddi + rol claim), WebSocket (ban reddi), Program.cs (DI + policy'ler),
  RateLimitSetup (`moderation` 20/dk).
- **OpenSimAdapter:** `LibreMetaverseEventBridge` (OnChat block/mute/sohbet-yasağı
  filtresi; presence gizlilik filtresi), `LibreMetaverseSessionAdapter` (ActiveGridSession
  AppUserId + agent dizini).
- **Mobil:** `app/privacy.tsx` (ayarlar + engelleme + şikâyet + export + silme),
  settings bağlantısı, client metotları, strings, testler.
- **Doküman:** `docs/PRIVACY_RETENTION.md` (YENİ), API.md, WEBSOCKET.md,
  ekran taslakları `download/ekran-goruntuleri/07-09`.

## 5. Güvenlik ve gizlilik analizi (kabul maddeleri)

- **Raporlama/engelleme/şikâyet uçtan uca:** rapor REST→DB→moderatör kuyruğu→eylem→audit;
  block REST→köprü filtresi→chat/presence etkisi; ban→login/WS reddi; itiraz→Appealed.
- **Block'lu kullanıcı etkileşimi (kabul testi):** block → chat iletilmez +
  friends.offer `POLICY_VIOLATION` + DM kesilir (testte uçtan uca).
- **Moderatör yetkileri test edildi:** rol izolasyonu (403), zorunlu not, vaka-dışı
  yaptırım yolu yok, audit değişmez.
- **Keyfi admin erişimi:** her yaptırım vaka ID'sine bağlı + not zorunlu + moderatör
  kimliğiyle kayıtlı; kullanıcı verisi ucu moderatöre kapalıdır (least privilege).
- **Retention dürüstlüğü:** sohbet içeriği gateway'de kalıcı TUTULMAZ; moderasyon
  incelemesi kullanıcı raporundaki alıntı + log correlation üzerinden yürür.
- Gizlilik filtresi hatasında güvenli taraf: olay İLETİLMEZ (sızıntı olmaz).

## 6. Bilinen sorunlar / açık maddeler

1. **Ban'lı kullanıcının itirazı:** tam ban login'i kapattığından itiraz MVP'te ban
   süresi sonrası ya da destek kanalıyla yapılır; dış (token'sız) itiraz kanalı
   üretim öncesi tasarlanmalı (⚖️ HUKUK — PRIVACY_RETENTION.md §6).
2. **Deletion talebi uygulanması** (`/complete`) operasyonel/tetikleyicidir; üretimde
   zamanlanmış iş (background worker) olacak.
3. **Yaş doğrulama yok; UGC otomatik tarama yok** — her ikisi ⚖️ HUKUK işaretli
   (PRIVACY_RETENTION.md §7) ve yayın öncesi karar gerektirir.
4. **Agent dizini yalnız AKTİF oturumları çözer:** çevrimdışı/aktif olmayan gönderenin
   block filtresi chat'te uygulanamaz (LMV olayı agent UUID taşır; eski mesaj yoktur,
   canlı akışta anlamlı). PHASE içinde kabul kararı.
5. **Ekran taslakları** (`07-09*.png`) TASLAKTIR — cihaz ekran görüntüsü değildir
   (filigranlı).
6. **Bağlamsal raporlama UI'ı** (sohbetteki mesajdan/etkileşim panelinden tek dokunuşla
   rapor) Faz 15 kapsamına bırakıldı; Faz 14'te kimlik+gerekçe formu çalışır.

## 7. Sonraki faza geçiş kararı

Tüm görevler uygulandı, kabul testleri geçti (gateway 180/180 Debug+Release, mobil
260/260, sözleşme 75/75), dokümantasyon güncellendi. Faz 15 (QA, performans, release)
başlatılabilir.
