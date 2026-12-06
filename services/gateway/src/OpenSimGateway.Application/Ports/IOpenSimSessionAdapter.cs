using OpenSimGateway.Application.WorldEvents;

namespace OpenSimGateway.Application.Ports;

/// <summary>
/// OpenSimulator grid bağlantısının sonucu (adapter → uygulama; Faz 03).
/// </summary>
public enum GridConnectionOutcome
{
    /// <summary>Adapter grid bağlantısını kurdu (LibreMetaverse login başarılı; oturum Active).</summary>
    Connected = 0,

    /// <summary>
    /// Adapter bu oturum için grid bağlantısı kuramıyor: grid yapılandırılmamış,
    /// kullanıcının bağlı OpenSim hesabı yok ya da istenen grid kimliği tanımsız.
    /// Oturum AwaitingGrid'te kalır (sahte "bağlandı" üretilmez).
    /// </summary>
    NotAvailable = 1,

    /// <summary>Geçici başarısızlık (ağ zaman aşımı, grid yanıt vermiyor); yeniden denenebilir.</summary>
    TemporarilyFailed = 2,

    /// <summary>Grid oturumu reddedildi (kimlik bilgileri kabul edilmedi); aynı bilgilerle deneme anlamsız.</summary>
    Rejected = 3,

    /// <summary>Eşzamanlı grid oturumu üst sınırı dolu; kaynaklar boşalınca yeniden denenebilir.</summary>
    LimitReached = 4,
}

/// <summary>
/// Grid bağlantısı sonucu: sonuç kodu + başarılıysa OpenSim agent kimliği
/// (domain'e kaydedilir; public DTO'ya girmez).
/// </summary>
public sealed record GridConnectionResult(GridConnectionOutcome Outcome, string? AgentId = null)
{
    public static readonly GridConnectionResult NotAvailable = new(GridConnectionOutcome.NotAvailable);
    public static readonly GridConnectionResult TemporarilyFailed = new(GridConnectionOutcome.TemporarilyFailed);
    public static readonly GridConnectionResult Rejected = new(GridConnectionOutcome.Rejected);
    public static readonly GridConnectionResult LimitReached = new(GridConnectionOutcome.LimitReached);

    public static GridConnectionResult Connected(string agentId) =>
        new(GridConnectionOutcome.Connected, agentId);
}

/// <summary>
/// OpenSimAdapter katmanının uygulama port'u (DIP yönü: Application arayüzü tanımlar,
/// LibreMetaverse implementasyonu — Faz 03: login/logout; Faz 04: olay köprüsü + komutlar).
/// </summary>
public interface IOpenSimSessionAdapter
{
    /// <summary>
    /// Oturum için grid bağlantısını başlatır: kullanıcının sunucu tarafında bağlı
    /// OpenSim hesabı ile grid'e login olur (LibreMetaverse) VE başarılıysa
    /// normalleştirilmiş olayları (Faz 04) <paramref name="events"/> havuzuna
    /// yayınlamaya başlar. Grid kimlik bilgileri istemciden ALINMAZ (docs/02:
    /// server-side mapping).
    /// </summary>
    Task<GridConnectionResult> BeginGridConnectionAsync(Guid sessionId, Guid appUserId, string openSimGridId, IWorldEventSink events, CancellationToken cancellationToken = default);

    /// <summary>
    /// Oturumun grid bağlantısını kapatır (LibreMetaverse logout; olay abonelikleri
    /// bırakılır). Idempotanttır; bağlantı yoksa sessizce başarılı döner.
    /// WS bağlantısı düştüğünde çağrılır.
    /// </summary>
    Task EndGridConnectionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Askıdaki oturumun grid bağlantısı hâlâ açıksa yeniden kullanılır (Faz 12 —
    /// prompts/12 Görev 5 resume): LMV bağlantısı KALIR, olay akışı yeni
    /// <paramref name="events"/> havuzuna döner. Bağlantı yoksa false döner
    /// (çağıran yeni login akışına düşer — güvenli re-login). Grid logout'u
    /// yapılmaz; session ownership WorldCommandService'te değil, çağıran
    /// SessionService'te denetlenmiştir.
    /// </summary>
    Task<bool> TryResumeGridConnectionAsync(Guid sessionId, IWorldEventSink events, CancellationToken cancellationToken = default);

    /// <summary>
    /// Doğrulanmış istemci komutunu oturumun grid bağlantısında yürütür (Faz 04
    /// allowlist: avatar.move / avatar.look / chat.send). Doğrulama ve ownership
    /// kontrolü WorldCommandService'te yapılmıştır; adapter yalnızca yürütür.
    /// </summary>
    Task<CommandOutcome> ExecuteCommandAsync(Guid sessionId, WorldCommand command, CancellationToken cancellationToken = default);
}
