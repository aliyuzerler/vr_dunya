namespace OpenSimGateway.Application.Store;

/// <summary>
/// Ödeme sağlayıcı portu (Faz 13 — prompts/13 Görev 6): cüzdana kredi yükleme
/// (topup) sağlayıcı adaptörünün arkasındadır. Bu fazda YALNIZCA açık etiketli
/// SANDBOX sağlayıcı vardır; gerçek para sağlayıcısı (Apple App Store /
/// Google Play Billing) entegre DEĞİLDİR (AGENTS.md §2-9/§2-10: mağaza
/// politikaları doğrulanmadan ödeme entegrasyonu yapılmaz — PHASE-13 §değerlendirme).
/// </summary>
public interface IPurchaseProvider
{
    /// <summary>Sağlayıcı adı ("sandbox").</summary>
    string Name { get; }

    /// <summary>
    /// Gerçek para sağlayıcısı mı? SANDBOX sağlayıcı DAİMA false döner —
    /// test/sandbox satın alma ile gerçek ödeme ayrımı kesin tutulur
    /// (prompts/13 Görev 6; kabul: "sandbox-only sınırlaması açık").
    /// </summary>
    bool IsRealMoneyProvider { get; }

    /// <summary>
    /// Kredi yükleme isteği başlatır; doğrulanabilir receipt üretir.
    /// Sandbox'ta onay simüle edilir (gerçek ödeme YOKTUR).
    /// </summary>
    Task<TopupReceipt> CreateTopupAsync(Guid appUserId, decimal amount, string idempotencyKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sağlayıcı receipt'ini SUNUCU tarafında doğrular (istemci bakiyesi
    /// güvenilir değildir — AGENTS.md §6). Geçersiz/sahte receipt false döner.
    /// </summary>
    Task<bool> VerifyReceiptAsync(string receipt, Guid appUserId, decimal amount, CancellationToken cancellationToken = default);
}

/// <summary>Sağlayıcıdan dönen kredi yükleme makbuzu.</summary>
public sealed record TopupReceipt(string Reference, decimal Amount);
