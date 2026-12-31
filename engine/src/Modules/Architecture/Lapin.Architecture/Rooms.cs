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
/// Rooms (IfcSpace, docs/rooms.md): an area of a storey with a name, a number,
/// a function and a department. Placed by a click inside walls, a room keeps
/// the point (<c>seed</c>) and finds its outline from the walls, curtain walls
/// and columns around it each time it is built (<see cref="RoomBounds"/>), so
/// it follows them; when nothing closes round its point any more it keeps the
/// outline it last stored and says so. Drawn as an outline, a room keeps it.
/// Its body (the outline up the room's height) is what IFC gets; plans draw a
/// room by its colour fill and its stamp, never as a body, and the 3D view
/// leaves rooms out until its graphics show them.
/// </summary>
public static class Rooms
{
    public const string Class = IfcClass.Space;
    public const string Color = "#9ec5e8";

    /// <summary>The functions offered first (any text is taken).</summary>
    public static readonly string[] Functions = ["Living", "Bedroom", "Kitchen", "Dining", "Bath", "WC", "Circulation", "Storage", "Technical", "Office", "Balcony", "Garage"];

    /// <summary>A room's outline as built: the outer loop, its islands, and whether it is the stored one because nothing closes round its point.</summary>
    public sealed record Outline(IReadOnlyList<Vec2> Outer, IReadOnlyList<IReadOnlyList<Vec2>> Islands, bool Lost)
    {
        /// <summary>A drawn outline with curved edges (decision 589): its area and perimeter worked out exactly, its arcs as arcs; <see cref="Outer"/> is laid in chords.</summary>
        public double? ExactArea { get; init; }
        public double? ExactPerimeter { get; init; }
        public double GrossArea => ExactArea ?? Math.Abs(Polygon2.SignedArea(Outer));
        public double NetArea => GrossArea - Islands.Sum(i => Math.Abs(Polygon2.SignedArea(i)));
        public double Perimeter => ExactPerimeter ?? Polygon2.Perimeter(Outer);
        public double NetPerimeter => Perimeter + Islands.Sum(Polygon2.Perimeter);
        public IReadOnlyList<IReadOnlyList<Vec2>> Loops => [Outer, .. Islands];

        /// <summary>Whether a point is in the room: in its outline, not in an island.</summary>
        public bool Holds(Vec2 p) => Polygon2.Contains(Outer, p) && !Islands.Any(i => Polygon2.Contains(i, p));
    }

    // ─── Attributes ──────────────────────────────────────────────────────

