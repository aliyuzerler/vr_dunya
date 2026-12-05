using System.Threading.Channels;
using OpenSimGateway.Application.WorldEvents;

namespace OpenSimGateway.Api.WorldEvents;

/// <summary>
/// Bounded channel tabanlı olay havuzu (Faz 04): adapter'ın yayınladığı
/// normalleştirilmiş olaylar bu havuza yazılır; WS gönderim döngüsü boşaltır.
///
/// Backpressure sözleşmesi (docs/contracts/WEBSOCKET.md): kanal doluysa EN ESKİ
/// olay düşürülür (DropOldest) — en yeni dünya durumu korunur; PublishAsync
/// ASLA bloklamaz ve bağlantı kapatıldıysa (kanal tamamlandıysa) sessizce düşer.
/// </summary>
public sealed class ChannelWorldEventSink(Channel<WorldEvent> channel) : IWorldEventSink
{
    public ValueTask PublishAsync(WorldEvent worldEvent, CancellationToken cancellationToken = default)
    {
        // TryWrite + DropOldest: tampon dolu bile olsa yazım başarılıdır (en eski
        // düşer). Kanal tamamlandıysa false döner; olay sessizce düşer — istisna yok.
        channel.Writer.TryWrite(worldEvent);
        return ValueTask.CompletedTask;
    }
}
