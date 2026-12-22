using Lapin.Analysis.Solver;
using static Lapin.Analysis.Design.Checks;

namespace Lapin.Analysis.Design;

/// <summary>
/// A one-way ribbed slab's rib (EN 1992-1-1 5.3.1(6), Figure 5.1 of the Código Estructural's Anejo 19): the ribs' axis-to-axis
/// <see cref="Spacing"/>, the <see cref="Width"/> of one between the chords (the narrowest, where shear is read), the
/// <see cref="Flange"/> over them, the slab's overall <see cref="Depth"/>, and whether permanent blocks lie between the ribs
/// (the flange may then be 40 mm). All in metres.
/// </summary>
public sealed record RibSection(double Spacing, double Width, double Flange, double Depth, bool PermanentBlocks = false)
{
    /// <summary>The clear distance between two ribs.</summary>
    public double ClearSpacing => Spacing - Width;
    /// <summary>The rib's depth below the flange.</summary>
    public double BelowFlange => Depth - Flange;
    /// <summary>b/bw of 7.4.2(2): the flange breadth a rib carries (its spacing) over the rib's width.</summary>
    public double FlangeRatio => Spacing / Width;
    /// <summary>One rib's strip of the section: its web and the flange over its spacing (m²).</summary>
    public double Area => Width * Depth + (Spacing - Width) * Flange;
}

/// <summary>
/// One of 5.3.1(6)'s conditions for a ribbed slab to be taken as a slab and not as discrete ribs: the <see cref="Value"/> the slab
/// has against the <see cref="Limit"/> of the profile, which is a least value (<see cref="LimitIsMinimum"/>, the flange) or a
/// greatest one.
/// </summary>
public sealed record RibCondition(string Key, string Name, double Value, double Limit, bool LimitIsMinimum, string Unit)
{
    // Lengths are given to the millimetre; a limit met exactly (the 50 mm flange against 50 mm) must not fail on the last binary digit.
    const double Tolerance = 1e-9;
    public bool Ok => LimitIsMinimum ? Value >= Limit - Tolerance : Value <= Limit + Tolerance;
    /// <summary>The value over its limit (or the limit over the value for a least value): above 1 the condition is not met.</summary>
    public double Utilisation => LimitIsMinimum ? Limit / Math.Max(Value, 1e-12) : Value / Limit;
}

/// <summary>A rib's bars (m²) for a moment: tension, compression, K, the arm z (m), and whether the stress block lies in the flange.</summary>
public sealed record RibBending(double As, double As2, double K, double Z, bool InFlange);

/// <summary>A rib's shear (kN a rib) against VRd,c without links, and the ratio.</summary>
public sealed record RibShear(double VEd, double VRdc, double Utilisation);

/// <summary>
/// What a slab's checks need to know of its ribs: the section, the way they run (degrees from +x, 0 to 180), their span (m), the
/// span system's K (Table 7.4N) and the clear spacing of the cross ribs, when stated.
/// </summary>
public sealed record RibInput(RibSection Section, double AngleDegrees, double Span, string System, double K, double? TransverseClear);

/// <summary>
/// The checks of a one-way ribbed floor (issue #120; docs/plan-fem.md §12.3): the slab is a solid shell for weight and stiffness,
/// as before, and its moments and shears a metre are read along the ribs and taken a rib (×spacing): the conditions of 5.3.1(6) for
/// it to be a slab, the bars a rib needs (sagging as a T-section on the spacing, hogging on the web alone, 6.1), its shear without
/// links on the web (6.2.2) and its span/depth ratio with the 0.8 of 7.4.2(2). The books' numbers are in <c>Ec2RibbedSlabTests</c>.
/// A two-way (waffle) floor has ribs along both axes: <see cref="DesignTwoWay"/> designs each way the same, from Wood–Armer's moments
/// (<c>Ec2WaffleSlabTests</c>).
/// </summary>
public static class RibbedSlab
{
    /// <summary>The share of the principal bars that the secondary reinforcement of a one-way slab is at least (EN 1992-1-1 9.3.1.1(2)).</summary>
    const double SecondaryShare = 0.2;

