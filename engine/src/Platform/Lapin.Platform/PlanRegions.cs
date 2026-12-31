using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A plan region (forum topics 414 and 253, decision 1661, docs/plan-plan-regions.md): a part of a plan drawn with a view range
/// of its own, for split levels, mezzanines and storeys on a sloped site. It is a view-owned annotation (<c>IfcAnnotation</c>,
/// predefined <see cref="Predefined"/>, on its plan by <c>viewId</c>), view data never written to IFC as a building element: a
/// closed outline in the plan's coordinates (<c>contour</c>, its edges' arcs beside it under <c>arcs</c>, as a floor's: laid in
/// chords by the one rule for curves), its own <c>cutHeight</c> and <c>viewRange</c> (the plan's records), and a name.
/// <para>
/// The plan is drawn as before with the regions' outlines cut out of it, each region drawn with its own range and cut to its
/// outline, and the pieces merged into the one drawing (<see cref="Views.Generate"/>): an element across the outline drawn on
/// each side by that side's range, as Revit's; the outline draws no line on the model. Its outline is a mark of the Plan regions
/// annotation category, on the screen, printed only when the plan says so (<see cref="PrintKey"/>). Regions of one plan never
/// overlap (refused when drawn or edited). Plans only: floor plans and reflected ceiling plans, never a site plan.
/// </para>
/// </summary>
public static class PlanRegions
{
    public const string Predefined = "PLANREGION";
    /// <summary>Their annotation category in Visibility / Graphics.</summary>
    public const string Category = "planRegions";
    /// <summary>The layer their outlines draw on.</summary>
    public const string Layer = "PLANREGION";
    public const string Color = "#2a7ab4";
    /// <summary>A plan's tick: its regions' outlines printed (on sheets, PDF and DXF); off by default.</summary>
    public const string PrintKey = "printPlanRegions";
    /// <summary>The overlap a region may have with another before it is refused (m²): touching sides are no overlap.</summary>
    const double OverlapArea = 1e-6;

    public static bool Is(Entity e) => e.Class == IfcClass.Annotation && e.PredefinedType == Predefined;

    /// <summary>The regions of a plan, in the order they were drawn.</summary>
    public static List<Entity> Of(IModelView m, string viewId) => [.. m.OfClass(IfcClass.Annotation).Where(e => e.PredefinedType == Predefined && e.Str("viewId") == viewId)];

    /// <summary>A region's outline as drawn: its corners, each arc laid in chords by the one rule.</summary>
    public static Vec2[] Loop(Entity region) => [.. ArcOutline.BuiltOf(region)];

    /// <summary>A region's other storey (forum topic 635, decision 4731): the storey it shows inside its outline, or null for its plan's own.</summary>
    public const string StoreyKey = "showsStorey";
    /// <summary>How a region draws the other storey it shows: <see cref="Halftone"/> (the default) or <see cref="OwnGraphics"/>.</summary>
    public const string GraphicsKey = "showsGraphics";
    /// <summary>A region's view style (a view template) for the storey it shows: null for the plan's (or the other storey's plan's).</summary>
    public const string StyleKey = "showsStyle";
    public const string Halftone = "halftone", OwnGraphics = "own";

    /// <summary>The storey a region shows other than its plan's (decision 4731), when it still exists.</summary>
    public static Entity? OtherStorey(IModelView m, Entity view, Entity region) =>
        region.Str(StoreyKey) is { } sid && sid != view.Str("storeyId") && m.Get(sid) is { Class: IfcClass.BuildingStorey } s ? s : null;

    /// <summary>Whether a region showing another storey draws it halftone (the default) rather than in its own plan's graphics.</summary>
    public static bool HalftoneOf(Entity region) => region.Str(GraphicsKey) != OwnGraphics;

