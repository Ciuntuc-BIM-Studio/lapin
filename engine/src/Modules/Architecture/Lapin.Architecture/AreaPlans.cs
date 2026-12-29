using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Hatch;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// One type of area in a scheme (a gross area, an exempt stair, a void) and how it counts: <see cref="Category"/> is
/// <c>counted</c>, <c>exempt</c> or <c>excluded</c>; its fill colour and hatch in the scheme's area plans; whether its areas
/// are the building's footprint (<see cref="Footprint"/>, the coverage ratio's, decision 1205) instead of the walls' outline.
/// </summary>
public sealed record AreaType(string Name, string Category, string? Color, string? Hatch = null, double HatchScale = 1, string? HatchColor = null, bool Footprint = false);

/// <summary>A check of a scheme's totals: its name and a formula that holds, of the names <see cref="AreaPlans.Evaluate(IModelView, IServices?, AreaScheme, IReadOnlyList{AreaPlans.Measured}?)"/> knows.</summary>
public sealed record AreaCheck(string Name, string Formula);

/// <summary>
/// An area scheme (docs/plan-area-plans.md, decision 1192): a named set of areas (Gross, FAR, Rentable) independent of the
/// other schemes and of the rooms; its area types, the tag its areas show, whether IFC writes its areas as gross floor area
/// (GFA) and the checks its schedule and legends work out.
/// </summary>
/// Stage 2 (decision 1205, nothing hard-coded): its site (<see cref="Site"/>), its coefficients, a cap on one status (the pool
/// and its overflow), its own totals and its targets, all formulas of the user's.
public sealed record AreaScheme(string Id, string Name, bool Gross, IReadOnlyList<AreaType> Types, string Tag, IReadOnlyList<AreaCheck> Checks,
    AreaSite? Site = null, IReadOnlyList<AreaCoefficient>? Coefficients = null, AreaCap? Cap = null, IReadOnlyList<AreaTotal>? Totals = null, IReadOnlyList<AreaTarget>? Targets = null,
    AreaFaces? WallFaces = null, IReadOnlyList<AreaGroup>? Groups = null)
{
    /// <summary>Stage 3 (R3): the groups it names (a building, a garage), each optionally the name of the enclosure under its point.</summary>
    public IReadOnlyList<AreaGroup> GroupList => Groups ?? [];
    /// <summary>Stage 3 (R1): the face each role of wall is measured to by its areas whose face is <c>scheme</c>.</summary>
    public AreaFaces FacesOrDefault => WallFaces ?? AreaFaces.Default;
    public AreaType? Type(string? name) => name == null ? null : Types.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
    public IReadOnlyList<AreaCoefficient> CoefficientList => Coefficients ?? [];
    public IReadOnlyList<AreaTotal> TotalList => Totals ?? [];
    public IReadOnlyList<AreaTarget> TargetList => Targets ?? [];
    /// <summary>Whether it has anything of stage 2's: a site, coefficients, a cap, totals or targets.</summary>
    public bool HasTargets => Site != null || CoefficientList.Count > 0 || Cap != null || TotalList.Count > 0 || TargetList.Count > 0;
}

/// <summary>
/// Area plans (docs/plan-area-plans.md, forum topic 385, decision 1192): area schemes kept by the project
/// (<c>areaSchemes</c>; until one is changed, Gross floor area and FAR area), areas (<see cref="Class"/>) each of one scheme
/// and one storey with an outline of its own, drawn or found from the walls round a point to their outside face, their
/// centreline or their inside face (and found again whenever the walls change, so it stays on them); area plans, plan views
/// that name a scheme (<c>areaScheme</c>) and show its areas filled by their type, tagged, with a legend of the types and
/// the totals; an area schedule with totals per storey, per type and per category, and the scheme's checks.
/// Areas of different schemes may overlap; rooms are not touched.
/// </summary>
public static partial class AreaPlans
{
    public const string Class = "LapinArea";
    public const string Key = "areaSchemes";
    /// <summary>A plan view's scheme: it is that scheme's area plan.</summary>
    public const string ViewKey = "areaScheme";
    public const string LegendType = "AREALEGEND";
    public const string Boundary = "AREA-BOUNDARY";
    public const string TagLayer = "AREA-TAG";
    const string BoundaryColor = "#8e44ad";
    public const string DefaultTag = "{name}|{area}";

    public static readonly string[] Categories = ["counted", "exempt", "excluded"];
    public static readonly string[] Faces = ["outside", "centre", "inside", "scheme"];

    public static readonly IReadOnlyList<AreaScheme> Defaults =
    [
        new("gross", "Gross floor area", true,
        [
            new("Gross", "counted", "#f7e1a0"), new("Shared", "counted", "#a7c7e7"), new("Open", "excluded", "#b5d99c"),
        ], DefaultTag, []),
        new("far", "FAR area", false,
        [
            new("Counted", "counted", "#f4c7a1"),
            new("Exempt: stair", "exempt", "#c7ceea"), new("Exempt: lift shaft", "exempt", "#d4b8e0"), new("Exempt: service shaft", "exempt", "#9fd8df"),
            new("Exempt: plant room", "exempt", "#b8e0d2"), new("Exempt: shelter", "exempt", "#e6c9a8"),
            new("Void", "excluded", "#d9d9d9"),
        ], DefaultTag, [new("Exempt areas up to 30 % of the counted area", "exempt <= 0.3 * counted")]),
    ];

    // ─── Schemes: reading and writing ────────────────────────────────────

    static string? Colour(JsonNode? c) => HexColor.Read(c, null)?.ToLowerInvariant();

    static AreaType? ReadType(JsonNode? n)
    {
        if (n is not JsonObject o || ((string?)o["name"])?.Trim() is not { Length: > 0 } name) return null;
        var cat = (string?)o["category"] is { } c && Categories.Contains(c) ? c : "counted";
        return new AreaType(name, cat, Colour(o["color"]), ((string?)o["hatch"])?.Trim() is { Length: > 0 } h ? h : null,
            Json.Number(o["hatchScale"]) is { } sc && sc > 0 ? sc : 1, Colour(o["hatchColor"]), o["footprint"] is JsonValue fv && fv.TryGetValue<bool>(out var fp) && fp);
    }

    static AreaScheme? Read(JsonNode? n)
    {
        if (n is not JsonObject o || (string?)o["id"] is not { Length: > 0 } id) return null;
        var types = (o["types"] as JsonArray)?.Select(ReadType).OfType<AreaType>().ToList() ?? [];
        var checks = (o["checks"] as JsonArray)?.OfType<JsonObject>().Select(c => ((string?)c["name"])?.Trim() is { Length: > 0 } cn && ((string?)c["formula"])?.Trim() is { Length: > 0 } cf ? new AreaCheck(cn, cf) : null).OfType<AreaCheck>().ToList() ?? [];
        return ReadStage3(o, ReadTargets(o, new AreaScheme(id, (string?)o["name"] ?? "Area scheme", o["gross"] is JsonValue g && g.TryGetValue<bool>(out var gross) && gross, types,
            ((string?)o["tag"])?.Trim() is { Length: > 0 } tag ? tag : DefaultTag, checks)));
    }

    public static JsonObject ToJson(AreaType t)
    {
        var o = new JsonObject { ["name"] = t.Name, ["category"] = t.Category };
        if (t.Color != null) o["color"] = t.Color;
        if (t.Hatch != null) { o["hatch"] = t.Hatch; o["hatchScale"] = t.HatchScale; }
        if (t.HatchColor != null) o["hatchColor"] = t.HatchColor;
        if (t.Footprint) o["footprint"] = true;
        return o;
    }

    public static JsonObject ToJson(AreaScheme s) => WriteStage3(s, WriteTargets(s, new()
    {
        ["id"] = s.Id, ["name"] = s.Name, ["gross"] = s.Gross, ["tag"] = s.Tag,
        ["types"] = new JsonArray(s.Types.Select(t => (JsonNode)ToJson(t)).ToArray()),
        ["checks"] = new JsonArray(s.Checks.Select(c => (JsonNode)new JsonObject { ["name"] = c.Name, ["formula"] = c.Formula }).ToArray()),
    }));

    /// <summary>The project's schemes, else the defaults.</summary>
    public static IReadOnlyList<AreaScheme> Of(IModelView m) =>
        Spatial.Project(m)?.Attrs[Key] is JsonArray arr ? arr.Select(Read).OfType<AreaScheme>().ToList() : Defaults;

    public static AreaScheme? Find(IModelView m, string? id) => id == null ? null : Of(m).FirstOrDefault(s => s.Id == id);

    static AreaScheme Require(IModelView m, string? id) => Find(m, id) ?? throw new CommandException("There is no such area scheme.");

    /// <summary>The scheme a view is the area plan of; null: an ordinary view.</summary>
    public static AreaScheme? OfView(IModelView m, Entity view) => Find(m, view.Str(ViewKey));

