using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// An outdoor space's own configurator (docs/plan-space-layout.md §1.11, decision 3591; stage 5): a terrace, loggia, balcony or
/// porch, an <c>IfcSpace</c> EXTERNAL whose settings are its own attributes (so its Lapin_Intent in IFC), shown in its Properties
/// and set by the layout's <c>rules.outdoor</c>:
/// <list type="bullet">
/// <item><c>outdoor</c>: its kind; <c>outdoorCovered</c>: under the floor above (a loggia) or open (a terrace on top);</item>
/// <item><c>outdoorSlab</c>: the floor under it, <c>building</c> (the storey's floor type: a loggia), <c>own</c> (an outdoor floor of its
/// own: a porch on the ground, a balcony), <c>roof</c> (a terrace over a room below: a roof-terrace build-up) or <c>none</c>;</item>
/// <item><c>outdoorFall</c>: its finish's fall to a drain (%), the screed sculpted (docs/plan-floor-slopes.md), the drain by its open side;</item>
/// <item><c>outdoorEdge</c> on its open sides (toward the outside, not toward rooms or another outdoor space): <c>railing</c>, <c>parapet</c>
/// or <c>none</c>, <c>outdoorEdgeHeight</c> high.</item>
/// </list>
/// What it makes (the floor, the railings or parapet walls) carries <c>outdoorOf</c> (the space) and <c>outdoorPart</c>; changed in
/// Properties, they are made again in the same undo step, each keeping its GlobalId (<see cref="Settle"/>). Where its floor and open
/// sides lie is kept on the space (<c>outdoorPlan</c>, written by the layout's build). The build-ups and heights are indicative.
/// </summary>
public static class OutdoorSpaces
{
    public const string KindKey = "outdoor", CoveredKey = "outdoorCovered", SlabKey = "outdoorSlab", FallKey = "outdoorFall",
        EdgeKey = "outdoorEdge", EdgeHeightKey = "outdoorEdgeHeight", PlanKey = "outdoorPlan", DefaultsKey = "outdoorDefaults",
        OfKey = "outdoorOf", PartKey = "outdoorPart",
        /// <summary>The railings' look on its open sides (a layout's <c>rules.railing</c>, decision 3811): {style, profile, barSize, postSize, postSpacing, balusterSpacing}; none: a bar railing.</summary>
        RailingKey = "outdoorRailing";

    /// <summary>The railing's settings a look may give (<see cref="Stairs.Railings"/>' fields).</summary>
    public static readonly string[] RailingLook = ["style", "profile", "barSize", "postSize", "postSpacing", "balusterSpacing"];

    /// <summary>
    /// A railing made with a look (<paramref name="look"/>: its style and sizes, unknown ones left out; null: as made): its fields
    /// written, each checked as Properties checks it.
    /// </summary>
    public static void Dress(ICommandContext ctx, string railingId, JsonObject? look)
    {
        if (look == null || ctx.Model.Get(railingId) is not { } e) return;
        var attrs = e.CloneAttrs();
        var fields = Stairs.Railings.Fields;
        foreach (var key in RailingLook)
            if (look[key] is { } v && fields.FirstOrDefault(f => f.Key == key) is { } f) attrs[key] = Lapin.Platform.Fields.Check(f, v.DeepClone(), ctx.Model);
        ctx.Replace(e.With(attrs: attrs));
    }

    public static readonly string[] SlabKinds = ["building", "own", "roof", "none"];
    public static readonly string[] EdgeKinds = ["railing", "parapet", "none"];
    /// <summary>The settings the configurator changes (a change to one makes the space's parts again).</summary>
    public static readonly string[] Settings = [KindKey, CoveredKey, SlabKey, FallKey, EdgeKey, EdgeHeightKey];

    public const string OwnTypeName = "Outdoor floor", RoofTypeName = "Roof terrace", ParapetTypeName = "Parapet 200";

    static IReadOnlyList<IReadOnlyDictionary<string, string[]>> Outdoor => FieldDescriptor.When(KindKey, "!");

    /// <summary>The fields a room shows when it is an outdoor space.</summary>
    public static readonly FieldDescriptor[] Fields =
    [
        new(KindKey, "Outdoor space", "choice", Choices: SpaceKinds.OutdoorKinds, ShowIf: Outdoor),
        new(CoveredKey, "Covered", "bool", ShowIf: Outdoor),
        new(SlabKey, "Floor under it", "choice", Choices: SlabKinds, ShowIf: Outdoor),
        new(FallKey, "Fall to the drain (%)", "number", Min: 0, Max: 5, ShowIf: Outdoor),
        new(EdgeKey, "Open sides", "choice", Choices: EdgeKinds, ShowIf: Outdoor),
        new(EdgeHeightKey, "Railing or parapet height", "length", Min: 0.3, Max: 2.5, ShowIf: Outdoor),
    ];

