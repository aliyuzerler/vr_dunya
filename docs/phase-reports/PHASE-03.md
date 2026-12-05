# Faz 03 — Tamamlanma Raporu (PHASE-03)

## 1. Özet
- Faz: 03 — LibreMetaverse login (yol haritası: "Gerçek OpenSim login/logout")
- Tarih: 2026-12-05
- Sonuç: **PASS**. Gerçek OpenSimulator grid'i sandbox'ta kuruldu (OpenSimulator 0.9.3.0 standalone, resmi dağıtım) ve gateway LibreMetaverse 3.5.0 ile **gerçek login/logout** yapar. Uçtan uca akış WS sözleşmesiyle doğrulandı; 43/43 gateway testi, gerçek grid + gerçek PostgreSQL ile koşarak geçti.
- Kritik girdi kararı: Kullanıcı uzak test grid'i sağlamadı; `OPEN_SIM_TEST_PROFILE.md` §5.2'deki plan izlenerek **yerel OpenSimulator standalone** kuruldu ve profilleştirildi (§1–3 dolduruldu; uzak grid alanları TBD kaldı). Hiçbir grid değeri uydurulmadı.

## 2. Yapılanlar
- **Yerel gerçek grid kurulumu (Görev: test ortamı):** OpenSimulator **0.9.3.0** resmi dağıtımı (opensimulator.org/dist, tar.gz; sürüm/ gereksinimleri resmi wiki 0.9.3.1 sayfasından doğrulandı: dotnet8) → köksüz .NET 8.0.34 runtime (dotnet-install.sh) + Debian 13'den köksüz libgdiplus (System.Drawing native bağımlılığı) + region yapılandırması (TestDunya, 256x256, 1000x1000, BulletSim) + iki test avatarı (Test Bir / Iki Kisilik, parola test1234). Tek kaynak kurulum betiği: `scripts/dev/opensim-setup.sh` (idempotent; iki aşamalı ilk açılış — taze DB migration yarışması notuyla).
- **Login spike'ı (gerçek ağ çağrısı):** `scripts/phase03-lmv-login-spike/` — gerçek grid'e login (LoginAsync=True, agent kimliği, Sim=TestDunya, konum (128,128,26.1)), yanlış parola reddi, düzgün logout (Disconnected ClientInitiated). Kanıt: `spike_output.txt`.
- **Port genişletmesi:** `IOpenSimSessionAdapter` — `BeginGridConnectionAsync(sessionId, appUserId, gridId)` (app kullanıcı kimliği eklendi: kimlik bilgileri sunucu tarafında eşlenir, istemciden ASLA alınmaz — docs/02) + `EndGridConnectionAsync` (logout) + `GridConnectionResult` (Outcome + AgentId) + yeni sonuçlar `Rejected` / `LimitReached`.
- **Credential store portu:** `IOpenSimCredentialStore` (+ `OpenSimCredentials`); Development: `ConfigOpenSimCredentialStore` (DevAuth kullanıcı bloğundaki bağlı hesap), üretim: `EmptyOpenSimCredentialStore` (hesap bağlama akışı Faz 05+; dürüst "bağlı hesap yok").
- **LibreMetaverseSessionAdapter (çekirdek):** oturum başına `GridClient`; login parametreleri (`DefaultLoginParams` + `URI` + `Start="last"`); zaman aşımı (`OpenSim:LoginTimeoutSeconds`); sonuç eşleme (LoginAsync false → Rejected; Socket/Http/Timeout → TemporarilyFailed; başarılı → Connected + `Self.AgentID`); oturum registry'si (`ConcurrentDictionary`) + `MaxConcurrentGridSessions` üst sınırı; düzgün logout (`LogoutAsync` + `Dispose`). Protokol yükü tamamen LibreMetaverse'e emanet (ikinci UDP stack yok — AGENTS.md §5).
- **Domain durum makinesi tamamlandı:** `MarkGridConnectionSucceeded` (→ Active/None + OpenSimAgentId), `MarkGridConnectionRejected` (→ Failed/Aborted), `MarkGridConnectionFailed` (kurtarılabilirler: AwaitingGrid/Pending). NullOpenSimSessionAdapter kaldırıldı (rolü gerçek adapter'a devredildi).
- **Ayar taşınması:** `Gateway:GridLoginUri`/`MaxConcurrentSessions` → adapter'ın kendi bölümü **"OpenSim"** (`OpenSimAdapterOptions`: LoginUri, DefaultGridId, LoginTimeoutSeconds, MaxConcurrentGridSessions, Channel, Version; ValidateOnStart). Katman sınırı: adapter Api katmanını bilmez.
- **Test yapıları:** `FakeOpenSimSessionAdapter` (açıkça etiketli test double; varsayılan NotAvailable) + factory'de `UseFakeAdapter` anahtarı; gerçek grid testleri fake'i devre dışı bırakır.

## 3. Değişen dosyalar
- **Eklenen:** `OpenSimAdapter/LibreMetaverseSessionAdapter.cs`, `OpenSimAdapter/OpenSimAdapterOptions.cs`, `Application/Ports/IOpenSimCredentialStore.cs`, `Infrastructure/Auth/ConfigOpenSimCredentialStore.cs` (+EmptyOpenSimCredentialStore), `tests/gateway/GridSessionFlowTests.cs`, `tests/gateway/GridLoginIntegrationTests.cs`, `scripts/dev/opensim-setup.sh`, `scripts/dev/opensim-create-user.py`, `scripts/phase03-lmv-login-spike/*` (csproj + Program.cs + spike_output.txt)
- **Güncellenen:** `IOpenSimSessionAdapter.cs` (genişletme), `SessionService.cs` (sonuç akışı + logout), `AppSession.cs` (yeni geçişler), `Program.cs` (DI: singleton adapter + options + credential store; açılış logu), `GatewayOptions.cs` (taşınan ayarlar çıkarıldı), `DevAuthOptions.cs` (OpenSim hesap bloğu), `GatewayTestAppFactory.cs` (fake adapter + UseFakeAdapter), `WebSocketTests.cs`/`GatewayOptionsTests.cs` (güncel gerçekler), `Directory.Packages.props` (LibreMetaverse 3.5.0), adapter csproj (paket + nullable + InternalsVisibleTo), `appsettings*.json` (OpenSim bölümü + dev hesap eşlemeleri), `.env.example`, `docs/contracts/WEBSOCKET.md`, `docs/decisions/OPEN_SIM_TEST_PROFILE.md`, `docs/decisions/COMPATIBILITY_RISK_REGISTER.md`, `README_TR.md`, `services/gateway/README.md`
- **Silinen:** `NullOpenSimSessionAdapter.cs` (açıkça geçici olarak işaretliydi; sahte başarı üretmezdi — gerçek adapter aynı dürüstlüğü koruyor: yapılandırma yoksa NotAvailable)

## 4. Mimari / teknik kararlar
1. **Adapter SINGLETON:** GridClient registry'si süreç ömründe yaşar; WS bağlantıları istek kapsamlarını aşar. Scoped kayıt oturumlar arası logout'u kırardı.
2. **Kimlik bilgileri istemciden bağımsız:** WS'ye OpenSim parolası ASLA gönderilmez; `IOpenSimCredentialStore` sunucu tarafında eşler (docs/02 "server-side mapping"; docs/04 "hesap bağlama akışı gateway üzerinden").
3. **Rejected/TemporarilyFailed ayrımı:** LoginAsync false → Rejected (grid'in olumlu yanıtı = bilinçli ret). Ağ istisnaları/timeout → TemporarilyFailed. LibreMetaverse 3.5.0 LoginStatus'ta auth'e özgü kod yoktur (Failed=-1; yansımayla doğrulandı) — LoginMessage metin eşlemesi bilinçli olarak YAPILMADI (kırılgan + parola sızıntısı riski taşıyan yol). Kesin ayrım Faz 04'te login yanıt verisiyle gözden geçirilir.
4. **Login senkron bloklar (bilinçli Faz 03 kısıtı):** WS handshake, login bitene kadar bekler (≤ LoginTimeoutSeconds). Faz 04'te olay bazlı akışa döner (ConnectingGrid ara durumu o zaman gözlemlenebilir olur). Bu seçim test edilebilirliği en yüksek dürüst davranıştır.
5. **Ayarlar katman sahipliğiyle taşındı:** grid bağlantı ayarları "OpenSim" bölümünde (adapter'ın kendi alanı); Api katmanı adapter ayarlarını bilmez. GatewayOptions yalnız web konularını (ApiName, idle timeout) tutar.
6. **Tek grid (default):** `?grid=` parametresi korunur ama yalnız `DefaultGridId`'ye eşit istek bağlanır; bilinmeyen grid → NotAvailable (AwaitingGrid). Çoklu grid kayıt defteri Faz 04+.
7. **OpenSim kurulum mühendisliği:** etkileşimli konsol TTY ister (`Console.KeyAvailable` PTY imleç sorgusu yollar) → otomasyonda `-console=basic` + FIFO; estate sihirbazı varsayılanlarla; taze DB migration yarışması iki aşamalı açılışla idare edilir (betiğe gömülü, gerekçeli).
8. **FakeGridClient kullanılmadı (doğrulandı):** LibreMetaverse 3.5.0 paketinde `IGridClient` VAR ama `FakeGridClient`/`AddGridClient` YOK (yansıma kanıtı) — QUICK_REFERENCE iddiası pakette karşılıksız. Test seam'i kendi port'umuz + env-gated gerçek grid testleri.

## 5. Testler
| Komut / Test | Sonuç | Not |
|---|---|---|
| `dotnet build services/gateway/OpenSimGateway.slnx` | **PASS** | 6 proje (adapter artık LibreMetaverse 3.5.0 referansı); 0 uyarı |
| `dotnet test tests/gateway` (grid env yok) | **PASS** | **43/43**: Faz 02 koruması + options taşınması (7) + grid akış testleri: fake Connected → Active/None + agent kimliği + logout çağrısı; Rejected → Failed/Aborted; NotAvailable/TemporarilyFailed/LimitReached → AwaitingGrid/Pending (3×) |
| `dotnet test tests/gateway` (TEST_GRID_* + TEST_DATABASE_URL tanımlı) | **PASS** | **43/43 GERÇEK ORTAM**: `Gercek_Grid_Login_Logout_Akimi` — gerçek login (ilk olay Active/None), gerçek agent kimliği domain'de, **redaksiyon: tüm yakalanan loglarda parola/login URI'si/agent kimliği yok**, gerçek logout (oturum Closed); `Gercek_Grid_Yanlis_Parola_Reddedilir` — gerçek grid reddi → Failed/Aborted |
| `dotnet run --project scripts/phase03-lmv-login-spike` | **PASS** | Gerçek login (True), agent ID, Sim=TestDunya, konum (128,128,26.1), yanlış parola reddi, logout — `spike_output.txt` |
| `npm --prefix packages/contracts test` | **PASS** | 11/11 (şema değişikliği yok; durum enum'ları Faz 01'den tamamdı) |
| `npm --prefix apps/mobile run lint` + `typecheck` | **PASS** | Mobil kapsam değişikliği yok; kapılar temiz |
| `bash scripts/dev/check-all.sh` | **PASS** | TÜM KAPILAR GEÇTİ ✔ (gerçek grid + gerçek PostgreSQL ile) |
| `bash scripts/dev/opensim-setup.sh` (yeniden üretilebilirlik) | **PASS** | status komutu doğrulandı; kurulum adımları gerçek deneyimden kodlandı |

## 6. OpenSimulator uyumluluk matrisi (güncelleme)
| Alan | Durum | Kanıt |
|---|---|---|
| Authentication / login | **supported** (yerel 0.9.3.0 standalone; uzak grid not-tested) | spike + GridLoginIntegrationTests (gerçek login; yanlış parola reddi) |
| Logout / session cleanup | **supported** (yerel) | WS kapanışında gerçek LogoutAsync; oturum Closed (entegrasyon testi) |
| Region info | **supported** (yerel) | Sim=TestDunya, handle, 256x256 |
| Agent position/rotation | **partial** (login anı okunur; sürekli akış Faz 04) | spike: RelativePosition (128,128,26.1) |
| Capability seti | not-tested (kayıt Faz 04) | `show caps list` çıktısı henüz alınmadı |
| Chat / avatar presence / inventory / mesh-asset akışı | not-tested (plan fazları) | Faz 04+ |

`docs/decisions/COMPATIBILITY_RISK_REGISTER.md`: R1 skoru 9→6 (yerel grid gerçek protokol kanıtını sağladı; uzak grid hâlâ bekleniyor); Faz 03 ek bulguları (FakeGridClient yokluğu, LoginStatus sınırları, migration yarışması, konsol otomasyonu) eklendi.

## 7. Güvenlik ve performans bulguları
- **Redaksiyon (test güvencesinde):** gerçek grid login/logout akışında yakalanan TÜM loglarda OpenSim parolası, login URI'si ve agent kimliği **yok** (`Gercek_Grid_Login_Logout_Akimi`). Grid'in red sebebi metni de loglanmaz (değişken içerik + sızıntı yüzeyi; yalnız LoginStatusCode).
- **Kimlik bilgisi akışı:** parolalar yalnız Development yapılandırması + TEST_GRID_* env'lerinde; istemciden WS/REST üzerinden asla alınmaz; DTO'ya girmez.
- **Kaynak sınırı:** `MaxConcurrentGridSessions` (varsayılan 100) adapter'da uygulanır → LimitReached → AwaitingGrid/Pending (istek reddedilmez, dürüst durum bildirilir; Faz 04'te 429/odaklı hata değerlendirilir).
- **Grid logout'u dayanıklı:** WS kapanışı logout hatasından etkilenmez (hata uyarıyla loglanır; oturum yine Closed).
- Performans ölçümü kapsam dışı (ölçüm iddiası yok); tek login ~1–2 sn yerel gridde (el notu, benchmark değil).

## 8. Bilinen sorunlar / bloklarajlar
1. **Uzak test grid'i hâlâ TBD** (kullanıcı girdisi): cap seti, hypergrid davranışı, para modülü, viewer politikası uzak gridte doğrulanamadı (OPEN_SIM_TEST_PROFILE.md uzak sütunları TBD).
2. **Login WS'yi bloklar** (Faz 03 kısıtı; Faz 04'te olay bazlı) — yavaş bir gridde handshake LoginTimeoutSeconds kadar sürebilir.
3. **LibreMetaverse iç konsol logları** (Console.WriteLine; "Failed to retrieve wearables…") appearance uyarıları — R8 (appearance MVP dışı) kapsamında beklenen gürültü; yapısal loglarımıza girmez.
4. **Rejected ayrımı LoginStatus koduna dayanır** (auth'e özgü kod yok) — yanlış parola ile "grid kapalı" ayırt edilemeyebilir; Faz 04'te login yanıt verisiyle iyileştirilir.
5. Grid kurulumu `/tmp` tabanlı (sandbox untrusted-download kuralı): sandbox geri dönüşümünde yeniden kurulmalıdır (betik idempotent: `bash scripts/dev/opensim-setup.sh`).
6. WS komut sözleşmesi hâlâ yok (Faz 04 CommandEnvelope); grid olay akışı (chat/movement) Faz 04'te köprülenir.

## 9. Manuel test adımları
1. Yerel grid: `bash scripts/dev/opensim-setup.sh` → "HAZIR" çıktısı (login http://127.0.0.1:9000/).
2. `npm run check` → tüm kapılar.
3. Gerçek grid entegrasyonu: `TEST_GRID_LOGIN_URI='http://127.0.0.1:9000/' TEST_GRID_FIRST='Test' TEST_GRID_LAST='Bir' TEST_GRID_PASSWORD='test1234' dotnet test tests/gateway --filter GridLoginIntegration` → 2/2 (SKIP satırları env yoksa).
4. `dotnet run --project services/gateway/src/OpenSimGateway.Api` (Development):
   - `POST /dev/login` (devuser) → token; `wscat -H "Authorization: Bearer $TOKEN" ws://localhost:5000/ws` → ilk olay **`Active/None`** (gerçek grid login'i; appsettings.Development.json OpenSim:LoginUri hazır).
   - Yanlış hesap eşlemesiyle: `DevAuth:Users:0:OpenSim:Password` bozuk → ilk olay `Failed/Aborted`.
5. Spike: `dotnet run --project scripts/phase03-lmv-login-spike` → TÜM SENARYOLAR PASS.

## 10. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** (Faz 04 — WebSocket event bridge: normalleştirilmiş olaylar + CommandEnvelope)
- Gerekçe: Faz 03 kabul kriterleri karşılandı:
  1. ✔ Gerçek OpenSim login/logout çalışıyor (gerçek grid; spike + entegrasyon testleri kanıtı).
  2. ✔ Login süreci ve durumları makine ile modellendi (AwaitingGrid/Active/Failed geçişleri; sözleşme şeması uyumlu).
  3. ✔ Kimlik bilgileri istemciden alınmaz; loglara yazılmaz (redaksiyon testi gerçek grid akışında).
  4. ✔ Faz raporu + uyumluluk matrisi + test profili güncellendi.
- Faz 04 girdileri hazır: gerçek grid ayakta (chat/movement round-trip testleri için), WS zarf sözleşmesi + FakeGridClient bulgusu kayıtlı, `Self.Chat`/`ChatFromSimulator`/`SendUpdate` imzaları Faz 00 spike'ında derlenmiş.
