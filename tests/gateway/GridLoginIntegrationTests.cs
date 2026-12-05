using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.OpenSimAdapter;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// GERÇEK OpenSimulator grid entegrasyon testleri (Faz 03 — mock DEĞİL).
/// Yalnızca TEST_GRID_* ortam değişkenleri tanımlıyken koşar (TEST_DATABASE_URL
/// deseninin aynısı); tanımsızken açık SKIP mesajıyla geçer (sandbox/CI'da grid
/// yokken yanlış "başarılı" iddiası üretilmez — AGENTS.md §9).
///
/// Yerel grid kurulumu (sandbox): scripts/dev/opensim-setup.sh — OpenSimulator
/// 0.9.3.0 standalone, region TestDunya, http://127.0.0.1:9000/.
/// Koşum örneği:
///   TEST_GRID_LOGIN_URI=http://127.0.0.1:9000/ TEST_GRID_FIRST=Test \
///   TEST_GRID_LAST=Bir TEST_GRID_PASSWORD=test1234 dotnet test tests/gateway \
///     --filter GridLoginIntegration
/// </summary>
public sealed class GridLoginIntegrationTests(ITestOutputHelper output)
{
    private const string LoginUriEnv = "TEST_GRID_LOGIN_URI";
    private const string FirstEnv = "TEST_GRID_FIRST";
    private const string LastEnv = "TEST_GRID_LAST";
    private const string PasswordEnv = "TEST_GRID_PASSWORD";

    private static (string LoginUri, string First, string Last, string Password)? ReadGridEnv()
    {
        var uri = Environment.GetEnvironmentVariable(LoginUriEnv);
        var first = Environment.GetEnvironmentVariable(FirstEnv);
        var last = Environment.GetEnvironmentVariable(LastEnv);
        var password = Environment.GetEnvironmentVariable(PasswordEnv);
        if (string.IsNullOrWhiteSpace(uri) ||
            string.IsNullOrWhiteSpace(first) ||
            string.IsNullOrWhiteSpace(last) ||
            string.IsNullOrWhiteSpace(password))
        {
            return null;
        }
        return (uri, first, last, password);
    }

    /// <summary>Gerçek adapter'la test fabrikası (fake adapter KULLANILMAZ).</summary>
    private sealed class RealGridAppFactory : GatewayTestAppFactory
    {
        public string GridLoginUri { get; set; } = string.Empty;
        public string GridFirst { get; set; } = string.Empty;
        public string GridLast { get; set; } = string.Empty;
        public string GridPassword { get; set; } = string.Empty;

        public RealGridAppFactory()
        {
            UseFakeAdapter = false; // gerçek LibreMetaverse adapter'ı koşar
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseSetting("OpenSim:LoginUri", GridLoginUri);
            builder.ConfigureServices(services =>
            {
                // Bağlı OpenSim hesabı TEST_GRID_* değerlerinden çözülür (test double değil);
                // appsettings'teki DevAuth eşlemesinin yerine geçer.
                services.RemoveAll<IOpenSimCredentialStore>();
                services.AddSingleton<IOpenSimCredentialStore>(new FixedCredentialStore(
                    new OpenSimCredentials(GridFirst, GridLast, GridPassword)));
            });
        }
    }

    /// <summary>Tek sabit hesap döndüren iç test deposu (yalnız gerçek grid testlerinde).</summary>
    private sealed class FixedCredentialStore(OpenSimCredentials credentials) : IOpenSimCredentialStore
    {
        public OpenSimCredentials? Resolve(Guid appUserId, string openSimGridId) => credentials;
    }

    [Fact]
    public async Task Gercek_Grid_Login_Logout_Akimi()
    {
        var grid = ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine($"SKIP: {LoginUriEnv}/{FirstEnv}/{LastEnv}/{PasswordEnv} tanımlı değil — gerçek grid testi atlandı (yerel grid: scripts/dev/opensim-setup.sh).");
            return;
        }

        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = grid.Value.First,
            GridLast = grid.Value.Last,
            GridPassword = grid.Value.Password,
        };
        var token = await AuthTests.LoginAsync(factory);

        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        try
        {
            // Gerçek login sonucu sözleşmeye uygun ilk olay: Active/None (mock değil).
            var payload = firstEvent.GetProperty("payload");
            Assert.Equal("Active", payload.GetProperty("status").GetString());
            Assert.Equal("None", payload.GetProperty("reconnectState").GetString());
            output.WriteLine($"Gerçek grid login: oturum {sessionId} Active — ilk olay sözleşmeye uyuyor.");

            var session = factory.SessionRepository.FindById(sessionId);
            Assert.NotNull(session);
            Assert.Equal(Domain.Sessions.SessionStatus.Active, session!.Status);
            Assert.False(string.IsNullOrWhiteSpace(session.OpenSimAgentId), "Gerçek login agent kimliği üretmeli (mock değil).");

            // Redaksiyon: tüm yakalanan loglarda grid kimlik bilgisi / login URI'si / agent kimliği YOK.
            Assert.All(factory.LoggerProvider.Entries, entry =>
            {
                Assert.DoesNotContain(grid.Value.Password, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(grid.Value.LoginUri, entry.Message, StringComparison.Ordinal);
                Assert.DoesNotContain(session.OpenSimAgentId!, entry.Message, StringComparison.Ordinal);
            });
        }
        finally
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);
        }

        // Kapanışta gerçek grid logout'u: oturum Closed (adapter logout'u da koşar).
        for (var i = 0; i < 100; i++)
        {
            if (factory.SessionRepository.FindById(sessionId)?.Status == Domain.Sessions.SessionStatus.Closed)
            {
                break;
            }
            await Task.Delay(100);
        }
        Assert.Equal(Domain.Sessions.SessionStatus.Closed,
            factory.SessionRepository.FindById(sessionId)!.Status);
        output.WriteLine("Gerçek grid logout tamamlandı — oturum Closed.");
    }

    [Fact]
    public async Task Gercek_Grid_Yanlis_Parola_Reddedilir()
    {
        var grid = ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine($"SKIP: {LoginUriEnv}/{FirstEnv}/{LastEnv}/{PasswordEnv} tanımlı değil — gerçek grid testi atlandı.");
            return;
        }

        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = grid.Value.First,
            GridLast = grid.Value.Last,
            // Doğru hesap ama yanlış parola: login reddi → oturum Failed/Aborted.
            GridPassword = "yanlis-parola-test",
        };
        var token = await AuthTests.LoginAsync(factory);

        var (sessionId, firstEvent, ws) = await OpenAndReadFirstEventAsync(factory, token);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, "test bitti", cts.Token);

        var payload = firstEvent.GetProperty("payload");
        Assert.Equal("Failed", payload.GetProperty("status").GetString());
        Assert.Equal("Aborted", payload.GetProperty("reconnectState").GetString());
        output.WriteLine($"Gerçek grid yanlış parola reddi: oturum {sessionId} Failed — sahte başarı yok.");
    }

    private static async Task<(Guid SessionId, JsonElement FirstEvent, WebSocket Ws)> OpenAndReadFirstEventAsync(
        WebApplicationFactory<Program> factory,
        string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);

        var buffer = new byte[8192];
        var result = await ws.ReceiveAsync(new ArraySegment<byte>(buffer), cts.Token);
        Assert.True(result.EndOfMessage);
        var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
        return (Guid.Parse(JsonDocument.Parse(json).RootElement.GetProperty("sessionId").GetString()!),
            JsonDocument.Parse(json).RootElement.Clone(), ws);
    }
}
