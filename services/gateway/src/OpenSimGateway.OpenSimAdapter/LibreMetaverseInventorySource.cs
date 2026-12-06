using System.Collections.Concurrent;
using LibreMetaverse;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Inventory;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// Envanter hattı (Faz 10 — IInventorySource, adapter'ın partial bölümü):
/// klasör META'sı LibreMetaverse Store yerel ağacından (TryGetValue — anlık),
/// çocuklar <c>FolderContentsAsync</c> caps hattından (ağ çağrısı, timeout'lu)
/// alınır. folderId null → kullanıcının kök klasörü.
///
/// Sınırlar (dürüst — AGENTS.md §9): yerel ağaçta olmayan bir klasör (üst klasörü
/// hiç çekilmemiş) NotFound döner — istemci kökten aşağıya gezinerek bunu yaşamaz;
/// cache TTL'lidir (45 sn) ve ItemReceived/FolderUpdated olaylarında tümüyle
/// düşürülür (köprüden InvalidateSession). Öğe asset indirme bu fazda YOKTUR —
/// Faz 08 GLB hattı region-prim'ler içindir; envanter öğesi asset indirme
/// sonraki fazlarda ayrı caps hattıdır. AssetFetchable yalnız bilgilendirmedir.
/// </summary>
public sealed partial class LibreMetaverseSessionAdapter
{
    /// <summary>Klasör görüntüsü önbellek TTL'i (değişim olayları anında düşürür).</summary>
    private static readonly TimeSpan InventoryCacheTtl = TimeSpan.FromSeconds(45);

    private const int InventoryFetchTimeoutSeconds = 15;

    /// <summary>sessionId → (folderId → (zaman, veri)). Oturum kapanışında temizlenir.</summary>
    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<Guid, (DateTimeOffset CachedAt, InventoryFetchResult Data)>> _inventoryCache = new();

    /// <summary>LibreMetaverse UUID → Guid (string tabanlı, kayıpsız).</summary>
    private static Guid ToGuid(UUID id) => Guid.Parse(id.ToString());

    /// <summary>Zero olmayan UUID → Guid; Zero → null (sahte kimlik uydurulmaz).</summary>
    private static Guid? ToNullableGuid(UUID id) =>
        id == UUID.Zero ? null : ToGuid(id);

    /// <summary>IInventoryCacheInvalidator: ItemReceived/FolderUpdated tüm oturum cache'ini düşürür.</summary>
    public void InvalidateSession(Guid sessionId)
    {
        if (_inventoryCache.TryRemove(sessionId, out _))
        {
            logger.LogDebug(
                "Envanter önbelleği düşürüldü: SessionId: {SessionId}", sessionId);
        }
    }

    public async Task<InventoryFetchResult> GetFolderAsync(Guid sessionId, Guid? folderId, CancellationToken cancellationToken = default)
    {
        if (!_sessions.TryGetValue(sessionId, out var active))
        {
            return InventoryFetchResult.NotActive();
        }

        var client = active.Client;
        var rootFolder = client.Inventory.Store.RootFolder;
        if (rootFolder is null)
        {
            // Login sonrası kök klasör henüz gelmemiş (Store hazır değil).
            return InventoryFetchResult.Unavailable();
        }

        var targetFolderId = folderId is null ? rootFolder.UUID : new UUID(folderId.Value);
        var targetKey = ToGuid(targetFolderId);

        // 1) Önbellek isabeti (TTL içinde).
        var sessionCache = _inventoryCache.GetOrAdd(sessionId, _ => new ConcurrentDictionary<Guid, (DateTimeOffset, InventoryFetchResult)>());
        if (sessionCache.TryGetValue(targetKey, out var hit)
            && DateTimeOffset.UtcNow - hit.CachedAt < InventoryCacheTtl)
        {
            return hit.Data;
        }

        // 2) Klasör meta'sı: yerel ağaçtan (ağ çağrısı yok). Bilinmiyorsa 404.
        InventoryBase folderBase;
        if (targetFolderId == rootFolder.UUID)
        {
            folderBase = rootFolder;
        }
        else if (!client.Inventory.Store.TryGetValue(targetFolderId, out folderBase!))
        {
            return InventoryFetchResult.NotFound();
        }

        // 3) Çocuklar: caps hattı (FetchInventoryDescendents2 / FolderContentsAsync).
        List<InventoryBase> children;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(InventoryFetchTimeoutSeconds));
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            var fetched = await client.Inventory.FolderContentsAsync(
                    targetFolderId,
                    client.Self.AgentID,
                    fetchFolders: true,
                    fetchItems: true,
                    InventorySortOrder.ByName,
                    linked.Token,
                    followLinks: true).ConfigureAwait(false);
            children = fetched?.ToList() ?? [];
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return InventoryFetchResult.Unavailable();
        }
        catch (Exception)
        {
            // Grid envanter servisi hata verdi (caps başarısızlığı) — sahte liste üretilmez.
            return InventoryFetchResult.Unavailable();
        }

        var agentId = ToGuid(client.Self.AgentID);
        var parentId = ToNullableGuid(folderBase.ParentUUID);

        var descendentCount = folderBase is InventoryFolder metaFolder ? (int?)metaFolder.DescendentCount : null;
        var entries = new List<InventoryEntryData>(children.Count);
        foreach (var child in children)
        {
            entries.Add(child switch
            {
                InventoryFolder folder => InventoryEntryData.Folder(
                    ToGuid(folder.UUID), folder.Name ?? "(isimsiz)", ToGuid(folder.ParentUUID), ToGuid(folder.OwnerID),
                    folder.DescendentCount > 0 ? (int?)folder.DescendentCount : null),
                InventoryItem item => InventoryEntryData.Item(
                    ToGuid(item.UUID), item.Name ?? "(isimsiz)", ToGuid(item.ParentUUID), ToGuid(item.OwnerID),
                    ToNullableGuid(item.AssetUUID),
                    item.AssetType.ToString(),
                    item.InventoryType.ToString(),
                    new InventoryPermissionsSummary(
                        CanCopy: item.Permissions.OwnerMask.HasFlag(PermissionMask.Copy),
                        CanModify: item.Permissions.OwnerMask.HasFlag(PermissionMask.Modify),
                        CanTransfer: item.Permissions.OwnerMask.HasFlag(PermissionMask.Transfer))),
                _ => InventoryEntryData.Folder(ToGuid(child.UUID), child.Name ?? "(isimsiz)", ToGuid(child.ParentUUID), ToGuid(child.OwnerID), null),
            });
        }

        var result = InventoryFetchResult.Found(
            new InventoryFolderData(targetKey, folderBase.Name ?? "(isimsiz)", parentId, ToGuid(folderBase.OwnerID), descendentCount, entries),
            agentId);

        sessionCache[targetKey] = (DateTimeOffset.UtcNow, result);
        return result;
    }
}
