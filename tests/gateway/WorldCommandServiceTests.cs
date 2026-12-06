using Microsoft.Extensions.Logging.Abstractions;
using OpenSimGateway.Application.Ports;
using OpenSimGateway.Application.WorldEvents;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// WorldCommandService birim testleri (Faz 04 — prompts/04 Görev 7): komut zarfı
/// çözümleme, allowlist, şema sürümü, payload doğrulaması, session ownership ve
/// tür bazlı rate limiting. Fake adapter ile (etiketli test double; gerçek grid
/// yürütmesi GridLoginIntegrationTests).
/// </summary>
public sealed class WorldCommandServiceTests
{
    private static readonly Guid SessionId = new("447eee71-4f3b-4251-b033-71dfde1b1c46");

    private static string CommandJson(string type, string? payload = "{}", string? sessionId = null, string? commandId = null, int? schemaVersion = null) =>
        $$"""
        {
          "commandId": "{{commandId ?? "aabbccdd-1111-4222-8333-777788889900"}}",
          "type": "{{type}}",
          "schemaVersion": {{schemaVersion ?? 1}},
          "sessionId": "{{sessionId ?? SessionId.ToString()}}",
          "sentAt": "2026-12-05T12:00:00Z",
          "payload": {{payload}}
        }
        """;

