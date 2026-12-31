using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// A bar drawn on a view stands in space (decision 216): on the view's plane, and, laid <c>across</c> the drawing,
/// so many times along the view's direction — by the cover inside the element it was drawn in (its <c>host</c>: a
/// beam's width between the cover, the stirrup and half a bar off each face, the first and the last at the faces,
/// the rest spread evenly), or at a step about the plane. Every other view draws it where it is: a dot of its diameter
/// where it runs through the view's plane (the cross-section), a line along it (a structural plan). The schedule
/// counts every copy.
/// </summary>
public static class Rebar3D
{
    /// <summary>
    /// How many times a bar is laid across its drawing's plane, and how: by the cover in its host, or at a step about the
    /// plane, centred <see cref="Offset"/> off it (a bar whose host went keeps the places the cover gave it); or, <c>fill</c>
    /// (GitHub #335, decision 4752), at a step it does not exceed between the host's covers, the count worked out from the host
    /// every time it is asked (<see cref="Count"/> keeps the last one worked out, for a bar whose host cannot be measured).
    /// </summary>
    public sealed record Across(int Count, string Mode, double Step, double Offset = 0)
    {
        /// <summary>The most times a bar is laid across the drawing, as rebar.update allows.</summary>
        public const int MaxCount = 200;
        public static readonly string[] Modes = ["cover", "step", "fill"];
        public JsonObject ToJson()
        {
            var o = new JsonObject { ["count"] = Count, ["mode"] = Mode, ["step"] = Math.Round(Step, 6) };
            if (Math.Abs(Offset) > 1e-9) o["offset"] = Math.Round(Offset, 6);
            return o;
        }
        public static Across? Of(Entity e) => e.Attrs["across"] is JsonObject o
            ? new Across((int)Math.Clamp(Json.Number(o["count"]) ?? 1, 1, MaxCount), (string?)o["mode"] is "step" or "fill" ? (string)o["mode"]! : "cover", Json.Number(o["step"]) ?? 0.05, Json.Number(o["offset"]) ?? 0) : null;
    }

    /// <summary>
    /// How many bars a span takes at a step they do not exceed (GitHub #335, decision 4752; a distribution's rule, decision 209):
    /// <c>n = ⌈span / step⌉ + 1</c>, two at least, spread evenly so the step laid is the typed one or a little less; one for no span.
    /// </summary>
    public static int FillCount(double span, double step, int max = Across.MaxCount) =>
        span < 1e-9 ? 1 : (int)Math.Clamp(Math.Ceiling(span / Math.Max(step, 1e-6) - 1e-9) + 1, 2, max);

    /// <summary>
    /// A bar spread along a line in its drawing's plane (GitHub #341, decision 4753): from <see cref="Start"/> to <see cref="End"/>
    /// (the view's coordinates, a host's slanted edge snapped), so many copies the way it runs: by the covers at its ends (the first
    /// and the last copy the cover in from them, the rest between), a count at a step from the bar as drawn, or at a step they do not
    /// exceed between the covers (<c>fill</c>, the count worked out from the line's length).
    /// </summary>
    public sealed record SpreadLine(Vec2 Start, Vec2 End, int Count, string Mode, double Step)
    {
        public const string Key = "spread";
        public const int MaxCount = 200;
        public static readonly string[] Modes = ["cover", "step", "fill"];
        public double Length => (End - Start).Length;
        public Vec2 Dir => Length < 1e-12 ? new Vec2(1, 0) : (End - Start) * (1 / Length);
        public JsonObject ToJson() => new()
        {
            ["start"] = Rebars.J(Start), ["end"] = Rebars.J(End), ["count"] = Count, ["mode"] = Mode, ["step"] = Math.Round(Step, 6),
        };
        public static SpreadLine? Of(Entity e) => e.Attrs[Key] is JsonObject o && o["start"] is JsonArray && o["end"] is JsonArray
            ? new SpreadLine(Rebars.P(o["start"]), Rebars.P(o["end"]), (int)Math.Clamp(Json.Number(o["count"]) ?? 2, 1, MaxCount),
                (string?)o["mode"] is "step" or "fill" ? (string)o["mode"]! : "cover", Json.Number(o["step"]) ?? 0.15) : null;

