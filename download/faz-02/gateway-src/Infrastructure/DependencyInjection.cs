using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenSimGateway.Application.Auth;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Infrastructure.Auth;
using OpenSimGateway.Infrastructure.Persistence;
using OpenSimGateway.Infrastructure.Repositories;

namespace OpenSimGateway.Infrastructure;

/// <summary>
/// Infrastructure katmanının DI kaydı. Api bu metotla EF Core/PostgreSQL,
/// repository'leri ve kimlik servislerini alır.
/// </summary>
public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // PostgreSQL (EF Core 10 + Npgsql). Bağlantı dizesi: ConnectionStrings:Gateway
        services.AddDbContext<GatewayDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Gateway")));

        services.AddScoped<ISessionRepository, SessionRepository>();

        // JWT — ayarlar "Auth" bölümünden; doğrulama/lifetime kuralları AuthOptions içinde.
        services.AddOptions<AuthOptions>()
            .BindConfiguration(AuthOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddScoped<ITokenService, JwtTokenService>();

        // Not: DevAuthOptions + ConfigDevUserStore kaydı YAPILMAZ; bu kayıt
        // Program.cs tarafından yalnız Development ortamında yapılır (prod'da
        // dev auth hiç çözülemez).

        return services;
    }
}
