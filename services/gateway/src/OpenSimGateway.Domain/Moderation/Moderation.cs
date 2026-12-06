namespace OpenSimGateway.Domain.Moderation;

/// <summary>Raporlanan hedef türü (prompts/14 Görev 1).</summary>
public enum ModerationTargetType
{
    /// <summary>Kullanıcı (avatar).</summary>
    User = 0,

    /// <summary>Bölgedeki nesne (prim/rez).</summary>
    Object = 1,

    /// <summary>Sohbet mesajı (referans: sourceId/konum bilgisiyle).</summary>
    ChatMessage = 2,
}

/// <summary>Şikâyet gerekçe kataloğu (sözleşmeli; serbest metin gerekçe YOK).</summary>
public enum ModerationReasonCode
{
    Harassment = 0,
    Hate = 1,
    Spam = 2,
    InappropriateContent = 3,
    Cheating = 4,
    PrivacyViolation = 5,
    Other = 6,
}

/// <summary>Vaka durumu (durum makinesi: Open→UnderReview→Actioned/Dismissed/Resolved; Actioned→Appealed).</summary>
public enum ModerationCaseStatus
{
    /// <summary>Yeni rapor; moderatör bakmadı.</summary>
    Open = 0,

    /// <summary>Bir moderatör üstlendi.</summary>
    UnderReview = 1,

    /// <summary>Yaptırım uygulandı (ban/mute). Kullanıcı itiraz edebilir.</summary>
    Actioned = 2,

    /// <summary>Yaptırımsız kapatıldı (şikâyet groundless).</summary>
    Dismissed = 3,

    /// <summary>Sonuçlandı (yaptırımsız çözüm / itiraz kararı).</summary>
    Resolved = 4,

    /// <summary>Yaptırıma itiraz edildi; moderasyon yeniden inceler.</summary>
    Appealed = 5,
}

/// <summary>
/// Moderasyon vakası (Faz 14 — prompts/14 Görev 1-2): kullanıcı şikâyeti ve
/// moderatör karar zincirinin kökü. Kanıt referansı ham veri DEĞİL, işaretçidir
/// (log/correlation id) — içerik kopyası taşınmaz (gizlilik, PHASE-14 §retention).
/// </summary>
public sealed class ModerationCase
{
    private ModerationCase()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Bildiren kullanıcı.</summary>
    public Guid ReporterAppUserId { get; private set; }

    public ModerationTargetType TargetType { get; private set; }

    /// <summary>Hedef kullanıcı (varsa; nesne/mesaj raporlarında null olabilir).</summary>
    public Guid? TargetAppUserId { get; private set; }

    /// <summary>Hedef referansı: OpenSim agent UUID / nesne UUID / mesaj kaynağı kimliği.</summary>
    public string TargetReference { get; private set; } = string.Empty;

    public ModerationReasonCode ReasonCode { get; private set; }

    /// <summary>Bildirenin açıklaması (≤2000 karakter).</summary>
    public string Description { get; private set; } = string.Empty;

    public ModerationCaseStatus Status { get; private set; }

    /// <summary>Üstlenen moderatör (null = henüz alınmadı).</summary>
    public Guid? AssignedModeratorId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Yaptırıma itiraz metni (yalnızca Actioned sonrası dolabilir).</summary>
    public string? AppealText { get; private set; }

    public DateTimeOffset? AppealedAt { get; private set; }

    public static ModerationCase Open(
        Guid reporterAppUserId,
        ModerationTargetType targetType,
        Guid? targetAppUserId,
        string targetReference,
        ModerationReasonCode reasonCode,
        string description,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(targetReference) && targetAppUserId is null)
        {
            throw new ArgumentException("Hedef referans ya da hedef kullanıcı zorunludur.");
        }

        if (description.Length > 2000)
        {
            throw new ArgumentOutOfRangeException(nameof(description), "Açıklama en fazla 2000 karakter olabilir.");
        }

