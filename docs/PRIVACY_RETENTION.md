# Gizlilik, Veri Saklama ve Topluluk Güvenliği Politikası (Faz 14)

> Bu doküman prompts/14 Görev 4-5-7'nin teslimatıdır: kullanıcı gizlilik ayarları, veri
> saklama (retention), dışa aktarma ve hesap silme süreçleri ile çocuk güvenliği, yaş
> derecelendirmesi, UGC ve sesli iletişim risklerinin ürün politikası çerçevesi.
> Hukuki inceleme gerektiren noktalar **⚖️ HUKUK** etiketiyle işaretlidir; bunlar
> gerçekten uygulanmadan önce yayın ülkesine göre avukat onayı ZORUNLUDUR.

## 1. Kapsam ve İlkeler

- Kişisel veri asgari toplanır: kimlik (AppUserId + geliştirme aşamasında yerel hesap),
  oturum kayıtları, kullanıcı üretimi içerik ifadeleri (sohbet), ekonomi kayıtları ve
  moderasyon kayıtları. Davranışsal profil, reklam kimliği ya da üçüncü taraf izleyici YOKTUR.
- Kullanıcı; kimlerin mesaj gönderebileceğini, çevrimiçi durumunun, arkadaş listesinin ve
  bulunduğu bölgenin görünümünü kendisi yönetir (aşağıda §2).
- Açık uç ilkesi: bilinmeyen özellikler kapalıdır; varsayılanlar güvenli tarafadır
  (DM=Friends, konum gizli).

## 2. Kullanıcı Gizlilik Ayarları (uygulandı)

| Ayar | Değerler | Varsayılan | Etki (nerede uygulanır) |
|---|---|---|---|
| Doğrudan mesaj izni | Everyone / Friends / None | **Friends** | `PrivacyService.CanDirectMessageAsync`; DM kanalı ileriki fazda açıldığında bu denetim kullanılır. Block her durumda DM'i keser. |
| Çevrimiçi durum | açık / kapalı | açık | Kapalıysa `friends.online/offline` presence olayları o kullanıcı için köprüde DÜŞÜRÜLÜR (durumu sızdırılmaz). |
| Arkadaş listesi görünürlüğü | Everyone / Friends / Private | **Friends** | Arkadaş listesi paylaşım uçları (ileri faz) bu ayarı denetler. |
| Konum/bölge görünürlüğü | açık / kapalı | **kapalı** | Bölge/konum gösteren uçlar ve dünya içi "kim nerede" listesi (ileri faz) bu ayarı denetler. |

Uçlar: `GET/PUT /api/v1/privacy/settings` (yalnız kullanıcının kendi ayarı).
Block/mute listeleri: `POST/DELETE/GET /api/v1/moderation/blocks` ve `.../mutes`
(block: chat + arkadaşlık teklifi + DM keser; mute: yalnız chat görünürlüğü; tek yönlü).

## 3. Veri Saklama (Retention) Süreleri

| Veri | Saklama | Gerekçe |
|---|---|---|
| Oturum kayıtları (app_sessions) | 90 gün sonra temizlik | Teknik sorun giderme; hukuki değer taşımaz. |
| Sohbet içerikleri | **Depolanmaz** (aktarım dışı) | Grid tarafındaki geçici buffer dışında gateway sohbet metnini kalıcı tutmaz; moderasyon incelemesinde yalnız KULLANICININ RAPORUNDAKİ alıntı/açıklama + log correlation id kullanılır. ⚖️ HUKUK: kanıt muhafazası gerektiren suç bildirimleri için yasal saklama yükümlülükleri ülkeye göre değişebilir. |
| Moderasyon vakaları + audit trail | **2 yıl** (kapatıldıktan sonra) | Tekrarlayan istismar örüntülerini tespit; itiraz süreçlerinde adalet. Değişmez audit zinciri (moderation_actions) asla değiştirilemez. |
| Ban kayıtları | Ban bitişinden 1 yıl | Yeniden ihlal değerlendirmesi. |
| Ekonomi kayıtları (wallet/ledger/orders) | **10 yıl** | Mali kayıt niteliği; değişmez ledger (Faz 13). Hesap silinse de yalnız kullanıcı KİMLİĞİYLE ilişkilendirilir, kimliği anonim kalır (aşağıda §5). |
| Hesap silme talepleri | 3 yıl | Silme talebinin yapıldığına dair kanıt. |
| Loglar | 30 gün | Operasyon; correlation ID ile moderasyon vakasına bağlanır. Kullanıcı OpenSim parolaları, token'lar, capability URL'leri loglanmaz (mevcut redaction kuralları). |

⚖️ HUKUK: Yukarıdaki süreler ürün kararıdır; KVKK (TR) ve GDPR (AB) için yasal
yükümlülük saklama istisnalarının (veri işlemenin hukuki gereği) ülkeye göre
doğrulanması gerekir.

## 4. Veri Dışa Aktarma (Export)

`GET /api/v1/account/export` — kullanıcının KENDİ verisi JSON olarak: gizlilik
ayarları, engel/sessiz listeleri, açtığı şikâyetler + durumları, cüzdan özeti, etkin
ürün yetkileri, aktif ban bilgisi. Başka kullanıcının verisi bu uçtan alınamaz
(sahiplik zorunlu). Mobil uygulama: Gizlilik ekranı → "Verilerimi indir".

## 5. Hesap Silme (Right to Erasure) Akışı

1. Kullanıcı talebi oluşturur: `POST /api/v1/account/deletion-request` → durum
   `Scheduled`, **7 gün bekleme penceresi** (yanlışlıkla/kötü niyetle tetiklenemez;
   erken uygulama 409 `DELETION_GRACE_NOT_ELAPSED` ile reddedilir).
