using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;
using LibreMetaverse;
using Microsoft.Extensions.Logging.Abstractions;
using OpenSimGateway.Application.Inventory;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.OpenSimAdapter;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// Envanter değişim köprüsü birim testleri (Faz 10): LibreMetaverse
/// ItemReceived/FolderUpdated argümanları SENTETİK olarak üretilir (public
/// ctor'lar) ve bridge'in private işleyicileri reflection ile çağrılır.
/// Gerçek grid davranışının kanıtı DEĞİLDİR (AGENTS.md §9) — env-gated
/// entegrasyon testlerinin karşılığıdır.
/// </summary>
public sealed class InventoryBridgeTests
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

    /// <summary>InvalidateSession çağrılarını sayan test double.</summary>
    private sealed class CountingInvalidator : IInventoryCacheInvalidator
    {
        public int Calls { get; private set; }

        public void InvalidateSession(Guid sessionId) => Calls++;
    }

    private static InventoryItem NewItem(string uuid, string name)
    {
        var item = new InventoryItem(InventoryType.Notecard, new UUID(uuid))
        {
            Name = name,
            ParentUUID = new UUID("c7a9e1f2-3333-4444-8555-666677778888"),
            AssetUUID = new UUID("9a9d2e3f-1111-4222-8333-555566667777"),
            OwnerID = new UUID("1d5f67b7-63e8-488f-9b06-3301e244345e"),
        };
        return item;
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
    public void ItemReceived_ItemCreated_Olayi_Ve_Cache_Invalidasyonu()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        var invalidator = new CountingInvalidator();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance, adapter: null, inventoryInvalidator: invalidator);

        var args = new ItemReceivedEventArgs(NewItem("8f8c1d2e-1111-4222-8333-444455556666", "not defteri"));
        InvokeHandler(bridge, "OnInventoryItemReceived", [bridge, args]);

        var json = SerializeSingle(sink, "inventory.changed");
        Assert.Contains("\"kind\":\"ItemCreated\"", json);
        Assert.Contains("\"itemId\":\"8f8c1d2e-1111-4222-8333-444455556666\"", json);
        Assert.Contains("\"folderId\":\"c7a9e1f2-3333-4444-8555-666677778888\"", json);
        Assert.Equal(1, invalidator.Calls);
        Assert.Empty(sink.Events);
    }

    [Fact]
    public void FolderUpdated_Basarili_Guncelleme_FolderChanged_Uretir()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        var invalidator = new CountingInvalidator();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance, adapter: null, inventoryInvalidator: invalidator);

        var args = new FolderUpdatedEventArgs(new UUID("c7a9e1f2-3333-4444-8555-666677778888"), success: true);
        InvokeHandler(bridge, "OnInventoryFolderUpdated", [bridge, args]);

        var json = SerializeSingle(sink, "inventory.changed");
        Assert.Contains("\"kind\":\"FolderChanged\"", json);
        Assert.Contains("\"folderId\":\"c7a9e1f2-3333-4444-8555-666677778888\"", json);
        Assert.Contains("\"itemId\":null", json);
        Assert.Equal(1, invalidator.Calls);
    }

    [Fact]
    public void FolderUpdated_Basarisiz_Guncelleme_Olay_Uretmez_Sahte_Bildirim_Yok()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        var invalidator = new CountingInvalidator();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance, adapter: null, inventoryInvalidator: invalidator);

        var args = new FolderUpdatedEventArgs(new UUID("c7a9e1f2-3333-4444-8555-666677778888"), success: false);
        InvokeHandler(bridge, "OnInventoryFolderUpdated", [bridge, args]);

        Assert.Empty(sink.Events);
        Assert.Equal(0, invalidator.Calls);
    }

    [Fact]
    public void ZeroUuid_Item_Olay_Uretmez_Sahte_Kimlik_Yok()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var args = new ItemReceivedEventArgs(NewItem("00000000-0000-0000-0000-000000000000", "geçersiz"));
        InvokeHandler(bridge, "OnInventoryItemReceived", [bridge, args]);

        Assert.Empty(sink.Events);
    }

    [Fact]
    public void Invalidator_Yoksa_Olay_Yayinlanir_Cokertmez()
    {
        var client = new GridClient();
        var sink = new CollectingSink();
        using var bridge = new LibreMetaverseEventBridge(client, SessionId, appUserId: null, sink, NullLogger.Instance);

        var args = new ItemReceivedEventArgs(NewItem("8f8c1d2e-1111-4222-8333-444455556666", "not"));
        InvokeHandler(bridge, "OnInventoryItemReceived", [bridge, args]);

        SerializeSingle(sink, "inventory.changed");
    }
}
