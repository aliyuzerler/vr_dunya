using System.Collections.Concurrent;
using LibreMetaverse;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Xunit;
using Xunit.Abstractions;

namespace OpenSimGateway.Tests;

/// <summary>
/// GERÇEK OpenSimulator olay köprüsü entegrasyon testleri (Faz 04 — mock DEĞİL).
/// Yalnız TEST_GRID_* ortam değişkenleri tanımlıyken koşar; tanımsızken açık SKIP
/// mesajıyla geçer (TEST_DATABASE_URL deseni; AGENTS.md §9).
///
/// Yerel grid kurulumu: bash scripts/dev/opensim-setup.sh (TestDunya, 2 avatar).
/// İki kullanıcı senaryoları: devuser→"Test Bir" (#1), devuser2→"Iki Kisilik" (#2)
/// (appsettings.Development.json DevAuth eşlemesi).
///
/// BİLİNEN YEREL ORTAM SINIRI: hareket testi, önceki koşumlardan sızan grid
/// oturumlarının GridUser konum geri-yazımı yüzünden avatar bölge kenarına
/// yapışmışsa başarısız olabilir — koşum öncesi: bash scripts/dev/opensim-setup.sh
/// reset-positions (grid tarafında hareket 5 m/s ölçüldü; probe ile kanıtlı).
///
/// Test deseni: her bağlantı için arka planda SÜREKLİ okuma yapan EventCollector
/// (gerçek mobil istemci gibi). Ara sıra iptal edilen ReceiveAsync WebSocket'i
/// bozabildiğinden (mid-frame cancel) okuma iptali hiç yapılmaz; bekleme ana
/// test akışında saatle sorgulanır.
///
/// Koşum örneği:
///   TEST_GRID_LOGIN_URI=http://127.0.0.1:9000/ TEST_GRID_FIRST=Test \
///   TEST_GRID_LAST=Bir TEST_GRID_PASSWORD=test1234 dotnet test tests/gateway \
///     --filter GridEventBridge
/// </summary>
public sealed class GridEventBridgeIntegrationTests(ITestOutputHelper output) : IDisposable
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(60);

    private readonly CancellationTokenSource _shutdown = new();

    public void Dispose() => _shutdown.Cancel();

    [Fact]
    public async Task Gercek_Grid_Chat_Round_Trip_Kendi_Echonu_Gelir()
    {
        var grid = GridLoginIntegrationTests.ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine("SKIP: TEST_GRID_* tanımlı değil — gerçek grid olay testi atlandı (yerel grid: scripts/dev/opensim-setup.sh).");
            return;
        }

        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridFirst = grid.Value.First,
            GridLast = grid.Value.Last,
            GridPassword = grid.Value.Password,
        };
        KickStaleLocalAvatars();
        var token = await AuthTests.LoginAsync(factory);
        var collector = await ConnectAsync(factory, token);

        // İlk olay: Active (gerçek login — Faz 03 testiyle aynı ön koşul)
        var first = collector.WaitFor(e => e.GetProperty("type").GetString() == "session.state", TimeSpan.FromSeconds(15));
        Assert.NotNull(first);
        Assert.Equal("Active", first.Value.GetProperty("payload").GetProperty("status").GetString());

        // Region katılımı (gerçek SimConnected → world.region.joined)
        var region = collector.WaitFor(e => e.GetProperty("type").GetString() == "world.region.joined", TimeSpan.FromSeconds(20));
        Assert.NotNull(region);
        output.WriteLine($"Region: {region.Value.GetProperty("payload").GetProperty("name").GetString()}");

        // Sohbet round-trip: komut gönder → grid yayınlar → kendi chat.message'ımız döner
        var mesaj = $"faz04-roundtrip-{Guid.NewGuid():N}"[..24];
        await SendCommandAsync(collector.WebSocket, collector.SessionId, "chat.send", $$"""{"message":"{{mesaj}}"}""");

        var echo = collector.WaitFor(e =>
            e.GetProperty("type").GetString() == "chat.message"
            && e.GetProperty("payload").GetProperty("message").GetString() == mesaj,
            TimeSpan.FromSeconds(20));

        Assert.NotNull(echo);
        var payload = echo.Value.GetProperty("payload");
        Assert.Equal(grid.Value.First + " " + grid.Value.Last, payload.GetProperty("from").GetString());
        Assert.Equal("Agent", payload.GetProperty("sourceType").GetString());
        Assert.Equal("Normal", payload.GetProperty("chatType").GetString());
        Assert.NotEqual(0, payload.GetProperty("position").GetProperty("x").GetDouble());
        output.WriteLine($"GERÇEK chat round-trip doğrulandı: '{mesaj}' ({payload.GetProperty("from")})");
    }

    [Fact]
    public async Task Gercek_Grid_Iki_Kullanici_Birbirini_Gorur_Ve_Sohbesi_Alir()
    {
        var grid = GridLoginIntegrationTests.ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine("SKIP: TEST_GRID_* tanımlı değil — gerçek grid iki kullanıcı testi atlandı.");
            return;
        }

        // İki kullanıcı: DevAuth eşlemesi (devuser→Test Bir, devuser2→Iki Kisilik)
        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridUseFixedCredentials = false, // her kullanıcı kendi hesabına girsin
        };
        // Arrange: bayat grid oturumları temizlenir; sim tarafında serbest kalmaya zaman tanınır.
        // NOT: Konum sıfırlama (avatar sürüklenmesi) için: bash scripts/dev/opensim-setup.sh reset-positions
        KickStaleLocalAvatars();
        await Task.Delay(TimeSpan.FromSeconds(6));

        var tokenA = await AuthTests.LoginAsync(factory, DevAuth.Username, DevAuth.Password);
        var tokenB = await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2);

        var a = await ConnectAsync(factory, tokenA);
        var b = await ConnectAsync(factory, tokenB);
        Assert.NotEqual(a.SessionId, b.SessionId);

        // B, A'nın avatarını görür (gerçek AvatarUpdate → world.avatar.upsert)
        var presence = b.WaitFor(e => e.GetProperty("type").GetString() == "world.avatar.upsert", TimeSpan.FromSeconds(30));
        Assert.NotNull(presence);
        output.WriteLine($"B, A'nın avatarını gördü (GERÇEK presence): {presence.Value.GetProperty("payload").GetProperty("avatarId").GetString()}");

        // A sohbet eder → B mesajı alır (izolasyon: her bağlantı kendi oturumuna akar).
        // Shout (100 m): yerel testte avatar konumları koşumlar arasında sürüklenebilir
        // ( hareket testleri A'yı taşır); Normal ~20 m'e göre toleranslıdır.
        var mesaj = $"faz04-iki-kullanici-{Guid.NewGuid():N}"[..24];
        await SendCommandAsync(a.WebSocket, a.SessionId, "chat.send", $$"""{"message":"{{mesaj}}","chatType":"Shout"}""");

        var receivedByB = b.WaitFor(e =>
            e.GetProperty("type").GetString() == "chat.message"
            && e.GetProperty("payload").GetProperty("message").GetString() == mesaj,
            TimeSpan.FromSeconds(20));

        if (receivedByB is null)
        {
            output.WriteLine($"Tanı — B'nin olayları: {b.Snapshot()}");
        }
        Assert.NotNull(receivedByB);
        Assert.Equal(grid.Value.First + " " + grid.Value.Last, receivedByB.Value.GetProperty("payload").GetProperty("from").GetString());
        output.WriteLine("İki kullanıcı GERÇEK sohbet izolasyonu doğrulandı: A→B mesajı ulaştı.");
    }

    [Fact]
    public async Task Gercek_Grid_Hareket_Baska_Kullanicinin_Ekraninda_Akisir()
    {
        var grid = GridLoginIntegrationTests.ReadGridEnv();
        if (grid is null)
        {
            output.WriteLine("SKIP: TEST_GRID_* tanımlı değil — gerçek grid hareket testi atlandı.");
            return;
        }

        await using var factory = new RealGridAppFactory
        {
            GridLoginUri = grid.Value.LoginUri,
            GridUseFixedCredentials = false,
        };
        // Arrange: bayat oturumlar temizlenir; sim tarafında serbest kalmaya zaman tanınır.
        KickStaleLocalAvatars();
        await Task.Delay(TimeSpan.FromSeconds(6));

        var tokenA = await AuthTests.LoginAsync(factory, DevAuth.Username, DevAuth.Password);
        var tokenB = await AuthTests.LoginAsync(factory, DevAuth.Username2, DevAuth.Password2);

        var a = await ConnectAsync(factory, tokenA);
        var b = await ConnectAsync(factory, tokenB);

        // Hareket tespiti avatar kimliği çözümü GEREKTIRMEZ: testte yalnız A hareket eder;
        // B'nin aldığı transform olayları avatar kimliğine göre gruplanır ve ANLAMLI yer
        // değişimi (>0.5 m) olan tek avatar A'dır (B duruyor — kendi olayları statik kalır).
        // Taban indeksi: komut öncesi statik (login/yerleşme) olayları hariç tutulur —
        // aksi halde pencere eski olaylarla anında dolar ve hareket ölçülemez (bulgu).
        var baseline = b.EventCount;
        await SendCommandAsync(a.WebSocket, a.SessionId, "avatar.move", """{"forward":true,"run":true}""");

        var transforms = new List<JsonElement>();
        var cursor = baseline; // imleç: her bulunan olaydan sonra ilerler (aynı olay yeniden eklenmez)
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(6);
        while (DateTime.UtcNow < deadline)
        {
            var next = b.WaitFor(
                e => e.GetProperty("type").GetString() == "world.avatar.transform",
                TimeSpan.FromMilliseconds(500),
                cursor,
                out var foundAt);
            if (next is { } t)
            {
                transforms.Add(t);
                cursor = foundAt + 1;
            }
        }

        // Dur: hareketi bırak
        await SendCommandAsync(a.WebSocket, a.SessionId, "avatar.move", """{"forward":false}""");

        // Avatar bazında ilk/son konum karşılaştırması
        var byAvatar = transforms
            .GroupBy(t => t.GetProperty("payload").GetProperty("avatarId").GetString())
            .Select(g => new { AvatarId = g.Key!, Events = g.ToList() })
            .OrderByDescending(x => x.Events.Count)
            .ToList();
        output.WriteLine($"GERÇEK hareket akışı: {transforms.Count} olay, {byAvatar.Count} avatar");
        foreach (var avatar in byAvatar)
        {
            var firstPos = Position(avatar.Events[0]);
            var lastPos = Position(avatar.Events[^1]);
            var dx = lastPos.x - firstPos.x;
            var dy = lastPos.y - firstPos.y;
            var dz = lastPos.z - firstPos.z;
            var mesafe = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            output.WriteLine($"  avatar {avatar.AvatarId[..8]}: {avatar.Events.Count} olay, {mesafe:F2} m");
        }

        var hareketli = byAvatar.FirstOrDefault(x =>
        {
            var firstPos = Position(x.Events[0]);
            var lastPos = Position(x.Events[^1]);
            var dx = lastPos.x - firstPos.x;
            var dy = lastPos.y - firstPos.y;
            var dz = lastPos.z - firstPos.z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz) > 0.5;
        });
        if (hareketli is null)
        {
            output.WriteLine($"Tanı — B'nin olayları: {b.Snapshot()}");
            output.WriteLine($"Tanı — A'nın olayları (red uyarısı var mı?): {a.Snapshot()}");
        }
        Assert.NotNull(hareketli);
        Assert.True(hareketli!.Events.Count >= 2, $"Hareketli avatar için ≥2 olay gerekli: {hareketli.Events.Count}");
        output.WriteLine($"GERÇEK hareket doğrulandı: avatar {hareketli.AvatarId[..8]} B'nin ekranında akıyor.");
    }

    // ── Yardımcılar ──────────────────────────────────────────────────────────

    /// <summary>
    /// Test arrange (YEREL sandbox altyapısı): önceki koşulardan sızan grid oturumlarını
    /// OpenSim konsolu üzerinden temizler ("kick user"). Grid, aynı avatarın ikinci
    /// login'ini "already logged in" ile reddeder ve kilitli avatar hareket komutlarını
    /// işlemez — testler bu yüzden koşumdan önce avatarları serbest bırakır.
    /// FIFO yoksa (uzak grid) sessizce atlanır.
    /// </summary>
    private static void KickStaleLocalAvatars()
    {
        const string fifo = "/tmp/osim.in";
        if (!File.Exists(fifo))
        {
            return;
        }

        try
        {
            File.AppendAllText(fifo, "kick user Test Bir\n");
            File.AppendAllText(fifo, "kick user Iki Kisilik\n");
            Thread.Sleep(2500); // konsolun işlemesi için kısa bekleme
        }
        catch (IOException)
        {
            // FIFO erişilemiyorsa: sim kendi oturum zaman aşımıyla temizler (daha yavaş yol)
        }
    }


    private static (double x, double y, double z) Position(JsonElement e)
    {
        var p = e.GetProperty("payload").GetProperty("position");
        return (p.GetProperty("x").GetDouble(), p.GetProperty("y").GetDouble(), p.GetProperty("z").GetDouble());
    }

    /// <summary>Bağlanır, ilk session.state olayını doğrular (Active) ve oturum kimliğini çözer.</summary>
    private async Task<EventCollector> ConnectAsync(RealGridAppFactory factory, string token)
    {
        var wsClient = factory.Server.CreateWebSocketClient();
        wsClient.ConfigureRequest = request => request.Headers.Authorization = $"Bearer {token}";
        using var cts = new CancellationTokenSource(ConnectTimeout);
        var ws = await wsClient.ConnectAsync(new Uri(factory.Server.BaseAddress, "/ws"), cts.Token);
        var collector = new EventCollector(ws, _shutdown.Token);

        Assert.NotEqual(Guid.Empty, collector.ResolveSessionId());
        return collector;
    }

    private static async Task SendCommandAsync(WebSocket ws, Guid sessionId, string type, string payload)
    {
        var json = $$"""
        {"commandId":"{{Guid.NewGuid()}}","type":"{{type}}","schemaVersion":1,"sessionId":"{{sessionId}}","sentAt":"2026-12-05T12:00:00Z","payload":{{payload}}}
        """;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(json)), WebSocketMessageType.Text, true, cts.Token);
    }

    /// <summary>
    /// Bağlantıyı arka planda SÜREKLİ okuyan toplayıcı (gerçek mobil istemci davranışı):
    /// ara sıra iptal edilen ReceiveAsync soketi bozduğundan per-okuma iptali yapılmaz;
    /// olaylar kuyruğa alınır, WaitFor saatle sorgular.
    /// </summary>
    private sealed class EventCollector : IDisposable
    {
        private readonly List<JsonElement> _events = new();
        private readonly object _gate = new();
        private readonly Task _reader;

        public EventCollector(WebSocket webSocket, CancellationToken shutdown, Guid sessionId = default)
        {
            WebSocket = webSocket;
            SessionId = sessionId;
            _reader = Task.Run(async () =>
            {
                var buffer = new byte[32 * 1024];
                while (!shutdown.IsCancellationRequested && webSocket.State == WebSocketState.Open)
                {
                    try
                    {
                        var result = await webSocket.ReceiveAsync(new ArraySegment<byte>(buffer), shutdown);
                        if (result.MessageType is WebSocketMessageType.Close)
                        {
                            return;
                        }
                        if (result.EndOfMessage)
                        {
                            var json = Encoding.UTF8.GetString(buffer, 0, result.Count);
                            var element = JsonDocument.Parse(json).RootElement.Clone();
                            lock (_gate)
                            {
                                _events.Add(element);
                            }
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    catch (WebSocketException)
                    {
                        return;
                    }
                }
            });
        }

        public WebSocket WebSocket { get; }

        public Guid SessionId { get; private set; }

        /// <summary>İlk session.state olayından gerçek oturum kimliğini öğrenir (Active doğrulamasıyla).</summary>
        public Guid ResolveSessionId()
        {
            var first = WaitFor(e => e.GetProperty("type").GetString() == "session.state", TimeSpan.FromSeconds(20));
            Assert.NotNull(first);
            Assert.Equal("Active", first.Value.GetProperty("payload").GetProperty("status").GetString());
            SessionId = Guid.Parse(first.Value.GetProperty("sessionId").GetString()!);
            return SessionId;
        }

        /// <summary>Tanı dökümü: olay tipi sayaçları (başarısızlık nedenini kanıtlar).</summary>
        public string Snapshot()
        {
            var counts = new Dictionary<string, int>();
            lock (_gate)
            {
                foreach (var e in _events)
                {
                    var type = e.GetProperty("type").GetString() ?? "?";
                    counts[type] = counts.GetValueOrDefault(type) + 1;
                }
            }
            return string.Join(", ", counts.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key}×{kv.Value}"));
        }

        /// <summary>Toplanan olay sayısı (hareket penceresi için taban indeksi alır).</summary>
        public int EventCount
        {
            get { lock (_gate) { return _events.Count; } }
        }

        /// <summary>
        /// Koşula uyan olayı bekler. <paramref name="fromIndex"/> ile yalnız O indeksten
        /// SONRA gelen olaylar aranır (hareket testinde komuttan önceki statik olaylar
        /// hariç tutulur — aksi halde pencere eski olaylarla anında dolar).
        /// </summary>
        public JsonElement? WaitFor(Func<JsonElement, bool> predicate, TimeSpan timeout, int fromIndex = 0)
        {
            return WaitFor(predicate, timeout, fromIndex, out _);
        }

        public JsonElement? WaitFor(Func<JsonElement, bool> predicate, TimeSpan timeout, int fromIndex, out int foundAt)
        {
            var deadline = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < deadline)
            {
                lock (_gate)
                {
                    for (var i = fromIndex; i < _events.Count; i++)
                    {
                        if (predicate(_events[i]))
                        {
                            foundAt = i;
                            return _events[i];
                        }
                    }
                }

                Thread.Sleep(100);
            }

            foundAt = -1;
            return null;
        }

        public void Dispose()
        {
            try
            {
                _reader.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
                // okuyucu kapanışta hata aldıysa görmezden gel (test sonrası temizlik)
            }
        }
    }
}