        return new ModerationCase
        {
            Id = Guid.NewGuid(),
            ReporterAppUserId = reporterAppUserId,
            TargetType = targetType,
            TargetAppUserId = targetAppUserId,
            TargetReference = targetReference ?? string.Empty,
            ReasonCode = reasonCode,
            Description = description ?? string.Empty,
            Status = ModerationCaseStatus.Open,
            CreatedAt = now,
            UpdatedAt = now,
        };
    }

    /// <summary>Moderatör vakayı üstlenir (audit action ile birlikte çağrılır).</summary>
    public void Assign(Guid moderatorId, DateTimeOffset now)
    {
        AssignedModeratorId = moderatorId;
        if (Status == ModerationCaseStatus.Open)
        {
            Status = ModerationCaseStatus.UnderReview;
            UpdatedAt = now;
        }
    }

    /// <summary>Yaptırım uygulandı (ban/mute); itiraz hakkı doğar.</summary>
    public void MarkActioned(DateTimeOffset now)
    {
        Status = ModerationCaseStatus.Actioned;
        UpdatedAt = now;
    }

    public void MarkDismissed(DateTimeOffset now)
    {
        Status = ModerationCaseStatus.Dismissed;
        UpdatedAt = now;
    }

    public void MarkResolved(DateTimeOffset now)
    {
        Status = ModerationCaseStatus.Resolved;
        UpdatedAt = now;
    }

    /// <summary>Yaptırıma itiraz (yalnız hedef kullanıcı yapabilir — service katmanı denetler).</summary>
    public void FileAppeal(string appealText, DateTimeOffset now)
    {
        if (Status != ModerationCaseStatus.Actioned)
        {
            throw new InvalidOperationException("Yalnız uygulanmış yaptırıma itiraz edilebilir.");
        }

        if (string.IsNullOrWhiteSpace(appealText) || appealText.Length > 2000)
        {
            throw new ArgumentException("İtiraz metni 1..2000 karakter olmalı.");
        }

        AppealText = appealText;
        AppealedAt = now;
        Status = ModerationCaseStatus.Appealed;
        UpdatedAt = now;
    }
}

/// <summary>Moderatör işlem türü (audit trail kaydının eylemi).</summary>
public enum ModerationActionKind
{
    /// <summary>Vaka üstlenindi (inceleme başladı).</summary>
    Claim = 0,

    /// <summary>Uyarı notu (yaptırımsız).</summary>
    Note = 1,

    /// <summary>Kullanıcı susturuldu (chat görünürlüğü kısıtı).</summary>
    Mute = 2,

    /// <summary>Susturma kaldırıldı.</summary>
    Unmute = 3,

    /// <summary>Kullanıcı banlandı (giriş kapatıldı).</summary>
    Ban = 4,

    /// <summary>Ban kaldırıldı.</summary>
    Unban = 5,

    /// <summary>Vaka groundless kapatıldı.</summary>
    Dismiss = 6,

    /// <summary>Vaka sonuçlandı.</summary>
    Resolve = 7,
}

/// <summary>
/// Değişmez moderatör işlem kaydı (prompts/14 Görev 2 + 8: "moderatör işlemlerini
/// logla"; güncelleme API'si YOK — yalnız eklenir). Her yaptırım bir vakaya
/// bağlıdır: vaka dışı (keyfi) yaptırım uygulanamaz.
/// </summary>
public sealed class ModerationAction
{
    private ModerationAction()
    {
    }

    public Guid Id { get; private set; }

    public Guid CaseId { get; private set; }

    /// <summary>İşlemi yapan moderatör (audit: kim, ne zaman, ne yaptı).</summary>
    public Guid ModeratorAppUserId { get; private set; }

    public ModerationActionKind ActionKind { get; private set; }

    public ModerationReasonCode? ReasonCode { get; private set; }

    /// <summary>Moderatör notu (≤2000; gerekçe şart — keyfi işlem izi bırakmaz).</summary>
    public string Notes { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public static ModerationAction Record(
        Guid caseId,
        Guid moderatorAppUserId,
        ModerationActionKind actionKind,
        ModerationReasonCode? reasonCode,
        string notes,
        DateTimeOffset now)
    {
        if (string.IsNullOrWhiteSpace(notes) || notes.Length > 2000)
        {
            // Keyfi admin erişimini engelleme (Görev 8): işlem gerekçesiz bırakılamaz.
            throw new ArgumentException("İşlem notu zorunludur (1..2000 karakter).");
        }

        return new ModerationAction
        {
            Id = Guid.NewGuid(),
            CaseId = caseId,
            ModeratorAppUserId = moderatorAppUserId,
            ActionKind = actionKind,
            ReasonCode = reasonCode,
            Notes = notes,
            CreatedAt = now,
        };
    }
}

/// <summary>Kullanıcının engellediği kullanıcı (block: chat + arkadaşlık teklifi reddi).</summary>
public sealed class UserBlock
{
    private UserBlock()
    {
    }

