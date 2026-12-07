# Gözlemlenebilirlik ve Operasyon Runbook (Faz 15)

> prompts/15 Görev 7 teslimi: gateway metrics, OpenSim session metrics, WS
> bağlantı/reconnect ölçümleri, hata oranı ve alert önerileri. Mobil taraf:
> CrashReporter arayüzü hazır, bağlı servis YOK (aşağıda §5).

## 1. Metrik ucu

`GET /metrics` — Prometheus metin formatı (`text/plain; version=0.0.4`).
Sayaçlar yalnız sayı ve sözleşmeli kod adları içerir (PII yok); uç anonim
erişilebilir (hassas veri taşımaz; ağ katmanında erişim kısıtlaması önerilir).

Scrape örneği (prometheus.yml):

```yaml
scrape_configs:
  - job_name: vr-gateway
    scrape_interval: 15s
    static_configs:
      - targets: ["gateway:8080"]
```

## 2. Metrik kataloğu

| Metrik | Tip | Etiket | Anlam / Yorumlama |
|---|---|---|---|
| `gateway_ws_active_connections` | gauge | — | Aktif WS istemci bağlantısı. Beklenen: kullanıcı sayısıyla uyumlu; sürekli büyüme = bağlantı sızıntısı (kapanış ölçümü `finally` bloğundadır). |
| `gateway_ws_rejected_total` | gauge | — | Reddedilen WS bağlantısı (auth yok / ban / eşzamanlı sınır). Artışı = auth sorunu ya da ban dalgası. |
| `gateway_opensim_active_sessions` | gauge | — | Aktif OpenSim agent oturumu (adapter registry). WS aktifinden büyükse = WS koptu ama grace içinde askıda (Faz 12 resume). |
| `gateway_uptime_seconds` | gauge | — | Süreç açık kalma süresi. |
| `gateway_commands_accepted_total` | counter | `type=ok` | Kabul edilen WS komutları. |
| `gateway_commands_rejected_total` | counter | `type=<red kodu>` | Reddedilen komutlar, SÖZLEŞMELİ kodla (`RATE_LIMITED`, `POLICY_VIOLATION`, `NOT_ACTIVE`, `SESSION_MISMATCH`, `COMMAND_UNKNOWN`…). |
| `gateway_events_published_total` | counter | `type=<olay türü>` | Köprüden yayımlanan olaylar (`chat.message`, `world.avatar.transform`…). Chat/transform oranı bölge yoğunluğunu yansıtır. |
| `gateway_login_attempts_total` | counter | `type=ok|invalid|banned` | Login denemeleri. `invalid` artışı = kimlik bilgisi istismarı; `banned` artışı = ban'lı kullanıcı denemeleri. |

Tür bazlı komut ayrıştırması (kabül edilen komutlarda) ileri adımdır;
red kodları zaten ayrıştırılmıştır.

## 3. Alert önerileri (eşikler ilk gözlem döneminden sonra kalibre edilmeli)

| Alert | Koşul (PromQL taslağı) | Önem |
|---|---|---|
| Gateway down | `up{job="vr-gateway"} == 0` 60 sn | critical |
| Login istismarı | `rate(gateway_login_attempts_total{type="invalid"}[5m]) > 0.5` | warning |
| WS red dalgası | `rate(gateway_ws_rejected_total[5m]) > 0.3` | warning |
| Komut hata oranı | `rate(gateway_commands_rejected_total[10m]) / clamp_min(rate(gateway_commands_accepted_total[10m]), 0.001) > 0.5` | warning |
| Grid oturumlarının WS'ten sapması | `gateway_opensim_active_sessions - gateway_ws_active_connections > 5` 5 dk (grace üstü askı birikimi) | warning |
| Rate-limitteki kullanıcı oranı | `rate(gateway_commands_rejected_total{type="RATE_LIMITED"}[10m]) > 1` | info → tekrarlıysa warning (abuse sinyali) |

## 4. Dashboard

Grafana panel taslağı (paneller): WS aktif + red (zaman serisi), login
sonuç kırılımı (stacked), komut kabul/red oranı (gauge + zaman serisi), olay
hacmi tür kırılımıyla (topk(10)), aktif grid oturumu vs WS (aynı panel —
sapma görünür). JSON dashboard kurulumu release sonrası eklenir (metrik
adları bu dokümanla sabitlenmiştir).

## 5. Mobil taraf ve bilinmeyenler (dürüst durum)

- **Crash reporting**: `CrashReporter` arayüzü + privacy-safe logger mevcut
  (Faz 05); bağlı bir crash servisi (Sentry/Crashlytics) YOK — gerçek cihaz
  yayını öncesi seçim + entegrasyon gerekir (maliyet/kvkk değerlendirmesi).
- **Reconnect rate** istemci tarafında: WS durum makinesi zaten yeniden
  bağlanır; `reconnect` telemetrisi servise bağlı olduğundan bu fazda ölçülemez
  (gateway `gateway_ws_rejected_total` + `gateway_ws_active_connections`
  türevleri dolaylı sinyal verir).
- **Battery/FPS**: gerçek cihaz ölçümü gerekir — runbook: `docs/release/
  PERF_RUNBOOK.md` (ölçüm talimatı + tier profilleri).