        /// <summary>
        /// The copies' shifts from the bar as drawn, along the line: by the covers, the bar's own extent across the line (its centreline
        /// and half a bar) kept the cover in from the line's ends; a line too short for it leaves one copy in the middle.
        /// </summary>
        public List<Vec2> Offsets(IReadOnlyList<Vec2> chain, double diameter, double cover)
        {
            var u = Dir;
            if (Mode == "step") return [.. Enumerable.Range(0, Count).Select(k => u * (k * Step))];
            if (chain.Count == 0) return [new Vec2(0, 0)];
            var along = chain.Select(p => Vec2.Dot(p - Start, u)).ToList();
            var lo = cover + diameter / 2 - along.Min();
            var hi = Length - cover - diameter / 2 - along.Max();
            if (hi < lo) return [u * ((lo + hi) / 2)];
            var n = Mode == "fill" ? FillCount(hi - lo, Step, MaxCount) : Count;
            return [.. Spread(n, lo, hi).Select(t => u * t)];
        }
    }

    /// <summary>The shifts of a bar's copies along its spread line in its view (one, none, when it has no line).</summary>
    public static List<Vec2> SpreadOffsets(IModelView m, Entity e, RebarSettings st)
    {
        if (SpreadLine.Of(e) is not { } line) return [new Vec2(0, 0)];
        var s = Rebars.SpecOf(e);
        var at = Rebars.At(e);
        var chain = s.Shape == "dot" ? [at] : RebarShapes.Chain(RebarShapes.Segments(s).Select(x => RebarShapes.Place(s, at, x)).ToList());
        return line.Offsets(chain, s.Diameter, RebarAnchors.CoverOf(m, e, st).Cover);
    }

    /// <summary>How many times a bar is laid across its drawing, worked out (a <c>fill</c> from its host, every time it is asked).</summary>
    public static int AcrossCount(IModelView m, IServices? services, Func<string, ElementGeometry?>? geometry, Entity e, RebarSettings st)
    {
        if (Across.Of(e) is not { } across) return 1;
        if (across.Mode != "fill") return across.Count;
        return FrameOf(m, services, Views.Find(m, e.Str("viewId") ?? "")) is { } frame ? Depths(m, geometry, e, frame, st).Count : across.Count;
    }

    /// <summary>The even spread of <paramref name="n"/> places between <paramref name="lo"/> and <paramref name="hi"/> (the ends included); one in the middle; none for 0.</summary>
    public static List<double> Spread(int n, double lo, double hi) => n <= 0 ? [] : n == 1 ? [(lo + hi) / 2] : Enumerable.Range(0, n).Select(i => lo + (hi - lo) * i / (n - 1)).ToList();

    static readonly HashSet<string> Hosts = [IfcClass.Beam, IfcClass.Column, IfcClass.Wall, IfcClass.Footing, IfcClass.Slab, IfcClass.Stair];

    /// <summary>
    /// The parts of a host that hold its bars: a stair's flights, landings and winders (decision 248), never its railings,
    /// their glass and posts or its finish, so a bar is laid between the concrete's faces; every part of any other host.
    /// </summary>
    public static IEnumerable<GeometryPart> Body(Entity host, ElementGeometry g) => host.Class != IfcClass.Stair ? g.Parts
        : g.Parts.Where(p => (p.Key ?? "").Split(':')[0] is "flight" or "landing" or "winders");

