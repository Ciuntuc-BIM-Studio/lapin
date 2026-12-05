using Lapin.Analysis.Solver;
using static Lapin.Analysis.Design.Checks;

namespace Lapin.Analysis.Design;

/// <summary>A stretch of a beam (m from its i end), the Av/s (m²/m) its stirrups give there and their spacing s (m).</summary>
public sealed record AciStirrupZone(double From, double To, double AvS, double Step);

/// <summary>
/// A reinforced concrete beam as the ACI 318-25 checks take it (docs/plan-aci-aisc.md §3): its rectangle (b across, h deep, m),
/// its length, f'c, fy and fyt (Pa), the effective depths to the bottom and top bars (m), its span system (Table 9.3.1.1), and
/// what is modelled: the bars of each face (m², null when none) and the stirrups zone by zone (null when none).
/// </summary>
public sealed record AciBeam(double B, double H, double L, double Fc, double Fy, double Fyt, double DBottom, double DTop)
{
    public double Lambda { get; init; } = 1.0;
    public string System { get; init; } = "simple";
    public double? BottomProvided { get; init; }
    public double? TopProvided { get; init; }
    public IReadOnlyList<AciStirrupZone>? Stirrups { get; init; }
    /// <summary>The clear cover to the stirrups (m) as modelled, and the least the project asks for (20.5.1.3: 40 mm for a beam not exposed to weather).</summary>
    public double? Cover { get; init; }
    public double CoverMin { get; init; } = 0.040;
    public double Ag => B * H;
}

/// <summary>
/// Reinforced concrete beams after ACI CODE-318-25 (SI), indicative (docs/plan-aci-aisc.md §3): the published equations
/// implemented from their clauses, in N and mm inside and the engine's kN, m and m² outside. Flexure with the Whitney block
/// (22.2.2), φ by the net tensile strain (21.2.2), the tension-controlled limit for beams (9.3.3.1) and As,min (9.6.1.2);
/// shear with Vc by Table 22.5.5.1, Vs (22.5.8.5.3), the section's limit (22.5.1.2), Av,min (9.6.3) and the spacing limits
/// (9.7.6.2.2); the torsion threshold (22.7.4.1) and the minimum depth (Table 9.3.1.1). Normal-weight concrete (λ = 1).
/// </summary>
public static class AciDesign
{
    public const string Norm = "ACI 318-25";
    /// <summary>Es (MPa), 20.2.2.2.</summary>
    public const double Es = 200_000;
    public const double EpsCu = 0.003;
    public const double PhiShear = 0.75, PhiTension = 0.90, PhiCompression = 0.65;
    /// <summary>fyt for shear is taken at most 420 MPa (20.2.2.4).</summary>
    public const double FytMax = 420;

    /// <summary>β1 of the stress block (Table 22.2.2.4.3), f'c in MPa.</summary>
    public static double Beta1(double fc) => fc <= 28 ? 0.85 : Math.Max(0.65, 0.85 - 0.05 * (fc - 28) / 7);

    /// <summary>φ by the net tensile strain εt (Table 21.2.2, other than spirals): 0.65 at εty, 0.90 from εty + 0.003, linear between.</summary>
    public static double Phi(double epsT, double fy)
    {
        var ety = fy / Es;
        if (epsT <= ety) return PhiCompression;
        if (epsT >= ety + 0.003) return PhiTension;
        return PhiCompression + 0.25 * (epsT - ety) / 0.003;
    }

    /// <summary>As,min of a beam (9.6.1.2), mm²: the larger of 0.25 √f'c bw d/fy and 1.4 bw d/fy.</summary>
    public static double AsMin(double bw, double d, double fc, double fy) => Math.Max(0.25 * Math.Sqrt(fc), 1.4) * bw * d / fy;

    /// <summary>
    /// The largest tension steel (mm²) a singly reinforced beam may have and stay at εt ≥ εty + 0.003 (9.3.3.1): c = 0.003 d /
    /// (0.006 + εty), As = 0.85 f'c b β1 c/fy.
    /// </summary>
    public static double AsMax(double b, double d, double fc, double fy)
    {
        var c = EpsCu * d / (EpsCu + fy / Es + 0.003);
        return 0.85 * fc * b * Beta1(fc) * c / fy;
    }

