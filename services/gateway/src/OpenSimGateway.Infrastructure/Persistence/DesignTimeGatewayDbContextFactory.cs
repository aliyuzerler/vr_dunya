using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace OpenSimGateway.Infrastructure.Persistence;

/// <summary>
/// EF Core tasarım zamanı fabrikası (dotnet ef migrations …). Bağlantı kurulmaz;
/// yalnız model + Npgsql sağlayıcısı ile migration scaffold'u için kullanılır.
/// Çalışma zamanı bağlantı dizesi Api tarafında yapılandırmadan gelir.
/// </summary>
public sealed class DesignTimeGatewayDbContextFactory : IDesignTimeDbContextFactory<GatewayDbContext>
{
    public GatewayDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<GatewayDbContext>();
        // Scaffold sırasında kullanılan sabit, uygulanmayan bağlantı dizesi.
        optionsBuilder.UseNpgsql("Host=localhost;Port=5432;Database=opensim_gateway;Username=design;Password=unused");
        return new GatewayDbContext(optionsBuilder.Options);
    }
}
