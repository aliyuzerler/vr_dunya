using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using LibreMetaverse;
using Microsoft.Extensions.Logging.Abstractions;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.OpenSimAdapter;
using OpenSimGateway.Tests;
using Xunit;
using OpenSimGateway.Domain.Sessions;
using SessionStatus = OpenSimGateway.Domain.Sessions.SessionStatus;
using ReconnectState = OpenSimGateway.Domain.Sessions.ReconnectState;

namespace OpenSimGateway.Tests;

/// <summary>
/// Faz 12 birim testleri — teleport komutları, TeleportProgress köprüsü, region
/// epoch sayacı ve suspend/resume oturum akışı. LMV argümanları sentetik üretilir
/// (public ctor'lar); gerçek grid teleportu env-gated GridLoginIntegrationTests
/// kalıbıyla ayrı koşulur (PHASE-12 §doğrulama).
/// </summary>

public sealed class TeleportCommandTests
{
    private static readonly Guid SessionId = new("447eee71-4f3b-4251-b033-71dfde1b1c46");

    private static string CommandJson(string type, string payload) =>
        $$"""
        {
          "commandId": "aabbccdd-1111-4222-8333-777788889900",
          "type": "{{type}}",
          "schemaVersion": 1,
          "sessionId": "{{SessionId}}",
          "sentAt": "2026-12-06T12:00:00Z",
          "payload": {{payload}}
        }
        """;

    [Fact]
    public async Task Gecerli_Teleport_Istegi_Region_Ile_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("teleport.request", """{"region":"Deneme Adası","x":128.5,"y":64,"z":21}"""));

        Assert.True(result.Accepted);
        var teleport = Assert.IsType<TeleportRequestCommand>(Assert.Single(fake.ExecutedCommands));
        Assert.Equal("Deneme Adası", teleport.Region);
        Assert.Equal(128.5, teleport.X);
        Assert.Equal(64, teleport.Y);
        Assert.Equal(21, teleport.Z);
    }

    [Fact]
    public async Task Teleport_Konum_Opsiyonel_Bos_Payload_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("teleport.request", """{"region":"TestDunya"}"""));

        Assert.True(result.Accepted);
        var teleport = Assert.IsType<TeleportRequestCommand>(Assert.Single(fake.ExecutedCommands));
        Assert.Null(teleport.X);
        Assert.Null(teleport.Y);
        Assert.Null(teleport.Z);
    }

    [Theory]
    [InlineData("""{"region":""}""")]
    [InlineData("""{"region":"   "}""")]
    [InlineData("""{"region":"çok-uzun-region-adı-bu-altmış-dört-karakteri-aşan-bir-region-adı-olsun-1234567890"}""")]
    [InlineData("{}")]
    [InlineData("""{"region":"X","x":"metin"}""")]
    [InlineData("""{"region":"X","y":1e400}""")]
    public async Task Gecersiz_Teleport_Payload_Reddilir(string payload)
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("teleport.request", payload));

        Assert.False(result.Accepted);
        Assert.Equal("VALIDATION_FAILED", result.RejectionCode);
        Assert.Empty(fake.ExecutedCommands);
    }

    [Fact]
    public async Task Teleport_Rate_Limit_6_Dk_Uygulanir()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var results = new List<CommandProcessingResult>();
        for (var i = 0; i < 7; i++)
        {
            results.Add(await service.ProcessAsync(SessionId, CommandJson("teleport.request", """{"region":"R"}""")));
        }

        Assert.Equal(6, results.Count(r => r.Accepted));
        var rejected = Assert.Single(results.Where(r => !r.Accepted));
        Assert.Equal("RATE_LIMITED", rejected.RejectionCode);
    }
}

public sealed class TeleportBridgeTests
{
    private static readonly Guid SessionId = new("447eee71-4f3b-4251-b033-71dfde1b1c46");

    private sealed class CollectingSink : IWorldEventSink
    {
        public ConcurrentQueue<WorldEvent> Events { get; } = new();

        public ValueTask PublishAsync(WorldEvent worldEvent, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(worldEvent);
            return ValueTask.CompletedTask;
        }
    }

