using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using OpenSimGateway.Application.Assets;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Asset uçları testleri (Faz 08 — PHASE-07 §6 tasarımı): imzalı URL üretimi,
/// imza/süre doğrulaması, ownership, boyut/MIME sınırları, disk cache isabeti.
/// İçerik kaynağı AÇIKÇA ETİKETLENMİŞ FakeAssetContentSource (sandbox'ta canlı
/// grid yok; gerçek prim→GLB hattı GridLoginIntegrationTests kalıbıyla env-gated).
/// </summary>
public sealed class AssetEndpointsTests
{
    private const string SigningKey = "test-asset-signing-key-0123456789abcdef";
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    private static readonly byte[] FakeGlb = Encoding.UTF8.GetBytes("glTF-FakeGlbPayload");
    private static readonly Guid AssetId = new("aaaa1111-2222-4333-8444-555566667777");

    /// <summary>Asset testleri için benzersiz disk cache dizinli fabrika (izolasyon).</summary>
    private sealed class AssetTestFactory : GatewayTestAppFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Assets:CacheDirectory",
                Path.Combine(Path.GetTempPath(), "asset-cache-tests", Guid.NewGuid().ToString("n")));
        }
    }

    private static GatewayTestAppFactory CreateFactory() => new AssetTestFactory();

    /// <summary>Assets:SigningKey'i boşaltır (503 davranışını doğrulamak için).</summary>
    private sealed class NoSigningFactory : GatewayTestAppFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("Assets:SigningKey", string.Empty);
            builder.UseSetting("Assets:CacheDirectory",
                Path.Combine(Path.GetTempPath(), "asset-cache-tests", Guid.NewGuid().ToString("n")));
        }
    }

    /// <summary>Test anahtarıyla gateway'in HMAC imzasının aynısı (imza sözleşmesi).</summary>
    private static string Sign(Guid sessionId, Guid assetId, long exp)
    {
        var message = Encoding.UTF8.GetBytes(
            $"{assetId.ToString("n")}:{sessionId.ToString("n")}:{exp.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(SigningKey));
        return Convert.ToHexString(hmac.ComputeHash(message)).ToLowerInvariant();
    }

    /// <summary>WS açar, ilk session.state'ten sessionId döndürür (oturum repo'da oluşur).</summary>
    private static async Task<Guid> OpenSessionAsync(GatewayTestAppFactory factory, string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        using var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);
        var buffer = new byte[8192];
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        return Guid.Parse(JsonDocument.Parse(json).RootElement.GetProperty("sessionId").GetString()!);
    }

    private static async Task<(HttpStatusCode Status, string Body)> PostSignedUrlAsync(
        HttpClient client, Guid sessionId, Guid assetId)
    {
        var response = await client.PostAsync(
            $"/api/v1/sessions/{sessionId}/assets/{assetId}/signed-url",
            content: null);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    // ── İmzalı URL üretimi ────────────────────────────────────────────────────

    [Fact]
    public async Task SignedUrl_KimlikDogrulamaYok_401()
    {
        await using var factory = CreateFactory();
        var client = factory.CreateClient();
        var response = await client.PostAsync(
            $"/api/v1/sessions/{Guid.NewGuid()}/assets/{AssetId}/signed-url", content: null);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task SignedUrl_BaskasininOturumu_404()
    {
        await using var factory = CreateFactory();
        var tokenUser1 = await AuthTests.LoginAsync(factory);
        var sessionIdUser1 = await OpenSessionAsync(factory, tokenUser1);

        var tokenUser2 = await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2);
        var client2 = factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization = new("Bearer", tokenUser2);

        var response = await client2.PostAsync(
            $"/api/v1/sessions/{sessionIdUser1}/assets/{AssetId}/signed-url", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("SESSION_NOT_FOUND", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SignedUrl_ImzaYapilandirilmamis_503()
    {
        await using var factory = new NoSigningFactory();
        var token = await AuthTests.LoginAsync(factory);
        var sessionId = await OpenSessionAsync(factory, token);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var (status, body) = await PostSignedUrlAsync(client, sessionId, AssetId);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, status);
        Assert.Contains("ASSET_SIGNING_UNAVAILABLE", body);
    }

    [Fact]
    public async Task SignedUrl_OturumSahibi_Url_Zarf_Donus()
    {
        await using var factory = CreateFactory();
        var token = await AuthTests.LoginAsync(factory);
        var sessionId = await OpenSessionAsync(factory, token);

        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var (status, body) = await PostSignedUrlAsync(client, sessionId, AssetId);

        Assert.Equal(HttpStatusCode.OK, status);
        var json = JsonDocument.Parse(body).RootElement;
        var url = json.GetProperty("url").GetString()!;
        Assert.StartsWith($"/api/v1/assets/{AssetId.ToString("n")}.glb?", url);
        Assert.Contains($"sessionId={sessionId.ToString("n")}", url);
        Assert.Contains("exp=", url);
        Assert.Contains("sig=", url);
        Assert.True(json.GetProperty("expiresAtUnixSeconds").GetInt64() > DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    // ── GLB indirme (anonim; imza kimlik doğrulaması) ─────────────────────────

    [Fact]
    public async Task Get_Basarili_200_Glb_Mime_ve_Cache_Isabeti()
    {
        await using var factory = CreateFactory();
        factory.FakeAssets.Handler = (_, _) => AssetFetchResult.Found(FakeGlb);

        var token = await AuthTests.LoginAsync(factory);
        var sessionId = await OpenSessionAsync(factory, token);
        var authClient = factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var (_, body) = await PostSignedUrlAsync(authClient, sessionId, AssetId);
        var url = JsonDocument.Parse(body).RootElement.GetProperty("url").GetString()!;

        var anonClient = factory.CreateClient();
        var first = await anonClient.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal("model/gltf-binary", first.Content.Headers.ContentType!.ToString());
        var bytes = await first.Content.ReadAsByteArrayAsync();
        Assert.Equal(FakeGlb, bytes);

        // İkinci istek disk/bellek cache'ten — kaynak (grid hattı) ikinci kez çağrılmaz.
        var second = await anonClient.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(1, factory.FakeAssets.Calls);
    }

    [Fact]
    public async Task Get_ImzaBozuk_403()
    {
        await using var factory = CreateFactory();
        var url = $"/api/v1/assets/{AssetId.ToString("n")}.glb"
                  + $"?sessionId={Guid.NewGuid().ToString("n")}"
                  + $"&exp={DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 60}"
                  + "&sig=" + new string('0', 64);
        var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Contains("ASSET_SIGNATURE_INVALID", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_EksikZarfAlani_400()
    {
        await using var factory = CreateFactory();
        var response = await factory.CreateClient().GetAsync(
            $"/api/v1/assets/{AssetId.ToString("n")}.glb?exp=1&sig=00");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("ASSET_REQUEST_INVALID", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Get_SureDolmus_401()
    {
        await using var factory = CreateFactory();
        var sessionId = Guid.NewGuid();
        var exp = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 30;
        var url = $"/api/v1/assets/{AssetId.ToString("n")}.glb"
                  + $"?sessionId={sessionId.ToString("n")}&exp={exp}&sig={Sign(sessionId, AssetId, exp)}";

        var response = await factory.CreateClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("ASSET_SIGNATURE_EXPIRED", await response.Content.ReadAsStringAsync());
        Assert.Equal(0, factory.FakeAssets.Calls); // süre kontrolü kaynaktan önce
    }

    [Fact]
    public async Task Get_AssetYok_404()
    {
        await using var factory = CreateFactory();
        factory.FakeAssets.Handler = (_, _) => AssetFetchResult.NotFound();

        var status = await FetchStatusAsync(factory);
        Assert.Equal(HttpStatusCode.NotFound, status.StatusCode);
        Assert.Contains("ASSET_NOT_FOUND", status.Body);
    }

    [Fact]
    public async Task Get_BoyutAsimi_413()
    {
        await using var factory = CreateFactory();
        factory.FakeAssets.Handler = (_, _) => AssetFetchResult.Found(new byte[3 * 1024 * 1024]);

        var status = await FetchStatusAsync(factory);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, status.StatusCode);
        Assert.Contains("ASSET_TOO_LARGE", status.Body);
    }

    [Fact]
    public async Task Get_DesteklenmeyenTur_422()
    {
        await using var factory = CreateFactory();
        factory.FakeAssets.Handler = (_, _) => AssetFetchResult.Unsupported();

        var status = await FetchStatusAsync(factory);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, status.StatusCode);
        Assert.Contains("ASSET_UNSUPPORTED", status.Body);
    }

    private static async Task<(HttpStatusCode StatusCode, string Body)> FetchStatusAsync(
        GatewayTestAppFactory factory)
    {
        var token = await AuthTests.LoginAsync(factory);
        var sessionId = await OpenSessionAsync(factory, token);
        var authClient = factory.CreateClient();
        authClient.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var (_, body) = await PostSignedUrlAsync(authClient, sessionId, AssetId);
        var url = JsonDocument.Parse(body).RootElement.GetProperty("url").GetString()!;

        var response = await factory.CreateClient().GetAsync(url);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }
}
