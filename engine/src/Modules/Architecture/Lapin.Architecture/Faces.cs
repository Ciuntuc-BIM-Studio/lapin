using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The named faces of floors and walls (<see cref="IElementFaces"/>): a floor's
/// soffit, top and edges (one per side of its outline, in its order); a wall's
/// left and right faces (seen along its axis, its openings as holes; a curved
/// wall's as curves along the arc at its base), its top, its ends, and the
/// faces of its cast zones (ring beams, concrete bands: Zone[key].Left/Right).
/// </summary>
public sealed class ArchitectureFaces : IElementFaces
{
    public bool Covers(string ifcClass) => ifcClass is IfcClass.Slab or IfcClass.Wall;

    public IReadOnlyList<ElementFace> FacesOf(Entity e, IModelView m) => FacesOf(e, m, null);

    /// <summary>With the services, a wall's sides follow every body it is attached to (<see cref="WallTops"/>), as its own body does; without, Lapin's roofs only.</summary>
    public IReadOnlyList<ElementFace> FacesOf(Entity e, IModelView m, IServices? services) => e.Class switch
    {
        IfcClass.Slab => Slab(e, m),
        IfcClass.Wall => Wall(e, m, services),
        _ => [],
    };

    static List<ElementFace> Slab(Entity slab, IModelView m)
    {
        var contour = Slabs.Contour(slab);
        if (contour.Count < 3) return [];
        var ccw = Polygon2.EnsureCcw(contour);
        var top = Slabs.Top(m, slab);
        var section = Slabs.Section(m, slab);
        var bottom = top + section.Min(b => b.From);
        top += section.Max(b => b.To);
        var holes = Slabs.Holes(m, slab.Id).Select(h => h.Contour).ToList();
        var faces = new List<ElementFace>
        {
            ElementFaces.Level("Soffit", "Soffit", ccw, bottom, true, holes),
            ElementFaces.Level("Top", "Top", ccw, top, false, holes),
        };
        // Each chord of a curved edge is a face of its own (Edge[i], stable), named after the edge it lies on (forum topic 370).
        var on = Slabs.BuiltEdges(slab);
        for (var i = 0; i < ccw.Count; i++)
        {
            var (a, b) = (ccw[i], ccw[(i + 1) % ccw.Count]);
            if ((b - a).Length < 1e-6) continue;
            var label = on.Length == ccw.Count ? $"Edge {on[i].Corner + 1}" : $"Edge {i + 1}";
            faces.Add(ElementFaces.Upright($"Edge[{i}]", label, a, b, bottom, top, -(b - a).Normalized().Perp));
        }
        return faces;
    }