    private static void InvokeHandler(LibreMetaverseEventBridge bridge, string handler, object?[] args) =>
        typeof(LibreMetaverseEventBridge)
            .GetMethod(handler, BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(bridge, args);

    private static JsonElement NextPayload(CollectingSink sink, string expectedType)
    {
        Assert.True(sink.Events.TryDequeue(out var worldEvent), "olay üretilmedi");
        Assert.Equal(expectedType, worldEvent.Type);
        return JsonDocument.Parse(JsonSerializer.Serialize(worldEvent.Payload)).RootElement;
    }

    [Theory]
    [InlineData(TeleportStatus.Start, "Requested", null)]
    [InlineData(TeleportStatus.Progress, "Progress", null)]
    [InlineData(TeleportStatus.Finished, "Finished", null)]
    [InlineData(TeleportStatus.Cancelled, "Cancelled", null)]
    public void Teleport_Fazlari_Sozlesme_Fazlarina_Eslenir(TeleportStatus status, string expectedPhase, string? unusedErrorCode)
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var args = new TeleportEventArgs("mesaj", status, TeleportFlags.Default);
        InvokeHandler(bridge, "OnTeleportProgress", [bridge, args]);

        var payload = NextPayload(sink, "teleport.state");
        Assert.Equal(expectedPhase, payload.GetProperty("phase").GetString());
        Assert.Equal("mesaj", payload.GetProperty("message").GetString());
    }

    [Fact]
    public void Teleport_Failed_Hata_Kodu_Siniflamasi_Ile_Gelir()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var args = new TeleportEventArgs("The destination region is full", TeleportStatus.Failed, TeleportFlags.Default);
        InvokeHandler(bridge, "OnTeleportProgress", [bridge, args]);

        var payload = NextPayload(sink, "teleport.state");
        Assert.Equal("Failed", payload.GetProperty("phase").GetString());
        Assert.Equal("DESTINATION_FULL", payload.GetProperty("errorCode").GetString());
    }

    [Theory]
    [InlineData("destination is full", "DESTINATION_FULL")]
    [InlineData("Access denied by region access list", "ACCESS_DENIED")]
    [InlineData("no region found with that name", "DESTINATION_NOT_FOUND")]
    [InlineData("teleport request timed out", "TELEPORT_TIMEOUT")]
    [InlineData("teleporting is not supported", "TELEPORT_UNSUPPORTED")]
    [InlineData("cannot reach the grid login service", "GRID_UNAVAILABLE")]
    [InlineData("mysterious failure", "TELEPORT_FAILED")]
    public void Hata_Mesaji_Sozlesmeli_Koda_Eslenir(string message, string expectedCode)
    {
        Assert.Equal(expectedCode, LibreMetaverseSessionAdapter.ClassifyTeleportFailure(message));
    }

    [Fact]
    public void Region_Epoch_Her_Baglantida_Artar_Ayni_Epoch_Tekrarinda_Ayni_Kalir()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var sim = new Simulator(client, new System.Net.IPEndPoint(System.Net.IPAddress.Loopback, 9000), 123_456UL, 256, 256);
        var connected = new SimConnectedEventArgs(sim);
        InvokeHandler(bridge, "OnSimConnected", [bridge, connected]);
        var first = NextPayload(sink, "world.region.joined");
        Assert.Equal(1, first.GetProperty("epoch").GetInt32());

        // SimChanged (region crossing): epoch artar, izleme tablosu temizlenir.
        var changed = new SimChangedEventArgs(sim);
        InvokeHandler(bridge, "OnSimChanged", [bridge, changed]);
        Assert.Empty(sink.Events); // SimChanged yayın üretmez (SimConnected yayınlar)

        // SimConnected(1) + SimChanged(2) + SimConnected(3): her yeni region bağlantısı/
        // değişimi epoch'u artırır — istemci sıra dışı artışta da yalnız "farklı"ya bakar.
        InvokeHandler(bridge, "OnSimConnected", [bridge, connected]);
        var second = NextPayload(sink, "world.region.joined");
        Assert.Equal(3, second.GetProperty("epoch").GetInt32());
    }
}

public sealed class ResumeFlowTests
{
    private sealed class NullSink : IWorldEventSink
    {
        public ValueTask PublishAsync(WorldEvent worldEvent, CancellationToken cancellationToken = default) => ValueTask.CompletedTask;
    }

    private static SessionService NewService(FakeOpenSimSessionAdapter adapter, InMemorySessionRepository repository) =>
        new(repository, adapter, NullLogger<SessionService>.Instance);

    private static async Task<AppSession> OpenActiveSessionAsync(SessionService service, FakeOpenSimSessionAdapter adapter)
    {
        adapter.NextResult = GridConnectionResult.Connected("11111111-2222-3333-4444-555555555555");
        return await service.OpenSessionAsync(
            new Guid("77777777-8888-9999-aaaa-bbbbbbbbbbbb"), "default", new NullSink(), CancellationToken.None);
    }

