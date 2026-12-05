# OpenSimGateway

Mobil istemciyi OpenSimulator'a bağlayan ASP.NET Core (.NET 10 LTS) backend gateway servisi. Katmanlı tek servis (mikroservis yok). **Faz 03: gerçek grid bağlantısı etkin** — LibreMetaverse 3.5.0 ile login/logout (aşağıda "Gerçek grid").

```
src/
  OpenSimGateway.Api/            Uçlar, middleware, rate limit, options (web)
  OpenSimGateway.Application/     Use-case'ler, portlar (arayüzler), public DTO'lar
  OpenSimGateway.Domain/          Oturum domain modeli (AppSession, durum makineleri)
  OpenSimGateway.Infrastructure/  EF Core/PostgreSQL, repository'ler, JWT, dev kullanıcı deposu
  OpenSimGateway.OpenSimAdapter/  OpenSimulator adaptör katmanı (Faz 03: LibreMetaverseSessionAdapter
                                  — gerçek login/logout; ayarlar "OpenSim" bölümü)
```

Bağımlılık yönü: Api → (Application, Domain, Infrastructure, OpenSimAdapter); Infrastructure/OpenSimAdapter → Application/Domain. Infrastructure asla Api'yi bilmez.

## Çalıştırma

```bash
# kök dizinden (önce PostgreSQL'i ayağa kaldır / ConnectionStrings:Gateway tanımla)
dotnet run --project services/gateway/src/OpenSimGateway.Api
```

## Test

```bash
dotnet test tests/gateway                                # 76 test (DB/grid entegrasyonları SKIP ile raporlanır)
# Hareket testi öncesi (yerel gridin konum geri-yazımı): bash scripts/dev/opensim-setup.sh reset-positions
TEST_DATABASE_URL='Host=…' dotnet test tests/gateway      # gerçek PostgreSQL: migration up/down + readiness
TEST_GRID_LOGIN_URI='http://127.0.0.1:9000/' TEST_GRID_FIRST='Test' TEST_GRID_LAST='Bir' \
  TEST_GRID_PASSWORD='test1234' dotnet test tests/gateway --filter GridEventBridge   # GERÇEK olay akışı: chat round-trip, iki kullanıcı, hareket
```

Test double politikası: uçtan uca WS/REST testleri bellek-içi `InMemorySessionRepository` + etiketli `FakeOpenSimSessionAdapter` kullanır (gerçek davranış iddiası taşımaz); **gerçek** EF/PostgreSQL yolu `MigrationTests` + CI postgres service, **gerçek grid** yolu `GridLoginIntegrationTests` ile doğrulanır (AGENTS.md §9 mock/gerçek ayrımı).

## Gerçek grid bağlantısı (Faz 03)

WS açılışında gateway, kullanıcının **sunucu tarafında eşlenmiş** OpenSim hesabıyla gerçek login yapar
(LibreMetaverse 3.5.0; kimlik bilgileri istemciden ASLA alınmaz — `IOpenSimCredentialStore`).
Sonuç ilk `session.state` olayına yansır: `Active/None` (başarılı), `Failed/Aborted` (grid reddi),
`AwaitingGrid/Pending` (yapılandırma yok / geçici koşul / oturum sınırı). WS kapanışında gerçek
grid logout'u yapılır.

```bash
# 1) Yerel OpenSimulator 0.9.3.0 standalone (idempotent; Linux, sudo'suz):
bash scripts/dev/opensim-setup.sh          # kurulum + başlatma (login: http://127.0.0.1:9000/)
# 2) Gateway (Development): appsettings.Development.json → OpenSim:LoginUri hazır
dotnet run --project services/gateway/src/OpenSimGateway.Api
```

Ayarlar ("OpenSim" bölümü): `LoginUri`, `DefaultGridId` (Faz 03: tek grid), `LoginTimeoutSeconds`,
`MaxConcurrentGridSessions`, `Channel`, `Version`. Yerel grid test hesapları:
`Test Bir` / `Iki Kisilik` (parola test1234) — `scripts/dev/opensim-create-user.py <ad> <soyad> <parola>`.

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
