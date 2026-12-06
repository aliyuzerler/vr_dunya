using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Domain.Store;

namespace OpenSimGateway.Infrastructure.Store;

/// <summary>
/// Katalog seed'i (Faz 13 Görev 5): dört ürün türünden ikişer örnek, çalışma
/// zamanında idempotent ekilir (SKU tekil dizini zaten korur; var olan atlanır).
/// Telif açısından temiz, uygulamaya özgü ürünlerdir (AGENTS.md §8).
/// </summary>
public static class CatalogSeeder
{
    private static readonly (string Sku, ProductKind Kind, string Name, string Description, decimal Price)[] SeedProducts =
    [
        ("cosmic-hair", ProductKind.Accessory, "Kozmik Saç", "Baştan yaratılmış parlak saç modeli.", 120m),
        ("starter-shades", ProductKind.Accessory, "Başlangıç Gözlüğü", "Sade güneş gözlüğü.", 40m),
        ("neon-jacket", ProductKind.AvatarCosmetic, "Neon Ceket", "Gece mürekkebi dokulu ceket kombin parçası.", 240m),
        ("midnight-cape", ProductKind.AvatarCosmetic, "Gece Yarısı Pelerini", "Yıldız desenli akışkan pelerin.", 320m),
        ("wave-pro", ProductKind.AnimationEntitlement, "Dalga Pro", "Gelişmiş el sallama animasyonu yetkisi.", 60m),
        ("dance-glow", ProductKind.AnimationEntitlement, "Dans Glow", "Işıklı dans animasyonu yetkisi.", 180m),
        ("lantern-table", ProductKind.RoomDecoration, "Fener Masa", "Mekâna sıcak ışık veren masa feneri.", 90m),
        ("skyplant-pot", ProductKind.RoomDecoration, "Gök Bitkisi", "Askıda duran yeşil bitki saksısı.", 70m),
    ];

    /// <summary>
    /// Seed'i uygular (idempotent): SKU'su zaten varsa o ürün atlanır. Migration
    /// sonrası uygulama açılışında ve test fabrikasında çağrılır.
    /// </summary>
    public static async Task SeedAsync(Persistence.GatewayDbContext db, ILogger? logger = null, CancellationToken cancellationToken = default)
    {
        var skus = SeedProducts.Select(p => p.Sku).ToList();
        var existing = await db.Products.Where(p => skus.Contains(p.Sku)).Select(p => p.Sku).ToListAsync(cancellationToken);
        var now = DateTimeOffset.UtcNow;
        var added = 0;

        foreach (var (sku, kind, name, description, price) in SeedProducts)
        {
            if (existing.Contains(sku))
            {
                continue;
            }

            db.Products.Add(Product.Create(sku, kind, name, description, price, now));
            added++;
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger?.LogInformation("Katalog seed'i: {Added} ürün eklendi", added);
        }
    }
}
