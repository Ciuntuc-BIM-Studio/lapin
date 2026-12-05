using Lapin.Analysis.Solver;
using Lapin.Platform.Analysis;
using static Lapin.Analysis.Design.Checks;

namespace Lapin.Analysis.Design;

/// <summary>
/// A steel member as the AISC 360-22 checks take it (docs/plan-aci-aisc.md §4): its shape and properties, Fy (Pa), its length,
/// the effective lengths for flexural buckling about the major axis (AISC x: Lapin's local 3, I33, Mz, Vy) and the minor one
/// (AISC y: local 2, I22, My, Vz), the length for torsional buckling Lcz, the unbraced length Lb (0: braced, no lateral-torsional
/// buckling), Fu (Pa; null: the tensile rupture limit is not checked) and Cb (null: by F1-1 from the moment diagram).
/// </summary>
public sealed record AiscMember(SectionShape Shape, SectionProps P, double Fy, double L, double LcMajor, double LcMinor, double Lb)
{
    public double? Fu { get; init; }
    public double? Cb { get; init; }
    /// <summary>The effective length for torsional buckling (E4); NaN: the minor axis' one.</summary>
    public double Lcz { get; init; } = double.NaN;
    public string LengthsSource { get; init; } = "";
}

/// <summary>
/// Steel members after ANSI/AISC 360-22, LRFD (docs/plan-aci-aisc.md §4), indicative: the published equations implemented
/// from their clauses, E = 200 000 MPa and G = 77 200 MPa as the specification sets them, in the engine's units (kN, m). The
/// strengths are the design ones, φ Rn. Doubly symmetric I shapes, rectangular and round HSS; anything else, or a section with
/// a slender element, is shown with what it leaves out.
/// </summary>
public static class AiscDesign
{
    public const string Norm = "AISC 360-22";
    /// <summary>E and G (kN/m²): 200 000 MPa and 77 200 MPa (the specification's 29 000 ksi and 11 200 ksi).</summary>
    public const double E = 200e6, G = 77.2e6;
    public const double PhiT = 0.90, PhiTr = 0.75, PhiC = 0.90, PhiB = 0.90, PhiV = 0.90;

    public static bool Covers(string kind) => kind is "I" or "RHS" or "CHS";

    static double Root(SectionShape s) => s.Root ?? SectionProperties.CatalogueOf(s.Designation)?.Radius ?? 0;

    /// <summary>The tensile strength of an EN grade (EN 1993-1-1 Table 3.1, t ≤ 40 mm), Pa; null when the name says none.</summary>
    public static double? FuOfGrade(string? grade) => grade?.ToUpperInvariant().Replace(" ", "") switch
    {
        "S235" => 360e6, "S275" => 430e6, "S355" => 510e6, "S420" => 520e6, "S450" => 550e6, "S460" => 540e6, _ => null,
    };

    /// <summary>A section's widths over thicknesses as Table B4.1 measures them: (flange or wall b/t, web or wall h/t).</summary>
    public static (double B, double H) Ratios(SectionShape s)
    {
        switch (s.Kind)
        {
            case "I":
            {
                var h = s.Depth - 2 * s.Flange - 2 * Root(s);
                return (s.Width / (2 * s.Flange), h / s.Web);
            }
            case "RHS":
                // B4.1b(d): the flat widths taken as the outside ones less 3t when the corner radius is not known.
                return ((s.Width - 3 * s.Web) / s.Web, (s.Depth - 3 * s.Web) / s.Web);
            case "CHS":
                return (s.Width / s.Web, s.Width / s.Web);
            default:
                return (0, 0);
        }
    }

    /// <summary>Compression (E3, E4): the critical stress Fcr (kN/m²) of an elastic buckling stress Fe, E3-2 or E3-3.</summary>
    public static double Fcr(double fy, double fe) => fy / fe <= 2.25 ? Math.Pow(0.658, fy / fe) * fy : 0.877 * fe;

