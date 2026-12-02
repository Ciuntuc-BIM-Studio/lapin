using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's own top as planes (docs/plan-bim-bridge.md AC6): the wall is cut under each over the stretch of it the plane covers,
/// so its top is the lowest of them there and its height where none is lower. A plane is kept in the wall's own frame, its height
/// over the wall's base v = A + B·u + C·w, u along the axis from its start, w across it (left positive), over u from U0 to U1 and w
/// from W0 to W1 (null: on past that end or face of the wall): a gable is two planes meeting at the ridge, a wall under an eave one
/// plane sloping across it, a wall stepped under two roofs a plane over each stretch, a composite wall whose skins stop each under
/// its own layer of the roof (Archicad's) a plane over each skin. It is what a file gives (Archicad's walls trimmed under
/// a roof, read from their bodies' sloped top faces), as <see cref="WallTops.TopProfileKey"/> is along the axis; optional, so a wall
/// without it is as before. The roofs' own cut (<see cref="Roofs.RoofTop"/>) goes along the axis; these cut across the thickness too.
/// </summary>
public static class WallTopPlanes
{
    public const string Key = "topPlanes";

    /// <summary>One plane: the height over the wall's base at (u along, w across).</summary>
    public sealed record Plane(double A, double B, double C, double? U0 = null, double? U1 = null, double? W0 = null, double? W1 = null)
    {
        public double At(double u, double w) => A + B * u + C * w;
    }

    public static IReadOnlyList<Plane>? Of(Entity wall)
    {
        if (wall.Attrs[Key] is not JsonArray a) return null;
        var o = new List<Plane>();
        foreach (var x in a)
            if (x is JsonArray { Count: 3 or 7 } p && Json.Number(p[0]) is { } pa && Json.Number(p[1]) is { } pb && Json.Number(p[2]) is { } pc)
                o.Add(p.Count == 3 ? new Plane(pa, pb, pc) : new Plane(pa, pb, pc, Json.Number(p[3]), Json.Number(p[4]), Json.Number(p[5]), Json.Number(p[6])));
        return o.Count > 0 ? o : null;
    }

    public static JsonArray ToJson(IEnumerable<Plane> planes)
    {
        static JsonNode? R(double? x) => x is { } v ? Math.Round(v, 9) : null;
        return new([.. planes.Select(p => (JsonNode)(p is { U0: null, U1: null, W0: null, W1: null }
            ? new JsonArray(R(p.A), R(p.B), R(p.C))
            : new JsonArray(R(p.A), R(p.B), R(p.C), R(p.U0), R(p.U1), R(p.W0), R(p.W1))))]);
    }

    /// <summary>
    /// Planes given in the world (a point, the normal out of the material, facing up) with the stretch each covers in the frame of
    /// the axis the file gave (from <paramref name="axisFrom"/> along <paramref name="axisDir"/>: along from, along to, across from,
    /// across to; null for on past the wall's end or face that way), in a wall's frame: its axis from <paramref name="start"/> along
    /// <paramref name="dir"/> (the file's, or parallel to it), its base at <paramref name="baseZ"/>. One facing down or upright is left out.
    /// </summary>
    public static List<Plane> FromWorld(IEnumerable<(Vec3 Point, Vec3 Normal, double? U0, double? U1, double? W0, double? W1)> planes,
        Vec2 axisFrom, Vec2 axisDir, Vec2 start, Vec2 dir, double baseZ)
    {
        var left = dir.Perp;
        // The file's axis frame to the wall's: the same directions (or both turned round), shifted.
        var same = Vec2.Dot(axisDir, dir) >= 0 ? 1 : -1;
        var (du, dw) = (Vec2.Dot(axisFrom - start, dir), Vec2.Dot(axisFrom - start, left));
        double? U(double? u) => u is { } x ? du + same * x : null;
        double? W(double? w) => w is { } x ? dw + same * x : null;
        var o = new List<Plane>();
        foreach (var (p, n, u0, u1, w0, w1) in planes)
        {
            if (n.Z < 0.05) continue;
            // n · (q - p) = 0 → z = p.z - (n.x (x - p.x) + n.y (y - p.y)) / n.z, with (x, y) = start + dir u + left w.
            var (gx, gy) = (-n.X / n.Z, -n.Y / n.Z);
            var a = p.Z - baseZ + gx * (start.X - p.X) + gy * (start.Y - p.Y);
            var (ua, ub) = same > 0 ? (U(u0), U(u1)) : (U(u1), U(u0));
            var (wa, wb) = same > 0 ? (W(w0), W(w1)) : (W(w1), W(w0));
            o.Add(new Plane(a, gx * dir.X + gy * dir.Y, gx * left.X + gy * left.Y, ua, ub, wa, wb));
        }
        return o;
    }

    /// <summary>
    /// What a plane takes off a wall: everything over it along its stretch (past the wall's end where it runs on, and past its faces, by
    /// <paramref name="reach"/>), up past
    /// <paramref name="top"/> (absolute). The wall's frame: its axis from <paramref name="start"/> along <paramref name="dir"/>, its base
    /// <paramref name="z"/>, its faces at <paramref name="yMin"/> and <paramref name="yMax"/> across.
    /// </summary>
    public static Solid? Above(Plane plane, Vec2 start, Vec2 dir, double length, double z, double yMin, double yMax, double top, double reach = 1)
    {
        var left = dir.Perp;
        Vec3 P(double u, double w) { var q = start + dir * u + left * w; return new Vec3(q.X, q.Y, z + plane.At(u, w)); }
        var (u0, u1) = (plane.U0 ?? -reach, plane.U1 ?? length + reach);
        var (w0, w1) = (plane.W0 ?? yMin - reach, plane.W1 ?? yMax + reach);
        if (!(u1 - u0 > 1e-6 && w1 - w0 > 1e-6)) return null;
        var ring = new List<Vec3> { P(u0, w0), P(u1, w0), P(u1, w1), P(u0, w1) };
        var lowest = ring.Min(p => p.Z);
        if (lowest > top) return null;
        return Prism.Extrude(ring, null, new Vec3(0, 0, top + 1 - lowest), "top-plane");
    }
}