    static Vec2? Pt(JsonNode? n) => n is JsonArray { Count: >= 2 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y ? new Vec2(x, y) : null;
    static IReadOnlyList<Vec2> Loop(JsonNode? n) => n is JsonArray arr ? arr.Select(Pt).OfType<Vec2>().ToList() : [];
    static JsonArray LoopsJson(IEnumerable<IReadOnlyList<Vec2>> loops) => new(loops.Select(l => (JsonNode)SectionPaths.PointsJson(l)).ToArray());

    public static Vec2? Seed(Entity room) => Pt(room.Attrs["seed"]);

    /// <summary>
    /// The plane over its storey a room placed by a click finds its outline in (<see cref="BoundsKey"/>): its own when it was placed
    /// in a plan region cut at a height of its own (forum topic 635, decision 4781: a mezzanine's room), else null for
    /// <see cref="RoomBounds.Height"/>.
    /// </summary>
    public static double? BoundsAt(Entity room) => RoomBounds.Plane(room.NumOrNull(BoundsKey));
    public const string BoundsKey = "boundsAt";
    public static Vec2? StampAt(Entity room) => Pt(room.Attrs["stampAt"]);

    /// <summary>The outline the room stores: drawn, or the last one found from its walls.</summary>
    public static Outline? Stored(Entity room)
    {
        var outer = Loop(room.Attrs["contour"]);
        if (outer.Count < 3) return null;
        var islands = room.Attrs["islands"] is JsonArray isl ? isl.Select(Loop).Where(l => l.Count >= 3).ToList() : [];
        // A drawn room's edges may be arcs (decision 589): laid in chords by the one rule, measured exactly.
        if (Curved(room))
        {
            var (rises, el) = (ArcOutline.RisesOf(room), EllipseEdge.Of(room));
            return new Outline(ArcOutline.Points(outer, rises, null, el), islands, false) { ExactArea = Math.Abs(ArcOutline.SignedArea(outer, rises, el)), ExactPerimeter = ArcOutline.Perimeter(outer, rises, el) };
        }
        return new Outline(outer, islands, false);
    }

    /// <summary>
    /// Whether a drawn room's edges are curved: arcs (decision 589) or along an ellipse (audit S4); false when every edge is straight
    /// or the room follows its walls.
    /// </summary>
    public static bool Curved(Entity room) => !room.Bool("auto") && (ArcOutline.RisesOf(room) != null || EllipseEdge.Of(room) != null);

    /// <summary>
    /// The room's outline now: found round its point from the walls (a room
    /// placed by a click), else the one it stores (drawn, or the last found,
    /// then <see cref="Outline.Lost"/>).
    /// </summary>
    public static Outline? Live(Entity room, IModelView m, IServices? services)
    {
        var stored = Stored(room);
        if (!room.Bool("auto") || Seed(room) is not { } seed || services == null || Spatial.StoreyOf(m, room.Id) is not { } storey) return stored;
        var (region, _) = RoomBounds.At(m, services, storey.Id, seed, DesignOptions.OptionOf(m, room), BoundsAt(room));
        if (region != null) return new Outline(region.Outer, region.Islands, false);
        return stored == null ? null : stored with { Lost = true };
    }

    /// <summary>The outline a built geometry carries (its plan items), when it has one.</summary>
    public static Outline? OfGeometry(ElementGeometry? g)
    {
        if (g?.Plan is not { } plan || plan.FirstOrDefault(p => p.Kind == "room") is not { } outer) return null;
        return new Outline(outer.Points, plan.Where(p => p.Kind == "roomIsland").Select(p => p.Points).ToList(), g.Diagnostics?.Any(d => d.StartsWith(LostNote, StringComparison.Ordinal)) == true);
    }

    /// <summary>The room's outline as its geometry has it (the cache the views use), else as it stores it.</summary>
    public static Outline? Of(Entity room, IModelView m, Func<string, ElementGeometry?>? geometry) =>
        Curved(room) ? Stored(room) : OfGeometry(geometry?.Invoke(room.Id)) ?? Stored(room);

    /// <summary>The room's height: its own, else its storey's, else 3 m.</summary>
    public static double HeightOf(Entity room, IModelView m)
    {
        if (room.NumOrNull("height") is { } h && h > 0) return h;
        return Spatial.StoreyOf(m, room.Id)?.NumOrNull("height") is { } sh && sh > 0 ? sh : 3.0;
    }

    const string LostNote = "Nothing closes round the room's point";

    // ─── Geometry and quantities ─────────────────────────────────────────

    /// <summary>The room's body (its outline up its height, from its storey's level and its base offset above it), its outline and its stamp's point as plan items.</summary>
    public static ElementGeometry? Geometry(Entity room, IModelView m, IServices services)
    {
        var o = Live(room, m, services);
        if (o == null) return new ElementGeometry([], Diagnostics: ["The room has no outline: place it inside walls, or draw it."]);
        var z = Spatial.Base(m, room);
        var h = HeightOf(room, m);
        var solid = Prism.Extrude(o.Outer.Select(p => p.At(z)).ToArray(), o.Islands.Select(i => (IReadOnlyList<Vec3>)i.Select(p => p.At(z)).ToArray()).ToList(), new Vec3(0, 0, h), "room");
        var plan = new List<PlanItem> { new("room", true, o.Outer) };
        plan.AddRange(o.Islands.Select(i => new PlanItem("roomIsland", true, i)));
        plan.Add(new PlanItem("roomStamp", false, [StampPoint(room, o)]));
        var diagnostics = o.Lost ? new[] { $"{LostNote} any more: it keeps the outline it had. Close it with walls, move its point (or redraw it)." } : null;
        return new ElementGeometry(solid == null ? [] : [new GeometryPart("Room", Color, solid, Key: "room")], plan, [.. o.Outer], diagnostics);
    }

    /// <summary>
    /// A room as it is measured (forum topic 82): <see cref="Gross"/> the outline between the walls' faces, <see cref="Net"/> the
    /// same to the finished face of its finish's walls (the finish at the floor taken in along every edge, out round every island;
    /// across a door's gap the face runs on, so a threshold is the floor finish's, not the room's); the room's height, and the
    /// finished ceiling's over the finished floor when its finish has a ceiling. With no finish, net is the outline as before.
    /// </summary>
    public sealed record RoomMeasures(Outline Gross, Outline Net, double Height, double? FinishedHeight, double? FloorFinish)
    {
        /// <summary>Under a sloped top (a shell's attic, decision 3755): the net floor by clear height, exact; null for a flat ceiling.</summary>
        public ClearHeights.Bands? Bands { get; init; }
        /// <summary>The area the clear-height rule leaves out of the net area (the band under the lower limit, by Lapin's indicative rule).</summary>
        public double Excluded { get; init; }
        /// <summary>The floor area to the finishes, the islands out, less what a low ceiling leaves out: what the stamp, the schedule, the usable area and IFC read.</summary>
        public double NetArea => Net.NetArea - Excluded;
        public double GrossArea => Gross.GrossArea;
        /// <summary>The outline's perimeter to the finishes (the islands' left out).</summary>
        public double Perimeter => Net.Perimeter;
        public double NetPerimeter => Net.NetPerimeter;
        public double ClearHeight => FinishedHeight ?? Height;
        public double NetVolume => NetArea * ClearHeight;
        public double GrossVolume => GrossArea * Height;
    }

    /// <summary>A room's floor area to its finishes, as its geometry has its outline (none: 0).</summary>
    public static double NetAreaOf(Entity room, IModelView m, Func<string, ElementGeometry?>? geometry) =>
        Of(room, m, geometry) is { } o ? MeasuresOf(room, o, m).NetArea : 0;

    /// <summary>The room measured now, its finish read from the model on every ask (a finish laid, changed or taken off counts at once).</summary>
    public static RoomMeasures MeasuresOf(Entity room, Outline o, IModelView m)
    {
        var f = RoomFinishes.FinishedOf(m, room, o);
        var net = f?.Outline ?? o;
        var x = new RoomMeasures(o, net, HeightOf(room, m), f?.CeilingHeight, f?.FloorThickness);
        return ClearHeights.OfRoom(room.Attrs[ClearHeights.Key] ?? ClearHeights.UnderShell(m, room, o), net) is { } ch ? x with { Bands = ch.Bands, Excluded = ch.Excluded } : x;
    }

    /// <summary>
    /// IFC's base quantities of a space: the net ones (floor area without the islands, perimeter with them, volume) to its
    /// finishes, the gross ones (floor area, perimeter, volume) and the height to its walls; a finished room adds its
    /// finished ceiling's and floor's heights (FinishCeilingHeight, FinishFloorHeight).
    /// </summary>
    public static IEnumerable<QuantitySet> Quantities(Entity room, ElementGeometry? g, IModelView m)
    {
        if ((Curved(room) ? Stored(room) : OfGeometry(g) ?? Stored(room)) is not { } o) yield break;
        var x = MeasuresOf(room, o, m);
        var q = new List<Quantity>
        {
            new("NetFloorArea", x.NetArea, "AREA", "Net floor area"),
            new("GrossFloorArea", x.GrossArea, "AREA", "Gross floor area"),
            new("GrossPerimeter", o.Perimeter, "LENGTH", "Perimeter"),
            new("NetPerimeter", x.NetPerimeter, "LENGTH", "Net perimeter"),
            new("Height", x.Height, "LENGTH", "Height"),
        };
        if (x.FinishedHeight is { } fh) q.Add(new("FinishCeilingHeight", fh, "LENGTH", "Finished ceiling height"));
        if (x.FloorFinish is { } ff) q.Add(new("FinishFloorHeight", ff, "LENGTH", "Floor finish"));
        q.Add(new("NetVolume", x.NetVolume, "VOLUME", "Net volume"));
        q.Add(new("GrossVolume", x.GrossVolume, "VOLUME", "Gross volume"));
        yield return new QuantitySet("Qto_SpaceBaseQuantities", q);
        // Under a sloped top: the net floor by clear height, and what the rule leaves out (decision 3755; Lapin's own set).
        if (x.Bands is { } b)
            yield return new QuantitySet("Lapin_SpaceClearHeightQuantities",
            [
                new("FullHeightArea", b.Full, "AREA", "Area at the higher clear height or more"),
                new("ReducedHeightArea", b.Reduced, "AREA", "Area between the clear-height limits"),
                new("LowHeightArea", b.Low, "AREA", "Area under the lower clear-height limit"),
                new("ExcludedArea", x.Excluded, "AREA", "Area the clear-height rule leaves out of the net floor area"),
                new("MinClearHeight", b.Min, "LENGTH", "Lowest clear height"),
                new("MaxClearHeight", b.Max, "LENGTH", "Highest clear height"),
            ]);
    }

    /// <summary>
    /// Where the stamp goes: where the user put it, else the outline's centre
    /// when it is in the room, else the middle of the longest run across the
    /// room through that centre, else the room's point.
    /// </summary>
    /// <summary>
    /// Where a room's stamp stands in a view that may be cropped (filming, decision 1154): its own point when that is inside the crop
    /// region; a point of the part of the room inside the region when its own point is outside (the stamp follows the room, as its fill
    /// does, rather than standing alone beyond the region's edge); null when none of the room is inside the region.
    /// </summary>
    public static Vec2? StampPointIn(Entity room, Outline o, ViewCrops.Active? crop)
    {
        var at = StampPoint(room, o);
        if (crop == null || crop.Inside(at, crop.Model)) return at;
        var part = crop.Loop(o.Outer, crop.Model);
        if (part.Count < 3 || Math.Abs(Polygon2.SignedArea(part)) < 1e-6) return null;
        var c = Polygon2.Centroid(part);
        if (Polygon2.Contains(part, c) && o.Holds(c)) return c;
        // The longest stretch of the part (its islands out) along the horizontal line through its centre.
        var rings = new List<Vec2[]> { part.ToArray() };
        rings.AddRange(o.Islands.Select(i => i.ToArray()));
        var minX = part.Min(p => p.X) - 1; var maxX = part.Max(p => p.X) + 1;
        var spans = new List<(double, double)>();
        Polygon2.InsideIntervals(rings, new Vec2(minX, c.Y), new Vec2(maxX, c.Y), 0, 1, spans);
        if (spans.Count == 0) return null;
        var (t0, t1) = spans.MaxBy(sp => sp.Item2 - sp.Item1);
        return new Vec2(minX + (maxX - minX) * (t0 + t1) / 2, c.Y);
    }

    public static Vec2 StampPoint(Entity room, Outline o)
    {
        if (StampAt(room) is { } at) return at;
        var c = Polygon2.Centroid(o.Outer);
        if (o.Holds(c)) return c;
        // The longest stretch of the room along the horizontal line through the centre.
        var rings = o.Loops.Select(l => l.ToArray()).ToList();
        var minX = o.Outer.Min(p => p.X) - 1; var maxX = o.Outer.Max(p => p.X) + 1;
        var spans = new List<(double, double)>();
        Polygon2.InsideIntervals(rings, new Vec2(minX, c.Y), new Vec2(maxX, c.Y), 0, 1, spans);
        if (spans.Count > 0)
        {
            var (t0, t1) = spans.MaxBy(s => s.Item2 - s.Item1);
            return new Vec2(minX + (maxX - minX) * (t0 + t1) / 2, c.Y);
        }
        return Seed(room) ?? o.Outer[0];
    }

    // ─── Making them ─────────────────────────────────────────────────────

    /// <summary>
    /// A drawn outline written into a room's attributes: its corners and, when the command gives them (or the room had them and
    /// only its corners moved), its edges' rises (decision 589, <see cref="ArcOutline"/>).
    /// </summary>
    static void SetDrawn(JsonObject attrs, JsonObject a, double[]? was, Entity? wasRoom = null)
    {
        var pts = Args.Points(a);
        if (ArcOutline.RisesArg(a["arcs"], pts.Count, was) is { } rises)
        {
            var (c, r) = ArcOutline.Check(pts, rises, "A room");
            attrs["contour"] = SectionPaths.PointsJson(c);
            ArcOutline.Write(attrs, r);
        }
        else
        {
            attrs["contour"] = SectionPaths.PointsJson(a[EllipseEdge.Key] != null ? ArcOutline.Check(pts, null, "A room").Corners : CheckOutline(pts));
            attrs.Remove(ArcOutline.Key);
        }
        // Its elliptical edges (audit S4).
        Slabs.SetEllipses(attrs, a, wasRoom);
    }

    /// <summary>A drawn outline: three distinct corners or more, counter-clockwise; refused when it encloses nothing.</summary>
    public static IReadOnlyList<Vec2> CheckOutline(IReadOnlyList<Vec2> pts)
    {
        var clean = new List<Vec2>();
        foreach (var p in pts)
            if (clean.Count == 0 || (p - clean[^1]).Length > 1e-6) clean.Add(p);
        if (clean.Count > 1 && (clean[0] - clean[^1]).Length <= 1e-6) clean.RemoveAt(clean.Count - 1);
        if (clean.Count < 3) throw new CommandException("A room's outline needs at least three corners.");
        if (Math.Abs(Polygon2.SignedArea(clean)) < 1e-4) throw new CommandException("The room's outline encloses nothing.");
        return Polygon2.EnsureCcw(clean).ToList();
    }

    /// <summary>The next free number on a storey: its place among the storeys, then two digits (101, 102… on the second storey from the bottom).</summary>
    public static string NextNumber(IModelView m, string storeyId)
    {
        var storeys = Spatial.Storeys(m).ToList();
        var prefix = Math.Max(0, storeys.FindIndex(s => s.Id == storeyId)).ToString(CultureInfo.InvariantCulture);
        var taken = m.OfClass(Class).Select(r => r.Str("number")).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var n = 1; ; n++)
        {
            var candidate = prefix + n.ToString("00", CultureInfo.InvariantCulture);
            if (!taken.Contains(candidate)) return candidate;
        }
    }