    /// <summary>
    /// The design flexural strength φMn (N·mm) of a rectangle with tension steel As (mm²) at d and a factored axial tension Tu
    /// (N, ≥ 0; compression not counted, on the safe side), about the gross centroid (h/2): the Whitney block (22.2.2.4.1) carries
    /// C = As fy − Tu/φ, a = C/(0.85 f'c b), and φMn = φ C (d − a/2) + Tu (d − h/2), φ by εt (found again with the φ it gives);
    /// with φ, a, c and εt. For no tension Tu = 0: φ As fy (d − a/2).
    /// </summary>
    public static (double PhiMn, double Phi, double A, double C, double EpsT) Strength(double asProv, double b, double h, double d, double fc, double fy, double tu = 0)
    {
        double phi = PhiTension, cforce = 0, a = 0, c = 0, epsT = 1;
        for (var i = 0; i < 4; i++)
        {
            cforce = Math.Max(0, asProv * fy - tu / phi);
            a = cforce / (0.85 * fc * b);
            c = a / Beta1(fc);
            epsT = c > 1e-9 ? EpsCu * (d - c) / c : 1;
            phi = Phi(epsT, fy);
        }
        var phiMn = phi * cforce * (d - a / 2) + tu * (d - h / 2);
        return (Math.Max(0, phiMn), phi, a, c, epsT);
    }

    /// <summary>
    /// The tension steel (mm²) a moment Mu (N·mm, ≥ 0) and a factored axial tension Tu (N, ≥ 0) need, tension-controlled (φ = 0.9):
    /// the block's force C from Mu − Tu(d − h/2) = φ C (d − C/(2·0.85 f'c b)), As = (C + Tu/φ)/fy; with c/d. Null when the
    /// singly reinforced section cannot carry it.
    /// </summary>
    public static (double As, double C)? Required(double mu, double b, double h, double d, double fc, double fy, double tu = 0)
    {
        if (mu <= 0 && tu <= 0) return (0, 0);
        var k = 0.85 * fc * b;
        var term = Math.Max(0, mu - tu * (d - h / 2)) / PhiTension;
        var rad = d * d - 2 * term / k;
        if (rad < 0) return null;
        var cf = 2 * term / (d + Math.Sqrt(rad));
        var c = cf / k / Beta1(fc);
        return ((cf + tu / PhiTension) / fy, c);
    }

    /// <summary>Vc (N) by Table 22.5.5.1, axial Nu compression positive (N): (a), (b) with Av ≥ Av,min, (c) without; Nu/6Ag ≤ 0.05 f'c, Vc ≤ 0.42 λ √f'c bw d, ≥ 0.</summary>
    public static (double Vc, double Va, double Vb, double LambdaS) Vc(double bw, double h, double d, double asTension, double nu, double fc, bool minLinks, double lambda = 1)
    {
        var rho = asTension / (bw * d);
        var lambdaS = Math.Min(1, Math.Sqrt(2 / (1 + 0.004 * d)));
        var axial = Math.Min(nu / (6 * bw * h), 0.05 * fc);
        var va = (0.17 * lambda * Math.Sqrt(fc) + axial) * bw * d;
        var vb = (0.66 * lambda * Math.Pow(rho, 1.0 / 3) * Math.Sqrt(fc) + axial) * bw * d;
        var vc = minLinks ? Math.Max(va, vb) : (0.66 * lambdaS * lambda * Math.Pow(rho, 1.0 / 3) * Math.Sqrt(fc) + axial) * bw * d;
        vc = Math.Clamp(vc, 0, 0.42 * lambda * Math.Sqrt(fc) * bw * d);
        return (vc, va, vb, lambdaS);
    }

    /// <summary>Av,min/s (mm²/mm), 9.6.3.4: the larger of 0.062 √f'c bw/fyt and 0.35 bw/fyt.</summary>
    public static double AvMin(double bw, double fc, double fyt) => Math.Max(0.062 * Math.Sqrt(fc), 0.35) * bw / Math.Min(fyt, FytMax);

