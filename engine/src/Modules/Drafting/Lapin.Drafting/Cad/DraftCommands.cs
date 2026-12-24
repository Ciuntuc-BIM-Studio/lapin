using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing.Hatch;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>The CAD commands: draw, change, move / copy / rotate / mirror / scale, offset, trim, extend, fillet, chamfer, hatch, layers. Each is one undo step.</summary>
public static class DraftCommands
{
    static Vec2 P(JsonNode? n, string what = "point") => n is JsonArray a && a.Count >= 2 && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y
        ? new Vec2(x, y) : throw new CommandException($"The {what} is [x, y].");

    static Entity View(ICommandContext ctx, string? id) =>
        Views.Find(ctx.Model, id ?? "") ?? throw new CommandException("There is no such view.");

    static List<string> Ids(JsonObject a) =>
        a["ids"] is JsonArray arr ? arr.Select(x => (string?)x).OfType<string>().ToList() : (string?)a["id"] is { } one ? [one] : [];

    /// <summary>A revision cloud's scallop (paper mm, 1–100); null for none.</summary>
    static double? Cloud(JsonNode? n) => n switch
    {
        null => null,
        JsonValue v when v.TryGetValue<bool>(out var on) => on ? 8 : null,
        _ when Json.Number(n) is { } arc => arc >= 1 && arc <= 100 ? arc : throw new CommandException("A cloud's scallop is 1 to 100 mm."),
        _ => null,
    };

    static Shape ShapeArg(JsonNode? n) => Shape.From(n) ?? throw new CommandException("A shape is a line {a, b}, a polyline {pts, closed}, a circle {c, r} or an arc {c, r, start, end}.");

    /// <summary>
    /// Add, Subtract, Intersect or Merge drafted shapes (in-app report #234, decision 1194; <see cref="DraftBooleans"/>), fill or none:
    /// {ids (in order: Subtract cuts the first by the others), keep?} → {ids, removed}. The result takes the first shape's layer, pen,
    /// line type, colour and fill (each still its own to change), and stays a polyline to edit (arc sides kept as arcs; a hole joined
    /// by a hidden cut), or the shape untouched when one is. As Vectorworks's: Add and Merge replace the shapes (the first keeps its
    /// entity), Subtract replaces the first and keeps the ones it was cut by, Intersect adds the common part and keeps them all;
    /// <c>keep</c> (true or false) says otherwise. Every shape on one view; one undo step.
    /// </summary>
    static JsonObject Combine(ICommandContext ctx, JsonObject a, RegionBooleans.Op op)
    {
        var ids = Ids(a).Distinct().ToList();
        var least = op == RegionBooleans.Op.Merge ? 1 : 2;
        if (ids.Count < least) throw new CommandException(op == RegionBooleans.Op.Merge ? "Which shapes?" : "Pick two shapes or more.");
        var keepOthers = a["keep"] is JsonValue kv && kv.TryGetValue<bool>(out var kb) ? kb : op is RegionBooleans.Op.Subtract or RegionBooleans.Op.Intersect;
        var entities = new List<Entity>();
        var shapes = new List<Shape>();
        foreach (var id in ids)
        {
            var e = Drafts.Require(ctx.Model, id, editable: !keepOthers || entities.Count == 0 && op != RegionBooleans.Op.Intersect);
            if (e.Attrs["hatch"] != null) throw new CommandException($"„{e.Name}” is a hatch: pick the shapes it fills, or give a shape a fill of its own.");
            var s = Drafts.ShapeOf(e) ?? throw new CommandException($"„{e.Name}” is not a drafted shape.");
            if (!DraftBooleans.Takes(s, op))
                throw new CommandException(op == RegionBooleans.Op.Merge ? $"„{e.Name}” has nothing to merge."
                    : $"„{e.Name}” does not close: Add, Subtract and Intersect take polylines, rectangles, circles, ellipses and splines (Merge takes lines and arcs too).");
            if (entities.Count > 0 && e.Str("viewId") != entities[0].Str("viewId")) throw new CommandException("The shapes are on different views.");
            entities.Add(e);
            shapes.Add(s);
        }
        var pieces = DraftBooleans.Apply(shapes, op);
        if (pieces.Count == 0)
            throw new CommandException(op switch
            {
                RegionBooleans.Op.Intersect => "The shapes have no area in common.",
                RegionBooleans.Op.Subtract => $"Nothing would be left of „{entities[0].Name}”.",
                _ => "The shapes close no area.",
            });
        if (op is RegionBooleans.Op.Union or RegionBooleans.Op.Merge && pieces.Count == shapes.Count && pieces.All(p => p.Untouched != null) && shapes.Count > 1)
            throw new CommandException("The shapes neither overlap nor touch: there is nothing to add.");
        if (op == RegionBooleans.Op.Subtract && pieces is [{ Untouched: 0 }]) throw new CommandException($"„{entities[0].Name}” and the others have no area in common: nothing to subtract.");

        var first = entities[0];
        var view = first.Str("viewId") ?? "";
        var group = Groups.Of(ctx.Model, first.Id);
        JsonObject AttrsFor(DraftBooleans.Piece p)
        {
            var at = first.CloneAttrs();
            at["shape"] = p.Shape.ToJson();
            at.Remove("heights");
            at.Remove(DraftEdges.Key);
            if (p.Shape is Polyline) DraftEdges.Write(at, p.Hidden);
            if (Drafts.InfillLoops(p.Shape) == null) at.Remove(Drafts.InfillKey);
            return at;
        }
        var made = new JsonArray();
        var more = new List<string>();
        var reuse = op != RegionBooleans.Op.Intersect;
        foreach (var p in pieces)
        {
            if (reuse)
            {
                ctx.Replace(first.With(attrs: AttrsFor(p)));
                made.Add((JsonNode)first.Id);
                reuse = false;
                continue;
            }
            var word = p.Shape switch { Circle => "Circle", Ellipse => "Ellipse", Spline => "Spline", _ => "Polygon" };
            var n = new Entity(ctx.NewId(), IfcClass.Annotation, Drafts.UniqueName(ctx.Model, view, word), AttrsFor(p), Drafts.Predefined);
            ctx.Add(n);
            more.Add(n.Id);
            made.Add((JsonNode)n.Id);
        }
        if (group != null && more.Count > 0) ctx.RelateAll(Groups.Rel, group.Id, more);
        var removed = new JsonArray();
        if (!keepOthers)
            foreach (var e in entities.Skip(op == RegionBooleans.Op.Intersect ? 0 : 1)) { ctx.Remove(e.Id); removed.Add((JsonNode)e.Id); }
        return new JsonObject { ["ids"] = made, ["removed"] = removed };
    }

