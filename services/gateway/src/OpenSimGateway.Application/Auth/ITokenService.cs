namespace OpenSimGateway.Application.Auth;

/// <summary>
/// JWT access token üretim portu (Infrastructure'da JwtTokenService ile uygulanır).
/// Ürettiği token kısa ömürlüdür (AGENTS.md §6); refresh token sistemi kullanıcı
/// hesap sistemiyle birlikte Faz 05'te gelir (prompts/02 yalnız doğrulama altyapısı ister).
/// </summary>
public interface ITokenService
{
    /// <summary>Verilen kullanıcı için imzalı access token üretir.</summary>
    string CreateAccessToken(Guid appUserId);

    /// <summary>Token'ı doğrular ve kullanıcı kimliğini döner; geçersizse null döner.</summary>
    Task<Guid?> GetAppUserIdFromToken(string accessToken);
}
