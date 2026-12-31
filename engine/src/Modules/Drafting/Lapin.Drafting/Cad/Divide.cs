using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// DIVIDE and MEASURE along a drafted shape, as CAD's (in-app report #258, decisions 2200–2202): marks at equal parts (a count) or
/// at a fixed distance, along a line, a polyline (its arc sides as arcs), an arc, a circle, an ellipse or a spline. A mark is a
/// small circle on the view (its centre snaps as a centre does), or a symbol placed there, turned along the shape when asked.
/// Lines, polylines, circles and arcs are measured exactly; ellipses and splines along their chords by the one rule
/// (<see cref="Chords"/>: within a millimetre).
/// </summary>
public static class Divide
{
    /// <summary>A piece of a shape walked from its start: its length, and the point at a length along it.</summary>
    readonly record struct Run(double Length, Func<double, Vec2> At);

    /// <summary>Whether the shape closes on itself (a mark at its start then, none at its end, which is the same point).</summary>
    public static bool Closes(Shape s) => s switch
    {
        Circle => true,
        Polyline p => p.Closed,
        Ellipse e => e.Whole,
        Spline sp => sp.Closed,
        _ => false,
    };

    static List<Run> Runs(Shape s)
    {
        static Run Seg(Vec2 a, Vec2 b) => new((b - a).Length, t => (b - a).Length < 1e-15 ? a : a + (b - a) * (t / (b - a).Length));
        static Run Bent(Vec2 c, double r, double from, double sweep) =>
            new(r * Math.Abs(sweep), t => { var ang = from + Math.Sign(sweep) * t / r; return c + new Vec2(Math.Cos(ang), Math.Sin(ang)) * r; });
        static List<Run> Chain(IReadOnlyList<Vec2> pts) => [.. Enumerable.Range(0, Math.Max(0, pts.Count - 1)).Select(i => Seg(pts[i], pts[i + 1]))];
        switch (s)
        {
            case Line l: return [Seg(l.A, l.B)];
            case Polyline p:
                return [.. Enumerable.Range(0, p.SideCount).Select(i =>
                {
                    var (a, b) = p.Side(i);
                    var bulge = p.BulgeOf(i);
                    if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return Seg(a, b);
                    var (c, r, from, sweep) = Bulge.Arc(a, b, bulge);
                    return Bent(c, r, from, sweep);
                })];
            case Circle c: return [Bent(c.C, c.R, 0, 2 * Math.PI)];
            case Arc a: return [Bent(a.C, a.R, a.Start, a.Sweep)];
            case Ellipse e: return Chain(e.Points());
            case Spline sp: return Chain(sp.Points());
        }
        return [];
    }

    /// <summary>The point at a length along the runs (clamped to their ends), and the direction the shape goes there (radians).</summary>
    static (Vec2 At, double Angle) Walk(List<Run> runs, double d)
    {
        var total = runs.Sum(r => r.Length);
        d = Math.Clamp(d, 0, total);
        for (var i = 0; i < runs.Count; i++)
        {
            var r = runs[i];
            if (d > r.Length + 1e-12 && i < runs.Count - 1) { d -= r.Length; continue; }
            var t = Math.Clamp(d, 0, r.Length);
            var p = r.At(t);
            // Its direction: a short step on along the run (back from its end).
            var h = Math.Min(1e-6, r.Length / 4);
            var (q0, q1) = t + h <= r.Length ? (p, r.At(t + h)) : (r.At(Math.Max(0, t - h)), p);
            var dir = q1 - q0;
            return (p, dir.Length < 1e-18 ? 0 : Math.Atan2(dir.Y, dir.X));
        }
        return (runs.Count > 0 ? runs[^1].At(runs[^1].Length) : new Vec2(0, 0), 0);
    }

    /// <summary>
    /// The marks along a shape: <paramref name="count"/> equal parts (count − 1 marks on an open shape, between its ends; count on
    /// a closed one, its start the first), or every <paramref name="step"/> from its start (from its end when <paramref name="reversed"/>),
    /// none on its ends. Each with the direction the shape goes there (from the end measured from).
    /// </summary>
    public static List<(Vec2 At, double Angle)> Marks(Shape s, int? count, double? step, bool reversed = false)
    {
        var runs = Runs(s);
        var (lengths, total) = Lengths(s, runs, count, step);
        return [.. lengths.Select(l =>
        {
            if (!reversed) return Walk(runs, l);
            var (p, a) = Walk(runs, total - l);
            return (p, a + Math.PI);
        })];
    }

