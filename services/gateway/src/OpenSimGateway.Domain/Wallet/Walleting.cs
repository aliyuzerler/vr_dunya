namespace OpenSimGateway.Domain.Wallet;

/// <summary>
/// Uygulama cüzdanı (Faz 13 — prompts/13 Görev 1-2). OpenSimulator para modülünden
/// BAĞIMSIZ (AGENTS.md §2-8): grid bakiyesi ile aynı sistem kabul edilmez; bu
/// cüzdan yalnız uygulama kredisi ("APP") tutar. Gerçek paraya dönüşüm,
/// P2P nakit çekimi ve blockchain bu fazın kapsamı DIŞINDIR (prompts/13 Önemli).
/// </summary>
public sealed class Wallet
{
    // EF Core için parametresiz kurucu; dışarıdan factory ile üretilir.
    private Wallet()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Cüzdan sahibi app kullanıcı kimliği (tekil: kullanıcı başına bir cüzdan).</summary>
    public Guid AppUserId { get; private set; }

    /// <summary>Güncel bakiye (uygulama kredisi; ≥ 0 — DB check constraint).</summary>
    public decimal Balance { get; private set; }

    /// <summary>Para birimi: yalnızca "APP" (uygulama kredisi — gerçek para değildir).</summary>
    public string Currency { get; private set; } = "APP";

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static Wallet Create(Guid appUserId, DateTimeOffset now)
    {
        if (appUserId == Guid.Empty)
        {
            throw new ArgumentException("AppUserId boş olamaz.", nameof(appUserId));
        }

        return new Wallet
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            Balance = 0m,
            Currency = "APP",
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>
    /// Cüzdana kredi yükle (emission/iade). Yalnız ledger kaydıyla AYNI DB
    /// transaction'ında çağrılır (bakiye yazımı ile çift kayıt tutarlıdır).
    /// </summary>
    public void Credit(decimal amount, DateTimeOffset now)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Kredi miktarı pozitif olmalı.");
        }

        Balance += amount;
        UpdatedAt = now;
    }

    /// <summary>
    /// Cüzdandan harca (satın alma). Bakiye yetersizse istisna — çağıran DB
    /// transaction'ını geri alır; bakiye negatife düşemez (check constraint güvencesi).
    /// </summary>
    public void Debit(decimal amount, DateTimeOffset now)
    {
        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Borç miktarı pozitif olmalı.");
        }

        if (Balance < amount)
        {
            throw new WalletException("YETERSIZ_BAKIYE");
        }

        Balance -= amount;
        UpdatedAt = now;
    }
}

/// <summary>Bakiye/ledger iş kuralı ihlali (sözleşmeli kod taşır).</summary>
public sealed class WalletException(string code) : Exception(code)
{
    public string Code { get; } = code;
}

/// <summary>İşlem türü (ledger kaydının nedeni).</summary>
public enum WalletTransactionKind
{
    /// <summary>Sandbox sağlayıcıdan kredi yükleme (test/development).</summary>
    Topup = 0,

    /// <summary>Mağaza satın alması (bakiyeden harcama).</summary>
    Purchase = 1,

    /// <summary>Satın alma iadesi (sağlayıcı iadesi/itiraz — bakiyeye dönüş).</summary>
    Refund = 2,

    /// <summary>Bakiye düzeltmesi (operasyonel; audit ile).</summary>
    Adjustment = 3,
}

/// <summary>
/// Cüzdan işlemi (Faz 13). Değişmez kayıt: güncelleme API'si YOKTUR. Kimliği iki
/// yolla tektir: <c>Reference</c> (denetlenebilir, insan-okur) ve
/// <c>IdempotencyKey</c> (istemci/akış yeniden oynatımını tekilleştirir —
/// DB unique index güvencesi, prompts/13 Görev 2).
/// </summary>
public sealed class WalletTransaction
{
    private WalletTransaction()
    {
    }

    private static long _sequenceCounter;

    public Guid Id { get; private set; }

    /// <summary>Cüzdan kimliği.</summary>
    public Guid WalletId { get; private set; }

    /// <summary>
    /// Monoton sıra numarası (işlem listesi sıralaması için; SQLite DateTimeOffset
    /// ORDER BY desteklemez — sağlayıcıdan bağımsız sıralama anahtarı).
    /// </summary>
    public long Sequence { get; private set; }

    /// <summary>Denetlenebilir işlem referansı (tekrarsız; "tx-&lt;uuid&gt;").</summary>
    public string Reference { get; private set; } = string.Empty;

    /// <summary>Idempotency anahtarı (kullanıcı+akış başına tekrarsız; yeniden oynatım tek işlem üretir).</summary>
    public string IdempotencyKey { get; private set; } = string.Empty;

    public WalletTransactionKind Kind { get; private set; }

    /// <summary>Net tutar (işlem anlamı türe göre: Topup/Refund +, Purchase −).</summary>
    public decimal Amount { get; private set; }

    /// <summary>Bağlı mağaza siparişi (varsa).</summary>
    public Guid? OrderId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static WalletTransaction Create(
        Guid walletId,
        string reference,
        string idempotencyKey,
        WalletTransactionKind kind,
        decimal amount,
        Guid? orderId,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            throw new ArgumentException("Reference boş olamaz.", nameof(reference));
        }

        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new ArgumentException("IdempotencyKey boş olamaz.", nameof(idempotencyKey));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Tutar pozitif olmalı.");
        }

        return new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = walletId,
            Sequence = Interlocked.Increment(ref _sequenceCounter),
            Reference = reference,
            IdempotencyKey = idempotencyKey,
            Kind = kind,
            Amount = amount,
            OrderId = orderId,
            CreatedAt = now,
        };
    }
}

/// <summary>Defter satırının yönü (double-entry: her işlem bir debit + bir credit).</summary>
public enum LedgerDirection
{
    Debit = 0,
    Credit = 1,
}

/// <summary>
/// Değişmez double-entry defter satırı (prompts/13 Görev 2). Her cüzdan işlemi
/// TAM OLARAK bir debit ve bir credit satırı üretir: toplam debit = toplam credit
/// (denge denetlenebilir — kabul kriteri). Satır güncellenemez/silinemez (API yok;
/// yalnız eklenir).
/// </summary>
public sealed class LedgerEntry
{
    private LedgerEntry()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>İşlem referansı (denetim için iki satırı eşler).</summary>
    public string TransactionReference { get; private set; } = string.Empty;

    /// <summary>Hesap: "wallet:&lt;id&gt;", "system:emission", "system:sink" (para giriş/çıkış uçları).</summary>
    public string Account { get; private set; } = string.Empty;

    public LedgerDirection Direction { get; private set; }

    /// <summary>Pozitif tutar (yön Direction'da; işaret yok).</summary>
    public decimal Amount { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static LedgerEntry Create(
        string transactionReference,
        string account,
        LedgerDirection direction,
        decimal amount,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(transactionReference))
        {
            throw new ArgumentException("TransactionReference boş olamaz.", nameof(transactionReference));
        }

        if (string.IsNullOrWhiteSpace(account))
        {
            throw new ArgumentException("Account boş olamaz.", nameof(account));
        }

        if (amount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(amount), "Tutar pozitif olmalı.");
        }

        return new LedgerEntry
        {
            Id = Guid.NewGuid(),
            TransactionReference = transactionReference,
            Account = account,
            Direction = direction,
            Amount = amount,
            CreatedAt = now,
        };
    }
}
