# Uyumluluk Risk Kaydı (COMPATIBILITY_RISK_REGISTER.md)

- Doküman tarihi: 2026-12-05 (Faz 00)
- Kapsam: Teknik uyumluluk ve teslimat riskleri. Her risk kanıt bağlantısıyla izlenir; "Kanıt" sütunu gerçek kaynaktır, tahmin değil.
- Ölçek — Olasılık/Etki: Düşük(1) / Orta(2) / Yüksek(3). Skor = Olasılık × Etki.

## OpenSimulator protokol akışı özeti (resmi dokümanlardan, erişim 2026-12-05)

Kaynaklar: opensimulator.dev/wiki/Capabilities, opensimulator.dev/wiki/Communication_Protocols, opensimulator.dev/wiki/Appearance_Troubleshooting.

1. **Login ve seed capability:** Login servisi hedef region'ı seçer ve istemciye rastgele bir seed anahtarla üretilmiş region'a özgü seed cap URL'si verir. İstemci `UseCircuitCode` UDP mesajıyla circuit kurar; bu, simulator modüllerinin kendi cap'lerini kaydetmesini tetikler. İstemci SEED URL'sine HTTP isteğiyle istediği cap listesini yollar; simulator desteklediklerinin URL'lerini döner (`show caps list` konsol komutuyla görülebilir).
2. **LLUDP + HTTP bileşimi:** UDP circuit'ini kurar/sürdürür (obje update, avatar pozisyonu gibi yüksek frekanslı akış); cap'ler büyük yüklü istek/yanıt trafiğini HTTP'e taşır (GetTexture, UploadBakedTexture, varlık yüklemeleri için ViewerAsset — bunlar UDP yöntemlerinin ve GetTexture/GetMesh cap'lerinin yerini alır).
3. **EventQueue:** EventQueueGet cap'i üzerinden uzun-yanıt (long-poll) olay kuyruğu; simülatör → istemci yönündeki olay iletimini taşır.
4. **Grid'ler arası farklar:** Cap'ler `[ClientStack.LindenCaps]` bölümünde cap cap başına açılıp kapanır (`""` kapalı, `localhost` simulator servis eder, URL harici sunucu); cap listesi OpenSimulator sürümüne göre değişir. Dokümanda ayrıca Firestorm 6.0.2'nin ViewerAsset'i OpenSimulator ile uyumsuz kullanması uyarısı örnek olarak geçer — her grid'in aynı cap setini desteklediği varsayılamaz.
5. **Region crossing / teleport:** HTTP üzerinden yürür; hem istemci-simulator hem simulator-simulator bileşenleri vardır. Teleport, yeni region bilgisi + yeni cap akışı demektir; baked texture'lar asset servisine kalıcı yazılmadığında (varsayılan; `PersistBakeTextures` hariç) hedef region `RebakeAvatarTextures` ister.
6. **Avatar appearance hattı (risk odaklı):** tam görünüm için minimum wearable seti (shape/hair/skin/eyes + shirt/trousers) → istemci tarafı baking → `UploadBakedTexture` cap'i ile yükleme → `AvatarAppearance` paketleriyle diğer istemcilere baked UUID dağıtımı → o istemcilerin UUID ile texture çekmesi. Bulut görünümü = baked texture hiç yüklenememiş; gri avatar = görünüm mesajı yolda kaybolmuş. Bu hattın MVP dışı bırakılması (R8) bu nedenle kasıtlıdır.

