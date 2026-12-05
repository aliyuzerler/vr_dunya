using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Ports;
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
/// Uçtan uca test fabrikası: Development ortamı + test double'lar.
/// Gerçek DB gerektiren senaryolar (migration) ayrı çalışır (bkz. MigrationTests).
/// </summary>
/// <summary>
/// AÇIKÇA ETİKETLENMİŞ TEST DOUBLE (AGENTS.md §9): WS/REST akış testlerinde gerçek
/// LibreMetaverse adapter'ının yerine geçer. Gerçek grid davranışının kanıtı
/// DEĞİLDİR — yalnız oturum durum makinesinin adapter sonuçlarına tepkisini
/// doğrular. Gerçek grid login/logout: GridLoginIntegrationTests (TEST_GRID_*
/// tanımlıyken gerçek OpenSimulator'a karşı koşar).
/// </summary>
public sealed class FakeOpenSimSessionAdapter : IOpenSimSessionAdapter
{
    /// <summary>Sonraki Begin çağrısının döndüreceği sonuç (varsayılan: NotAvailable — grid yok).</summary>
    public GridConnectionResult NextResult { get; set; } = GridConnectionResult.NotAvailable;

    /// <summary>EndGridConnectionAsync'e gelen oturum kimlikleri (logout çağrıldı mı doğrulaması).</summary>
    public List<Guid> EndedSessions { get; } = [];

    public Task<GridConnectionResult> BeginGridConnectionAsync(Guid sessionId, Guid appUserId, string openSimGridId, CancellationToken cancellationToken = default)
        => Task.FromResult(NextResult);

    public Task EndGridConnectionAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        EndedSessions.Add(sessionId);
        return Task.CompletedTask;
    }
}

public class GatewayTestAppFactory : WebApplicationFactory<Program>
{
    public InMemorySessionRepository SessionRepository { get; } = new();
    public CaptureLoggerProvider LoggerProvider { get; } = new();

    /// <summary>
    /// Varsayılan doğru: WS/REST testleri hızlı fake adapter'la koşar (gerçek grid'e
    /// gitmez). GridLoginIntegrationTests bunu false yapar ve gerçek adapter +
    /// TEST_GRID_* ortam değişkenlerini kullanır.
    /// </summary>
    public bool UseFakeAdapter { get; set; } = true;

    public FakeOpenSimSessionAdapter FakeAdapter { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(WebHostDefaults.EnvironmentKey, "Development");
        builder.ConfigureServices(services =>
        {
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