    /// <summary>
    /// The plan as the region sees it: the plan itself with the region's cut height and range in place of its own (the same id,
    /// so everything the plan says of itself, its style, its graphics, its storeys shown, holds in the region).
    /// <para>
    /// A region showing another storey (forum topic 635, decision 4731) is that storey's plan inside its outline, cut at that
    /// storey's own plan's cut and range (its floor plan view's, else the default 1.20 m), worked out on every ask: halftone,
    /// it keeps the host plan's graphics and style (greyed when drawn, <see cref="HalftoneOf"/>); with its own graphics, it takes
    /// the other storey's plan's settings (its style, Visibility / Graphics, storeys shown). A view style named on the region
    /// (<see cref="StyleKey"/>, a view template) draws it in that style either way. Still the host plan's id, its look (up or down).
    /// </para>
    /// </summary>
    public static Entity AsView(IModelView m, Entity view, Entity region)
    {
        if (OtherStorey(m, view, region) is { } other)
        {
            var own = StoreyPlans.Of(m, other.Id) ?? Views.Find(m, "plan:" + other.Id)!;
            var attrs = HalftoneOf(region) ? view.CloneAttrs() : own.CloneAttrs();
            attrs["kind"] = "plan";
            attrs["storeyId"] = other.Id;
            attrs["cutHeight"] = own.NumOrNull("cutHeight") ?? Views.DefaultCut;
            if (own.Attrs["viewRange"] is JsonObject or) attrs["viewRange"] = or.DeepClone(); else attrs.Remove("viewRange");
            // Halftone, the host's storeys shown are the host's own business: the region draws the other storey alone.
            if (HalftoneOf(region)) attrs.Remove("storeys");
            if (view.Attrs["look"] is JsonNode look) attrs["look"] = look.DeepClone(); else attrs.Remove("look");
            attrs.Remove("site");
            if (region.Str(StyleKey) is { } style) { attrs["viewStyle"] = style; attrs.Remove("styleOverrides"); }
            return view.With(attrs: attrs);
        }
        var a = view.CloneAttrs();
        if (region.NumOrNull("cutHeight") is { } cut) a["cutHeight"] = cut;
        if (region.Attrs["viewRange"] is JsonObject range) a["viewRange"] = range.DeepClone();
        else a.Remove("viewRange");
        if (region.Str(StyleKey) is { } st) { a["viewStyle"] = st; a.Remove("styleOverrides"); }
        return view.With(attrs: a);
    }

    /// <summary>A region's range as elevations, worked out against its plan's level and the project's levels.</summary>
    public static ResolvedRange Range(IModelView m, Entity view, Entity region) => Views.Range(m, AsView(m, view, region));

    /// <summary>A region's range as kept, its resolved elevations and its problems, as <c>view.range</c> gives a plan's.</summary>
    public static JsonObject Describe(IModelView m, Entity view, Entity region)
    {
        var rv = AsView(m, view, region);
        var cut = rv.NumOrNull("cutHeight") ?? Views.DefaultCut;
        var range = ViewRange.From(rv.Attrs["viewRange"]) ?? ViewRanges.Default(cut);
        var resolved = Views.Range(m, rv);
        return new JsonObject
        {
            ["id"] = region.Id, ["name"] = region.Name, ["viewId"] = view.Id,
            ["cutHeight"] = cut, ["range"] = range.ToJson(), ["custom"] = region.Attrs["viewRange"] != null,
            ["resolved"] = new JsonObject { ["cut"] = resolved.Cut, ["top"] = resolved.Top, ["bottom"] = range.Bottom.Level == "unlimited" ? null : resolved.Bottom, ["depth"] = resolved.Depth },
            ["problems"] = Problems(m, view, region),
            ["area"] = Math.Round(ArcOutline.AreaOf(region), 6),
            // The other storey it shows (decision 4731): its cut and range are then that storey's plan's, not the region's own.
            ["showsStorey"] = OtherStorey(m, view, region)?.Id,
            ["showsGraphics"] = HalftoneOf(region) ? Halftone : OwnGraphics,
            ["showsStyle"] = region.Str(StyleKey),
        };
    }

    static JsonArray Problems(IModelView m, Entity view, Entity region) =>
        new([.. ViewRanges.Problems(Range(m, view, region)).Select(p => (JsonNode)p)]);

    // ---------------------------------------------------------------------------------------------------------------------
    // Clipping a drawing to the regions (the crop's routines, by any outline, inside or outside).