    /// <summary>
    /// A drafted line, or an open polyline's end segment, trimmed or carried on to a boundary (forum topic 235), as Revit's
    /// Trim/Extend does to elements (<see cref="PathEdits.TrimExtend"/>): the boundary's line (or circle) runs on past its ends,
    /// so a line reaches a wall it would miss as the wall lies. A line picked on the part to keep has the end on the other side
    /// of the boundary moved to it (or the end nearer it, when the boundary lies past the line); a polyline has the end whose
    /// segment comes nearer the boundary moved. An element boundary is taken in a plan, where drafted points are the model's.
    /// </summary>
    public static JsonObject TrimExtend(ICommandContext ctx, JsonObject a)
    {
        var e = Drafts.Require(ctx.Model, (string?)a["id"]);
        var s = Drafts.ShapeOf(e);
        if (s is not (Line or Polyline { Closed: false })) throw new CommandException("Lines and open polylines are trimmed or extended to a boundary.");
        if (a["boundary"] != null && a["line"] == null && a["arc"] == null && View(ctx, e.Str("viewId")).Str("kind") is not (null or "plan"))
            throw new CommandException("A drafted line goes to an element's axis or face in a plan; here, pick a line.");
        var pick = Args.TryPoint(a["at"]);
        const double tiny = 1e-9;
        switch (s)
        {
            case Line l:
            {
                var length = (l.B - l.A).Length;
                if (length < tiny) throw new CommandException("The line has no length.");
                var dir = (l.B - l.A) * (1 / length);
                double Along(Vec2 p) => Vec2.Dot(p - l.A, dir);
                var keep = pick ?? (l.A + l.B) * 0.5;
                var kept = Math.Clamp(Along(keep), 0, length);
                var boundary = PathEdits.BoundaryOf(ctx, a, e, "boundary", l.A + dir * kept);
                var hits = PathEdits.Cross(PathEdits.Curve.Line(l.A, l.B), boundary).Select(Along).ToList();
                if (hits.Count == 0) throw new CommandException($"„{e.Name}” never meets the boundary, carried on as it runs.");
                double Off(double x) => x < 0 ? -x : x > length ? x - length : 0;
                var sx = hits.OrderBy(Off).ThenBy(x => Math.Abs(x - kept)).First();
                var (s0, s1) = sx <= tiny ? (sx, length) : sx >= length - tiny ? (0, sx) : kept <= sx ? (0, sx) : (sx, length);
                if (Math.Abs(s0) < tiny && Math.Abs(s1 - length) < tiny) throw new CommandException($"„{e.Name}” already ends at the boundary.");
                if (s1 - s0 < 1e-6) throw new CommandException($"„{e.Name}” would have no length left: pick it on the part to keep.");
                Drafts.Set(ctx, e, new Line(l.A + dir * s0, l.A + dir * s1));
                break;
            }
            case Polyline p:
            {
                var pts = p.Pts.ToList();
                var bulges = Enumerable.Range(0, pts.Count).Select(p.BulgeOf).ToList();
                var n = pts.Count;
                var boundary = PathEdits.BoundaryOf(ctx, a, e, "boundary", pick ?? pts[n / 2]);
                // Each end's side, out to its end: where it meets the boundary, how far the end moves, and the side's bulge then. A
                // straight side runs on along its line; an arc side round its circle, either way (forum topic 344, decision 998).
                (double Move, Vec2 To, double Bulge)? EndOf(int side, bool atEnd)
                {
                    var (sa, sb) = p.Side(side);
                    var (inner, end) = atEnd ? (sa, sb) : (sb, sa);
                    var bulge = bulges[side];
                    if (Math.Abs(bulge) <= Bulge.Straight)
                    {
                        var len = (end - inner).Length;
                        if (len < tiny) return null;
                        var d = (end - inner) * (1 / len);
                        var best = PathEdits.Cross(PathEdits.Curve.Line(inner, end), boundary).Select(x => Vec2.Dot(x - inner, d))
                            .Where(t => t > 1e-6).OrderBy(t => Math.Abs(t - len)).Cast<double?>().FirstOrDefault();
                        return best is { } t ? (Math.Abs(t - len), inner + d * t, 0) : null;
                    }
                    var (c, r, from, sweep) = Bulge.Arc(sa, sb, bulge);
                    var turn = Math.Abs(sweep);
                    var dir = Math.Sign(sweep) * (atEnd ? 1 : -1);
                    var endAngle = atEnd ? from + sweep : from;
                    (double Move, Vec2 To, double Bulge)? found = null;
                    foreach (var x in PathEdits.Cross(PathEdits.Curve.Round(c, r), boundary))
                    {
                        var on = Geo.NormAngle(dir * (Math.Atan2(x.Y - c.Y, x.X - c.X) - endAngle));
                        // On past the end (less than the rest of the circle), or back along the arc (less than all of it).
                        foreach (var (angle, now) in new[] { (on, turn + on), (2 * Math.PI - on, turn - (2 * Math.PI - on)) })
                        {
                            if (on < 1e-12) { if (found == null || found.Value.Move > 0) found = (0, x, bulge); continue; }
                            if (now <= 1e-6 || now >= 2 * Math.PI - 1e-6) continue;
                            if (found == null || r * angle < found.Value.Move) found = (r * angle, x, Bulge.Of(Math.Sign(sweep) * now));
                        }
                    }
                    return found;
                }
                var first = EndOf(0, false);
                var last = EndOf(p.SideCount - 1, true);
                if (first == null && last == null) throw new CommandException($"„{e.Name}” never meets the boundary, carried on as its end segments run.");
                // The end that comes nearer the boundary; equal, the one nearer the pick.
                var atStart = last == null || first != null && (first.Value.Move < last.Value.Move - 1e-9
                    || Math.Abs(first.Value.Move - last.Value.Move) <= 1e-9 && pick is { } k && (k - pts[0]).Length < (k - pts[n - 1]).Length);
                var to = atStart ? first!.Value : last!.Value;
                if (to.Move < tiny) throw new CommandException($"„{e.Name}” already ends at the boundary.");
                if (atStart) { pts[0] = to.To; bulges[0] = to.Bulge; } else { pts[n - 1] = to.To; bulges[p.SideCount - 1] = to.Bulge; }
                Drafts.Set(ctx, e, new Polyline(pts, false, bulges));
                break;
            }
        }
        return new JsonObject { ["id"] = e.Id };
    }