    /// <summary>The conditions of EN 1992-1-1 5.3.1(6) with the profile's limits, the cross ribs' only when their clear spacing is stated.</summary>
    public static IReadOnlyList<RibCondition> Conditions(RibSection s, double? transverseClear, ConcreteNdp ndp)
    {
        var flangeMin = Math.Max(ndp.RibFlangeFraction * s.ClearSpacing, s.PermanentBlocks ? ndp.RibFlangeMinBlocks : ndp.RibFlangeMin);
        var list = new List<RibCondition>
        {
            new("spacing", "Rib spacing", s.Spacing, ndp.RibSpacingMax, false, "m"),
            new("depth", "Rib depth below the flange", s.BelowFlange, ndp.RibDepthRatio * s.Width, false, "m"),
            new("flange", "Flange thickness", s.Flange, flangeMin, true, "m"),
        };
        if (transverseClear is { } t) list.Add(new("transverse", "Cross ribs' clear spacing", t, ndp.RibTransverseRatio * s.Depth, false, "m"));
        return list;
    }

    /// <summary>
    /// The bars of a rib in sagging for its moment <paramref name="mRib"/> (kN·m): the flange is in compression, so the section is a
    /// rectangle the width of the spacing while the stress block stays in the flange (the books' "by inspection, the neutral axis is in
    /// the flange"), else a T: the flange's outstands take their block at its own arm, the web the rest as a rectangle (doubly
    /// reinforced past K'). The block never goes deeper than its ductility limit λ·xu,max·d: where that limit is already inside the flange
    /// the section stays the rectangle at any moment (past K' it takes compression bars), so the bars do not jump as the moment
    /// crosses the flange's own resistance. <paramref name="d"/> and <paramref name="d2"/> are the depths of the tension and compression bars;
    /// <paramref name="flangeWidth"/> is the flange's effective width in compression (5.3.2.1, <see cref="EffectiveFlange"/>), the
    /// spacing when not given.
    /// </summary>
    public static RibBending Sagging(double mRib, RibSection s, double d, double d2, ConcreteValues c, double? flangeWidth = null)
    {
        var b = Math.Min(s.Spacing, Math.Max(s.Width, flangeWidth ?? s.Spacing));
        var (a, a2, k, z) = ConcreteDesign.Bending(mRib, b, d, d2, c);
        if (mRib <= 0) return new(0, 0, 0, z, true);
        var stress = c.BlockRatio * c.Fck / 1000;
        var mFlange = stress * b * s.Flange * (d - s.Flange / 2);
        if (mRib <= mFlange || c.Lambda * c.XuMax * d <= s.Flange) return new(a, a2, k, z, true);
        var arm = d - s.Flange / 2;
        var m1 = stress * (b - s.Width) * s.Flange * arm;
        var web = ConcreteDesign.Bending(mRib - m1, s.Width, d, d2, c);
        // A profile's cap on the lever arm holds for the outstands too: their arm d − hf/2 is past 0.95 d for a thin flange, and
        // uncapped they would need less steel for the moment that the rectangle, capped, needs more for.
        var outstandArm = c.Ndp.LeverArmMax is { } cap ? Math.Min(cap * d, arm) : arm;
        return new(m1 / (c.Fyd * outstandArm) + web.As, web.As2, k, web.Z, false);
    }

    /// <summary>
    /// The flange width a rib takes in compression when it sags (EN 1992-1-1 5.3.2.1, eq. 5.7, 5.7a, 5.7b): the web plus, each side,
    /// b_eff,i = 0.2 b_i + 0.1 l0 ≤ 0.2 l0 and ≤ b_i, b_i half the clear distance to the next rib, l0 the distance between the points of
    /// zero moment of Figure 5.2 (the span for a simply supported rib, 0.85 of it for an end span, 0.7 for an interior one). At most the
    /// spacing; the spacing where the span is not known.
    /// </summary>
    public static double EffectiveFlange(RibSection s, double span, string system)
    {
        if (span <= 0) return s.Spacing;
        var l0 = span * (system.StartsWith("end", StringComparison.Ordinal) ? 0.85 : system.StartsWith("interior", StringComparison.Ordinal) ? 0.7 : 1.0);
        var bi = s.ClearSpacing / 2;
        return Math.Min(s.Spacing, ConcreteDesign.EffectiveFlange(bi, bi, s.Width, l0));
    }

