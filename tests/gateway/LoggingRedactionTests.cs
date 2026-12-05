using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Log redaksiyon testleri (prompts/02 kabul: "Token, password, caps URL loglanmaz"):
/// login + yetkili istek akışları çalıştırılır; yakalanan tüm log kayıtlarında
/// parola ve access token değeri aranır — bulunmamalıdır. (Caps URL Faz 02'de
/// henüz yok; Faz 03'te adapter loglarına aynı test genişletilecek.)
/// </summary>
public sealed class LoggingRedactionTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Parola_Ve_Token_Loglara_Yazilmaz()
    {
        await using var factory = new GatewayTestAppFactory();

        // 1) Başarılı ve başarısız login denemeleri (parola log dışı kalmalı)
        using (var client = factory.CreateClient())
        {
            var ok = await client.PostAsJsonAsync("/dev/login", new { username = DevAuth.Username, password = DevAuth.Password });
            Assert.True(ok.IsSuccessStatusCode);
            var bad = await client.PostAsJsonAsync("/dev/login", new { username = DevAuth.Username, password = "yanlis-parola-xyz" });
            Assert.Equal(System.Net.HttpStatusCode.Unauthorized, bad.StatusCode);
        }

        var token = await AuthTests.LoginAsync(factory);

        // 2) Yetkili istek (token başlıkta; log dışı kalmalı)
        using (var client = factory.CreateClient())
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            var response = await client.GetAsync("/api/v1/sessions");
            Assert.True(response.IsSuccessStatusCode);
        }

        // Yakalanan tüm loglarda parola ve token aranmaz
        var entries = factory.LoggerProvider.Entries;
        Assert.NotEmpty(entries);

        foreach (var entry in entries)
        {
            Assert.DoesNotContain(DevAuth.Password, entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("yanlis-parola-xyz", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain(token, entry.Message, StringComparison.Ordinal);
        }

        output.WriteLine($"Denetlenen log kaydı sayısı: {entries.Count}");
    }
}
