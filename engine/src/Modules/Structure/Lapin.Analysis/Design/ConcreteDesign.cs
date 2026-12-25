using static Lapin.Analysis.Design.Checks;

namespace Lapin.Analysis.Design;

/// <summary>
/// The project's reinforced concrete values (docs/plan-fem.md §12.3): at the recommended profile γc 1.5, γs 1.15, αcc 1.0
/// (EN 1992-1-1's values, which the Romanian annex keeps by SCIA's list of national annexes; a project may name another NDP
/// profile, and its own γc, γs and αcc still win), B500 bars, the concrete cover to the stirrups and the bars' and stirrups'
/// diameters that give d; all the user's to change (analysis.setDesign).
/// </summary>
public sealed record ConcreteValues(double Fck, double Fyk = 500e6, double Cover = 0.030, double Bar = 0.016, double Stirrup = 0.008, double GammaC = 1.5, double GammaS = 1.15, double AlphaCc = 1.0)
{
    /// <summary>The EN 1992-1-1 national parameters these checks take (docs/plan-fem.md §12.3): the recommended ones unless the project names another profile.</summary>
    public ConcreteNdp Ndp { get; init; } = ConcreteNdp.RecommendedProfile;
    /// <summary>
    /// The nominal cover of a footing's bottom bars (m): 40 mm, the JRC's worked example (§4.2.1, page 110). A footing cast against the
    /// ground without blinding takes more (the Spanish guide's 70 mm); the project's own (analysis.setDesign footingCover) wins.
    /// </summary>
    public double FootingCover { get; init; } = 0.040;
    /// <summary>In kN/m² (the engine's units with metres and kN).</summary>
    public double Fcd => AlphaCc * Fck / GammaC / 1000;
    public double Fyd => Fyk / GammaS / 1000;
    public double FckMpa => Fck / 1e6;
    public double FykMpa => Fyk / 1e6;
    public double FydMpa => Fyk / GammaS / 1e6;
    /// <summary>fctm (MPa), EN 1992-1-1 Table 3.1: 0.30 fck^(2/3) up to C50/60.</summary>
    public double Fctm => FckMpa <= 50 ? 0.30 * Math.Pow(FckMpa, 2.0 / 3) : 2.12 * Math.Log(1 + (FckMpa + 8) / 10);
    /// <summary>fctd (MPa), 3.1.6(2)P: αct fctk,0.05/γc, with fctk,0.05 = 0.7 fctm (Table 3.1).</summary>
    public double Fctd => Ndp.AlphaCt * 0.7 * Fctm / GammaC;
    /// <summary>The distance from a face to the bars' axis (m): cover + stirrup + half a bar.</summary>
    public double Edge => Cover + Stirrup + Bar / 2;
    /// <summary>εyd = fyd/Es, Es = 200 GPa (3.2.7(4)).</summary>
    public double EpsYd => Fyd / Es;
    /// <summary>The reinforcement's modulus Es (kN/m²), 200 GPa (3.2.7(4)).</summary>
    public const double Es = 200e6;
    /// <summary>Ecm (kN/m²), EN 1992-1-1 Table 3.1: 22 [(fck + 8)/10]^0.3 GPa (22e6 kN/m² × the factor), normal-weight concrete.</summary>
    public double Ecm => 22e6 * Math.Pow((FckMpa + 8) / 10, 0.3);
    /// <summary>The rectangular stress block's depth factor λ (3.1.7(3), eq. 3.19–3.20): 0.8 up to C50/60.</summary>
    public double Lambda => FckMpa <= 50 ? 0.8 : 0.8 - (FckMpa - 50) / 400;
    /// <summary>The rectangular stress block's strength factor η (3.1.7(3), eq. 3.21–3.22): 1.0 up to C50/60.</summary>
    public double Eta => FckMpa <= 50 ? 1.0 : 1.0 - (FckMpa - 50) / 200;
    /// <summary>εc2, the strain at which the parabola-rectangle diagram reaches fcd (Table 3.1): 2.0 ‰ up to C50/60, 2.0 + 0.085 (fck − 50)^0.53 ‰ above.</summary>
    public double EpsC2 => (FckMpa <= 50 ? 2.0 : 2.0 + 0.085 * Math.Pow(Math.Min(FckMpa, 90) - 50, 0.53)) / 1000;
    /// <summary>εcu2, the ultimate strain of that diagram (Table 3.1): 3.5 ‰ up to C50/60, 2.6 + 35 [(90 − fck)/100]^4 ‰ above (2.6 ‰ at C90/105, the table's last class).</summary>
    public double EpsCu2 => (FckMpa <= 50 ? 3.5 : 2.6 + 35 * Math.Pow((90 - Math.Min(FckMpa, 90)) / 100, 4)) / 1000;
    /// <summary>The exponent n of the parabola-rectangle diagram (3.1.7(1), eq. 3.17; Table 3.1): 2.0 up to C50/60, 1.4 + 23.4 [(90 − fck)/100]^4 above.</summary>
    public double ExpN => FckMpa <= 50 ? 2.0 : 1.4 + 23.4 * Math.Pow((90 - Math.Min(FckMpa, 90)) / 100, 4);
    /// <summary>The block's stress over fck: η αcc / γc (0.567 for αcc 0.85, 0.667 for αcc 1.0 with γc 1.5).</summary>
    public double BlockRatio => Eta * AlphaCc / GammaC;
    /// <summary>The ductility limit of a section without redistribution, xu/d ≤ <see cref="ConcreteNdp.XuMax"/> (5.5(4) with δ = 1, k1 = 0.44, k2 = 1.25·(0.6 + 0.0014/εcu2): 0.45 recommended).</summary>
    public double XuMax => Ndp.XuMax;
    /// <summary>
    /// K' = M/(b d² fck) at x = <see cref="XuMax"/> d: the block λ x deep at η αcc fck/γc, its arm d − λ x/2 (0.167 with αcc 0.85 as the UK
    /// annex has it, 0.197 with αcc 1.0).
    /// </summary>
    public double KPrime => BlockRatio * Lambda * XuMax * (1 - Lambda * XuMax / 2);
    /// <summary>
    /// The lever arm z (m) at K (≤ K'), the same block's own equilibrium: z = d [0.5 + √(0.25 − K/(2 η αcc/γc))], which is d at K = 0
    /// and 0.82 d at K'. No cap is applied by default: 6.1's block has none, and the ductility limit the norm does impose is carried
    /// by K' (5.5(4) on xu/d), so a lightly reinforced section uses the arm the block gives. A profile that keeps a cap names it in
    /// <see cref="ConcreteNdp.LeverArmMax"/> (0.95 for z ≤ 0.95 d).
    /// </summary>
    public double LeverArm(double k, double d)
    {
        var z = d * (0.5 + Math.Sqrt(Math.Max(0, 0.25 - k / (2 * BlockRatio))));
        return Ndp.LeverArmMax is { } max ? Math.Min(max * d, z) : z;
    }
}

/// <summary>
/// Reinforced concrete sections after SR EN 1992-1-1 (§12.3), indicative, in the engine's units (m, kN, kN·m; areas m²):
/// a rectangle's bending reinforcement by the rectangular stress block (singly or doubly reinforced, K' at the profile's xu/d
/// - 0.45 recommended - from the project's αcc, γc and the block's λ, η: one concrete strength for bending, shear and columns),
/// shear (VRd,c, the stirrups for a variable strut, 1 ≤ cot θ ≤ 2.5 recommended), the minimum and maximum areas, the
/// span/depth ratio for deflection, a column's N with biaxial bending by strain compatibility (5.39) with its minimum
/// eccentricity and the nominal curvature's second-order moment (5.8.8), Wood–Armer's moments for slabs, punching at an interior column (6.4), and the effective flange width of a T-beam in sagging bending (5.3.2).
/// </summary>
public static class ConcreteDesign
{
    public const string Norm = "SR EN 1992-1-1";

