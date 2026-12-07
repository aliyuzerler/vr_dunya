# Renderer/Performans Ölçüm Runbook ve Cihaz Tier Profilleri (Faz 15)

> prompts/15 Görev 6: "low/mid/high device tier ölç; FPS, frame time, memory,
> network RTT, startup ve battery gözlemle."
>
> **DÜRÜST DURUM:** Bu sandbox'ta gerçek cihaz/emülatör YOKTUR — aşağıdaki
> ölçümler BU FAZDA ALINMAMIŞTIR. Bu doküman ölçüm TALİMATI + tier
> tanımlarıdır; sonuç tablosu cihaz ölçümlerinden sonra doldurulur
> (AGENTS.md §7: "Hedef FPS, memory, startup time ve network latency
> ölçülmeden performans iddiasında bulunma").

## 1. Cihaz tier tanımları

| Tier | Örnek sınıf | RAM | Beklenti |
|---|---|---|---|
| **low** | Android Go sınıfı (2 GB RAM, ARMv7/A53) | 2 GB | 30 FPS hedef; nesne görünürlük mesafesi kısa; LOD agresif |
| **mid** | Orta segment (4 GB, A55/A78 sınıfı) | 4 GB | 45-60 FPS hedef |
| **high** | Amiral gemisi (8+ GB) | 8 GB+ | 60 FPS hedef; tam görünürlük |

Ölçüm cihazları tier başına EN AZ 1 gerçek cihaz; emülatör ölçümü FPS/battery
için KABUL EDİLMEZ (render yolu farklıdır).

## 2. Ölçülecek metrikler ve yöntem

| Metrik | Yöntem | Hedef (tier: low/mid/high) |
|---|---|---|
| FPS + frame time | Android GPU inspector / Xcode Instruments; uygulama içi debug HUD (aşırı yük ölçüm modu) | 30/45/60 FPS; p99 frame time < 33/22/16 ms |
| Memory | `adb shell dumpsys meminfo <pkg>` (PSS) / Xcode memory report | low: < 500 MB PSS; mid/high: < 700 MB |
| Network RTT | WS ping/pong (heartbeat) istemci ölçümü; gateway `gateway_events_published_total` hacmi yan bağlam | heartbeat RTT p95 < 250 ms (grid ile aynı bölge varsayımıyla) |
| Startup | App cold start (adb shell am start -W) → lobi ekranı görünür | < 4 sn (low) / < 2.5 sn (mid-high) |
| Battery | 30 dk oturum; `adb shell dumpsys batterystats` ortalama akım | Tier hedefi: < %8/30 dk (low en kötü) |

Sahne kuralı: ölçüm bölgesi her tier için AYNI kurulum region'ı
(opensim-setup.sh `TestDunya`) + aynı nesne seti (prim ~200 varlık) +
aynı hareket senaryosu (Maestro 03-move.yaml) — tekrarlanabilirlik.

## 3. Ölçüm sonuçları (cihaz ölçümlerinden sonra doldurulur)

| Metrik | low | mid | high | Not |
|---|---|---|---|---|
| FPS ort./p99 frame | — | — | — | ölçülmedi |
| Memory PSS | — | — | — | ölçülmedi |
| RTT p95 | — | — | — | ölçülmedi |
| Cold start | — | — | — | ölçülmedi |
| Battery/30dk | — | — | — | ölçülmedi |

JS-thread bütçesi: ağ/mesh/texture çözümlemesi JS thread'inde YAPILMAZ
(AGENTS.md §7) — renderer spike'larından (PHASE-06) devralınan ölçüm
altyapısı: `apps/mobile/src/__tests__/world/` içindeki benchmark testleri
(world-store diff bütçesi: 100/500/1000 entity ölçümleri) JS-side ÜST SINIRI
verir; görsel FPS yalnız cihazda anlamlıdır.

## 4. Renderer kararı bağlantısı

3D motor nihai kararı (`@react-three/native` vs `react-native-filament`)
bu ölçümlerle tamamlanır (PHASE-06 §5 kararı ölçüm bekliyordu; ölçüm
alındığında docs/decisions/TECH_STACK_DECISION.md güncellenir).