    /// <summary>The room already standing at a point of a storey (as the views have it), if any.</summary>
    /// <summary>A room of another option of the same set does not count (docs/plan-design-options.md): the two are never built together.</summary>
    static Entity? RoomAt(ICommandContext ctx, string storeyId, Vec2 p, string? except = null, string? option = null, double? plane = null)
    {
        // A room this command made or changed is read from what it holds now: the session's geometry is built when the command
        // ends, so a room given an old id again (a space layout built anew, its rooms elsewhere) would still stand where it was.
        var touched = ctx.CommandChanges.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        return ctx.Model.OfClass(Class).FirstOrDefault(r => r.Id != except && Spatial.StoreyOf(ctx.Model, r.Id)?.Id == storeyId
            && DesignOptions.Coexist(ctx.Model, option, DesignOptions.OptionOf(ctx.Model, r))
            // A room found in another plane (a mezzanine's over the room below it, decision 4781) is no room here.
            && BoundsAt(r) == plane
            && ((touched.Contains(r.Id) ? null : OfGeometry(ctx.Query.Geometry(r.Id))) ?? Stored(r)) is { } o && o.Holds(p));
    }

    /// <summary>
    /// The region round a point of a storey, refused with the reason when there is none or a room has it already. Seen from the
    /// room's design option (one placed now: the active option's), bounded by the main model and that option.
    /// </summary>
    static FreeRegion Region(ICommandContext ctx, string storeyId, Vec2 p, string? except = null, double? plane = null)
    {
        var option = except != null && ctx.Model.Get(except) is { } own ? DesignOptions.OptionOf(ctx.Model, own) : DesignOptions.Active(ctx.Model);
        if (RoomAt(ctx, storeyId, p, except, option, plane) is { } there) throw new CommandException($"There is a room here already: „{there.Name}” ({there.Str("number")}).");
        var (region, problem) = RoomBounds.At(ctx.Model, ctx.Services, storeyId, p, option, plane);
        return region ?? throw new CommandException(problem ?? "No room can be placed there.");
    }

