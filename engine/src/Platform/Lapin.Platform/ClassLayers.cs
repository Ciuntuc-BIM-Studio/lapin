using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Layers named by IFC class (docs/plan-bimify.md stage 2, decision 1400; in-app idea #232): a model element may sit on a layer
/// (its <c>layer</c> attribute, one of the project's drafting layers, <see cref="DraftLayers"/>), which the IFC export writes as an
/// IfcPresentationLayerAssignment and the import reads back. The project's mapping IFC class → layer name (<see cref="Key"/>; none
/// stored: <see cref="Defaults"/>) is the user's: edited in Studio → BIM → Layers by IFC class, read from and written to a CSV file of
/// <c>IfcClass,Layer name</c> lines. <see cref="Apply"/> moves elements to their class's layer (creating the layers missing), leaving
/// their class and everything else as it was; a class the mapping does not name keeps its layer. A layer switched off hides its
/// elements in every view (<see cref="HiddenLayers"/>).
/// </summary>
public static class ClassLayers
{
    /// <summary>The project's mapping: <c>[{class, layer}]</c>; absent, the defaults.</summary>
    public const string Key = "classLayers";
    /// <summary>An element's layer: a name of the project's drafting layers.</summary>
    public const string ElementKey = "layer";

    /// <summary>The mapping Lapin gives: the plain English plural of the IFC class (the idea's own list, with the other building elements).</summary>
    public static readonly IReadOnlyList<(string Class, string Layer)> Defaults =
    [
        (IfcClass.Wall, "Walls"), (IfcClass.Slab, "Slabs"), (IfcClass.Door, "Doors"), (IfcClass.Window, "Windows"), (IfcClass.Roof, "Roofs"),
        (IfcClass.Column, "Columns"), (IfcClass.Beam, "Beams"), ("IfcMember", "Members"), ("IfcPlate", "Plates"), (IfcClass.Stair, "Stairs"),
        ("IfcRailing", "Railings"), ("IfcCovering", "Coverings"), ("IfcCurtainWall", "Curtain walls"), (IfcClass.Footing, "Footings"),
        ("IfcFurniture", "Furniture"), ("IfcFurnishingElement", "Furniture"),
    ];

    const int MaxName = 64;
    static readonly Regex ClassName = new("^Ifc[A-Za-z0-9]+$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>
    /// The class an element is filed under: the class the IFC export writes it as (<see cref="IfcReclass.WrittenClass"/>: the one
    /// chosen for it or its type, an MEP box written as an outlet; else what it is classed as), a group's class, IfcWallStandardCase as IfcWall.
    /// </summary>
    public static string? ClassOf(IModelView m, Entity e)
    {
        var cls = e.Class == Groups.Class ? ClassedGroups.ClassOf(m, e) : IfcReclass.WrittenClass(m, e);
        return cls switch { "IfcWallStandardCase" or "IfcWallElementedCase" => IfcClass.Wall, "IfcSlabStandardCase" or "IfcSlabElementedCase" => IfcClass.Slab, _ => cls };
    }

    /// <summary>The project's mapping, in its order: its own when it stores one, else <see cref="Defaults"/>.</summary>
    public static List<(string Class, string Layer)> Map(IModelView m) =>
        Spatial.Project(m)?.Attrs[Key] is JsonArray rows ? Read(rows) : [.. Defaults];

    /// <summary>Whether the project keeps a mapping of its own.</summary>
    public static bool Custom(IModelView m) => Spatial.Project(m)?.Attrs[Key] is JsonArray;

    /// <summary>The layer a class goes to, or null when the mapping does not name it.</summary>
    public static string? LayerFor(IReadOnlyList<(string Class, string Layer)> map, string? cls) =>
        cls == null ? null : map.FirstOrDefault(x => string.Equals(x.Class, cls, StringComparison.OrdinalIgnoreCase)).Layer;

    /// <summary>Rows read tolerantly: a class of IFC's form and a layer name (trimmed, 64 characters at most); the first row of a class wins.</summary>
    public static List<(string Class, string Layer)> Read(JsonArray rows)
    {
        var o = new List<(string, string)>();
        foreach (var row in rows.OfType<JsonObject>())
            if (Row((string?)(row["class"] as JsonValue), (string?)(row["layer"] as JsonValue)) is { } r && o.All(x => !string.Equals(x.Item1, r.Class, StringComparison.OrdinalIgnoreCase))) o.Add(r);
        return o;
    }

    static (string Class, string Layer)? Row(string? cls, string? layer)
    {
        cls = cls?.Trim();
        layer = layer?.Trim();
        if (string.IsNullOrEmpty(cls) || string.IsNullOrEmpty(layer) || !ClassName.IsMatch(cls) || layer.Length > MaxName) return null;
        // IFC writes its class names in capitals in a file (IFCWALL): read in IFC's own casing where Lapin knows the class.
        var known = Defaults.Select(d => d.Class).FirstOrDefault(d => string.Equals(d, cls, StringComparison.OrdinalIgnoreCase));
        return (known ?? cls, layer);
    }

    /// <summary>
    /// A CSV file's mapping: one <c>IfcClass,Layer name</c> a line (a semicolon or a tab parts them too, a name may be quoted), blank
    /// lines, <c>#</c> comments and a heading line skipped; the lines it does not read counted in <paramref name="skipped"/>.
    /// </summary>
    public static List<(string Class, string Layer)> ParseCsv(string text, out int skipped)
    {
        var o = new List<(string, string)>();
        skipped = 0;
        var first = true;
        foreach (var raw in text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var line = raw.Trim().TrimStart('﻿');
            if (line.Length == 0 || line.StartsWith('#')) continue;
            var cells = Cells(line);
            var r = cells.Count >= 2 ? Row(cells[0], cells[1]) : null;
            // A heading ("IFC class,Layer") is no row.
            if (r == null && first) { first = false; continue; }
            first = false;
            if (r is not { } row) { skipped++; continue; }
            if (o.All(x => !string.Equals(x.Item1, row.Class, StringComparison.OrdinalIgnoreCase))) o.Add(row);
        }
        return o;
    }

    /// <summary>A line's cells: parted by a comma, else a semicolon, else a tab; a cell in double quotes may hold any of them ("" a quote).</summary>
    static List<string> Cells(string line)
    {
        var sep = line.Contains(',') ? ',' : line.Contains(';') ? ';' : '\t';
        var cells = new List<string>();
        var b = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { b.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else b.Append(c);
            }
            else if (c == '"' && b.ToString().Trim().Length == 0) { b.Clear(); quoted = true; }
            else if (c == sep) { cells.Add(b.ToString()); b.Clear(); }
            else b.Append(c);
        }
        cells.Add(b.ToString());
        return cells;
    }

    /// <summary>The mapping as a CSV file: a heading, then <c>IfcClass,Layer name</c> a line (a name holding a comma or a quote quoted).</summary>
    public static string ToCsv(IEnumerable<(string Class, string Layer)> map)
    {
        var b = new StringBuilder("IFC class,Layer\n");
        foreach (var (cls, layer) in map)
            b.Append(cls).Append(',').Append(layer.IndexOfAny([',', '"', ';']) >= 0 ? $"\"{layer.Replace("\"", "\"\"")}\"" : layer).Append('\n');
        return b.ToString();
    }

    static JsonArray ToJson(IEnumerable<(string Class, string Layer)> map) =>
        new([.. map.Select(x => (JsonNode)new JsonObject { ["class"] = x.Class, ["layer"] = x.Layer })]);

    /// <summary>The project's mapping made <paramref name="map"/> (null: back to Lapin's defaults).</summary>
    public static void SetMap(IEdit edit, IReadOnlyList<(string Class, string Layer)>? map)
    {
        var project = Spatial.Project(edit.Model) ?? throw new CommandException("There is no project.");
        var attrs = project.CloneAttrs();
        if (map == null) attrs.Remove(Key); else attrs[Key] = ToJson(map);
        edit.Replace(project.With(attrs: attrs));
    }

    /// <summary>The layers among <paramref name="names"/> the project's drafting layers do not hold yet, added (shown, unlocked, Lapin's pen); their names.</summary>
    public static List<string> Ensure(IEdit edit, IEnumerable<string> names)
    {
        var project = Spatial.Project(edit.Model) ?? throw new CommandException("There is no project.");
        var attrs = project.CloneAttrs();
        var stored = attrs[DraftLayers.Key] as JsonArray ?? [];
        var have = DraftLayers.Stored(attrs).Select(o => ((string?)o["name"])?.Trim()).OfType<string>().Append(DraftLayers.Zero).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = new List<string>();
        foreach (var name in names.Select(n => n.Trim()).Where(n => n.Length is > 0 and <= MaxName).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (!have.Add(name)) continue;
            stored.Add((JsonNode)new JsonObject
            {
                ["name"] = name, ["color"] = DraftLayers.DefaultColor, ["weight"] = DraftLayers.DefaultWeight, ["lineType"] = "continuous", ["visible"] = true, ["locked"] = false,
            });
            added.Add(name);
        }
        if (added.Count == 0) return added;
        attrs[DraftLayers.Key] = stored.DeepClone();
        edit.Replace(project.With(attrs: attrs));
        return added;
    }

    /// <summary>A layer's name as the project holds it (its own casing), or the name given when it holds none of it.</summary>
    static string Canonical(IModelView m, string name) =>
        DraftLayers.Stored(Spatial.Project(m)?.Attrs).Select(o => ((string?)o["name"])?.Trim()).FirstOrDefault(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) ?? name;

    /// <summary>What <see cref="Apply"/> did: how many elements moved, how many each layer took, the layers it made.</summary>
    public sealed record Applied(int Moved, IReadOnlyDictionary<string, int> ByLayer, IReadOnlyList<string> Created, int Unmapped);

    /// <summary>
    /// The elements <paramref name="ids"/> (null: every element of the model) moved to their class's layer, the layers missing made;
    /// only the layer changes. An element whose class the mapping does not name, a type, an annotation or a spatial element stays as it is.
    /// </summary>
    public static Applied Apply(IEdit edit, IEnumerable<string>? ids)
    {
        var m = edit.Model;
        var map = Map(m);
        var targets = new List<(Entity E, string Layer)>();
        var unmapped = 0;
        var elements = ids == null ? m.Entities.Where(e => Filed(m, e)) : ids.Distinct().Select(m.Get).OfType<Entity>().Where(e => Filed(m, e));
        foreach (var e in elements.ToList())
        {
            if (LayerFor(map, ClassOf(m, e)) is { } layer) targets.Add((e, layer));
            else unmapped++;
        }
        var created = Ensure(edit, targets.Select(t => t.Layer));
        var byLayer = new Dictionary<string, int>();
        var moved = 0;
        foreach (var (e, raw) in targets)
        {
            var layer = Canonical(edit.Model, raw);
            byLayer[layer] = byLayer.GetValueOrDefault(layer) + 1;
            if (edit.Model.Get(e.Id) is not { } now || now.Str(ElementKey) == layer) continue;
            var attrs = now.CloneAttrs();
            attrs[ElementKey] = layer;
            edit.Replace(now.With(attrs: attrs));
            moved++;
        }
        return new(moved, byLayer, created, unmapped);
    }

    /// <summary>The elements <paramref name="ids"/> put on <paramref name="layer"/> (made when missing); null or empty takes them off any layer.</summary>
    public static int SetLayer(IEdit edit, IEnumerable<string> ids, string? layer)
    {
        layer = layer?.Trim();
        if (layer is { Length: > MaxName }) throw new CommandException($"A layer's name is {MaxName} characters at most.");
        if (layer is { Length: > 0 }) { Ensure(edit, [layer]); layer = Canonical(edit.Model, layer); }
        var n = 0;
        foreach (var id in ids.Distinct())
        {
            if (edit.Model.Get(id) is not { } e || !Filed(edit.Model, e) && e.Class != Groups.Class) continue;
            if ((e.Str(ElementKey) ?? "") == (layer ?? "")) continue;
            var attrs = e.CloneAttrs();
            if (layer is { Length: > 0 }) attrs[ElementKey] = layer; else attrs.Remove(ElementKey);
            edit.Replace(e.With(attrs: attrs));
            n++;
        }
        return n;
    }

    /// <summary>Whether an element is one a layer files: an element in the spatial structure (not an annotation, an opening or a space) or a classed group.</summary>
    static bool Filed(IModelView m, Entity e) =>
        e.Class == Groups.Class ? ClassedGroups.Is(m, e)
        : e.Class.StartsWith("Ifc", StringComparison.Ordinal) && e.Class is not (IfcClass.Annotation or IfcClass.OpeningElement or IfcClass.Space or IfcClass.Grid
            or IfcClass.Project or IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey) && Spatial.StoreyOf(m, e.Id) != null;

    /// <summary>The names of the project's layers switched off (their elements hidden in every view); empty when none.</summary>
    public static HashSet<string> HiddenLayers(IModelView m)
    {
        var o = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var l in DraftLayers.Stored(Spatial.Project(m)?.Attrs))
            if (l["visible"] is JsonValue v && v.TryGetValue<bool>(out var b) && !b && (string?)l["name"] is { } name) o.Add(name.Trim());
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        // The project's mapping: {rows: [{class, layer}], custom, csv, defaults}.
        r.Query("layers.classMap", (q, _) =>
        {
            var map = Map(q.Model);
            var used = q.Model.Entities.Select(e => e.Str(ElementKey)).OfType<string>().GroupBy(x => x, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
            return new JsonObject
            {
                ["rows"] = ToJson(map), ["custom"] = Custom(q.Model), ["csv"] = ToCsv(map), ["defaults"] = ToJson(Defaults),
                ["used"] = new JsonObject([.. used.Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Value))]),
            };
        });

        // The mapping set: {rows: [{class, layer}]} or {csv: "IfcWall,Walls\n…"}, or {reset: true} back to Lapin's. Elements already on a layer stay there.
        r.Command("layers.setClassMap", "IFC class layers", (ctx, a) =>
        {
            if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) { SetMap(ctx, null); return new JsonObject { ["rows"] = ToJson(Defaults) }; }
            var skipped = 0;
            var map = (string?)a["csv"] is { } csv ? ParseCsv(csv, out skipped)
                : a["rows"] is JsonArray rows ? Read(rows)
                : throw new CommandException("Give the mapping: its rows, or a CSV file's text.");
            if (map.Count == 0) throw new CommandException("No line reads as „IfcClass,Layer name”.");
            SetMap(ctx, map);
            return new JsonObject { ["rows"] = ToJson(map), ["skipped"] = skipped };
        });

        // Elements moved to their IFC class's layer: {ids?} (none: every element) → {moved, byLayer, created, unmapped}.
        r.Command("layers.fromClasses", "Layers from IFC classes", (ctx, a) =>
        {
            var ids = a["ids"] is JsonArray ? Args.Ids(a).ToList() : null;
            var done = Apply(ctx, ids);
            return ToJson(done);
        });

        // Elements put on a layer by name (made when missing), or off every layer with none: {ids, layer}.
        r.Command("layers.set", "Move to layer", (ctx, a) =>
        {
            var n = SetLayer(ctx, Args.Ids(a), (string?)a["layer"]);
            return new JsonObject { ["moved"] = n };
        });
    }

    /// <summary>What <see cref="Apply"/> did, as a command answers it.</summary>
    public static JsonObject ToJson(Applied done)
    {
        var by = new JsonObject();
        foreach (var (k, v) in done.ByLayer.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)) by[k] = v;
        return new JsonObject { ["moved"] = done.Moved, ["byLayer"] = by, ["created"] = new JsonArray([.. done.Created.Select(c => (JsonNode)c)]), ["unmapped"] = done.Unmapped };
    }
}
