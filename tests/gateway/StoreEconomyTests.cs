using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Application.Store;
using OpenSimGateway.Infrastructure.Persistence;
using OpenSimGateway.Infrastructure.Store;
using OpenSimGateway.Domain.Store;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Faz 13 entegrasyon test fabrikası: GERÇEK SQLite veritabanı (dosya) üzerinde
/// gerçek migration + katalog seed'i ile cüzdan/mağaza uçlarını uçtan uca sınar
/// (unique idempotency, check constraint, transaction — Postgres davranışının
/// SQLite karşılığı; Postgres env-gated MigrationTests'te ayrıca doğrulanır).
/// Sandbox sağlayıcı açık/kapalı iki modda kurulur (üretim duvarı testi için).
/// </summary>
public sealed class StoreTestAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"store-tests-{Guid.NewGuid():N}.db");

    /// <summary>Sandbox topup/iade uçları açık mı (üretim duvarı testinde false).</summary>
    public bool SandboxTopupEnabled { get; init; } = true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("Environment", "Development");
        builder.UseSetting("Store:SandboxTopupEnabled", SandboxTopupEnabled ? "true" : "false");
        builder.UseSetting("Store:SandboxReceiptSigningKey", "test-store-signing-key-0123456789abcdef");

        builder.ConfigureServices(services =>
        {
            // Gerçek PostgreSQL bağlamı yerine dosya tabanlı SQLite (aynı DbContext,
            // aynı migration'lar): test süreçlerinde harici DB gerekmez ama ilişkisel
            // semantik (tekil dizin + check constraint + transaction) GERÇEK çalışır.
            // Not: AddDbContext yalnız options'ı değil IDbContextOptionsConfiguration
            // kaydını da ekler — o da temizlenmezse "iki sağlayıcı" hatası verir.
            services.RemoveAll<DbContextOptions<GatewayDbContext>>();
            services.RemoveAll<GatewayDbContext>();
            services.RemoveAll<DbContextOptions>();
            foreach (var stale in services.Where(d =>
                         d.ServiceType.IsGenericType
                         && d.ServiceType.GetGenericTypeDefinition().Name == "IDbContextOptionsConfiguration`1").ToList())
            {
                services.Remove(stale);
            }

            services.AddDbContext<GatewayDbContext>(options =>
                options.UseSqlite($"Data Source={_dbPath}"));

            // Oturum repository'si test double'ı (store testleri oturum tablosuna
            // dokunmaz; InMemory kalıbı Faz 02'den).
            services.RemoveAll<ISessionRepository>();
            services.AddSingleton<ISessionRepository>(new InMemorySessionRepository());
        });
    }

    /// <summary>
    /// Şemayı kurar + katalog seed'ini çalıştırır (host başlar). SQLite'ta şema
    /// modelden üretilir (EnsureCreated): Npgsql şablonlu migration'lar SQLite'a
    /// uygulanamaz; PostgreSQL'te migration doğrulaması env-gated MigrationTests
    /// (TEST_DATABASE_URL) kalır — AGENTS.md §9 dürüst ayrım.
    /// </summary>
    public async Task InitializeDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
        await db.Database.EnsureCreatedAsync();
        await CatalogSeeder.SeedAsync(db);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try
        {
            SqliteConnection.ClearAllPools();
            File.Delete(_dbPath);
        }
        catch
        {
            // geçici dosya temizliği en iyi çaba
        }
    }
}

