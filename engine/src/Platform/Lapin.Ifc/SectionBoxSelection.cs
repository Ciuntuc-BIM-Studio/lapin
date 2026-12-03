using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// What of the model a section box holds, for the exports that exchange the model (IFC, STEP; in-app report #222,
/// decision 1059): an element goes when any of its body is inside the box (a face of it crosses the box, a corner of it
/// is inside, or the box lies wholly inside it), whole and as it is, so it keeps its type, layers, axis, quantities and
/// GlobalId; one wholly outside is left out. The 3D exports cut at the box instead (<c>project.exportMesh</c> with the
/// box's planes): a mesh carries no intent to break.
/// </summary>
public static class SectionBoxSelection
{
    const double Eps = 1e-7;

    /// <summary>The elements (as <see cref="ModelSurvey.IsElement"/> counts them) none of whose body is inside the box.</summary>
    public static HashSet<string> Outside(Session s, View3dDrawings.Box box)
    {
        var o = new HashSet<string>();
        foreach (var e in s.Model.Entities)
        {
            if (!ModelSurvey.IsElement(s, e)) continue;
            ElementGeometry? geo;
            try { geo = s.Geometry(e.Id); }
            catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { geo = null; }
            if (geo == null || !geo.Parts.Any(p => Touches(p.Solid, box))) o.Add(e.Id);
        }
        return o;
    }

    /// <summary>Whether any of a solid is inside the box (its corners in the box's own axes).</summary>
    public static bool Touches(Solid solid, View3dDrawings.Box box)
    {
        if (solid.Vertices.Length == 0) return false;
        var v = solid.Vertices.Select(box.ToBox).ToArray();
        var (min, max) = (box.Min, box.Max);
        double x0 = v.Min(p => p.X), y0 = v.Min(p => p.Y), z0 = v.Min(p => p.Z), x1 = v.Max(p => p.X), y1 = v.Max(p => p.Y), z1 = v.Max(p => p.Z);
        // Touching the box from outside is not being in it.
        if (x1 <= min.X + Eps || y1 <= min.Y + Eps || z1 <= min.Z + Eps || x0 >= max.X - Eps || y0 >= max.Y - Eps || z0 >= max.Z - Eps) return false;
        if (v.Any(p => Inside(p, min, max))) return true;
        var triangles = Measure.Triangles(solid).ToList();
        // A face across the box: what is left of a triangle clipped to it.
        foreach (var (a, b, c) in triangles)
            if (Area(Clip([v[a], v[b], v[c]], min, max)) > 1e-12) return true;
        // No face in it: the box is wholly inside the solid, or wholly out of it (a ray from its middle crosses the faces an odd number of times when inside).
        var mid = (min + max) * 0.5;
        var crossings = 0;
        foreach (var (a, b, c) in triangles)
            if (RayCrosses(mid, v[a], v[b], v[c])) crossings++;
        return crossings % 2 == 1;
    }

    static bool Inside(Vec3 p, Vec3 min, Vec3 max) =>
        p.X > min.X + Eps && p.X < max.X - Eps && p.Y > min.Y + Eps && p.Y < max.Y - Eps && p.Z > min.Z + Eps && p.Z < max.Z - Eps;

    static double Area(List<Vec3> poly)
    {
        if (poly.Count < 3) return 0;
        var n = new Vec3(0, 0, 0);
        for (var i = 1; i + 1 < poly.Count; i++) n += Vec3.Cross(poly[i] - poly[0], poly[i + 1] - poly[0]);
        return n.Length / 2;
    }

    /// <summary>A polygon clipped to the box, one face's plane at a time (Sutherland–Hodgman).</summary>
    static List<Vec3> Clip(List<Vec3> poly, Vec3 min, Vec3 max)
    {
        for (var k = 0; k < 6 && poly.Count > 0; k++)
        {
            var axis = k / 2;
            var keepAbove = k % 2 == 0;
            // The box shrunk by a hair: a face lying on the box's face is not inside it.
            var bound = keepAbove ? Comp(min, axis) + Eps : Comp(max, axis) - Eps;
            double D(Vec3 p) => keepAbove ? Comp(p, axis) - bound : bound - Comp(p, axis);
            var next = new List<Vec3>(poly.Count + 2);
            for (var i = 0; i < poly.Count; i++)
            {
                var (p, q) = (poly[i], poly[(i + 1) % poly.Count]);
                var (dp, dq) = (D(p), D(q));
                if (dp >= 0) next.Add(p);
                if ((dp >= 0) != (dq >= 0)) next.Add(p + (q - p) * (dp / (dp - dq)));
            }
            poly = next;
        }
        return poly;
    }

    static double Comp(Vec3 p, int axis) => axis switch { 0 => p.X, 1 => p.Y, _ => p.Z };

    /// <summary>Whether the ray from <paramref name="o"/> along a slightly skewed +X crosses the triangle (Möller–Trumbore).</summary>
    static bool RayCrosses(Vec3 o, Vec3 a, Vec3 b, Vec3 c)
    {
        // Skewed off the axes, so it does not run along an edge of a box-shaped body.
        var d = new Vec3(1, 0.000123457, 0.000234567);
        var (e1, e2) = (b - a, c - a);
        var h = Vec3.Cross(d, e2);
        var det = Vec3.Dot(e1, h);
        if (Math.Abs(det) < 1e-14) return false;
        var f = 1 / det;
        var s = o - a;
        var u = f * Vec3.Dot(s, h);
        if (u < 0 || u > 1) return false;
        var q = Vec3.Cross(s, e1);
        var w = f * Vec3.Dot(d, q);
        if (w < 0 || u + w > 1) return false;
        return f * Vec3.Dot(e2, q) > 0;
    }
}
