using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using OpenSimGateway.Application.Ports;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Oturum durum makinesinin adapter sonuçlarına tepkisi (Faz 03) — AÇIKÇA
/// ETİKETLENMİŞ FAKE ADAPTER ile (GatewayTestAppFactory.FakeAdapter; gerçek
/// grid davranışı DEĞİLDİR — AGENTS.md §9). Gerçek grid login/logout:
/// GridLoginIntegrationTests (TEST_GRID_* tanımlıyken).
///
/// Beklenen geçişler (docs/contracts/WEBSOCKET.md durum makinesi):
///   Connected → Active / None (+ domain'de OpenSimAgentId)
///   Rejected  → Failed / Aborted
///   NotAvailable / TemporarilyFailed / LimitReached → AwaitingGrid / Pending
/// </summary>
public sealed class GridSessionFlowTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task Baglanti_Basarili_Ilk_Olay_Active_None_Ve_Agent_Kimligi_Domende()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected("33333333-3333-4333-8333-333333333333");
        var token = await AuthTests.LoginAsync(factory);

        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        try
        {
            var payload = firstEvent.GetProperty("payload");
            Assert.Equal("Active", payload.GetProperty("status").GetString());
            Assert.Equal("None", payload.GetProperty("reconnectState").GetString());

            var session = factory.SessionRepository.FindById(sessionId);
            Assert.NotNull(session);
            Assert.Equal(Domain.Sessions.SessionStatus.Active, session!.Status);
            Assert.Equal(Domain.Sessions.ReconnectState.None, session.ReconnectState);
            Assert.Equal("33333333-3333-4333-8333-333333333333", session.OpenSimAgentId);
        }
        finally
        {
            using var cts = new CancellationTokenSource(TestTimeout);
            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
        }

        // Kapanış: oturum Closed VE adapter'a logout (End) çağrısı gitmiş olmalı.
        await WaitForStatusAsync(factory, sessionId, Domain.Sessions.SessionStatus.Closed);
        Assert.Contains(sessionId, factory.FakeAdapter.EndedSessions);
    }

    [Fact]
    public async Task Grid_Reddi_Ilk_Olay_Failed_Aborted_Dir()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Rejected;
        var token = await AuthTests.LoginAsync(factory);

        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);

        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("Failed", payload.GetProperty("status").GetString());
        Assert.Equal("Aborted", payload.GetProperty("reconnectState").GetString());

        var session = factory.SessionRepository.FindById(sessionId);
        Assert.NotNull(session);
        Assert.Equal(Domain.Sessions.SessionStatus.Failed, session!.Status);
    }

    [Theory]
    [InlineData(GridConnectionOutcome.NotAvailable)]
    [InlineData(GridConnectionOutcome.TemporarilyFailed)]
    [InlineData(GridConnectionOutcome.LimitReached)]
    public async Task Kurtarilabilir_Sonuclar_Oturumu_AwaitingGrid_Pending_Brakir(GridConnectionOutcome outcome)
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = new GridConnectionResult(outcome);
        var token = await AuthTests.LoginAsync(factory);

        // Oturumun kapanış ÖNCESİ durumu: ilk olay ve repository kaydı AwaitingGrid/Pending.
        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("AwaitingGrid", payload.GetProperty("status").GetString());
        Assert.Equal("Pending", payload.GetProperty("reconnectState").GetString());

        var session = factory.SessionRepository.FindById(sessionId);
        Assert.NotNull(session);
        Assert.Equal(Domain.Sessions.SessionStatus.AwaitingGrid, session!.Status);
        Assert.Equal(Domain.Sessions.ReconnectState.Pending, session.ReconnectState);
        Assert.Null(session.OpenSimAgentId);

        // WS kapanışı: oturum Closed olur (beklenen yaşam döngüsü).
        using var cts = new CancellationTokenSource(TestTimeout);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
        await WaitForStatusAsync(factory, sessionId, Domain.Sessions.SessionStatus.Closed);
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────────

    private static async Task<(Guid SessionId, JsonElement FirstEvent, WebSocket Ws)> OpenAndReadFirstEventAsync(
        WebApplicationFactory<Program> factory,
        string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TestTimeout);
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);

        var buffer = new byte[8192];
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        Assert.True(result.EndOfMessage);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        return (Guid.Parse(JsonDocument.Parse(json).RootElement.GetProperty("sessionId").GetString()!),
            JsonDocument.Parse(json).RootElement.Clone(), ws);
    }

    private static async Task WaitForStatusAsync(GatewayTestAppFactory factory, Guid sessionId, Domain.Sessions.SessionStatus expected)
    {
        for (var i = 0; i < 50; i++)
        {
            if (factory.SessionRepository.FindById(sessionId)?.Status == expected)
            {
                return;
            }
            await Task.Delay(50);
        }
        Assert.Fail($"Oturum beklenen sürede {expected} durumuna geçmedi.");
    }

    // ── Faz 08: session.state payload'unda agentId (sözleşme: session-state.schema.json) ──

    [Fact]
    public async Task IlkOlay_AgentId_GridBaglaninca_Dolu()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.Connected("33333333-3333-4333-8333-333333333333");
        var token = await AuthTests.LoginAsync(factory);

        var (_, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", CancellationToken.None);

        Assert.Equal("session.state", firstEvent.GetProperty("type").GetString());
        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("Active", payload.GetProperty("status").GetString());
        Assert.Equal("33333333-3333-4333-8333-333333333333", payload.GetProperty("agentId").GetString());
    }

    [Fact]
    public async Task IlkOlay_AgentId_GridYokken_Null()
    {
        await using var factory = new GatewayTestAppFactory();
        factory.FakeAdapter.NextResult = GridConnectionResult.NotAvailable;
        var token = await AuthTests.LoginAsync(factory);

        var (_, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", CancellationToken.None);

        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("AwaitingGrid", payload.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, payload.GetProperty("agentId").ValueKind);
    }
}
