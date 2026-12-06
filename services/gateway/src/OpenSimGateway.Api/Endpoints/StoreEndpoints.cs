using System.Text.Json;
using Microsoft.Extensions.Options;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Store;
using OpenSimGateway.Infrastructure.Store;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Cüzdan ve mağaza uçları (Faz 13 — prompts/13 Görev 3-4, 6, 8).
///
/// Güvenlik duvarları:
/// - Fiyat YALNIZ sunucudan: satın alma isteğinde "price" alanı KATİ red edilir
///   (client tampering — prompts/13 Testler);
/// - Bakiye yazımı yalnız sağlayıcı/ledger akışı içinden: istemcinin bakiyeyi
///   doğrudan artıran bir uç YOKTUR; tek kredi kaynağı sağlayıcı adaptörüdür ve
///   bu fazda o da SANDBOX'tur (gerçek ödeme entegre değildir — AGENTS.md §2-10);
/// - Sandbox topup/iade uçları Store:SandboxTopupEnabled=false iken kapalıdır
///   (üretim: PROVIDER_UNAVAILABLE);
/// - Sahiplik: her sorgu/iste yalnız kendi kaynakları üzerinde çalışır.
/// </summary>
public static class StoreEndpoints
{
    public static IEndpointRouteBuilder MapStoreEndpoints(this IEndpointRouteBuilder app)
    {
        // ── Cüzdan ─────────────────────────────────────────────────────────
        app.MapGet("/api/v1/wallet", async Task<IResult> (
            HttpContext http,
            [AsParameters] WalletPageQuery query,
            WalletService wallets) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var wallet = await wallets.GetOrCreateWalletAsync(userId.Value, http.RequestAborted);
            var transactions = await wallets.ListTransactionsAsync(
                userId.Value, query.Page ?? 1, query.PageSize ?? 10, http.RequestAborted);

            return Results.Ok(new
            {
                walletId = wallet.Id,
                balance = wallet.Balance,
                currency = wallet.Currency,
                transactions = new
                {
                    items = transactions.Select(t => new
                    {
                        reference = t.Reference,
                        kind = t.Kind.ToString(),
                        amount = t.Amount,
                        createdAt = t.CreatedAt,
                        orderId = t.OrderId,
                    }),
                    page = query.Page ?? 1,
                    pageSize = query.PageSize ?? 10,
                },
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Sandbox kredi yükleme (test amaçlı — GERÇEK ÖDEME DEĞİLDİR) ────
        app.MapPost("/api/v1/wallet/sandbox-topup", async Task<IResult> (
            HttpContext http,
            WalletService wallets,
            IPurchaseProvider provider,
            IOptions<StoreOptions> storeOptions) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            // Üretim duvarı: sağlayıcı sandbox DEĞİL ya da uç kapalıysa kredi yok.
            if (!storeOptions.Value.SandboxTopupEnabled || provider.IsRealMoneyProvider)
            {
                return StoreError(http, "PROVIDER_UNAVAILABLE",
                    "Kredi yükleme bu ortamda kapalı: gerçek ödeme sağlayıcısı bu fazda entegre değildir.",
                    StatusCodes.Status409Conflict);
            }

            var body = await ReadBodyAsync(http);
            if (body is null)
            {
                return StoreError(http, "VALIDATION_FAILED", "İstek gövdesi okunamadı.", StatusCodes.Status400BadRequest);
            }

            var amount = ReadAmount(body);
            var idempotencyKey = ReadIdempotencyKey(body);
            if (amount is null || idempotencyKey is null)
            {
                return StoreError(http, "VALIDATION_FAILED",
                    "amount (0<tutar≤100000) ve idempotencyKey (1..128) zorunludur.",
                    StatusCodes.Status400BadRequest);
            }

            try
            {
                var transaction = await wallets.SandboxTopupAsync(
                    userId.Value, amount.Value, idempotencyKey, provider, http.RequestAborted);
                var wallet = await wallets.GetOrCreateWalletAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new
                {
                    reference = transaction.Reference,
                    amount = transaction.Amount,
                    balance = wallet.Balance,
                    currency = wallet.Currency,
                });
            }
            catch (StoreException ex)
            {
                return StoreError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.StorePolicy);

        // ── Katalog ────────────────────────────────────────────────────────
        app.MapGet("/api/v1/store/catalog", async Task<IResult> (
            HttpContext http,
            PurchaseService store) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var products = await store.ListCatalogAsync(http.RequestAborted);
            var entitlements = await store.ListEntitlementsAsync(userId.Value, http.RequestAborted);
            var ownedSkus = new HashSet<string>(); // productId → sku eşlemesi aşağıda
            var skuByProduct = products.ToDictionary(p => p.Id, p => p.Sku);
            foreach (var entitlement in entitlements)
            {
                if (skuByProduct.TryGetValue(entitlement.ProductId, out var sku))
                {
                    ownedSkus.Add(sku);
                }
            }

            return Results.Ok(new
            {
                currency = "APP",
                products = products.Select(p => new
                {
                    sku = p.Sku,
                    kind = p.Kind.ToString(),
                    name = p.Name,
                    description = p.Description,
                    price = p.Price,
                    currency = p.Currency,
                    owned = ownedSkus.Contains(p.Sku),
                }),
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Sahip olunan ürünler ───────────────────────────────────────────
        app.MapGet("/api/v1/store/entitlements", async Task<IResult> (
            HttpContext http,
            IStoreRepository repository,
            PurchaseService store) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var products = await repository.ListActiveProductsAsync(http.RequestAborted);
            var entitlements = await store.ListEntitlementsAsync(userId.Value, http.RequestAborted);
            var productById = products.ToDictionary(p => p.Id);

            return Results.Ok(new
            {
                items = entitlements
                    .Where(e => productById.ContainsKey(e.ProductId))
                    .Select(e => new
                    {
                        sku = productById[e.ProductId].Sku,
                        kind = productById[e.ProductId].Kind.ToString(),
                        name = productById[e.ProductId].Name,
                        grantedAt = e.GrantedAt,
                    }),
            });
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.ApiPolicy);

        // ── Satın alma (bakiyeden) ────────────────────────────────────────
        app.MapPost("/api/v1/store/purchase", async Task<IResult> (
            HttpContext http,
            PurchaseService store,
            WalletService wallets) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            var body = await ReadBodyAsync(http);
            if (body is null)
            {
                return StoreError(http, "VALIDATION_FAILED", "İstek gövdesi okunamadı.", StatusCodes.Status400BadRequest);
            }

            // Fiyat istemciden ASLA alınmaz (Görev 3): istekte fiyat alanı VARSA katı red.
            if (body.RootElement.TryGetProperty("price", out _))
            {
                return StoreError(http, "VALIDATION_FAILED",
                    "Fiyat alanı istemciden gönderilemez; fiyat sunucudan çözülür.",
                    StatusCodes.Status400BadRequest);
            }

            var sku = body.RootElement.TryGetProperty("sku", out var skuElement)
                && skuElement.ValueKind == JsonValueKind.String
                ? skuElement.GetString()!.Trim()
                : null;
            var idempotencyKey = ReadIdempotencyKey(body);
            if (string.IsNullOrEmpty(sku) || sku.Length > 64 || idempotencyKey is null)
            {
                return StoreError(http, "VALIDATION_FAILED",
                    "sku (1..64) ve idempotencyKey (1..128) zorunludur.",
                    StatusCodes.Status400BadRequest);
            }

            try
            {
                var order = await store.PurchaseAsync(userId.Value, sku, idempotencyKey, http.RequestAborted);
                var wallet = await wallets.GetOrCreateWalletAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new
                {
                    orderId = order.Id,
                    sku = body.RootElement.GetProperty("sku").GetString()!.Trim(),
                    price = order.Price,
                    currency = "APP",
                    status = order.Status.ToString(),
                    balance = wallet.Balance,
                });
            }
            catch (StoreException ex)
            {
                return StoreError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.StorePolicy);

        // ── Iade (sandbox simülasyon — sağlayıcı iadesi/itiraz) ────────────
        app.MapPost("/api/v1/store/orders/{orderId:guid}/refund", async Task<IResult> (
            Guid orderId,
            HttpContext http,
            PurchaseService store,
            WalletService wallets,
            IOptions<StoreOptions> storeOptions) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            // Iade sinyali GERÇEK sağlayıcıdan gelir (webhook); bu uç yalnız
            // sandbox simülasyonudur — üretimde kapalı (Görev 6/8).
            if (!storeOptions.Value.SandboxTopupEnabled)
            {
                return StoreError(http, "PROVIDER_UNAVAILABLE",
                    "Iade simülasyonu bu ortamda kapalı: gerçek sağlayıcı entegre değildir.",
                    StatusCodes.Status409Conflict);
            }

            var body = await ReadBodyAsync(http);
            var reason = body?.RootElement.TryGetProperty("reason", out var reasonElement) == true
                && reasonElement.ValueKind == JsonValueKind.String
                ? reasonElement.GetString()!
                : "provider_refund";
            if (reason is not ("provider_refund" or "chargeback"))
            {
                return StoreError(http, "VALIDATION_FAILED",
                    "reason yalnız 'provider_refund' veya 'chargeback' olabilir.",
                    StatusCodes.Status400BadRequest);
            }

            try
            {
                var order = await store.RefundAsync(userId.Value, orderId, reason, http.RequestAborted);
                var wallet = await wallets.GetOrCreateWalletAsync(userId.Value, http.RequestAborted);
                return Results.Ok(new
                {
                    orderId = order.Id,
                    status = order.Status.ToString(),
                    refundedAmount = order.Price,
                    balance = wallet.Balance,
                });
            }
            catch (StoreException ex)
            {
                return StoreError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.StorePolicy);

        // ── Yetki geri alma (product revoke — operasyonel) ─────────────────
        // Not (Faz 13 kapsamı): gerçek yetki geri alma moderation akışındadır;
        // bu uç dev auth ile SAHİBİN kendi siparişinde davranışı doğrular.
        app.MapPost("/api/v1/store/orders/{orderId:guid}/revoke", async Task<IResult> (
            Guid orderId,
            HttpContext http,
            PurchaseService store) =>
        {
            var (error, userId) = Auth(http);
            if (error is not null)
            {
                return error;
            }

            try
            {
                await store.RevokeEntitlementAsync(userId.Value, orderId, http.RequestAborted);
                return Results.Ok(new { orderId, status = "Revoked" });
            }
            catch (StoreException ex)
            {
                return StoreError(http, ex.Code, ex.Message, StatusOf(ex.Code));
            }
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.StorePolicy);

        return app;
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────

    private static (IResult? Error, Guid? UserId) Auth(HttpContext http)
    {
        var userId = http.User.GetAppUserId();
        return userId is null ? (Results.Unauthorized(), null) : (null, userId);
    }

    private static async Task<JsonDocument?> ReadBodyAsync(HttpContext http)
    {
        try
        {
            return await JsonDocument.ParseAsync(http.Request.Body);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static decimal? ReadAmount(JsonDocument body)
    {
        if (!body.RootElement.TryGetProperty("amount", out var element)
            || element.ValueKind != JsonValueKind.Number
            || !element.TryGetDecimal(out var amount))
        {
            return null;
        }

        return amount;
    }

    private static string? ReadIdempotencyKey(JsonDocument body)
    {
        if (!body.RootElement.TryGetProperty("idempotencyKey", out var element)
            || element.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var key = element.GetString()!.Trim();
        return key.Length is < 1 or > 128 ? null : key;
    }

    private static IResult StoreError(HttpContext http, string code, string message, int statusCode) =>
        Results.Json(
            ErrorEnvelope.Create(
                code: code,
                message: message,
                correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                    ?? Guid.NewGuid().ToString()),
            statusCode: statusCode);

    private static int StatusOf(string code) => code switch
    {
        "PRODUCT_NOT_FOUND" or "ORDER_NOT_FOUND" => StatusCodes.Status404NotFound,
        "INSUFFICIENT_FUNDS" or "PROVIDER_UNAVAILABLE" or "ORDER_NOT_REFUNDABLE" or "ORDER_NOT_REVOKABLE"
            or "CONCURRENCY_CONFLICT" => StatusCodes.Status409Conflict,
        "RECEIPT_INVALID" => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status400BadRequest,
    };
}

/// <summary>Cüzdan sayfalama sorgusu (1..100).</summary>
internal sealed record WalletPageQuery(int? Page, int? PageSize);