    public Guid Id { get; private set; }

    /// <summary>Engelleyen (sahip).</summary>
    public Guid AppUserId { get; private set; }

    /// <summary>Engellenen.</summary>
    public Guid BlockedAppUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserBlock Block(Guid appUserId, Guid blockedAppUserId, DateTimeOffset now)
    {
        if (appUserId == blockedAppUserId)
        {
            throw new ArgumentException("Kendini engelleyemezsin.");
        }

        return new UserBlock
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            BlockedAppUserId = blockedAppUserId,
            CreatedAt = now,
        };
    }
}

/// <summary>Kullanıcının sessize aldığı kullanıcı (mute: yalnız sohbet görünürlüğü).</summary>
public sealed class UserMute
{
    private UserMute()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppUserId { get; private set; }

    public Guid MutedAppUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static UserMute Mute(Guid appUserId, Guid mutedAppUserId, DateTimeOffset now)
    {
        if (appUserId == mutedAppUserId)
        {
            throw new ArgumentException("Kendini sessize alamazsın.");
        }

        return new UserMute
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            MutedAppUserId = mutedAppUserId,
            CreatedAt = now,
        };
    }
}

/// <summary>Ban kapsamı: Full = giriş engeli; ChatOnly = moderatör sohbet yasağı (mute).</summary>
public enum BanScope
{
    /// <summary>Giriş ve tüm katılım kapalı (login reddi).</summary>
    Full = 0,

    /// <summary>Yalnız sohbet yayını kapalı (moderatör mute yaptırımı; giriş serbest).</summary>
    ChatOnly = 1,
}

/// <summary>
/// Aktif ban kaydı (prompts/14 Görev 1). Full: giriş engeli; ChatOnly: sohbet
/// yasağı (moderatör mute — her ban bir vakadan doğar, keyfi ban yok).
/// </summary>
public sealed class BanRecord
{
    private BanRecord()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppUserId { get; private set; }

    public ModerationReasonCode ReasonCode { get; private set; }

    /// <summary>Bağlı vaka (her ban bir vakadan doğar — keyfi ban yok).</summary>
    public Guid CaseId { get; private set; }

    public BanScope Scope { get; private set; }

    /// <summary>Ban bitişi (null = süresiz). Süreli ban dolunca kısıt kalkar.</summary>
    public DateTimeOffset? BannedUntil { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Ban kaldırıldıysa damga (moderatör Unban/Unmute aksiyonu).</summary>
    public DateTimeOffset? RevokedAt { get; private set; }

    public static BanRecord Ban(
        Guid appUserId,
        ModerationReasonCode reasonCode,
        Guid caseId,
        BanScope scope,
        DateTimeOffset? bannedUntil,
        DateTimeOffset now)
    {
        if (scope == BanScope.ChatOnly && bannedUntil is null)
        {
            // Sohbet yasağı süreli olmak zorundadır: süresiz chat yasağı yerine Full kullanılır.
            throw new ArgumentException("Sohbet yasağı süreli olmalı (Full ban ayrı yaptırımdır).");
        }

        return new BanRecord
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            ReasonCode = reasonCode,
            CaseId = caseId,
            Scope = scope,
            BannedUntil = bannedUntil,
            CreatedAt = now,
        };
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            RevokedAt = now;
        }
    }

    /// <summary>Ban şu an geçerli mi (süreli banların dolması).</summary>
    public bool IsActive(DateTimeOffset now) =>
        RevokedAt is null && (BannedUntil is null || BannedUntil > now);
}

/// <summary>Doğrudan mesaj izni (prompts/14 Görev 4).</summary>
public enum DirectMessagePermission
{
    /// <summary>Herkes DM atabilir.</summary>
    Everyone = 0,

    /// <summary>Yalnız arkadaşlar.</summary>
    Friends = 1,

