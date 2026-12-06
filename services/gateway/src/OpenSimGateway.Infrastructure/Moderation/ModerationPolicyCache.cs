using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using OpenSimGateway.Application.Moderation;
using OpenSimGateway.Domain.Moderation;
using OpenSimGateway.Infrastructure.Persistence;

namespace OpenSimGateway.Infrastructure.Moderation;

/// <summary>
/// Hot-path moderasyon politikası (Faz 14): block/mute listeleri, gizlilik
/// ayarları ve aktif sohbet yasakları (ChatOnly ban) kısa TTL önbellekten
/// sunulur — chat/presence olayı başına DB sorgusu yapılmaz. Yazma yolları
/// (block/mute/ban/settings) <see cref="Invalidate"/> ile anında düşürür.
/// </summary>
public sealed class ModerationPolicyCache(GatewayDbContext db) : IModerationPolicy
{
    private static readonly TimeSpan Ttl = TimeSpan.FromSeconds(30);

    private sealed record CachedSnapshot(ModerationPolicySnapshot Snapshot, DateTimeOffset ExpiresAt);

    private static readonly ConcurrentDictionary<Guid, CachedSnapshot> Snapshots = new();
    private static readonly ConcurrentDictionary<Guid, DateTimeOffset> SuppressedChecks = new();
    private static readonly object SuppressedGate = new();
    private static IReadOnlySet<Guid>? _suppressedUsers;
    private static DateTimeOffset _suppressedLoadedAt;

    public async Task<ModerationPolicySnapshot> GetSnapshotAsync(Guid appUserId, CancellationToken cancellationToken = default)
    {
        if (Snapshots.TryGetValue(appUserId, out var cached)
            && cached.ExpiresAt > DateTimeOffset.UtcNow)
        {
            return cached.Snapshot;
        }

        var blocked = await db.UserBlocks.AsNoTracking()
            .Where(b => b.AppUserId == appUserId)
            .Select(b => b.BlockedAppUserId)
            .ToListAsync(cancellationToken);
        var muted = await db.UserMutes.AsNoTracking()
            .Where(m => m.AppUserId == appUserId)
            .Select(m => m.MutedAppUserId)
            .ToListAsync(cancellationToken);
        var settings = await db.PrivacySettings.AsNoTracking()
            .SingleOrDefaultAsync(p => p.AppUserId == appUserId, cancellationToken);

        var snapshot = new ModerationPolicySnapshot(
            blocked.ToHashSet(),
            muted.ToHashSet(),
            settings?.AllowDirectMessages ?? DirectMessagePermission.Friends,
            settings?.ShowOnlineStatus ?? true,
            settings?.ShowLocation ?? false);

        Snapshots[appUserId] = new CachedSnapshot(snapshot, DateTimeOffset.UtcNow.Add(Ttl));
        return snapshot;
    }

    public async Task<bool> IsChatSuppressedAsync(Guid senderAppUserId, CancellationToken cancellationToken = default)
    {
        // Aktif sohbet yasağı seti global: 15 sn'de bir (veya Invalidate ile)
        // yeniden yüklenir. Paralel yeniden yükleme zararsızdır (idempotent).
        lock (SuppressedGate)
        {
            if (_suppressedUsers is null || DateTimeOffset.UtcNow - _suppressedLoadedAt > TimeSpan.FromSeconds(15))
            {
                _suppressedUsers = null; // bu çağrıda yeniden yüklenecek
            }
        }

        if (_suppressedUsers is null)
        {
            var now = DateTimeOffset.UtcNow;
            var banned = await db.Bans.AsNoTracking()
                .Where(b => b.Scope == BanScope.ChatOnly && b.RevokedAt == null)
                .Select(b => new { b.AppUserId, b.BannedUntil })
                .ToListAsync(cancellationToken);
            var set = banned.Where(b => b.BannedUntil is null || b.BannedUntil > now)
                .Select(b => b.AppUserId)
                .ToHashSet();
            lock (SuppressedGate)
            {
                _suppressedUsers = set;
                _suppressedLoadedAt = DateTimeOffset.UtcNow;
            }
        }

        return _suppressedUsers.Contains(senderAppUserId);
    }

    public void Invalidate(Guid appUserId)
    {
        Snapshots.TryRemove(appUserId, out _);
        lock (SuppressedGate)
        {
            // Ban değişimlerinde küresel sohbet yasağı seti de tazelenir.
            _suppressedUsers = null;
        }
    }
}