    /// <summary>
    /// Whether a rib's bars have a lever arm (6.1): the tension bars' depth d = h − edge must lie under the compression bars' edge distance d'
    /// = edge (cover, stirrup and half a bar), or d − d' is not above 0 and the doubly reinforced section has no bars to find.
    /// <paramref name="layerOffset"/> is how far the bars lie above the first layer's: a bar's diameter for the ribs of a waffle floor that
    /// cross over the others, 0 otherwise.
    /// </summary>
    public static bool Designable(RibSection s, ConcreteValues c, double layerOffset = 0) => s.Depth - c.Edge - layerOffset > c.Edge;

    /// <summary>Whether the ribs run along x or along y (to 0.01°), the two ways a slab reports its bars in.</summary>
    public static bool OnAxis(double angleDegrees) => Math.Abs(Math.IEEERemainder(angleDegrees, 90)) < 0.01;

    /// <summary>The bars of a rib in hogging: the flange is in tension, so the rectangle is the rib's web alone (as a T-beam's hogging).</summary>
    public static RibBending Hogging(double mRib, RibSection s, double d, double d2, ConcreteValues c)
    {
        var (a, a2, k, z) = ConcreteDesign.Bending(mRib, s.Width, d, d2, c);
        return new(a, a2, k, z, false);
    }

    /// <summary>
    /// A rib's shear (6.2.2): the slab's shear a metre over a rib's spacing against VRd,c of its web with the tension bars
    /// <paramref name="asl"/> (m²) that reach the section.
    /// </summary>
    public static RibShear Shear(double vPerMetre, RibSection s, double d, double asl, ConcreteValues c)
    {
        var vEd = Math.Abs(vPerMetre) * s.Spacing;
        var (vrdc, _, _) = ConcreteDesign.VRdc(s.Width, d, asl, c);
        return new(vEd, vrdc, vrdc > 0 ? vEd / vrdc : double.PositiveInfinity);
    }

    /// <summary>7.4.2(2)'s factor on the span/depth limit of a ribbed slab: 0.8 where the flange breadth over the rib's is above 3 (the profile's own limits).</summary>
    public static double SpanDepthFactor(RibSection s, ConcreteNdp ndp) => s.FlangeRatio > ndp.RibWideFlangeRatio + 1e-9 ? ndp.RibWideFlangeFactor : 1.0;

    /// <summary>
    /// The limiting span/depth of a rib (7.4.2, eq. 7.16a/b with the factor above), with ρ from the bars <paramref name="asRib"/> a rib
    /// needs over the spacing and the depth, as the JRC's worked example takes it (page 95; PD 6687's area above the bars' centroid,
    /// which the Concrete Centre's example uses, gives a higher ρ and a lower limit).
    /// </summary>
    public static double SpanDepth(RibSection s, double asRib, double d, double k, ConcreteValues c) =>
        SpanDepthFactor(s, c.Ndp) * ConcreteDesign.SpanDepth(asRib / (s.Spacing * d), 0, c.FckMpa, k);


    /// <summary>One way of ribs designed: the bars a rib needs at each node (bottom and top, m²) and the way's bars, shear and deflection rows.</summary>
    sealed record WayDesign(double[] Bottom, double[] Top, Check Bars, Check Shear, Check Deflection);

    /// <summary>
    /// How a way's rows are named: the <paramref name="KeySuffix"/> of their keys, what follows their names, and how the bars row says the
    /// moments are read (<paramref name="Reading"/>).
    /// </summary>
    sealed record WayLabels(string KeySuffix, string NameSuffix, string Reading);

