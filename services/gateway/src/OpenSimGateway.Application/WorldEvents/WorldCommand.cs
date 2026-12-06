namespace OpenSimGateway.Application.WorldEvents;

/// <summary>
/// Normalleştirilmiş istemci komutu (Faz 04) — allowlist (docs/contracts/WEBSOCKET.md):
/// avatar.move, avatar.look, chat.send, heartbeat. Doğrulama WorldCommandService'te;
/// yürütme adapter'da. Komutlar protokol ayrıntısı taşımaz (mobil istemci paket formatı bilmez).
/// </summary>
public abstract record WorldCommand
{
    /// <summary>Bağlantının oturum kimliği (ownership kaynağı; zarftan doğrulanır).</summary>
    public required Guid SessionId { get; init; }

    /// <summary>İstemci üretimli komut kimliği (command.rejected referansı).</summary>
    public required Guid CommandId { get; init; }

    /// <summary>Normalleştirilmiş komut türü (allowlist anahtarı).</summary>
    public abstract string Type { get; }
}

/// <summary>Basılı tutma semantiğinde hareket bayrakları (tümü bağımsız, default false).</summary>
public sealed record AvatarMoveCommand : WorldCommand
{
    public bool Forward { get; init; }
    public bool Backward { get; init; }
    public bool Left { get; init; }
    public bool Right { get; init; }
    public bool Up { get; init; }
    public bool Down { get; init; }
    public bool Run { get; init; }
    public bool Fly { get; init; }

    public override string Type => "avatar.move";
}

/// <summary>Bakış yönü (-1..1 oran; basılı tutma semantiği).</summary>
public sealed record AvatarLookCommand : WorldCommand
{
    public required double Yaw { get; init; }
    public required double Pitch { get; init; }

    public override string Type => "avatar.look";
}

/// <summary>Yerel sohbet mesajı (kanal 0; biçim: Normal/Whisper/Shout).</summary>
public sealed record ChatSendCommand : WorldCommand
{
    public required string Message { get; init; }
    public string ChatType { get; init; } = "Normal";

    public override string Type => "chat.send";
}

/// <summary>Etkinlik damgası tazeler; grid'e gitmez, yanıt beklenmez.</summary>
public sealed record HeartbeatCommand : WorldCommand
{
    public override string Type => "heartbeat";
}

// ── Arkadaşlık komutları (Faz 09) — yürütme: LibreMetaverse Friends yöneticisi ──

/// <summary>Arkadaşlık teklifi gönder (GERÇEK: Friends.OfferFriendship; message opsiyonel).</summary>
public sealed record FriendsOfferCommand : WorldCommand
{
    public required Guid AgentId { get; init; }
    public string? Message { get; init; }

    public override string Type => "friends.offer";
}

/// <summary>Gelen teklifi kabul et (GERÇEK: Friends.AcceptFriendship; imSessionId friends.offer olayından).</summary>
public sealed record FriendsAcceptCommand : WorldCommand
{
    public required Guid FriendId { get; init; }
    public required Guid ImSessionId { get; init; }

    public override string Type => "friends.accept";
}

/// <summary>Gelen teklifi reddet (GERÇEK: Friends.DeclineFriendship).</summary>
public sealed record FriendsDeclineCommand : WorldCommand
{
    public required Guid FriendId { get; init; }
    public required Guid ImSessionId { get; init; }

    public override string Type => "friends.decline";
}

/// <summary>Arkadaşlığı sonlandır (GERÇEK: Friends.TerminateFriendship).</summary>
public sealed record FriendsRemoveCommand : WorldCommand
{
    public required Guid FriendId { get; init; }

    public override string Type => "friends.remove";
}

// ── Etkileşim/animasyon komutları (Faz 11) — yürütme: LibreMetaverse Self yöneticisi ──

/// <summary>Nesneye dokun (GERÇEK: Self.Touch(uint localId); LSL touch event tetiklenir).</summary>
public sealed record ObjectTouchCommand : WorldCommand
{
    /// <summary>Region içi nesne localId (world.object.upsert payload'ından).</summary>
    public required uint ObjectLocalId { get; init; }

    public override string Type => "object.touch";
}

/// <summary>Otur (GERÇEK: Self.RequestSit hedef nesneye; hedef yoksa Self.SitOnGround).</summary>
public sealed record AvatarSitCommand : WorldCommand
{
    /// <summary>Oturulacak nesne kimliği (null → zeminde otur).</summary>
    public Guid? ObjectId { get; init; }

    public override string Type => "avatar.sit";
}

/// <summary>Ayağa kalk (GERÇEK: Self.Stand).</summary>
public sealed record AvatarStandCommand : WorldCommand
{
    public override string Type => "avatar.stand";
}

/// <summary>Animasyon başlat (GERÇEK: Self.AnimationStart; yalnız izinli katalog adları).</summary>
public sealed record AvatarAnimationStartCommand : WorldCommand
{
    /// <summary>İzinli animasyon adı (adapter kataloğu: wave, dance).</summary>
    public required string Animation { get; init; }

    public override string Type => "avatar.animation.start";
}

/// <summary>Animasyon durdur (GERÇEK: Self.AnimationStop).</summary>
public sealed record AvatarAnimationStopCommand : WorldCommand
{
    public required string Animation { get; init; }

    public override string Type => "avatar.animation.stop";
}

/// <summary>Script diyalog yanıtla (GERÇEK: Self.ReplyToScriptDialog).</summary>
public sealed record DialogReplyCommand : WorldCommand
{
    public required int Channel { get; init; }

    /// <summary>Sunucunun gönderdiği buton sırası (0..31).</summary>
    public required int ButtonIndex { get; init; }

    /// <summary>Buton etiketi (sunucudan gelen; yeniden gönderilir — istemci uydurmaz).</summary>
    public required string ButtonLabel { get; init; }

    public required Guid ObjectId { get; init; }

    public override string Type => "dialog.reply";
}

/// <summary>
/// Region'a ışınlan (GERÇEK: Self.TeleportAsync — Faz 12). Durum akışı
/// teleport.state olayıyla döner (Requested→Progress→Finished/Failed/Cancelled);
/// komut kabulü teleportun bittiği ANLAMINA gelmez (dürüst onay).
/// </summary>
public sealed record TeleportRequestCommand : WorldCommand
{
    /// <summary>Hedef region adı (grid'in bildiği sim adı).</summary>
    public required string Region { get; init; }

    /// <summary>Hedef konum (opsiyonel; verilmezse region varsayılanı).</summary>
    public double? X { get; init; }

    public double? Y { get; init; }

    public double? Z { get; init; }

    public override string Type => "teleport.request";
}

/// <summary>Adapter'da komut yürütme sonucu.</summary>
public enum CommandOutcome
{
    /// <summary>Komut grid oturumunda yürütüldü.</summary>
    Accepted = 0,

    /// <summary>Oturumun canlı grid bağlantısı yok (login başarısız/kapalı) — NOT_ACTIVE reddi.</summary>
    NotActive = 1,

    /// <summary>Adapter bu komutu desteklemiyor (ileri faz kapsamı).</summary>
    Unsupported = 2,

    /// <summary>Yürütme hatası (adapter özel durumu; EXECUTION_FAILED).</summary>
    Failed = 3,
}