    /// <summary>
    /// The compressive strength φc Pn (kN) and how it was found: flexural buckling about each axis (E3-4) and, for an I shape,
    /// torsional buckling (E4-2), the least Fe; with whether any element is slender (Table B4.1a), which E7 would need.
    /// </summary>
    public static (double PhiPn, double FeMajor, double FeMinor, double FeTorsion, double Fcr, string Mode, bool Slender, double KlrMax) Compression(AiscMember m)
    {
        var (s, p) = (m.Shape, m.P);
        var fy = m.Fy / 1000;
        var rx = Math.Sqrt(p.I33 / p.Area);
        var ry = Math.Sqrt(p.I22 / p.Area);
        var fex = Math.PI * Math.PI * E / Math.Pow(m.LcMajor / rx, 2);
        var fey = Math.PI * Math.PI * E / Math.Pow(m.LcMinor / ry, 2);
        var fez = double.PositiveInfinity;
        if (s.Kind == "I" && p.Iw is { } cw)
        {
            var lcz = double.IsNaN(m.Lcz) ? m.LcMinor : m.Lcz;
            fez = (Math.PI * Math.PI * E * cw / (lcz * lcz) + G * p.J) / (p.I33 + p.I22);
        }
        var fe = Math.Min(fex, Math.Min(fey, fez));
        var mode = fe == fez ? "E4 torsional buckling" : fe == fey ? "E3 minor-axis flexural buckling" : "E3 major-axis flexural buckling";
        var fcr = Fcr(fy, fe);
        var (b, h) = Ratios(s);
        var root = Math.Sqrt(E / fy);
        var slender = s.Kind switch
        {
            "I" => b > 0.56 * root || h > 1.49 * root,
            "RHS" => b > 1.40 * root || h > 1.40 * root,
            "CHS" => b > 0.11 * E / fy,
            _ => true,
        };
        return (PhiC * fcr * p.Area, fex / 1000, fey / 1000, double.IsFinite(fez) ? fez / 1000 : 0, fcr / 1000, mode, slender, Math.Max(m.LcMajor / rx, m.LcMinor / ry));
    }

    /// <summary>Cb by F1-1 from the absolute moments at the segment's quarter points and its largest: 12.5 Mmax/(2.5 Mmax + 3 MA + 4 MB + 3 MC).</summary>
    public static double Cb(double mMax, double mA, double mB, double mC) =>
        mMax <= 1e-12 ? 1 : 12.5 * mMax / (2.5 * mMax + 3 * mA + 4 * mB + 3 * mC);

    /// <summary>
    /// The major-axis flexural strength φb Mn (kN·m), its limit state and whether the section is covered: I shapes by F2 (compact)
    /// or F3 (noncompact flanges, compact web), rectangular HSS by F7, round HSS by F8; Lp and Lr (m) for an I shape.
    /// </summary>
    public static (double PhiMn, string Mode, bool Covered, double Lp, double Lr, double Mp) MajorFlexure(AiscMember m, double cb)
    {
        var (s, p) = (m.Shape, m.P);
        var fy = m.Fy / 1000;
        var root = Math.Sqrt(E / fy);
        var mp = fy * p.Z33;
        var (b, h) = Ratios(s);
        switch (s.Kind)
        {
            case "I":
            {
                if (h > 5.70 * root) return (PhiB * mp, "slender web (F4, F5) not covered", false, 0, 0, mp);
                if (h > 3.76 * root) return (PhiB * mp, "noncompact web (F4) not covered", false, 0, 0, mp);
                var ry = Math.Sqrt(p.I22 / p.Area);
                var ho = s.Depth - s.Flange;
                var cw = p.Iw ?? 0;
                var rts = Math.Sqrt(Math.Sqrt(p.I22 * cw) / p.S33);
                var lp = 1.76 * ry * root;
                var jc = p.J / (p.S33 * ho);
                var lr = 1.95 * rts * E / (0.7 * fy) * Math.Sqrt(jc + Math.Sqrt(jc * jc + 6.76 * Math.Pow(0.7 * fy / E, 2)));
                double mn;
                string mode;
                var lb = m.Lb;
                if (lb <= lp) { mn = mp; mode = "F2-1 yielding"; }
                else if (lb <= lr) { mn = Math.Min(mp, cb * (mp - (mp - 0.7 * fy * p.S33) * (lb - lp) / (lr - lp))); mode = "F2-2 inelastic LTB"; }
                else
                {
                    var fcr = cb * Math.PI * Math.PI * E / Math.Pow(lb / rts, 2) * Math.Sqrt(1 + 0.078 * jc * Math.Pow(lb / rts, 2));
                    mn = Math.Min(mp, fcr * p.S33);
                    mode = "F2-3 elastic LTB";
                }
                // F3: flange local buckling of a noncompact flange (λpf < λ ≤ λrf); a slender flange is F3-2's, not covered.
                double lpf = 0.38 * root, lrf = 1.0 * root;
                if (b > lrf) return (PhiB * mn, "slender flange (F3-2) not covered", false, lp, lr, mp);
                if (b > lpf)
                {
                    var flb = mp - (mp - 0.7 * fy * p.S33) * (b - lpf) / (lrf - lpf);
                    if (flb < mn) { mn = flb; mode = "F3-1 flange local buckling"; }
                }
                return (PhiB * mn, mode, true, lp, lr, mp);
            }
            case "RHS":
                return Hss(fy, mp, p.S33, b, h, root, "F7");
            case "CHS":
                return Round(fy, mp, p.S33, b);
            default:
                return (0, "not covered", false, 0, 0, mp);
        }
    }

