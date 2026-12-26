namespace Lapin.Analysis.Design;

/// <summary>The bond conditions of EN 1992-1-1 8.4.2(2) and Figure 8.2: good (η1 = 1) or all others, poor (η1 = 0.7).</summary>
public enum BondCondition { Good, Poor }

/// <summary>How a bar ends in its anchorage, for α1 of Table 8.2: straight, or a standard bend, hook or loop (Figure 8.1 b to d).</summary>
public enum BarEnd { Straight, Bend }

/// <summary>
/// A bar's design anchorage by EN 1992-1-1 8.4.4: its design bond strength, the basic length at its stress, the factors of Table 8.2
/// and the length they leave, never under lb,min. Lengths in m, fbd in kN/m².
/// </summary>
public sealed record Anchored(double Fbd, double LbRqd, double Alpha1, double Alpha2, double Alpha3, double Alpha4, double Alpha5, double LbMin, double Lbd);

/// <summary>A lap by EN 1992-1-1 8.7.3: the basic length at the bar's stress, the factors of eq. 8.10, l0,min of eq. 8.11 and the length they leave. Lengths in m.</summary>
public sealed record Lapped(double Fbd, double LbRqd, double Alpha1, double Alpha2, double Alpha3, double Alpha5, double Alpha6, double L0Min, double L0);

/// <summary>
/// The transverse reinforcement at a lap (8.7.4): whether it is asked, its total area (m²), whether it must be links or U bars
/// (8.7.4.1(4)), where it stands (each zone's start and end along the lap, m, and its area) and how far outside the lap's ends a
/// compression lap puts one more bar (8.7.4.2, 4 φ).
/// </summary>
public sealed record LapTransverse(bool Required, double TotalArea, bool LinksOrUBars, IReadOnlyList<(double From, double To, double Area)> Zones, double OutsideLength);

/// <summary>
/// Bond, anchorage and lap lengths of reinforcement, EN 1992-1-1 8.4 and 8.7 (the Código Estructural's Anejo 19 8.4 and 8.7),
/// the general form of what a footing's bars use (<see cref="FootingDesign.Anchorage"/> takes its straight, good-bond case from here).
/// A bar is described by what the clauses read: its diameter, the cover cd of Figure 8.3 (the least of half the bars' pitch, the side
/// cover and the cover below), the stress σsd it carries, its bond condition, whether it ends straight or in a bend, and for a lap
/// the share of the bars lapped in the section. The Código Estructural's own route for bars certified by the beam test is
/// <see cref="BeamTestAnchorage"/>. Lengths in m, stresses in kN/m² (the engine's units).
/// </summary>
public static class BarAnchorage
{
    /// <summary>The bar diameter over which η2 falls below 1, 8.4.2(2): 32 mm.</summary>
    public const double LargeBar = 0.032;

    /// <summary>The cylinder strength EN 1992-1-1 8.4.2(2) limits fctk,0.05 to for bond (C60/75): "unless it can be verified that the average bond strength increases above this limit".</summary>
    const double BondFckMax = 60e6;

    /// <summary>
    /// The bond condition of a bar by Figure 8.2: good for a bar at 45° to 90° to the horizontal, and for a horizontal or flatter one
    /// in a member 250 mm deep or less, in the lower half of a deeper member, or over 300 mm from the top of one deeper than 600 mm;
    /// poor otherwise. <paramref name="angleToHorizontal"/> in degrees, <paramref name="depth"/> the member's depth in the direction of
    /// concreting and <paramref name="distanceFromTop"/> the bar's distance from its top surface (m). A bar exactly at the lower
    /// half's edge, or exactly 300 mm from the top, is good.
    /// </summary>
    public static BondCondition Condition(double angleToHorizontal, double depth, double distanceFromTop)
    {
        var a = Math.Abs(angleToHorizontal) % 180;
        if (a > 90) a = 180 - a;
        if (a >= 45 - 1e-9) return BondCondition.Good;
        if (depth <= 0.25 + 1e-9) return BondCondition.Good;
        if (depth > 0.6 + 1e-9 && distanceFromTop >= 0.3 - 1e-9) return BondCondition.Good;
        return distanceFromTop >= depth / 2 - 1e-9 ? BondCondition.Good : BondCondition.Poor;
    }

