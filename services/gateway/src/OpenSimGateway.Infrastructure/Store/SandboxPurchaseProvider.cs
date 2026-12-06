using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Store;

namespace OpenSimGateway.Infrastructure.Store;

/// <summary>
/// AÇIK ETİKETLİ SANDBOX sağlayıcı (prompts/13 Görev 6): gerçek para HİÇ bir
/// yerde yoktur; kredi yüklemesi geliştirme/test amaçlı simüle edilir. Receipt
/// HMAC-SHA256 ile imzalanır; sunucu doğrulaması imza + tutar + kullanıcı
/// eşleşmesi ister (geçersiz receipt reddedilir — prompts/13 Testler).
///
/// Üretimde bu sağlayıcı KAPALIDIR: Store:SandboxTopupEnabled=false iken
/// topup ucu PROVIDER_UNAVAILABLE döner (gerçek sağlayıcı entegre değildir —
/// PHASE-13 §sağlayıcı değerlendirmesi).
/// </summary>
public sealed class SandboxPurchaseProvider(IOptions<StoreOptions> options) : IPurchaseProvider
{
    private const string ReceiptPrefix = "sandbox-topup-v1";

    public string Name => "sandbox";

    /// <summary>Sandbox sağlayıcı gerçek para değildir — ayrım kesin (Görev 6).</summary>
    public bool IsRealMoneyProvider => false;

    public Task<TopupReceipt> CreateTopupAsync(
        Guid appUserId,
        decimal amount,
        string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Kredi miktarı pozitif olmalı.");
        }

        // Makbuz: önek + kullanıcı + tutar + idempotency + imza. Tek başına
        // güvenlik sınırı değildir (üretim kapalıdır); sunucu doğrulaması
        // VerifyReceiptAsync'ta yeniden yapılır.
        var nonce = $"{ReceiptPrefix}|{appUserId:N}|{amount:0.00}|{idempotencyKey}";
        var reference = $"sbx-{Guid.NewGuid():N}";
        var receipt = $"{nonce}|{Sign(nonce)}|{reference}";

        return Task.FromResult(new TopupReceipt(receipt, amount));
    }

    public Task<bool> VerifyReceiptAsync(
        string receipt,
        Guid appUserId,
        decimal amount,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(receipt))
        {
            return Task.FromResult(false);
        }

        var parts = receipt.Split('|');
        if (parts.Length != 6 || parts[0] != ReceiptPrefix)
        {
            return Task.FromResult(false); // biçim dışı / geçersiz makbuz
        }

        // Makbuz belirli kullanıcı ve tutara bağlıdır: başka kullanıcının ya da
        // tutar değiştirilmiş makbuz GEÇERSİZDİR (client tampering).
        if (!Guid.TryParseExact(parts[1], "N", out var receiptUser) || receiptUser != appUserId)
        {
            return Task.FromResult(false);
        }

        if (!decimal.TryParse(parts[2], System.Globalization.CultureInfo.InvariantCulture, out var receiptAmount)
            || receiptAmount != amount)
        {
            return Task.FromResult(false);
        }

        var expectedSignature = Sign($"{ReceiptPrefix}|{parts[1]}|{parts[2]}|{parts[3]}");
        var valid = CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(expectedSignature),
            Convert.FromHexString(parts[4]));

        return Task.FromResult(valid);
    }

    private string Sign(string payload)
    {
        var key = Encoding.UTF8.GetBytes(options.Value.SandboxReceiptSigningKey);
        using var hmac = new HMACSHA256(key);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
        return Convert.ToHexString(hash);
    }
}
