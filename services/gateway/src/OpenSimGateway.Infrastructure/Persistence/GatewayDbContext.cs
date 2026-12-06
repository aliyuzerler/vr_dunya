using Microsoft.EntityFrameworkCore;
using OpenSimGateway.Domain.Sessions;
using OpenSimGateway.Domain.Store;
using OpenSimGateway.Domain.Wallet;

namespace OpenSimGateway.Infrastructure.Persistence;

/// <summary>
/// Gateway PostgreSQL bağlamı (Faz 02). Faz 13'e kadar yalnızca <c>sessions</c>;
/// Faz 13 ile uygulama ekonomisi tabloları eklenir: <c>wallets</c>,
/// <c>wallet_transactions</c>, <c>ledger_entries</c> (değişmez double-entry),
/// <c>products</c>, <c>orders</c>, <c>entitlements</c>.
/// </summary>
public sealed class GatewayDbContext(DbContextOptions<GatewayDbContext> options) : DbContext(options)
{
    public DbSet<AppSession> Sessions => Set<AppSession>();

    public DbSet<Wallet> Wallets => Set<Wallet>();

    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();

    public DbSet<LedgerEntry> LedgerEntries => Set<LedgerEntry>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<Entitlement> Entitlements => Set<Entitlement>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("gateway");

