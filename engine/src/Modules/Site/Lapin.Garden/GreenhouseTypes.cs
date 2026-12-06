using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden;

/// <summary>
/// A member's section (docs/plan-garden.md, G2a): a round tube (<see cref="D"/> × <see cref="T"/>, galvanised steel), a rectangular
/// tube (<see cref="B"/> × <see cref="H"/> × <see cref="T"/>) or a timber section (<see cref="B"/> × <see cref="H"/>). B runs along
/// the greenhouse, H across the member in its frame's plane. Its mass a metre is worked out from it (steel 7 850 kg/m³, timber
/// 500 kg/m³: indicative).
/// </summary>
public sealed record Profile(string Shape, double D = 0, double T = 0, double B = 0, double H = 0)
{
    public static readonly string[] Shapes = ["round", "rect", "timber"];
    public const double Steel = 7850, Timber = 500;

    public bool IsRound => Shape == "round";

    /// <summary>The section's depth across the member in its frame's plane (a round tube's diameter).</summary>
    public double Depth => IsRound ? D : H;
    /// <summary>The section's width along the greenhouse.</summary>
    public double Width => IsRound ? D : B;

    /// <summary>kg a metre.</summary>
    public double MassPerMetre => Shape switch
    {
        "round" => Math.PI * (D - T) * T * Steel,
        "rect" => (2 * (B + H) - 4 * T) * T * Steel,
        _ => B * H * Timber,
    };

    /// <summary>How the profile is written in a list: Ø40×1.5, 40×40×2, timber 50×100 (mm).</summary>
    public string Label
    {
        get
        {
            static string Mm(double m) => (m * 1000).ToString("0.#", CultureInfo.InvariantCulture);
            return Shape switch
            {
                "round" => $"Ø{Mm(D)}×{Mm(T)}",
                "rect" => $"{Mm(B)}×{Mm(H)}×{Mm(T)}",
                _ => $"timber {Mm(B)}×{Mm(H)}",
            };
        }
    }

    public JsonObject ToJson() => Shape switch
    {
        "round" => new JsonObject { ["shape"] = Shape, ["d"] = D, ["t"] = T },
        "rect" => new JsonObject { ["shape"] = Shape, ["b"] = B, ["h"] = H, ["t"] = T },
        _ => new JsonObject { ["shape"] = Shape, ["b"] = B, ["h"] = H },
    };

    /// <summary>A profile from JSON, each size bounded (10–300 mm, walls 0.5–20 mm and under half the section); what is left out from <paramref name="basis"/>.</summary>
    public static Profile Read(JsonNode? n, Profile basis)
    {
        if (n is not JsonObject o) return basis;
        var shape = (string?)o["shape"] is { } s && Shapes.Contains(s) ? s : basis.Shape;
        double Size(string k, double fallback, double min, double max) => Json.Number(o[k]) is { } v && double.IsFinite(v) ? Math.Clamp(v, min, max) : fallback;
        var d = Size("d", basis.D > 0 ? basis.D : 0.032, 0.01, 0.3);
        var b = Size("b", basis.B > 0 ? basis.B : 0.04, 0.01, 0.3);
        var h = Size("h", basis.H > 0 ? basis.H : 0.04, 0.01, 0.3);
        var t = Size("t", basis.T > 0 ? basis.T : 0.0015, 0.0005, 0.02);
        return shape switch
        {
            "round" => new Profile(shape, D: d, T: Math.Min(t, d * 0.45)),
            "rect" => new Profile(shape, B: b, H: h, T: Math.Min(t, Math.Min(b, h) * 0.45)),
            _ => new Profile(shape, B: b, H: h),
        };
    }
}

