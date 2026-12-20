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

/// <summary>One layer as the Glaser check reads it, from inside to outside: its thermal layer's index, its R (m²K/W), its μ and where μ came from (declared, material, indicative, air, none), its sd = μ·d (m), or the sd declared for the layer (μ then sd/d, none for a membrane of no thickness).</summary>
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

/// <summary>One month of the monthly method: its condition and days, the net rate (kg/(m²·s), negative: drying), the change over the month (kg/m², a dry interface's evaporation stopping at 0), the condensate at the month's end (kg/m², in all and per interface), and the inner surface's mould check.</summary>
public sealed record MonthRow(int Month, CondensationConditions Conditions, double Days, double Rate, double Change, double Amount, IReadOnlyList<double> PerInterface,
    bool MouldRisk, double? FRsi, double? FRsiMin);

/// <summary>
/// The monthly method's result (EN ISO 13788 § 6, issue #262 stage 2): the month the cycle starts in (the first in which vapour condenses; null:
/// none does), the twelve months from January, the most condensate (kg/m²) and its month, and whether it all dries out within the year.
/// </summary>
public sealed record MonthlyResult(string Id, int? StartMonth, IReadOnlyList<MonthRow> Months, double MaxAmount, int? MaxMonth, bool DriesOut,
    bool Condenses, IReadOnlyList<string> Missing, bool Indicative)
{
    public JsonObject ToJson() => new()
    {
        ["id"] = Id, ["startMonth"] = StartMonth, ["condenses"] = Condenses, ["driesOut"] = DriesOut,
        ["maxAmount"] = Math.Round(MaxAmount * 1000, 2), ["maxMonth"] = MaxMonth,
        ["complete"] = Missing.Count == 0, ["missing"] = new JsonArray([.. Missing.Select(x => (JsonNode)x)]), ["indicative"] = Indicative,
        ["months"] = new JsonArray([.. Months.Select(r => (JsonNode)new JsonObject
        {
            ["month"] = r.Month, ["conditions"] = r.Conditions.ToJson(), ["days"] = r.Days,
            ["rate"] = r.Rate, ["change"] = Math.Round(r.Change * 1000, 2), ["amount"] = Math.Round(r.Amount * 1000, 2),
            ["perInterface"] = new JsonArray([.. r.PerInterface.Select(x => (JsonNode)Math.Round(x * 1000, 2))]),
            ["mouldRisk"] = r.MouldRisk, ["fRsi"] = r.FRsi is { } f ? Math.Round(f, 3) : null, ["fRsiMin"] = r.FRsiMin is { } g ? Math.Round(g, 3) : null,
        })]),
    };
}

