// FAZ 06 — 3D renderer spike test varlıkları (RENDERER_SPIKE_PLAN.md §3)
//
// Üretim hattı: prim (ConstructionData) -> MeshFoundry FacetedMesh ->
// GltfExporter GLB — Faz 00'da doğrulanan LibreMetaverse 3.5.0 hattının aynısı
// (scripts/phase00-lmv-spike/Program.cs).
//
// Çıktılar (dokusuz geometri — plan §3 notu: doku pipeline'ı Faz 07):
//   box.glb, sphere.glb, cylinder.glb  — tek primler
//   linkset_20_obj.glb                — 20 primli linkset (konumlanmış)
//   terrain.glb                       — 10x10 yükseklik ızgarası (prim tabanlı;
//                                       MeshFoundry TerrainMesh entegrasyonu
//                                       gerçek arazi verisiyle Faz 07'de)
//   scene_stress.glb                  — ~100 karışık prim (stres sahnesi)
//
// Avatar (rig'li/animasyonlu GLB) bu üreticiyle DEĞİLDİR: GltfExporter kemik/
// animasyon export etmez; node-TRS animasyonlu avatar Python tarafında
// üretilir (scripts/phase06-animated-avatar.py).

using System;
using IoPath = System.IO.Path;
using LibreMetaverse;
using LibreMetaverse.ImportExport;
using LibreMetaverse.Rendering;

internal static class Program
{
    private static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : "spike-assets/glb";
        Directory.CreateDirectory(outDir);
        Console.WriteLine($"Faz 06 spike varlıkları -> {IoPath.GetFullPath(outDir)} (.NET {Environment.Version})");

        IRendering renderer = new MeshFoundry();

        // Tek primler
        WriteGlb(renderer, outDir, "box.glb", PrimKind.Box, translate: null, scale: null);
        WriteGlb(renderer, outDir, "sphere.glb", PrimKind.Sphere, translate: null, scale: null);
        WriteGlb(renderer, outDir, "cylinder.glb", PrimKind.Cylinder, translate: null, scale: null);

        // Linkset: 20 prim, halka üzerinde konumlanmış
        var exporter = new GltfExporter();
        for (int i = 0; i < 20; i++)
        {
            double angle = 2.0 * Math.PI * i / 20.0;
            float radius = 6f + (i % 4) * 0.7f;
            var offset = new Vector3((float)Math.Cos(angle) * radius, 0.5f + (i % 5) * 0.35f, (float)Math.Sin(angle) * radius);
            AddPrim(exporter, renderer, (PrimKind)(i % 3), offset, scale: null);
        }
        Save(exporter, outDir, "linkset_20_obj.glb");

        // Terrain: 10x10 yükseklik ızgarası (sin/cos yükseklik alanı)
        exporter = new GltfExporter();
        for (int gx = 0; gx < 10; gx++)
        {
            for (int gz = 0; gz < 10; gz++)
            {
                float h = 0.35f + 0.6f * (float)(1.1 + Math.Sin(gx * 0.7) + Math.Cos(gz * 0.9)) / 2.1f;
                var offset = new Vector3(gx * 2.0f - 9f, h * 0.5f, gz * 2.0f - 9f);
                AddPrim(exporter, renderer, PrimKind.Box, offset, new Vector3(1.9f, h, 1.9f));
            }
        }
        Save(exporter, outDir, "terrain.glb");

        // Stres sahnesi: 100 karışık prim, 3 halka + iç dağınık küme
        exporter = new GltfExporter();
        var rng = new Random(42); // deterministik
        for (int i = 0; i < 100; i++)
        {
            double angle = 2.0 * Math.PI * (i % 25) / 25.0;
            float ring = 1 + i / 25; // 4 halka
            float jitter = (float)(rng.NextDouble() - 0.5) * 2.0f;
            var offset = new Vector3(
                (float)Math.Cos(angle) * (3f * ring) + jitter,
                0.4f + (i % 7) * 0.45f,
                (float)Math.Sin(angle) * (3f * ring) + jitter);
            AddPrim(exporter, renderer, (PrimKind)(i % 3), offset, scale: null);
        }
        Save(exporter, outDir, "scene_stress.glb");

