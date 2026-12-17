using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>
/// The soil pressure of a footing carrying <c>N</c> over the effective area of EN 1997-1 Annex D: σ = N / (L' B'), L' = L − 2 eL,
/// B' = B − 2 eB (the JRC's worked example, "Eurocode 2: design of concrete buildings", §4.2.1.1, page 107).
/// </summary>
public readonly record struct FootingPressure(double Sigma, double LEff, double BEff);

/// <summary>
/// A footing's load in one ultimate combination: the vertical force N it presses on the soil (kN; for a strip, per metre of its
/// run) and where it acts, as the eccentricities eL along the base's length and eB across it (m).
/// </summary>
public sealed record FootingLoad(string Key, string Name, double N, double EL, double EB)
{
    public bool Seismic { get; init; }

    /// <summary>The factor on the footing's own weight that <see cref="N"/> holds, the combination's on its permanent load; γG = 1.35 when the combination gives none.</summary>
    public double WeightFactor { get; init; } = FootingDesign.GammaG;
}

/// <summary>
/// Pad and strip footings, EN 1992-1-1 9.8.2 (docs/plan-fem.md §12): the bottom steel from the tension force of the cracked
/// strut-and-tie model of Figure 9.13 (eq. 9.13), its anchorage past the first crack, the least bar diameter and the guide's
/// condition that bars kept to the end are anchored (Guía de aplicación del Código Estructural, §9.6.1, eq. 9.22 and 9.23). The
/// soil's pressure is the geotechnical engineer's: it is read here from the reactions of the analysis, as the JRC's example reads
/// its from the geotechnical part. Units are kN and m.
/// </summary>
public static class FootingDesign
{
    /// <summary>The weight of reinforced concrete, kN/m³ (EN 1991-1-1 Table A.1).</summary>
    public const double ConcreteWeight = 25;

    /// <summary>γG on the footing's own weight in the effective pressure σ'Ed = σEd − γG γc h (the JRC's 1.35), where a combination gives the permanent load no factor of its own.</summary>
    public const double GammaG = 1.35;

    /// <summary>e = 0.15 a of 9.8.2.2(3): the column's load acts that far inside its face.</summary>
    public const double EdgeFactor = 0.15;

    /// <summary>The design weight per unit area of a footing h thick, kN/m², at the factor <paramref name="gamma"/>: the part of the soil pressure that its own weight takes back.</summary>
    public static double SelfWeight(double h, double gamma = GammaG) => gamma * ConcreteWeight * h;

    /// <summary>The design weight of the concrete a footing holds, kN (a strip's, per metre of its run: kN/m), at the factor <paramref name="gamma"/>.</summary>
    public static double Weight(AnalyticalFooting f, double gamma = GammaG) => gamma * ConcreteWeight * f.Volume;

    /// <summary>
    /// σ = N / (L' B') over the effective area (EN 1997-1 Annex D). Null when N does not press the footing on the soil (uplift),
    /// or the resultant falls outside the base (an effective length or width of nothing).
    /// </summary>
    public static FootingPressure? SoilPressure(double n, double l, double b, double eL, double eB)
    {
        var (le, be) = (l - 2 * Math.Abs(eL), b - 2 * Math.Abs(eB));
        if (!(n > 0) || !(le > 1e-6) || !(be > 1e-6)) return null;
        return new FootingPressure(n / (le * be), le, be);
    }

    /// <summary>
    /// The distance from the footing's edge to the crack where the force in the bars is greatest, 9.8.2.2(3): the column's load
    /// is taken 0.15 a inside its face, so x = b/2 − 0.35 a. With a = 0, the column's load at the centre, it is the guide's
    /// simplified ze to the centre of the footing (Guía §9.6.1: safe, as it gives the largest force).
    /// </summary>
    public static double CriticalX(double span, double a) => span / 2 - (0.5 - EdgeFactor) * a;

