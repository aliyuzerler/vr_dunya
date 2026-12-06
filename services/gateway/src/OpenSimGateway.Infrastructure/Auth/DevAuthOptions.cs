using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.Infrastructure.Auth;

/// <summary>
/// Development yerel geliştirme kullanıcıları — "DevAuth:Users" bölümü.
/// YALNIZCA Development ortamında kullanılır; Api bu uç noktayı diğer ortamlarda
/// hiç eşlemez (prompts/02 Görev 3). Bu bölümde tutulan parolalar localhost geliştirme
/// değerleridir; hiçbir parola loglanmaz (LoggingRedactionTests).
/// </summary>
public sealed class DevAuthOptions
{
    public const string SectionName = "DevAuth";

    [MinLength(1)]
    public List<DevAuthUser> Users { get; init; } = [];
}

/// <summary>Tek geliştirici kullanıcısı (ad + parola + sabit AppUserId + opsiyonel bağlı OpenSim hesabı).</summary>
public sealed class DevAuthUser
{
    [Required(AllowEmptyStrings = false)]
    [MaxLength(64)]
    public string Username { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [MaxLength(128)]
    public string Password { get; init; } = string.Empty;

    /// <summary>Geliştiricinin sabit kullanıcı kimliği (tutulur; oturumlar bu ID ile sahiplenilir).</summary>
    public Guid AppUserId { get; init; } = Guid.NewGuid();

    /// <summary>
    /// RBAC rolü (Faz 14 — prompts/14 Görev 6): "user" (varsayılan) | "moderator" | "admin".
    /// Token'a "app_role" claim'i olarak taşınır; moderator uçları authorization
    /// policy ile kapatılır (least privilege).
    /// </summary>
    [RegularExpression("^(user|moderator|admin)$")]
    public string Role { get; init; } = "user";

    /// <summary>
    /// Kullanıcının bağlı yerel OpenSim hesabı (Faz 03; opsiyonel — yoksa oturum
    /// AwaitingGrid'te kalır). Parola yalnız Development yapılandırmasında yaşar.
    /// </summary>
    public DevOpenSimAccount? OpenSim { get; init; }
}

/// <summary>Yerel geliştirme grid'ine bağlı test avatarı kimlik bilgileri.</summary>
public sealed class DevOpenSimAccount
{
    [Required(AllowEmptyStrings = false)]
    [MaxLength(64)]
    public string FirstName { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [MaxLength(64)]
    public string LastName { get; init; } = string.Empty;

    [Required(AllowEmptyStrings = false)]
    [MaxLength(128)]
    public string Password { get; init; } = string.Empty;
}
