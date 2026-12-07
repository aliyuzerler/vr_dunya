using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// İki kullanıcılı gerçek-grid multiplayer smoke testi (Faz 15 — prompts/15
/// Görev 3: "gerçek OpenSimulator test grid üzerinde iki kullanıcıyla
/// multiplayer test"). İki gateway fabrikası İKİ avatarı aynı gerçek gride
/// bağlar (Test Bir + Iki Kisilik — opensim-setup.sh kurulum hesapları);
/// çapraz görünürlük kanıtlanır: A'nın sohbeti B'ye, B'nin yanıtı A'ya
/// GERÇEK grid üzerinden ulaşır.
///
/// Yalnız TEST_GRID_* tanımlıyken koşar (gerçek grid; kurulum:
/// scripts/dev/opensim-setup.sh). Aksi halde dürüstçe atlanır.
/// </summary>
public sealed class GridMultiplayerSmokeTests(ITestOutputHelper output)
{
    [Fact]
    public async Task Iki_Kullanici_Ayni_Gridde_Birbirinin_Sohbetini_Gorur()
    {
        var grid = GridLoginIntegrationTests.ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine(
                "SKIP: TEST_GRID_* tanımlı değil — iki kullanıcılı gerçek grid smoke testi atlandı (yerel grid: scripts/dev/opensim-setup.sh).");
            return;
        }

        // İkinci kullanıcı: kurulumun "Iki Kisilik" hesabı; env ile ezilebilir.
        var secondFirst = Environment.GetEnvironmentVariable("TEST_GRID_SECOND_FIRST") ?? "Iki";
        var secondLast = Environment.GetEnvironmentVariable("TEST_GRID_SECOND_LAST") ?? "Kisilik";
        var secondPassword = Environment.GetEnvironmentVariable("TEST_GRID_SECOND_PASSWORD") ?? "test1234";

        // Fabrika A: Test Bir (devuser eşlemesi) — gerçek grid.
        await using var factoryA = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = grid.Value.First,
            GridLast = grid.Value.Last,
            GridPassword = grid.Value.Password,
        };
        // Fabrika B: Iki Kisilik (devuser2 eşlemesi) — AYNI gerçek grid.
        await using var factoryB = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = secondFirst,
            GridLast = secondLast,
            GridPassword = secondPassword,
        };

        // devuser2'nin bağlı grid hesabı fabrika B'nin FixedCredentialStore'undan gelir.
        var tokenA = await AuthTests.LoginAsync(factoryA, "devuser", "dev-local-pass");
        var tokenB = await AuthTests.LoginAsync(factoryB, "devuser2", "dev-local-pass-2");

        var (sessionA, firstA, wsA) = await GridLoginIntegrationTests.OpenAndReadFirstEventAsync(factoryA, tokenA);
        var (sessionB, firstB, wsB) = await GridLoginIntegrationTests.OpenAndReadFirstEventAsync(factoryB, tokenB);

        try
        {
            Assert.Equal("Active", firstA.GetProperty("payload").GetProperty("status").GetString());
            Assert.Equal("Active", firstB.GetProperty("payload").GetProperty("status").GetString());
            output.WriteLine($"İki avatar aynı gerçek gridde aktif: A={grid.Value.First} {grid.Value.Last}, B={secondFirst} {secondLast}");

            // 1) A konuşur → GERÇEK grid → B dinler (multiplayer kanıtı).
            var markerA = $"e2e-coklu-a-{Guid.NewGuid():N}"[..24];
            await SendCommandAsync(wsA, sessionA, "chat.send", $$"""
                { "message": "{{markerA}}", "type": "Normal" }
                """);
            var receivedByB = await ReceiveUntilAsync(wsB, $"\"{markerA}\"", TimeSpan.FromSeconds(45));
            Assert.True(receivedByB is not null, "B, A'nın sohbetini gerçek grid üzerinden alamadı (multiplayer chat kırık).");
            Assert.Contains(grid.Value.First, ExtractMessageText(receivedByB!));
            output.WriteLine($"Kanıt 1: A'nın mesajı B'ye ulaştı (grid yayını): {markerA}");

            // 2) B yanıtlar → A alır (çift yönlü).
            var markerB = $"e2e-coklu-b-{Guid.NewGuid():N}"[..24];
            await SendCommandAsync(wsB, sessionB, "chat.send", $$"""
                { "message": "{{markerB}}", "type": "Normal" }
                """);
            var receivedByA = await ReceiveUntilAsync(wsA, $"\"{markerB}\"", TimeSpan.FromSeconds(45));
            Assert.True(receivedByA is not null, "A, B'nin yanıtını alamadı (çift yönlü chat kırık).");
            output.WriteLine("Kanıt 2: B'nin yanıtı A'ya ulaştı — iki kullanıcılı multiplayer sohbet uçtan uca doğrulandı.");

            // 3) B bağlandığında A'nın avatarı bölgede görünmeli (çapraz görünürlük).
            Assert.True(
                await ReceiveUntilAsync(wsB, "\"avatar.upsert\"", TimeSpan.FromSeconds(20), fromStart: false) is not null,
                "B, bölgedeki avatar güncellemelerini görmelidir (world.avatar.upsert akışı).");
        }
        finally
        {
            using var closeCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            try
            {
                if (wsA.State == WebSocketState.Open)
                {
                    await wsA.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", closeCts.Token);
                }
            }
            catch (WebSocketException)
            {
                // bağlantı zaten kapalı olabilir.
            }

            try
            {
                if (wsB.State == WebSocketState.Open)
                {
                    await wsB.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", closeCts.Token);
                }
            }
            catch (WebSocketException)
            {
                // bağlantı zaten kapalı olabilir.
            }
        }
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────

    private static async Task SendCommandAsync(WebSocket ws, Guid sessionId, string type, string payloadJson)
    {
        var command = $$"""
            {
              "commandId": "{{Guid.NewGuid()}}",
              "type": "{{type}}",
              "schemaVersion": 1,
              "sessionId": "{{sessionId}}",
              "sentAt": "2026-12-07T12:00:00Z",
              "payload": {{payloadJson}}
            }
            """;
        var bytes = Encoding.UTF8.GetBytes(command);
        await ws.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static async Task<string?> ReceiveUntilAsync(
        WebSocket ws, string needle, TimeSpan timeout, bool fromStart = false)
    {
        using var cts = new CancellationTokenSource(timeout);
        var buffer = new byte[32 * 1024];
        try
        {
            while (!cts.Token.IsCancellationRequested)
            {
                var received = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
                var message = Encoding.UTF8.GetString(buffer, 0, received.Count);
                if (message.Contains(needle, StringComparison.Ordinal))
                {
                    return message;
                }
            }
        }
        catch (OperationCanceledException)
        {
            return null; // zaman aşımı: beklenen görülmedi
        }

        return null;
    }

    private static string ExtractMessageText(string rawMessage)
    {
        using var json = System.Text.Json.JsonDocument.Parse(rawMessage);
        return json.RootElement.GetProperty("payload").GetProperty("fromName").GetString() ?? string.Empty;
    }
}
