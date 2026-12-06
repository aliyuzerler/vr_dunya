using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using OpenSimGateway.Application.Store;
using OpenSimGateway.Domain.Store;
using OpenSimGateway.Domain.Wallet;
using OpenSimGateway.Infrastructure.Persistence;

namespace OpenSimGateway.Infrastructure.Repositories;

/// <summary>
/// Uygulama ekonomisi EF repository'si (Faz 13). Tüm sorgularda sahiplik
/// denetimi service katmanında yapılır; bakiye + defter yazımları yalnız
/// <see cref="ExecuteTransactionAsync"/> bloğu içinde anlamlıdır.
/// </summary>
public sealed class StoreRepository(GatewayDbContext db) : IStoreRepository
{
    public Task<Wallet?> FindWalletAsync(Guid appUserId, CancellationToken cancellationToken = default) =>
        db.Wallets.SingleOrDefaultAsync(w => w.AppUserId == appUserId, cancellationToken);

    public async Task AddWalletAsync(Wallet wallet, CancellationToken cancellationToken = default) =>
        await db.Wallets.AddAsync(wallet, cancellationToken);

    public Task<Product?> FindActiveProductBySkuAsync(string sku, CancellationToken cancellationToken = default) =>
        db.Products.AsNoTracking().SingleOrDefaultAsync(p => p.Sku == sku && p.IsActive, cancellationToken);

    public async Task<IReadOnlyList<Product>> ListActiveProductsAsync(CancellationToken cancellationToken = default) =>
        await db.Products.AsNoTracking().Where(p => p.IsActive).OrderBy(p => p.Kind).ThenBy(p => p.Sku).ToListAsync(cancellationToken);

    public Task<Order?> FindOrderByUserAndKeyAsync(Guid appUserId, string idempotencyKey, CancellationToken cancellationToken = default) =>
        db.Orders.SingleOrDefaultAsync(o => o.AppUserId == appUserId && o.IdempotencyKey == idempotencyKey, cancellationToken);

    public Task<Order?> FindOrderAsync(Guid orderId, CancellationToken cancellationToken = default) =>
        db.Orders.SingleOrDefaultAsync(o => o.Id == orderId, cancellationToken);

    public async Task AddOrderAsync(Order order, CancellationToken cancellationToken = default) =>
        await db.Orders.AddAsync(order, cancellationToken);

    public Task<Entitlement?> FindEntitlementAsync(Guid appUserId, Guid productId, CancellationToken cancellationToken = default) =>
        db.Entitlements.SingleOrDefaultAsync(e => e.AppUserId == appUserId && e.ProductId == productId, cancellationToken);

    public async Task AddEntitlementAsync(Entitlement entitlement, CancellationToken cancellationToken = default) =>
        await db.Entitlements.AddAsync(entitlement, cancellationToken);

    public async Task<IReadOnlyList<Entitlement>> ListActiveEntitlementsAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        // Sıralama istemci tarafında: SQLite DateTimeOffset ORDER BY desteklemez;
        // kullanıcı başına yetki sayısı küçüktür (sayfalama gerekmez).
        var items = await db.Entitlements.AsNoTracking()
            .Where(e => e.AppUserId == appUserId && e.RevokedAt == null)
            .ToListAsync(cancellationToken);
        return items.OrderByDescending(e => e.GrantedAt).ToList();
    }

    public async Task<IReadOnlyList<Entitlement>> ListAllEntitlementsForUserAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var items = await db.Entitlements.AsNoTracking()
            .Where(e => e.AppUserId == appUserId)
            .ToListAsync(cancellationToken);
        return items.OrderByDescending(e => e.GrantedAt).ToList();
    }

    public Task<WalletTransaction?> FindTransactionByIdempotencyKeyAsync(string idempotencyKey, CancellationToken cancellationToken = default) =>
        db.WalletTransactions.AsNoTracking().SingleOrDefaultAsync(t => t.IdempotencyKey == idempotencyKey, cancellationToken);

    public async Task AddTransactionAsync(WalletTransaction transaction, IReadOnlyList<LedgerEntry> entries, CancellationToken cancellationToken = default)
    {
        await db.WalletTransactions.AddAsync(transaction, cancellationToken);
        await db.LedgerEntries.AddRangeAsync(entries, cancellationToken);
    }

    public async Task<IReadOnlyList<WalletTransaction>> ListTransactionsForWalletAsync(Guid walletId, int page, int pageSize, CancellationToken cancellationToken = default) =>
        await db.WalletTransactions.AsNoTracking()
            .Where(t => t.WalletId == walletId)
            .OrderByDescending(t => t.Sequence)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

    /// <summary>
    /// Defter denetimi için: cüzdan HESABININ satırları (account = "wallet:&lt;id&gt;").
    /// </summary>
    public async Task<IReadOnlyList<LedgerEntry>> ListLedgerEntriesForWalletAsync(Guid walletId, CancellationToken cancellationToken = default)
    {
        var account = $"wallet:{walletId:N}";
        return await db.LedgerEntries.AsNoTracking()
            .Where(e => e.Account == account)
            .ToListAsync(cancellationToken);
    }

    public async Task<T> ExecuteTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            // Paralel yazma yarışı (double-spend denemesi): uygulama katmanına
            // sözleşmeli kodla taşınır (endpoint 409 döner).
            throw new Application.Store.StoreException("CONCURRENCY_CONFLICT",
                "Eşzamanlı işlem çatışması: istek yeniden denenebilir (bakiye değişti).");
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
}
