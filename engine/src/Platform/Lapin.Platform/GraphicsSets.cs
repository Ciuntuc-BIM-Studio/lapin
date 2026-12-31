using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Visibility / Graphics (the old Lapin's): what a view shows and how, by
/// category (hidden, line colour and weight, fill, cut hatch), by IFC class
/// (hidden) and by element. A view keeps its own, or takes a named set of the
/// project's (<c>graphicsSets</c>): every change to a set reaches all its
/// views. The 3D view keeps its graphics on the project (<c>view3d</c>), and
/// is addressed as the view "3d".
/// </summary>
public static class GraphicsSets
{
    public const string View3d = "3d";

    static JsonArray Sets(Entity? project) => project?.Attrs["graphicsSets"] as JsonArray ?? [];

    static JsonObject? FindSet(IModelView m, string? setId) =>
        setId == null ? null : Sets(Spatial.Project(m)).OfType<JsonObject>().FirstOrDefault(s => (string?)s["id"] == setId);

    /// <summary>What a view's graphics are: its set's, else its own, else its view style's set (decision 391: the style as Revit's view template).</summary>
    public static JsonObject? Of(IModelView m, Entity view) =>
        EffectiveSet(m, view) is { } setId && FindSet(m, setId) is { } set ? set["graphics"] as JsonObject : view.Attrs["graphics"] as JsonObject;

    /// <summary>The set a view's graphics come from: the one it takes, else, with no graphics of its own, its style's; null: its own.</summary>
    public static string? EffectiveSet(IModelView m, Entity view)
    {
        if (view.Str("graphicsSet") is { } setId && FindSet(m, setId) != null) return setId;
        if (view.Attrs["graphics"] is JsonObject) return null;
        return ViewStyles.StyleOf(m, view).GraphicsSet is { } styleSet && FindSet(m, styleSet) != null ? styleSet : null;
    }

    /// <summary>The 3D view's own settings (its set, its graphics).</summary>
    static JsonObject Of3d(IModelView m) => Spatial.Project(m)?.Attrs["view3d"] as JsonObject ?? [];

    /// <summary>{3D} as a view: its settings from the project, its kind "3d".</summary>
    public static Entity As3dView(IModelView m)
    {
        var attrs = Of3d(m).DeepClone() as JsonObject ?? [];
        attrs["kind"] = "3d";
        return new(View3d, Views.Class, "3D", attrs);
    }

    /// <summary>What a view's graphics hide: its categories and IFC classes.</summary>
    public static (HashSet<string> Categories, HashSet<string> Classes) Hidden(JsonObject? g)
    {
        static HashSet<string> Of(JsonNode? n) => (n as JsonObject)?.Where(c => c.Value?["hidden"] is JsonValue h && h.TryGetValue<bool>(out var b) && b).Select(c => c.Key).ToHashSet() ?? [];
        return (Of(g?["categories"]), Of(g?["classes"]));
    }

    public static bool Hides(JsonObject? g, Entity e)
    {
        var (cats, classes) = Hidden(g);
        // A category hidden, or the one it is part of (forum topic 546: Topography hides the platforms as it always did).
        return classes.Contains(e.Class) || (cats.Count > 0 && LineStyles.Chain(ReferenceLayers.CategoryOf(e)).Any(cats.Contains));
    }

    /// <summary>
    /// The categories a 3D view leaves out until its graphics show them: rooms, whose volumes would hide the building; CAD
    /// linework (a DXF's 3D lines), a drawing over the model; the reinforcement (decision 403: in every 3D view, whatever its
    /// discipline: a linked structural model's bars and the bars of the rebar module, shown by the Rebar category or View →
    /// Bars in 3D).
    /// </summary>
    public static readonly string[] HiddenIn3d = ["spaces", "linework", "rebar"];

    /// <summary>Whether a 3D view leaves a category out until its graphics show it.</summary>
    public static bool HiddenByDefault3d(string category) => HiddenIn3d.Contains(category);

    /// <summary>What a 3D view hides: what its graphics hide, and the categories hidden in 3D unless its graphics show them.</summary>
    public static bool Hides3d(JsonObject? g, Entity e)
    {
        if (Hides(g, e)) return true;
        if (ReferenceLayers.CategoryOf(e) is not { } c || !HiddenByDefault3d(c)) return false;
        return !(g?["categories"]?[c]?["hidden"] is JsonValue h && h.TryGetValue<bool>(out var hidden) && !hidden);
    }

    /// <summary>The view (or "3d") a command names, and how to write its attributes back.</summary>
    internal static (Entity View, Action<JsonObject> Write) Target(ICommandContext ctx, string? id)
    {
        if (id == View3d)
            return (As3dView(ctx.Model), attrs =>
            {
                var project = Spatial.Project(ctx.Model)!;
                var pa = project.CloneAttrs();
                pa["view3d"] = attrs.DeepClone();
                ctx.Replace(project.With(attrs: pa));
            });
        var v = ctx.Model.Get(id ?? "") is { Class: Views.Class } x ? x : throw new CommandException("Not a view.");
        return (v, attrs => ctx.Replace(ctx.Model.Get(v.Id)!.With(attrs: attrs)));
    }

    static void WriteSets(ICommandContext ctx, JsonArray sets)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var pa = project.CloneAttrs();
        pa["graphicsSets"] = sets;
        ctx.Replace(project.With(attrs: pa));
    }

    /// <summary>
    /// A subcategory's row checked (decision 682): <c>hidden</c> and <c>halftone</c> true or false, <c>cutHatch</c> a pattern the
    /// project knows ("" or "none": no hatch), <c>fillColor</c> and <c>lineColor</c> colours (<c>fillColor</c> "" or "none": no fill),
    /// <c>lineWeight</c> a pen of the ISO series (mm); a field null left out.
    /// </summary>
    static JsonObject? CheckSubRow(IModelView m, JsonObject? row)
    {
        if (row == null) return null;
        var o = new JsonObject();
        foreach (var (k, v) in row)
        {
            if (!VisibilityGraphics.SubFields.Contains(k)) throw new CommandException($"„{k}” is not a field of a subcategory ({string.Join(", ", VisibilityGraphics.SubFields)}).");
            if (v is null) continue;
            o[k] = k switch
            {
                "hidden" or "halftone" => v is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException($"A subcategory's {k} is true or false."),
                "cutHatch" => (string?)v is "" or "none" ? "none" : Lapin.Drawing.Hatch.HatchLibrary.Find((string?)v ?? "", DraftingResources.Patterns(m))?.Name ?? throw new CommandException($"There is no hatch pattern „{(string?)v}”."),
                "fillColor" when (string?)v is "" or "none" => "none",
                "fillColor" or "lineColor" => (string?)v is { } c && HexColor.IsColour(c) ? c.ToLowerInvariant() : throw new CommandException($"A subcategory's {k} is a colour (#rrggbb)."),
                _ => Lapin.Drawing.Views.Pens.WeightMm(VisibilityGraphics.WeightText(v)) is { } mm
                    ? mm.ToString(System.Globalization.CultureInfo.InvariantCulture) : throw new CommandException("A subcategory's lineWeight is a pen of the ISO series (0.13 … 1.0 mm)."),
            };
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>
    /// A view's filter row checked (stage 5 of docs/plan-material-graphics.md): its hatch and fill fields (<c>cutHatch</c>,
    /// <c>surfaceHatch</c> a pattern the project knows or "none"; <c>cutFill</c>, <c>surfaceFill</c> a colour or "none";
    /// <c>hatchColor</c> a colour; <c>hatchHalftone</c> true or false; <c>cutLine</c> {color?, weight? (mm)}); a field null left
    /// out; the fields of decision 394 (hidden, color, halftone, transparency, pen, pattern) kept as they come.
    /// </summary>
    internal static JsonObject CheckFilterRow(IModelView m, JsonObject row)
    {
        var o = new JsonObject();
        foreach (var (k, v) in row)
        {
            if (!VisibilityGraphics.FilterFields.Contains(k)) throw new CommandException($"„{k}” is not a field of a view's filter ({string.Join(", ", VisibilityGraphics.FilterFields)}).");
            if (v is null) continue;
            o[k] = k switch
            {
                "cutHatch" or "surfaceHatch" => (string?)v is "" or "none" ? "none" : Lapin.Drawing.Hatch.HatchLibrary.Find((string?)v ?? "", DraftingResources.Patterns(m))?.Name ?? throw new CommandException($"There is no hatch pattern „{(string?)v}”."),
                "cutFill" or "surfaceFill" when (string?)v is "" or "none" => "none",
                "cutFill" or "surfaceFill" or "hatchColor" => (string?)v is { } c && HexColor.IsColour(c) ? c.ToLowerInvariant() : throw new CommandException($"A filter's {k} is a colour (#rrggbb){(k == "hatchColor" ? "" : " or none")}."),
                "hatchHalftone" => v is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException("A filter's hatchHalftone is true or false."),
                "cutLine" => CheckLine(v),
                _ => v.DeepClone(),
            };
        }
        return o;

        static JsonObject CheckLine(JsonNode v)
        {
            if (v is not JsonObject l) throw new CommandException("A filter's cutLine is {color?: #rrggbb, weight?: mm}.");
            var o = new JsonObject();
            foreach (var (k, x) in l)
            {
                if (x is null) continue;
                o[k] = k switch
                {
                    "color" => (string?)x is { } c && HexColor.IsColour(c) ? c.ToLowerInvariant() : throw new CommandException("A filter's cutLine color is a colour (#rrggbb)."),
                    "weight" => Lapin.Model.Json.Number(x) is { } w && w > 0 && w <= 5 ? w : throw new CommandException("A filter's cutLine weight is millimetres on paper, over 0 and up to 5."),
                    _ => throw new CommandException($"„{k}” is not a field of a filter's cutLine (color, weight)."),
                };
            }
            if (o.Count == 0) throw new CommandException("A filter's cutLine gives a color, a weight or both.");
            return o;
        }
    }

    public static void Register(IModuleRegistry r)
    {
        // Graphics per element in a view (decision 718).
        ElementGraphics.Register(r);
        // One row of a view's graphics: a category, an IFC class or an element ({hidden, lineColor, lineWeight, fillColor, cutHatch}; null clears it).
        // A view that takes a set changes the set, for all its views.
        // A category's subcategory (sub: core, finishes…) is a row of its own under the category's (its sub). A link's row
        // (link alone: {display: host | custom, hidden, halftone}) is in links; with a category, a subcategory or a class too,
        // the row is the link's own, which rules its elements when the link is displayed custom (decision 391).
        // A view that takes a set, or none and its style's, changes the set, for all its views.
        r.Command("view.graphics", "View graphics", (ctx, a) =>
        {
            var (v, write) = Target(ctx, (string?)a["id"]);
            var setId = EffectiveSet(ctx.Model, v);
            var sets = Sets(Spatial.Project(ctx.Model)).DeepClone().AsArray();
            var set = setId == null ? null : sets.OfType<JsonObject>().FirstOrDefault(s => (string?)s["id"] == setId);
            var g = (set?["graphics"] ?? v.Attrs["graphics"]) is JsonObject cur ? (JsonObject)cur.DeepClone() : new JsonObject();
            var value = a["value"] as JsonObject;
            // Where the rows go: the view's graphics, or a link's row in them.
            var linkId = (string?)a["link"];
            if (linkId != null && ctx.Model.Get(linkId) is not { Class: Links.Class }) throw new CommandException("There is no such link.");
            var links = g["links"]?.DeepClone() as JsonObject ?? new JsonObject();
            var into = linkId == null ? g : links[linkId]?.DeepClone() as JsonObject ?? new JsonObject();
            static void Put(JsonObject o, string key, JsonObject? val)
            {
                if (val != null) o[key] = val.DeepClone(); else o.Remove(key);
            }
            static void SetIn(JsonObject o, string bucket, string key, JsonObject? val)
            {
                var b = o[bucket] as JsonObject ?? new JsonObject();
                Put(b, key, val);
                if (b.Count > 0) o[bucket] = b; else o.Remove(bucket);
            }
            var cat = (string?)a["category"];
            var cls = (string?)a["class"];
            if (cat != null)
            {
                if (!LineStyles.Categories.Contains(cat)) throw new CommandException($"„{cat}” is not a category.");
                if ((string?)a["sub"] is { } sub)
                {
                    if (!VisibilityGraphics.Subcategories.Contains(sub)) throw new CommandException($"„{sub}” is not a subcategory.");
                    value = CheckSubRow(ctx.Model, value);
                    var cats = into["categories"] as JsonObject ?? new JsonObject();
                    var row = cats[cat] as JsonObject ?? new JsonObject();
                    SetIn(row, "sub", sub, value);
                    Put(cats, cat, row.Count > 0 ? row : null);
                    if (cats.Count > 0) into["categories"] = cats; else into.Remove("categories");
                }
                else
                {
                    // The category's own row keeps its subcategories.
                    var keep = into["categories"]?[cat]?["sub"]?.DeepClone();
                    var row = value?.DeepClone() as JsonObject;
                    if (keep != null) { row ??= new JsonObject(); row["sub"] = keep; }
                    SetIn(into, "categories", cat, row);
                }
            }
            if (cls != null) SetIn(into, "classes", cls, value);
            // Stage B: an annotation category's row; an import's ({hidden, halftone}) or one of its layers'; the view's (or a link's) filters, in order.
            // A set's level of development (decision 404: 100…400; the old coarse, medium, fine read as 100, 200, 400; null: the view's or its style's).
            if (a.ContainsKey("detailLevel"))
            {
                if (a["detailLevel"] is JsonValue dv && (dv.TryGetValue<string>(out var ds) ? ds.Length > 0 : true))
                    g["detailLevel"] = PlanDetail.LodOf(dv) ?? throw new CommandException(PlanDetail.LodProblem);
                else g.Remove("detailLevel");
            }
            if ((string?)a["annotation"] is { } ann)
            {
                if (!VisibilityGraphics.AnnotationCategories.Contains(ann)) throw new CommandException($"„{ann}” is not an annotation category.");
                SetIn(g, "annotations", ann, value);
            }
            // A components' detail set by its name (forum #224): {hidden: true}, or null (shown, as by default).
            if ((string?)a["detailSet"] is { } detailSet)
            {
                if (detailSet.Trim().Length == 0) throw new CommandException("A detail set needs a name.");
                SetIn(g, "detailSets", detailSet.Trim(), value is { Count: > 0 } ? value : null);
            }
            // Only the view's own annotations (issue #111, decision 722): true, or false / null (every annotation it shows).
            if (a.ContainsKey("ownAnnotationsOnly"))
            {
                if (a["ownAnnotationsOnly"] is JsonValue ov && ov.TryGetValue<bool>(out var only) && only) g["ownAnnotationsOnly"] = true;
                else if (a["ownAnnotationsOnly"] is null or JsonValue) g.Remove("ownAnnotationsOnly");
            }
            if ((string?)a["import"] is { } imp)
            {
                var imports = g["imports"]?.DeepClone() as JsonObject ?? new JsonObject();
                var row = imports[imp]?.DeepClone() as JsonObject ?? new JsonObject();
                if ((string?)a["layer"] is { } layer) SetIn(row, "layers", layer, value);
                else
                {
                    var layers = row["layers"]?.DeepClone();
                    row = value?.DeepClone() as JsonObject ?? new JsonObject();
                    row.Remove("layers");
                    if (layers != null) row["layers"] = layers;
                }
                Put(imports, imp, row.Count > 0 ? row : null);
                if (imports.Count > 0) g["imports"] = imports; else g.Remove("imports");
            }
            // A point cloud's row (decision 396): shown, halftone, its colours and the ASPRS classes it hides in this view, the slice a plan or a section draws.
            if ((string?)a["pointCloud"] is { } pc)
            {
                if (ctx.Model.Get(pc) is not { } cloud || !PointCloudLinks.Is(cloud)) throw new CommandException("There is no such point cloud.");
                SetIn(g, "pointClouds", pc, PointCloudLinks.CheckViewRow(value));
            }
            if (a["filters"] is JsonArray fl)
            {
                var known = ViewFilters.All(ctx.Model).Select(f => f.Id).ToHashSet();
                var rows = new JsonArray();
                foreach (var row in fl.OfType<JsonObject>())
                {
                    if ((string?)row["id"] is not { } fid || !known.Contains(fid)) throw new CommandException("There is no such filter.");
                    rows.Add((JsonNode)CheckFilterRow(ctx.Model, row));
                }
                if (rows.Count > 0) into["filters"] = rows; else into.Remove("filters");
            }
            if (linkId == null) { if ((string?)a["element"] is { } el) SetIn(g, "elements", el, value); }
            else
            {
                if (cat == null && cls == null && a["filters"] == null)
                {
                    // The link's own row: its display, shown and halftone in this view; its categories and classes stay.
                    var keep = new JsonObject();
                    foreach (var k in new[] { "categories", "classes", "filters" }) if (into[k] is { } kv) keep[k] = kv.DeepClone();
                    if (value != null)
                        foreach (var (k, val) in value)
                        {
                            if (k == "display" && (string?)val is { } d && !VisibilityGraphics.LinkDisplays.Contains(d)) throw new CommandException($"„{d}” is not host or custom.");
                            if (k is "display" or "hidden" or "halftone") keep[k] = val?.DeepClone();
                        }
                    into = keep;
                }
                if (into.Count > 0) links[linkId] = into; else links.Remove(linkId);
                if (links.Count > 0) g["links"] = links; else g.Remove("links");
            }
            if (set != null) { set["graphics"] = g; WriteSets(ctx, sets); return null; }
            var attrs = v.CloneAttrs();
            // A view whose style names a set keeps graphics of its own, even empty, so it does not fall back to the style's.
            if (g.Count > 0 || ViewStyles.StyleOf(ctx.Model, v).GraphicsSet != null) attrs["graphics"] = g; else attrs.Remove("graphics");
            write(attrs);
            return null;
        });

        // The view's graphics saved as a new set, which the view then takes.
        r.Command("view.saveGraphicsSet", "Save graphics set", (ctx, a) =>
        {
            var (v, write) = Target(ctx, (string?)a["id"]);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A graphics set needs a name.");
            var sets = Sets(Spatial.Project(ctx.Model)).DeepClone().AsArray();
            if (sets.OfType<JsonObject>().Any(s => (string?)s["name"] == name)) throw new CommandException($"There is a set „{name}” already.");
            var id = ctx.NewId();
            sets.Add((JsonNode)new JsonObject { ["id"] = id, ["name"] = name, ["graphics"] = Of(ctx.Model, v)?.DeepClone() ?? new JsonObject() });
            WriteSets(ctx, sets);
            var attrs = v.CloneAttrs();
            attrs["graphicsSet"] = id;
            attrs.Remove("graphics");
            write(attrs);
            return new JsonObject { ["id"] = id };
        });

        // A view takes a set (null: its own settings again, starting from the set's).
        r.Command("view.useGraphicsSet", "Use graphics set", (ctx, a) =>
        {
            var (v, write) = Target(ctx, (string?)a["id"]);
            var setId = (string?)a["setId"];
            if (setId != null && Sets(Spatial.Project(ctx.Model)).OfType<JsonObject>().All(s => (string?)s["id"] != setId)) throw new CommandException("There is no such graphics set.");
            var attrs = v.CloneAttrs();
            if (setId != null) { attrs["graphicsSet"] = setId; attrs.Remove("graphics"); }
            else
            {
                // Its own again, starting from what it showed (its set's, or its style's set's); empty when the style names a set.
                if (Of(ctx.Model, v) is { } g) attrs["graphics"] = g.DeepClone();
                else if (ViewStyles.StyleOf(ctx.Model, v).GraphicsSet != null) attrs["graphics"] = new JsonObject();
                attrs.Remove("graphicsSet");
            }
            write(attrs);
            return null;
        });

        // Reset to style (forum topic 255): the view drops its set and its own graphics, so it follows its style's set again;
        // a view already following it is left as it is.
        r.Command("view.resetGraphicsToStyle", "Reset graphics to style", (ctx, a) =>
        {
            var (v, write) = Target(ctx, (string?)a["id"]);
            if (!v.Attrs.ContainsKey("graphicsSet") && !v.Attrs.ContainsKey("graphics")) return null;
            var attrs = v.CloneAttrs();
            attrs.Remove("graphicsSet");
            attrs.Remove("graphics");
            write(attrs);
            return null;
        });

        // A set removed: its views keep its settings as their own.
        r.Command("view.removeGraphicsSet", "Remove graphics set", (ctx, a) =>
        {
            var setId = (string?)a["setId"];
            var sets = Sets(Spatial.Project(ctx.Model)).DeepClone().AsArray();
            var set = sets.OfType<JsonObject>().FirstOrDefault(s => (string?)s["id"] == setId) ?? throw new CommandException("There is no such graphics set.");
            foreach (var v in ctx.Model.OfClass(Views.Class).Where(v => v.Str("graphicsSet") == setId).ToList())
            {
                var attrs = v.CloneAttrs();
                attrs.Remove("graphicsSet");
                if (set["graphics"] is JsonObject g) attrs["graphics"] = g.DeepClone();
                ctx.Replace(v.With(attrs: attrs));
            }
            if (Of3d(ctx.Model) is { } v3 && (string?)v3["graphicsSet"] == setId)
            {
                var (_, write) = Target(ctx, View3d);
                var attrs = (JsonObject)v3.DeepClone();
                attrs.Remove("graphicsSet");
                if (set["graphics"] is JsonObject g) attrs["graphics"] = g.DeepClone();
                write(attrs);
            }
            // Views that took it through their style keep its settings as their own; the styles forget it.
            var styled = ViewStyles.All(ctx.Model).Where(s => s.GraphicsSet == setId).Select(s => s.Id).ToHashSet();
            if (styled.Count > 0)
            {
                foreach (var v in ctx.Model.OfClass(Views.Class).Where(v => v.Str("graphicsSet") == null && v.Attrs["graphics"] == null && styled.Contains(ViewStyles.StyleOf(ctx.Model, v).Id)).ToList())
                {
                    var attrs = v.CloneAttrs();
                    attrs["graphics"] = set["graphics"]?.DeepClone() ?? new JsonObject();
                    ctx.Replace(v.With(attrs: attrs));
                }
                ViewStyles.ForgetSet(ctx, setId!);
            }
            sets.Remove(set);
            WriteSets(ctx, sets);
            return null;
        });

        // What the dialog shows: the view's graphics, its set, the sets, the categories.
        r.Query("view.visibility", (q, a) =>
        {
            var id = (string?)a["id"];
            var v = id == View3d ? As3dView(q.Model) : Views.Find(q.Model, id ?? "") ?? throw new CommandException("Not a view.");
            var setId = EffectiveSet(q.Model, v);
            return new JsonObject
            {
                ["graphics"] = Of(q.Model, v)?.DeepClone(),
                ["graphicsSet"] = setId,
                // The set comes from the view's style (its template), not chosen on the view.
                ["fromStyle"] = setId != null && v.Str("graphicsSet") != setId,
                // How many views (the 3D view too) draw from that set now: what an edit here changes.
                ["usedBy"] = setId == null ? 0 : q.Model.OfClass(Views.Class).Count(x => EffectiveSet(q.Model, x) == setId) + (EffectiveSet(q.Model, As3dView(q.Model)) == setId ? 1 : 0),
                ["style"] = ViewStyles.StyleOf(q.Model, v).Name,
                // The set its style names (null: none, or gone), for Reset to style.
                ["styleSet"] = ViewStyles.StyleOf(q.Model, v).GraphicsSet is { } ss && FindSet(q.Model, ss) != null ? ss : null,
                // Its level of development (decision 404): the one it draws at, the one it sets itself (null: its style's), its style's.
                ["detail"] = ViewDetail.Of(q.Model, v), ["ownDetail"] = ViewDetail.Own(v, VisibilityGraphics.Of(q.Model, v)), ["styleDetail"] = ViewStyles.StyleOf(q.Model, v).Detail,
                // The components' detail sets by name (forum #224), each shown here unless its row hides it.
                ["detailSets"] = new JsonArray([.. q.Model.OfClass(Components.Class).SelectMany(c => Components.DetailSets(q.Model, c.Id)).Distinct().Order(StringComparer.OrdinalIgnoreCase).Select(x => (JsonNode)x)]),
                ["subcategories"] = new JsonObject(VisibilityGraphics.SubcategoriesOf.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)new JsonArray(kv.Value.Select(x => (JsonNode)x).ToArray())))),
                // What a subcategory's row may give (decision 682): hidden, cutHatch, fillColor, lineColor, lineWeight, halftone.
                ["subcategoryFields"] = new JsonArray(VisibilityGraphics.SubFields.Select(x => (JsonNode)x).ToArray()),
                // What a filter's row may give (stage 5 of docs/plan-material-graphics.md): its lines and colours, its hatch and fill.
                ["filterFields"] = new JsonArray(VisibilityGraphics.FilterFields.Select(x => (JsonNode)x).ToArray()),
                ["annotations"] = new JsonArray(VisibilityGraphics.AnnotationCategories.Select(c => (JsonNode)c).ToArray()),
                ["filters"] = new JsonArray(ViewFilters.All(q.Model).Select(f => (JsonNode)new JsonObject { ["id"] = f.Id, ["name"] = f.Name }).ToArray()),
                ["imports"] = Imports(q.Model, v),
                ["pointClouds"] = new JsonArray(PointCloudLinks.All(q.Model).Select(l => (JsonNode)PointCloudLinks.VisibilityInfo(l)).ToArray()),
                ["links"] = new JsonArray(Links.All(q.Model).Where(l => !PointCloudLinks.Is(l)).Select(l => (JsonNode)new JsonObject
                {
                    ["id"] = l.Id, ["name"] = l.Name, ["kind"] = l.Str("kind"), ["visible"] = Links.Visible(l), ["halftone"] = Links.IsHalftone(l),
                    // The IFC classes its elements have, for its own classes tab.
                    // A link held apart (docs/plan-federation-chunks.md, S2b): its source's.
                    ["classes"] = new JsonArray((LinkedModels.IsSeparate(l) ? LinkedModels.ClassesOf(l, q.ProjectPath) : (IEnumerable<string>)Links.ElementsOf(q.Model, l.Id).Where(e => Spatial.StoreyOf(q.Model, e.Id) != null).Select(e => e.Class).Distinct().Order()).Select(c => (JsonNode)c).ToArray()),
                }).ToArray()),
                ["sets"] = new JsonArray(Sets(Spatial.Project(q.Model)).OfType<JsonObject>().Select(s => (JsonNode)new JsonObject { ["id"] = s["id"]?.DeepClone(), ["name"] = s["name"]?.DeepClone() }).ToArray()),
                ["categories"] = new JsonArray(LineStyles.Categories.Select(c => (JsonNode)c).ToArray()),
                // A category part of another (forum topic 546: Platforms of Topography), hidden with it.
                ["parents"] = new JsonObject(LineStyles.Categories.Where(c => LineStyles.ParentOf(c) != null).Select(c => KeyValuePair.Create(c, (JsonNode?)LineStyles.ParentOf(c)))),
                // Hidden until the view's graphics show them (rooms, in 3D).
                ["hiddenByDefault"] = new JsonArray((v.Str("kind") == "3d" ? LineStyles.Categories.Where(HiddenByDefault3d) : []).Select(c => (JsonNode)c).ToArray()),
            };
        });

        // The annotation categories a view's graphics hide (its own, its set's or its style's set's): what the interface's own
        // overlays ask (decision 4302: the analysis' support symbols). {3D}'s by "3d"; a plan with no view of its own, or a view
        // that is gone, hides none.
        r.Query("view.hiddenAnnotations", (q, a) =>
        {
            var id = (string?)a["id"];
            var view = id == null || id == View3d ? As3dView(q.Model) : Views.Find(q.Model, id);
            if (view == null) return new JsonArray();
            var vg = VisibilityGraphics.Of(q.Model, view);
            return new JsonArray(VisibilityGraphics.AnnotationCategories.Where(vg.HidesAnnotation).Select(c => (JsonNode)c).ToArray());
        });

        // What the 3D view hides: the elements its categories and classes leave out.
        // What the 3D hides: {3D}'s, or a saved 3D view's (id).
        // catalogue description: What the 3D view hides: the elements its categories and classes leave out, the {3D} view's or a saved 3D view's ({id}). Nothing changes.
        r.Query("view.hidden3d", (q, a) =>
        {
            var id = (string?)a["id"];
            var view = id == null || id == View3d ? As3dView(q.Model) : q.Model.Get(id) is { Class: Views.Class } v && v.Str("kind") == "3d" ? v : throw new CommandException("Not a 3D view.");
            var vg = VisibilityGraphics.Of(q.Model, view);
            return new JsonArray(q.Model.Entities.Where(e => Spatial.StoreyOf(q.Model, e.Id) != null && vg.Hides(e)).Select(e => (JsonNode)e.Id).ToArray());
        });

        // How the 3D view shows its elements by its Visibility / Graphics (decision 391), as looks: {id: {hidden} | {opacity} | {parts: {key: {hidden}}}}.
        r.Query("view.looks3d", (q, a) =>
        {
            var id = (string?)a["id"];
            var view = id == null || id == View3d ? As3dView(q.Model) : q.Model.Get(id) is { Class: Views.Class } v && v.Str("kind") == "3d" ? v : throw new CommandException("Not a 3D view.");
            return Looks3d(q, view);
        });
    }

    /// <summary>
    /// What a view's Imported categories tab lists: the project's DXF imports (a 2D view's own first; the 3D shows them
    /// all), each with the layers its shapes are on, and the PDFs and images traced over the view.
    /// </summary>
    static JsonArray Imports(IModelView m, Entity view)
    {
        var o = new JsonArray();
        var recorded = Spatial.Project(m)?.Attrs[VisibilityGraphics.DxfImportsKey] as JsonObject ?? [];
        var layersOf = new Dictionary<string, SortedSet<string>>();
        foreach (var e in m.OfClass(IfcClass.Annotation))
            if (e.Str(VisibilityGraphics.DxfImportKey) is { } imp)
                (layersOf.TryGetValue(imp, out var set) ? set : layersOf[imp] = []).Add(e.Str("layer") ?? "0");
        foreach (var (id, rec) in recorded)
        {
            var viewId = (string?)rec?["viewId"];
            if (view.Str("kind") != "3d" && viewId != view.Id) continue;
            o.Add((JsonNode)new JsonObject
            {
                ["id"] = id, ["kind"] = "dxf", ["name"] = (string?)rec?["file"] ?? "DXF", ["viewId"] = viewId,
                ["layers"] = new JsonArray((layersOf.GetValueOrDefault(id) ?? []).Select(l => (JsonNode)l).ToArray()),
            });
        }
        foreach (var img in m.OfClass("LapinViewImage").Where(e => e.Str("viewId") == view.Id))
            o.Add((JsonNode)new JsonObject { ["id"] = img.Id, ["kind"] = "image", ["name"] = img.Name, ["layers"] = new JsonArray() });
        return o;
    }

    /// <summary>A 3D view's looks: what it hides, a link halftone in it, the parts its subcategories hide.</summary>
    public static JsonObject Looks3d(IQueryContext q, Entity view)
    {
        var m = q.Model;
        var vg = VisibilityGraphics.Of(m, view);
        var lod = ViewDetail.Of(m, view, vg);
        var lessDetail = lod < PlanDetail.Lod300;
        var o = new JsonObject();
        foreach (var e in m.Entities)
        {
            if (e.Class == IfcClass.Grid)
            {
                if (vg.Hides(e) || vg.HidesAnnotation("grids")) o[e.Id] = new JsonObject { ["hidden"] = true };
                continue;
            }
            if (Spatial.StoreyOf(m, e.Id) == null) continue;
            if (vg.Hides(e) || lod < PlanDetail.Lod350 && ReferenceLayers.CategoryOf(e) == "steelConnections") { o[e.Id] = new JsonObject { ["hidden"] = true }; continue; }
            JsonObject? look = null;
            // A halftone, a transparency (opacity), a filter's colour (decision 394).
            if (vg.OpacityOf(e) is { } op) look = new JsonObject { ["opacity"] = Math.Round(op, 3) };
            if (vg.ColorOf(e) is { } color && color != vg.HalftoneColor) (look ??= new JsonObject())["color"] = color;
            // A 3D view under LOD 300 (decisions 401, 404, 405) leaves out the details of doors and windows (sills, boards, hardware), their glazing bars and handles (and at LOD 100 their sashes) and the openings' linings.
            var details = lessDetail && e.Class is IfcClass.Door or IfcClass.Window or IfcClass.Wall;
            if ((vg.HiddenSubs(e) != null || details || vg.HasSubGraphics) && q.Geometry(e.Id) is { } geo)
            {
                var parts = new JsonObject();
                foreach (var p in geo.Parts)
                {
                    if (p.Key is not { } k || parts.ContainsKey(k)) continue;
                    if (vg.HidesPart(e, k) || details && !PlanDetail.Shows(e.Class, k, lod)) { parts[k] = new JsonObject { ["hidden"] = true }; continue; }
                    // A subcategory's graphics (decision 682): halftone as a halftone element (35 % opaque), its fill colour as the part's colour.
                    if (vg.SubGraphics(e, k) is { } sub)
                    {
                        var pl = new JsonObject();
                        if ((string?)sub.Sub["fillColor"] is { Length: 7 } fc) pl["color"] = fc;
                        if (sub.Sub["halftone"] is JsonValue hv && hv.TryGetValue<bool>(out var half) && half) pl["opacity"] = 0.35;
                        if (pl.Count > 0) parts[k] = pl;
                    }
                }
                if (parts.Count > 0) (look ??= new JsonObject())["parts"] = parts;
            }
            if (look != null) o[e.Id] = look;
        }
        return o;
    }
}
