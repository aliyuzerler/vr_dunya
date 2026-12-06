using System.Net;
using System.Text;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenSimGateway.Application.Inventory;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Envanter REST uçları entegrasyon testleri (Faz 10 — prompts/10 kabul
/// "Envanterin desteklenen alt kümesi görüntüleniyor"): kimlik doğrulama,
/// oturum sahipliği, klasör 404, NotActive 409, sayfalama alanları ve
/// ownership ayrımı. Kaynak ETİKETLİ fake double'dır (sandbox'ta canlı grid
/// yok; gerçek grid doğrulaması GridLoginIntegrationTests kalıbıyla env-gated).
/// </summary>
public sealed class InventoryApiTests(ITestOutputHelper output)
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    private static readonly Guid RootId = new("d7a9e1f2-3333-4444-8555-666677778888");
    private static readonly Guid AgentId = new("11111111-1111-4111-8111-111111111111");

    [Fact]
    public async Task Kimlik_Dogrulamasiz_Envanter_401_Doner()
    {
        await using var factory = new GatewayTestAppFactory();

        using var client = factory.CreateClient();
        var response = await client.GetAsync($"/api/v1/sessions/{Guid.NewGuid()}/inventory/folders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Sahibi_Kok_Klasoru_200_Sayfali_Alir()
    {
        await using var factory = new GatewayTestAppFactory();
        var (sessionId, ws) = await OpenSessionAsync(factory);

        factory.FakeInventory.Handler = (_, folderId) =>
        {
            Assert.Null(folderId); // klasör yolu verilmemiş → kök
            var entries = new List<InventoryEntryData>
            {
                InventoryEntryData.Folder(
                    new("c7a9e1f2-3333-4444-8555-666677778888"), "Kıyafetler", RootId, AgentId, 3),
                InventoryEntryData.Item(
                    new("8f8c1d2e-1111-4222-8333-444455556666"), "not defteri", RootId, AgentId,
                    new("9a9d2e3f-1111-4222-8333-555566667777"), "Notecard", "Notecard",
                    new InventoryPermissionsSummary(CanCopy: true, CanModify: true, CanTransfer: false)),
                InventoryEntryData.Item(
                    new("2d5f67b7-1111-4222-8333-444455556666"), "başkasının öğesi", RootId,
                    new("2d5f67b7-63e8-488f-9b06-3301e244345e"), new("3d5f67b7-1111-4222-8333-444455556666"),
                    "Texture", "Texture",
                    new InventoryPermissionsSummary(CanCopy: true, CanModify: false, CanTransfer: true)),
            };
            var folder = new InventoryFolderData(RootId, "My Inventory", null, AgentId, entries.Count, entries);
            return InventoryFetchResult.Found(folder, AgentId);
        };

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await AuthTests.LoginAsync(factory));

        var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/inventory/folders");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("My Inventory", body.GetProperty("folder").GetProperty("name").GetString());
        Assert.True(body.GetProperty("folder").GetProperty("ownedBySession").GetBoolean());
        Assert.Equal(AgentId.ToString(), body.GetProperty("agentId").GetString());
        Assert.Equal(3, body.GetProperty("totalEntries").GetInt32());
        Assert.False(body.GetProperty("hasMore").GetBoolean());

        var entries = body.GetProperty("entries");
        Assert.Equal(3, entries.GetArrayLength());
        // Klasör önce sırada
        Assert.Equal("Folder", entries[0].GetProperty("kind").GetString());
        // Ada göre: başkasının öğesi < not defteri (tr kültür)
        Assert.Equal("başkasının öğesi", entries[1].GetProperty("name").GetString());
        Assert.Equal("not defteri", entries[2].GetProperty("name").GetString());
        // Ownership ayrımı: kendi öğem fetchable, başkasının değil
        Assert.False(entries[1].GetProperty("assetFetchable").GetBoolean());
        Assert.True(entries[2].GetProperty("assetFetchable").GetBoolean());
        // İzin özeti korunur
        Assert.True(entries[2].GetProperty("permissions").GetProperty("canCopy").GetBoolean());
        Assert.False(entries[2].GetProperty("permissions").GetProperty("canTransfer").GetBoolean());
        output.WriteLine("Kök klasör sayfalı ve ownership'li döndü.");

        await CloseSessionAsync(ws);
    }

    [Fact]
    public async Task Baska_Kullanicinin_Oturumu_Envanterde_404_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        var (sessionId, ws) = await OpenSessionAsync(factory);

        // Başka kullanıcı oturumu sorguluyor → SESSION_NOT_FOUND (varlık sızıntısı yok)
        using var client2 = factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2));

        var foreign = await client2.GetAsync($"/api/v1/sessions/{sessionId}/inventory/folders");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        var body = await foreign.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SESSION_NOT_FOUND", body.GetProperty("code").GetString());

        await CloseSessionAsync(ws);
    }

    [Fact]
    public async Task Bilinmeyen_Klasor_404_FOLDER_NOT_FOUND()
    {
        await using var factory = new GatewayTestAppFactory();
        var (sessionId, ws) = await OpenSessionAsync(factory);
        factory.FakeInventory.Handler = (_, _) => InventoryFetchResult.NotFound();

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await AuthTests.LoginAsync(factory));

        var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/inventory/folders/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("FOLDER_NOT_FOUND", body.GetProperty("code").GetString());

        await CloseSessionAsync(ws);
    }

    [Fact]
    public async Task Canli_Grid_Baglantisi_Yok_409_INVENTORY_NOT_ACTIVE()
    {
        await using var factory = new GatewayTestAppFactory();
        var (sessionId, ws) = await OpenSessionAsync(factory);
        factory.FakeInventory.Handler = (_, _) => InventoryFetchResult.NotActive();

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await AuthTests.LoginAsync(factory));

        var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/inventory/folders");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVENTORY_NOT_ACTIVE", body.GetProperty("code").GetString());

        await CloseSessionAsync(ws);
    }

    [Fact]
    public async Task Grid_Envanter_Servisi_Hata_502_INVENTORY_UNAVAILABLE()
    {
        await using var factory = new GatewayTestAppFactory();
        var (sessionId, ws) = await OpenSessionAsync(factory);
        factory.FakeInventory.Handler = (_, _) => InventoryFetchResult.Unavailable();

        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await AuthTests.LoginAsync(factory));

        var response = await client.GetAsync($"/api/v1/sessions/{sessionId}/inventory/folders");

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INVENTORY_UNAVAILABLE", body.GetProperty("code").GetString());

        await CloseSessionAsync(ws);
    }

    private static async Task<(Guid SessionId, WebSocket Ws)> OpenSessionAsync(GatewayTestAppFactory factory)
    {
        var token = await AuthTests.LoginAsync(factory);
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);
        var buffer = new byte[16 * 1024];
        Guid? sessionId = null;
        var deadline = DateTime.UtcNow + TestTimeout;
        while (sessionId is null && DateTime.UtcNow < deadline)
        {
            using var receiveCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                var result = await ws.ReceiveAsync(buffer, receiveCts.Token);
                using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(buffer, 0, result.Count));
                var type = doc.RootElement.GetProperty("type").GetString();
                var sid = doc.RootElement.GetProperty("sessionId").GetString();
                if (type == "session.state" && sid is not null && Guid.TryParse(sid, out var parsed))
                {
                    sessionId = parsed;
                }
            }
            catch (OperationCanceledException)
            {
                // pencere doldu; döngü deadline'a kadar devam eder
            }
        }

        Assert.True(sessionId is not null, "session.state olayı gelmedi");
        return (sessionId.Value, ws);
    }

    private static async Task CloseSessionAsync(WebSocket ws)
    {
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
    }
}