    /// <summary>The lengths along the shape where the marks go, from the end measured from, and the shape's whole length.</summary>
    static (List<double> Lengths, double Total) Lengths(Shape s, List<Run> runs, int? count, double? step)
    {
        var total = runs.Sum(r => r.Length);
        if (total < 1e-9) throw new CommandException("The shape has no length.");
        var closes = Closes(s);
        var lengths = new List<double>();
        if (count is { } n)
        {
            if (n < 2) throw new CommandException("Divide into 2 parts or more.");
            for (var k = closes ? 0 : 1; k < n; k++) lengths.Add(total * k / n);
        }
        else if (step is { } d)
        {
            if (!(d > 1e-9)) throw new CommandException("The distance must be above 0.");
            if (d >= total - 1e-9) throw new CommandException("The distance is as long as the shape or longer: no mark fits on it.");
            for (var k = 1; k * d < total - 1e-9; k++) lengths.Add(k * d);
        }
        else throw new CommandException("Divide into how many parts, or measure by what distance?");
        if (lengths.Count > MaxMarks) throw new CommandException($"That makes {lengths.Count} marks: at most {MaxMarks} at once.");
        return (lengths, total);
    }

    /// <summary>
    /// The shape cut into segments at the marks' lengths (forum topic 654), in the order they are measured: a line into lines, an
    /// arc into arcs of its circle, a circle into arcs that make it up from its right-hand point anticlockwise, an ellipse into
    /// elliptical arcs, a polyline into open polylines (its arc sides kept as arcs, a side a cut falls in cut in two), each piece
    /// running the way the shape did. Exact: the pieces are the shape's own curves (an ellipse's cuts found along its chords by
    /// the one rule, within a millimetre of equal lengths, as its marks are). A spline is refused: the curve through its points is
    /// worked out from all of them, so a piece of it is no spline through points of its own.
    /// </summary>
    public static List<Shape> Pieces(Shape s, int? count, double? step, bool reversed = false)
    {
        if (s is Spline) throw new CommandException("A spline cannot be cut into segments exactly: its curve is worked out through all its points, and a piece of it would be another curve. Divide and Measure along can still place marks on it.");
        var runs = Runs(s);
        var (lengths, total) = Lengths(s, runs, count, step);
        // The cuts from the start, its ends included (a closed shape's start is one of them already when divided into parts).
        var cuts = lengths.Select(l => reversed ? total - l : l).Append(0).Append(total).Order().ToList();
        var bounds = new List<double>();
        foreach (var c in cuts) if (bounds.Count == 0 || c - bounds[^1] > 1e-9) bounds.Add(c);
        if (bounds[^1] < total - 1e-9) bounds.Add(total); else bounds[^1] = total;
        var pieces = new List<Shape>();
        for (var i = 0; i + 1 < bounds.Count; i++) pieces.Add(Piece(s, runs, bounds[i], bounds[i + 1]));
        if (reversed) pieces.Reverse();
        return pieces;
    }

    /// <summary>The piece of a shape between two lengths along it from its start.</summary>
    static Shape Piece(Shape s, List<Run> runs, double from, double to)
    {
        switch (s)
        {
            case Line l:
            {
                var len = (l.B - l.A).Length;
                return new Line(l.A + (l.B - l.A) * (from / len), l.A + (l.B - l.A) * (to / len));
            }
            case Arc a: return new Arc(a.C, a.R, Geo.NormAngle(a.Start + from / a.R), Geo.NormAngle(a.Start + to / a.R));
            case Circle c: return new Arc(c.C, c.R, Geo.NormAngle(from / c.R), Geo.NormAngle(to / c.R));
            case Polyline p: return Ops.SubPath(p, PathParam(runs, from), PathParam(runs, to));
            case Ellipse e:
            {
                var (t0, t1) = (EllipseParam(e, runs, from), EllipseParam(e, runs, to));
                return e with { Start = Geo.NormAngle(t0), End = Geo.NormAngle(t1) };
            }
        }
        throw new CommandException("Only lines, polylines, arcs, circles and ellipses are cut into segments.");
    }