Bu akışlar LibreMetaverse tarafında yürütülecektir (AGENTS.md §5: ikinci bir UDP/caps stack'i yazılmaz); gateway yalnız normalleştirilmiş event'lere çevirir (docs/02).

## Risk tablosu

| ID | Risk | Olasılık | Etki | Skor | Kanıt (2026-12-05) | Azaltma |
|---|---|---|---|---|---|---|
| R1 | Test grid bilgisi yok (sürüm, modüller, cap'ler, hesaplar) — gerçek entegrasyon testleri başlayamaz | 2 | 3 | **6** (azaltıldı) | Faz 03: YEREL grid kuruldu + doğrulandı (OPEN_SIM_TEST_PROFILE.md; opensim-setup.sh; GridLoginIntegrationTests 2/2 gerçek). Uzak grid hâlâ TBD | Yerel grid gerçek protokol kanıtını sağlar; uzak grid profili kullanıcıdan beklenir (cap seti `show caps list` Faz 04'te kayda alınır) |
| R2 | iOS build bu sandbox'ta yapılamaz (macOS/Xcode yok) | 3 | 2 | 6 | RN resmi: "iOS için native kodlu proje derlemek Mac gerektirir"; sandbox Linux | iOS build'i macOS runner/CI veya kullanıcı makinesine planla; Android ana platform (docs/01); iOS metrikleri `not-tested` işaretlenerek raporlanır |
| R3 | `expo-gl` + `@react-three/fiber` yolunun new-arch-only RN (0.82+) üzerindeki uyumu doğrulanmadı | 2 | 3 | 6 | R3F peerDeps `react-native >=0.78` + `expo-gl >=11` (npm) — ama new-arch-only 0.82+ gerçek cihaz kanıtı yok | Faz 06 spike P0 maddesi; ölçüm yapılmadan karar verilmez; alternatif aday B hazır |
| R4 | `react-native-filament` bakım temposu (~6 ay sessizlik) | 2 | 2 | 4 | npm/son sürüm 2026-05-27; repo push 2026-05-27 | Faz 06'da repo aktivitesi yeniden kontrol edilir; fork kendimizde tutulabilir (MIT); karar rubriğinde aktivite kriteri var |
| R5 | GltfExporter export sınırları: yalnız yüz rengi/opaklık/doku; tekrar-offset-glow/bump taşınmaz; doku için JPEG2000 decode + ImageProvider şart | 3 | 2 | 6 | Kaynak kod XML doc'ları (GltfExporter.cs) | docs/02'deki fallback material yaklaşımı; doku pipeline'ı Faz 07'de ayrı ele alınır; başlangıçta düz renk materyaller |
| R6 | Grid'ler arası capability farkları (cap açık/kapalı, sürüme bağlı; örn. ViewerAsset/Firestorm 6.0.2 uyumsuzluğu) | 3 | 2 | 6 | opensimulator.dev/wiki/Capabilities: `[ClientStack.LindenCaps]` ayarları + uyarılar | Capability discovery login/seed akışından; destek matrisi `supported/partial/unsupported/not-tested` (AGENTS.md §5); hardcode yok |
| R7 | JDK 21 ↔ RN önerisi JDK 17; AGP 9/Kotlin 2.0+ (RN 0.87+) ile Java 21 uyumu doğrulanmadı | 2 | 1 | 2 | RN resmi ortam sayfası: "JDK 17 önerilir, üstünde sorun yaşayabilirsiniz"; sandbox'ta OpenJDK 21 | İlk Android build'de denenir; sorun çıkarsa JDK 17 kurulur (apt/SDK man.) |
| R8 | Avatar appearance hattı (wearables, client-side baking, UploadBakedTexture, teleport rebake) kırılgan — MVP dışı kılınmalı | 3 | 3 | 9 (etkiyi izole ederek 2'ye düşürüldü) | opensimulator.dev/wiki/Appearance_Troubleshooting: tam pipeline gereksinimleri | MVP'de GLB placeholder avatar (docs/03); appearance Faz 10'da ayrı spike; minimum wearables seti gereksinimleri orada doğrulanır |
| R9 | Gateway darboğazı: her kullanıcı için LibreMetaverse oturumu (bellek + thread); WS event fan-out; reconnect fırtınası | 2 | 3 | 6 | Mimari gereği (docs/02); spike kanıtı: paket ağır (aile + CoreJ2K) | Faz 02'de oturum başına kaynak ölçümü; event coalescing (AGENTS.md §7); reconnect backoff + rate limit; yatay ölçekleme için oturum-affinity tasarımı |
| R10 | LLUDP ayrıntıları resmi olarak az belgeli (wiki "UDP mesajları hakkında henüz fazla bilgimiz yok") | 1 | 1 | 1 | opensimulator.dev/wiki/Communication_Protocols | Protokol yükü LibreMetaverse'e emanet (doğrulanmış yaklaşım); ikinci bir UDP stack yazılmaz (AGENTS.md §5) |
| R11 | OpenSim L$ para modülü ↔ uygulama cüzdanı eşitlenmez; çift yazma riski | 2 | 3 | 6 | AGENTS.md §2.8-9; docs/04 | Ayrı ledger + idempotency key + reconciliation (Faz 13); MVP dışı kapsamda kalır |
| R12 | KAYNAKLAR.md'de bayat kaynak: `@react-three/native` npm'de yok; MeshFoundry "3.3.x" → gerçekte 3.5.0 | 3 | 1 | 3 | npm registry 404; NuGet 3.5.0 (bu faz) | Kaynaklar dosyasına düzeltme notu eklendi (references/KAYNAKLAR.md güncellemesi); risk kapandı |
| R13 | Sandbox'ta Android SDK/emülatör yok; CI cihaz testi planlanmadı | 3 | 2 | 6 | ANDROID_HOME boş; fiziksel cihaz yok | **Faz 05 güncellemesi:** SDK kuruldu (/tmp/android-sdk: cmdline-tools + platform-tools + platforms;android-35 + build-tools;36.0.0 + NDK 27.1); `expo prebuild` PASS; ancak `assembleDebug` 3 denemede OOM kill (sandbox 4GB RAM tavanı — daemon ~54. görevde, Expo modül konfigürasyonu fazında) → doğrulama yolu **CI android-build işi** (GitHub runner 16GB) + gerçek cihaz smoke (manuel adımlar PHASE-05.md §9). Ölçülemez metrikler `not-tested` kalır |
| R14 | Expo Go kullanılamayacağı native modüllerden dolayı — yanlış workflow seçimi gecikme yaratır | 1 | 2 | 2 | Expo resmi dokümanı; AGENTS.md §3 | Karar verildi: Development Build + CNG (TECH_STACK_DECISION.md D2) |

## OpenSimulator uyumluluk matrisi başlangıç durumu (Faz 00)

docs/03_OPENSIM_UYUMLULUK.md'deki alanlar için başlangıç değerleri — gerçek grid testi yapılmadan `not-tested`'ten yukarı çıkmaz:

| Alan | Durum (Faz 00) | Kanıt/not |
|---|---|---|
| Authentication / login | **supported** (yerel 0.9.3.0 standalone; uzak grid not-tested) | Faz 03: gerçek login + yanlış parola reddi kanıtlandı (spike_output.txt; GridLoginIntegrationTests; Redaksiyon testi) |
| Logout / session cleanup | **supported** (yerel 0.9.3.0) | Faz 03: WS kapanışında gerçek LogoutAsync; oturum Closed; entegrasyon testi kanıtı |
| Region info | **supported** (yerel 0.9.3.0) | Faz 03 spike: Sim=TestDunya, handle=1099511628032000, konum (128,128,26.1) |
| Agent position/rotation | **partial** (login anı okundu; sürekli akış Faz 04+) | Faz 03 spike: `Self.RelativePosition` okundu; olay akışı WS köprüsü Faz 04 |
| Basic primitive updates | not-tested (offline kısmı: **supported kanıtı**) | `Objects.ObjectUpdate` API'si mevcut; prim→GLB offline hattı ÇALIŞIYOR (spike) |
| Chat | not-tested | `Self.Chat` / `ChatFromSimulator` imzaları derlendi; round-trip Faz 09 (grid şart) |
| Avatar presence | not-supported (MVP'de GLB placeholder) | docs/03 kararı; appearance riski R8 |
| Inventory | not-tested | `Inventory.Store` API mevcut (login öncesi null — spike bulgusu); Faz 10 |
| Wearables / baked textures | unsupported (MVP dışı) | docs/03 + R8; Faz 10 spike'ı |
| Mesh / texture assets | not-tested (geometri: supported kanıtı offline) | MeshFoundry 3.5.0 spike'ı; doku pipeline'ı Faz 07 |
| Animations / gestures | not-tested | `AnimationStart/Stop` QUICK_REFERENCE'ta belgeli; Faz 11 |
| Teleport / region crossing | not-tested | `TeleportAsync` imzaları derlendi; Faz 12 |
| Voice | unsupported (MVP dışı) | docs/03 P4; LibreMetaverse.Voice.WebRTC paketi mevcut (README) — ileride ayrı değerlendirilir |
| Hypergrid | unsupported (MVP dışı) | docs/03 P4 |

## Faz 03 ek bulguları (2026-12-05, kanıtlı)

1. **LibreMetaverse 3.5.0'da `FakeGridClient`/`AddGridClient` YOK** (yansımayla doğrulandı; `IGridClient` VAR). QUICK_REFERENCE'taki test ikamesi iddiası pakette karşılıksız — test seam'i kendi port'umuzdur (`IOpenSimSessionAdapter` + `FakeOpenSimSessionAdapter`, etiketli) + env-gated gerçek grid testleri.
2. **LoginStatus auth'e özgü kod içermez** (`Failed = -1` tek olumsuz değer): login reddi ile geçici ağ hatası, adapter'da istisna tipine göre ayrıştırılır (LoginAsync false → Rejected; Socket/Http/Timeout → TemporarilyFailed). Kesin ayrım Faz 04'te login yanıt verisiyle gözden geçirilir.
3. **OpenSim 0.9.3.0 taze DB'de eşzamanlı SQLite migration yarışması** ("no such table: users" — OpenSim'in kendi mesajı ilk açılışta yok sayılabilir der; ikinci açılış temiz). Kurulum betiği iki aşamalı açılışla idare eder (opensim-setup.sh).
4. **Interactive console TTY ister** (`Console.KeyAvailable`); otomasyonda `-console=basic` + FIFO kullanılır (opensim-setup.sh). Estate sihirbazı varsayılanlarla (Test User / test) açılışta yanıtlanır.

## Faz 05 ek bulguları (2026-12-05, mobil istemci)

Mobil istemci tarafı durumları (gateway/OpenSim davranışı değişmedi — uygulama durumu kanıtları):

| Alan (mobil istemci) | Durum | Kanıt/not |
|---|---|---|
| REST: /dev/login, /api/v1/sessions | **supported** (birim) / **not-tested** (gerçek) | GatewayApiClient testleri; gerçek gateway akışı manuel adımlar (PHASE-05.md §9) |
| WS: Authorization başlıklı handshake + session.state + region.joined tüketimi | **implemented** (birim, FakeSocket) / **not-tested** (cihaz) | world-socket + connection-store testleri (94/94) |
| WS komutları: heartbeat | **implemented** (birim) | allowlist'in geri kalanı (move/look/chat.send) Faz 08/09 |

Teknik bulgular (PHASE-05.md §4'te ayrıntılı):
1. expo-router `require.context` src/app içindeki her dosyayı rota sayar → test dosyaları `src/__tests__/` altında tutulmalı (rota kirliliği + Metro bundle bozulması).
2. RNTL v14: `render` async; `fireEvent.press` Pressable'da çalışmıyor; `fireEvent.changeText` sonrası `userEvent.press` kırılıyor → etkileşimler `userEvent` (delay: 0). `react-native-safe-area-context` provider'ı yeni test-renderer altında çocuk render etmiyor → jest.setup'da saf JS taklidi.
3. TS 6: ambient @types otomatik yüklenmiyor → tsconfig `types: [node, jest]` gerekli.
4. Sandbox RAM tavanı (4GB) Android `assembleDebug`'i engelliyor (R13) — JS zinciri (jest/lint/typecheck/format/Metro export) tamamen doğrulandı.

## İzleme

- Her faz raporunda risk skorları gözden geçirilir; kapanan riskler kanıtıyla kapatılır, yenileri eklenir.
- R1 (grid bilgisi) ve R2 (iOS) Faz 03/05 çıkışında yeniden değerlendirilir.
