using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenSimGateway.Application.Ports;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// WebSocket handshake testleri (prompts/02 "Testler": WebSocket
/// unauthorized/authorized handshake): yetkisiz bağlantı 401; yetkili bağlantı
/// 101 upgrade + sözleşmeye uygun ilk session.state olayı; bağlantı kapanınca
/// oturum kapanır; kullanıcı başına eşzamanlı bağlantı sınırı 429 döner.
/// </summary>
public sealed class WebSocketTests(ITestOutputHelper output)
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Yetkisiz_WS_Handshake_401_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/ws");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Yetkili_WS_Handshake_Acilir_Ve_Ilk_Olay_Sozlesmeye_Uyar()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);

        // Olay zarfı sözleşmesi: packages/contracts/schemas/v1/event-envelope.schema.json
        Assert.Equal("session.state", firstEvent.GetProperty("type").GetString());
        Assert.Equal(1, firstEvent.GetProperty("schemaVersion").GetInt32());
        Assert.Equal(sessionId.ToString(), firstEvent.GetProperty("sessionId").GetString());
        var eventId = firstEvent.GetProperty("eventId").GetString();
        Assert.False(string.IsNullOrWhiteSpace(eventId));
        Assert.True(DateTimeOffset.TryParse(firstEvent.GetProperty("occurredAt").GetString(), out _));

        // Varsayılan test ortamında grid bağlantısı yok (fake adapter NotAvailable
        // döner — etiketli test double): oturum AwaitingGrid'te açılır ve grid
        // bağlantısı beklendiğinden reconnectState "Pending"dir. Gerçek grid'te
        // Active + None beklenir (GridLoginIntegrationTests + GridSessionFlowTests).
        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("AwaitingGrid", payload.GetProperty("status").GetString());
        Assert.Equal("Pending", payload.GetProperty("reconnectState").GetString());

        // Oturum repository'de kayıtlı olmalı
        Assert.NotNull(factory.SessionRepository.FindById(sessionId));

        // İstemci kapanış isteği → oturum kapanır
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
        await WaitForCloseAsync(factory, sessionId);

        var closed = factory.SessionRepository.FindById(sessionId);
        Assert.NotNull(closed);
        Assert.Equal(Domain.Sessions.SessionStatus.Closed, closed.Status);
    }

    [Fact]
    public async Task Faz12_WS_Kopusu_Grace_Icinde_Ayni_SessionId_Ile_Resume_Edilir()
    {
        // Grace AÇIK (45 sn): WS düştüğünde oturum kapanmaz, askıya alınır; aynı
        // sessionId ile yeni WS → grid bağlantısı KORUNUR (resume; yeni login yok).
        await using var factory = new GatewayTestAppFactory
        {
            ReconnectGraceSeconds = 45,
            FakeAdapter =
            {
                NextResult = GridConnectionResult.Connected("11111111-2222-3333-4444-555555555555"),
                NextResumeResult = true,
            },
        };
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("Active", payload.GetProperty("status").GetString());

        // Anormal düşüş: istemci dispose → sunucu finally: suspend (logout YOK).
        ws.Dispose();
        await Task.Delay(300); // sunucu kapanış yolunun (suspend) işlenmesi

        Assert.Empty(factory.FakeAdapter.EndedSessions); // grid logout çağrılmadı
        var suspended = factory.SessionRepository.FindById(sessionId);
        Assert.NotNull(suspended);
        Assert.Equal(Domain.Sessions.ReconnectState.Pending, suspended.ReconnectState);

        // Yeniden bağlanma: AYNI sessionId sorgusu → resume (endpoint sorgusu).
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        using var ws2 = await wsClient.ConnectAsync(
            new Uri(factory.Server.BaseAddress, $"/ws?sessionId={sessionId}"), cts.Token);

        var buffer = new byte[8192];
        var received = await ws2.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        var resumeEvent = JsonDocument.Parse(System.Text.Encoding.UTF8.GetString(buffer, 0, received.Count)).RootElement;
        Assert.Equal("session.state", resumeEvent.GetProperty("type").GetString());
        Assert.Equal(sessionId.ToString(), resumeEvent.GetProperty("sessionId").GetString());
        Assert.Equal("Active", resumeEvent.GetProperty("payload").GetProperty("status").GetString());

        Assert.Equal(sessionId, Assert.Single(factory.FakeAdapter.ResumedSessions)); // adapter resume
        Assert.Empty(factory.FakeAdapter.EndedSessions); // hâlâ logout yok

        using var closeCts = new CancellationTokenSource(TestTimeout);
        await ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", closeCts.Token);
    }

    [Fact]
    public async Task Ayni_Kullanici_Ikiden_Fazla_Eszamanli_Baglanti_Alamaz()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);

        // İki bağlantı açılır ve açık tutulur
        var ws1 = await ConnectAsync(factory, token);
        var ws2 = await ConnectAsync(factory, token);

        try
        {
            // Üçüncü istek (aynı kullanıcı): rate limiter "ws" politikası 429 döner.
            // Not: eşzamanlılık sınırlayıcısı Retry-After metadata'sı üretmez (sabit pencere değil);
            // bu yüzden yalnız 429 + RATE_LIMITED zarfı denetlenir.
            using var client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new("Bearer", token);
            var response = await client.GetAsync("/ws");
            Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);

            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("RATE_LIMITED", body.GetProperty("code").GetString());
        }
        finally
        {
            using var cts = new CancellationTokenSource(TestTimeout);
            await ws1.CloseAsync(WebSocketCloseStatus.NormalClosure, "test", cts.Token);
            await ws2.CloseAsync(WebSocketCloseStatus.NormalClosure, "test", cts.Token);
        }
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────────

    private static async Task<WebSocket> ConnectAsync(WebApplicationFactory<Program> factory, string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        return await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);
    }

    private async Task<(Guid SessionId, JsonElement FirstEvent, WebSocket Ws)> OpenAndReadFirstEventAsync(
        WebApplicationFactory<Program> factory,
        string token)
    {
        var ws = await ConnectAsync(factory, token);
        var buffer = new byte[8192];
        using var cts = new CancellationTokenSource(TestTimeout);
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        Assert.True(result.EndOfMessage);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        var firstEvent = JsonDocument.Parse(json).RootElement.Clone();
        output.WriteLine($"İlk WS olayı: {json}");
        return (Guid.Parse(firstEvent.GetProperty("sessionId").GetString()!), firstEvent, ws);
    }

    private static async Task WaitForCloseAsync(GatewayTestAppFactory factory, Guid sessionId)
    {
        for (var i = 0; i < 50; i++)
        {
            var session = factory.SessionRepository.FindById(sessionId);
            if (session?.Status == Domain.Sessions.SessionStatus.Closed)
            {
                return;
            }
            await Task.Delay(50);
        }
        Assert.Fail("Oturum beklenen sürede kapanmadı.");
    }
}
