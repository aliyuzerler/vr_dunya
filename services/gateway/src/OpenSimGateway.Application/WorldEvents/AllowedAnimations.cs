namespace OpenSimGateway.Application.WorldEvents;

/// <summary>
/// İzinli animasyon adları (Faz 11 — prompts/11 §4): "ilk sürümde izinli GLB
/// animation set kullan" kararının sözleşme tarafı. Mobil istemci yalnız bu
/// adları gönderebilir; UUID çözümü adapter'daki ayrı katalogda tutulur
/// (OpenSim animation state eşleşmesi adapter'ın sorumluluğu — görev §4).
///
/// Küçük bilinçli set: wave (SL "hello" el sallama) + dance (DANCE1). Set,
/// gerçek grid'de AnimationsChanged doğrulamasıyla genişletilir (PHASE-11 §5).
/// </summary>
public static class AllowedAnimations
{
    /// <summary>Sözleşmede izinli adlar (adapter UUID eşler; buradan dışı red).</summary>
    public static readonly IReadOnlySet<string> Names = new HashSet<string>(StringComparer.Ordinal)
    {
        "wave",
        "dance",
    };

    /// <summary>Ad izinli mi (büyük/küçük harf duyarlı — sözleşme küçük harf).</summary>
    public static bool IsAllowed(string name) => Names.Contains(name);
}