    /// <summary>d = h − cnom − 1.5 φ: the depth to the inner layer of the mesh, as the JRC takes it (page 110).</summary>
    public static double EffectiveDepth(double h, double cnom, double phi) => h - cnom - 1.5 * phi;

    /// <summary>
    /// Fs(x) = R ze / zi, 9.8.2.2(3) eq. 9.13 and the guide's eq. 9.22 (Fs(x) zi = R ze): R is the soil pressure σ' on the part of the
    /// footing outside a crack at x from its edge (the effective span <paramref name="effSpan"/> at most, across the effective
    /// width <paramref name="across"/>), acting x/2 from the edge, ze its distance to the column's load, which is
    /// <paramref name="xCrit"/> from the edge. An x past <paramref name="xCrit"/> reads as xCrit, where Fs is greatest.
    /// </summary>
    public static double TensionForce(double sigmaEff, double across, double effSpan, double xCrit, double zi, double x)
    {
        var m = Math.Min(Math.Min(x, xCrit), effSpan);
        if (!(m > 0) || !(zi > 0)) return 0;
        return Math.Max(0, sigmaEff) * across * m * (xCrit - m / 2) / zi;
    }

    /// <summary>
    /// The straight bar's design anchorage at the stress σsd (kN/m²): fbd = 2.25 η1 η2 fctd (8.4.2(2), good bond at the bottom of
    /// a footing, η2 = 1 for φ ≤ 32 mm and (132 − φ)/100 over it), lb,rqd = (φ/4) σsd/fbd (8.4.3 eq. 8.3), lbd = α2 lb,rqd (8.4.4 eq. 8.4) with α2 = 1 − 0.15 (cd − φ)/φ
    /// between 0.7 and 1 (Table 8.2, cd the nominal cover as the JRC's Table 4.1.2 takes it), and not under lb,min = max(0.3 lb,rqd,
    /// 10 φ, 100 mm) (8.4.4(1) eq. 8.6). Lengths in m.
    /// </summary>
    public static (double Fbd, double LbRqd, double Alpha2, double Lbd) Anchorage(double phi, double cnom, double sigmaSd, ConcreteValues c)
    {
        var eta2 = phi <= 0.032 ? 1 : (132 - phi * 1000) / 100;
        var fbd = 2.25 * eta2 * c.Fctd * 1000;
        var lbRqd = phi / 4 * sigmaSd / fbd;
        var a2 = Math.Clamp(1 - 0.15 * (cnom - phi) / phi, 0.7, 1.0);
        var lbMin = Math.Max(Math.Max(0.3 * lbRqd, 10 * phi), 0.1);
        return (fbd, lbRqd, a2, Math.Max(a2 * lbRqd, lbMin));
    }

    /// <summary>One direction of a footing in one combination, as <see cref="Directions"/> works it.</summary>
    sealed record Case(FootingLoad Load, FootingPressure P, double SigmaEff, double XCrit, double FsMax, double AsReq);

    /// <summary>What a footing's checks come to: the checks, and the bars each direction takes (m², and their number).</summary>
    public sealed record Result(List<Check> Checks, double[] As, int[] Bars);

