using System.Text.Json.Nodes;
using Lapin.Drawing.Hatch;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// Another program's 2D drawing as Lapin's drafting (<see cref="IDraftingImport"/>; decision 882, A4: Archicad's 2D): shapes
/// (<see cref="Drafts.Predefined"/>), hatches, texts and dimensions written as the drafting tools and the DXF import write them,
/// each with the id it is given, its own colour, pen and line type where the program gave one, and the caller's attributes.
/// </summary>
public sealed class DraftingImport : IDraftingImport
{
    public void Rescale(ICommandContext ctx, IReadOnlyList<string> ids, Vec2 centre, double factor) => DraftCommands.Rescale(ctx, ids, centre, factor);

    public string Layer(IEdit edit, string name, string? color = null, double? weight = null, string? lineType = null)
    {
        var layers = Drafts.Layers(edit.Model).ToList();
        if (layers.Any(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase))) return layers.First(l => l.Name.Equals(name, StringComparison.OrdinalIgnoreCase)).Name;
        layers.Add(new CadLayer(name, color ?? "#18181b", Math.Clamp(weight ?? 0.25, Drafts.MinWeight, Drafts.MaxWeight), lineType ?? "continuous"));
        var project = Spatial.Project(edit.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        attrs[DraftLayers.Key] = new JsonArray(layers.Select(l => (JsonNode)l.ToJson()).ToArray());
        edit.Replace(project.With(attrs: attrs));
        return name;
    }

    static JsonObject Attrs(string viewId, string layer, DraftStyle style, JsonObject? extra)
    {
        var a = new JsonObject { ["viewId"] = viewId, ["layer"] = layer };
        if (style.Color != null) a["color"] = style.Color;
        if (style.Weight is { } w && w > 0) a["weight"] = Math.Round(Math.Clamp(w, Drafts.MinWeight, Drafts.MaxWeight), 3);
        if (style.LineType is { Length: > 0 } lt && lt != "continuous") a["lineType"] = lt;
        foreach (var (k, v) in extra ?? []) a[k] = v?.DeepClone();
        return a;
    }

    static Entity Put(IEdit edit, Entity e)
    {
        if (edit.Model.Get(e.Id) != null) edit.Remove(e.Id);
        edit.Add(e);
        return e;
    }

    public Entity? Curve(IEdit edit, string id, string viewId, DraftCurve c, string layer, DraftStyle style, JsonObject? extra = null)
    {
        Shape? shape = c.Kind switch
        {
            "line" when c.Points.Count >= 2 && (c.Points[1] - c.Points[0]).Length > 1e-9 => new Line(c.Points[0], c.Points[1]),
            "polyline" when c.Points.Count >= 2 => new Polyline(c.Points, c.Closed && c.Points.Count >= 3, c.Bulges),
            "circle" when c.Radius > 1e-9 => new Circle(c.Centre, c.Radius),
            "arc" when c.Radius > 1e-9 => new Arc(c.Centre, c.Radius, c.Start, c.End),
            "ellipse" when c.Radius > 1e-9 => new Ellipse(c.Centre, new Vec2(Math.Cos(c.Angle), Math.Sin(c.Angle)) * c.Radius, c.Ratio, c.Start, c.End),
            _ => null,
        };
        if (shape == null) return null;
        var attrs = Attrs(viewId, layer, style, extra);
        attrs["shape"] = shape.ToJson();
        var word = shape switch { Line => "Line", Polyline { Closed: true } => "Polygon", Polyline => "Polyline", Circle => "Circle", Arc => "Arc", _ => "Ellipse" };
        return Put(edit, new Entity(id, IfcClass.Annotation, word, attrs, Drafts.Predefined));
    }