    /// <summary>A length along a polyline as its path parameter: the side's index and how far along it (of its turn when it bends).</summary>
    static double PathParam(List<Run> sides, double d)
    {
        var at = 0.0;
        for (var i = 0; i < sides.Count; i++)
        {
            var len = sides[i].Length;
            if (len < 1e-15) { at += len; continue; }
            if (d <= at + len + 1e-12 || i == sides.Count - 1) return i + Math.Clamp((d - at) / len, 0, 1);
            at += len;
        }
        return sides.Count;
    }

    /// <summary>A length along an ellipse (along its chords, laid uniformly in its parameter by the one rule) as its parameter.</summary>
    static double EllipseParam(Ellipse e, List<Run> chords, double d)
    {
        var (from, sweep) = (e.Whole ? 0 : e.Start, e.Sweep);
        var n = chords.Count;
        var at = 0.0;
        for (var k = 0; k < n; k++)
        {
            var len = chords[k].Length;
            if (d <= at + len + 1e-12 || k == n - 1) return from + sweep * (k + (len < 1e-15 ? 0 : Math.Clamp((d - at) / len, 0, 1))) / n;
            at += len;
        }
        return from + sweep;
    }

    /// <summary>How many marks one command makes, at most.</summary>
    public const int MaxMarks = 10000;

    /// <summary>A mark's circle on paper (mm), as CAD's point size: 1 mm by default.</summary>
    public const double DefaultSizeMm = 1, MinSizeMm = 0.1, MaxSizeMm = 20;

    /// <summary>
    /// <c>drafting.divide</c>: {id, count | distance, from?: [x, y] (measured from the end nearest it), size? (the circle's radius in
    /// paper mm), symbolId? or symbol? (a symbol's name: placed at each mark), align? (the symbol turned along the shape), layer?,
    /// split? (the shape cut into segments there, forum topic 654), marks? (true by default, false by default when split)}
    /// → {ids (the marks), pieces (the segments, the first the shape's own entity), points, length}. The marks go on the shape's
    /// view, on the layer given or the shape's own; the segments keep the shape's layer, pen, colour, line type, group and view,
    /// as Explode's pieces do. One undo step.
    /// </summary>
    public static JsonObject Execute(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var split = a["split"] is JsonValue spv && spv.TryGetValue<bool>(out var sb) && sb;
        var withMarks = a["marks"] is JsonValue mv && mv.TryGetValue<bool>(out var mb) ? mb : !split;
        if (!split && !withMarks) throw new CommandException("Place marks, cut the shape into segments, or both.");
        var e = Drafts.Require(m, (string?)a["id"], editable: split);
        if (e.Attrs["hatch"] != null) throw new CommandException($"„{e.Name}” is a hatch: pick a line, a polyline, an arc, a circle, an ellipse or a spline.");
        var shape = Drafts.ShapeOf(e) ?? throw new CommandException($"„{e.Name}” is not a drafted shape.");
        var viewId = e.Str("viewId") ?? throw new CommandException("The shape is on no view.");
        var view = Views.Find(m, viewId) ?? throw new CommandException("There is no such view.");
        int? count = null;
        double? step = null;
        if (a["count"] != null)
            count = Json.Number(a["count"]) is { } c && c == Math.Floor(c) && c >= 2 && c <= 32767 ? (int)c : throw new CommandException("Divide into 2 to 32767 parts.");
        else if (a["distance"] != null)
            step = Json.Number(a["distance"]) is { } d && d > 0 ? d : throw new CommandException("The distance must be above 0.");
        // MEASURE starts at the end nearest the point the shape was picked at, as CAD's (a closed shape at its start).
        var reversed = false;
        if (step != null && !Closes(shape) && a["from"] is JsonArray fa && fa.Count >= 2 && Json.Number(fa[0]) is { } fx && Json.Number(fa[1]) is { } fy)
        {
            var runs = Runs(shape);
            var start = Walk(runs, 0).At;
            var end = Walk(runs, runs.Sum(r => r.Length)).At;
            var f = new Vec2(fx, fy);
            reversed = (f - end).Length < (f - start).Length;
        }
        // The segments first, so a spline is refused before anything is made.
        var pieces = split ? Pieces(shape, count, step, reversed) : null;
        var marks = Marks(shape, count, step, reversed);
        var ids = new JsonArray();
        if (withMarks)
        {
            var layer = (string?)a["layer"] is { Length: > 0 } ln ? ln : e.Str("layer") ?? "0";
            if (Drafts.Layers(m).All(l => l.Name != layer)) throw new CommandException($"There is no layer „{layer}”.");
            if (Drafts.LayerOf(m, layer).Held) throw new CommandException($"The layer „{layer}” is locked.");
            var symbolId = SymbolOf(m, a);
            var align = a["align"] is JsonValue av && av.TryGetValue<bool>(out var ab) && ab;
            var mm = (view.NumOrNull("scale") ?? 100) / 1000;
            var sizeMm = a["size"] is null ? DefaultSizeMm
                : Json.Number(a["size"]) is { } sz && sz >= MinSizeMm && sz <= MaxSizeMm ? sz : throw new CommandException($"A mark is {MinSizeMm}–{MaxSizeMm} mm on paper.");
            // Cut too: an ellipse's marks on its pieces' ends, on the curve (its own marks lie on its chords, within a millimetre).
            List<(Vec2 At, double Angle)> places = pieces != null && shape is Ellipse
                ? [.. marks.Select((x, i) => (At: PieceEnd(pieces, i, reversed || (count != null && Closes(shape))), x.Angle))]
                : marks;
            foreach (var (at, angle) in places)
            {
                if (symbolId != null)
                {
                    var attrs = new JsonObject { ["symbolId"] = symbolId, ["layer"] = layer, ["viewId"] = viewId, ["at"] = new JsonArray(at.X, at.Y) };
                    if (align) attrs["angle"] = Math.Round(((angle * 180 / Math.PI % 360) + 360) % 360, 9);
                    var s = new Entity(ctx.NewId(), IfcClass.Annotation, Symbols.NameOf(m, symbolId) ?? "Symbol", attrs, SymbolInstances.Predefined);
                    ctx.Add(s);
                    ids.Add((JsonNode)s.Id);
                }
                else ids.Add((JsonNode)Drafts.Add(ctx, viewId, layer, new Circle(at, sizeMm * mm)).Id);
            }
        }
        var made = pieces != null ? Cut(ctx, e, shape, pieces) : [];
        return new JsonObject
        {
            ["ids"] = ids,
            ["pieces"] = new JsonArray([.. made.Select(x => (JsonNode)x)]),
            ["points"] = new JsonArray([.. marks.Select(x => (JsonNode)new JsonArray(x.At.X, x.At.Y))]),
            ["length"] = Geo.Length(shape),
        };
    }

