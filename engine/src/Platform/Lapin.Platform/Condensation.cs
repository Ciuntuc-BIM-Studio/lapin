using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A condensation check's design condition (issue #262): the inside and outside air temperatures θi, θe (°C) and relative humidities
/// φi, φe (%), and the inner surface resistance the surface check takes (m²K/W; EN ISO 13788 § 4.3 takes 0.25 for an opaque element).
/// </summary>
public sealed record CondensationConditions(double ThetaI, double RhI, double ThetaE, double RhE, double RsiSurface)
{
    public JsonObject ToJson() => new() { ["thetaI"] = ThetaI, ["rhI"] = RhI, ["thetaE"] = ThetaE, ["rhE"] = RhE, ["rsiSurface"] = RsiSurface };
}

/// <summary>One layer as the Glaser check reads it, from inside to outside: its thermal layer's index, its R (m²K/W), its μ and where μ came from (material, indicative, air, none), its sd = μ·d (m).</summary>
public sealed record GlaserLayer(int Index, string Name, double Thickness, double R, double? Mu, string MuSource, string? MuAs, double? Sd);

/// <summary>
/// An interface from inside to outside (0 the inner surface, n the outer): the layers it lies between (thermal indexes, −1 the room or the
/// outside), the sd from the inner surface s′ (m), θ (°C), p_sat and p (Pa), and the rate of condensate there g_c (kg/(m²·s)) when it condenses.
/// </summary>
public sealed record GlaserInterface(int Position, int Inside, int Outside, double S, double Theta, double PSat, double? P, double? Rate)
{
    public bool Condenses => Rate is > 0;
}

/// <summary>
/// A Glaser check (EN ISO 13788 § 6, one design condition): the layers and interfaces from inside to outside, the conditions and their
/// pressures p_i, p_e (Pa), the condensation planes, the total rate of condensate (kg/(m²·s)), and the inner surface's f_Rsi against
/// f_Rsi,min (mould at φsi 0.8, § 5); what is missing (a layer without λ or μ) leaves the pressures out.
/// </summary>
public sealed record CondensationResult(string Id, string Case, CondensationConditions Conditions, bool ConditionsOwn, string ConditionsFrom,
    IReadOnlyList<GlaserLayer> Layers, IReadOnlyList<GlaserInterface> Interfaces, double PI, double PE, double RTotal,
    IReadOnlyList<string> Missing, bool Indicative, IReadOnlyList<string> Notes, double? FRsi, double? FRsiMin, double? ThetaSiMin, bool SurfaceCondensation)
{
    public bool Complete => Missing.Count == 0;
    /// <summary>The total rate of condensate (kg/(m²·s)) over every plane; 0 without condensation.</summary>
    public double Rate => Interfaces.Sum(i => i.Rate is > 0 ? i.Rate.Value : 0);
    public bool Condenses => Interfaces.Any(i => i.Condenses);
    public bool MouldRisk => FRsi is { } f && FRsiMin is { } m && f < m;

    public JsonObject ToJson()
    {
        static JsonNode? R(double? v, int d) => v is { } x ? Math.Round(x, d) : null;
        return new()
        {
            ["id"] = Id, ["case"] = Case, ["conditions"] = Conditions.ToJson(), ["conditionsOwn"] = ConditionsOwn, ["conditionsFrom"] = ConditionsFrom,
            ["layers"] = new JsonArray([.. Layers.Select(l => (JsonNode)new JsonObject
            {
                ["index"] = l.Index, ["name"] = l.Name, ["thickness"] = l.Thickness, ["r"] = Math.Round(l.R, 4), ["mu"] = l.Mu,
                ["muSource"] = l.MuSource, ["muAs"] = l.MuAs, ["sd"] = R(l.Sd, 5),
            })]),
            ["interfaces"] = new JsonArray([.. Interfaces.Select(i => (JsonNode)new JsonObject
            {
                ["position"] = i.Position, ["inside"] = i.Inside, ["outside"] = i.Outside, ["s"] = Math.Round(i.S, 5), ["theta"] = Math.Round(i.Theta, 2),
                ["pSat"] = Math.Round(i.PSat, 1), ["p"] = R(i.P, 1), ["condenses"] = i.Condenses, ["rate"] = i.Rate is > 0 ? i.Rate.Value : null,
            })]),
            ["pI"] = Math.Round(PI, 1), ["pE"] = Math.Round(PE, 1), ["rTotal"] = Math.Round(RTotal, 4),
            ["complete"] = Complete, ["missing"] = new JsonArray([.. Missing.Select(x => (JsonNode)x)]),
            ["condenses"] = Condenses, ["rate"] = Rate, ["perHour"] = Math.Round(Rate * 3.6e6, 3), ["perDay"] = Math.Round(Rate * 8.64e7, 2),
            ["fRsi"] = R(FRsi, 3), ["fRsiMin"] = R(FRsiMin, 3), ["thetaSiMin"] = R(ThetaSiMin, 2), ["mouldRisk"] = MouldRisk,
            ["surfaceCondensation"] = SurfaceCondensation, ["indicative"] = Indicative, ["notes"] = new JsonArray([.. Notes.Select(x => (JsonNode)x)]),
        };
    }
}