    /// <summary>
    /// A footing's checks for its ultimate combinations: <c>footing.tension</c> (9.8.2.2 with 9.1's least steel), <c>footing.anchorage</c>
    /// (9.8.2.2(5): lb + cnom ≤ h/2, where the first crack is), <c>footing.anchorageFull</c> (the guide's eq. 9.23, lb,net ≤ B/4, for bars kept
    /// to the footing's end) and <c>footing.bars</c> (9.8.2.1(1)'s least diameter). The bars are the project's φ, as many whole ones as the
    /// worst combination needs; the anchorage is then read in every combination. A pad is checked in both directions (the worst
    /// governs, its direction in the note), a strip across its run.
    /// </summary>
    public static Result Check(AnalyticalFooting f, IReadOnlyList<FootingLoad> loads, ConcreteValues c)
    {
        var (h, cnom, phi) = (f.Height, c.FootingCover, c.Bar);
        var d = EffectiveDepth(h, cnom, phi);
        var checks = new List<Check>();
        var zeros = new double[2];
        var none = new int[2];
        var minDia = c.Ndp.FootingBarMin / 1000;
        var norm = c.Ndp.Norm;
        checks.Add(new Check("footing.bars", "Footing bars: least diameter", $"{norm} 9.8.2.1(1)", minDia / phi,
            [new("φ", phi * 1000, "mm"), new("φmin", minDia * 1000, "mm")], $"The bars are the project's φ {phi * 1000:0.##} mm (analysis.setDesign bar); the profile's least is {minDia * 1000:0.##} mm."));
        if (!(d > 0) || !(h > 0))
        {
            checks.Add(new Check("footing.tension", "Footing bottom steel", $"{norm} 9.8.2.2", 0, [], $"The footing is {h * 1000:0} mm deep, no deeper than its cover and bars: not verified (analysis.setDesign footingCover, bar).", false));
            return new Result(checks, zeros, none);
        }
        var zi = 0.9 * d;
        var abar = Math.PI * phi * phi / 4;
        var pressed = loads.Where(x => x.N > 0).ToList();
        if (pressed.Count == 0)
        {
            checks.Add(new Check("footing.tension", "Footing bottom steel", $"{norm} 9.8.2.2", 0, [],
                "No ultimate combination presses the footing on the soil: no pressure to take, so the bottom steel is not verified.", false));
            return new Result(checks, zeros, none);
        }
        // A pressing combination whose resultant is past the base's edge has no effective area: it stays in the result as not verified.
        var outside = pressed.Where(x => SoilPressure(x.N, f.Length, f.Width, x.EL, x.EB) == null).ToList();
        var dirs = f.Kind == "strip" ? new[] { 1 } : new[] { 0, 1 };
        var asOf = new double[2];
        var barsOf = new int[2];
        Check? tension = null, anchorage = null, full = null;
        foreach (var dir in dirs)
        {
            var (span, across, a) = dir == 0 ? (f.Length, f.Width, f.ColumnLength) : (f.Width, f.Length, f.ColumnWidth);
            var cases = new List<Case>();
            foreach (var load in pressed)
            {
                var p = SoilPressure(load.N, f.Length, f.Width, load.EL, load.EB);
                if (p is not { } pp) continue;
                var sigmaEff = pp.Sigma - SelfWeight(h, load.WeightFactor);
                var (effSpan, effAcross) = dir == 0 ? (pp.LEff, pp.BEff) : (pp.BEff, pp.LEff);
                var xc = Math.Max(0, CriticalX(span, a));
                var fs = TensionForce(sigmaEff, effAcross, effSpan, xc, zi, xc);
                cases.Add(new Case(load, pp, sigmaEff, xc, fs, fs / c.Fyd));
            }
            if (cases.Count == 0) continue;
            var asMin = ConcreteDesign.MinAs(across, d, c);
            var worst = cases.MaxBy(x => x.AsReq)!;
            var asNeeded = Math.Max(worst.AsReq, asMin);
            var n = (int)Math.Ceiling(asNeeded / abar - 1e-9);
            var asProv = n * abar;
            // A least steel of nought and no force to take leaves no bar, so no anchorage to read (and no division by it).
            var barred = asProv > 0;
            (asOf[dir], barsOf[dir]) = (asNeeded, n);
            var where = dirs.Length > 1 ? $"Direction {(dir == 0 ? "along the length L" : "across the width B")} governs the bars." : "Across the strip.";
            if (!(a > 0)) where += " Nothing stands on it in this direction: the load is taken at its centre (the guide's simplified ze).";
            var ac = across * h;
            var util = asNeeded / (0.04 * ac);
            if (tension == null || util > tension.Utilisation)
                tension = new Check("footing.tension", "Footing bottom steel", $"{norm} 9.8.2.2 (9.13), 9.1", util,
                [
                    new("NEd", worst.Load.N, "kN"), new("σEd", worst.P.Sigma, "kN/m²"), new("σ'Ed", worst.SigmaEff, "kN/m²"),
                    new("x", worst.XCrit, "m"), new("zi", zi, "m"), new("Fs,max", worst.FsMax, "kN"), new("As,req", worst.AsReq * 1e4, "cm²"),
                    new("As,min", asMin * 1e4, "cm²"), new("bars", n, $"Ø{phi * 1000:0.##}"), new("As,prov", asProv * 1e4, "cm²"),
                ],
                $"{where} Fs = R ze/zi at x = b/2 − 0.35 a from the edge (e = 0.15 a), the soil's pressure less the footing's own weight at γG = {worst.Load.WeightFactor:0.###} ({SelfWeight(h, worst.Load.WeightFactor):0.#} kN/m²) over the effective area; d = h − cnom − 1.5 φ = {d * 1000:0} mm, cnom {cnom * 1000:0.##} mm. The bars are as many whole Ø{phi * 1000:0.##} as the worst combination needs; top steel only where the actions put the top in tension, and the footing's shear and punching (6.2, 6.4) and the soil's bearing capacity are not checked here.")
                { Combination = worst.Load.Key, CombinationName = worst.Load.Name };
            // Anchorage under every combination, with the bars the worst one set.
            var xmin = h / 2;
            foreach (var k in cases)
            {
                var fsMin = TensionForce(k.SigmaEff, dir == 0 ? k.P.BEff : k.P.LEff, dir == 0 ? k.P.LEff : k.P.BEff, k.XCrit, zi, xmin);
                var sigmaSd = barred ? fsMin / asProv : 0;
                var (_, lbRqd, a2, lbd) = barred ? Anchorage(phi, cnom, sigmaSd, c) : (0.0, 0.0, 1.0, 0.0);
                var u = barred ? (lbd + cnom) / xmin : 0;
                if (anchorage == null || u > anchorage.Utilisation)
                    anchorage = new Check("footing.anchorage", "Footing bars: anchorage past the first crack", $"{norm} 9.8.2.2(5)", u,
                    [
                        new("Fs(xmin)", fsMin, "kN"), new("σsd", sigmaSd / 1000, "MPa"), new("lb,rqd", lbRqd * 1000, "mm"), new("α2", a2, ""),
                        new("lb", lbd * 1000, "mm"), new("cnom", cnom * 1000, "mm"), new("xmin", xmin * 1000, "mm"),
                    ],
                    $"{where} The first crack is taken at xmin = h/2 from the edge; the bars there carry Fs(xmin) over As,prov, and lb + cnom must lie within xmin. Straight bars, good bond.")
                    { Combination = k.Load.Key, CombinationName = k.Load.Name };
            }
            // Eq. 9.23: bars of the worst combination's area kept to the end.
            var (_, lbRqdFull, a2Full, lbNet) = barred ? Anchorage(phi, cnom, c.Fyd * asNeeded / asProv, c) : (0.0, 0.0, 1.0, 0.0);
            var uFull = barred ? lbNet / (span / 4) : 0;
            if (full == null || uFull > full.Utilisation)
                full = new Check("footing.anchorageFull", "Footing bars kept to the end: net anchorage", $"Guía CE 9.6.1 (9.23), {norm} 9.8.2.2", uFull,
                [
                    new("lb,rqd", lbRqdFull * 1000, "mm"), new("α2", a2Full, ""), new("As,req/As,prov", barred ? asNeeded / asProv : 0, ""), new("lb,net", lbNet * 1000, "mm"), new("B/4", span / 4 * 1000, "mm"),
                ],
                $"{where} The guide's condition for bars sized for the greatest force and kept the whole length: lb,net ≤ B/4 (B the span, {span:0.###} m); otherwise hooks.")
                { Combination = worst.Load.Key, CombinationName = worst.Load.Name };
        }
        if (tension == null)
            checks.Add(new Check("footing.tension", "Footing bottom steel", $"{norm} 9.8.2.2", 0, [], "The resultant of the loads falls outside the footing's base: not verified.", false));
        else checks.AddRange([tension, anchorage!, full!]);
        if (outside.Count > 0)
        {
            // A strip gives a load for each of its stations, and the message counts combinations.
            var (outsideCombinations, pressedCombinations) = (outside.Select(x => x.Key).Distinct().Count(), pressed.Select(x => x.Key).Distinct().Count());
            var worstOut = outside.MaxBy(x => Math.Max(Math.Abs(x.EL) / f.Length, Math.Abs(x.EB) / f.Width))!;
            checks.Add(new Check("footing.outside", "Footing: resultant past the base", "EN 1997-1 Annex D", 0,
                [new("combinations", outsideCombinations, ""), new("NEd", worstOut.N, "kN"), new("eL", worstOut.EL, "m"), new("eB", worstOut.EB, "m")],
                $"{outsideCombinations} of the {pressedCombinations} combinations that press the footing on the soil put their resultant at or past the base's edge (e ≥ L/2 or B/2), where no effective area is left: not verified. The worst is {worstOut.Name}.", false)
                { Combination = worstOut.Key, CombinationName = worstOut.Name });
        }
        return new Result(checks, asOf, barsOf);
    }

