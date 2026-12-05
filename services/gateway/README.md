# OpenSimGateway

OpenSimulator'a bağlanan mobil istemcinin ASP.NET Core (.NET 10 LTS) backend gateway servisi. Faz 01 iskeleti: health endpoint, structured logging, DI, options validation, OpenAPI ve global exception handling. LibreMetaverse oturum entegrasyonu Faz 03'te, WebSocket event bridge Faz 04'te eklenir.

## Çalıştırma

```bash
# kök dizinden
dotnet run --project services/gateway

# veya bu dizinden
dotnet run
```

- `GET /` — servis kimliği ve durum
- `GET /health` — sağlık kontrolü (Healthy döner)
- `GET /openapi/v1.json` — OpenAPI dokümanı (yalnız Development)
- `GET /dev/error` — hata zarfını denemek için kasıtlı hata (yalnız Development)

## Test

```bash
# kök dizinden
dotnet test tests/gateway
```

## Yapılandırma

`appsettings.json` içindeki `Gateway` bölümü ortam değişkenleriyle `Gateway__*` biçiminde ezilebilir (bkz. kök `.env.example`). Yanlış değerler (ör. `MaxConcurrentSessions=0`) uygulamanın açılışında doğrulama hatasıyla reddedilir.

Not: `InvariantGlobalization` kasıtlı olarak kapalı — LibreMetaverse "en-us" kültürü gerektirir (Faz 00 spike bulgusu; `docs/decisions/TECH_STACK_DECISION.md` D11).
