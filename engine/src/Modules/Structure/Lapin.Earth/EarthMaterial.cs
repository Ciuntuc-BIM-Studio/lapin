using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;

namespace Lapin.Earth;

/// <summary>A technique of earth building and what public research gives for it (docs/plan-earth-buildings.md §1b), indicative.</summary>
public sealed record EarthTechnique(string Key, string Label, bool Structural, double? Fc, string? FcSource, double? Density, string DensitySource);

/// <summary>
/// An earth material's values (MPa, kg/m³), each with where it was read: the technique, fc (compressive strength), ft (flexural
/// tension; 0 none), c and μ (cohesion and friction on the beds or lifts), E, the density, and what the user records of it.
/// </summary>
public sealed record EarthValues(EarthTechnique Technique, double? Fc, string FcSource, double Ft, double C, double Mu, double? E, string ESource,
    double Density, string DensitySource, string? Stabiliser, double? StabiliserPercent, string? StrengthClass, string? ApplicationClass, bool Tested, string? Moisture)
{
    public bool Structural => Technique.Structural && Fc is > 0;
}

/// <summary>
/// The earth material (docs/plan-earth-buildings.md S1): recognised by its name or category (rammed earth, pisé, Stampflehm,
/// adobe, mud brick, Lehmstein, cob, bauge, CSEB, CEB, BTC, tapial, taipa, chirpici, pământ bătut, vălătuci, light earth) or by
/// carrying Lapin's own set <c>Lapin_Earth</c> (never „Pset_”: it is not IFC's). Its values come from that set first, the standard
/// sets next (Pset_MaterialMechanical.YoungModulus, Pset_MaterialCommon.MassDensity), and only then from the technique's
/// indicative values, each said with its public source. Experimental and indicative.
/// </summary>
public static partial class EarthMaterial
{
    public const string Set = "Lapin_Earth";
    public const string Kind = "earth";

    /// <summary>
    /// The colour an earth material is drawn in while the user has given it none of its own (only the plain grey placeholder): a
    /// warm ochre, a rammed earth wall's; its look stays rough as an earth's (<see cref="MaterialLook"/>). Read, never written.
    /// </summary>
    public const string Colour = "#b3875c";

    /// <summary>What every earth table, report and the guide carry (the user's decision of 06.12.2026).</summary>
    public const string Notice = "Experimental. Indicative values and public methods; not a substitute for a design by a qualified engineer; Ciuntuc BIM Studio accepts no responsibility for the results.";

    const string Bui = "Bui & Morel 2014 (PMC5455227): unstabilised rammed earth 0.9–1.35 MPa; the low end taken";
    public static readonly IReadOnlyList<EarthTechnique> Techniques =
    [
        new("rammedEarth", "Rammed earth", true, 0.9, Bui, 1900, "Gerard et al. 2015: dry densities 1732–2020 kg/m³; a middle value"),
        new("adobe", "Adobe", true, 0.77, "Varum et al.: adobe wallets 0.77–1.57 MPa; the low end taken", 1800, "Lapin's round value, no public source read: enter your own"),
        new("cob", "Cob", true, 1.45, "Plymouth theses (unverified): about 1.45–1.6 MPa; the low end taken", 1676, "Plymouth theses (unverified): about 1676 kg/m³"),
        new("cseb", "Compressed earth blocks (CSEB)", true, 1.5, "Auroville Earth Institute (unverified): wet 1.5–4 MPa; the low end taken", 1900, "Lapin's round value, no public source read: enter your own"),
        new("lightEarth", "Light earth", false, null, null, 1000, "Lapin's round value, no public source read: enter your own"),
        new("wattleDaub", "Wattle and daub", false, null, null, 1500, "Lapin's round value, no public source read: enter your own"),
        new("earthPlaster", "Earth plaster", false, null, null, 1600, "Lapin's round value, no public source read: enter your own"),
    ];