    /// <summary>The largest stirrup spacing (mm), 9.7.6.2.2: d/2 and 600 mm, halved (d/4, 300 mm) where Vs &gt; 0.33 √f'c bw d.</summary>
    public static double SpacingMax(double vs, double bw, double d, double fc) =>
        vs <= 0.33 * Math.Sqrt(fc) * bw * d ? Math.Min(d / 2, 600) : Math.Min(d / 4, 300);

    /// <summary>The threshold torsion Tth (N·mm) of a solid nonprestressed section, 22.7.4.1(a): 0.083 λ √f'c Acp²/pcp, with an axial tension's reduction √(1 − Nu/(0.33 Ag λ √f'c)).</summary>
    public static double Tth(double b, double h, double fc, double tension = 0, double lambda = 1)
    {
        var acp = b * h;
        var pcp = 2 * (b + h);
        var f = Math.Sqrt(Math.Max(1e-6, 1 - tension / (0.33 * acp * lambda * Math.Sqrt(fc))));
        return 0.083 * lambda * Math.Sqrt(fc) * acp * acp / pcp * f;
    }

    /// <summary>Table 9.3.1.1's minimum depth of a beam not supporting partitions likely to be damaged, × (0.4 + fy/700) for fy ≠ 420.</summary>
    public static double MinDepth(string system, double l, double fy)
    {
        var div = system switch { "end" => 18.5, "interior" or "flat" => 21, "cantilever" => 8, _ => 16 };
        return l / div * (fy == 420 ? 1 : 0.4 + fy / 700);
    }

    /// <summary>A section's shear terms (N, mm): the d and tension bars its moment's sign takes, Vc, the Av/s Vu needs and the section's limit.</summary>
    sealed record ShearAt(double D, double Vc, double Va, double Vb, double Vu, double AvsNeed, double VsNeed, double Limit);

    static ShearAt ShearOf(AciBeam m, Section s, double asBottom, double asTop, bool minLinks)
    {
        var (b, h, fc) = (m.B * 1000, m.H * 1000, m.Fc / 1e6);
        var fyt = Math.Min(m.Fyt / 1e6, FytMax);
        var sag = s.Mz >= 0;
        var d = (sag ? m.DBottom : m.DTop) * 1000;
        var ast = (sag ? asBottom : asTop) * 1e6;
        var (vc, va, vb, _) = Vc(b, h, d, ast, -s.N * 1000, fc, minLinks, m.Lambda);
        var vu = Math.Abs(s.Vy) * 1000;
        var vsNeed = Math.Max(0, vu / PhiShear - vc);
        var avMin = AvMin(b, fc, fyt);
        // 9.6.3.1: Av,min where Vu exceeds 0.5 φ Vc (taken so; docs/plan-aci-aisc.md §8 asks whether 318-25's own threshold differs).
        var avs = Math.Max(vu > 0.5 * PhiShear * vc ? avMin : 0, vsNeed / (fyt * d));
        var limit = PhiShear * (vc + 0.66 * m.Lambda * Math.Sqrt(fc) * b * d);
        return new ShearAt(d, vc, va, vb, vu, avs, vsNeed, limit);
    }

    /// <summary>The bars a set needs on each face (m²): flexure with the axial tension of the same station, at least As,min; with the governing stations.</summary>
    static (double Bottom, double Top, double BottomForce, double TopForce, Section AtBottom, Section AtTop, bool Fits) Bars(AciBeam m, ForceSet f)
    {
        var (b, h, fc, fy) = (m.B * 1000, m.H * 1000, m.Fc / 1e6, m.Fy / 1e6);
        double best0 = -1, best1 = -1;
        Section s0 = f.Sections[0], s1 = f.Sections[0];
        var fits = true;
        foreach (var s in f.Sections)
        {
            var tu = Math.Max(0, s.N) * 1000;
            var r0 = Required(Math.Max(0, s.Mz) * 1e6, b, h, m.DBottom * 1000, fc, fy, tu);
            var r1 = Required(Math.Max(0, -s.Mz) * 1e6, b, h, m.DTop * 1000, fc, fy, tu);
            if (r0 == null || r1 == null) fits = false;
            var a0 = r0?.As ?? double.PositiveInfinity;
            var a1 = r1?.As ?? double.PositiveInfinity;
            if (a0 > best0) (best0, s0) = (a0, s);
            if (a1 > best1) (best1, s1) = (a1, s);
        }
        var minB = AsMin(b, m.DBottom * 1000, fc, fy);
        var minT = AsMin(b, m.DTop * 1000, fc, fy);
        return (Math.Max(minB, best0) / 1e6, Math.Max(minT, best1) / 1e6, best0 / 1e6, best1 / 1e6, s0, s1, fits);
    }