    public Entity? Hatch(IEdit edit, string id, string viewId, IReadOnlyList<IReadOnlyList<Vec2>> loops, string pattern, double angleDeg, string layer, DraftStyle style, JsonObject? extra = null)
    {
        var kept = loops.Where(l => l.Count >= 3).ToList();
        if (kept.Count == 0) return null;
        var attrs = Attrs(viewId, layer, style, extra);
        attrs["hatch"] = new JsonObject
        {
            ["pattern"] = pattern, ["scale"] = 1, ["angle"] = Math.Round(angleDeg, 4),
            ["loops"] = new JsonArray(kept.Select(l => (JsonNode)new JsonArray(l.Select(q => (JsonNode)new JsonArray(Math.Round(q.X, 9), Math.Round(q.Y, 9))).ToArray())).ToArray()),
        };
        return Put(edit, new Entity(id, IfcClass.Annotation, $"Hatch {pattern}", attrs, Drafts.Predefined));
    }

    public Entity? Text(IEdit edit, string id, string viewId, Vec2 at, string text, double heightMm, double angleDeg, string align, string layer, DraftStyle style, JsonObject? extra = null)
    {
        if (text.Trim().Length == 0) return null;
        var attrs = Attrs(viewId, layer, style with { Weight = null, LineType = null }, extra);
        attrs.Remove("color");
        attrs["at"] = new JsonArray(Math.Round(at.X, 9), Math.Round(at.Y, 9));
        attrs["text"] = text;
        attrs["angle"] = Math.Round(angleDeg, 4);
        if (align is "center" or "right") attrs["align"] = align;
        var overrides = new JsonObject { ["height"] = Math.Round(heightMm, 3) };
        if (style.Color != null) overrides["color"] = style.Color;
        attrs["overrides"] = overrides;
        return Put(edit, new Entity(id, IfcClass.Annotation, text.Length > 24 ? text[..24] + "…" : text, attrs, "TEXT"));
    }

    public Entity? Dimension(IEdit edit, string id, string viewId, IReadOnlyList<Vec2> points, Vec2 at, Vec2? dir, string layer, DraftStyle style, JsonObject? extra = null)
    {
        if (points.Count < 2) return null;
        var attrs = Attrs(viewId, layer, style with { LineType = null }, extra);
        attrs["at"] = new JsonArray(at.X, at.Y);
        Dimensions.Write(attrs, [.. points.Select(p => (p, (DimEndRef?)null))]);
        if (dir is { } d && d.Length > 1e-12) attrs["dir"] = new JsonArray(d.Normalized().X, d.Normalized().Y);
        return Put(edit, new Entity(id, IfcClass.Annotation, "Dimension", attrs, "DIMENSION"));
    }

    /// <summary>Words in a fill's name and the built-in pattern they name, most particular first.</summary>
    static readonly (string Word, string Pattern)[] Words =
    [
        ("roof tile", "ROOF_TILES"), ("reinforced", "RCONCRETE"), ("concrete block", "BLOCK"), ("brick", "BRICK"), ("masonry", "MASONRY"), ("block", "BLOCK"),
        ("concrete", "CONCRETE"), ("insulation", "INSULATION"), ("foam", "FOAMBOARD"), ("mineral wool", "INSULATION"), ("gypsum", "GYPSUM"), ("plaster", "GYPSUM"),
        ("earth", "EARTH"), ("soil", "EARTH"), ("ground", "EARTH"), ("gravel", "GRAVEL"), ("sand", "SAND"), ("timber", "WOOD"), ("wood", "WOOD"), ("board", "BOARDS"),
        ("stone", "STONE"), ("tile", "TILES"), ("grid", "TILES"), ("square", "TILES"), ("steel", "STEEL"), ("metal", "STEEL"), ("grass", "GRASS"), ("asphalt", "ASPHALT"),
        ("cross", "CROSS"), ("horizontal", "HORIZONTAL"), ("vertical", "VERTICAL"), ("solid", "SOLID"),
    ];

    public string Pattern(IModelView m, string fillName)
    {
        var name = fillName.Trim();
        if (name.Length > 0 && HatchLibrary.Find(name, DraftingResources.Patterns(m)) is { } own) return own.Name;
        var low = name.ToLowerInvariant();
        foreach (var (word, pattern) in Words) if (low.Contains(word)) return pattern;
        return "LINES45";
    }
}
