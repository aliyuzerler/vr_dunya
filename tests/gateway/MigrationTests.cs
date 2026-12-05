using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using OpenSimGateway.Infrastructure.Persistence;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Migration testleri (prompts/02 "Testler": DB migration up/down veya güvenli
/// migration stratejisi). Offline bölüm: IMigrator ile up/down SQL metinleri
/// üretilip doğrulanır (bağlantı gerekmez). Entegrasyon bölümü: TEST_DATABASE_URL
/// tanımlıysa (CI'da postgres service) gerçek PostgreSQL'e up uygulanır, tablo
/// varlığı sorgulanır ve down script'i uygulanarak geri alınır.
/// Sandbox'ta PostgreSQL yoktur — entegrasyon bölümü SKIP ile raporlanır.
/// </summary>
public sealed class MigrationTests(ITestOutputHelper output)
{
    private const string EnvVar = "TEST_DATABASE_URL";

    private static (GatewayDbContext Db, IMigrator Migrator) CreateOffline()
    {
        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseNpgsql("Host=localhost;Port=5432;Database=opensim_gateway;Username=offline;Password=unused")
            .Options;
        var db = new GatewayDbContext(options);
        return (db, db.GetInfrastructure().GetRequiredService<IMigrator>());
    }

    [Fact]
    public void Up_Scripti_Sessions_Tablosunu_Olusturur()
    {
        var (_, migrator) = CreateOffline();
        var up = migrator.GenerateScript("0");

        Assert.Contains("CREATE TABLE", up);
        Assert.Contains("sessions", up);
        Assert.Contains("app_user_id", up);
        Assert.Contains("reconnect_state", up);
        Assert.Contains("ix_sessions_app_user_created", up);
        output.WriteLine($"Up script uzunluğu: {up.Length} karakter; gateway.sessions + index içeriyor.");
    }

    [Fact]
    public void Down_Scripti_Sessions_Tablosunu_Geri_Alinir_Olabilsin()
    {
        var (db, migrator) = CreateOffline();
        using (db)
        {
            var latest = db.Database.GetMigrations().Last();
            Assert.StartsWith("2026", latest, StringComparison.Ordinal); // InitialSessions

            var down = migrator.GenerateScript(latest, "0");

            Assert.Contains("DROP TABLE", down);
            Assert.Contains("sessions", down);
            output.WriteLine($"Down script uzunluğu: {down.Length} karakter; gateway.sessions DROP içeriyor.");
            output.WriteLine($"Down script tam içerik:{Environment.NewLine}{down}");
        }
    }

    [Fact]
    public async Task Gercek_DBde_Up_Ve_Down_Uygulanabilir()
    {
        var dbUrl = Environment.GetEnvironmentVariable(EnvVar);
        if (string.IsNullOrWhiteSpace(dbUrl))
        {
            output.WriteLine($"SKIP: {EnvVar} tanımsız — gerçek DB migration testi atlandı (sandbox'ta PostgreSQL yok; CI'da çalışır).");
            return;
        }

        var options = new DbContextOptionsBuilder<GatewayDbContext>()
            .UseNpgsql(dbUrl)
            .Options;
        await using var db = new GatewayDbContext(options);
        var migrator = db.GetInfrastructure().GetRequiredService<IMigrator>();

        // Temiz başlangıç: önce tam down (idempotent başlangıç için gerekirse yok sayılır)
        var latest = db.Database.GetMigrations().Last();
        try
        {
            await db.Database.ExecuteSqlRawAsync(migrator.GenerateScript(latest, "0"));
        }
        catch (Exception ex)
        {
            output.WriteLine($"Başlangıç down script'i uygulanamadı (muhtemelen ilk çalıştırma): {ex.GetType().Name}");
        }

        // UP: migration uygulanır
        await db.Database.MigrateAsync();

        Assert.True(await TableExistsAsync(db), "gateway.sessions tablosu oluşturulmalıydı.");
        output.WriteLine("UP: gateway.sessions tablosu gerçek PostgreSQL'de oluşturuldu.");

        // DOWN: üretilen down script'i uygulanır
        await db.Database.ExecuteSqlRawAsync(migrator.GenerateScript(latest, "0"));
        Assert.False(await TableExistsAsync(db), "gateway.sessions tablosu down sonrası kalmamalı.");
        output.WriteLine("DOWN: gateway.sessions tablosu gerçek PostgreSQL'de geri alındı.");
    }

    private static async Task<bool> TableExistsAsync(GatewayDbContext db)
    {
        // Not: sorgu "Value" takma adıyla BİTEN tek bir ifadedir; "AS \"Value\""
        // ekini sonda taşıdığımız için sorgunun kendisinde ';' bulunmamalı
        // (önceki hata: "...);  AS \"Value\"" → 42601 sözdizimi hatası).
        const string sql = """
            SELECT EXISTS (
                SELECT 1 FROM information_schema.tables
                WHERE table_schema = 'gateway' AND table_name = 'sessions'
            ) AS "Value"
            """;
        // Sabit sorgu metni, kullanıcı girdisi içermez (EF1003 bilgilendirmesi buna işaret eder).
#pragma warning disable EF1003
        return await db.Database.SqlQueryRaw<bool>(sql).FirstAsync();
#pragma warning restore EF1003
    }
}
