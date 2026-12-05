using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Kimlik doğrulama testleri (prompts/02 "Testler": Auth middleware unit/integration):
/// dev login, JWT korumalı uçlar, geçersiz token, üretim koruması.
/// </summary>
public sealed class AuthTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Dev_Login_Gecerli_Kimlikle_Access_Token_Uretir()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/dev/login", new { username = DevAuth.Username, password = DevAuth.Password });
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Bearer", body.GetProperty("tokenType").GetString());
        var token = body.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(token));
        Assert.Contains(".", token); // JWT üç parçalıdır
    }

    [Fact]
    public async Task Dev_Login_Gecersiz_Kimlikle_401_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/dev/login", new { username = DevAuth.Username, password = "yanlis-parola" });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_Olmadan_Korumali_Uc_401_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var rest = await client.GetAsync("/api/v1/sessions");
        var ws = await client.GetAsync("/ws");

        Assert.Equal(HttpStatusCode.Unauthorized, rest.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, ws.StatusCode);
        Assert.Contains("Bearer", rest.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Gecersiz_Token_Korumali_Uc_401_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "eyJhbGciOiJIUzI1NiJ9.budigercek.birdegil");

        var response = await client.GetAsync("/api/v1/sessions");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Gecerli_Token_ile_Oturum_Listesi_Erisilir()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await LoginAsync(factory);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var response = await client.GetAsync("/api/v1/sessions");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(0, body.GetProperty("count").GetInt32()); // henüz oturum yok
    }

    [Fact]
    public async Task Uretimde_Varsayilan_Anahtar_Ile_Baslamaz()
    {
        // Kabul: "Gateway prod ortamında Development auth kullanamaz" — üretimde
        // gerçek imza anahtarı yoksa açılış reddedilmelidir.
        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Production");
            // Auth:SigningKey verilmiyor → varsayılan dev anahtarı → reddedilmeli
        });

        var ex = Record.Exception(() => factory.CreateClient());
        Assert.NotNull(ex);
        Assert.Contains("imza anahtarı", ex.Message, StringComparison.OrdinalIgnoreCase);
        output.WriteLine($"Üretim açılışı beklendiği gibi reddedildi: {ex.GetType().Name}");
    }

    internal static async Task<string> LoginAsync(WebApplicationFactory<Program> factory, string username = DevAuth.Username, string password = DevAuth.Password)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/dev/login", new { username, password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }
}
