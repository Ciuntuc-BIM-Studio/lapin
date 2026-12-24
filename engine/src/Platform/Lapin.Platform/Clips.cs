using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Copy and paste between projects (forum topic 435, docs/plan-copy-between-projects.md): the selection written as a clip, a
/// JSON text the interface puts on the system clipboard (so it crosses windows and browser tabs), and pasted into any project.
///
/// <para>The clip is <c>{format: "lapin-clip", version: 1, lapin: {…header}, project, base: [x, y, z], storey: {name, elevation},
/// storeys: [{ref, name, elevation, height}], entities: [item], relations: [{class, relating, related, attrs?}], types: [item],
/// resources: [item], styles: {textStyles, dimStyles}, groups: [{name, members}], outside: [ref]}</c>. An item is a type pack's
/// (<see cref="TypePacks"/>: <c>{ref, class, name, predefinedType?, attrs, material?}</c>), an entity's also with <c>storey</c>
/// (the index of the storey it stood on), <c>view</c> (a drafted shape's: <c>{kind, storey?, scale?}</c>) and <c>known</c> (its
/// class one the copying edition authors). The entities are the selection, what each hosts (openings, doors, windows), its
/// parts, its own material usage, what its module names as going with it (a room's finishes: <see cref="IStoreyCopy.Riders"/>)
/// and the tags and dimensions that name only copied elements; the types, layer sets, materials, profiles and the text and
/// dimension styles they name come as resources. The spatial structure never goes in: each element keeps the name and level of
/// its storey.</para>
///
/// <para>Pasted (one undo step): the resources first, by the type pack rules (a material of the same name is the project's, an
/// identical type is reused, one that differs comes in as „Name (2)”; a text or dimension style the project has by name is its
/// own), then the elements with new GlobalIds, every link among them remapped; a link to an element left behind goes. Each goes
/// onto the storey of its storey's name when the project has one (another project) or onto the active storey (the same project,
/// or none of that name), at the same height over it; a drafted shape onto the active view when it is a view of its own (a
/// drafting view, a section, an elevation: forum topic 619), else onto its storey's plan, or onto the active view when it was
/// drawn elsewhere. An element whose class this edition has no module for is left out, with what it hosts, and named.</para>
/// </summary>
public static class Clips
{
    public const string Format = "lapin-clip";

    public static LibraryFile.Spec Spec => LibraryFile.Of(Format);

    static readonly HashSet<string> Structure = [IfcClass.Project, IfcClass.Site, IfcClass.Building, IfcClass.BuildingStorey];

    /// <summary>The attributes a drafted shape names a drafting style by: the style's list in the standards.</summary>
    static readonly (string Key, string List)[] StyleKeys = [("textStyle", "textStyles"), ("dimStyle", "dimStyles")];

    // ------------------------------------------------------------ copy

