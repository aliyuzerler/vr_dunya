namespace OpenSimGateway.Application.Inventory;

/// <summary>
/// Envanter okuma servisi (Faz 10): kaynaktan klasör görüntüsü alır, sayfalama
/// uygular, ownership ayrımını (agentId == ownerId) hesaplar. REST ucu bu
/// servisi kullanır; WS tarafında inventory.changed olayları (bridge) değişim
/// bildirimi taşır.
/// </summary>
public sealed class InventoryService(IInventorySource source)
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 100;
    public const int MinPageSize = 1;

    public async Task<InventoryPageResult> GetFolderPageAsync(
        Guid sessionId, Guid? folderId, int page, int? pageSize, CancellationToken cancellationToken = default)
    {
        var clampedPage = Math.Max(1, page);
        var clampedSize = Math.Clamp(pageSize ?? DefaultPageSize, MinPageSize, MaxPageSize);

        var fetch = await source.GetFolderAsync(sessionId, folderId, cancellationToken).ConfigureAwait(false);
        if (fetch.Status != InventoryFetchStatus.Found || fetch.Folder is null || fetch.AgentId is null)
        {
            return new InventoryPageResult(fetch.Status, null, null, clampedPage, clampedSize, 0, false, []);
        }

        var folder = fetch.Folder;
        // Sıralama: klasörler önce, sonra ada göre (sayfa sınırları tutarlı bir düzen istemciye sabitler).
        var ordered = folder.Entries
            .OrderByDescending(e => e.Kind == InventoryEntryKind.Folder)
            .ThenBy(e => e.Name, StringComparer.CurrentCulture)
            .ToList();

        var total = ordered.Count;
        var skip = (clampedPage - 1) * clampedSize;
        var pageEntries = ordered
            .Skip(skip)
            .Take(clampedSize)
            .Select(e => e with
            {
                // Ownership ayrımı (prompts/10 §2): öğe sahibi oturum agent'ıysa assetFetchable anlamlıdır.
                AssetFetchable = e.Kind == InventoryEntryKind.Item
                    && e.AssetId is not null
                    && e.OwnerId == fetch.AgentId,
            })
            .ToList();

        return new InventoryPageResult(
            InventoryFetchStatus.Found,
            new InventoryFolderView(
                folder.FolderId,
                folder.Name,
                folder.ParentId,
                folder.DescendentCount,
                OwnedBySession: folder.OwnerId == fetch.AgentId),
            fetch.AgentId,
            clampedPage,
            clampedSize,
            total,
            skip + clampedSize < total,
            pageEntries);
    }
}

/// <summary>REST yanıtı: sayfalı klasör görüntüsü.</summary>
public sealed record InventoryPageResult(
    InventoryFetchStatus Status,
    InventoryFolderView? Folder,
    Guid? AgentId,
    int Page,
    int PageSize,
    int TotalEntries,
    bool HasMore,
    IReadOnlyList<InventoryEntryData> Entries)
{
    public bool IsSuccess => Status == InventoryFetchStatus.Found;
}

/// <summary>REST yanıtı: klasör özeti (girişler üst düzey Entries alanında sayfalı döner).</summary>
public sealed record InventoryFolderView(
    Guid FolderId,
    string Name,
    Guid? ParentId,
    int? DescendentCount,
    /// <summary>Klasör sahibi oturum agent'ı mı (ownership ayrımı — kütüphane klasörü false).</summary>
    bool OwnedBySession);
