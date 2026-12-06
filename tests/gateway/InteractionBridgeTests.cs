using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using LibreMetaverse;
using Microsoft.Extensions.Logging.Abstractions;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.OpenSimAdapter;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Etkileşim/animasyon köprüsü birim testleri (Faz 11): LibreMetaverse
/// ScriptDialog/AnimationsChanged argümanları SENTETİK olarak üretilir (public
/// ctor'lar) ve bridge'in private işleyicileri reflection ile çağrılır. Gerçek
/// grid davranışının kanıtı DEĞİLDİR (AGENTS.md §9) — env-gated entegrasyon
/// testlerinin karşılığıdır. Diğer avatarların animasyonları (AvatarAnimation)
/// bu fazda yayınlanmaz (matris: not-tested).
/// </summary>
public sealed class InteractionBridgeTests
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

    private static string SerializeSingle(CollectingSink sink, string expectedType)
    {
        Assert.True(sink.Events.TryDequeue(out var worldEvent), "olay üretilmedi");
        Assert.Equal(expectedType, worldEvent.Type);
        return JsonSerializer.Serialize(worldEvent.Payload);
    }

    [Fact]
    public void ScriptDialog_ObjectDialog_Olayi_Uretir()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var buttons = new List<string> { "Evet", "Hayır", "İptal" };
        var args = new ScriptDialogEventArgs(
            "Toplam 25 L$ ödenecek, onaylıyor musun?",
            "Ödeme terminali",
            UUID.Random(),
            new UUID("9a9d2e3f-1111-4222-8333-555566667777"),
            "Test",
            "Kullanıcı",
            -1234567,
            buttons,
            UUID.Random());
        InvokeHandler(bridge, "OnScriptDialog", [bridge, args]);

        var json = SerializeSingle(sink, "world.object.dialog");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        Assert.Equal(-1234567, root.GetProperty("channel").GetInt32());
        Assert.Equal("Toplam 25 L$ ödenecek, onaylıyor musun?", root.GetProperty("message").GetString());
        Assert.Equal("Ödeme terminali", root.GetProperty("objectName").GetString());
        Assert.Equal("9a9d2e3f-1111-4222-8333-555566667777", root.GetProperty("objectId").GetString());
        Assert.Equal(["Evet", "Hayır", "İptal"], root.GetProperty("buttons").EnumerateArray().Select(b => b.GetString()).ToArray());
    }

    [Fact]
    public void AnimationsChanged_KatalogAdi_Ile_AvatarAnimation_Uretir()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        // wave → katalog adı; bilinmeyen UUID → ham UUID metni (ters katalog çözümü).
        var animations = new Dictionary<UUID, int>
        {
            [Animations.HELLO] = 1,
            [new UUID("8f8c1d2e-1111-4222-8333-444455556666")] = 2,
        };
        var args = new AnimationsChangedEventArgs(animations);
        InvokeHandler(bridge, "OnAnimationsChanged", [bridge, args]);

        var json = SerializeSingle(sink, "world.avatar.animation");
        Assert.Contains("\"animations\":[\"wave\",\"8f8c1d2e-1111-4222-8333-444455556666\"]", json);
        // avatarId self agent kimliğidir (UUID.Zero — test istemcisinde login yok)
        Assert.Contains("\"avatarId\":\"00000000-0000-0000-0000-000000000000\"", json);
    }

    [Fact]
    public void AnimationsChanged_Bos_Delta_Olay_Uretmez()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var args = new AnimationsChangedEventArgs(new Dictionary<UUID, int>());
        InvokeHandler(bridge, "OnAnimationsChanged", [bridge, args]);

        Assert.Empty(sink.Events);
    }

    [Fact]
    public void Animasyon_Uuid_Katalog_Eslesmesi_Cift_Yonlu()
    {
        // Sözleşme adları adapter kataloğunda çözülür (wave→HELLO, dance→DANCE1);
        // ters yön UUID'leri adlara geri çevirir. Katalog dışı → Zero/null (savunma).
        Assert.Equal(Animations.HELLO, LibreMetaverseSessionAdapter.ResolveAnimationUuid("wave"));
        Assert.Equal(Animations.DANCE1, LibreMetaverseSessionAdapter.ResolveAnimationUuid("dance"));
        Assert.Equal(UUID.Zero, LibreMetaverseSessionAdapter.ResolveAnimationUuid("backflip"));
        Assert.Equal("wave", LibreMetaverseSessionAdapter.ResolveAnimationName(Animations.HELLO));
        Assert.Equal("dance", LibreMetaverseSessionAdapter.ResolveAnimationName(Animations.DANCE1));
        Assert.Null(LibreMetaverseSessionAdapter.ResolveAnimationName(UUID.Random()));
    }
}
