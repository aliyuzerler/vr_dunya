using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Xunit.Abstractions;
using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Infrastructure.Persistence;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// Faz 14 testleri — prompts/14 Testler: report submission and moderation
/// status, moderator role isolation, blocked users cannot interact (chat
/// görünürlüğü + arkadaşlık teklifi), account deletion/retention, appeal.
/// RBAC: moderator kullanıcısı dev auth'tan (mod/mod-parola-dev-only) token'a
/// "app_role" claim'i ile taşınır.
/// </summary>
public sealed class ModerationTests(ITestOutputHelper output)
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private static async Task<string> LoginAsync(WebApplicationFactory<Program> factory, string username, string password)
    {
        using var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/dev/login", new { username, password });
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

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object payload)
    {
        using var content = JsonContent.Create(payload);
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = content };
        return await client.SendAsync(request);
    }

    // dev kullanıcıları (appsettings.Development.json): normal + moderator.
    private const string NormalUsername = "devuser";
    private const string NormalPassword = "dev-local-pass";
    private const string ModUsername = "mod";
    private const string ModPassword = "mod-parola-dev-only";

    [Fact]
    public async Task Rapor_Gonderilir_Durum_Takip_Edilir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var userClient = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));

        var report = await PostAsync(userClient, "/api/v1/moderation/reports", new
        {
            targetType = "User",
            targetReference = "agent-uuid-1234",
            reasonCode = "Harassment",
            description = "Sohbette taciz içerikli mesajlar gönderiyor.",
        });
        report.EnsureSuccessStatusCode();
        var body = await report.Content.ReadFromJsonAsync<JsonElement>();
        var caseId = body.GetProperty("caseId").GetString()!;
        Assert.Equal("Open", body.GetProperty("status").GetString());

        // Şeffaf durum: kullanıcının kendi rapor listesinde görünür.
        var myReports = await userClient.GetFromJsonAsync<JsonElement>("/api/v1/moderation/reports");
        var item = myReports.GetProperty("items").EnumerateArray().Single();
        Assert.Equal(caseId, item.GetProperty("caseId").GetString());

        // Geçersiz gerekçe kodu katalog dışı → 400 (serbest gerekçe yok).
        var badReport = await PostAsync(userClient, "/api/v1/moderation/reports", new
        {
            targetType = "User",
            targetReference = "agent-uuid-1234",
            reasonCode = "UydurmaKod",
            description = "x",
        });
        Assert.Equal(HttpStatusCode.BadRequest, badReport.StatusCode);
    }

    [Fact]
    public async Task Moderator_Rol_Izolasyonu_Normal_Kullanici_403()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var userToken = await LoginAsync(factory, NormalUsername, NormalPassword);
        var modToken = await LoginAsync(factory, ModUsername, ModPassword);
        var userClient = CreateClient(factory, userToken);
        var modClient = CreateClient(factory, modToken);

        // Normal kullanıcı vaka kuyruğunu GÖREMEZ (RBAC — Görev 6).
        var asUser = await userClient.GetAsync("/api/v1/moderation/cases");
        Assert.Equal(HttpStatusCode.Forbidden, asUser.StatusCode);

        // Moderator kuyruğu görür (boş liste dürüst döner).
        var asMod = await modClient.GetAsync("/api/v1/moderation/cases");
        Assert.Equal(HttpStatusCode.OK, asMod.StatusCode);
        Assert.Equal(0, (await asMod.Content.ReadFromJsonAsync<JsonElement>())
            .GetProperty("items").EnumerateArray().Count());
    }

    [Fact]
    public async Task Moderator_Eylemleri_Audit_Trail_Without_Not_Kati_Red()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var userToken = await LoginAsync(factory, NormalUsername, NormalPassword);
        var modToken = await LoginAsync(factory, ModUsername, ModPassword);
        var userClient = CreateClient(factory, userToken);
        var modClient = CreateClient(factory, modToken);

        var report = await PostAsync(userClient, "/api/v1/moderation/reports", new
        {
            targetType = "User",
            targetAppUserId = "22222222-2222-4222-8222-222222222222",
            reasonCode = "Spam",
            description = "Sürekli spam içerikli mesaj.",
        });
        var caseId = (await report.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetString()!;

        // Keyfi işlem engeli (Görev 8): notsuz eylem reddedilir.
        var noNotes = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions", new { action = "Claim" });
        Assert.Equal(HttpStatusCode.BadRequest, noNotes.StatusCode);

        // Geçerli Claim + Dismiss: audit zincirine yazılır.
        var claim = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Claim", notes = "Vaka inceleniyor; spam iddiası doğrulanacak." });
        claim.EnsureSuccessStatusCode();
        var dismiss = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Dismiss", notes = "Kanıt yetersiz; vaka groundless kapatıldı." });
        dismiss.EnsureSuccessStatusCode();

        var actions = await modClient.GetFromJsonAsync<JsonElement>($"/api/v1/moderation/cases/{caseId}/actions");
        var items = actions.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count); // Claim + Dismiss (değişmez audit)
        Assert.Contains(items, a => a.GetProperty("action").GetString() == "Dismiss");

        // Kapatılan vaka üzerinde yeni eylem alınamaz (CASE_CLOSED).
        var late = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Ban", notes = "geç kalan işlem" });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
    }

    [Fact]
    public async Task Ban_Login_Ve_Ws_Reddi_Unban_Ile_Duzelir()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var userToken = await LoginAsync(factory, NormalUsername, NormalPassword);
        var modToken = await LoginAsync(factory, ModUsername, ModPassword);
        var userClient = CreateClient(factory, userToken);
        var modClient = CreateClient(factory, modToken);

        // Ban ÖNCESİ kurbanın geçerli token'ı (login henüz serbest).
        var victimToken = await LoginAsync(factory, "devuser2", "dev-local-pass-2");

        // Rapor → moderatör Full ban (süresiz).
        var report = await PostAsync(userClient, "/api/v1/moderation/reports", new
        {
            targetType = "User",
            targetAppUserId = "22222222-2222-4222-8222-222222222222",
            reasonCode = "Harassment",
            description = "Taciz.",
        });
        var caseId = (await report.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetString()!;
        var ban = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Ban", notes = "Taciz doğrulandı; hesap kapatıldı." });
        ban.EnsureSuccessStatusCode();

        // Banlı hedef (devuser2) login OLAMAZ: 403 USER_BANNED.
        using var anonymous = factory.CreateClient();
        var loginAttempt = await anonymous.PostAsJsonAsync("/dev/login",
            new { username = "devuser2", password = "dev-local-pass-2" });
        Assert.Equal(HttpStatusCode.Forbidden, loginAttempt.StatusCode);
        var error = await loginAttempt.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("USER_BANNED", error.GetProperty("code").GetString());

        // Banlı kullanıcının GEÇERLİ token'ı varsa bile WS açamaz (403).
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {victimToken}";
        // TestHost, eksik handshake'i InvalidOperationException olarak sarar; iç
        // mesaj 403'ü taşır (WS ban reddinin kanıtı).
        var wsEx = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token));
        output.WriteLine($"WS ban reddi (beklenen): {wsEx.Message}");
        Assert.Contains("403", wsEx.Message);

        // Unban: ban kalkar → login tekrar çalışır.
        var unban = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Unban", notes = "Itiraz kabul; ban kaldırıldı." });
        unban.EnsureSuccessStatusCode();
        var relaunch = await anonymous.PostAsJsonAsync("/dev/login",
            new { username = "devuser2", password = "dev-local-pass-2" });
        Assert.Equal(HttpStatusCode.OK, relaunch.StatusCode);
    }

    [Fact]
    public async Task Block_Chat_Gorunurlugunu_Ve_Arkadaslik_Teklifini_Keser()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var alice = Guid.Parse("11111111-1111-4111-8111-111111111111"); // devuser
        var bob = Guid.Parse("22222222-2222-4222-8222-222222222222"); // devuser2
        var aliceClient = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));

        // Block: REST + anında politika etkisi (cache invalidation).
        var block = await PostAsync(aliceClient, "/api/v1/moderation/blocks", new { appUserId = bob });
        block.EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            Assert.False(await privacy.IsChatVisibleAsync(alice, bob)); // chat görünmez
            Assert.False(await privacy.CanSendFriendRequestAsync(bob, alice)); // teklif reddi
            Assert.False(await privacy.CanDirectMessageAsync(bob, alice, areFriends: true)); // DM reddi
            Assert.True(await privacy.IsChatVisibleAsync(bob, alice)); // tek yönlü: Bob Alice'i görür
        }

        // Engelleme listesi + unblock.
        var blocks = await aliceClient.GetFromJsonAsync<JsonElement>("/api/v1/moderation/blocks");
        Assert.Contains(blocks.GetProperty("items").EnumerateArray(), b => b.GetProperty("appUserId").GetString() == bob.ToString());
        var unblock = await aliceClient.DeleteAsync($"/api/v1/moderation/blocks/{bob}");
        unblock.EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            Assert.True(await privacy.IsChatVisibleAsync(alice, bob)); // engel kalktı
        }
    }

    [Fact]
    public async Task Gizlilik_Ayarlari_Saklanir_Ve_Presence_Filtreler()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var alice = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var client = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));

        // Varsayılanlar (güvenli taraf): DM=Friends, konum kapalı.
        var initial = await client.GetFromJsonAsync<JsonElement>("/api/v1/privacy/settings");
        Assert.Equal("Friends", initial.GetProperty("allowDirectMessages").GetString());
        Assert.False(initial.GetProperty("showLocation").GetBoolean());

        // Ayar güncelleme + politika etkisi.
        using var content = JsonContent.Create(new
        {
            allowDirectMessages = "None",
            showOnlineStatus = false,
            friendListVisibility = "Private",
            showLocation = true,
        });
        var update = await client.PutAsync("/api/v1/privacy/settings", content);
        update.EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var privacy = scope.ServiceProvider.GetRequiredService<PrivacyService>();
            Assert.False(await privacy.CanSeeOnlineStatusAsync(alice)); // presence gizli
            Assert.False(await privacy.CanDirectMessageAsync(Guid.NewGuid(), alice, areFriends: false));
        }

        var after = await client.GetFromJsonAsync<JsonElement>("/api/v1/privacy/settings");
        Assert.Equal("None", after.GetProperty("allowDirectMessages").GetString());
        Assert.True(after.GetProperty("showLocation").GetBoolean());
    }

    [Fact]
    public async Task Chat_Yasagi_Mute_Yaptirimi_Login_Serbest_Tutar()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var userToken = await LoginAsync(factory, NormalUsername, NormalPassword);
        var modToken = await LoginAsync(factory, ModUsername, ModPassword);
        var userClient = CreateClient(factory, userToken);
        var modClient = CreateClient(factory, modToken);

        var report = await PostAsync(userClient, "/api/v1/moderation/reports", new
        {
            targetType = "User",
            targetAppUserId = "22222222-2222-4222-8222-222222222222",
            reasonCode = "Spam",
            description = "Chat spam.",
        });
        var caseId = (await report.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("caseId").GetString()!;
        var mute = await PostAsync(modClient, $"/api/v1/moderation/cases/{caseId}/actions",
            new { action = "Mute", notes = "Sohbet yasağı: spam nedeniyle 1 saat.", banUntil = "2099-01-01T00:00:00Z" });
        mute.EnsureSuccessStatusCode();

        var victim = Guid.Parse("22222222-2222-4222-8222-222222222222");
        using var scope = factory.Services.CreateScope();
        var policy = scope.ServiceProvider.GetRequiredService<IModerationPolicy>();

        // Sohbet yasağı: yayının herkese kapalı; giriş SERBEST (Full ban değil).
        Assert.True(await policy.IsChatSuppressedAsync(victim));
        var moderation = scope.ServiceProvider.GetRequiredService<ModerationService>();
        Assert.Null(await moderation.GetActiveBanAsync(victim)); // login engeli YOK

        // Itiraz: hedef kullanıcı (login serbest olduğundan) appeal edebilir.
        var victimToken = await LoginAsync(factory, "devuser2", "dev-local-pass-2");
        var victimClient = CreateClient(factory, victimToken);
        var appeal = await PostAsync(victimClient, $"/api/v1/moderation/cases/{caseId}/appeal",
            new { appealText = "Spam değildi; bağlam yanlış anlaşıldı." });
        appeal.EnsureSuccessStatusCode();
        var appealed = await appeal.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Appealed", appealed.GetProperty("status").GetString());

        // Başkasının vakasına itiraz edilemez (varlık sızıntısı yok).
        var outsider = CreateClient(factory, userToken);
        var outsiderAppeal = await PostAsync(outsider, $"/api/v1/moderation/cases/{caseId}/appeal",
            new { appealText = "ben de itiraz ediyorum" });
        Assert.Equal(HttpStatusCode.NotFound, outsiderAppeal.StatusCode);
    }

    [Fact]
    public async Task Hesap_Silme_Bekleme_Suresi_Ve_Retention()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var alice = Guid.Parse("11111111-1111-4111-8111-111111111111");
        var client = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));

        // Cüzdan verisi + block: silme sonrası ledger kalır, block temizlenir.
        var topup = await PostAsync(client, "/api/v1/wallet/sandbox-topup", new { amount = 100m, idempotencyKey = "del-1" });
        topup.EnsureSuccessStatusCode();
        var blockCall = await PostAsync(client, "/api/v1/moderation/blocks", new { appUserId = "22222222-2222-4222-8222-222222222222" });
        blockCall.EnsureSuccessStatusCode();

        // Silme talebi: Scheduled + bekleme penceresi.
        var request = await PostAsync(client, "/api/v1/account/deletion-request", new { });
        request.EnsureSuccessStatusCode();
        var requestState = await request.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Scheduled", requestState.GetProperty("status").GetString());
        Assert.True(requestState.GetProperty("gracePeriodEndsAt").GetDateTimeOffset() > DateTimeOffset.UtcNow);

        // Bekleme dolmadan uygulama REDD EDİLİR (yanlış tetiklenemez).
        var early = await PostAsync(client, "/api/v1/account/deletion-request/complete", new { });
        Assert.Equal(HttpStatusCode.Conflict, early.StatusCode);

        // Vazgeçme + yeniden isteme: yalnız TEK bekleyen talep olabilir.
        var cancel = await client.DeleteAsync("/api/v1/account/deletion-request");
        cancel.EnsureSuccessStatusCode();
        var again = await PostAsync(client, "/api/v1/account/deletion-request", new { });
        again.EnsureSuccessStatusCode();

        // Retention doğrulaması: bekleme süresini geçmişe çek (yalnız test).
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE account_deletion_requests SET grace_period_ends_at = '2026-01-01 00:00:00' WHERE app_user_id = {0}",
                alice);
        }

        // Uygulama: anonimleştirme (gizlilik sıfır + block temiz; LEDGER DURUR).
        var complete = await PostAsync(client, "/api/v1/account/deletion-request/complete", new { });
        output.WriteLine($"Silme uygulama yanıtı: {complete.StatusCode}");
        var completeBody = complete.Content.ReadAsStringAsync().Result;
        output.WriteLine($"Silme uygulama gövdesi: {completeBody}");
        complete.EnsureSuccessStatusCode();

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GatewayDbContext>();
            var wallet = await db.Wallets.AsNoTracking().SingleAsync(w => w.AppUserId == alice);
            Assert.Equal(100m, wallet.Balance); // ledger değişmez (yasal saklama)
            Assert.Empty(await db.UserBlocks.AsNoTracking().Where(b => b.AppUserId == alice).ToListAsync());
            var settings = await db.PrivacySettings.AsNoTracking().SingleAsync(p => p.AppUserId == alice);
            Assert.False(settings.ShowOnlineStatus);
        }

        // Export (silme ÖNCESİ için ayrı kullanıcı verisi görünür — akış testi).
        var exportClient = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));
        var export = await exportClient.GetFromJsonAsync<JsonElement>("/api/v1/account/export");
        Assert.Equal(alice, export.GetProperty("appUserId").GetGuid());
        Assert.NotNull(export.GetProperty("wallet"));
    }

    [Fact]
    public async Task Rapor_Spam_Rate_Limit_429()
    {
        await using var factory = new StoreTestAppFactory();
        await factory.InitializeDatabaseAsync();
        var client = CreateClient(factory, await LoginAsync(factory, NormalUsername, NormalPassword));

        var results = new List<HttpStatusCode>();
        for (var i = 0; i < 21; i++)
        {
            var response = await PostAsync(client, "/api/v1/moderation/reports", new
            {
                targetType = "User",
                targetReference = $"agent-spam-{i}",
                reasonCode = "Other",
                description = "yük testi",
            });
            results.Add(response.StatusCode);
        }

        Assert.Contains(HttpStatusCode.TooManyRequests, results); // 20/dk tavan
        Assert.Equal(HttpStatusCode.TooManyRequests, results.Last());
        Assert.Equal(HttpStatusCode.OK, results.First());
    }
}
