using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lapin.Drawing.Export;

/// <summary>
/// What a DXF entity is drawn for, as a layer map reads it (forum topic 361, decision 1510): the layer Lapin's classic export puts
/// it on (CUT, SEEN, HATCH, DIMENSION, TEXT, ROOM-TAG…), its element's IFC class and Visibility / Graphics category when it is the
/// model's, and for a text the layer of the pen it came with (a dimension's value: DIMENSION).
/// </summary>
public sealed record DxfLayerKey(string Layer, string? IfcClass = null, string? Category = null, string? Pen = null)
{
    /// <summary>A layered element's band (decision 1516): its material's name and category, and its part key (<c>layer:&lt;n&gt;</c>) as the band's number.</summary>
    public string? Material { get; init; }
    public string? MaterialCategory { get; init; }
    public string? Component { get; init; }

    public string Kind => IfcClass != null ? "model" : "annotation";
}

/// <summary>A layer as a map row gives it: its name, and its colour (CSS or an ACI number as text) and weight (mm) when the row sets them.</summary>
public sealed record DxfLayerSpec(string Name, string? Color = null, double? Weight = null);

/// <summary>
/// One field of a fixed-width layer name (ISO 13567: agent 2, element 6, presentation 2, then the optional ones): its value (a
/// template with <c>{…}</c> tokens) padded with '-' to its length. Longer than its length, or a character outside A–Z, 0–9 and
/// '-', is refused when the map is checked (<see cref="DxfLayers.Check"/>), and a row whose value turns out so is skipped.
/// </summary>
public sealed record DxfLayerField(string Name, string Value, int Length);

/// <summary>
/// A row of a layer map: conditions on the key (each a value, a list, a value ending in '*' for a prefix, or '*' for any; an absent
/// condition matches everything), then the layer: a name template, or fixed-width fields; a colour and a weight for the layer.
/// </summary>
public sealed record DxfLayerRow(IReadOnlyDictionary<string, IReadOnlyList<string>> When, string? Name, IReadOnlyList<DxfLayerField>? Fields, string? Color = null, double? Weight = null);

/// <summary>
/// A layer map (decision 1510): ordered rows, the first whose conditions all match wins; tables of codes by category (AIA/NCS major
/// groups, ISO 13567 element codes) that the templates read as tokens; nothing matched: the classic layer. Built-in maps are data
/// (<c>dxf-presets.json</c>), copied into a project to edit; those after a standard are marked indicative.
/// </summary>
public sealed record DxfLayerMap(string Id, string Name, IReadOnlyList<DxfLayerRow> Rows, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Tables, bool Indicative = false, string? Note = null)
{
    public bool Classic => Rows.Count == 0;
}

/// <summary>
/// A DXF export profile (decision 1512): its layer map, how entities carry colour and weight (<c>hybrid</c>: Lapin's own, only what
/// differs from the layer; <c>bylayer</c>: nothing, the layer says it, as an office's CTB expects; <c>byentity</c>: every entity its
/// own), hatches as native HATCH or as lines, element metadata as XDATA (<c>LAPIN</c>: IFC class, type, GlobalId), and what goes in
/// (<c>all</c>, or <c>model</c>: the model's lines alone, no annotations, texts, hatches or fills).
/// </summary>
public sealed record DxfProfile(string Id, string Name, string Layers, string Colors = "hybrid", bool NativeHatches = false, bool XData = false, string Content = "all", string? Note = null)
{
    /// <summary>The categories whose elements are written as BLOCKs and INSERTs in a plan (decision 1515: doors, windows, furniture…); none: all loose.</summary>
    public IReadOnlyList<string> Blocks { get; init; } = [];
    /// <summary>Each element's entities as an unnamed DXF GROUP (decision 1516): a layered wall's bands and lines kept together.</summary>
    public bool Groups { get; init; }
    /// <summary>Linear dimensions as DIMENSION entities (decision 1522).</summary>
    public bool NativeDimensions { get; init; }

    public static readonly string[] ColorModes = ["hybrid", "bylayer", "byentity"];
    public static readonly string[] Contents = ["all", "model"];
}

