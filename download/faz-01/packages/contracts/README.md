# @opensim-client/contracts

Gateway ve mobil istemci arasındaki **versiyonlu API sözleşmeleri**. Faz 01'de ortak zarflar (hata zarfı + WebSocket olay zarfı) tanımlanır; olay/komut türleri ilerleyen fazlarda (Faz 04+) aynı `schemas/v1/` klasörüne ayrı dosyalar olarak eklenir.

## Tek kaynak stratejisi (karar)

| Kanal | Tek kaynak | Tüketim |
|---|---|---|
| **WebSocket olay/komutları** | Bu paketteki **JSON Schema** dosyaları (`schemas/v1/`) | Mobil: TS tipleri (`src/index.ts`) şemalarla birebir; gateway: C# DTO'ları şemalara uygun yazar, Faz 04'te contract test'lerle doğrulanır |
| **REST API** | Gateway'in .NET tarafında üretilen **OpenAPI dokümanı** (`/openapi/v1.json`, .NET 10 `Microsoft.AspNetCore.OpenApi` ile) | Mobil client Faz 05'te bu dokümandan üretilir/karşılaştırılır; REST ortak hata zarfı bu paketteki `error.schema.json` ile sabitlenir |

Gerekçeler:

- WebSocket mesajları OpenAPI'nin kapsamı dışında; iki platformda da (TS/C#) okunabilen nötr tek kaynak **JSON Schema**'dır.
- REST tarafında C# DTO'ları zaten gateway'de yazılmalı; OpenAPI bunlardan otomatik üretilir (kod iki kez yazılmaz).
- Her iki kanalda da **`schemaVersion` zorunludur** (`const: 1`). Kırıcı değişiklikte `schemas/v2/` açılır; eski sürüm paralel yaşar (AGENTS.md §4 "Mesajlar versiyonlanmalı").

## Sözleşme kuralı

- Zarf alanları (`eventId`, `sessionId`, `occurredAt`, `schemaVersion`) tüm WS olaylarında zorunludur (docs/02_MIMARI.md).
- Olaya özgü veri her zaman `payload` altındadır; zarfta bilinmeyen üst alan **reddedilir** (`additionalProperties: false`).
- Hata mesajları hassas veri (session key, seed capability URL, parola) içermez (docs/04_GUVENLIK.md).
- `eventId` UUID v4 deseniyle doğrulanır; istemci deduplication için kullanır.

## Kullanım

```bash
npm install          # ajv + typescript (devDependencies)
npm test             # node --test test/  → şema doğrulama testleri
npm run typecheck    # tsc --noEmit (strict)
```

Mobil istemci bu paketi Faz 05'te `file:`/workspace entegrasyonuyla tüketecek; Metro izlenecek klasör ayarları o fazda yapılacak (Faz 01'de henüz tüketim yok, yalnızca doğrulama).

## Dizin

```
schemas/v1/                    # Tek kaynak: versiyonlu JSON Schema'lar
  error.schema.json            # Ortak hata zarfı (REST + WS system.error)
  event-envelope.schema.json  # WS olay zarfı kabuğu
src/index.ts                   # Şemalarla eşleşen TS tipleri (SCHEMA_VERSION, EventEnvelope, ErrorEnvelope, CommandEnvelope)
test/contracts.test.mjs        # ajv ile şema doğrulama testleri (node --test)
```