    public static Entity Add(ICommandContext ctx, JsonObject a)
    {
        // Kept to a plan region (forum topic 635, decision 4781): the storey it shows, found at its cut, inside its outline.
        var scope = PlanRegions.ScopeOf(ctx.Model, a["region"]);
        var storeyId = scope?.StoreyId ?? (string?)a["storeyId"] ?? Spatial.Storeys(ctx.Model).FirstOrDefault()?.Id ?? throw new CommandException("The project has no storey.");
        Spatial.Require(ctx.Model, storeyId, IfcClass.BuildingStorey);
        var attrs = new JsonObject();
        if (a["points"] != null || a["x1"] != null)
        {
            SetDrawn(attrs, a, null);
            attrs["auto"] = false;
            if (scope != null && Stored(new Entity("", Class, "", attrs)) is { } drawn && !scope.HoldsArea(drawn.Outer))
                throw new CommandException($"The room's outline reaches past the plan region „{scope.Region.Name}”: draw it inside the region.");
        }
        else
        {
            var p = Args.Point(a, "x", "y");
            var plane = scope == null ? null : PlaneIn(ctx.Model, scope);
            if (scope != null && !scope.Holds(p)) throw new CommandException($"Click inside the plan region „{scope.Region.Name}”: the room is kept to it.");
            var region = Region(ctx, storeyId, p, plane: plane);
            if (scope != null && !scope.HoldsArea(region.Outer))
                throw new CommandException($"The room found there reaches past the plan region „{scope.Region.Name}”: close it inside the region, or draw it.");
            attrs["auto"] = true;
            attrs["seed"] = new JsonArray(p.X, p.Y);
            attrs["contour"] = SectionPaths.PointsJson(region.Outer);
            if (region.Islands.Count > 0) attrs["islands"] = LoopsJson(region.Islands);
            if (plane is { } bh) attrs[BoundsKey] = bh;
        }
        attrs["number"] = ((string?)a["number"])?.Trim() is { Length: > 0 } num ? num : NextNumber(ctx.Model, storeyId);
        foreach (var k in new[] { "function", "department", "finishFloor" })
            if (((string?)a[k])?.Trim() is { Length: > 0 } v) attrs[k] = v;
        if (Json.Number(a["height"]) is { } h && h > 0) attrs["height"] = h;
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : (string?)attrs["function"] ?? "Room";
        var room = new Entity(ctx.NewId(), Class, name, attrs);
        ctx.Add(room);
        Spatial.Contain(ctx, storeyId, room.Id);
        return room;
    }

    /// <summary>
    /// The plane rooms are found in inside a region: its cut over the storey it shows, when that is not the usual one (a region
    /// cut at a height of its own over a mezzanine); null for <see cref="RoomBounds.Height"/>.
    /// </summary>
    static double? PlaneIn(IModelView m, PlanRegions.Scope scope) =>
        m.Get(scope.StoreyId ?? "") is { } storey ? RoomBounds.Plane(Views.Range(m, scope.Seen).Cut - storey.Num("elevation")) : null;

    /// <summary>
    /// A room in every space walls, curtain walls and columns close of a storey that has none yet (forum topic 635, decision 4782):
    /// kept to a plan region (<c>region</c>: the storey it shows, at its cut, the spaces inside its outline), else all the storey's
    /// (<c>storeyId</c>). Each placed as by a click at a point well inside it, so it follows its walls; numbered in turn. The ids.
    /// </summary>
    public static List<string> AddAll(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var scope = PlanRegions.ScopeOf(m, a["region"]);
        var storeyId = scope?.StoreyId ?? (string?)a["storeyId"] ?? throw new CommandException("Name the storey (storeyId) or a plan region (region) to fill with rooms.");
        Spatial.Require(m, storeyId, IfcClass.BuildingStorey);
        var plane = scope == null ? null : PlaneIn(m, scope);
        var option = DesignOptions.Active(m);
        var space = RoomBounds.Of(m, ctx.Services, storeyId, option, plane) ?? throw new CommandException("The storey is gone.");
        var ids = new List<string>();
        // The spaces closed round: the counter-clockwise loops, the smallest first (a room inside another's island comes first).
        foreach (var loop in space.Loops.Where(l => Polygon2.SignedArea(l) >= MinFill).OrderBy(l => Polygon2.SignedArea(l)).ToList())
        {
            if (scope != null && !scope.HoldsArea(loop)) continue;
            if (SeedIn(space, loop) is not { } p) continue;
            if (RoomAt(ctx, storeyId, p, null, option, plane) != null) continue;
            var args = new JsonObject { ["storeyId"] = storeyId, ["x"] = p.X, ["y"] = p.Y };
            if (scope != null) args[PlanRegions.ScopeArg] = scope.Region.Id;
            foreach (var k in new[] { "function", "department", "finishFloor", "height" }) if (a[k] != null) args[k] = a[k]!.DeepClone();
            ids.Add(Add(ctx, args).Id);
        }
        return ids;
    }

    /// <summary>A point well inside a free space's loop, its islands out: its centre when that is in it, else the middle of its widest stretch.</summary>
    /// <summary>The least space (m²) a fill gives a room: a gap between two walls' ends is none.</summary>
    const double MinFill = 0.25;

    static Vec2? SeedIn(FreeSpace space, IReadOnlyList<Vec2> loop)
    {
        bool Ours(Vec2 p) => space.Around(p) is { } r && SameLoop(r.Outer, loop);
        var c = Polygon2.Centroid(loop);
        if (Ours(c)) return c;
        var (minX, maxX) = (loop.Min(p => p.X) - 1, loop.Max(p => p.X) + 1);
        var (minY, maxY) = (loop.Min(p => p.Y), loop.Max(p => p.Y));
        foreach (var f in new[] { 0.5, 0.25, 0.75, 0.125, 0.375, 0.625, 0.875 })
        {
            var y = minY + (maxY - minY) * f;
            var spans = new List<(double, double)>();
            Polygon2.InsideIntervals([loop.ToArray()], new Vec2(minX, y), new Vec2(maxX, y), 0, 1, spans);
            foreach (var (t0, t1) in spans.OrderByDescending(sp => sp.Item2 - sp.Item1))
            {
                var p = new Vec2(minX + (maxX - minX) * (t0 + t1) / 2, y);
                if (Ours(p)) return p;
            }
        }
        return null;
    }

    static bool SameLoop(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b) =>
        a.Count == b.Count && Math.Abs(Polygon2.SignedArea(a) - Polygon2.SignedArea(b)) < 1e-9 && a.All(p => b.Any(q => (q - p).Length < 1e-6));

    /// <summary>The name a room has while no one has named it: its function, else "Room".</summary>
    public static string DefaultName(string? function) => string.IsNullOrWhiteSpace(function) ? "Room" : function.Trim();

    /// <summary>Whether the room's name is still the one it was given (its function's, or "Room"): it then follows its function.</summary>
    public static bool Unnamed(Entity room, string? function) =>
        room.Name == "Room" || string.Equals(room.Name, DefaultName(function), StringComparison.Ordinal);