    /// <summary>
    /// The effective flange width of a T- or an L-beam in sagging bending (m), EN 1992-1-1 5.3.2.1 eq. 5.7a/5.7b: the web plus,
    /// on each side of it, b_eff,i = 0.2 b_i + 0.1 l0 within both its limits (≤ 0.2 l0 and ≤ b_i), where b_i is the distance from
    /// the beam's axis to the next web (or the slab's edge) and l0 the length between points of zero moment (Figure 5.2). A side
    /// at 0 makes it an L-beam; both at 0 give the web back.
    /// </summary>
    public static double EffectiveFlange(double b1, double b2, double bw, double l0) =>
        bw + FlangeSide(b1, l0) + FlangeSide(b2, l0);

    /// <summary>One side's b_eff,i of 5.3.2.1, eq. 5.7a/5.7b: 0.2 b_i + 0.1 l0, at most 0.2 l0 and b_i (0 for a side of none).</summary>
    public static double FlangeSide(double b, double l0) => b <= 0 || l0 <= 0 ? 0 : Math.Min(b, Math.Min(0.2 * b + 0.1 * l0, 0.2 * l0));

    /// <summary>Bending reinforcement of a rectangle b × (d) for M ≥ 0 (kN·m): As in tension, As2 in compression (m²), K, z (m).</summary>
    public static (double As, double As2, double K, double Z) Bending(double m, double b, double d, double d2, ConcreteValues c)
    {
        if (m <= 0) return (0, 0, 0, c.LeverArm(0, d));
        var fck = c.Fck / 1000;
        var k = m / (b * d * d * fck);
        var fyd = c.Fyd;
        var kp = c.KPrime;
        if (k <= kp)
        {
            var z = c.LeverArm(k, d);
            return (m / (fyd * z), 0, k, z);
        }
        var zp = c.LeverArm(kp, d);
        var as2 = (k - kp) * fck * b * d * d / (fyd * (d - d2));
        return (kp * fck * b * d * d / (fyd * zp) + as2, as2, k, zp);
    }

    /// <summary>EN 1992-1-1 9.2.1.1(1), eq. 9.1N: As,min = 0.26 fctm/fyk bt d ≥ 0.0013 bt d (the profile's <see cref="ConcreteNdp.AsMinRatio"/> and <see cref="ConcreteNdp.AsMinFloor"/>).</summary>
    public static double MinAs(double b, double d, ConcreteValues c) => Math.Max(c.Ndp.AsMinRatio * c.Fctm / c.FykMpa, c.Ndp.AsMinFloor) * b * d;

    /// <summary>
    /// fyc,d (kN/m²), the strength a column's least longitudinal steel counts in As,min = 0.1 NEd/fyc,d (9.5.2(2)): fyd, at most the
    /// profile's <see cref="ConcreteNdp.ColumnFycdMax"/>.
    /// </summary>
    public static double ColumnFycd(ConcreteValues c) => c.Ndp.ColumnFycdMax is { } cap ? Math.Min(c.Fyd, cap * 1000) : c.Fyd;

    /// <summary>
    /// A wall's least horizontal steel (m² a metre of height, both faces together) of thickness t (m) where the profile states a share of
    /// Ac in place of 9.6.3(1)'s rule (<see cref="ConcreteNdp.WallHorizontalRatioB400"/> under fyk 500 MPa,
    /// <see cref="ConcreteNdp.WallHorizontalRatioB500"/> from it); null where it states none.
    /// </summary>
    public static double? WallHorizontalMin(double t, ConcreteValues c) =>
        (c.FykMpa < 500 ? c.Ndp.WallHorizontalRatioB400 : c.Ndp.WallHorizontalRatioB500) is { } ratio
            ? ratio * Math.Min(t, c.Ndp.WallHorizontalThicknessMax ?? t)
            : null;

    /// <summary>
    /// <see cref="WallHorizontalMin"/> at a height z (m) above the wall's base, of a wall h (m) high: where the profile states a reduced
    /// share (9.21), the upper part above max(h/2, 2.5 m) takes it instead. Null where the profile states no share at all.
    /// </summary>
    public static double? WallHorizontalMinAt(double t, ConcreteValues c, double z, double h)
    {
        var full = WallHorizontalMin(t, c);
        if (full is null || c.Ndp.WallHorizontalRatioReduced is not { } reduced) return full;
        return z > Math.Max(h / 2, 2.5) ? reduced * Math.Min(t, c.Ndp.WallHorizontalThicknessMax ?? t) : full;
    }

    /// <summary>
    /// VRd,c (kN), 6.2.2(1) eq. 6.2a/b: [CRd,c k (100 ρl fck)^(1/3) + k1 σcp] bw d ≥ (vmin + k1 σcp) bw d, with k1 the profile's
    /// 0.15 and σcp (MPa, compression positive, at most 0.2 fcd) the section's axial stress. σcp is nought for a section with no
    /// axial force, and a member in net tension loses resistance with it; the result never drops below zero.
    /// </summary>
    public static (double VRdc, double K, double Vmin) VRdc(double bw, double d, double asl, ConcreteValues c, double sigmaCp = 0)
    {
        var k = Math.Min(2, 1 + Math.Sqrt(0.2 / d));
        var rho = Math.Min(0.02, asl / (bw * d));
        var fck = c.FckMpa;
        var crdc = c.Ndp.Crdc / c.GammaC;
        var vmin = c.Ndp.Vmin * Math.Pow(k, 1.5) * Math.Sqrt(fck);
        // fcd is kN/m² and σcp MPa, as 6.2.2(1)'s k1 σcp is: 0.2 fcd in MPa is the clause's cap on σcp.
        var sc = Math.Min(sigmaCp, 0.2 * c.Fcd / 1000);
        var v = Math.Max(crdc * k * Math.Pow(100 * rho * fck, 1.0 / 3), vmin) + c.Ndp.SigmaCpK1 * sc;
        return (Math.Max(0, v) * bw * d * 1000, k, vmin);
    }

    /// <summary>
    /// The stirrups (6.2.3) for VEd (kN): Asw/s (m²/m) at the largest cot θ in the profile's range (1 to 2.5 recommended) for
    /// which VEd ≤ VRd,max, z = 0.9 d; null when VEd is over VRd,max even at the profile's least cot θ. ρw,min = 0.08 √fck/fyk (9.5N) gives the least.
    /// </summary>
    public static (double AswS, double CotTheta, double VRdMax, double AswSMin)? Stirrups(double vEd, double bw, double d, ConcreteValues c)
    {
        var z = 0.9 * d;
        double VMax(double cot) => VRdMax(bw, d, cot, c);
        var min = c.Ndp.RhoWMin * Math.Sqrt(c.FckMpa) / c.FykMpa * bw;
        if (vEd > VMax(c.Ndp.CotThetaMin)) return null;
        double cotT;
        if (vEd <= VMax(c.Ndp.CotThetaMax)) cotT = c.Ndp.CotThetaMax;
        else
        {
            // VRd,max falls as cot θ grows past 1: the cot θ where VRd,max = VEd, 1/(cot + tan) = VEd/(bw z ν1 fcd).
            var r = bw * 0.9 * d * Nu1(c) * c.Fcd / vEd;
            cotT = (r + Math.Sqrt(Math.Max(0, r * r - 4))) / 2;
            cotT = Math.Clamp(cotT, c.Ndp.CotThetaMin, c.Ndp.CotThetaMax);
        }
        var fywd = c.Fyd;
        return (Math.Max(min, vEd / (z * fywd * cotT)), cotT, VMax(cotT), min);
    }

    /// <summary>ν1 = 0.6 (1 − fck/250), the strength reduction of concrete cracked in shear (6.2.3(3), eq. 6.6N; the profile's 0.6 and 250).</summary>
    public static double Nu1(ConcreteValues c) => c.Ndp.Nu1Factor * (1 - c.FckMpa / c.Ndp.Nu1Fck);

    /// <summary>
    /// A T-beam's web–flange junction (<see cref="WebFlange(double, double, double, double, double, double, ConcreteValues)"/>):
    /// the shear stress at the junction vEd, fctd, the k fctd under which no transverse reinforcement is needed, and the angle and
    /// area the clauses take past it, all in kN/m² and m²/m.
    /// </summary>
    /// <param name="VEd">The longitudinal shear stress at the junction (kN/m²), 6.2.4(3).</param>
    /// <param name="Fctd">fctd (kN/m²), 3.1.6(2)P.</param>
    /// <param name="Limit">k fctd (kN/m²), the stress 6.2.4(6) needs no transverse reinforcement above flexure's below.</param>
    /// <param name="CotThetaF">The strap angle taken (cot θf), 6.2.4(4).</param>
    /// <param name="VRdMax">The strut's capacity at that angle (kN/m²), 6.2.4(4) eq. 6.22.</param>
    /// <param name="AsfS">The transverse reinforcement per metre (m²/m), eq. 6.21; nought where the junction needs none.</param>
    /// <param name="Utilisation">vEd over the strut's capacity at cot θf = 1: over 1 the flange cannot carry the shear at all.</param>
    public sealed record FlangeShearReading(double VEd, double Fctd, double Limit, double CotThetaF, double VRdMax, double AsfS, double Utilisation);

