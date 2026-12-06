namespace OpenSimGateway.Api.Authorization;

/// <summary>
/// RBAC politika adları (Faz 14 — prompts/14 Görev 6): uçlarda
/// <c>.RequireAuthorization(ModerationPolicies.Moderator)</c> ile kullanılır.
/// Least privilege: moderator yalnız moderasyon uçlarını açar; kullanıcı
/// verisini okuyan/yazan ayrıcalıklı uç YOKTUR (böyle uç eklenirse Admin'e bağlanır).
/// </summary>
public static class ModerationPolicies
{
    /// <summary>Moderatör uçları: vaka listesi, eylem, itiraz inceleme.</summary>
    public const string Moderator = "moderator";

    /// <summary>Admin uçları (yönetimsel; bu fazda hiçbir uç kullanmıyor — hazır).</summary>
    public const string Admin = "admin";
}
