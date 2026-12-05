# OpenSimGateway

Mobil istemciyi OpenSimulator'a bağlayan ASP.NET Core (.NET 10 LTS) backend gateway servisi. Faz 02 itibarıyla **katmanlı tek servis** (mikroservis yok):

```
src/
  OpenSimGateway.Api/            Uçlar, middleware, rate limit, options (web)
  OpenSimGateway.Application/     Use-case'ler, portlar (arayüzler), public DTO'lar
  OpenSimGateway.Domain/          Oturum domain modeli (AppSession, durum makineleri)
  OpenSimGateway.Infrastructure/  EF Core/PostgreSQL, repository'ler, JWT, dev kullanıcı deposu
  OpenSimGateway.OpenSimAdapter/  OpenSimulator adaptör katmanı (Faz 02: NullOpenSimSessionAdapter
                                  — grid bağlantısı yok; Faz 03'te LibreMetaverse gelir)
```

Bağımlılık yönü: Api → (Application, Domain, Infrastructure, OpenSimAdapter); Infrastructure/OpenSimAdapter → Application/Domain. Infrastructure asla Api'yi bilmez.

## Çalıştırma

```bash
# kök dizinden (önce PostgreSQL'i ayağa kaldır / ConnectionStrings:Gateway tanımla)
dotnet run --project services/gateway/src/OpenSimGateway.Api
```

## Test

```bash
dotnet test tests/gateway                       # sandbox: 33 test (DB entegrasyonları SKIP ile raporlanır)
TEST_DATABASE_URL='Host=…' dotnet test tests/gateway   # gerçek PostgreSQL varsa migration up/down + readiness da test edilir
```

Test double politikası: uçtan uca WS/REST testleri bellek-içi `InMemorySessionRepository` kullanır (açıkça etiketlidir); **gerçek** EF/PostgreSQL yolu `MigrationTests` + CI postgres service ile doğrulanır (AGENTS.md §9).

## Migration'lar

```bash
dotnet tool restore   # dotnet-ef (manifest: .config/dotnet-tools.json)
dotnet ef migrations add <Ad> --project services/gateway/src/OpenSimGateway.Infrastructure \
  --startup-project services/gateway/src/OpenSimGateway.Api
dotnet ef database update --project services/gateway/src/OpenSimGateway.Infrastructure \
  --startup-project services/gateway/src/OpenSimGateway.Api   # bağlantı: ConnectionStrings:Gateway
```

Güvenli migration stratejisi: yalnız eklemeli (additive) migration'lar; sunucu açılışında otomatik migrate **edilmez** (deploy'da açık komut); up/down script'leri `IMigrator.GenerateScript` ile offline doğrulanır (test kapsamı).

## API

- `GET /` servis kimliği · `GET /health` liveness · `GET /health/ready` readiness (PostgreSQL)
- `POST /dev/login` (yalnız Development) → access token
- `GET /api/v1/sessions`, `GET /api/v1/sessions/{id}` (Bearer; ownership denetimli)
- `GET /ws` (Bearer; WebSocket) — bkz. `docs/contracts/WEBSOCKET.md`
- `GET /openapi/v1.json` (yalnız Development)

## Yapılandırma

`appsettings.json` bölümleri ortam değişkenleriyle `__` biçiminde ezilir (bkz. kök `.env.example`): `Gateway__*`, `Auth__*` (SigningKey üretimde zorunlu), `DevAuth__*` (yalnız Development), `ConnectionStrings__Gateway`.

Not: `InvariantGlobalization` kasıtlı olarak kapalı — LibreMetaverse "en-us" kültürü gerektirir (Faz 00 spike; `docs/decisions/TECH_STACK_DECISION.md` D11).