    /// <summary>The fields a room's schedule writes back into it, by its column: number, name, function, department, height (metres; empty: the storey's).</summary>
    public static readonly IReadOnlyDictionary<string, string> Written = new Dictionary<string, string>
    {
        ["Number"] = "number", ["Name"] = "name", ["Function"] = "function", ["Department"] = "department", ["Floor finish"] = "finishFloor", ["Height (m)"] = "height",
    };

    /// <summary>
    /// One of a room's fields set (null or empty clears it): its name (empty:
    /// as its function), its number, function, department, floor finish or
    /// height. A room no one has named takes its new function's name.
    /// </summary>
    public static void Set(ICommandContext ctx, Entity room, string field, string? text)
    {
        var value = text?.Trim() ?? "";
        if (field == "name") { ctx.Replace(room.With(name: value.Length > 0 ? value : DefaultName(room.Str("function")))); return; }
        var attrs = room.CloneAttrs();
        if (field == "height")
        {
            if (value.Length == 0) attrs.Remove("height");
            else if (double.TryParse(value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var h) && h > 0) attrs["height"] = h;
            else throw new CommandException($"„{value}” is not a height in metres.");
        }
        else if (field is "number" or "function" or "department" or "finishFloor")
        {
            if (value.Length == 0) { if (field == "number") throw new CommandException("A room keeps a number."); attrs.Remove(field); }
            else attrs[field] = value;
        }
        else throw new CommandException($"A room has no field „{field}” to set.");
        ctx.Replace(room.With(attrs: attrs));
        if (field == "function") Renamed(ctx, room, ctx.Model.Get(room.Id)!);
    }

    /// <summary>A room whose function changed and that no one has named takes its new function's name.</summary>
    public static void Renamed(ICommandContext ctx, Entity before, Entity after)
    {
        var (was, now) = (before.Str("function"), after.Str("function"));
        if (was == now || !Unnamed(before, was)) return;
        if (DefaultName(now) is var name && name != after.Name) ctx.Replace(after.With(name: name));
    }

    /// <summary>
    /// A room's outline or stamp changed: a drawn outline (it keeps it), a new
    /// point to find its outline round, the stamp moved (or put back with
    /// <c>stamp: null</c>).
    /// </summary>
    public static void Update(ICommandContext ctx, Entity room, JsonObject a)
    {
        var attrs = room.CloneAttrs();
        var storeyId = Spatial.StoreyOf(ctx.Model, room.Id)?.Id ?? throw new CommandException("The room stands on no storey.");
        if (a["points"] != null || a["x1"] != null)
        {
            SetDrawn(attrs, a, ArcOutline.RisesOf(room), room);
            attrs["auto"] = false;
            attrs.Remove("seed");
            attrs.Remove("islands");
        }
        else if (a["x"] != null || a["y"] != null)
        {
            var p = Args.Point(a, "x", "y");
            var region = Region(ctx, storeyId, p, room.Id, BoundsAt(room));
            attrs["auto"] = true;
            attrs["seed"] = new JsonArray(p.X, p.Y);
            attrs.Remove(ArcOutline.Key);
            attrs.Remove(EllipseEdge.Key);
            attrs["contour"] = SectionPaths.PointsJson(region.Outer);
            if (region.Islands.Count > 0) attrs["islands"] = LoopsJson(region.Islands); else attrs.Remove("islands");
        }
        if (a["stampX"] != null || a["stampY"] != null) attrs["stampAt"] = new JsonArray(Args.Number(a, "stampX"), Args.Number(a, "stampY"));
        else if (a.ContainsKey("stamp") && a["stamp"] == null) attrs.Remove("stampAt");
        ctx.Replace(room.With(attrs: attrs));
    }

    /// <summary>The outlines found from the walls stored on the rooms placed by a click (what they keep should their walls go): how many, and how many found nothing round their point.</summary>
    public static (int Stored, int Lost) Store(ICommandContext ctx, IEnumerable<Entity> rooms)
    {
        var (stored, lost) = (0, 0);
        foreach (var room in rooms.ToList())
        {
            if (!room.Bool("auto") || Seed(room) is not { } seed || Spatial.StoreyOf(ctx.Model, room.Id) is not { } storey) continue;
            var (region, _) = RoomBounds.At(ctx.Model, ctx.Services, storey.Id, seed, DesignOptions.OptionOf(ctx.Model, room), BoundsAt(room));
            if (region == null) { lost++; continue; }
            var attrs = room.CloneAttrs();
            attrs["contour"] = SectionPaths.PointsJson(region.Outer);
            if (region.Islands.Count > 0) attrs["islands"] = LoopsJson(region.Islands); else attrs.Remove("islands");
            if (attrs.ToJsonString() != room.Attrs.ToJsonString()) { ctx.Replace(room.With(attrs: attrs)); stored++; }
        }
        return (stored, lost);
    }

    // ─── In plans ────────────────────────────────────────────────────────

    /// <summary>
    /// An area as a stamp writes it: square metres to the hundredth, or square feet to the tenth in an imperial project; to
    /// the project's <paramref name="step"/> when it rounds its areas (report #76, decision 471).
    /// </summary>
    public static string FormatArea(double m2, string units, double? step = null) => AreaRounding.Text(m2, step, units);

    static string FormatLength(double m, string units) => units is "ft-in" or "in" ? Standards.FormatImperial(m, units == "ft-in", 2) : Standards.FormatFixed(m, 2) + " m";

    /// <summary>
    /// What a stamp's template can read of a room besides its attributes: {area}, {grossArea}, {perimeter}, {height}, {volume}; the
    /// area, perimeter and volume to its finishes. A stamp's <paramref name="type"/> may write its areas with decimals of its own
    /// and its measures with a decimal comma (report #215); without one, or without either set, as before.
    /// </summary>
    /// <param name="book">The project's standards, whose area and volume units the values take (decision 1131); null: from <paramref name="units"/>.</param>
    public static Dictionary<string, string> Values(Entity room, Outline o, IModelView m, string units, double? areaStep = null, TagType? type = null, StyleBook? book = null)
    {
        var x = MeasuresOf(room, o, m);
        var decimals = type?.AreaDecimals;
        var imperial = units is "ft-in" or "in";
        var area = book != null ? ProjectQuantities.AreaUnit(book) : imperial ? "ft2" : "m2";
        var volume = book != null ? ProjectQuantities.VolumeUnit(book) : imperial ? "ft3" : "m3";
        var values = new Dictionary<string, string>
        {
            ["area"] = AreaRounding.Text(x.NetArea, areaStep, area, decimals: decimals),
            ["grossArea"] = AreaRounding.Text(x.GrossArea, areaStep, area, decimals: decimals),
            ["perimeter"] = FormatLength(x.Perimeter, units),
            ["height"] = FormatLength(x.Height, units),
            ["volume"] = volume == "m3" ? x.NetVolume.ToString("0.00", CultureInfo.InvariantCulture) + " m³" : ProjectQuantities.VolumeText(x.NetVolume, volume),
        };
        // A decimal comma (the Nordic countries', report #215): the measures' points become commas; a formula still reads them.
        if (type?.DecimalMark is "," && units is not ("ft-in" or "in"))
            foreach (var k in values.Keys.ToList()) values[k] = values[k].Replace('.', ',');
        return values;
    }