    /// <summary>η1 of 8.4.2(2): 1 in good bond, 0.7 in all other conditions.</summary>
    public static double Eta1(BondCondition bond) => bond == BondCondition.Good ? 1.0 : 0.7;

    /// <summary>η2 of 8.4.2(2): 1 for φ ≤ 32 mm, (132 − φ)/100 (φ in mm) over it.</summary>
    public static double Eta2(double phi) => phi <= LargeBar ? 1.0 : (132 - phi * 1000) / 100;

    /// <summary>fctd (MPa) as 8.4.2(2) reads it for bond: αct fctk,0.05/γc, with fctk,0.05 not over the C60/75 value.</summary>
    public static double BondFctd(ConcreteValues c) => (c with { Fck = Math.Min(c.Fck, BondFckMax) }).Fctd;

    /// <summary>The design value of the ultimate bond stress (kN/m²), 8.4.2(2) eq. 8.2: fbd = 2.25 η1 η2 fctd.</summary>
    public static double Fbd(ConcreteValues c, double phi, BondCondition bond = BondCondition.Good) => 2.25 * Eta1(bond) * Eta2(phi) * BondFctd(c) * 1000;

    /// <summary>The basic required anchorage length (m), 8.4.3 eq. 8.3: lb,rqd = (φ/4) σsd/fbd.</summary>
    public static double LbRqd(double phi, double sigmaSd, double fbd) => phi / 4 * sigmaSd / fbd;

    /// <summary>σsd (kN/m²) of a bar stressed to the share of its area the design needs: fyd As,req/As,prov, the guide's good approximation (8.2.4) and the CCIP example's.</summary>
    public static double StressOf(double fyd, double asRequired, double asProvided) => asProvided > 0 ? fyd * Math.Min(1, asRequired / asProvided) : fyd;

    /// <summary>
    /// α1 of Table 8.2: 1 for a straight bar, 0.7 for a bend, hook or loop in tension where its cover cd over 3 φ, else 1; always 1 in
    /// compression.
    /// </summary>
    public static double Alpha1(BarEnd end, double cd, double phi, bool compression = false) => !compression && end == BarEnd.Bend && cd > 3 * phi ? 0.7 : 1.0;

    /// <summary>
    /// α2 of Table 8.2: 1 − 0.15 (cd − φ)/φ for a straight bar, 1 − 0.15 (cd − 3 φ)/φ for a bend, hook or loop, not under 0.7 nor
    /// over 1; always 1 in compression.
    /// </summary>
    public static double Alpha2(double cd, double phi, BarEnd end = BarEnd.Straight, bool compression = false)
        => compression ? 1.0 : Math.Clamp(1 - 0.15 * (cd - (end == BarEnd.Straight ? 1 : 3) * phi) / phi, 0.7, 1.0);

    /// <summary>α3 of Table 8.2: 1 − K λ, not under 0.7 nor over 1, where λ = (ΣAst − ΣAst,min)/As and K is 0.1 for a link or a bar in a beam's corner, 0.05 for the next row, 0 outside (Figure 8.4).</summary>
    public static double Alpha3(double k, double lambda) => Math.Clamp(1 - k * lambda, 0.7, 1.0);

    /// <summary>α5 of Table 8.2: 1 − 0.04 p, not under 0.7 nor over 1, for a transverse pressure p (MPa) along the length lbd at ultimate.</summary>
    public static double Alpha5(double pressureMpa) => Math.Clamp(1 - 0.04 * pressureMpa, 0.7, 1.0);

    /// <summary>α4 of Table 8.2: 0.7 for one or more welded transverse bars (Figure 8.1 e), else 1.</summary>
    public static double Alpha4(bool weldedTransverse) => weldedTransverse ? 0.7 : 1.0;

