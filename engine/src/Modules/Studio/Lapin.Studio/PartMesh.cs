using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A fixed body of a part (docs/plan-unified-modelling.md §4.6, stage U7): <c>{name, op: "mesh", mesh: {parts}}</c>, the triangles of
/// a Studio solid that has no recipe a part can redo (a mesh, a sweep along another element's edges, a loft between views, a solid
/// sketched on a sloping plane) kept as they are, in the part's frame (metres), in <see cref="StoredBodies"/>' format. It joins,
/// cuts and intersects as any body (<c>mode</c>, <c>of</c>) and takes the part's steps; no parameter moves it.
/// </summary>
public static class PartMesh
{
    public const string Op = "mesh";
    public const string Key = "mesh";

    public static bool Is(JsonObject b) => (string?)b["op"] == Op;

    /// <summary>A body's triangles in the format a part keeps them in (metres, the part's frame).</summary>
    public static JsonObject Write(Solid s, string name) =>
        StoredBodies.Write([(name, "#b9b2a6", (IReadOnlyList<Vec3>)s.Vertices.Select(v => new Vec3(Math.Round(v.X, 9), Math.Round(v.Y, 9), Math.Round(v.Z, 9))).ToList(), (IReadOnlyList<(int, int, int)>)Measure.Triangles(s).ToList())]);

    static readonly ConditionalWeakTable<JsonObject, Solid> Read = [];

    /// <summary>The body a fixed body keeps, read once per stored node; throws when it reads no closed body.</summary>
    public static Solid Build(JsonObject b, string name)
    {
        if (b[Key] is not JsonObject mesh) throw new CommandException($"{name}: its triangles are missing.");
        if (Read.TryGetValue(mesh, out var known)) return known;
        var verts = new List<Vec3>();
        var tris = new List<(int, int, int)>();
        foreach (var p in (mesh["parts"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var (v, t) = StoredBodies.ReadPart(p);
            var off = verts.Count;
            for (var k = 0; k + 2 < v.Length; k += 3) verts.Add(new Vec3(v[k], v[k + 1], v[k + 2]));
            for (var k = 0; k + 2 < t.Length; k += 3) tris.Add((t[k] + off, t[k + 1] + off, t[k + 2] + off));
        }
        Solid? s = null;
        if (tris.Count > 0)
            try { s = SolidFromMesh.Build(verts, tris, "part"); } catch (InvalidOperationException) { s = null; }
        if (s == null || s.Faces.Length == 0) throw new CommandException($"{name}: its triangles make no body.");
        Read.AddOrUpdate(mesh, s);
        return s;
    }

    /// <summary>A fixed body checked: its triangles read.</summary>
    public static void Check(JsonObject b, string name) => Build(b, name);
}
