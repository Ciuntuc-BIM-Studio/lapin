using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Daylight;

/// <summary>
/// What a daylight run's rays meet: the model's bodies as triangles in two kinds of tree (<see cref="TriangleTree"/>, median split,
/// Möller–Trumbore rays), the opaque ones in one and the glass in one per visible transmittance, so a ray that crosses glass knows
/// how much light it lets through. Glass is a part whose material looks see-through (its transparency or transmission, by name
/// when it sets none) or a part named glass. Built from <see cref="IQueryContext.Geometry"/>: a part that came as a mesh is taken as
/// its triangles, never made a solid.
/// </summary>
public sealed class RayScene
{
    /// <summary>Classes that are no bodies light meets: spaces, voids, annotations, grids, the spatial structure, people and cars.</summary>
    static readonly HashSet<string> NotBodies = [IfcClass.Space, IfcClass.OpeningElement, IfcClass.Annotation, "IfcGrid", "IfcVirtualElement", IfcClass.BuildingStorey, IfcClass.Site, IfcClass.Building, IfcClass.Project, "LapinEntourage"];

    public sealed record Glass(Vec3 Centre, Vec3 Normal, double Area, double Vlt);

    public TriangleTree Opaque { get; }
    public IReadOnlyList<(TriangleTree Tree, double Vlt)> GlassTrees { get; }
    /// <summary>Every glass triangle, for the rooms' glazed areas.</summary>
    public IReadOnlyList<Glass> GlassFaces { get; }
    /// <summary>The triangles of the elements asked for by id (their faces get grids), glass and opaque together.</summary>
    public IReadOnlyDictionary<string, List<Tri>> Picked { get; }
    public int Triangles { get; }

    RayScene(TriangleTree opaque, List<(TriangleTree, double)> glass, List<Glass> faces, Dictionary<string, List<Tri>> picked, int count)
    {
        Opaque = opaque; GlassTrees = glass; GlassFaces = faces; Picked = picked; Triangles = count;
    }

    /// <summary>Whether an entity is a body light meets.</summary>
    public static bool IsBody(IQueryContext q, Entity e)
    {
        if (NotBodies.Contains(e.Class) || e.Class == DaylightStudies.Class) return false;
        if (!Superseded.Counts(q.Model, e)) return false;
        var kind = q.Describe(e.Class)?.Kind;
        if (kind != null) return kind == "element";
        return e.Class.StartsWith("Ifc", StringComparison.Ordinal) && !e.Class.EndsWith("Type", StringComparison.Ordinal);
    }

    /// <summary>A material's visible light transmittance: its own <c>vlt</c>, else from its look (see <see cref="Lapin.Platform.MaterialLook.VisibleTransmittance"/>).</summary>
    public static double VltOf(Entity? material) => MaterialLook.VisibleTransmittance(material) ?? DaylightMath.GlassVlt;

    public static RayScene Build(IQueryContext q, IReadOnlyCollection<string> picked, CancellationToken stop = default)
    {
        var m = q.Model;
        var opaque = new List<Tri>();
        var glass = new Dictionary<double, List<Tri>>();
        var faces = new List<Glass>();
        var mine = picked.ToDictionary(x => x, _ => new List<Tri>());
        var n = 0;
        foreach (var e in m.Entities)
        {
            if ((++n & 63) == 0) stop.ThrowIfCancellationRequested();
            if (!IsBody(q, e)) continue;
            ElementGeometry? g;
            try { g = q.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { continue; }
            if (g == null) continue;
            mine.TryGetValue(e.Id, out var into);
            foreach (var p in g.Parts)
            {
                var material = p.Material != null ? m.Get(p.Material) : null;
                var see = IsGlass(p, material);
                var vlt = see ? Math.Round(VltOf(material), 3) : 0;
                var list = see ? glass.TryGetValue(vlt, out var l) ? l : glass[vlt] = [] : opaque;
                foreach (var t in TrianglesOf(p))
                {
                    if (t.IsDegenerate) continue;
                    list.Add(t);
                    into?.Add(t);
                    if (see) faces.Add(new Glass((t.A + t.B + t.C) * (1.0 / 3), t.Normal, Vec3.Cross(t.B - t.A, t.C - t.A).Length / 2, vlt));
                }
            }
        }
        return new RayScene(new TriangleTree(opaque), glass.Select(kv => (new TriangleTree(kv.Value), kv.Key)).ToList(), faces, mine, opaque.Count + glass.Values.Sum(l => l.Count));
    }

    /// <summary>Whether a part is glass: its material see-through (its own values, else what its name says), or, with none, a part named glass.</summary>
    static bool IsGlass(GeometryPart p, Entity? material)
    {
        if (material != null)
        {
            var look = MaterialLook.Of(material);
            return look.Transmission > 0 || look.Transparency > 0;
        }
        return (p.Key ?? "").Contains("glass", StringComparison.OrdinalIgnoreCase) || (p.Name ?? "").Contains("glass", StringComparison.OrdinalIgnoreCase);
    }

    static IEnumerable<Tri> TrianglesOf(GeometryPart p)
    {
        if (p.Mesh is { } mesh)
        {
            Vec3 V(int k) => new(mesh.Xyz[3 * k], mesh.Xyz[3 * k + 1], mesh.Xyz[3 * k + 2]);
            for (var i = 0; i + 2 < mesh.Tris.Length; i += 3) yield return Tri.Make(V(mesh.Tris[i]), V(mesh.Tris[i + 1]), V(mesh.Tris[i + 2]));
            yield break;
        }
        if (p.Solid.Faces.Length == 0) yield break;
        var t = Tessellator.Tessellate(p.Solid);
        Vec3 P(int k) => new(t.Positions[3 * k], t.Positions[3 * k + 1], t.Positions[3 * k + 2]);
        for (var i = 0; i + 2 < t.Indices.Length; i += 3) yield return Tri.Make(P(t.Indices[i]), P(t.Indices[i + 1]), P(t.Indices[i + 2]));
    }

    /// <summary>The share of light a ray keeps crossing glass before <paramref name="end"/>: each kind of glass it crosses counts once.</summary>
    public double Transmittance(Vec3 origin, Vec3 direction, double end)
    {
        var t = 1.0;
        foreach (var (tree, vlt) in GlassTrees)
            if (tree.Blocked(origin, direction, end)) t *= vlt;
        return t;
    }

    /// <summary>Whether glass stands in the way within <paramref name="end"/>.</summary>
    public bool GlassBetween(Vec3 origin, Vec3 direction, double end)
    {
        foreach (var (tree, _) in GlassTrees)
            if (tree.Blocked(origin, direction, end)) return true;
        return false;
    }
}