    /// <summary>
    /// Where mark i lies on the pieces: the end of piece i when measured from the start, the start of piece i when measured from
    /// the other end (the pieces then go from it), or when a closed shape's first mark is at its start (divided into parts).
    /// </summary>
    static Vec2 PieceEnd(List<Shape> pieces, int i, bool atStarts) => atStarts ? Start(pieces[i]) : End(pieces[i]);

    static Vec2 Start(Shape s) => s switch { Ellipse e => e.At(e.Start), Arc a => a.At(a.Start), Line l => l.A, Polyline p => p.Pts[0], _ => new Vec2(0, 0) };
    static Vec2 End(Shape s) => s switch { Ellipse e => e.At(e.End), Arc a => a.At(a.End), Line l => l.B, Polyline p => p.Pts[^1], _ => new Vec2(0, 0) };

    /// <summary>
    /// The shape replaced by its pieces, as Explode does it: each a drafted shape of its own with the shape's attributes (layer,
    /// pen, colour, line type, role, view; a line's or polyline's heights cut with it, its hidden sides kept on the sides they came
    /// from), in the group the shape was in; the first keeps the shape's entity and id, the others are new. A piece is open, so
    /// a fill, a cloud and the measures written on it are left off.
    /// </summary>
    static List<string> Cut(ICommandContext ctx, Entity e, Shape shape, List<Shape> pieces)
    {
        var view = e.Str("viewId") ?? "";
        var group = Groups.Of(ctx.Model, e.Id);
        var heights = e.Attrs["heights"] is JsonArray ha ? ha.Select(z => Json.Number(z) ?? 0).ToList() : null;
        var hidden = DraftEdges.Hidden(e, shape);
        var made = new List<string>();
        var more = new List<string>();
        for (var k = 0; k < pieces.Count; k++)
        {
            var piece = pieces[k];
            var attrs = e.CloneAttrs();
            attrs["shape"] = piece.ToJson();
            attrs.Remove(Drafts.InfillKey);
            attrs.Remove(DraftEdges.Key);
            attrs.Remove(DraftMeasures.Key);
            attrs.Remove("cloud");
            attrs.Remove("heights");
            if (heights != null && HeightsOf(shape, piece, heights) is { } zs) attrs["heights"] = new JsonArray([.. zs.Select(z => (JsonNode)Math.Round(z, 9))]);
            if (hidden.Count > 0 && shape is Polyline sp && piece is Polyline pp)
                DraftEdges.Write(attrs, Enumerable.Range(0, pp.SideCount).Where(j => hidden.Contains(SourceSide(sp, pp, j))));
            var name = Drafts.UniqueName(ctx.Model, view, piece switch { Line => "Line", Arc => "Arc", Ellipse => "Elliptical arc", _ => "Polyline" });
            if (k == 0) { ctx.Replace(e.With(name: name, attrs: attrs)); made.Add(e.Id); }
            else
            {
                var entity = new Entity(ctx.NewId(), IfcClass.Annotation, name, attrs, Drafts.Predefined);
                ctx.Add(entity);
                more.Add(entity.Id);
                made.Add(entity.Id);
            }
        }
        if (group != null && more.Count > 0) ctx.RelateAll(Groups.Rel, group.Id, more);
        return made;
    }