    /// <summary>
    /// A stamp's lines as a view at 1:<paramref name="scale"/> writes them (report #215): the template's lines that show at that
    /// scale, each filled from the room; each with the layer its text goes to in DXF (null: TEXT, as before), empty lines dropped.
    /// </summary>
    public static List<(string Text, string? Layer)> StampLines(TagType type, double scale, IModelView m, Entity room, IReadOnlyDictionary<string, string> values, string units)
    {
        var shown = type.LinesAt(scale);
        var o = new List<(string, string?)>();
        for (var i = 0; i < shown.Count; i++)
        {
            var (line, index, opt) = shown[i];
            // The prefix opens the first line written, the suffix closes the last (decision 737).
            var written = (i == 0 ? type.Prefix ?? "" : "") + line + (i == shown.Count - 1 ? type.Suffix ?? "" : "");
            var layer = opt?.Layer ?? (type.LineLayers == true ? LineLayer(line, index) : null);
            // A bar a value or the prefix brings still parts lines, as the whole template's did.
            foreach (var part in TagText.Fill(written, m, room, values, units).Split('|'))
                if (part.Trim() is { Length: > 0 } text) o.Add((text, layer));
        }
        return o;
    }

    /// <summary>The layer a stamp's line goes to when its type puts each line on its own: ROOM-TAG-NUMBER for {number}, ROOM-TAG-LINE3 for a text of one's own.</summary>
    public static string LineLayer(string line, int index)
    {
        var field = System.Text.RegularExpressions.Regex.Match(line.Trim(), @"^\{([A-Za-z][A-Za-z0-9_.]*)\}$");
        var name = field.Success ? new string(field.Groups[1].Value.Select(ch => char.IsLetterOrDigit(ch) ? char.ToUpperInvariant(ch) : '-').ToArray()) : $"LINE{index + 1}";
        return $"{StampLayer}-{name}";
    }

    /// <summary>The layer a room stamp's lines (a symbol's) go to; its lines' own layers start with it.</summary>
    public const string StampLayer = "ROOM-TAG";

    /// <summary>
    /// A plan's rooms: on its storey, each filled as the view's colour scheme
    /// (or the room's own colour) says, under the walls, with its stamp over
    /// them: the room's tag type's lines (name, number, area by default),
    /// centred on its stamp point. A click on the stamp picks the room. A room
    /// with a finish has its floor's hatch over its fill (decision 299; its
    /// ceiling's in a plan seen from below), unless the room, the view's style
    /// or the finish element's visibility says not.
    /// </summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan" || HiddenInAreaPlan(c.View)) yield break;
        var m = c.Model;
        var storeyId = c.View.Str("storeyId");
        var hiddenElements = (c.View.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var graphics = VisibilityGraphics.Of(m, c.View);
        var scheme = ColorSchemes.OfView(m, c.View);
        var patterns = DraftingResources.Patterns(m);
        var type = Standards.TagTypeOf(c.Book, null, Class) is { Shape: "room" } t ? t : Standards.DefaultRoomTag;
        var style = Standards.TextOf(c.Book, type.TextStyle);
        // The finishes' hatches (decision 299): the floor's, or the ceiling's in a reflected ceiling plan; not on a site plan.
        var finishPart = c.View.Str("look") == "up" ? "ceiling" : "floor";
        var finishes = ViewStyles.Of(m, c.View).FinishHatch && c.View.Str("site") == null;
        // A cropped plan: each stamp inside the region, with the part of its room there (decision 1154).
        var crop = ViewCrops.ActiveOf(m, c.View, c.Scale);
        foreach (var room in m.OfClass(Class))
        {
            if (hiddenElements.Contains(room.Id) || graphics.Hides(room) || Spatial.StoreyOf(m, room.Id)?.Id != storeyId) continue;
            // A room of a design option the view does not show (docs/plan-design-options.md): none of its fill, hatch or stamp.
            if (DesignOptions.Any(m) && DesignOptions.HiddenIn(m, c.View, room)) continue;
            if (Of(room, m, c.Geometry) is not { } o) continue;
            if (scheme != null && ColorSchemes.LookOf(scheme, room) is { } look && Fill(c, o, look, patterns) is { } fill) yield return fill;
            if (finishes && FinishHatchMark(c, room, o, finishPart, patterns, hiddenElements, graphics) is { } fh) yield return fh;
            if (StampPointIn(room, o, crop) is not { } at) continue;
            // A tag rule of the rooms' that holds on this one gives its stamp (issue #72): a room's type of stamp, else the rooms' own.
            if (TagRules.RuleType(m, c.Book, room) is { Shape: "room" } ruled) yield return Stamp(c, room, o, ruled, Standards.TextOf(c.Book, ruled.TextStyle), at);
            else yield return Stamp(c, room, o, type, style, at);
        }
    }

    /// <summary>Whether a plan is an area plan that leaves the rooms out (decision 1192): an area plan shows its areas, the rooms only when it says (<c>areaShowRooms</c>).</summary>
    public static bool HiddenInAreaPlan(Entity view) => view.Str(AreaPlans.ViewKey) != null && !view.Bool("areaShowRooms");

    /// <summary>A room's fill and hatch, under the model's pens; null when it has neither.</summary>
    static ViewMark? Fill(ViewContext c, Outline o, ColorSchemes.Look look, IReadOnlyList<HatchPattern> patterns)
    {
        var mark = new ViewMark(null) { Under = true };
        var loops = o.Loops;
        if (look.Color != null) mark.Fills.Add((loops, look.Color));
        if (look.Hatch != null && HatchLibrary.Find(look.Hatch, patterns) is { } pattern)
        {
            if (pattern.Solid) mark.Fills.Add((loops, look.HatchColor));
            else
            {
                var (segs, _) = HatchFill.Segments(loops, pattern, new HatchOptions(HatchScale.Factor(pattern, c.Scale, look.HatchScale), 0, null, 40_000));
                foreach (var s in segs) mark.Line(s.A, s.B, "ROOM-HATCH", Pens.Default.Hatch, look.HatchColor);
            }
        }
        return mark.Fills.Count > 0 || mark.Lines.Count > 0 ? mark : null;
    }

