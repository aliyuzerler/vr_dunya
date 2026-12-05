using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.Infrastructure.Auth;

/// <summary>
/// JWT ayarları — "Auth" yapılandırma bölümü. Api (JwtBearer) ve Infrastructure
/// (token üretimi) aynı ayarları kullanır; bu yüzden Infrastructure'da tanımlıdır
/// (Api → Infrastructure referans yönü).
/// </summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    [Required(AllowEmptyStrings = false)]
    [MaxLength(128)]
    public string Issuer { get; init; } = "opensim-gateway";

    [Required(AllowEmptyStrings = false)]
    [MaxLength(128)]
    public string Audience { get; init; } = "opensim-mobile";

    /// <summary>
    /// HS256 imza anahtarı. Üretimde zorunludur: Development dışında boşsa uygulama
    /// açılışta reddedilir (bkz. Program.cs IValidatableObject denetimi —
    /// "Gateway prod ortamında Development auth kullanamaz" kabulü).
    /// Minimum 32 bayt (256 bit) — HS256 güvenlik gereği.
    /// </summary>
    [MinLength(32)]
    public string SigningKey { get; init; } = new string('d', 64); // yalnız Development varsayılanı

    /// <summary>Access token ömrü (dakika) — kısa ömür ilkesi (AGENTS.md §6).</summary>
    [Range(1, 240)]
    public int AccessTokenLifetimeMinutes { get; init; } = 15;

    /// <summary>Doğrulamada izinlenen saat sapması (dakika).</summary>
    [Range(0, 5)]
    public int ClockSkewMinutes { get; init; } = 1;

    /// <summary>
    /// Üretim kuralı: Development dışında varsayılan geliştirme anahtarı kabul edilmez.
    /// </summary>
    public bool IsUsingDefaultSigningKey() => SigningKey == new string('d', 64);
}