    /// <summary>The selection <paramref name="ids"/> as a clip, with everything it needs; its base point given or its lowest corner.</summary>
    /// <param name="viewId">The view the copy is made in: a 2D view of the model's (a plan, a section, an elevation) draws the copied
    /// elements into the clip (<see cref="ClipDrawings"/>), for a drafting view to take them as drawing (forum topic 619).</param>
    public static JsonObject Copy(IQueryContext q, IReadOnlyList<string> ids, Vec3? basePoint = null, string? viewId = null)
    {
        var m = q.Model;
        var (expanded, groupIds) = Groups.Expand(m, ids);
        var picked = expanded.Distinct().Select(id => m.Get(id)).OfType<Entity>().ToList();
        var list = new List<Entity>();
        var inClip = new HashSet<string>();
        var hooks = q.Services.All<IStoreyCopy>().ToList();
        void Take(Entity e)
        {
            if (!inClip.Add(e.Id)) return;
            list.Add(e);
            // What it hosts (an opening, the door in it), its parts, its own material usage, what its module names as going with it.
            foreach (var o in m.RelatedOf(e.Id, IfcClass.RelVoidsElement).ToList()) Take(o);
            foreach (var o in m.RelatedOf(e.Id, IfcClass.RelFillsElement).ToList()) Take(o);
            foreach (var o in m.RelatedOf(e.Id, IfcClass.RelAggregates).ToList()) Take(o);
            if (m.RelatingOf(e.Id, IfcClass.RelAssociatesMaterial) is { Class: IfcClass.MaterialLayerSetUsage } usage) Take(usage);
            foreach (var rider in hooks.SelectMany(h => h.Riders(m, e)).ToList()) Take(rider);
        }
        var chosen = picked.Select(e => e.Id).ToHashSet();
        foreach (var e in picked)
        {
            // A sheet is no element to copy (Duplicate sheet copies one, with what is drawn on its paper).
            if (Structure.Contains(e.Class) || e.Class is Views.Class or Groups.Class or Sheets.Class) continue;
            if (e.Class == IfcClass.Annotation) { if (e.Str("viewId") != null || SheetSymbol(m, e) != null) Take(e); continue; }
            // A door or window goes with its wall, an opening with what it voids.
            if ((StoreyMove.Host(m, e) ?? (e.Class == IfcClass.OpeningElement ? m.RelatingOf(e.Id, IfcClass.RelVoidsElement) : null)) is { } host)
            {
                if (!chosen.Contains(host.Id)) throw new CommandException($"„{e.Name}” is copied with „{host.Name}”: select that.");
                continue;
            }
            Take(e);
        }
        if (list.Count == 0) throw new CommandException("Select what to copy.");
        // The tags and dimensions that name only copied elements go with them.
        foreach (var n in m.OfClass(IfcClass.Annotation).ToList())
            if (!inClip.Contains(n.Id) && StoreyCopy.Follows(m, n, inClip)) Take(n);

        // What they need: their types, materials, layer sets, profiles and whatever else their attributes name.
        var resources = new List<Entity>();
        var inResources = new HashSet<string>();
        var queue = new Queue<Entity>();
        bool IsResource(Entity x) => !inClip.Contains(x.Id) && !Structure.Contains(x.Class) && x.Class is not (IfcClass.Space or Views.Class or Groups.Class or IfcClass.Annotation or IfcClass.OpeningElement or IfcClass.MaterialLayerSetUsage)
            && !x.Class.StartsWith("IfcRel", StringComparison.Ordinal) && m.RelatingOf(x.Id, IfcClass.RelContainedInSpatialStructure) is null
            && m.RelatingOf(x.Id, IfcClass.RelDefinesByType) is null && q.Describe(x.Class)?.Kind != "element";
        void Need(string id)
        {
            if (m.Get(id) is { } x && IsResource(x) && inResources.Add(id)) { resources.Add(x); queue.Enqueue(x); }
        }
        foreach (var e in list)
        {
            foreach (var rel in m.RelatedBy(e.Id).Where(r => r.Class is not (IfcClass.RelContainedInSpatialStructure or Groups.Rel))) Need(rel.Relating);
            foreach (var r in TypePacks.References(m, e.Attrs)) Need(r);
        }
        while (queue.Count > 0)
        {
            var x = queue.Dequeue();
            if (m.RelatingOf(x.Id, IfcClass.RelAssociatesMaterial) is { } assoc) Need(assoc.Id);
            foreach (var r in TypePacks.References(m, x.Attrs)) Need(r);
        }
        var types = resources.Where(x => q.Describe(x.Class) is { Kind: "type" } || q.Describe(x.Class) is null && x.Class.EndsWith("Type", StringComparison.Ordinal)).ToList();
        var typeIds = types.Select(t => t.Id).ToHashSet();

        // The storeys they stand on (and any a link names), by name and level.
        var storeys = new List<Entity>();
        int StoreyIndex(Entity s) { var i = storeys.FindIndex(x => x.Id == s.Id); if (i < 0) { storeys.Add(s); i = storeys.Count - 1; } return i; }
        var outside = new HashSet<string>();
        var inAll = inClip.Concat(inResources).ToHashSet();
        void Outside(JsonNode? n)
        {
            switch (n)
            {
                case JsonValue v when v.TryGetValue<string>(out var s) && s.Length > 8 && !inAll.Contains(s) && m.Get(s) is { } x:
                    if (x.Class == IfcClass.BuildingStorey) StoreyIndex(x); else outside.Add(s);
                    break;
                case JsonArray a: foreach (var y in a) Outside(y); break;
                case JsonObject o: foreach (var (_, y) in o) Outside(y); break;
            }
        }
        var entities = new JsonArray();
        foreach (var e in list)
        {
            var item = SheetSymbol(m, e) is { } sheetOwn ? PaperItem(e, sheetOwn) : Item(e);
            if (Spatial.StoreyOf(m, e.Id) is { } s) item["storey"] = StoreyIndex(s);
            if (e.Class == IfcClass.Annotation && e.Str("viewId") is { } vid && Views.Find(m, vid) is { } view)
            {
                var vo = new JsonObject { ["kind"] = view.Str("kind") ?? "plan" };
                if (StoreyCopy.PlanStorey(m, e) is { } ps && m.Get(ps) is { } planStorey) vo["storey"] = StoreyIndex(planStorey);
                if (view.NumOrNull("scale") is { } sc) vo["scale"] = sc;
                item["view"] = vo;
            }
            else if (SheetSymbol(m, e) != null) item["view"] = new JsonObject { ["kind"] = PaperViews.Kind, ["scale"] = 1 };
            item["known"] = q.Describe(e.Class) != null;
            Outside(e.Attrs);
            entities.Add((JsonNode)item);
        }

        // The relationships among them (their storeys' apart: each says its own), a type's or a material's to the copied elements alone.
        var relations = new JsonArray();
        foreach (var rel in list.SelectMany(e => m.RelationsOf(e.Id)).DistinctBy(r => r.Id))
        {
            if (rel.Class is IfcClass.RelContainedInSpatialStructure or Groups.Rel || !inAll.Contains(rel.Relating)) continue;
            if (rel.Class == Joins.Class && !rel.Related.All(inClip.Contains)) continue;
            var related = rel.Related.Where(inClip.Contains).ToList();
            if (related.Count == 0) continue;
            var ro = new JsonObject { ["class"] = rel.Class, ["relating"] = rel.Relating, ["related"] = new JsonArray([.. related.Select(x => (JsonNode)x)]) };
            if (rel.Attrs is { } ra) ro["attrs"] = ra.DeepClone();
            relations.Add((JsonNode)ro);
        }

        // The text and dimension styles the drafted shapes (and those dimension styles) name.
        var book = Standards.ToJson(DraftingResources.Book(m));
        var styles = new JsonObject();
        var wanted = StyleKeys.ToDictionary(k => k.List, _ => new HashSet<string>());
        foreach (var e in list.Where(x => x.Class == IfcClass.Annotation))
            foreach (var (key, listKey) in StyleKeys)
                if (e.Str(key) is { Length: > 0 } sid) wanted[listKey].Add(sid);
        foreach (var d in (book["dimStyles"] as JsonArray ?? []).OfType<JsonObject>().Where(d => wanted["dimStyles"].Contains((string?)d["id"] ?? "")))
            if ((string?)d["textStyle"] is { Length: > 0 } ts) wanted["textStyles"].Add(ts);
        foreach (var (_, listKey) in StyleKeys)
        {
            var found = (book[listKey] as JsonArray ?? []).OfType<JsonObject>().Where(s => wanted[listKey].Contains((string?)s["id"] ?? "")).Select(s => (JsonNode)s.DeepClone()).ToArray();
            if (found.Length > 0) styles[listKey] = new JsonArray(found);
        }

        var groups = new JsonArray();
        foreach (var g in groupIds)
            if (m.Get(g) is { } group && Groups.MembersOf(m, g).Where(inClip.Contains).ToList() is { Count: > 0 } members)
                groups.Add((JsonNode)new JsonObject { ["name"] = group.Name, ["members"] = new JsonArray([.. members.Select(x => (JsonNode)x)]) });

        // The model elements as the view they were copied in draws them, with the annotations that name them (forum topic 619).
        JsonObject? drawing = null;
        var model = list.Where(e => e.Class != IfcClass.Annotation).Select(e => e.Id).ToHashSet();
        if (viewId != null && model.Count > 0 && Views.Find(m, viewId) is { } source && ClipDrawings.Draws(source))
        {
            var followers = list.Where(e => e.Class == IfcClass.Annotation && NamesAny(e.Attrs, model)).Select(e => e.Id).ToHashSet();
            try { drawing = ClipDrawings.Capture(q, source, list, followers); }
            catch (CommandException) { drawing = null; }
        }

        var (low, high) = Extent(q, list, storeys);
        var at = basePoint ?? low;
        var first = storeys.FirstOrDefault();
        var o = new JsonObject
        {
            ["project"] = Spatial.Project(m)?.Id,
            ["base"] = new JsonArray(R(at.X), R(at.Y), R(at.Z)),
            // Where it lies in plan (its lowest corner to its highest), for the placing step's ghost.
            ["extent"] = new JsonArray(R(low.X), R(low.Y), R(high.X), R(high.Y)),
            ["storey"] = first is null ? null : new JsonObject { ["name"] = first.Name, ["elevation"] = first.Num("elevation") },
            ["storeys"] = new JsonArray([.. storeys.Select((s, i) => (JsonNode)new JsonObject
            {
                ["ref"] = s.Id, ["name"] = s.Name, ["elevation"] = s.Num("elevation"), ["height"] = s.Num("height", 3),
            })]),
            ["entities"] = entities,
            ["relations"] = relations,
            ["types"] = new JsonArray([.. types.Select(t => (JsonNode)TypeItem(m, t, inResources))]),
            ["resources"] = new JsonArray([.. resources.Where(x => !typeIds.Contains(x.Id)).Select(x => (JsonNode)Item(x))]),
            ["styles"] = styles,
            ["groups"] = groups,
            ["outside"] = new JsonArray([.. outside.Select(x => (JsonNode)x)]),
        };
        if (drawing != null) o["drawing"] = drawing;
        return LibraryFile.Write(Spec, o, LibraryFile.SourceOf(m));
    }

