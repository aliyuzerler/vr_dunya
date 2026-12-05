# FAZ 02 — ASP.NET Core Gateway Omurgası

## Hedef

Mobile app ile OpenSimulator adapter arasında güvenli gateway servisinin temelini kur.

## Görevler

1. Gateway katmanlarını `Api`, `Application`, `Domain`, `Infrastructure`, `OpenSimAdapter` olarak ayır; gereksiz mikroservis üretme.
2. Health/readiness endpoints, structured logs, correlation ID ve centralized error model ekle.
3. JWT access token doğrulama altyapısı kur; Faz 02'de gerçek kullanıcı kayıt sistemi yoksa local dev auth yalnız Development ortamında olsun.
4. Session domain modelini oluştur: AppUserId, OpenSimGridId, OpenSimAgentId, status, createdAt, lastActivity, reconnect state. Gizli protocol data public DTO'ya çıkmasın.
5. PostgreSQL migration altyapısı kur. Gerekli tabloları minimumda tut.
6. WebSocket endpoint iskeletini oluştur; henüz OpenSim event yayınlama.
7. Rate limiting ve connection limits ekle.
8. API ve websocket contract dokümantasyonu ekle.

## Testler

- Auth middleware unit/integration.
- Health/readiness.
- DB migration up/down veya güvenli migration stratejisi.
- WebSocket unauthorized/authorized handshake.
- Rate limit test.

## Kabul

- Gateway prod ortamında Development auth kullanamaz.
- Session ID tahmin edilebilir olsa bile ownership kontrolü yapılır.
- Token, password, caps URL loglanmaz.
- Faz raporu oluşturulur.
