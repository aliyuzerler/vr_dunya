using Microsoft.EntityFrameworkCore;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Domain.Sessions;
using OpenSimGateway.Infrastructure.Persistence;

namespace OpenSimGateway.Infrastructure.Repositories;

/// <summary>
/// EF Core oturum repository'si. Ownership denetimi sorgunun kendisinde yapılır:
/// FindForOwnerAsync her zaman app_user_id filtresi uygular; başkasının oturumu
/// "yok" ile aynı sonuçtur (varlık sızıntısı yok).
/// </summary>
public sealed class SessionRepository(GatewayDbContext db) : ISessionRepository
{
    public async Task AddAsync(AppSession session, CancellationToken cancellationToken = default)
    {
        await db.Sessions.AddAsync(session, cancellationToken);
    }

    public Task<AppSession?> FindForOwnerAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default) =>
        db.Sessions.SingleOrDefaultAsync(s => s.Id == sessionId && s.AppUserId == ownerAppUserId, cancellationToken);

    public async Task<IReadOnlyList<AppSession>> ListForOwnerAsync(Guid ownerAppUserId, int take = 20, CancellationToken cancellationToken = default) =>
        await db.Sessions
            .AsNoTracking()
            .Where(s => s.AppUserId == ownerAppUserId)
            .OrderByDescending(s => s.CreatedAt)
            .Take(take)
            .ToListAsync(cancellationToken);

    public Task SaveAsync(CancellationToken cancellationToken = default) => db.SaveChangesAsync(cancellationToken);
}