    /// <summary>A loop's box.</summary>
    public static (Vec2 Min, Vec2 Max) Box(IEnumerable<Vec2> pts)
    {
        var (x0, y0, x1, y1) = (double.MaxValue, double.MaxValue, double.MinValue, double.MinValue);
        foreach (var p in pts) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }
        return (new Vec2(x0, y0), new Vec2(x1, y1));
    }

    public static bool Overlaps((Vec2 Min, Vec2 Max) a, (Vec2 Min, Vec2 Max) b, double tol = 1e-9) =>
        a.Min.X <= b.Max.X + tol && b.Min.X <= a.Max.X + tol && a.Min.Y <= b.Max.Y + tol && b.Min.Y <= a.Max.Y + tol;

    /// <summary>
    /// What of a drawing lies inside the loops (<paramref name="inside"/>) or outside all of them: its cut areas and fills cut at
    /// their outlines, its lines split there, its texts kept by their point. The loops never overlap (a plan's regions).
    /// </summary>
    public static ViewDrawing Clip(ViewDrawing d, IReadOnlyList<Vec2[]> loops, bool inside)
    {
        var boxes = loops.Select(l => Box(l)).ToList();
        var all = Box(boxes.SelectMany(b => new[] { b.Min, b.Max }));
        bool Near((Vec2 Min, Vec2 Max) b) => Overlaps(b, all) && boxes.Any(x => Overlaps(b, x));
        var cuts = new List<DPolygon>(d.Cuts.Count);
        foreach (var c in d.Cuts)
            if (Areas(c.Loops, loops, inside, Near) is { Count: > 0 } kept) cuts.Add(ReferenceEquals(kept, c.Loops) ? c : c with { Loops = kept });
        var fills = d.Fills == null ? null : new List<DFill>();
        foreach (var f in d.Fills ?? [])
            if (Areas(f.Loops, loops, inside, Near) is { Count: > 0 } kept) fills!.Add(ReferenceEquals(kept, f.Loops) ? f : f with { Loops = kept });
        return new ViewDrawing(cuts, Lines(d.Lines, loops, inside, Near), fills,
            d.Texts?.Where(t => Polygon2.Inside(loops, t.At) == inside).ToList(),
            d.Outlines == null ? null : Lines(d.Outlines, loops, inside, Near));
    }

    /// <summary>Even-odd loops cut to inside (or outside) the outlines; the same list when nothing of them is near an outline.</summary>
    static IReadOnlyList<Vec2[]> Areas(IReadOnlyList<Vec2[]> areas, IReadOnlyList<Vec2[]> loops, bool inside, Func<(Vec2, Vec2), bool> near)
    {
        if (areas.Count == 0) return areas;
        if (!near(Box(areas.SelectMany(l => l)))) return inside ? [] : areas;
        var segs = new List<RegionBooleans.Seg>();
        foreach (var l in areas) for (var i = 0; i < l.Length; i++) segs.Add(new(l[i], l[(i + 1) % l.Length], 0, 0));
        foreach (var l in loops) for (var i = 0; i < l.Length; i++) segs.Add(new(l[i], l[(i + 1) % l.Length], 0, 1));
        var o = new List<Vec2[]>();
        foreach (var r in RegionBooleans.Apply(segs, 2, inside ? RegionBooleans.Op.Intersect : RegionBooleans.Op.Subtract))
        {
            o.Add([.. r.Outer.Pts]);
            foreach (var h in r.Holes) o.Add([.. h.Pts]);
        }
        return o;
    }

    static List<DLine> Lines(List<DLine> lines, IReadOnlyList<Vec2[]> loops, bool inside, Func<(Vec2, Vec2), bool> near)
    {
        var o = new List<DLine>(lines.Count);
        var spans = new List<(double, double)>();
        foreach (var l in lines)
        {
            if (!near(Box([l.A, l.B]))) { if (!inside) o.Add(l); continue; }
            spans.Clear();
            Polygon2.InsideIntervals(loops, l.A, l.B, 0, 1, spans);
            var keep = inside ? spans : Polygon2.Outside(spans);
            if (keep.Count == 1 && keep[0].Item1 <= 1e-12 && keep[0].Item2 >= 1 - 1e-12) { o.Add(l); continue; }
            var d = l.B - l.A;
            foreach (var (t0, t1) in keep)
                if ((t1 - t0) * d.Length > 1e-9) o.Add(l with { A = l.A + d * t0, B = l.A + d * t1 });
        }
        return o;
    }

    /// <summary>
    /// The plan as it is seen at a point (R3, decision 4123): the region's view (<see cref="AsView"/>) when the point lies in one
    /// of the plan's regions, else the plan itself. What asks a plan "what is at the cut" there (a spot level, a slope tag, a
    /// stair's break line) asks it of the plan as seen there.
    /// </summary>
    public static Entity At(IModelView m, Entity view, Vec2 p)
    {
        if (view.Str("kind") != "plan" || SitePlans.Of(view) != null) return view;
        foreach (var r in Of(m, view.Id))
        {
            var loop = Loop(r);
            if (loop.Length >= 3 && Polygon2.Inside([loop], p)) return AsView(m, view, r);
        }
        return view;
    }

    /// <summary>
    /// Areas cut to inside (or outside) the loops, as rings (each piece's outer ring first, then its holes): a furniture mask kept
    /// on the side of the outline whose range drew it.
    /// </summary>
    public static List<Vec2[][]> ClipAreas(Vec2[] area, IReadOnlyList<Vec2[]> loops, bool inside)
    {
        var segs = new List<RegionBooleans.Seg>();
        for (var i = 0; i < area.Length; i++) segs.Add(new(area[i], area[(i + 1) % area.Length], 0, 0));
        foreach (var l in loops) for (var i = 0; i < l.Length; i++) segs.Add(new(l[i], l[(i + 1) % l.Length], 0, 1));
        return [.. RegionBooleans.Apply(segs, 2, inside ? RegionBooleans.Op.Intersect : RegionBooleans.Op.Subtract)
            .Select(r => (Vec2[][])[[.. r.Outer.Pts], .. r.Holes.Select(h => h.Pts.ToArray())])];
    }

    /// <summary>
    /// A pen cut in place to inside (or outside) the loops (decision 4124): its lines split at them, its filled loops (even-odd, as
    /// the screen and the PDF fill them) cut at them, its texts kept by their point. What only DXF reads of it (a native hatch, a
    /// curve, a path) is dropped once anything is cut, so a DXF writes the lines that are left.
    /// </summary>
    public static void Clip(Pen pen, IReadOnlyList<Vec2[]> loops, bool inside)
    {
        if (loops.Count == 0) return;
        var boxes = loops.Select(l => Box(l)).ToList();
        bool Near((Vec2, Vec2) b) => boxes.Any(x => Overlaps(b, x));
        var changed = false;
        if (pen.Segments.Count > 0)
        {
            var kept = new List<(Vec2 A, Vec2 B)>(pen.Segments.Count);
            var spans = new List<(double, double)>();
            foreach (var (a, b) in pen.Segments)
            {
                if (!Near(Box([a, b]))) { if (!inside) kept.Add((a, b)); else changed = true; continue; }
                spans.Clear();
                Polygon2.InsideIntervals(loops, a, b, 0, 1, spans);
                var keep = inside ? spans : Polygon2.Outside(spans);
                if (keep.Count == 1 && keep[0].Item1 <= 1e-12 && keep[0].Item2 >= 1 - 1e-12) { kept.Add((a, b)); continue; }
                changed = true;
                var d = b - a;
                foreach (var (t0, t1) in keep)
                    if ((t1 - t0) * d.Length > 1e-9) kept.Add((a + d * t0, a + d * t1));
            }
            if (changed) { pen.Segments.Clear(); pen.Segments.AddRange(kept); }
        }
        if (pen.Loops.Count > 0)
        {
            // Loop by loop, against the outlines near it only: cutting distributes over the even-odd fill ((A xor B) − R =
            // (A − R) xor (B − R)), so a pen of thousands of loops (a plan's shadows) is cut where the outlines are, not all at once.
            var kept = new List<IReadOnlyList<Vec2>>(pen.Loops.Count);
            var near = new List<Vec2[]>();
            foreach (var l in pen.Loops)
            {
                if (l.Count < 3) continue;
                var box = Box(l);
                near.Clear();
                for (var i = 0; i < loops.Count; i++) if (Overlaps(box, boxes[i])) near.Add(loops[i]);
                if (near.Count == 0) { if (inside) changed = true; else kept.Add(l); continue; }
                Vec2[] arr = l as Vec2[] ?? [.. l];
                var cut = Areas([arr], near, inside, _ => true);
                if (cut.Count == 1 && ReferenceEquals(cut[0], arr)) { kept.Add(l); continue; }
                changed = true;
                kept.AddRange(cut);
            }
            if (changed) { pen.Loops.Clear(); pen.Loops.AddRange(kept); }
        }
        if (pen.Texts.Count > 0)
        {
            var texts = pen.Texts.Where(t => Polygon2.Inside(loops, t.At) == inside).ToList();
            if (texts.Count != pen.Texts.Count) { changed = true; pen.Texts.Clear(); pen.Texts.AddRange(texts); }
        }
        if (changed) { pen.Hatches.Clear(); pen.Curves.Clear(); pen.Paths.Clear(); }
    }

    /// <summary>The plan's piece and its regions' as one drawing.</summary>
    public static ViewDrawing Join(IReadOnlyList<ViewDrawing> pieces)
    {
        var fills = pieces.Any(p => p.Fills != null) ? pieces.SelectMany(p => p.Fills ?? []).ToList() : null;
        var texts = pieces.Any(p => p.Texts != null) ? pieces.SelectMany(p => p.Texts ?? []).ToList() : null;
        var outlines = pieces.Any(p => p.Outlines != null) ? pieces.SelectMany(p => p.Outlines ?? []).ToList() : null;
        return new ViewDrawing([.. pieces.SelectMany(p => p.Cuts)], [.. pieces.SelectMany(p => p.Lines)], fills is { Count: > 0 } ? fills : null, texts is { Count: > 0 } ? texts : null, outlines is { Count: > 0 } ? outlines : null);
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // The outline's mark.

    /// <summary>
    /// Whether a plan prints its regions' outlines: its own tick (its style overrides, or the plan's own attribute an R1 plan
    /// kept), else its view style's, as a view template's (decision 4125).
    /// </summary>
    public static bool Printed(IModelView m, Entity view) =>
        view.Attrs["styleOverrides"]?[PrintKey] is not JsonValue && view.Attrs[PrintKey] is JsonValue pv && pv.TryGetValue<bool>(out var own)
            ? own : ViewStyles.Of(m, view).PrintPlanRegions;

    /// <summary>The plan's regions' outlines: dashed, picked as the region; on paper only when the plan prints them.</summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan") yield break;
        var printed = Printed(c.Model, c.View);
        if (c.Print && !printed) yield break;
        var k = c.Scale / 100;
        var text = Standards.ResolveText(c.Book, []);
        foreach (var region in Of(c.Model, c.View.Id))
        {
            var loop = Loop(region);
            if (loop.Length < 3) continue;
            var mk = new ViewMark(region.Id) { Data = new JsonObject { ["planRegion"] = true } };
            mk.Polyline(loop, true, Layer, c.Print ? 0.18 : 0.35, c.Print ? "#000000" : Color, LineStyles.DashOf("dashed"));
            if (!c.Print)
            {
                var (min, max) = Box(loop);
                mk.Text(new PenText(new Vec2(min.X, max.Y + 0.2 * k), region.Name, text.Height * 0.8, Anchor: "start", Font: text.Font), Color);
            }
            mk.Snaps.AddRange(ArcOutline.CornersOf(region));
            yield return mk;
        }
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Tools kept to a region's outline (forum topic 635, decisions 4735, 4780–4783; docs/plan-plan-regions.md §6, E2).

    /// <summary>The argument that keeps Room, Room dimensions, Exterior dimensions and Tag by category to a region: its id.</summary>
    public const string ScopeArg = "region";
    /// <summary>On a generated dimension string: the region its run was kept to, so a live run made again keeps to it too.</summary>
    public const string ScopeKey = "inRegion";

    /// <summary>
    /// A plan region a bounded tool keeps to: the region, its plan, its outline, the plan as the region sees it
    /// (<see cref="AsView"/>: its cut and range, or the other storey it shows) and the storey that is.
    /// </summary>
    public sealed record Scope(Entity Region, Entity Plan, Vec2[] Loop, Entity Seen)
    {
        /// <summary>The storey the region shows: another one (decision 4731), else its plan's own.</summary>
        public string? StoreyId => Seen.Str("storeyId");
        /// <summary>Whether the region shows a storey other than its plan's.</summary>
        public bool OtherStorey => StoreyId != Plan.Str("storeyId");
        /// <summary>Whether a point lies inside the outline.</summary>
        public bool Holds(Vec2 p) => Polygon2.Inside([Loop], p);

        /// <summary>
        /// Whether an area (an outline and its holes) lies inside the outline: what of it is outside no more than a hair (1 % of
        /// it and 50 cm² at most), so a room drawn to the region's own edge, or a region taken from the room, keeps it.
        /// </summary>
        public bool HoldsArea(IReadOnlyList<Vec2> outer)
        {
            if (outer.Count < 3) return false;
            var area = Math.Abs(Polygon2.SignedArea(outer));
            var outside = ClipAreas([.. outer], [Loop], inside: false).Sum(r => Math.Abs(Polygon2.SignedArea(r[0])) - r.Skip(1).Sum(h => Math.Abs(Polygon2.SignedArea(h))));
            return outside <= Math.Min(0.01 * area, 0.005) + 1e-9;
        }

        /// <summary>The parts of a segment inside the outline, as parameters from 0 (at a) to 1 (at b).</summary>
        public List<(double T0, double T1)> Inside(Vec2 a, Vec2 b)
        {
            var spans = new List<(double, double)>();
            Polygon2.InsideIntervals([Loop], a, b, 0, 1, spans);
            return spans;
        }
    }

    /// <summary>
    /// The region a command names (<c>region</c>: a plan region's id), refused when it is not one or not on that plan; null when it
    /// names none. <paramref name="view"/>: the plan the command works on, or null to take the region's own.
    /// </summary>
    public static Scope? ScopeOf(IModelView m, JsonNode? arg, Entity? view = null)
    {
        if ((string?)arg is not { Length: > 0 } id) return null;
        var region = m.Get(id) is { } e && Is(e) ? e : throw new CommandException("That is not a plan region: name one of the plan's regions (region: its id).");
        var plan = Views.Find(m, region.Str("viewId") ?? "") ?? throw new CommandException($"„{region.Name}” has lost its plan.");
        if (view != null && view.Id != plan.Id && !(Views.Find(m, view.Id) is { } same && same.Id == plan.Id))
            throw new CommandException($"„{region.Name}” is a region of another plan ({plan.Name}): work in that plan, or name one of this plan's regions.");
        var loop = Loop(region);
        if (loop.Length < 3) throw new CommandException($"„{region.Name}” has no outline.");
        return new Scope(region, plan, loop, AsView(m, plan, region));
    }

    // ---------------------------------------------------------------------------------------------------------------------
    // Commands.

    static string NextName(IModelView m, string viewId)
    {
        var used = Of(m, viewId).Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var i = 1; ; i++) if (!used.Contains($"Plan region {i}")) return $"Plan region {i}";
    }

    /// <summary>The plan a region goes on: a floor plan or a reflected ceiling plan, not a site plan.</summary>
    static Entity PlanOf(IModelView m, string viewId)
    {
        var view = Views.Find(m, viewId) ?? throw new CommandException("There is no such view.");
        if (view.Str("kind") != "plan") throw new CommandException("A plan region is drawn on a plan (a floor plan or a reflected ceiling plan).");
        if (SitePlans.Of(view) != null) throw new CommandException("A site plan sees the whole model from above: it has no view range for a region to change.");
        return view;
    }

    /// <summary>The outline a command gives: {circle: {centre, radius}} or {outline: [[x, y]…], arcs?}; null when it gives none.</summary>
    static (List<Vec2> Corners, double[]? Rises)? OutlineArg(JsonObject a)
    {
        if (a["circle"] is JsonObject c)
        {
            var (pts, rises) = ArcOutline.Circle(Args.Point(c["centre"] ?? c["center"], "the circle's centre"), Json.Number(c["radius"]) ?? 0);
            return (pts, rises);
        }
        if (a["outline"] is not JsonArray arr) return null;
        var corners = Args.StoredPoints(arr);
        if (corners.Count != arr.Count) throw new CommandException("A plan region's outline is a list of points [x, y].");
        return ArcOutline.Check(corners, ArcOutline.RisesArg(a["arcs"], corners.Count), "A plan region", simple: true);
    }

    /// <summary>A plan region's outline set into its attributes.</summary>
    static void WriteOutline(JsonObject attrs, List<Vec2> corners, double[]? rises)
    {
        attrs["contour"] = new JsonArray([.. corners.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);
        ArcOutline.Write(attrs, rises);
    }

    /// <summary>Refused when the region overlaps another of its plan.</summary>
    static void CheckOverlap(IModelView m, Entity region)
    {
        var loop = Loop(region);
        var box = Box(loop);
        foreach (var other in Of(m, region.Str("viewId") ?? ""))
        {
            if (other.Id == region.Id) continue;
            var ol = Loop(other);
            if (ol.Length < 3 || !Overlaps(box, Box(ol), -1e-9)) continue;
            var segs = new List<RegionBooleans.Seg>();
            for (var i = 0; i < loop.Length; i++) segs.Add(new(loop[i], loop[(i + 1) % loop.Length], 0, 0));
            for (var i = 0; i < ol.Length; i++) segs.Add(new(ol[i], ol[(i + 1) % ol.Length], 0, 1));
            var area = RegionBooleans.Apply(segs, 2, RegionBooleans.Op.Intersect).Sum(r => Math.Abs(Polygon2.SignedArea(r.Outer.Pts)) - r.Holes.Sum(h => Math.Abs(Polygon2.SignedArea(h.Pts))));
            if (area > OverlapArea) throw new CommandException($"Plan regions may not overlap: this one overlaps „{other.Name}”. Two levels of detail in one spot are a callout's job.");
        }
    }

    /// <summary>
    /// A range edge as a command gives it ({level?, offset?}), over the one it had: a relative level, or any storey of the project
    /// as storey:&lt;id&gt; (forum topic 640, decision 4773; a storey deleted later falls back as the plan's range does).
    /// </summary>
    static RangeEdge Edge(IModelView m, JsonNode? n, RangeEdge old) => n is JsonObject o
        ? new RangeEdge((string?)o["level"] is { } l ? Level(m, l) : old.Level, Json.Number(o["offset"]) ?? (o.ContainsKey("level") ? 0 : old.Offset))
        : old;

    static string Level(IModelView m, string l) =>
        !RangeEdge.Valid(l) ? throw new CommandException($"„{l}” is not self, above, below, unlimited or storey:<id>.")
        : new RangeEdge(l, 0).Storey is { } sid && m.Get(sid) is not { Class: IfcClass.BuildingStorey } ? throw new CommandException($"„{sid}” is not a storey of this project.") : l;

    /// <summary>The cut height and range a command sets on a region's attributes: {cutHeight?, top?, bottom?, depth?, viewRange?, reset?}.</summary>
    static void WriteRange(IModelView m, JsonObject attrs, JsonObject a, Entity view)
    {
        if (a.ContainsKey("cutHeight"))
            attrs["cutHeight"] = Json.Number(a["cutHeight"]) is { } cut && double.IsFinite(cut) ? Math.Round(cut, 6) : throw new CommandException("A plan region's cut height is a length.");
        if (a["reset"] is JsonValue rv && rv.TryGetValue<bool>(out var reset) && reset) { attrs.Remove("viewRange"); return; }
        if (a["viewRange"] is JsonObject given)
        {
            attrs["viewRange"] = (ViewRange.From(given) ?? throw new CommandException("A view range is {top, bottom, depth}, each {level: self|above|below|unlimited, offset}.")).ToJson();
            return;
        }
        if (!a.ContainsKey("top") && !a.ContainsKey("bottom") && !a.ContainsKey("depth")) return;
        var current = ViewRange.From(attrs["viewRange"]) ?? ViewRange.From(view.Attrs["viewRange"]) ?? ViewRanges.Default(Json.Number(attrs["cutHeight"]) ?? Views.DefaultCut);
        attrs["viewRange"] = new ViewRange(Edge(m, a["top"], current.Top), Edge(m, a["bottom"], current.Bottom), Edge(m, a["depth"], current.Depth)).ToJson();
    }

    /// <summary>
    /// The other storey a command sets on a region's attributes: {showsStorey?: id|null, showsGraphics?: halftone|own,
    /// showsStyle?: view style id|null} (decision 4731). Its plan's own storey, or null, shows the plan's own storey again.
    /// </summary>
    static void WriteStorey(IModelView m, JsonObject attrs, JsonObject a, Entity view)
    {
        if (a.ContainsKey(StoreyKey))
        {
            var sid = (string?)a[StoreyKey];
            if (sid == null || sid.Length == 0 || sid == view.Str("storeyId")) attrs.Remove(StoreyKey);
            else if (m.Get(sid) is { Class: IfcClass.BuildingStorey }) attrs[StoreyKey] = sid;
            else throw new CommandException("A plan region shows a storey of the project.");
        }
        if (a.ContainsKey(GraphicsKey))
        {
            var g = (string?)a[GraphicsKey];
            if (g is null or Halftone) attrs.Remove(GraphicsKey);
            else if (g == OwnGraphics) attrs[GraphicsKey] = OwnGraphics;
            else throw new CommandException($"„{g}” is not halftone or own.");
        }
        if (a.ContainsKey(StyleKey))
        {
            var st = (string?)a[StyleKey];
            if (st is null or "") attrs.Remove(StyleKey);
            else if (ViewStyles.All(m).Any(x => x.Id == st)) attrs[StyleKey] = st;
            else throw new CommandException("There is no such view style.");
        }
    }

    /// <summary>
    /// A plan region on a plan from its outline ({circle} or {outline, arcs?}): its cut height and range the plan's unless given;
    /// a name of its own unless given. Refused on another kind of view, a site plan, and over another region.
    /// </summary>
    public static Entity Add(ICommandContext ctx, string viewId, (List<Vec2> Corners, double[]? Rises) outline, JsonObject a)
    {
        var view = PlanOf(ctx.Model, viewId);
        var attrs = new JsonObject { ["viewId"] = view.Id, ["cutHeight"] = view.NumOrNull("cutHeight") ?? Views.DefaultCut };
        if (view.Attrs["viewRange"] is JsonObject vr) attrs["viewRange"] = vr.DeepClone();
        WriteOutline(attrs, outline.Corners, outline.Rises);
        WriteRange(ctx.Model, attrs, a, view);
        WriteStorey(ctx.Model, attrs, a, view);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : NextName(ctx.Model, view.Id);
        var e = new Entity(ctx.NewId(), IfcClass.Annotation, name, attrs, Predefined);
        CheckOverlap(ctx.Model, e);
        ctx.Add(e);
        return e;
    }

    public static void Register(IModuleRegistry r)
    {
        // A plan region: {viewId, outline: [[x, y]…], arcs?, or circle: {centre, radius}; cutHeight?, viewRange? or top?/bottom?/depth?, name?,
        // showsStorey?, showsGraphics?, showsStyle?}.
        r.Command("view.addPlanRegion", "Plan region", (ctx, a) =>
        {
            var outline = OutlineArg(a) ?? throw new CommandException("A plan region needs its outline: {outline: [[x, y]…]} or {circle: {centre, radius}}.");
            var e = Add(ctx, (string?)a["viewId"] ?? "", outline, a);
            var view = PlanOf(ctx.Model, e.Str("viewId")!);
            return new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["problems"] = Problems(ctx.Model, view, e) };
        });

        // Its outline, its range, its name or the storey it shows: {id, outline?/arcs?/circle?, move?: [dx, dy], cutHeight?, top?, bottom?,
        // depth?, viewRange?, reset?, name?, showsStorey?: id|null, showsGraphics?: halftone|own, showsStyle?: id|null}.
        r.Command("view.updatePlanRegion", "Plan region", (ctx, a) =>
        {
            var e = ctx.Model.Get((string?)a["id"] ?? "") is { } x && Is(x) ? x : throw new CommandException("Not a plan region.");
            var view = PlanOf(ctx.Model, e.Str("viewId") ?? "");
            var attrs = e.CloneAttrs();
            if (OutlineArg(a) is { } outline) WriteOutline(attrs, outline.Corners, outline.Rises);
            else if (Args.TryPoint(a["move"]) is { } by)
                WriteOutline(attrs, [.. ArcOutline.CornersOf(e).Select(p => p + by)], ArcOutline.RisesOf(e));
            WriteRange(ctx.Model, attrs, a, view);
            WriteStorey(ctx.Model, attrs, a, view);
            var name = (string?)a["name"] is { } nm ? (nm.Trim() is { Length: > 0 } t ? t : throw new CommandException("A plan region needs a name.")) : e.Name;
            var next = e.With(name: name, attrs: attrs);
            CheckOverlap(ctx.Model, next);
            ctx.Replace(next);
            return new JsonObject { ["problems"] = Problems(ctx.Model, view, next) };
        });

        // A region's range as kept and as it resolves, with its problems: {id}.
        r.Query("view.planRegion", (q, a) =>
            q.Model.Get((string?)a["id"] ?? "") is { } e && Is(e) && Views.Find(q.Model, e.Str("viewId") ?? "") is { } view ? Describe(q.Model, view, e) : null);

        // A plan's regions: {viewId}.
        // catalogue description: A plan's regions (decision 1661): {viewId} → [region]. Nothing changes.
        r.Query("view.planRegions", (q, a) =>
            Views.Find(q.Model, (string?)a["viewId"] ?? "") is { } view
                ? new JsonArray([.. Of(q.Model, view.Id).Select(e => (JsonNode)Describe(q.Model, view, e))])
                : new JsonArray());
    }
}
