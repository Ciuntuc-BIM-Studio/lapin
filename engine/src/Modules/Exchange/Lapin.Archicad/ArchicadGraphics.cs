using System.Text.Json.Nodes;
using Lapin.Drawing.Hatch;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Archicad;

/// <summary>
/// What Archicad draws a cut with (in-app report #385, decision 4720), as Tapir gives it: each building material's cut fill (its
/// <c>cutFillIndex</c>, foreground and background pens, orientation), the fills by index (name and kind: <c>GetFills</c>), the
/// pens of the pen set active for model views (<c>GetPenTables</c>: colour, width) and the line types by guid (names). Empty
/// where Archicad did not answer.
/// </summary>
public sealed record ArchicadCutLook(IReadOnlyDictionary<string, JsonObject> Materials, IReadOnlyDictionary<int, (string Name, string? Kind)> Fills,
    IReadOnlyDictionary<int, (string Color, double Width)> Pens, string? PenSet, IReadOnlyDictionary<string, string> LineTypes)
{
    public static readonly ArchicadCutLook None = new(new Dictionary<string, JsonObject>(), new Dictionary<int, (string, string?)>(), new Dictionary<int, (string, double)>(), null,
        new Dictionary<string, string>());
}

/// <summary>
/// Archicad's cut drawing carried into Lapin's material graphics and wall types (in-app report #385, decisions 4720–4722):
/// <list type="bullet">
/// <item>a building material's cut fill becomes its Lapin material's cut graphics (<c>section</c>): the project's nearest pattern by the
/// fill's name (as the 2D receive's hatches, <see cref="IDraftingImport.Pattern"/>; a name naming none leaves the hatch to the
/// material's name, as before), a solid fill solid, an empty fill no hatch; the foreground pen's colour and width the hatch's, the
/// background pen's colour the fill under it, the fill's orientation its alignment (project origin: the view; element origin: the
/// element; fit to skin: the layer);</item>
/// <item>a composite's contour and separator lines (their pens and line types) become its wall or slab type's layer lines: the outside
/// contour the first layer's cut line, the inside contour the last layer's, a skin between them its end lines' pen (<c>framePen</c>),
/// and each layer's separator line the heavier of the separators either side of it (Lapin's layer lines are per layer, not per boundary).</item>
/// </list>
/// The user's own settings win: what a receive wrote is remembered in the attribute's tag (<see cref="ArchicadTypes.TagKey"/>, a hash),
/// and a material or type whose graphics differ from it (restyled in Lapin), or that had graphics of its own before it was first
/// tagged, is left as it is. One with none (never styled, or reset) takes Archicad's.
/// </summary>
public static class ArchicadGraphics
{
    /// <summary>The field of the tag the hash of what the receive last wrote goes in: a material's cut graphics, a type's layer lines.</summary>
    public const string LookKey = "look", LinesKey = "lines";

    static string Hash(JsonNode? n) => Hashes.Sha256Hex(n?.ToJsonString() ?? "null")[..24];

    static IEnumerable<JsonObject> Attributes(JsonObject? r, string key) => (r?[key] as JsonArray ?? []).OfType<JsonObject>();

    static JsonArray Ids(IEnumerable<string> guids) => new([.. guids.Order(StringComparer.Ordinal).Select(g => (JsonNode)new JsonObject { ["attributeId"] = new JsonObject { ["guid"] = g } })]);

    static int? Index(JsonNode? n) => Json.Number(n) is { } x ? (int)x : null;

