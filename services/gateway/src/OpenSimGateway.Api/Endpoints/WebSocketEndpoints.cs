using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Api.WorldEvents;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Application.WorldEvents;
using OpenSimGateway.Api.Options;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// WebSocket uç noktası (Faz 02: handshake + oturum; Faz 03: gerçek grid login;
/// Faz 04: normalleştirilmiş olay akışı + komut sözleşmesi).
///
/// Akış: kimlik doğrulamalı handshake → bounded olay kanalı + sink → gerçek grid
/// login'i (olaylar kanala akmaya başlar) → ilk session.state → eşzamanlı
/// gönderim/alım döngüleri. Alım döngüsü komutları WorldCommandService'e verir
/// (allowlist + ownership + rate limit + doğrulama; redler command.rejected
/// olayıyla döner). Gönderim döngüsü kanalı boşaltır: parti içi latest-state
/// coalescing (EventCoalescer) + backpressure (bounded, DropOldest).
/// Bağlantı hangi yolla düşerse düşsün: grid logout + oturum Closed (idempotent).
/// </summary>
public static class WebSocketEndpoints
{
    private const int ReceiveBufferSize = 8 * 1024;
    private const int EventChannelCapacity = 256;   // backpressure üst sınırı (docs/contracts/WEBSOCKET.md)
    private const int CoalesceBatchSize = 32;        // gönderim partisi üst sınırı

