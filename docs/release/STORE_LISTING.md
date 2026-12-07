# Mağaza Yayın Paketi Taslağı (Faz 15)

> prompts/15 Görev 9: "Store listing, privacy declarations, permissions,
> data safety, content rating ve moderation disclosures taslağı."
> Google Play odaklı taslak; App Store alanları benzerdir (İngilizce karşılıklar
> parantez içinde). Yayın öncesi hukuk onayı maddeleri ⚖️ ile işaretlidir
> (bkz. docs/PRIVACY_RETENTION.md).

## 1. Store listing (Google Play)

- **Uygulama adı:** VR Dünya (taslak; marka kararı kullanıcıya ait)
- **Kısa açıklama (80 kr):** Tarayıcı üstü sosyal 3D dünyalar; avatarınla
  keşfet, sohbet et, arkadaşlık kur.
- **Tam açıklama (özet):** OpenSimulator tabanlı sosyal sanal dünya istemcisi.
  Kendi bölgelerinde gez, gerçek zamanlı sohbet et, arkadaş listeni yönet,
  envanterini keşfet, mağazadan kozmetik al. Gizlilik ayarlarınla kimlerin
  seni görebileceğini sen belirle.
- **Kategori:** Sosyal (Social). **Fiyat:** Ücretsiz + uygulama içi satın alma
  (sanal kozmetik — gerçek para entegrasyonu YOK: sandbox; yayına kadar
  faturalandırma bağlanmayacaksa "Ücretsiz" kalır).
- **Görseller:** screenshots/01-19 (TASLAK ÖNİZLEME etiketli — mağaza için
  gerçek cihaz ekran görüntüleri çekilmelidir; blocker listesinde).
- **Etiketler:** çok oyunculu, sosyal, 3D.

## 2. Data safety formu (Google Play — taslak yanıtlar)

| Soru | Yanıt | Dayanak |
|---|---|---|
| Veri toplama | Evet (hesap bilgisi) | Kullanıcı adı/parola (kimlik doğrulama); parolalar depolanmaz — oturum anahtarı cihazda şifreli (SecureStore) |
| Kişisel bilgi | Toplamıyor | Profil alanı yok; doğum tarihi/telefon/e-posta istenmez |
| Finansal veri | Hayır | Gerçek ödeme entegre değil (sandbox mağaza); ⚖️ IAP bağlanınca güncellenir |
| Konum verisi | Hayır | GPS kullanılmıyor; "bölge görünürlüğü" sanal dünya koordinatıdır (kullanıcı gizlilik ayarıyla kapatılabilir) |
| Etkinlik/analitik | Hayır | Analitik SDK'sı YOK (bu faz) |
| Veri şifreleme | Aktarımda: Evet (HTTPS/WSS) | Cihazda: Evet (SecureStore) |
| Silme hakkı | Evet | Uygulama içi hesap silme (7 gün bekleme; PRIVACY_RETENTION.md §5) |
| Veri paylaşımı | Üçüncü tarafla YOK | SDK yok; ⚖️ reklam/crash servisi eklenirse form güncellenir |

## 3. İzinler (permissions)

Android: `INTERNET` (zorunlu — ağ) dışında izin istenmez (kamera, mikrofon,
konum, depolama YOK). iOS karşılığı: ağ kullanımı + App Transport Security
varsayılanları. Yeni bir izin eklenirse mağaza açıklaması + data safety güncellenir.

## 4. İçerik derecelendirmesi (IARC soruları — taslak)

- Şiddet: YOK (çatışma/savaş mekaniği yok).
- Çıplaklık/cinsellik: YOK (avatar kıyafet sistemi; UGC riski ⚖️ — bölge
  içerikleri kullanıcı üretimi: notice-and-takedown, PRIVACY_RETENTION.md §7).
- Kumar: YOK (sanal para ile kumar mekaniği yok; ⚖️ loot-box benzeri
  mekanik eklenirse pazarlanabilir kumar politikaları öncesi hukuk onayı).
- Çevrimiçi etkileşim: EVET → "kullanıcılar etkileşime girabilir" beyanı;
  sohbet moderasyonu + block/mute/rapor araçları (Faz 14) açıklanır.
- Kişisel veri toplama (çocuklar): 13 yaş altı hedeflenmez; COPPA/KVKK
  çocuk hükümleri ⚖️ (yaş doğrulama YOK — PRIVACY_RETENTION.md §7).
- Önerilen başlangıç derecelendirmesi: PEGI 12 / ESRB T (çevrimiçi etkileşim +
  UGC nedeniyle) — nihai sertifika IARC anketiyle bağlanır. ⚖️

## 5. Moderasyon açıklaması (moderation disclosures)

Mağaza metnine eklenecek beyan taslağı: "Kullanıcılar birbirleriyle gerçek
zamanlı sohbette etkileşime girer. Taciz/istismar bildirme, engelleme ve
sessize alma araçları uygulama içindedir; bildirimler moderasyon ekibince
incelenir (yanıt süresi hedefi SLA dokümanında). Uygunsuz davranan hesaplar
geçici/süresiz kapatılabilir; karara itiraz hakkı vardır."

## 6. Yayın öncesi zorunlu tamamlanacaklar (blocker listesi)

1. Gerçek cihaz ekran görüntüleri/fotoğrafları (TASLAK etiketliler mağazada
   kullanılamaz).
2. Gizlilik politikası sayfası (yayın URL'si) — PRIVACY_RETENTION.md'den
   türetilir; ⚖️ onay.
3. Kullanım şartları sayfası — ⚖️ onay.
4. Uygulama adı/marka + paket adının (`com.anonymous.opensimdunya`)
   yayınlık öncesi sonlandırılması (ör. `com.<sirket>.vrdunya`).
5. Test hesapları (Play "kapalı test" aşaması için) + TestFlight ekibi listesi.