    /// <summary>The side of the polyline a piece's side j was cut from: the one its middle lies on.</summary>
    static int SourceSide(Polyline whole, Polyline piece, int j)
    {
        var (a, b) = piece.Side(j);
        var mid = Bulge.Middle(a, b, piece.BulgeOf(j));
        return Enumerable.Range(0, whole.SideCount).MinBy(i => Geo.NearestOnPrim(Geo.SidePrim(whole, i), mid).Dist);
    }

    /// <summary>A piece's heights, one a vertex, from the shape's (a line's two, a polyline's one a vertex), along each side by how far along it; null for other shapes.</summary>
    static List<double>? HeightsOf(Shape shape, Shape piece, List<double> zs)
    {
        switch (shape, piece)
        {
            case (Line l, Line p) when zs.Count >= 2:
            {
                var len = (l.B - l.A).Length;
                double Z(Vec2 q) => len < 1e-15 ? zs[0] : zs[0] + (zs[1] - zs[0]) * Math.Clamp(Vec2.Dot(q - l.A, l.B - l.A) / (len * len), 0, 1);
                return [Z(p.A), Z(p.B)];
            }
            case (Polyline w, Polyline p) when zs.Count >= w.Pts.Count || (w.Closed && zs.Count == w.Pts.Count - 1):
            {
                double Z(Vec2 q)
                {
                    var i = Enumerable.Range(0, w.SideCount).MinBy(s => Geo.NearestOnPrim(Geo.SidePrim(w, s), q).Dist);
                    var (a, b) = w.Side(i);
                    var len = Bulge.Length(a, b, w.BulgeOf(i));
                    var f = len < 1e-15 ? 0 : Math.Clamp(AlongSide(w, i, q) / len, 0, 1);
                    var (za, zb) = (zs[i % zs.Count], zs[(i + 1) % w.Pts.Count % zs.Count]);
                    return za + (zb - za) * f;
                }
                return [.. p.Pts.Select(Z)];
            }
        }
        return null;
    }

    /// <summary>How far along side i of a polyline a point on it lies (along its arc when it bends).</summary>
    static double AlongSide(Polyline p, int i, Vec2 q)
    {
        var (a, b) = p.Side(i);
        var bulge = p.BulgeOf(i);
        if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return (q - a).Length;
        var (c, r, from, sweep) = Bulge.Arc(a, b, bulge);
        var ang = Math.Atan2(q.Y - c.Y, q.X - c.X);
        var rel = sweep > 0 ? Geo.NormAngle(ang - from) : Geo.NormAngle(from - ang);
        if (rel > Math.Abs(sweep)) rel = rel - Math.Abs(sweep) < 2 * Math.PI - rel ? Math.Abs(sweep) : 0;
        return rel * r;
    }

    /// <summary>The symbol asked for, by its id or its name (Lapin's own and the project's), or null for circles.</summary>
    static string? SymbolOf(IModelView m, JsonObject a)
    {
        if ((string?)a["symbolId"] is { Length: > 0 } sid)
            return Symbols.DefOf(m, sid) != null ? sid : throw new CommandException("There is no such symbol.");
        if ((string?)a["symbol"] is not { Length: > 0 } name) return null;
        name = name.Trim();
        return m.OfClass(Symbols.Class).FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
            ?? BuiltinSymbols.All.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase))?.Id
            ?? throw new CommandException($"There is no symbol „{name}”.");
    }
}
