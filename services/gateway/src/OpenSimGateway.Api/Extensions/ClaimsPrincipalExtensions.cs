using System.Security.Claims;

namespace OpenSimGateway.Api.Extensions;

/// <summary>Kimlik taleplerinden gateway kullanıcı kimliğini çözer.</summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>JWT içindeki app_user_id claim'ini Guid olarak döner; yoksa/geçersizse null.</summary>
    public static Guid? GetAppUserId(this ClaimsPrincipal principal)
    {
        var claim = principal.FindFirst("app_user_id") ?? principal.FindFirst(ClaimTypes.NameIdentifier);
        return Guid.TryParse(claim?.Value, out var id) ? id : null;
    }

    /// <summary>
    /// RBAC rolü (Faz 14): "app_role" claim'i (user/moderator/admin); yoksa "user".
    /// </summary>
    public static string GetAppRole(this ClaimsPrincipal principal) =>
        principal.FindFirst("app_role")?.Value is "moderator" or "admin" or "user"
            ? principal.FindFirst("app_role")!.Value
            : "user";
}
