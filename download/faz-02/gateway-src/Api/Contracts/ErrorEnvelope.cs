using System.Text.Json.Serialization;

namespace OpenSimGateway.Api.Contracts;

/// <summary>
/// REST ve WebSocket kanallarında ortak hata zarfı.
/// Tek kaynak sözleşme: packages/contracts/schemas/v1/error.schema.json
/// (TS karşılığı: @opensim-client/contracts ErrorEnvelope).
/// JSON property adları camelCase serileştirilir (ASP.NET Core varsayılanı) ve
/// şemanın zorunlu alan adlarıyla birebir eşleşir.
/// </summary>
public sealed record ErrorEnvelope(
    [property: JsonPropertyName("schemaVersion")] int SchemaVersion,
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("correlationId")] string CorrelationId,
    [property: JsonPropertyName("occurredAt")] DateTimeOffset OccurredAt,
    [property: JsonPropertyName("details")] IReadOnlyDictionary<string, object?>? Details = null)
{
    public const int CurrentSchemaVersion = 1;

    public static ErrorEnvelope Create(
        string code,
        string message,
        string correlationId,
        IReadOnlyDictionary<string, object?>? details = null) =>
        new(CurrentSchemaVersion, code, message, correlationId, DateTimeOffset.UtcNow, details);
}
