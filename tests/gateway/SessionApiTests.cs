using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Oturum sahipliği testleri (prompts/02 kabul: "Session ID tahmin edilebilir olsa
/// bile ownership kontrolü yapılır"): bir kullanıcının oturumu, başka kullanıcıya
/// 404 dönmelidir (varlık sızıntısı yok).
/// </summary>
public sealed class SessionApiTests(ITestOutputHelper output)
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Baska_Kullanicinin_Oturumu_404_Doner()
    {
        await using var factory = new GatewayTestAppFactory();

        // Kullanıcı 1 WS açar → oturum oluşur
        var token1 = await AuthTests.LoginAsync(factory, DevAuth.Username, DevAuth.Password);
        var (sessionId, ws) = await OpenSessionAsync(factory, token1);

        // Kullanıcı 2 aynı oturumu sorgular → 404 (SESSION_NOT_FOUND)
        var token2 = await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2);
        using var client2 = factory.CreateClient();
        client2.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token2);

        var foreignResponse = await client2.GetAsync($"/api/v1/sessions/{sessionId}");
        Assert.Equal(HttpStatusCode.NotFound, foreignResponse.StatusCode);
        var body = await foreignResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("SESSION_NOT_FOUND", body.GetProperty("code").GetString());
        output.WriteLine($"Fazladan erişim denemesi doğru biçimde 404 + SESSION_NOT_FOUND döndü.");

        // Sahibi ise 200 döner
        using var client1 = factory.CreateClient();
        client1.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token1);
        var ownResponse = await client1.GetAsync($"/api/v1/sessions/{sessionId}");
        Assert.Equal(HttpStatusCode.OK, ownResponse.StatusCode);
        var ownBody = await ownResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("AwaitingGrid", ownBody.GetProperty("status").GetString());
        Assert.Equal(sessionId.ToString(), ownBody.GetProperty("id").GetString());

        // Liste: kullanıcı 2 oturumu GÖRMEMELİDİR
        var list2 = await client2.GetFromJsonAsync<JsonElement>("/api/v1/sessions");
        Assert.Equal(0, list2.GetProperty("count").GetInt32());

        // Temizlik
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
    }

    [Fact]
    public async Task Gecersiz_Oturum_Kimligi_404_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await client.GetAsync($"/api/v1/sessions/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static async Task<(Guid SessionId, WebSocket Ws)> OpenSessionAsync(
        WebApplicationFactory<Program> factory, string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);

        var buffer = new byte[8192];
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        var firstEvent = JsonDocument.Parse(json).RootElement;
        return (Guid.Parse(firstEvent.GetProperty("sessionId").GetString()!), ws);
    }
}
