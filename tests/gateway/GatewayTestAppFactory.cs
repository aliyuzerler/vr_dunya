using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Assets;
using OpenSimGateway.Application.Inventory;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OpenSimGateway.Infrastructure.Persistence;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Test amaçlı bellek-içi oturum repository'si — AÇIKÇA ETİKETLENMİŞ TEST
/// DOUBLE (AGENTS.md §9: mock gerçek entegrasyon gibi sunulmaz). Sandbox'ta
/// PostgreSQL yoktur; gerçek EF/PostgreSQL repository'sinin yerini yalnız
/// uçtan uca WS/REST akış testlerinde alır. Gerçek DB entegrasyon testi:
/// MigrationTests + CI postgres service (TEST_DATABASE_URL tanımlıyken çalışır).
/// </summary>
public sealed class InMemorySessionRepository : ISessionRepository
{
    private readonly ConcurrentDictionary<Guid, AppSession> _sessions = new();

    public Task AddAsync(AppSession session, CancellationToken cancellationToken = default)
    {
        _sessions[session.Id] = session;
        return Task.CompletedTask;
    }

    public Task<AppSession?> FindForOwnerAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default) =>
        Task.FromResult(_sessions.TryGetValue(sessionId, out var s) && s.AppUserId == ownerAppUserId ? s : null);

    public Task<IReadOnlyList<AppSession>> ListForOwnerAsync(Guid ownerAppUserId, int take = 20, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<AppSession>>(
            _sessions.Values
                .Where(s => s.AppUserId == ownerAppUserId)
                .OrderByDescending(s => s.CreatedAt)
                .Take(take)
                .ToList());

    public Task SaveAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

    public AppSession? FindById(Guid sessionId) => _sessions.TryGetValue(sessionId, out var s) ? s : null;
}

/// <summary>Testte tüm log kayıtlarını yakalayan sağlayıcı (redaction testleri için).</summary>
public sealed class CaptureLoggerProvider : ILoggerProvider
{
    private readonly ConcurrentQueue<LogEntry> _entries = new();

    public IReadOnlyList<LogEntry> Entries => _entries.ToList();

    public ILogger CreateLogger(string categoryName) => new CaptureLogger(categoryName, _entries);

    public void Dispose() { }

    public sealed record LogEntry(string Category, LogLevel Level, string Message);

    private sealed class CaptureLogger(string category, ConcurrentQueue<LogEntry> queue) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            queue.Enqueue(new LogEntry(category, logLevel, formatter(state, exception)));
    }
}

/// <summary>
/// AÇIKÇA ETİKETLENMİŞ TEST DOUBLE (AGENTS.md §9): WS/REST akış testlerinde gerçek
/// LibreMetaverse adapter'ının yerine geçer. Gerçek grid davranışının kanıtı
/// DEĞİLDİR — yalnız oturum durum makinesinin adapter sonuçlarına tepkisini ve
/// komut hattının davranışını doğrular. Gerçek grid login/logout + olay akışı:
/// GridLoginIntegrationTests (TEST_GRID_* tanımlıyken gerçek OpenSimulator'a karşı koşar).
/// </summary>
public sealed class FakeOpenSimSessionAdapter : IOpenSimSessionAdapter
{
    /// <summary>Sonraki Begin çağrısının döndüreceği sonuç (varsayılan: NotAvailable — grid yok).</summary>
    public GridConnectionResult NextResult { get; set; } = GridConnectionResult.NotAvailable;

    /// <summary>EndGridConnectionAsync'e gelen oturum kimlikleri (logout çağrıldı mı doğrulaması).</summary>
    public List<Guid> EndedSessions { get; } = [];

    /// <summary>ExecuteCommandAsync'e gelen doğrulanmış komutlar (yürütme doğrulaması).</summary>
    public List<WorldCommand> ExecutedCommands { get; } = [];

    /// <summary>Sonraki komut yürütme sonucu (varsayılan: Accepted).</summary>
    public CommandOutcome NextCommandOutcome { get; set; } = CommandOutcome.Accepted;

    /// <summary>TryResumeGridConnectionAsync'in döndüreceği sonuç (varsayılan: true — bağlantı yaşıyor).</summary>
    public bool NextResumeResult { get; set; } = true;

    /// <summary>TryResumeGridConnectionAsync'e gelen oturum kimlikleri (resume akışı doğrulaması).</summary>
    public List<Guid> ResumedSessions { get; } = [];

    /// <summary>
    /// Test kancası: Begin sırasında olay havuzuna test olayları yayınlar
    /// (gerçek adapter'ın login sonrası olay akışının yerini alan, bu teste özgü
    /// kurulan görüngüdür — gerçek grid davranışı iddiası taşımaz). Gerçek
    /// adapter'daki gibi olaylar oturum kimliğiyle damgalanır.
    /// </summary>
    public Func<Guid, IWorldEventSink, CancellationToken, Task>? OnBeginAsync { get; set; }