/// <summary>
/// Interstitial condensation by the Glaser method (EN ISO 13788 § 6; issue #262, stage 1), one design condition: the temperature through
/// the layers from <see cref="Thermal.Of"/>'s resistances, each interface's p_sat (Annex E), and the vapour pressure as the tightest line
/// from p_i to p_e under the p_sat of every interface (the lower convex hull over s′ = Σ sd); where that line bends, vapour condenses at the
/// rate g_c = δ0 (slope out − slope in). The inner surface's f_Rsi against f_Rsi,min for mould (φsi = 0.8) follows § 5. Worked out on every
/// ask, never stored. A layer's declared sd wins; else μ is the material's own (the larger of IFC's two when they differ), else Lapin's indicative μ by name.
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

    /// <summary>The Glaser check of an element or a type; null when it has no layers. <paramref name="given"/>: a condition to take instead of its own (a month's, stage 2).</summary>
    public static CondensationResult? Of(IModelView m, Entity e, CondensationConditions? given = null)
    {
        if (Thermal.Of(m, e) is not { } t) return null;
        var (cond, own, from) = given is { } over ? (over, true, "given") : ConditionsOf(m, e);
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
            // A declared sd (the product's at this thickness, a membrane of none too) wins over μ·d; μ shown as sd/d where there is a thickness.
            if (l.DeclaredSd is { } dsd)
            {
                layers.Add(new GlaserLayer(l.Index, l.Name, l.Thickness, l.R ?? 0, l.Thickness > 1e-9 ? dsd / l.Thickness : null, "declared", null, dsd));
                continue;
            }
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
            if (s[^1] <= 0) notes.Add("No layer resists vapour: the check needs μ and thickness.");
            else
            {
                var (p, g) = Profile(s, pSat, pI, pE, new bool[n + 1]);
                for (var k = 0; k <= n; k++) { pressures[k] = p[k]; if (g[k] > 1e-15) rates[k] = g[k]; }
            }
        }
        var interfaces = Enumerable.Range(0, n + 1).Select(k => new GlaserInterface(k, k == 0 ? -1 : layers[k - 1].Index, k == n ? -1 : layers[k].Index,
            s[k], thetas[k], pSat[k], pressures[k], rates[k])).ToList();
        return new CondensationResult(e.Id, t.Case, cond, own, from, layers, interfaces, pI, pE, rTotal, missing, indicative, notes, fRsi, fMin, thetaMin, surface);
    }

    /// <summary>
    /// The vapour pressure at each interface and the rate of condensate there (kg/(m²·s), negative: evaporating), over s′ (<paramref name="s"/>, 0 the
    /// inner surface) with every interface's p_sat: the tightest line from p_i to p_e under the p_sat of every interface, held at p_sat where
    /// <paramref name="wet"/> says condensate lies (EN ISO 13788 § 6.4: the pressure at a wet interface is its p_sat); between two held points
    /// the lower convex hull of the points (s′, p_sat). The rate at a bend is δ0 (slope out − slope in): the flux in less the flux out.
    /// </summary>
    static (double[] P, double[] G) Profile(IReadOnlyList<double> s, IReadOnlyList<double> pSat, double pI, double pE, bool[] wet)
    {
        var n = s.Count - 1;
        var hull = new List<(double S, double P, int K)>();
        var from = 0;
        var anchor = (S: 0.0, P: Math.Min(pI, pSat[0]), K: 0);
        for (var k = 1; k <= n; k++)
        {
            if (k < n && !wet[k]) continue;
            var to = (S: s[k], P: k == n ? Math.Min(pE, pSat[n]) : pSat[k], K: k);
            var part = new List<(double S, double P, int K)>();
            var pts = new List<(double S, double P, int K)> { anchor };
            for (var j = from + 1; j < k; j++) pts.Add((s[j], pSat[j], j));
            pts.Add(to);
            foreach (var p in pts)
            {
                while (part.Count >= 2 && Cross(part[^2], part[^1], p) <= 0) part.RemoveAt(part.Count - 1);
                part.Add(p);
            }
            hull.AddRange(hull.Count == 0 ? part : part.Skip(1));
            (from, anchor) = (k, to);
        }
        var pressures = new double[n + 1];
        var rates = new double[n + 1];
        for (var k = 0; k <= n; k++) pressures[k] = Along(hull, s[k]);
        for (var h = 1; h < hull.Count - 1; h++)
        {
            var (a, b, c) = (hull[h - 1], hull[h], hull[h + 1]);
            if (b.S - a.S < 1e-12 || c.S - b.S < 1e-12) continue;
            rates[b.K] += Delta0 * ((c.P - b.P) / (c.S - b.S) - (b.P - a.P) / (b.S - a.S));
        }
        return (pressures, rates);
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

    // ─── the monthly method (stage 2)

    /// <summary>The days of each month from January (a common year), the monthly method's default.</summary>
    public static readonly int[] MonthDays = [31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31];

    /// <summary>The key of the project's monthly climate in its thermal settings: <c>{name?, months: 12 × {thetaE, rhE, thetaI?, rhI?, days?}}</c>, the user's own values.</summary>
    public const string ClimateKey = "climate";

    /// <summary>The project's monthly climate (Manage → Thermal settings), as kept: its name and its twelve months from January; null when it has none (Lapin ships none).</summary>
    public static JsonObject? ProjectClimate(IModelView m) =>
        (Spatial.Project(m)?.Attrs[Thermal.SettingsKey] as JsonObject)?[ClimateKey] is JsonObject { } c && c["months"] is JsonArray { Count: 12 } ? c : null;

    /// <summary>
    /// Twelve months typed as JSON, from January, checked and cleaned: each <c>{thetaE, rhE, thetaI?, rhI?, days?}</c> with θ from −60 to 60 °C,
    /// φ from 1 to 100 % and days from 1 to 31; the fields left out stay out. Throws on a wrong one, naming the month.
    /// </summary>
    public static JsonArray ValidateMonths(JsonNode? node)
    {
        if (node is not JsonArray { Count: 12 } arr)
            throw new CommandException("The monthly method needs 12 months from January: [{thetaE, rhE, thetaI?, rhI?, days?}, …].");
        var clean = new JsonArray();
        for (var i = 0; i < 12; i++)
        {
            if (arr[i] is not JsonObject o) throw new CommandException($"Month {i + 1} is not an object.");
            var fields = new JsonObject();
            foreach (var k in new[] { "thetaE", "rhE", "thetaI", "rhI" }) if (o[k] is { } v) fields[k] = v.DeepClone();
            JsonObject c;
            try { c = Validate(fields); }
            catch (CommandException x) { throw new CommandException($"Month {i + 1}: {x.Message}"); }
            if (c["thetaE"] == null || c["rhE"] == null) throw new CommandException($"Month {i + 1} needs thetaE and rhE.");
            if (o["days"] is { } dn)
            {
                if (Json.Number(dn) is not { } days || !(days >= 1 && days <= 31)) throw new CommandException($"Month {i + 1}: days are from 1 to 31.");
                c["days"] = days;
            }
            clean.Add((JsonNode)c);
        }
        return clean;
    }

    /// <summary>
    /// Twelve months' conditions as JSON, from January: <c>{thetaE, rhE, thetaI?, rhI?, days?}</c>, the inside's left out the element's design
    /// condition's, the days a common year's. Without <paramref name="node"/>, the project's monthly climate; throws when it has none.
    /// </summary>
    public static IReadOnlyList<(CondensationConditions Conditions, double Days)> MonthsOf(IModelView m, Entity e, JsonNode? node)
    {
        node ??= ProjectClimate(m)?["months"] ?? throw new CommandException("The project has no monthly climate: type it in Manage → Thermal settings → Monthly climate, or give the months.");
        var arr = ValidateMonths(node);
        var (design, _, _) = ConditionsOf(m, e);
        var months = new List<(CondensationConditions, double)>(12);
        for (var i = 0; i < 12; i++)
        {
            var c = (JsonObject)arr[i]!;
            months.Add((design with
            {
                ThetaE = Json.Number(c["thetaE"])!.Value, RhE = Json.Number(c["rhE"])!.Value,
                ThetaI = Json.Number(c["thetaI"]) ?? design.ThetaI, RhI = Json.Number(c["rhI"]) ?? design.RhI,
            }, Json.Number(c["days"]) ?? MonthDays[i]));
        }
        return months;
    }

    /// <summary>
    /// The monthly method (EN ISO 13788 § 6.3–6.5): from the first month in which vapour condenses with the element dry (the first that
    /// condenses after a month that does not; January when every month does), each month in turn
    /// with its own condition; at an interface where condensate lies the pressure is its p_sat, so it may evaporate there (a negative rate);
    /// the amount at each interface is the last month's plus the rate × the month's seconds, never below 0. Null when the element has no layers,
    /// or its check is not complete (a layer without λ or μ).
    /// </summary>
    public static MonthlyResult? Monthly(IModelView m, Entity e, IReadOnlyList<(CondensationConditions Conditions, double Days)> months)
    {
        var checks = months.Select(x => Of(m, e, x.Conditions)).ToList();
        if (checks.Any(c => c == null)) return null;
        var first = checks[0]!;
        if (!first.Complete || first.Interfaces[^1].S <= 0)
            return new MonthlyResult(e.Id, null, [], 0, null, true, false, first.Missing, first.Indicative);
        var n = first.Interfaces.Count - 1;
        // The cycle starts with the element dry: in the first month (from January) that condenses after one that does not, so a winter
        // running over the new year starts in its autumn; when every month condenses, in January.
        var start = Enumerable.Range(0, 12).FirstOrDefault(i => checks[i]!.Condenses && !checks[(i + 11) % 12]!.Condenses, -1);
        if (start < 0 && checks.All(c => c!.Condenses)) start = 0;
        var rows = new MonthRow[12];
        var amount = new double[n + 1];
        var max = 0.0;
        int? maxMonth = null;
        for (var step = 0; step < 12; step++)
        {
            var i = start < 0 ? step : (start + step) % 12;
            var c = checks[i]!;
            var seconds = months[i].Days * 86400;
            var rates = new double[n + 1];
            if (start >= 0)
            {
                var wet = amount.Select((x, k) => k > 0 && k < n && x > 0).ToArray();
                (_, rates) = Profile(c.Interfaces.Select(x => x.S).ToList(), c.Interfaces.Select(x => x.PSat).ToList(), c.PI, c.PE, wet);
                for (var k = 1; k < n; k++) amount[k] = Math.Max(0, amount[k] + rates[k] * seconds);
            }
            var before = step == 0 ? 0 : rows[(i + 11) % 12].Amount;
            var total = amount.Sum();
            if (total > max + 1e-12) { max = total; maxMonth = i + 1; }
            rows[i] = new MonthRow(i + 1, months[i].Conditions, months[i].Days, rates.Sum(), total - before, total, [.. amount], c.MouldRisk, c.FRsi, c.FRsiMin);
        }
        var dries = amount.All(x => x <= 0);
        return new MonthlyResult(e.Id, start < 0 ? null : start + 1, rows, max, maxMonth, dries, start >= 0, [], checks.Any(c => c!.Indicative));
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

        // The monthly method (EN ISO 13788 § 6, issue #262 stage 2): {id, months?: 12 × {thetaE, rhE, thetaI?, rhI?, days?}} from January,
        // the inside's left out taken from the element's design condition; the condensate accumulated and dried month by month (amounts in g/m²).
        // Without months, the project's monthly climate (Thermal settings); `climate` says which was used ("given" or "project") and its name.
        r.Query("thermal.condensationMonthly", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which element?");
            var given = a["months"] is not null;
            var result = Monthly(q.Model, e, MonthsOf(q.Model, e, a["months"]))?.ToJson();
            if (result != null)
            {
                result["climate"] = given ? "given" : "project";
                if (!given && (string?)ProjectClimate(q.Model)?["name"] is { Length: > 0 } name) result["climateName"] = name;
            }
            return result;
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
