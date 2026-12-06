using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A 2D symbol of the user's own (docs/plan-user-extensibility.md §3.1): a small drawing in mm with its insertion point at the
/// origin and its direction along +x, y up. Items as a title block's (line, rect, polyline, text) plus circles and arcs;
/// texts carry live text (<c>{attr.number}</c>, <c>{view.scale}</c>, <c>{project.name}</c>) and formulas (<c>{= attr.width * 2}</c>).
/// <see cref="Scale"/>: <c>annotation</c>, its mm are paper mm (a north arrow reads the same at any scale), or <c>model</c>, its mm are
/// the building's (a bathtub drawn at its size). Attributes: the fields an instance fills (<c>{attr.key}</c>), with their defaults.
/// <see cref="Layers"/>: the symbol's own layers (forum #120, the editor's: id, name, visibility, opacity), kept as given; an item
/// names its layer by <c>layer</c>. A <c>table</c> item (docs/plan-drafting-tables.md §3b) is a drafting table, its top-left at
/// <c>at</c>, its cells reading the instance's live text, so each placed copy lays its own sizes.
/// </summary>
/// <para><see cref="Controls"/> (GitHub #69, decision 1373): clickable spots on a placed copy, shown with its grips and never printed,
/// each at a point of the symbol (mm) and doing one thing to that copy: <c>cycle</c> an attribute through its <c>values</c>,
/// <c>toggle</c> an attribute between yes and no, <c>rotate</c> it by <c>angle</c> degrees (90 when none), <c>flipX</c> or
/// <c>flipY</c> it; <c>label</c> is what it says over it.</para>
/// <para><see cref="Constraints"/> (decision 1374): the sketch constraints drawn on its board, each reference an item's index and
/// a part of it (<c>{item, part}</c>), put back on the board when it is opened again; a placed copy draws the items as they are.</para>
public sealed record SymbolDef(string Scale, string Category, JsonArray Items, IReadOnlyList<SymbolAttribute> Attributes, string? Description = null, JsonArray? Layers = null, JsonArray? Controls = null, JsonArray? Constraints = null)
{
    public static readonly string[] ControlActions = ["cycle", "toggle", "rotate", "flipX", "flipY"];
    public const int MaxControls = 40;

    public static readonly string[] Scales = ["annotation", "model"];
    public static readonly string[] ItemTypes = ["line", "rect", "polyline", "circle", "arc", "text", "table"];
    public const int MaxItems = 4000;
    /// <summary>A symbol's reach from its insertion point (mm): a model symbol up to 100 m, an annotation one up to a metre of paper.</summary>
    public const double MaxReach = 100_000;

