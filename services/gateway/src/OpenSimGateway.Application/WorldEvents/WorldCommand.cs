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