    /// <summary>Kimse (tüm DM'ler reddedilir).</summary>
    None = 2,
}

/// <summary>Arkadaş listesi görünürlüğü.</summary>
public enum FriendListVisibility
{
    Everyone = 0,
    Friends = 1,
    Private = 2,
}

/// <summary>
/// Kullanıcı gizlilik ayarları (prompts/14 Görev 4). Kullanıcı başına tekil;
/// ilk erişimde varsayılanlarla doğar (herkese açık olmayan varsayılanlar:
/// DM=Friends, konum kapalı — güvenli taraf).
/// </summary>
public sealed class PrivacySettings
{
    private PrivacySettings()
    {
    }

    public Guid AppUserId { get; private set; }

    public DirectMessagePermission AllowDirectMessages { get; private set; } = DirectMessagePermission.Friends;

    /// <summary>Çevrimiçi durumum arkadaşlarıma görünür mü.</summary>
    public bool ShowOnlineStatus { get; private set; } = true;

    public FriendListVisibility FriendListVisibility { get; private set; } = FriendListVisibility.Friends;

    /// <summary>Bulunduğum bölge/konum başkalarına görünür mü.</summary>
    public bool ShowLocation { get; private set; } = false;

    public DateTimeOffset UpdatedAt { get; private set; }

    public static PrivacySettings Defaults(Guid appUserId, DateTimeOffset now) =>
        new()
        {
            AppUserId = appUserId,
            AllowDirectMessages = DirectMessagePermission.Friends,
            ShowOnlineStatus = true,
            FriendListVisibility = FriendListVisibility.Friends,
            ShowLocation = false,
            UpdatedAt = now,
        };

    public void Update(
        DirectMessagePermission allowDirectMessages,
        bool showOnlineStatus,
        FriendListVisibility friendListVisibility,
        bool showLocation,
        DateTimeOffset now)
    {
        AllowDirectMessages = allowDirectMessages;
        ShowOnlineStatus = showOnlineStatus;
        FriendListVisibility = friendListVisibility;
        ShowLocation = showLocation;
        UpdatedAt = now;
    }
}

/// <summary>Hesap silme talebi durumu (Görev 5: tanım + uygulama MVP).</summary>
public enum DeletionRequestStatus
{
    /// <summary>Talep alındı; geri alınabilir bekleme süresi işliyor.</summary>
    Scheduled = 0,

    /// <summary>Silme uygulandı (anonimleştirme tamam).</summary>
    Completed = 1,

    /// <summary>Kullanıcı vazgeçti.</summary>
    Cancelled = 2,
}

/// <summary>
/// Hesap silme talebi (KVKK/GDPR "silinme hakkı" MVP akışı): istek → bekleme
/// süresi (geri alma penceresi) → anonimleştirme. Ledger değişmez olduğundan
/// ekonomi kayıtları saklanır, kullanıcı kimliği alanları anonimleştirilir.
/// </summary>
public sealed class AccountDeletionRequest
{
    private AccountDeletionRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid AppUserId { get; private set; }

    public DeletionRequestStatus Status { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>Bekleme süresi sonu (bu zamandan sonra anonimleştirme uygulanabilir).</summary>
    public DateTimeOffset GracePeriodEndsAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public static AccountDeletionRequest Schedule(Guid appUserId, DateTimeOffset gracePeriodEndsAt, DateTimeOffset now)
    {
        return new AccountDeletionRequest
        {
            Id = Guid.NewGuid(),
            AppUserId = appUserId,
            Status = DeletionRequestStatus.Scheduled,
            RequestedAt = now,
            GracePeriodEndsAt = gracePeriodEndsAt,
        };
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status != DeletionRequestStatus.Scheduled)
        {
            throw new InvalidOperationException("Yalnız bekleyen talep geri alınabilir.");
        }

        Status = DeletionRequestStatus.Cancelled;
        CompletedAt = now;
    }

    public void Complete(DateTimeOffset now)
    {
        if (Status != DeletionRequestStatus.Scheduled || now < GracePeriodEndsAt)
        {
            throw new InvalidOperationException("Talep bekleme süresi dolmadan tamamlanamaz.");
        }

        Status = DeletionRequestStatus.Completed;
        CompletedAt = now;
    }
}
