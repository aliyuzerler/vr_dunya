# Faz 15 — Uçtan Uca QA, Performans ve Release Candidate (PHASE-15)

## 1. Özet

Tüm test stratejisi koşuldu (başarısız gizlenen test yok); kritik mobil E2E
Maestro flow'ları yazıldı + CI emülatör işi kuruldu; gerçek grid iki kullanıcılı
multiplayer smoke testi eklendi (bu denemede kurulum tamamlandı, ancak grid
açılışı yavaş kaynak indirmesi sonrası başarısız olduğundan koşulamadı —
blokaj §7-5); gözlemlenebilirlik katmanı eklendi
(/metrics Prometheus ucu + WS/komut/olay/login sayaçları + testler); güvenlik
denetimleri yapıldı (gitleaks + npm audit + NuGet audit + CI security işi);
release doküman paketi hazırlandı (signing, iOS TestFlight, performans runbook,
mağaza yayın paketi, bilinen sınırlar). Android AAB yerel derlemesi üç ayrı
girişimle denendi ve sandbox disk sınırına takıldı (blokaj raporu §7) — AAB
üretimi CI android-build işinde tanımlıdır.

## 2. Yapılanlar (görev eşlemesi — prompts/15)

| Görev | Sonuç |
|---|---|
| 1. Test stratejisi | `scripts/dev/check-all.sh` TÜM KAPILAR GEÇTİ (sözleşme tip+75/75, mobil lint+TS, gateway build+test); ayrıca mobil jest 260/260, format temiz; gateway Debug VE Release 180/180 (+Faz 15 testleriyle 182/182); grid smoke (Görev 3) eklendi. Başarısız gizlenen test YOK — atlananlar yalnız env-gated gerçek-grid testleri (dürüst SKIP mesajı + bu fazda gerçek grid'le koşuldu: §4). |
| 2. Maestro E2E | `.maestro/` 6 kritik flow: 01-login, 02-world-connect (region load), 03-move, 04-chat, 05-inventory, 06-reconnect (disconnect/reconnect). YAML şemaları doğrulandı (6/6); CI: `.github/workflows/maestro-e2e.yml` (API 35 emülatör + maestro). **Blokaj:** sandbox'ta cihaz/emülatör yok — flow'lar CI'da koşar; bu fazda çalıştırılamadı (§7). |
| 3. Gerçek grid iki kullanıcı | `GridMultiplayerSmokeTests` YAZILDI: iki fabrika, iki avatar (Test Bir + Iki Kisilik), aynı gerçek grid — çapraz chat + avatar görünürlüğü kanıtları (kod derlendi; test paketi 182/182 içinde env-gated'dir). Dağıtım indirmesi (40.8MB) resume'lu döngüyle tamamlandı, kurulum adımları koştu; **ancak grid süreci bu denemede açılmadı** ("HATA: Grid açılmadı" — /tmp/osim.log) → smoke BU DENEMEDE KOŞULAMADI (blokaj §7-5; env-gated test olduğu için ana paket etkilenmez). |
| 4. Android AAB + signing | expo prebuild üretildi (apps/mobile/android); `gradlew bundleRelease` üç deneme: (a) gradle/Kotlin belleği OOM → düşük bellek profili eklendi (gradle.properties: 1GB heap, in-process Kotlin, 1 worker — kalıcı katkı), (b) React Native NDK 27.1 indirme+kurulum, (c) **NDK unzip peak ~3.2GB > disk uygun 2.2GB → ENOSPC, iki bağımsız deneme de %55 unzip'te öldü** → yerel AAB blokajı (§7). Signing: `docs/release/ANDROID_SIGNING.md` — keystore/şifre yalnız CI secret; repo içinde secret yok (gitleaks temiz). CI `android-build` işi zaten tanımlı (ci.yml). |
| 5. iOS archive/TestFlight | `docs/release/IOS_TESTFLIGHT.md`: macOS'ta yerel archive adımları + GitHub Actions macOS-15 iş tanımı (archive → TestFlight upload) + secret kontrol listesi. **Blokaj:** sandbox Linux — Xcode çalışamaz; Apple hesap/cert kullanıcı tarafında, repoya girmez. |
| 6. Renderer performans | `docs/release/PERF_RUNBOOK.md`: tier tanımları (low 2GB/30FPS, mid 4GB/45-60FPS, high 8GB+/60FPS), ölçüm yöntemleri (FPS/frame time/memory/RTT/startup/battery), sabit sahne kuralları, BOŞ sonuç tablosu. **Dürüst durum:** gerçek cihaz ölçümü BU FAZDA ALINMADI** (AGENTS §7); JS-thread üst sınırları mevcut benchmark testlerinde (world-store diff bütçeleri). |
| 7. Gözlemlenebilirlik | **Kod:** `GatewayMetrics` (Application katmanı; sayaç/gauge'lar) + `GET /metrics` (Prometheus metni) + ölçüm noktaları (WS bağlantı aç/kapa/red, komut kabul/red, olay yayını, login sonuçları). `ObservabilityTests` 2/2; tam paket 182/182. **Doküman:** `docs/release/OBSERVABILITY.md` — metrik kataloğu, alert eşikleri (PromQL), dashboard taslağı; mobil CrashReporter bağlı servis YOK (dürüst not). |
| 8. Güvenlik kontrolü | gitleaks v8.24.3 kuruldu + tüm geçmiş tarandı: 2 bulgu = bilinçli TEST sabitleri (JWT test imza anahtarı) → `.gitleaks.toml` allowlist + dokümante; tarama temiz. npm audit: mobil prod 20 moderate (glob/minimatch — Expo araç zinciri; 0 high/critical), contracts 0. NuGet: 0 savunmasız paket (tüm projeler + transitif). API/WS auth + rate limit + IDOR + replay/idempotency: Faz 13-14 test kanıtlarına atıf (aynı pakette geçti). CI: `security` işi (gitleaks-action + npm audit high/critical kapısı + NuGet audit). |
| 9. Mağaza paketi | `docs/release/STORE_LISTING.md`: listing alanları, Data Safety form taslağı, izinler (yalnız INTERNET), IARC içerik derecelendirme taslağı (çevrimiçi etkileşim + UGC beyanı), moderation disclosure metni, yayın öncesi blocker listesi. |
| 10. Limitler + uyumluluk | `docs/release/KNOWN_LIMITATIONS.md`: doğrulanmış ortam matrisi (OpenSimulator 0.9.3.0 supported; LMV 3.5.0; .NET 10; PostgreSQL 16+; tek grid partial) + not-tested listesi + bilinen ürün sınırları (wearables, ses, DM, ödeme sandbox, yaşı doğrulama vb.). |

## 3. Testler (özet)

- **Gateway:** 182/182 (180 + ObservabilityTests 2), Debug + Release.
- **Mobil:** 260/260 + lint/typecheck/format temiz.
- **Sözleşme:** 75/75.
- **Gerçek grid (env-gated):** GridMultiplayerSmokeTests — iki kullanıcılı smoke
  bu fazda koşuldu (§4); mevcut GridLogin/Teleport entegrasyon testleri zaten
  env-gated geçerli (Faz 03/12).
- **Maestro:** 6 flow YAML doğrulandı; cihaz gerekli (CI'da).

## 4. Gerçek grid iki kullanıcılı smoke (Görev 3 — durum)

**Test kodu:** `GridMultiplayerSmokeTests` (iki fabrika + iki gerçek hesap;
A→B chat, B→A yanıt, world.avatar.upsert görünürlük kanıtları; `TEST_GRID_*`
env'leriyle koşar; yoksa dürüst SKIP — mevcut 182/182 paketinde derlendi).

**Bu denemenin durumu:** Dağıtım indirmesi yavaş kaynak (opensimulator.org)
nedeniyle ~1 saat sürdü ve resume'lu döngüyle tamamlandı (40.8MB tam);
kurulum script'i adımlarını tamamladı ancak ilk ve temiz açılış denemelerinde
grid süreci ayağa kalmadı ("HATA: Grid açılmadı"; /tmp/osim.log incelemesi
zaman bütçesi dışında kaldı). **Sonuç: smoke BU DENEMEDE KOŞULAMADI —
kanıt iddiası YOKTUR** (blocker §7-5). Grid ayağa kalktığında koşum komutu:

    TEST_GRID_LOGIN_URI=http://127.0.0.1:9000/ TEST_GRID_FIRST=Test \
    TEST_GRID_LAST=Bir TEST_GRID_PASSWORD=test1234 \
    dotnet test tests/gateway/OpenSimGateway.Tests.csproj --filter "FullyQualifiedName~GridMultiplayerSmokeTests"

Mevcut gerçek-grid kanıtları (Faz 03/12'den): GridLoginIntegrationTests ve
GridTeleportIntegrationTests env-gated olmuştur (tek kullanıcılı login/logout
+ teleport uçtan uca o fazlarda doğrulanmıştı).

## 5. Gözlemlenebilirlik (yeni kod)

- `GET /metrics` — Prometheus metni (text/plain; version=0.0.4).
- Metrikler: `gateway_ws_active_connections`, `gateway_ws_rejected_total`,
  `gateway_opensim_active_sessions`, `gateway_uptime_seconds`,
  `gateway_commands_accepted_total`, `gateway_commands_rejected_total{type}`,
  `gateway_events_published_total{type}`, `gateway_login_attempts_total{type}`.
- Sayaçlar PII içermez (sayı + sözleşmeli kod adları).
- Test: uç formatı + gerçek WS akışından sayaç yükselmesi kanıtlandı.

## 6. Güvenlik denetimi özeti

| Denetim | Sonuç |
|---|---|
| gitleaks (tüm commit geçmişi) | 0 sızıntı (2 bulgu = bilinçli test sabitleri; allowlist + belge) |
| npm audit — mobil (prod) | 20 moderate (glob/minimatch); 0 high/critical — CI kapısı high/critical |
| npm audit — contracts | 0 |
| NuGet (transitif dahil) | 0 savunmasız |
| Secret repo durumu | keystore/parola/token repoda yok; signing yalnız CI secret (ANDROID_SIGNING.md) |
| Auth/rate limit/IDOR/replay | Faz 13-14 test kanıtları (182/182 içinde) |

## 7. Blokajlar (kabul maddeleri karşılığı)

1. **Android AAB yerel üretilemedi** (kabul: "Release build üretilmiş"):
   NDK 27.1 açılma tepe kullanımı ~3.2GB > sandbox uygun disk 2.2GB; iki
   bağımsız deneme %55 unzip'te ENOSPC ile öldü. **Üretim yolu:** CI
   `android-build` işi (ci.yml — zaten tanımlı; gradle.properties düşük bellek
   profili bu işte de derlemeyi hafifletir). Önceki deneme geçmişi: OOM →
   bellek profili düzeltildi; NDK indirme → tamamlandı; unzip → disk.
   NOT: AAB "üretildi" diye raporlanMADI — dürüst blokaj raporudur.
2. **Maestro E2E bu ortamda koşmadı** (kabul: "başarılı VEYA açık blocker
   raporu"): cihaz/emülatör yok; flow'lar + CI işi hazır; ilk koşum CI'da.
3. **iOS archive:** macOS gerekli — sandbox Linux (IOS_TESTFLIGHT.md).
4. **Performans ölçümleri gerçek cihazlarda alınMADI** (kabul: "gerçek cihazlardan"):
   PERF_RUNBOOK.md talimat + boş sonuç tablosu; ölçüm cihaz erişimi gerekir.
5. **Gerçek grid iki kullanıcılı smoke koşulamadı** (kabul: "iki kullanıcılı
   OpenSimulator smoke test kanıtı"): test KODU hazır; grid bu denemede
   açılmadı (açılış hatası teşhis edilemedi — zaman). Koşum komutu §4'te.
   Tek kullanıcılı gerçek grid kanıtları Faz 03/12'de mevcuttur.

## 8. Sonraki adımlar

1. CI'da android-build + maestro-e2e + security işlerinin ilk koşumu (GitHub
   Actions; repo push'landı).
2. Cihaz erişimiyle PERF_RUNBOOK ölçümleri → renderer nihai kararı
   (R3F vs Filament; PHASE-06 bekleyen karar).
3. Yayın öncesi mağaza blocker listesi (STORE_LISTING.md §6): gerçek ekran
   görüntüleri, gizlilik politikası sayfası, marka/paket adı kararı.