/// <summary>
/// A greenhouse type (docs/plan-garden.md, G2a): its kind (a round or a gothic polytunnel, a gable greenhouse, a lean-to), its size
/// as the type gives it (an instance drawn takes its own width and length), its heights, its frames' spacing, its members' profiles,
/// its covering, its doors and vents, its purlins and bracing and how it is anchored. Every value is indicative: Lapin's own table,
/// the user changes it or makes types of their own (<see cref="GreenhouseTypes.Project"/>).
/// </summary>
public sealed record GreenhouseSpec(
    string Key, string Name, string Ro, string Kind,
    double Width, double Length, double Height, double Side, double Apex, double Spacing,
    Profile Frame, Profile Purlin, Profile Brace, int Purlins, int Bracing,
    string Covering, int Layers, double Thickness, double SheetWidth, double SheetLength, double Bury, double Overlap,
    int DoorsFront, int DoorsBack, double DoorWidth, double DoorHeight, string DoorKind,
    double RollUp, int RoofVents, int EndVents,
    string Anchor, double StakeDepth, double FootingWidth, double FootingDepth)
{
    public bool Tunnel => Kind is "tunnel" or "gothic";

    /// <summary>What the kind is called (the IFC object type, the schedule's column).</summary>
    public string KindLabel => Kind switch
    {
        "tunnel" => "Polytunnel",
        "gothic" => "Gothic polytunnel",
        "leanto" => "Lean-to greenhouse",
        _ => "Gable greenhouse",
    };
}

/// <summary>
/// The greenhouse type library: the types Lapin ships (<see cref="Builtin"/>, sizes common in Romania, indicative) and the project's
/// own (<see cref="Class"/> resources: one with a shipped type's key stands in its place), as the crop library is.
/// </summary>
public static class GreenhouseTypes
{
    /// <summary>A greenhouse type of the project's own library: a resource whose attributes are the type's fields.</summary>
    public const string Class = "LapinGreenhouseType";

    public static readonly string[] Kinds = ["tunnel", "gothic", "gable", "leanto"];
    public static readonly string[] Coverings = ["film", "polycarbonate", "glass"];
    public static readonly string[] DoorKinds = ["hinged", "sliding"];
    public static readonly string[] Anchors = ["stakes", "baseRail", "footing"];

    /// <summary>Where the shipped values come from, said with them.</summary>
    public const string Source =
        "Lapin's own indicative table: sizes, spacings and sections usual for polytunnels and small greenhouses sold and built in Romania, rounded. " +
        "Not a structural design: check the frame, the anchoring and the covering for your site's wind and snow, and change them.";

    static readonly Profile Round40 = new("round", D: 0.040, T: 0.0015), Round32 = new("round", D: 0.032, T: 0.0015), Round25 = new("round", D: 0.025, T: 0.0015);
    static readonly Profile Round60 = new("round", D: 0.060, T: 0.002);

    /// <summary>The types Lapin ships (a 6 × 20 m polytunnel at 1.5 m: the most common solar in Romania; a 3 × 4 m greenhouse).</summary>
    public static readonly IReadOnlyList<GreenhouseSpec> Builtin =
    [
        new("tunnel-6", "Polytunnel 6 m, round", "Solar 6 m, arc rotund", "tunnel", 6, 20, 3, 0, 20, 1.5,
            Round40, Round32, Round25, 3, 1, "film", 1, 0.00018, 0, 0, 0.3, 0.5,
            1, 1, 1.2, 2.0, "hinged", 0, 0, 1, "stakes", 0.6, 0.25, 0.5),
        new("tunnel-4", "Polytunnel 4 m, elliptical", "Solar 4 m, arc eliptic", "tunnel", 4, 10, 2.3, 0, 20, 1.0,
            Round32, Round25, Round25, 1, 1, "film", 1, 0.00015, 0, 0, 0.3, 0.4,
            1, 0, 1.0, 1.9, "hinged", 0, 0, 1, "stakes", 0.5, 0.25, 0.5),
        new("gothic-8", "Gothic polytunnel 8 m", "Solar gotic 8 m", "gothic", 8, 30, 4.2, 1.5, 20, 2.0,
            Round60, Round32, Round32, 5, 1, "film", 2, 0.0002, 0, 0, 0.4, 0.5,
            1, 1, 2.0, 2.4, "sliding", 1.2, 0, 1, "baseRail", 0.8, 0.25, 0.5),
        new("gable-3x4", "Greenhouse 3 × 4 m, gable", "Seră 3 × 4 m, în două ape", "gable", 3, 4, 2.6, 2.0, 20, 1.0,
            new("rect", B: 0.04, H: 0.04, T: 0.0015), new("rect", B: 0.04, H: 0.02, T: 0.0015), new("rect", B: 0.02, H: 0.02, T: 0.0015), 0, 1,
            "polycarbonate", 1, 0.004, 2.1, 6.0, 0, 0,
            1, 0, 0.8, 1.9, "hinged", 0, 1, 0, "baseRail", 0.5, 0.2, 0.4),
        new("glass-3x6", "Greenhouse 3.2 × 6 m, glass, timber", "Seră 3,2 × 6 m, sticlă, lemn", "gable", 3.2, 6, 2.8, 2.0, 20, 1.2,
            new("timber", B: 0.05, H: 0.1), new("timber", B: 0.05, H: 0.07), new("timber", B: 0.04, H: 0.06), 1, 1,
            "glass", 1, 0.004, 0.6, 1.2, 0, 0,
            1, 0, 0.9, 2.0, "hinged", 0, 2, 1, "footing", 0.5, 0.25, 0.6),
        new("leanto-2x4", "Lean-to greenhouse 2 × 4 m", "Seră lipită de perete 2 × 4 m", "leanto", 2, 4, 2.6, 2.0, 20, 1.0,
            new("rect", B: 0.04, H: 0.04, T: 0.0015), new("rect", B: 0.04, H: 0.02, T: 0.0015), new("rect", B: 0.02, H: 0.02, T: 0.0015), 0, 1,
            "polycarbonate", 1, 0.006, 2.1, 6.0, 0, 0,
            1, 0, 0.8, 1.9, "hinged", 0, 1, 0, "footing", 0.5, 0.2, 0.5),
    ];