    /// <summary>
    /// The settings an outdoor space of a kind starts with, from where it is: over a room below (a roof terrace), under the floor
    /// above (covered), on the ground. Indicative: a railing or parapet 1.00 m, a fall of 1.5 %.
    /// </summary>
    public static JsonObject Defaults(string kind, bool overRoom, bool covered, bool onGround)
    {
        var slab = kind switch
        {
            "loggia" => "building",
            "terrace" => overRoom ? "roof" : "own",
            _ => "own",
        };
        var edge = kind switch
        {
            "porch" => "none",
            "terrace" => onGround ? "none" : overRoom ? "parapet" : "railing",
            _ => onGround ? "none" : "railing",
        };
        return new JsonObject
        {
            [KindKey] = kind, [CoveredKey] = covered || kind == "loggia", [SlabKey] = slab, [FallKey] = 1.5, [EdgeKey] = edge, [EdgeHeightKey] = 1.0,
        };
    }

    /// <summary>Whether an entity is an outdoor space (a room with a kind of outdoor space).</summary>
    public static bool Is(Entity e) => e.Class == Rooms.Class && e.Str(KindKey) is { Length: > 0 };

    /// <summary>
    /// The space's parts made again from its settings and its plan: the old ones taken away, the new ones given their GlobalIds by
    /// their part (the floor, each edge). Nothing when it has no plan (an outdoor space not made by a layout).
    /// </summary>
    public static List<string> Settle(ICommandContext ctx, Entity space, string? floorType = null, IReadOnlyDictionary<string, string>? taken = null)
    {
        var m = ctx.Model;
        var made = new List<string>();
        if (space.Attrs[PlanKey] is not JsonObject plan || Spatial.StoreyOf(m, space.Id) is not { } storey) return made;
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Outdoor spaces are made in a session.");
        JsonObject? Cmd(string name, JsonObject args) => (catalog.Command(name) ?? throw new CommandException($"This edition has no command „{name}”.")).Handler(ctx, args) as JsonObject;

        // Its parts as they are: their ids kept by part, then taken away (a floor last: its openings go with it).
        var old = m.AnyOrder.Where(e => e.Str(OfKey) == space.Id).ToList();
        var ids = old.GroupBy(e => e.Str(PartKey) ?? e.Id).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.Ordinal);
        // Parts a layout's build took away already (before its walls were made again), their ids by part.
        foreach (var (part, id) in taken ?? new Dictionary<string, string>()) ids.TryAdd(part, id);
        foreach (var e in old.OrderBy(e => e.Class == IfcClass.Slab ? 1 : 0)) if (m.Get(e.Id) != null) ctx.Remove(e.Id);

        string Tag(string id, string part)
        {
            if (ids.TryGetValue(part, out var was) && LayoutBuild.RenameElement(ctx, id, was)) id = was;
            var e = m.Get(id)!;
            var attrs = e.CloneAttrs();
            attrs[OfKey] = space.Id;
            attrs[PartKey] = part;
            ctx.Replace(e.With(attrs: attrs));
            made.Add(id);
            return id;
        }