    /// <summary>
    /// The element the point lies in on the view, to be the bar's host: the one whose cut holds it (a beam in a section
    /// through it), else the nearest one seen there whose body, projected, holds it (a beam seen from the side, the smallest first).
    /// </summary>
    public static string? HostAt(ICommandContext ctx, Entity view, Vec2 at)
    {
        var (drawing, spec, _) = Views.Generate(ctx.Query, view);
        if (drawing == null || spec == null) return null;
        foreach (var cut in drawing.Cuts)
            if (cut.Loops.Count > 0 && Polygon2.Inside(cut.Loops.Select(l => l.ToArray()).ToArray(), at) && ctx.Model.Get(cut.Element) is { } ce && Hosts.Contains(ce.Class))
                return cut.Element;
        string? best = null;
        var bestArea = double.PositiveInfinity;
        foreach (var e in ctx.Model.Entities)
        {
            if (!Hosts.Contains(e.Class) || ctx.Query.Geometry(e.Id) is not { Parts.Count: > 0 } g) continue;
            var pts = Body(e, g).SelectMany(p => p.Solid.Vertices).ToList();
            if (pts.Count == 0 || pts.Min(spec.Frame.Depth) < -1e-6) continue;
            var (x0, x1, y0, y1) = (pts.Min(p => spec.Frame.Map(p).X), pts.Max(p => spec.Frame.Map(p).X), pts.Min(p => spec.Frame.Map(p).Y), pts.Max(p => spec.Frame.Map(p).Y));
            if (at.X < x0 || at.X > x1 || at.Y < y0 || at.Y > y1) continue;
            var area = (x1 - x0) * (y1 - y0);
            if (area < bestArea) { bestArea = area; best = e.Id; }
        }
        return best;
    }

    /// <summary>The frame of the view a bar is drawn on, so its drawing stands in space; null when the view cannot give one (an elevation, a view gone).</summary>
    public static ViewFrame? FrameOf(IModelView m, IServices? services, Entity? view) =>
        view == null || view.Str("kind") is "elevation" or "3d" ? null : Views.Spec(m, view, [], services).Spec?.Frame;

    /// <summary>
    /// The depths (along the view's direction, from its plane) a bar is laid at: by the cover across its host's width as the
    /// view sees it (the host's body between its nearest and farthest point), or at its step about the plane; the plane alone otherwise.
    /// </summary>
    public static List<double> Depths(IModelView m, Func<string, ElementGeometry?>? geometry, Entity e, ViewFrame frame, RebarSettings st)
    {
        if (Across.Of(e) is not { } across) return [0];
        if (across.Mode is "cover" or "fill" && e.Str("host") is { } hostId && m.Get(hostId) is { } host && geometry?.Invoke(hostId) is { Parts.Count: > 0 } g)
        {
            var depths = Body(host, g).SelectMany(p => p.Solid.Vertices).Select(frame.Depth).ToList();
            var stirrups = TypeStirrups.SpecOf(m, host);
            var d = e.NumOrNull("diameter") ?? 0.012;
            var inset = (stirrups?.Cover ?? st.Cover) + (stirrups is { Enabled: true } s ? s.Diameter : 0) + d / 2;
            var (lo, hi) = depths.Count == 0 ? (0.0, -1.0) : (depths.Min() + inset, depths.Max() - inset);
            if (hi >= lo) return [.. Spread(across.Mode == "fill" ? FillCount(hi - lo, across.Step) : across.Count, lo, hi).Select(x => x + across.Offset)];
        }
        // At a step, centred on the plane (or its offset off it).
        return Enumerable.Range(0, across.Count).Select(k => across.Offset + (k - (across.Count - 1) / 2.0) * across.Step).ToList();
    }

