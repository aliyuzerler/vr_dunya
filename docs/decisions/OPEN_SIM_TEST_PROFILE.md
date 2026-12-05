# OpenSimulator Test Profili (OPEN_SIM_TEST_PROFILE.md)

- Doküman tarihi: 2026-12-05 (Faz 00)
- Durum: **Grid bilgisi kullanıcıdan henüz sağlanmadı — bilinmeyen tüm alanlar `TBD`**
- Kural: Bu dosyadaki hiçbir grid bilgisi varsayılmaz veya uydurulmaz (AGENTS.md §9). Bir alan doldurulmadan önce gerçek test ortamından ölçüm/belge ile doğrulanır.

## 1. Test grid'i

| Alan | Değer | Kaynak |
|---|---|---|
| Grid adı | TBD | Kullanıcı sağlayacak |
| Grid tipi | TBD (standalone / grid / hypergrid etkin mi?) | Kullanıcı sağlayacak |
| Login URI | TBD (ör. `https://<host>/login`) | Kullanıcı sağlayacak |
| OpenSimulator sürümü | TBD (ör. 0.9.3.1, 0.9.3.2 — uydurma) | Grid yöneticisi / konsol `show version` |
| Çalışma modu | TBD (standalone `OpenSim.exe` mi, `Robust` grid mi) | Grid yöneticisi |
| Hypergrid | TBD (açık/kapalı) | Grid yöneticisi |
| Etkin modüller | TBD (para modülü var mı, hangisi; voice; Mesh vb.) | Grid yöneticisi |
| Capability seti | TBD (`show caps list` çıktısı; hangi cap'ler açık) | Grid konsolu |
| Viewer politikası | TBD (viewer erişim kısıtlaması / allowlist var mı) | Grid yöneticisi |

## 2. Test hesapları

| Alan | Değer |
|---|---|
| Test avatarı #1 (ad/soyad) | TBD |
| Test avatarı #2 (iki kullanıcı aynı region'da testi için) | TBD |
| Parola saklama yöntemi | Gerçek parolalar repoya/yapılandırma dosyalarına yazılmaz; test ortamında `.env` (gitignore'da) veya secret manager. |
| Hesap oluşturma yöntemi | TBD (`create user` konsol komutu mu, web kayıt mı) |

## 3. Test bölgesi (region)

| Alan | Değer |
|---|---|
| Region adı | TBD |
| Region boyutu | TBD (256x256 standart mı, varregion mı) |
| Koordinat | TBD |
| Test içerikleri | TBD (basit kutu/küre primleri; sculpt; mesh obje; animasyonlu obje) |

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

## 5. Grid sağlanana kadarki varsayılan geliştirme ortamı

Gerçek grid profili gelene kadar geliştirme iki katmanda yapılır ve **bu iki katman ayrı etiketlenir**:

1. **Birim/entegrasyon katmanı (mock — açıkça etiketlenir):** `IGridClient` arayüzü üzerinden `FakeGridClient` (LibreMetaverse 3.5.0 `QUICK_REFERENCE.md`'de belgelenmiş test ikamesi; ad alanı Faz 02'de test yazılırken kaynak koddan doğrulanacak). Bu testler gerçek grid davranışının kanıtı değildir; yalnızca gateway iç mantığını doğrular.
2. **Yerel OpenSimulator standalone (önerilen ikinci adım):** Sandbox'ta .NET 10 çalışma zamanı ile yerel bir OpenSimulator standalone (tek region) kurmak; iki test avatarı ile login/chat/movement gerçek protokol üzerinden doğrulanır. Bu seçenek Faz 03'te değerlendirilir; kurulum kaynağı ve sürüm o fazda resmi OpenSimulator dokümanlarından seçilir.

Gerçek uzak test grid'i (ör. kullanıcıya ait sunucu veya kamu test grid'i) hakkında hiçbir varsayım yapılmaz; kamu grid'lerinde hesap oluşturma ve kullanım koşulları kullanıcı tarafından sağlanmadan kullanılmaz.

## 6. Güvenlik notları

- Login URI, seed capability URL'leri ve session anahtarları test raporlarında/loglarda tam yazılmaz; kısaltılır (docs/04_GUVENLIK.md).
- Test hesapları üretim hesaplarıyla karıştırılmaz; test grid'i dışına parola sızmaz.

## 7. Değişiklik geçmişi

| Tarih | Değişiklik |
|---|---|
| 2026-12-05 | Faz 00'de oluşturuldu; tüm grid alanları TBD olarak işaretlendi. |