    /// <summary>The shipped type of a key, or null.</summary>
    public static GreenhouseSpec? Shipped(string? key) => key is null ? null : Builtin.FirstOrDefault(c => c.Key == key);

    /// <summary>The project's own types (its <see cref="Class"/> resources), each read from its attributes; a broken one left out.</summary>
    public static IEnumerable<(Entity Entity, GreenhouseSpec Type)> Project(IModelView m)
    {
        foreach (var e in m.OfClass(Class))
            if (Read(e.Attrs, Shipped(e.Str("key"))) is { } c) yield return (e, c);
    }

    /// <summary>The library as the project has it: the shipped types, each replaced by the project's of its key, then the project's new ones.</summary>
    public static List<GreenhouseSpec> Library(IModelView m)
    {
        var own = Project(m).Select(x => x.Type).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.First());
        var list = Builtin.Select(c => own.GetValueOrDefault(c.Key) ?? c).ToList();
        list.AddRange(own.Values.Where(c => Shipped(c.Key) == null).OrderBy(c => c.Name, StringComparer.CurrentCulture));
        return list;
    }

    /// <summary>A type by key: the project's, else the shipped one, else null.</summary>
    public static GreenhouseSpec? Find(IModelView m, string? key)
    {
        if (key is not { Length: > 0 }) return null;
        foreach (var (_, c) in Project(m)) if (c.Key == key) return c;
        return Shipped(key);
    }

    /// <summary>The shipped type a kind starts from (a new type of that kind).</summary>
    public static GreenhouseSpec OfKind(string? kind) => kind switch
    {
        "gothic" => Shipped("gothic-8")!,
        "gable" => Shipped("gable-3x4")!,
        "leanto" => Shipped("leanto-2x4")!,
        _ => Shipped("tunnel-6")!,
    };

    /// <summary>
    /// A type from JSON (a command's or a project resource's attributes): every field checked and bounded; one left out taken from
    /// <paramref name="basis"/> (the shipped type of the same key, or the type being changed, else the kind's own). Null without a name
    /// when there is no basis.
    /// </summary>
    public static GreenhouseSpec? Read(JsonObject o, GreenhouseSpec? basis = null)
    {
        var name = ((string?)o["name"])?.Trim() is { Length: > 0 } n ? n : basis?.Name;
        if (name is null) return null;
        var kind = (string?)o["kind"] is { } k && Kinds.Contains(k) ? k : basis?.Kind ?? "tunnel";
        var b = basis ?? OfKind(kind);
        var key = ((string?)o["key"])?.Trim() is { Length: > 0 } ky ? Crops.KeyOf(ky) : basis?.Key ?? Crops.KeyOf(name);
        double Num(string f, double fallback, double min, double max) => Json.Number(o[f]) is { } v && double.IsFinite(v) ? Math.Clamp(v, min, max) : fallback;
        int Int(string f, int fallback, int min, int max) => Json.Number(o[f]) is { } v && double.IsFinite(v) ? (int)Math.Clamp(Math.Round(v), min, max) : fallback;
        string Choice(string f, string[] of, string fallback) => (string?)o[f] is { } v && of.Contains(v) ? v : fallback;
        var width = Num("width", b.Width, 1, 30);
        var side = Num("side", b.Side, 0, 6);
        // A tunnel's arch rises above its legs; a greenhouse's ridge (a lean-to's high side) stands above its eaves.
        var height = Num("height", b.Height, side + 0.3, 12);
        var covering = Choice("covering", Coverings, b.Covering);
        var thickness = Num("thickness", b.Thickness, 0.00005, 0.04);
        return new GreenhouseSpec(key, name, ((string?)o["ro"])?.Trim() is { Length: > 0 } ro ? ro : basis?.Ro ?? name, kind,
            width, Num("length", b.Length, 1, 200), height, side, Num("apex", b.Apex, 0, 45), Num("spacing", b.Spacing, 0.3, 6),
            Profile.Read(o["frame"], b.Frame), Profile.Read(o["purlin"], b.Purlin), Profile.Read(o["brace"], b.Brace),
            Int("purlins", b.Purlins, 0, 15), Int("bracing", b.Bracing, 0, 10),
            covering, Int("layers", b.Layers, 1, 2), thickness,
            Num("sheetWidth", b.SheetWidth > 0 ? b.SheetWidth : covering == "glass" ? 0.6 : 2.1, 0.2, 6), Num("sheetLength", b.SheetLength > 0 ? b.SheetLength : covering == "glass" ? 1.2 : 6, 0.2, 12),
            Num("bury", b.Bury, 0, 1), Num("overlap", b.Overlap, 0, 2),
            Int("doorsFront", b.DoorsFront, 0, 3), Int("doorsBack", b.DoorsBack, 0, 3), Num("doorWidth", b.DoorWidth, 0.5, 4), Num("doorHeight", b.DoorHeight, 1.5, 4),
            Choice("doorKind", DoorKinds, b.DoorKind),
            Num("rollUp", b.RollUp, 0, 3), Int("roofVents", b.RoofVents, 0, 40), Int("endVents", b.EndVents, 0, 4),
            Choice("anchor", Anchors, b.Anchor), Num("stakeDepth", b.StakeDepth, 0.2, 2), Num("footingWidth", b.FootingWidth, 0.1, 1), Num("footingDepth", b.FootingDepth, 0.1, 1.5));
    }

    /// <summary>A type as JSON: what the library sends the interface and what a project resource keeps.</summary>
    public static JsonObject ToJson(GreenhouseSpec c, string? source = null)
    {
        var o = new JsonObject
        {
            ["key"] = c.Key, ["name"] = c.Name, ["ro"] = c.Ro, ["kind"] = c.Kind,
            ["width"] = c.Width, ["length"] = c.Length, ["height"] = c.Height, ["side"] = c.Side, ["apex"] = c.Apex, ["spacing"] = c.Spacing,
            ["frame"] = c.Frame.ToJson(), ["purlin"] = c.Purlin.ToJson(), ["brace"] = c.Brace.ToJson(), ["purlins"] = c.Purlins, ["bracing"] = c.Bracing,
            ["covering"] = c.Covering, ["layers"] = c.Layers, ["thickness"] = c.Thickness, ["sheetWidth"] = c.SheetWidth, ["sheetLength"] = c.SheetLength,
            ["bury"] = c.Bury, ["overlap"] = c.Overlap,
            ["doorsFront"] = c.DoorsFront, ["doorsBack"] = c.DoorsBack, ["doorWidth"] = c.DoorWidth, ["doorHeight"] = c.DoorHeight, ["doorKind"] = c.DoorKind,
            ["rollUp"] = c.RollUp, ["roofVents"] = c.RoofVents, ["endVents"] = c.EndVents,
            ["anchor"] = c.Anchor, ["stakeDepth"] = c.StakeDepth, ["footingWidth"] = c.FootingWidth, ["footingDepth"] = c.FootingDepth,
        };
        if (source != null) o["source"] = source;
        return o;
    }
}
