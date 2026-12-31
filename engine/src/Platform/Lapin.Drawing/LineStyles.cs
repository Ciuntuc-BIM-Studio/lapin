using System.Text.Json.Nodes;

namespace Lapin.Drawing;

/// <summary>A line's style: a pen (1–16), a colour, a pattern (solid, dashed, hidden, center, dotted). Absent fields come from the next level.</summary>
public sealed record LineStyleSpec(int? Pen = null, string? Color = null, string? Pattern = null)
{
    /// <summary>A weight on paper (mm) in place of a pen (an element's line overridden in a view, decision 718); null: its pen's.</summary>
    public double? Weight { get; init; }

    public static LineStyleSpec? From(JsonNode? n) => n is JsonObject o
        ? new LineStyleSpec(Lapin.Model.Json.Number(o["pen"]) is { } p ? (int)p : null, (string?)o["color"], (string?)o["pattern"] ?? (string?)o["lineType"])
            { Weight = Lapin.Model.Json.Number(o["weight"]) is { } w && w > 0 && double.IsFinite(w) ? w : null }
        : null;
    public bool Empty => Pen == null && Color == null && Pattern == null && Weight == null;
}

/// <summary>A line as resolved: paper width (mm), colour, dashes (paper mm; empty: solid). Null fields: the drawing's own pen.</summary>
public sealed record ResolvedLine(double? WidthMm = null, string? Color = null, double[]? Dash = null)
{
    /// <summary>The complex line type the line is laid with (decision 1110: texts, marks or a run along it); null: its dashes alone.</summary>
    public LineTypeDef? Complex { get; init; }
}

/// <summary>
/// Line styles, as in Revit (the old Lapin's): a pen table (pens 1–16, paper
/// mm per scale), the project's object styles (each category's cut,
/// projection, hidden, overhead and beyond lines), a view's override by
/// category and by element, the object styles' All categories row under its
/// own category's. The narrowest wins, field by field. Nothing
/// styled resolves to nothing: the drawing keeps its default pens.
/// </summary>
public static class LineStyles
{
    public static readonly string[] Roles = LineRole.All;
    public static readonly string[] Patterns = ["solid", "dashed", "hidden", "center", "dotted"];
    /// <summary>
    /// The object styles' row for every category at once (report #76, decision 1300): what a role's lines take where their
    /// category's own row says nothing (Finland's overhead lines dash-dot for stairs, beams and all else), lines of no category too.
    /// </summary>
    public const string AllCategories = "all";
    public const int PenCount = 16;

    /// <summary>ISO 128 widths, then on in the same ratio (√2).</summary>
    static readonly double[] Iso = [0.1, 0.13, 0.18, 0.25, 0.35, 0.5, 0.7, 1, 1.4, 2, 2.8, 4, 5.6, 8, 11, 16, 22, 32];
    static readonly int[] DefaultScales = [20, 50, 100, 200];
    /// <summary>Pen n at 1:100 is the nth ISO width (pen 5 = 0.35 mm); one step heavier at 1:50, two at 1:20, one finer at 1:200.</summary>
    static readonly Dictionary<int, int> Shift = new() { [20] = 2, [50] = 1, [100] = 0, [200] = -1 };

    public sealed record PenTable(IReadOnlyList<int> Scales, IReadOnlyList<IReadOnlyList<double>> Widths);

    public static PenTable DefaultPenTable() => new(DefaultScales,
        Enumerable.Range(0, PenCount).Select(i => (IReadOnlyList<double>)DefaultScales.Select(s => Iso[Math.Clamp(i + Shift[s], 0, Iso.Length - 1)]).ToList()).ToList());

    /// <summary>A project's pen table ({scales, widths: 16 rows of one width per scale}); null when it is not one.</summary>
    public static PenTable? ReadTable(JsonNode? n)
    {
        if (n is not JsonObject o || o["scales"] is not JsonArray sc || o["widths"] is not JsonArray w || w.Count != PenCount) return null;
        var scales = sc.Select(x => (int)(Lapin.Model.Json.Number(x) ?? 0)).ToList();
        if (scales.Count == 0 || scales.Any(x => x <= 0)) return null;
        var rows = w.Select(r => r is JsonArray ra && ra.Count == scales.Count ? ra.Select(x => Lapin.Model.Json.Number(x) ?? 0.25).ToList() : null).ToList();
        return rows.Any(r => r == null) ? null : new PenTable(scales, rows.Select(r => (IReadOnlyList<double>)r!).ToList());
    }