/// <summary>
/// Interstitial condensation by the Glaser method (EN ISO 13788 § 6; issue #262, stage 1), one design condition: the temperature through
/// the layers from <see cref="Thermal.Of"/>'s resistances, each interface's p_sat (Annex E), and the vapour pressure as the tightest line
/// from p_i to p_e under the p_sat of every interface (the lower convex hull over s′ = Σ sd); where that line bends, vapour condenses at the
/// rate g_c = δ0 (slope out − slope in). The inner surface's f_Rsi against f_Rsi,min for mould (φsi = 0.8) follows § 5. Worked out on every
/// ask, never stored. μ is the material's own (the larger of IFC's two when they differ), else Lapin's indicative μ by name.
/// </summary>
public static class Condensation
{
    public const string Key = "condensation";

    /// <summary>The water vapour permeability of air EN ISO 13788 takes, δ0 (kg/(m·s·Pa)).</summary>
    public const double Delta0 = 2e-10;

    /// <summary>Lapin's design condition, indicative: a winter inside 20 °C at 50 %, outside −10 °C at 80 %; the surface check's Rsi 0.25.</summary>
    public static readonly CondensationConditions Default = new(20, 50, -10, 80, 0.25);

    /// <summary>p_sat (Pa) at θ (°C), EN ISO 13788 Annex E: over water from 0 °C, over ice below.</summary>
    public static double SaturationPressure(double theta) => theta >= 0
        ? 610.5 * Math.Exp(17.269 * theta / (237.3 + theta))
        : 610.5 * Math.Exp(21.875 * theta / (265.5 + theta));

    /// <summary>The temperature (°C) whose p_sat is p (Pa), the inverse of <see cref="SaturationPressure"/>.</summary>
    public static double DewPoint(double p)
    {
        var x = Math.Log(p / 610.5);
        return p >= 610.5 ? 237.3 * x / (17.269 - x) : 265.5 * x / (21.875 - x);
    }