    [Fact]
    public async Task Gecerli_Chat_Komutu_Accepted_Ve_Adaptera_Gider()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"merhaba","chatType":"Shout"}"""));

        Assert.True(result.Accepted);
        var chat = Assert.IsType<ChatSendCommand>(Assert.Single(fake.ExecutedCommands));
        Assert.Equal("merhaba", chat.Message);
        Assert.Equal("Shout", chat.ChatType);
    }

    [Fact]
    public async Task Gecerli_Move_Komutu_Tum_Bayraklarla_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("avatar.move", """{"forward":true,"run":true,"left":false}"""));

        Assert.True(result.Accepted);
        var move = Assert.IsType<AvatarMoveCommand>(Assert.Single(fake.ExecutedCommands));
        Assert.True(move.Forward);
        Assert.True(move.Run);
        Assert.False(move.Backward);
        Assert.False(move.Left);
    }

    [Fact]
    public async Task Bozuk_Json_Malformed_Reddi()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, "{geçersiz json");

        Assert.False(result.Accepted);
        Assert.Equal("MALFORMED_JSON", result.RejectionCode);
        Assert.Empty(fake.ExecutedCommands);
    }

    [Theory]
    [InlineData("teleport.request")]  // allowlist dışı (Faz 12)
    [InlineData("inventory.request")] // allowlist dışı (Faz 10)
    [InlineData("avatar.jump")]        // hiç olmayan tür
    public async Task Allowlist_Disı_Komut_CommandUnknown_Reddi(string type)
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson(type));

        Assert.False(result.Accepted);
        Assert.Equal("COMMAND_UNKNOWN", result.RejectionCode);
    }

    [Fact]
    public async Task Desteklenmeyen_Sema_Surumu_Redi()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("heartbeat", schemaVersion: 2));

        Assert.False(result.Accepted);
        Assert.Equal("SCHEMA_VERSION_UNSUPPORTED", result.RejectionCode);
    }

    [Fact]
    public async Task Baskasının_Oturumu_Ile_SessionMismatch_Reddi()
    {
        // Kritik güvenlik senaryosu: başka oturum kimliğiyle komut enjekte edilemez
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var baskaOturum = Guid.NewGuid().ToString();
        var result = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"x"}""", sessionId: baskaOturum));

        Assert.False(result.Accepted);
        Assert.Equal("SESSION_MISMATCH", result.RejectionCode);
        Assert.Empty(fake.ExecutedCommands);
    }

    [Fact]
    public async Task Geçersiz_Payload_ValidationFailed_Reddi()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        // yaw aralık dışı (şema: -1..1) + message boş (şema: minLength 1)
        var look = await service.ProcessAsync(SessionId, CommandJson("avatar.look", """{"yaw":1.5,"pitch":0}"""));
        var chat = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":""}"""));
        var chatBilinmeyenTur = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"x","chatType":"RegionSay"}"""));
        var bayrakString = await service.ProcessAsync(SessionId, CommandJson("avatar.move", """{"forward":"evet"}"""));

        Assert.False(look.Accepted);
        Assert.Equal("VALIDATION_FAILED", look.RejectionCode);
        Assert.False(chat.Accepted);
        Assert.Equal("VALIDATION_FAILED", chat.RejectionCode);
        Assert.False(chatBilinmeyenTur.Accepted);
        Assert.Equal("VALIDATION_FAILED", chatBilinmeyenTur.RejectionCode);
        Assert.False(bayrakString.Accepted);
        Assert.Equal("VALIDATION_FAILED", bayrakString.RejectionCode);
    }

    [Fact]
    public async Task Rate_Limit_Dolunca_RateLimited_Reddi()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        // chat.send varsayılan limit 20/dk: 20 kabul, 21. reddi
        var results = new List<CommandProcessingResult>();
        for (var i = 0; i < 21; i++)
        {
            results.Add(await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"m"}""")));
        }

        Assert.Equal(20, results.Count(r => r.Accepted));
        var rejected = results.Single(r => !r.Accepted);
        Assert.Equal("RATE_LIMITED", rejected.RejectionCode);
    }

    [Fact]
    public async Task Rate_Limit_Oturumlar_Arasinda_Izole_Dir()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        // Oturum A limiti doldurur; oturum B etkilenmez (izin: tek WS bağlantısı)
        var otherSession = Guid.NewGuid();
        for (var i = 0; i < 20; i++)
        {
            await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"m"}"""));
        }
        var otherResult = await service.ProcessAsync(otherSession, CommandJson("chat.send", """{"message":"m"}""", sessionId: otherSession.ToString()));

        Assert.True(otherResult.Accepted);
    }

    [Fact]
    public async Task Heartbeat_Adaptera_Gitmez_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("heartbeat"));

        Assert.True(result.Accepted);
        Assert.Empty(fake.ExecutedCommands); // heartbeat yalnız etkinlik damgası tazeler
    }

    [Fact]
    public async Task Adapter_NotActive_Donerse_NotActive_Reddi()
    {
        var fake = new FakeOpenSimSessionAdapter { NextCommandOutcome = CommandOutcome.NotActive };
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"x"}"""));

        Assert.False(result.Accepted);
        Assert.Equal("NOT_ACTIVE", result.RejectionCode);
    }

    [Fact]
    public async Task Adapter_Failed_Donerse_ExecutionFailed_Reddi()
    {
        var fake = new FakeOpenSimSessionAdapter { NextCommandOutcome = CommandOutcome.Failed };
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var result = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"x"}"""));

        Assert.False(result.Accepted);
        Assert.Equal("EXECUTION_FAILED", result.RejectionCode);
    }

    [Fact]
    public async Task ForgetSession_Rate_Durumunu_Temizler()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        // Rate durumunu doldur + temizle + yeniden doldurulabilir
        for (var i = 0; i < 20; i++)
        {
            var fill = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"m"}"""));
            Assert.True(fill.Accepted);
        }
        service.ForgetSession(SessionId);

        var result = await service.ProcessAsync(SessionId, CommandJson("chat.send", """{"message":"m"}"""));

        Assert.True(result.Accepted);
    }

    // ── Faz 09: arkadaşlık komutları ───────────────────────────────────────────

    [Fact]
    public async Task FriendsOffer_Gecerli_Mesajli_Ve_Mesajsiz_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var agentId = "8f8c1d2e-1111-4222-8333-444455556666";
        var withMessage = await service.ProcessAsync(SessionId, CommandJson("friends.offer",
            $$"""{"agentId":"{{agentId}}","message":"arkadaş olalım"}"""));
        var withoutMessage = await service.ProcessAsync(SessionId, CommandJson("friends.offer",
            $$"""{"agentId":"{{agentId}}"}"""));

        Assert.True(withMessage.Accepted);
        Assert.True(withoutMessage.Accepted);
        Assert.Equal(2, fake.ExecutedCommands.Count);
        var offer = Assert.IsType<FriendsOfferCommand>(fake.ExecutedCommands[0]);
        Assert.Equal(agentId, offer.AgentId.ToString());
        Assert.Equal("arkadaş olalım", offer.Message);
        Assert.Null(Assert.IsType<FriendsOfferCommand>(fake.ExecutedCommands[1]).Message);
    }

    [Fact]
    public async Task FriendsOffer_AgentId_Eksik_Veya_UzunMesaj_Reddedilir()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var noAgent = await service.ProcessAsync(SessionId, CommandJson("friends.offer", """{"message":"x"}"""));
        var badAgent = await service.ProcessAsync(SessionId, CommandJson("friends.offer", """{"agentId":"not-uuid"}"""));
        var longMessage = await service.ProcessAsync(SessionId, CommandJson("friends.offer",
            $$"""{"agentId":"8f8c1d2e-1111-4222-8333-444455556666","message":"{{new string('x', 256)}}"}"""));

        Assert.False(noAgent.Accepted);
        Assert.Equal("VALIDATION_FAILED", noAgent.RejectionCode);
        Assert.False(badAgent.Accepted);
        Assert.False(longMessage.Accepted);
        Assert.Empty(fake.ExecutedCommands);
    }

    [Fact]
    public async Task FriendsAcceptVeDecline_ImSessionZorunlu_Accepted()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var payload = """{"friendId":"8f8c1d2e-1111-4222-8333-444455556666","imSessionId":"9a9d2e3f-1111-4222-8333-555566667777"}""";
        var accept = await service.ProcessAsync(SessionId, CommandJson("friends.accept", payload));
        var decline = await service.ProcessAsync(SessionId, CommandJson("friends.decline", payload));
        var missingIm = await service.ProcessAsync(SessionId, CommandJson("friends.accept", """{"friendId":"8f8c1d2e-1111-4222-8333-444455556666"}"""));

        Assert.True(accept.Accepted);
        Assert.True(decline.Accepted);
        Assert.False(missingIm.Accepted);
        Assert.IsType<FriendsAcceptCommand>(fake.ExecutedCommands[0]);
        Assert.IsType<FriendsDeclineCommand>(fake.ExecutedCommands[1]);
    }

    [Fact]
    public async Task FriendsRemove_Gecerli_Accepted_Eksik_Reddedilir()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        var ok = await service.ProcessAsync(SessionId, CommandJson("friends.remove", """{"friendId":"8f8c1d2e-1111-4222-8333-444455556666"}"""));
        var missing = await service.ProcessAsync(SessionId, CommandJson("friends.remove", "{}"));

        Assert.True(ok.Accepted);
        Assert.IsType<FriendsRemoveCommand>(Assert.Single(fake.ExecutedCommands));
        Assert.False(missing.Accepted);
    }

    [Fact]
    public async Task FriendsOffer_Rate_Limit_5_Dk_Uzeri_Reddedilir()
    {
        var fake = new FakeOpenSimSessionAdapter();
        using var service = new WorldCommandService(fake, NullLogger<WorldCommandService>.Instance);

        string lastCode = string.Empty;
        for (var i = 0; i < 6; i++)
        {
            var result = await service.ProcessAsync(SessionId, CommandJson("friends.offer",
                """{"agentId":"8f8c1d2e-1111-4222-8333-444455556666"}"""));
            lastCode = result.RejectionCode ?? string.Empty;
            if (i < 5)
            {
                Assert.True(result.Accepted);
            }
        }

        // 6. istek: 5/dk sınırı doldu
        Assert.Equal("RATE_LIMITED", lastCode);
        Assert.Equal(5, fake.ExecutedCommands.Count);
    }
}