    public static JsonObject ToJson(PenTable t) => new()
    {
        ["scales"] = new JsonArray(t.Scales.Select(x => (JsonNode)x).ToArray()),
        ["widths"] = new JsonArray(t.Widths.Select(r => (JsonNode)new JsonArray(r.Select(x => (JsonNode)x).ToArray())).ToArray()),
    };

    /// <summary>Pen <paramref name="pen"/>'s width at 1:<paramref name="scale"/> (paper mm), at the nearest listed scale.</summary>
    public static double PenWidth(PenTable t, int pen, double scale)
    {
        var row = t.Widths[Math.Clamp(pen, 1, PenCount) - 1];
        var best = 0;
        for (var i = 1; i < t.Scales.Count; i++)
            if (Math.Abs(Math.Log(t.Scales[i] / scale)) < Math.Abs(Math.Log(t.Scales[best] / scale))) best = i;
        return row[best];
    }

    /// <summary>Dash patterns on paper (mm); solid: none.</summary>
    public static double[] DashOf(string? pattern) => Dashes.Of(pattern);

    /// <summary>The category of an IFC class in drawings (walls, slabs, roofs…), or null.</summary>
    public static string? CategoryOf(string ifcClass) => ifcClass.ToUpperInvariant() switch
    {
        "IFCWALL" or "IFCWALLSTANDARDCASE" or "IFCCURTAINWALL" => "walls",
        "IFCSLAB" => "slabs",
        "IFCROOF" => "roofs",
        "IFCCOLUMN" => "columns",
        "IFCBEAM" or "IFCMEMBER" => "beams",
        "IFCDOOR" => "doors",
        "IFCWINDOW" => "windows",
        "IFCSTAIR" or "IFCSTAIRFLIGHT" or "IFCRAMP" or "IFCRAMPFLIGHT" => "stairs",
        "IFCRAILING" => "railings",
        "IFCSPACE" => "spaces",
        // A platform (and a ditch, the same IFC class) and a hardscape (forum topic 546): categories of their own, a platform's under
        // Topography (ParentOf: hidden with it, its graphics when it has none of its own), a hardscape's beside it, as it had none.
        "IFCEARTHWORKSCUT" => "platforms",
        "LAPINHARDSCAPE" => "hardscapes",
        "IFCGEOGRAPHICELEMENT" or "IFCEARTHWORKSFILL" or "IFCPAVEMENT" or "IFCKERB" or "IFCROAD" or "LAPINSITEFEATURE" => "topography",
        "IFCFURNISHINGELEMENT" or "IFCFURNITURE" => "furniture",
        "IFCBUILDINGELEMENTPROXY" or "IFCPLATE" or "IFCFOOTING" => "other",
        // The categories Visibility / Graphics added (decision 391): what had none, hidden only by its IFC class before.
        "IFCCOVERING" or "LAPINROOMFINISH" or "LAPINSKIRTING" or "LAPINCEILING" => "coverings",
        "LAPINREBAR" or "LAPINREBARRUN" or "LAPINREBARSET" or "IFCREINFORCINGBAR" or "IFCREINFORCINGMESH" or "IFCTENDON" => "rebar",
        "LAPINFORMWORK" => "formwork",
        "LAPINSCAFFOLD" => "scaffolds",
        // Excavations for foundations (decision 5253): trenches, pits, topsoil strips, hidden or styled apart.
        "LAPINEXCAVATION" => "excavations",
        "IFCPIPESEGMENT" or "IFCPIPEFITTING" or "IFCDUCTSEGMENT" or "IFCDUCTFITTING" or "IFCCABLESEGMENT" or "IFCCABLECARRIERSEGMENT"
            or "IFCAIRTERMINAL" or "IFCSANITARYTERMINAL" or "IFCFIRESUPPRESSIONTERMINAL" or "IFCLIGHTFIXTURE" or "IFCOUTLET" or "IFCVALVE"
            or "IFCPUMP" or "IFCFAN" or "IFCBOILER" or "IFCTANK" or "IFCSPACEHEATER" or "IFCFLOWMETER" or "IFCELECTRICDISTRIBUTIONBOARD"
            or "IFCUNITARYCONTROLELEMENT" or "IFCDISTRIBUTIONCHAMBERELEMENT" or "IFCFLOWTERMINAL" or "IFCFLOWSEGMENT" or "IFCFLOWFITTING"
            or "LAPINEXHAUSTFAN"
            // The rest of the MEP module's devices (switches, burners, filters, the fire detection's sensors and alarms, carriers' fittings).
            or "IFCSWITCHINGDEVICE" or "IFCBURNER" or "IFCFILTER" or "IFCSENSOR" or "IFCALARM" or "IFCCABLECARRIERFITTING" or "IFCCABLEFITTING"
            or "IFCJUNCTIONBOX" or "IFCPROTECTIVEDEVICE" or "IFCDISTRIBUTIONSYSTEM" => "mep",
        "LAPINSTEELNODE" or "IFCMECHANICALFASTENER" or "IFCFASTENER" => "steelConnections",
        "IFCTRANSPORTELEMENT" => "transport",
        "IFCSHADINGDEVICE" => "shading",
        "IFCANNOTATION" => "linework",
        // The openings' voids a coordination drawing shows (decision 290): no element of the model, a category of its own.
        "LAPINOPENINGVOID" => "voids",
        // People, cars and plants (decision 341): drawn thin by default, styled and hidden as a category of their own.
        "LAPINENTOURAGE" or "LAPINPLANTING" => "entourage",
        // A parcel's property line and its setback lines (forum topic 384, decision 1168): no element, drawn by the civil module's marks.
        "LAPINPROPERTYLINE" => "propertyLines",
        "LAPINSETBACKLINE" => "setbackLines",
        // Lights placed for rendering (forum topic 660, decision 5064): their plan symbols and 3D lines, shown or hidden apart.
        "LAPINLIGHT" => "lights",
        _ => null,
    };

