using OpenSimGateway.Domain.Store;
using OpenSimGateway.Domain.Wallet;

namespace OpenSimGateway.Application.Store;

/// <summary>
/// Uygulama ekonomisi veri portu (Faz 13). EF implementasyonu Infrastructure'da;
/// servislere domain varlıkları üzerinden çalışır. Atomiklik: bakiye yazımı ile
/// defter kaydı aynı DB transaction'ında olmalı (prompts/13 Görev 2) —
/// <see cref="ExecuteTransactionAsync"/> bu sınırı kurar.
/// </summary>
public interface IStoreRepository
{
    // ── Cüzdan ─────────────────────────────────────────────────────────────
    Task<Wallet?> FindWalletAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task AddWalletAsync(Wallet wallet, CancellationToken cancellationToken = default);

    // ── Ürünler ────────────────────────────────────────────────────────────
    Task<Product?> FindActiveProductBySkuAsync(string sku, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Product>> ListActiveProductsAsync(CancellationToken cancellationToken = default);

    // ── Siparişler ─────────────────────────────────────────────────────────
    Task<Order?> FindOrderByUserAndKeyAsync(Guid appUserId, string idempotencyKey, CancellationToken cancellationToken = default);

    Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken = default);

    Task AddOrderAsync(Order order, CancellationToken cancellationToken = default);

    // ── Yetkiler (ürün sahipliği) ───────────────────────────────────────────
    Task<Entitlement?> FindEntitlementAsync(Guid appUserId, Guid productId, CancellationToken cancellationToken = default);

    Task AddEntitlementAsync(Entitlement entitlement, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Entitlement>> ListActiveEntitlementsAsync(Guid appUserId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Entitlement>> ListAllEntitlementsForUserAsync(Guid appUserId, CancellationToken cancellationToken = default);

    // ── Cüzdan işlemleri + değişmez defter ────────────────────────────────
    Task<WalletTransaction?> FindTransactionByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default);

    Task AddTransactionAsync(WalletTransaction transaction, IReadOnlyList<LedgerEntry> entries, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WalletTransaction>> ListTransactionsForWalletAsync(Guid walletId, int page, int pageSize, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LedgerEntry>> ListLedgerEntriesForWalletAsync(Guid walletId, CancellationToken cancellationToken = default);

    // ── Atomiklik ─────────────────────────────────────────────────────────
    /// <summary>
    /// İçindeki tüm yazımları TEK veritabanı transaction'ında yürütür (bakiye +
    /// defter + sipariş + yetki tutarlıdır; hata durumunda hepsi geri alınır).
    /// </summary>
    Task<T> ExecuteTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);

    /// <summary>Değişiklikleri kaydeder (transaction bloğu içinde çağrılır).</summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
