namespace OpenSimGateway.Domain.Store;

/// <summary>Mağaza ürünü türleri (prompts/13 Görev 5).</summary>
public enum ProductKind
{
    /// <summary>Avatar kozmetiği (giysi/görünüm kombinasyonu parçası).</summary>
    AvatarCosmetic = 0,

    /// <summary>Aksesuar (şapka, saç vb. görünüm eki).</summary>
    Accessory = 1,

    /// <summary>Animasyon yetkisi (izinli animasyon kataloğu girişi).</summary>
    AnimationEntitlement = 2,

    /// <summary>Oda/mekân dekorasyonu (yerel sahne öğesi).</summary>
    RoomDecoration = 3,
}

/// <summary>
/// Mağaza ürünü (Faz 13). Fiyat YALNIZ sunucuda doğrulanır (prompts/13 Görev 3):
/// istemciden fiyat hiçbir uçta kabul edilmez. OpenSim grid'e asset upload
/// yapılmaz (Görev 5): ürün sahipliği app-level yetkidir (entitlement);
/// grid envanterine kontrollü eşleme sonraki ürün kararıdır.
/// </summary>
public sealed class Product
{
    private Product()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Ürün kodu (tekrarsız; satın alma isteği SKU ile yapılır — fiyat istemciden ALINMAZ).</summary>
    public string Sku { get; private set; } = string.Empty;

    public ProductKind Kind { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public string Description { get; private set; } = string.Empty;

    /// <summary>Fiyat (uygulama kredisi; > 0).</summary>
    public decimal Price { get; private set; }

    public string Currency { get; private set; } = "APP";

    /// <summary>Katalogda satışta mı (etkisizleştirilen ürün satınamaz; sahiplik kalır).</summary>
    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static Product Create(
        string sku,
        ProductKind kind,
        string name,
        string description,
        decimal price,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(sku))
        {
            throw new ArgumentException("Sku boş olamaz.", nameof(sku));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Name boş olamaz.", nameof(name));
        }

        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Fiyat pozitif olmalı.");
        }

        return new Product
        {
            Id = Guid.NewGuid(),
            Sku = sku.Trim(),
            Kind = kind,
            Name = name,
            Description = description ?? string.Empty,
            Price = price,
            Currency = "APP",
            IsActive = true,
            CreatedAt = now,
        };
    }
}

/// <summary>Sipariş durumu (prompts/13 Görev 8: refund/revoke senaryoları).</summary>
public enum OrderStatus
{
    /// <summary>Oluşturuldu; tamamlanmadı (kullanıcıya görünmez ara durum).</summary>
    Pending = 0,

    /// <summary>Ödendi (bakiyeden düşüldü) + yetki verildi.</summary>
    Completed = 1,

    /// <summary>Başarısız (bakiye yetersiz vb.).</summary>
    Failed = 2,

    /// <summary>Iade edildi (sağlayıcı iadesi/itiraz): bakiyeye döndü + yetki alındı.</summary>
    Refunded = 3,

    /// <summary>Yetkisi geri alındı (ihlal; bakiye iadesi YOK).</summary>
    Revoked = 4,
}

/// <summary>
/// Satın alma siparişi. Fiyat anlık olarak dondurulur (Price anlık katalog fiyatı);
/// istemciden fiyat ALINMAZ (client tampering reddi — Görev 3).
/// </summary>
public sealed class Order
{
    private Order()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppUserId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Dondurulmuş anlık fiyat (satın alma anındaki katalog fiyatı).</summary>
    public decimal Price { get; private set; }

    public OrderStatus Status { get; private set; }

    /// <summary>Idempotency: (kullanıcı, anahtar) tekil — aynı anahtar yeniden oynatılırsa aynı sipariş döner.</summary>
    public string IdempotencyKey { get; private set; } = string.Empty;

    /// <summary>Sağlayıcı işlem/receipt kimliği (sandbox sağlayıcı; gerçek sağlayıcı entegre DEĞİL).</summary>
    public string? ProviderReference { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static Order Create(
        Guid appUserId,
        Guid productId,
        decimal price,
        string idempotencyKey,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
        {
            throw new ArgumentException("IdempotencyKey boş olamaz.", nameof(idempotencyKey));
        }

        if (price <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(price), "Fiyat pozitif olmalı.");
        }

        return new Order
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            ProductId = productId,
            Price = price,
            Status = OrderStatus.Pending,
            IdempotencyKey = idempotencyKey,
            CreatedAt = now,
        };
    }

    public void MarkCompleted(string? providerReference, DateTimeOffset now)
    {
        if (Status != OrderStatus.Pending)
        {
            return; // idempotent: tamamlanmış sipariş yeniden tamamlanmaz
        }

        Status = OrderStatus.Completed;
        ProviderReference = providerReference;
        CompletedAt = now;
    }

    public void MarkFailed(DateTimeOffset now)
    {
        if (Status != OrderStatus.Pending)
        {
            return;
        }

        Status = OrderStatus.Failed;
        CompletedAt = now;
    }

    /// <summary>Iade: bakiyeye döner + yetki alınır (prompts/13 Görev 8).</summary>
    public void MarkRefunded(DateTimeOffset now)
    {
        if (Status != OrderStatus.Completed)
        {
            return; // yalnız tamamlanmış sipariş iade edilir
        }

        Status = OrderStatus.Refunded;
        CompletedAt = now;
    }

    /// <summary>Yetki geri alma (ihlal): bakiye iadesi YOK (Refund'dan ayrılır).</summary>
    public void MarkRevoked(DateTimeOffset now)
    {
        if (Status != OrderStatus.Completed)
        {
            return;
        }

        Status = OrderStatus.Revoked;
        CompletedAt = now;
    }
}

/// <summary>
/// Ürün sahipliği (yetki): kullanıcı+ürün tekil (bir ürün bir kez sahip olunur;
/// satın alma idempotent). Kaldırma (revoke/refund) kaydı yok etmez —
/// RevokedAt damgası taşır (denetlenebilirlik).
/// </summary>
public sealed class Entitlement
{
    private Entitlement()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppUserId { get; private set; }

    public Guid ProductId { get; private set; }

    /// <summary>Yetki kaynağı: "purchase" (satın alma) / "grant" (operasyonel).</summary>
    public string Source { get; private set; } = "purchase";

    public DateTimeOffset GrantedAt { get; private set; }

    /// <summary>Yetki ne zaman alındı (null = aktif).</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    public static Entitlement Grant(Guid appUserId, Guid productId, string source, DateTimeOffset now)
    {
        return new Entitlement
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            ProductId = productId,
            Source = source,
            GrantedAt = now,
        };
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is not null)
        {
            return; // idempotent
        }

        RevokedAt = now;
    }

    public void Reactivate(DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            return;
        }

        RevokedAt = null; // yeniden satın alma: aynı yetki kaydı yeniden aktifleşir
    }
}