    /// <summary>
    /// A room's finish hatched over its floor (or its ceiling) in plan, lines only, under the model's pens and over the room's
    /// fill; null when the room has no such finish, says not (<c>finishHatch</c> false), or its finish element is hidden.
    /// </summary>
    static ViewMark? FinishHatchMark(ViewContext c, Entity room, Outline o, string part, IReadOnlyList<HatchPattern> patterns, HashSet<string> hidden, VisibilityGraphics graphics)
    {
        if (room.Attrs["finishHatch"] is JsonValue on && on.TryGetValue<bool>(out var shows) && !shows) return null;
        var m = c.Model;
        if (RoomFinishes.PartsOf(m, room.Id).FirstOrDefault(e => e.Str("part") == part) is not { } finish
            || hidden.Contains(finish.Id) || graphics.Hides(finish)) return null;
        if (RoomFinishes.SpecOf(m, finish) is not { } spec || RoomFinishes.HatchOf(m, spec, part) is not { } h
            || HatchLibrary.Find(h.Pattern, patterns) is not { Solid: false } pattern) return null;
        var mark = new ViewMark(null) { Under = true };
        var minSpacing = ViewStyles.Of(m, c.View).MinHatchSpacing;
        // Where the tiles start (report #183): the room's own origin; none, the model's origin as before.
        var origin = FinishHatchOrigin(room, o);
        foreach (var loops in RoomFinishes.PlanRegions(m, room, o, spec, part))
        {
            // Paper or real size (decision 679: tiles their own size); a real-size pattern too dense for the view's style is not drawn.
            if (HatchScale.Lay(pattern, c.Scale, h.Scale, h.Angle, origin, 40_000, null, minSpacing) is not { } laid) continue;
            var (segs, _) = HatchFill.Segments(loops, pattern, laid);
            foreach (var s in segs) mark.Line(s.A, s.B, FinishLayer, Pens.Default.Hatch, h.Color);
            // In a DXF that keeps hatches (decision 1521): one HATCH for the region.
            if (DxfExports.Native(pattern, laid, loops, [.. segs.Select(s => (s.A, s.B))]) is { } ph) mark.Hatches.Add(ph);
        }
        return mark.Lines.Count > 0 ? mark : null;
    }

    /// <summary>The lowest left corner of a loop's bounds, in the model's plan directions.</summary>
    static Vec2 BoundsMin(IReadOnlyList<Vec2> loop) => new(loop.Min(p => p.X), loop.Min(p => p.Y));

    /// <summary>
    /// Where a room's finish hatch starts in plan (report #183): its own <see cref="HatchOrigins"/> origin, [x, y] metres in the
    /// model's plan directions from the lowest left corner of its outline's bounds (the corner <c>element.hatchOriginPoint</c>
    /// measures from, so its grip stands there), so it moves with the room; null without one: the model's origin, as before.
    /// </summary>
    public static Vec2? FinishHatchOrigin(Entity room, Outline o) =>
        HatchOrigins.Of(room) is { } own && o.Outer.Count > 0 ? BoundsMin(o.Outer) + own : null;

    /// <summary>
    /// The origin ([x, y] from the outline's bounds, as <see cref="FinishHatchOrigin"/> reads it) that puts a room's hatch on
    /// its lowest left corner as a view turned by <paramref name="turn"/> (radians, <see cref="Views.Turn"/>) shows it: the
    /// outline's corner nearest the lowest left of its bounds on screen.
    /// </summary>
    public static Vec2 CornerOrigin(Outline o, double turn)
    {
        var shown = o.Outer.Select(p => Turning.Turn(p, turn)).ToList();
        var low = BoundsMin(shown);
        var best = Enumerable.Range(0, shown.Count).MinBy(i => ((shown[i] - low).Length, shown[i].Y, shown[i].X));
        return o.Outer[best] - BoundsMin(o.Outer);
    }

    /// <summary>The layer the finishes' plan hatches draw on (DXF, the PDF's groups).</summary>
    public const string FinishLayer = "FINISH-HATCH";

    static ViewMark Stamp(ViewContext c, Entity room, Outline o, TagType type, TextStyle style, Vec2 at)
    {
        var values = Values(room, o, c.Model, c.Book.Units, c.Book.AreaRounding, type, c.Book);
        // A stamp drawn by a symbol of the user's (decision 552): the symbol at the stamp's point, its texts the room's fields.
        // A plan that adjusts its annotations (forum topic 641) lays the symbol level on its screen too.
        var level = c.LabelAxis * Math.PI / 180;
        if (type.Symbol is { } symbolId && TagSymbols.Lay(c, symbolId, at, level, room, values) is { } laid)
        {
            var drawn = new ViewMark(room.Id);
            TagSymbols.Into(c, drawn, laid, at, level, StampLayer, o.Lost ? "#c0392b" : style.Color ?? "#000000");
            drawn.Snaps.Add(at);
            return drawn;
        }
        var lines = StampLines(type, c.Scale, c.Model, room, values, c.Book.Units);
        var h = style.Height * c.Mm;
        var step = h * type.LineSpacingOrDefault;
        var color = o.Lost ? "#c0392b" : style.Color ?? "#000000";
        var mark = new ViewMark(room.Id);
        Vec2 Row(double x, double y) => c.LabelAxis == 0 ? new Vec2(x, y)
            : at + Turning.Turn(new Vec2(x, y) - at, c.LabelAxis * Math.PI / 180);
        var top = at.Y + step * (lines.Count - 1) / 2;
        var width = 0.0;
        for (var i = 0; i < lines.Count; i++)
        {
            var y = top - step * i;
            var (text, layer) = lines[i];
            mark.Text(new PenText(Row(at.X, y), text, style.Height, c.LabelAxis, "middle", "middle", style.Bold || i == 0, style.Font, style.Italic) { Layer = layer }, color);
            var w = text.Length * h * 0.6;
            width = Math.Max(width, w);
            mark.Line(Row(at.X - w / 2, y), Row(at.X + w / 2, y), "PICK", 0);
        }
        // What a click takes: the box round the text.
        var (x0, x1, y0, y1) = (at.X - width / 2 - h * 0.3, at.X + width / 2 + h * 0.3, top - step * (lines.Count - 1) - h * 0.7, top + h * 0.7);
        mark.Polyline([Row(x0, y0), Row(x1, y0), Row(x1, y1), Row(x0, y1)], true, "PICK", 0);
        mark.Snaps.Add(at);
        // Levelled in a plan that adjusts its annotations: a label the plan may nudge clear of others (decision 4830), unless the
        // user placed the stamp (its stampAt).
        if (c.LabelAxis != 0)
            mark.Label = new LabelSpot([Row(x0, y0), Row(x1, y0), Row(x1, y1), Row(x0, y1)], StampAt(room) != null, by => Stamp(c, room, o, type, style, at + by));
        return mark;
    }

    /// <summary>The bounds of a box turned by <paramref name="degrees"/> about <paramref name="at"/>: a stamp levelled on a turned plan's screen (forum topic 641).</summary>
    public static (Vec2 Min, Vec2 Max) TurnedBox(Vec2 min, Vec2 max, Vec2 at, double degrees)
    {
        var corners = new[] { min, new Vec2(max.X, min.Y), max, new Vec2(min.X, max.Y) }.Select(p => at + Turning.Turn(p - at, degrees * Math.PI / 180)).ToList();
        return (new Vec2(corners.Min(p => p.X), corners.Min(p => p.Y)), new Vec2(corners.Max(p => p.X), corners.Max(p => p.Y)));
    }