        modelBuilder.Entity<AppSession>(entity =>
        {
            entity.ToTable("sessions");
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Id).HasColumnName("id").ValueGeneratedNever();

            entity.Property(s => s.AppUserId).HasColumnName("app_user_id");
            entity.Property(s => s.OpenSimGridId).HasColumnName("open_sim_grid_id").HasMaxLength(128).IsRequired();
            // Grid tarafı ayrıntısı (agent id) — public değil ama protokol gizli verisi de değil.
            entity.Property(s => s.OpenSimAgentId).HasColumnName("open_sim_agent_id").HasMaxLength(128);
            entity.Property(s => s.Status).HasColumnName("status").HasConversion<int>();
            entity.Property(s => s.ReconnectState).HasColumnName("reconnect_state").HasConversion<int>();
            entity.Property(s => s.CreatedAt).HasColumnName("created_at");
            entity.Property(s => s.LastActivityAt).HasColumnName("last_activity_at");
            entity.Property(s => s.ClosedAt).HasColumnName("closed_at");

            // Kullanıcının oturumlarını listelemek için bileşik dizin.
            entity.HasIndex(s => new { s.AppUserId, s.CreatedAt }).HasDatabaseName("ix_sessions_app_user_created");
        });

        // ── Faz 13: uygulama ekonomisi (prompts/13) ─────────────────────────

        modelBuilder.Entity<Wallet>(entity =>
        {
            entity.ToTable("wallets");
            entity.HasKey(w => w.Id);
            entity.Property(w => w.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(w => w.AppUserId).HasColumnName("app_user_id");
            // Bakiye eşzamanlılık anahtarı: UPDATE ... WHERE balance = @eskiDeğer —
            // paralel double-spend denemesinde ikinci yazma 0 satır etkiler
            // (DbUpdateConcurrencyException → CONCURRENCY_CONFLICT; prompts/13 Testler).
            entity.Property(w => w.Balance).HasColumnName("balance").HasPrecision(18, 2).IsConcurrencyToken();
            entity.Property(w => w.Currency).HasColumnName("currency").HasMaxLength(8).IsRequired();
            entity.Property(w => w.CreatedAt).HasColumnName("created_at");
            entity.Property(w => w.UpdatedAt).HasColumnName("updated_at");

            // Kullanıcı başına TEK cüzdan (DB tekil dizini).
            entity.HasIndex(w => w.AppUserId).IsUnique().HasDatabaseName("ux_wallets_app_user");
            // Bakiye negatif OLAMAZ: double-spend son savunma hattı (prompts/13 Testler).
            entity.ToTable(t => t.HasCheckConstraint("ck_wallets_balance_nonnegative", "balance >= 0"));
        });

        modelBuilder.Entity<WalletTransaction>(entity =>
        {
            entity.ToTable("wallet_transactions");
            entity.HasKey(t => t.Id);
            entity.Property(t => t.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(t => t.WalletId).HasColumnName("wallet_id");
            entity.Property(t => t.Reference).HasColumnName("reference").HasMaxLength(64).IsRequired();
            entity.Property(t => t.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
            entity.Property(t => t.Kind).HasColumnName("kind").HasConversion<int>();
            entity.Property(t => t.Amount).HasColumnName("amount").HasPrecision(18, 2);
            entity.Property(t => t.OrderId).HasColumnName("order_id");
            entity.Property(t => t.CreatedAt).HasColumnName("created_at");

            // Değişmezliğin teknik yüzü: işlem tekrarsız (reference) + yeniden
            // oynatım tekilleştirilir (idempotency) — DB tekil dizinleri.
            entity.HasIndex(t => t.Reference).IsUnique().HasDatabaseName("ux_wallet_transactions_reference");
            entity.HasIndex(t => t.IdempotencyKey).IsUnique().HasDatabaseName("ux_wallet_transactions_idemkey");
            entity.HasIndex(t => new { t.WalletId, t.CreatedAt }).HasDatabaseName("ix_wallet_tx_wallet_created");
            entity.ToTable(t => t.HasCheckConstraint("ck_wallet_tx_amount_positive", "amount > 0"));
        });

        modelBuilder.Entity<LedgerEntry>(entity =>
        {
            entity.ToTable("ledger_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.TransactionReference).HasColumnName("transaction_reference").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Account).HasColumnName("account").HasMaxLength(128).IsRequired();
            entity.Property(e => e.Direction).HasColumnName("direction").HasConversion<int>();
            entity.Property(e => e.Amount).HasColumnName("amount").HasPrecision(18, 2);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at");

            // Denetim: referansla satırları bulmak; referans+yön tekil (double-entry çifti şaşmaz).
            entity.HasIndex(e => e.TransactionReference).HasDatabaseName("ix_ledger_entries_reference");
            entity.HasIndex(e => new { e.TransactionReference, e.Direction }).IsUnique()
                .HasDatabaseName("ux_ledger_entries_ref_direction");
            entity.ToTable(t => t.HasCheckConstraint("ck_ledger_amount_positive", "amount > 0"));
        });

        modelBuilder.Entity<Product>(entity =>
        {
            entity.ToTable("products");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(p => p.Sku).HasColumnName("sku").HasMaxLength(64).IsRequired();
            entity.Property(p => p.Kind).HasColumnName("kind").HasConversion<int>();
            entity.Property(p => p.Name).HasColumnName("name").HasMaxLength(128).IsRequired();
            entity.Property(p => p.Description).HasColumnName("description").HasMaxLength(512);
            entity.Property(p => p.Price).HasColumnName("price").HasPrecision(18, 2);
            entity.Property(p => p.Currency).HasColumnName("currency").HasMaxLength(8).IsRequired();
            entity.Property(p => p.IsActive).HasColumnName("is_active");
            entity.Property(p => p.CreatedAt).HasColumnName("created_at");

            entity.HasIndex(p => p.Sku).IsUnique().HasDatabaseName("ux_products_sku");
            entity.ToTable(t => t.HasCheckConstraint("ck_products_price_positive", "price > 0"));
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.ToTable("orders");
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(o => o.AppUserId).HasColumnName("app_user_id");
            entity.Property(o => o.ProductId).HasColumnName("product_id");
            entity.Property(o => o.Price).HasColumnName("price").HasPrecision(18, 2);
            entity.Property(o => o.Status).HasColumnName("status").HasConversion<int>();
            entity.Property(o => o.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128).IsRequired();
            entity.Property(o => o.ProviderReference).HasColumnName("provider_reference").HasMaxLength(128);
            entity.Property(o => o.CreatedAt).HasColumnName("created_at");
            entity.Property(o => o.CompletedAt).HasColumnName("completed_at");

            // Satın alma idempotent: kullanıcı başına aynı anahtar TEK sipariş.
            entity.HasIndex(o => new { o.AppUserId, o.IdempotencyKey }).IsUnique()
                .HasDatabaseName("ux_orders_user_idemkey");
            entity.HasIndex(o => new { o.AppUserId, o.CreatedAt }).HasDatabaseName("ix_orders_user_created");
            entity.ToTable(t => t.HasCheckConstraint("ck_orders_price_positive", "price > 0"));
        });

        modelBuilder.Entity<Entitlement>(entity =>
        {
            entity.ToTable("entitlements");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").ValueGeneratedNever();
            entity.Property(e => e.AppUserId).HasColumnName("app_user_id");
            entity.Property(e => e.ProductId).HasColumnName("product_id");
            entity.Property(e => e.Source).HasColumnName("source").HasMaxLength(32).IsRequired();
            entity.Property(e => e.GrantedAt).HasColumnName("granted_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");

            // Ürün sahipliği tekil: aynı ürün yeniden satın alınırsa AYNI yetki
            // kaydı yeniden aktifleşir (ikinci kayıt doğmaz).
            entity.HasIndex(e => new { e.AppUserId, e.ProductId }).IsUnique()
                .HasDatabaseName("ux_entitlements_user_product");
            entity.HasIndex(e => e.AppUserId).HasDatabaseName("ix_entitlements_app_user");
        });

    }
}
