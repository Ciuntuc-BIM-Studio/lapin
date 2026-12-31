using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>
/// EN 1992-1-1 5.8.3.3, eq. (5.18): a building's global second-order effects may be ignored while its vertical load FV,Ed is no
/// more than k · ns/(ns + 1.6) · ΣEcd·Ic / L². Worked in X and in Y from the analytical model: the concrete walls' core
/// centrelines as uncracked cross-sections, those meeting in plan bending as one, storey by storey, the least stiff storey
/// taken. Frames add nothing: their shear deformations are outside eq. (5.18) (Annex H). Heights are the elements' own, not
/// the analytical nodes', which move a wall's foot into the slab under it and its top under the floor's top.
/// </summary>
public static class GlobalSecondOrder
{
    /// <summary>One plan direction's verdict, X or Y.</summary>
    public sealed record Row(string Direction, Check Check);

    /// <summary>Heights closer than this (m) are one storey: a floor's mid-plane and the tops of the walls and columns that meet it.</summary>
    const double StoreyStep = 2.0;

    /// <summary>Eq. (5.18)'s right side (kN): <paramref name="ecd"/> in kN/m², <paramref name="inertia"/> in m⁴, the height in m.</summary>
    public static double Limit(double k, int storeys, double height, double ecd, double inertia) => LimitOf(k, storeys, height, ecd * inertia);

    static double LimitOf(double k, int storeys, double height, double stiffness) => k * storeys / (storeys + 1.6) * stiffness / (height * height);

    sealed record Wall(AnalyticalShell Shell, double E);

    /// <summary>A stretch of wall between its openings: its centreline, thickness and Ecm (kN/m²).</summary>
    sealed record Stretch(Vec2 A, Vec2 B, double T, double E)
    {
        public double Length => (B - A).Length;
        public Vec2 Dir => (B - A).Normalized();
    }

    /// <summary>The rows for X and Y; none for a model with no load-bearing concrete wall, or no floor above its supports.</summary>
    public static List<Row> Rows(AnalysisRun run, ConcreteNdp ndp, Func<string?, StructuralMaterial?> materialOf)
    {
        var sp = run.Problem;
        var shells = sp.Model.Shells.Select(s => s.Source).DistinctBy(s => s.SourceId).ToList();
        var walls = shells.Where(s => s.Kind == "wall" && s.Line is { Count: >= 2 })
            .Select(s => materialOf(s.MaterialId) is { Kind: "concrete", E: { } e } ? new Wall(s, e.Value / 1000) : null)
            .OfType<Wall>().ToList();
        if (walls.Count == 0 || run.UlsVerticalLoad() is not { } load) return [];

        var bearing = shells.Where(s => s.Kind == "wall").ToList();
        var columns = sp.Model.Frames.Select(f => f.Source).Where(f => f.Kind == "column").ToList();
        // A column counts at the foot too: walls that start above a column's foot leave the storey under them unbraced.
        var foot = bearing.Select(s => s.Z0).Concat(columns.Select(c => c.Points.Min(p => p.Z))).Min();
        // A sloping deck is no storey of its own: it counts at its eaves, and the building's height reaches its ridge.
        var decks = shells.Where(s => s.Kind == "slab" && s.Outline is { Count: > 0 })
            .Select(s => s.Outline!.Select(p => s.Z + Vec2.Dot(s.Gradient, p)).ToList()).ToList();
        var tops = decks.Select(d => d.Min()).Concat(bearing.Select(s => s.Z1)).Concat(columns.Select(c => c.Points.Max(p => p.Z)));
        var levels = Levels(tops, foot);
        if (levels.Count == 0) return [];
        var height = decks.Select(d => d.Max()).Append(levels[^1]).Max() - foot;

        var rows = new List<Row>();
        foreach (var (direction, axis) in new[] { ("X", new Vec2(1, 0)), ("Y", new Vec2(0, 1)) })
        {
            var shown = new List<Shown> { new("FV,Ed", load.Load, "kN") };
            void Common()
            {
                shown.Add(new("ns", levels.Count, ""));
                shown.Add(new("L", height, "m"));
            }
            Row Unverified(string note)
            {
                Common();
                return new Row(direction, Of(direction, ndp, 0, shown, note, done: false));
            }

            if (sp.LineWallNodes.Count > 0)
            {
                rows.Add(Unverified("The walls are line supports, so their weight is not in the reactions: model them as shells (analysis.setOptions shells)."));
                continue;
            }

            var stiffness = double.PositiveInfinity;
            string? gap = null;
            var lo = foot;
            foreach (var hi in levels)
            {
                var stretches = Stretches(walls, lo, hi);
                if (!stretches.Any(s => Math.Abs(Vec2.Dot(s.Dir, axis)) > Math.Cos(Math.PI / 4)))
                {
                    gap = $"No concrete wall runs along {direction} from {Checks.F(lo, "0.##")} m to {Checks.F(hi, "0.##")} m: eq. (5.18) covers bracing by walls, not by frames (Annex H).";
                    break;
                }
                stiffness = Math.Min(stiffness, Stiffness(stretches, direction == "X"));
                lo = hi;
            }
            if (gap != null)
            {
                rows.Add(Unverified(gap));
                continue;
            }

            var ei = stiffness / ndp.GammaCE;
            var limit = LimitOf(ndp.SwayK1, levels.Count, height, ei);
            shown.Add(new("FV,lim", limit, "kN"));
            shown.Add(new("FV,lim uncracked", LimitOf(ndp.SwayK2, levels.Count, height, ei), "kN"));
            Common();
            shown.Add(new("ΣEcdIc", ei / 1000, "MN·m²"));
            var check = Of(direction, ndp, load.Load / limit, shown,
                "Eq. (5.18) also asks for a reasonably symmetrical plan, walls without large openings rigidly fixed at the base and a vertical load that grows about equally by storey: not checked here (Annex H covers other cases).", done: true);
            rows.Add(new Row(direction, check with { Combination = load.Key, CombinationName = load.Name }));
        }
        return rows;
    }

