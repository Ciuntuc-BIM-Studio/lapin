using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Wood;

/// <summary>A layer of the wall type laid as sheets (decision 240): its index in the build-up and the sheet's width and height; the sheets stand upright, their joints on the studs' module.</summary>
public sealed record BoardRule(int Layer, double Width, double Height)
{
    public JsonObject ToJson() => new() { ["layer"] = Layer, ["width"] = Width, ["height"] = Height };
    public static BoardRule? From(JsonNode? n) => n is JsonObject o && Json.Number(o["layer"]) is { } l
        ? new BoardRule((int)l, Json.Number(o["width"]) ?? 1.2, Json.Number(o["height"]) ?? 2.7) : null;
}

/// <summary>
/// A second (third…) row of studs on another layer of the build-up (forum topic 519, decision 3740): a double stud wall's
/// other frame. Its layer's index; its own stud section, spacing and grade (null: the type's); how far its module is shifted
/// from the first row's (staggered studs for sound walls); whether its cavities take the layer's material as insulation.
/// Everything else (plates, end studs, noggins, corners, the openings' rules) is the type's.
/// </summary>
public sealed record FrameRow(int Layer, string? StudSection = null, double? Spacing = null, string? Grade = null, double Offset = 0, bool Insulation = true)
{
    public JsonObject ToJson()
    {
        var o = new JsonObject { ["layer"] = Layer };
        if (StudSection != null) o["studSection"] = StudSection;
        if (Spacing != null) o["spacing"] = Spacing;
        if (Grade != null) o["grade"] = Grade;
        if (Offset != 0) o["offset"] = Offset;
        if (!Insulation) o["insulation"] = false;
        return o;
    }

    public static FrameRow? From(JsonNode? n) => n is JsonObject o && Json.Number(o["layer"]) is { } l
        ? new FrameRow((int)l, string.IsNullOrWhiteSpace((string?)o["studSection"]) ? null : ((string?)o["studSection"])!.Trim(), Json.Number(o["spacing"]),
            string.IsNullOrWhiteSpace((string?)o["grade"]) ? null : (string?)o["grade"], Json.Number(o["offset"]) ?? 0,
            !(o["insulation"] is JsonValue v && v.TryGetValue<bool>(out var b) && !b))
        : null;
}

/// <summary>A header over an opening: none (a flat member, on a wall carrying nothing), sawn timber, LVL or glulam; its section and how many plies side by side.</summary>
public sealed record HeaderRule(string Kind, string Section, int Plies);

/// <summary>
/// How the openings of one width band are framed (docs/plan-wood.md, rules 3–5): the full-height king studs and the jack
/// studs under the header on each side, the header, the rough sill's plies (cripples under it on the module).
/// </summary>
public sealed record OpeningRule(double MaxWidth, int Kings, int Jacks, HeaderRule Header, int Sill)
{
    public JsonObject ToJson() => new()
    {
        ["maxWidth"] = MaxWidth, ["kings"] = Kings, ["jacks"] = Jacks, ["sill"] = Sill,
        ["header"] = new JsonObject { ["kind"] = Header.Kind, ["section"] = Header.Section, ["plies"] = Header.Plies },
    };

    /// <summary>A rule read from JSON, what it does not say taken from <paramref name="d"/>.</summary>
    public static OpeningRule From(JsonNode? n, OpeningRule d)
    {
        if (n is not JsonObject o) return d;
        var h = o["header"] as JsonObject;
        return new OpeningRule(
            Json.Number(o["maxWidth"]) ?? d.MaxWidth, (int)(Json.Number(o["kings"]) ?? d.Kings), (int)(Json.Number(o["jacks"]) ?? d.Jacks),
            new HeaderRule((string?)h?["kind"] ?? d.Header.Kind, (string?)h?["section"] ?? d.Header.Section, (int)(Json.Number(h?["plies"]) ?? d.Header.Plies)),
            (int)(Json.Number(o["sill"]) ?? d.Sill));
    }
}

