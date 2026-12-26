namespace Lapin.Analysis.Design;

/// <summary>
/// The national annexes' values of <see cref="ConcreteNdp"/> that Lapin ships (docs/plan-fem.md §12.3), each a profile a project
/// names in <c>analysisDesign</c> (<c>concreteNdp</c>). A value the annex does not change is written out all the same, so a
/// profile reads whole in one place; a value the annex is silent on keeps the EN 1992-1-1 recommended one and says so.
/// </summary>
public static class ConcreteNdpAnnexes
{
    /// <summary>The name a project stores for <see cref="Spain"/>.</summary>
    public const string SpainName = "es";

    /// <summary>
    /// The annexes' profiles, built afresh on each call. <see cref="ConcreteNdp"/> registers them while its own statics are being
    /// set up, so they are not held in static state here: a first touch of this class would otherwise start a cycle between the two.
    /// </summary>
    public static IReadOnlyList<ConcreteNdp> Create() => [Spain()];

    /// <summary>
    /// Spain: the Código Estructural's Anejo 19 (its adaptation of EN 1992-1-1), read from the <i>Guía de aplicación del Código
    /// Estructural a la edificación — Hormigón Armado</i> (Ministerio de Vivienda y Agenda Urbana, March 2025, revised October 2025).
    /// The page numbers are the guide's printed ones.
    /// </summary>
    public static ConcreteNdp Spain() => new(
        SpainName, "Código Estructural, Anejo 19 (Spain)", "CodE A19",
        // 6.2.2 (pages 73-74): CRd,c = 0.18/γc, vmin = 0.035 k^1.5 √fck (the guide's eqs 6.8 and 6.10), and 6.3.4's punching
        // strut vRd,max = 0.4 ν fcd (page 93): all the recommended values.
        Crdc: 0.18, Vmin: 0.035, VRdMaxFactor: 0.4,
        // 6.2.2 (page 71) allows 0.5 ≤ cot θ ≤ 2. The checks read the strut's capacity at CotThetaMin, and VRd,max is the same at
        // cot θ and 1/cot θ, so a bound under 1 would understate it (page 72: struts steeper than 45° "no tiene sentido considerarlas"): 1 and 2 are
        // the guide's range as the design can take it.
        CotThetaMin: 1.0, CotThetaMax: 2.0,
        // ν = 0.6 (1 − fck/250) (page 73, eq. 6.4).
        Nu1Factor: 0.6, Nu1Fck: 250,
        // ρw,min = 0.08 √fck/fyk (page 138, eq. 9.6). As,min is the guide's own rule of thumb (0.002 b h, §9.1) in the Código
        // Estructural, which is no NDP of this record: the recommended 9.2.1.1 coefficients stay.
        RhoWMin: 0.08, AsMinRatio: 0.26, AsMinFloor: 0.0013,
        // x/d = 1.25 (ωnet) at Mr/Me = 1 of eq. 5.3 is 0.4487 (pages 57-58): 5.5(4)'s 0.45.
        XuMax: 0.45,
        // Table 7.2.2.a (page 114), the L/d of a slab at ρ = 0.5 % over the basic 20: simply supported 20, end span 26, interior
        // span 30, cantilever 8, a slab on columns 24.
        KSimple: 1.0, KEnd: 1.3, KInterior: 1.5, KCantilever: 0.4, KFlat: 1.2,
        // 2.4.2.4 (page 14): γc 1.5 and γs 1.15 in persistent and transient situations; 3.1.6 (page 29): αcc 1.0 in conventional
        // buildings (the 0.85 of eq. 3.2 is the designer's choice, which a project's own αcc gives).
        GammaC: 1.5, GammaS: 1.15, AlphaCc: 1.0,
        // 6.3.7 (page 97): the outermost perimeter of links lies 1.5 d inside uout.
        PunchK: 1.5,
        // Table 7.1.1.a (page 104): wmax of the exposure classes, reinforced members under the quasi-permanent combination. X0 and
        // XC1 0.4 mm, XC2 to XC4 0.3 mm; XS1, XS2, XD1 to XD3 and XA1 0.2 mm; XS3 and XA2 0.1 mm. The table's rows stop at XA2, so
        // XA3 takes 0.1 mm, the strictest it gives: a class more aggressive than XA2 cannot be looser. That 0.1 mm is Lapin's
        // indicative value, not the guide's: the run's notes say so, and the project is to verify it.
        WmaxX0: 0.4, WmaxXc1: 0.4, WmaxXc2: 0.3, WmaxXc3: 0.3, WmaxXc4: 0.3,
        WmaxXd1: 0.2, WmaxXd2: 0.2, WmaxXd3: 0.2, WmaxXs1: 0.2, WmaxXs2: 0.2, WmaxXs3: 0.1,
        WmaxXa1: 0.2, WmaxXa2: 0.1, WmaxXa3: 0.1,
        // 7.3.4 (page 110): k3 = 3.4, and k1 k2 k4 = 0.8 × 0.5 × 0.425 = 0.17 for ribbed bars in bending; kt = 0.4 for long-term loads.
        K1: 0.8, K2: 0.5, K3: 3.4, K4: 0.425, Kt: 0.4,
        // 7.2.1 (page 112): the quasi-permanent total sag under L/250; 7.2.3 (page 116): β = 0.5 for sustained loads. The creep
        // coefficient is not an NDP (the guide gives it by the member's age and size): the indicative 2.0 stays.
        // Left at the recommended values because the guide prints none: 6.2.2's σcp coefficient, 3.1.6(2)'s αct, 6.2.4's flange
        // shear k and cot θf, the internal tie's force and the lever arm's cap.
        DeflectionLimit: 250, BetaLong: 0.5, Creep: 2.0,
        // 9.4.1 (page 144, eq. 9.14): fyc,d = min(fyd, 400 N/mm²) in a column's least steel; the Código Estructural's 9.5.2(2) (BOE page
        // 98434) defines fyc,d the same way.
        ColumnFycdMax: 400,
        // 9.5.2 (page 147, eq. 9.20) and the Código Estructural's 9.6.3(1) (BOE page 98435): a wall's least horizontal steel, both faces
        // together, 0.004 Ac for B400 and 0.0032 Ac for B500, Ac counting at most 500 mm of thickness. Eq. 9.21 (page 147, Figure 9.5.2.a)
        // takes 0.002 Ac in the upper part of a wall over 2.5 m high, over max(h/2, 2.5 m) from its base; the same share between vertical
        // joints closer than 7.5 m is not applied, since no model holds the joints.
        WallHorizontalRatioB400: 0.004, WallHorizontalRatioB500: 0.0032, WallHorizontalThicknessMax: 0.5, WallHorizontalRatioReduced: 0.002,
        // 7.1.3 (page 108): Tables 7.1.3.a and 7.1.3.b.
        CrackControlTables: CrackControlTables.Spain,
        // §9.6 (page 148): "En cimientos, el diámetro mínimo de barra que puede emplearse es φ = 12 mm", where 9.8.2.1(1)
        // recommends 8 mm.
        FootingBarMin: 12,
        // §1.3 (pages 6-7): cnom = cmin + Δcdev with Δcdev 10 mm, 5 mm for members cast in situ under intense execution control and
        // 0 for precast members under intense control at the plant (eq. 1.1); cmin,b is the bar's diameter, 5 mm more over a 32 mm
        // aggregate. cmin,dur is Tables 4.1.3.a and b's (the Código Estructural's Article 43.4.1), by cement type and fck, not
        // Table 4.4N's by structural class, so the project gives it.
        CoverMin: 10, CoverDeviation: 10, CoverDeviationInSitu: 5, CoverDeviationPrecast: 0, CoverAggregateLimit: 32, CoverAggregateExtra: 5,
        CoverStructuralClasses: 0,
        // §7.2.2 (pages 115-116): the Código's 310/σs "arroja valores de esbeltez atrevidos, que los autores desaconsejan", and the guide's
        // eq. 7.16 takes its root. The Código sets no ceiling on the factor.
        SteelStressExponent: 0.5,
        // Table 7.2.2.a (page 114): the printed L/d of the table, which the member's row shows for pre-sizing.
        SpanDepthTable: SpanDepthTable.Spain,
        // 5.8.3.3(1)-(2) and 5.8.6(3) (the guide's eq. 5.8): k1 = 0.31, k2 = 0.62 where the bracing is verified uncracked, and
        // γcE = 1.2, as recommended.
        SwayK1: 0.31, SwayK2: 0.62, GammaCE: 1.2,
        // 6.4 (pages 98-101, eqs 6.57-6.63): ν' = 1 − fck/250 and k1, k2, k3; k4 = 3.0 is Anejo 19's 6.5.4(6), which the
        // guide prints as 3 (1 − fck/250) fcd (eq. 6.64): all the recommended values.
        NuPrimeFck: 250, NodeK1: 1.0, NodeK2: 0.85, NodeK3: 0.75, NodeK4: 3.0,
        // §4.2 (pages 44-46): the fire rows read CTE DB SI's tables as the guide copies them; Anejo 20 5.3.2(2) prints e_max = 0.15 h
        // and 2.4.2(3) ηfi = 0.7, the recommended values.
        FireTablesCte: true, FireLoadFactor: 0.7, FireEccentricityMax: 0.15,
        // §5.5.2, Table 5.5.2.a (page 60): the column strip takes 75 % of an interior support's moment (the middle strip 25 %), 100 %
        // of an exterior support's (and the middle strip 20 % more, 120 % in all, on the safe side of Annex I's 100 %) and 60 % of a
        // span's (40 %).
        FlatSlabShares: new FlatSlabStripShares(0.75, 0.25, 1.00, 0.20, 0.60, 0.40));
}