    /// <summary>
    /// A bar's design anchorage length, 8.4.4(1) eq. 8.4: lbd = α1 α2 α3 α4 α5 lb,rqd, with α2 α3 α5 not under 0.7 and lbd not under
    /// lb,min of eq. 8.6 (tension: the largest of 0.3 lb,rqd, 10 φ and 100 mm; compression: 0.6 lb,rqd, 10 φ, 100 mm). In compression
    /// α1, α2, α3 and α5 are 1 (Table 8.2); <paramref name="alpha3"/> and <paramref name="alpha5"/> are the caller's (default 1, the
    /// worked examples' and the safe side).
    /// </summary>
    public static Anchored Design(double phi, double cd, double sigmaSd, ConcreteValues c, BondCondition bond = BondCondition.Good,
        BarEnd end = BarEnd.Straight, bool compression = false, double alpha3 = 1, double alpha4 = 1, double alpha5 = 1)
    {
        var fbd = Fbd(c, phi, bond);
        var lbRqd = LbRqd(phi, sigmaSd, fbd);
        double a1 = Alpha1(end, cd, phi, compression), a2 = Alpha2(cd, phi, end, compression);
        double a3 = compression ? 1 : alpha3, a5 = compression ? 1 : alpha5;
        var a235 = Math.Max(a2 * a3 * a5, 0.7);
        var lbMin = Math.Max(Math.Max((compression ? 0.6 : 0.3) * lbRqd, 10 * phi), 0.1);
        var lbd = Math.Max(a1 * alpha4 * a235 * lbRqd, lbMin);
        return new Anchored(fbd, lbRqd, a1, a2, a3, alpha4, a5, lbMin, lbd);
    }

    /// <summary>
    /// α6 of 8.7.3(1), Table 8.3, for the share ρ1 (%) of the bars lapped within 0.65 l0 of the lap's centre: 1 up to 25 %, 1.15 at 33 %, 1.4
    /// at 50 % and 1.5 over 50 %, interpolated linearly between the printed shares as the table allows.
    /// </summary>
    public static double Alpha6(double rho1Percent)
    {
        if (rho1Percent <= 25) return 1.0;
        if (rho1Percent <= 33) return 1.0 + 0.15 * (rho1Percent - 25) / 8;
        if (rho1Percent <= 50) return 1.15 + 0.25 * (rho1Percent - 33) / 17;
        return 1.5;
    }

    /// <summary>
    /// A lap's design length, 8.7.3(1) eq. 8.10: l0 = α1 α2 α3 α5 α6 lb,rqd, not under l0,min = max(0.3 α6 lb,rqd, 15 φ, 200 mm) (eq. 8.11).
    /// The bars are straight (α1 = 1); in compression α2 and α3 and α5 are 1. <paramref name="rho1Percent"/> is the share of the bars
    /// lapped in the section (%); the lapped bars' <paramref name="alpha3"/> and <paramref name="alpha5"/> are the caller's, default 1.
    /// </summary>
    public static Lapped Lap(double phi, double cd, double sigmaSd, ConcreteValues c, double rho1Percent, BondCondition bond = BondCondition.Good,
        bool compression = false, double alpha3 = 1, double alpha5 = 1)
    {
        var fbd = Fbd(c, phi, bond);
        var lbRqd = LbRqd(phi, sigmaSd, fbd);
        var a2 = Alpha2(cd, phi, BarEnd.Straight, compression);
        double a3 = compression ? 1 : alpha3, a5 = compression ? 1 : alpha5;
        var a6 = Alpha6(rho1Percent);
        var l0Min = Math.Max(Math.Max(0.3 * a6 * lbRqd, 15 * phi), 0.2);
        return new Lapped(fbd, lbRqd, 1.0, a2, a3, a5, a6, l0Min, Math.Max(a2 * a3 * a5 * a6 * lbRqd, l0Min));
    }

