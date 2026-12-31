using Lapin.Analysis.Solver;
using static Lapin.Analysis.Design.Checks;

namespace Lapin.Analysis.Design;

/// <summary>
/// A reinforced concrete bar for its checks (§12.3): its rectangle (<see cref="B"/> along local 3, <see cref="H"/> along local
/// 2, the depth), its length, a beam or a column, the buckling lengths (a column's l0 about each axis: <see cref="L0Y"/> for
/// bending about its strong axis), the span/depth system's K (Table 7.4N), and what its type provides: the stirrups' Asw/s
/// (m²/m) zone by zone along it and a column's bars (m²), each null when the rebar module's type settings give none.
/// </summary>
public sealed record ConcreteMember(double B, double H, double L, bool Column, ConcreteValues C, double L0Y, double L0Z, double SystemK = 1.0, string System = "simply supported")
{
    public IReadOnlyList<StirrupZone>? ProvidedStirrups { get; init; }
    public double? ProvidedBars { get; init; }
    /// <summary>The diameter (m), the bars on each face and the lap of the starter bars (m) of the column type's bars, null where the type gives none; the lap also where its bars end in hooks, with none to lap.</summary>
    public double? ProvidedBarDiameter { get; init; }
    public int? ProvidedBarsPerFace { get; init; }
    public double? ProvidedLap { get; init; }
    /// <summary>The bars (m²) the rebar module gives the bottom and the top face of a beam, for 7.4.2(2)'s As,prov in F3; null where none are given.</summary>
    public double? ProvidedBottom { get; init; }
    public double? ProvidedTop { get; init; }
    /// <summary>
    /// The effective span (m) of the bending plane where it is more than the piece: the pieces a support placed on the bar cut it into,
    /// when that support holds nothing along the bending direction. 0 reads the piece as the span.
    /// </summary>
    public double BendingSpan { get; init; }
    /// <summary>True where the member carries partitions liable to be damaged by its deflection, which 7.4.2(2)'s F2 for a long span asks for.</summary>
    public bool Partitions { get; init; }
    /// <summary>The span system's key (<see cref="DesignSettings.Systems"/>): what <see cref="SystemK"/> and Table 7.2.2.a are read by; null where the caller names none.</summary>
    public string? SystemKey { get; init; }
    public bool IsFlatSlab => SystemKey == "flat";
    /// <summary>The joint a beam's 6.2.5 check is made on, when its design values name one.</summary>
    public BeamJoint? Joint { get; init; }
    public string LengthsSource { get; init; } = "";
    /// <summary>Whether <see cref="L0Y"/> or <see cref="L0Z"/> is 5.8.3.2's, from the column's end restraints.</summary>
    public bool FromRestraints { get; init; }
    /// <summary>
    /// The effective flange width of 5.3.2.1 for sagging bending (m): the slab the beam carries as its compression flange and
    /// the beam's own l0, or 0 when it is a plain rectangle. Hogging, shear, VRd,c, As,min and the depth ratio stay on <see cref="B"/>.
    /// </summary>
    public double Beff { get; init; }
    /// <summary>For a cantilever, the end it is fixed to: true for its i end (false for j), where 7.4.3's deflection is measured from.</summary>
    public bool CantileverFixedAtStart { get; init; } = true;
    /// <summary>False when neither end identifies the cantilever's fixed root; calculated deflection is then not verified.</summary>
    public bool CantileverRootKnown { get; init; } = true;
    /// <summary>The source bar's physical length, summed over its pieces when the analysis splits it.</summary>
    public double SourceLength { get; init; }
    /// <summary>
    /// The span between what carries the beam (m), for the piece of a continuous beam at a support it runs on over: where its
    /// negative bars in a fire are laid out from (4.2.2). Null for any other member.
    /// </summary>
    public double? ContinuousSpan { get; init; }
    /// <summary>
    /// The slab's thickness over each overhang (m), the flange's hf that 6.2.4 takes, 0 where the beam carries no slab on that
    /// side (or the slab's thickness is not known), and then that junction is not checked. Kept per side: two slabs of different
    /// depths may meet one beam.
    /// </summary>
    public double FlangeH1 { get; init; }
    public double FlangeH2 { get; init; }
    /// <summary>The flange's two overhangs (m) either side of the web, b_eff,i of 5.3.2.1; with <see cref="B"/> they make <see cref="Beff"/>.</summary>
    public double Flange1 { get; init; }
    public double Flange2 { get; init; }
    /// <summary>The width the sagging bending takes: the flange when the slab gives one, else the web.</summary>
    public double SaggingB => Beff > B ? Beff : B;
    public double Ac => B * H;
}

/// <summary>
/// The lever arm a best practice reads (§12.12): z/d at the governing bending face and its set, or none where As,min governs
/// (<see cref="AsMinGoverns"/>), with the bending's As there and As,min (m²) for the reason.
/// </summary>
public sealed record LeverArmReading(double? Ratio, ForceSet Set, bool AsMinGoverns, double As, double AsMin);

/// <summary>
/// A stretch of a bar (m from its i end), the Asw/s (m²/m) its type's stirrups give there and their step (m; 0 where not known,
/// and then their spacing is not checked). In a beam they are one closed link of two legs.
/// </summary>
public sealed record StirrupZone(double From, double To, double AswS, double Step = 0);

/// <summary>
/// A beam's joint between concretes cast at different times (6.2.5): its surface (<see cref="JointShear.Surfaces"/>), its width
/// bi (m) and the fck of the other concrete (Pa); the check takes the weaker of that and the member's.
/// </summary>
public sealed record BeamJoint(string Surface, double Width, double Fck);

/// <summary>
/// What a concrete member needs: bottom and top bars (beams), the bars all round (columns), the stirrups and each side face's
/// bars (m², m²/m), torsion's longitudinal steel shared among them.
/// </summary>
public sealed record Required(double Bottom, double Top, double Total, double Stirrups, double Side = 0);

/// <summary>The checks of a reinforced concrete beam or column (§12.3) and the reinforcement it needs.</summary>
public static class ConcreteMembers
{
    static double Cm2(double m2) => m2 * 1e4;

    /// <summary>A torsion moment (kN·m) up to this is taken as none, so the solver's rounding adds no Torsion row.</summary>
    const double TorsionNoise = 0.01;

    /// <summary>The norm and edition the member's clauses are cited against: the project's NDP profile's own (<see cref="ConcreteNdp.Norm"/>).</summary>
    static string NormOf(ConcreteMember m) => m.C.Ndp.Norm;

    /// <summary>
    /// A beam's or column's rows when its section is no deeper than its cover and bars (the cover from the design, EN 1992-1-1 4.4.1,
    /// can take it all), or null when it has a depth to work at. The rows stay, not verified, where bars worked out at a negative
    /// depth and a shear that passes would read as a member that is fine; a column's depth is its shorter side's.
    /// </summary>
    public static List<Check>? NoDepth(ConcreteMember m)
    {
        var d = (m.Column ? Math.Min(m.B, m.H) : m.H) - m.C.Edge;
        if (d > 1e-6) return null;
        var N = NormOf(m);
        var c = m.C;
        var depth = new Shown[] { new("d", d * 1000, "mm") };
        var shallow = $"The section ({F(m.B * 1000, "0.###")} × {F(m.H * 1000, "0.###")} mm) is too shallow for its cover and bars (cover {F(c.Cover * 1000, "0.###")} mm, stirrup {F(c.Stirrup * 1000, "0.###")} mm, bar {F(c.Bar * 1000, "0.###")} mm): "
            + $"the effective depth is {F(d * 1000, "0.###")} mm, so there is no depth to ";
        Check Row(string key, string name, string clause, string what) => new(key, name, clause, 0, depth, shallow + what + ": the row is not verified.", false);
        return m.Column
            ? [Row("concrete.column", "Axial force and biaxial bending", $"{N} 5.8.8, 6.1, 5.39, 9.5.2", "design the bars at"), Row("concrete.shear", "Shear (stirrups)", $"{N} 6.2.2, 6.2.3, 9.5.3", "check the shear at")]
            : [Row("concrete.bending", "Bending reinforcement", $"{N} 6.1, 9.2.1.1", "design the bars at"), Row("concrete.shear", "Shear (stirrups)", $"{N} 6.2.2, 6.2.3, 9.2.2", "check the shear at"),
               Row("concrete.deflection", "Deflection (span/depth)", $"{N} 7.4.2, eq. 7.16", "check the span/depth at")];
    }