    /// <summary>VRd,max (kN), 6.2.3(3) eq. 6.9 with αcw = 1 and z = 0.9 d: bw z ν1 fcd / (cot θ + tan θ).</summary>
    public static double VRdMax(double bw, double d, double cotTheta, ConcreteValues c) => bw * 0.9 * d * Nu1(c) * c.Fcd / (cotTheta + 1 / cotTheta);

    /// <summary>
    /// The thin wall a solid rectangle resists torsion with (6.3.2(1)): tef = A/u, at least twice the distance from a face to the
    /// longitudinal bars' axis; Ak the area inside the walls' centre lines and uk its perimeter (m, m², m). Null where such a wall
    /// is as thick as the section.
    /// </summary>
    public static (double Tef, double Ak, double Uk)? ThinWall(double b, double h, ConcreteValues c)
    {
        var tef = Math.Max(b * h / (2 * (b + h)), 2 * c.Edge);
        return tef < Math.Min(b, h) ? (tef, (b - tef) * (h - tef), 2 * (b + h - 2 * tef)) : null;
    }

    /// <summary>The largest spacing of torsion links (m), 9.2.3(3): u/8 of the outer perimeter, 9.2.2(6)'s 0.75 d and the smaller side.</summary>
    public static double TorsionLinkSpacing(double b, double h, double d) => Math.Min(Math.Min((b + h) / 4, 0.75 * d), Math.Min(b, h));

    /// <summary>A solid rectangle's section in torsion with its shear (6.3.2), both at one strut angle (6.3.2(2)).</summary>
    /// <param name="Tef">The wall's thickness (m).</param>
    /// <param name="Ak">The area inside the wall's centre line (m²).</param>
    /// <param name="Uk">That line's length (m).</param>
    /// <param name="TRdc">The torsional cracking moment (kN·m), 6.31: τ = fctd in eq. 6.26.</param>
    /// <param name="TRdMax">The struts' resistance to torsion alone (kN·m) at <paramref name="CotTheta"/>, eq. 6.30.</param>
    /// <param name="VRdMax">Their resistance to shear alone (kN) at the same angle, eq. 6.9.</param>
    /// <param name="CotTheta">The largest cot θ in the profile's range that eq. 6.29 allows.</param>
    /// <param name="AtS">The torsion's steel in one leg of the closed link (m²/m).</param>
    /// <param name="AslSum">The torsion's longitudinal steel all round (m²), eq. 6.28.</param>
    /// <param name="AswS">The link's two legs together (m²/m), shear and torsion, at least ρw,min.</param>
    /// <param name="Utilisation">Eq. 6.29 at the least cot θ: over 1 the section is too small, and no steel is given.</param>
    /// <param name="MinimumOnly">Eq. 6.31 holds: minimum reinforcement only.</param>
    public sealed record TorsionReading(double Tef, double Ak, double Uk, double TRdc, double TRdMax, double VRdMax, double CotTheta, double AtS, double AslSum, double AswS, double Utilisation, bool MinimumOnly);

    /// <summary>
    /// Torsion TEd (kN·m) with the shear VEd (kN) on a solid rectangle b × h, whose shear takes bw, d and VRd,c (6.3.2);
    /// null where the section has no <see cref="ThinWall"/>.
    /// </summary>
    public static TorsionReading? Torsion(double tEd, double vEd, double vRdc, double b, double h, double bw, double d, ConcreteValues c)
    {
        if (ThinWall(b, h, c) is not { } wall) return null;
        var (tef, ak, uk) = wall;
        var (t, v) = (Math.Abs(tEd), Math.Abs(vEd));
        var (low, high) = (c.Ndp.CotThetaMin, c.Ndp.CotThetaMax);
        double TMax(double cot) => 2 * Nu1(c) * c.Fcd * ak * tef / (cot + 1 / cot);
        var tRdc = 2 * ak * tef * c.Fctd * 1000;
        var u = t / TMax(low) + v / VRdMax(bw, d, low, c);
        // Both resistances of 6.29 fall as 1/(cot θ + tan θ), so the struts allow cot θ + tan θ up to (low + 1/low)/u.
        var sum = (low + 1 / low) / u;
        var cotT = u > 1 ? low : sum >= high + 1 / high ? high : Math.Clamp((sum + Math.Sqrt(Math.Max(0, sum * sum - 4))) / 2, low, high);
        var minimum = u <= 1 && vRdc > 0 && t / tRdc + v / vRdc <= 1;
        var designed = u <= 1 && !minimum;
        var atS = designed ? t / (2 * ak * c.Fyd * cotT) : 0;
        var asl = designed ? t * uk * cotT / (2 * ak * c.Fyd) : 0;
        var least = c.Ndp.RhoWMin * Math.Sqrt(c.FckMpa) / c.FykMpa * bw;
        var aswS = designed ? Math.Max(least, v / (0.9 * d * c.Fyd * cotT) + 2 * atS) : minimum ? least : 0;
        return new TorsionReading(tef, ak, uk, tRdc, TMax(cotT), VRdMax(bw, d, cotT, c), cotT, atS, asl, aswS, u, minimum);
    }

    /// <summary>
    /// The web–flange shear of a T-beam (6.2.4): the longitudinal shear stress vEd at the junction between one side of the flange
    /// and the web, the transverse reinforcement 6.2.4(4) asks where 6.2.4(6) does not excuse it, and the strut's capacity. The
    /// flange force grows with the bending moment as M/z, its share of one overhang b_i/beff, so over the length — dM/dx being
    /// the shear force V — it grows by V b_i/(beff z) a metre, against a junction hf deep (6.2.4(3), eq. 6.20):
    /// vEd = V b_i/(beff z hf), the reading the JRC's worked example takes. Up to k fctd no transverse reinforcement above
    /// flexure's is needed (6.2.4(6)); past it Asf/sf = vEd hf/(cot θf fywd) (eq. 6.21) at the largest cot θf in [1, the profile's
    /// compression-flange limit] whose strut carries vEd (eq. 6.22, ν1 fcd sin θf cos θf), which is the least steel. z is 0.9 d,
    /// the arm the shear design takes. An utilisation over 1 says no angle's strut carries vEd: the flange is too thin or the web
    /// too narrow, and no transverse steel helps (the reading then keeps cot θf = 1 and asks for no bars). Engine units: m, kN,
    /// kN/m²; v is the shear force the flange force grows with.
    /// </summary>
    public static FlangeShearReading WebFlange(double bw, double beff, double side, double hf, double d, double v, ConcreteValues c)
    {
        var stress = Math.Abs(v) * side / (beff * 0.9 * d * hf);
        var fctd = c.Fctd * 1000;
        var nu = Nu1(c) * c.Fcd;
        // The strut's share of its own capacity at cot θf: ν1 fcd sin θf cos θf = ν1 fcd cot θf/(1 + cot² θf), highest at 1.
        static double Cap(double nu, double cot) => nu * cot / (1 + cot * cot);
        var cotMax = c.Ndp.CotThetaFCompression;
        var strut = Cap(nu, 1);
        var carries = stress <= strut * (1 + 1e-9);
        var cot = !carries ? 1
            : stress <= Cap(nu, cotMax) ? cotMax
            : Math.Min(cotMax, (nu + Math.Sqrt(Math.Max(0, nu * nu - 4 * stress * stress))) / (2 * stress));
        var limit = c.Ndp.FlangeShearK * fctd;
        var bars = carries && stress > limit ? stress * hf / (cot * c.Fyd) : 0;
        return new FlangeShearReading(stress, fctd, limit, cot, Cap(nu, cot), bars, stress / strut);
    }