    public static readonly string[] Categories = ["walls", "slabs", "roofs", "columns", "beams", "doors", "windows", "stairs", "railings", "spaces", "furniture", "topography", "other", "linework", "voids", "entourage",
        "coverings", "rebar", "formwork", "scaffolds", "mep", "steelConnections", "transport", "shading", "propertyLines", "setbackLines",
        "platforms", "hardscapes", "lights", "excavations"];

    /// <summary>
    /// The category a category is part of (forum topic 546): Platforms under Topography, which held them before. A view hides a
    /// category's elements when it hides the category or its parent; its lines, colours and fills are its own row's, field by
    /// field over its parent's, so a project that styled or hid Topography draws its platforms as before. Null: none.
    /// </summary>
    public static string? ParentOf(string? category) => category == "platforms" ? "topography" : null;

    /// <summary>A category and the one it is part of, the narrower first.</summary>
    public static IEnumerable<string> Chain(string? category)
    {
        if (category == null) yield break;
        yield return category;
        if (ParentOf(category) is { } parent) yield return parent;
    }

    /// <summary>
    /// The category a class had before the categories of forum topic 546, for what is keyed by it outside a view's graphics (a
    /// DXF layer map's {category}, its conditions and its tables): a platform is still Topography there, a hardscape none, so a
    /// layer map writes the layers it wrote.
    /// </summary>
    public static string? ExportCategoryOf(string ifcClass) => CategoryOf(ifcClass) switch
    {
        "hardscapes" => null,
        { } c => ParentOf(c) ?? c,
        null => null,
    };

    /// <summary>A category's row in a dictionary of rows, else its parent's (<see cref="ParentOf"/>); null: neither has one.</summary>
    public static T? RowOf<T>(IReadOnlyDictionary<string, T>? rows, string? category) where T : class
    {
        if (rows == null) return null;
        foreach (var c in Chain(category)) if (rows.TryGetValue(c, out var r)) return r;
        return null;
    }

    public static LineStyleSpec Merge(LineStyleSpec into, LineStyleSpec? from) => from == null ? into
        // A weight given over a pen given under it: the weight, as the narrower says it (and a pen over a weight, the pen).
        : new(into.Pen ?? (into.Weight != null ? null : from.Pen), into.Color ?? from.Color, into.Pattern ?? from.Pattern) { Weight = into.Weight ?? (into.Pen != null ? null : from.Weight) };

    public delegate ResolvedLine? Resolver(string role, string ifcClass, string? elementId);

