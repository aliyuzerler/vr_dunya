# OpenSimulator Test Profili (OPEN_SIM_TEST_PROFILE.md)

- Doküman tarihi: 2026-12-05 (Faz 00) — güncelleme: 2026-12-05 (Faz 03)
- Durum: **Yerel geliştirme grid'i KURULDU VE DOĞRULANDI** (aşağıda, tek kaynak kurulum betiğiyle).
  Kullanıcının uzak test grid'i hâlâ sağlanmadı; uzak gride ait alanlar `TBD` kalır.
- Kural: Bu dosyadaki hiçbir grid bilgisi varsayılmaz veya uydurulmaz (AGENTS.md §9). Bir alan doldurulmadan önce gerçek test ortamından ölçüm/belge ile doğrulanır.

## 1. Test grid'i

| Alan | Yerel geliştirme grid'i (DOĞRULANDI) | Uzak kullanıcı grid'i |
|---|---|---|
| Grid adı | hippogrid (0.9.3.0 dağıtım varsayılanı) | TBD |
| Grid tipi | standalone (tek `OpenSim.dll`, Robust yok) | TBD |
| Login URI | `http://127.0.0.1:9000/` | TBD |
| OpenSimulator sürümü | **0.9.3.0** (resmi dist, 2024-11-08 derleme) | TBD |
| Çalışma modu | standalone + SQLite (tüm servisler gömülü) | TBD |
| Hypergrid | kapalı (Standalone.ini varsayılanı) | TBD |
| Etkin modüller | para modülü yok (varsayılan); Mesh var; voice yok | TBD |
| Capability seti | `show caps list` çıktısı henüz kayda alınmadı (Faz 04 girdisi) | TBD |
| Viewer politikası | kısıtlama yok (LibreMetaverse istemcisi kabul edilir — kanıt: spike + entegrasyon testleri) | TBD |
| Çalışma ortamı | .NET 8.0.34 runtime (köksüz), sandbox Linux x64 | TBD |

## 2. Test hesapları

| Alan | Değer |
|---|---|
| Test avatarı #1 (ad/soyad) | **Test Bir** (parola: test1234 — yerel test değeri) |
| Test avatarı #2 (iki kullanıcı aynı region'da testi için) | **Iki Kisilik** (parola: test1234 — yerel test değeri) |
| Estate sahibi (ilk açılış sihirbazı) | Test User (parola: test) |
| Parola saklama yöntemi | Yerel grid parolaları Development yapılandırmasında (appsettings.Development.json — yalnız localhost) ve `TEST_GRID_*` ortam değişkenlerinde; repoya gerçek kullanıcı verisi girmez. Uzak grid için secret manager. |
| Hesap oluşturma yöntemi | `create user <ad> <soyad> <parola>` konsol komutu (`scripts/dev/opensim-create-user.py` sarar) |

## 3. Test bölgesi (region)

| Alan | Değer |
|---|---|
| Region adı | TestDunya |
| Region boyutu | 256x256x256 (standart, varregion değil) |
| Koordinat | 1000,1000 (handle 1099511628032000) |
| Estate | TestDunya (owner: Test User) |
| Fizik | BulletSim (dağıtım lib64 native kütüphanesiyle) |
| Test içerikleri | Boş region (prim yok) — içerik yerleştirme Faz 07'ye |

## 4. Test senaryoları (docs/06_TEST_STRATEJISI.md §"OpenSimulator gerçek entegrasyon testleri" ile hizalı)

Gerçek grid profili doldurulduğunda sırasıyla çalıştırılacak testler:

1. Başarılı login / yanlış parola davranışı / temiz logout (`Network.LoginAsync`, `LoginProgress`, `LogoutAsync`).
2. Gateway yeniden başlatma sonrası LibreMetaverse oturumu kapanışı ve WebSocket reconnect.
3. Region bilgisi (sim adı, boyut) ve agent konumu (`Self.SimPosition`).
4. İki test avatarı aynı region'da birbirini görüyor mu (avatar presence/transform).
5. Hareket komutu → position update ve istemci tarafı interpolasyon.
6. Local chat round-trip (`Self.Chat` → `Self.ChatFromSimulator`).
7. Obje update/delete; desteklenmeyen obje türü için fallback.
8. App arka plana alınıp geri getirildiğinde oturum davranışı.
9. Teleport/region crossing (Faz 12'de ayrıntılandırılır).
10. Flood/rate-limit ve session ownership (Faz 02/04 altyapısıyla).

## 5. Geliştirme ortamı (Faz 03 güncellemesi)

1. **Yerel OpenSimulator standalone — KURULDU VE DOĞRULANDI (Faz 03):**
   - Kurulum: `bash scripts/dev/opensim-setup.sh` (idempotent; sürüm ve kaynak resmi
     opensimulator.org/dist'ten seçildi: 0.9.3.0 — wiki gereksinim sayfası dotnet8 ister).
   - Gerçek protokol kanıtları: login/logout/yanlış parola reddi (spike:
     `scripts/phase03-lmv-login-spike/spike_output.txt`), uçtan uca WS login akışı ve
     log redaksiyonu (`GridLoginIntegrationTests` — 43/43 test, gerçek grid + gerçek
     PostgreSQL ile).
2. **Birim/entegrasyon katmanı (mock — açıkça etiketlenir):** `IOpenSimSessionAdapter`
   portu üzerinden `FakeOpenSimSessionAdapter` (test double; gateway iç mantığını
   doğrular). NOT: LibreMetaverse 3.5.0 paketinde `IGridClient` mevcut (yansımayla
   doğrulandı) ama `FakeGridClient`/`AddGridClient` YOKTUR — QUICK_REFERENCE'taki bu
   iddia pakette doğrulanamadı; test seam'i olarak kendi port'umuz kullanılır.
3. **Uzak test grid'i:** hâlâ kullanıcıdan bekleniyor; alanlar TBD kalır. Kamu grid'i
   koşulları sağlanmadan kullanılmaz.

## 6. Güvenlik notları

- Login URI, seed capability URL'leri ve session anahtarları test raporlarında/loglarda tam yazılmaz; kısaltılır (docs/04_GUVENLIK.md).
- Test hesapları üretim hesaplarıyla karıştırılmaz; test grid'i dışına parola sızmaz.

## 7. Değişiklik geçmişi

| Tarih | Değişiklik |
|---|---|
| 2026-12-05 | Faz 00'de oluşturuldu; tüm grid alanları TBD olarak işaretlendi. |
| 2026-12-05 | Faz 03: yerel geliştirme grid'i (0.9.3.0 standalone) kuruldu ve doğrulandı; §1–3 yerel değerlerle dolduruldu, §5 güncellendi. Uzak grid alanları TBD kalır. |
