using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A part sketch's closed outlines, what a body is pushed from (decision 520): a closed polyline, a circle, or a closed chain of the
/// sketch's lines, arcs and open polylines meeting end to end (within <see cref="Join"/>, in any order and either direction). Curved
/// edges are faceted by <see cref="Chords"/>, the one rule for every curve, so a body's volume is the faceted outline's.
/// </summary>
public static partial class PartSketches
{
    /// <summary>How near (m) two ends are to be one corner of a chain.</summary>
    public const double Join = 1e-6;

    /// <summary>A closed outline of a sketch: the shapes it is made of (in the order walked) and its corners, faceted.</summary>
    internal sealed record Loop(List<string> Ids, List<Vec2> Ring);

    static List<Vec2> CircleRing(Circle c)
    {
        var n = Chords.Circle(c.R);
        return [.. Enumerable.Range(0, n).Select(k => c.C + new Vec2(Math.Cos(2 * Math.PI * k / n), Math.Sin(2 * Math.PI * k / n)) * c.R)];
    }

    /// <summary>An arc's points from its start to its end, by <see cref="Chords"/>, its ends exact.</summary>
    static List<Vec2> ArcPoints(Arc a)
    {
        var sweep = a.Sweep;
        var n = Chords.Count(a.R, sweep);
        var o = new List<Vec2> { a.At(a.Start) };
        for (var k = 1; k < n; k++) o.Add(a.At(a.Start + sweep * k / n));
        o.Add(a.At(a.End));
        return o;
    }

    static bool Near(Vec2 p, Vec2 q) => Math.Abs(p.X - q.X) <= Join && Math.Abs(p.Y - q.Y) <= Join;

    /// <summary>
    /// A sketch's closed outlines, in the order of their first shape in the sketch: each closed polyline and circle on its own, and
    /// the chains its lines, arcs and open polylines close end to end. A chain is walked from the first shape not yet in one, each
    /// step taking the first shape (in the sketch's order) whose end meets the last; a shape is in one chain at most. A branching
    /// chain may so miss a loop a search would find: draw such outlines as separate shapes.
    /// </summary>
    internal static List<Loop> Loops(IReadOnlyList<(string Id, Shape Shape)> shapes)
    {
        var found = new List<(int Order, Loop Loop)>();
        var pieces = new List<(int Order, string Id, List<Vec2> Pts)>();
        for (var i = 0; i < shapes.Count; i++)
        {
            var (id, s) = shapes[i];
            switch (s)
            {
                case Polyline { Closed: true } p when p.Pts.Count >= 3 || p.HasArcs: found.Add((i, new Loop([id], [.. p.Flat().Pts]))); break;
                case Circle c: found.Add((i, new Loop([id], CircleRing(c)))); break;
                case Ellipse { Whole: true } or Spline { Closed: true }: found.Add((i, new Loop([id], [.. Geo.Polylines(s)[0].SkipLast(1)]))); break;
                case Spline sp: pieces.Add((i, id, sp.Points())); break;
                case Line l when !Near(l.A, l.B): pieces.Add((i, id, [l.A, l.B])); break;
                case Arc a when a.Sweep > 1e-9: pieces.Add((i, id, ArcPoints(a))); break;
                case Polyline { Closed: false } p when p.Pts.Count >= 2: pieces.Add((i, id, [.. p.Flat().Pts])); break;
            }
        }
        var used = new bool[pieces.Count];
        for (var first = 0; first < pieces.Count; first++)
        {
            if (used[first]) continue;
            var chain = new List<int> { first };
            var ring = new List<Vec2>(pieces[first].Pts);
            var start = ring[0];
            var closed = false;
            while (true)
            {
                if (ring.Count >= 4 && Near(ring[^1], start)) { closed = true; break; }
                var end = ring[^1];
                var next = -1;
                var backward = false;
                for (var j = 0; j < pieces.Count && next < 0; j++)
                {
                    if (used[j] || chain.Contains(j)) continue;
                    if (Near(pieces[j].Pts[0], end)) next = j;
                    else if (Near(pieces[j].Pts[^1], end)) { next = j; backward = true; }
                }
                if (next < 0) break;
                chain.Add(next);
                var pts = backward ? Enumerable.Reverse(pieces[next].Pts).ToList() : pieces[next].Pts;
                ring.AddRange(pts.Skip(1));
            }
            if (!closed) continue;
            foreach (var k in chain) used[k] = true;
            ring.RemoveAt(ring.Count - 1);
            found.Add((chain.Min(k => pieces[k].Order), new Loop([.. chain.Select(k => pieces[k].Id)], ring)));
        }
        return [.. found.OrderBy(x => x.Order).Select(x => x.Loop)];
    }