/// <summary>
/// Faz 13 testleri — prompts/13 Testler: double spend / concurrent purchase,
/// idempotent transaction replay, invalid receipt, refund/revoke, client
/// tampering. Kabul: ledger tutarlı + audit edilebilir; istemci doğrudan
/// bakiye artıramaz; sandbox-only sınırlaması açık.
/// </summary>
public sealed class StoreEconomyTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static async Task<string> LoginAsync(WebApplicationFactory<Program> factory)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/dev/login", new
        {
            username = DevAuth.Username,
            password = DevAuth.Password,
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task<JsonElement> GetJsonAsync(HttpClient client, string path)
    {
        var response = await client.GetAsync(path);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object payload)
    {
        using var content = JsonContent.Create(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        return await client.SendAsync(request);
    }

    private static async Task<JsonElement> WalletAsync(HttpClient client)
    {
        var wallet = await GetJsonAsync(client, "/api/v1/wallet");
        return wallet;
    }

    [Fact]
    public async Task Cuzdan_Ilk_Erisimde_Bakiye_Sifir_Olusturulur()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));

        var wallet = await WalletAsync(client);

        Assert.Equal(0m, wallet.GetProperty("balance").GetDecimal());
        Assert.Equal("APP", wallet.GetProperty("currency").GetString());
        Assert.Empty(wallet.GetProperty("transactions").GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Sandbox_Topup_Bakiyeyi_Artirir_Ve_Defter_Dengeli_Kalir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));

        var topup = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 500m, idempotencyKey = "topup-1" });
        topup.EnsureSuccessStatusCode();
        var body = await topup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(500m, body.GetProperty("balance").GetDecimal());

        // Defter denetimi: bakiye = Σcredit − Σdebit (kabul: audit edilebilir).
        var wallet = await WalletAsync(client);
        var walletId = Guid.Parse(wallet.GetProperty("walletId").GetString()!);
        using (var scope = factory.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
            var entries = await repo.ListLedgerEntriesForWalletAsync(walletId);
            var credited = entries.Where(e => e.Direction == Domain.Wallet.LedgerDirection.Credit).Sum(e => e.Amount);
            var debited = entries.Where(e => e.Direction == Domain.Wallet.LedgerDirection.Debit).Sum(e => e.Amount);
            Assert.Equal(500m, credited - debited);
        }
    }

    [Fact]
    public async Task Topup_Idempotent_Replay_Bakiyeyi_Ikinci_Kez_Artirmaz()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));

        var first = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 300m, idempotencyKey = "replay-key" });
        first.EnsureSuccessStatusCode();
        var second = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 300m, idempotencyKey = "replay-key" });
        second.EnsureSuccessStatusCode();

        var wallet = await WalletAsync(client);
        Assert.Equal(300m, wallet.GetProperty("balance").GetDecimal()); // bir kez arttı
        Assert.Single(wallet.GetProperty("transactions").GetProperty("items").EnumerateArray()); // tek işlem kaydı
    }

    [Fact]
    public async Task Satin_Alma_Bakiyeden_Duser_Yetki_Verir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 1000m, idempotencyKey = "t1" });

        var purchase = await PostAsync(client, "/api/v1/store/purchase", new { sku = "neon-jacket", idempotencyKey = "p1" });
        purchase.EnsureSuccessStatusCode();
        var order = await purchase.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(240m, order.GetProperty("price").GetDecimal()); // fiyat SUNUCUDAN
        Assert.Equal(760m, order.GetProperty("balance").GetDecimal());
        Assert.Equal("Completed", order.GetProperty("status").GetString());

        // Katalogda sahiplik işareti + entitlements listesi.
        var catalog = await GetJsonAsync(client, "/api/v1/store/catalog");
        var jacket = catalog.GetProperty("products").EnumerateArray()
            .Single(p => p.GetProperty("sku").GetString() == "neon-jacket");
        Assert.True(jacket.GetProperty("owned").GetBoolean());

        var entitlements = await GetJsonAsync(client, "/api/v1/store/entitlements");
        Assert.Contains(entitlements.GetProperty("items").EnumerateArray(),
            e => e.GetProperty("sku").GetString() == "neon-jacket");
    }

    [Fact]
    public async Task Yetersiz_Bakiye_Reddedilir_Balance_Degismez()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 100m, idempotencyKey = "t1" });

        var purchase = await PostAsync(client, "/api/v1/store/purchase", new { sku = "midnight-cape", idempotencyKey = "p1" });

        Assert.Equal(System.Net.HttpStatusCode.Conflict, purchase.StatusCode);
        var error = await purchase.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("INSUFFICIENT_FUNDS", error.GetProperty("code").GetString());
        var wallet = await WalletAsync(client);
        Assert.Equal(100m, wallet.GetProperty("balance").GetDecimal()); // harcama yok
    }

    [Fact]
    public async Task Satin_Alma_Idempotent_Replay_Ayni_Siparisi_Donderur()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 1000m, idempotencyKey = "t1" });

        var first = await PostAsync(client, "/api/v1/store/purchase", new { sku = "wave-pro", idempotencyKey = "same-key" });
        first.EnsureSuccessStatusCode();
        var second = await PostAsync(client, "/api/v1/store/purchase", new { sku = "wave-pro", idempotencyKey = "same-key" });
        second.EnsureSuccessStatusCode();

        var o1 = await first.Content.ReadFromJsonAsync<JsonElement>();
        var o2 = await second.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(o1.GetProperty("orderId").GetString(), o2.GetProperty("orderId").GetString());

        // Tek harcama: bakiye yalnız bir kez düştü.
        var wallet = await WalletAsync(client);
        Assert.Equal(940m, wallet.GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task Double_Spend_Concurrent_Satin_Alma_Tek_Harcama_Birakir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var token = await LoginAsync(factory);
        var client1 = CreateClient(factory, token);
        var client2 = CreateClient(factory, token);
        await PostAsync(client1, "/api/v1/wallet/sandbox-topup", new { amount = 320m, idempotencyKey = "t1" });

        // Bakiye TEK pelerin bedeli: iki eşzamanlı satın alma denemesi
        // (concurrent purchase — prompts/13 Testler). Farklı idempotency anahtarları.
        var buy1 = PostAsync(client1, "/api/v1/store/purchase", new { sku = "midnight-cape", idempotencyKey = "race-1" });
        var buy2 = PostAsync(client2, "/api/v1/store/purchase", new { sku = "midnight-cape", idempotencyKey = "race-2" });
        var results = await Task.WhenAll(buy1, buy2);

        var statuses = results.Select(r => r.StatusCode).ToList();
        Assert.Contains(System.Net.HttpStatusCode.OK, statuses);
        Assert.Contains(System.Net.HttpStatusCode.Conflict, statuses); // double-spend reddi

        // Değişmezler: bakiye negatif değil + toplam harcama bakiyeyi aşmıyor.
        var wallet = await WalletAsync(client1);
        var balance = wallet.GetProperty("balance").GetDecimal();
        Assert.True(balance >= 0m, $"bakiye negatif: {balance}");
        Assert.Equal(0m, balance); // 320 − 320 = 0 (tek harcama)

        // Defter denetimi: her işlem tam bir debit+credit çifti (double-entry).
        using (var scope = factory.Services.CreateScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
            var walletBody = await WalletAsync(client1);
            var walletId = Guid.Parse(walletBody.GetProperty("walletId").GetString()!);
            var entries = await repo.ListLedgerEntriesForWalletAsync(walletId);
            // Wallet hesabı perspektifi: topup credit(1) + tek başarılı purchase debit(1).
            Assert.Equal(1, entries.Count(e => e.Direction == Domain.Wallet.LedgerDirection.Credit));
            Assert.Equal(1, entries.Count(e => e.Direction == Domain.Wallet.LedgerDirection.Debit));
        }
    }

    [Fact]
    public async Task Fiyat_Istemciden_Gonderilirse_Kati_Red_Client_Tampering()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 1000m, idempotencyKey = "t1" });

        // 1 krediye "midnight-cape" satın alma denemesi (gerçek fiyat 320): fiyat alanı
        // istemciden GELMEMELİ — gelse bile katı red. Sözleşme: fiyat yok.
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/store/purchase")
        {
            Content = new StringContent(
                """{"sku":"midnight-cape","idempotencyKey":"tamper-1","price":1}""",
                System.Text.Encoding.UTF8,
                "application/json"),
        };
        var response = await client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var error = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("VALIDATION_FAILED", error.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Gecersiz_Receipt_Kredi_Yuklemez()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();

        // Sağlayıcı düzeyi: doğrulanamayan receipt kredi üretemez (invalid receipt).
        var provider = new TamperingProvider();
        using var scope = factory.Services.CreateScope();
        var wallets = new WalletService(
            scope.ServiceProvider.GetRequiredService<IStoreRepository>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<WalletService>.Instance);
        var userId = Guid.NewGuid();

        await Assert.ThrowsAsync<StoreException>(() =>
            wallets.SandboxTopupAsync(userId, 500m, "bad-receipt-key", provider));

        // Bakiye değişmedi:
        var wallet = await wallets.GetOrCreateWalletAsync(userId);
        Assert.Equal(0m, wallet.Balance);
    }

    /// <summary>Bozuk/uydurma receipt döndüren sağlayıcı double'ı (yalnız bu test).</summary>
    private sealed class TamperingProvider : IPurchaseProvider
    {
        public string Name => "tampering";
        public bool IsRealMoneyProvider => false;

        public Task<TopupReceipt> CreateTopupAsync(Guid appUserId, decimal amount, string idempotencyKey, CancellationToken cancellationToken = default) =>
            Task.FromResult(new TopupReceipt("uydurma-receipt", amount));

        public Task<bool> VerifyReceiptAsync(string receipt, Guid appUserId, decimal amount, CancellationToken cancellationToken = default) =>
            Task.FromResult(false); // sunucu doğrulaması: geçersiz
    }

    [Fact]
    public async Task Iade_Bakiyeye_Doner_Yetkiyi_Alir_Ve_Idempotent()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 400m, idempotencyKey = "t1" });
        var purchase = await PostAsync(client, "/api/v1/store/purchase", new { sku = "starter-shades", idempotencyKey = "p1" });
        var order = await purchase.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = order.GetProperty("orderId").GetString()!;

        var refund = await PostAsync(client, $"/api/v1/store/orders/{orderId}/refund", new { reason = "provider_refund" });
        refund.EnsureSuccessStatusCode();
        var refundBody = await refund.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(400m, refundBody.GetProperty("balance").GetDecimal()); // tam iade

        // Yetki alındı:
        var entitlements = await GetJsonAsync(client, "/api/v1/store/entitlements");
        Assert.DoesNotContain(entitlements.GetProperty("items").EnumerateArray(),
            e => e.GetProperty("sku").GetString() == "starter-shades");

        // İkinci iade no-op (duplicate refund — Görev 8):
        var refund2 = await PostAsync(client, $"/api/v1/store/orders/{orderId}/refund", new { reason = "provider_refund" });
        refund2.EnsureSuccessStatusCode();
        var wallet = await WalletAsync(client);
        Assert.Equal(400m, wallet.GetProperty("balance").GetDecimal()); // iade iki kez artmadı
    }

    [Fact]
    public async Task Chargeback_Iade_Ile_Ayni_Yolu_Izler()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 400m, idempotencyKey = "t1" });
        var purchase = await PostAsync(client, "/api/v1/store/purchase", new { sku = "starter-shades", idempotencyKey = "p1" });
        var order = await purchase.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = order.GetProperty("orderId").GetString()!;

        var chargeback = await PostAsync(client, $"/api/v1/store/orders/{orderId}/refund", new { reason = "chargeback" });

        chargeback.EnsureSuccessStatusCode();
        var body = await chargeback.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Refunded", body.GetProperty("status").GetString());
        Assert.Equal(400m, body.GetProperty("balance").GetDecimal());
    }

    [Fact]
    public async Task Revoke_Yetkiyi_Alir_Bakiye_Iadesi_Yok()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 400m, idempotencyKey = "t1" });
        var purchase = await PostAsync(client, "/api/v1/store/purchase", new { sku = "starter-shades", idempotencyKey = "p1" });
        var order = await purchase.Content.ReadFromJsonAsync<JsonElement>();
        var orderId = order.GetProperty("orderId").GetString()!;
        // 400 − 40 = 360:
        Assert.Equal(360m, order.GetProperty("balance").GetDecimal());

        var revoke = await PostAsync(client, $"/api/v1/store/orders/{orderId}/revoke", new { });

        revoke.EnsureSuccessStatusCode();
        var wallet = await WalletAsync(client);
        Assert.Equal(360m, wallet.GetProperty("balance").GetDecimal()); // iade YOK
        var entitlements = await GetJsonAsync(client, "/api/v1/store/entitlements");
        Assert.DoesNotContain(entitlements.GetProperty("items").EnumerateArray(),
            e => e.GetProperty("sku").GetString() == "starter-shades");
    }

    [Fact]
    public async Task Sahiplik_Baskasinin_Siparisi_Iade_Edilemez()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        using var scope = factory.Services.CreateScope();
        var store = new PurchaseService(
            scope.ServiceProvider.GetRequiredService<IStoreRepository>(),
            scope.ServiceProvider.GetRequiredService<WalletService>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<PurchaseService>.Instance);

        var owner = Guid.NewGuid();
        var attacker = Guid.NewGuid();
        var wallets = scope.ServiceProvider.GetRequiredService<WalletService>();
        var sandboxProvider = scope.ServiceProvider.GetRequiredService<IPurchaseProvider>();
        await wallets.SandboxTopupAsync(owner, 400m, "ownership-t1", sandboxProvider);
        var order = await store.PurchaseAsync(owner, "starter-shades", "ownership-p1");

        // Başka kullanıcı iade DENEYEMEZ: sipariş onun için "yok"tur (404 aynı).
        var ex = await Assert.ThrowsAsync<StoreException>(() =>
            store.RefundAsync(attacker, order.Id, "provider_refund"));
        Assert.Equal("ORDER_NOT_FOUND", ex.Code);
    }

    [Fact]
    public async Task Sandbox_Kapali_Iken_Topup_Ve_Iade_Uretim_Duvari_Reddi()
    {
        await using var factory = new StoreTestAppFactory { SandboxTopupEnabled = false };
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));

        var topup = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 500m, idempotencyKey = "t1" });

        Assert.Equal(System.Net.HttpStatusCode.Conflict, topup.StatusCode);
        var error = await topup.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("PROVIDER_UNAVAILABLE", error.GetProperty("code").GetString());

        var wallet = await WalletAsync(client);
        Assert.Equal(0m, wallet.GetProperty("balance").GetDecimal()); // kredi YOK
    }

    [Fact]
    public async Task Topup_Tutar_Sinirlari_Reddedilir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));

        var zero = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 0m, idempotencyKey = "z" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, zero.StatusCode);

        var huge = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 100_001m, idempotencyKey = "h" });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, huge.StatusCode);
    }

    [Fact]
    public async Task Defter_Dengesi_Butun_Akis_Sonrasi_Tutarli_Audit_Edilebilir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory));
        await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 1000m, idempotencyKey = "t1" });
        await PostAsync(client, "/api/v1/store/purchase", new { sku = "neon-jacket", idempotencyKey = "p1" });
        await PostAsync(client, "/api/v1/store/purchase", new { sku = "wave-pro", idempotencyKey = "p2" });
        var walletBody = await WalletAsync(client);
        var balance = walletBody.GetProperty("balance").GetDecimal(); // 1000-240-60=700
        Assert.Equal(700m, balance);

        // Defter denetimi (wallet HESABI perspektifi): topup credit, satın
        // almalar debit; (credit−debit) toplamı bakiyeye eşit — kabul: tutarlı
        // + audit edilebilir. (double-entry'in diğer satırı system hesabındadır.)
        using var scope = factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<IStoreRepository>();
        var walletId = Guid.Parse(walletBody.GetProperty("walletId").GetString()!);
        var entries = await repo.ListLedgerEntriesForWalletAsync(walletId);
        Assert.Equal(1, entries.Count(e => e.Direction == Domain.Wallet.LedgerDirection.Credit)); // topup
        Assert.Equal(2, entries.Count(e => e.Direction == Domain.Wallet.LedgerDirection.Debit)); // p1+p2
        var credited = entries.Where(e => e.Direction == Domain.Wallet.LedgerDirection.Credit).Sum(e => e.Amount);
        var debited = entries.Where(e => e.Direction == Domain.Wallet.LedgerDirection.Debit).Sum(e => e.Amount);
        Assert.Equal(balance, credited - debited); // 1000 − 300 = 700

        // Wallet hesabında her işlem referansı TEK satırdır (aynı ref ikinci satır
        // üretemez — ux_ledger_entries_ref_direction tekil dizini).
        var refGroups = entries.GroupBy(e => e.TransactionReference);
        Assert.All(refGroups, g => Assert.Equal(1, g.Count()));
        Assert.Equal(3, refGroups.Count()); // topup + iki satın alma
    }
}