    [Fact]
    public async Task Suspend_Grace_Icinde_Ayni_Session_Ile_Resume_Edilir()
    {
        var adapter = new FakeOpenSimSessionAdapter { NextResumeResult = true };
        var repository = new InMemorySessionRepository();
        var service = NewService(adapter, repository);
        var user = new Guid("77777777-8888-9999-aaaa-bbbbbbbbbbbb");
        var session = await OpenActiveSessionAsync(service, adapter);

        await service.SuspendSessionAsync(session.Id, user, CancellationToken.None);

        // Grace içinde AYNI sessionId ile dönülürse: adapter bağlantısı korunur,
        // yeni login YOK (Begin çağrılmaz), Resumed=true.
        var (resumed, wasResumed) = await service.ResumeOrOpenSessionAsync(
            user, "default", session.Id, TimeSpan.FromSeconds(45), new NullSink(), CancellationToken.None);

        Assert.True(wasResumed);
        Assert.Equal(session.Id, resumed.Id);
        Assert.Equal(SessionStatus.Active, resumed.Status);
        Assert.Equal(ReconnectState.None, resumed.ReconnectState);
        Assert.Equal(session.Id, Assert.Single(adapter.ResumedSessions));
        Assert.Empty(adapter.EndedSessions); // resume'da grid logout YOK (kimlik sızıntısı/oturum sızıntısı önlenir)
    }

    [Fact]
    public async Task Grace_Asimi_Eski_Oturum_Kapatilir_Yeni_Login_Acilir()
    {
        var adapter = new FakeOpenSimSessionAdapter { NextResumeResult = true };
        var repository = new InMemorySessionRepository();
        var service = NewService(adapter, repository);
        var user = new Guid("77777777-8888-9999-aaaa-bbbbbbbbbbbb");
        var session = await OpenActiveSessionAsync(service, adapter);

        await service.SuspendSessionAsync(session.Id, user, CancellationToken.None);

        // Neredeyse sıfır grace: suspend artık aşılıyor → tam kapanış + yeni login.
        var (fresh, wasResumed) = await service.ResumeOrOpenSessionAsync(
            user, "default", session.Id, TimeSpan.FromTicks(1), new NullSink(), CancellationToken.None);

        Assert.False(wasResumed);
        Assert.NotEqual(session.Id, fresh.Id);
        Assert.Contains(session.Id, adapter.EndedSessions); // grid logout çağrıldı
    }

    [Fact]
    public async Task Adapter_Baglantisi_Yoksa_Resume_Duser_Guvenli_ReLogin_Yeni_Oturum()
    {
        var adapter = new FakeOpenSimSessionAdapter { NextResumeResult = false };
        var repository = new InMemorySessionRepository();
        var service = NewService(adapter, repository);
        var user = new Guid("77777777-8888-9999-aaaa-bbbbbbbbbbbb");
        var session = await OpenActiveSessionAsync(service, adapter);

        await service.SuspendSessionAsync(session.Id, user, CancellationToken.None);

        var (fresh, wasResumed) = await service.ResumeOrOpenSessionAsync(
            user, "default", session.Id, TimeSpan.FromSeconds(45), new NullSink(), CancellationToken.None);

        Assert.False(wasResumed);
        Assert.NotEqual(session.Id, fresh.Id);
        Assert.Contains(session.Id, adapter.EndedSessions); // boşa düşen askı gerçekten kapatıldı
    }

    [Fact]
    public async Task Baska_Kullanicinin_Session_Ile_Resume_Denenmez_Yeni_Login_Acılır()
    {
        var adapter = new FakeOpenSimSessionAdapter { NextResumeResult = true };
        var repository = new InMemorySessionRepository();
        var service = NewService(adapter, repository);
        var owner = new Guid("77777777-8888-9999-aaaa-bbbbbbbbbbbb");
        var session = await OpenActiveSessionAsync(service, adapter);
        await service.SuspendSessionAsync(session.Id, owner, CancellationToken.None);

        var attacker = new Guid("cccccccc-dddd-eeee-ffff-000000000000");
        var (fresh, wasResumed) = await service.ResumeOrOpenSessionAsync(
            attacker, "default", session.Id, TimeSpan.FromSeconds(45), new NullSink(), CancellationToken.None);

        Assert.False(wasResumed); // sahiplik denetimi: başka kullanıcının oturumu resume EDİLMEZ
        Assert.NotEqual(session.Id, fresh.Id);
        Assert.DoesNotContain(session.Id, adapter.ResumedSessions);
    }
}