    /// <summary>The closed outline <paramref name="id"/> is part of (or the first, for null); null when it is in none.</summary>
    internal static Loop? LoopOf(List<Loop> loops, string? id) => id == null ? loops.FirstOrDefault() : loops.FirstOrDefault(l => l.Ids.Contains(id));

    /// <summary>
    /// A local sketch of the part tree completed: <c>bodies</c>, the names of the bodies drawn from it; on each shape <c>inProfile</c>
    /// (in an outline or a hole one of those bodies is pushed from) and <c>inLoop</c> (in a closed outline a body could take).
    /// </summary>
    internal static void Annotate(JsonObject def, JsonObject sketch, JsonObject described)
    {
        var sid = (string?)sketch["id"];
        var bodies = new List<(string Name, JsonObject Body)>();
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var name = Parts.BodyName(b, ++i);
            if ((string?)b["sketch"] == sid) bodies.Add((name, b));
        }
        described["bodies"] = new JsonArray(bodies.Select(b => (JsonNode)b.Name).ToArray());
        var shapes = ShapesOf(described);
        var loops = Loops(shapes);
        var inLoop = loops.SelectMany(l => l.Ids).ToHashSet();
        var inProfile = new HashSet<string>();
        foreach (var (_, b) in bodies)
        {
            if (FromRegions(b))
            {
                foreach (var r in (b["regions"] as JsonArray)!.OfType<JsonObject>())
                    foreach (var k in (r["ids"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>())
                        inProfile.Add(k.LastIndexOf(':') is > 0 and var c ? k[..c] : k);
                continue;
            }
            if (Auto(b))
            {
                foreach (var (o, hs) in AutoLoops(loops, (string?)b["shape"])) { inProfile.UnionWith(o.Ids); foreach (var h in hs) inProfile.UnionWith(h.Ids); }
                continue;
            }
            if (LoopOf(loops, (string?)b["shape"]) is { } outer) inProfile.UnionWith(outer.Ids);
            foreach (var h in (b["holes"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>())
                if (LoopOf(loops, h) is { } hole) inProfile.UnionWith(hole.Ids);
        }
        foreach (var s in (described["shapes"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var id = (string?)s["id"] ?? "";
            s["inProfile"] = inProfile.Contains(id);
            s["inLoop"] = inLoop.Contains(id);
        }
    }

    /// <summary>Whether a body takes every closed outline inside its own as a hole.</summary>
    static bool Auto(JsonObject body) => body["holes"] is JsonValue v && v.TryGetValue<string>(out var s) && s == PartBodies.AutoHoles;

    /// <summary>
    /// The outlines of a sketch with the holes in each: an outline inside an odd number of others is a hole, the rest are bodies
    /// (an island in a hole too); only the one <paramref name="shape"/> is part of, when given.
    /// </summary>
    static List<(Loop Outer, List<Loop> Holes)> AutoLoops(List<Loop> loops, string? shape)
    {
        double Area(Loop l) => Math.Abs(Polygon2.SignedArea(l.Ring));
        bool Within(Loop a, Loop b) => a != b && Area(a) < Area(b) && Polygon2.Contains(b.Ring, (a.Ring[0] + a.Ring[1]) * 0.5);
        var depth = loops.ToDictionary(l => l, l => loops.Count(x => Within(l, x)));
        var outers = shape != null ? loops.Where(l => l.Ids.Contains(shape)) : loops.Where(l => depth[l] % 2 == 0);
        return [.. outers.Select(o => (o, loops.Where(h => depth[h] == depth[o] + 1 && Within(h, o)).ToList()))];
    }

    /// <summary>A part sketch's shapes solved with the values, in the sketch's order.</summary>
    internal static List<(string Id, Shape Shape)> Solved(JsonObject sketch, IReadOnlyDictionary<string, double> values)
    {
        var solved = Solve(sketch, values);
        return [.. ShapesOf(sketch).Select(s => (s.Id, solved.TryGetValue(s.Id, out var sv) ? sv : s.Shape))];
    }

    /// <summary>What a body is made from on its sketch: one outline with the holes it names, or with <c>holes: "auto"</c> every one.</summary>
    internal static List<(List<Vec2> Outer, List<List<Vec2>> Holes)> Outlines(IReadOnlyList<(string Id, Shape Shape)> shapes, JsonObject body, string what)
    {
        if (FromRegions(body)) return RegionOutlines(shapes, body, what);
        if (!Auto(body))
        {
            var (outer, holes) = ProfileLoops(shapes, (string?)body["shape"], (body["holes"] as JsonArray ?? []).Select(h => (string?)h).OfType<string>(), what);
            return [(outer.Ring, [.. holes.Select(h => h.Ring)])];
        }
        var found = AutoLoops(Loops(shapes), (string?)body["shape"]);
        if (found.Count == 0) throw new CommandException($"{what} has no closed outline: draw a closed polyline, spline, circle or ellipse, or lines and curves meeting end to end.");
        return [.. found.Select(f => (f.Outer.Ring, f.Holes.Select(h => h.Ring).ToList()))];
    }

    /// <summary>The line a body is swept along: the sketch's lines, arcs and polylines met end to end from <paramref name="shape"/> or the first (a closed one comes back to its start).</summary>
    internal static List<Vec2>? Path(IReadOnlyList<(string Id, Shape Shape)> shapes, string? shape)
    {
        List<Vec2>? Points(Shape s) => s switch
        {
            Line l when !Near(l.A, l.B) => [l.A, l.B],
            Arc a when a.Sweep > 1e-9 => ArcPoints(a),
            Circle c => [.. CircleRing(c), CircleRing(c)[0]],
            Ellipse or Spline => Geo.Polylines(s)[0],
            Polyline p when p.Flat().Pts is { Count: >= 2 } pts => p.Closed ? [.. pts, pts[0]] : [.. pts],
            _ => null,
        };
        var pieces = shapes.Select(s => (s.Id, Pts: Points(s.Shape))).Where(x => x.Pts != null).ToList();
        var first = pieces.FindIndex(x => shape == null || x.Id == shape);
        if (first < 0) return null;
        var line = new List<Vec2>(pieces[first].Pts!);
        pieces.RemoveAt(first);
        for (var i = 0; i < pieces.Count && !Near(line[0], line[^1]); )
        {
            var p = pieces[i].Pts!;
            if (Near(p[0], line[^1])) line.AddRange(p.Skip(1));
            else if (Near(p[^1], line[^1])) line.AddRange(Enumerable.Reverse(p).Skip(1));
            else if (Near(p[^1], line[0])) line.InsertRange(0, p.Take(p.Count - 1));
            else if (Near(p[0], line[0])) line.InsertRange(0, Enumerable.Reverse(p).Take(p.Count - 1));
            else { i++; continue; }
            pieces.RemoveAt(i);
            i = 0;
        }
        return line;
    }

    /// <summary>A body's outline and holes on its sketch's shapes: the loops they name, checked distinct.</summary>
    static (Loop Outer, List<Loop> Holes) ProfileLoops(IReadOnlyList<(string Id, Shape Shape)> shapes, string? outline, IEnumerable<string> holes, string what)
    {
        var loops = Loops(shapes);
        var outer = LoopOf(loops, outline) ?? throw new CommandException(outline == null
            ? $"{what} has no closed outline: draw a closed polyline, spline, circle or ellipse, or lines and curves meeting end to end."
            : $"{what}: „{outline}” is not a closed shape, or in a closed chain of lines and curves.");
        var hs = new List<Loop>();
        foreach (var h in holes)
        {
            var hole = LoopOf(loops, h) ?? throw new CommandException($"{what}: the hole „{h}” is not a closed shape, or in a closed chain of lines and curves.");
            if (hole == outer || hs.Contains(hole)) throw new CommandException($"{what}: the hole „{h}” is the outline or another hole.");
            hs.Add(hole);
        }
        return (outer, hs);
    }
}