2. Bekleme penceresinde vazgeçebilir: `DELETE /api/v1/account/deletion-request`.
3. Pencere dolunca anonimleştirme uygulanır: gizlilik ayarları tam kapalıya döner,
   block/mute kayıtları temizlenir. **Ekonomi kayıtları değişmez ledger'da kalır**
   (mali kayıt saklama); buna karşılık kullanıcıyla ilişkilendirilebilir görünüm
   verileri gider. Moderasyon audit zinciri değişmez (denetlenebilirlik).
4. Uygulama ucu: `POST /api/v1/account/deletion-request/complete`. MVP'de bu adım
   operasyonel/tetikleyici; üretimde zamanlanmış iş yapar. **⚖️ HUKUK**: Kimlik
   doğrulaması güçlendirilmiş (şifreli hesap kurtarma zinciri) bir silme talebi
   süreci, gerçek üretimde yaş doğrulama ile birleştirilmelidir.

## 6. Moderasyon Modeli (özet — detay API.md)

- Rapor: kullanıcı/nesne/sohbet mesajı; sözleşmeli gerekçe kataloğu; 20/dk rate limit.
- Block/mute: self-servis; olay hattında anında etkili (§2).
- Moderatör yaptırımları: **her yaptırım bir VAKADAN doğar** — vaka dışı (keyfi)
  işlem uygulanamaz; her işlem ZORUNLU notla değişmez audit trail'e yazılır
  (`moderation_actions`), moderatör kimliğiyle. Least privilege: moderatörün kullanıcı
  verisini okuyan/yazan ucu YOKTUR; yalnız vaka işleme uçları açıktır (RBAC:
  `app_role` claim → "moderator" policy; normal kullanıcı 403).
- Ban: tam ban (giriş + WS 403 `USER_BANNED`) ve süreli sohbet yasağı (mute yaptırımı).
- Itiraz: yaptırım hedefi vaka üzerinden `Appealed` durumuna taşır; moderatör
  yeniden değerlendirir. Tam banlı kullanıcı login alamadığından itiraz MVP'te
  ban süresi sonrası ya da destek kanalı üzerinden yapılır — **⚖️ HUKUK**: tam ban
  itirazlarının erişilebilir bir dış kanaldan (e-posta/form) garanti edilmesi
  tüketici hakları kapsamında değerlendirilmelidir.

## 7. Çocuk Güvenliği, Yaş Derecelendirmesi, UGC ve Ses ⚖️ HUKUK

Bu bölüm ürün politikası çerçevesidir; **hiçbiri hukuki danışmanlık değildir** ve
yayın öncesi inceleme ZORUNLUDUR:

- **Yaş derecelendirmesi**: Ürün hedefi 13+ (AB PEGI 16 yerine 13+ hedefi; ABD
  COPPA 13 altı yasak varsayımı). Yaş DOĞRULAMASI (KYC) bu fazda YOK; kayıt
  akışında kendini beyan esaslıdır. ⚖️ HUKUK: COPPA (ABD), KVKK (TR; 13-18 için
  veli onayı düzenlemesi) ve AB DSA'nın yaş doğrulama beklentileri ülkeye göre
  farklı yükümlülük doğurur; yayın öncesi onay gerekir.
- **Çocuk güvenliği riskleri**: Yabancılarla sohbet + DM + arkadaşlık açık bir
  sosyal dünyadır. Bu fazdaki araçlar (block, mute, rapor, moderasyon) riski
  azaltır ama ortadan kaldırmaz. Ek önlemler ileri fazlarda değerlendirilecek:
  varsayılan DM=Friends (uygulandı), yeni hesaplar için sohbette "ilk kez"
  uyarıları, veli denetimi (yok — ⚖️ HUKUK değerlendirmesi), bölge bazlı
  "yetişkin bölgesi" etiketleme ve giriş yaşı doğrulama.
- **UGC (kullanıcı içerikleri)**: Bölge nesneleri, avatar görünümleri ve ileride
  ses/görüntü kullanıcı üretimidir. Ürün politikası: "bildir ve kaldır"
  (notice-and-takedown) — rapor → moderatör incelemesi → yaptırım; otomatik
  tarama (CSAM hash eşleme vb.) BU FAZDA YOK. ⚖️ HUKUK: AB DSA (büyük platform
  yükümlülükleri), e-Commerce Directive makale 14 notice-and-action ve TR'de
  5651 sayılı kanun içerik/yer sağlayıcı sorumlulukları esaslı biçimde
  incelenmelidir; sosyal dünya "hosting provider" statüsü taşır.
- **Sesli iletişim**: Bu ürün aşamasında ses/görüntü sohbeti YOK. Ekleneceği
  fazda risk değerlendirmesi ZORUNLU: canlı ses moderasyonu, yaşı küçük kullanıcı
  riski, kayıt politikası (kayıt YOK varsayımı) ve ⚖️ HUKUK: gizlilik/ihbar
  yükümlülükleri.
- **Ödeme**: Sanal ekonomi yalnız uygulama içi sandbox sağlayıcısıyla çalışır
  (Faz 13; gerçek para entegre DEĞİL). Gerçek ödeme eklenmeden Apple 3.1.1 /
  Google Play Billing politikaları + yerel mevzuat doğrulanacaktır (AGENTS.md §2-10).

## 8. Kullanıcılara Görünür Metin (şeffaflık)

Mobil uygulama Gizlilik ekranında (Türkçe): ayarlar, engellenenler, şikâyet
gönderme + şikâyet durumu, verilerimi indir, hesabımı sil (7 gün bekleme bilgisiyle).
Giriş yapılmadığında bu bölüm dürüst biçimde kilitli görünür.