    /// <summary>Every check of a beam, the worst over the sets, and the reinforcement it needs (m², stirrups m²/m).</summary>
    public static (List<Check> Checks, Required Need) Check(AciBeam m, IReadOnlyList<ForceSet> sets)
    {
        var need = new double[4];
        var checks = Worst(sets, f => Set(m, f, need));
        var fy = m.Fy / 1e6;
        if (m.TopProvided is { } tp && m.BottomProvided is { } bp)
            checks.Add(new Check("aci.barsProvided", "Bars provided", $"{Norm} 9.6.1, 22.2", Math.Max(need[0] / Math.Max(bp, 1e-12), need[1] / Math.Max(tp, 1e-12)),
                [new("As required, bottom", need[0] * 1e6, "mm²"), new("As provided, bottom", bp * 1e6, "mm²"), new("As required, top", need[1] * 1e6, "mm²"), new("As provided, top", tp * 1e6, "mm²")],
                "The modelled bars of each face (the rebar module's bars hosted by the beam, a face's bars summed as if all cross one section) against flexure's need with As,min; 9.6.1.3 (As,min waived where As provided ≥ 4/3 As required) not taken."));
        if (m.Stirrups is { Count: > 0 } zones) checks.Add(StirrupsProvided(m, sets, zones));
        var hMin = MinDepth(m.System, m.L, fy);
        checks.Add(new Check("aci.depth", "Minimum depth", $"{Norm} Table 9.3.1.1", hMin / m.H,
            [new("h", m.H * 1000, "mm"), new("h min", hMin * 1000, "mm"), new("ℓ", m.L, "m")],
            $"A {m.System} span (the project's span system); deflections by calculation (24.2) not made: a shallower beam needs them."));
        if (m.Cover is { } cv)
            checks.Add(new Check("aci.cover", "Clear cover to the stirrups", $"{Norm} 20.5.1.3", m.CoverMin / Math.Max(cv, 1e-6),
                [new("cover", cv * 1000, "mm"), new("least", m.CoverMin * 1000, "mm")], "Cast-in-place, not exposed to weather or in contact with ground (Table 20.5.1.3.1): 40 mm; the exposure is the engineer's."));
        return (checks, new Required(need[0], need[1], need[0] + need[1], need[2]));
    }

