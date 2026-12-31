namespace Lapin.Analysis.Design;

/// <summary>How a bar ends in its anchorage in the Código Estructural's table of β (Art. 49.5.1.1, Guía de aplicación §8.2.4, Table 8.2.4.a).</summary>
public enum BeamTestEnd
{
    Straight,
    /// <summary>A patilla, gancho or gancho en U on the least mandrel of Table 8.2.2.a.</summary>
    HookOrBend,
    /// <summary>A transverse welded bar.</summary>
    WeldedBar,
    /// <summary>A bend on a mandrel of 12 φ or more, whose curved part counts in the length and takes no reduction (Figure 8.2.4.b (b)).</summary>
    BendOnLargeMandrel,
}

/// <summary>
/// The simplified anchorage and lap lengths of the Código Estructural, Art. 49.5, for bars whose bond is certified by the beam test
/// (UNE-EN 10080 Annex C): the basic length lb = m φ² by the coefficient m of the steel and the concrete, the net length lb,net =
/// lb β As,nec/As,real and the lap ls = α lb,net. It is the route of the Spanish <i>Guía de aplicación del Código Estructural a la
/// edificación — Hormigón Armado</i> (March 2025, revised October 2025), §8.2, and its lengths are shorter than
/// <see cref="BarAnchorage"/>'s, which is Anejo 19 8.4 (EN 1992-1-1), the route for bars certified by the geometry of their ribs. The
/// two are never mixed in one length. Lengths in m, as the rest of the engine; the guide's tables are in mm and cm.
/// <para>
/// Indicative: the coefficients m, β and α are the guide's printed values, held here for its worked examples; no check reads
/// this class yet, and one that does is to take them from the <c>es</c> concrete profile, as the other national values are.
/// </para>
/// </summary>
public static class BeamTestAnchorage
{
    /// <summary>The concretes of Table 8.2.3.a (fck, MPa) with m for B 400 and for B 500.</summary>
    static readonly (double Fck, double B400, double B500)[] M =
    [
        (25, 1.2, 1.5), (30, 1.0, 1.3), (35, 0.9, 1.2), (40, 0.8, 1.1), (45, 0.7, 1.0), (50, 0.7, 1.0),
    ];

    /// <summary>
    /// m of Table 8.2.3.a (the Código Estructural's 49.5.1.2.a): falls with the concrete's fck and is lower for B 400 than for B 500.
    /// A concrete between two printed ones takes the lower one's m (the safe side); under 25 MPa or over 50 MPa, the first's or the
    /// last's. A steel up to 400 MPa takes the B 400 column, any other the B 500's.
    /// </summary>
    public static double CoefficientM(double fckMpa, double fykMpa)
    {
        var row = M.LastOrDefault(r => r.Fck <= fckMpa + 1e-9, M[0]);
        return fykMpa <= 400 + 1e-9 ? row.B400 : row.B500;
    }

    /// <summary>
    /// The basic anchorage length lb (m), eqs. 8.2 and 8.3: m φ² or fyk/20 φ, the larger, in position I (good bond); 1.4 times it in
    /// position II. φ in m, fyk in MPa (the φ² and the 20 are in mm: φ = 16 mm and B 500 in HA-25 gives 400 mm).
    /// </summary>
    public static double BasicLength(double fckMpa, double fykMpa, double phi, BondCondition bond)
    {
        var mm = phi * 1000;
        var lb = Math.Max(CoefficientM(fckMpa, fykMpa) * mm * mm, fykMpa / 20 * mm) / 1000;
        return bond == BondCondition.Good ? lb : 1.4 * lb;
    }

    /// <summary>β of Table 8.2.4.a: 1 for a straight bar, a bend on 12 φ or more and any end in compression; 0.7 for a hook, patilla or U in tension (1 where its cover across the bend is under 3 φ) and for a welded transverse bar in tension and compression.</summary>
    public static double Beta(BeamTestEnd end, bool tension, bool coverUnder3Phi = false) => end switch
    {
        BeamTestEnd.WeldedBar => 0.7,
        BeamTestEnd.HookOrBend => tension && !coverUnder3Phi ? 0.7 : 1.0,
        _ => 1.0,
    };

    /// <summary>
    /// The net anchorage length (m) of eqs. 8.6 and 8.7: lb β As,nec/As,real, not under the largest of 10 φ, 150 mm and lb/3 (2 lb/3
    /// for a bar in compression). <paramref name="asNec"/> and <paramref name="asReal"/> in the same unit; the quotient is the bar's
    /// share of its stress (σsd/fyd).
    /// </summary>
    public static double NetLength(double lb, double phi, BeamTestEnd end, bool tension, double asNec, double asReal, bool coverUnder3Phi = false)
    {
        var net = lb * Beta(end, tension, coverUnder3Phi) * (asReal > 0 ? asNec / asReal : 1);
        return Math.Max(net, Math.Max(Math.Max(10 * phi, 0.15), (tension ? 1.0 / 3 : 2.0 / 3) * lb));
    }

    /// <summary>
    /// α of Table 8.2.6.a (Art. 49.5.2.2) by the share of the section's bars lapped in tension (20, 25, 33, 50 % and over 50 %: a share
    /// between two takes the next one up) and the distance <paramref name="aInPhi"/> between the nearest laps in diameters (up to 10 φ
    /// or over it); 1 for bars lapped in compression at any share.
    /// </summary>
    public static double LapCoefficient(double percentLapped, double aInPhi, bool compression)
    {
        if (compression) return 1.0;
        var near = aInPhi <= 10 + 1e-9;
        return percentLapped <= 20 + 1e-9 ? (near ? 1.2 : 1.0)
            : percentLapped <= 25 + 1e-9 ? (near ? 1.4 : 1.1)
            : percentLapped <= 33 + 1e-9 ? (near ? 1.6 : 1.2)
            : percentLapped <= 50 + 1e-9 ? (near ? 1.8 : 1.3)
            : (near ? 2.0 : 1.4);
    }

    /// <summary>The lap length ls (m) of eq. 8.8: α lb,net.</summary>
    public static double LapLength(double net, double percentLapped, double aInPhi, bool compression) => LapCoefficient(percentLapped, aInPhi, compression) * net;

    /// <summary>The least distance (m), exclusive, between the axes of two adjacent laps along the bars, §8.2.7: lb. Anejo 19 8.7.2 asks 1.3 ls instead, which the guide notes contradicts the articles.</summary>
    public static double MinDistanceBetweenLapAxes(double lb) => lb;
}
