namespace OpenSimGateway.Domain.Sessions;

/// <summary>
/// Oturum durum makinesi (docs/02_MIMARI.md "Gateway reconnect/teleport ayrı state
/// machine" ilkesinin oturum kısmı). Geçişler yalnız bu sınıftaki metotlarla yapılır.
/// </summary>
public enum SessionStatus
{
    /// <summary>Oturum açıldı; OpenSimulator grid bağlantısı henüz kurulmadı (Faz 03'te kurulur).</summary>
    AwaitingGrid = 0,

    /// <summary>Grid bağlantısı kuruluyor (LibreMetaverse login süreci — Faz 03).</summary>
    ConnectingGrid = 1,

    /// <summary>Grid bağlantısı aktif; istemciye olay akışı açık.</summary>
    Active = 2,

    /// <summary>Oturum kapandı (istemci ya da sunucu tarafı).</summary>
    Closed = 3,

    /// <summary>Kurtarılamayan hata; oturum kullanılamaz.</summary>
    Failed = 4,
}

/// <summary>
/// Yeniden bağlanma durumu (AGENTS.md §5: "Gateway reconnect, teleport ve
/// region-crossing olaylarını ayrı state machine olarak modelle").
/// </summary>
public enum ReconnectState
{
    /// <summary>Bağlantı sorunu yok.</summary>
    None = 0,

    /// <summary>Kopma algılandı; yeniden bağlanma bekliyor.</summary>
    Pending = 1,

    /// <summary>Yeniden bağlanma denemesi sürüyor.</summary>
    Reconnecting = 2,

    /// <summary>Yeniden bağlanma vazgeçildi.</summary>
    Aborted = 3,
}
