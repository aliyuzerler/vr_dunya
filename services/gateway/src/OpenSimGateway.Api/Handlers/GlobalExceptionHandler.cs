using Microsoft.AspNetCore.Diagnostics;
using OpenSimGateway.Api.Contracts;

namespace OpenSimGateway.Api.Handlers;

/// <summary>
/// Global exception handler (prompts/01 Görev 3): işlenmeyen tüm özel durumlarda
/// hata zarfı sözleşmesine (error.schema.json) uyan tek bir JSON yanıtı üretir.
/// İstisna ayrıntıları dışarı sızdırılmaz; yalnızca hata kodu, mesaj ve correlation ID döner.
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    private const string EventId = "OpenSimGateway.UnhandledException";

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId =
            httpContext.Items.TryGetValue(Middleware.CorrelationIdMiddleware.ItemKey, out var value) &&
            value is string id && !string.IsNullOrWhiteSpace(id)
                ? id
                : Guid.NewGuid().ToString();

        logger.LogError(
            exception,
            "İşlenmeyen özel durum: {Path} | CorrelationId: {CorrelationId} | EventId: {EventId}",
            httpContext.Request.Path,
            correlationId,
            EventId);

        var envelope = ErrorEnvelope.Create(
            code: "INTERNAL_ERROR",
            message: "Sunucuda beklenmeyen bir hata oluştu. Lütfen tekrar deneyin.",
            correlationId: correlationId);

        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await httpContext.Response.WriteAsJsonAsync(envelope, cancellationToken);
        return true;
    }
}
