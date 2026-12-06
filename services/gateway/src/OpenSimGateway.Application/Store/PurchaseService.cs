using Microsoft.Extensions.Logging;
using OpenSimGateway.Domain.Store;
using OpenSimGateway.Domain.Wallet;

namespace OpenSimGateway.Application.Store;

/// <summary>
/// Mağaza senaryoları (Faz 13): katalog, bakiyeden satın alma, iade ve yetki
/// geri alma. Kritik kurallar:
/// - Fiyat YALNIZ sunucudan çözülür (client'tan fiyat ALINMAZ — Görev 3);
/// - Satın alma = bakiye yazımı + defter kaydı + sipariş + yetki TEK DB
///   transaction'ında (Görev 2);
/// - İdempotent: aynı (kullanıcı, anahtar) → aynı sipariş döner (replay);
/// - Concurrent koruma: wallet bakiyesi DB transaction + check constraint ile
///   korunur (double-spend reddi — prompts/13 Testler).
/// </summary>
public sealed class PurchaseService(
    IStoreRepository store,
    WalletService wallets,
    ILogger<PurchaseService> logger)
{
    /// <summary>Aktif katalog (ürünler + fiyat sunucudan).</summary>
    public Task<IReadOnlyList<Product>> ListCatalogAsync(CancellationToken cancellationToken = default) =>
        store.ListActiveProductsAsync(cancellationToken);

    /// <summary>Kullanıcının ETKİN yetkileri (sahip olunan ürünler).</summary>
    public Task<IReadOnlyList<Entitlement>> ListEntitlementsAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        store.ListActiveEntitlementsAsync(appUserId, cancellationToken);

    /// <summary>
    /// Bakiyeden satın alma. İdempotent replay: aynı anahtarla ikinci istek AYNI
    /// siparişi döndürür, yeni harcama YAPILMAZ. Yetersiz bakiye → INSUFFICIENT_FUNDS.
    /// </summary>
    public async Task<Order> PurchaseAsync(
        Guid appUserId,
        string sku,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sku) || sku.Length > 64)
        {
            throw new StoreException("PRODUCT_NOT_FOUND", "Ürün kodu geçersiz.");
        }

        // İdempotent replay: aynı (kullanıcı, anahtar) siparişi varsa SONUÇ döner.
        var existing = await store.FindOrderByUserAndKeyAsync(appUserId, idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            logger.LogInformation(
                "Satın alma idempotent oynatım: AppUserId: {AppUserId} | Order: {OrderId} | Durum: {Status}",
                appUserId, existing.Id, existing.Status);
            return existing;
        }

        var product = await store.FindActiveProductBySkuAsync(sku, cancellationToken)
            ?? throw new StoreException("PRODUCT_NOT_FOUND", $"Ürün bulunamadı: {sku}.");

        // Fiyat SUNUCUDAN dondurulur; istemciden fiyat alanı hiç kabul edilmez.
        var wallet = await wallets.GetOrCreateWalletAsync(appUserId, cancellationToken);

        return await store.ExecuteTransactionAsync(async ct =>
        {
            var now = DateTimeOffset.UtcNow;
            var order = Order.Create(appUserId, product.Id, product.Price, idempotencyKey, now);

            // Bakiye yazımı: yetersizse sözleşmeli red (endpoint'e taşır) → transaction geri alınır.
            try
            {
                wallet.Debit(product.Price, now);
            }
            catch (WalletException)
            {
                throw new StoreException("INSUFFICIENT_FUNDS", "Cüzdan bakiyesi bu satın alma için yetersiz.");
            }

            var reference = $"tx-{Guid.NewGuid():N}";
            var transaction = WalletTransaction.Create(
                wallet.Id, reference, $"purchase:{order.Id:N}", WalletTransactionKind.Purchase, product.Price, order.Id, now);
            var entries = new[]
            {
                LedgerEntry.Create(reference, WalletService.AccountOf(wallet), LedgerDirection.Debit, product.Price, now),
                LedgerEntry.Create(reference, "system:sink", LedgerDirection.Credit, product.Price, now),
            };

            order.MarkCompleted(providerReference: null, now); // bakiye ile: sağlayıcı yok
            await store.AddOrderAsync(order, ct);
            await store.AddTransactionAsync(transaction, entries, ct);

            // Yetki: aynı ürün yeniden satın alınırsa AYNI kayıt yeniden aktifleşir.
            var entitlement = await store.FindEntitlementAsync(appUserId, product.Id, ct);
            if (entitlement is null)
            {
                await store.AddEntitlementAsync(Entitlement.Grant(appUserId, product.Id, "purchase", now), ct);
            }
            else
            {
                entitlement.Reactivate(now);
            }

            await store.SaveChangesAsync(ct);
            logger.LogInformation(
                "Satın alma tamam: AppUserId: {AppUserId} | Sku: {Sku} | Tutar: {Price} | Order: {OrderId}",
                appUserId, product.Sku, product.Price, order.Id);
            return order;
        }, cancellationToken);
    }

    /// <summary>
    /// Iade (prompts/13 Görev 8): sağlayıcı iadesi / itiraz (chargeback) —
    /// bakiyeye döner + yetki alınır. İdempotent: iade edilmiş sipariş no-op.
    /// </summary>
    public async Task<Order> RefundAsync(
        Guid appUserId,
        Guid orderId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var reasonCode = reason switch
        {
            "chargeback" => "chargeback",
            _ => "provider_refund",
        };

        var order = await store.FindOrderAsync(orderId, cancellationToken);
        if (order is null || order.AppUserId != appUserId)
        {
            // Sahip değil ya da yok: varlık sızıntısı olmadan aynı hata (404).
            throw new StoreException("ORDER_NOT_FOUND", "Sipariş bulunamadı.");
        }

        if (order.Status == OrderStatus.Refunded)
        {
            return order; // idempotent: ikinci iade kredisi YOK
        }

        if (order.Status != OrderStatus.Completed)
        {
            throw new StoreException("ORDER_NOT_REFUNDABLE", "Yalnız tamamlanmış sipariş iade edilebilir.");
        }

        var wallet = await wallets.GetOrCreateWalletAsync(appUserId, cancellationToken);
        return await store.ExecuteTransactionAsync(async ct =>
        {
            var now = DateTimeOffset.UtcNow;
            var reference = $"tx-{Guid.NewGuid():N}";
            wallet.Credit(order.Price, now);
            var transaction = WalletTransaction.Create(
                wallet.Id,
                reference,
                $"refund:{order.Id:N}", // sipariş başına tek iade (unique idempotency)
                WalletTransactionKind.Refund,
                order.Price,
                order.Id,
                now);
            var entries = new[]
            {
                LedgerEntry.Create(reference, "system:sink", LedgerDirection.Debit, order.Price, now),
                LedgerEntry.Create(reference, WalletService.AccountOf(wallet), LedgerDirection.Credit, order.Price, now),
            };
            await store.AddTransactionAsync(transaction, entries, ct);

            order.MarkRefunded(now);
            var entitlement = await store.FindEntitlementAsync(appUserId, order.ProductId, ct);
            entitlement?.Revoke(now);

            await store.SaveChangesAsync(ct);
            logger.LogInformation(
                "Iade: Order: {OrderId} | Tutar: {Price} | Neden: {Reason}",
                order.Id, order.Price, reasonCode);
            return order;
        }, cancellationToken);
    }

    /// <summary>
    /// Yetki geri alma (ihlal; prompts/13 Görev 8 "product revoke"): ürün
    /// sahipliği kaldırılır, bakiye iadesi YOKTUR (Refund'dan ayrı politika).
    /// </summary>
    public async Task RevokeEntitlementAsync(
        Guid appUserId,
        Guid orderId,
        CancellationToken cancellationToken = default)
    {
        var order = await store.FindOrderAsync(orderId, cancellationToken);
        if (order is null || order.AppUserId != appUserId)
        {
            throw new StoreException("ORDER_NOT_FOUND", "Sipariş bulunamadı.");
        }

        if (order.Status != OrderStatus.Completed)
        {
            throw new StoreException("ORDER_NOT_REVOKABLE", "Yalnız tamamlanmış siparişin yetkisi alınabilir.");
        }

        await store.ExecuteTransactionAsync(async ct =>
        {
            var now = DateTimeOffset.UtcNow;
            order.MarkRevoked(now);
            var entitlement = await store.FindEntitlementAsync(appUserId, order.ProductId, ct);
            entitlement?.Revoke(now);
            await store.SaveChangesAsync(ct);
            logger.LogInformation("Yetki geri alma: Order: {OrderId}", order.Id);
            return 0;
        }, cancellationToken);
    }
}