    /// <summary>The categories offered (any other text is taken too: the user's own).</summary>
    public static readonly string[] Categories = ["annotation", "north", "section", "elevation", "level", "grid", "callout", "revision", "break", "furniture", "sanitary", "electrical", "fire", "landscape", "other"];

    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["scale"] = Scale, ["category"] = Category, ["items"] = Items.DeepClone(),
            ["attributes"] = new JsonArray(Attributes.Select(a => (JsonNode)a.ToJson()).ToArray()),
        };
        if (Layers is { Count: > 0 }) o["layers"] = Layers.DeepClone();
        if (Controls is { Count: > 0 }) o["controls"] = Controls.DeepClone();
        if (Constraints is { Count: > 0 }) o["constraints"] = Constraints.DeepClone();
        if (Description is { Length: > 0 }) o["description"] = Description;
        return o;
    }

    /// <summary>A definition as kept; null when it is not one.</summary>
    public static SymbolDef? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        var scale = (string?)o["scale"] is "model" ? "model" : "annotation";
        var category = (string?)o["category"] is { Length: > 0 } c ? c : "other";
        var attrs = (o["attributes"] as JsonArray ?? []).Select(SymbolAttribute.From).OfType<SymbolAttribute>().ToList();
        return new(scale, category, o["items"] is JsonArray items ? (JsonArray)items.DeepClone() : [], attrs, (string?)o["description"],
            o["layers"] is JsonArray { Count: > 0 } layers ? (JsonArray)layers.DeepClone() : null,
            o["controls"] is JsonArray { Count: > 0 } controls ? (JsonArray)controls.DeepClone() : null,
            o["constraints"] is JsonArray { Count: > 0 } cons ? (JsonArray)cons.DeepClone() : null);
    }

    /// <summary>The constraints whose references all name an item there is (an item's index and a part); the others left out.</summary>
    static JsonArray? KeptConstraints(JsonNode? n, int items)
    {
        if (n is not JsonArray list) return null;
        var o = new JsonArray();
        foreach (var c in list.OfType<JsonObject>())
            if ((string?)c["kind"] is { Length: > 0 } && c["refs"] is JsonArray { Count: > 0 } refs
                && refs.All(r => r is JsonObject ro && Json.Number(ro["item"]) is { } i && i >= 0 && i < items && i == Math.Floor(i) && (string?)ro["part"] is { Length: > 0 }))
                o.Add((JsonNode)c.DeepClone());
        return o.Count > 0 ? o : null;
    }

    /// <summary>A symbol's controls as a command gives them, checked one by one (an empty list is none).</summary>
    public static JsonArray? CheckControls(JsonNode? n)
    {
        if (n == null) return null;
        if (n is not JsonArray list) throw new CommandException("A symbol's controls are a list.");
        if (list.Count > MaxControls) throw new CommandException($"A symbol has at most {MaxControls} controls.");
        var o = new JsonArray();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i] is not JsonObject c) throw new CommandException($"Control {i + 1} is not an object.");
            var id = (string?)c["id"] is { Length: > 0 } cid ? cid : $"c{i + 1}";
            if (!ids.Add(id)) throw new CommandException($"The control „{id}” is there twice.");
            if (c["at"] is not JsonArray { Count: 2 } at || Json.Number(at[0]) is not { } x || Json.Number(at[1]) is not { } y || !double.IsFinite(x) || !double.IsFinite(y) || Math.Abs(x) > MaxReach || Math.Abs(y) > MaxReach)
                throw new CommandException($"Control {i + 1} needs its point as [x, y] (mm).");
            var action = (string?)c["action"];
            if (action == null || !ControlActions.Contains(action)) throw new CommandException($"Control {i + 1} does one of {string.Join(", ", ControlActions)}.");
            var attr = ((string?)c["attr"])?.Trim();
            if (action is "cycle" or "toggle" && attr is not { Length: > 0 }) throw new CommandException($"Control {i + 1} names the attribute it sets.");
            if (action == "cycle" && (c["values"] is not JsonArray { Count: >= 2 } vs || vs.Any(v => v is not JsonValue)))
                throw new CommandException($"Control {i + 1} cycles through two values at least.");
            if (action == "rotate" && c["angle"] != null && (Json.Number(c["angle"]) is not { } deg || !double.IsFinite(deg)))
                throw new CommandException($"Control {i + 1} turns by an angle in degrees.");
            var k = new JsonObject { ["id"] = id, ["at"] = new JsonArray(x, y), ["action"] = action };
            if (((string?)c["label"])?.Trim() is { Length: > 0 } label) k["label"] = label.Length > 40 ? label[..40] : label;
            if (attr is { Length: > 0 } && action is "cycle" or "toggle") k["attr"] = attr;
            if (action == "cycle") k["values"] = new JsonArray([.. ((JsonArray)c["values"]!).Select(v => (JsonNode)v!.ToString())]);
            if (action == "rotate") k["angle"] = Json.Number(c["angle"]) ?? 90;
            o.Add((JsonNode)k);
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>A definition as a command gives it, checked item by item; what is not a symbol's is refused with why.</summary>
    public static SymbolDef Parse(JsonNode? n)
    {
        if (n is not JsonObject o) throw new CommandException("A symbol is an object: its scale, category and items.");
        if (o["scale"] is { } s && !Scales.Contains((string?)s)) throw new CommandException("A symbol's scale is annotation (paper mm) or model (the building's mm).");
        var items = o["items"] as JsonArray ?? throw new CommandException("A symbol needs its items (a list).");
        if (items.Count == 0) throw new CommandException("A symbol draws something: it needs one item at least.");
        if (items.Count > MaxItems) throw new CommandException($"A symbol has at most {MaxItems} items.");
        var checkedItems = new JsonArray();
        for (var i = 0; i < items.Count; i++) checkedItems.Add((JsonNode)CheckItem(items[i], i + 1));
        var attrs = new List<SymbolAttribute>();
        foreach (var a in o["attributes"] as JsonArray ?? [])
        {
            var attr = SymbolAttribute.From(a) ?? throw new CommandException("An attribute is {key, label?, default?}: its key letters, digits and _ only.");
            if (attrs.Any(x => x.Key.Equals(attr.Key, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"The attribute „{attr.Key}” is there twice.");
            attrs.Add(attr);
        }
        var d = From(o)!;
        return d with { Items = checkedItems, Attributes = attrs, Category = d.Category.Length > 40 ? d.Category[..40] : d.Category, Controls = CheckControls(o["controls"]), Constraints = KeptConstraints(o["constraints"], checkedItems.Count) };
    }

    static JsonObject CheckItem(JsonNode? n, int index)
    {
        if (n is not JsonObject item) throw new CommandException($"Item {index} is not an object.");
        var type = (string?)item["type"];
        if (type == null || !ItemTypes.Contains(type)) throw new CommandException($"Item {index} is not a kind of item ({string.Join(", ", ItemTypes)}).");
        double Num(string k)
        {
            if (Json.Number(item[k]) is not { } v || !double.IsFinite(v)) throw new CommandException($"Item {index} ({type}) needs its {k} (mm).");
            if (Math.Abs(v) > MaxReach) throw new CommandException($"Item {index} ({type}) reaches too far ({k}).");
            return v;
        }
        void Pt(JsonNode? p, string k)
        {
            if (p is not JsonArray { Count: 2 } a || Json.Number(a[0]) is not { } x || Json.Number(a[1]) is not { } y || !double.IsFinite(x) || !double.IsFinite(y))
                throw new CommandException($"Item {index} ({type}) needs its {k} as [x, y] (mm).");
            if (Math.Abs(x) > MaxReach || Math.Abs(y) > MaxReach) throw new CommandException($"Item {index} ({type}) reaches too far.");
        }
        switch (type)
        {
            case "line": Pt(item["a"], "a"); Pt(item["b"], "b"); break;
            case "rect":
                Num("x"); Num("y");
                if (Num("w") <= 0 || Num("h") <= 0) throw new CommandException($"Item {index} (rect) has a width and a height above 0.");
                break;
            case "polyline":
                if (item["pts"] is not JsonArray { Count: >= 2 } pts) throw new CommandException($"Item {index} (polyline) needs two points at least.");
                foreach (var p in pts) Pt(p, "points");
                ItemArcs.Check(item, index, pts.Count);
                break;
            case "circle":
                Pt(item["c"], "centre");
                if (Num("r") <= 0) throw new CommandException($"Item {index} (circle) has a radius above 0.");
                break;
            case "arc":
                Pt(item["c"], "centre");
                if (Num("r") <= 0) throw new CommandException($"Item {index} (arc) has a radius above 0.");
                Num("start"); Num("end");
                break;
            case "table":
                Pt(item["at"], "at");
                if (item["table"] is not JsonObject t || t["rows"] is not JsonArray { Count: > 0 } rows || t["cols"] is not JsonArray { Count: > 0 } cols)
                    throw new CommandException($"Item {index} (table) needs its table: its rows and columns.");
                if (rows.Count > DraftingTables.MaxRows || cols.Count > DraftingTables.MaxCols) throw new CommandException($"Item {index} (table) has too many rows or columns.");
                break;
            case "text":
                Pt(item["at"], "at");
                if (item["text"] is not JsonValue) throw new CommandException($"Item {index} (text) needs its text.");
                if (item["h"] is { } th && Json.Number(th) is not (> 0 and <= 10_000)) throw new CommandException($"Item {index} (text): a height is above 0.");
                break;
        }
        if (item["dash"] is JsonArray dash && dash.Any(x => Json.Number(x) is not (> 0 and < 1000))) throw new CommandException($"Item {index}: a dash is lengths above 0 (mm).");
        return (JsonObject)item.DeepClone();
    }
}

/// <summary>A field an instance of a symbol fills: its key (<c>{attr.key}</c>), its label and its default.</summary>
public sealed record SymbolAttribute(string Key, string Label, string Default)
{
    public JsonObject ToJson() => new() { ["key"] = Key, ["label"] = Label, ["default"] = Default };

    public static SymbolAttribute? From(JsonNode? n)
    {
        if (n is not JsonObject o || ((string?)o["key"])?.Trim() is not { Length: > 0 and <= 40 } key || !key.All(c => char.IsLetterOrDigit(c) || c == '_')) return null;
        return new(key, ((string?)o["label"])?.Trim() is { Length: > 0 } l ? l : key, o["default"]?.ToString() ?? "");
    }
}
