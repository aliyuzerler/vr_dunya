using OpenSimGateway.Domain.Sessions;

namespace OpenSimGateway.Application.Sessions;

/// <summary>
/// Oturum kalıcılık portu (Infrastructure'da EF Core ile, testlerde
/// açıkça etiketlenmiş in-memory double ile uygulanır).
/// Sorgular kullanıcıya göre filtrelenmiş döner; ownership denetimi
/// sorgunun kendisinde yapılır (prompts/02 kabul: "Session ID tahmin
/// edilebilir olsa bile ownership kontrolü yapılır").
/// </summary>
public interface ISessionRepository
{
    /// <summary>Oturumu ekler ve kalıcılığa yazar.</summary>
    Task AddAsync(AppSession session, CancellationToken cancellationToken = default);

    /// <summary>Oturumu getirir; <paramref name="ownerAppUserId"/> eşleşmezse null döner (ownership sorguda).</summary>
    Task<AppSession?> FindForOwnerAsync(Guid sessionId, Guid ownerAppUserId, CancellationToken cancellationToken = default);

    /// <summary>Kullanıcının son oturumlarını getirir.</summary>
    Task<IReadOnlyList<AppSession>> ListForOwnerAsync(Guid ownerAppUserId, int take = 20, CancellationToken cancellationToken = default);

    /// <summary>Değişiklikleri kalıcılığa yazar.</summary>
    Task SaveAsync(CancellationToken cancellationToken = default);
}
