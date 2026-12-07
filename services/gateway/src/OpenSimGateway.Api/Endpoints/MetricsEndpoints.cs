using OpenSimGateway.Application.Observability;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// Gözlemlenebilirlik uçları (Faz 15 — prompts/15 Görev 7): Prometheus metin
/// formatında metrik çıkışı. Sayaçlar yalnız sayı ve sözleşmeli kod adları
/// içerir (PII yok) — scrape anonim erişebilir; ayrıntı: docs/release/OBSERVABILITY.md.
/// </summary>
public static class MetricsEndpoints
{
    public static IEndpointRouteBuilder MapMetricsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/metrics", (OpenSimGateway.OpenSimAdapter.LibreMetaverseSessionAdapter sessions) =>
        {
            var body = GatewayMetrics.RenderPrometheus(sessions.ActiveSessionCount);
            return Results.Text(body, "text/plain; version=0.0.4; charset=utf-8");
        });

        return app;
    }
}