    /// <summary>
    /// The boxes the rooms' stamps take in a plan (in model units), as <see cref="Marks"/> draws them: what other marks keep clear
    /// of (a floor's slope arrows). A stamp drawn by a symbol: a box of its lines' size round its point.
    /// </summary>
    public static List<(Vec2 Min, Vec2 Max)> StampBoxes(ViewContext c)
    {
        var o = new List<(Vec2, Vec2)>();
        if (c.Kind != "plan" || HiddenInAreaPlan(c.View)) return o;
        var m = c.Model;
        var storeyId = c.View.Str("storeyId");
        var hidden = (c.View.Attrs["hiddenElements"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var graphics = VisibilityGraphics.Of(m, c.View);
        var type = Standards.TagTypeOf(c.Book, null, Class) is { Shape: "room" } t ? t : Standards.DefaultRoomTag;
        var crop = ViewCrops.ActiveOf(m, c.View, c.Scale);
        foreach (var room in m.OfClass(Class))
        {
            if (hidden.Contains(room.Id) || graphics.Hides(room) || Spatial.StoreyOf(m, room.Id)?.Id != storeyId) continue;
            if (DesignOptions.Any(m) && DesignOptions.HiddenIn(m, c.View, room)) continue;
            if (Of(room, m, c.Geometry) is not { } outline) continue;
            if (StampPointIn(room, outline, crop) is not { } at) continue;
            var own = TagRules.RuleType(m, c.Book, room) is { Shape: "room" } ruled ? ruled : type;
            var style = Standards.TextOf(c.Book, own.TextStyle);
            var lines = StampLines(own, c.Scale, m, room, Values(room, outline, m, c.Book.Units, c.Book.AreaRounding, own, c.Book), c.Book.Units);
            var h = style.Height * c.Mm;
            var step = h * own.LineSpacingOrDefault;
            var width = lines.Count == 0 ? 4 * h : lines.Max(l => l.Text.Length * h * 0.6);
            var top = at.Y + step * (Math.Max(lines.Count, 1) - 1) / 2;
            var (min, max) = (new Vec2(at.X - width / 2 - h * 0.3, top - step * (Math.Max(lines.Count, 1) - 1) - h * 0.7), new Vec2(at.X + width / 2 + h * 0.3, top + h * 0.7));
            o.Add(c.LabelAxis == 0 ? (min, max) : TurnedBox(min, max, at, c.LabelAxis));
        }
        return o;
    }
}

/// <summary>
/// The room schedule: every room with its storey, number, name, function, department, net area, perimeter, height and
/// volume (the area, perimeter and volume to its finishes), and the total area. A project that rounds its areas (decision 471) shows each room's to its step and totals what
/// the rows show (SFS 5139 rounds each room), so the column adds up; the volume stays the exact area times the height.
/// </summary>
public sealed class RoomSchedule : IScheduleSource
{
    public string Kind => "rooms";
    public string Label => "Room schedule";

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var storeys = Spatial.Storeys(m).Select((s, i) => (s.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        double total = 0;
        string N(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        var book = DraftingResources.Book(m);
        var step = book.AreaRounding;
        // Areas and volumes in the project's units (in-app report #229, decision 1131): m² and m³, or ft² and ft³ (yd³) in an imperial project.
        var (areaUnit, volumeUnit) = (ProjectQuantities.AreaUnit(book), ProjectQuantities.VolumeUnit(book));
        string A(double v) => AreaRounding.Text(v, step, areaUnit, withUnit: false);
        string V(double v) => volumeUnit == "m3" ? N(v) : ProjectQuantities.VolumeText(v, volumeUnit, withUnit: false);
        var units = book.Units;
        var rooms = m.OfClass(Rooms.Class).ToList();
        // The rooms' own parameters, a column each after the measures, formulas worked out as their stamps write them (decision 550).
        var own = rooms.SelectMany(r => r.Attrs["params"] is JsonArray l ? l.OfType<JsonObject>() : [])
            .Where(p => Params.SetOf(p) == null).Select(p => ((string?)p["name"])?.Trim()).OfType<string>().Where(n => n.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var r in rooms
                     .Select(r => (Room: r, Storey: Spatial.StoreyOf(m, r.Id)))
                     .OrderBy(x => x.Storey == null ? int.MaxValue : storeys.GetValueOrDefault(x.Storey.Id))
                     .ThenBy(x => x.Room.Str("number") ?? "", StringComparer.OrdinalIgnoreCase))
        {
            var h = Rooms.HeightOf(r.Room, m);
            string[] named = [r.Storey?.Name ?? "", r.Room.Str("number") ?? "", r.Room.Name, r.Room.Str("function") ?? "", r.Room.Str("department") ?? ""];
            string[] parameters = [.. own.Select(n => TagText.Value(m, r.Room, n, null, units))];
            // A room without an outline yet (a space imported without a shape) is listed, unmeasured.
            keys.Add(r.Room.Id);
            if (Rooms.Of(r.Room, m, q.Geometry) is not { } o) { rows.Add([.. named, "", "", N(h), "", .. parameters]); continue; }
            var x = Rooms.MeasuresOf(r.Room, o, m);
            total += AreaRounding.Shown(x.NetArea, step, areaUnit);
            rows.Add([.. named, A(x.NetArea), N(x.Perimeter), N(h), V(x.NetVolume), .. parameters]);
        }
        if (rows.Count > 0) { rows.Add(["Total", "", "", "", "", A(total), "", "", "", .. own.Select(_ => "")]); keys.Add(null); }
        return new ScheduleGrid(Label, ["Storey", "Number", "Name", "Function", "Department", $"Area ({ProjectQuantities.Mark(areaUnit)})", "Perimeter (m)", "Height (m)", $"Volume ({ProjectQuantities.Mark(volumeUnit)})", .. own], rows, keys);
    }

    /// <summary>A value typed in the schedule goes into the room: its number, name, function, department or height.</summary>
    public bool Write(ICommandContext ctx, string key, string column, string? text)
    {
        if (!Rooms.Written.TryGetValue(column, out var field) || ctx.Model.Get(key) is not { Class: Rooms.Class } room) return false;
        Rooms.Set(ctx, room, field, text);
        return true;
    }
}

/// <summary>A room's function changed in its properties: no one having named it, it takes the function's name.</summary>
sealed class RoomUpdate : IElementUpdate
{
    public void Updated(ICommandContext ctx, Entity before, Entity after)
    {
        if (after.Class == Rooms.Class) Rooms.Renamed(ctx, before, after);
    }
}

/// <summary>Rooms kept as "Room" although they have a function (before rooms took their function's name): named after it.</summary>
public sealed class RoomNameUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations) =>
        (entities.Select(e => e.Class == Rooms.Class && e.Name == "Room" && !string.IsNullOrWhiteSpace(e.Str("function")) ? e.With(name: Rooms.DefaultName(e.Str("function"))) : e).ToList(), relations);
}