    public async Task<GridConnectionResult> BeginGridConnectionAsync(Guid sessionId, Guid appUserId, string openSimGridId, IWorldEventSink events, CancellationToken cancellationToken = default)
    {
        if (OnBeginAsync is { } hook)
        {
            await hook(sessionId, events, cancellationToken);
        }

        return NextResult;
    }

    public Task EndGridConnectionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        EndedSessions.Add(sessionId);
        return Task.CompletedTask;
    }

    public Task<bool> TryResumeGridConnectionAsync(Guid sessionId, IWorldEventSink events, CancellationToken cancellationToken = default)
    {
        ResumedSessions.Add(sessionId);
        return Task.FromResult(NextResumeResult);
    }

    public Task<CommandOutcome> ExecuteCommandAsync(Guid sessionId, WorldCommand command, CancellationToken cancellationToken = default)
    {
        ExecutedCommands.Add(command);
        return Task.FromResult(NextCommandOutcome);
    }
}

/// <summary>
/// Gerçek adapter'la test fabrikası (fake adapter KULLANILMAZ): TEST_GRID_* ortam
/// değerleriyle gerçek OpenSimulator'a bağlanır. İki kullanıcı senaryolarında
/// GridUseDevAuthCredentials=true iken hesaplar appsettings.Development.json'daki
/// DevAuth eşlemesinden (devuser→Test Bir, devuser2→Iki Kisilik) çözülür.
/// </summary>
public class RealGridAppFactory : GatewayTestAppFactory
{
    public string GridLoginUri { get; set; } = string.Empty;
    public string GridFirst { get; set; } = string.Empty;
    public string GridLast { get; set; } = string.Empty;
    public string GridPassword { get; set; } = string.Empty;

    /// <summary>true: TEST_GRID_* hesabı tüm kullanıcılara sabitlenir (tek kullanıcılı testler);
    /// false: DevAuth kullanıcı eşlemesi kullanılır (iki kullanıcılı testler).</summary>
    public bool GridUseFixedCredentials { get; set; } = true;

