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

    /// <summary>
    /// Eşzamanlı LibreMetaverse agent oturumu üst sınırı (Faz 03'te kullanılacak;
    /// ağır oturum kaynakları için erken sınır — docs/02 "Gateway darboğazı" riski).
    /// </summary>
    [Range(1, 10_000)]
    public int MaxConcurrentSessions { get; init; } = 100;

    /// <summary>Boşta kalan app oturumunun kapatılma süresi (saniye).</summary>
    [Range(15, 86_400)]
    public int SessionIdleTimeoutSeconds { get; init; } = 900;

    /// <summary>
    /// OpenSimulator login URI'si. Faz 01'de boştur; gerçek değer Faz 03'te
    /// test gridi belirlenince doldurulacak (docs/decisions/OPEN_SIM_TEST_PROFILE.md — TBD).
    /// Boşken gateway yalnız iskelet uçları sunar; login akışı devre dışıdır.
    /// </summary>
    [MaxLength(256)]
    public string GridLoginUri { get; init; } = string.Empty;
}
