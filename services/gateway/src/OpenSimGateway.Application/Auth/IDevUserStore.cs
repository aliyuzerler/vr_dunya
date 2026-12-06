namespace OpenSimGateway.Application.Auth;

/// <summary>
/// Development ortamına özgü yerel geliştirme kimlik doğrulaması (prompts/02 Görev 3:
/// "gerçek kullanıcı kayıt sistemi yoksa local dev auth yalnız Development'ta olsun").
/// Üretimde kaydedilmez; Api bu portu yalnız Development'ta sorgular.
/// </summary>
public interface IDevUserStore
{
    /// <summary>Kimlik bilgilerini doğrular; geçerliyse o kullanıcının sabit AppUserId'sini döner.</summary>
    Guid? VerifyCredentials(string username, string password);

    /// <summary>
    /// Kullanıcının RBAC rolü (Faz 14): "user" | "moderator" | "admin" (bilinmeyen → "user").
    /// </summary>
    string GetRole(Guid appUserId);
}