    /// <summary>Whether a tree names any of <paramref name="ids"/> (an annotation naming a copied element: a tag, a dimension on it).</summary>
    static bool NamesAny(JsonNode? n, IReadOnlySet<string> ids) => n switch
    {
        JsonValue v => v.TryGetValue<string>(out var s) && ids.Contains(s),
        JsonArray a => a.Any(x => NamesAny(x, ids)),
        JsonObject o => o.Any(x => NamesAny(x.Value, ids)),
        _ => false,
    };

    static double R(double v) => Math.Round(v, 6);

    /// <summary>The sheet of a symbol placed on the sheet itself (<c>sheetId</c>, paper mm, y down: Place symbol on a sheet); null for any other.</summary>
    static Entity? SheetSymbol(IModelView m, Entity e) =>
        e.Class == IfcClass.Annotation && e.PredefinedType == Symbols.Predefined && e.Str("viewId") == null && e.Str("sheetId") is { } sid && m.Get(sid) is { Class: Sheets.Class } sheet ? sheet : null;

    /// <summary>
    /// A sheet's own symbol as the clip holds it: on its paper's view (<c>paper:&lt;sheet&gt;</c>, metres, y up), as anything drawn on the
    /// paper is, so it pastes onto any paper or view the same way: its point taken across (y runs up there), its turn as it reads on the paper.
    /// </summary>
    static JsonObject PaperItem(Entity e, Entity sheet)
    {
        var o = Item(e);
        var attrs = (JsonObject)o["attrs"]!;
        attrs.Remove("sheetId");
        attrs["viewId"] = PaperViews.IdOf(sheet.Id);
        if (Args.TryPoint(attrs["at"]) is { } at) { var v = PaperViews.ToView(at, Sheets.PaperOf(sheet).H); attrs["at"] = new JsonArray(R(v.X), R(v.Y)); }
        return o;
    }

    static JsonObject Item(Entity e)
    {
        var o = new JsonObject { ["ref"] = e.Id, ["class"] = e.Class, ["name"] = e.Name };
        if (e.PredefinedType != null) o["predefinedType"] = e.PredefinedType;
        o["attrs"] = e.CloneAttrs();
        return o;
    }

    static JsonObject TypeItem(IModelView m, Entity t, IReadOnlySet<string> resources)
    {
        var o = Item(t);
        if (m.RelatingOf(t.Id, IfcClass.RelAssociatesMaterial) is { } assoc && resources.Contains(assoc.Id)) o["material"] = assoc.Id;
        return o;
    }

    /// <summary>
    /// The clip's lowest and highest corners in plan, on its first storey's level: where its elements' bodies (else its drafted
    /// shapes' points) begin and end.
    /// </summary>
    static (Vec3 Min, Vec2 Max) Extent(IQueryContext q, IReadOnlyList<Entity> list, IReadOnlyList<Entity> storeys)
    {
        double x = double.PositiveInfinity, y = double.PositiveInfinity, X = double.NegativeInfinity, Y = double.NegativeInfinity;
        void Add(double px, double py, double qx, double qy) { x = Math.Min(x, px); y = Math.Min(y, py); X = Math.Max(X, qx); Y = Math.Max(Y, qy); }
        foreach (var e in list)
        {
            if (e.Class == IfcClass.Annotation || q.Model.RelatingOf(e.Id, IfcClass.RelContainedInSpatialStructure) is null) continue;
            if (q.Geometry(e.Id) is not { } g) continue;
            foreach (var p in g.Parts)
                if (p.Solid is { } solid && Measure.Bounds(solid) is { } b) Add(b.Min.X, b.Min.Y, b.Max.X, b.Max.Y);
        }
        if (double.IsInfinity(x))
            foreach (var e in list.Where(e => e.Class == IfcClass.Annotation))
            {
                if (SheetSymbol(q.Model, e) is { } sheet)
                {
                    if (Args.TryPoint(PaperItem(e, sheet)["attrs"]!["at"]) is { } sp) Add(sp.X, sp.Y, sp.X, sp.Y);
                    continue;
                }
                foreach (var key in new[] { "at", "start", "end", "a", "b" })
                    if (Args.TryPoint(e.Attrs[key]) is { } p) Add(p.X, p.Y, p.X, p.Y);
                // A drafted shape's own points (a line's ends, a polyline's corners, a circle's centre), a dimension's string.
                if (e.Attrs["shape"] is JsonObject sh)
                {
                    foreach (var key in new[] { "a", "b", "c" })
                        if (Args.TryPoint(sh[key]) is { } p) Add(p.X, p.Y, p.X, p.Y);
                    foreach (var p in (sh["pts"] as JsonArray ?? []).Select(Args.TryPoint).OfType<Vec2>()) Add(p.X, p.Y, p.X, p.Y);
                }
                foreach (var p in (e.Attrs["pts"] as JsonArray ?? []).Select(Args.TryPoint).OfType<Vec2>()) Add(p.X, p.Y, p.X, p.Y);
            }
        if (double.IsInfinity(x)) (x, y, X, Y) = (0, 0, 0, 0);
        return (new Vec3(x, y, storeys.FirstOrDefault()?.Num("elevation") ?? 0), new Vec2(X, Y));
    }

