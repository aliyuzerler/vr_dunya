namespace OpenSimGateway.Application.Inventory;

/// <summary>Tek envanter girişi türü (Faz 10): klasör ya da öğe.</summary>
public enum InventoryEntryKind
{
    Folder = 0,
    Item = 1,
}

/// <summary>
/// Öğe izin özeti (sahip bakış açısıyla; LibreMetaverse Permissions mask'larından
/// çözülür). Boole bayrakları UI rozetleri için; aksiyon uygulaması (giyme,
/// verme, kopyalama) bu fazda yoktur — bayraklar bilgilendirmedir.
/// </summary>
public sealed record InventoryPermissionsSummary(bool CanCopy, bool CanModify, bool CanTransfer);

/// <summary>
/// Envanter girişi (klasör veya öğe). Sözleşme alanları (prompts/10):
/// item UUID, asset UUID, type, parent folder ve ownership korunur;
/// LLUDP/protokol ham verisi sızdırılmaz.
/// </summary>
public sealed record InventoryEntryData(
    Guid Id,
    InventoryEntryKind Kind,
    string Name,
    Guid ParentId,
    Guid OwnerId,
    /// <summary>Öğeye bağlı varlık kimliği; klasörlerde null.</summary>
    Guid? AssetId,
    /// <summary>Grid varlık türü adı (örn. Texture, Bodypart, Clothing); normalize edilmiş metin.</summary>
    string? AssetType,
    /// <summary>Envanter türü adı (örn. Folder, Object, Landmark).</summary>
    string? InventoryType,
    /// <summary>Klasörse alt öğe sayısı (grid bildirimi; yoksa null).</summary>
    int? DescendentCount,
    /// <summary>Öğeyse izin özeti; klasörlerde null.</summary>
    InventoryPermissionsSummary? Permissions,
    /// <summary>Öğe varlık kaynağına (GLB hattı) uygun mu — bu fazda yalnız bilgilendirici.</summary>
    bool AssetFetchable)
{
    public static InventoryEntryData Folder(Guid id, string name, Guid parentId, Guid ownerId, int? descendentCount) =>
        new(id, InventoryEntryKind.Folder, name, parentId, ownerId, null, null, "Folder", descendentCount, null, AssetFetchable: false);

    public static InventoryEntryData Item(
        Guid id, string name, Guid parentId, Guid ownerId, Guid? assetId,
        string? assetType, string? inventoryType, InventoryPermissionsSummary permissions) =>
        new(id, InventoryEntryKind.Item, name, parentId, ownerId, assetId, assetType, inventoryType,
            null, permissions, AssetFetchable: false);
}

/// <summary>Bir klasörün tam görüntüsü (çocuklarıyla; pagination serviste uygulanır).</summary>
public sealed record InventoryFolderData(
    Guid FolderId,
    string Name,
    Guid? ParentId,
    Guid OwnerId,
    int? DescendentCount,
    IReadOnlyList<InventoryEntryData> Entries);

/// <summary>Envanter kaynak sonucu (sahte veri üretilmez — AGENTS.md §9).</summary>
public enum InventoryFetchStatus
{
    /// <summary>Klasör görüntüsü alındı.</summary>
    Found = 0,

    /// <summary>Klasör bilinmiyor (404) — yerel ağaçta yok.</summary>
    NotFound = 1,

    /// <summary>Oturumun canlı grid bağlantısı yok (NotActive).</summary>
    NotActive = 2,

    /// <summary>Grid envanter servisi başarısız/erişilemez (kapabilities hata verdi).</summary>
    Unavailable = 3,
}

public sealed record InventoryFetchResult(InventoryFetchStatus Status, InventoryFolderData? Folder, Guid? AgentId)
{
    public static InventoryFetchResult Found(InventoryFolderData folder, Guid agentId) =>
        new(InventoryFetchStatus.Found, folder, agentId);

    public static InventoryFetchResult NotFound() => new(InventoryFetchStatus.NotFound, null, null);

    public static InventoryFetchResult NotActive() => new(InventoryFetchStatus.NotActive, null, null);

    public static InventoryFetchResult Unavailable() => new(InventoryFetchStatus.Unavailable, null, null);
}

/// <summary>
/// Envanter klasör kaynağı (Faz 10): oturumun grid envanterinden klasör görüntüsü
/// çeker. Uygulama: LibreMetaverse (Store yerel ağacı + FolderContentsAsync caps
/// hattı). folderId null → kullanıcının kök klasörü.
/// </summary>
public interface IInventorySource
{
    Task<InventoryFetchResult> GetFolderAsync(Guid sessionId, Guid? folderId, CancellationToken cancellationToken = default);
}

/// <summary>Envanter değişim bildirimini geçersizleştiren (cache temizleyen) arayüz.</summary>
public interface IInventoryCacheInvalidator
{
    /// <summary>Oturumun tüm klasör önbelleğini düşürür (ItemReceived/FolderUpdated).</summary>
    void InvalidateSession(Guid sessionId);
}
