using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using OpenSimGateway.Api.Options;
using OpenSimGateway.OpenSimAdapter;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Options validation: DataAnnotations kuralları ve ValidateOnStart davranışı
/// (prompts/01_MONOREPO_TEMELI.md Görev 3 — options validation). Faz 03: grid
/// bağlantı ayarları "OpenSim" bölümüne taşındı (OpenSimAdapterOptions).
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

    [Fact]
    public void Gecerli_Grid_Ayarlari_Dogrulamadan_Gecer()
    {
        var options = new OpenSimAdapterOptions(); // varsayılanlar (LoginUri boş olabilir)

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.True(valid, string.Join("; ", results.Select(r => r.ErrorMessage)));
    }

    [Theory]
    [InlineData(0)]      // alt sınırın altı
    [InlineData(-5)]     // negatif
    [InlineData(10_001)] // üst sınırın üstü
    public void Gecersiz_Grid_Oturum_Siniri_Rede_Dilir(int maxGridSessions)
    {
        var options = new OpenSimAdapterOptions { MaxConcurrentGridSessions = maxGridSessions };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
        Assert.Contains(results, r => r.MemberNames.Contains(nameof(OpenSimAdapterOptions.MaxConcurrentGridSessions)));
    }

    [Theory]
    [InlineData(4)]   // alt sınırın altı
    [InlineData(61)]  // üst sınırın üstü
    public void Gecersiz_Login_Zamanasimi_Rede_Dilir(int loginTimeoutSeconds)
    {
        var options = new OpenSimAdapterOptions { LoginTimeoutSeconds = loginTimeoutSeconds };

        var results = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(
            options, new ValidationContext(options), results, validateAllProperties: true);

        Assert.False(valid);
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
        // Geçersiz OpenSim:MaxConcurrentGridSessions ile açılışta OptionsValidationException beklenir
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
            b.UseSetting("OpenSim:MaxConcurrentGridSessions", "0");
        });

        Assert.Throws<OptionsValidationException>(() => factory.CreateClient());
    }

    [Fact]
    public void Ayarlar_Yapilandirmadan_Dogru_Baglanir()
    {
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
            b.UseSetting("OpenSim:MaxConcurrentGridSessions", "7");
            b.UseSetting("OpenSim:LoginUri", "http://127.0.0.1:9000/");
            b.UseSetting("Gateway:SessionIdleTimeoutSeconds", "60");
        });
        using var _ = factory;

        var gateway = factory.Services.GetRequiredService<IOptions<GatewayOptions>>().Value;
        var openSim = factory.Services.GetRequiredService<IOptions<OpenSimAdapterOptions>>().Value;

        Assert.Equal(60, gateway.SessionIdleTimeoutSeconds);
        Assert.Equal(7, openSim.MaxConcurrentGridSessions);
        Assert.Equal("http://127.0.0.1:9000/", openSim.LoginUri);
    }
}
