using System.Collections.Concurrent;
using System.Globalization;
using System.Text;

namespace OpenSimGateway.Application.Observability;

/// <summary>
/// Gateway operasyonel metrikleri (Faz 15 — prompts/15 Görev 7): WS bağlantıları,
/// aktif OpenSim oturumları, komut kabul/red, yayımlanan olaylar, login denemeleri
/// ve reconnect akışı. Statik ve kilit-bilinçli: her katımdan çağrılabilir
/// (Application katmanında yaşar — adapter/endpoint servisleri dahil).
///
/// Çıktı: /metrics ucunda Prometheus metin formatı (OBSERVABILITY.md kataloğu).
/// Sayaçlar PII içermez — yalnız sayılar ve sözleşmeli kod adları.
/// </summary>
public static class GatewayMetrics
{
    private static readonly ConcurrentDictionary<string, long> Counters = new();
    private static long _activeWebSocketConnections;
    private static long _rejectedWebSocketConnections;
    private static readonly DateTime StartedAt = DateTime.UtcNow;

    /// <summary>Metrik kimlikleri (katalog: docs/release/OBSERVABILITY.md).</summary>
    public static class Names
    {
        public const string WsActive = "gateway_ws_active_connections";
        public const string WsRejected = "gateway_ws_rejected_total";
        public const string SessionsActive = "gateway_opensim_active_sessions";
        public const string CommandsAccepted = "gateway_commands_accepted_total";
        public const string CommandsRejected = "gateway_commands_rejected_total";
        public const string EventsPublished = "gateway_events_published_total";
        public const string LoginAttempts = "gateway_login_attempts_total";
        public const string UptimeSeconds = "gateway_uptime_seconds";
    }

    // ── Gauge'lar ─────────────────────────────────────────────────────────

    public static void WebSocketConnected() => Interlocked.Increment(ref _activeWebSocketConnections);

    public static void WebSocketDisconnected() => Interlocked.Decrement(ref _activeWebSocketConnections);

    public static void WebSocketRejected() => Interlocked.Increment(ref _rejectedWebSocketConnections);

    public static int ActiveWebSocketConnections => (int)Interlocked.Read(ref _activeWebSocketConnections);

    // ── Sayaçlar ───────────────────────────────────────────────────────────

    /// <summary>Komut kabulü (toplam; tür bazlı ayrıştırma ileri adım — OBSERVABILITY.md).</summary>
    public static void CommandAccepted() =>
        Counters.AddOrUpdate("cmd_ok", 1, (_, v) => v + 1);

    /// <summary>Komut reddi (sözleşmeli red kodu etiketi: RATE_LIMITED …).</summary>
    public static void CommandRejected(string rejectionCode) =>
        Counters.AddOrUpdate($"cmd_rej:{rejectionCode}", 1, (_, v) => v + 1);

    /// <summary>Olay yayını (olay türü etiketi: chat.message, avatar.transform …).</summary>
    public static void EventPublished(string eventType) =>
        Counters.AddOrUpdate($"evt:{eventType}", 1, (_, v) => v + 1);

    /// <summary>Login denemesi sonucu (ok/banned/invalid).</summary>
    public static void LoginAttempt(string outcome) =>
        Counters.AddOrUpdate($"login:{outcome}", 1, (_, v) => v + 1);

    /// <summary>WS komut işleme süresi (ms) — son değeri gösterir (histogram MVP değil).</summary>
    public static void CommandDurationMs(long milliseconds) =>
        Counters.AddOrUpdate("cmd_ms_last", milliseconds, (_, _) => milliseconds);

    // ── Test desteği ──────────────────────────────────────────────────────

    public static void ResetForTests()
    {
        Counters.Clear();
        Interlocked.Exchange(ref _activeWebSocketConnections, 0);
        Interlocked.Exchange(ref _rejectedWebSocketConnections, 0);
    }

    internal static long Peek(string key) => Counters.TryGetValue(key, out var value) ? value : 0;

    /// <summary>Prometheus metin formatı (aktif oturum sayısı dışarıdan beslenir).</summary>
    public static string RenderPrometheus(int activeOpenSimSessions)
    {
        var builder = new StringBuilder();

        void Gauge(string name, double value, string help)
        {
            builder
                .Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n')
                .Append("# TYPE ").Append(name).Append(" gauge\n")
                .Append(name).Append(' ').Append(value.ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
        }

        void Counter(string name, string help, IEnumerable<(string Label, long Value)> series)
        {
            builder
                .Append("# HELP ").Append(name).Append(' ').Append(help).Append('\n')
                .Append("# TYPE ").Append(name).Append(" counter\n");
            foreach (var (label, value) in series)
            {
                builder
                    .Append(name).Append('{').Append(label).Append("} ")
                    .Append(value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            }
        }

        Gauge(Names.WsActive, ActiveWebSocketConnections, "Aktif WebSocket istemci bağlantısı");
        Gauge(Names.WsRejected, Interlocked.Read(ref _rejectedWebSocketConnections), "Reddedilen WS bağlantısı (auth/ban/limit)");
        Gauge(Names.SessionsActive, activeOpenSimSessions, "Aktif OpenSimulator agent oturumu");
        Gauge(Names.UptimeSeconds, (DateTime.UtcNow - StartedAt).TotalSeconds, "Gateway açık kalma süresi (saniye)");

        var cmdOk = Snapshot("cmd_ok");
        if (cmdOk.Count > 0)
        {
            Counter(Names.CommandsAccepted, "Kabul edilen komutlar", cmdOk);
        }

        var cmdRej = Snapshot("cmd_rej:");
        if (cmdRej.Count > 0)
        {
            Counter(Names.CommandsRejected, "Reddedilen komutlar (sözleşmeli kod)", cmdRej);
        }

        var events = Snapshot("evt:");
        if (events.Count > 0)
        {
            Counter(Names.EventsPublished, "Yayımlanan olaylar (tür)", events);
        }

        var logins = Snapshot("login:");
        if (logins.Count > 0)
        {
            Counter(Names.LoginAttempts, "Login denemeleri (sonuç)", logins);
        }

        return builder.ToString();
    }

    private static List<(string Label, long Value)> Snapshot(string prefix) =>
        Counters
            .Where(kv => kv.Key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(kv => ($"type=\"{kv.Key[prefix.Length..]}\"", kv.Value))
            .OrderBy(s => s.Item1)
            .ToList();
}
