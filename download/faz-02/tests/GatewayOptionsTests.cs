using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenSimGateway.Api.Options;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Options validation: DataAnnotations kuralları ve ValidateOnStart davranışı
/// (prompts/01_MONOREPO_TEMELI.md Görev 3 — options validation).
/// </summary>
public sealed class GatewayOptionsTests
{
    [Fact]
    public void Gecerli_Ayarlar_Dogrulamadan_Gecer()
    {
        var options = new GatewayOptions(); // appsettings.json varsayılanları

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.True(valid, string.Join("; ", results.Select(r => r.ErrorMessage)));
    }

    [Theory]
    [InlineData(0)]      // alt sınırın altı
    [InlineData(-5)]     // negatif
    [InlineData(100_001)] // üst sınırın üstü
    public void Gecersiz_Oturum_Siniri_Rede_Dilir(int maxSessions)
    {
        var options = new GatewayOptions { MaxConcurrentSessions = maxSessions };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(GatewayOptions.MaxConcurrentSessions)));
    }

    [Fact]
    public void Bos_Api_Adi_Rede_Dilir()
    {
        var options = new GatewayOptions { ApiName = "" };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
    }

    [Fact]
    public void Hatali_Yapilandirma_Uygulamayi_Baslatmayi_Engelle_Dir()
    {
        // Geçersiz Gateway__MaxConcurrentSessions ile açılışta OptionsValidationException beklenir
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
            b.UseSetting("Gateway:MaxConcurrentSessions", "0");
        });

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Fact]
    public void Ayarlar_Yapilandirmadan_Dogru_Baglanir()
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
            b.UseSetting("Gateway:MaxConcurrentSessions", "7");
            b.UseSetting("Gateway:SessionIdleTimeoutSeconds", "60");
        });
        using var _ = factory;

        var options = factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value;

        Assert.Equal(7, options.MaxConcurrentSessions);
        Assert.Equal(60, options.SessionIdleTimeoutSeconds);
    }
}
