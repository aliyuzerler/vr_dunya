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

    // Not (Faz 03): GridLoginUri ve MaxConcurrentSessions "OpenSim" bölümüne taşındı
    // (OpenSimAdapter.OpenSimAdapterOptions) — grid bağlantısı adapter'ın kendi
    /// yapılandırma alanıdır; katman sınırı (Api → adapter) gereği.
}