    static IEnumerable<Check> Set(AciBeam m, ForceSet f, double[] need)
    {
        var (b, h, fc, fy) = (m.B * 1000, m.H * 1000, m.Fc / 1e6, m.Fy / 1e6);
        var fyt = Math.Min(m.Fyt / 1e6, FytMax);
        var bars = Bars(m, f);
        need[0] = Math.Max(need[0], bars.Bottom);
        need[1] = Math.Max(need[1], bars.Top);

        // Flexure: each face's governing station; the strength of the modelled bars where there are, else the need over As,max.
        Check Face(string face, double d, double required, double force, Section at, double? provided)
        {
            var sag = face == "bottom";
            var mu = Math.Max(0, sag ? at.Mz : -at.Mz);
            var tu = Math.Max(0, at.N);
            var asMin = AsMin(b, d * 1000, fc, fy);
            var asMax = AsMax(b, d * 1000, fc, fy) / 1e6;
            var values = new List<Shown> { new("Mu", mu, "kN·m"), new("Nu (tension)", tu, "kN"), new("d", d * 1000, "mm"), new("As required", required * 1e6, "mm²"),
                new("As (flexure)", double.IsFinite(force) ? force * 1e6 : 0, "mm²"), new("As,min", asMin, "mm²"), new("As,max (εt ≥ εty + 0.003)", asMax * 1e6, "mm²") };
            if (provided is { } ap)
            {
                var (phiMn, phi, a, c, et) = Strength(ap * 1e6, b, h, d * 1000, fc, fy, tu * 1000);
                values.AddRange([new("As provided", ap * 1e6, "mm²"), new("a", a, "mm"), new("c", c, "mm"), new("εt", et, ""), new("φ", phi, ""), new("φMn", phiMn / 1e6, "kN·m")]);
                var ductile = et >= fy / Es + 0.003 - 1e-9;
                return new Check($"aci.flexure.{face}", $"Flexure, {face} bars", $"{Norm} 22.2, 21.2.2, 9.3.3.1", phiMn > 0 ? Math.Max(mu / (phiMn / 1e6), ductile ? 0 : 1.0001) : 99, values,
                    (ductile ? "" : "εt below εty + 0.003: a beam must be tension-controlled or at that strain (9.3.3.1). ") + "Compression bars not counted; the axial tension of the same station taken, a compression not.") { X = at.X };
            }
            return new Check($"aci.flexure.{face}", $"Flexure, {face} bars", $"{Norm} 22.2, 9.3.3.1, 9.6.1.2", double.IsFinite(force) ? required / asMax : 99, values,
                (double.IsFinite(force) ? "" : "The singly reinforced section cannot carry the moment: enlarge it (compression bars not taken). ") + "No bars modelled on this face: utilisation the need over As,max.") { X = at.X };
        }
        yield return Face("bottom", m.DBottom, bars.Bottom, bars.BottomForce, bars.AtBottom, m.BottomProvided);
        yield return Face("top", m.DTop, bars.Top, bars.TopForce, bars.AtTop, m.TopProvided);

        // Shear along the depth (Lapin's Vy), each station with its own N and the bars its moment's sign puts in tension.
        var asB = m.BottomProvided ?? bars.Bottom;
        var asT = m.TopProvided ?? bars.Top;
        AciStirrupZone? ZoneAt(double x) => m.Stirrups?.FirstOrDefault(z => x >= z.From - 1e-9 && x <= z.To + 1e-9);
        Check? worst = null;
        foreach (var s in f.Sections)
        {
            var zone = ZoneAt(s.X);
            var avsProv = zone?.AvS * 1e6 / 1000; // m²/m → mm²/mm
            var minLinks = avsProv is { } ap0 ? ap0 >= AvMin(b, fc, fyt) - 1e-12 : true;
            var t = ShearOf(m, s, asB, asT, minLinks);
            need[2] = Math.Max(need[2], t.AvsNeed / 1000); // mm²/mm → m²/m
            double u;
            var values = new List<Shown> { new("Vu", t.Vu / 1000, "kN"), new("d", t.D, "mm"), new("Vc", t.Vc / 1000, "kN"), new("Vc (a) 0.17λ√f'c", t.Va / 1000, "kN"),
                new("Vc (b) 0.66λρw^⅓√f'c", t.Vb / 1000, "kN"), new("Av/s required", t.AvsNeed * 1000, "mm²/m"), new("Av,min/s", AvMin(b, fc, fyt) * 1000, "mm²/m"),
                new("s max", SpacingMax(t.VsNeed, b, t.D, fc), "mm") };
            string note;
            if (avsProv is { } ap)
            {
                var vs = Math.Min(ap * fyt * t.D, 0.66 * m.Lambda * Math.Sqrt(fc) * b * t.D);
                var phiVn = PhiShear * (t.Vc + vs);
                u = t.Vu / phiVn;
                values.AddRange([new("Av/s provided", ap * 1000, "mm²/m"), new("Vs", vs / 1000, "kN"), new("φVn", phiVn / 1000, "kN")]);
                note = "Vu over φ(Vc + Vs) with the modelled stirrups, Vs at most 0.66λ√f'c bw d (22.5.1.2).";
            }
            else
            {
                u = t.Vu / t.Limit;
                values.Add(new("φ(Vc + 0.66√f'c bw d)", t.Limit / 1000, "kN"));
                note = "No stirrups modelled: utilisation Vu over the section's limit φ(Vc + 0.66λ√f'c bw d) (22.5.1.2).";
            }
            if (worst == null || u > worst.Utilisation)
                worst = new Check("aci.shear", "Shear", $"{Norm} 22.5, 9.6.3, 9.7.6.2.2", u, values,
                    note + " Vc by Table 22.5.5.1 with the axial force of the station (compression positive, Nu/6Ag ≤ 0.05 f'c).") { X = s.X };
        }
        if (worst != null) yield return worst;

        // Torsion: the threshold of 22.7.4.1 only.
        var tAt = f.Sections.MaxBy(s => Math.Abs(s.T) / Tth(b, h, fc, Math.Max(0, s.N) * 1000, m.Lambda));
        var tth = Tth(b, h, fc, Math.Max(0, tAt.N) * 1000, m.Lambda);
        var ut = Math.Abs(tAt.T) * 1e6 / (PhiShear * tth);
        yield return new Check("aci.torsion", "Torsion threshold", $"{Norm} 22.7.4.1, 22.7.1.1", ut,
            [new("Tu", Math.Abs(tAt.T), "kN·m"), new("φTth", PhiShear * tth / 1e6, "kN·m")],
            ut <= 1 ? "Tu below φTth: torsion may be neglected (22.7.1.1)." : "Tu above φTth: torsion design (22.7.6, closed stirrups and longitudinal bars) is not in this stage: not verified.", ut <= 1) { X = tAt.X };
    }

