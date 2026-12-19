using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Remaining LOD display rules (docs/todo.md):
/// - Steel members drawn as single-line 3D axis in coarse LOD (100/200) vs full 3D solid in medium/fine LOD (300/400).
/// - Site symbols resolved by LOD vs drawing scale (schematic at coarse/small scale, detailed at fine/large scale).
/// </summary>
public static class LodRules
{
    public static string Steel3dMode(int lod) => lod <= 200 ? "line" : "solid";

    public static string SiteSymbolMode(int lod, double scale, bool byLod = true)
    {
        if (byLod) return lod <= 200 ? "schematic" : lod >= 350 ? "detailed" : "standard";
        return scale >= 200 ? "schematic" : scale <= 50 ? "detailed" : "standard";
    }

    public static void Register(IModuleRegistry r)
    {
        r.Query("view.lodDisplay", (_, a) =>
        {
            var lod = (int)(Json.Number(a["lod"]) ?? 300);
            var scale = Json.Number(a["scale"]) ?? 100.0;
            var byLod = a["siteSymbolsByLod"] is not JsonValue bv || !bv.TryGetValue<bool>(out var b) || b;
            return new JsonObject
            {
                ["lod"] = lod,
                ["scale"] = scale,
                ["steel3d"] = Steel3dMode(lod),
                ["siteSymbols"] = SiteSymbolMode(lod, scale, byLod),
            };
        });
    }
}