    // ------------------------------------------------------------ the clip read

    public sealed record ClipItem(string Ref, string Class, string Name, string? PredefinedType, JsonObject Attrs, int? Storey, JsonObject? View, bool Known);
    public sealed record ClipRelation(string Class, string Relating, IReadOnlyList<string> Related, JsonObject? Attrs);
    public sealed record ClipStorey(string Ref, string Name, double Elevation, double Height);

    public sealed record Clip(string? Project, Vec3 Base, IReadOnlyList<ClipStorey> Storeys, IReadOnlyList<ClipItem> Entities, IReadOnlyList<ClipRelation> Relations,
        TypePacks.Pack Pack, JsonObject Styles, IReadOnlyList<(string Name, IReadOnlyList<string> Members)> Groups, IReadOnlySet<string> Outside)
    {
        /// <summary>Its model elements as the view they were copied in draws them (<see cref="ClipDrawings"/>); null: copied in no such view.</summary>
        public JsonObject? Drawing { get; init; }
    }

    /// <summary>Whether a text is a clip (what the system clipboard holds when Lapin copied elements): its JSON says so.</summary>
    public static bool IsClip(string? text) => text?.TrimStart('﻿', ' ', '\n', '\r', '\t') is { } t && t.StartsWith('{') && LibraryFile.Detect(t)?.Format == Format;