        Console.WriteLine("PASS: 6 GLB üretildi (prim -> MeshFoundry -> GltfExporter hattıyla)");
        return 0;
    }

    private enum PrimKind
    {
        Box,
        Sphere,
        Cylinder,
    }

    private static void WriteGlb(
        IRendering renderer, string outDir, string fileName, PrimKind kind,
        Vector3? translate, Vector3? scale)
    {
        var exporter = new GltfExporter();
        AddPrim(exporter, renderer, kind, translate, scale);
        Save(exporter, outDir, fileName);
    }

    private static void AddPrim(
        GltfExporter exporter, IRendering renderer, PrimKind kind,
        Vector3? translate, Vector3? scale)
    {
        var prim = MakePrim(kind);
        FacetedMesh? faceted = renderer.GenerateFacetedMesh(prim, DetailLevel.High);
        if (faceted is null)
        {
            throw new InvalidOperationException($"GenerateFacetedMesh null döndü ({kind})");
        }
        if (scale.HasValue)
        {
            ScaleMesh(faceted, scale.Value);
        }
        if (translate.HasValue)
        {
            TranslateMesh(faceted, translate.Value);
        }
        exporter.Add(faceted);
    }

    private static void Save(GltfExporter exporter, string outDir, string fileName)
    {
        byte[] glb = exporter.ToGlb();
        uint magic = BitConverter.ToUInt32(glb, 0);
        if (magic != 0x46546C67u || BitConverter.ToUInt32(glb, 4) != 2u)
        {
            throw new InvalidOperationException($"GLB başlık doğrulaması başarısız: {fileName}");
        }
        string path = IoPath.Combine(outDir, fileName);
        File.WriteAllBytes(path, glb);
        Console.WriteLine($"  {fileName}: {glb.Length} bayt, {exporter.GetHashCode():X8} exporter");
    }

    /// <summary>Faz 00 MakeBoxPrim deseninin genelleştirilmiş hâli (profile/path eğrileri tip başına).</summary>
    private static Primitive MakePrim(PrimKind kind)
    {
        var prim = new Primitive();
        var cd = new Primitive.ConstructionData
        {
            PCode = PCode.Prim,
            PathBegin = 0f,
            PathEnd = 1f,
            ProfileBegin = 0f,
            ProfileEnd = 1f,
            ProfileHollow = 0f,
            ProfileHole = HoleType.Same,
            PathRevolutions = 1f,
            PathScaleX = 1f,
            PathScaleY = 1f,
        };
        switch (kind)
        {
            case PrimKind.Box:
                cd.PathCurve = PathCurve.Line;
                cd.ProfileCurve = ProfileCurve.Square;
                break;
            case PrimKind.Sphere:
                cd.PathCurve = PathCurve.Circle;
                cd.ProfileCurve = ProfileCurve.HalfCircle;
                break;
            case PrimKind.Cylinder:
                cd.PathCurve = PathCurve.Line;
                cd.ProfileCurve = ProfileCurve.Circle;
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(kind));
        }
        prim.PrimData = cd;
        return prim;
    }

    private static void TranslateMesh(FacetedMesh mesh, Vector3 offset)
    {
        foreach (var face in mesh.Faces)
        {
            for (int i = 0; i < face.Vertices.Count; i++)
            {
                var v = face.Vertices[i];
                v.Position += offset;
                face.Vertices[i] = v;
            }
        }
    }

    private static void ScaleMesh(FacetedMesh mesh, Vector3 scale)
    {
        foreach (var face in mesh.Faces)
        {
            for (int i = 0; i < face.Vertices.Count; i++)
            {
                var v = face.Vertices[i];
                v.Position = new Vector3(v.Position.X * scale.X, v.Position.Y * scale.Y, v.Position.Z * scale.Z);
                face.Vertices[i] = v;
            }
        }
    }
}