    /// <summary>
    /// The fills, pens and line types the building materials and composites name, each asked once and only when some are named. A
    /// command Archicad refuses (an older Tapir) leaves its part out, with a note.
    /// </summary>
    public static ArchicadCutLook Read(ArchicadClient c, IReadOnlyDictionary<string, JsonObject> materials, IEnumerable<JsonObject> composites, List<string> notes, CancellationToken ct)
    {
        var comps = composites.ToList();
        if (materials.Count == 0 && comps.Count == 0) return ArchicadCutLook.None;
        var fillIndices = materials.Values.Select(b => Index(b["cutFillIndex"])).OfType<int>().ToHashSet();
        var pens = new HashSet<int>();
        foreach (var b in materials.Values)
            foreach (var k in new[] { "cutFillPen", "cutFillBackgroundPen" })
                if (Index(b[k]) is { } p && p >= 1 && p <= 255) pens.Add(p);
        var lineTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var comp in comps)
        {
            foreach (var s in (comp["skins"] as JsonArray ?? []).OfType<JsonObject>()) if (Index(s["framePen"]) is { } p && p >= 1 && p <= 255) pens.Add(p);
            foreach (var s in (comp["separators"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (Index(s["linePen"]) is { } p && p >= 1 && p <= 255) pens.Add(p);
                if ((string?)s["lineTypeId"]?["attributeId"]?["guid"] is { } lt) lineTypes.Add(lt);
            }
        }

        // The fills: their guids by index (GetAttributesByType), then their names and kinds (GetFills, which names them by guid).
        var fills = new Dictionary<int, (string, string?)>();
        if (fillIndices.Count > 0)
            try
            {
                var byIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var f in Attributes(c.Tapir("GetAttributesByType", new JsonObject { ["attributeType"] = "Fill" }, ct), "attributes"))
                    if (Index(f["index"]) is { } ix && fillIndices.Contains(ix) && (string?)f["attributeId"]?["guid"] is { } g) byIndex[g] = ix;
                if (byIndex.Count > 0)
                    foreach (var f in Attributes(c.Tapir("GetFills", new JsonObject { ["attributeIds"] = Ids(byIndex.Keys), ["fields"] = new JsonArray("subType") }, ct), "fills"))
                        if ((string?)f["attributeId"]?["guid"] is { } g && byIndex.TryGetValue(g, out var ix)) fills[ix] = ((string?)f["name"] ?? "", (string?)f["subType"]);
            }
            catch (CommandException ex) { notes.Add($"Archicad's fills were not read ({ex.Message}): the materials keep the hatches their names give."); }

        Dictionary<int, (string Color, double Width)> penTable = [];
        string? penSet = null;
        if (pens.Count > 0) (penTable, penSet) = ModelPens(c, notes, ct);

        var lines = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (lineTypes.Count > 0)
            try
            {
                foreach (var l in Attributes(c.Tapir("GetAttributesByType", new JsonObject { ["attributeType"] = "Line" }, ct), "attributes"))
                    if ((string?)l["attributeId"]?["guid"] is { } g && lineTypes.Contains(g)) lines[g] = (string?)l["name"] ?? "";
            }
            catch (CommandException) { }
        return new ArchicadCutLook(materials, fills, penTable.Where(kv => pens.Contains(kv.Key)).ToDictionary(), penSet, lines);
    }