    /// <summary>The modelled stirrups zone by zone: the Av/s each zone's sections need over its own, and its spacing against 9.7.6.2.2's.</summary>
    static Check StirrupsProvided(AciBeam m, IReadOnlyList<ForceSet> sets, IReadOnlyList<AciStirrupZone> zones)
    {
        var (b, fc) = (m.B * 1000, m.Fc / 1e6);
        var fyt = Math.Min(m.Fyt / 1e6, FytMax);
        var req = new double[zones.Count];
        var smax = Enumerable.Repeat(double.PositiveInfinity, zones.Count).ToArray();
        var gov = new ForceSet?[zones.Count];
        foreach (var f in sets)
        {
            var bars = Bars(m, f);
            var asB = m.BottomProvided ?? bars.Bottom;
            var asT = m.TopProvided ?? bars.Top;
            for (var z = 0; z < zones.Count; z++)
            {
                var (a, e) = (zones[z].From, zones[z].To);
                var minLinks = zones[z].AvS * 1e3 >= AvMin(b, fc, fyt) - 1e-12;
                foreach (var s in f.Sections.Where(s => s.X > a && s.X < e).Append(f.At(a)).Append(f.At(e)))
                {
                    var t = ShearOf(m, s, asB, asT, minLinks);
                    if (t.AvsNeed / 1000 > req[z] || gov[z] == null) (req[z], gov[z]) = (Math.Max(req[z], t.AvsNeed / 1000), f);
                    smax[z] = Math.Min(smax[z], SpacingMax(t.VsNeed, b, t.D, fc) / 1000);
                }
            }
        }
        var u = zones.Select((z, i) => Math.Max(z.AvS > 0 ? req[i] / z.AvS : 99, z.Step / smax[i])).ToArray();
        var w = Array.IndexOf(u, u.Max());
        var values = new List<Shown>();
        for (var i = 0; i < zones.Count; i++)
        {
            var label = zones.Count == 1 ? "" : $" ({F(zones[i].From, "0.##")}–{F(zones[i].To, "0.##")} m)";
            values.Add(new($"Av/s required{label}", req[i] * 1e6, "mm²/m"));
            values.Add(new($"Av/s provided{label}", zones[i].AvS * 1e6, "mm²/m"));
            values.Add(new($"s{label}", zones[i].Step * 1000, "mm"));
            values.Add(new($"s max{label}", double.IsFinite(smax[i]) ? smax[i] * 1000 : 0, "mm"));
        }
        return new Check("aci.stirrupsProvided", "Stirrups provided", $"{Norm} 22.5.8.5.3, 9.6.3.4, 9.7.6.2.2", u[w], values,
            "From the type's stirrups (the rebar module's settings), each zone against the shear where it lies and its spacing against the limit.")
            { Combination = gov[w]?.Key, CombinationName = gov[w]?.Name, X = (zones[w].From + zones[w].To) / 2 };
    }
}