/// <summary>What a DXF write takes from a profile: the resolved map, the colour mode, what goes in, and each element's XDATA strings (null: none).</summary>
public sealed record DxfExportOptions(DxfLayerMap? Map = null, string Colors = "hybrid", string Content = "all", Func<string, IReadOnlyList<string>?>? XData = null)
{
    /// <summary>The categories written as blocks (decision 1515).</summary>
    public IReadOnlySet<string> Blocks { get; init; } = new HashSet<string>();
    /// <summary>An element's block's name before its variants are told apart (<c>Door 900×2100</c>); null: its class.</summary>
    public Func<string, string?>? BlockName { get; init; }
    /// <summary>An element's attributes on its INSERT (MARK, TYPE: invisible ATTDEFs in the block, their values on each INSERT).</summary>
    public Func<string, IReadOnlyList<(string Tag, string Value)>>? BlockAttributes { get; init; }
    /// <summary>A material's name and category by its id (decision 1516), for component layers.</summary>
    public Func<string, (string Name, string? Category)?>? MaterialOf { get; init; }
    /// <summary>Whether each element's entities are a GROUP, and the group's description (its name and GlobalId).</summary>
    public bool Groups { get; init; }
    public Func<string, string?>? GroupDescription { get; init; }
    /// <summary>Linear dimensions as DIMENSION entities, each with its block (decision 1522); false: their lines and texts.</summary>
    public bool NativeDimensions { get; init; }
}

