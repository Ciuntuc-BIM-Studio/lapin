using Lapin.Analysis.Design;
using static Lapin.Analysis.Design.Checks;

namespace Lapin.Earth;

/// <summary>
/// An earth wall for its checks: its solid length at the foot, thickness and storey height (m), the effective height's ρ, the
/// material's fc and ft (MPa), its cohesion c (MPa) and friction μ on the beds or lifts, its E (MPa), and whether its foot sits
/// on a damp-proof course (no friction there).
/// </summary>
public sealed record EarthWall(double L, double T, double H, double Rho, double Fc, double Ft, double C, double Mu, double E, bool DpcAtFoot)
{
    public double Hef => Rho * H;
}

/// <summary>
/// The checks of an earth wall (docs/plan-earth-buildings.md S1), experimental and indicative, by public engineering methods of
/// unreinforced masonry applied to earth, never a code's text or values (the factors are the user's):
/// <list type="bullet">
/// <item>The design strength f_d by the profile's safety format: f/γM (partial factors), φ·f (capacity reduction), f/FS (allowable,
/// on the characteristic combinations).</item>
/// <item>Compression at the head and foot: a no-tension rectangular section carries N at an eccentricity e over the width t − 2e
/// only, so N_Rd = Φ f_d l t with Φ = 1 − 2e/t, e = |m|/n + ea (the textbook stress block of a material without tension, as
/// in Heyman's masonry analysis).</item>
/// <item>Compression at mid-height with slenderness: Φm by the elastic-buckling reduction of unreinforced masonry already in
/// Lapin's masonry checks (by analogy), or Φs = a − b (hef/t)² with the user's a and b, or the user's k table on (hef/t, e/t).</item>
/// <item>Sliding: Coulomb's friction law on a bed or lift, τ = c + μ σ (μ = 0 on a damp-proof course), over the compressed
/// length l_c of a linear no-tension stress (l_c = l for e ≤ l/6, else 3 (l/2 − e)), V_Rd = factor · τ · t · l_c.</item>
/// <item>In-plane bending with N: the compressed zone a rectangular block of α f_d, x = N/(α f_d t), M_Rd = N (l − x)/2.</item>
/// <item>Out-of-plane bending per metre with n: the same block across the thickness, m_Rd = n (t − x)/2, x = n/(α f_d); with a
/// tested flexural tension the user lets count, the elastic m_Rd = f_t,d t²/6 + n t/6 (Navier's formula, no-tension otherwise).</item>
/// <item>Bearing under a bar resting on the wall: σ = F/(b a) ≤ f_d, no enhancement.</item>
/// </list>
/// </summary>
public static class EarthDesign
{
    public const string Method = "Public method (unreinforced masonry by analogy)";

    static double U(double effect, double resistance) => resistance > 1e-12 ? effect / resistance : effect > 1e-9 ? 99 : 0;

    /// <summary>Φ of a no-tension section loaded at an eccentricity e: 1 − 2e/t, never below zero.</summary>
    public static double PhiEccentric(double e, double t) => Math.Max(0, 1 - 2 * e / t);

    /// <summary>The simplified Φs = a − b (hef/t)² with the user's a and b, never below zero.</summary>
    public static double PhiSimplified(double a, double b, double slenderness) => Math.Max(0, a - b * slenderness * slenderness);

    /// <summary>The compressed length of a wall l long under N at an in-plane eccentricity M/N (a linear stress, no tension).</summary>
    public static double CompressedLength(double l, double n, double m) => MasonryDesign.CompressedLength(l, n, m);

    /// <summary>The no-tension block's moment of resistance: n (t − x)/2 with x = n/(α f_d), n (kN) per its width t (m), f_d in MPa.</summary>
    public static double BlockMoment(double n, double t, double alpha, double fdMpa)
    {
        if (n <= 0 || fdMpa <= 0) return 0;
        var x = n / (alpha * fdMpa * 1000 * 1); // per unit width
        return x < t ? n * (t - x) / 2 : 0;
    }

    /// <summary>The bearings' demand on the wall, by combination key: each bar's force and its width.</summary>
    public sealed record Bearing(string Name, double Width, IReadOnlyDictionary<string, double> Force);

