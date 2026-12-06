using Microsoft.Extensions.Logging;
using OpenSimGateway.Domain.Store;
using OpenSimGateway.Domain.Wallet;

namespace OpenSimGateway.Application.Store;

/// <summary>Cüzdan/mağaza iş kuralı ihlali (HTTP'ye sözleşmeli kodla taşınır).</summary>
public sealed class StoreException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}

/// <summary>
/// Cüzdan kullanım senaryoları (Faz 13): bakiye görüntüleme, sandbox kredi
/// yükleme (sağlayıcı adaptörü arkasında — gerçek ödeme YOKTUR) ve defter
/// denetimi. Bakiye yazımı YALNIZCA defter kaydıyla aynı DB transaction'ında
/// yapılır (çift kayıt + idempotency — AGENTS.md §2-8).
/// </summary>
public sealed class WalletService(
    IStoreRepository store,
    ILogger<WalletService> logger)
{
    /// <summary>
    /// Kullanıcının cüzdanını getirir; yoksa bakiye 0 cüzdan açar (tekil
    /// dizinle kullanıcı başına tek cüzdan).
    /// </summary>
    public async Task<Wallet> GetOrCreateWalletAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var wallet = await store.FindWalletAsync(appUserId, cancellationToken);
        if (wallet is not null)
        {
            return wallet;
        }

        wallet = Wallet.Create(appUserId, DateTimeOffset.UtcNow);
        await store.AddWalletAsync(wallet, cancellationToken);
        await store.SaveChangesAsync(cancellationToken);
        return wallet;
    }

    /// <summary>
    /// Sandbox kredi yükleme: sağlayıcı receipt'i üretir + SUNUCU doğrular;
    /// ardından bakiye + işlem + defter AYNI transaction'da yazılır.
    /// İdempotent: aynı anahtar yeniden oynatılırsa mevcut işlem döner
    /// (bakiye ikinci kez artmaz — prompts/13 Testler).
    /// </summary>
    public async Task<WalletTransaction> SandboxTopupAsync(
        Guid appUserId,
        decimal amount,
        string idempotencyKey,
        IPurchaseProvider provider,
        CancellationToken cancellationToken = default)
    {
        if (amount <= 0 || amount > 100_000)
        {
            throw new StoreException("INVALID_AMOUNT", "Kredi miktarı 0 ile 100000 arasında olmalı.");
        }

        if (provider.IsRealMoneyProvider)
        {
            // Sağlayıcı gerçek para sağlıyorsa bu uç ONA HİÇBİR ZAMAN service girmez:
            // gerçek sağlayıcı entegrasyonu ayrı akıştır (bu fazda YOK).
            throw new StoreException("PROVIDER_UNAVAILABLE", "Gerçek ödeme sağlayıcısı bu fazda entegre değildir.");
        }

        // Idempotent replay: aynı anahtar varsa mevcut işlem (tutarı da aynıdır).
        var existing = await store.FindTransactionByIdempotencyKeyAsync(idempotencyKey, cancellationToken);
        if (existing is not null)
        {
            logger.LogInformation(
                "Topup idempotent oynatım: IdempotencyKey: {Hash} | TransactionRef: {Reference}",
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(idempotencyKey)))[..8],
                existing.Reference);
            return existing;
        }

        var wallet = await GetOrCreateWalletAsync(appUserId, cancellationToken);

        // Sağlayıcı akışı: receipt üret + SUNUCU tarafında doğrula (invalid → red).
        var receipt = await provider.CreateTopupAsync(appUserId, amount, idempotencyKey, cancellationToken);
        if (!await provider.VerifyReceiptAsync(receipt.Reference, appUserId, amount, cancellationToken))
        {
            throw new StoreException("RECEIPT_INVALID", "Sağlayıcı makbuzu doğrulanamadı.");
        }

        return await store.ExecuteTransactionAsync(async ct =>
        {
            var reference = $"tx-{Guid.NewGuid():N}";
            var now = DateTimeOffset.UtcNow;
            wallet.Credit(amount, now);
            var transaction = WalletTransaction.Create(
                wallet.Id, reference, idempotencyKey, WalletTransactionKind.Topup, amount, null, now);
            var entries = new[]
            {
                LedgerEntry.Create(reference, "system:emission", LedgerDirection.Debit, amount, now),
                LedgerEntry.Create(reference, AccountOf(wallet), LedgerDirection.Credit, amount, now),
            };
            await store.AddTransactionAsync(transaction, entries, ct);
            await store.SaveChangesAsync(ct);

            logger.LogInformation(
                "Sandbox topup: WalletId: {WalletId} | Tutar: {Amount} | Ref: {Reference} | Sağlayıcı: {Provider} (SANDBOX)",
                wallet.Id, amount, reference, provider.Name);
            return transaction;
        }, cancellationToken);
    }

    /// <summary>Cüzdan işlem geçmişi (en yeni önce; sayfalı).</summary>
    public async Task<IReadOnlyList<WalletTransaction>> ListTransactionsAsync(
        Guid appUserId,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var wallet = await store.FindWalletAsync(appUserId, cancellationToken);
        if (wallet is null)
        {
            return [];
        }

        return await store.ListTransactionsForWalletAsync(wallet.Id, page, pageSize, cancellationToken);
    }

    /// <summary>
    /// Defter denetimi (kabul: "ledger tutarlı ve audit edilebilir"): cüzdan
    /// bakiyesi, defterdeki (credit − debit) toplamına EŞİT olmalıdır.
    /// </summary>
    public async Task<bool> IsLedgerBalancedAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        var wallet = await store.FindWalletAsync(appUserId, cancellationToken);
        if (wallet is null)
        {
            return true; // cüzdan yok: dengegeçerli (0 = 0)
        }

        var entries = await store.ListLedgerEntriesForWalletAsync(wallet.Id, cancellationToken);
        var credited = entries.Where(e => e.Direction == LedgerDirection.Credit).Sum(e => e.Amount);
        var debited = entries.Where(e => e.Direction == LedgerDirection.Debit).Sum(e => e.Amount);
        return credited - debited == wallet.Balance;
    }

    internal static string AccountOf(Wallet wallet) => $"wallet:{wallet.Id:N}";
}
