using System.ComponentModel.DataAnnotations;

namespace OpenSimGateway.Infrastructure.Store;

/// <summary>
/// Mağaza/cüzdan davranış ayarları — "Store" yapılandırma bölümü (Faz 13).
/// </summary>
public sealed class StoreOptions
{
    public const string SectionName = "Store";

    /// <summary>
    /// Sandbox kredi yükleme (test amaçlı topup) ucu açık mı? DEFAULT KAPALI:
    /// yalnız Development yapılandırmasında açılır (bu dosyada değil,
    /// appsettings.Development.json'da). Gerçek para sağlayıcısı entegre
    /// olmadan kredi yüklenemez (AGENTS.md §2-10; prompts/13 Görev 6 — ayrım kesin).
    /// </summary>
    public bool SandboxTopupEnabled { get; init; } = false;

    /// <summary>
    /// Sandbox receipt imza anahtarı. Üretimde ortam değişkeniyle benzersiz
    /// değer verilmelidir (üretimde topup kapalı olsa da anahtar sızmamalı).
    /// </summary>
    [Required(AllowEmptyStrings = false)]
    [MinLength(16)]
    public string SandboxReceiptSigningKey { get; init; } = "dev-only-sandbox-key-change-me";
}