    /// <summary>The minor-axis flexural strength φb Mn (kN·m): F6 for an I shape, F7 and F8 for HSS.</summary>
    public static (double PhiMn, string Mode, bool Covered) MinorFlexure(AiscMember m)
    {
        var (s, p) = (m.Shape, m.P);
        var fy = m.Fy / 1000;
        var root = Math.Sqrt(E / fy);
        var mp = Math.Min(fy * p.Z22, 1.6 * fy * p.S22);
        var (b, h) = Ratios(s);
        switch (s.Kind)
        {
            case "I":
            {
                double lpf = 0.38 * root, lrf = 1.0 * root;
                if (b <= lpf) return (PhiB * mp, "F6-1 yielding", true);
                if (b <= lrf) return (PhiB * (mp - (mp - 0.7 * fy * p.S22) * (b - lpf) / (lrf - lpf)), "F6-2 flange local buckling", true);
                return (PhiB * mp, "slender flange (F6-3) not covered", false);
            }
            case "RHS":
            {
                // About the minor axis the walls swap: the depth's walls are the flanges.
                var (phi, mode, ok, _, _, _) = Hss(fy, fy * p.Z22, p.S22, h, b, root, "F7");
                return (phi, mode, ok);
            }
            case "CHS":
            {
                var (phi, mode, ok, _, _, _) = Round(fy, fy * p.Z22, p.S22, b);
                return (phi, mode, ok);
            }
            default:
                return (0, "not covered", false);
        }
    }

    /// <summary>F7 for a rectangular HSS: yielding (F7-1), flange local buckling (F7-2) and web local buckling (F7-5) of noncompact walls.</summary>
    static (double, string, bool, double, double, double) Hss(double fy, double mp, double s, double bFlange, double hWeb, double root, string clause)
    {
        if (bFlange > 1.40 * root || hWeb > 5.70 * root) return (PhiB * mp, $"slender wall ({clause}-3, F7-6) not covered", false, 0, 0, mp);
        double mn = mp;
        var mode = "F7-1 yielding";
        if (bFlange > 1.12 * root)
        {
            var f = Math.Min(mp, mp - (mp - fy * s) * (3.57 * bFlange / root - 4.0));
            if (f < mn) { mn = f; mode = "F7-2 flange local buckling"; }
        }
        if (hWeb > 2.42 * root)
        {
            var w = Math.Min(mp, mp - (mp - fy * s) * (0.305 * hWeb / root - 0.738));
            if (w < mn) { mn = w; mode = "F7-5 web local buckling"; }
        }
        return (PhiB * mn, mode, true, 0, 0, mp);
    }

