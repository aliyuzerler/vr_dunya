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
/// Friends olay köprüsü birim testleri (Faz 09): LibreMetaverse Friends olay
/// argümanları SENTETİK olarak üretilir (public ctor'lar — FriendInfo internal
/// ctor'u Activator ile) ve bridge'in private işleyicileri reflection ile
/// çağrılır. Gerçek grid davranışının kanıtı DEĞİLDİR (AGENTS.md §9); gerçek
/// friendsListReady → snapshot akışı env-gated entegrasyon testleriyle doğrulanır.
/// </summary>
public sealed class FriendsBridgeTests
{
    private static readonly Guid SessionId = new("447eee71-4f3b-4251-b033-71dfde1b1c46");

    /// <summary>Bridge'in ürettiği WorldEvent'leri toplayan ince sink (test double).</summary>
    private sealed class CollectingSink : IWorldEventSink
    {
        public ConcurrentQueue<WorldEvent> Events { get; } = new();

        public ValueTask PublishAsync(WorldEvent worldEvent, CancellationToken cancellationToken = default)
        {
            Events.Enqueue(worldEvent);
            return ValueTask.CompletedTask;
        }
    }

    private static FriendInfo NewFriend(string uuid, string? name, bool online)
    {
        var friend = (FriendInfo)Activator.CreateInstance(
            typeof(FriendInfo),
            BindingFlags.NonPublic | BindingFlags.Instance,
            binder: null,
            new object?[] { new UUID(uuid), FriendRights.None, FriendRights.None },
            culture: null)!;
        friend.Name = name ?? string.Empty;
        friend.IsOnline = online;
        return friend;
    }

    private static void InvokeHandler(LibreMetaverseEventBridge bridge, string handler, object?[] args) =>
        typeof(LibreMetaverseEventBridge)
            .GetMethod(handler, BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(bridge, args);

    private static (LibreMetaverseEventBridge Bridge, CollectingSink Sink) CreateBridge()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);
        return (bridge, sink);
    }

    private static string SerializeSingle(CollectingSink sink, string expectedType)
    {
        Assert.True(sink.Events.TryDequeue(out var worldEvent), "olay üretilmedi");
        Assert.Equal(expectedType, worldEvent.Type);
        return JsonSerializer.Serialize(worldEvent.Payload);
    }

    [Fact]
    public void FriendOnline_Eventi_Uretilir()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendInfoEventArgs(NewFriend("8f8c1d2e-1111-4222-8333-444455556666", "Dost Bir", online: true));
            InvokeHandler(bridge, "OnFriendOnline", [bridge, args]);

            var json = SerializeSingle(sink, "friends.online");
            Assert.Contains("\"friendId\":\"8f8c1d2e-1111-4222-8333-444455556666\"", json);
            Assert.Contains("\"name\":\"Dost Bir\"", json);
            Assert.Empty(sink.Events);
        }
    }

    [Fact]
    public void FriendOffline_Eventi_Uretilir()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendInfoEventArgs(NewFriend("8f8c1d2e-1111-4222-8333-444455556666", "Dost Bir", online: false));
            InvokeHandler(bridge, "OnFriendOffline", [bridge, args]);

            SerializeSingle(sink, "friends.offline");
            Assert.Empty(sink.Events);
        }
    }

    [Fact]
    public void ZeroUuid_Friend_Olay_Uretmez_Sahte_Kimlik_Yok()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendInfoEventArgs(NewFriend("00000000-0000-0000-0000-000000000000", null, online: true));
            InvokeHandler(bridge, "OnFriendOnline", [bridge, args]);

            Assert.Empty(sink.Events);
        }
    }

    [Fact]
    public void Bos_Isim_Null_Gonderilir_Sahte_Ad_Uydurulmaz()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendInfoEventArgs(NewFriend("8f8c1d2e-1111-4222-8333-444455556666", "  ", online: true));
            InvokeHandler(bridge, "OnFriendOnline", [bridge, args]);

            var json = SerializeSingle(sink, "friends.online");
            Assert.Contains("\"name\":null", json);
        }
    }

    [Fact]
    public void FriendshipOffered_Eventi_ImSession_Ile_Uretilir_Mesaj_Null()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendshipOfferedEventArgs(
                new UUID("8f8c1d2e-1111-4222-8333-444455556666"),
                "Teklif Eden",
                new UUID("9a9d2e3f-1111-4222-8333-555566667777"));
            InvokeHandler(bridge, "OnFriendshipOffered", [bridge, args]);

            var json = SerializeSingle(sink, "friends.offer");
            Assert.Contains("\"imSessionId\":\"9a9d2e3f-1111-4222-8333-555566667777\"", json);
            Assert.Contains("\"message\":null", json);
            Assert.Contains("\"name\":\"Teklif Eden\"", json);
        }
    }

    [Fact]
    public void FriendshipResponse_Accepted_Bayragiyle_Uretilir()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var accepted = new FriendshipResponseEventArgs(
                new UUID("8f8c1d2e-1111-4222-8333-444455556666"), "Dost Bir", true);
            InvokeHandler(bridge, "OnFriendshipResponse", [bridge, accepted]);

            var json = SerializeSingle(sink, "friends.response");
            Assert.Contains("\"accepted\":true", json);
        }
    }

    [Fact]
    public void FriendshipTerminated_Eventi_Uretilir()
    {
        var (bridge, sink) = CreateBridge();
        using (bridge)
        {
            var args = new FriendshipTerminatedEventArgs(
                new UUID("8f8c1d2e-1111-4222-8333-444455556666"), "Eski Dost");
            InvokeHandler(bridge, "OnFriendshipTerminated", [bridge, args]);

            var json = SerializeSingle(sink, "friends.removed");
            Assert.Contains("\"friendId\":\"8f8c1d2e-1111-4222-8333-444455556666\"", json);
        }
    }
}
