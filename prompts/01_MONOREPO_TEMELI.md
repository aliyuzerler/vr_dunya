# FAZ 01 — Monorepo, Kod Kalitesi ve CI Temeli

## Hedef

React Native mobil uygulama, ASP.NET Core Gateway ve paylaşılan API sözleşmeleri için bakımı kolay monorepo oluştur.

## Beklenen yapı

- `apps/mobile/`
- `services/gateway/`
- `packages/contracts/` (TS sözleşmeleri; JSON Schema/OpenAPI ile tek kaynak stratejisi belirle)
- `docs/`
- `tests/`
- `.github/workflows/` veya repo kullanılan CI platformu

## Görevler

1. Faz 00 teknik kararını uygula. Mevcut repo varsa koru ve kontrollü adapte et.
2. Mobile için TypeScript strict, lint, formatter, env config, navigation iskeleti ve app shell kur.
3. Gateway için ASP.NET Core health endpoint, structured logging, DI, options validation, OpenAPI ve global exception handling oluştur.
4. API sözleşmelerini versiyonla. `schemaVersion` ve ortak error envelope ekle.
5. `.editorconfig`, `.gitignore`, `.env.example`, README ve local developer scripts ekle.
6. CI'da lint, typecheck, .NET build/test ve mümkünse Android compile check kur.
7. Native build gerekiyorsa Expo Go yerine Faz 00 kararı doğrultusunda dev build/bare yaklaşımı uygula.

## Testler

- Mobile install, lint, typecheck.
- Gateway build ve health endpoint test.
- Contract schema validation.
- CI workflow dry run veya gerçek CI sonucu.

## Kabul

- Yeni geliştirici README ile projeyi yerelde çalıştırabilir.
- Secret bulunmaz.
- Mobil ve backend bağımsız build alır.
- Faz raporu oluşturulur.
