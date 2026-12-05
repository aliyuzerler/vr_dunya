using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using OpenSimGateway.Api.Contracts;
using OpenSimGateway.Api.Extensions;
using OpenSimGateway.Api.RateLimiting;
using OpenSimGateway.Application.Sessions;
using OpenSimGateway.Api.Options;

namespace OpenSimGateway.Api.Endpoints;

/// <summary>
/// WebSocket uç iskeleti (prompts/02 Görev 6): kimlik doğrulamalı handshake,
/// oturum yaşam döngüsü ve ilk <c>session.state</c> olayı. OpenSimulator
/// olay akışı Faz 04'te eklenir; bu fazda bağlantı, oturum kaydı ve durum
/// bildirimi gerçektir. İstemciden gelen metin mesajları yalnız etkinlik
/// damgası olarak sayılır (komut sözleşmesi Faz 04).
/// </summary>
public static class WebSocketEndpoints
{
    private const int ReceiveBufferSize = 4 * 1024;

    public static IEndpointRouteBuilder MapWebSocketEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/ws", async Task<IResult> (HttpContext http, SessionService sessions, IOptions<GatewayOptions> gatewayOptions) =>
        {
            var userId = http.User.GetAppUserId();
            if (userId is null)
            {
                return Results.Unauthorized();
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

            // Oturum açılır (adapter Faz 02'de NotAvailable döner → AwaitingGrid'te kalır).
            var session = await sessions.OpenSessionAsync(userId.Value, gridId, http.RequestAborted);

            try
            {
                // İlk olay: oturum durumu (sözleşme: packages/contracts event-envelope + session-state).
                await SendEventAsync(webSocket, WsEventEnvelope.Create("session.state", session.Id, new
                {
                    status = session.Status.ToString(),
                    reconnectState = session.ReconnectState.ToString(),
                }));

                await ReceiveLoopAsync(webSocket, sessions, session.Id, userId.Value,
                    TimeSpan.FromSeconds(gatewayOptions.Value.SessionIdleTimeoutSeconds), http.RequestAborted);
            }
            finally
            {
                // Bağlantı hangi yolla düşerse düşsün oturum kapanır (idempotent).
                await sessions.CloseSessionAsync(session.Id, userId.Value, CancellationToken.None);
            }

            return Results.Empty;
        })
        .RequireAuthorization()
        .RequireRateLimiting(RateLimitSetup.WsPolicy);

        return app;
    }

    /// <summary>
    /// Alım döngüsü: Faz 02'de istemci mesajları komut olarak işlenmez; her
    /// mesaj yalnız etkinlik damgasını tazeler. Her mesajdan sonra boşta kalma
    /// penceresi (SessionIdleTimeoutSeconds) yeniden başlar; aşılırsa sunucu
    /// bağlantıyı düzgünce kapatır.
    /// </summary>
    private static async Task ReceiveLoopAsync(
        WebSocket webSocket,
        SessionService sessions,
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

            if (result.MessageType == WebSocketMessageType.Text)
            {
                // Komut sözleşmesi Faz 04'te gelir; şimdilik etkinlik damgası tazelenir.
                // Bilinmeyen içerik yok sayılır (AGENTS.md §5: bilinmeyen mesajlar çökertmez).
                await sessions.TouchSessionAsync(sessionId, userId, CancellationToken.None);
            }
        }
    }

    private static async Task SendEventAsync(WebSocket webSocket, WsEventEnvelope envelope)
    {
        var json = JsonSerializer.Serialize(envelope, JsonOptions);
        var bytes = Encoding.UTF8.GetBytes(json);
        await webSocket.SendAsync(
            new ArraySegment<byte>(bytes),
            WebSocketMessageType.Text,
            endOfMessage: true,
            CancellationToken.None);
    }

    /// <summary>grid sorgu parametresi: boşsa varsayılan; uzunluk/BIÇIM zarfları doğrulanır.</summary>
    private static string SanitizeGridId(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "default"; // gerçek grid kaydı Faz 03'te gelir
        }
        var trimmed = raw.Trim();
        if (trimmed.Length > 128)
        {
            return trimmed[..128];
        }
        return trimmed;
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}
