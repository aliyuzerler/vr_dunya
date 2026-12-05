using System.Text.Json.Serialization;

namespace OpenSimGateway.Api.Contracts;

/// <summary>
/// WebSocket olay zarfı — packages/contracts/schemas/v1/event-envelope.schema.json
/// sözleşmesinin sunucu tarafı serileştirme biçimi. Alan adları (camelCase)
/// şemayla birebir eşleşir; istemci deduplication için eventId kullanır.
/// </summary>
public sealed record WsEventEnvelope(
    [property: JsonPropertyName("eventId")] string EventId,
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("sessionId")] string? SessionId,
    [property: JsonPropertyName("occurredAt")] string OccurredAt,
    [property: JsonPropertyName("payload")] object Payload)
{
    public const int CurrentSchemaVersion = 1;

    public static WsEventEnvelope Create(string type, Guid? sessionId, object payload) => new(
        Guid.NewGuid().ToString(),
        type,
        CurrentSchemaVersion,
        sessionId?.ToString(),
        DateTimeOffset.UtcNow.ToString("O"),
        payload);
}