    /// <summary>Lapin's indicative μ (dry cup, after EN ISO 10456's tabulated values; not normative) by a material's name, the first that matches.</summary>
    static readonly (Regex Name, double Mu, string As)[] Table =
    [
        (R(@"gypsum ?(plaster)?board|plasterboard|drywall|rigips|gips ?carton|placa de gips"), 10, "gypsum board"),
        (R(@"gypsum plaster|tencuiala (de )?gips|ipsos"), 10, "gypsum plaster"),
        (R(@"reinforced concrete|beton armat|\bc\d\d/\d\d"), 130, "reinforced concrete"),
        (R(@"aerated|\baac\b|\bbca\b|ytong|gasbeton|celular"), 10, "autoclaved aerated concrete"),
        (R(@"screed|\bsapa\b"), 50, "cement screed"),
        (R(@"concrete|beton"), 100, "concrete"),
        (R(@"hollow brick|perforated brick|caramida cu goluri|\bgvp\b"), 10, "hollow brick masonry"),
        (R(@"ceramic block|bloc(uri)? ceramic|porotherm|thermoblock"), 10, "ceramic block masonry"),
        (R(@"brick|caramid|clinker"), 10, "solid brick masonry"),
        (R(@"\bxps\b|extruded|extrudat"), 150, "extruded polystyrene (XPS)"),
        (R(@"graphite|grafit|\beps ?(gri|grey|gray)"), 60, "graphite EPS"),
        (R(@"\beps\b|polystyren|polistiren"), 60, "expanded polystyrene (EPS)"),
        (R(@"\bpir\b|\bpur\b|polyurethane|poliuretan"), 60, "PIR / PUR board"),
        (R(@"mineral wool|rock ?wool|stone ?wool|glass ?wool|\bwool\b|vata"), 1, "mineral wool"),
        (R(@"wood fibre|wood fiber|fibra lemnoasa"), 5, "wood fibre board"),
        (R(@"\bosb\b"), 50, "OSB"),
        (R(@"plywood|placaj"), 200, "plywood"),
        (R(@"\bclt\b|glulam|timber|softwood|lumber|\bwood\b|\blemn\b|rasinoase"), 50, "softwood timber"),
        (R(@"\boak\b|stejar|hardwood|parquet|parchet"), 200, "hardwood"),
        (R(@"laminate|laminat"), 50, "laminate flooring"),
        (R(@"ceramic tile|floor tile|\btiles?\b|gresie|faianta"), 200, "ceramic tiles"),
        (R(@"carpet|mocheta"), 5, "carpet"),
        (R(@"render|tencuiala|plaster|mortar"), 10, "lime-cement plaster"),
        (R(@"vapou?r|foil|folie|polyethylene|polietilena"), 100000, "polyethylene foil"),
        (R(@"bitum|waterproof|hidroizola|membrane|membrana"), 50000, "bitumen"),
        (R(@"glass|sticla|\bgeam\b"), 1e6, "glass (vapour-tight)"),
        (R(@"alumin|stainless|\binox\b|steel|\botel\b"), 1e6, "metal (vapour-tight)"),
    ];

