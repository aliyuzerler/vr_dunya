using LibreMetaverse;

namespace OpenSimGateway.OpenSimAdapter;

/// <summary>
/// OpenSim prim şekli → renderer-eşlenebilir alt küme eşlemesi (prompts/07 Görev 4).
///
/// Kombinasyonlar Faz 06 spike üreticisiyle birebir aynıdır
/// (scripts/phase06-spike-assets/Program.cs MakePrim): aynı prim verisi
/// MeshFoundry'de ve renderer'da aynı geometriyi üretir.
/// Eşleşmeyen her şey null döner → istemci fallback geometri + debug label
/// kullanır (Görev 6); unknown veri asla çökertmez (AGENTS.md §5).
/// </summary>
public static class PrimShapeMapper
{
    /// <summary>Renderer'a söylenebilen şekil adları (sözleşme enum'uyla aynı).</summary>
    public const string Box = "Box";
    public const string Sphere = "Sphere";
    public const string Cylinder = "Cylinder";
    public const string Sculpt = "Sculpt";

    /// <summary>
    /// PrimData profile/path eğri kombinasyonundan şekil adı. Eşlenemezse null.
    /// </summary>
    public static string? Map(Primitive.ConstructionData primData)
    {
        var profile = primData.ProfileCurve;
        var path = primData.PathCurve;

        if (profile == ProfileCurve.Square && path == PathCurve.Line)
        {
            return Box;
        }
        if (profile == ProfileCurve.HalfCircle && path == PathCurve.Circle)
        {
            return Sphere;
        }
        if (profile == ProfileCurve.Circle && path == PathCurve.Line)
        {
            return Cylinder;
        }
        return null;
    }
}
