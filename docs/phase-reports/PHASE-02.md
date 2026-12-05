# Faz 02 — Tamamlanma Raporu (PHASE-02)

## 1. Özet
- Faz: 02 — ASP.NET Core Gateway Omurgası
- Tarih: 2026-12-05
- Sonuç: **PASS** (kapsam içi tüm görev/test/kabul maddeleri tamam). Sınır: **gerçek PostgreSQL'e uygulanabilen migration/readiness testleri** sandbox'ta Postgres olmadığından (sudo yok, kurulum mümkün değil) çalıştırılamadı; bu testler `TEST_DATABASE_URL` tanımlıysa gerçek DB'de koşar ve CI'da **postgres service** ile otomatik çalışır (bkz. §8).

## 2. Yapılanlar
- **Katmanlı tek servis (Görev 1):** Faz 01'in tek csproj'u 5 katmana bölündü (mikroservis yok): `src/OpenSimGateway.Api` (uçlar/middleware/rate limit), `.Application` (use-case + portlar + DTO), `.Domain` (AppSession + durum makineleri), `.Infrastructure` (EF Core/PostgreSQL, repository, JWT, dev kullanıcı deposu), `.OpenSimAdapter` (Faz 02: `NullOpenSimSessionAdapter` — açıkça etiketli, sahte başarı üretmez). Çözüm dosyası: `services/gateway/OpenSimGateway.slnx`.
- **Omurga (Görev 2):** liveness `/health` (DB'den bağımsız) + readiness `/health/ready` (PostgreSQL `CanConnect`); yapısal log (üretimde JSON console); correlation ID; merkezi hata modeli (hata zarfı sözleşmesi — Faz 01'den taşındı).
- **JWT auth (Görev 3):** HS256 access token üretimi/çözümlemesi (MS `JsonWebTokenHandler`, 15 dk ömür); `Authorization: Bearer` koruması; **dev auth yalnız Development'ta**: `POST /dev/login` uçları ve `IDevUserStore` DI kaydı yalnız Development'ta var (üretimde eşleşmez/kod çözülemez); üretimde varsayılan imza anahtarıyla **açılış reddi**.
- **Session domain modeli (Görev 4):** `AppSession` (Id, AppUserId, OpenSimGridId, OpenSimAgentId, Status, ReconnectState, CreatedAt, LastActivityAt, ClosedAt) + `SessionStatus`/`ReconnectState` makineleri; gizli protokol verisi (circuit code, session key, caps URL) modele ve DTO'lara **giremez** (kural kod ve testle sabitlendi).
- **PostgreSQL migration (Görev 5):** EF Core 10 + Npgsql 10.0.4; tek tablo `gateway.sessions` (+ `ix_sessions_app_user_created`); migration `20261205012242_InitialSessions`; `dotnet-ef` 10.0.15 repo-local tool manifest'i ile (`.config/dotnet-tools.json`). Güvenli strateji: additive-only + açılışta otomatik migrate yok + up/down script'leri `IMigrator.GenerateScript` ile offline doğrulanır.
- **WebSocket iskeleti (Görev 6):** `GET /ws` (Bearer) → upgrade → oturum açılır (DB) → sözleşmeye uygun ilk `session.state` olayı (EventEnvelope) → alım döngüsü (etkinlik damgası + boşta kalma zaman aşımı) → kapanışta oturum `Closed`. OpenSim olay akışı yok (Faz 04); NullAdapter dürüst `AwaitingGrid` durumu bildirir.
- **Rate limiting + bağlantı sınırları (Görev 7):** `auth` (IP → 5/dk dev login), `api` (kullanıcı → 100/dk), `ws` (kullanıcı → **2 eşzamanlı bağlantı**); red → 429 + `RATE_LIMITED` hata zarfı (+ sabit pencerede `Retry-After`).
- **Sözleşme dokümantasyonu (Görev 8):** `docs/contracts/API.md` + `docs/contracts/WEBSOCKET.md`; tek kaynak şemalar: `packages/contracts/schemas/v1/` (+ `events/session-state.schema.json`).