    /// <summary>
    /// The bar's copies in space: its drawn chain on its view's plane, each at its depth and in-plane array place. The
    /// chain is the drawing's (<paramref name="sample"/> may take the arcs coarser); a dot is a point, or with
    /// <paramref name="dotsAlong"/> its length run along the view's direction (a bar seen end on, as a body).
    /// </summary>
    public static List<Vec3[]> Bars(IModelView m, IServices? services, Func<string, ElementGeometry?>? geometry, Entity e, RebarSettings st,
        Func<IReadOnlyList<Seg>, List<Vec2>>? sample = null, bool dotsAlong = false)
    {
        var view = Views.Find(m, e.Str("viewId") ?? "");
        if (FrameOf(m, services, view) is not { } frame) return [];
        var s = Rebars.SpecOf(e);
        var at = Rebars.At(e);
        var chain = s.Shape == "dot" ? [at] : (sample ?? RebarShapes.Chain)(RebarShapes.Segments(s).Select(x => RebarShapes.Place(s, at, x)).ToList());
        if (chain.Count == 0) return [];
        var half = dotsAlong && s.Shape == "dot" ? s["length"] / 2 : 0;
        var (nx, dx, ny, dy) = Rebars.Array(e);
        var spread = SpreadOffsets(m, e, st);
        var o = new List<Vec3[]>();
        foreach (var depth in Depths(m, geometry, e, frame, st))
            foreach (var shift in spread)
            for (var ix = 0; ix < nx; ix++)
                for (var iy = 0; iy < ny; iy++)
                {
                    var off = new Vec2(ix * dx, iy * dy) + shift;
                    Vec3 P(Vec2 p, double along) => frame.Origin + frame.Right * (p.X + off.X) + frame.Up * (p.Y + off.Y) + frame.Dir * (depth + along);
                    o.Add(half > 0 ? [P(chain[0], -half), P(chain[0], half)] : [.. chain.Select(p => P(p, 0))]);
                }
        return o;
    }

    /// <summary>A copy of a bar put in another view to show it there (<c>duplicateAs</c>): it stands for its original, already in space.</summary>
    public static bool IsCopy(Entity e) => e.Str("original") != null;

    /// <summary>Whether a view shows bars in space at all (sections; plans and elevations only the structure's), how deep it sees, and whether it is a plan (no depth: its storey's).</summary>
    public static bool Shows(ViewContext c, out double limit, out bool plan)
    {
        var kind = c.View.Str("kind") ?? "plan";
        plan = kind == "plan";
        limit = kind == "section" ? c.View.NumOrNull("depth") ?? (AcrossSections.Is(c.View) ? c.View.NumOrNull("margin") ?? AcrossSections.DefaultMargin : double.PositiveInfinity) : double.PositiveInfinity;
        if (kind is "plan" or "elevation" && !string.Equals(c.View.Str("discipline"), "Structure", StringComparison.OrdinalIgnoreCase)) return false;
        return kind is "plan" or "elevation" or "section";
    }

    /// <summary>
    /// Bars in space as a view sees them: each segment within the view's depth drawn along; the point where a segment
    /// pierces the view's plane a dot; a segment that comes to a point (seen end on) a dot too.
    /// </summary>
    public static (List<Vec2> Dots, List<(Vec2 A, Vec2 B)> Lines) Project(ViewContext c, IEnumerable<Vec3[]> bars, double limit, bool plan)
    {
        var dots = new List<Vec2>();
        var lines = new List<(Vec2 A, Vec2 B)>();
        foreach (var bar in bars)
            for (var i = 0; i + 1 < bar.Length; i++)
            {
                var (p, q) = (bar[i], bar[i + 1]);
                var (dp, dq) = (c.Frame.Depth(p), c.Frame.Depth(q));
                if (!plan && (dp < -1e-9) != (dq < -1e-9) && Math.Abs(dq - dp) > 1e-12)
                {
                    var t = dp / (dp - dq);
                    dots.Add(c.Map(p + (q - p) * t));
                    continue;
                }
                if (!plan && (dp < -1e-9 || dp > limit + 1e-9) && (dq < -1e-9 || dq > limit + 1e-9)) continue;
                var (a, b) = (c.Map(p), c.Map(q));
                if ((b - a).Length < 1e-6) dots.Add(a); else lines.Add((a, b));
            }
        return (dots, lines);
    }

