using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A fixed louvre bank filling a curtain cell (forum topic 420, docs/plan-curtain-unified.md U2): a curtain panel type of kind
/// <c>louvre</c> laid by the joinery's <see cref="LouvreBanks"/>, called and never changed. A small adapter makes the <see cref="JoinerySpec"/>
/// <see cref="LouvreBanks.Layout(JoinerySpec, CellRect, double?)"/> reads (the panel's <see cref="JoineryLouvre"/>, its offset as the frame's,
/// one <c>louvre-fixed</c> pane, so no operator) for the cell's rectangle between its members' faces. A trimmed cell (under a gable, a
/// clipped system cell) is laid in its bounding rectangle and each blade cut to where its whole section stands inside the outline; the
/// carriers rise to the outline. Both curtain walls and curtain systems lay their louvre panels here, each mapping the cell's frame (x along,
/// y out of the building or the plane, z up the cell) into its own.
/// </summary>
public static class CurtainLouvres
{
    /// <summary>The joinery spec <see cref="LouvreBanks"/> reads for a louvre panel: its blades' settings, its pivots' plane at its offset.</summary>
    public static JoinerySpec SpecFor(CurtainPanelSpec ps) => JoinerySpec.DefaultWindow("Louvre panel") with
    {
        Frame = new JoineryFrame(0.05, 0.05, 0.05, 0.05, ps.Offset),
        Columns = [1], Rows = [1],
        Panels = [new JoineryPanel(0, 0, "louvre-fixed")],
        Louvre = ps.LouvreOf,
    };

    /// <summary>One blade as laid: its place in the whole bank from the bottom (its key's number), its ends, its pivot's height.</summary>
    public sealed record Blade(int Index, double X0, double X1, double Pivot)
    {
        public double Length => X1 - X0;
    }

    /// <summary>A carrier's box in the cell's frame (along, up).</summary>
    public sealed record Carrier(double X0, double X1, double Z0, double Z1);

    /// <summary>A louvre panel laid in its cell: the bank, the blades that stand, the carriers, and why it cannot be built (null: it can).</summary>
    public sealed record Laid(LouvreBanks.Bank Bank, IReadOnlyList<Blade> Blades, IReadOnlyList<Carrier> Carriers, double CarrierDepth, string? Problem)
    {
        /// <summary>The blades' total length.</summary>
        public double BladeLength => Blades.Sum(b => b.Length);

        /// <summary>The blades' area (length × width).</summary>
        public double BladeArea => BladeLength * Bank.Width;

        /// <summary>
        /// The free ventilation area at the angle the blades stand at (<see cref="LouvreBanks.Bank.Gap"/>, as a louvred window's): each gap
        /// between two neighbours as long as the shorter of them, at most the cell's area.
        /// </summary>
        public double FreeArea
        {
            get
            {
                var o = 0.0;
                for (var k = 0; k + 1 < Blades.Count; k++) o += Math.Min(Blades[k].Length, Blades[k + 1].Length) * Bank.Gap;
                return Math.Min(o, (Bank.Cell.X1 - Bank.Cell.X0) * (Bank.Cell.Z1 - Bank.Cell.Z0));
            }
        }
    }

    /// <summary>
    /// The bank laid in a cell <paramref name="r"/> (along, up); <paramref name="outline"/> (the same terms): a trimmed cell's polygon, the
    /// blades cut to it. Under two blades, or a cell too narrow for the carriers or lower than a blade, it says why.
    /// </summary>
    public static Laid Lay(CurtainPanelSpec ps, CellRect r, IReadOnlyList<Vec2>? outline = null)
    {
        var spec = SpecFor(ps);
        var l = ps.LouvreOf;
        var bank = LouvreBanks.Layout(spec, r);
        static string Mm(double v) => Lapin.Model.Numbers.Mm(v);
        string? problem = null;
        if (r.X1 - r.X0 < 2 * l.CarrierWidth + 0.1) problem = $"A louvre panel's cell ({Mm(r.X1 - r.X0)} mm) is too narrow for its carriers: widen the cell or slim the carriers.";
        else if (r.Z1 - r.Z0 < l.Width) problem = $"A louvre panel's cell ({Mm(r.Z1 - r.Z0)} mm) is lower than one blade ({Mm(l.Width)} mm): choose a higher cell or narrower blades.";
        else if (l.Count is > 1 && bank.Pitch < l.ThicknessOf) problem = "Too many louvre blades for the cell: they would stand closer than their thickness.";
        var blades = new List<Blade>();
        var carriers = new List<Carrier>();
        if (problem == null)
        {
            var up = bank.Half.Up;
            var k = 0;
            foreach (var z in bank.Pivots)
            {
                var (x0, x1) = (bank.X0, bank.X1);
                if (outline != null)
                {
                    // The whole section inside: where the outline is as wide at the blade's lower and upper edges.
                    if (Span(outline, z - up) is not { } lo || Span(outline, z + up) is not { } hi) { k++; continue; }
                    (x0, x1) = (Math.Max(x0, Math.Max(lo.A, hi.A)), Math.Min(x1, Math.Min(lo.B, hi.B)));
                }
                if (x1 - x0 >= 0.05) blades.Add(new Blade(k, x0, x1, z));
                k++;
            }
            void Side(double xa, double xb)
            {
                var top = outline == null ? r.Z1 : Math.Min(r.Z1, Math.Min(CurtainCells.Top(outline, xa), CurtainCells.Top(outline, xb)));
                if (top - r.Z0 > 0.02) carriers.Add(new Carrier(xa, xb, r.Z0, top));
            }
            Side(r.X0, bank.X0);
            Side(bank.X1, r.X1);
            if (blades.Count < 2) problem = "A louvre panel needs room for two blades at least: the cell is too small or too sharp for its bank.";
        }
        return new Laid(bank, blades, carriers, l.CarrierDepth, problem);
    }