        var outline = Pts(plan["outline"]);
        var slabKind = space.Str(SlabKey) ?? "own";
        var fall = space.NumOrNull(FallKey) ?? 0;
        var open = (plan["open"] as JsonArray ?? []).Select(Pts).Where(c => c.Count >= 2).ToList();
        if (slabKind != "none" && outline.Count >= 3)
        {
            var type = slabKind switch
            {
                "building" => (string?)plan["floorType"] is { } ft && m.Get(ft) is { Class: IfcClass.SlabType } ? ft : floorType ?? SlabType(ctx, Cmd, OwnTypeName),
                "roof" => SlabType(ctx, Cmd, RoofTypeName),
                _ => SlabType(ctx, Cmd, OwnTypeName),
            };
            var slab = Tag((string)Cmd("architecture.addSlab", new JsonObject { ["storeyId"] = storey.Id, ["typeId"] = type, ["points"] = J(outline) })!["id"]!, "slab");
            // Its finish falls to a drain by its longest open side (its middle, 0.30 m in), the screed sculpted; a floor with nothing above its core stays flat.
            if (fall > 0 && LayerAboveCore(m, slab))
            {
                var seg = open.SelectMany(c => c.Zip(c.Skip(1))).OrderByDescending(s => (s.Second - s.First).Length).FirstOrDefault();
                var drain = seg.First == seg.Second ? Polygon2.Centroid(outline) : (seg.First + seg.Second) * 0.5 + (seg.Second - seg.First).Normalized().Perp * 0.3;
                if (!Polygon2.Contains(outline, drain)) drain = Polygon2.Centroid(outline);
                var depth = Math.Clamp(fall / 100 * outline.Max(p => (p - drain).Length), 0.005, 0.2);
                Cmd("architecture.setFloorSlope", new JsonObject { ["id"] = slab, ["how"] = "layer" });
                Cmd("architecture.addFloorSlope", new JsonObject { ["id"] = slab, ["kind"] = "drain", ["at"] = new JsonArray(drain.X, drain.Y), ["depth"] = Math.Round(depth, 4) });
            }
        }
        var edge = space.Str(EdgeKey) ?? "none";
        var height = space.NumOrNull(EdgeHeightKey) ?? 1.0;
        for (var i = 0; i < open.Count; i++)
        {
            if (edge == "railing")
            {
                var id = Tag((string)Cmd("architecture.addRailing", new JsonObject
                {
                    ["storeyId"] = storey.Id, ["points"] = J(Inset(open[i], 0.05)), ["height"] = height, ["style"] = "bar",
                })!["id"]!, $"edge#{i}");
                Dress(ctx, id, space.Attrs[RailingKey] as JsonObject);
            }
            else if (edge == "parapet")
            {
                var type = WallType(ctx, Cmd);
                var t = 0.2;
                var line = Inset(open[i], t / 2);
                for (var j = 0; j + 1 < line.Count; j++)
                    Tag((string)Cmd("architecture.addWall", new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["typeId"] = type, ["x1"] = line[j].X, ["y1"] = line[j].Y, ["x2"] = line[j + 1].X, ["y2"] = line[j + 1].Y, ["height"] = height,
                    })!["id"]!, $"edge#{i}.{j}");
            }
        }
        return made;
    }

    static bool LayerAboveCore(IModelView m, string slab)
    {
        var bands = LayerSets.BandsOf(m, slab);
        return bands != null && bands.Any(b => b.Core) && bands.Any(b => !b.Core && b.From >= bands.Where(c => c.Core).Max(c => c.To) - 1e-9);
    }

    /// <summary>A floor type of the built-in build-ups, made in the project the first time (indicative).</summary>
    static string SlabType(ICommandContext ctx, Func<string, JsonObject, JsonObject?> cmd, string name)
    {
        if (ctx.Model.OfClass(IfcClass.SlabType).FirstOrDefault(x => x.Name == name) is { } t) return t.Id;
        static JsonObject L(string material, double t, bool core = false) => new() { ["material"] = material, ["thickness"] = t, ["core"] = core };
        var layers = name == RoofTypeName
            ? new JsonArray(L("Ceramic tiles", 0.02), L("Screed to falls", 0.08), L("Waterproofing membrane", 0.005), L("XPS insulation", 0.12), L("Reinforced concrete", 0.18, true))
            : new JsonArray(L("Ceramic tiles", 0.02), L("Screed to falls", 0.08), L("Reinforced concrete", 0.15, true));
        return (string)cmd("architecture.createSlabType", new JsonObject { ["name"] = name, ["layers"] = layers })!["id"]!;
    }

    static string WallType(ICommandContext ctx, Func<string, JsonObject, JsonObject?> cmd) =>
        ctx.Model.OfClass(IfcClass.WallType).FirstOrDefault(x => x.Name == ParapetTypeName)?.Id
        ?? (string)cmd("architecture.createWallType", new JsonObject
        {
            ["name"] = ParapetTypeName, ["layers"] = new JsonArray(new JsonObject { ["material"] = "Masonry", ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;

    /// <summary>A polyline moved to its left (the space's side: its outline has it on its left) by <paramref name="d"/>, corners met.</summary>
    public static List<Vec2> Inset(IReadOnlyList<Vec2> pts, double d)
    {
        var n = pts.Count;
        var o = new List<Vec2>(n);
        Vec2 Left(int i) => (pts[i + 1] - pts[i]).Normalized().Perp;
        for (var i = 0; i < n; i++)
        {
            if (i == 0) { o.Add(pts[0] + Left(0) * d); continue; }
            if (i == n - 1) { o.Add(pts[i] + Left(i - 1) * d); continue; }
            var (a, b) = (Left(i - 1), Left(i));
            var bis = a + b;
            var cos = Vec2.Dot(a, b);
            o.Add(bis.Length < 1e-9 ? pts[i] + a * d : pts[i] + bis.Normalized() * (d / Math.Sqrt((1 + cos) / 2)));
        }
        return o;
    }

    static List<Vec2> Pts(JsonNode? n) => n is JsonArray a ? [.. a.OfType<JsonArray>().Select(p => Args.PointOf(p))] : [];
    static JsonArray J(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);

    /// <summary>Its settings changed in Properties (element.update): its parts made again, in the same step.</summary>
    sealed class Update : IElementUpdate
    {
        public void Updated(ICommandContext ctx, Entity before, Entity after)
        {
            if (!Is(after) || after.Attrs[PlanKey] == null) return;
            if (Settings.All(k => JsonNode.DeepEquals(before.Attrs[k], after.Attrs[k]))) return;
            Settle(ctx, after);
        }
    }

    public static void Register(IModuleRegistry r) => r.Service<IElementUpdate>(new Update());
}