    public static IEndpointRouteBuilder MapWebSocketEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/ws", async Task<IResult> (
            HttpContext http,
            SessionService sessions,
            WorldCommandService commands,
            IOptions<GatewayOptions> gatewayOptions,
            OpenSimGateway.Application.Moderation.ModerationService moderation) =>
        {
            var userId = http.User.GetAppUserId();
            if (userId is null)
            {
                OpenSimGateway.Application.Observability.GatewayMetrics.WebSocketRejected();
                return Results.Unauthorized();
            }

            // Faz 14 — ban denetimi (prompts/14 Görev 1): banlı kullanıcı dünya
            // bağlantısı da açamaz (login reddi yalnız başına yeterli değildir —
            // süresi dolmuş token'lı banlı kullanıcı WS ile giremez).
            var activeBan = await moderation.GetActiveBanAsync(userId.Value, http.RequestAborted);
            if (activeBan is not null)
            {
                OpenSimGateway.Application.Observability.GatewayMetrics.WebSocketRejected();
                return Results.Json(
                    ErrorEnvelope.Create(
                        code: "USER_BANNED",
                        message: "Hesabınız moderasyon kararıyla kapatılmış. İtiraz için destek kanallarını kullanın.",
                        correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string
                            ?? Guid.NewGuid().ToString()),
                    statusCode: StatusCodes.Status403Forbidden);
            }

            if (!http.WebSockets.IsWebSocketRequest)
            {
                return Results.BadRequest(ErrorEnvelope.Create(
                    code: "WEBSOCKET_REQUIRED",
                    message: "Bu uç yalnız WebSocket yükseltme isteklerini kabul eder.",
                    correlationId: http.Items[Middleware.CorrelationIdMiddleware.ItemKey] as string ?? Guid.NewGuid().ToString()));
            }

            var gridId = SanitizeGridId(http.Request.Query["grid"].ToString());
            var webSocket = await http.WebSockets.AcceptWebSocketAsync();
            OpenSimGateway.Application.Observability.GatewayMetrics.WebSocketConnected(); // Faz 15 ölçümü

            // Olay kanalı: adapter buraya yazar (IWorldEventSink), gönderim döngüsü boşaltır.
            // Bounded + DropOldest = backpressure: tıkanmada EN ESKİ olay düşürülür, en yeni
            // durum korunur (docs/02 'update coalescing').
            var channel = Channel.CreateBounded<WorldEvent>(new BoundedChannelOptions(EventChannelCapacity)
            {
                FullMode = BoundedChannelFullMode.DropOldest,
                SingleReader = true,
                SingleWriter = false,
            });
            var sink = new ChannelWorldEventSink(channel);

            // Faz 12 — resume: istemci kopan WS yerine AYNI sessionId ile dönerse
            // grace süresi içinde grid bağlantısı yeniden kullanılır (logout YOK;
            // kullanıcı dünyada kaldığı yerden devam eder). sessionId bilinmiyorsa
            // veya resume edilemiyorsa yeni login (güvenli re-login — prompts/12 §5).
            var grace = TimeSpan.FromSeconds(gatewayOptions.Value.ReconnectGraceSeconds);
            var resumeId = SanitizeSessionId(http.Request.Query["sessionId"]);

            Domain.Sessions.AppSession session;
            bool resumed;
            try
            {
                (session, resumed) = await sessions.ResumeOrOpenSessionAsync(userId.Value, gridId, resumeId, grace, sink, http.RequestAborted);
            }
            catch (Exception ex)
            {
                http.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("OpenSimGateway.Api.Endpoints.WebSocketEndpoints")
                    .LogError(ex, "WS oturumu açılamadı; bağlantı dürüstçe kapatılıyor. AppUserId: {AppUserId}", userId.Value);
                await webSocket.CloseAsync(
                    WebSocketCloseStatus.InternalServerError,
                    "Oturum açılamadı; lütfen yeniden bağlanın.",
                    CancellationToken.None);
                return Results.Empty;
            }

            try
            {
                // İlk olay: oturum durumu (sözleşme: packages/contracts event-envelope).
                // Doğrudan gönderilir; kanal akışı bundan sonra başlar (sıra korunur).
                // reconnectState: resume edilmiş oturumda None (bağlantı sürdü).
                await SendEventAsync(webSocket, WorldEvent.SessionState(
                    session.Id, session.Status.ToString(), session.ReconnectState.ToString(), session.OpenSimAgentId));
                if (resumed)
                {
                    http.RequestServices.GetRequiredService<ILoggerFactory>()
                        .CreateLogger("OpenSimGateway.Api.Endpoints.WebSocketEndpoints")
                        .LogInformation(
                            "WS resume tamamlandı: SessionId: {SessionId} | Durum: {Status}",
                            session.Id, session.Status);
                }

                // Çift döngü: alım (komutlar) + gönderim (olaylar) eşzamanlı çalışır.
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(http.RequestAborted);
                var receiveTask = ReceiveLoopAsync(webSocket, sessions, commands, channel, session.Id, userId.Value,
                    TimeSpan.FromSeconds(gatewayOptions.Value.SessionIdleTimeoutSeconds), linked.Token);
                var sendTask = SendLoopAsync(webSocket, channel, linked.Token);

                await Task.WhenAny(receiveTask, sendTask);
                linked.Cancel();
                try
                {
                    await Task.WhenAll(receiveTask, sendTask);
                }
                catch (OperationCanceledException)
                {
                    // Döngülerin kontrollü kapanışı: beklenen durum.
                }
                catch (WebSocketException)
                {
                    // İstemci aniden düştü: bağlantı kapanış yoluyla ele alınır.
                }
            }
            finally
            {
                // Faz 15 ölçümü: aktif WS bağlantı göstergesi düşürülür.
                OpenSimGateway.Application.Observability.GatewayMetrics.WebSocketDisconnected();

                // Kanal kapanır: adapter'ın kalan olayları sessizce düşer.
                channel.Writer.TryComplete();

                // Faz 12 — suspend/resume: bağış süresi > 0 ise oturum hemen KAPANMAZ;
                // grace içinde aynı sessionId ile dönülürse grid bağlantısı korunur
                // (logout yok). Grace 0 = resume kapalı: eski tam kapanış davranışı.
                commands.ForgetSession(session.Id);
                if (grace > TimeSpan.Zero && session.Status == Domain.Sessions.SessionStatus.Active)
                {
                    // Askı: grace içinde dönüş olursa resume (grid bağlantısı korunur).
                    await sessions.SuspendSessionAsync(session.Id, userId.Value, CancellationToken.None);
                }
                else
                {
                    // Resume kapalı ya da oturum Active değil: tam kapanış (logout).
                    await sessions.CloseSessionAsync(session.Id, userId.Value, CancellationToken.None);
                }
            }

            return Results.Empty;
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.WsPolicy);

        return app;
    }

    /// <summary>
    /// Alım döngüsü (Faz 04): her metin mesajı komut zarfı olarak WorldCommandService'e
    /// verilir (allowlist + doğrulama + ownership + rate limit). Reddedilen komutlar
    /// command.rejected olayıyla yanıtlanır; kabul edilenler grid'de yürütülür.
    /// Her mesaj boşta kalma sayacını da tazeler (heartbeat komutu dahil).
    /// </summary>
    private static async Task ReceiveLoopAsync(
        WebSocket webSocket,
        SessionService sessions,
        WorldCommandService commands,
        Channel<WorldEvent> channel,
        Guid sessionId,
        Guid userId,
        TimeSpan idleTimeout,
        CancellationToken aborted)
    {
        var buffer = new byte[ReceiveBufferSize];
        using var idleCts = CancellationTokenSource.CreateLinkedTokenSource(aborted);

        while (webSocket.State == WebSocketState.Open)
        {
            WebSocketReceiveResult result;
            try
            {
                idleCts.CancelAfter(idleTimeout); // her mesajda boşta sayacı yeniden başlar
                result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), idleCts.Token);
            }
            catch (OperationCanceledException)
            {
                // Boşta kalma (veya bağlantı iptali): düzgün kapanış.
                break;
            }
            catch (WebSocketException)
            {
                break; // istemci aniden düştü
            }

            if (result.MessageType == WebSocketMessageType.Close)
            {
                await webSocket.CloseAsync(WebSocketCloseStatus.NormalClosure, "İstemci kapanış isteği", CancellationToken.None);
                break;
            }

            if (result.MessageType != WebSocketMessageType.Text || !result.EndOfMessage)
            {
                continue; // ikili/parçalı çerçeve yok sayılır (AGENTS.md §5: çökertmez)
            }

            // Etkinlik damgası her geçerli çerçevede tazelenir (heartbeat dahil).
            await sessions.TouchSessionAsync(sessionId, userId, CancellationToken.None);

            var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
            var processing = await commands.ProcessAsync(sessionId, json, CancellationToken.None);
            if (!processing.Accepted)
            {
                // Sözleşmeli red: command.rejected KANALDAN gönderilir (gönderim döngüsü
                // tek yazıcıdır; WebSocket'te eşzamanlı SendAsync yapılmaz).
                var rejection = WorldEvent.CommandRejected(
                    sessionId,
                    processing.CommandId ?? Guid.Empty,
                    processing.RejectionCode!,
                    processing.Message ?? "Komut reddedildi.");
                channel.Writer.TryWrite(rejection);
            }
            // Kabul edilen komut için ack olayı YOKTUR: sonucu olay akışı taşır
            // (ör. chat.send → chat.message dönüşü; avatar.move → transform akışı).
        }
    }

    /// <summary>
    /// Gönderim döngüsü (Faz 04): olay kanalını boşaltır. Her parti (≤32 olay)
    /// EventCoalescer'dan geçer: aynı entity'ye ait yüksek frekanslı olaylar tek
    /// son-durum olayına iner (latest-state strategy), sıra bozulmadan korunur.
    /// </summary>
    private static async Task SendLoopAsync(
        WebSocket webSocket,
        Channel<WorldEvent> channel,
        CancellationToken aborted)
    {
        var batch = new List<WorldEvent>(CoalesceBatchSize);

        while (!aborted.IsCancellationRequested && webSocket.State == WebSocketState.Open)
        {
            WorldEvent first;
            try
            {
                first = await channel.Reader.ReadAsync(aborted);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ChannelClosedException)
            {
                break;
            }

            batch.Clear();
            batch.Add(first);
            while (batch.Count < CoalesceBatchSize && channel.Reader.TryRead(out var next))
            {
                batch.Add(next);
            }

            foreach (var worldEvent in EventCoalescer.Coalesce(batch))
            {
                await SendEventAsync(webSocket, worldEvent);
            }
        }
    }

    private static async Task SendEventAsync(WebSocket webSocket, WorldEvent worldEvent)
    {
        var json = JsonSerializer.Serialize(worldEvent, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        await webSocket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            endOfMessage: true,
            CancellationToken.None);
    }

    /// <summary>grid sorgu parametresi: boşsa varsayılan; uzunluk/BIÇIM zarfları doğrulanır.</summary>
    /// <summary>
    /// Resume oturum kimliği sorgusu (Faz 12): geçerli UUID değilse null (resume yok;
    /// yeni login). Kimlik ZARFTA değil sorguda taşınır — komut zarflarından ayrı.
    /// </summary>
    private static Guid? SanitizeSessionId(string? raw)
    {
        return Guid.TryParse(raw?.Trim(), out var id) ? id : null;
    }

    private static string SanitizeGridId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "default";
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > 128)
        {
            return "default";
        }

        foreach (var c in trimmed)
        {
            if (!char.IsAsciiLetterOrDigit(c) && c is not '-' and not '_' and not '.')
            {
                return "default";
            }
        }

        return trimmed;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