    static void Write(ICommandContext ctx, IEnumerable<AreaScheme> schemes)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        attrs[Key] = new JsonArray(schemes.Select(s => (JsonNode)ToJson(s)).ToArray());
        ctx.Replace(project.With(attrs: attrs));
    }

    static void Replace(ICommandContext ctx, AreaScheme s) => Write(ctx, Of(ctx.Model).Select(x => x.Id == s.Id ? s : x));

    static IReadOnlyList<AreaType> ParseTypes(JsonNode? n) =>
        n is JsonArray arr ? arr.Select(ReadType).OfType<AreaType>().GroupBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList()
            : throw new CommandException("A scheme's types are a list of {name, category, color, hatch, hatchScale, hatchColor}.");

    static IReadOnlyList<AreaCheck> ParseChecks(JsonNode? n)
    {
        if (n is not JsonArray arr) throw new CommandException("A scheme's checks are a list of {name, formula}.");
        var o = new List<AreaCheck>();
        foreach (var c in arr.OfType<JsonObject>())
        {
            if (((string?)c["formula"])?.Trim() is not { Length: > 0 } formula) continue;
            o.Add(new AreaCheck(((string?)c["name"])?.Trim() is { Length: > 0 } name ? name : formula, formula));
        }
        return o;
    }

    // ─── Areas: their outlines ───────────────────────────────────────────

    public static string? SchemeIdOf(Entity area) => area.Str("scheme");
    public static string TypeOf(Entity area) => area.Str("areaType") ?? "";

    /// <summary>The outline an area stores: drawn, or the last one found from its walls.</summary>
    public static IReadOnlyList<Vec2>? Stored(Entity area) =>
        Args.StoredPoints(area.Attrs["contour"]) is { Count: >= 3 } pts ? pts : null;

    static readonly RevisionCache<Rooms.Outline?> Cache = new();
    static readonly RevisionCache<Shape?> ShapeCache = new();

    /// <summary>
    /// The area's outline now: a drawn one as it is, one taken from the walls found again round its point (its walls moved,
    /// it follows them), else the one it stored (then <see cref="Rooms.Outline.Lost"/>); with its adjustments applied (stage 3,
    /// R4) unless <paramref name="adjusted"/> is false.
    /// </summary>
    public static Rooms.Outline? Live(Entity area, IModelView m, IServices? services, bool adjusted = true) =>
        adjusted ? ShapeOf(area, m, services)?.Final : Automatic(area, m, services);

    /// <summary>The area measured: its final outline, its automatic area, whether it is adjusted and whether an adjustment misses it.</summary>
    public static Shape? ShapeOf(Entity area, IModelView m, IServices? services) =>
        area.Attrs[AdjustKey] is JsonArray { Count: > 0 } ? ShapeCache.Get(area, m, t => Shaped(Automatic(area, t, services), area)) : Shaped(Automatic(area, m, services), area);

    static Rooms.Outline? Automatic(Entity area, IModelView m, IServices? services)
    {
        var stored = Stored(area);
        if (!area.Bool("auto") || Args.TryPoint(area.Attrs["seed"]) is not { } seed || services == null) return stored == null ? null : new Rooms.Outline(stored, [], false);
        return Cache.Get(area, m, t =>
        {
            if (Spatial.StoreyOf(t, area.Id) is { } storey && FromWalls(t, services, storey.Id, seed, area.Str("face") ?? "outside", WallIds(area), Find(t, SchemeIdOf(area))?.WallFaces) is { Outline: { } found })
                return new Rooms.Outline(found, [], false);
            return stored == null ? null : new Rooms.Outline(stored, [], true);
        });
    }

    static IReadOnlyList<string>? WallIds(Entity area) => area.Attrs["walls"] is JsonArray w && w.Count > 0 ? w.Select(x => (string?)x).OfType<string>().ToList() : null;

    /// <summary>The bounding elements an area from walls is found between: walls and curtain walls.</summary>
    internal static readonly string[] Bounding = [IfcClass.Wall, "IfcCurtainWall"];

    /// <summary>An element's outline in plan at the rooms' plane: its module's own, its joined footprint, else its envelope's section.</summary>
    internal static IReadOnlyList<Vec2>? Footprint(Entity e, IModelView m, IServices services, double z)
    {
        if (services.All<IRoomBoundary>().FirstOrDefault(o => o.Covers(e.Class))?.Footprint(e, m) is { Count: >= 3 } own) return own;
        if (services.Get<IPathElements>() is { } paths && RoomBounds.JoinedFootprint(e, m, paths) is { } joined) return joined;
        if (services.Get<ICutters>() is not { } cutters) return null;
        Solid? env;
        try { env = cutters.EnvelopeOf(e, m); }
        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException) { return null; }
        if (env == null) return null;
        var frame = new ViewFrame(new Vec3(0, 0, z), new Vec3(1, 0, 0), new Vec3(0, 1, 0), -Vec3.UnitZ);
        return HiddenLines.Section(env, frame).MaxBy(l => Math.Abs(Polygon2.SignedArea(l)));
    }

    static double DistanceTo(IReadOnlyList<Vec2> loop, Vec2 p)
    {
        var best = double.MaxValue;
        for (var i = 0; i < loop.Count; i++)
        {
            var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
            var ab = b - a;
            var t = ab.Length < 1e-12 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / Vec2.Dot(ab, ab), 0, 1);
            best = Math.Min(best, (a + ab * t - p).Length);
        }
        return best;
    }

    /// <summary>
    /// The outline round <paramref name="seed"/> on a storey, along the walls' <paramref name="face"/>: <c>outside</c>, the outer
    /// edge of the walls round it (the smallest loop going round their material that holds the point); <c>inside</c>, the free
    /// space round it between the outer walls only (the walls that reach that outer edge, or <paramref name="walls"/>), so the
    /// partitions inside do not split it; <c>centre</c>, the same between the outer halves of those walls, so it runs along
    /// their centrelines. Null with the reason when nothing closes round the point.
    /// </summary>
    /// With face <c>scheme</c> (stage 3, R1), each outer wall is measured to the face its role maps to in <paramref name="faces"/>
    /// (<see cref="ByRoles"/>). A wall set to the site role (on it or its type) is left out of the search whatever the face.
    public static (IReadOnlyList<Vec2>? Outline, string? Problem) FromWalls(IModelView m, IServices services, string storeyId, Vec2 seed, string face, IReadOnlyList<string>? walls = null, AreaFaces? faces = null)
    {
        if (m.Get(storeyId) is not { Class: IfcClass.BuildingStorey } storey) return (null, "The area's storey is gone.");
        var z = storey.Num("elevation") + RoomBounds.Height;
        var onStorey = walls != null
            ? walls.Select(m.Get).OfType<Entity>().Where(e => Bounding.Contains(e.Class)).ToList()
            : Bounding.SelectMany(m.OfClass).Where(e => Spatial.StoreyOf(m, e.Id)?.Id == storeyId).ToList();
        // Walls set to the site role (a fence, a garden wall) close nothing and join nothing.
        var siteWalls = AnySiteWall(m, onStorey);
        if (siteWalls) onStorey = onStorey.Where(e => OwnRole(m, e) != "site").ToList();
        var prints = onStorey.Select(e => (Element: e, Print: Footprint(e, m, services, z))).Where(x => x.Print is { Count: >= 3 }).Select(x => (x.Element, Print: x.Print!)).ToList();
        if (prints.Count == 0) return (null, "There are no walls round that point.");
        if (face == SchemeFace) return ByRoles(m, services, storey, seed, faces ?? AreaFaces.Default, prints, walls != null);
        // The outer edge: round the material of every wall (or of the walls named), the smallest such loop holding the point.
        var all = walls == null && !siteWalls ? RoomBounds.Of(m, services, storeyId) ?? FreeSpace.Of(prints.Select(p => (IReadOnlyList<IReadOnlyList<Vec2>>)[p.Print]))
            : FreeSpace.Of(prints.Select(p => (IReadOnlyList<IReadOnlyList<Vec2>>)[p.Print]));
        var outer = all.Loops.Where(l => Polygon2.SignedArea(l) < 0 && Polygon2.Contains(l, seed)).MinBy(l => Math.Abs(Polygon2.SignedArea(l)));
        if (outer == null) return (null, "No walls close round that point: click inside the building, or draw the area.");
        if (face == "outside") return (Polygon2.EnsureCcw(outer).ToList(), null);
        // The outer walls: those named, else those reaching the outer edge (a partition stops at a wall's inner face).
        var envelope = walls != null ? prints : prints.Where(p => p.Print.Any(c => DistanceTo(outer, c) < 0.005)).ToList();
        var inner = FreeSpace.Of(envelope.Select(p => (IReadOnlyList<IReadOnlyList<Vec2>>)[p.Print]));
        if (inner.InMaterial(seed)) return (null, "That point is inside a wall: click inside the building.");
        if (inner.Around(seed) is not { } inside) return (null, "The outer walls do not close round that point: close them, or draw the area.");
        if (face == "inside") return (Polygon2.EnsureCcw(inside.Outer).ToList(), null);
        // Along the centrelines: each outer wall's outer half (from its centreline to the face away from the inside), run on
        // past its ends by its thickness so the halves close at the corners whatever the joins; a wall that is not straight whole.
        var paths = services.Get<IPathElements>();
        var halves = new List<IReadOnlyList<IReadOnlyList<Vec2>>>();
        foreach (var (e, print) in envelope)
        {
            if (paths?.FrameOf(e, m) is not { } f || print.Count != 4 || (f.End - f.Start).Length < 1e-9) { halves.Add([print]); continue; }
            var dir = (f.End - f.Start).Normalized();
            var left = dir.Perp;
            var mid = (f.Start + f.End) * 0.5;
            var leftIn = Polygon2.Contains(inside.Outer, mid + left * (f.YMax + 0.01));
            var rightIn = Polygon2.Contains(inside.Outer, mid + left * (f.YMin - 0.01));
            if (leftIn == rightIn) { halves.Add([print]); continue; }
            var (p0, p1, p2, p3) = (print[0], print[1], print[2], print[3]);
            var (m03, m12) = ((p0 + p3) * 0.5, (p1 + p2) * 0.5);
            var run = dir * f.Thickness;
            // The inside to the left: the right half (its right face p0–p1), else the left half (p3–p2).
            halves.Add(leftIn ? [[p0 - run, p1 + run, m12 + run, m03 - run]] : [[m03 - run, m12 + run, p2 + run, p3 - run]]);
        }
        var centre = FreeSpace.Of(halves);
        if (centre.InMaterial(seed) || centre.Around(seed) is not { } along) return (null, "The walls' centrelines do not close round that point: draw the area.");
        return (Polygon2.EnsureCcw(along.Outer).ToList(), null);
    }

    /// <summary>The area's outline as the views have it (the cache), else as it stores it.</summary>
    public static Rooms.Outline? Of(Entity area, IModelView m, IServices? services) => Live(area, m, services);

    public static double AreaOf(Rooms.Outline o) => o.NetArea;

    static IReadOnlyList<Vec2> CheckOutline(IReadOnlyList<Vec2> pts)
    {
        var clean = new List<Vec2>();
        foreach (var p in pts)
            if (clean.Count == 0 || (p - clean[^1]).Length > 1e-6) clean.Add(p);
        if (clean.Count > 1 && (clean[0] - clean[^1]).Length <= 1e-6) clean.RemoveAt(clean.Count - 1);
        if (clean.Count < 3) throw new CommandException("An area's outline needs at least three corners.");
        if (Math.Abs(Polygon2.SignedArea(clean)) < 1e-4) throw new CommandException("The area's outline encloses nothing.");
        return Polygon2.EnsureCcw(clean).ToList();
    }

    static JsonArray PointsJson(IEnumerable<Vec2> pts) => new(pts.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 9), Math.Round(p.Y, 9))).ToArray());

    static string CheckFace(string? face) => face == null ? "outside" : Faces.Contains(face) ? face : face == "center" ? "centre"
        : throw new CommandException("An area from walls follows their outside face, their centreline or their inside face (outside, centre, inside).");

    /// <summary>The outline written into the attributes: drawn (points) or found from the walls round a point (x, y, face, walls).</summary>
    static void SetOutline(ICommandContext ctx, JsonObject attrs, JsonObject a, string storeyId)
    {
        if (a["points"] != null)
        {
            attrs["contour"] = PointsJson(CheckOutline(Args.Points(a)));
            attrs["auto"] = false;
            foreach (var k in new[] { "seed", "face", "walls" }) attrs.Remove(k);
            return;
        }
        var p = Args.Point(a, "x", "y");
        var face = CheckFace((string?)a["face"] ?? (string?)attrs["face"]);
        IReadOnlyList<string>? walls = a["walls"] is JsonArray w ? w.Select(x => (string?)x).OfType<string>().ToList() : null;
        if (walls is { Count: 0 }) walls = null;
        if (walls != null)
            foreach (var id in walls)
                if (ctx.Model.Get(id) is not { } e || !Bounding.Contains(e.Class)) throw new CommandException("An area is found from walls and curtain walls only.");
        var (outline, problem) = FromWalls(ctx.Model, ctx.Services, storeyId, p, face, walls, Find(ctx.Model, (string?)attrs["scheme"])?.WallFaces);
        if (outline == null) throw new CommandException(problem ?? "No area can be found there.");
        attrs["auto"] = true;
        attrs["seed"] = new JsonArray(p.X, p.Y);
        attrs["face"] = face;
        if (walls != null) attrs["walls"] = new JsonArray(walls.Select(x => (JsonNode)x).ToArray()); else attrs.Remove("walls");
        attrs["contour"] = PointsJson(outline);
    }

    public static Entity Add(ICommandContext ctx, JsonObject a)
    {
        var view = (string?)a["viewId"] is { } vid ? Views.Find(ctx.Model, vid) : null;
        var scheme = Require(ctx.Model, (string?)a["scheme"] ?? (string?)a["schemeId"] ?? view?.Str(ViewKey) ?? Of(ctx.Model).FirstOrDefault()?.Id);
        var storeyId = (string?)a["storeyId"] ?? view?.Str("storeyId") ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        Spatial.Require(ctx.Model, storeyId, IfcClass.BuildingStorey);
        var type = ((string?)a["areaType"])?.Trim() is { Length: > 0 } t ? t : scheme.Types.FirstOrDefault()?.Name ?? "Area";
        var attrs = new JsonObject { ["scheme"] = scheme.Id, ["areaType"] = scheme.Type(type)?.Name ?? type };
        SetOutline(ctx, attrs, a, storeyId);
        if (((string?)a["number"])?.Trim() is { Length: > 0 } num) attrs["number"] = num;
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : (string)attrs["areaType"]!;
        var area = new Entity(ctx.NewId(), Class, name, attrs);
        ctx.Add(area);
        Spatial.Contain(ctx, storeyId, area.Id);
        return area;
    }

    public static void Update(ICommandContext ctx, Entity area, JsonObject a)
    {
        var attrs = area.CloneAttrs();
        var storeyId = Spatial.StoreyOf(ctx.Model, area.Id)?.Id ?? throw new CommandException("The area stands on no storey.");
        if (a["points"] != null || a["x"] != null || a["y"] != null) SetOutline(ctx, attrs, a, storeyId);
        else if (a["face"] != null || a["walls"] != null)
        {
            if (Args.TryPoint(area.Attrs["seed"]) is not { } seed) throw new CommandException("A drawn area keeps its outline: find it from the walls with a point first.");
            var args = new JsonObject { ["x"] = seed.X, ["y"] = seed.Y, ["face"] = a["face"]?.DeepClone() ?? area.Str("face"), ["walls"] = a["walls"]?.DeepClone() ?? area.Attrs["walls"]?.DeepClone() };
            SetOutline(ctx, attrs, args, storeyId);
        }
        if (a["stampX"] != null || a["stampY"] != null) attrs["stampAt"] = new JsonArray(Args.Number(a, "stampX"), Args.Number(a, "stampY"));
        else if (a.ContainsKey("stamp") && a["stamp"] == null) attrs.Remove("stampAt");
        if (((string?)a["areaType"])?.Trim() is { Length: > 0 } type)
        {
            if (area.Name == TypeOf(area)) area = area.With(name: type);
            attrs["areaType"] = type;
        }
        // Its group (stage 3, R3): typed, its own; empty or null, the enclosure it stands in again.
        if (a.ContainsKey(GroupKey))
        {
            if (((string?)a[GroupKey])?.Trim() is { Length: > 0 } g)
            {
                if (TypeKey(g).Length == 0 || !char.IsLetter(TypeKey(g)[0])) throw new CommandException($"A group's name starts with a letter („{g}”).");
                attrs[GroupKey] = g;
            }
            else attrs.Remove(GroupKey);
        }
        ctx.Replace(area.With(attrs: attrs));
    }

    // ─── Geometry and quantities ─────────────────────────────────────────

    /// <summary>
    /// An area has no body and no plan lines of its own (an area plan draws it by its marks): its geometry is its outline's
    /// corners (what snaps, and what its quantities measure, as a room's), and says when it no longer finds its walls; it is
    /// built through the same reads, so it is rebuilt when they change.
    /// </summary>
    public static ElementGeometry? Geometry(Entity area, IModelView m, IServices services)
    {
        if (ShapeOf(area, m, services) is not { } shape) return new ElementGeometry([], Diagnostics: ["The area has no outline: draw it, or find it from the walls."]);
        var o = shape.Final;
        var notes = new List<string>();
        if (o.Lost) notes.Add("No walls close round the area's point any more: it keeps the outline it had. Close them, or move its point.");
        if (shape.Flagged) notes.Add(FlaggedNote);
        return new ElementGeometry([], null, [.. o.Outer], notes.Count > 0 ? notes : null);
    }

    public const string FlaggedNote = "An adjustment of the area no longer touches its outline (the walls moved under it): check it, or reset the area to automatic.";

    public static IEnumerable<QuantitySet> Quantities(Entity area, ElementGeometry? g, IModelView m)
    {
        if ((g?.Snaps is { Count: >= 3 } built ? built : Stored(area)) is not { } pts) yield break;
        // Its adjustments again over its final outline (stage 3, R4): the same outline, with the islands a region taken out leaves.
        var area2 = Adjustments(area) is { Count: > 0 } adj && Apply(pts, adj).Final is { } final ? final.NetArea : Math.Abs(Polygon2.SignedArea(pts));
        yield return new QuantitySet("Qto_SpaceBaseQuantities",
        [
            new("GrossFloorArea", area2, "AREA", "Gross floor area"),
            new("NetFloorArea", area2, "AREA", "Net floor area"),
            new("GrossPerimeter", Polygon2.Perimeter(pts), "LENGTH", "Perimeter"),
        ]);
    }

    // ─── Totals and checks ───────────────────────────────────────────────

    /// <summary>A scheme's areas measured, each with its storey, type and category.</summary>
    /// Stage 3: its group (its own, or the enclosure it stands in; null: none), its automatic area and whether it is adjusted
    /// or flagged (an adjustment missing it).
    public sealed record Measured(Entity Area, Entity? Storey, string Type, string Category, double Area2, double Perimeter, bool Lost,
        string? Group = null, bool GroupDerived = true, double Automatic = 0, bool Adjusted = false, bool Flagged = false)
    {
        public double Adjustment => Area2 - Automatic;
    }

    public static List<Measured> Measure(IModelView m, IServices? services, AreaScheme scheme, string? storeyId = null)
    {
        var o = new List<Measured>();
        var enclosures = Enclosures(m, services, scheme);
        foreach (var a in m.OfClass(Class))
        {
            if (SchemeIdOf(a) != scheme.Id) continue;
            var storey = Spatial.StoreyOf(m, a.Id);
            if (storeyId != null && storey?.Id != storeyId) continue;
            var shape = ShapeOf(a, m, services);
            var outline = shape?.Final;
            var type = TypeOf(a);
            var (group, derived) = GroupOf(a, outline, enclosures);
            o.Add(new Measured(a, storey, type, scheme.Type(type)?.Category ?? "counted", outline?.NetArea ?? 0, outline?.Perimeter ?? 0, outline?.Lost == true,
                group, derived, shape?.Automatic ?? 0, shape?.Adjusted == true, shape?.Flagged == true));
        }
        return o;
    }

    /// <summary>A check worked out: whether it holds (null: it does not read) and what it read.</summary>
    public sealed record CheckResult(AreaCheck Check, bool? Holds, string? Error);

    /// <summary>The totals per category of measured areas, each to the project's step.</summary>
    public static (double Counted, double Exempt, double Excluded) Sum(IEnumerable<Measured> areas, double? step, string unit)
    {
        var list = areas.ToList();
        double S(string cat) => AreaRounding.Sum(list.Where(a => a.Category == cat).Select(a => a.Area2), step, unit);
        return (S("counted"), S("exempt"), S("excluded"));
    }

    // ─── Commands and queries ────────────────────────────────────────────

    static string CopyName(string name, IEnumerable<string> taken)
    {
        var set = taken.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var candidate = name + " copy";
        for (var n = 2; set.Contains(candidate); n++) candidate = $"{name} copy {n}";
        return candidate;
    }

    public static void Register(IModuleRegistry r)
    {
        // Its scheme, type and wall face are the inspector's area section's (a choice of the scheme's types); the number is a field.
        r.Class(new(Class, "Area", [new("number", "Number", "text")], BoundaryColor, Kind: "annotation"));
        r.Geometry(Class, Geometry);
        r.Quantities(Class, Quantities);
        r.Service<IScheduleSource>(new AreaSchedule());
        r.Service<IIfcAreas>(new AreaIfc());

        // A new scheme ({name?, from?, preset?, gross?}): a copy of another's (its types, checks, site, coefficients, cap, totals and
        // targets) with from, of a ready-made one with preset (Presets, indicative), else one type, Area.
        r.Command("createAreaScheme", "New area scheme", (ctx, a) =>
        {
            var schemes = Of(ctx.Model).ToList();
            var source = (string?)a["preset"] is { } pid ? Presets.FirstOrDefault(p => p.Id == pid) ?? throw new CommandException("There is no such preset.")
                : (string?)a["from"] is { } fid ? Require(ctx.Model, fid) : null;
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : source != null && a["preset"] != null && schemes.All(s => s.Name != source.Name) ? source.Name
                : source != null ? CopyName(source.Name, schemes.Select(s => s.Name)) : "Area scheme";
            var gross = a["gross"] is JsonValue gv && gv.TryGetValue<bool>(out var g) ? g : source?.Gross ?? false;
            var made = source != null ? source with { Id = ctx.NewId(), Name = name, Gross = gross }
                : new AreaScheme(ctx.NewId(), name, gross, [new AreaType("Area", "counted", ColorSchemes.Palette[0])], DefaultTag, []);
            Write(ctx, [.. schemes, made]);
            return new JsonObject { ["id"] = made.Id };
        });

        // Its name, whether IFC writes its areas as gross floor area, its tag, its types (all of them) and its checks.
        r.Command("updateAreaScheme", "Change area scheme", (ctx, a) =>
        {
            var s = Require(ctx.Model, (string?)a["id"]);
            if (((string?)a["name"])?.Trim() is { Length: > 0 } n) s = s with { Name = n };
            if (a["gross"] is JsonValue gv && gv.TryGetValue<bool>(out var g)) s = s with { Gross = g };
            if (a.ContainsKey("tag")) s = s with { Tag = ((string?)a["tag"])?.Trim() is { Length: > 0 } tag ? tag : DefaultTag };
            if (a.ContainsKey("types")) s = s with { Types = ParseTypes(a["types"]) };
            if (a.ContainsKey("checks")) s = s with { Checks = ParseChecks(a["checks"]) };
            s = ParseTargets(ctx.Model, s, a);
            // Stage 3: the face per role of wall (faces {external, party, internal, site}) and the groups ([{name, label?, at?}]).
            s = ParseStage3(s, a);
            Validate(ctx.Model, s);
            Replace(ctx, s);
            return null;
        });

        // One type of a scheme ({id, name, category?, color?, hatch?, hatchScale?, hatchColor?, rename?, remove?}; null clears a
        // look); added when the scheme has none; renamed, its areas follow; removed, its areas keep their type's name.
        r.Command("setAreaType", "Area type", (ctx, a) =>
        {
            var s = Require(ctx.Model, (string?)a["id"]);
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : throw new CommandException("Which type?");
            var t = s.Type(name) ?? new AreaType(name, "counted", ColorSchemes.Palette[s.Types.Count % ColorSchemes.Palette.Length]);
            var patch = ToJson(t);
            foreach (var k in new[] { "category", "color", "hatch", "hatchScale", "hatchColor", "footprint" })
                if (a.ContainsKey(k)) { if (a[k] == null) patch.Remove(k); else patch[k] = a[k]!.DeepClone(); }
            if ((string?)a["category"] is { } cat && !Categories.Contains(cat)) throw new CommandException("An area type is counted, exempt or excluded.");
            var renamed = ((string?)a["rename"])?.Trim() is { Length: > 0 } rn && !string.Equals(rn, t.Name, StringComparison.Ordinal) ? rn : null;
            if (renamed != null)
            {
                if (s.Type(renamed) != null && !string.Equals(renamed, t.Name, StringComparison.OrdinalIgnoreCase)) throw new CommandException($"The scheme has a type „{renamed}” already.");
                patch["name"] = renamed;
            }
            var next = ReadType(patch) ?? t;
            List<AreaType> types = s.Type(name) != null ? s.Types.Select(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase) ? next : x).ToList() : [.. s.Types, next];
            if (a["remove"] is JsonValue rv && rv.TryGetValue<bool>(out var remove) && remove) types = types.Where(x => !string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).ToList();
            Replace(ctx, s with { Types = types });
            if (renamed != null)
                foreach (var area in ctx.Model.OfClass(Class).Where(x => SchemeIdOf(x) == s.Id && string.Equals(TypeOf(x), t.Name, StringComparison.OrdinalIgnoreCase)).ToList())
                {
                    var attrs = area.CloneAttrs();
                    attrs["areaType"] = renamed;
                    ctx.Replace(area.With(name: area.Name == TypeOf(area) ? renamed : null, attrs: attrs));
                }
            return null;
        });

        // A scheme removed with its areas; its area plans become ordinary plans, their area legends go.
        r.Command("deleteAreaScheme", "Delete area scheme", (ctx, a) =>
        {
            var s = Require(ctx.Model, (string?)a["id"]);
            Write(ctx, Of(ctx.Model).Where(x => x.Id != s.Id));
            foreach (var area in ctx.Model.OfClass(Class).Where(x => SchemeIdOf(x) == s.Id).ToList()) ctx.Remove(area.Id);
            foreach (var v in ctx.Model.OfClass(Views.Class).Where(v => v.Str(ViewKey) == s.Id).ToList())
            {
                var attrs = v.CloneAttrs();
                attrs.Remove(ViewKey);
                ctx.Replace(v.With(attrs: attrs));
                foreach (var l in ctx.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == LegendType && x.Str("viewId") == v.Id).ToList()) ctx.Remove(l.Id);
            }
            return null;
        });

        // The area plan of a scheme on a storey ({schemeId, storeyId, name?, scale?}): a plan view showing that scheme's areas.
        r.Command("createAreaPlan", "New area plan", (ctx, a) =>
        {
            var s = Require(ctx.Model, (string?)a["schemeId"] ?? (string?)a["scheme"]);
            var storey = Spatial.Require(ctx.Model, (string?)a["storeyId"], IfcClass.BuildingStorey);
            var attrs = new JsonObject
            {
                ["kind"] = "plan", ["storeyId"] = storey.Id, ["cutHeight"] = Views.DefaultCut, [ViewKey] = s.Id,
                ["scale"] = Json.Number(a["scale"]) ?? Standards.DefaultScaleOf(DraftingResources.Book(ctx.Model), "plan") ?? 100,
            };
            var v = new Entity(ctx.NewId(), Views.Class, ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"{storey.Name} – {s.Name}", attrs);
            ctx.Add(v);
            return new JsonObject { ["id"] = v.Id };
        });

        // An area: its outline drawn ({points}) or found from the walls round a point ({x, y, face?, walls?}), of a scheme on a
        // storey (both from an area plan's viewId, else scheme and storeyId), of a type (areaType; the scheme's first), name, number.
        r.Command("addArea", "Area", (ctx, a) => new JsonObject { ["id"] = Add(ctx, a).Id });

        // An area's outline drawn again (points), found again round a point (x, y) or along another face (face, walls), its type
        // (areaType), or its tag moved (stampX, stampY; stamp: null puts it back).
        r.Command("updateArea", "Change area", (ctx, a) =>
        {
            Update(ctx, Spatial.Require(ctx.Model, (string?)a["id"], Class), a);
            return null;
        });

        // A region added to an area or taken out of it, over its automatic outline ({id, op: add | subtract, points}; stage 3, R4).
        r.Command("adjustArea", "Adjust area", (ctx, a) =>
        {
            Adjust(ctx, Spatial.Require(ctx.Model, (string?)a["id"], Class), a);
            return null;
        });

        // An area back to its automatic outline: its adjustments dropped ({id}).
        r.Command("resetArea", "Reset area to automatic", (ctx, a) =>
        {
            var area = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            if (area.Attrs[AdjustKey] == null) return null;
            var attrs = area.CloneAttrs();
            attrs.Remove(AdjustKey);
            ctx.Replace(area.With(attrs: attrs));
            return null;
        });

        // What an area's properties show of stage 3 ({id}): its group (own or the enclosure's), its automatic and final areas, its adjustments.
        r.Query("areaInfo", (q, a) =>
        {
            var area = q.Model.Get((string?)a["id"] ?? "") is { Class: Class } x ? x : throw new CommandException("There is no such area.");
            var scheme = Find(q.Model, SchemeIdOf(area));
            var shape = ShapeOf(area, q.Model, q.Services);
            var enclosures = scheme == null ? [] : Enclosures(q.Model, q.Services, scheme);
            var (group, derived) = GroupOf(area, shape?.Final, enclosures);
            return new JsonObject
            {
                ["group"] = group, ["groupDerived"] = derived,
                ["groups"] = new JsonArray((scheme == null ? [] : GroupNames(scheme, enclosures, Measure(q.Model, q.Services, scheme))).Select(n => (JsonNode)n).ToArray()),
                ["automatic"] = shape is { } sh ? Math.Round(sh.Automatic, 4) : null, ["final"] = shape is { } sf ? Math.Round(sf.Final.NetArea, 4) : null,
                ["adjusted"] = shape?.Adjusted == true, ["flagged"] = shape?.Flagged == true,
                ["adds"] = Adjustments(area).Count(j => j.Op == "add"), ["subtracts"] = Adjustments(area).Count(j => j.Op == "subtract"),
            };
        });

        // A wall's role for area plans ({id}; stage 3, R1): its own, its type's, else the one its place gives it (never stored).
        r.Query("wallAreaRole", (q, a) =>
        {
            var wall = q.Model.Get((string?)a["id"] ?? "") is { } w && Bounding.Contains(w.Class) ? w : throw new CommandException("Area roles are a wall's.");
            var (role, derived, typeRole) = RoleOf(q.Model, q.Services, wall);
            return new JsonObject { ["role"] = role, ["derived"] = derived, ["own"] = RoleValue(wall), ["typeRole"] = typeRole, ["roles"] = new JsonArray(Roles.Select(x => (JsonNode)x).ToArray()) };
        });

        // An area legend where the user clicks on an area plan: its types with their swatches and totals, the categories' totals, the checks.
        r.Command("addAreaLegend", "Area legend", (ctx, a) =>
        {
            var view = ctx.Model.Get((string?)a["viewId"] ?? "") is { Class: Views.Class } v ? v : throw new CommandException("An area legend goes on an area plan: open one.");
            if (OfView(ctx.Model, view) == null) throw new CommandException("An area legend goes on an area plan: open one.");
            var at = Args.Point(a, "x", "y");
            var legend = new Entity(ctx.NewId(), IfcClass.Annotation, "Area legend", new JsonObject { ["viewId"] = view.Id, ["at"] = new JsonArray(at.X, at.Y) }, LegendType);
            ctx.Add(legend);
            return new JsonObject { ["id"] = legend.Id };
        });

        // What the area schemes dialog shows: the schemes, per scheme and type how many areas and how much area, the totals and checks, the area plans, the view's scheme.
        r.Query("areaSchemes", (q, a) =>
        {
            var m = q.Model;
            var book = DraftingResources.Book(m);
            var unit = ProjectQuantities.AreaUnit(book);
            var schemes = new JsonArray();
            foreach (var s in Of(m))
            {
                var measured = Measure(m, q.Services, s);
                var json = ToJson(s);
                json["used"] = new JsonArray(measured.GroupBy(x => x.Type, StringComparer.OrdinalIgnoreCase)
                    .Select(g => (JsonNode)new JsonObject { ["type"] = g.First().Type, ["count"] = g.Count(), ["area"] = Math.Round(AreaRounding.Sum(g.Select(x => x.Area2), book.AreaRounding, unit), 4) }).ToArray());
                var ev = Evaluate(m, q.Services, s, measured, q.Geometry);
                // The scheme's own totals as ownTotals: totals here are its sums per status, as the dialog has always read them.
                if (json["totals"] is JsonArray own) { json.Remove("totals"); json["ownTotals"] = own; }
                json["totals"] = new JsonObject { ["counted"] = Math.Round(ev.Counted, 4), ["exempt"] = Math.Round(ev.Exempt, 4), ["excluded"] = Math.Round(ev.Excluded, 4), ["areas"] = measured.Count };
                json["results"] = new JsonArray(ev.Checks.Select(c => (JsonNode)new JsonObject { ["name"] = c.Check.Name, ["formula"] = c.Check.Formula, ["holds"] = c.Holds, ["error"] = c.Error }).ToArray());
                json["values"] = ValuesJson(ev);
                // Stage 3: the faces per role of wall in force (its own or the default), the ground storey's enclosures as its groups name them.
                var f = s.FacesOrDefault;
                json["wallFaces"] = new JsonObject { ["external"] = f.External, ["party"] = f.Party, ["internal"] = f.Internal, ["site"] = f.Site, ["own"] = s.WallFaces != null };
                json["enclosures"] = new JsonArray(Enclosures(m, q.Services, s).Select(e =>
                {
                    var c = Centre(new Rooms.Outline(e.Loop, [], false));
                    return (JsonNode)new JsonObject { ["name"] = e.Name, ["derived"] = e.Derived, ["area"] = Math.Round(e.Area, 4), ["at"] = new JsonArray(Math.Round(c.X, 4), Math.Round(c.Y, 4)) };
                }).ToArray());
                json["adjusted"] = measured.Count(x => x.Adjusted);
                schemes.Add((JsonNode)json);
            }
            var view = (string?)a["viewId"] is { } vid ? Views.Find(m, vid) : null;
            return new JsonObject
            {
                ["schemes"] = schemes,
                ["categories"] = new JsonArray(Categories.Select(c => (JsonNode)c).ToArray()),
                ["faces"] = new JsonArray(Faces.Select(f => (JsonNode)f).ToArray()),
                ["roles"] = new JsonArray(Roles.Where(x => x != "auto").Select(x => (JsonNode)x).ToArray()),
                ["roleFaces"] = new JsonArray(RoleFaces.Select(x => (JsonNode)x).ToArray()),
                ["palette"] = new JsonArray(ColorSchemes.Palette.Select(p => (JsonNode)p).ToArray()),
                ["plans"] = new JsonArray(m.OfClass(Views.Class).Where(v => v.Str(ViewKey) != null)
                    .Select(v => (JsonNode)new JsonObject { ["id"] = v.Id, ["name"] = v.Name, ["scheme"] = v.Str(ViewKey), ["storeyId"] = v.Str("storeyId") }).ToArray()),
                ["storeys"] = new JsonArray(Spatial.Storeys(m).Select(s => (JsonNode)new JsonObject { ["id"] = s.Id, ["name"] = s.Name }).ToArray()),
                ["viewScheme"] = view?.Str(ViewKey),
                ["unit"] = unit,
                ["presets"] = new JsonArray(Presets.Select(p => (JsonNode)new JsonObject { ["id"] = p.Id, ["name"] = p.Name }).ToArray()),
                ["parcels"] = new JsonArray(Parcels(m).Select(p => (JsonNode)new JsonObject { ["id"] = p.Terrain.Id, ["name"] = p.Terrain.Name, ["area"] = Math.Round(p.Area, 4) }).ToArray()),
                ["reserved"] = new JsonArray(Reserved.Order().Select(r => (JsonNode)r).ToArray()),
            };
        });
    }

    // ─── In area plans ───────────────────────────────────────────────────

    /// Stage 3: <c>{group}</c>, and an adjusted area's <c>{areaAuto}</c> (its automatic area), <c>{areaAdjust}</c> (signed) and
    /// <c>{adjusted}</c> (the word, empty when it is not).
    static Dictionary<string, string> Values(Entity area, Shape shape, AreaScheme scheme, StyleBook book, string? group)
    {
        var unit = ProjectQuantities.AreaUnit(book);
        var type = TypeOf(area);
        var o = shape.Final;
        string A(double v) => AreaRounding.Text(v, book.AreaRounding, unit);
        return new Dictionary<string, string>
        {
            ["name"] = area.Name, ["number"] = area.Str("number") ?? "", ["areaType"] = type, ["scheme"] = scheme.Name,
            ["category"] = scheme.Type(type)?.Category ?? "counted",
            ["area"] = A(o.NetArea),
            ["perimeter"] = Standards.FormatFixed(o.Perimeter, 2) + " m",
            ["group"] = group ?? "",
            ["areaAuto"] = A(shape.Automatic),
            ["areaAdjust"] = shape.Adjusted ? (shape.Adjustment >= 0 ? "+" : "−") + A(Math.Abs(shape.Adjustment)) : "",
            ["adjusted"] = shape.Adjusted ? "adjusted" : "",
        };
    }

    static readonly string[] AdjustTokens = ["{areaAuto}", "{areaAdjust}", "{adjusted}"];

    /// <summary>
    /// An area plan's areas: those of its scheme on its storey, each filled as its type says under the model's pens, its outline
    /// drawn over them (<see cref="Boundary"/>), its tag (the scheme's template, name and area by default) at its centre; a click
    /// inside an area or on its tag picks it. Areas of other schemes are not drawn.
    /// </summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan" || OfView(c.Model, c.View) is not { } scheme) yield break;
        var m = c.Model;
        var storeyId = c.View.Str("storeyId");
        var hidden = (c.View.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var patterns = DraftingResources.Patterns(m);
        var style = Standards.TextOf(c.Book, null);
        var enclosures = Enclosures(m, c.Services, scheme);
        foreach (var area in m.OfClass(Class))
        {
            if (SchemeIdOf(area) != scheme.Id || hidden.Contains(area.Id) || Spatial.StoreyOf(m, area.Id)?.Id != storeyId) continue;
            if (ShapeOf(area, m, c.Services) is not { } shape) continue;
            var o = shape.Final;
            var loops = o.Loops;
            var type = scheme.Type(TypeOf(area));
            var fill = new ViewMark(area.Id) { Under = true, Hit = (loops, false) };
            if (type?.Color != null) fill.Fills.Add((loops, type.Color));
            if (type?.Hatch != null && HatchLibrary.Find(type.Hatch, patterns) is { } pattern)
            {
                if (pattern.Solid) fill.Fills.Add((loops, type.HatchColor ?? "#555555"));
                else foreach (var s in HatchFill.Segments(loops, pattern, new HatchOptions(HatchScale.Factor(pattern, c.Scale, type.HatchScale), 0, null, 40_000)).Segments) fill.Line(s.A, s.B, "AREA-HATCH", Pens.Default.Hatch, type.HatchColor ?? "#555555");
            }
            yield return fill;
            var outline = new ViewMark(area.Id);
            foreach (var loop in loops) outline.Polyline(loop, true, Boundary, Pens.Default.Hatch * 2, o.Lost || shape.Flagged ? "#c0392b" : BoundaryColor);
            outline.Snaps.AddRange(o.Outer);
            yield return outline;
            // The regions of an adjusted area, dashed over it (stage 3, R4): what was added or taken out by hand.
            if (shape.Adjusted)
            {
                var regions = new ViewMark(area.Id);
                foreach (var adj in Adjustments(area)) regions.Polyline(adj.Contour, true, "AREA-ADJUST", Pens.Default.Hatch, adj.Op == "add" ? "#27ae60" : "#c0392b");
                yield return regions;
            }
            yield return Tag(c, area, shape, scheme, style, GroupOf(area, o, enclosures).Group);
        }
    }

    static ViewMark Tag(ViewContext c, Entity area, Shape shape, AreaScheme scheme, TextStyle style, string? group, Vec2 nudge = default)
    {
        var o = shape.Final;
        var placed = Args.TryPoint(area.Attrs["stampAt"]);
        var at = (placed ?? Centre(o)) + nudge;
        var values = Values(area, shape, scheme, c.Book, group);
        var lines = TagText.Fill(scheme.Tag, c.Model, area, values, c.Book.Units).Split('|').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        // An adjusted area says so even when its tag does not ask (a manual figure never looks automatic).
        if (shape.Adjusted && !AdjustTokens.Any(t => scheme.Tag.Contains(t, StringComparison.Ordinal))) lines.Add($"adjusted: {values["areaAuto"]} {values["areaAdjust"]}");
        var h = style.Height * c.Mm;
        var step = h * 1.5;
        var color = o.Lost || shape.Flagged ? "#c0392b" : style.Color ?? "#000000";
        var mark = new ViewMark(area.Id);
        // A plan that adjusts its annotations (forum topic 641): the tag's rows level on its screen, turned about the tag's point.
        Vec2 Row(double x, double y) => c.LabelAxis == 0 ? new Vec2(x, y) : at + Turning.Turn(new Vec2(x, y) - at, c.LabelAxis * Math.PI / 180);
        var top = at.Y + step * (lines.Count - 1) / 2;
        var width = 0.0;
        for (var i = 0; i < lines.Count; i++)
        {
            var y = top - step * i;
            mark.Text(new PenText(Row(at.X, y), lines[i], style.Height, c.LabelAxis, "middle", "middle", style.Bold || i == 0, style.Font, style.Italic) { Layer = TagLayer }, color);
            width = Math.Max(width, lines[i].Length * h * 0.6);
        }
        var (x0, x1, y0, y1) = (at.X - width / 2 - h * 0.3, at.X + width / 2 + h * 0.3, top - step * Math.Max(0, lines.Count - 1) - h * 0.7, top + h * 0.7);
        mark.Polyline([Row(x0, y0), Row(x1, y0), Row(x1, y1), Row(x0, y1)], true, "PICK", 0);
        mark.Snaps.Add(at);
        // Levelled: a label the plan may nudge clear of others (decision 4830), unless the user placed it (its stampAt).
        if (c.LabelAxis != 0)
            mark.Label = new LabelSpot([Row(x0, y0), Row(x1, y0), Row(x1, y1), Row(x0, y1)], placed != null, by => Tag(c, area, shape, scheme, style, group, nudge + by));
        return mark;
    }

    /// <summary>Where an area's tag stands: its outline's centre when that is inside it, else the middle of its longest run across through it.</summary>
    static Vec2 Centre(Rooms.Outline o)
    {
        var c = Polygon2.Centroid(o.Outer);
        if (Polygon2.Contains(o.Outer, c)) return c;
        var minX = o.Outer.Min(p => p.X) - 1; var maxX = o.Outer.Max(p => p.X) + 1;
        var spans = new List<(double, double)>();
        Polygon2.InsideIntervals([o.Outer.ToArray()], new Vec2(minX, c.Y), new Vec2(maxX, c.Y), 0, 1, spans);
        if (spans.Count == 0) return o.Outer[0];
        var (t0, t1) = spans.MaxBy(s => s.Item2 - s.Item1);
        return new Vec2(minX + (maxX - minX) * (t0 + t1) / 2, c.Y);
    }

    /// <summary>
    /// The area legends on an area plan: the scheme's name, a swatch, the name and the total area of each type its areas on the
    /// plan's storey use (in the scheme's order), then the totals counted, exempt (with its share of the counted) and excluded,
    /// and each check of the scheme over them, met or not.
    /// </summary>
    public static IEnumerable<ViewMark> Legends(ViewContext c)
    {
        var m = c.Model;
        var legends = m.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == LegendType && x.Str("viewId") == c.View.Id).ToList();
        if (legends.Count == 0) yield break;
        var scheme = OfView(m, c.View);
        var patterns = DraftingResources.Patterns(m);
        var style = Standards.TextOf(c.Book, null);
        var unit = ProjectQuantities.AreaUnit(c.Book);
        foreach (var legend in legends)
        {
            if (Args.TryPoint(legend.Attrs["at"]) is not { } at) continue;
            var mark = new ViewMark(legend.Id);
            var h = style.Height * c.Mm;
            var color = style.Color ?? "#000000";
            if (scheme == null)
            {
                mark.Text(new PenText(at, "Area legend: the view is not an area plan", style.Height, 0, "start", "bottom", false, style.Font), "#888888");
                mark.Line(at, at + new Vec2(h * 20, 0), "PICK", 0);
                yield return mark;
                continue;
            }
            var measured = Measure(m, c.Services, scheme, c.View.Str("storeyId"));
            mark.Text(new PenText(at, scheme.Name, style.Height, 0, "start", "bottom", true, style.Font), color);
            var (sw, sh, row) = (10 * c.Mm, 5 * c.Mm, 7 * c.Mm);
            var y = at.Y - row;
            var width = h * 0.6 * scheme.Name.Length;
            void Line(string text, bool bold = false)
            {
                mark.Text(new PenText(new Vec2(at.X, y + sh / 2), text, style.Height, 0, "start", "middle", bold, style.Font), color);
                width = Math.Max(width, h * 0.6 * text.Length);
                y -= row;
            }
            foreach (var t in scheme.Types)
            {
                var its = measured.Where(x => string.Equals(x.Type, t.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                if (its.Count == 0) continue;
                var box = new List<Vec2> { new(at.X, y), new(at.X + sw, y), new(at.X + sw, y + sh), new(at.X, y + sh) };
                IReadOnlyList<IReadOnlyList<Vec2>> loops = [box];
                if (t.Color != null) mark.Fills.Add((loops, t.Color));
                if (t.Hatch != null && HatchLibrary.Find(t.Hatch, patterns) is { } pattern)
                {
                    if (pattern.Solid) mark.Fills.Add((loops, t.HatchColor ?? "#555555"));
                    else foreach (var s in HatchFill.Segments(loops, pattern, new HatchOptions(HatchScale.Factor(pattern, c.Scale, t.HatchScale), 0, null, 4_000)).Segments) mark.Line(s.A, s.B, "LEGEND", Pens.Default.Hatch, t.HatchColor ?? "#555555");
                }
                mark.Polyline(box, true, "LEGEND", Pens.Default.Hatch, color);
                var label = $"{t.Name}   {AreaRounding.Text(AreaRounding.Sum(its.Select(x => x.Area2), c.Book.AreaRounding, unit), c.Book.AreaRounding, unit)}";
                mark.Text(new PenText(new Vec2(at.X + sw + 2 * c.Mm, y + sh / 2), label, style.Height, 0, "start", "middle", false, style.Font), color);
                width = Math.Max(width, sw + 2 * c.Mm + h * 0.6 * label.Length);
                y -= row;
            }
            var (counted, exempt, excluded) = Sum(measured, c.Book.AreaRounding, unit);
            string A(double v) => AreaRounding.Text(v, c.Book.AreaRounding, unit);
            Line($"Counted: {A(counted)}", true);
            if (exempt > 0) Line(counted > 0 ? $"Exempt: {A(exempt)} ({(exempt / counted * 100).ToString("0.0", CultureInfo.InvariantCulture)} % of counted)" : $"Exempt: {A(exempt)}");
            if (excluded > 0) Line($"Excluded: {A(excluded)}");
            // Stage 3: each group's totals on this storey when the areas fall in two groups or more; the adjusted areas.
            if (Grouped(scheme, measured))
                foreach (var g in measured.GroupBy(x => x.Group ?? "—").OrderBy(g => g.Key == "—" ? 1 : 0))
                {
                    var (gc, ge, gx) = Sum(g, c.Book.AreaRounding, unit);
                    Line($"{g.Key}: {A(gc)} counted" + (ge > 0 ? $", {A(ge)} exempt" : "") + (gx > 0 ? $", {A(gx)} excluded" : ""));
                }
            if (measured.Count(x => x.Adjusted) is var adjustedCount and > 0)
                Line($"Adjusted by hand: {adjustedCount} ({A(measured.Where(x => x.Adjusted).Sum(x => x.Automatic))} automatic, {(measured.Where(x => x.Adjusted).Sum(x => x.Adjustment) is var d && d >= 0 ? "+" : "−")}{A(Math.Abs(measured.Where(x => x.Adjusted).Sum(x => x.Adjustment)))})");
            // The checks and targets are the building's (every storey's areas of the scheme), as the schedule works them out.
            var all = Measure(m, c.Services, scheme);
            var ev = Evaluate(m, c.Services, scheme, all, c.Geometry);
            if (all.Any(x => x.Storey?.Id != c.View.Str("storeyId")) && (scheme.Checks.Count > 0 || scheme.HasTargets)) Line("Whole building:", true);
            foreach (var text in TargetLines(scheme, ev, A)) Line(text);
            foreach (var r in ev.Checks) Line($"{(r.Holds == true ? "✓" : "✗")} {r.Check.Name}");
            mark.Polyline([new(at.X - c.Mm, y + row - c.Mm), new(at.X + width + c.Mm, y + row - c.Mm), new(at.X + width + c.Mm, at.Y + h + c.Mm), new(at.X - c.Mm, at.Y + h + c.Mm)], true, "PICK", 0);
            mark.Snaps.Add(at);
            yield return mark;
        }
    }
}

