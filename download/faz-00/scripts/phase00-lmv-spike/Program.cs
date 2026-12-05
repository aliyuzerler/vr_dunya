// FAZ 00 — LibreMetaverse doğrulama spike'ı
//
// Amaç: LibreMetaverse 3.5.0 paket ailesinin .NET 10 üzerinde
// (a) NuGet'ten inip derlendiğini ve
// (b) dokümante edilen istemci API yüzeyinin (login/logout, hareket, sohbet, IM,
//     envanter, teleport) derleme zamanında gerçekten var olduğunu ve
// (c) offline mesh hattının (prim -> MeshFoundry FacetedMesh -> GltfExporter GLB)
//     çıktı ürettiğini doğrulamak.
//
// ÖNEMLİ: Bu spike HİÇBİR ağ çağrısı yapmaz. Login/teleport/sohbet API'leri yalnızca
// imza düzeyinde (delegate atamasıyla) derlenir; çağrılmaz. Bu bir mock/login
// testi değildir — gerçek grid testi Faz 03'te yapılır (bkz. docs/decisions/OPEN_SIM_TEST_PROFILE.md).
//
// API adları LibreMetaverse 3.5.0 QUICK_REFERENCE.md ve kaynak kodundan alınmıştır:
// https://github.com/cinderblocks/libremetaverse/blob/master/QUICK_REFERENCE.md

using System;
using System.IO;
using System.Threading.Tasks;
using LibreMetaverse;
using LibreMetaverse.ImportExport;
using LibreMetaverse.Rendering;

