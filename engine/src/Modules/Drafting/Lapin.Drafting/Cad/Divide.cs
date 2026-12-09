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
        return [.. lengths.Select(l =>
        {
            if (!reversed) return Walk(runs, l);
            var (p, a) = Walk(runs, total - l);
            return (p, a + Math.PI);
        })];
    }

    /// <summary>How many marks one command makes, at most.</summary>
    public const int MaxMarks = 10000;

    /// <summary>A mark's circle on paper (mm), as CAD's point size: 1 mm by default.</summary>
    public const double DefaultSizeMm = 1, MinSizeMm = 0.1, MaxSizeMm = 20;

    /// <summary>
    /// <c>drafting.divide</c>: {id, count | distance, from?: [x, y] (measured from the end nearest it), size? (the circle's radius in
    /// paper mm), symbolId? or symbol? (a symbol's name: placed at each mark), align? (the symbol turned along the shape), layer?}
    /// → {ids, points, length}. The marks go on the shape's view, on the layer given or the shape's own; one undo step.
    /// </summary>
    public static JsonObject Execute(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var e = Drafts.Require(m, (string?)a["id"], editable: false);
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
        var marks = Marks(shape, count, step, reversed);
        var layer = (string?)a["layer"] is { Length: > 0 } ln ? ln : e.Str("layer") ?? "0";
        if (Drafts.Layers(m).All(l => l.Name != layer)) throw new CommandException($"There is no layer „{layer}”.");
        if (Drafts.LayerOf(m, layer).Held) throw new CommandException($"The layer „{layer}” is locked.");
        var symbolId = SymbolOf(m, a);
        var align = a["align"] is JsonValue av && av.TryGetValue<bool>(out var ab) && ab;
        var mm = (view.NumOrNull("scale") ?? 100) / 1000;
        var sizeMm = a["size"] is null ? DefaultSizeMm
            : Json.Number(a["size"]) is { } sz && sz >= MinSizeMm && sz <= MaxSizeMm ? sz : throw new CommandException($"A mark is {MinSizeMm}–{MaxSizeMm} mm on paper.");
        var ids = new JsonArray();
        foreach (var (at, angle) in marks)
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
        return new JsonObject
        {
            ["ids"] = ids,
            ["points"] = new JsonArray([.. marks.Select(x => (JsonNode)new JsonArray(x.At.X, x.At.Y))]),
            ["length"] = Geo.Length(shape),
        };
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