    /// <summary>The limiting span/effective depth (7.4.2, eq. 7.16a/b) for ρ, ρ′ (ratios) and the structural system's K (Table 7.4N).</summary>
    public static double SpanDepth(double rho, double rho2, double fckMpa, double k)
    {
        var rho0 = Math.Sqrt(fckMpa) * 1e-3;
        rho = Math.Max(rho, 1e-6);
        var sq = Math.Sqrt(fckMpa);
        return rho <= rho0
            ? k * (11 + 1.5 * sq * rho0 / rho + 3.2 * sq * Math.Pow(rho0 / rho - 1, 1.5))
            : k * (11 + 1.5 * sq * rho0 / Math.Max(1e-9, rho - rho2) + sq / 12 * Math.Sqrt(rho2 / rho0));
    }

    /// <summary>
    /// σsu (MPa), the steel stress the quasi-permanent moment gives where the ultimate moment would take the steel to fyd, on the
    /// worked examples' approximation σsu = fyd Mqp/MEd (the CCIP's Figure C3 reads it from gk/qk and ψ2; the JRC's §3.3.1.4 writes it so):
    /// one lever arm for both moments, which the cracked section's own would not give exactly.
    /// </summary>
    public static double SteelStressSu(double fydMpa, double mqp, double med) => fydMpa * mqp / med;

    /// <summary>
    /// σs (MPa) of 7.4.2(2) eq. 7.17 as the worked examples write it, σs = σsu (As,req/As,prov)/δ: the steel stress under the
    /// quasi-permanent load, from the stress it has at ultimate σsu, the steel the bending needs against the steel provided and the
    /// ratio δ of the moment after redistribution to the one before (1 where none is made).
    /// </summary>
    public static double ServiceSteelStress(double sigmaSu, double asReq, double asProv, double delta = 1.0) =>
        sigmaSu * (asReq / asProv) / delta;

    /// <summary>
    /// σs (MPa) where the quasi-permanent moment is not known: 7.4.2(2)'s conservative estimate 310/σs = 500/(fyk As,req/As,prov), which
    /// takes σs = 310 (fyk/500) As,req/As,prov. With no bars given (As,prov nought) As,prov is As,req.
    /// </summary>
    public static double SteelStressEq717(double fykMpa, double asReq, double asProv) =>
        310 * (fykMpa / 500) * (asProv > 0 ? asReq / asProv : 1);

    /// <summary>
    /// F3 of 7.4.2(2): (310/σs)^e, e the profile's exponent (1 in EN 1992-1-1, ½ in the guide of Spain), held to the profile's ceiling
    /// where it has one (1.5 in the UK annex). EN sets no floor, so a σs over 310 lowers the limit.
    /// </summary>
    public static double SteelStressFactor(double sigmaS, ConcreteNdp ndp)
    {
        var f = sigmaS > 0 ? Math.Pow(310 / sigmaS, ndp.SteelStressExponent) : double.PositiveInfinity;
        return ndp.SteelStressFactorMax is { } max ? Math.Min(f, max) : f;
    }

    /// <summary>F1 of 7.4.2(2): the profile's factor (0.8) where a flange is wider than three webs (the profile's ratio); a flange of exactly three is not.</summary>
    public static double WideFlangeFactor(double flangeOverWeb, ConcreteNdp ndp) =>
        flangeOverWeb > ndp.RibWideFlangeRatio + 1e-9 ? ndp.RibWideFlangeFactor : 1.0;

    /// <summary>
    /// F2 of 7.4.2(2): 7/leff (m) for a beam or slab other than a flat slab spanning over 7 m, and 8.5/leff for a flat slab spanning over
    /// 8.5 m, where it carries partitions liable to be damaged by the deflection; 1 without them.
    /// </summary>
    public static double LongSpanFactor(double leff, bool flatSlab, bool partitions)
    {
        var limit = flatSlab ? 8.5 : 7.0;
        return partitions && leff > limit ? limit / leff : 1.0;
    }

    /// <summary>
    /// A rectangle b × h (bending about the axis along b, so h the lever's direction) with As/2 at each face d2 from it: the
    /// moment of resistance (kN·m) at the axial force n (kN, compression positive) by strain compatibility. The concrete takes
    /// the parabola-rectangle diagram of 3.1.7(1) (eq. 3.17–3.18, εc2, εcu2 and n of Table 3.1) integrated exactly over the
    /// compressed depth, not the rectangular block of 3.1.7(3): the block is a bending device, and at a column's high axial
    /// load, where the neutral axis nears or passes the far face, it reads a resistance over the diagram's (a 500 mm square
    /// C30/37 section with 8 H20: 6 % over at 4384 kN, the neutral axis still inside the section, and 14 % at 5500 kN, beyond it).
    /// The strain is εcu2 at the more compressed face while the neutral axis x is inside the section; past it the strain pivots
    /// on εc2 at (1 − εc2/εcu2) h from that face (6.1(5): 3h/7 up to C50/60). The steel is elastic–plastic (3.2.7(2), Es), and
    /// a bar in compressed concrete takes out the diagram's stress at its own strain, since that stress acts over the gross
    /// section (3 % of the resistance at 4384 kN in the same section). Null when n is beyond the section's axial resistance
    /// either way.
    /// </summary>
    public static double? MomentResistance(double n, double b, double h, double d2, double asTotal, ConcreteValues c)
    {
        var (fcd, fyd) = (c.Fcd, c.Fyd);
        var es = ConcreteValues.Es;
        var half = asTotal / 2;
        var (ec2, ecu2, exp) = (c.EpsC2, c.EpsCu2, c.ExpN);
        var pivot = h * (1 - ec2 / ecu2);
        // The diagram's stress (kN/m²) at the strain e; concrete takes no tension.
        double Stress(double e) => e <= 0 ? 0 : e >= ec2 ? fcd : fcd * (1 - Math.Pow(1 - e / ec2, exp));
        // The diagram's stress over fcd, 1 − t^n with t = 1 − ε/εc2, integrated from t1 to t2: its area, and its first moment from t1.
        double Area(double t1, double t2) => (t2 - t1) - (Math.Pow(t2, exp + 1) - Math.Pow(t1, exp + 1)) / (exp + 1);
        double Moment(double t1, double t2) =>
            (t2 * t2 - t1 * t1) / 2 - (Math.Pow(t2, exp + 2) - Math.Pow(t1, exp + 2)) / (exp + 2) - t1 * Area(t1, t2);
        (double N, double M) At(double x)
        {
            var (top, slope) = x <= h ? (ecu2, ecu2 / x) : (ec2 * x / (x - pivot), ec2 / (x - pivot));
            double Eps(double y) => top - slope * y;
            var depth = Math.Min(x, h);
            // From the face down to εc2 the diagram is flat at fcd; below it the strain falls to Eps(depth) ≥ 0 along the parabola.
            var flat = top > ec2 ? Math.Min(depth, (top - ec2) / slope) : 0;
            var (f, s) = (fcd * flat, fcd * flat * flat / 2);
            if (flat < depth)
            {
                var (t1, t2) = (Math.Max(0, 1 - Eps(flat) / ec2), Math.Min(1, 1 - Eps(depth) / ec2));
                var scale = fcd * ec2 / slope;
                var part = scale * Area(t1, t2);
                f += part;
                s += flat * part + scale * ec2 / slope * Moment(t1, t2);
            }
            var nc = f * b;
            double Bar(double y)
            {
                var e = Eps(y);
                return Math.Clamp(e * es, -fyd, fyd) - Stress(e);
            }
            var (s1, s2) = (Bar(d2), Bar(h - d2));
            var nn = nc + half * s1 + half * s2;
            var mm = (f * h / 2 - s) * b + half * s1 * (h / 2 - d2) - half * s2 * (h / 2 - d2);
            return (nn, mm);
        }
        // x → ∞: the whole section at εc2, the concrete less the bars' area.
        var nMax = (b * h - asTotal) * fcd + asTotal * Math.Min(fyd, ec2 * es);
        var nMin = -asTotal * fyd;
        if (n >= nMax || n <= nMin) return null;
        double lo = 1e-6, hi = 1e3;
        if (At(lo).N > n) return Math.Max(0, At(lo).M);
        // N reaches nMax only as x → ∞, with nMax − N falling as 1/x, so a load just under the axial limit has its neutral axis
        // far beyond the section (2 km for 7999.93 kN against a limit of 8000 kN: C25, 0.5 × 0.5 m, 1 % steel); the 1e9 m
        // cap keeps top − εc2 above double precision's rounding.
        while (At(hi).N < n && hi < 1e9) hi *= 10;
        for (var i = 0; i < 200; i++)
        {
            var mid = Math.Sqrt(lo * hi);
            if (At(mid).N < n) lo = mid; else hi = mid;
            if (hi / lo < 1 + 1e-12) break;
        }
        return Math.Max(0, At(Math.Sqrt(lo * hi)).M);
    }