/// <summary>
/// The area schedule (decision 1192): a scheme's areas (the schedule's <c>areaScheme</c>; every scheme without one) by storey
/// and type, each to the project's step, each storey's total after its areas, then the totals per type and per category and
/// the scheme's checks, met or not. Typing a name, a number or a type writes it into the area.
/// </summary>
public sealed class AreaSchedule : IScheduleSource
{
    public string Kind => "areas";
    public string Label => "Area schedule";

    public ScheduleGrid Grid(IQueryContext q) => Table(q, null);
    public ScheduleGrid Grid(IQueryContext q, Entity schedule) => Table(q, schedule.Str(AreaPlans.ViewKey));

    public static ScheduleGrid Table(IQueryContext q, string? schemeId)
    {
        var m = q.Model;
        var book = DraftingResources.Book(m);
        var unit = ProjectQuantities.AreaUnit(book);
        var step = book.AreaRounding;
        string A(double v) => AreaRounding.Text(v, step, unit, withUnit: false);
        var storeys = Spatial.Storeys(m).Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var schemes = AreaPlans.Of(m).Where(s => schemeId == null || s.Id == schemeId).ToList();
        var measuredOf = schemes.ToDictionary(s => s.Id, s => AreaPlans.Measure(m, q.Services, s));
        // Stage 3: a Group column when a scheme's areas fall in two groups or more (or it names its groups); Automatic and
        // Adjustment columns when an area is adjusted, so a figure set by hand never looks automatic.
        var grouped = schemes.Any(s => AreaPlans.Grouped(s, measuredOf[s.Id]));
        var targets = schemes.Any(s => s.TargetList.Count > 0);
        var adjusted = measuredOf.Values.Any(l => l.Any(x => x.Adjusted));
        // A row: the eight first cells as ever (scheme, storey, number, name, type, category, area, perimeter), its group, the
        // targets' three and the adjustments' two.
        var rows = new List<(string[] Cells, string Group, string[]? Target, string[]? Adjust, string? Key)>();
        void Add(string[] cells, string group = "", string[]? target = null, string[]? adjust = null, string? key = null) => rows.Add((cells, group, target, adjust, key));
        foreach (var scheme in schemes)
        {
            var measured = measuredOf[scheme.Id];
            var order = scheme.Types.Select((t, i) => (t.Name, i)).ToDictionary(x => x.Name, x => x.i, StringComparer.OrdinalIgnoreCase);
            var ev = AreaPlans.Evaluate(m, q.Services, scheme, measured, q.Geometry);
            void Total(string label, string what, double v, string group = "") => Add([scheme.Name, label, "", "", what, "", A(v), ""], group);
            void Areas(IEnumerable<AreaPlans.Measured> list, string group)
            {
                foreach (var g in list.GroupBy(x => x.Storey?.Id).OrderBy(g => g.Key != null && storeys.TryGetValue(g.Key, out var i) ? i : int.MaxValue))
                {
                    var storeyName = g.First().Storey?.Name ?? "";
                    foreach (var x in g.OrderBy(x => order.TryGetValue(x.Type, out var i) ? i : int.MaxValue).ThenBy(x => x.Area.Str("number") ?? "", StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Area.Name, StringComparer.OrdinalIgnoreCase))
                        Add([scheme.Name, storeyName, x.Area.Str("number") ?? "", x.Area.Name, x.Type, x.Category, A(x.Area2), x.Perimeter.ToString("0.00", CultureInfo.InvariantCulture)], group, null,
                            x.Adjusted ? [A(x.Automatic), (x.Adjustment >= 0 ? "+" : "-") + A(Math.Abs(x.Adjustment)) + (x.Flagged ? " (check)" : "")] : null, x.Area.Id);
                    Total(storeyName, "Storey total", AreaRounding.Sum(g.Select(x => x.Area2), step, unit), group);
                }
            }
            if (AreaPlans.Grouped(scheme, measured))
            {
                // Group → storey → type, a subtotal per group (its statuses and footprint), then the site's totals.
                var withTargets = scheme.TargetList.Count > 0 || scheme.Types.Any(t => t.Footprint);
                foreach (var g in ev.GroupList)
                {
                    var its = measured.Where(x => x.Group != null && string.Equals(AreaPlans.TypeKey(x.Group), g.Key, StringComparison.OrdinalIgnoreCase)).ToList();
                    if (its.Count == 0 && !scheme.GroupList.Any(d => string.Equals(AreaPlans.TypeKey(d.Name), g.Key, StringComparison.OrdinalIgnoreCase)) && !withTargets) continue;
                    var label = scheme.GroupList.FirstOrDefault(d => string.Equals(AreaPlans.TypeKey(d.Name), g.Key, StringComparison.OrdinalIgnoreCase))?.Label ?? g.Name;
                    Areas(its, label);
                    Total("", "Group total", g.Total, label);
                    Total("", "Counted", g.Counted, label);
                    if (g.Exempt > 0) Total("", "Exempt", g.Exempt, label);
                    if (g.Excluded > 0) Total("", "Excluded", g.Excluded, label);
                    if (withTargets) Total("", "Footprint", g.Footprint, label);
                }
                var none = measured.Where(x => x.Group == null).ToList();
                if (none.Count > 0)
                {
                    Areas(none, "—");
                    Total("", "Group total", AreaRounding.Sum(none.Select(x => x.Area2), step, unit), "—");
                }
            }
            else Areas(measured, "");
            var site = AreaPlans.Grouped(scheme, measured) ? "Site" : "";
            foreach (var t in measured.GroupBy(x => x.Type, StringComparer.OrdinalIgnoreCase).OrderBy(g => order.TryGetValue(g.Key, out var i) ? i : int.MaxValue))
                Total("", $"Total {t.First().Type}", AreaRounding.Sum(t.Select(x => x.Area2), step, unit), site);
            var (counted, exempt, excluded) = AreaPlans.Sum(measured, step, unit);
            Total("", "Counted", counted, site);
            Total("", "Exempt", exempt, site);
            Total("", "Excluded", excluded, site);
            if (counted > 0 && exempt > 0) Add([scheme.Name, "", "", "", "Exempt / counted", "", (exempt / counted * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %", ""], site);
            // Stage 2 (decision 1205): the site, the footprint, the coefficients, the pool and its overflow, the scheme's own
            // totals and its targets (used in the area column, then allowed, remaining and whether it is met), before the checks.
            void Value(string label, string what, string detail, string value) => Add([scheme.Name, "", "", label, what, detail, value, ""]);
            string V(double? v) => v is { } x ? A(x) : "?";
            if (scheme.Site != null || scheme.TargetList.Count > 0) Value("", "Site area", ev.SiteSource == "parcel" ? ev.SiteName ?? "parcel" : ev.SiteSource, A(ev.Site));
            if (scheme.TargetList.Count > 0 || scheme.Types.Any(t => t.Footprint)) Value("", "Footprint", ev.FootprintSource, A(ev.Footprint));
            foreach (var c in scheme.CoefficientList) Value(c.Label, "Coefficient", c.Name, Expr.Format(c.Value, null));
            if (scheme.Cap is { } cap)
            {
                Value("", "Pool", $"{cap.Category} ≤ {cap.Formula}", V(ev.Pool));
                Value("", "Overflow", $"{cap.Category} over the pool", V(ev.Overflow));
            }
            foreach (var t in ev.Totals) Value(t.Total.Label, "Total", t.Total.Name, V(t.Value));
            foreach (var t in ev.Targets)
                Add([scheme.Name, "", "", t.Target.Label, "Target", t.Target.Name, V(t.Used), ""], "", [V(t.Allowed), V(t.Remaining), t.Holds switch { true => "OK", false => "NOT MET", _ => "?" }]);
            foreach (var r in ev.Checks)
                Add([scheme.Name, "", "", "", r.Check.Name, r.Check.Formula, r.Holds switch { true => "OK", false => "NOT MET", _ => "?" }, ""]);
        }
        var title = schemes.Count == 1 ? $"Area schedule – {schemes[0].Name}" : "Area schedule";
        List<string> columns = ["Scheme", "Storey", "Number", "Name", "Type", "Category", $"Area ({ProjectQuantities.Mark(unit)})", "Perimeter (m)"];
        // The targets' columns only when a scheme listed has targets: allowed, remaining, met or not.
        if (targets) columns.AddRange(["Allowed", "Remaining", "Status"]);
        if (adjusted) columns.AddRange(["Automatic", "Adjustment"]);
        if (grouped) columns.Insert(1, "Group");
        var grid = rows.Select(r =>
        {
            var cells = new List<string>(r.Cells);
            if (targets) cells.AddRange(r.Target ?? ["", "", ""]);
            if (adjusted) cells.AddRange(r.Adjust ?? ["", ""]);
            if (grouped) cells.Insert(1, r.Group);
            return (IReadOnlyList<string>)cells;
        }).ToList();
        return new ScheduleGrid(title, columns, grid, rows.Select(r => r.Key).ToList());
    }

    /// <summary>A name, number or type typed in the schedule goes into the area.</summary>
    public bool Write(ICommandContext ctx, string key, string column, string? text)
    {
        if (ctx.Model.Get(key) is not { Class: AreaPlans.Class } area) return false;
        var value = text?.Trim() ?? "";
        switch (column)
        {
            case "Name":
                ctx.Replace(area.With(name: value.Length > 0 ? value : AreaPlans.TypeOf(area)));
                return true;
            case "Number":
            {
                var attrs = area.CloneAttrs();
                if (value.Length == 0) attrs.Remove("number"); else attrs["number"] = value;
                ctx.Replace(area.With(attrs: attrs));
                return true;
            }
            case "Type":
                if (value.Length == 0) throw new CommandException("An area keeps a type.");
                AreaPlans.Update(ctx, area, new JsonObject { ["areaType"] = value });
                return true;
            case "Group":
                // Typed, the area's own group; emptied, the enclosure it stands in again (stage 3).
                AreaPlans.Update(ctx, area, new JsonObject { [AreaPlans.GroupKey] = value.Length > 0 && value != "—" ? value : null });
                return true;
            default: return false;
        }
    }
}

/// <summary>The areas as IFC writes them (<see cref="IIfcAreas"/>): IfcSpace GFA or USERDEFINED, a zone per scheme, Lapin_Area with the scheme, the type and its category.</summary>
sealed class AreaIfc : IIfcAreas
{
    public IEnumerable<IfcArea> Areas(IModelView m, IServices services)
    {
        var schemes = AreaPlans.Of(m).ToDictionary(s => s.Id);
        var enclosures = new Dictionary<string, List<AreaPlans.Enclosure>>();
        var grouped = new Dictionary<string, bool>();
        foreach (var area in m.OfClass(AreaPlans.Class))
        {
            if (AreaPlans.SchemeIdOf(area) is not { } sid || !schemes.TryGetValue(sid, out var scheme)) continue;
            if (AreaPlans.Live(area, m, services) is not { } o) continue;
            var storey = Spatial.StoreyOf(m, area.Id);
            var type = AreaPlans.TypeOf(area);
            var category = scheme.Type(type)?.Category ?? "counted";
            // Its group only when the scheme's areas fall in two groups or more, or it names its groups (one building: as before).
            if (!grouped.TryGetValue(scheme.Id, out var isGrouped)) grouped[scheme.Id] = isGrouped = AreaPlans.Grouped(scheme, AreaPlans.Measure(m, services, scheme));
            if (!enclosures.TryGetValue(scheme.Id, out var encl)) enclosures[scheme.Id] = encl = AreaPlans.Enclosures(m, services, scheme);
            var group = isGrouped ? AreaPlans.GroupOf(area, o, encl).Group : null;
            List<(string, string)> props = [("AreaScheme", scheme.Name), ("AreaType", type), ("AreaCategory", category)];
            if (group != null) props.Add(("Group", group));
            yield return new IfcArea(area, storey?.Id, o.Outer, storey?.NumOrNull("height") is { } h && h > 0 ? h : 3, scheme.Gross ? "GFA" : "USERDEFINED", type,
                area.Str("number") is { Length: > 0 } n ? n : null, "Lapin_Area", props,
                scheme.Id, scheme.Name, "AreaScheme", group == null ? null : scheme.Id + ":" + AreaPlans.TypeKey(group), group == null ? null : $"{scheme.Name} – {group}");
        }
    }

    /// <summary>A scheme with a site, coefficients, a cap, totals or targets: their values as Lapin_AreaScheme on its zone (decision 1205).</summary>
    public IEnumerable<IfcAreaZone> Zones(IModelView m, IServices services) => Zones(m, services, null);

    /// <summary>The same with the elements' bodies, for the building summary's figures a formula names.</summary>
    public IEnumerable<IfcAreaZone> Zones(IModelView m, IServices services, Func<string, ElementGeometry?>? geometry) =>
        AreaPlans.Of(m).Where(s => s.HasTargets || s.Checks.Count > 0 && m.OfClass(AreaPlans.Class).Any(a => AreaPlans.SchemeIdOf(a) == s.Id))
            .Select(s => new IfcAreaZone(s.Id, s.Name, "AreaScheme", "Lapin_AreaScheme", AreaPlans.ZoneValues(s, AreaPlans.Evaluate(m, services, s, null, geometry))));
}
