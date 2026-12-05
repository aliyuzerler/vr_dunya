using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Gateway iskeletinin uçtan uca testleri: health endpoint, correlation ID ve
/// global exception handler'ın hata zarfı sözleşmesi (packages/contracts
/// schemas/v1/error.schema.json) ile uyumu.
/// </summary>
public sealed class GatewaySkeletonTests
{
    /// <summary>
    /// Test imza anahtarı: Development dışı ortamlarda Program.cs gerçek anahtar ister
    /// ("Gateway prod ortamında Development auth kullanamaz" kabulü). Production fabrikaları
    /// bu değeri yapılandırmaya koyar.
    /// </summary>
    internal const string TestSigningKey = "test-signing-key-0123456789abcdef0123456789abcdef0123456789abcdef";

    internal static WebApplicationFactory<Program> CreateFactory(string environment = "Development") =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting(WebHostDefaults.EnvironmentKey, environment);
            if (environment != "Development")
            {
                b.UseSetting("Auth:SigningKey", TestSigningKey);
            }
        });

    [Fact]
    public async Task Health_Endpoint_Saglikli_Yanit_Doner()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Equal("Healthy", body, ignoreCase: true);
    }

    [Fact]
    public async Task Kok_Endpoint_Api_Adini_Doner()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("OpenSimGateway", body.GetProperty("name").GetString());
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal(1, body.GetProperty("schemaVersion").GetInt32());
    }

    [Fact]
    public async Task Istek_Correlation_Id_Yanit_Basligina_Eklenir()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        var header = Assert.Single(response.Headers.GetValues("X-Correlation-ID"));
        Assert.False(string.IsNullOrWhiteSpace(header));
    }

    [Fact]
    public async Task Istemci_Correlation_Id_Yeniden_Kullanilir()
    {
        await using var factory = CreateFactory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Correlation-ID", "test-123");

        var response = await client.GetAsync("/");

        Assert.Equal("test-123", Assert.Single(response.Headers.GetValues("X-Correlation-ID")));
    }

    [Fact]
    public async Task Islenmeyen_Ozel_Durum_Hata_Zarfi_Sozlesmesiyle_Yanit_Verir()
    {
        // /dev/error yalnız Development ortamında eşlenir
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/dev/error");
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        // Sözleşme: packages/contracts/schemas/v1/error.schema.json
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        Assert.True(body.TryGetProperty("schemaVersion", out var schemaVersion));
        Assert.Equal(JsonValueKind.Number, schemaVersion.ValueKind);
        Assert.Equal(1, schemaVersion.GetInt32());

        Assert.True(body.TryGetProperty("code", out var code));
        Assert.Equal("INTERNAL_ERROR", code.GetString());

        Assert.True(body.TryGetProperty("message", out var message));
        Assert.False(string.IsNullOrWhiteSpace(message.GetString()));

        Assert.True(body.TryGetProperty("correlationId", out var correlationId));
        Assert.False(string.IsNullOrWhiteSpace(correlationId.GetString()));
        // correlationId, yanıt başlığındaki değerle aynı olmalı
        Assert.Equal(
            Assert.Single(response.Headers.GetValues("X-Correlation-ID")),
            correlationId.GetString());

        Assert.True(body.TryGetProperty("occurredAt", out var occurredAt));
        Assert.True(DateTimeOffset.TryParse(occurredAt.GetString(), out _), $"ISO 8601 olmalı: {occurredAt.GetString()}");

        // İstisna ayrıntısı dışarı sızmamalı
        var raw = await (await factory.CreateClient().GetAsync("/dev/error")).Content.ReadAsStringAsync();
        Assert.DoesNotContain("InvalidOperationException", raw);
    }

    [Fact]
    public async Task Uretim_Ortaminda_Dev_Uclari_Erisilemez_Dir()
    {
        await using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();

        var devError = await client.GetAsync("/dev/error");
        var devLogin = await client.PostAsJsonAsync("/dev/login", new { username = "devuser", password = "dev-local-pass" });

        Assert.Equal(HttpStatusCode.NotFound, devError.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, devLogin.StatusCode);
    }
}