## 3. Değişen dosyalar
- **Eklenen:** 5 katman projesi (`services/gateway/src/**` — Api uçları/middleware/rate limit/health; Application SessionService/ITokenService/IDevUserStore/ISessionRepository/IOpenSimSessionAdapter/AppSessionDto; Domain AppSession/SessionStates; Infrastructure GatewayDbContext/SessionRepository/JwtTokenService/AuthOptions/DevAuthOptions/ConfigDevUserStore/DesignTimeFactory/DI; OpenSimAdapter NullOpenSimSessionAdapter), migration dosyaları, `OpenSimGateway.slnx`, testler (`GatewayTestAppFactory` [etiketli test double + log yakalayıcı], `AuthTests`, `HealthTests`, `WebSocketTests`, `SessionApiTests`, `RateLimitTests`, `LoggingRedactionTests`, `MigrationTests`), `packages/contracts/schemas/v1/events/session-state.schema.json`, `docs/contracts/API.md`, `docs/contracts/WEBSOCKET.md`, `.config/dotnet-tools.json`
- **Güncellenen:** `Directory.Packages.props` (Npgsql/EF/JWT/Logging.Abstractions/Options.ConfigurationExtensions/Options.DataAnnotations), `tests/gateway` (yeni yapı + 20 yeni test), `.github/workflows/ci.yml` (gateway job'a postgres:16 service + `TEST_DATABASE_URL`), kök `package.json` + `scripts/dev/check-all.sh` (yeni yollar), `README_TR.md`, `services/gateway/README.md`, `.env.example`
- **Silinen:** Faz 01'in kök `OpenSimGateway.csproj`/`Program.cs` (içerik Api projesine taşındı; Faz 01 test davranışları korundu — 13/13 hâlâ geçiyor)

## 4. Mimari / teknik kararlar
1. **Boru hattı sırası (kritik bulgu):** WebApplication minimal hosting'de `UseRouting`/`UseAuthorization` açıkça çağrılmazsa framework yetkilendirmeyi kullanıcı middleware'lerinden **önce** yerleştirir; bu durumda `UseAuthentication`'ımız yetkilendirmeden sonra kalır ve tüm token'lı istekler anonim 401 döner (araştırmada iki problu izlemeyle kanıtlandı). Çözüm: `correlation → exception → UseRouting → UseAuthentication → UseRateLimiter → UseAuthorization → UseWebSockets` açık sırası.
2. **Dev auth kaydı ortam koşullu:** `DevAuthOptions` doğrulaması üretimde (users listesi boş) açılışı engellediğinden dev auth kaydı (`IDevUserStore` + options) tamamen `if (IsDevelopment)` altına alındı — üretimde tip DI'da yok (yanlış kullanım anında net hata).
3. **AuthOptions Infrastructure'da:** JwtBearer (Api) ve token üretimi (Infrastructure) aynı ayarları kullanır; referans döngüsünü önlemek için ayar sınıfı Infrastructure'da (Api → Infrastructure yönü).
4. **Liveness/readiness ayrımı:** `/health` yalnız süreci denetler (predicate ile `ready` etiketli kontroller hariç); `/health/ready` yalnız PostgreSQL'i.
5. **Test double politikası:** uçtan uca WS/REST testleri `InMemorySessionRepository` kullanır — **açıkça etiketli**; gerçek EF/PostgreSQL yolu `MigrationTests` (TEST_DATABASE_URL varsa) + CI postgres service'te doğrulanır (AGENTS.md §9 mock/gerçek ayrımı).
6. **WS açılış durumu dürüst:** NullAdapter hiçbir zaman "bağlandı" bildirmez → `status: AwaitingGrid`, `reconnectState: Pending`. Faz 03'te gerçek adapter `Active/None` üretecek.
7. **Eşzamanlılık sınırlayıcı Retry-After üretmez** (sabit pencere üretir) → test beklentileri buna göre (WS 429 testi yalnız zarfı denetler).
8. **Güvenli migration:** sunucu açılışında migrate yok; `dotnet ef database update` deploy adımı; up/down offline script üretimi test güvencesinde.

## 5. Testler
| Komut / Test | Sonuç | Not |
|---|---|---|
| `dotnet build services/gateway/OpenSimGateway.slnx` | **PASS** | 5 proje + test projesi |
| `dotnet test tests/gateway` | **PASS** | **33/33**: Faz 01 koruması (13) + auth (6: login 401/token'sız 401/geçersiz token 401/geçerli token 200/üretim anahtar reddi) + health (3: liveness DB'siz 200, readiness DB'siz 503, ready SKIP) + WS (3: 401, handshake+ilk olay sözleşme uyumu+kapanış, 2 eşzamanlı+3. 429) + ownership (2: yabancı 404, rastgele 404) + rate limit (2: auth 6.→429, api 101.→429) + redaction (1: parola/token log dışı) + migration offline (3: up script, down script, gerçek DB SKIP) |
| `npm --prefix packages/contracts test` | **PASS** | **11/11** (8 Faz 01 + 3 `session.state`: geçerli açılış olayı, enum dışı red, allOf zarf red) |
| `npm --prefix apps/mobile run lint` + `typecheck` | **PASS** | Faz 02'de mobil kapsam değişikliği yok; kapılar temiz |
| `bash scripts/dev/check-all.sh` (CI dry run) | **PASS** | "TÜM KAPILAR GEÇTİ ✔" |
| CI YAML | **PASS** | gateway job: `services: postgres:16` + `TEST_DATABASE_URL` doğrulandı |
| Gerçek PostgreSQL migration up/down + readiness (TEST_DATABASE_URL) | **SKIP** | Sandbox'ta Postgres yok (sudo yok); CI'da otomatik çalışır; testler açıkça SKIP mesajı basar |

## 6. OpenSimulator uyumluluk matrisi
| Özellik | Durum | Grid / sürüm | Kanıt |
|---|---|---|---|
| (Faz 02'de grid entegrasyonu yok — omurga fazı) | — | — | `NullOpenSimSessionAdapter` dürüst `NotAvailable`; sahte başarı yok |

`GatewayOptions.GridLoginUri` hâlâ boş (TBD: `docs/decisions/OPEN_SIM_TEST_PROFILE.md`, Faz 03 girdisi). Matris kayıtları `docs/decisions/COMPATIBILITY_RISK_REGISTER.md`'de değişmedi.

## 7. Güvenlik ve performans bulguları
- **Ownership:** `SessionRepository.FindForOwnerAsync` sorguda `app_user_id` filtresi uygular → başkasının oturumu "yok" ile aynı (IDOR önlemi); test güvencesinde.
- **Redaksiyon:** login (başarılı/başarısız) + Bearer istekleri sonrası yakalanan tüm loglarda parola ve token değeri **yok** (test güvencesinde). Caps URL kapsamı Faz 03'te adapter loglarına genişletilecek (belge ve test notu hazır).
- **Üretim koruması:** varsayılan imza anahtarıyla üretim açılışı `InvalidOperationException` ile reddedilir; `/dev/*` uçları üretimde eşleşmez (test güvencesinde).
- **Sızıntı:** hata yanıtlarında istisna tipi/izleme yok (Faz 01 testi korundu).
- Performans ölçümü bu fazın kapsamı değil (ölçüm iddiası yok); rate limit eşikleri ilk gerçekçi varsayımlarla (auth 5/dk, api 100/dk, ws 2) sabitlendi — Faz 04+ yük verisiyle gözden geçirilecek.

## 8. Bilinen sorunlar / blokajlar
1. **Gerçek PostgreSQL sandbox'ta yok** (sudo yok; apt kurulumu imkânsız) → `MigrationTests` gerçek-DB dalı ve `HealthTests.Readiness_DB_Erisimi_Varsa` sandbox'ta SKIP mesajıyla geçer; CI'da postgres service ile gerçek koşar. Bu fazın "DB migration up/down" testi offline script üretimiyle sandbox'ta, gerçek uygulama ile CI'da karşılanır.
2. **Test grid bilgisi TBD** — `docs/decisions/OPEN_SIM_TEST_PROFILE.md` (Faz 03'ün kritik girdisi; çözülmeden LibreMetaverse adapter gerçek grid'e bağlanamaz).
3. WS boşta kalma zaman aşımı için otomatik test yok (options alt sınırı 15 sn → test beklemesi pahalı); manuel adım §9'da.
4. Android derleme yine CI işi olarak duruyor; sandbox'ta Android SDK yok (Faz 01 riski R13 sürüyor).
5. `Microsoft.NET.Test.Sdk 18.12` bilgilendirici `VSTEST_ARTIFACTS_DIRECTORY` mesajı basıyor (hatasız; sürüm yükseltme Faz 03'te gözden geçirilir).
6. WS komut sözleşmesi yoktur (bilinçli — Faz 04 `CommandEnvelope`); istemci metinleri yalnız etkinlik damgası olarak işlenir.

## 9. Manuel test adımları
1. `npm run check` → tüm kapılar + `TÜM KAPILAR GEÇTİ ✔`.
2. `dotnet run --project services/gateway/src/OpenSimGateway.Api` (Development):
   - `curl http://localhost:5000/health` → `Healthy`; `/health/ready` → DB yoksa 503 `Unhealthy`.
   - `curl -X POST http://localhost:5000/dev/login -d '{"username":"devuser","password":"dev-local-pass"}'` (Content-Type: application/json) → `accessToken`.
   - `curl -H "Authorization: Bearer $TOKEN" http://localhost:5000/api/v1/sessions` → `{items:[],count:0}`; token'sız → 401.
   - WS (wscat): `wscat -H "Authorization: Bearer $TOKEN" ws://localhost:5000/ws` → ilk `session.state` olayı (`AwaitingGrid`/`Pending`); bağlantıyı kapatınca `GET /api/v1/sessions/{sessionId}` → `status: Closed`.
   - Aynı kullanıcı 3. eşzamanlı WS denemesi → 429.
3. Gerçek DB varsa: `TEST_DATABASE_URL='Host=…' dotnet test tests/gateway` → migration up/down + readiness Healthy testleri gerçek koşar.
4. Üretim denemesi: `ASPNETCORE_ENVIRONMENT=Production dotnet run --project …` → varsayılan anahtarla açılış reddi; `AUTH__SIGNINGKEY=<32+ karakter>` verilirse açılır, `/dev/login` → 404.

## 10. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** (Faz 03 — OpenSim adapter / LibreMetaverse için)
- Gerekçe: Faz 02 kabul kriterlerinin tamamı karşılandı:
  1. ✔ Gateway prod ortamında Development auth kullanamaz (açılış reddi + uç eşleşmemesi + DI kaydının olmaması; `Uretim_Ortaminda_Dev_Uclari_Erisilemez_Dir`, `Uretimde_Varsayilan_Anahtar_Ile_Baslamaz`).
  2. ✔ Session ID tahmin edilebilir olsa bile ownership kontrolü yapılır (`Baska_Kullanicinin_Oturumu_404_Doner`; sorgu katmanında `app_user_id` filtresi).
  3. ✔ Token, password, caps URL loglanmaz (`Parola_Ve_Token_Loglara_Yazilmaz`; caps URL Faz 03 notu).
  4. ✔ Faz raporu oluşturuldu (bu dosya).
- Prompt test maddeleri: auth middleware unit/integration ✔ (6 test), health/readiness ✔ (3), migration up/down veya güvenli strateji ✔ (offline up/down + additive-only strateji; gerçek DB CI'da), WS unauthorized/authorized handshake ✔ (3), rate limit ✔ (2).
- Faz 03 öncesi zorunlu girdi: **test grid profili** (`OPEN_SIM_TEST_PROFILE.md` TBD'si çözülmeli; LibreMetaverse 3.5.0 spike doğrulaması Faz 00'dan hazır).

## 11. Push sonrası CI düzeltmeleri (2026-12-05, ilk GitHub çalıştırması)

İlk CI çalıştırması (github.com/aliyuzerler/vr_dunya) üç işte hata buldu; üçü düzeltildi ve yerelde doğrulandı:

1. **Mobil — `expo-env.d.ts` repoda değildi:** Expo şablonunun .gitignore'u bu tip bildirim dosyasını yok sayıyordu; taze checkout'ta `import '@/global.css'` çözülemiyor (TS2882). Dosya artık takip ediliyor (CI tip kontrolü için gerekli; içerik sabit bir referans direktifi).
2. **Android — `npm --prefix ... exec expo prebuild` yanlış çalışma dizini:** expo CLI kök dizinden çalışıp "expo is not installed" alıyordu; adım `working-directory: apps/mobile` + `npx expo prebuild` olarak düzeltildi.
3. **Gateway — `MigrationTests.TableExistsAsync` SQL söz dizimi hatası:** `sql + " AS \"Value\""` birleştirmesi sonu `;` ile biten sorguya uygulanınca PostgreSQL 42601 hatası veriyordu; sorgu tek ifadede (`... ) AS "Value"`) yeniden yazıldı. CI'ın gerçek Postgres'i, sandbox'ın yakalayamadığı bu hatayı yakaladı — sürecin işe yaradığının kanıtı.
4. **Ek kazanç (bulgu 3'ün araştırmasıyla):** sandbox'ta köksüz PostgreSQL çalıştırma yolu bulundu (zonky embedded-postgres binary'leri, Maven Central; `initdb --auth=trust`). Böylece gerçek DB migration up/down + readiness testleri artık sandbox'ta da koşuyor: **33/33 test gerçek PostgreSQL 16.4 ile geçti** (önceden SKIP eden gerçek-DB testleri dahil).