    /// <summary>
    /// The ribs that run along (<paramref name="cos"/>, <paramref name="sin"/>), at the effective depth <paramref name="d"/> of their bars, designed at each node
    /// of the slab for the moments a metre that <paramref name="moments"/> reads from its forces (sagging and hogging, both at least 0, in kN·m/m
    /// about the way of the ribs): at each combination the bars a rib needs below and above, its shear (the slab's along the ribs, off
    /// the supports' lines) and its span/depth ratio. The one-way floor's ribs read one moment about their axis, a waffle's two Wood–Armer
    /// moments in theirs.
    /// </summary>
    static WayDesign DesignWay(RibInput r, double d, double cos, double sin, ConcreteValues c, int[] nodes, int[] idx, HashSet<int> supported,
        IReadOnlyList<ShellForces[]> nodal, IReadOnlyList<(string Key, string Name)> sets, Func<ShellForces, (double Sag, double Hog)> moments, WayLabels labels)
    {
        var s = r.Section;
        var n = idx.Length;
        var beff = EffectiveFlange(s, r.Span, r.System);
        var asMin = ConcreteDesign.MinAs(s.Width, d, c);
        // 9.2.1.1(1): bt is the width of the tension zone, the web's alone only where the flange is in compression; where the rib hogs the
        // flange is in tension and its top bars have the spacing (the flange's width) in their minimum.
        var asMinTop = ConcreteDesign.MinAs(s.Spacing, d, c);
        var asMax = 0.04 * s.Area;
        var bottom = new double[n];
        var top = new double[n];
        var worstSag = (M: 0.0, Set: -1, K: 0.0);
        var worstHog = (M: 0.0, Set: -1, K: 0.0);
        // The most tension bars a rib needs in either face (the floor of As,min), and the combination that needs them.
        var sagTension = (As: asMin, Set: -1);
        var hogTension = (As: asMin, Set: -1);
        var worstV = (Util: 0.0, V: 0.0, Vrd: Shear(0, s, d, asMin, c).VRdc, Set: -1);
        for (var j = 0; j < n; j++)
        {
            double b = asMin, t = asMin;
            for (var si = 0; si < nodal.Count; si++)
            {
                var f = nodal[si][idx[j]];
                var (sagging, hogging) = moments(f);
                var sag = Sagging(sagging * s.Spacing, s, d, c.Edge, c, beff);
                var hog = Hogging(hogging * s.Spacing, s, d, c.Edge, c);
                b = Math.Max(b, Math.Max(sag.As, hog.As2));
                t = Math.Max(t, Math.Max(hog.As, sag.As2));
                if (hogging > 0) t = Math.Max(t, asMinTop);
                if (sag.As > sagTension.As) sagTension = (sag.As, si);
                if (hog.As > hogTension.As) hogTension = (hog.As, si);
                if (sagging * s.Spacing > worstSag.M) worstSag = (sagging * s.Spacing, si, sag.K);
                if (hogging * s.Spacing > worstHog.M) worstHog = (hogging * s.Spacing, si, hog.K);
                // Off the supports' lines, where the slab hands its shear over (the nodes' values there are the mesh's singularity).
                if (!supported.Contains(nodes[j]))
                {
                    var shear = Shear(f.Qx * cos + f.Qy * sin, s, d, Math.Max(asMin, Math.Max(sag.As, hog.As)), c);
                    if (shear.Utilisation > worstV.Util) worstV = (shear.Utilisation, shear.VEd, shear.VRdc, si);
                }
            }
            bottom[j] = b;
            top[j] = t;
        }

        var ndp = c.Ndp;
        var norm = ndp.Norm;
        // The face that needs the most tension bars governs the row, and its combination is the one named; where no moment needs more than
        // As,min no combination is.
        var governing = hogTension.As > sagTension.As ? hogTension : sagTension;
        var governingSet = governing.Set >= 0 ? sets[Math.Min(governing.Set, sets.Count - 1)] : default;
        var maxB = bottom.Length > 0 ? bottom.Max() : asMin;
        var maxT = top.Length > 0 ? top.Max() : asMin;
        // As,max (9.2.1.1(3)) limits the bars of a section: the two faces' bars at one node, not the largest of each face from two nodes.
        var together = n > 0 ? Enumerable.Range(0, n).Max(j => bottom[j] + top[j]) : 2 * asMin;
        var bars = new Check($"concrete.ribBars{labels.KeySuffix}", $"Rib reinforcement{labels.NameSuffix}", $"{norm} 6.1, 9.2.1.1", together / asMax,
            [new("MEd sag", worstSag.M, "kN·m/rib"), new("MEd hog", worstHog.M, "kN·m/rib"), new("K", worstSag.K, ""), new("K'", c.KPrime, ""),
             new("As bottom", maxB * 1e4, "cm²/rib"), new("As top", maxT * 1e4, "cm²/rib"), new("As,min", asMin * 1e4, "cm²/rib"), new("As,min flange", asMinTop * 1e4, "cm²/rib"), new("As,max", asMax * 1e4, "cm²/rib"),
             new("s", s.Spacing, "m"), new("beff", beff, "m"), new("bw", s.Width, "m"), new("hf", s.Flange, "m"), new("d", d, "m")],
            labels.Reading + "; sagging as a T-section on the effective flange width beff of 5.3.2.1 (at most the spacing; the stress block in the flange is a rectangle), hogging on the web alone. "
            + "The slab stays a solid shell for its weight and stiffness. Utilisation: the bars of both faces at the node that needs the most, over As,max = 0.04 Ac of the rib's strip; the combination named is the one whose face needs the most tension bars.")
        { Combination = governing.Set >= 0 ? governingSet.Key : null, CombinationName = governing.Set >= 0 ? governingSet.Name : null, X = 0 };

        // The row is there when nothing shears off the supports' lines too: VEd 0 against VRd,c of the least bars, naming no combination.
        var vSet = worstV.Set >= 0 ? sets[Math.Min(worstV.Set, sets.Count - 1)] : default;
        var shearRow = new Check($"concrete.ribShear{labels.KeySuffix}", $"Rib shear without links{labels.NameSuffix}", $"{norm} 6.2.2", worstV.Util, [new("VEd", worstV.V, "kN/rib"), new("VRd,c", worstV.Vrd, "kN/rib")],
            "The shear a metre along the ribs times their spacing, off the supports' lines, against VRd,c of the web with the bars the rib needs; over it, links are needed (6.2.3), which are not designed here.")
        { Combination = worstV.Set >= 0 ? vSet.Key : null, CombinationName = worstV.Set >= 0 ? vSet.Name : null, X = 0 };

        var ratio = r.Span / d;
        // 7.4.2's ρ counts the tension bars of the span (the sagging face), at the support of a cantilever; a rib that never sags is read at its support.
        // The compression bars a support or a heavy span needs are no part of it.
        var tension = r.System == "cantilever" || worstSag.Set < 0 ? hogTension.As : sagTension.As;
        var limit = SpanDepth(s, tension, d, r.K, c);
        var deflection = new Check("concrete.ribDeflection", "Rib deflection (span/depth)", $"{norm} 7.4.2, eq. 7.16", ratio / limit,
            [new("L", r.Span, "m"), new("L/d", ratio, ""), new("limit", limit, ""), new("K", r.K, ""), new("ρ", tension / (s.Spacing * d) * 100, "%"),
             new("ρ0", Math.Sqrt(c.FckMpa) * 0.1, "%"), new("b/bw", s.FlangeRatio, "")],
            $"{r.System} (Table 7.4N); ρ over the rib spacing and d, with the factor {F(SpanDepthFactor(s, ndp), "0.###")} for b/bw above {F(ndp.RibWideFlangeRatio, "0.###")} (7.4.2(2)); without the 310/σs and long-span factors (7.17). ρ is the tension bars of the sagging face (of the hogging one for a cantilever, or a rib that never sags).");
        return new WayDesign(bottom, top, bars, shearRow, deflection);
    }

    /// <summary>
    /// The conditions row of 5.3.1(6): each way's conditions (<paramref name="ways"/>, each way's axis named after its values when a floor
    /// has two), the least value of its values over its limits as its utilisation. The row is verified (<c>Done</c>) when the cross ribs are
    /// stated, or a condition read already fails.
    /// </summary>
    static Check ConditionsRow(IReadOnlyList<(string Axis, RibSection Section, IReadOnlyList<RibCondition> Conditions)> ways, bool stated, ConcreteNdp ndp, string extra)
    {
        var shown = new List<Shown>();
        foreach (var (axis, _, conditions) in ways)
        foreach (var x in conditions)
        {
            var key = x.Key switch { "spacing" => ("s", "s,max"), "depth" => ("h−hf", "h−hf,max"), "flange" => ("hf", "hf,min"), _ => ("cross rib", "cross rib,max") };
            var tag = axis.Length == 0 ? "" : " " + axis;
            shown.Add(new(key.Item1 + tag, x.Value, x.Unit));
            shown.Add(new(key.Item2 + tag, x.Limit, x.Unit));
        }
        // A condition the slab already fails is a finding whether or not the cross ribs are stated; the row is left unverified only when
        // what it can read passes and the condition it cannot read might not.
        var failed = ways.Any(w => w.Conditions.Any(x => !x.Ok));
        var blocks = ways[0].Section.PermanentBlocks;
        return new Check("concrete.ribConditions", "Ribbed slab taken as a slab", $"{ndp.Norm} 5.3.1(6)", ways.Max(w => w.Conditions.Max(x => x.Utilisation)), shown,
            "A ribbed slab need not be treated as discrete ribs where the ribs are at most " + F(ndp.RibSpacingMax, "0.###") + " m apart, their depth below the flange at most "
            + F(ndp.RibDepthRatio, "0.###") + " their width, the flange at least " + F(ndp.RibFlangeFraction, "0.###") + " of the clear distance or " + F(1000 * (blocks ? ndp.RibFlangeMinBlocks : ndp.RibFlangeMin), "0") + " mm"
            + (blocks ? " (permanent blocks)" : "") + ", and the cross ribs at most " + F(ndp.RibTransverseRatio, "0.###") + " the overall depth apart (clear). Utilisation: the largest of value over limit."
            + extra
            + (stated ? "" : " The cross ribs' clear spacing is not stated (the slab's cross-rib design value), so that condition is not read"
                + (failed ? "; a condition read already fails." : " and the row is not verified.")), stated || failed);
    }

    /// <summary>
    /// A ribbed slab's reinforcement and checks from its nodes' moments and shears (a metre, in the slab's axes, the +z face in
    /// tension positive): at each node the bars a rib needs in each combination along the ribs' way, the layers the slab reports a metre
    /// (the ribs' bars over their spacing along the ribs' way, the flange's minimum across), and the four checks. Where the ribs run
    /// along y the ribs' layers are the y ones. A rib that is not <see cref="Designable"/>, or that runs along neither axis (a slab reports
    /// its bars along x and along y only, so an oblique rib's would be filed in a layer along neither), is refused with an
    /// <see cref="ArgumentException"/>: the caller checks the slab as a solid one.
    /// </summary>
    public static (double[][] Layers, List<Check> Checks) Design(RibInput r, ConcreteValues c, int[] nodes, int[] idx, HashSet<int> supported,
        IReadOnlyList<ShellForces[]> nodal, IReadOnlyList<(string Key, string Name)> sets)
    {
        var s = r.Section;
        if (!Designable(s, c)) throw new ArgumentException($"A {s.Depth * 1000:0.#} mm rib has no lever arm for bars {c.Edge * 1000:0.#} mm from its faces.", nameof(r));
        if (!OnAxis(r.AngleDegrees)) throw new ArgumentException($"Ribs at {r.AngleDegrees}° run along neither x nor y.", nameof(r));
        var n = idx.Length;
        // On an axis the vectors are exact: cos 90° is 6e-17, and the residue it leaves in a moment across the ribs would read as sagging
        // (or hogging) along them at one angle and not at another.
        var (cos, sin) = (Math.Round(Math.Cos(r.AngleDegrees * Math.PI / 180)), Math.Round(Math.Sin(r.AngleDegrees * Math.PI / 180)));
        var d = s.Depth - c.Edge;
        // The moment about the rib's own axis: mu = mx cos² + my sin² + 2 mxy sin cos, positive when the top is in tension.
        var way = DesignWay(r, d, cos, sin, c, nodes, idx, supported, nodal, sets, f =>
        {
            var mu = f.Mx * cos * cos + f.My * sin * sin + 2 * f.Mxy * sin * cos;
            return (Math.Max(0, -mu), Math.Max(0, mu));
        }, new("", "", "The slab's moments a metre about the ribs' axis times the rib spacing"));
        var alongX = Math.Abs(cos) >= Math.Abs(sin);
        // Across the ribs, the flange's mesh at its mid-depth carries the least 9.2.1.1(1) asks of a metre (the JRC lays 6 mm bars at
        // 200 mm there, page 90) or, where more, the fifth of the ribs' principal bars a metre that 9.3.1.1(2) asks of the secondary
        // reinforcement of a one-way slab, those of the face that has more; it takes nothing the ribs do not, and sits in the top layer
        // across the ribs.
        var flangeMin = ConcreteDesign.MinAs(1, s.Flange / 2, c);
        var layers = new[] { new double[n], new double[n], new double[n], new double[n] };
        for (var j = 0; j < n; j++)
        {
            var (lb, lt, ct) = alongX ? (0, 2, 3) : (1, 3, 2);
            layers[lb][j] = way.Bottom[j] / s.Spacing;
            layers[lt][j] = way.Top[j] / s.Spacing;
            layers[ct][j] = Math.Max(flangeMin, SecondaryShare * Math.Max(way.Bottom[j], way.Top[j]) / s.Spacing);
        }

        var stated = r.TransverseClear is not null;
        var row = ConditionsRow([("", s, Conditions(s, r.TransverseClear, c.Ndp))], stated, c.Ndp, "");
        return (layers, [row, way.Bars, way.Shear, way.Deflection]);
    }

    /// <summary>
    /// The checks of a two-way (waffle) ribbed floor (issue #120; docs/plan-fem.md §12.3): ribs along both x and y under one flange, each
    /// way designed as the one-way floor's ribs (<see cref="Design"/>) from Wood–Armer's moments of the slab's moments a metre in its own
    /// direction, the twisting moment added, times its own spacing; a rib's shear is the slab's along it. The <paramref name="first"/> way is
    /// the one that runs along its angle, the second (<paramref name="second"/>, spanning <paramref name="secondSpan"/>) across it;
    /// both share the flange, the overall depth, the span system and its K. The slab reports its bars along x and along y, and like the solid
    /// slab's, the bars of the ribs along y lie a bar's diameter above those along x, so their effective depth is the less by it. Rows are
    /// named by the axis their ribs run along, x first: bars and shear of each way, the conditions of 5.3.1(6) in one row (each way's
    /// cross ribs are the other way's ribs), and one deflection row, on the shorter of the two spans (the longer for a flat slab: 7.4.2, JRC
    /// §3.3.1.3). The layers are the ways' bars over their spacings, with the flange's least mesh as the least of the top layers. A way that is not
    /// <see cref="Designable"/>, ribs along neither axis, or ways of unlike flange or depth are refused with an
    /// <see cref="ArgumentException"/>, as in <see cref="Design"/>.
    /// </summary>
    public static (double[][] Layers, List<Check> Checks) DesignTwoWay(RibInput first, RibSection second, double secondSpan, ConcreteValues c, int[] nodes, int[] idx,
        HashSet<int> supported, IReadOnlyList<ShellForces[]> nodal, IReadOnlyList<(string Key, string Name)> sets)
    {
        var a = first.Section;
        if (Math.Abs(a.Flange - second.Flange) > 1e-9 || Math.Abs(a.Depth - second.Depth) > 1e-9)
            throw new ArgumentException("The two ways of a waffle floor are one slab: they share its flange and overall depth.", nameof(second));
        if (!OnAxis(first.AngleDegrees)) throw new ArgumentException($"Ribs at {first.AngleDegrees}° run along neither x nor y.", nameof(first));
        var firstAlongX = Math.Abs(Math.Round(Math.Cos(first.AngleDegrees * Math.PI / 180))) >= 1;
        var other = new RibInput(second, first.AngleDegrees + 90, secondSpan, first.System, first.K, null);
        var (x, y) = firstAlongX ? (first, other) : (other, first);
        // A solid slab's two layers (Reinforcement): x bars next to the face, y bars one bar's diameter above them.
        var (dx, dy) = (a.Depth - c.Edge, a.Depth - c.Edge - c.Bar);
        if (!Designable(x.Section, c) || !Designable(y.Section, c, c.Bar))
            throw new ArgumentException($"A {a.Depth * 1000:0.#} mm waffle has no lever arm for its second layer of bars, {(c.Edge + c.Bar) * 1000:0.#} mm from a face.", nameof(first));
        const string reading = "Wood–Armer's design moments of the slab's moments a metre in the ribs' way (the twisting moment added) times the rib spacing";
        var wx = DesignWay(x, dx, 1, 0, c, nodes, idx, supported, nodal, sets, f => { var m = ConcreteDesign.WoodArmer(-f.Mx, -f.My, -f.Mxy); return (m.XBottom, m.XTop); }, new(":x", " (ribs along x)", reading));
        var wy = DesignWay(y, dy, 0, 1, c, nodes, idx, supported, nodal, sets, f => { var m = ConcreteDesign.WoodArmer(-f.Mx, -f.My, -f.Mxy); return (m.YBottom, m.YTop); }, new(":y", " (ribs along y)", reading));

        // The flange's mesh at its mid-depth is the least of each way's top layer: the ribs' own top bars are in the ribs, the mesh
        // covers the flange between them.
        var flangeMin = ConcreteDesign.MinAs(1, a.Flange / 2, c);
        var n = idx.Length;
        var layers = new[] { new double[n], new double[n], new double[n], new double[n] };
        for (var j = 0; j < n; j++)
        {
            layers[0][j] = wx.Bottom[j] / x.Section.Spacing;
            layers[1][j] = wy.Bottom[j] / y.Section.Spacing;
            layers[2][j] = Math.Max(flangeMin, wx.Top[j] / x.Section.Spacing);
            layers[3][j] = Math.Max(flangeMin, wy.Top[j] / y.Section.Spacing);
        }

        var ndp = c.Ndp;
        var row = ConditionsRow([("x", x.Section, Conditions(x.Section, y.Section.ClearSpacing, ndp)), ("y", y.Section, Conditions(y.Section, x.Section.ClearSpacing, ndp))], true, ndp,
            " In a two-way floor each way's cross ribs are the other way's ribs, so each way is read with the other's clear spacing.");

        // 7.4.2: the check of a two-way slab is on its shorter span and the reinforcement of that way, of a flat slab on its longer; equal spans: x.
        var flat = first.System.StartsWith("flat", StringComparison.Ordinal);
        var onX = flat ? x.Span >= y.Span : x.Span <= y.Span;
        var chosen = onX ? wx.Deflection : wy.Deflection;
        var deflection = chosen with
        {
            Note = $"Ribs along {(onX ? "x" : "y")}, the {(flat ? "longer" : "shorter")} span (7.4.2: a two-way slab is checked on its shorter span, a flat slab on its longer); " + chosen.Note,
        };
        return (layers, [row, wx.Bars, wy.Bars, wx.Shear, wy.Shear, deflection]);
    }
}
