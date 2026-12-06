using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Hosting;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Liveness/readiness testleri (prompts/02 Görev 2): /health süreci ayakta olduğu
/// sürece 200 döner (DB'siz bile); /health/ready DB erişimi olmadan 503 döner.
/// Sandbox'ta PostgreSQL yoktur — 503 beklenen DOĞRU davranıştır. Gerçek DB'li
/// hazır olma testi TEST_DATABASE_URL tanımlıyken MigrationTests içinde çalışır.
/// </summary>
public sealed class HealthTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Liveness_DB_Olmadan_Bile_Sagliklidir()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(), ignoreCase: true);
    }

    [Fact]
    public async Task Readiness_DB_Erisimi_Yoksa_Unhealthy_Doner()
    {
        // SQLite kapatılır: readiness gerçekten erişilemeyen DB'ye karşı sınanır
        // (SQLite dosyası her zaman erişilebilir olurdu — test boşa düşerdi).
        await using var factory = new GatewayTestAppFactory { UseSqliteDatabase = false };
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("Unhealthy", body);
        output.WriteLine($"Readiness gövdesi: {body}");
    }

    [Fact]
    public async Task Readiness_DB_Erisimi_Varsa_Sagliklidir()
    {
        // Sandbox'ta PostgreSQL yok: TEST_DATABASE_URL verilmişse gerçek denetim yapılır.
        // CI'da postgres service bu değişkeni sağlar (bkz. .github/workflows/ci.yml).
        var dbUrl = Environment.GetEnvironmentVariable("TEST_DATABASE_URL");
        if (string.IsNullOrWhiteSpace(dbUrl))
        {
            output.WriteLine("SKIP: TEST_DATABASE_URL tanımsız — gerçek DB readiness testi atlandı (sandbox'ta Postgres yok).");
            return;
        }

        var factory = new GatewayTestAppFactory().WithWebHostBuilder(b =>
        {
            b.UseSetting("ConnectionStrings:Gateway", dbUrl);
            b.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
        });
        await using var _ = factory;
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Healthy", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }
}