    public static (List<Check> Checks, Required Need) Check(ConcreteMember m, IReadOnlyList<ForceSet> sets, IReadOnlyList<ForceSet>? quasiPermanent = null, string? exposureClass = null, double fireResistance = 0)
    {
        var N = NormOf(m);
        var need = new double[6]; // bottom, top, total, stirrups, side, torsion's longitudinal steel
        var twisted = sets.Any(f => f.Sections.Any(s => Math.Abs(s.T) > TorsionNoise));
        var checks = Worst(sets, f => m.Column ? Column(m, f, need, twisted, quasiPermanent) : Beam(m, f, need, twisted));
        var c = m.C;
        if (!m.Column)
        {
            // Span/depth (7.4.2) with the bars the bending needs (ρ) and the compression bars (ρ′), against the actual L/d.
            var d = m.H - c.Edge;
            // 7.4.2(2): ρ and σs at mid-span, at the support for a cantilever; a member whose span system is not named reads the face
            // that needs more steel, as the check did before.
            var bottom = BottomFace(m, sets, need);
            var (rho, rho2) = ((m.SystemKey == null ? Math.Max(need[0], need[1]) : need[bottom ? 0 : 1]) / (m.B * d), 0.0);
            // ρ stays on the web, as the check always took it, so a flange lowers a T beam's limit twice: through ρ and through F1.
            // PD 6687 takes ρ on the area above the steel instead.
            var f1 = m.Beff > m.B ? ConcreteDesign.WideFlangeFactor(m.Beff / m.B, c.Ndp) : 1.0;
            var span = Math.Max(m.L, m.BendingSpan);
            var f2 = ConcreteDesign.LongSpanFactor(span, m.IsFlatSlab, m.Partitions);
            var (sigmaS, fromMoments) = ServiceSteel(m, sets, quasiPermanent, need, bottom);
            var f3 = ConcreteDesign.SteelStressFactor(sigmaS, c.Ndp);
            var limit = ConcreteDesign.SpanDepth(rho, rho2, c.FckMpa, m.SystemK) * f1 * f2 * f3;
            var actual = span / d;
            var values = new List<Shown>
            {
                new("L/d", actual, ""), new("limit", limit, ""), new("K", m.SystemK, ""), new("ρ", rho * 100, "%"), new("ρ0", Math.Sqrt(c.FckMpa) * 0.1, "%"),
                new("F1", f1, ""), new("F2", f2, ""), new("F3", f3, ""), new("σs", sigmaS, "MPa"),
            };
            // The guide's pre-sizing reading, beside the limit: the utilisation is the formula's, which reads the concrete's strength.
            if (c.Ndp.SpanDepthTable?.Reading(m.SystemKey, rho) is { } printed) values.Add(new("Table 7.2.2.a", printed, ""));
            var steel = fromMoments ? "σs from Mqp/MEd" : "σs by eq. 7.17";
            var bars = (bottom ? m.ProvidedBottom : m.ProvidedTop) is > 0 ? "" : ", no bars laid";
            checks.Add(new Check("concrete.deflection", "Deflection (span/depth)", $"{N} 7.4.2, eq. 7.16", actual / limit, values,
                $"{m.System} (Table 7.4N); F1 flange, F2 long span, F3 steel stress (7.4.2(2)); {steel}{bars}."));
            if (m.ProvidedStirrups is { Count: > 0 } ps) checks.Add(StirrupsProvided(m, sets, ps));
            if (quasiPermanent is { Count: > 0 })
            {
                var stations = new List<CrackStation>();
                var crack = CrackControl(m, quasiPermanent, need, exposureClass, stations);
                checks.Add(crack);
                if (crack.Done && c.Ndp.CrackControlTables is { } tables
                    && CrackTables(m, stations, (exposureClass ?? DesignSettings.DefaultExposure).Trim().ToUpperInvariant(), tables) is { } table)
                    checks.Add(table);
                checks.Add(CalculatedDeflection(m, quasiPermanent, need));
            }
        }
        else if (m.ProvidedBars is { } pb)
        {
            // With no axial check only As,min is known, which says nothing about whether the bars are enough.
            var open = checks.Any(x => x is { Key: "concrete.column", Done: false });
            checks.Add(new Check("concrete.barsProvided", "Bars provided", $"{N} 6.1, 5.8.8", open ? 0 : (need[2] + need[5]) / pb,
                [new(open ? "As,min" : "As required", Cm2(need[2] + need[5]), "cm²"), new("As provided", Cm2(pb), "cm²")],
                open ? "Not verified: the axial check found no effective length, so only As,min is known." : "From the type's bars (the rebar module's settings).", !open));
        }
        if (fireResistance > 0)
        {
            var r = (int)Math.Ceiling(fireResistance);
            checks.Add(FireResistance.Member(m, r, m.Column ? m.ProvidedBars ?? need[2] : need[0], sets));
            // need[1] is the most top steel the piece needs, which is at the support it reaches.
            if (m.ContinuousSpan is { } span && FireResistance.NegativeBars(r, span, need[1], c) is { } negatives)
                checks.Add(negatives);
        }
        checks.Add(BarAnchorages(m, need));
        checks.Add(BarLaps(m, need));
        // 6.3.2(3): torsion's longitudinal steel goes round uk, on top of what bending and axial force need: each face takes the
        // share of its side of the wall's centre line.
        var (bottomBars, topBars, total, side) = (need[0], need[1], need[2], need[4]);
        if (need[5] > 0 && ConcreteDesign.ThinWall(m.B, m.H, c) is { } wall)
        {
            var across = m.Column ? 0 : need[5] * (m.B - wall.Tef) / wall.Uk;
            bottomBars += across;
            topBars += across;
            total += m.Column ? need[5] : 2 * across;
            side += m.Column ? 0 : need[5] * (m.H - wall.Tef) / wall.Uk;
        }
        return (checks, new Required(bottomBars, topBars, total, need[3], side));
    }

    /// <summary>
    /// Torsion with shear (6.3.2) at every section that carries it: the row shows the section where eq. 6.29 is used most, and
    /// the steel is the most any section asks, added to <paramref name="need"/>. Null where the combination twists nowhere.
    /// </summary>
    static Check? Torsion(ConcreteMember m, ForceSet f, double bw, Func<Section, (double VEd, double VRdc)> shear, double[] need)
    {
        var N = NormOf(m);
        var c = m.C;
        var d = m.H - c.Edge;
        var clause = $"{N} 6.3.2, 9.2.3";
        var twisted = f.Sections.Where(s => Math.Abs(s.T) > TorsionNoise).ToList();
        if (twisted.Count == 0) return null;
        (ConcreteDesign.TorsionReading R, Section At, double VEd, double VRdc)? worst = null;
        double atS = 0, asl = 0, aswS = 0;
        var minimum = true;
        foreach (var s in twisted)
        {
            var (vEd, vRdc) = shear(s);
            if (ConcreteDesign.Torsion(s.T, vEd, vRdc, m.B, m.H, bw, d, c) is not { } r)
                return new Check("concrete.torsion", "Torsion", clause, 0, [new("TEd", f.MaxAbs(3), "kN·m")],
                    "The thin wall of 6.3.2(1), at least twice the bars' axis distance, is as thick as the section: torsion is not verified.", false) { X = s.X };
            if (worst is not { } w || r.Utilisation > w.R.Utilisation) worst = (r, s, vEd, vRdc);
            (atS, asl, aswS) = (Math.Max(atS, r.AtS), Math.Max(asl, r.AslSum), Math.Max(aswS, r.AswS));
            minimum &= r.MinimumOnly;
        }
        var (g, at, v, rc) = worst!.Value;
        need[3] = Math.Max(need[3], aswS);
        need[5] = Math.Max(need[5], asl);
        List<Shown> values =
            [new("TEd", Math.Abs(at.T), "kN·m"), new("VEd", v, "kN"), new("cot θ", g.CotTheta, ""), new("TRd,max", g.TRdMax, "kN·m"), new("VRd,max", g.VRdMax, "kN"),
             new("TRd,c", g.TRdc, "kN·m"), new("VRd,c", rc, "kN"), new("tef", g.Tef * 1000, "mm"), new("Ak", g.Ak, "m²"), new("uk", g.Uk, "m")];
        // A section that is too small has no steel that would do: zeros would read as none needed.
        if (g.Utilisation <= 1)
            values.AddRange([new("At/s", Cm2(atS), "cm²/m"), new("ΣAsl", Cm2(asl), "cm²"), new("Asw/s", Cm2(aswS), "cm²/m"), new("s,max", ConcreteDesign.TorsionLinkSpacing(m.B, m.H, d) * 1000, "mm")]);
        return new Check("concrete.torsion", "Torsion", clause, g.Utilisation, values,
            (g.Utilisation > 1
                ? "TEd/TRd,max + VEd/VRd,max > 1 at the least cot θ (6.29): the section is too small. "
                : minimum
                    ? "TEd/TRd,c + VEd/VRd,c ≤ 1: minimum reinforcement only (6.31). "
                    : "Closed links no more than s,max apart: At/s in each leg, Asw/s in both with the shear's (9.2.3). ΣAsl goes round the section, a bar in each corner, 350 mm apart at most. ")
            + "Utilisation: 6.29 at the least cot θ. A rectangle without flanges; ΣAsl not reduced in compression (6.3.2(3)). "
            + "Compatibility torsion may be left to minimum reinforcement (6.3.1(2)).") { X = at.X };
    }

    /// <summary>
    /// One row of bars the bond checks read: its name, its diameter (m), the stress σsd it carries (kN/m²), its bond condition and the
    /// cover cd of Figure 8.3 (m); a column's row also names how many bars stand on a face.
    /// </summary>
    sealed record BarRow(string Name, double Phi, double SigmaSd, BondCondition Bond, double Cd, int PerFace);

    /// <summary>
    /// The rows of bars a member's bond checks read. A beam's bottom bars lie in good bond and its top bars where Figure 8.2 puts
    /// them (poor in a member over 250 mm deep, the bars' axis one <see cref="ConcreteValues.Edge"/> from the top), at the project's φ,
    /// the bars the bending needs counted whole in one layer across the web; a beam has no provided area, so they carry fyd. A column's
    /// bars stand upright, in good bond, at the type's φ and bars per face when it gives them (and at the share of fyd its provided
    /// area leaves), else at the project's φ and as many whole bars as the design needs, all round the section.
    /// </summary>
    static List<BarRow> BarRows(ConcreteMember m, double[] need)
    {
        var c = m.C;
        var cover = c.Cover + c.Stirrup;
        if (m.Column)
        {
            var phi = m.ProvidedBarDiameter ?? c.Bar;
            var bar = Math.PI * phi * phi / 4;
            var perFace = m.ProvidedBarsPerFace ?? Math.Max(2, (int)Math.Ceiling((need[2] + need[5]) / bar / 4) + 1);
            var sigma = BarAnchorage.StressOf(c.Fyd, need[2] + need[5], m.ProvidedBars ?? 0);
            return [new("column bars", phi, sigma, BondCondition.Good, BarAnchorage.Cd(Math.Min(m.B, m.H), cover, phi, perFace), perFace)];
        }
        BarRow Face(string name, double area, BondCondition bond)
        {
            var count = Math.Max(2, (int)Math.Ceiling(area / (Math.PI * c.Bar * c.Bar / 4)));
            return new(name, c.Bar, c.Fyd, bond, BarAnchorage.Cd(m.B, cover, c.Bar, count), count);
        }
        return [Face("bottom", need[0], BarAnchorage.Condition(0, m.H, m.H - c.Edge)), Face("top", need[1], BarAnchorage.Condition(0, m.H, c.Edge))];
    }

    static string BondName(BondCondition b) => b == BondCondition.Good ? "good bond" : "poor bond";

    /// <summary>
    /// The anchorage the member's bars need, 8.4.4: lb,rqd at the stress they carry and lbd, straight, and for a beam also with a bend
    /// (α1 = 0.7 where cd is over 3 φ); a column's bars are taken in compression too, where α1, α2, α3 and α5 are 1, the longer of the
    /// two. It lists the lengths to detail from the face of the support; the support's depth is not read from the model, so the row
    /// is not verified against it.
    /// </summary>
    static Check BarAnchorages(ConcreteMember m, double[] need)
    {
        var (c, N) = (m.C, NormOf(m));
        var rows = BarRows(m, need);
        var values = new List<Shown> { new("φ", rows[0].Phi * 1000, "mm") };
        foreach (var r in rows)
        {
            var straight = BarAnchorage.Design(r.Phi, r.Cd, r.SigmaSd, c, r.Bond);
            values.Add(new($"σsd {r.Name}", r.SigmaSd / 1000, "N/mm²"));
            values.Add(new($"cd {r.Name}", r.Cd * 1000, "mm"));
            values.Add(new($"lb,rqd {r.Name}", straight.LbRqd * 1000, "mm"));
            if (m.Column)
            {
                var compressed = BarAnchorage.Design(r.Phi, r.Cd, r.SigmaSd, c, r.Bond, compression: true);
                values.Add(new($"lbd {r.Name}, tension", straight.Lbd * 1000, "mm"));
                values.Add(new($"lbd {r.Name}, compression", compressed.Lbd * 1000, "mm"));
            }
            else
            {
                var bend = BarAnchorage.Design(r.Phi, r.Cd, r.SigmaSd, c, r.Bond, BarEnd.Bend);
                values.Add(new($"lbd {r.Name}, straight", straight.Lbd * 1000, "mm"));
                values.Add(new($"lbd {r.Name}, bend", bend.Lbd * 1000, "mm"));
            }
        }
        var bonds = string.Join(", ", rows.Select(r => $"{r.Name}: {BondName(r.Bond)}"));
        return new Check("concrete.anchorage", "Anchorage length of the bars", $"{N} 8.4.2–8.4.4", 0, values,
            $"lbd = α lb,rqd ≥ lb,min from the face of the support (eq. 8.4, 8.6); {bonds}. "
            + (m.Column ? (m.ProvidedBars != null ? "σsd is fyd As,req/As,prov of the type's bars. " : "The type gives no bars: σsd = fyd, the project's φ. ")
                : "σsd = fyd: the beam's bars are not given, so they are taken fully stressed, the project's φ, a single layer. ")
            + "α3 = α5 = 1, cd the least of the cover and half the bars' pitch. The support's depth is not read from the model: the length is to be detailed, not verified.", false);
    }