    /// <summary>A clip read and checked; a bad one refused whole, with a sentence.</summary>
    public static Clip Read(string text)
    {
        var o = LibraryFile.Read(text, Spec).Root;
        var refs = new HashSet<string>();
        TypePacks.PackItem PackItemOf(JsonNode? n)
        {
            const string Shape = "Every item of a clip has a ref, a class, a name and its attrs.";
            if (n is not JsonObject i || Args.Str(i["ref"], "A clip item's ref") is not { Length: > 0 } r || Args.Str(i["class"], "A clip item's class") is not { Length: > 0 } cls
                || Args.Str(i["name"], "A clip item's name") is not { } name || i["attrs"] is not JsonObject attrs)
                throw new CommandException(Shape);
            if (!refs.Add(r)) throw new CommandException($"The ref „{r}” is in the clip twice.");
            return new TypePacks.PackItem(r, cls, name, Args.Str(i["predefinedType"], "A clip item's predefinedType"), (JsonObject)attrs.DeepClone(), Args.Str(i["material"], "A clip item's material"));
        }
        var entities = (o["entities"] as JsonArray ?? []).Select(n =>
        {
            var p = PackItemOf(n);
            if (Structure.Contains(p.Class) || p.Class.StartsWith("IfcRel", StringComparison.Ordinal)) throw new CommandException($"„{p.Name}” is a {p.Class}: a clip holds no spatial structure.");
            var storey = Json.Number(n!["storey"]) is { } sv ? (int?)sv : null;
            return new ClipItem(p.Ref, p.Class, p.Name, p.PredefinedType, p.Attrs, storey, n["view"]?.DeepClone() as JsonObject, n["known"] is not JsonValue kv || !kv.TryGetValue<bool>(out var k) || k);
        }).ToList();
        if (entities.Count == 0) throw new CommandException("The clip holds nothing to paste.");
        var types = (o["types"] as JsonArray ?? []).Select(PackItemOf).ToList();
        var resources = (o["resources"] as JsonArray ?? []).Select(PackItemOf).ToList();
        if (types.Concat(resources).FirstOrDefault(x => Structure.Contains(x.Class) || x.Class == IfcClass.Space) is { } bad)
            throw new CommandException($"„{bad.Name}” is a {bad.Class}: it cannot come as a resource.");
        var storeys = (o["storeys"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(s => new ClipStorey(Args.Str(s["ref"], "A clip storey's ref") ?? "", Args.Str(s["name"], "A clip storey's name") ?? "", Json.Number(s["elevation"]) ?? 0, Json.Number(s["height"]) ?? 3)).ToList();
        var relations = (o["relations"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(r => new ClipRelation(Args.Str(r["class"], "A clip relation's class") ?? "", Args.Str(r["relating"], "A clip relation's relating") ?? "", (r["related"] as JsonArray ?? []).Select(x => Args.Str(x, "A clip's id")).OfType<string>().ToList(), r["attrs"]?.DeepClone() as JsonObject))
            .Where(r => r.Class.StartsWith("IfcRel", StringComparison.Ordinal) && r.Class != IfcClass.RelContainedInSpatialStructure && r.Relating.Length > 0 && r.Related.Count > 0).ToList();
        var groups = (o["groups"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(g => (Args.Str(g["name"], "A clip group's name") ?? "Group", (IReadOnlyList<string>)(g["members"] as JsonArray ?? []).Select(x => Args.Str(x, "A clip's id")).OfType<string>().ToList())).ToList();
        var b = o["base"] as JsonArray;
        var at = new Vec3(Json.Number(b?[0]) ?? 0, Json.Number(b?.Count > 1 ? b[1] : null) ?? 0, Json.Number(b?.Count > 2 ? b[2] : null) ?? 0);
        return new Clip(Args.Str(o["project"], "A clip's project"), at, storeys, entities, relations, new TypePacks.Pack(null, types, resources),
            o["styles"] as JsonObject ?? [], groups, (o["outside"] as JsonArray ?? []).Select(x => Args.Str(x, "A clip's id")).OfType<string>().ToHashSet())
        {
            Drawing = o["drawing"] is JsonObject { } d && d["items"] is JsonArray ? (JsonObject)d.DeepClone() : null,
        };
    }

    // ------------------------------------------------------------ paste

    /// <summary>
    /// The clip pasted (one undo step): onto <paramref name="active"/> (or the storey of the same name, <paramref name="sameStoreys"/>),
    /// drafted shapes from elsewhere onto <paramref name="activeView"/>, moved by <paramref name="by"/> from where they were (or their
    /// base put at <paramref name="at"/>). Onto a drafting view, the model elements come as their drawing (forum topic 619): the clip's
    /// <see cref="Clip.Drawing"/> as drafting, grouped with the rest, a dimension between them kept as a free one, their tags in the drawing.
    /// </summary>
    public static JsonObject Paste(ICommandContext ctx, Clip clip, Entity active, string? activeView, bool sameStoreys, Vec2 by, Vec2? at = null)
    {
        var m = ctx.Model;
        // What this edition has no module for is left out, with what it hosts and its parts.
        var leftOut = clip.Entities.Where(e => e.Known && ctx.Describe(e.Class) == null).Select(e => e.Ref).ToHashSet();
        var hostOf = new Dictionary<string, string>();
        foreach (var r in clip.Relations.Where(r => r.Class is IfcClass.RelVoidsElement or IfcClass.RelFillsElement or IfcClass.RelAggregates))
            foreach (var x in r.Related) hostOf.TryAdd(x, r.Relating);
        bool HostLeft(string id) { for (var i = 0; i < 32 && hostOf.TryGetValue(id, out var h); i++, id = h) if (leftOut.Contains(h)) return true; return false; }
        foreach (var e in clip.Entities) if (HostLeft(e.Ref)) leftOut.Add(e.Ref);
        // What belongs to them alone (a wall's own layer usage) goes with them.
        foreach (var e in clip.Entities.Where(e => !e.Known && !leftOut.Contains(e.Ref)))
        {
            var others = clip.Relations.Where(r => r.Relating == e.Ref || r.Related.Contains(e.Ref))
                .SelectMany(r => r.Related.Append(r.Relating)).Where(x => x != e.Ref && clip.Entities.Any(c => c.Ref == x)).ToList();
            if (others.Count > 0 && others.All(leftOut.Contains)) leftOut.Add(e.Ref);
        }

        // A drafting view holds drawing alone (forum topic 619): the model elements come as the drawing the clip carries of them, their
        // tags drawn in it; a dimension between them stays, a free one measuring the drawing; none of their types or materials comes.
        var onto = activeView != null ? Views.Find(m, activeView) : null;
        // A sheet's paper holds drawing alone too, at 1:1 (decision 620): the drawing comes scaled to print the size it printed.
        var ontoPaper = PaperViews.Is(onto);
        var asDrawing = onto != null && (onto.Str("kind") == "drafting" || ontoPaper) && clip.Entities.Any(e => e.Class != IfcClass.Annotation);
        var drawn = new HashSet<string>();
        var undrawn = new List<ClipItem>();
        var freed = new Dictionary<string, JsonArray?>();
        IDraftingImport? drafting = null;
        if (asDrawing)
        {
            drafting = ctx.Services.All<IDraftingImport>().FirstOrDefault() ?? throw new CommandException("This edition of Lapin has no drafting to draw the copied elements with.");
            var modelRefs = clip.Entities.Where(e => e.Class != IfcClass.Annotation).Select(e => e.Ref).ToHashSet();
            foreach (var e in clip.Entities)
            {
                if (modelRefs.Contains(e.Ref))
                {
                    drawn.Add(e.Ref);
                    if (clip.Drawing == null && e.Known && !hostOf.ContainsKey(e.Ref) && !leftOut.Contains(e.Ref)) undrawn.Add(e);
                }
                else if (NamesAny(e.Attrs, modelRefs))
                {
                    if (ClipDrawings.IsDimension(e.Attrs, e.PredefinedType)) freed[e.Ref] = clip.Drawing?["dims"]?[e.Ref] as JsonArray;
                    else drawn.Add(e.Ref);
                }
            }
            if (clip.Drawing != null && at is { } a0) by = a0 - ClipDrawings.Base(clip.Drawing);
        }

        // The storeys: of the same name, else the active one.
        var targetStoreys = Spatial.Storeys(m).ToList();
        Entity StoreyFor(int? index)
        {
            if (index is not { } i || i < 0 || i >= clip.Storeys.Count) return active;
            if (sameStoreys && targetStoreys.FirstOrDefault(s => string.Equals(s.Name.Trim(), clip.Storeys[i].Name.Trim(), StringComparison.OrdinalIgnoreCase)) is { } same) return same;
            return active;
        }

        // Drafted shapes: onto the active view when it is a view of its own (a drafting view, a section, an elevation: forum topic
        // 619, a level's details kept in a drafting view); onto a plan, the plan of their own storey (of its name, or the active one).
        var ownView = activeView != null && Views.Find(m, activeView) is { } avw && (avw.Str("kind") ?? "plan") != "plan";
        string? ViewFor(ClipItem e)
        {
            if (ownView) return activeView;
            var kind = (string?)e.View?["kind"] ?? "plan";
            if (kind == "plan" && Json.Number(e.View?["storey"]) is { } si)
            {
                var s = StoreyFor((int)si);
                if (activeView != null && Views.Find(m, activeView) is { } av && (av.Str("kind") ?? "plan") == "plan" && av.Str("storeyId") == s.Id) return activeView;
                return "plan:" + s.Id;
            }
            return activeView != null && Views.Find(m, activeView) != null ? activeView : null;
        }
        foreach (var e in clip.Entities.Where(e => e.Class == IfcClass.Annotation && !leftOut.Contains(e.Ref)))
            if (ViewFor(e) == null) leftOut.Add(e.Ref);
        var placing = clip.Entities.Where(e => !leftOut.Contains(e.Ref) && !drawn.Contains(e.Ref)).ToList();
        if (asDrawing && clip.Drawing == null && !placing.Any(e => e.Known))
            throw new CommandException(ontoPaper
                ? "A sheet takes the model's elements as drawing only: copy them in a plan, a section or an elevation, then paste them here (or place that view on the sheet)."
                : "A drafting view takes the model's elements as drawing: copy them in a plan, a section or an elevation, then paste them here.");
        if (!placing.Any(e => e.Known) && !(asDrawing && clip.Drawing != null))
            throw new CommandException($"Nothing in the clip can be pasted here: {Names(clip, leftOut)} {(leftOut.Count == 1 ? "comes" : "come")} from a module this edition of Lapin does not have, or from a view it cannot find.");

        // Between a view of the model's scale and a sheet's paper (1:1, paper metres): what is drawn is scaled to print the size it
        // printed, by the view's scale (1/scale onto paper, scale off it); between views of the model, or papers, it keeps its size.
        var factors = new Dictionary<string, double>();
        foreach (var e in placing.Where(e => e.Class == IfcClass.Annotation))
            if (PaperFactor(m, e, ViewFor(e)) is var k && Math.Abs(k - 1) > 1e-12) factors[e.Ref] = k;
        var drawingFactor = asDrawing && clip.Drawing != null && ontoPaper ? 1 / DrawingScale(clip.Drawing) : 1;
        if ((factors.Count > 0 || Math.Abs(drawingFactor - 1) > 1e-12) && at == null)
            throw new CommandException("Click where it goes: drawing taken between a sheet's paper and a view changes its size, so it keeps no place of its own there.");

        // The resources by the type pack rules: types reused or made, materials matched by name.
        var keptTypes = clip.Pack.Types.Where(t => ctx.Describe(t.Class) != null || !t.Class.EndsWith("Type", StringComparison.Ordinal)).ToList();
        var roots = new HashSet<string>();
        var known = clip.Pack.Types.Concat(clip.Pack.Resources).Select(x => x.Ref).ToHashSet();
        foreach (var e in placing) CollectRefs(e.Attrs, known, roots);
        var placed = placing.Select(e => e.Ref).ToHashSet();
        foreach (var r in clip.Relations) if (known.Contains(r.Relating) && (!asDrawing || r.Related.Any(placed.Contains))) roots.Add(r.Relating);
        // As drawing, only what the drafting pasted names (a symbol's, a style's): none of the elements' types.
        if (asDrawing) keptTypes = [.. keptTypes.Where(t => roots.Contains(t.Ref))];
        var (typeOutcomes, map) = keptTypes.Count + clip.Pack.Resources.Count == 0 ? ([], new Dictionary<string, string>())
            : TypePacks.Bring(ctx, clip.Pack with { Types = keptTypes }, roots);
        var styleMap = Styles(ctx, clip.Styles);

        // The elements, each with a new GlobalId; a storey named by a link is the target's of that name.
        foreach (var e in placing) map[e.Ref] = ctx.NewId();
        foreach (var (s, i) in clip.Storeys.Select((s, i) => (s, i)))
            if (!map.ContainsKey(s.Ref)) map[s.Ref] = StoreyFor(i).Id;
        // A link to what was left behind goes (unless this is the same project and it is still there: copied alone, it names what its original named).
        var dropped = clip.Outside.Where(x => m.Get(x) is null).Concat(leftOut).ToHashSet();

        var made = new List<string>();
        var tops = new List<string>();
        foreach (var e in placing)
        {
            var attrs = MapTree(e.Attrs, map, dropped) as JsonObject ?? [];
            if (e.Class == IfcClass.Annotation)
            {
                attrs["viewId"] = ViewFor(e);
                // A dimension between elements that come as drawing: free, at its points as they were drawn.
                if (freed.TryGetValue(e.Ref, out var points))
                {
                    foreach (var k in new[] { "refs", "refA", "refB" }) attrs.Remove(k);
                    if (points != null) attrs["pts"] = points.DeepClone();
                }
                foreach (var (key, _) in StyleKeys)
                    if ((string?)attrs[key] is { } sid && styleMap.TryGetValue(sid, out var to)) attrs[key] = to;
            }
            var id = map[e.Ref];
            ctx.Add(new Entity(id, e.Class, e.Name, attrs, e.PredefinedType));
            made.Add(id);
            if (e.Storey is { } si)
            {
                var target = StoreyFor(si);
                Spatial.Contain(ctx, target.Id, id);
                if (si >= 0 && si < clip.Storeys.Count)
                {
                    // At the same height over its new storey: what keeps a height in the world (a datum, a Studio point) follows the level.
                    var cs = clip.Storeys[si];
                    var from = new Entity(cs.Ref, IfcClass.BuildingStorey, cs.Name, new JsonObject { ["elevation"] = cs.Elevation, ["height"] = cs.Height });
                    if (StoreyMove.Rehomed(ctx, m.Get(id)!, from, target, "storey") is { } rehomed) ctx.Replace(m.Get(id)!.With(attrs: rehomed));
                }
            }
            if (e.Class == IfcClass.Annotation || !hostOf.ContainsKey(e.Ref) && e.Storey != null) tops.Add(id);
        }
        // The relationships among them, and to their types and materials.
        foreach (var r in clip.Relations)
        {
            if (!map.TryGetValue(r.Relating, out var relating) || m.Get(relating) is null) continue;
            var related = r.Related.Where(x => map.ContainsKey(x) && !leftOut.Contains(x)).Select(x => map[x]).Where(x => m.Get(x) != null).ToList();
            if (related.Count == 0 || r.Class == Joins.Class && related.Count != r.Related.Count) continue;
            if (r.Attrs != null || r.Class == Joins.Class)
                ctx.AddRelation(new Relation(ctx.NewId(), r.Class, relating, related, MapTree(r.Attrs, map, dropped) as JsonObject));
            else ctx.RelateAll(r.Class, relating, related);
        }
        foreach (var (name, members) in asDrawing ? [] : clip.Groups.ToList())
            if (members.Where(map.ContainsKey).Select(x => map[x]).Where(x => m.Get(x) != null).ToList() is { Count: > 0 } ids) Groups.Make(ctx, name, ids);

        // Placed where the user put it.
        if (by.Length > 1e-9 && tops.Count > 0)
            ElementTransform.Run(ctx, new JsonObject { ["ids"] = new JsonArray([.. tops.Select(x => (JsonNode)x)]), ["op"] = "move", ["by"] = new JsonArray(by.X, by.Y) });

        // Scaled between the paper and a view about where the clip's base went (the point clicked).
        var anchor = (asDrawing && clip.Drawing != null ? ClipDrawings.Base(clip.Drawing) : new Vec2(clip.Base.X, clip.Base.Y)) + by;
        if (factors.Count > 0)
        {
            var rescale = ctx.Services.All<IDraftingImport>().FirstOrDefault() ?? throw new CommandException("This edition of Lapin has no drafting to scale the pasted drawing with.");
            foreach (var g in factors.Where(x => map.TryGetValue(x.Key, out var id) && m.Get(id) != null).GroupBy(x => x.Value))
                rescale.Rescale(ctx, [.. g.Select(x => map[x.Key])], anchor, g.Key);
        }

        // The model elements' drawing, made drafting where it goes, one group with what was pasted beside it.
        var drawing = asDrawing && clip.Drawing != null ? ClipDrawings.Paste(ctx, drafting!, clip.Drawing, activeView!, by, drawingFactor) : [];
        if (drawing.Count > 0) Groups.Make(ctx, ClipDrawings.GroupName(clip.Drawing!), [.. drawing, .. tops.Where(x => m.Get(x) != null)]);

        return new JsonObject
        {
            ["ids"] = new JsonArray([.. tops.Where(x => m.Get(x) != null).Concat(drawing).Select(x => (JsonNode)x)]),
            ["made"] = made.Count(x => m.Get(x) != null) + drawing.Count,
            // Onto a drafting view: the drafting the model elements' drawing became, and those that came with none (copied where no drawing is made).
            ["drawn"] = drawing.Count,
            ["undrawn"] = new JsonArray([.. undrawn.Select(e => (JsonNode)new JsonObject { ["name"] = e.Name, ["class"] = e.Class })]),
            ["types"] = new JsonArray([.. typeOutcomes.Select(t => (JsonNode)new JsonObject { ["name"] = t.Name, ["id"] = t.Id, ["status"] = t.Status })]),
            ["leftOut"] = new JsonArray([.. clip.Entities.Where(e => e.Known && leftOut.Contains(e.Ref) && !HostLeftOnly(e.Ref)).Select(e => (JsonNode)new JsonObject { ["name"] = e.Name, ["class"] = e.Class })]),
        };
        bool HostLeftOnly(string id) => hostOf.TryGetValue(id, out var h) && leftOut.Contains(h);
    }

    /// <summary>A view's scale for what is drawn on it: a sheet's paper 1, a 3D view none, any other its own (100 when it has none, as it draws).</summary>
    static double? ScaleOf(string? kind, double? scale) => kind switch { PaperViews.Kind => 1, "3d" => null, _ => scale is > 0 ? scale : 100 };

    /// <summary>The scale a clip's drawing was drawn at (100 when it says none).</summary>
    static double DrawingScale(JsonObject drawing) => Json.Number(drawing["view"]?["scale"]) is > 0 and var s ? s : 100;

    /// <summary>
    /// What a drafted item's points are scaled by pasted onto <paramref name="viewId"/>: 1 between two views of the model's scale or two
    /// papers; from a view onto a sheet's paper 1/its scale, from the paper onto a view that view's scale. Refused, with why, when the
    /// scale on the other side is not known (a 3D view's), rather than pasted at a size it never had.
    /// </summary>
    static double PaperFactor(IModelView m, ClipItem e, string? viewId)
    {
        if (viewId == null || Views.Find(m, viewId) is not { } to) return 1;
        var toKind = to.Str("kind") ?? "plan";
        var fromKind = (string?)e.View?["kind"] ?? "plan";
        var (fromPaper, toPaper) = (fromKind == PaperViews.Kind, toKind == PaperViews.Kind);
        if (fromPaper == toPaper) return 1;
        if (toPaper)
            return ScaleOf(fromKind, Json.Number(e.View?["scale"])) is { } s ? 1 / s
                : throw new CommandException($"„{e.Name}” was drawn in a 3D view, which has no scale: on a sheet it would have no size to print at. Copy it from a 2D view.");
        return ScaleOf(toKind, to.NumOrNull("scale")) is { } t ? t
            : throw new CommandException("What is drawn on a sheet's paper is sized in paper millimetres: paste it onto a sheet or a 2D view (a plan, a section, an elevation, a drafting view), whose scale sizes it; a 3D view has none.");
    }

    static string Names(Clip clip, IReadOnlySet<string> refs) =>
        string.Join(", ", clip.Entities.Where(e => e.Known && refs.Contains(e.Ref)).GroupBy(e => e.Class).Select(g => $"{g.Count()} {g.Key}"));

    static void CollectRefs(JsonNode? n, IReadOnlySet<string> known, HashSet<string> into)
    {
        switch (n)
        {
            case JsonValue v when v.TryGetValue<string>(out var s) && known.Contains(s): into.Add(s); break;
            case JsonArray a: foreach (var x in a) CollectRefs(x, known, into); break;
            case JsonObject o: foreach (var (_, x) in o) CollectRefs(x, known, into); break;
        }
    }

    /// <summary>A tree with every ref the map knows turned into the project's id, and those in <paramref name="dropped"/> taken out (a list's item, an object's key).</summary>
    static JsonNode? MapTree(JsonNode? n, IReadOnlyDictionary<string, string> map, IReadOnlySet<string> dropped)
    {
        static bool Gone(JsonNode? x, IReadOnlySet<string> d) => x is JsonValue v && v.TryGetValue<string>(out var s) && d.Contains(s);
        switch (n)
        {
            case JsonValue v when v.TryGetValue<string>(out var s) && map.TryGetValue(s, out var to): return JsonValue.Create(to);
            case JsonArray a: return new JsonArray([.. a.Where(x => !Gone(x, dropped)).Select(x => MapTree(x, map, dropped))]);
            case JsonObject o:
                var r = new JsonObject();
                foreach (var (k, x) in o) if (!Gone(x, dropped)) r[k] = MapTree(x, map, dropped);
                return r;
            default: return n?.DeepClone();
        }
    }

    /// <summary>
    /// The clip's text and dimension styles in the project's standards: one the project has by its id with the same name, or by
    /// its name, is the project's; any other added (under a new id when its own is taken). The clip's ids → the project's.
    /// </summary>
    static Dictionary<string, string> Styles(ICommandContext ctx, JsonObject styles)
    {
        var map = new Dictionary<string, string>();
        if (styles.Count == 0) return map;
        var raw = Standards.ToJson(DraftingResources.Book(ctx.Model));
        var changed = false;
        foreach (var (_, listKey) in StyleKeys)
        {
            if (styles[listKey] is not JsonArray given) continue;
            var list = raw[listKey] as JsonArray ?? [];
            foreach (var s in given.OfType<JsonObject>())
            {
                if ((string?)s["id"] is not { Length: > 0 } id) continue;
                var name = (string?)s["name"] ?? id;
                var mine = list.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id && string.Equals((string?)x["name"], name, StringComparison.OrdinalIgnoreCase))
                    ?? list.OfType<JsonObject>().FirstOrDefault(x => string.Equals(((string?)x["name"])?.Trim(), name.Trim(), StringComparison.OrdinalIgnoreCase));
                if (mine != null) { map[id] = (string)mine["id"]!; continue; }
                var entry = (JsonObject)s.DeepClone();
                var newId = list.OfType<JsonObject>().Any(x => (string?)x["id"] == id) ? $"{(listKey == "textStyles" ? "text" : "dim")}-{ctx.NewId()[..8]}" : id;
                entry["id"] = newId;
                if (listKey == "dimStyles" && (string?)entry["textStyle"] is { } ts && map.TryGetValue(ts, out var tsTo)) entry["textStyle"] = tsTo;
                list.Add((JsonNode)entry);
                map[id] = newId;
                changed = true;
            }
            raw[listKey] = list;
        }
        if (changed) DraftingResources.Write(ctx, raw);
        return map;
    }

    // ------------------------------------------------------------ commands

    public static void Register(IModuleRegistry r)
    {
        // Copy (Ctrl+C, Edit → Copy): {ids, base?: [x, y, z?], viewId? (the view it is made in: a plan's, a section's or an elevation's
        // drawing of the elements goes with it, for a drafting view)} → {text (the clip, one JSON line), count, base, extent: [x0, y0, x1, y1],
        // drawing?: {base, extent}}. A read: nothing changes.
        r.Query("clip.copy", (q, a) =>
        {
            var ids = Args.Ids(a);
            Vec3? at = a["base"] is JsonArray { Count: >= 2 } b ? new Vec3(Json.Number(b[0]) ?? 0, Json.Number(b[1]) ?? 0, b.Count > 2 ? Json.Number(b[2]) ?? 0 : 0) : null;
            var clip = Copy(q, ids, at, (string?)a["viewId"]);
            var count = (clip["entities"] as JsonArray)?.Count ?? 0;
            var o = new JsonObject { ["text"] = clip.ToJsonString(), ["count"] = count, ["base"] = clip["base"]?.DeepClone(), ["extent"] = clip["extent"]?.DeepClone() };
            if (clip["drawing"] is JsonObject d) o["drawing"] = new JsonObject { ["base"] = d["base"]?.DeepClone(), ["extent"] = d["extent"]?.DeepClone() };
            return o;
        });

        // {text} → {count, base, extent, sameProject, storeys: [name]}: what a clip holds, for the placing step; a text that is no clip refused.
        r.Query("clip.read", (q, a) =>
        {
            var text = (string?)a["text"] ?? "";
            var clip = Read(text);
            return new JsonObject
            {
                ["count"] = clip.Entities.Count,
                ["base"] = new JsonArray(clip.Base.X, clip.Base.Y, clip.Base.Z),
                ["extent"] = JsonNode.Parse(text)?["extent"]?.DeepClone(),
                ["sameProject"] = clip.Project != null && clip.Project == Spatial.Project(q.Model)?.Id,
                ["storeys"] = new JsonArray([.. clip.Storeys.Select(s => (JsonNode)s.Name)]),
            };
        });

        // Paste (Ctrl+V, Edit → Paste; Ctrl+Shift+V in place): {text, storeyId? (the active storey), viewId? (the active view), at?: [x, y]
        // (where the clip's base goes; none: in place), by?: [dx, dy], storeys?: "same" | "active"} → {ids, made, types, leftOut: [{name, class}]}.
        // Onto the storey of the same name by default when the clip comes from another project, onto the active one within the same project. One undo step.
        r.Command("clip.paste", "Paste", (ctx, a) =>
        {
            var clip = Read((string?)a["text"] ?? throw new CommandException("Nothing to paste: copy elements first."));
            // A storey the interface held that is no storey any more (or none: a drafting view has no storey of its own): the view's, else the first.
            var active = (string?)a["storeyId"] is { Length: > 0 } sid && ctx.Model.Get(sid) is { Class: IfcClass.BuildingStorey } given ? given
                : (string?)a["viewId"] is { } vid && Views.Find(ctx.Model, vid)?.Str("storeyId") is { } vs && ctx.Model.Get(vs) is { Class: IfcClass.BuildingStorey } vst ? vst
                : Spatial.Storeys(ctx.Model).FirstOrDefault() ?? throw new CommandException("The project has no storey to paste onto.");
            var mode = (string?)a["storeys"];
            if (mode is not (null or "same" or "active")) throw new CommandException("Paste onto the storeys of the same name (same) or onto the active storey (active).");
            var sameProject = clip.Project != null && clip.Project == Spatial.Project(ctx.Model)?.Id;
            var same = mode == null ? !sameProject : mode == "same";
            var at = Args.TryPoint(a["at"]);
            var by = at is { } p ? p - new Vec2(clip.Base.X, clip.Base.Y) : Args.TryPoint(a["by"]) ?? default;
            return Paste(ctx, clip, active, (string?)a["viewId"], same, by, at);
        });
    }
}