/// <summary>
/// A timber-frame wall type's rules (decision 239), kept on the wall type as <c>wood</c>: the studs' section, spacing and
/// grade; the plates; the end studs; the noggin rows; where the module starts (the wall's start, or the project's origin
/// so a facade's walls share it); whether it carries load; the openings' fitting gaps, the least gap between two studs
/// before they merge, the narrowest pier between two openings before they share a header; the opening rules by width.
/// </summary>
public sealed record FrameSpec(
    string StudSection, double Spacing, string Grade, int BottomPlates, int TopPlates, int EndStuds, double[] Noggins,
    string LayoutFrom, bool LoadBearing, double GapSide, double GapTop, double GapBottom, double MinGap, double MinPier, OpeningRule[] Openings,
    string Corner = "three", string Tee = "double", BoardRule[]? Boards = null, double PanelMax = 0, double PanelMin = 0.6, FrameRow[]? Rows = null)
{
    /// <summary>
    /// The spec a further row is framed by (decision 3740): the type's, with the row's own section, spacing and grade, its module
    /// shifted by its offset; no boards (they are the type's) and no further rows.
    /// </summary>
    public FrameSpec ForRow(FrameRow row) => this with
    {
        StudSection = row.StudSection ?? StudSection, Spacing = row.Spacing ?? Spacing, Grade = row.Grade ?? Grade, Boards = [], Rows = null,
    };

    // PanelMax: the longest prefabricated panel (decision 245), 0 for a frame built on site; PanelMin: the shortest one.
    /// <summary>
    /// How a corner is built where another wall stops against this one's end: "three" (a stud past the other wall's inner
    /// face, three in all), "california" (a stud laid flat on the inside face, for the lining), "l" (the end studs alone).
    /// </summary>
    public static readonly string[] Corners = ["three", "california", "l"];
    /// <summary>How a wall stopping against this one in its run is backed: "double" (a stud each side of it), "ladder" (studs and flat blocking between them).</summary>
    public static readonly string[] Tees = ["double", "ladder"];

    public const string Key = "wood";
    public static readonly string[] Constructions = ["timberFrame"];
    public static readonly string[] HeaderKinds = ["none", "solid", "lvl", "glulam"];
    public static readonly string[] Sections = ["45x95 mm", "45x120 mm", "45x145 mm", "45x170 mm", "45x195 mm", "45x220 mm", "45x245 mm", "50x100 mm", "50x150 mm", "50x200 mm", "70x220 mm", "90x315 mm", "90x360 mm", "115x360 mm"];

    /// <summary>
    /// The sections a configurator offers (in-app report #150, decision 2120): the built-in presets, then every section the
    /// project's timber-frame wall types, openings' own rules and joisted floor types use, in their order, each once. A
    /// section typed once (38x89 mm, 38x184 mm) is offered again in every list, and is saved with the project by being used.
    /// </summary>
    public static IReadOnlyList<string> InProject(IModelView m)
    {
        var all = new List<string>(Sections);
        var seen = new HashSet<string>(Sections.Select(Normal));
        void Add(string? s)
        {
            if (string.IsNullOrWhiteSpace(s) || Size(s, (0, 0)).W <= 0 || !seen.Add(Normal(s))) return;
            all.Add(s.Trim());
        }
        foreach (var e in m.Entities)
        {
            if (e.Attrs[Key] is JsonObject o)
            {
                Add((string?)o["studSection"]);
                foreach (var r in (o["rows"] as JsonArray)?.OfType<JsonObject>() ?? []) Add((string?)r["studSection"]);
                Add((string?)o["section"]);
                foreach (var r in (o["openings"] as JsonArray)?.OfType<JsonObject>() ?? []) Add((string?)(r["header"] as JsonObject)?["section"]);
            }
            if (e.Attrs["woodFraming"] is JsonObject own) Add((string?)(own["header"] as JsonObject)?["section"]);
        }
        return all;
    }

    /// <summary>A section's text compared: "38x89 mm", "38 x 89mm" and "3.8x8.9 cm" are one.</summary>
    static string Normal(string s)
    {
        var (w, d) = Size(s, (0, 0));
        return w > 0 ? FormattableString.Invariant($"{Math.Round(w * 1000, 1)}x{Math.Round(d * 1000, 1)}") : s.Trim().ToLowerInvariant();
    }
    public static readonly string[] Grades = ["C14", "C16", "C18", "C24", "C30", "GL24h", "GL28h", "GL30c"];

    /// <summary>The rules for a load-bearing wall, by width: up to 900 mm, up to 1800 mm, beyond.</summary>
    public static OpeningRule[] Bearing =>
    [
        new(0.9, 1, 1, new("solid", "45x195 mm", 2), 1),
        new(1.8, 2, 2, new("solid", "45x245 mm", 2), 2),
        new(99, 2, 2, new("glulam", "90x360 mm", 1), 2),
    ];

    /// <summary>A partition carries nothing: a flat member over the opening, one king and one jack.</summary>
    public static OpeningRule[] Partition =>
    [
        new(99, 1, 1, new("none", "45x95 mm", 1), 1),
    ];

    /// <summary>The Nordic practice: 45 × 145 at 600, C24, a double top plate.</summary>
    public static FrameSpec Nordic => new("45x145 mm", 0.6, "C24", 1, 2, 2, [], "start", true, 0.01, 0.01, 0.01, 0.05, 0.2, Bearing);

    /// <summary>The Romanian practice: 50 × 150 at 625, C24, a double top plate, a noggin row at mid-height.</summary>
    public static FrameSpec Romanian => new("50x150 mm", 0.625, "C24", 1, 2, 2, [1.25], "start", true, 0.015, 0.015, 0.015, 0.05, 0.2,
    [
        new(0.9, 1, 1, new("solid", "50x200 mm", 2), 1),
        new(1.8, 2, 2, new("solid", "50x200 mm", 3), 2),
        new(99, 2, 2, new("glulam", "115x360 mm", 1), 2),
    ]);

    public static FrameSpec Default => Nordic;

    /// <summary>A section written "45x145 mm" (or "4.5x14.5" cm): its width (along the wall) and depth (across it), metres.</summary>
    public static (double W, double D) Size(string? text, (double W, double D) fallback)
    {
        var m = System.Text.RegularExpressions.Regex.Match(text ?? "", @"^\s*(\d+(?:\.\d+)?)\s*x\s*(\d+(?:\.\d+)?)\s*(mm|cm)?\s*$");
        if (!m.Success) return fallback;
        var unit = m.Groups[3].Value == "cm" ? 0.01 : 0.001;
        return (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * unit, double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * unit);
    }

    public (double W, double D) Stud => Size(StudSection, (0.045, 0.145));

    /// <summary>The rule for an opening of this rough width: the first band it fits in, else the last.</summary>
    public OpeningRule RuleFor(double width) => Openings.FirstOrDefault(r => width <= r.MaxWidth + 1e-9) ?? Openings[^1];

    public JsonObject ToJson() => new JsonObject
    {
        ["construction"] = "timberFrame", ["studSection"] = StudSection, ["spacing"] = Spacing, ["grade"] = Grade,
        ["bottomPlates"] = BottomPlates, ["topPlates"] = TopPlates, ["endStuds"] = EndStuds,
        ["noggins"] = new JsonArray([.. Noggins.Select(x => (JsonNode)x)]), ["layoutFrom"] = LayoutFrom, ["loadBearing"] = LoadBearing,
        ["gapSide"] = GapSide, ["gapTop"] = GapTop, ["gapBottom"] = GapBottom, ["minGap"] = MinGap, ["minPier"] = MinPier,
        ["openings"] = new JsonArray([.. Openings.Select(r => (JsonNode)r.ToJson())]),
        ["corner"] = Corner, ["tee"] = Tee,
        ["boards"] = new JsonArray([.. (Boards ?? []).Select(b => (JsonNode)b.ToJson())]),
        ["panelMax"] = PanelMax, ["panelMin"] = PanelMin,
    }.WithRows(Rows);

    public static FrameSpec From(JsonNode? n)
    {
        var d = Default;
        if (n is not JsonObject o) return d;
        bool B(string k, bool def) => o[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : def;
        var rules = o["openings"] is JsonArray a && a.Count > 0
            ? a.Select((x, i) => OpeningRule.From(x, i < d.Openings.Length ? d.Openings[i] : d.Openings[^1])).OrderBy(r => r.MaxWidth).ToArray()
            : d.Openings;
        return new FrameSpec(
            (string?)o["studSection"] ?? d.StudSection, Json.Number(o["spacing"]) ?? d.Spacing, (string?)o["grade"] ?? d.Grade,
            (int)(Json.Number(o["bottomPlates"]) ?? d.BottomPlates), (int)(Json.Number(o["topPlates"]) ?? d.TopPlates), (int)(Json.Number(o["endStuds"]) ?? d.EndStuds),
            (o["noggins"] as JsonArray)?.Select(x => Json.Number(x) ?? 0).Where(x => x > 0).OrderBy(x => x).ToArray() ?? d.Noggins,
            (string?)o["layoutFrom"] == "project" ? "project" : "start", B("loadBearing", d.LoadBearing),
            Json.Number(o["gapSide"]) ?? d.GapSide, Json.Number(o["gapTop"]) ?? d.GapTop, Json.Number(o["gapBottom"]) ?? d.GapBottom,
            Json.Number(o["minGap"]) ?? d.MinGap, Json.Number(o["minPier"]) ?? d.MinPier, rules,
            Corners.Contains((string?)o["corner"] ?? "") ? (string)o["corner"]! : d.Corner, Tees.Contains((string?)o["tee"] ?? "") ? (string)o["tee"]! : d.Tee,
            (o["boards"] as JsonArray)?.Select(BoardRule.From).OfType<BoardRule>().ToArray() ?? [],
            Json.Number(o["panelMax"]) ?? 0, Json.Number(o["panelMin"]) ?? 0.6,
            (o["rows"] as JsonArray)?.Select(FrameRow.From).OfType<FrameRow>().ToArray() is { Length: > 0 } rows ? rows : null);
    }

    /// <summary>Refused when it cannot build: the spacing, the counts, the gaps, the sections.</summary>
    public string? Problem()
    {
        if (!(Spacing >= 0.2 && Spacing <= 1.5)) return "The studs are 200 to 1500 mm apart.";
        if (BottomPlates is < 1 or > 3 || TopPlates is < 1 or > 3) return "A wall has 1 to 3 bottom plates and 1 to 3 top plates.";
        if (EndStuds is < 1 or > 3) return "A wall ends in 1 to 3 studs.";
        if (Size(StudSection, (0, 0)).W <= 0) return $"„{StudSection}” is not a section (write it as 45x145 mm).";
        if (new[] { GapSide, GapTop, GapBottom }.Any(g => !(g >= 0 && g <= 0.1))) return "A fitting gap is 0 to 100 mm.";
        if (PanelMax != 0 && (!(PanelMax >= 1.2 && PanelMax <= 16))) return "A prefabricated panel is 1.2 to 16 m long.";
        if (!(PanelMin >= 0.3) || (PanelMax > 0 && PanelMin > PanelMax / 2)) return "The shortest panel is 300 mm and at most half the longest.";
        foreach (var b in Boards ?? [])
            if (!(b.Width >= 0.3 && b.Width <= 3.5) || !(b.Height >= 0.3 && b.Height <= 6)) return "A sheet is 300 to 3500 mm wide and 300 to 6000 mm high.";
        var layers = new HashSet<int>();
        foreach (var row in Rows ?? [])
        {
            if (row.Layer < 0 || !layers.Add(row.Layer)) return "Each further row of studs is on its own layer of the build-up.";
            if (row.StudSection != null && Size(row.StudSection, (0, 0)).W <= 0) return $"„{row.StudSection}” is not a section (write it as 45x70 mm).";
            if (row.Spacing is { } sp && !(sp >= 0.2 && sp <= 1.5)) return "The studs are 200 to 1500 mm apart.";
            if (!(row.Offset >= 0 && row.Offset < (row.Spacing ?? Spacing) - 1e-9)) return "A row's module is shifted by 0 up to its spacing.";
        }
        foreach (var r in Openings)
        {
            if (r.Kings is < 0 or > 4 || r.Jacks is < 0 or > 4 || r.Sill is < 0 or > 3) return "An opening has 0 to 4 king and jack studs and 0 to 3 sill plies.";
            if (!HeaderKinds.Contains(r.Header.Kind)) return "A header is none, solid, LVL or glulam.";
            if (Size(r.Header.Section, (0, 0)).W <= 0 || r.Header.Plies is < 1 or > 4) return $"„{r.Header.Section}” × {r.Header.Plies} is not a header.";
        }
        return null;
    }

    public static FrameSpec? Of(Entity? wallType) => wallType?.Attrs[Key] is JsonObject o && (string?)o["construction"] == "timberFrame" ? From(o) : null;
}

static class FrameSpecJson
{
    /// <summary>The further rows written only when there are some (decision 3740): a type with one row saves as before.</summary>
    public static JsonObject WithRows(this JsonObject o, FrameRow[]? rows)
    {
        if (rows is { Length: > 0 }) o["rows"] = new JsonArray([.. rows.Select(r => (JsonNode)r.ToJson())]);
        return o;
    }
}
