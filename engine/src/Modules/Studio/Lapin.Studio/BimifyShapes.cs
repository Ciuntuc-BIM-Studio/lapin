using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Studio;

/// <summary>
/// What a free solid's shape says it is (docs/plan-bimify.md, decision 1193), read from its faces alone: the smallest box that
/// holds it, turned as its own faces lie (its thinnest way across along one of its larger faces' normals, the other two the
/// smallest rectangle holding it across that), and how much of that box it fills.
/// <list type="bullet">
/// <item>A <b>plate</b> (thin both ways across its two larger sides: at most half the lesser of them): standing (its thin way level)
/// a wall, lying (its thin way upright) a slab, leaning between a roof.</item>
/// <item>A <b>bar</b> (its long way at least twice either other): upright a column, level a beam, leaning a member (a brace, a rafter).</item>
/// <item>Anything else a <b>block</b>: a proxy, the shape saying nothing.</item>
/// </list>
/// The confidence is how well it is so: the box filled (an L-shaped wall fills less of its box), times how clearly it is thin or long
/// (four times thinner or longer counts whole), times how square it stands (a hair out of level or plumb a little less).
/// </summary>
public static class BimifyShapes
{
    /// <summary>What the shape is: <see cref="Plate"/>, <see cref="Bar"/> or <see cref="Block"/>, and how it stands.</summary>
    public const string Plate = "plate", Bar = "bar", Block = "block";

    /// <summary>
    /// The box a solid fits: its thin way (a unit vector) and thickness, its two other ways and lengths, the solid's volume and the
    /// share of the box it fills (1 for a box).
    /// </summary>
    public sealed record Box(Vec3 Thin, double Thickness, Vec3 U, double LengthU, Vec3 W, double LengthW, double Volume, double Fill)
    {
        /// <summary>The box's three ways with their lengths, the longest first.</summary>
        public (Vec3 Axis, double Length)[] Ways => [.. new[] { (Thin, Thickness), (U, LengthU), (W, LengthW) }.OrderByDescending(x => x.Item2)];
    }

    /// <summary>
    /// A suggested class: the IFC class, its predefined type (none here), the confidence (0 to 1), the shape it read
    /// (<see cref="Plate"/>, <see cref="Bar"/>, <see cref="Block"/>) and how it stands (<c>standing</c>, <c>lying</c>, <c>leaning</c>,
    /// <c>upright</c>, <c>level</c>), and the box it was read from.
    /// </summary>
    public sealed record Suggestion(string Class, string? Predefined, double Confidence, string Shape, string Stands, Box? Box);

    /// <summary>Within this of plumb or level (degrees) a plate or a bar stands square; between, it leans.</summary>
    public const double SquareDegrees = 2;

    /// <summary>The box of the solids taken together (null when they hold no face of any size).</summary>
    public static Box? Fit(IReadOnlyList<Solid> solids)
    {
        var vertices = solids.SelectMany(s => s.Vertices).ToList();
        if (vertices.Count < 4) return null;
        // The faces' normals, area weighted, a normal and its opposite one way; grouped within 2°.
        var ways = new List<(Vec3 Dir, double Area)>();
        var cos = Math.Cos(2 * Math.PI / 180);
        foreach (var s in solids)
            foreach (var (a, b, c) in Measure.Triangles(s))
            {
                var n = Vec3.Cross(s.Vertices[b] - s.Vertices[a], s.Vertices[c] - s.Vertices[a]);
                var area = n.Length / 2;
                if (area < 1e-12) continue;
                n = Canonical(n.Normalized());
                var k = ways.FindIndex(w => Vec3.Dot(w.Dir, n) > cos);
                if (k < 0) ways.Add((n, area)); else ways[k] = (ways[k].Dir, ways[k].Area + area);
            }
        if (ways.Count == 0) return null;
        // The thin way: of the larger faces' normals, the one the solid is least deep along.
        (Vec3 Dir, double Depth) thin = (default, double.MaxValue);
        foreach (var (dir, _) in ways.OrderByDescending(w => w.Area).Take(8))
        {
            var depth = Extent(vertices, dir);
            if (depth < thin.Depth - 1e-9) thin = (dir, depth);
        }
        // Across it: the smallest rectangle holding the solid's points seen along it.
        var e1 = Vec3.Cross(thin.Dir, Math.Abs(thin.Dir.Z) < 0.9 ? new Vec3(0, 0, 1) : new Vec3(1, 0, 0)).Normalized();
        var e2 = Vec3.Cross(thin.Dir, e1).Normalized();
        var hull = Polygon2.ConvexHull(vertices.Select(p => new Vec2(Vec3.Dot(p, e1), Vec3.Dot(p, e2))));
        if (hull.Length < 3) return null;
        (double Area, Vec2 Dir, double A, double B) best = (double.MaxValue, default, 0, 0);
        for (var i = 0; i < hull.Length; i++)
        {
            var edge = hull[(i + 1) % hull.Length] - hull[i];
            if (edge.Length < 1e-12) continue;
            var d = edge.Normalized();
            var n = d.Perp;
            double a0 = double.MaxValue, a1 = double.MinValue, b0 = double.MaxValue, b1 = double.MinValue;
            foreach (var p in hull)
            {
                var x = Vec2.Dot(p, d); var y = Vec2.Dot(p, n);
                a0 = Math.Min(a0, x); a1 = Math.Max(a1, x); b0 = Math.Min(b0, y); b1 = Math.Max(b1, y);
            }
            var area = (a1 - a0) * (b1 - b0);
            if (area < best.Area - 1e-12) best = (area, d, a1 - a0, b1 - b0);
        }
        if (best.Area == double.MaxValue) return null;
        var u = (e1 * best.Dir.X + e2 * best.Dir.Y).Normalized();
        var w = Vec3.Cross(thin.Dir, u).Normalized();
        var volume = solids.Sum(Measure.Volume);
        var boxVolume = thin.Depth * best.A * best.B;
        var fill = boxVolume > 1e-12 ? Math.Clamp(volume / boxVolume, 0, 1) : 0;
        return new Box(thin.Dir, thin.Depth, u, best.A, w, best.B, volume, fill);
    }