    /// <summary>
    /// Drafting taken between a view of the model's scale and a sheet's paper (a paste: <see cref="IDraftingImport.Rescale"/>): its
    /// points scaled by <paramref name="k"/> about <paramref name="c"/>, what is sized on paper kept (a text's height and margin, a
    /// dimension's text and ticks, a paper symbol, a hatch whose pattern is laid on paper, pens), what is sized in the view's metres
    /// scaled with it (a text's box width, a symbol drawn at real size, a hatch laid at real size), so it prints the size it printed.
    /// What scaling does not carry (a tag, a table, a legend) has its point taken there.
    /// </summary>
    public static void Rescale(ICommandContext ctx, IReadOnlyList<string> ids, Vec2 c, double k)
    {
        if (ids.Count == 0 || Math.Abs(k - 1) < 1e-12) return;
        var carried = new HashSet<string>();
        Transform(ctx, new JsonObject { ["op"] = "scale", ["center"] = new JsonArray(c.X, c.Y), ["factor"] = k, ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]) }, true, carried);
        var rest = ids.Where(id => !carried.Contains(id) && ctx.Model.Get(id) is { Class: IfcClass.Annotation }).ToHashSet();
        var t = new Placement2D(p => c + (p - c) * k, 0, false);
        foreach (var id in rest)
            if (ctx.Model.Get(id) is { } e) Placement.Transform(ctx, e, t, rest);
    }

    /// <summary>drafting.transform's work: drafted shapes and texts moved, copied, turned, mirrored or scaled (calibrateImage scales a PDF's group by it too).</summary>
    /// <param name="keepPaper">A scale between a view and a sheet's paper (<see cref="Rescale"/>): what is sized on paper keeps its size.</param>
    /// <param name="carriedOut">Takes the ids it carried.</param>
    public static JsonObject Transform(ICommandContext ctx, JsonObject a, bool keepPaper = false, HashSet<string>? carriedOut = null)
    {
        var op = (string?)a["op"] ?? "move";
        Func<Vec2, Vec2> point;
        Func<Shape, Shape> shape;
        double turn = 0;
        switch (op)
        {
            case "move" or "copy":
            {
                var d = P(a["by"], "displacement");
                point = p => p + d; shape = s => Geo.Translate(s, d);
                break;
            }
            case "rotate":
            {
                var c = P(a["center"], "centre");
                var ang = (Json.Number(a["angle"]) ?? 0) * Math.PI / 180;
                turn = ang;
                point = p => Geo.Rotate(p, c, ang); shape = s => Geo.Rotate(s, c, ang);
                break;
            }
            case "mirror":
            {
                var (p1, p2) = (P(a["a"]), P(a["b"]));
                if ((p2 - p1).Length < 1e-9) throw new CommandException("A mirror line needs two different points.");
                point = p => Geo.Mirror(p, p1, p2); shape = s => Geo.Mirror(s, p1, p2);
                break;
            }
            case "scale":
            {
                var c = P(a["center"], "centre");
                var k = Json.Number(a["factor"]) ?? 1;
                if (!(Math.Abs(k) > 1e-9)) throw new CommandException("The scale factor cannot be 0.");
                point = p => c + (p - c) * k; shape = s => Geo.Scale(s, c, k);
                break;
            }
            default: throw new CommandException($"„{op}” is not move, copy, rotate, mirror or scale.");
        }
        // A hatch's pattern goes with its outline (in-app report #221, decision 1053): its origin (the view's 0,0 when it had none)
        // moved as its points are, turned by the turn, its angle mirrored across the mirror's line, its scale scaled.
        JsonObject Carry(JsonObject h)
        {
            var o = point(Args.TryPoint(h["origin"]) ?? new Vec2(0, 0));
            h["origin"] = new JsonArray(Math.Round(o.X, 9), Math.Round(o.Y, 9));
            var angle = Json.Number(h["angle"]) ?? 0;
            switch (op)
            {
                case "rotate": angle += turn * 180 / Math.PI; break;
                case "mirror":
                {
                    var d = P(a["b"]) - P(a["a"]);
                    angle = 2 * Math.Atan2(d.Y, d.X) * 180 / Math.PI - angle;
                    break;
                }
                case "scale" when Json.Number(a["factor"]) is { } k && Math.Abs(k) > 1e-9:
                    // Between a view and the paper, a pattern laid on paper keeps its size there; one laid at real size goes with the view's metres.
                    if (!keepPaper || HatchLibrary.Find((string?)h["pattern"] ?? "LINES45", DraftingResources.Patterns(ctx.Model)) is { } hp && HatchScale.UnitsOf(hp, Drafts.UnitsOf(h)) == HatchUnits.Model)
                        h["scale"] = Math.Round((Json.Number(h["scale"]) ?? 1) * Math.Abs(k), 9);
                    if (k < 0) angle += 180;
                    break;
            }
            angle %= 360;
            if (angle < 0) angle += 360;
            h["angle"] = Math.Round(angle, 9);
            return h;
        }
        var copy = op == "copy" || (a["copy"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && cb);
        var made = new JsonArray();
        // Each shape carried and its copy: an array carried whole carries its rule, copied whole makes one of its own (decision 1183).
        var (carried, copies) = (new HashSet<string>(), new Dictionary<string, string>());
        // A group or an array selected as one: its shapes.
        var expanded = Groups.Expand(ctx.Model, Ids(a)).Elements.ToList();
        // Each hatch's loops as drawn before anything moves: a bound one's follow its outlines, which may move first (decision 1260).
        var hatchLoops = expanded.Select(ctx.Model.Get).OfType<Entity>().Where(x => x.Attrs["hatch"] is JsonObject).ToDictionary(x => x.Id, x => Drafts.HatchLoops(ctx.Model, x));
        foreach (var id in expanded)
        {
            // A grid axis (grid#tag): its two ends; a copy is the grid's next axis.
            if (ctx.Model.Get(id) == null && new AxisPlacement().Transform(ctx, id, new Placement2D(point, turn, false), copy) is { } axis)
            {
                if (copy) made.Add((JsonNode)axis);
                continue;
            }
            var e = ctx.Model.Get(id) ?? throw new CommandException($"There is no {id}.");
            if (e.Class != IfcClass.Annotation) continue; // model elements move by their own tools
            // A pinned shape stays where it is; its copy is not pinned (decision 449).
            if (!copy) Pins.Refuse([e]);
            var attrs = e.CloneAttrs();
            if (e.PredefinedType == Drafts.Predefined)
            {
                Drafts.Require(ctx.Model, id);
                if (Drafts.ShapeOf(e) is { } s) attrs["shape"] = shape(s).ToJson();
                if (e.Attrs["hatch"] is JsonObject h)
                {
                    var loops = hatchLoops[e.Id].Select(l => (JsonNode)new JsonArray(l.Select(q => (JsonNode)new JsonArray(point(q).X, point(q).Y)).ToArray())).ToArray();
                    var nh = (JsonObject)h.DeepClone();
                    nh["loops"] = new JsonArray(loops);
                    attrs["hatch"] = Carry(nh);
                }
                if (e.Attrs[Drafts.InfillKey] is JsonObject fill) attrs[Drafts.InfillKey] = Carry((JsonObject)fill.DeepClone());
            }
            else if (e.PredefinedType == SymbolInstances.Predefined)
            {
                // A symbol: its point, angle and flips carried (a mirror turns it over, its texts stay readable); a scale its size.
                var place = op switch
                {
                    "mirror" => Placement2D.Mirror(P(a["a"]), P(a["b"])),
                    _ => new Placement2D(point, turn, false),
                };
                // A sheet's own symbol (paper mm, y down), moved on its paper's view, takes the move across.
                SymbolInstances.Carry(attrs, AnnotationPlacement.OnPaper(ctx.Model, attrs, place));
                // Between a view and the paper, a symbol drawn on paper keeps its size; one drawn at real size goes with the view's metres.
                if (op == "scale" && Json.Number(a["factor"]) is { } k && (!keepPaper || Symbols.DefOf(ctx.Model, e.Str("symbolId"))?.Scale == "model"))
                {
                    attrs["scale"] = Math.Round((Json.Number(attrs["scale"]) is > 0 and var s0 ? s0 : 1) * Math.Abs(k), 9);
                    // A negative factor is a half turn about the centre.
                    if (k < 0) attrs["angle"] = Math.Round(((Json.Number(attrs["angle"]) ?? 0) + 180) % 360, 9);
                }
            }
            else if (e.PredefinedType == "TEXT" && attrs["at"] is JsonArray at)
            {
                var q = point(new Vec2(Json.Number(at[0]) ?? 0, Json.Number(at[1]) ?? 0));
                attrs["at"] = new JsonArray(q.X, q.Y);
                attrs["angle"] = (Json.Number(attrs["angle"]) ?? 0) + turn * 180 / Math.PI;
                // Its leader's arrow and bends go with it (decision 620).
                if (Texts.Leader(e) is { Count: > 0 } leader) attrs["leader"] = new JsonArray([.. leader.Select(p => (JsonNode)new JsonArray(point(p).X, point(p).Y))]);
                // Scaled, its height, box and margin go by the factor too, alone or in a group (in-app report #305, decision 3310).
                if (op == "scale" && Json.Number(a["factor"]) is { } tk)
                {
                    // Between a view and the paper its height stays (paper mm): its box's width is the view's metres.
                    if (!keepPaper) Texts.Scale(attrs, e, DraftingResources.Book(ctx.Model), tk);
                    else if (e.NumOrNull("width") is { } w && w > 0) attrs["width"] = Math.Round(w * Math.Abs(tk), 9);
                }
            }
            else if (e.PredefinedType is DrawingKeys.Legend or DrawingKeys.ScaleBar && attrs["at"] is JsonArray kat)
            {
                // A legend or a scale bar: its corner moves; it stays upright.
                var q = point(P(kat, "at"));
                attrs["at"] = new JsonArray(q.X, q.Y);
            }
            else if (Dimensions.IsLinear(e))
            {
                // The whole string; moved, it measures where it is now: it lets go of its elements.
                Dimensions.Write(attrs, Dimensions.Stations(e).Select(s => (point(s.P), (DimEndRef?)null)).ToList());
                if (attrs["at"] is JsonArray at2) attrs["at"] = new JsonArray(point(P(at2, "at")).X, point(P(at2, "at")).Y);
                if (attrs["dir"] is JsonArray dj)
                {
                    var d0 = P(dj, "dir");
                    var dn = point(d0) - point(new Vec2(0, 0));
                    if (dn.Length > 1e-12) attrs["dir"] = new JsonArray(dn.Normalized().X, dn.Normalized().Y);
                }
            }
            else if (e.PredefinedType == "DIMENSION")
            {
                foreach (var k in new[] { "a", "b", "at" })
                    if (attrs[k] is JsonArray pa) { var q = point(new Vec2(Json.Number(pa[0]) ?? 0, Json.Number(pa[1]) ?? 0)); attrs[k] = new JsonArray(q.X, q.Y); }
                // A moved dimension measures where it is now: it lets go of its elements.
                attrs.Remove("refA"); attrs.Remove("refB");
            }
            else continue;
            if (copy)
            {
                attrs.Remove(Pins.Key);
                var n = new Entity(ctx.NewId(), e.Class, e.Name, attrs, e.PredefinedType);
                ctx.Add(n);
                made.Add((JsonNode)n.Id);
                copies[e.Id] = n.Id;
            }
            else ctx.Replace(e.With(attrs: attrs));
            carried.Add(e.Id);
            carriedOut?.Add(e.Id);
        }
        // A hatch bound to its outlines (decision 1260) goes on following them when they went with it (a copy follows their copies);
        // carried without them, it lets go and stays where it was put.
        foreach (var orig in carried)
        {
            var nowId = copy ? copies.GetValueOrDefault(orig) : orig;
            if (nowId == null || ctx.Model.Get(nowId) is not { } he || he.Attrs["hatch"] is not JsonObject hh || hh[Drafts.BoundKey] is not JsonArray) continue;
            var withIt = Drafts.BoundIds(hh).All(carried.Contains);
            if (withIt && !copy) continue;
            var hatAttrs = he.CloneAttrs();
            var nh = (JsonObject)hatAttrs["hatch"]!;
            if (withIt) nh[Drafts.BoundKey] = new JsonArray([.. ((JsonArray)nh[Drafts.BoundKey]!).Select(x => (JsonNode?)(x is JsonValue v && v.TryGetValue<string>(out var bid) && copies.GetValueOrDefault(bid) is { } cid ? JsonValue.Create(cid) : null))]);
            else nh.Remove(Drafts.BoundKey);
            ctx.Replace(he.With(attrs: hatAttrs));
        }
        if (op != "scale")
        {
            var t = op switch
            {
                "mirror" => Placement2D.Mirror(P(a["a"]), P(a["b"])),
                "rotate" => Placement2D.Rotate(P(a["center"], "centre"), turn),
                _ => Placement2D.Move(P(a["by"], "displacement")),
            };
            Arrays.Carried(ctx, t, carried, copy ? copies : null);
        }
        return new JsonObject { ["ids"] = made };
    }

    /// <summary>A hatch's fields (pattern, scale, units, angle, origin, background) given in <paramref name="hp"/> merged into <paramref name="had"/>.</summary>
    static void MergeHatch(ICommandContext ctx, Entity e, JsonObject had, JsonObject hp)
    {
        if ((string?)hp["pattern"] is { } pn)
        {
            var name = pn.Trim().ToUpperInvariant();
            had["pattern"] = HatchLibrary.Find(name, DraftingResources.Patterns(ctx.Model))?.Name ?? throw new CommandException($"There is no hatch pattern „{name}”.");
        }
        if (hp.ContainsKey("scale")) had["scale"] = Json.Number(hp["scale"]) is { } hs && hs > 0 ? hs : throw new CommandException("The hatch scale must be positive.");
        // Its size, on paper or real (report #157); null: as its pattern is. Changed without a scale, the scale is turned
        // by the view's so the hatch looks as it did at that scale (1 on paper at 1:50 is 50 real).
        if (hp.ContainsKey("units"))
        {
            var pattern = HatchLibrary.Find((string?)had["pattern"] ?? "LINES45", DraftingResources.Patterns(ctx.Model));
            var was = pattern == null ? null : (HatchUnits?)HatchScale.UnitsOf(pattern, Drafts.UnitsOf(had));
            HatchUnits? over = hp["units"] is null ? null : HatchScale.Parse((string?)hp["units"]) ?? throw new CommandException("A hatch's units are paper or model.");
            if (over is { } u) had["units"] = HatchScale.Name(u); else had.Remove("units");
            var now = pattern == null ? null : (HatchUnits?)HatchScale.UnitsOf(pattern, over);
            if (!hp.ContainsKey("scale") && was != null && now != null && was != now)
            {
                var viewScale = Views.Find(ctx.Model, e.Str("viewId") ?? "")?.NumOrNull("scale") is > 0 and var vs ? vs : 100;
                var s0 = Json.Number(had["scale"]) ?? 1;
                had["scale"] = Math.Round(now == HatchUnits.Model ? s0 * viewScale : s0 / viewScale, 9);
            }
        }
        if (hp.ContainsKey("angle")) had["angle"] = Json.Number(hp["angle"]) ?? 0;
        if (hp.ContainsKey("origin")) { if (hp["origin"] is JsonArray ho && ho.Count >= 2) had["origin"] = new JsonArray(Json.Number(ho[0]) ?? 0, Json.Number(ho[1]) ?? 0); else had.Remove("origin"); }
        if (hp.ContainsKey("background"))
        {
            if ((string?)hp["background"] is { } bg)
            {
                if (!HexColor.IsColour(bg)) throw new CommandException("The hatch background must be a colour (#rrggbb).");
                had["background"] = bg.Trim();
            }
            else had.Remove("background");
        }
        // Its fill's opacity in per cent (in-app report #257, decision 2180), as a material's fillOpacity: a solid fill's colour and
        // a hatch's background seen through; 100 or null: opaque again (not kept, so an older fill reads as it always did).
        if (hp.ContainsKey("fillOpacity"))
        {
            if (hp["fillOpacity"] is null) had.Remove("fillOpacity");
            else if (Json.Number(hp["fillOpacity"]) is { } op && op >= 0 && op <= 100) { if (op >= 100) had.Remove("fillOpacity"); else had["fillOpacity"] = Math.Round(op, 2); }
            else throw new CommandException("A fill's opacity is 0–100 %.");
        }
        // A wipeout (in-app report #310): the fill the paper's colour, covering what is under it; false or null: the fill it had again.
        if (hp.ContainsKey("wipeout"))
        {
            if (hp["wipeout"] is JsonValue wv && wv.TryGetValue<bool>(out var w) && w) had["wipeout"] = true;
            else if (hp["wipeout"] is null || hp["wipeout"] is JsonValue fv && fv.TryGetValue<bool>(out var no) && !no) had.Remove("wipeout");
            else throw new CommandException("A wipeout is true or false.");
        }
        // Its frame: "on" (Always on: shown and printed whatever WIPEOUTFRAME says), or null / "global" (by WIPEOUTFRAME).
        if (hp.ContainsKey("frame"))
        {
            var fr = (string?)hp["frame"];
            if (fr == "on") had["frame"] = "on";
            else if (fr is null or "global") had.Remove("frame");
            else throw new CommandException("A wipeout's frame is on or global.");
        }
    }

    public static void Register(IModuleRegistry r)
    {
        // One or more shapes on a view, on a layer.
        r.Command("draw", "Draw", (ctx, a) =>
        {
            var view = View(ctx, (string?)a["viewId"]);
            var layer = (string?)a["layer"] ?? "0";
            if (Drafts.Layers(ctx.Model).All(l => l.Name != layer)) throw new CommandException($"There is no layer „{layer}”.");
            if (Drafts.LayerOf(ctx.Model, layer).Held) throw new CommandException($"The layer „{layer}” is locked.");
            var shapes = a["shapes"] is JsonArray arr ? arr.Select(ShapeArg).ToList() : [ShapeArg(a["shape"])];
            var role = Drafts.CheckRole(a["role"]);
            var cloud = Cloud(a["cloud"]);
            // The drafting fill chosen before drawing (in-app report #226, decision 1124): {pattern, scale?, angle?, units?, background?},
            // put on each shape drawn that takes a fill (a polyline, open or closed, a rectangle, a circle, a whole ellipse, a closed
            // spline), in the same undo step; lines, arcs and shapes drawn for a role (a profile, a path…) take none.
            var infill = role == null ? a["infill"] as JsonObject : null;
            // Its own colour, pen and line type over its layer's (Create similar from a shape, in-app report #235, decision 1196).
            var color = (string?)a["color"] is { } cv && HexColor.IsColour(cv) ? cv.Trim() : a["color"] is null ? null : throw new CommandException("A colour is #rrggbb.");
            var weight = a["weight"] is null ? (double?)null : Json.Number(a["weight"]) is { } wv && wv >= Drafts.MinWeight && wv <= Drafts.MaxWeight ? Math.Round(wv, 4) : throw new CommandException($"A pen is {Drafts.MinWeight}–{Drafts.MaxWeight} mm on paper.");
            var lineType = a["lineType"] is null ? null : (string?)a["lineType"] is { } ltv && Lapin.Drawing.Standards.LineTypeNames(DraftingResources.Book(ctx.Model)).FirstOrDefault(n => string.Equals(n, ltv.Trim(), StringComparison.OrdinalIgnoreCase)) is { } knownLt
                ? knownLt : throw new CommandException($"„{(string?)a["lineType"]}” is not a line type (Manage → Drafting standards → Line types).");
            var ids = shapes.Select(s =>
            {
                var e = Drafts.Add(ctx, view.Id, layer, s, role);
                if (color != null || weight != null || lineType != null)
                {
                    var attrs = e.CloneAttrs();
                    if (color != null) attrs["color"] = color;
                    if (weight != null) attrs["weight"] = weight;
                    if (lineType != null) attrs["lineType"] = lineType;
                    e = e.With(attrs: attrs);
                    ctx.Replace(e);
                }
                if (cloud is { } arc && s is Polyline { Closed: true } or Circle)
                {
                    var attrs = e.CloneAttrs();
                    attrs["cloud"] = arc;
                    e = e.With(name: Drafts.UniqueName(ctx.Model, view.Id, "Cloud"), attrs: attrs);
                    ctx.Replace(e);
                }
                if (infill != null && Drafts.InfillLoops(s) != null)
                {
                    var attrs = e.CloneAttrs();
                    var fill = new JsonObject { ["pattern"] = "SOLID", ["scale"] = 1, ["angle"] = 0 };
                    MergeHatch(ctx, e, fill, infill);
                    attrs[Drafts.InfillKey] = fill;
                    ctx.Replace(e.With(attrs: attrs));
                }
                return e.Id;
            }).ToList();
            return new JsonObject { ["ids"] = new JsonArray(ids.Select(x => (JsonNode)x).ToArray()) };
        });

        // A shape replaced (a grip moved), moved to another layer, or given its own colour.
        r.Command("updateDraft", "Change", (ctx, a) =>
        {
            foreach (var id in Ids(a))
            {
                var e = Drafts.Require(ctx.Model, id);
                var attrs = e.CloneAttrs();
                // Given in a view's drawing: a component's side detail takes it to its kept points (docs/components.md, Sides).
                if (a["shape"] != null)
                {
                    var next = Components.FromView(ctx, e, (string?)a["viewId"]) is { } back ? AnnotationPlacement.Map(ShapeArg(a["shape"]), back) : ShapeArg(a["shape"]);
                    // Its hidden sides kept where they were when a vertex goes in or out (in-app report #226, decision 1124).
                    DraftEdges.Carry(attrs, Drafts.ShapeOf(e), next);
                    // And the sides whose lengths it writes (forum topic 490).
                    DraftMeasures.Carry(attrs, Drafts.ShapeOf(e), next);
                    attrs["shape"] = next.ToJson();
                }
                // A polyline's sides hidden (in-app report #226, decision 1124): the indices of the sides not drawn; null or [] shows them all.
                if (a.ContainsKey("hiddenEdges"))
                {
                    if (a["hiddenEdges"] is JsonArray he && he.Count > 0)
                    {
                        if (Shape.From(attrs["shape"]) is not Polyline pl) throw new CommandException("Only a polyline's or a rectangle's sides can be hidden.");
                        if (he.Any(x => Json.Number(x) is not { } v || v != Math.Floor(v) || v < 0 || v >= pl.SideCount))
                            throw new CommandException($"A side is a number from 0 to {pl.SideCount - 1}.");
                        DraftEdges.Write(attrs, DraftEdges.Read(he, pl.SideCount));
                    }
                    else attrs.Remove(DraftEdges.Key);
                }
                // A polyline's measures written on the drawing (forum topic 490, decisions 3170–3173): {length?, area?, sides?,
                // dimStyle?, lengthText?, areaText?} merged into what it writes; null writes none.
                if (a.ContainsKey("measures")) DraftMeasures.Merge(attrs, Shape.From(attrs["shape"]) as Polyline, a["measures"]);
                if ((string?)a["layer"] is { } layer)
                {
                    if (Drafts.Layers(ctx.Model).All(l => l.Name != layer)) throw new CommandException($"There is no layer „{layer}”.");
                    attrs["layer"] = layer;
                }
                if (a.ContainsKey("color")) { if ((string?)a["color"] is { } c) attrs["color"] = c; else attrs.Remove("color"); }
                // Its own pen (paper mm) and line type, over its layer's; null: by layer again (issue #89, decision 715).
                if (a.ContainsKey("weight"))
                {
                    if (a["weight"] is null) attrs.Remove("weight");
                    else attrs["weight"] = Json.Number(a["weight"]) is { } w && w >= Drafts.MinWeight && w <= Drafts.MaxWeight ? Math.Round(w, 4) : throw new CommandException($"A pen is {Drafts.MinWeight}–{Drafts.MaxWeight} mm on paper.");
                }
                if (a.ContainsKey("lineType"))
                {
                    if (a["lineType"] is null) attrs.Remove("lineType");
                    else attrs["lineType"] = (string?)a["lineType"] is { } lt && Lapin.Drawing.Standards.LineTypeNames(DraftingResources.Book(ctx.Model)).FirstOrDefault(n => string.Equals(n, lt.Trim(), StringComparison.OrdinalIgnoreCase)) is { } known
                        ? known : throw new CommandException($"„{(string?)a["lineType"]}” is not a line type (Manage → Drafting standards → Line types).");
                }
                // A hatch's pattern, scale, angle (°) and origin (where its pattern starts, in the view), merged into what it had.
                if (a["hatch"] is JsonObject hp && attrs["hatch"] is JsonObject had) MergeHatch(ctx, e, had, hp);
                // A closed shape's own fill or hatch (in-app report #216, decision 1054): the same fields, merged; null takes it off.
                if (a.ContainsKey(Drafts.InfillKey))
                {
                    if (a[Drafts.InfillKey] is JsonObject ip)
                    {
                        if (Drafts.InfillLoops(Shape.From(attrs["shape"])) is null) throw new CommandException("Only a polyline (open ones close by a line back to their start), a rectangle, a circle or a whole ellipse takes a fill.");
                        var fill = attrs[Drafts.InfillKey] as JsonObject ?? new JsonObject { ["pattern"] = "SOLID", ["scale"] = 1, ["angle"] = 0 };
                        if (ip["pattern"] == null && fill["pattern"] == null) fill["pattern"] = "SOLID";
                        MergeHatch(ctx, e, fill, ip);
                        attrs[Drafts.InfillKey] = fill;
                    }
                    else attrs.Remove(Drafts.InfillKey);
                }
                if (a.ContainsKey("role")) { if (Drafts.CheckRole(a["role"]) is { } role) attrs["role"] = role; else attrs.Remove("role"); }
                // A revision cloud's scallop (paper mm), or none: a closed shape drawn plain again.
                if (a.ContainsKey("cloud")) { if (Cloud(a["cloud"]) is { } arc) attrs["cloud"] = arc; else attrs.Remove("cloud"); }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // DIVIDE and MEASURE along a shape (in-app report #258, decisions 2200–2202): {id, count | distance, from?, size?,
        // symbolId? | symbol?, align?, layer?} → {ids, points, length}: marks (small circles, or a symbol) at equal parts or a distance.
        r.Command("divide", "Divide", (ctx, a) => Divide.Execute(ctx, a));

        // Move, copy, rotate, mirror, scale: drafted shapes and texts. A copy returns the new ids.
        r.Command("transform", "Transform", (ctx, a) => Transform(ctx, a));

        r.Command("offset", "Offset", (ctx, a) =>
        {
            var e = Drafts.Require(ctx.Model, (string?)a["id"]);
            var s = Drafts.ShapeOf(e) ?? throw new CommandException("Only lines, polylines, circles and arcs offset.");
            var side = P(a["side"], "side");
            // Through: the copy passes through the point picked (its distance taken from it).
            var d = a["through"] is JsonValue tv && tv.TryGetValue<bool>(out var tb) && tb ? Ops.ThroughDistance(s, side)
                : Json.Number(a["distance"]) ?? throw new CommandException("Offset by how much?");
            if (d <= 1e-9) throw new CommandException("The offset distance must be positive.");
            var o = Ops.Offset(s, d, side) ?? throw new CommandException("The offset would collapse the shape.");
            return new JsonObject { ["id"] = Drafts.Add(ctx, e.Str("viewId")!, e.Str("layer"), o).Id };
        });

        // The piece under the pick goes, between the shapes and the drawing's lines that cross it.
        r.Command("trim", "Trim", (ctx, a) =>
        {
            var e = Drafts.Require(ctx.Model, (string?)a["id"]);
            var s = Drafts.ShapeOf(e) ?? throw new CommandException("Only lines, polylines, circles and arcs trim.");
            var view = View(ctx, e.Str("viewId"));
            var deleteIfNoCrossing = a["deleteIfNoCrossing"] is JsonValue dv && dv.TryGetValue<bool>(out var d) && d;
            var pieces = Ops.Trim(s, Drafts.Boundaries(ctx, view, e.Id), P(a["at"], "pick"));
            if (pieces == null)
            {
                if (deleteIfNoCrossing) { ctx.Remove(e.Id); return new JsonObject { ["ids"] = new JsonArray(), ["deleted"] = true }; }
                throw new CommandException("Nothing crosses it there.");
            }
            if (pieces.Count == 0) { ctx.Remove(e.Id); return new JsonObject { ["ids"] = new JsonArray() }; }
            Drafts.Set(ctx, e, pieces[0]);
            var ids = new JsonArray(e.Id);
            foreach (var p in pieces.Skip(1))
            {
                var n = Drafts.Add(ctx, e.Str("viewId")!, e.Str("layer"), p);
                if (e.Str("color") is { } c) { var at = n.CloneAttrs(); at["color"] = c; ctx.Replace(n.With(attrs: at)); }
                ids.Add((JsonNode)n.Id);
            }
            return new JsonObject { ["ids"] = ids };
        });

        r.Command("extend", "Extend", (ctx, a) =>
        {
            var e = Drafts.Require(ctx.Model, (string?)a["id"]);
            var s = Drafts.ShapeOf(e) ?? throw new CommandException("Only lines, open polylines and arcs extend.");
            var view = View(ctx, e.Str("viewId"));
            var o = Ops.Extend(s, Drafts.Boundaries(ctx, view, e.Id), P(a["at"], "pick")) ?? throw new CommandException("It meets nothing that way.");
            Drafts.Set(ctx, e, o);
            return null;
        });

        // {id, at (on the part to keep), boundary: id (an element: its axis, or its face near or far from the part kept) | line:
        // [[x, y], [x, y]] (a grid axis, a drafted line, an edge) | arc: {c, r}, face?} → {id}. Forum topic 235: a drafted line
        // brought to a wall, a beam or a grid axis, to its line carried on when it does not reach the element as it lies.
        r.Command("trimExtend", "Trim or extend to a boundary", (ctx, a) => TrimExtend(ctx, a));

        // Two lines joined by an arc (radius 0: a sharp corner) or by a line (chamfer). {a, polyline: true, radius | d1, d2}: every
        // corner of the polyline a at once, as CAD's FILLET P (decision 998, stage 3) → {id, filleted | chamfered, skipped}.
        r.Command("fillet", "Fillet", (ctx, a) => Corner(ctx, a, false));
        r.Command("chamfer", "Chamfer", (ctx, a) => Corner(ctx, a, true));

        // Lines, arcs and open polylines welded end to end into polylines (ends within the tolerance meet; a chain that comes back
        // closes). An arc stays an arc: a side of the polyline bent by its bulge, its centre and radius kept (forum topic 344,
        // decision 998); a piece taken backwards turns its bulges round. The tolerance (m): given, or half a millimetre, less for
        // small pieces (a hundredth of the shortest), so a profile of a few millimetres is not taken for points. Each polyline keeps
        // the first piece's entity (its layer and colour); the other pieces go.
        r.Command("join", "Join", (ctx, a) =>
        {
            var ids = Ids(a);
            if (ids.Count == 0) throw new CommandException("Which shapes?");
            var pieces = new List<(Entity E, IReadOnlyList<Vec2> Pts, IReadOnlyList<double>? Bulges)>();
            foreach (var id in ids)
            {
                var e = Drafts.Require(ctx.Model, id);
                switch (Drafts.ShapeOf(e))
                {
                    case Line l: pieces.Add((e, [l.A, l.B], null)); break;
                    case Polyline { Closed: false } p: pieces.Add((e, p.Pts, p.Bulges)); break;
                    case Arc arc: pieces.Add((e, [arc.At(arc.Start), arc.At(arc.End)], [Bulge.Of(arc.Sweep)])); break;
                }
            }
            if (pieces.Count == 0) throw new CommandException("Join welds lines, arcs and open polylines.");
            var tol = Json.Number(a["tolerance"]) is { } given && given > 0 ? given : JoinTolerance(pieces.Select(p => Enumerable.Range(0, p.Pts.Count - 1)
                .Select(i => Bulge.Length(p.Pts[i], p.Pts[i + 1], p.Bulges is { } b && i < b.Count ? b[i] : 0)).DefaultIfEmpty(0).Sum()));
            var made = new JsonArray();
            var joined = 0;
            foreach (var chain in Joins.Chains(pieces.Select(p => p.Pts).ToList(), pieces.Select(p => p.Bulges).ToList(), tol))
            {
                if (chain.Members.Count < 2 && !chain.Closed) continue;
                if (chain.Pts.Count < 2) continue;
                var keep = pieces[chain.Members.Min()].E;
                var bent = chain.Bulges.Any(b => Math.Abs(b) > Bulge.Straight);
                Shape joinedShape = chain.Pts.Count == 2 && !chain.Closed && !bent ? new Line(chain.Pts[0], chain.Pts[1])
                    : new Polyline(chain.Pts, chain.Closed && (chain.Pts.Count >= 3 || bent), chain.Bulges);
                Drafts.Set(ctx, keep, joinedShape);
                foreach (var m in chain.Members) if (pieces[m].E.Id != keep.Id) ctx.Remove(pieces[m].E.Id);
                made.Add((JsonNode)keep.Id);
                joined++;
            }
            return new JsonObject { ["ids"] = made, ["joined"] = joined, ["pieces"] = pieces.Count, ["tolerance"] = tol };
        });

        // Add, Subtract, Intersect and Merge closed shapes, a fill or none (in-app report #234, decision 1194): {ids, keep?} → {ids, removed}.
        r.Command("union", "Add shapes", (ctx, a) => Combine(ctx, a, RegionBooleans.Op.Union));
        r.Command("subtract", "Subtract shapes", (ctx, a) => Combine(ctx, a, RegionBooleans.Op.Subtract));
        r.Command("intersect", "Intersect shapes", (ctx, a) => Combine(ctx, a, RegionBooleans.Op.Intersect));
        r.Command("merge", "Merge shapes", (ctx, a) => Combine(ctx, a, RegionBooleans.Op.Merge));

        // Polylines (a rectangle is one) split into their lines, the way back from JOIN (report #121, decision 430); a bent side
        // comes out as the arc it is (forum topic 344, decision 998). Each piece is a shape of its own on the same layer, with the
        // same colour, role and attributes (a DXF's heights split with it), in the group the polyline was in; the first keeps the
        // polyline's entity. Circles and arcs, hatches and dimension strings are not polylines and stay as they are; one undo step.
        r.Command("explode", "Explode", (ctx, a) =>
        {
            var ids = Ids(a);
            if (ids.Count == 0) throw new CommandException("Which shapes?");
            var made = new JsonArray();
            var exploded = 0;
            var kept = 0;
            foreach (var id in ids)
            {
                if (ctx.Model.Get(id) is not { Class: IfcClass.Annotation, PredefinedType: Drafts.Predefined } e || e.Attrs["hatch"] != null || Drafts.ShapeOf(e) is not { } shape) { kept++; continue; }
                if (shape is not Polyline p) { kept++; continue; }
                Drafts.Require(ctx.Model, id);
                var n = p.Pts.Count;
                var heights = e.Attrs["heights"] is JsonArray ha ? ha.Select(z => Json.Number(z) ?? 0).ToList() : null;
                if (heights != null && heights.Count == n - 1 && p.Closed) heights.Add(heights[0]);
                var pieces = new List<(Shape S, double? Za, double? Zb)>();
                // Its hidden sides (decision 1124) are left out, so the lines are what it showed; all hidden, all are kept.
                var hiddenSides = DraftEdges.Hidden(e, p);
                if (hiddenSides.Count >= p.SideCount) hiddenSides.Clear();
                for (var i = 0; i < p.SideCount; i++)
                {
                    if (hiddenSides.Contains(i)) continue;
                    var (ia, ib) = (i, (i + 1) % n);
                    if ((p.Pts[ib] - p.Pts[ia]).Length < 1e-9) continue;
                    var bulge = p.BulgeOf(i);
                    Shape piece = Math.Abs(bulge) > Bulge.Straight ? Bulge.ArcShape(p.Pts[ia], p.Pts[ib], bulge) : new Line(p.Pts[ia], p.Pts[ib]);
                    pieces.Add((piece, heights != null && ia < heights.Count ? heights[ia] : null, heights != null && ib < heights.Count ? heights[ib] : null));
                }
                if (pieces.Count == 0) { kept++; continue; }
                var view = e.Str("viewId") ?? "";
                var group = Groups.Of(ctx.Model, e.Id);
                var more = new List<string>();
                for (var k = 0; k < pieces.Count; k++)
                {
                    var (piece, za, zb) = pieces[k];
                    var attrs = e.CloneAttrs();
                    attrs["shape"] = piece.ToJson();
                    // Lines and arcs hold no fill (decision 1054).
                    attrs.Remove(Drafts.InfillKey);
                    attrs.Remove(DraftEdges.Key);
                    if (heights != null) { if (piece is Line && za is { } z1 && zb is { } z2) attrs["heights"] = new JsonArray(z1, z2); else attrs.Remove("heights"); }
                    var name = Drafts.UniqueName(ctx.Model, view, piece is Arc ? "Arc" : "Line");
                    if (k == 0) { ctx.Replace(e.With(name: name, attrs: attrs)); made.Add((JsonNode)e.Id); }
                    else
                    {
                        var entity = new Entity(ctx.NewId(), IfcClass.Annotation, name, attrs, Drafts.Predefined);
                        ctx.Add(entity);
                        more.Add(entity.Id);
                        made.Add((JsonNode)entity.Id);
                    }
                }
                if (group != null && more.Count > 0) ctx.RelateAll(Groups.Rel, group.Id, more);
                exploded++;
            }
            if (exploded == 0) throw new CommandException("Explode splits polylines and rectangles into lines and arcs; circles, arcs, hatches and dimensions stay as they are.");
            return new JsonObject { ["ids"] = made, ["exploded"] = exploded, ["pieces"] = made.Count, ["kept"] = kept };
        });

        // A hatch filling the region around a point: the smallest closed outline there, its islands left out. Each loop follows the
        // drafted shape it was taken from (GitHub issue 91, report #161, decision 1260: `hatch.bound`), so editing the outline reshapes
        // the hatch. Or a hatch drawn by its points (forum chat, decision 1261): {pts} makes a closed polyline carrying the hatch as its
        // own fill, its sides hidden unless {outline: true}, so its grips reshape it as any polyline's.
        r.Command("hatch", "Hatch", (ctx, a) =>
        {
            var view = View(ctx, (string?)a["viewId"]);
            // No pattern said: the project's for new hatches ("★ Use for new", audit P13), else LINES45 as before.
            var pattern = ((string?)a["pattern"])?.Trim().ToUpperInvariant() is { Length: > 0 } pn ? pn : ToolDefaults.Hatch(ctx.Model) ?? "LINES45";
            if (HatchLibrary.Find(pattern, DraftingResources.Patterns(ctx.Model)) == null) throw new CommandException($"There is no hatch pattern „{pattern}”.");
            var layer = (string?)a["layer"] ?? "0";
            var units = a["units"] is null ? null : HatchScale.Name(HatchScale.Parse((string?)a["units"]) ?? throw new CommandException("A hatch's units are paper or model."));
            var fields = new JsonObject { ["pattern"] = pattern, ["scale"] = Json.Number(a["scale"]) ?? 1, ["angle"] = Json.Number(a["angle"]) ?? 0 };
            // Its size, on paper or real (report #157); none given: as its pattern is.
            if (units != null) fields["units"] = units;
            if (a["pts"] is JsonArray pa)
            {
                if (Drafts.LayerOf(ctx.Model, layer).Held) throw new CommandException($"The layer „{layer}” is locked.");
                var pts = Args.StoredPoints(pa);
                var outline = new Polyline(pts, true);
                if (pts.Count < 3 || HatchRegion.LoopArea(pts) < 1e-12) throw new CommandException("A hatch drawn by points needs three points or more around an area.");
                var shown = a["outline"] is JsonValue ov && ov.TryGetValue<bool>(out var ob) && ob;
                var drawn = Drafts.Add(ctx, view.Id, layer, outline, null);
                var at = drawn.CloneAttrs();
                at[Drafts.InfillKey] = fields;
                if (!shown) at[DraftEdges.Key] = new JsonArray([.. Enumerable.Range(0, outline.SideCount).Select(i => (JsonNode)i)]);
                if ((string?)a["color"] is { } pc) at["color"] = pc;
                ctx.Replace(drawn.With(name: Drafts.UniqueName(ctx.Model, view.Id, $"Hatch {pattern}"), attrs: at));
                return new JsonObject { ["id"] = drawn.Id, ["loops"] = 1 };
            }
            var p = P(a["at"], "point");
            var sourced = Drafts.SourcedLoops(ctx, view);
            var region = HatchRegion.At(p, sourced.Select(l => l.Loop)) ?? throw new CommandException("There is no closed outline around that point.");
            var hatch = fields;
            hatch["loops"] = new JsonArray(region.Select(l => (JsonNode)new JsonArray(l.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray())).ToArray());
            // Each loop's shape (the same list the region was found in), so the hatch follows it.
            var bound = region.Select(l => sourced.FirstOrDefault(s => ReferenceEquals(s.Loop, l)).Id).ToList();
            if (bound.Any(id => id != null)) hatch[Drafts.BoundKey] = new JsonArray([.. bound.Select(id => (JsonNode?)(id == null ? null : JsonValue.Create(id)))]);
            var attrs = new JsonObject { ["viewId"] = view.Id, ["layer"] = layer, ["hatch"] = hatch };
            if ((string?)a["color"] is { } c) attrs["color"] = c;
            var e = new Entity(ctx.NewId(), IfcClass.Annotation, $"Hatch {pattern}", attrs, Drafts.Predefined);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id, ["loops"] = region.Count };
        });

        // ------------------------------------------------------------ layers

        // WIPEOUTFRAME (in-app report #310): the project's wipeouts' frames, 0 hidden and not printed, 1 shown and printed (the
        // default), 2 shown on the screen, not printed; one undo step. A wipeout marked Always on shows and prints its own.
        r.Query("drafting.wipeoutFrame", (q, _) => new JsonObject { ["value"] = Drafts.WipeoutFrame(q.Model) });
        r.Command("setWipeoutFrame", "Wipeout frames", (ctx, a) =>
        {
            var v = Json.Number(a["value"]) is { } n && n is 0 or 1 or 2 ? (int)n : throw new CommandException("WIPEOUTFRAME is 0 (off), 1 (on) or 2 (on the screen, not printed).");
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            // 1 is the default: not kept, so a project that never set it reads the same.
            if (v == 1) attrs.Remove(Drafts.WipeoutFrameKey); else attrs[Drafts.WipeoutFrameKey] = v;
            ctx.Replace(project.With(attrs: attrs));
            return new JsonObject { ["value"] = v };
        });

        r.Query("drafting.layers", (q, _) => new JsonArray(Drafts.Layers(q.Model).Select(l => (JsonNode)l.ToJson()).ToArray()));

        // A layer made or changed (by its name; rename with newName).
        r.Command("setLayer", "Layer", (ctx, a) =>
        {
            var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A layer needs a name.");
            var layers = Drafts.Layers(ctx.Model).ToList();
            var i = layers.FindIndex(l => l.Name == name);
            var cur = i >= 0 ? layers[i] : new CadLayer(name);
            var json = cur.ToJson();
            foreach (var k in new[] { "color", "weight", "lineType", "visible", "locked", "greyed", "group" }) if (a[k] != null) json[k] = a[k]!.DeepClone();
            var newName = ((string?)a["newName"])?.Trim();
            if (newName is { Length: > 0 } && newName != name)
            {
                if (name == "0") throw new CommandException("Layer 0 keeps its name.");
                if (layers.Any(l => l.Name == newName)) throw new CommandException($"There is a layer „{newName}” already.");
                json["name"] = newName;
                DraftLayers.Repoint(ctx, name, newName);
            }
            var layer = CadLayer.From(json)!;
            if (i >= 0) layers[i] = layer; else layers.Add(layer);
            Drafts.WriteLayers(ctx, layers);
            return null;
        });

        // A layer removed: its shapes go to layer 0.
        r.Command("removeLayer", "Remove layer", (ctx, a) =>
        {
            var name = (string?)a["name"];
            if (name == "0") throw new CommandException("Layer 0 cannot be removed.");
            var layers = Drafts.Layers(ctx.Model).ToList();
            if (layers.RemoveAll(l => l.Name == name) == 0) throw new CommandException("There is no such layer.");
            DraftLayers.Repoint(ctx, name!, DraftLayers.Zero);
            Drafts.WriteLayers(ctx, layers);
            return null;
        });

        // ------------------------------------------------------------ layer combinations (forum topic 488, decision 3130)

        r.Query("drafting.layerCombos", (q, _) => LayerCombos.ToJson(q.Model));

        // A combination made, or updated, from the layers as they are now (each one's On and Lock).
        r.Command("saveLayerCombo", "Save layer combination", (ctx, a) =>
        {
            LayerCombos.Save(ctx, LayerCombos.NameArg((string?)a["name"]));
            return null;
        });

        r.Command("renameLayerCombo", "Rename layer combination", (ctx, a) =>
        {
            LayerCombos.Rename(ctx, LayerCombos.NameArg((string?)a["name"]), LayerCombos.NameArg((string?)a["newName"]));
            return null;
        });

        r.Command("removeLayerCombo", "Remove layer combination", (ctx, a) =>
        {
            LayerCombos.Remove(ctx, LayerCombos.NameArg((string?)a["name"]));
            return null;
        });

        // The layers shown and locked as a combination says: one undo step, whatever the number of layers.
        r.Command("applyLayerCombo", "Layer combination", (ctx, a) =>
        {
            var changed = LayerCombos.Apply(ctx, LayerCombos.NameArg((string?)a["name"]));
            return new JsonObject { ["changed"] = changed };
        });
    }

    /// <summary>
    /// JOIN's tolerance when none is given (forum topic 344): half a millimetre, or a hundredth of the shortest piece when that is
    /// less, so the few-millimetre sides of a profile read in the wrong units still meet end to end rather than fold into points.
    /// </summary>
    public static double JoinTolerance(IEnumerable<double> pieceLengths)
    {
        var shortest = pieceLengths.Where(l => l > 1e-12).DefaultIfEmpty(double.PositiveInfinity).Min();
        return Math.Max(1e-9, Math.Min(5e-4, shortest / 100));
    }

    static JsonNode? Corner(ICommandContext ctx, JsonObject a, bool chamfer)
    {
        // The Polyline option: every corner of one polyline (decision 998, stage 3).
        if (a["polyline"] is JsonValue pv && pv.TryGetValue<bool>(out var whole) && whole)
        {
            var pe = Drafts.Require(ctx.Model, (string?)a["a"] ?? (string?)a["id"]);
            if (Drafts.ShapeOf(pe) is not Polyline poly) throw new CommandException(chamfer ? "Chamfer's Polyline option takes a polyline." : "Fillet's Polyline option takes a polyline.");
            var dd = Json.Number(a["d1"]) ?? Json.Number(a["distance"]) ?? 0;
            return Corners.AllCorners(ctx, pe, poly, chamfer, Json.Number(a["radius"]) ?? 0, dd, Json.Number(a["d2"]) ?? dd);
        }
        var (ea, eb) = (Drafts.Require(ctx.Model, (string?)a["a"]), Drafts.Require(ctx.Model, (string?)a["b"]));
        var (pa, pb) = (P(a["atA"], "first pick"), P(a["atB"], "second pick"));
        // A line and an ellipse (either first): filleted on the ellipse's own curve.
        if (!chamfer && (Drafts.ShapeOf(ea), Drafts.ShapeOf(eb)) is (Line, Ellipse) or (Ellipse, Line))
        {
            var lineFirst = Drafts.ShapeOf(ea) is Line;
            var (le, ee) = lineFirst ? (ea, eb) : (eb, ea);
            var (lp, ep) = lineFirst ? (pa, pb) : (pb, pa);
            var fe = Ops.Fillet((Line)Drafts.ShapeOf(le)!, lp, (Ellipse)Drafts.ShapeOf(ee)!, ep, Json.Number(a["radius"]) ?? 0)
                ?? throw new CommandException("No circle of that radius touches the line and the ellipse on the sides picked.");
            Drafts.Set(ctx, le, fe.Line); Drafts.Set(ctx, ee, fe.Ellipse);
            return fe.Arc is { } ea2 ? new JsonObject { ["id"] = Drafts.Add(ctx, le.Str("viewId")!, le.Str("layer"), ea2).Id } : null;
        }
        // Beyond two lines: a polyline's two sides that meet, arcs, an open polyline's end sides, straight or bent (forum topic 344, decision 998).
        if (ea.Id == eb.Id || Drafts.ShapeOf(ea) is not Line || Drafts.ShapeOf(eb) is not Line)
        {
            if (Drafts.ShapeOf(ea) is not (Line or Arc or Polyline) || Drafts.ShapeOf(eb) is not (Line or Arc or Polyline))
                throw new CommandException(chamfer ? "Chamfer joins lines and polylines' straight sides." : "Fillet joins lines, arcs and polylines' sides, or a line and an ellipse.");
            return Corners.Run(ctx, ea, Drafts.ShapeOf(ea)!, pa, eb, Drafts.ShapeOf(eb)!, pb, chamfer, Json.Number(a["radius"]) ?? 0,
                Json.Number(a["d1"]) ?? 0, Json.Number(a["d2"]) ?? Json.Number(a["d1"]) ?? 0);
        }
        var (la, lb) = ((Line)Drafts.ShapeOf(ea)!, (Line)Drafts.ShapeOf(eb)!);
        if (chamfer)
        {
            var c = Ops.Chamfer(la, pa, lb, pb, Json.Number(a["d1"]) ?? 0, Json.Number(a["d2"]) ?? Json.Number(a["d1"]) ?? 0)
                ?? throw new CommandException("The lines are parallel, or too short for that chamfer.");
            Drafts.Set(ctx, ea, c.First); Drafts.Set(ctx, eb, c.Second);
            if ((c.Line.B - c.Line.A).Length > 1e-9) return new JsonObject { ["id"] = Drafts.Add(ctx, ea.Str("viewId")!, ea.Str("layer"), c.Line).Id };
            return null;
        }
        var f = Ops.Fillet(la, pa, lb, pb, Json.Number(a["radius"]) ?? 0) ?? throw new CommandException("The lines are parallel, or too short for that radius.");
        Drafts.Set(ctx, ea, f.First); Drafts.Set(ctx, eb, f.Second);
        return f.Arc is { } arc ? new JsonObject { ["id"] = Drafts.Add(ctx, ea.Str("viewId")!, ea.Str("layer"), arc).Id } : null;
    }
}
