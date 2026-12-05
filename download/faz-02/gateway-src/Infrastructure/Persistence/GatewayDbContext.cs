using Microsoft.EntityFrameworkCore;
using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Infrastructure.Persistence;

/// <summary>
/// Gateway PostgreSQL bağlamı (Faz 02). Tablolar minimumda tutulur:
/// yalnızca <c>sessions</c> (prompts/02 Görev 5). Kullanıcı tablosu yok —
/// dev auth yapılandırmadan, gerçek kullanıcı sistemi Faz 05'te gelir.
/// </summary>
public sealed class GatewayDbContext(DbContextOptions<GatewayDbContext> options) : DbContext(options)
{
    public DbSet<AppSession> Sessions => Set<AppSession>();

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
    }
}
