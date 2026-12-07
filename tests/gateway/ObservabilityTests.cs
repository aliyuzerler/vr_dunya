using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Faz 15 gözlemlenebilirlik testleri (prompts/15 Görev 7): /metrics ucu
/// Prometheus metin formatı üretir; komut kabul/red sayaçları gerçek WS
/// akışından yükselir. Sayaçlar süreç-geneli (statik) olduğundan assertler
/// değer DEĞİL içerik yapar (paralel test sınıfları sayaçları paylaşır).
/// </summary>
public sealed class ObservabilityTests
{
    [Fact]
    public async Task Metrics_Ucu_Prometheus_Formatinda_Sayaclari_Dondurur()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/metrics");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);

        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("# TYPE gateway_ws_active_connections gauge", body);
        Assert.Contains("gateway_opensim_active_sessions", body);
        Assert.Contains("gateway_uptime_seconds", body);
    }

    [Fact]
    public async Task Komut_Akisi_Kabul_Ve_Red_Sayaclarini_Yukseltir()
    {
        await using var factory = new GatewayTestAppFactory();
        using var client = factory.CreateClient();

        // Login + token.
        var login = await client.PostAsJsonAsync(
            "/dev/login", new { username = "devuser", password = "dev-local-pass" });
        login.EnsureSuccessStatusCode();
        var loginBody = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>();
        var token = loginBody.GetProperty("accessToken").GetString()!;

        // Tek WS bağlantısı: kabul (heartbeat) + red (bilinmeyen tür) aynı oturumda.
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);

        var sessionId = await ReadSessionIdAsync(ws);

        // Not: WS bağlantısı oturumu KENDİLİĞİNDEN kurar (gridId=local-opensim);
        // ayrı bir login komutu YOKTUR (sözleşme — WEBSOCKET.md).
        // Kabul edilen komut için ack olayı da YOKTUR: heartbeat sessizce kabul
        // edilir; kabul sayacı /metrics'te görünür.
        await SendAsync(ws, "{\"schemaVersion\":1,\"sessionId\":\"" + sessionId
            + "\",\"type\":\"heartbeat\",\"payload\":{}}");

        // Red sözleşmeli command.rejected olayıyla döner (kuyrukta heartbeat'ten SONRA).
        await SendAsync(ws, "{\"schemaVersion\":1,\"sessionId\":\"" + sessionId
            + "\",\"type\":\"bilinmeyen.tur\",\"payload\":{}}");
        await SkipUntilAsync(ws, "command.rejected");

        // /metrics: kabul + sözleşmeli red kodu sayacı görünür (değer değil içerik).
        using var metrics = await client.GetAsync("/metrics");
        metrics.EnsureSuccessStatusCode();
        var body = await metrics.Content.ReadAsStringAsync();
        Assert.Contains("gateway_commands_accepted_total", body);
        Assert.Contains("gateway_commands_rejected_total{type=\"COMMAND_UNKNOWN\"}", body);
    }

    // ── Yardımcılar (WebSocketTests kalıbı) ────────────────────────────────

    private static async Task<Guid> ReadSessionIdAsync(WebSocket ws)
    {
        var first = await ReceiveAsync(ws);
        var json = System.Text.Json.JsonDocument.Parse(first).RootElement;
        return Guid.Parse(json.GetProperty("sessionId").GetString()!);
    }

    private static async Task SkipUntilAsync(WebSocket ws, string eventType)
    {
        // Zaman aşımı token'i RECEIVE'e de geçer (olay gelmezse kilitlenme yok).
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var buffer = new byte[8192];
        while (true)
        {
            var received = await ws.ReceiveAsync(
                new ArraySegment<byte>(buffer), timeout.Token);
            var message = Encoding.UTF8.GetString(buffer, 0, received.Count);
            if (message.Contains($"\"{eventType}\""))
            {
                return;
            }
        }
    }

    private static async Task SendAsync(WebSocket ws, string message)
    {
        var bytes = Encoding.UTF8.GetBytes(message);
        await ws.SendAsync(
            new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task<string> ReceiveAsync(WebSocket ws)
    {
        var buffer = new byte[8192];
        var received = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
        return Encoding.UTF8.GetString(buffer, 0, received.Count);
    }
}
