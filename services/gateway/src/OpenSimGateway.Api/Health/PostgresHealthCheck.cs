using Microsoft.Extensions.Diagnostics.HealthChecks;
using OpenSimGateway.Infrastructure.Persistence;

namespace OpenSimGateway.Api.Health;

/// <summary>
/// Readiness kontrolü: PostgreSQL erişilebilir mi? Liveness (/health) bu
/// kontrolden etkilenmez — servis ayağa kalkar ama hazır olmadığını bildirir.
/// DB'ye erişilemiyorsa Unhealthy döner (test ortamında DB olmadığında
/// beklenen davranış: /health/ready → 503).
/// </summary>
public sealed class PostgresHealthCheck(GatewayDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await db.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("PostgreSQL erişilebilir.")
                : HealthCheckResult.Unhealthy("PostgreSQL'e bağlanılamıyor.");
        }
        catch (Exception ex)
        {
            // Hata ayrıntısı (bağlantı dizesi içerebilir) dışarı sızmaz.
            return HealthCheckResult.Unhealthy($"PostgreSQL durumu sorgulanamadı: {ex.GetType().Name}");
        }
    }
}