    /// <summary>
    /// The lap the member's bars need, 8.7.3: l0 = α1 α2 α3 α5 α6 lb,rqd ≥ l0,min (eqs. 8.10 and 8.11). A column's starter bars lap all at one
    /// floor (ρ1 over 50 %, α6 = 1.5) and are taken in compression, which is the longer of the two because α2 only shortens a tension lap;
    /// the check is l0 over the lap the type gives them, the transverse reinforcement of 8.7.4 beside it. A beam's laps are not placed by
    /// the model, so it lists l0 at 50 % and over 50 % lapped, not verified.
    /// </summary>
    static Check BarLaps(ConcreteMember m, double[] need)
    {
        var (c, N) = (m.C, NormOf(m));
        var rows = BarRows(m, need);
        var values = new List<Shown> { new("φ", rows[0].Phi * 1000, "mm") };
        if (m.Column)
        {
            var r = rows[0];
            var lap = BarAnchorage.Lap(r.Phi, r.Cd, r.SigmaSd, c, 100, r.Bond, compression: true);
            values.Add(new("σsd", r.SigmaSd / 1000, "N/mm²"));
            values.Add(new("lb,rqd", lap.LbRqd * 1000, "mm"));
            values.Add(new("α6", lap.Alpha6, ""));
            values.Add(new("l0,min", lap.L0Min * 1000, "mm"));
            values.Add(new("l0", lap.L0 * 1000, "mm"));
            var pitch = r.PerFace > 1 ? (Math.Min(m.B, m.H) - 2 * (c.Cover + c.Stirrup) - r.Phi) / (r.PerFace - 1) : double.PositiveInfinity;
            var transverse = BarAnchorage.TransverseAtLap(r.Phi, 100, (pitch - r.Phi) / r.Phi, lap.L0, tension: false);
            if (transverse.Required) values.Add(new("ΣAst", Cm2(transverse.TotalArea), "cm²"));
            var note = "l0 = α6 lb,rqd ≥ l0,min with every bar lapped at the floor (ρ1 over 50 %), taken in compression (the longer of the two, α2 only shortens a tension lap), good bond, α3 = α5 = 1. "
                + (transverse.Required ? $"Transverse reinforcement of 8.7.4.2 at the lap: ΣAst ≥ the area of one bar, half in each outer third and one bar 4 φ outside each end{(transverse.LinksOrUBars ? ", links or U bars" : "")}. " : "");
            if (m.ProvidedLap is { } provided)
            {
                values.Add(new("lap provided", provided * 1000, "mm"));
                return new Check("concrete.lap", "Lap length of the bars", $"{N} 8.7.3, 8.7.4", lap.L0 / provided, values, note + "Over the lap of the type's starter bars (the rebar module's settings).");
            }
            return new Check("concrete.lap", "Lap length of the bars", $"{N} 8.7.3, 8.7.4", 0, values, note + "There is no lap to compare with (the type gives no bars, or its bars end in hooks, or no column stands on this one): the length is to be detailed, not verified.", false);
        }
        foreach (var r in rows)
        {
            foreach (var share in new[] { 50.0, 100.0 })
            {
                var lap = BarAnchorage.Lap(r.Phi, r.Cd, r.SigmaSd, c, share, r.Bond);
                values.Add(new($"l0 {r.Name}, {(share <= 50 ? "50 %" : "over 50 %")}", lap.L0 * 1000, "mm"));
            }
        }
        var bonds = string.Join(", ", rows.Select(r => $"{r.Name}: {BondName(r.Bond)}"));
        return new Check("concrete.lap", "Lap length of the bars", $"{N} 8.7.3, 8.7.4", 0, values,
            $"l0 = α2 α6 lb,rqd ≥ l0,min (eqs. 8.10, 8.11) of straight tension bars at σsd = fyd; {bonds}; α6 = 1.4 at 50 % lapped, 1.5 over it. "
            + "The model places no beam laps, so the lengths are to be detailed, not verified; bars of 20 mm or more with 25 % or more lapped also need the transverse reinforcement of 8.7.4.", false);
    }

    /// <summary>
    /// The face the span/depth ratio reads (7.4.2(2): ρ and σs at mid-span, at the support for a cantilever): the bottom of a span and
    /// the top of a cantilever. A member whose span system is not named reads the one that needs more steel, and where the two need
    /// the same (both only As,min, say), the one the larger ultimate moment bends, the bottom if the sagging one is at least the hogging one.
    /// </summary>
    static bool BottomFace(ConcreteMember m, IReadOnlyList<ForceSet> sets, double[] need)
    {
        var mz = sets.SelectMany(f => f.Sections).Select(x => x.Mz).DefaultIfEmpty().ToList();
        // 7.4.2(2): a span is read at mid-span, a cantilever at its support; a member whose moments never bend that face is read at the other.
        if (m.SystemKey is { } system)
        {
            var span = system != "cantilever";
            if (span && mz.Max() <= 0 && mz.Min() < 0) return false;
            if (!span && mz.Min() >= 0 && mz.Max() > 0) return true;
            return span;
        }
        if (Math.Abs(need[0] - need[1]) > 1e-9 * Math.Max(need[0], need[1])) return need[0] > need[1];
        return mz.Max() >= -mz.Min();
    }

    /// <summary>
    /// σs (MPa) for 7.4.2(2)'s F3 at the face the span/depth ratio reads (the larger of the two needs): As,req is what the bending of the
    /// ultimate moment's worst station needs, As,prov the bars the model gives that face, or with none the steel the row asks for, As,min
    /// and the compression steel of the other face included. Where the quasi-permanent forces are given, σs = fyd Mqp/MEd × As,req/As,prov,
    /// the worked examples' reading of eq. 7.17 (Mqp at that same station); where they are not, or its sign is the other, eq. 7.17's own
    /// estimate. A member with no moment on the face has nothing to credit, and takes the estimate of eq. 7.17 for As,req = As,prov.
    /// The second value is true for the moments' reading.
    /// </summary>
    static (double SigmaS, bool FromMoments) ServiceSteel(ConcreteMember m, IReadOnlyList<ForceSet> sets, IReadOnlyList<ForceSet>? quasi, double[] need, bool bottom)
    {
        var sign = bottom ? 1.0 : -1.0;
        var worst = sets.SelectMany(f => f.Sections).Select(s => (M: sign * s.Mz, s.X)).DefaultIfEmpty().MaxBy(t => t.M);
        var provided = (bottom ? m.ProvidedBottom : m.ProvidedTop) is > 0 and { } given ? given : need[bottom ? 0 : 1];
        // As,min is a floor on the bars, not what the bending needs: a lightly loaded member's bars are chosen for it, and 7.17 credits them.
        var asReq = worst.M > 0 ? ConcreteDesign.Bending(worst.M, bottom ? m.SaggingB : m.B, m.H - m.C.Edge, m.C.Edge, m.C).As : 0;
        if (asReq <= 0 || provided <= 0) return (ConcreteDesign.SteelStressEq717(m.C.FykMpa, 1, 1), false);
        if (quasi is { Count: > 0 } && quasi.Max(f => sign * f.At(worst.X).Mz) is var mqp and > 0)
            return (ConcreteDesign.ServiceSteelStress(ConcreteDesign.SteelStressSu(m.C.FydMpa, mqp, worst.M), asReq, provided), true);
        return (ConcreteDesign.SteelStressEq717(m.C.FykMpa, asReq, provided), false);
    }

    /// <summary>A station whose quasi-permanent moment gave a crack width: its result, the tension steel it was read with, and where it is.</summary>
    sealed record CrackStation(ConcreteDesign.CrackWidthResult R, double AsT, bool Bottom, ForceSet Set, double X, double Mqp);

    /// <summary>A cracked station's reading of Tables 7.1.3.a and b: its utilisation, the bars it counts and the tables' reading.</summary>
    sealed record TableRead(double Utilisation, int Bars, CrackControlTables.BarReading Reading);

