using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.Infrastructure.Assets;

/// <summary>
/// Asset hattı ayarları ("Assets" bölümü). SigningKey ÜRETİMDE zorunludur;
/// Development'ta appsettings.Development.json'daki yalnız-geliştirme değeri
/// kullanılır (repo'daki DevAuth yerel parola precedansıyla aynı kapsam —
/// gerçek ortam gizli anahtarı DEĞİLDİR).
/// </summary>
public sealed class AssetOptions
{
    public const string SectionName = "Assets";

    /// <summary>İmzalı URL geçerlilik süresi (saniye) — PHASE-07 §6: kısa ömürlü.</summary>
    [Range(5, 600)]
    public int SignedUrlTtlSeconds { get; init; } = 60;

    /// <summary>GLB gövde üst sınırı (bayt) — PHASE-07 §6: ≤ 2 MB.</summary>
    [Range(1024, 8_388_608)]
    public long MaxGlbBytes { get; init; } = 2 * 1024 * 1024;

    /// <summary>Disk cache TTL (dakika) — dosya yazım zamanına göre.</summary>
    [Range(1, 1440)]
    public int CacheTtlMinutes { get; init; } = 15;

    /// <summary>İçerik kaynağına (grid) tek asset talebi için zaman aşımı (saniye).</summary>
    [Range(2, 120)]
    public int RequestTimeoutSeconds { get; init; } = 10;

    /// <summary>HMAC-SHA256 imza anahtarı (üretimde ortam değişkeni; boşsa uçlar 503).</summary>
    public string? SigningKey { get; init; }

    /// <summary>Disk cache dizini; null ise işletim sistemi geçici dizini kullanılır.</summary>
    public string? CacheDirectory { get; init; }

    /// <summary>İmza yapılandırılmış mı? (yoksa asset uçları dürüstçe 503 döner).</summary>
    public bool IsSigningConfigured => !string.IsNullOrWhiteSpace(SigningKey);
}