    /// <summary>The dots and lines of one group of bars drawn, in the diameter's colour (returned, for the label drawn later with the view's others).</summary>
    public static string Draw(ViewMark mk, ViewContext c, RebarSettings st, List<Vec2> dots, List<(Vec2 A, Vec2 B)> lines, double d, string layer)
    {
        var color = st.ColorByDiameter ? RebarShapes.ColorOf(d) : "#000000";
        var width = Math.Max(0.25, d * 1000 / c.Scale);
        foreach (var p in dots)
        {
            var circle = ViewMark.Circle(p, Math.Max(d / 2, 0.6 * c.Mm), 24);
            mk.Fills.Add(([circle], color));
            mk.Polyline(circle, true, layer, 0.18, color);
        }
        foreach (var (a, b) in lines) mk.Line(a, b, layer, width, color);
        mk.Snaps.AddRange(dots);
        return color;
    }

    /// <summary>
    /// The bars drawn on other views, as this view sees them (<see cref="Project"/>), each with its label and mark asked of the view's labels
    /// (the mark the bar's, keyed <c>projection</c>); a bar's own view draws it itself.
    /// </summary>
    /// <remarks>
    /// A plan draws only its own storey's bars (forum topic 174, decision 728), as it draws the types' stirrups: a bar in a host
    /// (a footing, a beam) when the host is on the plan's storey; a bar with none when some of it lies within the plan's view
    /// range (from its depth up to its top). A bar is left out with its host when the view hides the host (its category, a
    /// filter, Hide in view), or by its own subcategory (<paramref name="hidden"/>).
    /// </remarks>
    public static IEnumerable<ViewMark> Marks(ViewContext c, RebarSettings st, List<LabelRequest> labels, Func<Entity, bool>? hidden = null)
    {
        var m = c.Model;
        if (!Shows(c, out var limit, out var plan)) yield break;
        var hiddenLayers = (c.View.Attrs["hiddenLayers"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        var storey = c.View.Str("storeyId");
        var range = plan ? Views.Range(m, c.View) : null;
        foreach (var e in m.OfClass(Rebars.Class))
        {
            if (e.Str("viewId") == c.View.Id || IsCopy(e)) continue;
            var s = Rebars.SpecOf(e);
            var layer = e.Str("layer") ?? RebarShapes.Def(s.Shape).Layer;
            if (hiddenLayers.Contains(layer) || hidden?.Invoke(e) == true) continue;
            var host = m.Get(e.Str("host") ?? "");
            if (host != null && hidden?.Invoke(host) == true) continue;
            if (plan && host != null && Spatial.StoreyOf(m, host.Id)?.Id != storey) continue;
            var bars = Bars(m, c.Services, c.Geometry, e, st);
            if (bars.Count == 0) continue;
            if (plan && host == null && range != null && !bars.Any(b => b.Any(p => p.Z >= (range.Depth ?? double.NegativeInfinity) - 1e-6 && p.Z <= (range.Top ?? double.PositiveInfinity) + 1e-6))) continue;
            var (dots, lines) = Project(c, bars, limit, plan);
            if (dots.Count == 0 && lines.Count == 0) continue;
            var mk = new ViewMark($"{e.Id}:projection");
            var color = Draw(mk, c, st, dots, lines, s.Diameter, layer);
            var style = LabelStyle.Resolve("bars", st, element: RebarLabels.StyleOf(e));
            var text = style.Text(RebarLabels.FactsOf(e, s, st, Rebars.PiecesIn(m, c.Services, c.Geometry, e, st).ToString(CultureInfo.InvariantCulture)), st.Notation);
            labels.Add(new LabelRequest(mk, e.Id, "projection", style, text, Rebars.Mark(e), color, lines, dots, RebarLabels.AlongOf(lines), RebarLabels.PlacedOn(c.View, e.Id, "projection")) { MarkText = RebarMarks.TextOf(st, e) });
            yield return mk;
        }
        // The free bars of the model (decision 1426): the view draws their bodies from LOD 300; here their labels, by the bars' style,
        // beside where the view sees them (a plan its own storey's), placed and dragged as any generated label (key "model"). A set
        // (decision 3480-3482) is labelled by the free sets' style; seen face on, from the copies its display shows (the others are not
        // drawn: RebarDisplay.PartFilter), marked by a string from its first bar to its last across their middles, „4Ø16/120”.
        if (ViewDetail.Of(m, c.View) < PlanDetail.Lod300) yield break;
        var axes = (c.Frame.Right, c.Frame.Up);
        foreach (var e in FreeBars.Of(m))
        {
            if (hidden?.Invoke(e) == true) continue;
            var host = m.Get(e.Str("host") ?? "");
            if (host != null && hidden?.Invoke(host) == true) continue;
            if (plan && Spatial.StoreyOf(m, e.Id)?.Id != storey) continue;
            FreeBarShape shape;
            try { shape = FreeBars.ShapeOf(m, e); } catch (CommandException) { continue; }
            var chain = FreeBars.Chain(shape.Centreline);
            var copies = FreeBars.Copies(e, shape);
            var kind = RebarDisplay.FreeKind(e);
            var shown = kind == "freeSets" ? RebarDisplay.ShownCopies(shape, copies, RebarDisplay.Of(e, kind, st, c.View), axes.Right, axes.Up) : null;
            var faceOn = copies.Count > 1 && RebarDisplay.FaceOn(shape.Nominal, copies, axes.Right, axes.Up);
            var drawn = shown != null ? shown.Select(k => copies[k]) : copies;
            var (dots, lines) = Project(c, drawn.Select(o => chain.Select(o.Apply).ToArray()), limit, plan);
            if (dots.Count == 0 && lines.Count == 0) continue;
            var mk = new ViewMark($"{e.Id}:model");
            var d = e.NumOrNull("diameter") ?? 0.012;
            var steel = e.Str("steel") ?? st.Steel;
            var style = LabelStyle.Resolve(kind, st, element: RebarLabels.StyleOf(e));
            var step = copies.Count > 1 ? RebarShapes.Mm(e.Num("spacing", 0) > 0 ? e.Num("spacing", 0) : (copies[^1].By - copies[0].By).Length / (copies.Count - 1)) : null;
            var text = style.Text(new LabelFacts(copies.Count.ToString(CultureInfo.InvariantCulture), d, step, shape.NominalLength, RebarMarks.TextOf(st, e), steel, Symbol: st.SymbolOf(steel)), st.Notation);
            var color = st.ColorByDiameter ? RebarShapes.ColorOf(d) : "#000000";
            LabelString? path = null;
            if (faceOn)
            {
                // Across the bars at their middle (half their developed length along), from the first copy to the last.
                var mid = MidOf(chain);
                var (p0, p1) = (c.Map(copies[0].Apply(mid)), c.Map(copies[^1].Apply(mid)));
                if ((p1 - p0).Length > 1e-6) path = new LabelString(new PathCurve(p0, p1, 0), [], 0, 0);
            }
            labels.Add(new LabelRequest(mk, e.Id, "model", style, text, Rebars.Mark(e), color, lines, path == null ? dots : [], RebarLabels.AlongOf(lines), RebarLabels.PlacedOn(c.View, e.Id, "model"))
            { MarkText = RebarMarks.TextOf(st, e), String = path });
            if (shown != null) mk.Data = new JsonObject { ["shown"] = new JsonArray([.. shown.Select(k => (JsonNode)k)]), ["bars"] = copies.Count };
            yield return mk;
        }
    }

    /// <summary>The point half way along a chain of points (by length).</summary>
    public static Vec3 MidOf(IReadOnlyList<Vec3> chain)
    {
        if (chain.Count == 1) return chain[0];
        var total = 0.0;
        for (var i = 0; i + 1 < chain.Count; i++) total += (chain[i + 1] - chain[i]).Length;
        var half = total / 2;
        for (var i = 0; i + 1 < chain.Count; i++)
        {
            var l = (chain[i + 1] - chain[i]).Length;
            if (half <= l || i + 2 == chain.Count) return l < 1e-12 ? chain[i] : chain[i] + (chain[i + 1] - chain[i]) * Math.Clamp(half / l, 0, 1);
            half -= l;
        }
        return chain[0];
    }
}