    static Regex R(string p) => new(p, RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Lapin's indicative μ for a material's name, and what it took it for; null when the name says nothing Lapin knows.</summary>
    public static (double Mu, string As)? IndicativeMu(string? name)
    {
        var n = MaterialLook.Fold(name);
        foreach (var (re, mu, what) in Table) if (re.IsMatch(n)) return (mu, what);
        return null;
    }

    // ─── the design condition

    static JsonObject? ProjectConditions(IModelView m) => (Spatial.Project(m)?.Attrs[Thermal.SettingsKey] as JsonObject)?[Key] as JsonObject;

    /// <summary>The project's design condition (its own fields over Lapin's) and whether any field is the project's own.</summary>
    public static (CondensationConditions Conditions, bool Own) ProjectDefault(IModelView m) => Merge(Default, ProjectConditions(m));

    static (CondensationConditions, bool) Merge(CondensationConditions c, JsonObject? o)
    {
        if (o == null) return (c, false);
        double F(string k, double v) => Json.Number(o[k]) is { } x ? x : v;
        var r = new CondensationConditions(F("thetaI", c.ThetaI), F("rhI", c.RhI), F("thetaE", c.ThetaE), F("rhE", c.RhE), F("rsiSurface", c.RsiSurface));
        return (r, o.Count > 0);
    }

    /// <summary>An element's or a type's design condition: its own fields over its type's, over the project's, over Lapin's; and whose it is (element, type, project, lapin).</summary>
    public static (CondensationConditions Conditions, bool Own, string From) ConditionsOf(IModelView m, Entity e)
    {
        var (c, own) = ProjectDefault(m);
        var from = own ? "project" : "lapin";
        var type = m.RelatingOf(e.Id, IfcClass.RelDefinesByType);
        if (type?.Attrs[Key] is JsonObject t && t.Count > 0) { (c, _) = Merge(c, t); own = true; from = "type"; }
        if (e.Attrs[Key] is JsonObject o && o.Count > 0) { (c, _) = Merge(c, o); own = true; from = e.Class.EndsWith("Type", StringComparison.Ordinal) ? "type" : "element"; }
        return (c, own, from);
    }

    /// <summary>Checks a design condition typed as JSON: θ from −60 to 60 °C, φ from 1 to 100 %, Rsi from 0 to 1 m²K/W; the fields given, cleaned; throws on a wrong one.</summary>
    public static JsonObject Validate(JsonObject a)
    {
        var o = new JsonObject();
        foreach (var (k, v) in a)
        {
            if (v is null) continue;
            var x = Json.Number(v) ?? throw new CommandException($"„{k}” is a number.");
            var ok = k switch
            {
                "thetaI" or "thetaE" => x >= -60 && x <= 60,
                "rhI" or "rhE" => x >= 1 && x <= 100,
                "rsiSurface" => x >= 0 && x <= 1,
                _ => throw new CommandException($"„{k}” is not a field of the design condition (thetaI, rhI, thetaE, rhE, rsiSurface)."),
            };
            if (!ok) throw new CommandException(k.StartsWith("theta", StringComparison.Ordinal) ? "A temperature is from −60 to 60 °C."
                : k.StartsWith("rh", StringComparison.Ordinal) ? "A relative humidity is from 1 to 100 %." : "Rsi is a resistance from 0 to 1 m²K/W.");
            o[k] = x;
        }
        return o;
    }

    // ─── the calculation

    /// <summary>The Glaser check of an element or a type; null when it has no layers.</summary>
    public static CondensationResult? Of(IModelView m, Entity e)
    {
        if (Thermal.Of(m, e) is not { } t) return null;
        var (cond, own, from) = ConditionsOf(m, e);
        var useIndicative = Thermal.UsesIndicative(m);
        var flow = Thermal.Cases.First(x => x.Id == t.Case).Flow;
        // The layers run from outside to inside (the first layer is the exterior's), but a floor's from its top, the room's side.
        var order = flow == "downward" ? t.Layers.ToList() : t.Layers.Reverse().ToList();
        var missing = new List<string>();
        var notes = new List<string>();
        var indicative = t.Indicative || !own;
        var layers = new List<GlaserLayer>();
        foreach (var l in order)
        {
            if (l.R == null) missing.Add($"{l.Name} (λ)");
            double? mu = null; string source = "none"; string? muAs = null;
            if (l.Mu is { Count: > 0 } ownMu) { mu = ownMu.Max(); source = "material"; }
            else if (l.Source == "air") { mu = 1; source = "air"; muAs = "air"; }
            else if (useIndicative && (IndicativeMu(l.Material) ?? IndicativeMu(l.Name)) is { } ind) { mu = ind.Mu; source = "indicative"; muAs = ind.As; indicative = true; }
            else if (l.Thickness <= 1e-9) { mu = 0; source = "skipped"; }
            else missing.Add($"{l.Name} (μ)");
            layers.Add(new GlaserLayer(l.Index, l.Name, l.Thickness, l.R ?? 0, mu, source, muAs, mu is { } x ? x * l.Thickness : null));
        }
        if (t.Bridged) notes.Add("Studs are left out: the check runs through the layers between them, as EN ISO 13788 takes an element one-dimensional.");
        if (t.Case is "wallGround" or "floorGround") notes.Add("EN ISO 13788's Glaser method does not cover elements against the ground; the result is for reading only.");

        // Temperatures through the series resistances (the studs aside): θ falls with the share of R passed.
        var rTotal = t.Rsi + layers.Sum(l => l.R) + t.Rse;
        var dT = cond.ThetaI - cond.ThetaE;
        var thetas = new List<double>();
        var passed = t.Rsi;
        thetas.Add(cond.ThetaI - dT * passed / rTotal);
        foreach (var l in layers) { passed += l.R; thetas.Add(cond.ThetaI - dT * passed / rTotal); }
        var s = new List<double> { 0 };
        foreach (var l in layers) s.Add(s[^1] + (l.Sd ?? 0));
        var pSat = thetas.Select(SaturationPressure).ToList();
        var pI = cond.RhI / 100 * SaturationPressure(cond.ThetaI);
        var pE = cond.RhE / 100 * SaturationPressure(cond.ThetaE);

        // The inner surface (§ 5): f_Rsi with the surface check's Rsi, against mould's f_Rsi,min (φsi = 0.8).
        double? fRsi = null, fMin = null, thetaMin = null;
        var surface = false;
        if (missing.All(x => !x.EndsWith("(λ)", StringComparison.Ordinal)) && dT > 0)
        {
            var rt = rTotal - t.Rsi + cond.RsiSurface;
            fRsi = rt > 0 ? (rt - cond.RsiSurface) / rt : null;
            thetaMin = DewPoint(pI / 0.8);
            fMin = (thetaMin - cond.ThetaE) / dT;
            surface = pI > pSat[0];
        }

        var n = layers.Count;
        var rates = new double?[n + 1];
        var pressures = new double?[n + 1];
        if (missing.Count == 0)
        {
            var total = s[^1];
            if (total <= 0) notes.Add("No layer resists vapour: the check needs μ and thickness.");
            else
            {
                // The tightest line from p_i to p_e under every interface's p_sat: the lower convex hull of the points (s′, p_sat).
                var pts = new List<(double S, double P, int K)> { (0, Math.Min(pI, pSat[0]), 0) };
                for (var k = 1; k < n; k++) pts.Add((s[k], pSat[k], k));
                pts.Add((total, Math.Min(pE, pSat[n]), n));
                var hull = new List<(double S, double P, int K)>();
                foreach (var p in pts)
                {
                    while (hull.Count >= 2 && Cross(hull[^2], hull[^1], p) <= 0) hull.RemoveAt(hull.Count - 1);
                    hull.Add(p);
                }
                for (var k = 0; k <= n; k++) pressures[k] = Along(hull, s[k]);
                for (var h = 1; h < hull.Count - 1; h++)
                {
                    var (a, b, c) = (hull[h - 1], hull[h], hull[h + 1]);
                    if (b.S - a.S < 1e-12 || c.S - b.S < 1e-12) continue;
                    var g = Delta0 * ((c.P - b.P) / (c.S - b.S) - (b.P - a.P) / (b.S - a.S));
                    if (g > 1e-15) rates[b.K] = g;
                }
            }
        }
        var interfaces = Enumerable.Range(0, n + 1).Select(k => new GlaserInterface(k, k == 0 ? -1 : layers[k - 1].Index, k == n ? -1 : layers[k].Index,
            s[k], thetas[k], pSat[k], pressures[k], rates[k])).ToList();
        return new CondensationResult(e.Id, t.Case, cond, own, from, layers, interfaces, pI, pE, rTotal, missing, indicative, notes, fRsi, fMin, thetaMin, surface);
    }

    static double Cross((double S, double P, int K) o, (double S, double P, int K) a, (double S, double P, int K) b) =>
        (a.S - o.S) * (b.P - o.P) - (a.P - o.P) * (b.S - o.S);

    /// <summary>The hull's pressure at s′ (Pa), linear between its points.</summary>
    static double Along(List<(double S, double P, int K)> hull, double s)
    {
        for (var i = 1; i < hull.Count; i++)
            if (s <= hull[i].S + 1e-12)
            {
                var (a, b) = (hull[i - 1], hull[i]);
                return b.S - a.S < 1e-12 ? b.P : a.P + (b.P - a.P) * (s - a.S) / (b.S - a.S);
            }
        return hull[^1].P;
    }

    // ─── registration

    public static void Register(IModuleRegistry r)
    {
        // The Glaser check of an element or a type (issue #262): layers and interfaces from inside to outside, θ, p_sat, p, the planes, f_Rsi.
        r.Query("thermal.condensation", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which element?");
            return Of(q.Model, e)?.ToJson();
        });

        // Stage 2 monthly Glaser balance (EN ISO 13788, issue #262): evaluates a 12-month climate sequence,
        // tracking cumulative condensate (g/m²) across winter accumulation and summer drying months.
        r.Query("thermal.condensationMonthly", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which element?");
            if (Thermal.Of(q.Model, e) == null) throw new CommandException($"„{e.Name}” has no layers to work out.");
            var months = a["months"] as JsonArray;
            if (months == null || months.Count == 0)
                throw new CommandException("thermal.condensationMonthly needs months: [{thetaI, rhI, thetaE, rhE, days?}, ...].");

            var results = new JsonArray();
            var accumulatedG = 0.0;
            var maxAccumulatedG = 0.0;
            for (var i = 0; i < months.Count; i++)
            {
                if (months[i] is not JsonObject mObj) continue;
                var ti = Json.Number(mObj["thetaI"]) ?? 20.0;
                var rhi = Json.Number(mObj["rhI"]) ?? 50.0;
                var te = Json.Number(mObj["thetaE"]) ?? 0.0;
                var rhe = Json.Number(mObj["rhE"]) ?? 80.0;
                var days = Json.Number(mObj["days"]) ?? 30.0;

                // Evaluate single-month condensation rate using cloned entity with temporary conditions.
                var attrs = e.CloneAttrs();
                attrs[Key] = new JsonObject { ["thetaI"] = ti, ["rhI"] = rhi, ["thetaE"] = te, ["rhE"] = rhe, ["rsiSurface"] = 0.25 };
                var probe = e.With(attrs: attrs);
                var res = Of(q.Model, probe);
                var rateKgPerS = res?.Rate ?? 0.0;
                var monthG = rateKgPerS * days * 86400.0 * 1000.0; // kg/(m²·s) -> g/m²
                // If no condensation this month and previous condensate exists, allow drying proportional to vapour pressure deficit.
                if (monthG <= 0 && accumulatedG > 0 && res != null)
                {
                    var dryPotentialG = Math.Max(0, (res.PI - res.PE) * 1e-4 * days);
                    accumulatedG = Math.Max(0, accumulatedG - dryPotentialG);
                }
                else
                {
                    accumulatedG += monthG;
                }
                if (accumulatedG > maxAccumulatedG) maxAccumulatedG = accumulatedG;
                results.Add((JsonNode)new JsonObject
                {
                    ["month"] = i + 1,
                    ["condenses"] = res?.Condenses ?? false,
                    ["monthGramsPerM2"] = Math.Round(monthG, 2),
                    ["accumulatedGramsPerM2"] = Math.Round(accumulatedG, 2),
                    ["mouldRisk"] = res?.MouldRisk ?? false,
                });
            }
            return new JsonObject
            {
                ["id"] = e.Id,
                ["months"] = results,
                ["maxAccumulatedGramsPerM2"] = Math.Round(maxAccumulatedG, 2),
                ["driesCompletely"] = accumulatedG < 1e-3,
            };
        });

        // {ids, conditions: {thetaI?, rhI?, thetaE?, rhE?, rsiSurface?} | null}: an element's or a type's own design condition (null: the project's).
        r.Command("thermal.setCondensation", "Condensation conditions", (ctx, a) =>
        {
            var ids = a["ids"] is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().Distinct().ToList() : (string?)a["id"] is { } one ? [one] : [];
            if (ids.Count == 0) throw new CommandException("Which elements?");
            var c = a["conditions"] is JsonObject o ? Validate(o) : a["conditions"] is null ? null : throw new CommandException("The conditions are {thetaI, rhI, thetaE, rhE, rsiSurface}.");
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) ?? throw new CommandException("No such element.");
                if (Thermal.Of(ctx.Model, e) == null) throw new CommandException($"„{e.Name}” has no layers to work out.");
                var attrs = e.CloneAttrs();
                if (c is { Count: > 0 }) attrs[Key] = c.DeepClone(); else attrs.Remove(Key);
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

    }
}
