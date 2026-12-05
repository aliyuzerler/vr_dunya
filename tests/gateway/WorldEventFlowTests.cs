using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// WS olay/komut akışı uçtan uca testleri (Faz 04) — AÇIKÇA ETİKETLENMİŞ FAKE
/// ADAPTER ile (GatewayTestAppFactory.FakeAdapter; gerçek grid davranışı DEĞİL).
/// Gerçek grid akışı: GridLoginIntegrationTests (TEST_GRID_* tanımlıyken).
///
/// Kapsam (prompts/04 'Testler'): komut yürütme + sözleşmeli redler (unauthorized
/// command / session mismatch), olay sıralama + eventId benzersizliği, olay
/// katlama (coalescing), iki kullanıcı izolasyonu, heartbeat, reconnect (yeni
/// oturumla yeniden bağlanma).
/// </summary>
public sealed class WorldEventFlowTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);
    private const string AvatarA = "1d5f67b7-63e8-488f-9b06-3301e244345e";
    private const string AvatarB = "22222222-3333-4222-8222-222222222222";

    // ── Yardımcılar ──────────────────────────────────────────────────────────

    private static async Task<(Guid SessionId, WebSocket Ws)> ConnectAsync(WebApplicationFactory<Program> factory, string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);
        var (sessionId, firstEvent, ws2) = await ReadOneEventAsync(ws);
        Assert.Equal("session.state", firstEvent.GetProperty("type").GetString());
        return (sessionId, ws2);
    }

    private static async Task<(Guid SessionId, JsonElement Event, WebSocket Ws)> ReadOneEventAsync(WebSocket ws)
    {
        var buffer = new byte[16 * 1024];
        using var cts = new CancellationTokenSource(TestTimeout);
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        Assert.True(result.EndOfMessage, "tek çerçevede bitmeyen olay desteklenmez (test kısıtı)");
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        return (Guid.Parse(JsonDocument.Parse(json).RootElement.GetProperty("sessionId").GetString()!), JsonDocument.Parse(json).RootElement.Clone(), ws);
    }

    private static async Task SendCommandAsync(WebSocket ws, Guid sessionId, string json)
    {
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, cts.Token);
    }

    /// <summary>Bağlantıdan olay okur; belirtilen sürede olay gelmezse timeout döner (izolasyon testleri için).</summary>
    private static async Task<JsonElement?> TryReadEventAsync(WebSocket ws, TimeSpan timeout)
    {
        var buffer = new byte[16 * 1024];
        try
        {
            using var cts = new CancellationTokenSource(timeout);
            var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
            if (result.MessageType is WebSocketMessageType.Close)
            {
                return null;
            }
            var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
            return JsonDocument.Parse(json).RootElement.Clone();
        }
        catch (OperationCanceledException)
        {
            return null; // süre doldu: olay gelmedi
        }
    }

    private static string Command(Guid sessionId, string type, string payload = "{}", string? commandId = null) =>
        $$"""
        {"commandId":"{{commandId ?? "aabbccdd-1111-4222-8333-777788889900"}}","type":"{{type}}","schemaVersion":1,"sessionId":"{{sessionId}}","sentAt":"2026-12-05T12:00:00Z","payload":{{payload}}}
        """;

    // ── Komut akışı ──────────────────────────────────────────────────────────

    [Fact]
    public async Task Gecerli_Chat_Komutu_Yurutulur_Ve_Ack_Gelmez()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        await SendCommandAsync(ws, sessionId, Command(sessionId, "chat.send", """{"message":"merhaba","chatType":"Whisper"}"""));
        await Task.Delay(300);

        var chat = Assert.IsType<ChatSendCommand>(Assert.Single(factory.FakeAdapter.ExecutedCommands));
        Assert.Equal("merhaba", chat.Message);
        Assert.Equal("Whisper", chat.ChatType);

        // Kabul edilen komut için ack/red olayı YOKTUR (sözleşme: sonucu olay akışı taşır)
        var none = await TryReadEventAsync(ws, TimeSpan.FromMilliseconds(400));
        Assert.Null(none);
    }

    [Fact]
    public async Task Allowlist_Disı_Komut_CommandRejected_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        await SendCommandAsync(ws, sessionId, Command(sessionId, "teleport.request", """{"region":"X"}"""));

        var (_, rejection, _) = await ReadOneEventAsync(ws);
        Assert.Equal("command.rejected", rejection.GetProperty("type").GetString());
        Assert.Equal("COMMAND_UNKNOWN", rejection.GetProperty("payload").GetProperty("code").GetString());
        Assert.Equal("aabbccdd-1111-4222-8333-777788889900", rejection.GetProperty("payload").GetProperty("commandId").GetString());
        Assert.Equal(sessionId.ToString(), rejection.GetProperty("sessionId").GetString());
        Assert.Empty(factory.FakeAdapter.ExecutedCommands);
    }

    [Fact]
    public async Task Baskasının_Oturumuyla_Komut_SessionMismatch_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        var kurbanOturum = Guid.NewGuid();
        await SendCommandAsync(ws, sessionId, Command(kurbanOturum, "chat.send", """{"message":"enjekte"}"""));

        var (_, rejection, _) = await ReadOneEventAsync(ws);
        Assert.Equal("command.rejected", rejection.GetProperty("type").GetString());
        Assert.Equal("SESSION_MISMATCH", rejection.GetProperty("payload").GetProperty("code").GetString());
        Assert.Empty(factory.FakeAdapter.ExecutedCommands);
    }

    [Fact]
    public async Task Bozuk_Json_MalformedJson_Reddi_Doner()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes("{bozuk")), WebSocketMessageType.Text, true, cts.Token);

        var (_, rejection, _) = await ReadOneEventAsync(ws);
        Assert.Equal("command.rejected", rejection.GetProperty("type").GetString());
        Assert.Equal("MALFORMED_JSON", rejection.GetProperty("payload").GetProperty("code").GetString());
    }

    [Fact]
    public async Task Heartbeat_Ret_Gelmez_Ve_Baglanti_Ac_Kalir()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        await SendCommandAsync(ws, sessionId, Command(sessionId, "heartbeat"));
        await Task.Delay(300);

        Assert.Empty(factory.FakeAdapter.ExecutedCommands);
        var none = await TryReadEventAsync(ws, TimeSpan.FromMilliseconds(400));
        Assert.Null(none); // sessiz: yalnız etkinlik damgası tazelendi
    }

    // ── Olay akışı ───────────────────────────────────────────────────────────

    [Fact]
    public async Task Olaylar_Sozlesmeye_Uygun_Sirada_Ve_Benzersiz_EventId_Ile_Akar()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        factory.FakeAdapter.OnBeginAsync = async (sessionId, sink, ct) =>
        {
            await sink.PublishAsync(WorldEvent.RegionJoined(sessionId, "TestDunya", "1099511628032000", 256, 256));
            await sink.PublishAsync(WorldEvent.ChatMessage(sessionId, "Test Bir", AvatarB, "Agent", "Normal", "Fully", "selam", 10, 20, 30));
        };
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        // session.state zaten okundu (ConnectAsync); sıradaki iki olay: region + chat
        var (_, region, _) = await ReadOneEventAsync(ws);
        Assert.Equal("world.region.joined", region.GetProperty("type").GetString());
        Assert.Equal("TestDunya", region.GetProperty("payload").GetProperty("name").GetString());
        Assert.Equal(256, region.GetProperty("payload").GetProperty("sizeX").GetInt32());
        Assert.Equal(sessionId.ToString(), region.GetProperty("sessionId").GetString()); // olay oturum kimliğiyle damgalı

        var (_, chat, _) = await ReadOneEventAsync(ws);
        Assert.Equal("chat.message", chat.GetProperty("type").GetString());
        var chatPayload = chat.GetProperty("payload");
        Assert.Equal("Test Bir", chatPayload.GetProperty("from").GetString());
        Assert.Equal("selam", chatPayload.GetProperty("message").GetString());
        Assert.Equal(AvatarB, chatPayload.GetProperty("fromAgentId").GetString());
        Assert.Equal(10, chatPayload.GetProperty("position").GetProperty("x").GetDouble());

        // eventId'ler benzersiz (istemci dedup anahtarı)
        Assert.NotEqual(region.GetProperty("eventId").GetString(), chat.GetProperty("eventId").GetString());
    }

    [Fact]
    public async Task Transform_Seli_Katlanarak_Tek_SonDurum_Olayına_Iner()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        factory.FakeAdapter.OnBeginAsync = async (sessionId, sink, ct) =>
        {
            // Fake sink kanala yazar; gerçek gönderim döngüsü partiyi katlar (latest-state)
            await sink.PublishAsync(WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 1, 0, 0, 0, 0, 0, 1));
            await sink.PublishAsync(WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 2, 0, 0, 0, 0, 0, 1));
            await sink.PublishAsync(WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 3, 0, 0, 0, 0, 0, 1));
        };
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, ws) = await ConnectAsync(factory, token);
        using var __ = ws;

        var events = new List<JsonElement>();
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (events.Count < 1 && DateTime.UtcNow < deadline)
        {
            if (await TryReadEventAsync(ws, TimeSpan.FromMilliseconds(500)) is { } e)
            {
                events.Add(e);
            }
        }

        // 3 gönderilen dönüş → tek kalan olay (latest-state): x=3
        var transform = Assert.Single(events);
        Assert.Equal("world.avatar.transform", transform.GetProperty("type").GetString());
        Assert.Equal(3, transform.GetProperty("payload").GetProperty("position").GetProperty("x").GetDouble());
    }

    [Fact]
    public async Task Iki_Kullanici_Olay_Akisinda_Birbirinden_Izole_Dir()
    {
        await using var factory = new GatewayTestAppFactory();
        // Tek fake adapter iki bağlantıyı da görür; OnBeginAsync yalnız İLK havuza yayınlar
        // (gerçek adapter'da her oturum kendi havuzuna yayar — izolasyon testinin özü budur).
        var sinks = new List<IWorldEventSink>();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected(AvatarA);
        factory.FakeAdapter.OnBeginAsync = async (sessionId, sink, ct) =>
        {
            sinks.Add(sink);
            if (sinks.Count == 1)
            {
                // Yalnız ilk oturumun havuzuna chat olayı (ikinci bağlantı görmemeli)
                await sink.PublishAsync(WorldEvent.ChatMessage(sessionId, "Gizli", AvatarB, "Agent", "Normal", "Fully", "yalnız sana", 1, 1, 1));
            }
        };

        var tokenA = await AuthTests.LoginAsync(factory, DevAuth.Username, DevAuth.Password);
        var tokenB = await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2);
        var (sessionA, wsA) = await ConnectAsync(factory, tokenA);
        var (sessionB, wsB) = await ConnectAsync(factory, tokenB);
        using var _a = wsA;
        using var _b = wsB;

        Assert.NotEqual(sessionA, sessionB);

        // A kendi olayını alır
        var received = await TryReadEventAsync(wsA, TimeSpan.FromSeconds(3));
        Assert.NotNull(received);
        Assert.Equal("chat.message", received.Value.GetProperty("type").GetString());
        Assert.Equal("yalnız sana", received.Value.GetProperty("payload").GetProperty("message").GetString());

        // B hiçbir şey almaz (izolasyon)
        var leaked = await TryReadEventAsync(wsB, TimeSpan.FromMilliseconds(700));
        Assert.Null(leaked);
    }

    [Fact]
    public async Task Baglanti_Kapatinca_Oturum_Kapanir_Yeniden_Baglanma_Yeni_Oturum_Acar()
    {
        await using var factory = new GatewayTestAppFactory();
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId1, ws1) = await ConnectAsync(factory, token);
        using var _ = ws1;

        using var cts = new CancellationTokenSource(TestTimeout);
        await ws1.CloseAsync(WebSocketCloseStatus.NormalClosure, "test", cts.Token);

        for (var i = 0; i < 50; i++)
        {
            if (factory.SessionRepository.FindById(sessionId1)?.Status == Domain.Sessions.SessionStatus.Closed)
            {
                break;
            }
            await Task.Delay(50);
        }
        Assert.Equal(Domain.Sessions.SessionStatus.Closed, factory.SessionRepository.FindById(sessionId1)!.Status);

        // Reconnect (v1 stratejisi): yeni bağlantı → YENİ oturum; eski oturumun
        // olay akışı taşınmaz (docs/contracts/WEBSOCKET.md 'Reconnect').
        var (sessionId2, ws2) = await ConnectAsync(factory, token);
        using var __ = ws2;
        Assert.NotEqual(sessionId1, sessionId2);
    }
}