    /// <summary>EN 1992-1-1 5.8.8.2(3) / 5.39's exponent a for a rectangle by NEd/NRd (0.1 → 1.0, 0.7 → 1.5, 1.0 → 2.0).</summary>
    public static double BiaxialA(double ratio) => Interp([(0.1, 1.0), (0.7, 1.5), (1.0, 2.0)], ratio);

    /// <summary>The basic control perimeter u1 = u0 + 4πd, 2d from the column's face (6.4.2(1), Figure 6.13); u0 = 2(b + h) for a rectangle.</summary>
    public static double ControlPerimeter1(double b, double h, double d) => 2 * (b + h) + 4 * Math.PI * d;

    /// <summary>
    /// The loaded perimeter u0 and the basic control perimeter u1 of an edge column (6.4.2(4) and Figure 6.15, 6.4.5(3)):
    /// the control perimeter at 2d is cut by the slab's edge, so only its part inside the slab counts — three sides of the loaded
    /// area's face (c2 along the edge, c1 up each side) and the two quarter arcs of radius 2d, u1 = c2 + 2 c1 + 2πd; and u0 is the
    /// face perimeter there, c2 + 2 × 1.5d at most, since beyond 1.5d from the face the stress has spread, so
    /// u0 = min(c2 + 2 c1, c2 + 3d) (6.4.5(3)); c1 is the column's side perpendicular to the free edge and c2 the side along it.
    /// </summary>
    /// <param name="loaded1">The column's own side across the edge when it stands back from it; c1 when flush. u0 takes the loaded
    /// area's own sides, the control perimeter the setback ones.</param>
    /// <param name="loaded2">The column's own side along the edge when it stands back from it; c2 when flush.</param>
    public static (double U0, double U1) EdgePerimeters(double c1, double c2, double d, double? loaded1 = null, double? loaded2 = null) =>
        (Math.Min((loaded2 ?? c2) + 2 * (loaded1 ?? c1), (loaded2 ?? c2) + 3 * d), c2 + 2 * c1 + 2 * Math.PI * d);

    /// <summary>
    /// The same for a corner column (6.4.2(4) and Figure 6.15): two sides of the loaded area's face, c1 and c2, and one quarter arc
    /// of radius 2d, u1 = c1 + c2 + πd; and u0 = min(c1 + c2, 3d) (6.4.5(3)), the two faces 1.5d each at most.
    /// </summary>
    public static (double U0, double U1) CornerPerimeters(double c1, double c2, double d, double? loaded1 = null, double? loaded2 = null) =>
        (Math.Min((loaded1 ?? c1) + (loaded2 ?? c2), 3 * d), c1 + c2 + Math.PI * d);

    /// <summary>
    /// k of 6.4.3's general expression for β, by the column's sides c1/c2, c1 being the side parallel to the eccentricity
    /// (Table 6.1): 0.45, 0.60, 0.70 and 0.80 at 0.5, 1, 2 and 3, linear between and held below 0.5 and above 3.
    /// </summary>
    public static double MomentK(double c1, double c2) => Interp([(0.5, 0.45), (1.0, 0.60), (2.0, 0.70), (3.0, 0.80)], c1 / c2);

    /// <summary>
    /// The plastic section modulus W1 of a rectangular interior column, about the axis of the eccentricity (6.4.3):
    /// W1 = c1²/2 + c1 c2 + 4 c2 d + 16 d² + 2π d c1, c1 the side parallel to it and c2 the other.
    /// </summary>
    public static double W1Rectangle(double c1, double c2, double d) =>
        c1 * c1 / 2 + c1 * c2 + 4 * c2 * d + 16 * d * d + 2 * Math.PI * d * c1;

    /// <summary>
    /// β of 6.4.3's general expression where the simplified values of Figure 6.21N may not be used: 
    /// β = 1 + k (MEd/VEd)(u1/W1), MEd the unbalanced moment the slab hands the column about the axis of the eccentricity.
    /// Never below 1: a column whose moment is nought takes the whole reaction evenly round its perimeter.
    /// </summary>
    public static double BetaGeneral(double k, double MEd, double VEd, double u1, double W1) =>
        VEd > 1e-9 && W1 > 1e-9 ? Math.Max(1, 1 + k * MEd / VEd * u1 / W1) : 1;

    /// <summary>
    /// β of 6.4.3's general expression at an interior round column (eq. 6.42): β = 1 + 0.6π e/(D + 4d), e = MEd/VEd, MEd the
    /// unbalanced moment (its resultant in plan: a circle has no side to tell the axes apart). Never below 1.
    /// </summary>
    public static double BetaCircle(double MEd, double VEd, double D, double d) =>
        VEd > 1e-9 && D + 4 * d > 1e-9 ? Math.Max(1, 1 + 0.6 * Math.PI * (MEd / VEd) / (D + 4 * d)) : 1;

