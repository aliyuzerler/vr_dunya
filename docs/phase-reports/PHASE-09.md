# Faz 09 — Tamamlanma Raporu (PHASE-09)

## 1. Özet
- Faz: 09 — Chat ve arkadaşlar (docs/07 "Mesajlaşma ve arkadaş akışları")
- Tarih: 2026-12-06
- Sonuç: **PASS** — sohbet hattı uçtan uca canlı (chat.message olayları chat-store'da listelenir; chat.send Normal/Whisper/Shout ile gönderilir; gateway rate limiti 20/dk korunur) ve arkadaşlık akışları GERÇEK LibreMetaverse Friends yöneticisiyle sözlleşti: friends.snapshot/online/offline olayları liste + çevrim durumu besler, gelen teklif friends.offer olayıyla gelir ve friends.accept/friends.decline komutlarıyla yanıtlanır, arkadaşlık bitirme friends.remove ile yapılır. Bozuk olay/payload çökertmez; sahte arkadaş listesi ÜRETİLMEZ (boş durum açık etiketli — AGENTS.md §9).

## 2. Yapılanlar
1. **Arkadaşlık sözleşmesi (contracts):** 6 yeni olay şeması (`friends.snapshot/online/offline/offer/response/removed`) + komut zarfına 4 yeni tip (`friends.offer/accept/decline/remove`, if/then payload kuralları UUID kalıplarıyla) + TS tipleri (`FriendEntry`, `FriendsSnapshotPayload`, `FriendOfferPayload`, `FriendsOfferPayload`, `FriendsRespondPayload`, `FriendsRemovePayload`, `CommandPayload` genişletildi). Node testleri 45→65 (20 yeni).
2. **Gateway event üretimi (bridge):** `LibreMetaverseEventBridge` artık Friends yöneticisini de dinler: `friendsListReady` → friends.snapshot (FriendList tam görüntüsü; boş/boşluklu ad null — sahte ad uydurulmaz), `FriendOnline/FriendOffline` → friends.online/offline, `FriendshipOffered` → friends.offer (AgentID+SessionID; teklif mesajı bu olay argümanlarında taşınmaz → null), `FriendshipResponse` → friends.response, `FriendshipTerminated` → friends.removed. UUID.Zero koruması: eksik kimlikte olay üretilmez.
3. **Gateway komut yürütme:** 4 yeni `WorldCommand` kaydı + WorldCommandService allowlist/parse/rate kuralları (offer: agentId UUID + opsiyonel mesaj ≤255; accept/decline: friendId + imSessionId UUID; remove: friendId; rate: offer 5/dk, accept/decline 10/dk, remove 5/dk) + adapter yürütmesi (GERÇEK LibreMetaverse: `Friends.OfferFriendship/AcceptFriendship/DeclineFriendship/TerminateFriendship`). `InternalsVisibleTo` (adapter→tests) event bridge sentetik-arg testleri için eklendi.
4. **Mobil chat:** `chat-store.ts` (eventId dedup, 100 giriş üst sınırı + tahliye sayacı, bozuk payload/bilinmeyen chatType yoksayımı) + `app/chat.tsx` (mesaj listesi, TextInput + gönder, Normal/Fısıltı/Bağırma seçici, yalnız Active oturumda gönderim — devre dışıyken açık uyarı, sahte başarı yok). connection-store chat.message olaylarını chat-store'a dağıtır; world ekranına "Sohbet" bağlantısı eklendi.
5. **Mobil arkadaşlar:** `friends-store.ts` (snapshot → tam görüntü değişimi; presence güncelleme — bilinmeyen arkadaş eklenir, null isim korunur; teklif kuyruğu imSessionId dedup; response → bildirim + kabulde listeye ekleme; removed → liste + teklif temizliği) + `app/friends.tsx` canlı ekran (çevrimiçiler önce + ada göre sıralı liste, çevrim rozeti, gelen teklifler Kabul/Reddet, Avatar UUID girdisi + opsiyonel mesajla teklif gönderimi — UUID doğrulamalı, arkadaşlık bitirme). Ekranlar bağlantıyı bağlar; boş durum açık etiketlidir.
6. **Test altyapısı bulgusu (kalıcı bilgi):** React 19 + RTL v14'te mount sonrası act-güncellemesi aynı dosyadaki SONRAKİ render'ı null'a düşürebiliyor (React 19 act kuyruğu + RTL v14 etkileşimi; yalıtımda tek test sorunsuz). Çözüm kalıp olarak sabitlendi: **store durumu render'dan ÖNCE hazırlanır** (friends.test.tsx dosya başlığında belgelendi). Chat ekranındaki FlatList sanallaştırması da test edilebilirlik için ScrollView ile değiştirildi (≤100 giriş üst sınırı zaten store'da).

## 3. Testler
- **Sözleşmeler 65/65** (+20): 6 olay şeması geçerli/geçersiz matrisi, komut zarfı 4 yeni tip (zorunlu alanlar, UUID kalıpları, yabancı payload alanı reddi, mesaj uzunluğu).
- **Gateway 101/101** (+12): komut servisi 5 (offer mesajlı/mesajsız, eksik/bozuk agentId + 256 üstü mesaj reddi, accept/decline imSession zorunlu, remove, rate limit 5/dk → 6. istek RATE_LIMITED) + bridge 7 (sentetik FriendInfoEventArgs/FriendshipOfferedEventArgs… ile: online/offline, UUID.Zero olay üretmez, boş isim → null, offer imSession taşır + mesaj null, response accepted bayrağı, removed). Fake adapter ile WS akışı: komutlar ExecutedCommands'a düşer (etiketli double; gerçek grid doğrulaması env-gated).
- **Mobil 184/184** (+29): chat-store 8 (dedup, üst sınır tahliyesi, bozuk payload, bilinmeyen chatType, reset), friends-store 10 (snapshot değişimi + bozuk UUID yoksayımı, presence, null isim korunumu, teklif dedup, response bildirim + ekleme, removed temizliği, removeOffer, reset), chat ekranı 5 (boş durum, gönderim komutu, aktif olmayan oturumda gönderim yok, tip seçici, liste görüntüleme), friends ekranı 6 (boş durum, snapshot listesi, UUID doğrulama + teklif gönderimi, kabul → komut + kuyruk düşümü, red, arkadaşlık bitirme).
- **Kapılar:** mobil lint 0 problem / typecheck 0 hata / prettier temiz; sözleşme 65/65; gateway `dotnet test` 101/101 + **Release build** temiz.

## 4. Değişen dosyalar
- **Contracts:** `src/index.ts` (6 payload tipi + 6 tipli zarf + WorldCommandType/CommandPayload), `schemas/v1/events/friends-*.schema.json` (6 yeni), `schemas/v1/commands/command-envelope.schema.json` (+4 tip/kural), `test/contracts.test.mjs` (+20 test).
- **Gateway:** `Application/WorldEvents/WorldEvent.cs` (6 fabrika + FriendSnapshotEntry), `WorldCommand.cs` (4 kayıt), `WorldCommandService.cs` (kurallar + 4 ayrıştırıcı), `OpenSimAdapter/LibreMetaverseEventBridge.cs` (Friends abonelikleri + 6 işleyici), `LibreMetaverseSessionAdapter.cs` (4 ExecuteFriend*), `OpenSimGateway.OpenSimAdapter.csproj` (InternalsVisibleTo), `tests/gateway/{WorldCommandServiceTests,FriendsBridgeTests}.cs`.
- **Mobile:** `src/state/chat-store.ts` (yeni), `src/state/friends-store.ts` (yeni), `src/state/connection-store.ts` (dağıtım + reset), `src/app/chat.tsx` (yeni), `src/app/friends.tsx` (canlı yeniden yazım), `src/app/world.tsx` (Sohbet bağlantısı), `src/app/_layout.tsx` (chat rotası), `src/strings.ts` (+21 anahtar), testler: `chat-store.test.ts`, `friends-store.test.ts` (yeni), `app/chat.test.tsx`, `app/friends.test.tsx` (yeni), `screens-smoke.test.tsx` (güncel).
- **Docs:** bu rapor, `docs/contracts/WEBSOCKET.md` (allowlist + rate limit + olay kaynakları).

## 5. Kabul maddeleri karşılaştırması (roadmap "Mesajlaşma ve arkadaş akışları")
| Madde | Durum |
|---|---|
| Mesajlaşma (chat.send → chat.message uçtan uca) | **PASS** — komut (Faz 04 hattı) + olay + istemci store/ekran; Normal/Whisper/Shout; rate limit + ownership korunur |
| Arkadaş akışları: listeleme + çevrim durumu | **PASS** — friendsListReady→snapshot, FriendOnline/Offline→presence; gerçek Friends.FriendList kaynağı |
| Arkadaş akışları: teklif/kabul/red/bitirme | **PASS (sözleşme + adapter yürütme)** — 4 komut + offer/response/removed olayları; LMV API'si reflection ile doğrulandı; gerçek grid'de uçtan uca senaryo env-gated doğrulanmalı (sandbox'ta ikinci hesaplı canlı grid testi yok) |
| Sahte veri yok / boş durum etiketli | **PASS** — boş arkadaş durumu + sohbet boş durumu açık; sahte liste/mesaj üretilmez |
| Faz raporu | **PASS** — bu rapor |

## 6. Bilinen sorunlar / açık maddeler (Faz 10'a)
1. **Gerçek grid'de arkadaşlık senaryosu env-gated:** iki hesaplı canlı grid'de offer→accept→list→remove uçtan uca koşulmalı (TEST_GRID_* + GridUseDevAuthCredentials iki kullanıcı altyapısı Faz 03'ten hazır). Sandbox'ta canlı grid yok; adapter yürütmesi derleme + birim testlerle doğrulandı.
2. **Teklif mesajı:** LMV `FriendshipOfferedEventArgs` mesaj taşımaz → friends.offer olayında `message: null`; teklifin eşlik metni yalnız gönderen tarafında bilinir. IM kutusu/sohbet-IM birleştirmesi Faz 11+ (interactions) ile değerlendirilir.
3. **Sohbet kapsamı:** yalnız kanal 0 yerel sohbet (Normal/Whisper/Shout); IM/özel mesaj, nesne sohbeti filtreleri ve typing göstergesi sonraki fazlar. `StartTyping/StopTyping/Debug` olay tipleri store'a düşer ama listede gizlenir (gürültü koruması Faz 10'da geliştirilir).
4. **Arkadaş adları:** snapshot'ta henüz çözülmemiş adlar null gelir; `FriendNames` olayı adları arkadan doldurur — store'da presence null-isim korunumu var, dedicated ad-güncelleme olayı Faz 10+ (gerekirse) eklenir.
5. **UI:** ekran görüntüleri taslak HTML önizlemesidir (cihaz görüntüsü değil — açık etiketli); cihaz ölçümleri (AGENTS §7) Faz 15.

## 7. Sonraki faza geçiş kararı
- Geçilebilir mi? **EVET** — Faz 10 (Inventory / appearance) için: inventory.changed şeması Faz 04'ten şema-ONLY hazır; asset endpoint (Faz 08) doku/GLB dağıtım altyapısını sağlar; appearance akışı için agentId session.state'te mevcut.