public static class DxfLayers
{
    /// <summary>The model layers' roles, as the templates' <c>{role}</c> says them.</summary>
    static readonly Dictionary<string, string> Roles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["CUT"] = "Cut", ["SEEN"] = "Projection", ["HIDDEN"] = "Hidden", ["OVERHEAD"] = "Overhead", ["BEYOND"] = "Beyond",
        ["HATCH"] = "Hatch", ["FILL"] = "Fill", ["MEMBRANE"] = "Membrane", ["TEXT"] = "Text",
    };

    static readonly Regex Token = new(@"\{([A-Za-z][A-Za-z0-9_.]*)\}", RegexOptions.Compiled);

    /// <summary>A token's value for a key (null: unknown here, so the row does not apply).</summary>
    static string? TokenOf(string name, DxfLayerKey k, DxfLayerMap map)
    {
        switch (name)
        {
            case "layer": return k.Layer;
            case "pen": return k.Pen;
            case "ifcClass": return k.IfcClass;
            case "category": return k.Category;
            case "Category": return k.Category is { Length: > 0 } c ? char.ToUpperInvariant(c[0]) + c[1..] : null;
            case "role": return Roles.TryGetValue(k.Layer, out var r) ? r : Title(k.Layer);
            case "material": return k.Material;
            case "materialCategory": return k.MaterialCategory is { Length: > 0 } mc ? Title(mc) : null;
            case "component": return k.Component is { } comp && comp.StartsWith("layer:", StringComparison.Ordinal) ? comp[6..] : null;
        }
        // A table of the map, read by the key's category (then by its IFC class, then its classic layer).
        if (map.Tables.TryGetValue(name, out var t))
            return (k.Category != null && t.TryGetValue(k.Category, out var v)) || (k.IfcClass != null && t.TryGetValue(k.IfcClass, out v))
                || t.TryGetValue(k.Layer, out v) || t.TryGetValue("*", out v) ? v : null;
        return null;
    }

    static string Title(string s) => string.Join("-", s.Split('-').Select(w => w.Length == 0 ? w : char.ToUpperInvariant(w[0]) + w[1..].ToLowerInvariant()));

    static string? Fill(string template, DxfLayerKey k, DxfLayerMap map)
    {
        var missing = false;
        var s = Token.Replace(template, m =>
        {
            if (TokenOf(m.Groups[1].Value, k, map) is { Length: > 0 } v) return v;
            missing = true;
            return "";
        });
        return missing ? null : s;
    }

    static bool Matches(string? value, IReadOnlyList<string> condition) => condition.Any(c =>
        c == "*" || (value != null && (c.EndsWith('*') ? value.StartsWith(c[..^1], StringComparison.OrdinalIgnoreCase) : string.Equals(value, c, StringComparison.OrdinalIgnoreCase)))
        || (c.Length == 0 && string.IsNullOrEmpty(value)));

    static string? Field(string name, DxfLayerKey k) => name switch
    {
        "layer" => k.Layer, "ifcClass" => k.IfcClass, "category" => k.Category, "pen" => k.Pen, "kind" => k.Kind,
        "material" => k.Material, "materialCategory" => k.MaterialCategory, "component" => k.Component, _ => null,
    };

    /// <summary>The fields a row's conditions may name.</summary>
    public static readonly string[] Conditions = ["layer", "kind", "category", "ifcClass", "pen", "material", "materialCategory", "component"];

    /// <summary>The layer a key lands on under a map: the first matching row whose name resolves; none (or a classic map): the classic layer.</summary>
    public static DxfLayerSpec Resolve(DxfLayerMap? map, DxfLayerKey key)
    {
        if (map == null || map.Classic) return new DxfLayerSpec(key.Layer);
        foreach (var row in map.Rows)
        {
            if (!row.When.All(c => Matches(Field(c.Key, key), c.Value))) continue;
            string? name;
            if (row.Fields is { Count: > 0 } fields)
            {
                var b = new StringBuilder();
                var ok = true;
                foreach (var f in fields)
                {
                    var v = Fill(f.Value, key, map);
                    if (v == null || v.Length > f.Length || !IsoChars(v)) { ok = false; break; }
                    b.Append(v.PadRight(f.Length, '-'));
                }
                name = ok ? b.ToString() : null;
            }
            else name = row.Name is { } t ? Fill(t, key, map) : null;
            if (string.IsNullOrWhiteSpace(name)) continue;
            return new DxfLayerSpec(name, row.Color, row.Weight);
        }
        return new DxfLayerSpec(key.Layer);
    }

    static bool IsoChars(string s) => s.All(c => c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '-');

    /// <summary>
    /// What is wrong with a map, each naming its row (from 1) and field: an unknown condition, a row with neither a name nor
    /// fields, a fixed field's literal text or one of the map's table values longer than its field or outside A–Z, 0–9 and '-'.
    /// </summary>
    public static List<string> Check(DxfLayerMap map)
    {
        var o = new List<string>();
        if (string.IsNullOrWhiteSpace(map.Id)) o.Add("A layer map needs an id.");
        for (var i = 0; i < map.Rows.Count; i++)
        {
            var row = map.Rows[i];
            var at = $"Row {i + 1}";
            foreach (var c in row.When.Keys.Where(c => !Conditions.Contains(c))) o.Add($"{at}: there is no condition \"{c}\" (use {string.Join(", ", Conditions)}).");
            if (row.Fields is not { Count: > 0 } && string.IsNullOrWhiteSpace(row.Name)) o.Add($"{at}: give the layer a name or fields.");
            if (row.Weight is { } w && !(w >= 0 && w <= 2.11)) o.Add($"{at}: a line weight is 0 to 2.11 mm.");
            foreach (var f in row.Fields ?? [])
            {
                if (f.Length is < 1 or > 32) { o.Add($"{at}, field {f.Name}: a field is 1 to 32 characters long."); continue; }
                var literal = Token.Replace(f.Value, "");
                if (literal.Length > f.Length) o.Add($"{at}, field {f.Name}: \"{f.Value}\" is longer than its {f.Length} characters.");
                if (!IsoChars(literal)) o.Add($"{at}, field {f.Name}: \"{f.Value}\" may hold only A–Z, 0–9 and '-'.");
                // A table the field reads: each of its values must fit the field too.
                foreach (Match m in Token.Matches(f.Value))
                    if (map.Tables.TryGetValue(m.Groups[1].Value, out var t))
                        foreach (var (cat, v) in t)
                            if (v.Length + literal.Length > f.Length || !IsoChars(v))
                                o.Add($"{at}, field {f.Name}: the code \"{v}\" for {cat} does not fit {f.Length} characters of A–Z, 0–9 and '-'.");
            }
        }
        return o;
    }

    // ----- JSON -----

    static IReadOnlyList<string> List(JsonNode? n) => n switch
    {
        JsonArray a => a.Select(x => (string?)x).OfType<string>().ToList(),
        JsonValue v when v.TryGetValue<string>(out var s) => [s],
        _ => [],
    };

    static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;

    static string? ColorOf(JsonNode? n) => n is JsonValue v ? v.TryGetValue<string>(out var s) ? s : v.TryGetValue<int>(out var i) ? i.ToString(CultureInfo.InvariantCulture) : null : null;

    public static DxfLayerMap MapFrom(JsonObject o)
    {
        var rows = new List<DxfLayerRow>();
        foreach (var r in (o["rows"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var when = new Dictionary<string, IReadOnlyList<string>>();
            foreach (var (k, v) in r)
                if (k is not ("name" or "fields" or "color" or "weight")) when[k] = List(v);
            var fields = (r["fields"] as JsonArray)?.OfType<JsonObject>()
                .Select(f => new DxfLayerField((string?)f["name"] ?? "", (string?)f["value"] ?? "", (int)(Num(f["length"]) ?? 0))).ToList();
            rows.Add(new DxfLayerRow(when, (string?)r["name"], fields, ColorOf(r["color"]), Num(r["weight"])));
        }
        var tables = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        foreach (var (name, t) in o["tables"] as JsonObject ?? [])
            if (t is JsonObject to)
                tables[name] = to.Where(kv => kv.Value is JsonValue).ToDictionary(kv => kv.Key, kv => (string?)kv.Value ?? "", StringComparer.OrdinalIgnoreCase);
        return new DxfLayerMap((string?)o["id"] ?? "", (string?)o["name"] ?? (string?)o["id"] ?? "", rows, tables, o["indicative"] is JsonValue iv && iv.TryGetValue<bool>(out var ind) && ind, (string?)o["note"]);
    }

    public static JsonObject ToJson(DxfLayerMap m)
    {
        var o = new JsonObject { ["id"] = m.Id, ["name"] = m.Name };
        if (m.Indicative) o["indicative"] = true;
        if (m.Note != null) o["note"] = m.Note;
        o["rows"] = new JsonArray(m.Rows.Select(r =>
        {
            var ro = new JsonObject();
            foreach (var (k, v) in r.When) ro[k] = v.Count == 1 ? v[0] : new JsonArray(v.Select(x => (JsonNode)x).ToArray());
            if (r.Name != null) ro["name"] = r.Name;
            if (r.Fields is { Count: > 0 } fs) ro["fields"] = new JsonArray(fs.Select(f => (JsonNode)new JsonObject { ["name"] = f.Name, ["value"] = f.Value, ["length"] = f.Length }).ToArray());
            if (r.Color != null) ro["color"] = r.Color;
            if (r.Weight != null) ro["weight"] = r.Weight;
            return (JsonNode)ro;
        }).ToArray());
        if (m.Tables.Count > 0)
            o["tables"] = new JsonObject(m.Tables.Select(t => KeyValuePair.Create(t.Key, (JsonNode?)new JsonObject(t.Value.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))))));
        return o;
    }

    public static DxfProfile ProfileFrom(JsonObject o)
    {
        var colors = (string?)o["colors"] ?? "hybrid";
        var content = (string?)o["content"] ?? "all";
        return new DxfProfile((string?)o["id"] ?? "", (string?)o["name"] ?? (string?)o["id"] ?? "", (string?)o["layers"] ?? "classic",
            DxfProfile.ColorModes.Contains(colors) ? colors : "hybrid", (string?)o["hatches"] == "native", o["xdata"] is JsonValue x && x.TryGetValue<bool>(out var xd) && xd,
            DxfProfile.Contents.Contains(content) ? content : "all", (string?)o["note"]) { Blocks = List(o["blocks"]), Groups = o["groups"] is JsonValue g && g.TryGetValue<bool>(out var gb) && gb, NativeDimensions = (string?)o["dimensions"] == "native" };
    }

    public static JsonObject ToJson(DxfProfile p)
    {
        var o = new JsonObject { ["id"] = p.Id, ["name"] = p.Name, ["layers"] = p.Layers, ["colors"] = p.Colors, ["hatches"] = p.NativeHatches ? "native" : "lines", ["xdata"] = p.XData, ["content"] = p.Content };
        if (p.Note != null) o["note"] = p.Note;
        if (p.Blocks.Count > 0) o["blocks"] = new JsonArray(p.Blocks.Select(b => (JsonNode)b).ToArray());
        if (p.Groups) o["groups"] = true;
        if (p.NativeDimensions) o["dimensions"] = "native";
        return o;
    }

    static (List<DxfLayerMap> Maps, List<DxfProfile> Profiles)? _builtIn;

    /// <summary>Lapin's own maps and profiles (<c>dxf-presets.json</c>): classic first, the default.</summary>
    public static (IReadOnlyList<DxfLayerMap> Maps, IReadOnlyList<DxfProfile> Profiles) BuiltIn()
    {
        if (_builtIn is { } b) return b;
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Lapin.Drawing.Export.dxf-presets.json")!;
        var root = JsonNode.Parse(s) as JsonObject ?? [];
        var maps = (root["maps"] as JsonArray ?? []).OfType<JsonObject>().Select(MapFrom).ToList();
        var profiles = (root["profiles"] as JsonArray ?? []).OfType<JsonObject>().Select(ProfileFrom).ToList();
        _builtIn = (maps, profiles);
        return (maps, profiles);
    }
}