    /// <summary>
    /// Punching shear at an interior column whose loaded area is a rectangle b × h (6.4): its perimeter u0 = 2(b + h), then the
    /// basic control perimeter and the rest as <see cref="Punching(double, double, double, double, double, double, double, ConcreteValues)"/>.
    /// </summary>
    public static (double U0, double U1, double VEd0, double VEd1, double VRdMax, double VRdc, double K, double RhoL, double Vmin) Punching(
        double b, double h, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
        => Punching(2 * (b + h), d, vEd, beta, asx, asy, c, sigmaCp);

    /// <summary>
    /// Punching shear at an interior column (6.4) with a loaded area of any convex plan whose perimeter is <paramref name="u0"/>
    /// (a rectangle's 2(b + h), a circle's πD): the basic control perimeter u1 = u0 + 4πd, 2d from the loaded area's face
    /// (6.4.2(1), Figure 6.13), which holds for any convex loaded area — offsetting its outline by 2d with rounded corners adds
    /// 4πd to the perimeter; the design shear stresses vEd = β VEd/(u d) at each; the upper limit VRd,max =
    /// <see cref="ConcreteNdp.VRdMaxFactor"/> ν fcd at u0 (6.4.5(3), ν <see cref="Nu1"/>); and the resistance without shear
    /// reinforcement VRd,c = CRd,c k (100 ρl fck)^(1/3) + k1 σcp ≥ vmin + k1 σcp (6.4.4(1), eq. 6.47 and 6.3N), with CRd,c =
    /// <see cref="ConcreteNdp.Crdc"/>/γc, k1 = 0.1, k = 1 + √(200/d) ≤ 2 and ρl = √(ρx ρy) ≤ 0.02. CRd,c, vmin and the ν fcd
    /// coefficient are the profile's, as 6.2.2's and 6.2.3's are, so a national annex's values reach this check too. σcp is in MPa,
    /// compression positive (a slab in tension lowers the resistance), and the result never drops below zero. Engine units: u0 and d
    /// in m, vEd the column's reaction in kN (β given apart, as 6.4.3 has it), asx and asy the tension bars per metre (m²/m) in the
    /// two directions; the stresses come back in kN/m².
    /// </summary>
    public static (double U0, double U1, double VEd0, double VEd1, double VRdMax, double VRdc, double K, double RhoL, double Vmin) Punching(
        double u0, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
        => PunchingAt(u0, u0 + 4 * Math.PI * d, d, vEd, beta, asx, asy, c, sigmaCp);

    /// <summary>
    /// Punching shear at an edge column whose loaded area is the rectangle c1 × c2, c1 its side perpendicular to the slab's free
    /// edge and c2 the one along it (6.4.2(4), Figure 6.15): its basic control perimeter and the rest as
    /// <see cref="PunchingAt(double, double, double, double, double, double, double, ConcreteValues, double)"/>.
    /// </summary>
    public static (double U0, double U1, double VEd0, double VEd1, double VRdMax, double VRdc, double K, double RhoL, double Vmin) PunchingEdge(
        double c1, double c2, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0, double? loaded1 = null, double? loaded2 = null)
    {
        var (u0, u1) = EdgePerimeters(c1, c2, d, loaded1, loaded2);
        return PunchingAt(u0, u1, d, vEd, beta, asx, asy, c, sigmaCp);
    }

    /// <summary>The same at a corner column (6.4.2(4), Figure 6.15), its two free sides c1 and c2.</summary>
    public static (double U0, double U1, double VEd0, double VEd1, double VRdMax, double VRdc, double K, double RhoL, double Vmin) PunchingCorner(
        double c1, double c2, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0, double? loaded1 = null, double? loaded2 = null)
    {
        var (u0, u1) = CornerPerimeters(c1, c2, d, loaded1, loaded2);
        return PunchingAt(u0, u1, d, vEd, beta, asx, asy, c, sigmaCp);
    }

    /// <summary>
    /// The same at a column of any position whose loaded perimeter is <paramref name="u0"/> and whose <em>basic</em> control
    /// perimeter is <paramref name="u1"/>: u0 + 4πd at an interior column, the edge or corner control perimeter of 6.4.2(4)
    /// (Figure 6.15) at an edge or a corner one. Both stresses take the same β and d.
    /// </summary>
    public static (double U0, double U1, double VEd0, double VEd1, double VRdMax, double VRdc, double K, double RhoL, double Vmin) PunchingAt(
        double u0, double u1, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
    {
        var fck = c.FckMpa;
        var k = Math.Min(2, 1 + Math.Sqrt(0.2 / d));
        var rhoL = Math.Min(0.02, Math.Sqrt(asx / d * (asy / d)));
        var crdc = c.Ndp.Crdc / c.GammaC;
        // 6.47 and 6.3N are stresses (MPa) and come back as kN/m²; the ν fcd coefficient is the profile's.
        var vmin = c.Ndp.Vmin * Math.Pow(k, 1.5) * Math.Sqrt(fck);
        // 6.4.4(1): vRd,c = CRd,c k (100 ρl fck)^(1/3) + k1 σcp ≥ vmin + k1 σcp (k1 = 0.1, σcp in MPa, compression positive). The floor
        // at zero keeps a slab in net tension from reading a resistance that would hide the need for shear reinforcement.
        var vRdc = Math.Max(0, Math.Max(crdc * k * Math.Cbrt(100 * rhoL * fck), vmin) + 0.1 * sigmaCp);
        return (u0, u1, beta * vEd / (u0 * d), beta * vEd / (u1 * d), c.Ndp.VRdMaxFactor * Nu1(c) * c.Fcd, vRdc * 1000, k, rhoL, vmin * 1000);
    }

    /// <summary>
    /// The punching shear reinforcement 6.4.5 asks for and 9.4.3 details, for an interior column whose vEd at u1 is over vRd,c
    /// (<see cref="Punching"/> gives that pair). Everything is in the engine's units: m, m², kN/m², with a link leg's area per link.
    /// </summary>
    /// <param name="FywdEf">fywd,ef = 250 + 0.25 d ≤ fywd (MPa, d in mm), 6.4.5(1).</param>
    /// <param name="Uout">
    /// The control perimeter at which no reinforcement is needed any more, uout = β VEd/(vRd,c d) (m), 6.4.5(4): beyond it vEd is
    /// back under vRd,c, so no link leg crosses it.
    /// </param>
    /// <param name="First">The first perimeter's distance from the column's face (m), d/2 at most, 9.4.3(4).</param>
    /// <param name="Last">
    /// The outermost perimeter's distance from the column's face (m): kd within uout, 6.4.5(4) and 9.4.3(1), where
    /// <see cref="ConcreteNdp.PunchK"/> is k.
    /// </param>
    /// <param name="Sr">The radial spacing of the perimeters (m): the even spacing that keeps <see cref="Last"/> at kd within uout, 0.75 d at most (9.4.3(1)).</param>
    /// <param name="Perimeters">How many perimeters of link legs that takes, at least two (9.4.3(1)).</param>
    /// <param name="Asw">
    /// The area of one perimeter of links around the column (m², all its legs), from 6.52 with vRd,cs = vEd at u1: Asw = (vEd − 0.75
    /// vRd,c) sr u1/(1.5 fywd,ef) (6.4.5(1), eq. 6.52).
    /// </param>
    /// <param name="AswMin">
    /// The least area of one link leg (m²), 9.4.3(2) eq. 9.11 at α = 90°: Asw,min (1.5 sin α + cos α)/(sr st) ≥ 0.08 √fck/fyk, so
    /// 0.08 √fck/fyk · sr · st / 1.5. Its 0.08 is the profile's ρw,min coefficient of 9.5N (<see cref="ConcreteNdp.RhoWMin"/>),
    /// 0.08 % at C25/30 and B500.
    /// </param>
    /// <param name="StInner">The greatest spacing of the legs round a perimeter within u1 (m), 1.5 d (9.4.3(1)).</param>
    /// <param name="StOuter">The same outside u1, 2 d, where that part of the perimeter is counted (9.4.3(1), Figure 6.22).</param>
    /// <param name="VRdcs">The resistance with that reinforcement at u1 (kN/m²), 6.52: vEd, back out of the design.</param>
    public sealed record PunchingLinks(
        double FywdEf, double Uout, double First, double Last, double Sr, int Perimeters, double Asw, double AswMin,
        double StInner, double StOuter, double VRdcs)
    {
        /// <summary>The outermost perimeter's own length (m): where the links stop, u(last) in the column's own shape.</summary>
        public double ULast { get; init; }
    }

    /// <summary>
    /// The punching shear reinforcement of an interior column (6.4.5) and the layout 9.4.3 asks for, or null when the slab needs
    /// none (vEd at u1 ≤ vRd,c) or none can help (vEd at u0 over vRd,max: the slab crushes at the loaded area, 6.4.5(3)). The links
    /// are vertical (α = 90°, sin α = 1); bent-up bars (9.4.3(3)) and stud rails with headed anchors are not worked out. The
    /// perimeters are spread evenly from d/2 around the column to kd within uout, so the radial spacing comes out under 0.75 d and
    /// the outermost perimeter sits exactly kd inside uout.
    /// </summary>
    public static PunchingLinks? PunchingReinforcement(double b, double h, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
        => PunchingReinforcement(2 * (b + h), d, vEd, beta, asx, asy, c, sigmaCp);

    /// <summary>The same for a loaded area of any convex plan whose perimeter is <paramref name="u0"/> (a circle's πD).</summary>
    public static PunchingLinks? PunchingReinforcement(double u0, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
        => PunchingReinforcementAt(u0, u0 + 4 * Math.PI * d, x => u0 + 2 * Math.PI * x, d, vEd, beta, asx, asy, c, sigmaCp);

    /// <summary>
    /// The same at an edge column, c1 × c2 with c1 its side perpendicular to the slab's free edge (6.4.2(4), Figure 6.15): its
    /// basic control perimeter and the rest as <see cref="PunchingReinforcementAt"/>.
    /// </summary>
    public static PunchingLinks? PunchingReinforcementEdge(double c1, double c2, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0, double? loaded1 = null, double? loaded2 = null)
    {
        var (u0, u1) = EdgePerimeters(c1, c2, d, loaded1, loaded2);
        return PunchingReinforcementAt(u0, u1, x => c2 + 2 * c1 + Math.PI * x, d, vEd, beta, asx, asy, c, sigmaCp);
    }

    /// <summary>The same at a corner column (6.4.2(4), Figure 6.15), its two free sides c1 and c2.</summary>
    public static PunchingLinks? PunchingReinforcementCorner(double c1, double c2, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0, double? loaded1 = null, double? loaded2 = null)
    {
        var (u0, u1) = CornerPerimeters(c1, c2, d, loaded1, loaded2);
        return PunchingReinforcementAt(u0, u1, x => c1 + c2 + Math.PI * x / 2, d, vEd, beta, asx, asy, c, sigmaCp);
    }

    /// <summary>
    /// The punching shear reinforcement 6.4.5 asks for at a column whose loaded perimeter is <paramref name="u0"/>, whose control
    /// perimeter is <paramref name="u1"/> and whose perimeter at a distance x from the loaded area's face is
    /// <paramref name="perimeterAt"/>: at an interior column u1 + 2πx, at an edge column the shape cut by the free edge, whose two
    /// quarter arcs are the only part that grows (πx, 6.4.2(4) Figure 6.15), and at a corner one its one quarter arc (πx/2). uout is a
    /// perimeter, so the distance at which the shape reaches it is that function's inverse (6.4.5(4)).
    /// </summary>
    public static PunchingLinks? PunchingReinforcementAt(double u0, double u1, Func<double, double> perimeterAt, double d, double vEd, double beta, double asx, double asy, ConcreteValues c, double sigmaCp = 0)
    {
        var r = PunchingAt(u0, u1, d, vEd, beta, asx, asy, c, sigmaCp);
        // A slab in so much tension that σcp takes vRd,c to nought has no uout (eq. 6.54 divides by it): no layout is designed and
        // the check fails on vEd over vRd,c.
        if (!(r.VEd1 > r.VRdc) || r.VEd0 > r.VRdMax || r.VRdc <= 1e-9) return null;
        // fywd,ef's 250 + 0.25 d takes d in mm; the 250 and the 0.25 are the norm's own (6.4.5(1)), not a profile's.
        var fywdEf = Math.Min(250 + 0.25 * d * 1000, c.Fyd / 1000);
        var uout = beta * vEd / (r.VRdc * d);
        // uout is a length: the rings stand at the distance where the column's own shape reaches it (6.4.2(1)'s u = u0 + 2πx at an
        // interior column), found by halving the interval — the shape only grows as it moves out.
        double lo = 0, hi = Math.Max(1, uout);
        for (var i = 0; i < 200 && hi - lo > 1e-12; i++)
        {
            var mid = (lo + hi) / 2;
            if (perimeterAt(mid) < uout) lo = mid; else hi = mid;
        }
        var last = Math.Max(d / 2, (lo + hi) / 2 - c.Ndp.PunchK * d);
        var first = d / 2;
        var srMax = 0.75 * d;
        // A zone thinner than one spacing (a slab only just over vRd,c at u1) still takes the two perimeters 9.4.3(1) asks for,
        // spread at the 0.75 d the same clause allows at most: more steel than one ring needs, the safe side. x_uout is always past
        // 2 d, so the zone is never empty and only this near-equality reaches the guard.
        var zone = last - first;
        if (zone < 1e-6) last = first + (zone = srMax);
        var n = Math.Max(2, (int)Math.Ceiling(zone / srMax - 1e-9) + 1);
        var sr = zone / (n - 1);
        var stInner = 1.5 * d;
        var asw = (r.VEd1 - 0.75 * r.VRdc) * sr * r.U1 / (1.5 * fywdEf * 1000);
        // Eq. 9.11's (1.5 sin α + cos α) is 1.5 for vertical legs.
        var aswMin = c.Ndp.RhoWMin * Math.Sqrt(c.FckMpa) / c.FykMpa * sr * stInner / 1.5;
        var vRdcs = 0.75 * r.VRdc + 1.5 * asw * fywdEf * 1000 / (sr * r.U1);
        return new PunchingLinks(fywdEf, uout, first, last, sr, n, asw, aswMin, stInner, 2 * d, vRdcs) { ULast = perimeterAt(last) };
    }

    /// <summary>
    /// The maximum final crack spacing sr,max (m), EN 1992-1-1 7.3.4(3) eq. 7.11: k3 c + k1 k2 k4 φ/ρp,eff, the coefficients from
    /// the project's NDP profile. c is the cover to the longitudinal reinforcement's surface (m), φ the bar diameter (m), ρp,eff
    /// the effective reinforcement ratio As/Ac,eff; k2 is the profile's (0.5 for bending) unless a pure-tension case passes 1.0.
    /// </summary>
    public static double CrackSpacing(double cover, double bar, double rhoEff, ConcreteValues c, double? k2 = null)
    {
        var k2e = k2 ?? c.Ndp.K2;
        return c.Ndp.K3 * cover + c.Ndp.K1 * k2e * c.Ndp.K4 * bar / rhoEff;
    }

    /// <summary>
    /// (εsm − εcm), EN 1992-1-1 7.3.4(2) eq. 7.9: [σs − kt fct,eff/ρp,eff (1 + αe ρp,eff)]/Es ≥ 0.6 σs/Es, with σs the steel stress
    /// on the cracked section (kN/m²), fct,eff taken as fctm, αe = Es/Ecm and kt the profile's (0.4 for long-term, quasi-permanent loads).
    /// </summary>
    public static double CrackStrain(double sigmaS, double rhoEff, ConcreteValues c)
    {
        var fctm = c.Fctm * 1000;
        var alpha = ConcreteValues.Es / c.Ecm;
        var eps = (sigmaS - c.Ndp.Kt * fctm / rhoEff * (1 + alpha * rhoEff)) / ConcreteValues.Es;
        return Math.Max(eps, 0.6 * sigmaS / ConcreteValues.Es);
    }

    /// <summary>
    /// The transformed cracked section of a rectangle b × h (m), with tension steel asT at d and compression steel as2 at d2 and
    /// modular ratio alpha = Es/Ec: the neutral axis x from the compression face and the inertia If about it, shared by crack
    /// width (7.3.4) and deflection (7.4.3). b x²/2 + (αe − 1) as2 (x − d2) = αe asT (d − x);
    /// If = b x³/3 + αe asT (d − x)² + (αe − 1) as2 (x − d2)².
    /// </summary>
    public static (double X, double Inertia) CrackedTransformed(double b, double d, double d2, double asT, double as2, double alpha)
    {
        var lin = (alpha - 1) * as2 + alpha * asT;
        var con = alpha * asT * d + (alpha - 1) * as2 * d2;
        var x = (-lin + Math.Sqrt(lin * lin + 2 * b * con)) / b;
        var inertia = b * x * x * x / 3 + alpha * asT * (d - x) * (d - x) + (alpha - 1) * as2 * (x - d2) * (x - d2);
        return (x, inertia);
    }

    /// <summary>
    /// The transformed uncracked section of a rectangle b × h (m) for 7.4.3(3): its centroid y from the compression face and
    /// its second moment I about that centroid, with the concrete gross area and the steel added as (αe − 1) as at d and d2.
    /// </summary>
    public static (double Centroid, double Inertia) UncrackedTransformed(double b, double h, double d, double d2, double asT, double as2, double alpha)
    {
        var area = b * h + (alpha - 1) * (asT + as2);
        var y = (b * h * h / 2 + (alpha - 1) * (asT * d + as2 * d2)) / area;
        var inertia = b * h * h * h / 12 + b * h * (h / 2 - y) * (h / 2 - y)
            + (alpha - 1) * asT * (d - y) * (d - y) + (alpha - 1) * as2 * (y - d2) * (y - d2);
        return (y, inertia);
    }

    /// <summary>Ec,eff = Ecm/(1 + φ(∞,t0)), EN 1992-1-1 7.4.3(5) eq. 7.20 (kN/m²), with the creep coefficient φ of the profile.</summary>
    public static double EffectiveModulus(ConcreteValues c, double creep) => c.Ecm / (1 + Math.Max(0, creep));

    /// <summary>
    /// One section's curvature under a bending moment (EN 1992-1-1 7.4.3, eqs. 7.18, 7.19 and 7.20): lengths in m, curvatures in
    /// 1/m, moments in kN·m. The uncracked and fully cracked curvatures use Ec,eff = Ecm/(1 + φ); ζ = 1 − β (Mcr/M)² is 0 at or
    /// below Mcr (uncracked) and the interpolated curvature is ζ κII + (1 − ζ) κI.
    /// </summary>
    public sealed record CurvatureResult(double X, double Mcr, double Curvature, double CurvatureUncracked, double CurvatureCracked, double Zeta,
        double InertiaUncracked, double InertiaCracked, double EcEff, bool Cracked);

    /// <summary>
    /// The curvature (1/m) of a rectangular section b × h (m) under the bending moment m (kN·m, magnitude), EN 1992-1-1 7.4.3:
    /// tension steel asT at d from the compression face and compression steel as2 at d2, creep coefficient creep (the profile's
    /// default), β = beta (the profile's long-term 0.5 by default) and Ec,eff = Ecm/(1 + φ) (eq. 7.20). Mcr = fctm b h²/6; a
    /// section at or below Mcr is uncracked (ζ = 0). Null when the geometry or the tension steel is unusable.
    /// </summary>
    public static CurvatureResult? Curvature(double b, double h, double d, double d2, double asT, double as2, double m, ConcreteValues c, double? creep = null, double? beta = null)
    {
        if (b <= 0 || h <= 0 || d <= 0 || d2 < 0 || asT <= 0 || as2 < 0 || !double.IsFinite(asT) || !double.IsFinite(as2)) return null;
        var phi = creep ?? c.Ndp.Creep;
        var bta = beta ?? c.Ndp.BetaLong;
        var ec = EffectiveModulus(c, phi);
        var alpha = ConcreteValues.Es / ec;
        var mcr = c.Fctm * 1000 * b * h * h / 6;
        var (_, iu) = UncrackedTransformed(b, h, d, d2, asT, as2, alpha);
        var (x, ic) = CrackedTransformed(b, d, d2, asT, as2, alpha);
        var abs = Math.Abs(m);
        var kI = abs > 1e-12 ? abs / (ec * iu) : 0;
        var kII = abs > 1e-12 ? abs / (ec * ic) : 0;
        var cracked = abs > mcr + 1e-12;
        var zeta = cracked ? Math.Clamp(1 - bta * (mcr / abs) * (mcr / abs), 0, 1) : 0;
        var k = zeta * kII + (1 - zeta) * kI;
        return new CurvatureResult(x, mcr, k, kI, kII, zeta, iu, ic, ec, cracked);
    }

    /// <summary>
    /// Integrates a member's curvature κ(x) (1/m) along its length l (m) and returns the largest deflection (m) and where it
    /// lies (m from the i end), EN 1992-1-1 7.4.3(7): relative to the chord through the ends for a beam or slab span, or from
    /// the fixed end for a cantilever (fixedAtStart true for the i end). Trapezoidal integration on 400 intervals.
    /// </summary>
    public static (double Deflection, double X) DeflectionFromCurvature(Func<double, double> curvature, double l, bool cantilever = false, bool fixedAtStart = true)
    {
        if (l <= 1e-9) return (0, 0);
        const int n = 400;
        var h = l / n;
        var reversed = cantilever && !fixedAtStart;
        double K(double s) => reversed ? curvature(l - s) : curvature(s);
        var k = new double[n + 1];
        for (var i = 0; i <= n; i++) k[i] = K(i * h);
        var slope = new double[n + 1];
        var defl = new double[n + 1];
        for (var i = 1; i <= n; i++)
        {
            slope[i] = slope[i - 1] + h * (k[i - 1] + k[i]) / 2;
            defl[i] = defl[i - 1] + h * (slope[i - 1] + slope[i]) / 2;
        }
        if (!cantilever)
            for (var i = 0; i <= n; i++) defl[i] -= (i * h / l) * defl[n];
        var best = 0;
        for (var i = 1; i <= n; i++)
            if (Math.Abs(defl[i]) > Math.Abs(defl[best])) best = i;
        var sAt = best * h;
        return (Math.Abs(defl[best]), reversed ? l - sAt : sAt);
    }

    /// <summary>
    /// One section's crack-width result (EN 1992-1-1 7.3.4): lengths in m, stresses in kN/m². <see cref="Cracked"/> false means
    /// the quasi-permanent moment does not reach Mcr and no crack is computed (Wk 0, utilisation 0). <see cref="Utilisation"/> is
    /// wk over wmax. <see cref="Spacing"/> is the implied bar spacing b πφ²/(4 As), and <see cref="WideSpacing"/> marks spacing
    /// above 5(c + φ/2), where eq. 7.14 rather than eq. 7.11 gives sr,max.
    /// </summary>
    public sealed record CrackWidthResult(double X, double Mcr, double SigmaS, double HcEff, double RhoEff, double Spacing, double SrMax, double EpsDiff, double Wk, double Wmax, bool Cracked, double Utilisation, bool WideSpacing);

    /// <summary>
    /// The characteristic crack width wk = sr,max (εsm − εcm) of a rectangular section (EN 1992-1-1 7.3.4, eqs. 7.8, 7.9 and 7.11)
    /// under the quasi-permanent moment mqp (kN·m), against wmax of the exposure class (Table 7.1N, the profile's value in mm).
    /// The section is b × h (m) with tension steel asT at d from the compression face and compression steel as2 at d2; cover is
    /// the cover to the tension bars' surface and bar their diameter (m). The cracked transformed section (CCIP Appendix B B2/B3)
    /// gives x and σs: b x²/2 + (αe − 1) as2 (x − d2) = αe asT (d − x), σs = αe mqp (d − x)/If. hc,ef = min(2.5(h − d), (h − x)/3, h/2)
    /// (7.3.2(3)); ρp,eff = asT/(b hc,ef); k1, k2, k3, k4 and kt are the profile's. Where the implied bar spacing exceeds
    /// 5(c + φ/2), 7.3.4(3) eq. 7.14 gives sr,max = 1.3(h − x) instead of eq. 7.11. Null when the section has no tension steel.
    /// </summary>
    public static CrackWidthResult? CrackWidth(double b, double h, double d, double d2, double asT, double as2, double mqp, double cover, double bar, string? exposureClass, ConcreteValues c, double? k2 = null)
    {
        if (b <= 0 || h <= 0 || d <= 0 || d2 < 0 || asT <= 0 || as2 < 0 || bar <= 0 || !double.IsFinite(asT) || !double.IsFinite(as2)) return null;
        var fctm = c.Fctm * 1000;
        var wmax = c.Ndp.WmaxOf(exposureClass) / 1000;
        var mcr = fctm * b * h * h / 6;
        var spacing = b * Math.PI * bar * bar / (4 * asT);
        var wide = spacing > 5 * (cover + bar / 2);
        if (mqp <= mcr + 1e-12) return new CrackWidthResult(0, mcr, 0, 0, 0, spacing, 0, 0, 0, wmax, false, 0, wide);
        var alpha = ConcreteValues.Es / c.Ecm;
        var (x, inertia) = CrackedTransformed(b, d, d2, asT, as2, alpha);
        var sigmaS = alpha * mqp * (d - x) / inertia;
        var hc = Math.Min(Math.Min(2.5 * (h - d), (h - x) / 3), h / 2);
        var rho = asT / (b * hc);
        var sr = wide ? 1.3 * (h - x) : CrackSpacing(cover, bar, rho, c, k2);
        var eps = CrackStrain(sigmaS, rho, c);
        var wk = sr * eps;
        return new CrackWidthResult(x, mcr, sigmaS, hc, rho, spacing, sr, eps, wk, wmax, true, wk / wmax, wide);
    }

    /// <summary>
    /// Wood–Armer's design moments (Wood, Concrete 2, 1968) from mx, my, mxy, the sign the engineer's (positive: the bottom in
    /// tension): the bottom's (≥ 0) and the top's (≥ 0, as magnitudes) in x and y.
    /// </summary>
    public static (double XBottom, double YBottom, double XTop, double YTop) WoodArmer(double mx, double my, double mxy)
    {
        var a = Math.Abs(mxy);
        double xb = mx + a, yb = my + a;
        if (xb < 0) { xb = 0; yb = Math.Abs(mx) > 1e-12 ? my + Math.Abs(mxy * mxy / mx) : my + a; }
        else if (yb < 0) { yb = 0; xb = Math.Abs(my) > 1e-12 ? mx + Math.Abs(mxy * mxy / my) : mx + a; }
        double xt = mx - a, yt = my - a;
        if (xt > 0) { xt = 0; yt = Math.Abs(mx) > 1e-12 ? my - Math.Abs(mxy * mxy / mx) : my - a; }
        else if (yt > 0) { yt = 0; xt = Math.Abs(my) > 1e-12 ? mx - Math.Abs(mxy * mxy / my) : mx - a; }
        return (Math.Max(0, xb), Math.Max(0, yb), Math.Max(0, -xt), Math.Max(0, -yt));
    }
}
