# Bilinen Sınırlar ve Desteklenen OpenSimulator Ortamları (Faz 15)

> prompts/15 Görev 10: "Known limitations ve supported OpenSimulator
> versions/grids listesi oluştur." Dürüst sınırlar — gizlenen açık yoktur.

## 1. Desteklenen OpenSimulator ortamları (doğrulanmış matris)

| Bileşen | Sürüm | Durum |
|---|---|---|
| OpenSimulator standalone (LLUDP + login) | **0.9.3.0** | **supported** — kurulum: scripts/dev/opensim-setup.sh; gerçek grid entegrasyon testleri (login/logout, chat, teleport, iki kullanıcılı multiplayer) env-gated doğrulandı |
| LibreMetaverse (protokol adaptörü) | 3.5.0 ailesi | supported (repo kararı: PHASE-00; NuGet sürüm kilidi paket manifestinde) |
| .NET runtime (gateway) | 10 (LTS) | supported (Microsoft destek penceresi: 10.11.2026'da 8/9 desteği bitti — README/PHASE-00) |
| PostgreSQL (gateway DB) | 16+ | supported (MigrationTests; SQLite yalnız test fabrikaları) |
| Grid'ler | yalnız `local-opensim` (tek varsayılan grid) | **partial** — çoklu grid kaydı Faz 04'ten beri ertelendi (Faz 03 kararı: tek varsayılan grid) |

**not-tested:** diğer OpenSim sürümleri (0.9.2 ve öncesi, 0.9.4+ dev),
diva/halcyon türevleri, Hypergrid köprüleri, varlık sunuculu çoklu-region
kurulumları. İlk kullanıcıya açılan gerçek grid doğrulanana kadar bu
girdiler "not-tested" kalır (AGENTS.md §5 destek matrisi).

## 2. Bilinen ürün sınırları (MVP kapsamı — Faz 15 itibarıyla)

### Dünya/protokol
- Tam Firestorm/Second Life viewer uyumluluğu iddiası YOK (AGENTS §2-6):
  yalnız doğrulanmış alt küme (login, chat, hareket, envanter okuma,
  etkileşimler, teleport/reconnect).
- Avatar **wearables/baked appearance uyumu YOK**: yerel GLB avatar +
  sunucu transform/animasyon (AGENTS §2-7; tam uyumluluk ayrı faz).
- Bölge içi nesne DÜZENLEME (build/edit) ve envanter yazma YOK (yalnız okuma).
- Ses/görüntülü iletişim YOK (PRIVACY_RETENTION.md §7 risk notu).
- DM (doğrudan mesaj) KANALI YOK — DM izni ayarı + block politikası hazır;
  kanal ileriki fazda açılırsa bu ayarlar geçerli olur.
- İkinci kullanıcı için agent→kullanıcı çözümü yalnız AKTİF oturumlar için
  geçerli (PHASE-14 §6-4).

### Ekonomi/mağaza
- Gerçek para/ödeme entegre DEĞİL: SandboxPurchaseProvider (açık etiketli;
  üretim duvarı Store:SandboxTopupEnabled=false) — AGENTS §2-8/9/10.
- Kreator payout YOK (Faz 13 kararı).

### Kimlik/ hesap
- Gerçek kullanıcı kayıt sistemi YOK: Development dev-auth (yayın öncesi
  gerçek hesap sistemi fazı gerekir — PHASE-02 kararı).
- Yaş doğrulama YOK (⚖️ hukuk — PRIVACY_RETENTION.md §7).
- Ban'lı kullanıcının uygulama içi itirazı: tam ban login'i kapattığından
  ancak ban süresi sonrası ya da destek kanalıyla (PHASE-14 §6-1).

### Gözlemlenebilirlik/süreç
- Crash reporting bağlı servis YOK (arayüz hazır); analitik YOK.
- Silme talebini uygulayan zamanlanmış iş YOK (operasyonel uç var:
  POST /account/deletion-request/complete).
- Performans ölçümleri gerçek cihazlarda ALINMADI (PERF_RUNBOOK.md —
  ölçüm talimatı hazır, tablo boş).
- Renderer nihai kararı (R3F vs Filament) cihaz ölçümü bekliyor (PHASE-06).

### Test/CI
- Maestro E2E flow'ları yazıldı; sandbox'ta cihaz/emülatör YOK —
  CI'da (maestro-e2e.yml) emülatörle koşar; bu fazda çalıştırılmadı.
- iOS archive macOS gerektirir — bu ortamda yapılamadı (IOS_TESTFLIGHT.md).

## 3. Uyumluluk riskleri (özet — detay: docs/decisions/COMPATIBILITY_RISK_REGISTER.md)

- LMV/OpenSim protokol sürüm kaymaları → bilinmeyen paket/cap: uygulama
  ÇÖKERTMEZ, loglar + sessiz düşürme (AGENTS §5).
- Grid'ler farklı capability set'leri sunar → her özellik destek matrisiyle
  izlenir (PHASE raporları).
- SQLite yalnız TEST: üretim PostgreSQL (tekil dizin/check/transaction
  semantiği SQLite test fabrikasında gerçeklenir; Postgres doğrulaması
  env-gated MigrationTests).
