using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using OpenSimGateway.Application.Assets;

namespace OpenSimGateway.Infrastructure.Assets;

/// <summary>
/// HMAC-SHA256 asset imzalayıcı (PHASE-07 §6 tasarımı). İmza girdisi:
/// assetId + sessionId + exp (unix saniye) — alan sırası ve ayraç sabittir;
/// exp ISO yerine unix tam sayıdır (zaman dilimi/parse belirsizliği yok).
/// Anahtar: Assets:SigningKey (üretimde ortam değişkeni).
/// </summary>
public sealed class HmacAssetSigner(IOptions<AssetOptions> options) : IAssetSigner
{
    private static string CanonicalMessage(Guid sessionId, Guid assetId, long expiresAtUnixSeconds) =>
        $"{assetId.ToString("n")}:{sessionId.ToString("n")}:{expiresAtUnixSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    public string Sign(Guid sessionId, Guid assetId, long expiresAtUnixSeconds)
    {
        using var hmac = CreateHmac();
        var message = Encoding.UTF8.GetBytes(CanonicalMessage(sessionId, assetId, expiresAtUnixSeconds));
        return Convert.ToHexString(hmac.ComputeHash(message)).ToLowerInvariant();
    }

    public bool Validate(Guid sessionId, Guid assetId, long expiresAtUnixSeconds, string signature)
    {
        if (string.IsNullOrWhiteSpace(signature) || signature.Length != 64)
        {
            return false; // SHA-256 hex uzunluğu
        }

        var expected = Sign(sessionId, assetId, expiresAtUnixSeconds);
        // Sabit zaman karşılaştırma: imza sızdırma/zaman analizi kapısı kapatılır.
        return CryptographicOperations.FixedTimeEquals(
            Convert.FromHexString(expected),
            Convert.FromHexString(signature));
    }

    private HMAC CreateHmac()
    {
        var key = options.Value.SigningKey
            ?? throw new InvalidOperationException(
                "Assets:SigningKey yapılandırılmamış; asset uçları devre dışı (503).");
        return new HMACSHA256(Encoding.UTF8.GetBytes(key));
    }
}