    /// <summary>F8 for a round HSS: yielding (F8-1) and local buckling of a noncompact wall (F8-2).</summary>
    static (double, string, bool, double, double, double) Round(double fy, double mp, double s, double dt)
    {
        if (dt > 0.45 * E / fy) return (PhiB * mp, "D/t over 0.45 E/Fy: outside F8", false, 0, 0, mp);
        if (dt > 0.31 * E / fy) return (PhiB * 0.33 * E / dt * s, "F8-3 local buckling (slender)", true, 0, 0, mp);
        if (dt > 0.07 * E / fy) return (PhiB * Math.Min(mp, (0.021 * E / dt + fy) * s), "F8-2 local buckling", true, 0, 0, mp);
        return (PhiB * mp, "F8-1 yielding", true, 0, 0, mp);
    }

    /// <summary>Cv2 of G2.2 for a web or wall of slenderness h/t and kv (G2-9 to G2-11).</summary>
    public static double Cv2(double ht, double kv, double fy)
    {
        var a = 1.10 * Math.Sqrt(kv * E / fy);
        if (ht <= a) return 1;
        if (ht <= 1.37 * Math.Sqrt(kv * E / fy)) return a / ht;
        return 1.51 * kv * E / (ht * ht * fy);
    }

    /// <summary>
    /// The shear strengths φv Vn (kN) along the depth (Lapin's Vy) and across it (Vz): G2.1 (a rolled I's web with h/tw ≤ 2.24
    /// √(E/Fy): φv = 1.0, Cv1 = 1.0; else G2.1(b)), G6 (an I's flanges), G4 (rectangular HSS), G5 (round HSS, Lv = L/2).
    /// </summary>
    public static (double Major, double Minor, string HowMajor, string HowMinor) Shear(AiscMember m)
    {
        var (s, p) = (m.Shape, m.P);
        var fy = m.Fy / 1000;
        var (b, h) = Ratios(s);
        switch (s.Kind)
        {
            case "I":
            {
                var aw = s.Depth * s.Web;
                double major;
                string how;
                if (h <= 2.24 * Math.Sqrt(E / fy)) { major = 1.0 * 0.6 * fy * aw; how = "G2.1(a): φv = 1.0, Cv1 = 1.0"; }
                else
                {
                    const double kv = 5.34;
                    var lim = 1.10 * Math.Sqrt(kv * E / fy);
                    var cv1 = h <= lim ? 1 : lim / h;
                    major = PhiV * 0.6 * fy * aw * cv1;
                    how = $"G2.1(b): φv = 0.9, Cv1 = {F(cv1)}";
                }
                var cv2 = Cv2(b, 1.2, fy);
                return (major, PhiV * 0.6 * fy * 2 * s.Width * s.Flange * cv2, how, $"G6: the flanges, kv = 1.2, Cv2 = {F(cv2)}");
            }
            case "RHS":
            {
                var t = s.Web;
                double cvH = Cv2(h, 5, fy), cvB = Cv2(b, 5, fy);
                return (PhiV * 0.6 * fy * 2 * (s.Depth - 3 * t) * t * cvH, PhiV * 0.6 * fy * 2 * (s.Width - 3 * t) * t * cvB,
                    $"G4: h = H − 3t, kv = 5, Cv2 = {F(cvH)}", $"G4: b = B − 3t, kv = 5, Cv2 = {F(cvB)}");
            }
            case "CHS":
            {
                var d = s.Width;
                var lv = Math.Max(m.L / 2, 1e-6);
                var fcr = Math.Min(0.6 * fy, Math.Max(1.60 * E / (Math.Sqrt(lv / d) * Math.Pow(b, 1.25)), 0.78 * E / Math.Pow(b, 1.5)));
                var v = PhiV * fcr * p.Area / 2;
                return (v, v, "G5: Lv = L/2", "G5: Lv = L/2");
            }
            default:
                return (0, 0, "", "");
        }
    }