    /// <summary>
    /// The pens of the pen set Archicad's model views use now (the one active for model: Tapir's <c>GetPenTables</c>), by index, and its
    /// name. A view's own pen set (a view map entry's) is not something Tapir gives.
    /// </summary>
    public static (Dictionary<int, (string Color, double Width)> Pens, string? Name) ModelPens(ArchicadClient c, List<string> notes, CancellationToken ct)
    {
        var o = new Dictionary<int, (string, double)>();
        try
        {
            var tables = Attributes(c.Tapir("GetAttributesByType", new JsonObject { ["attributeType"] = "PenTable" }, ct), "attributes")
                .Select(t => (string?)t["attributeId"]?["guid"]).OfType<string>().ToList();
            if (tables.Count == 0) return (o, null);
            var answer = Attributes(c.Tapir("GetPenTables", new JsonObject { ["attributeIds"] = Ids(tables), ["fields"] = new JsonArray("isActiveForModel", "pens") }, ct), "penTables").ToList();
            var active = answer.FirstOrDefault(t => t["isActiveForModel"] is JsonValue v && v.TryGetValue<bool>(out var b) && b);
            if (active == null) { notes.Add("Archicad named no pen set active for model views: the materials and types take Lapin's pens."); return (o, null); }
            foreach (var p in (active["pens"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (Index(p["index"]) is not { } ix) continue;
                static int B(JsonNode? x) => (int)Math.Round(Math.Clamp(Json.Number(x) ?? 0, 0, 1) * 255);
                var col = p["color"];
                o[ix] = ($"#{B(col?["red"]):x2}{B(col?["green"]):x2}{B(col?["blue"]):x2}", Json.Number(p["width"]) ?? 0.25);
            }
            return (o, (string?)active["name"]);
        }
        catch (CommandException ex)
        {
            notes.Add($"Archicad's pen sets were not read ({ex.Message}): the materials and types take Lapin's pens.");
            return (o, null);
        }
    }

    /// <summary>
    /// A building material's cut as a Lapin material's <c>section</c> graphics (<see cref="ArchicadGraphics"/>); <paramref name="pattern"/>
    /// the project's pattern a fill's name names, or null when it names none. Null when Archicad gave nothing to carry (no fill known, no pen).
    /// </summary>
    public static JsonObject? Section(ArchicadCutLook look, JsonObject bm, Func<string, string?> pattern)
    {
        var o = new JsonObject();
        (string Color, double Width)? Pen(string key) => Index(bm[key]) is { } p && p >= 1 && look.Pens.TryGetValue(p, out var pen) ? pen : null;
        var fg = Pen("cutFillPen");
        var bg = Pen("cutFillBackgroundPen");
        (string Name, string? Kind)? fill = Index(bm["cutFillIndex"]) is { } fi && look.Fills.TryGetValue(fi, out var f) ? f : null;
        switch (fill?.Kind)
        {
            case "Solid":
                o["hatch"] = "SOLID";
                if (fg is { } s) o["hatchColor"] = s.Color;
                break;
            case "Empty":
                // An empty fill shows its background only.
                o["hatch"] = null;
                if (bg is { } e) o["fill"] = e.Color;
                break;
            default:
                if (fill is { } named && pattern(named.Name) is { } p)
                {
                    o["hatch"] = p;
                    o["hatchAlign"] = (string?)bm["cutFillOrientation"] switch { "ElementOrigin" => "element", "FitToSkin" => "layer", _ => "view" };
                }
                if (fg is { } h) { o["hatchColor"] = h.Color; o["hatchWeight"] = h.Width; }
                if (bg is { } b) o["fill"] = b.Color;
                break;
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>A pen and line type as a material's line ({color, weight, lineType}); null when Archicad gave neither.</summary>
    static JsonObject? Line(ArchicadCutLook look, int? pen, string? lineType)
    {
        var o = new JsonObject();
        if (pen is { } p && look.Pens.TryGetValue(p, out var pe)) { o["color"] = pe.Color; o["weight"] = pe.Width; }
        if (lineType != null && look.LineTypes.TryGetValue(lineType, out var name)) o["lineType"] = ArchicadDrawing.LineType(name);
        return o.Count > 0 ? o : null;
    }

    static double Weight(JsonObject? line) => Json.Number(line?["weight"]) ?? -1;

    /// <summary>
    /// A composite's lines as its type's layers' graphics, one per layer (its skins of some thickness, in Archicad's order): the
    /// outside contour the first layer's cut line, the inside contour the last's, a middle skin its end lines' pen; each layer's
    /// separator line the heavier of the separators either side of it. Null for a layer given nothing.
    /// </summary>
    public static List<JsonObject?> LayerLines(ArchicadCutLook look, JsonObject comp)
    {
        var skins = (comp["skins"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        var seps = (comp["separators"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        JsonObject? Sep(int k) => k >= 0 && k < seps.Count ? Line(look, Index(seps[k]["linePen"]), (string?)seps[k]["lineTypeId"]?["attributeId"]?["guid"]) : null;
        var kept = skins.Select((s, i) => (s, i)).Where(x => (Json.Number(x.s["thickness"]) ?? 0) > 0).Select(x => x.i).ToList();
        var o = new List<JsonObject?>();
        for (var j = 0; j < kept.Count; j++)
        {
            var k = kept[j];
            var g = new JsonObject();
            JsonObject? cut;
            if (kept.Count == 1) cut = Weight(Sep(skins.Count)) > Weight(Sep(0)) ? Sep(skins.Count) : Sep(0);
            else if (j == 0) cut = Sep(0);
            else if (j == kept.Count - 1) cut = Sep(skins.Count);
            else cut = Line(look, Index(skins[k]["framePen"]), null);
            if (cut != null) g["cutLine"] = cut;
            // The separators between skins: k (on its outer side) when it is not the outside contour, k + 1 when it is not the inside one.
            JsonObject? outer = k > 0 ? Sep(k) : null, inner = k + 1 < skins.Count ? Sep(k + 1) : null;
            var between = outer == null ? inner : inner == null ? outer : Weight(inner) > Weight(outer) ? inner : outer;
            if (between != null) g["separatorLine"] = between.DeepClone();
            o.Add(g.Count > 0 ? g : null);
        }
        return o;
    }

    /// <summary>The project's pattern a fill's name names (its own of that name, else one its words name), or null for none (the 2D receive's 45° lines).</summary>
    public static Func<string, string?> Patterns(IModelView m, IDraftingImport? draft) => name =>
    {
        if (name.Trim().Length == 0) return null;
        if (draft != null) return draft.Pattern(m, name) is { } p && p != "LINES45" ? p : null;
        return HatchLibrary.Find(name, DraftingResources.Patterns(m))?.Name;
    };

    static JsonObject? Tag(Entity e) => e.Attrs[ArchicadTypes.TagKey] as JsonObject;

    /// <summary>
    /// The tagged materials given Archicad's cut graphics (the user's own kept): gives {styled, kept}. Run after the materials are
    /// tagged (<see cref="ArchicadTypes.Tag"/>).
    /// </summary>
    public static (int Styled, int Kept) ApplyMaterials(IEdit edit, ArchicadCutLook look, IDraftingImport? draft)
    {
        var m = edit.Model;
        if (look.Materials.Count == 0 || look.Fills.Count == 0 && look.Pens.Count == 0) return (0, 0);
        var pattern = Patterns(m, draft);
        var byGuid = new Dictionary<string, Entity>(StringComparer.OrdinalIgnoreCase);
        foreach (var mat in m.OfClass(IfcClass.Material)) if ((string?)Tag(mat)?["guid"] is { } g) byGuid.TryAdd(g, mat);
        int styled = 0, kept = 0;
        foreach (var (guid, bm) in look.Materials.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            if (!byGuid.TryGetValue(guid, out var mat) || Section(look, bm, pattern) is not { } section) continue;
            var current = mat.Attrs["section"] as JsonObject;
            var wrote = (string?)Tag(mat)?[LookKey];
            // Restyled in Lapin since (or styled before it was first tagged): the user's.
            if (current != null && Hash(current) != wrote) { kept++; continue; }
            if (current != null && JsonNode.DeepEquals(current, section)) continue;
            var attrs = mat.CloneAttrs();
            attrs["section"] = section;
            var tag = (JsonObject)Tag(mat)!.DeepClone();
            tag[LookKey] = Hash(section);
            attrs[ArchicadTypes.TagKey] = tag;
            edit.Replace(mat.With(attrs: attrs));
            styled++;
        }
        return (styled, kept);
    }

    /// <summary>The layers' graphics of a type's set, as one array (null for a layer with none).</summary>
    static JsonArray GraphicsOf(IReadOnlyList<MaterialLayer> layers) => new([.. layers.Select(l => l.Graphics?.DeepClone())]);

    /// <summary>
    /// The tagged wall and slab types given their composites' lines (the user's own kept): gives {styled, kept}. A type whose layers
    /// are not its composite's skins one for one is left as it is.
    /// </summary>
    public static (int Styled, int Kept) ApplyTypes(IEdit edit, ArchicadModel a)
    {
        var m = edit.Model;
        var look = a.Look;
        if (look.Pens.Count == 0 && look.LineTypes.Count == 0) return (0, 0);
        int styled = 0, kept = 0;
        foreach (var t in m.OfClass(IfcClass.WallType).Concat(m.OfClass(IfcClass.SlabType)).ToList())
        {
            if ((string?)Tag(t)?["guid"] is not { } guid || !a.Composites.TryGetValue(guid, out var comp)) continue;
            if (LayerSets.Of(m, t.Id) is not { } set) continue;
            var layers = Layers.Read(set);
            var lines = LayerLines(look, comp);
            if (lines.Count != layers.Count || lines.All(l => l == null)) continue;
            var current = GraphicsOf(layers);
            var wrote = (string?)Tag(t)?[LinesKey];
            if (current.Any(x => x != null) && Hash(current) != wrote) { kept++; continue; }
            var next = new JsonArray([.. lines.Select(l => l?.DeepClone())]);
            if (JsonNode.DeepEquals(current, next)) continue;
            edit.Replace(set.With(attrs: Layers.Write([.. layers.Select((l, i) => l with { Graphics = lines[i] is { } g ? (JsonObject)g.DeepClone() : null })], set.CloneAttrs())));
            var now = m.Get(t.Id)!;
            var attrs = now.CloneAttrs();
            var tag = (JsonObject)Tag(now)!.DeepClone();
            tag[LinesKey] = Hash(GraphicsOf(Layers.Read(m.Get(set.Id)!)));
            attrs[ArchicadTypes.TagKey] = tag;
            edit.Replace(now.With(attrs: attrs));
            styled++;
        }
        return (styled, kept);
    }

    /// <summary>Both, as the receive's report has them: {materials: {styled, kept}, types: {styled, kept}, penSet}.</summary>
    public static JsonObject Apply(IEdit edit, ArchicadModel a, IDraftingImport? draft)
    {
        var (ms, mk) = ApplyMaterials(edit, a.Look, draft);
        var (ts, tk) = ApplyTypes(edit, a);
        var o = new JsonObject
        {
            ["materials"] = new JsonObject { ["styled"] = ms, ["kept"] = mk },
            ["types"] = new JsonObject { ["styled"] = ts, ["kept"] = tk },
        };
        if (a.Look.PenSet != null) o["penSet"] = a.Look.PenSet;
        return o;
    }
}
