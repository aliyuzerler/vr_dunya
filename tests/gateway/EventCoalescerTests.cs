using OpenSimGateway.Application.WorldEvents;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// EventCoalescer birim testleri (Faz 04 — prompts/04 'Testler': event ordering /
/// duplicate handling): yüksek frekanslı transform seli latest-state stratejisiyle
/// tekil olaya iner; sıra korunur; katlanmayan türler (chat, session) kesilmez;
/// remove son olay olarak kazanır.
/// </summary>
public sealed class EventCoalescerTests
{
    private const string AvatarA = "1d5f67b7-63e8-488f-9b06-3301e244345e";
    private const string AvatarB = "22222222-3333-4222-8222-222222222222";

    [Fact]
    public void Bosta_Parti_Degistirilmez()
    {
        var batch = new List<WorldEvent> { WorldEvent.ChatMessage(
            Guid.NewGuid(), "Test Bir", AvatarA, "Agent", "Normal", "Fully", "m", 1, 2, 3) };

        var result = EventCoalescer.Coalesce(batch);

        Assert.Same(batch, result); // 0/1 olaylık parti kısa devre
    }

    [Fact]
    public void Ayni_Avatarin_Transform_Seli_Son_Olaya_Iner_Sira_Korunur()
    {
        var sessionId = Guid.NewGuid();
        var chat = WorldEvent.ChatMessage(sessionId, "Test Bir", AvatarA, "Agent", "Normal", "Fully", "m", 1, 1, 1);
        var t1 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 1, 1, 1, 0, 0, 0, 1);
        var t2 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 2, 2, 2, 0, 0, 0, 1);
        var t3 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 3, 3, 3, 0, 0, 0, 1);
        var chat2 = WorldEvent.ChatMessage(sessionId, "Iki Kisilik", AvatarB, "Agent", "Normal", "Fully", "n", 1, 1, 1);

        var result = EventCoalescer.Coalesce([chat, t1, t2, t3, chat2]);

        // Aynı partide AvatarA'nın 3 dönüşü → yalnız SONuncusu (t3), t1'in konumunda.
        // Chat olayları katlanmaz: her ikisi de kalır. Toplam: chat, t3, chat2.
        Assert.Equal(3, result.Count);
        Assert.Equal("chat.message", result[0].Type);
        Assert.Equal("world.avatar.transform", result[1].Type);
        Assert.Equal("chat.message", result[2].Type);

        // t3'ün konum verisi korunmuş (latest-state)
        var payload = Assert.IsAssignableFrom<object>(result[1].Payload);
        var json = System.Text.Json.JsonSerializer.Serialize(payload);
        Assert.Contains("\"x\":3", json);
    }

    [Fact]
    public void Iki_Avatar_Birbirinden_Bagimsiz_Katlanir()
    {
        var sessionId = Guid.NewGuid();
        var a1 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 1, 0, 0, 0, 0, 0, 1);
        var b1 = WorldEvent.AvatarTransform(sessionId, AvatarB, 20, 0, 1, 0, 0, 0, 0, 1);
        var a2 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 5, 0, 0, 0, 0, 0, 1);

        var result = EventCoalescer.Coalesce([a1, b1, a2]);

        Assert.Equal(2, result.Count);
        Assert.Contains(result, e => ReferenceEquals(e, a2)); // A'nın son hali
        Assert.Contains(result, e => ReferenceEquals(e, b1)); // B tek olaydı
    }

    [Fact]
    public void Remove_Transformlardan_Sonra_Gelirse_Kazanir()
    {
        var sessionId = Guid.NewGuid();
        var t1 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 1, 0, 0, 0, 0, 0, 1);
        var t2 = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 2, 0, 0, 0, 0, 0, 1);
        var remove = WorldEvent.AvatarRemove(sessionId, AvatarA, 10);

        var result = EventCoalescer.Coalesce([t1, t2, remove]);

        // Son olay remove: tek kalan remove olur (latest-state)
        var only = Assert.Single(result);
        Assert.Equal("world.avatar.remove", only.Type);
    }

    [Fact]
    public void Object_Olaylari_Ayri_Anahtarla_Katlanir()
    {
        var sessionId = Guid.NewGuid();
        const string obj1 = "c7a9e1f2-3333-4444-8555-666677778888";
        var o1 = WorldEvent.ObjectUpsert(sessionId, obj1, 99, "Prim", 1, 1, 1, 0, 0, 0, 1, 1, 1, 1, 0);
        var o2 = WorldEvent.ObjectUpsert(sessionId, obj1, 99, "Prim", 2, 2, 2, 0, 0, 0, 1, 1, 1, 1, 0);
        var avatar = WorldEvent.AvatarTransform(sessionId, AvatarA, 10, 9, 9, 9, 0, 0, 0, 1);

        var result = EventCoalescer.Coalesce([o1, o2, avatar]);

        Assert.Equal(2, result.Count); // object son hali + avatar
        Assert.Contains(result, e => e.Type == "world.object.upsert");
        Assert.Contains(result, e => e.Type == "world.avatar.transform");
    }

    [Fact]
    public void Olay_Kimlikleri_Partide_Benzersizdir_Dedup_Icin()
    {
        var sessionId = Guid.NewGuid();
        var events = Enumerable.Range(0, 10)
            .Select(_ => WorldEvent.ChatMessage(sessionId, "X", AvatarA, "Agent", "Normal", "Fully", "m", 1, 1, 1))
            .ToList();

        var result = EventCoalescer.Coalesce(events);

        // Chat katlanmaz: hepsi kalır; eventId'ler benzersizdir (istemci dedup anahtarı)
        Assert.Equal(10, result.Count);
        Assert.Equal(10, result.Select(e => e.EventId).Distinct().Count());
    }
}