    public RealGridAppFactory()
    {
        UseFakeAdapter = false; // gerçek LibreMetaverse adapter'ı koşar
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("OpenSim:LoginUri", GridLoginUri);
        // Faz 12: test fabrikasında resume bağışı KAPALI — WS kapanışı tam
        // kapanıştır (eski davranış; resume akışı kendi testinde açılır).
        builder.UseSetting("Gateway:ReconnectGraceSeconds", "0");
        if (GridUseFixedCredentials)
        {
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
}

/// <summary>Tek sabit hesap döndüren iç test deposu (yalnız gerçek grid testlerinde).</summary>
internal sealed class FixedCredentialStore(OpenSimCredentials credentials) : IOpenSimCredentialStore
{
    public OpenSimCredentials? Resolve(Guid appUserId, string openSimGridId) => credentials;
}

/// <summary>
/// AÇIKÇA ETİKETLENMİŞ TEST DOUBLE (AGENTS.md §9): asset içerik kaynağı —
/// canlı grid prim→GLB hattının (LibreMetaverseAssetContentSource) yerine geçer.
/// Çağrı sayacı cache isabeti doğrulaması için tutulur.
/// </summary>
public sealed class FakeAssetContentSource : IAssetContentSource
{
    public int Calls { get; private set; }

    /// <summary>Asset sonucu üreten kancası; null ise NotFound.</summary>
    public Func<Guid, Guid, AssetFetchResult>? Handler { get; set; }

    /// <summary>Kaynakta gecikme simülasyonu (timeout testi için).</summary>
    public TimeSpan? Delay { get; set; }

    public async Task<AssetFetchResult> GetGlbAsync(Guid sessionId, Guid assetId, CancellationToken cancellationToken = default)
    {
        Calls++;
        if (Delay is { } delay)
        {
            await Task.Delay(delay, cancellationToken);
        }

        return Handler is null ? AssetFetchResult.NotFound() : Handler(sessionId, assetId);
    }
}

/// <summary>
/// AÇIKÇA ETİKETLENMİŞ TEST DOUBLE (AGENTS.md §9): envanter kaynağı —
/// LibreMetaverse Store + FolderContentsAsync hattının yerine geçer.
/// </summary>
public sealed class FakeInventorySource : IInventorySource
{
    public int Calls { get; private set; }

    /// <summary>Klasör sonucu üreten kancası; null ise NotFound.</summary>
    public Func<Guid, Guid?, InventoryFetchResult>? Handler { get; set; }

    public Task<InventoryFetchResult> GetFolderAsync(Guid sessionId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(
            Handler is null
                ? InventoryFetchResult.NotFound()
                : Handler(sessionId, folderId));
    }
}

/// <summary>Host kurulurken SQLite şemasını oluşturur (test fabrikaları için).</summary>
public sealed class SqliteSchemaStartupFilter : IStartupFilter
{
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        using var scope = app.ApplicationServices.CreateScope();
        scope.ServiceProvider.GetRequiredService<GatewayDbContext>().Database.EnsureCreated();
        next(app);
    };
}

public class GatewayTestAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"gw-tests-{Guid.NewGuid():N}.db");

    /// <summary>
    /// Faz 14: SQLite dosya veritabanı kullanılsın mı (varsayılan evet — WS ban
    /// denetimi moderation tablolarına dokunur). Readiness testi DB'siz senaryoyu
    /// sınadığından kapatır: gerçek Npgsql bağlantı dizesiyle Unhealthy yolu korunur.
    /// </summary>
    public bool UseSqliteDatabase { get; set; } = true;

    public InMemorySessionRepository SessionRepository { get; } = new();
    public CaptureLoggerProvider LoggerProvider { get; } = new();

    /// <summary>
    /// Varsayılan doğru: WS/REST testleri hızlı fake adapter'la koşar (gerçek grid'e
    /// gitmez). GridLoginIntegrationTests bunu false yapar ve gerçek adapter +
    /// TEST_GRID_* ortam değişkenlerini kullanır.
    /// </summary>
    public bool UseFakeAdapter { get; set; } = true;

    public FakeOpenSimSessionAdapter FakeAdapter { get; } = new();

    /// <summary>Faz 12: WS kapanışında resume bağışı (saniye). 0 = resume kapalı (tam kapanış).</summary>
    public int ReconnectGraceSeconds { get; set; } = 0;

    /// <summary>Faz 08: asset içerik kaynağı test double'ı (varsayılan açıksa kullanılır).</summary>
    public bool UseFakeAssetSource { get; set; } = true;

    public FakeAssetContentSource FakeAssets { get; } = new();

    /// <summary>Faz 10: envanter kaynağı test double'ı (varsayılan açıksa kullanılır).</summary>
    public bool UseFakeInventorySource { get; set; } = true;

    public FakeInventorySource FakeInventory { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
        // Faz 12: test fabrikasında resume bağışı varsayılan KAPALI — WS kapanışı tam
        // kapanıştır. Resume WS testi bu ayarı instance üzerinden açar (> 0).
        builder.UseSetting("Gateway:ReconnectGraceSeconds", ReconnectGraceSeconds.ToString());
        builder.ConfigureServices(services =>
        {
            // Faz 14: WS ban denetimi ModerationService → EF repo → DbContext'e
            // dokunur. PostgreSQL sandbox'ta yok: aynı DbContext'i SQLite dosyaya
            // çevir (StoreEconomyTests düzeni; tekil dizin/check/transaction gerçek
            // çalışır; Postgres doğrulaması env-gated MigrationTests'te).
            if (UseSqliteDatabase)
            {
                services.RemoveAll<DbContextOptions<GatewayDbContext>>();
                services.RemoveAll<GatewayDbContext>();
                services.RemoveAll<DbContextOptions>();
                foreach (var stale in services.Where(d =>
                             d.ServiceType.IsGenericType
                             && d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1").ToList())
                {
                    services.Remove(stale);
                }

                services.AddDbContext<GatewayDbContext>(options => options.UseSqlite($"Data Source={_dbPath}"));

                // SQLite şeması host kurulurken hazır olsun (tablo yoksa 500 üretmesin).
                services.AddSingleton<IStartupFilter, SqliteSchemaStartupFilter>();
            }

            // ISessionRepository'yi test double ile değiştir (yukarıdaki etiket notu).
            services.RemoveAll<ISessionRepository>();
            services.AddSingleton<ISessionRepository>(SessionRepository);

            // Tüm logları yakala (redaction testleri).
            services.AddSingleton<ILoggerProvider>(LoggerProvider);

            if (UseFakeAdapter)
            {
                // Gerçek LibreMetaverse adapter'ını etiketli fake ile değiştir:
                // testler gerçek grid login'i denemez (yavaş + ortama bağlı olurdu).
                services.RemoveAll<IOpenSimSessionAdapter>();
                services.AddSingleton<IOpenSimSessionAdapter>(FakeAdapter);
            }

            if (UseFakeAssetSource)
            {
                // Gerçek prim→GLB kaynağını etiketli fake ile değiştir (sandbox'ta grid yok).
                services.RemoveAll<IAssetContentSource>();
                services.AddSingleton<IAssetContentSource>(FakeAssets);
            }

            if (UseFakeInventorySource)
            {
                // Gerçek envanter kaynağını etiketli fake ile değiştir (sandbox'ta grid yok).
                services.RemoveAll<IInventorySource>();
                services.AddSingleton<IInventorySource>(FakeInventory);
            }
        });
    }
}

public static class DevAuth
{
    public const string Username = "devuser";
    public const string Password = "dev-local-pass";
    public static readonly Guid AppUserId = new("11111111-1111-4111-8111-111111111111");
    public const string Username2 = "devuser2";
    public const string Password2 = "dev-local-pass-2";
    public static readonly Guid AppUserId2 = new("22222222-2222-4222-8222-222222222222");
}