    /// <summary>Where a polygon crosses the level <paramref name="z"/>: its leftmost and rightmost crossings; null when it does not reach it.</summary>
    static (double A, double B)? Span(IReadOnlyList<Vec2> poly, double z)
    {
        double a = double.PositiveInfinity, b = double.NegativeInfinity;
        for (var k = 0; k < poly.Count; k++)
        {
            var (p, q) = (poly[k], poly[(k + 1) % poly.Count]);
            if (z < Math.Min(p.Y, q.Y) - 1e-9 || z > Math.Max(p.Y, q.Y) + 1e-9) continue;
            if (Math.Abs(q.Y - p.Y) < 1e-12) { a = Math.Min(a, Math.Min(p.X, q.X)); b = Math.Max(b, Math.Max(p.X, q.X)); continue; }
            var x = p.X + (q.X - p.X) * (z - p.Y) / (q.Y - p.Y);
            (a, b) = (Math.Min(a, x), Math.Max(b, x));
        }
        return b - a > 1e-9 ? (a, b) : null;
    }

    /// <summary>
    /// The bank's bodies: each blade (<c>blade</c>, its index) its true section at its tilt swept along its length, each carrier
    /// (<c>carrier</c>, 0 the start's, 1 the end's) a box; <paramref name="at"/> maps the cell's frame (along, out, up) into the model.
    /// </summary>
    public static IEnumerable<(string Role, int Index, Solid Solid)> Solids(Laid laid, Func<double, double, double, Vec3> at)
    {
        var b = laid.Bank;
        var section = b.Section();
        foreach (var blade in laid.Blades)
        {
            var ring = section.Select(q => at(blade.X0, b.Y + q.Y, blade.Pivot + q.X)).ToList();
            var sweep = at(blade.X1, b.Y, blade.Pivot) - at(blade.X0, b.Y, blade.Pivot);
            if (Prism.Extrude(ring, null, sweep, "blade") is { } s) yield return ("blade", blade.Index, s);
        }
        var (y0, y1) = (b.Y - laid.CarrierDepth / 2, b.Y + laid.CarrierDepth / 2);
        for (var k = 0; k < laid.Carriers.Count; k++)
        {
            var c = laid.Carriers[k];
            var ring = new List<Vec3> { at(c.X0, y0, c.Z0), at(c.X1, y0, c.Z0), at(c.X1, y1, c.Z0), at(c.X0, y1, c.Z0) };
            var index = laid.Carriers.Count == 2 ? k : c.X0 < (b.X0 + b.X1) / 2 ? 0 : 1;
            if (Prism.Extrude(ring, null, at(c.X0, y0, c.Z1) - at(c.X0, y0, c.Z0), "carrier") is { } s) yield return ("carrier", index, s);
        }
    }

    /// <summary>What a blade is in IFC (docs/plan-curtain-unified.md §5): a member, user-defined LOUVRE; a carrier a member.</summary>
    public static PartIfcClass IfcOf(string role) => role == "blade" ? new("IfcMember", "USERDEFINED", "LOUVRE") : new("IfcMember", "MEMBER");

    /// <summary>
    /// A bank in plan at the cut <paramref name="z"/> (the cell's terms), as a louvred window's (<see cref="LouvreBanks.Plan"/>): fine (LOD 300),
    /// each blade the cut crosses with its true section; medium and coarse, two thin lines, the front and back of the blades' sweep. Each
    /// stroke as (x, y) pairs in the cell's frame, with the levels it draws at.
    /// </summary>
    public static IEnumerable<(IReadOnlyList<(double X, double Y)> Points, bool Closed, int MinDetail, int MaxDetail)> Plan(Laid laid, double z)
    {
        var b = laid.Bank;
        if (laid.Blades.Count == 0 || z < b.Cell.Z0 || z > b.Cell.Z1) yield break;
        foreach (var blade in laid.Blades)
            if (LouvreBanks.Cut(b, blade.Pivot, z) is var (y0, y1) && y1 - y0 > 1e-9)
                yield return ([(blade.X0, y0), (blade.X1, y0), (blade.X1, y1), (blade.X0, y1)], true, PlanDetail.Fine, PlanDetail.Fine);
        var (xa, xb) = (laid.Blades.Min(x => x.X0), laid.Blades.Max(x => x.X1));
        var across = b.Half.Across;
        foreach (var y in new[] { b.Y - across, b.Y + across }) yield return ([(xa, y), (xb, y)], false, PlanDetail.Coarse, PlanDetail.Medium);
    }
}
