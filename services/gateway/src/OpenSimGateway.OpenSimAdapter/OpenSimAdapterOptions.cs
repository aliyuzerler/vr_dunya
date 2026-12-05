using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// LibreMetaverse grid bağlantı ayarları — "OpenSim" yapılandırma bölümü
/// (AGENTS.md §5: "Capabilities adreslerini hardcode etme" — login URI ortamdan gelir).
/// </summary>
public sealed class OpenSimAdapterOptions
{
    public const string SectionName = "OpenSim";

    /// <summary>
    /// OpenSimulator login URI'si (ör. yerel standalone: http://127.0.0.1:9000/).
    /// Boşken grid bağlantısı kurulamaz; adapter dürüstçe NotAvailable döner
    /// (OPEN_SIM_TEST_PROFILE.md — değer uydurulmaz).
    /// </summary>
    [MaxLength(256)]
    public string LoginUri { get; init; } = string.Empty;

    /// <summary>Bağlanılacak tek varsayılan grid kimliği (Faz 03 kısıtı: tek grid; kayıt defteri Faz 04+).</summary>
    [MaxLength(128)]
    public string DefaultGridId { get; init; } = "default";

    /// <summary>Grid login denemesi üst sınırı (saniye; WS handshake bu süre içinde bloklanır — Faz 03 kısıtı, Faz 04'te olay bazlı olur).</summary>
    [Range(5, 60)]
    public int LoginTimeoutSeconds { get; init; } = 15;

    /// <summary>Eşzamanlı LibreMetaverse agent oturumu üst sınırı (docs/02 "Gateway darboğazı" riski R9; eski Gateway:MaxConcurrentSessions buraya taşındı).</summary>
    [Range(1, 10_000)]
    public int MaxConcurrentGridSessions { get; init; } = 100;

    /// <summary>Viewer kanal adısı (login isteğinde grid'e bildirilir).</summary>
    [MaxLength(64)]
    public string Channel { get; init; } = "OpenSimGateway";

    /// <summary>Viewer sürüm adı (login isteğinde grid'e bildirilir).</summary>
    [MaxLength(32)]
    public string Version { get; init; } = "0.3.0";
}