    public static EarthTechnique? Technique(string? key) => Techniques.FirstOrDefault(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase));

    public static readonly string[] Stabilisers = ["none", "cement", "lime", "other"];
    public static readonly string[] MoistureStates = ["dry", "ambient", "wet"];

    [GeneratedRegex(@"rammed\s*earth|\bpis[eé]\b|stampflehm|pământ\s*bătut|pamant\s*batut|\btapial\b|\btaipa\b")] private static partial Regex Rammed();
    [GeneratedRegex(@"\badobe\b|mud\s*-?\s*bricks?|lehmstein|lehmziegel|chirpici|\bvălătuc|\bvalatuc")] private static partial Regex Adobe();
    [GeneratedRegex(@"\bcob\b|\bbauge\b")] private static partial Regex Cob();
    [GeneratedRegex(@"\bcseb\b|\bceb\b|\bbtc\b|compressed\s+(stabili[sz]ed\s+)?earth|earth\s+blocks?")] private static partial Regex Cseb();
    [GeneratedRegex(@"light\s*earth|leichtlehm")] private static partial Regex Light();
    [GeneratedRegex(@"wattle")] private static partial Regex Wattle();
    [GeneratedRegex(@"earth\s*plaster|clay\s*plaster|lehmputz|tencuial[ăa]\s*de\s*p[ăa]m[âa]nt")] private static partial Regex Plaster();

    /// <summary>The technique a material's name and category say (lower case), or null when they say none.</summary>
    public static string? TechniqueOf(string lower) =>
        Light().IsMatch(lower) ? "lightEarth" : Plaster().IsMatch(lower) ? "earthPlaster" : Wattle().IsMatch(lower) ? "wattleDaub"
        : Rammed().IsMatch(lower) ? "rammedEarth" : Cseb().IsMatch(lower) ? "cseb" : Adobe().IsMatch(lower) ? "adobe" : Cob().IsMatch(lower) ? "cob" : null;

    static double? Number(MaterialParam? p)
    {
        if (p == null) return null;
        var v = Json.Number(p.Value) ?? (p.Value is JsonValue jv && jv.TryGetValue<string>(out var t)
            && double.TryParse(t.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null);
        return v is { } x && double.IsFinite(x) ? x : null;
    }

    static string? Text(MaterialParam? p) => p?.Value is JsonValue jv && jv.TryGetValue<string>(out var t) && t.Trim().Length > 0 ? t.Trim() : null;

    /// <summary>Whether the material is earth: its own set, or its name or category.</summary>
    public static bool Is(Entity material, MaterialFieldSet fields, string lower) =>
        fields.Params.Any(p => p.Pset == Set) || TechniqueOf(lower) != null;

    /// <summary>The material's earth values, null when it is not earth. <paramref name="ke"/>: the project's K_E for an E it does not give.</summary>
    public static EarthValues? Of(Entity material, MaterialFieldSet fields, string lower, double ke)
    {
        if (!Is(material, fields, lower)) return null;
        MaterialParam? P(string k) => fields.Params.FirstOrDefault(p => p.Pset == Set && string.Equals(p.Name, k, StringComparison.OrdinalIgnoreCase));
        string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        var name = material.Name;
        var tech = Technique(Text(P("Technique"))) ?? Technique(TechniqueOf(lower)) ?? Techniques[0];
        var fcOwn = Number(P("fc")) is { } f && f is > 0 and <= 50 ? f : (double?)null;
        var fc = fcOwn ?? tech.Fc;
        var fcSource = fcOwn != null ? $"project: material „{name}”, {Set}.fc = {F(fcOwn.Value)} MPa"
            : tech.Fc is { } tf ? $"indicative ({tech.Label}): fc = {F(tf)} MPa, {tech.FcSource}" : $"{tech.Label}: not load-bearing, no fc";
        var eOwn = Number(P("E")) is { } eo && eo is > 1 and < 100000 ? eo
            : fields.Param("Pset_MaterialMechanical.YoungModulus") is { } ym && Number(ym) is { } yv && yv is > 1e6 and < 1e11 ? yv / 1e6 : (double?)null;
        double? e = eOwn ?? (fc is { } fv ? ke * fv : null);
        var eSource = eOwn != null ? $"project: material „{name}”, E = {F(eOwn.Value)} MPa"
            : fc is { } fv2 ? $"indicative: E = K_E · fc = {F(ke)} · {F(fv2)} = {F(ke * fv2)} MPa (K_E from public research's E/fc of rammed earth, Bui & Morel 2014: E 98–263 MPa for 0.9–1.35 MPa; earth.setProject KE)" : "no E";
        var rhoOwn = Number(P("Density")) is { } ro && ro is > 100 and < 3000 ? ro : MaterialMeasure.DensityOf(material) is { } md && md is > 100 and < 3000 ? md : (double?)null;
        return new EarthValues(tech, fc, fcSource,
            Number(P("ft")) is { } ft && ft is > 0 and < 10 ? ft : 0,
            Number(P("c")) is { } c && c is >= 0 and < 5 ? c : 0,
            Number(P("mu")) is { } mu && mu is >= 0 and <= 1.5 ? mu : 0,
            e, eSource, rhoOwn ?? tech.Density!.Value,
            rhoOwn != null ? $"project: material „{name}”, ρ = {F(rhoOwn.Value)} kg/m³" : $"indicative ({tech.Label}): ρ = {F(tech.Density!.Value)} kg/m³, {tech.DensitySource}",
            Text(P("Stabiliser")), Number(P("StabiliserPercent")), Text(P("StrengthClass")), Text(P("ApplicationClass")),
            P("Tested")?.Value is JsonValue tv && tv.TryGetValue<bool>(out var tb) && tb, Text(P("MoistureState")));
    }

    /// <summary>The kind the earth module adds to the analysis' materials: its walls masonry-like, E from fc when it gives none.</summary>
    public sealed class MaterialKind : IMaterialKind
    {
        public string Kind => EarthMaterial.Kind;
        public bool BearingWalls => true;

        /// <summary>An earth material's ochre, while it has no colour of its own (<see cref="Colour"/>).</summary>
        public string? DefaultColour(Entity material, MaterialFieldSet fields, string lower) => Is(material, fields, lower) ? Colour : null;

        public string ShellNote(string walls) =>
            $"Earth walls as shells ({walls}): linear elastic, isotropic, E from the material or K_E · fc (indicative), ν = 0.22 (Bui & Morel 2014, indicative); the material carries no tension, which the elastic shells do not model: the earth checks take it (experimental). Earth's low E makes the walls soft: stiffer slabs on them draw more of the load.";

        public StructuralMaterial? Read(IModelView m, Entity material, MaterialFieldSet fields, string lower)
        {
            if (Of(material, fields, lower, EarthSettings.Of(m).KE) is not { } v) return null;
            return new StructuralMaterial(material.Id, material.Name, Kind,
                v.E is { } e ? new MaterialValue(e * 1e6, v.ESource) : null,
                new MaterialValue(0.22, "Bui & Morel 2014: ν = 0.22 for rammed earth (indicative)"), null,
                v.Fc is { } fc ? new MaterialValue(fc * 1e6, v.FcSource) : null,
                new MaterialValue(v.Density, v.DensitySource), $"{v.Technique.Label}{(v.Fc is { } f ? $", fc = {f.ToString("0.##", CultureInfo.InvariantCulture)} MPa" : "")}",
                "experimental, indicative", [Notice]);
        }
    }

    /// <summary>
    /// earth.setMaterial {id, technique?, fc?, ft?, c?, mu?, E?, density?, stabiliser?, stabiliserPercent?, strengthClass?,
    /// applicationClass?, tested?, moisture?}: the material's Lapin_Earth values (MPa, kg/m³), each key given replacing its value,
    /// null taking it off; its other parameters stay. One undo step.
    /// </summary>
    public static void Write(ICommandContext ctx, JsonObject a)
    {
        var mat = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Material } x ? x : throw new CommandException("Say the material (id).");
        var fields = new (string Arg, string Name, string Kind, double Lo, double Hi, string[]? Choices)[]
        {
            ("technique", "Technique", "text", 0, 0, Techniques.Select(t => t.Key).ToArray()),
            ("fc", "fc", "number", 0.05, 50, null), ("ft", "ft", "number", 0, 10, null), ("c", "c", "number", 0, 5, null), ("mu", "mu", "number", 0, 1.5, null),
            ("E", "E", "number", 5, 100000, null), ("density", "Density", "number", 100, 3000, null),
            ("stabiliser", "Stabiliser", "text", 0, 0, Stabilisers), ("stabiliserPercent", "StabiliserPercent", "number", 0, 50, null),
            ("strengthClass", "StrengthClass", "text", 0, 0, null), ("applicationClass", "ApplicationClass", "text", 0, 0, null),
            ("tested", "Tested", "bool", 0, 0, null), ("moisture", "MoistureState", "text", 0, 0, null),
        };
        var given = fields.Where(f => a.ContainsKey(f.Arg)).ToList();
        if (given.Count == 0) throw new CommandException("Say a value: " + string.Join(", ", fields.Select(f => f.Arg)) + ".");
        var attrs = mat.CloneAttrs();
        var list = attrs["params"] is JsonArray had ? (JsonArray)had.DeepClone() : new JsonArray();
        foreach (var f in given)
        {
            var v = a[f.Arg];
            for (var i = list.Count - 1; i >= 0; i--)
                if (list[i] is JsonObject p && (string?)p["pset"] == Set && string.Equals((string?)p["name"], f.Name, StringComparison.OrdinalIgnoreCase)) list.RemoveAt(i);
            if (v is null) continue;
            JsonNode value;
            switch (f.Kind)
            {
                case "number":
                    if (Json.Number(v) is not { } n || !double.IsFinite(n) || n < f.Lo || n > f.Hi)
                        throw new CommandException($"{f.Name} is a number from {f.Lo.ToString(CultureInfo.InvariantCulture)} to {f.Hi.ToString(CultureInfo.InvariantCulture)}.");
                    value = n; break;
                case "bool":
                    value = v is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException($"{f.Name} is true or false."); break;
                default:
                {
                    var s = v.ToString().Trim();
                    if (s.Length == 0 || s.Length > 80) throw new CommandException($"{f.Name} is a short text.");
                    if (f.Choices != null && !f.Choices.Contains(s)) throw new CommandException($"{f.Name} is one of {string.Join(", ", f.Choices)}.");
                    if (f.Arg == "moisture" && !MoistureStates.Contains(s) && !(double.TryParse(s.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var rh) && rh is >= 0 and <= 100))
                        throw new CommandException("The moisture state is dry, ambient, wet or a relative humidity (0 to 100 %).");
                    value = s; break;
                }
            }
            list.Add((JsonNode)new JsonObject { ["name"] = f.Name, ["kind"] = f.Kind, ["value"] = value, ["pset"] = Set });
        }
        if (list.Count > 0) attrs["params"] = list; else attrs.Remove("params");
        ctx.Replace(mat.With(attrs: attrs));
    }

    /// <summary>The techniques for the interface: each with its indicative values and their sources.</summary>
    public static JsonArray TechniquesJson() => new(Techniques.Select(t => (JsonNode)new JsonObject
    {
        ["key"] = t.Key, ["label"] = t.Label, ["structural"] = t.Structural, ["fc"] = t.Fc, ["fcSource"] = t.FcSource, ["density"] = t.Density, ["densitySource"] = t.DensitySource,
    }).ToArray());

    /// <summary>The project's earth materials with their values, for the interface.</summary>
    public static JsonArray MaterialsJson(IModelView m)
    {
        var ke = EarthSettings.Of(m).KE;
        var o = new JsonArray();
        foreach (var mat in m.OfClass(IfcClass.Material).OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var fields = MaterialFields.Of(mat);
            if (Of(mat, fields, $"{mat.Name} {fields.Category} {mat.Str("ifcCategory")}".ToLowerInvariant(), ke) is not { } v) continue;
            o.Add((JsonNode)new JsonObject
            {
                ["id"] = mat.Id, ["name"] = mat.Name, ["technique"] = v.Technique.Key, ["structural"] = v.Structural,
                ["fc"] = v.Fc, ["fcSource"] = v.FcSource, ["ft"] = v.Ft, ["c"] = v.C, ["mu"] = v.Mu, ["E"] = v.E is { } e ? Math.Round(e, 3) : null, ["eSource"] = v.ESource,
                ["density"] = v.Density, ["densitySource"] = v.DensitySource, ["stabiliser"] = v.Stabiliser, ["stabiliserPercent"] = v.StabiliserPercent,
                ["strengthClass"] = v.StrengthClass, ["applicationClass"] = v.ApplicationClass, ["tested"] = v.Tested, ["moisture"] = v.Moisture,
                ["own"] = fields.Params.Any(p => p.Pset == Set),
            });
        }
        return o;
    }
}