    /// <summary>
    /// The cover cd of Figure 8.3 for straight bars in a beam or a column's face: cd = min(a/2, c1, c), a the clear distance
    /// between the bars (<paramref name="width"/> across, <paramref name="count"/> bars in the row: their pitch less a bar), c1 the
    /// side cover and c the cover below, both <paramref name="cover"/> to the bar's surface. A single bar has no neighbour.
    /// </summary>
    public static double Cd(double width, double cover, double phi, int count)
    {
        var pitch = count > 1 ? (width - 2 * cover - phi) / (count - 1) : double.PositiveInfinity;
        return Math.Min(cover, (pitch - phi) / 2);
    }

    /// <summary>
    /// The clear distance ss between two lapped bars of 8.7.2(3) and 8.2(2): under 4 φ and 50 mm (the lesser; over it the lap is
    /// lengthened by the gap) and in tension over the least spacing, the largest of φ of the larger bar, 20 mm and the aggregate's
    /// Tmax + 5 mm and 1.25 Tmax; compressed bars may touch. Returns the least (exclusive) and the greatest clear distance, in m.
    /// The tension minimum between the lapped bars and the 1.25 Tmax term are the Spanish guide's (its eq. 8.10, after the Código
    /// Estructural); EN 1992-1-1 8.2(2) asks max(k1 φ, dg + k2, 20 mm) between bars (k1 = 1 and k2 = 5 mm recommended) and lets lapped
    /// bars touch. Only the tests call it; a check that reads it is to take these values from the concrete profile first.
    /// </summary>
    public static (double MinExclusive, double Max) LappedBarsClearDistance(double phi, double aggregate, bool tension = true) =>
        (tension ? Math.Max(Math.Max(phi, 0.02), Math.Max(1.25 * aggregate, aggregate + 0.005)) : 0, Math.Min(4 * phi, 0.05));

    /// <summary>The least clear distance (exclusive, m) between the bars of two adjacent laps, 8.7.2(3): the larger of 2 φ and 20 mm.</summary>
    public static double MinDistanceBetweenAdjacentLaps(double phi) => Math.Max(2 * phi, 0.02);

    /// <summary>
    /// The transverse reinforcement of a lap, 8.7.4. Asked only for bars of 20 mm or more with 25 % or more of the section lapped;
    /// under either the member's links stand for it (8.7.4.1(2)). Its total area is that of one lapped bar (the largest), in two halves in
    /// the outer thirds of the lap (Figure 8.9 a) for bars in tension, and for those in compression one bar more stands 4 φ outside each
    /// end (8.7.4.2); over 50 % lapped with the laps 10 φ apart or less (a ≤ 10 φ) it is made of links or U bars (8.7.4.1(4)).
    /// <paramref name="aInPhi"/> is the distance between the nearest laps in diameters, <paramref name="lap"/> the lap's length (m).
    /// </summary>
    public static LapTransverse TransverseAtLap(double largestPhi, double percentLapped, double aInPhi, double lap, bool tension)
    {
        var required = largestPhi >= 0.02 - 1e-9 && percentLapped >= 25 - 1e-9;
        if (!required) return new LapTransverse(false, 0, false, [], 0);
        var area = Math.PI * largestPhi * largestPhi / 4;
        IReadOnlyList<(double, double, double)> zones = [(0, lap / 3, area / 2), (2 * lap / 3, lap, area / 2)];
        return new LapTransverse(true, area, percentLapped > 50 && aInPhi <= 10 + 1e-9, zones, tension ? 0 : 4 * largestPhi);
    }

    /// <summary>
    /// A bar's length along its axis from straight runs measured on the axis's corners and the bends between them: each bend of
    /// <paramref name="bends"/> (its turn in radians and the radius of the axis on it) shortens the corner-to-corner run by
    /// 2 R tan(θ/2) − R θ, the difference of the two tangents and the arc (the CCIP's "(4 − π)(3.5 + 0.5) φ" for two 90° bends).
    /// </summary>
    public static double AxisLength(IReadOnlyList<double> runs, IReadOnlyList<(double Turn, double Radius)> bends) =>
        runs.Sum() - bends.Sum(b => 2 * b.Radius * Math.Tan(b.Turn / 2) - b.Radius * b.Turn);
}