    /// <summary>What the solids are, by their box (<see cref="Fit"/>); a proxy with no confidence when they have none.</summary>
    public static Suggestion Suggest(IReadOnlyList<Solid> solids)
    {
        if (Fit(solids) is not { } box || box.Volume < 1e-9) return new(IfcClass.BuildingElementProxy, null, 0, Block, "", null);
        var ways = box.Ways;
        var (sin, cos) = (Math.Sin(SquareDegrees * Math.PI / 180), Math.Cos(SquareDegrees * Math.PI / 180));
        // How square a way stands: 1 within a hair of plumb or level, less as it leans off.
        static double Square(double z) => Math.Abs(z) > 0.9999 || Math.Abs(z) < 0.0001 ? 1 : 0.9;
        var across = Math.Min(box.LengthU, box.LengthW);
        if (box.Thickness <= 0.5 * across)
        {
            var clarity = Math.Min(1, across / box.Thickness / 4);
            var z = Math.Abs(box.Thin.Z);
            var (cls, stands) = z >= cos ? (IfcClass.Slab, "lying") : z <= sin ? (IfcClass.Wall, "standing") : (IfcClass.Roof, "leaning");
            var sq = stands == "leaning" ? 1 : Square(box.Thin.Z);
            return new(cls, null, Round(box.Fill * clarity * sq), Plate, stands, box);
        }
        if (ways[0].Length >= 2 * ways[1].Length)
        {
            var clarity = Math.Min(1, ways[0].Length / ways[1].Length / 4);
            var z = Math.Abs(ways[0].Axis.Z);
            var (cls, stands) = z >= cos ? (IfcClass.Column, "upright") : z <= sin ? (IfcClass.Beam, "level") : ("IfcMember", "leaning");
            var sq = stands == "leaning" ? 1 : Square(ways[0].Axis.Z);
            return new(cls, null, Round(box.Fill * clarity * sq), Bar, stands, box);
        }
        return new(IfcClass.BuildingElementProxy, null, Round(0.3 * box.Fill), Block, "", box);
    }

    static double Round(double v) => Math.Round(Math.Clamp(v, 0, 1), 2);

    /// <summary>A direction and its opposite as one: z up, else y, else x positive.</summary>
    static Vec3 Canonical(Vec3 n) =>
        n.Z < -1e-9 || (Math.Abs(n.Z) <= 1e-9 && (n.Y < -1e-9 || (Math.Abs(n.Y) <= 1e-9 && n.X < 0))) ? n * -1 : n;

    static double Extent(List<Vec3> pts, Vec3 dir)
    {
        double lo = double.MaxValue, hi = double.MinValue;
        foreach (var p in pts) { var d = Vec3.Dot(p, dir); lo = Math.Min(lo, d); hi = Math.Max(hi, d); }
        return hi - lo;
    }
}