    public static List<Check> Check(EarthWall w, EarthSettings s, IReadOnlyList<WallForceSet> sets, IReadOnlyList<Bearing>? bearings, List<string> notes)
    {
        var fc = s.Factor('c');
        var fv = s.Factor('v');
        var ff = s.Factor('f');
        if (fc == null)
        {
            notes.Add(s.Format == "allowable" ? "The allowable format has no safety factor FS: give it (earth.setProject fs). Not checked."
                : "The capacity reduction format has no φ in compression: give it (earth.setProject phiC, phiV, phiF). Not checked.");
            return [];
        }
        fv ??= fc;
        ff ??= fc;
        if (s.PhiMethod == "simplified" && (s.SimpleA == null || s.SimpleB == null))
            notes.Add("The simplified Φ method has no a and b: give them from the method you design to (earth.setProject simpleA, simpleB); mid-height not checked.");
        if (s.PhiMethod == "table" && s.Table == null) notes.Add("The table Φ method has no k table: give it (earth.setProject kTable); mid-height not checked.");
        var by = bearings ?? [];
        return Worst(sets, x => x.Key, x => x.Name, x => Set(w, s, x, fc.Value, fv.Value, ff.Value, by));
    }

    static string Fmt(EarthSettings s) => s.Format switch { "capacityReduction" => "φ", "allowable" => "1/FS", _ => "1/γM" };