    /// <summary>Every check of a member, the worst over the sets.</summary>
    public static List<Check> Check(AiscMember m, IReadOnlyList<ForceSet> sets)
    {
        if (!Covers(m.Shape.Kind))
            return [new Check("aisc.shape", "Steel section", Norm, 0, [],
                $"A „{m.Shape.Kind}” section: AISC 360-22 checks cover doubly symmetric I shapes and rectangular and round HSS in this stage; not verified.", false)];
        return Worst(sets, f => Set(m, f));
    }

    /// <summary>Cb of a set by F1-1 over the unbraced segment taken as the whole member (the given Cb when the member has one).</summary>
    public static double CbOf(AiscMember m, ForceSet f)
    {
        if (m.Cb is { } own) return own;
        var l = f.L;
        double M(double x) => Math.Abs(f.At(x).Mz);
        var max = Enumerable.Range(0, 41).Select(i => M(l * i / 40)).Max();
        // A segment shorter than the member: its own diagram is not known here, so Cb stays 1.0 (on the safe side).
        if (m.Lb < 0.999 * l) return 1.0;
        return Math.Min(3.0, Cb(max, M(l / 4), M(l / 2), M(3 * l / 4)));
    }

    static IEnumerable<Check> Set(AiscMember m, ForceSet f)
    {
        var (s, p) = (m.Shape, m.P);
        var fy = m.Fy / 1000;
        var lengths = string.IsNullOrEmpty(m.LengthsSource) ? "" : " " + m.LengthsSource;

        // D2: yielding on the gross section; rupture on Ae = Ag (no holes modelled, U = 1).
        var tYield = PhiT * fy * p.Area;
        double? tRupture = m.Fu is { } fu ? PhiTr * fu / 1000 * p.Area : null;
        var phiPt = Math.Min(tYield, tRupture ?? double.PositiveInfinity);
        var tu = f.Tension;
        if (tu > 1e-9)
            yield return new Check("aisc.tension", "Tension", $"{Norm} D2", tu / phiPt,
                [new("Pu", tu, "kN"), new("φt Pn (yielding, D2-1)", tYield, "kN"), new("φt Pn (rupture, D2-2)", tRupture ?? 0, "kN")],
                (tRupture == null ? "Fu unknown (no EN grade in the material's name): rupture not checked. " : "Rupture on Ae = Ag: no holes and U = 1 assumed (net section and shear lag not modelled). ")
                + "Not checked: block shear (J4.3), connections.");

        // E3, E4.
        var comp = Compression(m);
        var pu = f.Compression;
        if (pu > 1e-9)
            yield return new Check("aisc.compression", "Compression", $"{Norm} {(comp.Mode.StartsWith("E4") ? "E4" : "E3")}", pu / comp.PhiPn,
                [new("Pu", pu, "kN"), new("Lc,x", m.LcMajor, "m"), new("Lc,y", m.LcMinor, "m"), new("Lc/r max", comp.KlrMax, ""), new("Fe,x", comp.FeMajor, "MPa"),
                 new("Fe,y", comp.FeMinor, "MPa"), new("Fe,z", comp.FeTorsion, "MPa"), new("Fcr", comp.Fcr, "MPa"), new("φc Pn", comp.PhiPn, "kN")],
                (comp.Slender ? "A slender element (Table B4.1a): E7's effective area not applied, the result an orientation only. " : "")
                + $"{comp.Mode}.{(comp.KlrMax > 200 ? " Lc/r over 200 (E2's recommendation)." : "")}{lengths}", !comp.Slender);

        // F: the major axis (Lapin's Mz) with lateral-torsional buckling, the minor one (My).
        var cb = CbOf(m, f);
        var major = MajorFlexure(m, cb);
        var minor = MinorFlexure(m);
        var muX = f.MaxAbs(5);
        var muY = f.MaxAbs(4);
        if (muX > 1e-9)
        {
            var at = f.Sections.MaxBy(x => Math.Abs(x.Mz));
            var values = new List<Shown> { new("Mux", muX, "kN·m"), new("Lb", m.Lb, "m"), new("Cb", cb, ""), new("Mp", major.Mp, "kN·m"), new("φb Mnx", major.PhiMn, "kN·m") };
            if (s.Kind == "I") { values.Add(new("Lp", major.Lp, "m")); values.Add(new("Lr", major.Lr, "m")); }
            yield return new Check("aisc.flexureMajor", "Flexure, major axis", $"{Norm} {(s.Kind == "I" ? "F2, F3" : s.Kind == "RHS" ? "F7" : "F8")}", muX / major.PhiMn, values,
                $"{major.Mode}{(m.Cb == null ? "; Cb by F1-1 over the member" : "; Cb given")}.{(s.Kind == "RHS" ? " F7.4 lateral-torsional buckling of a rectangular HSS not checked." : "")}",
                major.Covered) { X = at.X };
        }
        if (muY > 1e-9)
        {
            var at = f.Sections.MaxBy(x => Math.Abs(x.My));
            yield return new Check("aisc.flexureMinor", "Flexure, minor axis", $"{Norm} {(s.Kind == "I" ? "F6" : s.Kind == "RHS" ? "F7" : "F8")}", muY / minor.PhiMn,
                [new("Muy", muY, "kN·m"), new("φb Mny", minor.PhiMn, "kN·m")], minor.Mode + ".", minor.Covered) { X = at.X };
        }

        // G.
        var shear = Shear(m);
        var vMax = f.MaxAbs(1);
        var vMin = f.MaxAbs(2);
        var vAt = f.Sections.MaxBy(x => Math.Max(Math.Abs(x.Vy) / shear.Major, Math.Abs(x.Vz) / shear.Minor));
        yield return new Check("aisc.shear", "Shear", $"{Norm} {(s.Kind == "I" ? "G2, G6" : s.Kind == "RHS" ? "G4" : "G5")}", Math.Max(vMax / shear.Major, vMin / shear.Minor),
            [new("Vu (web)", vMax, "kN"), new("φv Vn (web)", shear.Major, "kN"), new("Vu (flanges)", vMin, "kN"), new("φv Vn (flanges)", shear.Minor, "kN")],
            $"{shear.HowMajor}; {shear.HowMinor}. Torsion (H3) not checked: Tu max {F(f.MaxAbs(3), "0.####")} kN·m.") { X = vAt.X };

        // H1.1 (compression) and H1.2 (tension) with flexure, at each station with its own forces.
        Check? worst = null;
        foreach (var sec in f.Sections)
        {
            var compression = sec.N < 0;
            var pr = Math.Abs(sec.N);
            var pc = compression ? comp.PhiPn : phiPt;
            var (mrx, mry) = (Math.Abs(sec.Mz), Math.Abs(sec.My));
            var ratio = pr / pc;
            var flex = mrx / major.PhiMn + mry / minor.PhiMn;
            var (u, eq) = ratio >= 0.2 ? (ratio + 8.0 / 9 * flex, "H1-1a") : (ratio / 2 + flex, "H1-1b");
            if (worst == null || u > worst.Utilisation)
                worst = new Check("aisc.interaction", "Axial force and flexure", $"{Norm} {(compression ? "H1.1" : "H1.2")} {eq}", u,
                    [new(compression ? "Pr (compression)" : "Pr (tension)", pr, "kN"), new("Pc", pc, "kN"), new("Mrx", mrx, "kN·m"), new("Mcx", major.PhiMn, "kN·m"), new("Mry", mry, "kN·m"), new("Mcy", minor.PhiMn, "kN·m")],
                    $"{eq} with the forces of one station (x = {F(sec.X, "0.###")} m); {(compression ? "first-order forces: Chapter C's B1/B2 (or the direct analysis) not applied" : "H1.2's increase of Cb under tension not taken (on the safe side)")}.",
                    major.Covered && minor.Covered && (!compression || !comp.Slender)) { X = sec.X };
        }
        if (worst != null) yield return worst;
    }
}
