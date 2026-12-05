namespace OpenSimGateway.Application.Ports;

/// <summary>
/// OpenSimulator grid bağlantısının sonucu (adapter → uygulama).
/// Faz 02'de NullOpenSimSessionAdapter daima <see cref="NotAvailable"/> döner:
/// grid entegrasyonu henüz yok (Faz 03) ve sahte "bağlandı" durumu üretilmez.
/// </summary>
public enum GridConnectionOutcome
{
    /// <summary>Adapter grid bağlantısını kurdu (Faz 03'te kullanılacak).</summary>
    Connected = 0,

    /// <summary>Adapter'da grid bağlantısı yok — Faz 03'e kadar tek gerçek değer.</summary>
    NotAvailable = 1,

    /// <summary>Grid bağlantısı denemesi başarısız (geçici; yeniden denenebilir).</summary>
    TemporarilyFailed = 2,
}

/// <summary>
/// OpenSimAdapter katmanının uygulama port'u (Faz 03'te LibreMetaverse implementasyonu
/// bunu doldurur; DIP yönü: Application arayüzü tanımlar, adapter uygular).
/// </summary>
public interface IOpenSimSessionAdapter
{
    /// <summary>Oturum için grid bağlantısını başlat (aslında oturum başına background işi).</summary>
    Task<GridConnectionOutcome> BeginGridConnectionAsync(Guid sessionId, string openSimGridId, CancellationToken cancellationToken = default);
}
