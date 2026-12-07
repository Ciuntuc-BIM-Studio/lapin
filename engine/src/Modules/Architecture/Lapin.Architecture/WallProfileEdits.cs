using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's own top (<see cref="WallTops.TopProfileKey"/>) as a command takes it, and its live preview (forum topic 392,
/// Leo9idas; decision 1219, docs/plan-wall-profile-3d.md §3): the wall reshaped in place by grips on its top in 3D and in an
/// elevation or section. While a grip moves, <c>architecture.previewWallProfile {id, top}</c> builds the wall as that top
/// would make it, by the wall's own producer and the platform's geometry filters (its openings cut), without changing the
/// model; letting go is one <c>architecture.setWallProfile</c>, one undo step. Its bottom too (forum topic 407, decision 1562:
/// <see cref="WallBottoms.BottomProfileKey"/>), the same way.
/// </summary>
public static class WallProfileEdits
{
    /// <summary>How many floats a preview sends at most (its triangles and edges): a wall is far under it.</summary>
    const int MaxFloats = 400_000;

    public static void Register(IModuleRegistry r)
    {
        r.Query("previewWallProfile", (q, a) =>
        {
            var wall = Spatial.Require(q.Model, (string?)a["id"], IfcClass.Wall);
            if (PathCurve.Of(wall).IsArc) throw new CommandException("A curved wall keeps a flat top: its profile is for straight walls.");
            var shaped = wall.With(attrs: Apply(q.Model, wall, a));
            var parts = new JsonArray();
            var used = 0;
            if (q.Services?.Get<IGeometryProducers>()?.Geometry(shaped.Class) is { } producer && producer(shaped, q.Model, q.Services) is { } built)
            {
                var g = built;
                foreach (var f in q.Services.All<IGeometryFilter>()) g = f.Apply(shaped, g, q.Model, q.Services) ?? g;
                foreach (var p in g.Parts)
                {
                    TriMesh m;
                    try { m = p.Tessellate(); } catch (Exception) { continue; }
                    if (m.Positions.Length == 0) continue;
                    used += m.Positions.Length + m.Edges.Length;
                    if (used > MaxFloats) break;
                    parts.Add((JsonNode)new JsonObject
                    {
                        ["color"] = p.Color,
                        ["positions"] = Floats(m.Positions), ["indices"] = new JsonArray([.. m.Indices.Select(i => (JsonNode)i)]),
                        ["edges"] = Floats(m.Edges),
                    });
                }
            }
            return new JsonObject { ["id"] = wall.Id, ["parts"] = parts };
        });
    }

    /// <summary>
    /// A wall's attributes with the top and bottom a command or a preview gives (<c>{top?, bottom?}</c>; neither: flat on top again):
    /// a key given null or empty makes that side flat, a key not given keeps it. Checked as the wall takes them, the top kept 50 mm
    /// over the bottom everywhere (forum topic 407, decision 1562).
    /// </summary>
    public static JsonObject Apply(IModelView m, Entity wall, JsonObject a)
    {
        var length = (Walls.End(wall) - Walls.Start(wall)).Length;
        var attrs = wall.CloneAttrs();
        var (hasTop, hasBottom) = (a.ContainsKey("top"), a.ContainsKey("bottom"));
        if (hasTop || !hasBottom)
        {
            if (a["top"] is JsonArray top && top.Count > 0) attrs[WallTops.TopProfileKey] = WallTops.ProfileJson(Parse(top, length));
            else attrs.Remove(WallTops.TopProfileKey);
        }
        if (hasBottom)
        {
            var bottom = a["bottom"] is JsonArray b && b.Count > 0 ? ParseBottom(b, length) : null;
            // A bottom flat on the base is no bottom of its own.
            if (bottom == null || bottom.All(q => Math.Abs(q.V) < 1e-9)) attrs.Remove(WallBottoms.BottomProfileKey);
            else attrs[WallBottoms.BottomProfileKey] = WallTops.ProfileJson(bottom);
        }
        if (Read(attrs[WallBottoms.BottomProfileKey]) is { } own)
        {
            var top = Read(attrs[WallTops.TopProfileKey]) ?? [(0, Walls.HeightOf(m, wall)), (length, Walls.HeightOf(m, wall))];
            if (BodySampler.Clearance(top, own) < 0.05 - 1e-9) throw new CommandException("The wall's top stays 50 mm over its bottom at least, all along it.");
        }
        return attrs;
    }

    static List<(double U, double V)>? Read(JsonNode? n) =>
        n is JsonArray pts && pts.OfType<JsonArray>().Where(q => q.Count >= 2).Select(q => (Json.Number(q[0]) ?? 0, Json.Number(q[1]) ?? 0)).ToList() is { Count: >= 2 } o ? o : null;

    /// <summary>A bottom as <c>[[u, v], …]</c> checked as the wall takes it: u kept on the wall, in order along it, within 100 m of its base.</summary>
    public static List<(double U, double V)> ParseBottom(JsonArray bottom, double length)
    {
        var pts = new List<(double U, double V)>();
        foreach (var q in bottom)
        {
            if (q is not JsonArray { Count: >= 2 } pa || Json.Number(pa[0]) is not { } u || Json.Number(pa[1]) is not { } v) throw new CommandException("A profile is a list of [u, v] points.");
            pts.Add((Math.Clamp(u, 0, length), v));
        }
        if (pts.Count < 2) throw new CommandException("A profile needs two points at least.");
        for (var i = 1; i < pts.Count; i++) if (pts[i].U < pts[i - 1].U - 1e-9) throw new CommandException("A profile runs from the wall's start to its end: its points in order along it.");
        if (pts.Any(q => Math.Abs(q.V) > 100)) throw new CommandException("A bottom stays within 100 m of the wall's base.");
        return pts;
    }

    /// <summary>
    /// A top as <c>[[u, v], …]</c> (u from the wall's start, v over its base) checked as the wall takes it: u kept on the wall,
    /// in order along it, 50 mm over the base at least, under 100 m.
    /// </summary>
    public static List<(double U, double V)> Parse(JsonArray top, double length)
    {
        var pts = new List<(double U, double V)>();
        foreach (var q in top)
        {
            if (q is not JsonArray { Count: >= 2 } pa || Json.Number(pa[0]) is not { } u || Json.Number(pa[1]) is not { } v) throw new CommandException("A profile is a list of [u, v] points.");
            pts.Add((Math.Clamp(u, 0, length), v));
        }
        if (pts.Count < 2) throw new CommandException("A profile needs two points at least.");
        for (var i = 1; i < pts.Count; i++) if (pts[i].U < pts[i - 1].U - 1e-9) throw new CommandException("A profile runs from the wall's start to its end: its points in order along it.");
        if (pts.Any(q => q.V < 0.05)) throw new CommandException("A profile stays 50 mm over the wall's base at least.");
        if (pts.Any(q => q.V > 100)) throw new CommandException("A profile stays under 100 m.");
        return pts;
    }

    static JsonArray Floats(float[] v) => new([.. v.Select(x => (JsonNode)Math.Round(x, 4))]);
}