    static List<ElementFace> Wall(Entity wall, IModelView m, IServices? services)
    {
        if (Walls.Frame(wall, m) is not { } f) return [];
        var z0 = Spatial.Base(m, wall);
        var z1 = z0 + Walls.HeightOf(m, wall);
        if (PathCurve.Of(wall) is { IsArc: true } c)
        {
            // A curved wall: its faces as curves along the arc at its base, its top a band.
            var mid = c.TangentAt(c.Length / 2).Perp;
            return
            [
                ElementFaces.Along("Face.Left", "Left face", c.Line(0, c.Length, f.YMax), z0, new Vec3(mid.X, mid.Y, 0)),
                ElementFaces.Along("Face.Right", "Right face", c.Line(0, c.Length, f.YMin), z0, new Vec3(-mid.X, -mid.Y, 0)),
                ElementFaces.Level("Top", "Top", c.Band(_ => 0, _ => c.Length, f.YMin, f.YMax), z1, false),
            ];
        }
        var dir = (f.End - f.Start).Normalized();
        var left = dir.Perp;
        var length = (f.End - f.Start).Length;
        var roofTop = WallTops.Profile(wall, new RoofTop.WallAxis(f.Start, dir, length, z0, z1 - z0, f.YMax - f.YMin), m, services);
        // A wall whose thickness varies along its length (WallWedge): each side moves across by its slope per metre along, so its
        // faces are the slanted planes it is built with (forum topic 370, decision 2170); k = 0 on every other wall.
        Vec2 P(Vec2 at, double x, double y, double k) => at + left * (y + k * x);
        Vec2 Outward(double k, int side) => k == 0 ? left * side : (dir + left * k).Perp.Normalized() * side;
        // The openings through it, as holes in both faces.
        // On the face in front of a monoblock box the wall covers (decision 1624), the hole stops under the box.
        var placed = Openings.PlacedOn(m, wall.Id);
        List<(Vec2 A, double XA, Vec2 B, double XB, double Z0, double Z1)> HolesOn(bool onMax) => [.. placed.Select(o => (A: f.Start + dir * (o.Along - o.Width / 2), XA: o.Along - o.Width / 2,
            B: f.Start + dir * (o.Along + o.Width / 2), XB: o.Along + o.Width / 2, Z0: z0 + o.Sill, Z1: z0 + (o.Cover is { } c && c.OnMax == onMax ? o.ThroughTop : o.Sill + o.Height)))];
        ElementFace Face(string role, string label, double y, double k, Vec2 outward)
        {
            var holes = HolesOn(y >= f.YMax - 1e-9);
            if (roofTop is { Count: >= 2 })
            {
                var n = new Vec3(outward.X, outward.Y, 0).Normalized();
                var ccw = Vec3.Dot(Vec3.Cross(new Vec3(dir.X, dir.Y, 0), Vec3.UnitZ), n) > 0;
                var pts = new List<Vec3>(roofTop.Count + 2);
                if (ccw)
                {
                    pts.Add(P(f.Start, 0, y, k).At(z0));
                    pts.Add(P(f.End, length, y, k).At(z0));
                    for (var i = roofTop.Count - 1; i >= 0; i--) pts.Add(P(f.Start + dir * roofTop[i].U, roofTop[i].U, y, k).At(z0 + roofTop[i].V));
                }
                else
                {
                    pts.Add(P(f.End, length, y, k).At(z0));
                    pts.Add(P(f.Start, 0, y, k).At(z0));
                    for (var i = 0; i < roofTop.Count; i++) pts.Add(P(f.Start + dir * roofTop[i].U, roofTop[i].U, y, k).At(z0 + roofTop[i].V));
                }
                var h = holes.Count == 0 ? null : holes.Select(o => (IReadOnlyList<Vec3>)[P(o.A, o.XA, y, k).At(o.Z0), P(o.B, o.XB, y, k).At(o.Z0), P(o.B, o.XB, y, k).At(o.Z1), P(o.A, o.XA, y, k).At(o.Z1)]).ToList();
                return new(role, label, pts, n, h);
            }
            var face = ElementFaces.Upright(role, label, P(f.Start, 0, y, k), P(f.End, length, y, k), z0, z1, outward);
            return holes.Count == 0 ? face : face with { Holes = holes.Select(h => (IReadOnlyList<Vec3>)[P(h.A, h.XA, y, k).At(h.Z0), P(h.B, h.XB, y, k).At(h.Z0), P(h.B, h.XB, y, k).At(h.Z1), P(h.A, h.XA, y, k).At(h.Z1)]).ToList() };
        }
        var (kMin, kMax) = (f.KMin, f.KMax);
        var faces = new List<ElementFace>
        {
            Face("Face.Left", "Left face", f.YMax, kMax, Outward(kMax, 1)),
            Face("Face.Right", "Right face", f.YMin, kMin, Outward(kMin, -1)),
            ElementFaces.Level("Top", "Top", [P(f.Start, 0, f.YMin, kMin), P(f.End, length, f.YMin, kMin), P(f.End, length, f.YMax, kMax), P(f.Start, 0, f.YMax, kMax)], z1, false),
            ElementFaces.Upright("End.Start", "Start", P(f.Start, 0, f.YMin, kMin), P(f.Start, 0, f.YMax, kMax), z0, z1, -dir),
            ElementFaces.Upright("End.End", "End", P(f.End, length, f.YMin, kMin), P(f.End, length, f.YMax, kMax), z0, z1, dir),
        };
        // The cast zones of a layered wall (ring beams, concrete bands): their faces, each side.
        if (Walls.TypeOf(m, wall.Id) is { } type)
            foreach (var band in WallZones.Bands(WallZones.Of(type), z1 - z0).Where(b => b.Zone.Role is "ringBeam" or "concrete"))
            {
                faces.Add(ElementFaces.Upright($"Zone[{band.Zone.Key}].Left", $"{band.Zone.Name}, left", P(f.Start, 0, f.YMax, kMax), P(f.End, length, f.YMax, kMax), z0 + band.Z0, z0 + band.Z1, Outward(kMax, 1)));
                faces.Add(ElementFaces.Upright($"Zone[{band.Zone.Key}].Right", $"{band.Zone.Name}, right", P(f.Start, 0, f.YMin, kMin), P(f.End, length, f.YMin, kMin), z0 + band.Z0, z0 + band.Z1, Outward(kMin, -1)));
            }
        return faces;
    }
}