internal static class Program
{
    private static int Main()
    {
        Console.WriteLine($"Faz 00 spike — .NET {Environment.Version}");

        // ── 1) İstemci API yüzeyi (sadece derleme; ağ çağrısı YOK) ────────────
        var client = new GridClient();

        // Login/logout (QUICK_REFERENCE: Network.DefaultLoginParams / LoginAsync / LogoutAsync)
        var loginParams = client.Network.DefaultLoginParams(
            "Ad", "Soyad", "-", "Phase00Spike", "0.0.1");
        Console.WriteLine($"loginParams.URI = {loginParams.URI}");

        // Gerçek imzalar (kaynak: Login.cs, Agent/AgentManager.*.cs):
        // Task<bool> LoginAsync(LoginParams, CancellationToken = default)
        // Task LogoutAsync(CancellationToken = default)
        // Task<bool> TeleportAsync(string simName, Vector3, CancellationToken = default)
        // void Chat(string, int, ChatType, bool splitLargeMessages = true)
        // void SendUpdate(bool reliable = false)
        Func<LoginParams, System.Threading.CancellationToken, Task<bool>> login =
            client.Network.LoginAsync;
        Action logout = client.Network.Logout;
        Func<System.Threading.CancellationToken, Task> logoutAsync = client.Network.LogoutAsync;
        Console.WriteLine($"login/logout imzaları derlendi: {login.Method.Name}, {logout.Method.Name}, {logoutAsync.Method.Name}");

        // Olaylar (QUICK_REFERENCE: LoginProgress, Disconnected, ChatFromSimulator, IM, ObjectUpdate)
        client.Network.LoginProgress += (s, e) => Console.WriteLine($"login: {e.Status}");
        client.Network.Disconnected += (s, e) => Console.WriteLine($"disconnect: {e.Reason}");
        client.Self.ChatFromSimulator += (s, e) => Console.WriteLine($"chat: {e.FromName}: {e.Message}");
        client.Self.IM += (s, e) => Console.WriteLine($"im: {e.IM.FromAgentName}");
        client.Objects.ObjectUpdate += (s, e) => Console.WriteLine($"object: {e.Prim.ID}");

        // Hareket (QUICK_REFERENCE + AgentManager.Movement.cs: SendUpdate(bool reliable = false))
        client.Self.Movement.AtPos = true;
        Action<bool> sendMovement = client.Self.Movement.SendUpdate;
        Console.WriteLine($"hareket imzası derlendi: {sendMovement.Method.Name}");

        // Sohbet (AgentManager.Chat.cs: Chat(string, int, ChatType, bool splitLargeMessages = true))
        Action<string, int, ChatType, bool> chat = client.Self.Chat;
        Console.WriteLine($"sohbet imzası derlendi: {chat.Method.Name}");

        // Teleport (AgentManager.Teleporting.cs: TeleportAsync(string, Vector3, CancellationToken = default))
        Func<string, Vector3, System.Threading.CancellationToken, Task<bool>> teleport = client.Self.TeleportAsync;
        Console.WriteLine($"teleport imzası derlendi: {teleport.Method.Name}");

        // Envanter (QUICK_REFERENCE: Inventory.Store.RootFolder / GetContents)
        var store = client.Inventory.Store;
        if (store is null)
        {
            Console.WriteLine("WARN: Inventory.Store bağlantı öncesi null döndü");
        }
        else
        {
            Console.WriteLine($"envanter deposu tipi: {store.GetType().Name}");
        }

        // ── 2) Offline mesh hattı: prim -> FacetedMesh -> GLB ────────────────
        // Prim yapısı, LibreMetaverse.Rendering.Tests'taki MakeBoxPrim deseninden alınmıştır.
        var boxPrim = MakeBoxPrim();
        IRendering renderer = new MeshFoundry();
        FacetedMesh? faceted = renderer.GenerateFacetedMesh(boxPrim, DetailLevel.High);
        if (faceted is null)
        {
            Console.WriteLine("FAIL: GenerateFacetedMesh null döndü");
            return 1;
        }
        Console.WriteLine($"FacetedMesh üretildi: {faceted.Faces.Count} yüz");

        var exporter = new GltfExporter();
        exporter.Add(faceted);
        byte[] glb = exporter.ToGlb();
        Console.WriteLine($"GLB üretildi: {glb.Length} bayt");

        // glTF binary başlığı: magic 'glTF' (0x46546C67), sürüm 2, toplam uzunluk
        uint magic = BitConverter.ToUInt32(glb, 0);
        uint version = BitConverter.ToUInt32(glb, 4);
        uint totalLength = BitConverter.ToUInt32(glb, 8);
        Console.WriteLine($"GLB başlık: magic=0x{magic:X8} version={version} length={totalLength}");

        if (magic != 0x46546C67u)
        {
            Console.WriteLine("FAIL: GLB magic baytı 'glTF' değil");
            return 1;
        }
        if (version != 2u)
        {
            Console.WriteLine("FAIL: GLB sürümü 2 değil");
            return 1;
        }
        if (totalLength != (uint)glb.Length)
        {
            Console.WriteLine("FAIL: GLB başlık uzunluğu dosya boyutuyla uyuşmuyor");
            return 1;
        }

        File.WriteAllBytes("/tmp/phase00_box.glb", glb);
        Console.WriteLine("PASS: prim -> MeshFoundry FacetedMesh -> GltfExporter GLB hattı çalışıyor");
        Console.WriteLine($"GLB yazıldı: /tmp/phase00_box.glb");
        return 0;
    }

    /// <summary>
    /// LibreMetaverse.Rendering.Tests / MeshFoundryTests.MakeBoxPrim deseniyle birebir aynı kutu primi.
    /// Kaynak: https://github.com/cinderblocks/libremetaverse LibreMetaverse.Rendering.Tests/MeshFoundry/MeshFoundryTests.cs
    /// </summary>
    private static Primitive MakeBoxPrim()
    {
        var prim = new Primitive();
        var cd = new Primitive.ConstructionData
        {
            PCode = PCode.Prim,
            PathCurve = PathCurve.Line,
            ProfileCurve = ProfileCurve.Square,
            PathScaleX = 1f,
            PathScaleY = 1f,
            PathBegin = 0f,
            PathEnd = 1f,
            ProfileBegin = 0f,
            ProfileEnd = 1f,
            ProfileHollow = 0f,
            ProfileHole = HoleType.Same,
            PathRevolutions = 1f
        };
        prim.PrimData = cd;
        return prim;
    }
}
