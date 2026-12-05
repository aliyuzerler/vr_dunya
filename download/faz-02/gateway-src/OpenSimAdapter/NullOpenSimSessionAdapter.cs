using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Ports;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// AÇIKÇA ETİKETLENMİŞ TEST/BEKLEME ADAPTÖRÜ (mock DEĞİL, gerçek durum bildirimi):
/// OpenSimulator grid bağlantısı henüz mevcut değil (Faz 03'te LibreMetaverse
/// implementasyonu bu arayüze eklenecek). Bu adaptör hiçbir zaman "bağlandı"
/// bildirmez — sahte başarı üretmez; <see cref="GridConnectionOutcome.NotAvailable"/>
/// döner ve oturum bekleme durumunda kalır (AGENTS.md §9 mock etiketleme kuralı).
/// </summary>
public sealed class NullOpenSimSessionAdapter(ILogger<NullOpenSimSessionAdapter> logger) : IOpenSimSessionAdapter
{
    public Task<GridConnectionOutcome> BeginGridConnectionAsync(Guid sessionId, string openSimGridId, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Grid bağlantısı talebi alındı ancak adapter henüz yok (Faz 03): SessionId: {SessionId} | Grid: {GridId}",
            sessionId, openSimGridId);
        return Task.FromResult(GridConnectionOutcome.NotAvailable);
    }
}
