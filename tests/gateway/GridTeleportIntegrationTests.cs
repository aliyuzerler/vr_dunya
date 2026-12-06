using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Faz 12 — GERÇEK grid teleport entegrasyon testi (env-gated; AGENTS.md §9):
/// yalnız TEST_GRID_* tanımlıyken koşar. Login → teleport.request (WS komutu) →
/// teleport.state faz akışı (Requested → … → Finished) gerçek OpenSimulator'a
/// karşı doğrulanır — mock değil. Kurulum: scripts/dev/opensim-setup.sh.
/// TEST_GRID_TELEPORT_REGION hedef region adı (varsayılan: kurulum region'ı).
/// </summary>
public sealed class GridTeleportIntegrationTests(ITestOutputHelper output)
{
    private const string TeleportRegionEnv = "TEST_GRID_TELEPORT_REGION";

    [Fact]
    public async Task Gercek_Grid_Teleport_Faz_Akisi_Tamamlanir()
    {
        var grid = GridLoginIntegrationTests.ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine(
                "SKIP: TEST_GRID_* tanımlı değil — gerçek grid teleport testi atlandı (yerel grid: scripts/dev/opensim-setup.sh).");
            return;
        }

        var targetRegion = Environment.GetEnvironmentVariable(TeleportRegionEnv);
        if (string.IsNullOrWhiteSpace(targetRegion))
        {
            targetRegion = "TestDunya"; // opensim-setup.sh tek-bölge varsayılanı
        }

        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = grid.Value.First,
            GridLast = grid.Value.Last,
            GridPassword = grid.Value.Password,
        };
        var token = await AuthTests.LoginAsync(factory);
        var (sessionId, firstEvent, ws) = await GridLoginIntegrationTests.OpenAndReadFirstEventAsync(factory, token);

        try
        {
            var payload = firstEvent.GetProperty("payload");
            Assert.Equal("Active", payload.GetProperty("status").GetString());
            output.WriteLine($"Gerçek grid login tamam: oturum {sessionId} — hedef region: {targetRegion}");

            // teleport.request komutu: gerçek grid'e iletilecek (komut kabulü varış DEĞİLDİR).
            var command = $$"""
                {
                  "commandId": "b1b2b3b4-1111-4222-8333-777788889911",
                  "type": "teleport.request",
                  "schemaVersion": 1,
                  "sessionId": "{{sessionId}}",
                  "sentAt": "2026-12-06T12:00:00Z",
                  "payload": { "region": "{{targetRegion}}", "x": 128, "y": 128, "z": 25 }
                }
                """;
            var sendBuffer = Encoding.UTF8.GetBytes(command);
            await ws.SendAsync(new ArraySegment<byte>(sendBuffer), WebSocketMessageType.Text, true, TestToken());

            // teleport.state faz akışı: en az Requested ve bitiş (Finished/Failed/Cancelled)
            // gerçek grid yanıtından gelmeli. Finished = kabul kriteri; Failed gelirse
            // mesajı akışa yaz (blokaj ayrıntısı PHASE-12 §7'ye girer) ve assert düşer.
            var sawRequested = false;
            var sawFinished = false;
            string? finalPhase = null;
            string? finalMessage = null;
            string? finalErrorCode = null;

            var receive = new byte[16 * 1024];
            using var overall = CancellationTokenSource.CreateLinkedTokenSource(CancellationToken.None);
            var deadline = DateTimeOffset.UtcNow.AddSeconds(45);
            while (DateTimeOffset.UtcNow < deadline && !sawFinished)
            {
                using var readCts = CancellationTokenSource.CreateLinkedTokenSource(overall.Token);
                readCts.CancelAfter(TimeSpan.FromSeconds(2));
                WebSocketReceiveResult result;
                try
                {
                    result = await ws.ReceiveAsync(new ArraySegment<byte>(receive), readCts.Token);
                }
                catch (OperationCanceledException) when (!overall.Token.IsCancellationRequested)
                {
                    continue; // bu okuma penceresinde olay gelmedi; genel son tarihe kadar sür
                }

                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                var json = Encoding.UTF8.GetString(receive, 0, result.Count);
                using var doc = JsonDocument.Parse(json);
                var type = doc.RootElement.GetProperty("type").GetString();
                if (type != "teleport.state")
                {
                    continue; // region.joined / avatar akışı vb. — teleport dışı olayları atla
                }

                var p = doc.RootElement.GetProperty("payload");
                var phase = p.GetProperty("phase").GetString();
                output.WriteLine($"teleport.state: {phase} | {p.GetProperty("message").GetString()}");
                if (phase == "Requested" || phase == "Progress")
                {
                    sawRequested = true;
                }
                if (phase is "Finished" or "Failed" or "Cancelled")
                {
                    finalPhase = phase;
                    finalMessage = p.TryGetProperty("message", out var m) ? m.GetString() : null;
                    finalErrorCode = p.TryGetProperty("errorCode", out var c) ? c.GetString() : null;
                    sawFinished = true;
                }
            }

            // Gerçek teleport tamamlanmalı (kabul kriteri); tamamlanmazsa ayrıntıyı akışa yaz.
            if (!sawRequested && finalPhase is null)
            {
                Assert.Fail(
                    $"Gerçek grid teleport akışı 45 sn içinde hiç faz bildirmedi (hedef: {targetRegion}) — blokaj: region adı yanlış ya da grid teleport yanıtı gelmedi.");
            }

            Assert.True(sawRequested, "teleport.state Requested fazı gelmeli (gerçek LMV TeleportProgress).");
            Assert.NotNull(finalPhase);
            if (finalPhase != "Finished")
            {
                Assert.Fail(
                    $"Gerçek teleport tamamlanmadı: {finalPhase} | kod: {finalErrorCode} | mesaj: {finalMessage} — blokaj ayrıntısı PHASE-12 §7.");
            }

            output.WriteLine($"Gerçek teleport tamamlandı: {finalPhase} (hedef: {targetRegion}).");
        }
        finally
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
        }
    }

    private static CancellationToken TestToken() => new(canceled: false);
}