    /// <summary>
    /// The resolver of a view: object styles ({category: {role: spec}}), the
    /// view's category overrides ({category: {lines: {role: spec}}}) and element
    /// overrides ({elementId: {role: spec}}). Null when nothing is styled.
    /// </summary>
    public static Resolver? For(JsonObject? objectStyles, JsonObject? viewCategories, JsonObject? viewElements, PenTable? table, double scale, IReadOnlyList<LineTypeDef>? lineTypes = null)
    {
        objectStyles ??= []; viewCategories ??= []; viewElements ??= [];
        var anything = objectStyles.Count > 0 || viewElements.Count > 0 || viewCategories.Any(c => c.Value?["lines"] is JsonObject { Count: > 0 });
        if (!anything) return null;
        table ??= DefaultPenTable();
        var cache = new Dictionary<string, ResolvedLine?>();
        return (role, ifcClass, elementId) =>
        {
            var category = CategoryOf(ifcClass);
            var element = elementId != null ? viewElements[elementId] as JsonObject : null;
            var key = $"{role}|{category}|{(element != null ? elementId : "")}";
            if (cache.TryGetValue(key, out var hit)) return hit;
            var spec = new LineStyleSpec();
            spec = Merge(spec, LineStyleSpec.From(element?[role]));
            // A category's own row, then its parent's (forum topic 546: Platforms over Topography).
            foreach (var c in Chain(category)) spec = Merge(spec, LineStyleSpec.From(viewCategories[c]?["lines"]?[role]));
            foreach (var c in Chain(category)) spec = Merge(spec, LineStyleSpec.From(objectStyles[c]?[role]));
            spec = Merge(spec, LineStyleSpec.From(objectStyles[AllCategories]?[role]));
            ResolvedLine? r = spec.Empty ? null : new ResolvedLine(spec.Weight ?? (spec.Pen is { } p ? PenWidth(table, p, scale) : null), spec.Color, spec.Pattern != null ? Dashes.Of(spec.Pattern, lineTypes) : null)
                { Complex = LinePatterns.Find(spec.Pattern, lineTypes) };
            cache[key] = r;
            return r;
        };
    }
}

/// <summary>The roles a generated line can have in a drawing (what Pens, Linework, object styles and the views agree on).</summary>
public static class LineRole
{
    public const string Cut = "cut", Projection = "projection", Hidden = "hidden", Overhead = "overhead", Beyond = "beyond";
    /// <summary>A cut line between two bands of one element (its layers): styled apart from its contour, never a role a drawing's line carries.</summary>
    public const string Separation = "separation";
    public static readonly string[] All = [Cut, Separation, Projection, Hidden, Overhead, Beyond];
}

/// <summary>The layers a drawing's pens are grouped on, in the order they are drawn (fills first, then lines by role).</summary>
public static class PenLayer
{
    public const string Fill = "FILL", Hatch = "HATCH", Beyond = "BEYOND", Hidden = "HIDDEN", Overhead = "OVERHEAD", Seen = "SEEN", Cut = "CUT", Membrane = "MEMBRANE";
}

/// <summary>The dash patterns by name, on paper (mm): the one table for pens, drafting standards and CAD layers.</summary>
public static class Dashes
{
    /// <summary>A line type's dashes: the project's own of that name (<paramref name="own"/>), else Lapin's.</summary>
    public static double[] Of(string? name, IReadOnlyList<LineTypeDef>? own) =>
        name != null && own?.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) is { } mine ? mine.Dashes : Of(name);

    /// <summary>What Lapin's line types are for, as the Line types tab lists them (null: says itself).</summary>
    public static string? Description(string name) => name switch
    {
        "dashed" => "Dashed: hidden edges, demolition",
        "hidden" => "Hidden: short dashes",
        "center" => "Centre: axes, centre lines",
        "dotted" => "Dotted: overhead, outlines",
        "dashdot" => "Dash dot: axes, symmetry",
        "dashdotdot" => "Dash dot dot: section lines, phantom lines",
        _ => null,
    };

    public static double[] Of(string? name) => name switch
    {
        "dashed" => [3, 1.5],
        "hidden" => [1.5, 1],
        "center" => [6, 1.5, 1, 1.5],
        "dotted" => [0.3, 1],
        "dashdot" => [4, 1, 0.3, 1],
        // A long dash and two dots (ISO 128 type 05): a section line, a phantom line (issue #89, decision 715).
        "dashdotdot" => [6, 1, 0.3, 1, 0.3, 1],
        _ => [],
    };
}