    /// <summary>
    /// A beam's crack width under the quasi-permanent SLS combinations (EN 1992-1-1 7.3.4): the steel stress on the cracked
    /// section from each station's Mqp, with the tension bars the bending check needs (at least As,min) at that face, against
    /// Table 7.1N's wmax of the exposure class. The worst station and combination govern. Axial tension is not in the bending-only
    /// section, and invalid geometry is not a pass: either leaves the row not verified. Each station that gives a width is also
    /// listed in <paramref name="stations"/>, for the crack-control row of Tables 7.1.3.a and b.
    /// </summary>
    static Check CrackControl(ConcreteMember m, IReadOnlyList<ForceSet> quasi, double[] need, string? exposureClass, List<CrackStation> stations)
    {
        var N = NormOf(m);
        var c = m.C;
        var exposure = (exposureClass ?? DesignSettings.DefaultExposure).Trim().ToUpperInvariant();
        // Axial tension below 0.1% of fctm's gross force is solver noise; any larger tension invalidates the bending-only row.
        var tensionLimit = 1e-3 * c.Fctm * 1000 * m.B * m.H;
        (double N, ForceSet Set, double X)? tension = null;
        foreach (var q in quasi)
            foreach (var s in q.Sections)
                if (s.N > tensionLimit && (tension is not { } t || s.N > t.N)) tension = (s.N, q, s.X);
        var d = m.H - c.Edge;
        var cover = c.Cover + c.Stirrup;
        (double My, ForceSet Set, double X)? weak = null;
        foreach (var q in quasi)
            foreach (var s in q.Sections)
                if (Math.Abs(s.My) > 1e-6 && (weak is not { } wm || Math.Abs(s.My) > Math.Abs(wm.My)))
                    weak = (s.My, q, s.X);
        if (d <= 0 || m.B <= 0 || m.H <= 0 || c.Bar <= 0 || !double.IsFinite(need[0]) || !double.IsFinite(need[1]))
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("d", d * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Quasi-permanent combination (slsq); exposure class {exposure}. Effective depth or section geometry is not positive, or no usable tension steel; crack width is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name, X = 0 };
        if (weak is { } wkMy)
        {
            var weakValues = new List<Shown> { new("My", wkMy.My, "kN·m"), new("wmax", c.Ndp.WmaxOf(exposure), "mm") };
            if (tension is { } tw) weakValues.Add(new("N tension", tw.N, "kN"));
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0, weakValues,
                $"Quasi-permanent combination (slsq); exposure class {exposure}. Weak-axis bending (My = {Checks.F(wkMy.My, "0.###")} kN·m) is present and the bending-only crack check covers Mz only, so it is not verified.", false)
                { Combination = wkMy.Set.Key, CombinationName = wkMy.Set.Name, X = wkMy.X };
        }
        (ConcreteDesign.CrackWidthResult R, double Mqp, ForceSet Set, double X, bool Bottom)? best = null;
        (ForceSet Set, double X)? rejected = null;
        var anyMoment = false;
        foreach (var q in quasi)
            foreach (var s in q.Sections)
            {
                if (Math.Abs(s.Mz) < 1e-9) continue;
                anyMoment = true;
                var bottom = s.Mz > 0;
                var asT = bottom ? need[0] : need[1];
                var asC = bottom ? need[1] : need[0];
                var mqp = Math.Abs(s.Mz);
                if (ConcreteDesign.CrackWidth(m.B, m.H, d, c.Edge, asT, asC, mqp, cover, c.Bar, exposureClass, c) is not { } cw) { rejected ??= (q, s.X); continue; }
                stations.Add(new CrackStation(cw, asT, bottom, q, s.X, mqp));
                var take = best is not { } b || cw.Utilisation > b.R.Utilisation + 1e-12
                    || (Math.Abs(cw.Utilisation - b.R.Utilisation) <= 1e-12 && mqp > b.Mqp);
                if (take) best = (cw, mqp, q, s.X, bottom);
            }
        if (rejected is { } rj)
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("d", d * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Quasi-permanent combination (slsq); exposure class {exposure}. A demanded station has an invalid effective depth or no usable tension steel; crack width is not verified.", false)
                { Combination = rj.Set.Key, CombinationName = rj.Set.Name, X = rj.X };
        if (best is not { } w)
        {
            if (!anyMoment)
            {
                if (tension is { } tn)
                    return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                        [new("N tension", tn.N, "kN"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                        $"Quasi-permanent combination (slsq); exposure class {exposure}. Axial tension (N = {Checks.F(tn.N, "0.###")} kN) is present and the bending-only crack check does not include it, so it is not verified.", false)
                        { Combination = tn.Set.Key, CombinationName = tn.Set.Name, X = tn.X };
                return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                    [new("wk", 0, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                    $"Quasi-permanent combination (slsq); exposure class {exposure}. No station had a quasi-permanent moment to read.");
            }
            return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", 0,
                [new("d", d * 1000, "mm"), new("wmax", c.Ndp.WmaxOf(exposure), "mm")],
                $"Quasi-permanent combination (slsq); exposure class {exposure}. Effective depth or section geometry is not positive, or no usable tension steel; crack width is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name, X = 0 };
        }
        var r = w.R;
        var values = new List<Shown>
        {
            new("Mqp", w.Mqp, "kN·m"), new("wk", r.Wk * 1000, "mm"), new("wmax", r.Wmax * 1000, "mm"),
            new("σs", r.SigmaS / 1000, "MPa"), new("x", r.X * 1000, "mm"), new("hc,ef", r.HcEff * 1000, "mm"),
            new("ρp,eff", r.RhoEff * 100, "%"), new("s", r.Spacing * 1000, "mm"), new("sr,max", r.SrMax * 1000, "mm"), new("εsm−εcm", r.EpsDiff * 1e3, "‰"),
            new("Mcr", r.Mcr, "kN·m"), new("As", Cm2(w.Bottom ? need[0] : need[1]), "cm²"),
        };
        var note = $"Quasi-permanent combination (slsq); exposure class {exposure} (wmax {Checks.F(r.Wmax * 1000, "0.###")} mm, Table 7.1N). "
            + $"{(w.Bottom ? "Bottom" : "Top")} tension, {m.B:0.###} × {m.H:0.###} m; As the bars the bending check needs (at least As,min); "
            + (r.Cracked ? (r.WideSpacing ? "wide bar spacing: eq. 7.14." : "cracked transformed section (7.3.4).") : "Mqp ≤ Mcr: uncracked.");
        if (tension is { } tx)
        {
            values.Add(new("N tension", tx.N, "kN"));
            note += $" Axial tension (N = {Checks.F(tx.N, "0.###")} kN) is present; the bending-only crack check does not include it, so the row is not verified.";
        }
        return new Check("concrete.crack", "Crack width", $"{N} 7.3.4, Table 7.1N", r.Utilisation, values, note, tension is null)
            { Combination = w.Set.Key, CombinationName = w.Set.Name, X = w.X };
    }

    /// <summary>
    /// Crack control without calculation (7.1.3, Tables 7.1.3.a and 7.1.3.b), for cracks caused by loads: a station's design bars pass
    /// when their diameter is at most Table 7.1.3.a's largest for the steel's stress σs under the quasi-permanent combination, or when
    /// the spacing between their centres is at most Table 7.1.3.b's. The guide lets either table be used, so the row takes the lower
    /// of the two utilisations. Both tables are read at wk = wmax of the exposure class, which they must print, and at the row at or
    /// above σs (<see cref="CrackControlTables.DiameterRow"/>), since the guide gives no rule between two rows. A station with no
    /// limit from either table is not verified. Null where no station cracks or has a crack width to read.
    /// </summary>
    static Check? CrackTables(ConcreteMember m, IReadOnlyList<CrackStation> stations, string exposure, CrackControlTables tables)
    {
        if (stations.Count == 0) return null;
        var N = NormOf(m);
        var c = m.C;
        var clause = $"{N} 7.1.3, Tables 7.1.3.a and 7.1.3.b";
        const string name = "Crack control without calculation";
        var wmax = c.Ndp.WmaxOf(exposure);
        if (!tables.HasWidth(wmax))
            return new Check("concrete.crackTable", name, clause, 0, [new("wmax", wmax, "mm")],
                $"Exposure class {exposure}: wmax {Checks.F(wmax, "0.###")} mm is not a width Tables 7.1.3.a and b print (0.4, 0.3 or 0.2 mm), so the bar limits are not read; not verified.", false);
        var phi = c.Bar * 1000;
        // The bars' centres run across the width inside the links: b less the links' cover on both sides.
        var width = (m.B - 2 * (c.Cover + c.Stirrup)) * 1000;
        var readings = new List<(TableRead T, CrackStation S)>();
        foreach (var st in stations)
        {
            if (!st.R.Cracked) continue;
            var bars = (int)Math.Ceiling(st.AsT / (Math.PI * c.Bar * c.Bar / 4) - 1e-9);
            var reading = tables.ReadBars(st.R.SigmaS / 1000, phi, bars, width, wmax);
            if (reading.Utilisation is not { } u)
                return new Check("concrete.crackTable", name, clause, 0, [new("σs", reading.Sigma, "MPa"), new("wmax", wmax, "mm")],
                    $"Quasi-permanent combination (slsq); exposure class {exposure}. At σs {Checks.F(reading.Sigma, "0.#")} MPa the tables give neither a bar diameter nor a spacing "
                    + $"the {bars} bars of Ø{Checks.F(phi, "0.#")} mm meet (or the bars do not fit one layer, or there are fewer than two); not verified.", false);
            readings.Add((new TableRead(u, bars, reading), st));
        }
        if (readings.Count == 0)
            return new Check("concrete.crackTable", name, clause, 0, [new("wmax", wmax, "mm")],
                $"Quasi-permanent combination (slsq); exposure class {exposure}. No station cracks under its quasi-permanent moment (Mqp ≤ Mcr), so the bar limits are not read.");
        var (g, gs) = readings.MaxBy(r => r.T.Utilisation);
        static string Printed(double? v) => v is { } x ? Checks.F(x, "0.#") : "—";
        var t = g.Reading;
        var values = new List<Shown> { new("σs", t.Sigma, "MPa"), new("wmax", wmax, "mm"), new("φ", phi, "mm"), new("n", g.Bars, "") };
        if (t.PhiMax is { } pmg) values.Add(new("φmax", pmg, "mm"));
        if (t.Spacing is { } spg) values.Add(new("s", spg, "mm"));
        if (t.SpacingMax is { } smg) values.Add(new("smax", smg, "mm"));
        var note = $"Quasi-permanent combination (slsq); exposure class {exposure}, wmax {Checks.F(wmax, "0.#")} mm. {(gs.Bottom ? "Bottom" : "Top")} tension, "
            + $"{g.Bars} bars of Ø{Checks.F(phi, "0.#")} mm at σs {Checks.F(t.Sigma, "0.#")} MPa, read at the row of {Printed(t.DiameterRow)} N/mm² in Table 7.1.3.a (largest bar {Printed(t.PhiMax)} mm) "
            + $"and of {Printed(t.SpacingRow)} N/mm² in Table 7.1.3.b (largest spacing {Printed(t.SpacingMax)} mm; the bars {Printed(t.Spacing)} mm between centres). "
            + "Either table passes the bars, so the row takes the lower utilisation; the row at or above σs is read, as the tables print no rule between rows. "
            + "The bar size is the table's as printed, not adjusted for fct,eff and the section's depth as EN 1992-1-1 eq. 7.6N adjusts φ*s, and the minimum steel of 7.3.2 the tables presume is not checked here.";
        return new Check("concrete.crackTable", name, clause, g.Utilisation, values, note)
            { Combination = gs.Set.Key, CombinationName = gs.Set.Name, X = gs.X };
    }

    /// <summary>
    /// A beam's deflection by calculation under the quasi-permanent SLS combinations (EN 1992-1-1 7.4.3): at each station along
    /// the member the curvature interpolates between the uncracked and fully cracked transformed sections (ζ = 1 − β(Mcr/M)²,
    /// eqs. 7.18-7.19) with the effective modulus Ec,eff = Ecm/(1 + φ) (eq. 7.20), integrated along the member relative to its ends
    /// (or from the fixed end of a cantilever) and compared with L/250 of 7.4.1(4). The tension steel is the bars the bending
    /// check needs at the face in tension (at least As,min). Axial tension and invalid geometry leave the row not verified.
    /// </summary>
    static Check CalculatedDeflection(ConcreteMember m, IReadOnlyList<ForceSet> quasi, double[] need)
    {
        var N = NormOf(m);
        var c = m.C;
        var d = m.H - c.Edge;
        var d2 = c.Edge;
        var cantilever = m.System == "cantilever";
        var physicalLength = m.SourceLength > 0 ? m.SourceLength : m.L;
        var split = m.SourceLength > 0 && m.SourceLength > m.L + 1e-6;
        var span = cantilever ? 2 * physicalLength : physicalLength;
        var limitOver = c.Ndp.DeflectionLimit;
        var limit = span / limitOver;
        var tensionLimit = 1e-3 * c.Fctm * 1000 * m.B * m.H;
        (double N, ForceSet Set, double X)? tension = null;
        (double My, ForceSet Set, double X)? weak = null;
        foreach (var q in quasi)
            foreach (var s in q.Sections)
            {
                if (s.N > tensionLimit && (tension is not { } t || s.N > t.N)) tension = (s.N, q, s.X);
                if (Math.Abs(s.My) > 1e-6 && (weak is not { } wm || Math.Abs(s.My) > Math.Abs(wm.My))) weak = (s.My, q, s.X);
            }
        if (d <= 0 || d2 < 0 || m.B <= 0 || m.H <= 0 || need[0] <= 0 || need[1] <= 0 || !double.IsFinite(need[0]) || !double.IsFinite(need[1]))
            return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                [new("d", d * 1000, "mm"), new("limit", limit * 1000, "mm")],
                $"Quasi-permanent combination (slsq); effective depth or section geometry is not positive, or no usable tension steel; deflection is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name };
        if (cantilever && !m.CantileverRootKnown)
            return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                [new("limit", limit * 1000, "mm")],
                $"Quasi-permanent combination (slsq); the cantilever's restrained end is not identified, so calculated deflection is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name };
        if (split)
            return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                [new("L", physicalLength, "m"), new("piece", m.L, "m"), new("limit", limit * 1000, "mm")],
                $"Quasi-permanent combination (slsq); the source beam ({Checks.F(physicalLength, "0.###")} m) is split into pieces, so calculated deflection over the whole span is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name };
        if (weak is { } wkMy)
        {
            var weakValues = new List<Shown> { new("My", wkMy.My, "kN·m"), new("limit", limit * 1000, "mm") };
            if (tension is { } tw) weakValues.Add(new("N tension", tw.N, "kN"));
            return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0, weakValues,
                $"Quasi-permanent combination (slsq). Weak-axis bending (My = {Checks.F(wkMy.My, "0.###")} kN·m) is present and the bending-only deflection check covers Mz only, so it is not verified.", false)
                { Combination = wkMy.Set.Key, CombinationName = wkMy.Set.Name, X = wkMy.X };
        }
        (double W, double X, ForceSet Set)? best = null;
        var anyMoment = false;
        var unusable = false;
        foreach (var q in quasi)
        {
            if (!q.Sections.Any(s => Math.Abs(s.Mz) > 1e-9)) continue;
            anyMoment = true;
            var bad = false;
            double CurvatureAt(double x)
            {
                var mm = q.At(x).Mz;
                if (Math.Abs(mm) < 1e-9) return 0;
                var bottom = mm > 0;
                var asT = bottom ? need[0] : need[1];
                var as2 = bottom ? need[1] : need[0];
                var r = ConcreteDesign.Curvature(m.B, m.H, d, d2, asT, as2, Math.Abs(mm), c);
                if (r == null) { bad = true; return 0; }
                return mm > 0 ? r.Curvature : -r.Curvature;
            }
            var (w, xw) = ConcreteDesign.DeflectionFromCurvature(CurvatureAt, m.L, cantilever, m.CantileverFixedAtStart);
            if (bad) { unusable = true; continue; }
            if (best is not { } b || w > b.W + 1e-12) best = (w, xw, q);
        }
        if (best is not { } wd)
        {
            if (!anyMoment && !unusable)
            {
                if (tension is { } tn)
                    return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                        [new("N tension", tn.N, "kN"), new("limit", limit * 1000, "mm")],
                        $"Quasi-permanent combination (slsq). Axial tension (N = {Checks.F(tn.N, "0.###")} kN) is present and the bending-only deflection check does not include it, so it is not verified.", false)
                        { Combination = tn.Set.Key, CombinationName = tn.Set.Name, X = tn.X };
                return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                    [new("w", 0, "mm"), new("limit", limit * 1000, "mm")],
                    $"Quasi-permanent combination (slsq). No station had a quasi-permanent moment to read.")
                    { Combination = quasi[0].Key, CombinationName = quasi[0].Name };
            }
            return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", 0,
                [new("d", d * 1000, "mm"), new("limit", limit * 1000, "mm")],
                $"Quasi-permanent combination (slsq); the section's effective depth or tension steel is not usable along the member, so deflection is not verified.", false)
                { Combination = quasi[0].Key, CombinationName = quasi[0].Name };
        }
        var gov = wd.Set.Sections.MaxBy(s => Math.Abs(s.Mz));
        var bottomFace = gov.Mz >= 0;
        var asG = bottomFace ? need[0] : need[1];
        var as2G = bottomFace ? need[1] : need[0];
        var rG = ConcreteDesign.Curvature(m.B, m.H, d, d2, asG, as2G, Math.Abs(gov.Mz), c)!;
        var phi = c.Ndp.Creep;
        var beta = c.Ndp.BetaLong;
        var values = new List<Shown>
        {
            new("w", wd.W * 1000, "mm"), new("limit", limit * 1000, "mm"), new("L", m.L, "m"),
            new("φ", phi, ""), new("β", beta, ""), new("Ec,eff", rG.EcEff / 1e6, "GPa"),
            new("Mqp", Math.Abs(gov.Mz), "kN·m"), new("Mcr", rG.Mcr, "kN·m"), new("x", rG.X * 1000, "mm"),
            new("As", Cm2(asG), "cm²"),
        };
        var note = $"Quasi-permanent combination (slsq); cracked-section curvature interpolated by 7.4.3(3) (ζ = 1 − β(Mcr/M)²), integrated along the member relative to its ends; "
            + $"creep through Ec,eff = Ecm/(1 + φ) (7.4.3(5), eq. 7.20) with φ = {Checks.F(phi, "0.###")} (the NDP profile's, default 2.0 indicative). "
            + $"Limit L/{Checks.F(limitOver, "0.#")} (7.4.1(4)){(cantilever ? " on twice the cantilever's length" : "")}; shrinkage curvature (7.4.3(6)) not included.";
        var done = tension is null;
        if (tension is { } tx)
        {
            values.Add(new("N tension", tx.N, "kN"));
            note += $" Axial tension (N = {Checks.F(tx.N, "0.###")} kN) is present; the bending-only deflection check does not include it, so the row is not verified.";
        }
        return new Check("concrete.deflectionCalc", "Deflection (by calculation)", $"{N} 7.4.3, 7.4.1", wd.W / limit, values, note, done)
            { Combination = wd.Set.Key, CombinationName = wd.Set.Name, X = wd.X };
    }

    /// <summary>
    /// The z/d a project's best practice such as z ≤ 0.95 d reads (docs/plan-fem.md §12.12): the arm of the bending design at the
    /// face and set that set the bar's bending reinforcement — the largest tension As the bending asks for over the sets, sagging
    /// on the flange or hogging on the web, as the bending check takes it — and nothing at a face whose moment is too small to
    /// need bars. Where that As stays under As,min, As,min sets the bars and no arm does, so the reading says so (<see
    /// cref="LeverArmReading.AsMinGoverns"/>, no ratio) rather than a z/d near 1 from a moment that designs nothing. Null for a
    /// column, whose bars come from strain compatibility rather than a lever arm, and for a member whose sets carry no bending
    /// moment. It reads the arm the design used (so a profile with <see cref="ConcreteNdp.LeverArmMax"/> reports its own cap)
    /// and changes nothing.
    /// </summary>
    public static LeverArmReading? LeverArmRatio(ConcreteMember m, IReadOnlyList<ForceSet> sets)
    {
        if (m.Column) return null;
        var c = m.C;
        var d = m.H - c.Edge;
        (double As, double Z, ForceSet Set)? gov = null;
        foreach (var f in sets)
        {
            void Take(double moment, double b)
            {
                if (moment <= 1e-9) return;
                var (a, _, _, z) = ConcreteDesign.Bending(moment, b, d, c.Edge, c);
                if (gov is null || a > gov.Value.As) gov = (a, z, f);
            }
            Take(Math.Max(0, f.Sections.Max(s => s.Mz)), m.SaggingB);
            Take(Math.Max(0, -f.Sections.Min(s => s.Mz)), m.B);
        }
        if (gov is not { } g) return null;
        var asMin = ConcreteDesign.MinAs(m.B, d, c);
        return g.As <= asMin + 1e-12
            ? new LeverArmReading(null, g.Set, true, g.As, asMin)
            : new LeverArmReading(g.Z / d, g.Set, false, g.As, asMin);
    }

    /// <summary>
    /// The type's stirrups against what the shear needs where each zone lies: in each zone the largest Asw/s its sections ask for
    /// (its ends' and the stations' inside it) in any combination over the zone's own Asw/s.
    /// </summary>
    static Check StirrupsProvided(ConcreteMember m, IReadOnlyList<ForceSet> sets, IReadOnlyList<StirrupZone> zones)
    {
        var N = NormOf(m);
        var req = new double[zones.Count];
        var gov = new ForceSet?[zones.Count];
        var maxStep = new double[zones.Count]; // 9.2.3(3)'s, in the zones whose torsion needs designed links; else 0
        var twisted = false;
        foreach (var f in sets)
        {
            var (bottom, top) = BeamBars(m, f);
            for (var z = 0; z < zones.Count; z++)
            {
                var (a, b) = (zones[z].From, zones[z].To);
                var r = 0.0;
                foreach (var s in f.Sections.Where(s => s.X > a && s.X < b).Append(f.At(a)).Append(f.At(b)))
                {
                    r = Math.Max(r, Math.Max(StirrupNeed(m, s, bottom, top), JointNeed(m, f, s)));
                    if (BeamTorsion(m, s, bottom, top) is not { } t) continue;
                    twisted = true;
                    r = Math.Max(r, t.Utilisation > 1 ? double.PositiveInfinity : t.AswS);
                    if (!t.MinimumOnly) maxStep[z] = ConcreteDesign.TorsionLinkSpacing(m.B, m.H, m.H - m.C.Edge);
                }
                if (r > req[z] || gov[z] == null) (req[z], gov[z]) = (r, f);
            }
        }
        var u = zones.Select((z, i) => Math.Max(z.AswS > 0 ? req[i] / z.AswS : 99, maxStep[i] > 0 ? z.Step / maxStep[i] : 0)).ToArray();
        var w = Array.IndexOf(u, u.Max());
        var values = new List<Shown>();
        for (var i = 0; i < zones.Count; i++)
        {
            var label = zones.Count == 1 ? "" : $" ({F(zones[i].From, "0.##")}–{F(zones[i].To, "0.##")} m)";
            values.Add(new($"Asw/s required{label}", double.IsFinite(req[i]) ? Cm2(req[i]) : 0, "cm²/m"));
            values.Add(new($"Asw/s provided{label}", Cm2(zones[i].AswS), "cm²/m"));
            if (maxStep[i] <= 0 || zones[i].Step <= 0) continue;
            values.Add(new($"s{label}", zones[i].Step * 1000, "mm"));
            values.Add(new($"s,max{label}", maxStep[i] * 1000, "mm"));
        }
        return new Check("concrete.stirrupsProvided", "Stirrups provided", twisted ? $"{N} 6.2.3, 6.3.2, 9.2.3" : $"{N} 6.2.3", u[w], values,
            "From the type's stirrups (the rebar module's settings), each zone against the shear where it lies; the zones taken over the bar's analytical length."
            + (twisted ? " Where the member twists, a zone also takes the torsion's links, and their spacing where 9.2.3(3) binds." : "")
            + (m.Joint != null ? " Each zone also against what the joint between concretes needs there (6.2.5)." : ""))
            { Combination = gov[w]?.Key, CombinationName = gov[w]?.Name, X = (zones[w].From + zones[w].To) / 2 };
    }

    /// <summary>
    /// A section's axial stress σcp (MPa, compression positive) of 6.2.2(1): NEd/Ac, at most 0.2 fcd; a section in net tension
    /// has it negative, lowering VRd,c. The engine's forces are kN and m, so σcp is the kN/m² of N/Ac over a thousand.
    /// </summary>
    static double SigmaCp(ConcreteMember m, Section s)
    {
        var c = m.C;
        return Math.Min(-s.N / m.Ac / 1000, 0.2 * c.Fcd / 1000);
    }

    /// <summary>A beam's bottom and top bars in one combination: the bending's, at least As,min.</summary>
    static (double Bottom, double Top) BeamBars(ConcreteMember m, ForceSet f)
    {
        var c = m.C;
        var d = m.H - c.Edge;
        var asMin = ConcreteDesign.MinAs(m.B, d, c);
        var sag = ConcreteDesign.Bending(Math.Max(0, f.Sections.Max(s => s.Mz)), m.SaggingB, d, c.Edge, c);
        var hog = ConcreteDesign.Bending(Math.Max(0, -f.Sections.Min(s => s.Mz)), m.B, d, c.Edge, c);
        return (Math.Max(asMin, Math.Max(sag.As, hog.As2)), Math.Max(asMin, Math.Max(hog.As, sag.As2)));
    }

    /// <summary>The stirrups (m²/m) a beam's section needs for its Vy (6.2): the minimum where VEd ≤ VRd,c; infinite past VRd,max.</summary>
    static double StirrupNeed(ConcreteMember m, Section s, double bottom, double top)
    {
        var c = m.C;
        var d = m.H - c.Edge;
        var vEd = Math.Abs(s.Vy);
        var (vrdc, _, _) = ConcreteDesign.VRdc(m.B, d, s.Mz >= 0 ? bottom : top, c, SigmaCp(m, s));
        return ConcreteDesign.Stirrups(vEd, m.B, d, c) is { } st ? (vEd <= vrdc ? st.AswSMin : st.AswS) : double.PositiveInfinity;
    }

    /// <summary>A beam section's torsion with its Vy (6.3); null where it carries none or the section has no thin wall.</summary>
    static ConcreteDesign.TorsionReading? BeamTorsion(ConcreteMember m, Section s, double bottom, double top)
    {
        if (Math.Abs(s.T) <= TorsionNoise) return null;
        var c = m.C;
        var d = m.H - c.Edge;
        var (vrdc, _, _) = ConcreteDesign.VRdc(m.B, d, s.Mz >= 0 ? bottom : top, c, SigmaCp(m, s));
        return ConcreteDesign.Torsion(s.T, s.Vy, vrdc, m.B, m.H, m.B, d, c);
    }

    static IEnumerable<Check> Beam(ConcreteMember m, ForceSet f, double[] need, bool twisted)
    {
        var N = NormOf(m);
        var c = m.C;
        var d = m.H - c.Edge;
        var asMin = ConcreteDesign.MinAs(m.B, d, c);
        var asMax = 0.04 * m.Ac;
        // Bending about the strong axis (Lapin's Mz: sagging positive, the bottom in tension). The compression flange counts in
        // sagging (5.3.2); hogging has the slab in tension, so it stays a rectangle on the web, as do the checks that follow.
        var sag = f.Sections.MaxBy(s => s.Mz);
        var hog = f.Sections.MinBy(s => s.Mz);
        var (asB, as2B, kB, zB) = ConcreteDesign.Bending(Math.Max(0, sag.Mz), m.SaggingB, d, c.Edge, c);
        var (asT, as2T, kT, zT) = ConcreteDesign.Bending(Math.Max(0, -hog.Mz), m.B, d, c.Edge, c);
        double bottom = Math.Max(asMin, Math.Max(asB, as2T)), top = Math.Max(asMin, Math.Max(asT, as2B));
        need[0] = Math.Max(need[0], bottom);
        need[1] = Math.Max(need[1], top);
        need[2] = Math.Max(need[2], bottom + top);
        var gov = asB >= asT ? (sag, asB, as2B, kB, zB, "bottom") : (hog, asT, as2T, kT, zT, "top");
        var values = new List<Shown>
        {
            new("MEd", gov.Item1.Mz, "kN·m"), new("K", gov.Item4, ""), new("K'", c.KPrime, ""), new("z", gov.Item5, "m"),
            new("As bottom", Cm2(bottom), "cm²"), new("As top", Cm2(top), "cm²"), new("As,min", Cm2(asMin), "cm²"), new("As,max", Cm2(asMax), "cm²"),
        };
        if (m.SaggingB > m.B) values.Add(new("b_eff", m.SaggingB, "m"));
        yield return new Check("concrete.bending", "Bending reinforcement", $"{N} 6.1, 9.2.1.1", (bottom + top) / asMax,
            values,
            (kB > c.KPrime || kT > c.KPrime ? "Doubly reinforced (K > K'). " : "") + "Utilisation: the bars needed over As,max = 0.04 Ac."
            + (m.SaggingB > m.B ? $" Sagging on the effective flange b_eff = {F(m.SaggingB, "0.###")} m (EN 1992-1-1 5.3.2), hogging on the web b_w = {F(m.B, "0.###")} m." : "")) { X = gov.Item1.X };
        // About the weak axis (My), the same rule across the width.
        var myMax = f.MaxAbs(4);
        if (myMax > 1e-6)
        {
            var dw = m.B - c.Edge;
            var (asw, as2w, kw, _) = ConcreteDesign.Bending(myMax, m.H, dw, c.Edge, c);
            var side = asw + as2w;
            need[4] = Math.Max(need[4], side);
            yield return new Check("concrete.bendingWeak", "Bending about the weak axis", $"{N} 6.1", side / asMax,
                [new("Mz,Ed", myMax, "kN·m"), new("K", kw, ""), new("As each side", Cm2(side), "cm²")], "The same rule across the width; with the strong axis' bars, not summed as biaxial bending.");
        }
        // Shear (6.2): along the depth (Vy), with the tension bars the bending needs as ρl.
        var vs = f.Sections.MaxBy(s => Math.Abs(s.Vy));
        var vEd = Math.Abs(vs.Vy);
        var asl = vs.Mz >= 0 ? bottom : top;
        var sigmaCp = SigmaCp(m, vs);
        var (vrdc, k, vmin) = ConcreteDesign.VRdc(m.B, d, asl, c, sigmaCp);
        var st = ConcreteDesign.Stirrups(vEd, m.B, d, c);
        var vMax1 = ConcreteDesign.VRdMax(m.B, d, c.Ndp.CotThetaMin, c);
        if (st is { } s1)
        {
            // The stirrups of every section, not only the one with the largest shear: σcp falls along a member, so a section with
            // less shear and less compression can need the fuller links.
            var asws = vEd <= vrdc ? s1.AswSMin : s1.AswS;
            var required = asws;
            foreach (var sec in f.Sections) required = Math.Max(required, StirrupNeed(m, sec, bottom, top));
            need[3] = Math.Max(need[3], required);
            yield return new Check("concrete.shear", "Shear (stirrups)", $"{N} 6.2.2, 6.2.3, 9.2.2", vEd / vMax1,
                [new("VEd", vEd, "kN"), new("VRd,c", vrdc, "kN"), new("k", k, ""), new("σcp", sigmaCp, "N/mm²"), new("cot θ", s1.CotTheta, ""), new("VRd,max", s1.VRdMax, "kN"), new("Asw/s", Cm2(required), "cm²/m"), new("Asw/s,min", Cm2(s1.AswSMin), "cm²/m")],
                (vEd <= vrdc ? "VEd ≤ VRd,c: the minimum stirrups. " : "")
                + (required > asws + 1e-12 ? "A section with less shear and less compression asks for the links above. " : "")
                + "Utilisation: VEd over VRd,max. VRd,c takes σcp = NEd/Ac (6.2.2(1)); VRd,max is at αcw = 1."
                + (twisted ? " This is the shear alone: the Torsion row checks it with the torsion." : "")) { X = vs.X };
        }
        else yield return new Check("concrete.shear", "Shear (stirrups)", $"{N} 6.2.3", vEd / vMax1, [new("VEd", vEd, "kN"), new("VRd,max", vMax1, "kN")], "VEd over VRd,max: the section is too small.") { X = vs.X };
        if (Torsion(m, f, m.B, s => (Math.Abs(s.Vy), ConcreteDesign.VRdc(m.B, d, s.Mz >= 0 ? bottom : top, c, SigmaCp(m, s)).VRdc), need) is { } torsion) yield return torsion;
        // The web–flange junction of 6.2.4, where the beam carries a slab as its compression flange: the flange force grows with the
        // shear at the section where the moment is sagging (the slab in compression); a hogging section has the slab in tension and
        // the clause's tension-flange limits (cot θf ≤ 1.25), not taken here.
        // A depth no cover leaves is no section to divide by: the junction would read a negative stress and pass.
        if (m.SaggingB > m.B && Math.Max(m.Flange1, m.Flange2) > 0 && Math.Max(m.FlangeH1, m.FlangeH2) > 0 && d > 0)
        {
            var sagging = f.Sections.Where(s => s.Mz > 0).ToList();
            if (sagging.Count > 0) yield return FlangeShear(m, sagging.MaxBy(s => Math.Abs(s.Vy)));
        }
        // The joint's stress grows with the shear alone, so its section is the shear's.
        if (m.Joint is { } joint && d > 0)
        {
            need[3] = Math.Max(need[3], JointNeed(m, f, vs));
            yield return JointCheck(m, joint, f, vs);
        }
        if (Math.Abs(f.Tension) > 0.1 * m.Ac * c.Fcd || f.Compression > 0.1 * m.Ac * c.Fcd)
            yield return new Check("concrete.axial", "Axial force in a beam", N, 0, [new("N", Math.Max(f.Tension, f.Compression), "kN")], "The beam carries an axial force over 0.1 Ac fcd: check it as a column.", false);
    }

    /// <summary>
    /// The web–flange shear of 6.2.4 at the section of the flange's largest growth (its sagging moment's largest shear), each
    /// overhang against the web with its own slab's depth, the worse junction shown. The check shows the stress, what 6.2.4(6)
    /// excuses and, past it, the transverse bars 6.2.4(4) asks for; its utilisation is vEd over the strut's capacity, so it fails
    /// only where the concrete cannot carry the shear (the bars, once laid, do the rest), and its note says what is left out.
    /// </summary>
    static Check FlangeShear(ConcreteMember m, Section at)
    {
        var N = NormOf(m);
        var c = m.C;
        var d = m.H - c.Edge;
        // One junction per side, with that side's overhang and slab; the one that asks more of the flange governs.
        var sides = new[] { (Side: m.Flange1, Hf: m.FlangeH1), (Side: m.Flange2, Hf: m.FlangeH2) }
            .Where(x => x.Side > 0 && x.Hf > 0)
            .Select(x => (x.Side, x.Hf, W: ConcreteDesign.WebFlange(m.B, m.SaggingB, x.Side, x.Hf, d, at.Vy, c)))
            .ToList();
        // Two overhangs, two junctions, and each carries its share: the utilisation is the higher of the two stresses over the
        // struts, the bars are the more the two ask for (the values shown are the higher-stressed side's), and the note names the
        // side the bars come from when it is the other one.
        var (side, hf, ws) = (sides[0].Side, sides[0].Hf, sides[0].W);
        foreach (var s in sides) if (s.W.Utilisation > ws.Utilisation) (side, hf, ws) = (s.Side, s.Hf, s.W);
        var (barsSide, barsHf, bars) = (side, hf, ws.AsfS);
        foreach (var s in sides) if (s.W.AsfS > bars) (barsSide, barsHf, bars) = (s.Side, s.Hf, s.W.AsfS);
        var values = new List<Shown>
        {
            new("VEd", Math.Abs(at.Vy), "kN"), new("vEd", ws.VEd, "kN/m²"), new("b_i", side, "m"), new("h_f", hf, "m"),
            new("fctd", ws.Fctd, "kN/m²"), new("k fctd", ws.Limit, "kN/m²"), new("cot θf", ws.CotThetaF, ""),
            new("vRd,max", ws.VRdMax, "kN/m²"), new("Asf/sf", Cm2(bars), "cm²/m"),
        };
        return new Check("concrete.flangeShear", "Shear between web and flange (T-beam)", $"{N} 6.2.4", ws.Utilisation, values,
            (ws.Utilisation > 1
                ? "vEd is over the compression strut's capacity even at cot θf = 1: the flange is too thin or the web too narrow (6.2.4(4), eq. 6.22). Even the bars do not help. "
                : ws.VEd <= ws.Limit
                    ? "vEd ≤ k fctd: no transverse bars above flexure's (6.2.4(6)). "
                    : $"vEd over k fctd: transverse bars of Asf/sf = {F(Cm2(bars), "0.##")} cm²/m are needed over the flange's length (6.2.4(4)). ")
            + "Utilisation: vEd over the strut's capacity; the bars are designed, not read from the model. "
            + (sides.Select(x => x.Hf).Distinct().Count() > 1 ? "Each overhang is checked with its own slab's depth, the worse stress shown. " : "")
            + (sides.Count > 1 && bars > ws.AsfS + 1e-12
                ? $"The other overhang, b_i {F(barsSide, "0.###")} m and h_f {F(barsHf, "0.###")} m, needs the links above, where this side needs {F(Cm2(ws.AsfS), "0.##")} cm²/m. "
                : "")
            + "The flange force grows as V/z of the sagging moment's largest shear, z = 0.9 d; combined transverse bending (6.2.4(5)), a tension flange and 6.2.4(7)'s anchorage are not taken.") { X = at.X };
    }

    /// <summary>The member's values at the weaker of the two concretes, whose fctd and fcd the joint takes (6.2.5(1)).</summary>
    static ConcreteValues JointConcrete(ConcreteMember m, BeamJoint j) => m.C with { Fck = Math.Min(m.C.Fck, j.Fck) };

    /// <summary>The surface's c and μ, c halved in a seismic combination, a dynamic load (6.2.5(5)).</summary>
    static (double C, double Mu) JointSurface(BeamJoint j, ForceSet f)
    {
        var (c, mu) = JointShear.Coefficients(j.Surface);
        return (f.Seismic ? c / 2 : c, mu);
    }

    /// <summary>vEdi at a section (kN/m²): the whole shear crosses the joint (β = 1), over z = 0.9 d.</summary>
    static double JointStress(ConcreteMember m, BeamJoint j, Section s) => JointShear.Stress(s.Vy, 1, 0.9 * (m.H - m.C.Edge), j.Width);

    /// <summary>The links (m²/m) a section's joint needs: none over the cap, where no links help.</summary>
    static double JointNeed(ConcreteMember m, ForceSet f, Section s)
    {
        if (m.Joint is not { } j || m.H <= m.C.Edge) return 0;
        var c = JointConcrete(m, j);
        var stress = JointStress(m, j, s);
        return stress > JointShear.Cap(c) ? 0 : JointShear.RequiredRatio(stress, JointSurface(j, f), c) * j.Width;
    }

    /// <summary>
    /// The shear at the joint between concretes (6.2.5). As with the web–flange junction, the utilisation is the stress over the
    /// most the joint can carry at all, so it fails only past that; under it the links are designed and join the stirrups needed.
    /// </summary>
    static Check JointCheck(ConcreteMember m, BeamJoint j, ForceSet f, Section at)
    {
        var N = NormOf(m);
        var c = JointConcrete(m, j);
        var surface = JointSurface(j, f);
        var stress = JointStress(m, j, at);
        var cap = JointShear.Cap(c);
        var links = JointNeed(m, f, at);
        var values = new List<Shown>
        {
            new("VEd", Math.Abs(at.Vy), "kN"), new("vEdi", stress, "kN/m²"), new("b_i", j.Width, "m"), new("c", surface.C, ""), new("μ", surface.Mu, ""),
            new("fctd", c.Fctd * 1000, "kN/m²"), new("c fctd", JointShear.Cohesion(surface, c), "kN/m²"), new("vRd,max", cap, "kN/m²"),
        };
        if (stress <= cap) values.AddRange([new("ρ", links / j.Width * 100, "%"), new("Asw/s", Cm2(links), "cm²/m")]);
        var named = j.Surface == "verySmooth" ? "very smooth" : j.Surface;
        return new Check("concrete.joint", "Shear at the joint between concretes", $"{N} 6.2.5", stress / cap, values,
            (stress > cap
                ? "vEdi is over 0.5 ν fcd (eq. 6.25): no links carry it, so the joint needs more width or a stronger concrete. "
                : links > 0
                    ? $"vEdi over c fctd: links of Asw/s = {F(Cm2(links), "0.##")} cm²/m across the joint, anchored on both sides of it (6.2.5(1)); the shear links that cross it count. "
                    : "vEdi ≤ c fctd: the joint needs no links of its own. ")
            + $"Utilisation: vEdi over 0.5 ν fcd. A {named} surface (6.2.5(2){(j.Surface == "verySmooth" ? ", c at the lower end of its range" : "")}); β = 1 and z = 0.9 d, as though the whole force crossed the joint (on the safe side), no stress across it (σn = 0) and links at 90°. "
            + (f.Seismic ? "c is halved: a seismic combination is a dynamic load (6.2.5(5))." : "Fatigue and other dynamic loads, which halve c (6.2.5(5)), are not looked for.")
            + (c.Fck < m.C.Fck ? $" fctd and fcd are the weaker concrete's, fck {F(c.FckMpa, "0.#")} MPa." : "")) { X = at.X };
    }

    /// <summary>
    /// The design moment about one axis (5.8.8): end moments M01, M02, the largest along, e0, the imperfection l0/400 and the second
    /// order M2, whose curvature takes Kφ (5.8.8.3) from the creep of the project's profile, <paramref name="m0Ed"/> and
    /// <paramref name="m0Eqp"/>: the largest first-order moment along the column, in the design combination and in a quasi-permanent
    /// one (null: none given), each section's imperfection l0/400 on that section's own axial force.
    /// </summary>
    static (double M, double M2, bool Slender, double Lambda, double LambdaLim, CreepReading Creep) DesignMoment(ConcreteMember m, double nEd, double hAxis, double l0, double ma, double mb, double mSpan, double asTotal, double m0Ed, double? m0Eqp)
    {
        var c = m.C;
        var d = hAxis - c.Edge;
        var i = hAxis / Math.Sqrt(12);
        var lambda = l0 / i;
        var n = nEd / (m.Ac * c.Fcd);
        var lim = n > 0 ? 20 * 0.7 * 1.1 * 0.7 / Math.Sqrt(n) : double.PositiveInfinity;
        var ei = l0 / 400;
        var (m02, m01) = Math.Abs(ma) >= Math.Abs(mb) ? (ma, mb) : (mb, ma);
        var a02 = Math.Abs(m02) + nEd * ei;
        var a01 = Math.Sign(m01 * (m02 == 0 ? 1 : Math.Sign(m02))) * Math.Abs(m01) + nEd * ei;
        var e0 = Math.Max(hAxis / 30, 0.020);
        var first = Math.Max(Math.Max(a02, Math.Abs(mSpan) + nEd * ei), nEd * e0);
        if (lambda <= lim || nEd <= 0) return (first, 0, false, lambda, lim, default);
        // 5.8.4(3) reads M0Eqp/M0Ed at the section of the largest moment. This takes the largest quasi-permanent moment over the
        // largest design moment, each wherever along the column it falls: the same ratio when both peak at one section, and a higher
        // one (more creep, on the safe side) when they peak at different sections. Each section carries its own imperfection, so a
        // moment never meets the imperfection of a larger axial force found elsewhere on the column, which would shrink the ratio.
        // The minimum eccentricity is a floor on the design moment, not a first-order moment, and stays out of the ratio.
        var creep = ConcreteCreep.ForColumn(c.FckMpa, c.Ndp.Creep, lambda, nEd, hAxis, m0Ed, m0Eqp);
        var omega = asTotal * c.Fyd / (m.Ac * c.Fcd);
        var nu = 1 + omega;
        var kr = Math.Min(1, (nu - n) / (nu - 0.4));
        var curvature = Math.Max(0, kr) * creep.Kphi * c.EpsYd / (0.45 * d);
        var m2 = nEd * curvature * l0 * l0 / 10;
        var m0e = Math.Max(0.6 * a02 + 0.4 * a01, 0.4 * a02);
        var md = Math.Max(Math.Max(a02, m0e + m2), Math.Max(a01 + 0.5 * m2, nEd * e0));
        return (Math.Max(md, Math.Abs(mSpan) + nEd * ei + m2), m2, true, lambda, lim, creep);
    }

    /// <summary>
    /// The first-order moment of 5.8.4 about the strong (Mz) and the weak (My) axis, in kN·m: the largest along the column of each
    /// section's moment plus the imperfection l0/400 on that section's own axial force (see DesignMoment).
    /// </summary>
    static (double Y, double Z) FirstOrderMoments(ConcreteMember m, ForceSet f) =>
        (f.Sections.Max(s => Math.Abs(s.Mz) + Math.Max(0, -s.N) * m.L0Y / 400),
         f.Sections.Max(s => Math.Abs(s.My) + Math.Max(0, -s.N) * m.L0Z / 400));

    /// <summary>
    /// M0Eqp of 5.8.4(2): <see cref="FirstOrderMoments"/> of each quasi-permanent combination, the largest of them over the
    /// combinations. Null when the model gives none.
    /// </summary>
    static (double Y, double Z)? QuasiMoments(ConcreteMember m, IReadOnlyList<ForceSet>? quasi)
    {
        if (quasi is not { Count: > 0 }) return null;
        double y = 0, z = 0;
        foreach (var q in quasi)
        {
            var (qy, qz) = FirstOrderMoments(m, q);
            (y, z) = (Math.Max(y, qy), Math.Max(z, qz));
        }
        return (y, z);
    }

    /// <summary>What the check's note says of one slender axis' creep correction (5.8.4, 5.8.8.3).</summary>
    static string CreepNote(string axis, CreepReading r)
    {
        switch (r.Basis)
        {
            case CreepBasis.Exempt:
                return $"About the {axis} Kφ = 1: creep is ignored by 5.8.4(4) (φ(∞,t0) = {F(r.PhiInf, "0.###")} ≤ 2, λ ≤ 75 and M0Ed/NEd ≥ h). ";
            case CreepBasis.Unknown:
                return $"About the {axis} Kφ = 1: no quasi-permanent combination gives M0Eqp, so creep is not taken (5.8.4(2)). ";
        }
        var raw = 1 + r.Beta * r.PhiEf;
        var factor = raw < 1 ? $"1, the floor of 5.37 (1 + β φef = {F(raw, "0.###")} is below 1)" : $"{F(r.Kphi, "0.###")} = 1 + β φef";
        return $"About the {axis} Kφ = {factor} with β = {F(r.Beta, "0.###")} and φef = φ(∞,t0) M0Eqp/M0Ed = {F(r.PhiInf, "0.###")} × {F(r.Ratio, "0.###")} = {F(r.PhiEf, "0.###")} "
            + "(φ(∞,t0) is the NDP profile's creep coefficient). ";
    }

    /// <summary>A column's section with a given steel area under a force and its first-order moments: the design moments, the resistances and the biaxial utilisation U (5.39).</summary>
    readonly record struct Interaction(double U, double MStrong, double MWeak, double MRdStrong, double MRdWeak, double M2Strong, double M2Weak,
        bool SlenderStrong, bool SlenderWeak, double LambdaStrong, double LambdaWeak, double LambdaLimStrong, CreepReading CreepStrong, CreepReading CreepWeak);

    /// <summary>
    /// The column check at one steel area: <paramref name="strong"/> and <paramref name="weak"/> are the first-order moments about each
    /// axis, the two ends and the largest along (<see cref="DesignMoment"/> adds the imperfection, e0 and the second order).
    /// <paramref name="creepStrong"/> and <paramref name="creepWeak"/> are each axis' M0Ed and M0Eqp of 5.8.4(2) for Kφ (5.8.8.3);
    /// left out, no quasi-permanent moment is known and Kφ = 1.
    /// </summary>
    static Interaction Interact(ConcreteMember m, double nEd, double asT, (double I, double J, double Span) strong, (double I, double J, double Span) weak,
        (double M0Ed, double? M0Eqp) creepStrong = default, (double M0Ed, double? M0Eqp) creepWeak = default)
    {
        var c = m.C;
        // About the strong axis (Lapin's Mz, the depth H the lever) and the weak one (My, the width B).
        var (my, m2y, sy, ly, limy, cy) = DesignMoment(m, Math.Max(0, nEd), m.H, m.L0Y, strong.I, strong.J, strong.Span, asT, creepStrong.M0Ed, creepStrong.M0Eqp);
        var (mz, m2z, sz, lz, _, cz) = DesignMoment(m, Math.Max(0, nEd), m.B, m.L0Z, weak.I, weak.J, weak.Span, asT, creepWeak.M0Ed, creepWeak.M0Eqp);
        var mry = ConcreteDesign.MomentResistance(nEd, m.B, m.H, c.Edge, asT, c);
        var mrz = ConcreteDesign.MomentResistance(nEd, m.H, m.B, c.Edge, asT, c);
        var nrd = m.Ac * c.Fcd + asT * c.Fyd;
        var a = ConcreteDesign.BiaxialA(Math.Max(0, nEd) / nrd);
        var u = mry is not { } ry || mrz is not { } rz ? 99 : Math.Pow(Math.Pow(my / Math.Max(ry, 1e-9), a) + Math.Pow(mz / Math.Max(rz, 1e-9), a), 1 / a);
        return new Interaction(u, my, mz, mry ?? 0, mrz ?? 0, m2y, m2z, sy, sz, ly, lz, limy, cy, cz);
    }

    /// <summary>
    /// The largest compression (kN) a column with this steel holds when it acts at the first-order eccentricities
    /// <paramref name="eStrong"/> and <paramref name="eWeak"/> (m), the imperfection and the second order added as the column
    /// check adds them: the NRd that a fire's load level μfi = N0Ed,fi/NRd is taken against (EN 1992-1-2 5.3.2). It is the first load
    /// at which the check fails, found by steps and then halving, because second order starts at λlim and so the check jumps there.
    /// No quasi-permanent moment is given here, so its curvature keeps Kφ = 1.
    /// </summary>
    internal static double AxialResistance(ConcreteMember m, double asTotal, double eStrong, double eWeak)
    {
        var top = m.Ac * m.C.Fcd + asTotal * m.C.Fyd;
        bool Holds(double n) => Interact(m, n, asTotal, (n * eStrong, n * eStrong, n * eStrong), (n * eWeak, n * eWeak, n * eWeak)).U <= 1;
        const int steps = 20;
        var (low, high) = (0.0, 0.0);
        for (var k = 1; k <= steps; k++)
        {
            high = top * k / steps;
            if (!Holds(high)) break;
            low = high;
        }
        if (low >= top - 1e-9) return top;
        for (var i = 0; i < 25; i++)
        {
            var mid = (low + high) / 2;
            if (Holds(mid)) low = mid; else high = mid;
        }
        return low;
    }

    static IEnumerable<Check> Column(ConcreteMember m, ForceSet f, double[] need, bool twisted, IReadOnlyList<ForceSet>? quasi)
    {
        var N = NormOf(m);
        var c = m.C;
        var nEd = f.Sections.Max(s => -s.N); // compression positive (may be negative: tension)
        var (a0, a1) = (f.Sections[0], f.Sections[^1]);
        var spanY = f.Sections.Max(s => Math.Abs(s.Mz));
        var spanZ = f.Sections.Max(s => Math.Abs(s.My));
        var fycd = ConcreteDesign.ColumnFycd(c);
        var asMin = Math.Max(0.10 * Math.Max(0, nEd) / fycd, 0.002 * m.Ac);
        var asMax = 0.04 * m.Ac;
        var qp = QuasiMoments(m, quasi);
        var (m0y, m0z) = FirstOrderMoments(m, f);
        double? found = null;
        Interaction last = default;
        // An unbraced column free to rotate at both ends has no effective length: its axial check is not verified.
        var finite = double.IsFinite(m.L0Y) && double.IsFinite(m.L0Z);
        for (var k = 0; finite && k <= 400; k++)
        {
            var asT = Math.Max(asMin, m.Ac * 0.001 * k);
            if (asT > asMax + 1e-12) break;
            last = Interact(m, nEd, asT, (a0.Mz, a1.Mz, spanY), (a0.My, a1.My, spanZ), (m0y, qp?.Y), (m0z, qp?.Z));
            if (last.U <= 1) { found = asT; break; }
        }
        var need2 = found ?? (finite ? asMax : asMin);
        need[2] = Math.Max(need[2], need2);
        var clause = m.FromRestraints ? "5.8.3.2, 5.8.8, 6.1, 5.39, 9.5.2" : "5.8.8, 6.1, 5.39, 9.5.2";
        if (!finite)
            yield return new Check("concrete.column", "Axial force and biaxial bending", $"{N} {clause}", 0, [],
                "Not verified: both ends are free to rotate and it is unbraced, a mechanism for which EN 1992-1-1 5.8.3.2 gives no effective length. Give ky / kz or lcrY / lcrZ, or set it braced (analysis.setDesign). " + m.LengthsSource, false);
        else
        {
            var values = new List<Shown>
            {
                new("NEd", nEd, "kN"), new("My,Ed (strong)", last.MStrong, "kN·m"), new("Mz,Ed (weak)", last.MWeak, "kN·m"), new("MRd,y", last.MRdStrong, "kN·m"), new("MRd,z", last.MRdWeak, "kN·m"),
                new("M2 (strong)", last.M2Strong, "kN·m"), new("M2 (weak)", last.M2Weak, "kN·m"), new("λ (strong)", last.LambdaStrong, ""), new("λ (weak)", last.LambdaWeak, ""), new("λlim", double.IsFinite(last.LambdaLimStrong) ? last.LambdaLimStrong : 0, ""),
            };
            // Kφ only where the axis is slender, so a column that needs no second order shows what it always has.
            if (last.SlenderStrong) values.Add(new("Kφ (strong)", last.CreepStrong.Kphi, ""));
            if (last.SlenderWeak) values.Add(new("Kφ (weak)", last.CreepWeak.Kphi, ""));
            values.AddRange([new("As required", Cm2(need2), "cm²"), new("As,min", Cm2(asMin), "cm²"), new("As,max", Cm2(asMax), "cm²")]);
            var second = (last.SlenderStrong ? CreepNote("strong axis", last.CreepStrong) : "") + (last.SlenderWeak ? CreepNote("weak axis", last.CreepWeak) : "");
            yield return new Check("concrete.column", "Axial force and biaxial bending", $"{N} {clause}", found is { } fa ? fa / asMax : Math.Max(1.0001, last.U), values,
                (found == null ? "Over 4 %: the section is too small. " : "") + (last.SlenderStrong || last.SlenderWeak ? "Slender: second order by nominal curvature. " + second : "First order only: λ ≤ λlim. ") +
                "e0 = max(h/30, 20 mm), imperfection l0/400; bars symmetric, half on each face; utilisation: the bars needed over As,max. " +
                (fycd < c.Fyd ? $"As,min takes fyc,d = {Checks.F(fycd / 1000, "0.#")} MPa at most. " : "") + m.LengthsSource);
        }
        // Shear in a column: the larger of the two directions, at the section where it is largest, VRd,c with that section's axial
        // stress deciding whether the shear asks for more than 9.5.3's minimum links; ρl is the bars on the tension side, half the
        // symmetric pair the check designs.
        var vs = f.Sections.MaxBy(s => Math.Max(Math.Abs(s.Vy), Math.Abs(s.Vz)));
        var vEd = Math.Max(f.MaxAbs(1), f.MaxAbs(2));
        var d = m.H - c.Edge;
        var sigmaCp = SigmaCp(m, vs);
        var (vrdc, _, _) = ConcreteDesign.VRdc(Math.Min(m.B, m.H), d, need2 / 2, c, sigmaCp);
        var vMax1 = ConcreteDesign.VRdMax(Math.Min(m.B, m.H), d, c.Ndp.CotThetaMin, c);
        if (ConcreteDesign.Stirrups(vEd, Math.Min(m.B, m.H), d, c) is { } st)
        {
            // As in a beam: σcp varies along the column, so every section's shear is checked for its links, not only the worst one's.
            var asws = vEd <= vrdc ? st.AswSMin : st.AswS;
            var required = asws;
            foreach (var sec in f.Sections)
            {
                var v = Math.Max(Math.Abs(sec.Vy), Math.Abs(sec.Vz));
                var (rc, _, _) = ConcreteDesign.VRdc(Math.Min(m.B, m.H), d, need2 / 2, c, SigmaCp(m, sec));
                if (ConcreteDesign.Stirrups(v, Math.Min(m.B, m.H), d, c) is { } s2) required = Math.Max(required, v <= rc ? s2.AswSMin : s2.AswS);
            }
            need[3] = Math.Max(need[3], required);
            yield return new Check("concrete.shear", "Shear (stirrups)", $"{N} 6.2.2, 6.2.3, 9.5.3", vEd / vMax1,
                [new("VEd", vEd, "kN"), new("VRd,c", vrdc, "kN"), new("σcp", sigmaCp, "N/mm²"), new("cot θ", st.CotTheta, ""), new("Asw/s", Cm2(required), "cm²/m"), new("Asw/s,min", Cm2(st.AswSMin), "cm²/m")],
                (vEd <= vrdc ? "VEd ≤ VRd,c: 9.5.3's minimum links. " : "")
                + (required > asws + 1e-12 ? "A section with less shear and less compression asks for the links above. " : "")
                + "VRd,c takes σcp = NEd/Ac (6.2.2(1)) with half the bars as ρl; VRd,max is at αcw = 1."
                + (twisted ? " This is the shear alone: the Torsion row checks it with the torsion." : "")) { X = vs.X };
        }
        else yield return new Check("concrete.shear", "Shear (stirrups)", $"{N} 6.2.3", vEd / vMax1, [new("VEd", vEd, "kN"), new("VRd,max", vMax1, "kN")], "VEd over VRd,max: the section is too small.") { X = vs.X };
        if (Torsion(m, f, Math.Min(m.B, m.H), s => (Math.Max(Math.Abs(s.Vy), Math.Abs(s.Vz)), ConcreteDesign.VRdc(Math.Min(m.B, m.H), d, need2 / 2, c, SigmaCp(m, s)).VRdc), need) is { } torsion) yield return torsion;
    }
}
