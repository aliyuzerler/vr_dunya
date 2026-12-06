namespace OpenSimGateway.Domain.Sessions;

/// <summary>
/// Gateway app oturumunun domain modeli (Faz 02 Görev 4).
///
/// Kapsam kuralı (AGENTS.md §5 ve prompts/02 Görev 4): bu modelde yalnızca
/// oturumun ömrünü ve durumunu tanımlayan veriler tutulur. OpenSimulator
/// protokolünün gizli/hassas verileri — circuit code, session key, seed
/// capability URL'leri — bu modele ve public DTO'lara ASLA girmez; bunlar
/// Faz 03'te yalnız OpenSimAdapter katmanının içinde yaşar.
/// </summary>
public sealed class AppSession
{
    // EF Core için parametresiz kurucu; dışarıdan factory metotlarla üretilir.
    private AppSession()
    {
    }

    /// <summary>Oturum kimliği (UUID v4) — istemciye açık, tahmin edilemez.</summary>
    public Guid Id { get; private set; }

    /// <summary>Gateway app kullanıcı kimliği. Kullanıcı sistemi Faz 05'te gelir; dev auth sabit kullanıcı üretir.</summary>
    public Guid AppUserId { get; private set; }

    /// <summary>Bağlanılan OpenSimulator grid'in kimliği (grid ID/etiketi). Login URI değil — hassas değildir.</summary>
    public string OpenSimGridId { get; private set; } = string.Empty;

    /// <summary>Grid tarafındaki agent kimliği (avatar UUID). Faz 03'te dolacak; public DTO'ya girmez.</summary>
    public string? OpenSimAgentId { get; private set; }

    public SessionStatus Status { get; private set; }

    public ReconnectState ReconnectState { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastActivityAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    /// <summary>Yeni oturum: grid bağlantısı bekliyor durumunda doğar.</summary>
    public static AppSession Start(Guid appUserId, string openSimGridId, DateTimeOffset now)
    {
        if (appUserId == Guid.Empty)
        {
            throw new ArgumentException("AppUserId boş olamaz.", nameof(appUserId));
        }
        if (string.IsNullOrWhiteSpace(openSimGridId))
        {
            throw new ArgumentException("OpenSimGridId boş olamaz.", nameof(openSimGridId));
        }

        return new AppSession
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            OpenSimGridId = openSimGridId,
            Status = SessionStatus.AwaitingGrid,
            ReconnectState = ReconnectState.None,
            CreatedAt = now,
            LastActivityAt = now,
        };
    }

    /// <summary>Son etkinlik damgasını güncelle (kalp atışı / mesaj / komut).</summary>
    public void Touch(DateTimeOffset now)
    {
        if (Status is SessionStatus.Closed or SessionStatus.Failed)
        {
            return; // kapalı oturumda etkinlik damgası anlamsızdır
        }
        LastActivityAt = now;
    }

    /// <summary>Oturumu kapat. Idempotent: kapalı oturumda no-op.</summary>
    public void Close(DateTimeOffset now)
    {
        if (Status is SessionStatus.Closed or SessionStatus.Failed)
        {
            return;
        }
        Status = SessionStatus.Closed;
        ReconnectState = ReconnectState.Aborted;
        ClosedAt = now;
        LastActivityAt = now;
    }

    /// <summary>
    /// Grid bağlantısı başarılı: oturum aktif (Faz 03 — LibreMetaverse login sonucu).
    /// Agent kimliği yalnız domain'de tutulur; public DTO'ya girmez.
    /// </summary>
    public void MarkGridConnectionSucceeded(string? openSimAgentId, DateTimeOffset now)
    {
        if (Status != SessionStatus.AwaitingGrid)
        {
            return;
        }
        Status = SessionStatus.Active;
        ReconnectState = ReconnectState.None;
        OpenSimAgentId = openSimAgentId;
        LastActivityAt = now;
    }

    /// <summary>
    /// Grid bağlantısı kurulamadı ama oturum kurtarılabilir: oturum grid bekleme
    /// durumunda kalır (grid yapılandırılmamış / geçici ağ koşulu / eşzamanlı oturum
    /// üst sınırı dolu — istemci daha sonra yeniden deneyebilir).
    /// </summary>
    public void MarkGridConnectionFailed(DateTimeOffset now)
    {
        if (Status != SessionStatus.AwaitingGrid)
        {
            return;
        }
        // Bu oturum için "başarısızlık" iddiası yok; bağlantı kurulamadı ve bekleme sürüyor.
        ReconnectState = ReconnectState.Pending;
        LastActivityAt = now;
    }

    /// <summary>
    /// Grid oturumu REDDEDİLDİ (grid kimlik bilgileri kabul edilmedi gibi kurtarılamayan
    /// neden) — oturum kullanılamaz (Faz 03). Aynı bilgilerle yeniden deneme anlamsızdır.
    /// </summary>
    public void MarkGridConnectionRejected(DateTimeOffset now)
    {
        if (Status != SessionStatus.AwaitingGrid)
        {
            return;
        }
        Status = SessionStatus.Failed;
        ReconnectState = ReconnectState.Aborted;
        LastActivityAt = now;
    }

    /// <summary>
    /// WS bağlantısı düştü ama grid bağlantısı yaşamaya devam ediyor (Faz 12 —
    /// prompts/12 Görev 5): oturum yeniden bağlanma (resume) için askıya alınır.
    /// Kayıt kapanmaz; grace süresi içinde istemci aynı sessionId ile dönerse
    /// grid oturumu yeniden kullanılır, dolmadıysa zaman aşımı temizliği kapatır.
    /// </summary>
    public void Suspend(DateTimeOffset now)
    {
        if (Status is SessionStatus.Closed or SessionStatus.Failed)
        {
            return; // kapanmış/başarısız oturum askıya alınamaz
        }
        ReconnectState = ReconnectState.Pending;
        LastActivityAt = now;
    }

    /// <summary>Askıdaki oturum yeniden bağlandı (resume) — bekleyen reconnect temizlenir.</summary>
    public void MarkResumed(DateTimeOffset now)
    {
        if (Status is SessionStatus.Closed or SessionStatus.Failed)
        {
            return;
        }
        ReconnectState = ReconnectState.None;
        LastActivityAt = now;
    }

    /// <summary>
    /// Askıdaki oturum grace süresi içinde resume edilebilir mi? (Faz 12 —
    /// yeniden WS bağlantısında bu kontrolle resume ya da yeni login kararı verilir.)
    /// </summary>
    public bool IsResumable(TimeSpan grace, DateTimeOffset now)
    {
        return Status == SessionStatus.Active
            && ReconnectState == ReconnectState.Pending
            && LastActivityAt is { } last && now - last <= grace;
    }

    // ── EF Core yeniden hidratlama için iç erişim ─────────────────────────────

    /// <summary>EF Core materializer'ı için; domain kurallarını bypass etmez (yalnız yükleme).</summary>
    internal static AppSession Rehydrate(
        Guid id,
        Guid appUserId,
        string openSimGridId,
        string? openSimAgentId,
        SessionStatus status,
        ReconnectState reconnectState,
        DateTimeOffset createdAt,
        DateTimeOffset? lastActivityAt,
        DateTimeOffset? closedAt) => new()
    {
        Id = id,
        AppUserId = appUserId,
        OpenSimGridId = openSimGridId,
        OpenSimAgentId = openSimAgentId,
        Status = status,
        ReconnectState = reconnectState,
        CreatedAt = createdAt,
        LastActivityAt = lastActivityAt,
        ClosedAt = closedAt,
    };
}
