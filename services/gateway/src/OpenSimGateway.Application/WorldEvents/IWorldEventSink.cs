namespace OpenSimGateway.Application.WorldEvents;

/// <summary>
/// Adapter'ın normalleştirilmiş olayları oturumun WS bağlantısına aktardığı çıkış
/// portu (Faz 04). Uygulama (Api katmanı) bunu bounded channel ile uygular;
/// adapter yalnızca bu arayüzü bilir (DIP; WS/socket ayrıntısından habersizdir).
/// Yayınlama bağlantı koptuysa sessizce düşer (backpressure: en yeni olay korunur).
/// </summary>
public interface IWorldEventSink
{
    /// <summary>Normalleştirilmiş olayı oturum akışına yayınla (kaybetme garantisi yoktur: backpressure'da en eski düşürülür).</summary>
    ValueTask PublishAsync(WorldEvent worldEvent, CancellationToken cancellationToken = default);
}
