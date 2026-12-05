using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using OpenSimGateway.Contracts;
using OpenSimGateway.Handlers;
using OpenSimGateway.Middleware;
using OpenSimGateway.Options;

var builder = WebApplication.CreateSlimBuilder(args);

// ── Yapılandırma ve seçenek doğrulama ────────────────────────────────────────
// Hatalı "Gateway" yapılandırması ValidateOnStart ile açılışta reddedilir.
builder.Services
    .AddOptions<GatewayOptions>()
    .BindConfiguration(GatewayOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// ── Yapısal (structured) günlük kaydı ───────────────────────────────────────
// Üretimde satır-başına JSON (toplanabilir yapısal log); geliştirmede okunur düz metin.
if (builder.Environment.IsDevelopment())
{
    builder.Logging.AddSimpleConsole(o =>
    {
        o.SingleLine = true;
        o.TimestampFormat = "HH:mm:ss ";
    });
}
else
{
    builder.Logging.AddJsonConsole(o =>
    {
        o.JsonWriterOptions = new JsonWriterOptions { Indented = false };
        o.UseUtcTimestamp = true;
    });
}

// ── DI / endpoint'ler ────────────────────────────────────────────────────────
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
// Parametresiz UseExceptionHandler() açılış kontrolü için IProblemDetailsService zorunlu
// (middleware kaynağı: _options.ExceptionHandler == null && path == null && problemService == null → hata).
// GlobalExceptionHandler her isteği ele alıp true döndürdüğünden yanıt hata zarfımız olur;
// ProblemDetails yalnız hiçbir IExceptionHandler'ın yakalamadığı durum için güvenlik ağıdır.
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks();
builder.Services.AddOpenApi(); // .NET 10 yerleşik OpenAPI dokümanı (/openapi/v1.json)

var app = builder.Build();

// ── Boru hattı ──────────────────────────────────────────────────────────────
app.UseCorrelationId();          // correlation ID her istekte en başta üretilir/kullanılır
app.UseExceptionHandler();       // işlenmeyen özel durumlar → GlobalExceptionHandler

var gatewayOptions = app.Services
    .GetRequiredService<Microsoft.Extensions.Options.IOptions<GatewayOptions>>()
    .Value;

app.Logger.LogInformation(
    "Gateway başlatılıyor: {ApiName} | Ortam: {Environment} | GridLoginUri: {GridLoginUri}",
    gatewayOptions.ApiName,
    app.Environment.EnvironmentName,
    string.IsNullOrEmpty(gatewayOptions.GridLoginUri) ? "(tanımsız — Faz 03)" : "(yapılandırılmış)");

app.MapGet("/", () => Results.Ok(new
{
    name = gatewayOptions.ApiName,
    status = "ok",
    schemaVersion = ErrorEnvelope.CurrentSchemaVersion,
}));

app.MapHealthChecks("/health");

if (app.Environment.IsDevelopment())
{
    // OpenAPI dokümanı yalnız geliştirme ortamında açılır.
    app.MapOpenApi();

    // Yalnız test amaçlı: global exception handler'ı ve hata zarfını uçtan uca doğrulamak için
    // kasıtlı olarak özel durum fırlatır (xUnit testleri kullanır).
    app.MapGet("/dev/error", (HttpContext _) =>
        throw new InvalidOperationException("Kasıtlı test hatası (development uç noktası)"));
}

app.Run();

/// <summary>WebApplicationFactory&lt;Program&gt; için giriş noktası işareti.</summary>
public partial class Program { }
