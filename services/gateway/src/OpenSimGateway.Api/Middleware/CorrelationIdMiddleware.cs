namespace OpenSimGateway.Api.Middleware;

/// <summary>
/// Her isteğe correlation ID atar (AGENTS.md §4: "Her kritik akışta structured logging,
/// correlation ID ve hata kodu kullan"). İstemci <c>X-Correlation-ID</c> göndermişse onu
/// kullanır (izinli karakterler doğrulanır), yoksa yeni bir UUID üretir. Değer hem
/// <see cref="HttpContext.Items"/> içine yazılır (exception handler ve loglar için)
/// hem de yanıt başlığına eklenir.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = ResolveCorrelationId(context.Request);
        context.Items[ItemKey] = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });
        await next(context);
    }

    private static string ResolveCorrelationId(HttpRequest request)
    {
        var incoming = request.Headers[HeaderName].ToString();
        if (!string.IsNullOrWhiteSpace(incoming) && incoming.Length <= 64 &&
            incoming.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '_' or ':' or '-'))
        {
            return incoming;
        }
        return Guid.NewGuid().ToString();
    }
}

public static class CorrelationIdMiddlewareExtensions
{
    public static IApplicationBuilder UseCorrelationId(this IApplicationBuilder app) =>
        app.UseMiddleware<CorrelationIdMiddleware>();
}