    static IEnumerable<Check> Set(EarthWall w, EarthSettings s, WallForceSet x, double kc, double kv, double kf, IReadOnlyList<Bearing> bearings)
    {
        var (l, t) = (w.L, w.T);
        var fd = w.Fc * kc; // MPa
        var ea = s.Ea ?? t / 30;
        Shown K(double k) => new(Fmt(s), k, "");

        Check Ends(string where, WallSection f)
        {
            var n = f.N / l;
            var e = n > 1e-9 ? Math.Abs(f.MOut) / n + ea : ea;
            var phi = PhiEccentric(e, t);
            var nrd = phi * fd * 1000 * l * t;
            // The resultant outside the thickness: no compression to check here, the moment is the out-of-plane check's.
            var outside = e >= t / 2;
            return new Check($"earth.vertical.{where}", $"Compression ({where})", $"{Method}: no-tension section, Φ = 1 − 2e/t", outside || f.N <= 0 ? 0 : U(f.N, nrd),
                [new("NEd", f.N, "kN"), new("m (out of plane)", f.MOut, "kN·m/m"), new("ea", ea * 1000, "mm"), new("e", e * 1000, "mm"), new("Φ", phi, ""), new("fd", fd, "MPa"), new("NRd", nrd, "kN"), K(kc)],
                outside ? "The resultant falls outside the wall's thickness: not a compression case; the bending out of the wall's plane governs it." : null, Done: !outside);
        }
        yield return Ends("foot", x.Foot);
        if (x.Head is { } h) yield return Ends("head", h);

        if (x.Middle is { } mid)
        {
            var n = mid.N / l;
            var emk = n > 1e-9 ? Math.Abs(mid.MOut) / n + ea : ea;
            var lambda = w.Hef / t;
            double? phi = s.PhiMethod switch
            {
                "simplified" when s.SimpleA is { } a && s.SimpleB is { } b => Math.Min(PhiSimplified(a, b, lambda), PhiEccentric(emk, t)),
                "table" when s.Table is { } tab => tab.At(lambda, emk / t),
                "annexG" => MasonryDesign.PhiM(Math.Min(emk, 0.45 * t), t, w.Hef, w.Fc, w.E),
                _ => null,
            };
            var how = s.PhiMethod switch
            {
                "simplified" => "Φ = min(a − b (hef/t)², 1 − 2e/t), the user's a and b",
                "table" => "Φ = k(hef/t, e/t), the user's table, interpolated",
                _ => "Φm, the elastic-buckling reduction of Lapin's masonry checks (by analogy)",
            };
            if (phi is { } p)
            {
                var nrd = p * fd * 1000 * l * t;
                yield return new Check("earth.vertical.middle", "Compression with slenderness (mid-height)", $"{Method}: {how}", mid.N > 0 ? U(mid.N, nrd) : 0,
                    [new("NEd", mid.N, "kN"), new("hef", w.Hef, "m"), new("hef/t", lambda, ""), new("e", emk * 1000, "mm"), new("Φ", p, ""), new("NRd", nrd, "kN"), K(kc)],
                    $"hef = ρ h, ρ = {F(w.Rho, "0.##")}.");
            }
            else yield return new Check("earth.vertical.middle", "Compression with slenderness (mid-height)", $"{Method}: {how}", 0, [new("hef/t", lambda, "")], "Not checked: the method's values are not given.", Done: false);
        }

        // Sliding on the bed or lift at the foot (Coulomb).
        var foot = x.Foot;
        var lc = CompressedLength(l, foot.N, foot.M);
        var sd = lc > 1e-9 ? foot.N / (lc * t) / 1000 : 0; // MPa
        var mu = w.DpcAtFoot ? 0 : w.Mu;
        var tau = w.C + mu * Math.Max(0, sd);
        var capped = s.ShearCap is { } cap && tau > cap;
        if (capped) tau = s.ShearCap!.Value;
        var vrd = tau * kv * 1000 * t * lc;
        yield return new Check("earth.shear", "Sliding (in the wall's plane)", $"{Method}: Coulomb, τ = c + μσ", U(Math.Abs(foot.V), vrd),
            [new("VEd", Math.Abs(foot.V), "kN"), new("NEd", foot.N, "kN"), new("lc", lc, "m"), new("σ", sd, "MPa"), new("c", w.C, "MPa"), new("μ", mu, ""), new("τ", tau, "MPa"), new("VRd", vrd, "kN"), K(kv)],
            (w.DpcAtFoot ? "On a damp-proof course: no friction (μ = 0). " : "") + (capped ? "τ capped at the project's limit. " : "") + (w.C <= 0 && w.Mu <= 0 ? "The material gives no c or μ: no shear strength." : null));

        // Bending in the wall's plane with N: the rectangular block.
        var fdf = w.Fc * kf;
        var xb = foot.N > 0 && fdf > 0 ? foot.N / (s.Alpha * fdf * 1000 * t) : double.PositiveInfinity;
        var mrd = foot.N > 0 && xb < l ? foot.N * (l - xb) / 2 : 0;
        yield return new Check("earth.bending", "Bending in the wall's plane", $"{Method}: no-tension block, MRd = N (l − x)/2", U(Math.Abs(foot.M), mrd),
            [new("MEd", Math.Abs(foot.M), "kN·m"), new("NEd", foot.N, "kN"), new("x", double.IsFinite(xb) ? xb : 0, "m"), new("α", s.Alpha, ""), new("MRd", mrd, "kN·m"), K(kf)]);

        // Out of its plane, per metre, at the foot and mid-height: the block across t, or Navier's with a tension the user allows.
        Check? worst = null;
        foreach (var (where, f) in new[] { ("foot", (WallSection?)x.Foot), ("middle", x.Middle) })
        {
            if (f is not { } sec) continue;
            var n = Math.Max(0, sec.N / l);
            var block = BlockMoment(n, t, s.Alpha, fdf);
            var elastic = s.UseFt && w.Ft > 0 ? w.Ft * kf * 1000 * t * t / 6 + n * t / 6 : 0;
            var mRd = Math.Max(block, elastic);
            var c = new Check("earth.outOfPlane", "Bending out of the wall's plane", $"{Method}: {(elastic > block ? "Navier with ft, mRd = ft,d t²/6 + n t/6" : "no-tension block, mRd = n (t − x)/2")}",
                U(Math.Abs(sec.MOut), mRd), [new("mEd", Math.Abs(sec.MOut), "kN·m/m"), new("n", n, "kN/m"), new("mRd", mRd, "kN·m/m"), K(kf)],
                $"At the {where}." + (s.UseFt && w.Ft <= 0 ? " The project lets a tension count, but the material gives no ft." : ""));
            if (worst == null || c.Utilisation > worst.Utilisation) worst = c;
        }
        if (worst != null) yield return worst;

        // Bearing under the bars resting on it.
        Check? bw = null;
        foreach (var b in bearings)
        {
            if (!b.Force.TryGetValue(x.Key, out var force)) continue;
            var a = s.BearingLength ?? t;
            var width = b.Width > 1e-6 ? b.Width : t;
            var rd = fd * 1000 * width * Math.Min(a, t);
            var c = new Check("earth.bearing", "Bearing under a bar", $"{Method}: σ = F/(b a) ≤ fd", U(force, rd),
                [new("FEd", force, "kN"), new("b", width, "m"), new("a", Math.Min(a, t), "m"), new("FRd", rd, "kN"), K(kc)], $"{b.Name}: the end's whole force, on the safe side.");
            if (bw == null || c.Utilisation > bw.Utilisation) bw = c;
        }
        if (bw != null) yield return bw;
    }
}