    static Check Of(string direction, ConcreteNdp ndp, double utilisation, List<Shown> values, string note, bool done) =>
        new($"concrete.sway.{direction.ToLowerInvariant()}", "Global second-order effects", $"{ndp.Norm} 5.8.3.3", utilisation, values, note, done);

    /// <summary>The storeys' elevations over the foot: the tops given, those of one storey taken as the highest of them.</summary>
    static List<double> Levels(IEnumerable<double> tops, double foot)
    {
        var levels = new List<double>();
        var first = double.NegativeInfinity;
        foreach (var z in tops.Where(z => z >= foot + StoreyStep).Order())
        {
            if (z - first >= StoreyStep) { first = z; levels.Add(z); }
            else levels[^1] = z;
        }
        return levels;
    }

    /// <summary>The walls standing through the storey from <paramref name="lo"/> to <paramref name="hi"/>, cut where an opening is in it.</summary>
    static List<Stretch> Stretches(List<Wall> walls, double lo, double hi)
    {
        var slack = 0.2 * (hi - lo);
        var o = new List<Stretch>();
        foreach (var (s, e) in walls)
        {
            if (s.Z0 > lo + slack || s.Z1 < hi - slack) continue;
            var openings = s.Openings.Where(x => Math.Min(x.Top, hi) - Math.Max(x.Bottom, lo) > 0.1).ToList();
            for (var i = 0; i + 1 < s.Line!.Count; i++)
            {
                var (a, b) = (s.Line[i], s.Line[i + 1]);
                var length = (b - a).Length;
                if (length < 0.05) continue;
                var u = (b - a).Normalized();
                var cuts = openings.Where(x => Math.Abs(Vec2.Cross(x.Dir, u)) < 0.3 && Math.Abs(Vec2.Cross(u, x.Centre - a)) <= s.Thickness)
                    .Select(x => (From: Vec2.Dot(x.Centre - a, u) - x.HalfWidth, To: Vec2.Dot(x.Centre - a, u) + x.HalfWidth))
                    .Where(c => c.To > 0 && c.From < length).OrderBy(c => c.From);
                var from = 0.0;
                void Keep(double to)
                {
                    if (to - from > 0.05) o.Add(new Stretch(a + u * from, a + u * to, s.Thickness, e));
                }
                foreach (var cut in cuts)
                {
                    Keep(cut.From);
                    from = Math.Max(from, cut.To);
                }
                Keep(length);
            }
        }
        return o;
    }

    /// <summary>
    /// ΣE·I (kN·m²) resisting a load along X (or Y), the floors free to move the other way: each group of stretches that meet is
    /// one section about its own centroid, the groups' second moments and products summed.
    /// </summary>
    static double Stiffness(List<Stretch> stretches, bool alongX)
    {
        var group = Enumerable.Range(0, stretches.Count).ToArray();
        int Root(int i) => group[i] == i ? i : group[i] = Root(group[i]);
        for (var i = 0; i < stretches.Count; i++)
            for (var j = i + 1; j < stretches.Count; j++)
                if (Meet(stretches[i], stretches[j])) group[Root(i)] = Root(j);

        double sxx = 0, syy = 0, sxy = 0;
        foreach (var section in Enumerable.Range(0, stretches.Count).GroupBy(Root).Select(g => g.Select(i => stretches[i]).ToList()))
        {
            var ea = section.Sum(s => s.E * s.T * s.Length);
            var centroid = section.Aggregate(new Vec2(0, 0), (c, s) => c + (s.A + s.B) * (0.5 * s.E * s.T * s.Length)) * (1 / ea);
            foreach (var s in section)
            {
                var (u, l, t) = (s.Dir, s.Length, s.T);
                var d = (s.A + s.B) * 0.5 - centroid;
                var area = t * l;
                sxx += s.E * area * ((l * l * u.Y * u.Y + t * t * u.X * u.X) / 12 + d.Y * d.Y);
                syy += s.E * area * ((l * l * u.X * u.X + t * t * u.Y * u.Y) / 12 + d.X * d.X);
                sxy += s.E * area * ((l * l - t * t) * u.X * u.Y / 12 + d.X * d.Y);
            }
        }
        return alongX ? syy - sxy * sxy / sxx : sxx - sxy * sxy / syy;
    }

    /// <summary>Whether two stretches join: an end of one within reach of the other, or the two crossing.</summary>
    static bool Meet(Stretch p, Stretch q)
    {
        var reach = (p.T + q.T) / 2 + 0.02;
        static double Off(Vec2 x, Stretch s) => (x - (s.A + s.Dir * Math.Clamp(Vec2.Dot(x - s.A, s.Dir), 0, s.Length))).Length;
        static bool Splits(Stretch s, Stretch other) => Vec2.Cross(s.B - s.A, other.A - s.A) * Vec2.Cross(s.B - s.A, other.B - s.A) < 0;
        return Off(p.A, q) <= reach || Off(p.B, q) <= reach || Off(q.A, p) <= reach || Off(q.B, p) <= reach || (Splits(p, q) && Splits(q, p));
    }
}
