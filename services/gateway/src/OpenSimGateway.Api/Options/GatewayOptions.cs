using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.Api.Options;

/// <summary>
/// Gateway davranış ayarları — "Gateway" yapılandırma bölümünden bağlanır.
/// Doğrulama DataAnnotations ile yapılır ve <c>ValidateOnStart</c> ile açılışta zorlanır;
/// hatalı yapılandırma uygulamanın başlamasını engeller (prompts/01 Görev 3: options validation).
/// </summary>
public sealed class GatewayOptions
{
    public const string SectionName = "Gateway";

    /// <summary>API kimliği; / kök yanıtında ve loglarda kullanılır.</summary>
    [Required(AllowEmptyStrings = false)]
    [MaxLength(64)]
    public string ApiName { get; init; } = "OpenSimGateway";

    /// <summary>Boşta kalan app oturumunun kapatılma süresi (saniye).</summary>
    [Range(15, 86_400)]
    public int SessionIdleTimeoutSeconds { get; init; } = 900;

    /// <summary>
    /// WS koptuktan sonra oturumun resume edilebilir olduğu bağış süresi (saniye,
    /// Faz 12 — prompts/12 Görev 5). Bu süre içinde aynı sessionId ile dönülürse
    /// grid bağlantısı yeniden kullanılır (resume); dolarsa grid logout'u yapılır
    /// ve istemciye yeni login (re-login) akışı gerekir. 0 = resume kapalı.
    /// </summary>
    [Range(0, 3_600)]
    public int ReconnectGraceSeconds { get; init; } = 45;

    // Not (Faz 03): GridLoginUri ve MaxConcurrentSessions "OpenSim" bölümüne taşındı
    // (OpenSimAdapter.OpenSimAdapterOptions) — grid bağlantısı adapter'ın kendi
    /// yapılandırma alanıdır; katman sınırı (Api → adapter) gereği.
}
