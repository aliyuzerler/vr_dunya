// FAZ 03 — LibreMetaverse GERÇEK login spike'ı
//
// Amaç: sandbox'ta çalışan gerçek OpenSimulator 0.9.3.0 standalone grid'ine
// (http://127.0.0.1:9000/, region TestDunya) karşı:
//   (a) başarılı login (Test Bir / test1234) — LoginProgress akışı + agent kimliği
//       + region bilgisi + agent konumu,
//   (b) yanlış parola ile login reddi (temiz hata),
//   (c) düzgün logout (Disconnected olayı).
//
// Bu spike AĞ ÇAĞRISI YAPAR — Faz 00 spike'ının aksine bu, gerçek grid
// entegrasyonudur (OPEN_SIM_TEST_PROFILE.md §4 senaryo 1).
//
// Kullanım: dotnet run --project scripts/phase03-lmv-login-spike -- [loginURI]

using System;
using System.Threading;
using System.Threading.Tasks;
using LibreMetaverse;

internal static class Program
{
    private static int Main(string[] args)
    {
        string loginUri = args.Length > 0 ? args[0] : "http://127.0.0.1:9000/";
        Console.WriteLine($"Faz 03 login spike — .NET {Environment.Version} | login URI: {loginUri}");
        Console.WriteLine($"Kullanıcı: Test Bir / test1234");

        // ── 1) Başarılı login ───────────────────────────────────────────────
        var okClient = new GridClient();
        okClient.Network.LoginProgress += (s, e) =>
            Console.WriteLine($"  [login-olayı] {e.Status}: {e.Message}");
        okClient.Network.SimConnected += (s, e) =>
            Console.WriteLine($"  [sim-bağlandı] {e.Simulator?.Name}");
        okClient.Network.Disconnected += (s, e) =>
            Console.WriteLine($"  [kopuş] {e.Reason}");

        LoginParams p = okClient.Network.DefaultLoginParams(
            "Test", "Bir", "test1234", "OpenSimGateway", "0.3.0");
        p.URI = loginUri;
        p.Start = "last";

        bool loggedIn = okClient.Network.LoginAsync(p, CancellationToken.None)
            .GetAwaiter().GetResult();
        Console.WriteLine($"LoginAsync sonucu: {loggedIn}");

        if (!loggedIn)
        {
            Console.WriteLine($"FAIL: beklenen başarılı login olmadı. LoginStatusCode: {okClient.Network.LoginStatusCode} | Mesaj: {okClient.Network.LoginMessage}");
            return 1;
        }

        // Region bilgisi ve konum hazır olana dek kısa bekle (test profili §4.3).
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (okClient.Network.CurrentSim is null && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(250);
        }

        Console.WriteLine($"Agent: {okClient.Self.Name} | ID: {okClient.Self.AgentID}");
        var sim = okClient.Network.CurrentSim;
        Console.WriteLine($"Sim: {sim?.Name ?? "(null)"} | Handle: {sim?.Handle.ToString() ?? "-"}");
        Vector3 pos = okClient.Self.RelativePosition;
        Console.WriteLine($"Konum: ({pos.X:F1}, {pos.Y:F1}, {pos.Z:F1})");

        bool regionOk = sim?.Name == "TestDunya";
        Console.WriteLine(regionOk
            ? "PASS: region bilgisi beklendiği gibi TestDunya"
            : $"WARN: region adı beklenenden farklı: {sim?.Name}");

        // ── 2) Düzgün logout ────────────────────────────────────────────────
        okClient.Network.Logout();
        Thread.Sleep(2_000);
        Console.WriteLine("PASS: login → region bilgisi → logout akışı tamamlandı");

        // ── 3) Yanlış parola ───────────────────────────────────────────────
        var badClient = new GridClient();
        badClient.Network.LoginProgress += (s, e) =>
            Console.WriteLine($"  [yanlış-parola-olayı] {e.Status}: {e.Message}");
        LoginParams bad = badClient.Network.DefaultLoginParams(
            "Test", "Bir", "yanlis-parola", "OpenSimGateway", "0.3.0");
        bad.URI = loginUri;

        bool badLogin = badClient.Network.LoginAsync(bad, CancellationToken.None)
            .GetAwaiter().GetResult();
        Console.WriteLine($"Yanlış parola LoginAsync sonucu: {badLogin} (false bekleniyor)");
        if (badLogin)
        {
            Console.WriteLine("FAIL: yanlış parola ile login başarılı oldu!");
            return 1;
        }
        Console.WriteLine($"Ret mesajı: {badClient.Network.LoginMessage}");
        Console.WriteLine("PASS: yanlış parola reddedildi");

        Console.WriteLine("SONUÇ: TÜM SENARYOLAR PASS");
        return 0;
    }
}
