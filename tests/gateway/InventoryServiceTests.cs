using OpenSimGateway.Application.Inventory;
using Xunit;

namespace OpenSimGateway.Tests;

/// <summary>
/// InventoryService birim testleri (Faz 10 — prompts/10 §2-3): sayfalama
/// (kelepçe + hasMore), klasör-önce sıralama, ownership ayrımı ve durum
/// geçişi. Kaynak ETİKETLİ fake double'dır (gerçek LMV hattı env-gated).
/// </summary>
public sealed class InventoryServiceTests
{
    private static readonly Guid SessionId = new("447eee71-4f3b-4251-b033-71dfde1b1c46");
    private static readonly Guid AgentId = new("1d5f67b7-63e8-488f-9b06-3301e244345e");
    private static readonly Guid OtherOwnerId = new("2d5f67b7-63e8-488f-9b06-3301e244345e");
    private static readonly Guid FolderId = new("c7a9e1f2-3333-4444-8555-666677778888");
    private static readonly Guid RootId = new("d7a9e1f2-3333-4444-8555-666677778888");

    private static InventoryFolderData RootFolder(params InventoryEntryData[] entries) =>
        new(RootId, "Ana Klasör", null, AgentId, entries.Length, entries);

    private static InventoryEntryData Item(string name, Guid ownerId, Guid? assetId = null) =>
        InventoryEntryData.Item(
            Guid.NewGuid(), name, RootId, ownerId, assetId,
            assetId is null ? null : "Texture", "Texture",
            new InventoryPermissionsSummary(CanCopy: true, CanModify: false, CanTransfer: true));

    private static InventoryEntryData SubFolder(string name) =>
        InventoryEntryData.Folder(Guid.NewGuid(), name, RootId, AgentId, 2);

    [Fact]
    public async Task Sayfalama_Boyut_Kelepcesi_Ve_HasMore()
    {
        var entries = Enumerable.Range(0, 25).Select(i => Item($"öğe-{i:00}", AgentId)).ToArray();
        var source = new FakeInventorySource
        {
            Handler = (_, _) => InventoryFetchResult.Found(RootFolder(entries), AgentId),
        };
        var service = new InventoryService(source);

        // pageSize 10 ile 25 öğe: 3 sayfa; 2. sayfada hasMore, 3. sayfada yok.
        var page2 = await service.GetFolderPageAsync(SessionId, null, page: 2, pageSize: 10);
        Assert.True(page2.IsSuccess);
        Assert.Equal(10, page2.Entries.Count);
        Assert.Equal(25, page2.TotalEntries);
        Assert.True(page2.HasMore);

        var page3 = await service.GetFolderPageAsync(SessionId, null, page: 3, pageSize: 10);
        Assert.Equal(5, page3.Entries.Count);
        Assert.False(page3.HasMore);

        // Kelepçe: pageSize 500 → 100; page 0 → 1
        var clamped = await service.GetFolderPageAsync(SessionId, null, page: 0, pageSize: 500);
        Assert.Equal(1, clamped.Page);
        Assert.Equal(100, clamped.PageSize);
    }

    [Fact]
    public async Task Klasorler_Once_Siralanir_Sayfada_Kalir()
    {
        var entries = new InventoryEntryData[]
        {
            Item("z-öğe", AgentId),
            SubFolder("orta klasör"),
            Item("a-öğe", AgentId),
            SubFolder("baş klasör"),
        };
        var source = new FakeInventorySource
        {
            Handler = (_, _) => InventoryFetchResult.Found(RootFolder(entries), AgentId),
        };
        var service = new InventoryService(source);

        var page = await service.GetFolderPageAsync(SessionId, null, page: 1, pageSize: 50);

        var kinds = page.Entries.Select(e => e.Kind).ToList();
        Assert.Equal([InventoryEntryKind.Folder, InventoryEntryKind.Folder, InventoryEntryKind.Item, InventoryEntryKind.Item], kinds);
        Assert.Equal("baş klasör", page.Entries[0].Name); // tr kültürel sıralama
        Assert.Equal("a-öğe", page.Entries[2].Name);
    }

    [Fact]
    public async Task Ownership_Yabanci_Sahipli_Oge_AssetFetchable_Degil()
    {
        var entries = new InventoryEntryData[]
        {
            Item("kendi-öğem", AgentId, Guid.NewGuid()),
            Item("başkasının-öğesi", OtherOwnerId, Guid.NewGuid()),
            Item("asset yok", AgentId),
        };
        var source = new FakeInventorySource
        {
            Handler = (_, _) => InventoryFetchResult.Found(RootFolder(entries), AgentId),
        };
        var service = new InventoryService(source);

        var page = await service.GetFolderPageAsync(SessionId, null, page: 1, pageSize: 50);

        var mine = page.Entries.Single(e => e.Name == "kendi-öğem");
        var foreign = page.Entries.Single(e => e.Name == "başkasının-öğesi");
        var noAsset = page.Entries.Single(e => e.Name == "asset yok");
        Assert.True(mine.AssetFetchable);                       // kendi + asset var
        Assert.False(foreign.AssetFetchable);                   // sahibi başkası
        Assert.False(noAsset.AssetFetchable);                   // asset kimliği yok
        Assert.Equal(OtherOwnerId.ToString(), foreign.OwnerId.ToString()); // ownership korunur
        Assert.True(page.Folder!.OwnedBySession);              // klasör oturum agent'ının
    }

    [Fact]
    public async Task Durum_Gecisi_NotFound_NotActive_Unavailable()
    {
        var cases = new (InventoryFetchResult Result, InventoryFetchStatus Expected)[]
        {
            (InventoryFetchResult.NotFound(), InventoryFetchStatus.NotFound),
            (InventoryFetchResult.NotActive(), InventoryFetchStatus.NotActive),
            (InventoryFetchResult.Unavailable(), InventoryFetchStatus.Unavailable),
        };

        foreach (var (result, expected) in cases)
        {
            var service = new InventoryService(new FakeInventorySource { Handler = (_, _) => result });
            var page = await service.GetFolderPageAsync(SessionId, null, page: 1, pageSize: 50);
            Assert.False(page.IsSuccess);
            Assert.Equal(expected, page.Status);
            Assert.Null(page.Folder);
            Assert.Empty(page.Entries);
        }
    }
}
