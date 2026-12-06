namespace OpenSimGateway.Application.Assets;

/// <summary>Asset içerik kaynağının sonucu (sahte başarı üretilmez — AGENTS.md §9).</summary>
public enum AssetFetchStatus
{
    /// <summary>GLB içeriği üretildi/bulundu.</summary>
    Found = 0,

    /// <summary>Varlık kimliğine karşılık içerik yok (404).</summary>
    NotFound = 1,

    /// <summary>İçenek boyut sınırı aşıyor (413).</summary>
    TooLarge = 2,

    /// <summary>Bu sürümde desteklenmeyen varlık türü (422).</summary>
    Unsupported = 3,
}

/// <summary>Tek bir asset talebinin sonucu.</summary>
public sealed record AssetFetchResult(
    AssetFetchStatus Status,
    byte[]? Content,
    long? DeclaredSizeBytes)
{
    public static AssetFetchResult Found(byte[] content) => new(AssetFetchStatus.Found, content, content.LongLength);

    public static AssetFetchResult NotFound() => new(AssetFetchStatus.NotFound, null, null);

    public static AssetFetchResult TooLarge(long declaredSizeBytes) =>
        new(AssetFetchStatus.TooLarge, null, declaredSizeBytes);

    public static AssetFetchResult Unsupported() => new(AssetFetchStatus.Unsupported, null, null);
}

/// <summary>
/// GLB varlık içerik kaynağı (Faz 08 asset hattı). Üretim: LibreMetaverse
/// MeshFoundry → GltfExporter (Faz 00/06 kanıtlı hattın adapter'a taşınması).
/// sessionId, kaynağın hangi canlı grid oturumunun region'ında arama yapacağını
/// belirler (imzalı URL sessionId+assetId'ye bağlıdır); boyut sınırını kaynak
/// da uygulamak zorundadır (double-check).
/// </summary>
public interface IAssetContentSource
{
    Task<AssetFetchResult> GetGlbAsync(Guid sessionId, Guid assetId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Kısa ömürlü asset URL imzası (PHASE-07 §6 tasarımı): HMAC-SHA256(assetId + sessionId + exp).
/// İmza yalnız geçerlilik süresi boyunca, yalnız o assetId+sessionId çifti için geçerlidir.
/// </summary>
public interface IAssetSigner
{
    /// <summary>Verilen varlık/oturum/süre çifti için imza üretir (hex).</summary>
    string Sign(Guid sessionId, Guid assetId, long expiresAtUnixSeconds);

    /// <summary>İmzayı sabit zaman karşılaştırmasıyla doğrular.</summary>
    bool Validate(Guid sessionId, Guid assetId, long expiresAtUnixSeconds, string signature);
}

/// <summary>Disk tabanlı GLB önbelleği (assetId başına tek dosya, TTL'li).</summary>
public interface IAssetCache
{
    bool TryGet(Guid assetId, out byte[] content);

    void Put(Guid assetId, byte[] content);
}
