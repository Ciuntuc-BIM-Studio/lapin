using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The named parts of walls, floors and roofs (<see cref="IElementParts"/>, decision 3504), what a script refers to:
/// <list type="bullet">
/// <item>a wall's <c>axis</c> (on its core, at its base; a curved wall's along the arc), <c>exterior</c> and <c>interior</c>
/// faces (its right, where its first layers are, and its left), <c>top</c>, <c>bottom</c>, <c>start</c> and <c>end</c>;</item>
/// <item>a floor's <c>top</c>, <c>bottom</c> (its soffit), <c>outline</c> (its contour round its top) and <c>side[i]</c>, one per edge;</item>
/// <item>a pitched roof's <c>ridge</c>, <c>eave</c> (the longest; <c>ridge[i]</c>, <c>eave[i]</c> each), <c>top</c> (its largest
/// slope's upper face; <c>top[i]</c> each slope, in the solver's order) and <c>outline</c> (in plan, at its wall plates).</item>
/// </list>
/// The faces are the named faces of <see cref="ArchitectureFaces"/>, renamed; nothing is read from the body, so a part is the
/// same after the element is rebuilt. A flat roof and a vault have their outline only (their raw faces besides).
/// </summary>
public sealed class ArchitectureParts : IElementParts
{
    public bool Covers(string ifcClass) => ifcClass is IfcClass.Wall or IfcClass.Slab or IfcClass.Roof;

    public IReadOnlyList<NamedPart> PartsOf(Entity e, IModelView m, IServices services) => e.Class switch
    {
        IfcClass.Wall => Wall(e, m, services),
        IfcClass.Slab => Slab(e, m, services),
        IfcClass.Roof => Roof(e, m),
        _ => [],
    };

    static ElementFace? Face(IReadOnlyList<ElementFace> faces, string role) => faces.FirstOrDefault(f => f.Role == role);

    static List<NamedPart> Wall(Entity wall, IModelView m, IServices services)
    {
        var parts = new List<NamedPart>();
        if (Walls.Frame(wall, m) is not { } f) return parts;
        var z0 = Spatial.Base(m, wall);
        var c = PathCurve.Of(wall);
        IReadOnlyList<Vec2> axis = c.IsArc ? c.Line(0, c.Length, 0) : [f.Start, f.End];
        parts.Add(new("axis", "Axis", NamedPart.Edge, [.. axis.Select(p => p.At(z0))], Vec3.UnitZ));
        var faces = ElementFaces.Of(services, wall, m);
        foreach (var (role, name, label) in new[] { ("Face.Right", "exterior", "Exterior face"), ("Face.Left", "interior", "Interior face"), ("Top", "top", "Top") })
            if (Face(faces, role) is { } x) parts.Add(NamedPart.From(name, x, label));
        // Its bottom: the top's outline at its base, facing down.
        if (Face(faces, "Top") is { } top)
            parts.Add(new("bottom", "Bottom", NamedPart.Face, [.. top.Outline.Reverse().Select(p => p with { Z = z0 })], -Vec3.UnitZ, true));
        foreach (var (role, name, label) in new[] { ("End.Start", "start", "Start"), ("End.End", "end", "End") })
            if (Face(faces, role) is { } x) parts.Add(NamedPart.From(name, x, label));
        return parts;
    }

    static List<NamedPart> Slab(Entity slab, IModelView m, IServices services)
    {
        var faces = ElementFaces.Of(services, slab, m);
        var parts = new List<NamedPart>();
        if (Face(faces, "Top") is { } top)
        {
            parts.Add(NamedPart.From("top", top));
            parts.Add(new("outline", "Outline", NamedPart.Edge, top.Outline, Vec3.UnitZ, Closed: true));
        }
        if (Face(faces, "Soffit") is { } soffit) parts.Add(NamedPart.From("bottom", soffit, "Bottom"));
        foreach (var x in faces.Where(x => x.Role.StartsWith("Edge[", StringComparison.Ordinal)))
            parts.Add(NamedPart.From("side" + x.Role["Edge".Length..], x, $"Side {x.Role["Edge[".Length..^1]}"));
        return parts;
    }

    static List<NamedPart> Roof(Entity roof, IModelView m)
    {
        var parts = new List<NamedPart>();
        if (Roofs.Roof.Resolve(roof, m) is not { } r) return parts;
        parts.Add(new("outline", "Outline", NamedPart.Edge, [.. r.Outline.Select(p => p.At(r.PlateZ))], Vec3.UnitZ, Closed: true));
        if (r.Flat || r.Barrel || Roofs.Roof.Solve(r).Shape is not { } shape) return parts;
        // The upper face of the slopes: each plane lifted plumb by the roof's thickness, as its body is built.
        double Lift(double pitch) => r.Thickness / Math.Cos(pitch * Math.PI / 180);
        var tops = shape.Planes.Select((p, i) => new NamedPart($"top[{i}]", $"Slope {i + 1}, top", NamedPart.Face,
            [.. p.Points.Select(q => q with { Z = q.Z + Lift(p.Pitch) })], VecMath.NewellNormal(p.Points).Normalized(), true)).ToList();
        // A line's slope: the steepest plane it bounds (both its ends among the plane's corners).
        static bool Has(RoofPlane p, Vec3 q) => p.Points.Any(x => (x - q).Length < 1e-6);
        NamedPart Line(RoofLine l, string name, string label)
        {
            var pitch = shape.Planes.Where(p => Has(p, l.A) && Has(p, l.B)).Select(p => p.Pitch).DefaultIfEmpty(0).Max();
            var up = Lift(pitch);
            return new(name, label, NamedPart.Edge, [l.A with { Z = l.A.Z + up }, l.B with { Z = l.B.Z + up }], Vec3.UnitZ);
        }
        foreach (var (kind, key, label) in new[] { (LineKind.Ridge, "ridge", "Ridge"), (LineKind.Eave, "eave", "Eave") })
        {
            var lines = shape.Lines.Where(l => l.Kind == kind && l.Length > 1e-6).ToList();
            if (lines.Count == 0) continue;
            parts.Add(Line(lines.MaxBy(l => l.Length)!, key, label));
            if (lines.Count > 1) parts.AddRange(lines.Select((l, i) => Line(l, $"{key}[{i}]", $"{label} {i + 1}")));
        }
        if (tops.Count > 0) parts.Add(tops.MaxBy(t => t.Size)! with { Name = "top", Label = "Top" });
        parts.AddRange(tops);
        return parts;
    }
}
