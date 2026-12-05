using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Rate limit testleri (prompts/02 Görev 7 + "Testler": Rate limit test):
/// "auth" politikası IP başına 5 istek/dk — 6. istek 429 + RATE_LIMITED zarfı;
/// "api" politikası kullanıcı başına 100/dk — 101. istek 429.
/// </summary>
public sealed class RateLimitTests
{
    [Fact]
    public async Task Dev_Login_Limit_Astiktan_Sonra_429_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        HttpStatusCode last = HttpStatusCode.OK;
        for (var i = 1; i <= 6; i++)
        {
            using var response = await client.PostAsJsonAsync("/dev/login", new { username = DevAuth.Username, password = DevAuth.Password });
            last = response.StatusCode;
            if (i == 6)
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
                var body = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.Equal("RATE_LIMITED", body.GetProperty("code").GetString());
                Assert.True(response.Headers.Contains("Retry-After"), "429 yanıtı Retry-After taşımalı");
            }
        }
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task Api_Limit_Astiktan_Sonra_429_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        HttpStatusCode? limited = null;
        for (var i = 1; i <= 101; i++)
        {
            using var response = await client.GetAsync("/api/v1/sessions");
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                limited = response.StatusCode;
                break;
            }
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, limited);
    }
}