    /// <summary>
    /// A footing's loads in each ultimate combination from the reactions the analysis gives where it holds the model: a pad takes
    /// the sum of its nodes' vertical reactions N, with the moments of all of them about the base's centre at the base's level
    /// (e = M/N); a strip gives a load for each station along its run, N per metre (the stations' shares half way to their
    /// neighbours, the ends to the strip's) and its eccentricity across, and the checks take the one that needs the most steel. The
    /// footing is a support in the analysis, so its reactions leave out its own weight: the load on the soil adds the footing's
    /// (and a strip's stem's) at the factor the combination gives its permanent load (<see cref="SupportReaction.PermanentFactor"/>;
    /// γG = 1.35 where it gives none), which the effective pressure σ'Ed = σEd − γG γc h then takes back at the same factor. Only the soil's compression counts: a combination
    /// whose reactions and the footing's weight together do not press the footing down gives a load of N ≤ 0, which the checks
    /// leave out. A seismic bound's resultant is formed mode by mode from the signed reactions of the nodes, then combined
    /// (<see cref="SupportReaction.Resultant"/>): the nodes' own combined reactions are magnitudes, and opposite ones at two nodes
    /// are a moment, not a sum. The combined values carry no sign, and a mode can lower the vertical force while it raises a
    /// moment, so each bound takes the vertical force on its own side (upper N + AEd, lower N − AEd) and every moment on the side
    /// that adds to the static one (|M| + AEd): the footing reads the size of the eccentricity, and the least axial force with the
    /// greatest moment is the state that puts the resultant furthest out.
    /// </summary>
    public static IReadOnlyList<FootingLoad> Loads(AnalyticalSupport s, IReadOnlyList<SupportReaction> sets)
    {
        if (s.Footing is not { } f) return [];
        var o = new List<FootingLoad>();
        var (cos, sin) = (Math.Cos(f.Angle), Math.Sin(f.Angle));
        if (f.Kind == "pad" && s.Region is { Count: >= 3 } region)
        {
            var (cx, cy) = (region.Average(p => p.X), region.Average(p => p.Y));
            // The moments about the pad's own axes (along its length, across its width): turned mode by mode, since a seismic
            // bound combines each component as a magnitude and a turn applied after it would add magnitudes where the modes' signs
            // cancel or add. eL = (−my cos + mx sin)/N and eB = (my sin + mx cos)/N for the pad turned by its angle.
            double[] Resultant(IReadOnlyList<NodeReaction> nodes)
            {
                double n = 0, mx = 0, my = 0;
                foreach (var node in nodes)
                {
                    var r = node.R;
                    var (rx, ry, rz) = (node.At.X - cx, node.At.Y - cy, node.At.Z - s.Bottom);
                    n += r[2];
                    mx += r[3] + ry * r[2] - rz * r[1];
                    my += r[4] + rz * r[0] - rx * r[2];
                }
                return [n, -my * cos + mx * sin, my * sin + mx * cos];
            }
            foreach (var set in sets)
            {
                var res = set.Resultant(Resultant, i => i > 0);
                var (n, mL, mB) = (res[0], res[1], res[2]);
                var gamma = set.PermanentFactor ?? GammaG;
                var onSoil = n + Weight(f, gamma);
                if (!(onSoil > 1e-9)) { o.Add(new FootingLoad(set.Key, set.Name, onSoil, 0, 0) { Seismic = set.Seismic, WeightFactor = gamma }); continue; }
                o.Add(new FootingLoad(set.Key, set.Name, onSoil, mL / onSoil, mB / onSoil) { Seismic = set.Seismic, WeightFactor = gamma });
            }
            return o;
        }
        if (f.Kind != "strip" || s.LineA is not { } a || s.LineB is not { } b) return o;
        var axis = b - a;
        var length = axis.Length;
        if (!(length > 1e-9)) return o;
        var (tx, ty) = (axis.X / length, axis.Y / length);
        foreach (var set in sets)
        {
            // The nodes by where they are along the strip; a node joins the last station when it is within 5 cm of that station's first node, so a fine mesh (each node within 5 cm of the one before) does not chain into one station.
            var along = set.Nodes.Select((nd, i) => (I: i, S: Math.Clamp((nd.At.X - a.X) * tx + (nd.At.Y - a.Y) * ty, 0, length))).OrderBy(x => x.S).ToList();
            var stations = new List<List<(int I, double S)>>();
            foreach (var x in along)
            {
                if (stations.Count > 0 && x.S - stations[^1][0].S <= 0.05) stations[^1].Add(x);
                else stations.Add([x]);
            }
            var centres = stations.Select(st => st.Average(x => x.S)).ToList();
            // Each station's N and the moment about the strip's axis, in turn.
            double[] Resultant(IReadOnlyList<NodeReaction> nodes)
            {
                var v = new double[stations.Count * 2];
                for (var i = 0; i < stations.Count; i++)
                    foreach (var (idx, _) in stations[i])
                    {
                        var (node, r) = (nodes[idx], nodes[idx].R);
                        var u = -(node.At.X - a.X) * ty + (node.At.Y - a.Y) * tx;
                        var rz = node.At.Z - s.Bottom;
                        // r × F for r = (−u ty, u tx, rz), its part about the strip's axis; the force along it has no arm.
                        var (mx, my) = (u * tx * r[2] - rz * r[1], rz * r[0] - (-u * ty) * r[2]);
                        v[2 * i] += r[2];
                        v[2 * i + 1] += (r[3] + mx) * tx + (r[4] + my) * ty;
                    }
                return v;
            }
            var res = set.Resultant(Resultant, i => i % 2 == 1);
            var gamma = set.PermanentFactor ?? GammaG;
            // Every station is a load of its own: the one that presses the soil hardest need not be the one that needs the most steel
            // (a station with a large eccentricity has a short effective span, and so a short crack), and the checks pick by the steel.
            for (var i = 0; i < stations.Count; i++)
            {
                var (from, to) = (i == 0 ? 0 : (centres[i - 1] + centres[i]) / 2, i == stations.Count - 1 ? length : (centres[i] + centres[i + 1]) / 2);
                var share = Math.Max(to - from, 0.05);
                var (n, mAxis) = (res[2 * i], res[2 * i + 1]);
                var onSoil = n / share + Weight(f, gamma);
                o.Add(new FootingLoad(set.Key, set.Name, onSoil, 0, onSoil > 1e-9 ? mAxis / share / onSoil : 0) { Seismic = set.Seismic, WeightFactor = gamma });
            }
        }
        return o;
    }
}
