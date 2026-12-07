using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using OpenSimGateway.Application.Ports;

namespace OpenSimGateway.Application.WorldEvents;

/// <summary>İşlenmiş komut sonucu (kabul veya sözleşmeli red kodu ile).</summary>
public sealed record CommandProcessingResult(bool Accepted, string? RejectionCode, string? Message, Guid? CommandId)
{
    public static CommandProcessingResult Ok() => new(true, null, null, null);

    public static CommandProcessingResult Reject(string code, string message, Guid? commandId) =>
        new(false, code, message, commandId);
}

/// <summary>
/// WS komut işleme hattı (Faz 04 — prompts/04 Görev 6-7): komut zarfı çözümleme,
/// allowlist, şema sürümü/alan doğrulaması, session ownership (zarftaki sessionId
/// bağlantının oturumuyla eşleşmeli), tür bazlı rate limiting ve adapter'a
/// yürütme. Reddedilen her komut sözleşmeli kodla command.rejected olayına döner
/// (docs/contracts/WEBSOCKET.md 'Hata kodları').
/// </summary>
public sealed class WorldCommandService(
    IOpenSimSessionAdapter adapter,
    ILogger<WorldCommandService> logger,
    // Faz 14 (opsiyonel — birim test çiftleri DI'sız çalışır): block politikası
    // friends.offer hedefine uygulanır (prompts/14: blocked users cannot
    // interact where policy defines).
    OpenSimGateway.Application.Ports.IWorldEventModerationFilter? moderationFilter = null,
    OpenSimGateway.Application.Ports.IAgentDirectory? agentDirectory = null) : IDisposable
{
    /// <summary>Allowlist + tür bazlı rate limit kuralları (docs/contracts/WEBSOCKET.md).</summary>
    public sealed record RateLimitRule(string Type, int Limit, TimeSpan Window);

    /// <summary>Faz 04 varsayılanları: hareket/bakış 30/s; sohbet 20/dk; heartbeat 5/s.
    /// Faz 09 arkadaşlık: teklif 5/dk (kötüye kullanım katı), kabul/red 10/dk, çıkarma 5/dk.
    /// Faz 11 etkileşim: touch 10/dk (input spam), sit/stand 10/dk, animasyon 12/dk,
    /// dialog yanıtı 20/dk (sunucu diyalogu buton başına bir kez).</summary>
    public static IReadOnlyList<RateLimitRule> DefaultRules { get; } =
    [
        new("avatar.move", 30, TimeSpan.FromSeconds(1)),
        new("avatar.look", 30, TimeSpan.FromSeconds(1)),
        new("chat.send", 20, TimeSpan.FromMinutes(1)),
        new("heartbeat", 5, TimeSpan.FromSeconds(1)),
        new("friends.offer", 5, TimeSpan.FromMinutes(1)),
        new("friends.accept", 10, TimeSpan.FromMinutes(1)),
        new("friends.decline", 10, TimeSpan.FromMinutes(1)),
        new("friends.remove", 5, TimeSpan.FromMinutes(1)),
        new("object.touch", 10, TimeSpan.FromMinutes(1)),
        new("avatar.sit", 10, TimeSpan.FromMinutes(1)),
        new("avatar.stand", 10, TimeSpan.FromMinutes(1)),
        new("avatar.animation.start", 12, TimeSpan.FromMinutes(1)),
        new("avatar.animation.stop", 12, TimeSpan.FromMinutes(1)),
        new("dialog.reply", 20, TimeSpan.FromMinutes(1)),
        new("teleport.request", 6, TimeSpan.FromMinutes(1)),
    ];

    private const int MaxMessageLength = 1024; // OpenSim yerel sohbet sınırı (1023 bayt)
    private static readonly HashSet<string> ChatTypes = ["Normal", "Whisper", "Shout"];

    private readonly IReadOnlyDictionary<string, RateLimitRule> _rules =
        DefaultRules.ToDictionary(r => r.Type, r => r);

    private readonly ConcurrentDictionary<Guid, ConcurrentDictionary<string, SlidingWindow>> _rateStates = new();
    private bool _disposed;

    /// <summary>
    /// Bağlantıdan gelen ham komut metnini işler. Bağlantının oturum kimliği
    /// (<paramref name="connectionSessionId"/>) yetki kaynağıdır: zarftaki sessionId
    /// eşleşmezse SESSION_MISMATCH (farklı bir kullanıcının oturumuna komut enjekte edilemez).
    /// </summary>
    /// <summary>
    /// Görünür işleme girişi (Faz 15): metriği tek dönüş noktasında yükseltir —
    /// kabul/red ve sözleşmeli red kodu (gateway_commands_{accepted,rejected}_total).
    /// </summary>
    public async Task<CommandProcessingResult> ProcessAsync(
        Guid connectionSessionId,
        string json,
        CancellationToken cancellationToken = default)
    {
        var result = await ProcessCoreAsync(connectionSessionId, json, cancellationToken).ConfigureAwait(false);
        if (result.Accepted)
        {
            OpenSimGateway.Application.Observability.GatewayMetrics.CommandAccepted();
        }
        else
        {
            OpenSimGateway.Application.Observability.GatewayMetrics.CommandRejected(result.RejectionCode ?? "UNKNOWN");
        }

        return result;
    }

    private async Task<CommandProcessingResult> ProcessCoreAsync(Guid connectionSessionId, string json, CancellationToken cancellationToken = default)
    {
        // 1) JSON çözümleme
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json);
        }
        catch (JsonException)
        {
            return CommandProcessingResult.Reject("MALFORMED_JSON", "Komut geçerli bir JSON değil.", null);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return CommandProcessingResult.Reject("MALFORMED_JSON", "Komut zarfı bir JSON nesnesi olmalı.", null);
            }

            // 2) Zarf alanları
            if (!root.TryGetProperty("type", out var typeElement) || typeElement.ValueKind != JsonValueKind.String)
            {
                return CommandProcessingResult.Reject("VALIDATION_FAILED", "type (komut türü) zorunlu.", null);
            }
            var type = typeElement.GetString()!;

            if (root.TryGetProperty("schemaVersion", out var versionElement)
                && (versionElement.ValueKind != JsonValueKind.Number || versionElement.GetInt32() != WorldEvent.CurrentSchemaVersion))
            {
                return CommandProcessingResult.Reject("SCHEMA_VERSION_UNSUPPORTED", "Desteklenmeyen şema sürümü (yalnız v1).", TryGetCommandId(root));
            }

            // 3) Allowlist (AGENTS.md §6: allowlist komut türleri)
            if (!_rules.ContainsKey(type))
            {
                return CommandProcessingResult.Reject("COMMAND_UNKNOWN", $"Komut türü allowlist dışı: {type}.", TryGetCommandId(root));
            }

            var commandId = TryGetCommandId(root)
                ?? Guid.NewGuid(); // istemci koymadıysa red olayında referans için üretilir

            // 4) Session ownership: zarftaki sessionId bu bağlantının oturumu olmalı
            if (root.TryGetProperty("sessionId", out var sessionElement) && sessionElement.ValueKind == JsonValueKind.String)
            {
                if (!Guid.TryParse(sessionElement.GetString(), out var claimedSession) || claimedSession != connectionSessionId)
                {
                    logger.LogWarning(
                        "Komut oturum uyuşmazlığı reddedildi: SessionId: {SessionId} | Komut: {Type}",
                        connectionSessionId, type);
                    return CommandProcessingResult.Reject("SESSION_MISMATCH", "Komut zarfındaki oturum kimliği bu bağlantıyla eşleşmiyor.", commandId);
                }
            }
            else
            {
                return CommandProcessingResult.Reject("SESSION_MISMATCH", "sessionId zorunlu ve bağlantı oturumuyla eşleşmeli.", commandId);
            }

            // 5) Payload + tür bazlı doğrulama → normalleştirilmiş komut
            var payloadElement = root.TryGetProperty("payload", out var p) && p.ValueKind == JsonValueKind.Object ? p : default;
            WorldCommand? command = type switch
            {
                "avatar.move" => ParseMove(payloadElement, connectionSessionId, commandId),
                "avatar.look" => ParseLook(payloadElement, connectionSessionId, commandId),
                "chat.send" => ParseChat(payloadElement, connectionSessionId, commandId),
                "heartbeat" => new HeartbeatCommand { SessionId = connectionSessionId, CommandId = commandId },
                "friends.offer" => ParseFriendsOffer(payloadElement, connectionSessionId, commandId),
                "friends.accept" => ParseFriendsRespond(payloadElement, connectionSessionId, commandId, FriendsRespondKind.Accept),
                "friends.decline" => ParseFriendsRespond(payloadElement, connectionSessionId, commandId, FriendsRespondKind.Decline),
                "friends.remove" => ParseFriendsRemove(payloadElement, connectionSessionId, commandId),
                "object.touch" => ParseObjectTouch(payloadElement, connectionSessionId, commandId),
                "avatar.sit" => ParseAvatarSit(payloadElement, connectionSessionId, commandId),
                "avatar.stand" => new AvatarStandCommand { SessionId = connectionSessionId, CommandId = commandId },
                "avatar.animation.start" => ParseAnimation(payloadElement, connectionSessionId, commandId, AnimationCommandKind.Start),
                "avatar.animation.stop" => ParseAnimation(payloadElement, connectionSessionId, commandId, AnimationCommandKind.Stop),
                "dialog.reply" => ParseDialogReply(payloadElement, connectionSessionId, commandId),
                "teleport.request" => ParseTeleportRequest(payloadElement, connectionSessionId, commandId),
                _ => null, // allowlist tutarsızlığı: güvenli taraf reddi
            };
            if (command is null)
            {
                return CommandProcessingResult.Reject("VALIDATION_FAILED", "Komut yükü doğrulamadan geçmedi (tür bazlı alanlar).", commandId);
            }

            // 6) Rate limiting (oturum + tür)
            if (!Allow(command))
            {
                logger.LogWarning(
                    "Komut rate-limit reddi: SessionId: {SessionId} | Komut: {Type}",
                    command.SessionId, command.Type);
                return CommandProcessingResult.Reject("RATE_LIMITED", $"Komut sınıra ulaştı: {type}.", commandId);
            }

            // 7) Faz 14 — block politikası (friends.offer): hedef kullanıcı
            //    göndereni engellemişse teklif sözleşmeli kodla reddedilir
            //    (prompts/14: blocked users cannot interact where policy defines).
            if (command is FriendsOfferCommand offer
                && moderationFilter is not null && agentDirectory is not null)
            {
                var recipientAppUser = agentDirectory.FindAppUserIdByAgentId(offer.AgentId);
                var senderAppUser = agentDirectory.FindAppUserIdBySessionId(connectionSessionId);
                if (recipientAppUser is { } recipient && senderAppUser is { } sender
                    && !await moderationFilter.CanSendFriendRequestAsync(sender, recipient, cancellationToken).ConfigureAwait(false))
                {
                    logger.LogWarning(
                        "friends.offer block reddi: SessionId: {SessionId} | Hedef kullanıcı göndereni engellemiş",
                        connectionSessionId);
                    return CommandProcessingResult.Reject("POLICY_VIOLATION",
                        "Bu kullanıcıya arkadaşlık teklifi gönderemezsin (engelleme politikası).", commandId);
                }
            }

            // 8) Yürütme (adapter)
            if (command is HeartbeatCommand)
            {
                // Heartbeat grid'e gitmez; yalnız etkinlik damgası tazeler (accepted).
                return CommandProcessingResult.Ok();
            }

            var outcome = await adapter.ExecuteCommandAsync(connectionSessionId, command, cancellationToken).ConfigureAwait(false);
            return outcome switch
            {
                CommandOutcome.Accepted => CommandProcessingResult.Ok(),
                CommandOutcome.NotActive => CommandProcessingResult.Reject("NOT_ACTIVE", "Oturumun canlı grid bağlantısı yok.", commandId),
                CommandOutcome.Unsupported => CommandProcessingResult.Reject("COMMAND_UNKNOWN", "Komut bu sürümde desteklenmiyor.", commandId),
                CommandOutcome.Failed => CommandProcessingResult.Reject("EXECUTION_FAILED", "Komut yürütülürken hata oluştu.", commandId),
                _ => CommandProcessingResult.Reject("EXECUTION_FAILED", "Bilinmeyen yürütme sonucu.", commandId),
            };
        }
    }

    /// <summary>Oturum kapanınça rate-limit durumunu temizler (bellek sızıntısı olmaz).</summary>
    public void ForgetSession(Guid sessionId) => _rateStates.TryRemove(sessionId, out _);

    private static Guid? TryGetCommandId(JsonElement root) =>
        root.TryGetProperty("commandId", out var c) && c.ValueKind == JsonValueKind.String && Guid.TryParse(c.GetString(), out var id)
            ? id
            : null;

    private static AvatarMoveCommand? ParseMove(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        foreach (var property in payload.EnumerateObject())
        {
            if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            {
                return null; // bayraklar boolean olmalı
            }
        }

        bool Get(string name) =>
            payload.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        return new AvatarMoveCommand
        {
            SessionId = sessionId,
            CommandId = commandId,
            Forward = Get("forward"),
            Backward = Get("backward"),
            Left = Get("left"),
            Right = Get("right"),
            Up = Get("up"),
            Down = Get("down"),
            Run = Get("run"),
            Fly = Get("fly"),
        };
    }

    private static AvatarLookCommand? ParseLook(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("yaw", out var yaw)
            || !payload.TryGetProperty("pitch", out var pitch)
            || yaw.ValueKind != JsonValueKind.Number || pitch.ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        var y = yaw.GetDouble();
        var p = pitch.GetDouble();
        if (y is < -1 or > 1 || p is < -1 or > 1)
        {
            return null; // -1..1 aralığı (şemayla aynı)
        }

        return new AvatarLookCommand { SessionId = sessionId, CommandId = commandId, Yaw = y, Pitch = p };
    }

    private static ChatSendCommand? ParseChat(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("message", out var messageElement)
            || messageElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var message = messageElement.GetString()!;
        if (message.Length is < 1 or > MaxMessageLength)
        {
            return null;
        }

        var chatType = "Normal";
        if (payload.TryGetProperty("chatType", out var typeElement) && typeElement.ValueKind == JsonValueKind.String)
        {
            var requested = typeElement.GetString()!;
            if (!ChatTypes.Contains(requested))
            {
                return null;
            }
            chatType = requested;
        }

        return new ChatSendCommand { SessionId = sessionId, CommandId = commandId, Message = message, ChatType = chatType };
    }

    // ── Faz 09: arkadaşlık komut ayrıştırıcıları ───────────────────────────────

    private enum FriendsRespondKind { Accept, Decline }

    private const int MaxFriendMessageLength = 255;

    private static FriendsOfferCommand? ParseFriendsOffer(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("agentId", out var agentElement)
            || !Guid.TryParse(agentElement.GetString(), out var agentId))
        {
            return null;
        }

        string? message = null;
        if (payload.TryGetProperty("message", out var messageElement))
        {
            if (messageElement.ValueKind != JsonValueKind.String)
            {
                return null;
            }

            message = messageElement.GetString()!;
            if (message.Length is < 1 or > MaxFriendMessageLength)
            {
                return null;
            }
        }

        return new FriendsOfferCommand { SessionId = sessionId, CommandId = commandId, AgentId = agentId, Message = message };
    }

    private static WorldCommand? ParseFriendsRespond(JsonElement payload, Guid sessionId, Guid commandId, FriendsRespondKind kind)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("friendId", out var friendElement)
            || !Guid.TryParse(friendElement.GetString(), out var friendId)
            || !payload.TryGetProperty("imSessionId", out var imElement)
            || !Guid.TryParse(imElement.GetString(), out var imSessionId))
        {
            return null;
        }

        return kind == FriendsRespondKind.Accept
            ? new FriendsAcceptCommand { SessionId = sessionId, CommandId = commandId, FriendId = friendId, ImSessionId = imSessionId }
            : new FriendsDeclineCommand { SessionId = sessionId, CommandId = commandId, FriendId = friendId, ImSessionId = imSessionId };
    }

    private static FriendsRemoveCommand? ParseFriendsRemove(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("friendId", out var friendElement)
            || !Guid.TryParse(friendElement.GetString(), out var friendId))
        {
            return null;
        }

        return new FriendsRemoveCommand { SessionId = sessionId, CommandId = commandId, FriendId = friendId };
    }

    // ── Faz 11: etkileşim/animasyon komut ayrıştırıcıları ──────────────────────

    private enum AnimationCommandKind { Start, Stop }

    private const int MaxDialogButtons = 12;
    private const int MaxDialogButtonLabelLength = 64;

    private static ObjectTouchCommand? ParseObjectTouch(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("objectLocalId", out var localIdElement)
            || localIdElement.ValueKind != JsonValueKind.Number
            || !localIdElement.TryGetUInt32(out var localId))
        {
            return null;
        }

        return new ObjectTouchCommand { SessionId = sessionId, CommandId = commandId, ObjectLocalId = localId };
    }

    private static AvatarSitCommand? ParseAvatarSit(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // objectId opsiyonel: verilirse nesneye otur (RequestSit), yoksa zeminde (SitOnGround).
        if (payload.TryGetProperty("objectId", out var objectElement))
        {
            if (objectElement.ValueKind != JsonValueKind.String
                || !Guid.TryParse(objectElement.GetString(), out var objectId))
            {
                return null;
            }

            return new AvatarSitCommand { SessionId = sessionId, CommandId = commandId, ObjectId = objectId };
        }

        return new AvatarSitCommand { SessionId = sessionId, CommandId = commandId, ObjectId = null };
    }

    private static WorldCommand? ParseAnimation(JsonElement payload, Guid sessionId, Guid commandId, AnimationCommandKind kind)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("animation", out var nameElement)
            || nameElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var animation = nameElement.GetString()!;
        if (!AllowedAnimations.IsAllowed(animation))
        {
            return null; // katalog dışı animasyon adı — yalnız izinli set (prompts/11 §4)
        }

        return kind == AnimationCommandKind.Start
            ? new AvatarAnimationStartCommand { SessionId = sessionId, CommandId = commandId, Animation = animation }
            : new AvatarAnimationStopCommand { SessionId = sessionId, CommandId = commandId, Animation = animation };
    }

    private const int MaxTeleportRegionLength = 64;
    private const double TeleportCoordinateLimit = 256_000;

    private static TeleportRequestCommand? ParseTeleportRequest(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("region", out var regionElement)
            || regionElement.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var region = regionElement.GetString()!.Trim();
        if (region.Length is < 1 or > MaxTeleportRegionLength)
        {
            return null;
        }

        // Konum opsiyoneldir; verilen eksenler sayısal ve makul aralıkta olmalı.
        double? ParseAxis(string key)
        {
            if (!payload.TryGetProperty(key, out var element) || element.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            if (element.ValueKind != JsonValueKind.Number
                || !element.TryGetDouble(out var value)
                || double.IsNaN(value) || double.IsInfinity(value)
                || Math.Abs(value) > TeleportCoordinateLimit)
            {
                return double.NaN; // geçersiz işaret: aşağıda tümü red olur
            }

            return value;
        }

        var x = ParseAxis("x");
        var y = ParseAxis("y");
        var z = ParseAxis("z");
        if (x is double.NaN || y is double.NaN || z is double.NaN)
        {
            return null;
        }

        return new TeleportRequestCommand
        {
            SessionId = sessionId,
            CommandId = commandId,
            Region = region,
            X = x,
            Y = y,
            Z = z,
        };
    }

    private static DialogReplyCommand? ParseDialogReply(JsonElement payload, Guid sessionId, Guid commandId)
    {
        if (payload.ValueKind != JsonValueKind.Object
            || !payload.TryGetProperty("channel", out var channelElement)
            || channelElement.ValueKind != JsonValueKind.Number
            || !payload.TryGetProperty("buttonIndex", out var indexElement)
            || indexElement.ValueKind != JsonValueKind.Number
            || !payload.TryGetProperty("buttonLabel", out var labelElement)
            || labelElement.ValueKind != JsonValueKind.String
            || !payload.TryGetProperty("objectId", out var objectElement)
            || !Guid.TryParse(objectElement.GetString(), out var objectId))
        {
            return null;
        }

        if (!channelElement.TryGetInt32(out var channel) || !indexElement.TryGetInt32(out var buttonIndex))
        {
            return null;
        }

        // Buton sırası sunucunun gönderdiği aralıkta (script diyalog buton listesi).
        if (buttonIndex is < 0 or > 31)
        {
            return null;
        }

        var label = labelElement.GetString()!;
        if (label.Length is < 1 or > MaxDialogButtonLabelLength)
        {
            return null;
        }

        return new DialogReplyCommand
        {
            SessionId = sessionId,
            CommandId = commandId,
            Channel = channel,
            ButtonIndex = buttonIndex,
            ButtonLabel = label,
            ObjectId = objectId,
        };
    }

    private bool Allow(WorldCommand command)
    {
        var rule = _rules[command.Type];
        var sessionStates = _rateStates.GetOrAdd(command.SessionId, _ => new ConcurrentDictionary<string, SlidingWindow>());
        var window = sessionStates.GetOrAdd(command.Type, _ => new SlidingWindow(rule.Limit, rule.Window));
        return window.Allow();
    }

    /// <summary>Kilitsiz basit kayan pencere (tek oturum-tür başına; WS tek okuyucu).</summary>
    private sealed class SlidingWindow(int limit, TimeSpan window)
    {
        private readonly Queue<DateTimeOffset> _hits = new();
        private readonly object _gate = new();

        public bool Allow()
        {
            lock (_gate)
            {
                var now = DateTimeOffset.UtcNow;
                while (_hits.Count > 0 && now - _hits.Peek() > window)
                {
                    _hits.Dequeue();
                }

                if (_hits.Count >= limit)
                {
                    return false;
                }

                _hits.Enqueue(now);
                return true;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;
        _rateStates.Clear();
    }
}
