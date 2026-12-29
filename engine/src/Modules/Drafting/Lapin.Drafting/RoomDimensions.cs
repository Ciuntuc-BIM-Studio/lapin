using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// A room's interior dimensions on a plan, made at once (a tester's request, decision 249): one aligned dimension string
/// along each side of the room's outline, inside it, its points at the side's corners and wherever the plan's cut meets
/// that side (a wall's end or corner, a door's or window's jambs), each held on the edge it lies on, so the strings follow
/// the walls as any dimension does. Sides in line one after another are one side; sides shorter than
/// <see cref="MinSide"/> (a curved wall's chords, a pier's return) are left out. A room dimensioned again on the same
/// plan has its strings made anew (new openings counted), the old ones taken away. The user's rules (forum topic 78,
/// <see cref="DimensionRules"/>) say how far in the strings lie, whether the side's whole length is a second string further
/// in, in which dimension style, how narrow an opening is left out, and what the sides are measured to: the walls' faces, or
/// (forum topic 620) in a finished room the finish's faces, its outline as its area has it (<see cref="IRoomFinishFaces"/>).
/// </summary>
public static class RoomDimensions
{
    /// <summary>The shortest side dimensioned (m).</summary>
    public const double MinSide = 0.3;
    /// <summary>How close (m) a cut's corner must lie to a side to be a point of its string.</summary>
    const double OnSide = 0.002;

    /// <summary>The attribute that says which room a string dimensions.</summary>
    public const string RoomKey = "room";
    /// <summary>The attribute that says which of a side's strings a dimension is (none: its details).</summary>
    public const string StringKey = "roomString";

    /// <summary>The attribute listing the rooms a chain crosses (forum topic 415), when it is more than one.</summary>
    public const string ChainKey = "roomChain";

    /// <summary>
    /// One string of the run as it is gathered: the rooms it measures, its points along <c>U</c> (the way in to its left),
    /// a point of its side's line, how far in it lies, and whether it crosses rooms (a chain).
    /// </summary>
    sealed class Line
    {
        public required List<Entity> Rooms;
        public required List<Vec2> Pts;
        public required Vec2 U, In, A;
        public required double Off;
        public double S(Vec2 p) => Vec2.Dot(p, U);
        public double Lo => S(Pts[0]);
        public double Hi => S(Pts[^1]);
        public double C => Vec2.Dot(A, In);
        /// <summary>Measured to the finishes (forum topic 620): each end's point at the walls' face, and where the finished face puts it.</summary>
        public Dictionary<Vec2, Vec2> Fin = [];
        /// <summary>Once the points are the finished ones: each finished end, and the point at the walls' face it is held from.</summary>
        public Dictionary<Vec2, Vec2> Raw = [];
    }

    /// <summary>The rooms' strings on the plan (<paramref name="ids"/>: those rooms; null: every room of its storey); how many rooms and strings.</summary>
    /// <remarks>
    /// Each line's strings are one group (forum topic 415, D3); <paramref name="keepPlace"/>: the groups made again stand where the
    /// old ones stood from their sides (a live run, D4); <paramref name="settings"/>: the run's own rules, kept on the strings.
    /// </remarks>
    public static (int Rooms, int Strings) Add(ICommandContext ctx, Entity view, IReadOnlyCollection<string>? ids, double? offset, Func<Vec2, Vec2, DimEndRef?> hold, ViewDrawing? drawing, DimensionRules? rules = null,
        bool keepPlace = false, JsonNode? settings = null, IQueryContext? query = null)
    {
        var m = ctx.Model;
        var q = query ?? ctx.Query;
        var storey = view.Str("storeyId");
        var rooms = ids != null
            ? ids.Select(id => m.Get(id) is { Class: IfcClass.Space } r ? r : throw new CommandException("Only rooms are dimensioned this way: select rooms, or none for every room of the plan.")).ToList()
            : m.OfClass(IfcClass.Space).Where(r => Spatial.StoreyOf(m, r.Id)?.Id == storey).ToList();
        var scale = view.NumOrNull("scale") ?? 100;
        rules ??= DimensionRules.RoomDefault;
        // Openings narrower than the rules' least: their jambs left out of the strings.
        var narrow = rules.MinOpening > 0
            ? ctx.Services.All<IWallOpenings>().SelectMany(s => s.Openings(m)).Where(o => o.Width < rules.MinOpening).Select(o => (L: new Vec2(o.Left.X, o.Left.Y), R: new Vec2(o.Right.X, o.Right.Y))).ToList()
            : [];
        bool Mine(Entity a, string room) => a.Str(RoomKey) == room || (a.Attrs[ChainKey] as JsonArray ?? []).Any(x => (string?)x == room);
        // A chain made before that crossed a room of the run is made again with all its rooms (forum topic 415).
        if (ids != null)
        {
            var more = true;
            while (more)
            {
                more = false;
                var known = rooms.Select(r => r.Id).ToHashSet();
                foreach (var a in m.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str("viewId") == view.Id && a.Attrs[ChainKey] is JsonArray && known.Any(r => Mine(a, r))).ToList())
                    foreach (var id in (a.Attrs[ChainKey] as JsonArray)!.Select(x => (string?)x).OfType<string>())
                        if (!known.Contains(id) && m.Get(id) is { Class: IfcClass.Space } r) { rooms.Add(r); known.Add(id); more = true; }
            }
        }

        var corners = Corners(drawing, rooms.Select(r => r.Id).ToHashSet());
        var lines = new List<Line>();
        var dimensioned = new List<Entity>();
        // Dimensioned again: the old strings go; what the user set on their segments goes to the segments made again on the
        // same two things (forum topic 415).
        var olds = m.OfClass(IfcClass.Annotation).Where(a => a.PredefinedType == "DIMENSION" && a.Str("viewId") == view.Id && rooms.Any(r => Mine(a, r.Id))).ToList();
        var kept = DimensionSegments.Collect(olds);
        var regen = DimensionGroups.Regen.Of(olds, "room", keepPlace, settings);
        // To the finishes (forum topic 620): the modules that know a room's finished outline; a room without one keeps the walls' faces.
        var finishes = rules.MeasureTo == "finishes" ? ctx.Services.All<IRoomFinishFaces>().ToList() : [];
        var outlines = new Dictionary<string, IReadOnlyList<Vec2>>();
        var removed = new HashSet<string>();
        foreach (var room in rooms)
        {
            if (q.Geometry(room.Id)?.Plan?.FirstOrDefault(p => p.Kind == "room") is not { } outline || outline.Points.Count < 3) continue;
            foreach (var old in olds.Where(a => Mine(a, room.Id))) if (removed.Add(old.Id)) ctx.Remove(old.Id);
            outlines[room.Id] = outline.Points;
            dimensioned.Add(room);
            var first = offset ?? rules.Offset * scale / 1000;
            var finished = finishes.Select(x => x.Finished(q, room)).FirstOrDefault(x => x is { Count: >= 3 });
            foreach (var (all, at, inward) in Strings(outline.Points, corners, first))
            {
                var u = (all[^1] - all[0]).Normalized();
                var pts = all.Where((p, i) => i == 0 || i == all.Count - 1 || !narrow.Any(o => Jamb(p, u, o.L) || Jamb(p, u, o.R))).ToList();
                var line = new Line { Rooms = [room], Pts = pts, U = u, In = inward, A = all[0], Off = Vec2.Dot(at - all[0], inward) };
                if (finished != null) ToFinish(line, finished);
                lines.Add(line);
            }
        }

        if (rules.RoomChains) lines = Chains(lines, drawing);
        if (rules.RoomChainEnds && drawing != null) Ends(m, q, lines, drawing, storey, outlines, DimensionRules.Exterior(m).MeasureTo, hold);
        // The ends at the walls' faces taken to the finished faces, once the chains and the ends through the walls are found on them.
        foreach (var l in lines.Where(l => l.Fin.Count > 0))
        {
            for (var i = 0; i < l.Pts.Count; i++)
                if (l.Fin.TryGetValue(l.Pts[i], out var fp)) { l.Raw[fp] = l.Pts[i]; l.Pts[i] = fp; }
            l.A = l.Pts[0];
        }

        // Each line's strings in the rules' order, nearest the side first.
        var made = new List<(Line L, string Kind, List<Vec2> Pts, int K)>();
        foreach (var l in lines)
        {
            var k = 0;
            foreach (var kind in rules.Order)
            {
                var these = kind == "overall" ? [l.Pts[0], l.Pts[^1]] : l.Pts;
                // The whole side once: no second string that says only what the first said.
                if (kind == "overall" && l.Pts.Count == 2 && rules.Has("details")) continue;
                made.Add((l, kind, these, k++));
            }
        }
        if (rules.RoomDedupe) made = Dedupe(made, ids != null ? Standing(m, view, olds) : []);

        var strings = 0;
        var counted = new HashSet<string>();
        var groups = new Dictionary<Line, DimensionGroups.Regen.Target>();
        foreach (var (l, kind, pts, k) in made)
        {
            // Each line's strings one group; a kind the user took out of it is theirs now, the points they took out stay out.
            if (!groups.TryGetValue(l, out var group)) groups[l] = group = regen.For(ctx, l.In, l.Rooms.Select(r => r.Id));
            if (group.Skips(kind)) continue;
            var at = l.A + l.U * ((l.Lo + l.Hi) / 2 - l.S(l.A)) + l.In * (l.Off + k * rules.Spacing * scale / 1000);
            var attrs = new JsonObject { ["viewId"] = view.Id, ["at"] = new JsonArray(at.X, at.Y), [RoomKey] = l.Rooms[0].Id };
            if (l.Rooms.Count > 1) attrs[ChainKey] = new JsonArray(l.Rooms.Select(r => (JsonNode)JsonValue.Create(r.Id)!).ToArray());
            if (kind != "details") attrs[StringKey] = kind;
            if (rules.DimStyle != null) attrs["dimStyle"] = rules.DimStyle;
            // A finished end held on what holds the walls' face behind it, moved onto the finished face (forum topic 620).
            Dimensions.Write(attrs, group.Filter(kind, pts.Select(p => (p, l.Raw.TryGetValue(p, out var raw) ? Dimensions.Moved(m, hold(raw, l.U), raw, p) : hold(p, l.U))).ToList()));
            DimensionSegments.Carry(kept, attrs);
            group.Finish(attrs, kind);
            ctx.Add(new Entity(ctx.NewId(), IfcClass.Annotation, $"Dimension {string.Join(", ", l.Rooms.Select(r => r.Name))}".Trim(), attrs, "DIMENSION"));
            foreach (var r in l.Rooms) counted.Add(r.Id);
            strings++;
        }
        return (dimensioned.Count(r => counted.Contains(r.Id)), strings);
    }

    /// <summary>
    /// Room strings on one line (within 2 mm), the same way in, one after another with only a wall (or nothing) between them:
    /// one chain, the walls' thicknesses its segments (forum topic 415). The others stay as they are.
    /// </summary>
    static List<Line> Chains(List<Line> lines, ViewDrawing? drawing)
    {
        // Each line read the same way: the way in to its left.
        foreach (var l in lines)
        {
            var u = new Vec2(l.In.Y, -l.In.X);
            if (Vec2.Dot(u, l.U) < 0) { l.Pts.Reverse(); l.A = l.Pts[0]; }
            l.U = u;
        }
        var o = new List<Line>();
        var used = new HashSet<Line>();
        foreach (var l in lines)
        {
            if (used.Contains(l)) continue;
            var row = lines.Where(x => !used.Contains(x) && Vec2.Dot(x.In, l.In) > 0.9999 && Math.Abs(Vec2.Dot(x.A - l.A, l.In)) <= 0.002).OrderBy(x => l.S(x.Pts[0])).ToList();
            // Runs of the row with a wall between each one and the next.
            var runs = new List<List<Line>>();
            foreach (var x in row)
            {
                if (runs.Count > 0 && Between(runs[^1][^1], x, drawing)) runs[^1].Add(x);
                else runs.Add([x]);
            }
            foreach (var run in runs)
            {
                foreach (var x in run) used.Add(x);
                if (run.Count == 1) { o.Add(run[0]); continue; }
                var pts = new List<Vec2>();
                foreach (var p in run.SelectMany(x => x.Pts).OrderBy(p => l.S(p)))
                    if (pts.Count == 0 || l.S(p) - l.S(pts[^1]) > 0.005) pts.Add(p);
                var fin = new Dictionary<Vec2, Vec2>();
                foreach (var x in run) foreach (var (k, v) in x.Fin) fin.TryAdd(k, v);
                o.Add(new Line { Rooms = run.SelectMany(x => x.Rooms).Distinct().ToList(), Pts = pts, U = l.U, In = l.In, A = pts[0], Off = run.Min(x => x.Off), Fin = fin });
            }
        }
        return o;
    }

    /// <summary>Whether <paramref name="b"/> follows <paramref name="a"/> along their line across one wall (or touching): the gap less than a metre, and cut.</summary>
    static bool Between(Line a, Line b, ViewDrawing? d)
    {
        var gap = a.S(b.Pts[0]) - a.Hi;
        if (gap < -0.002 || gap > 1.0) return false;
        if (gap <= 0.002) return true;
        if (d == null) return gap <= 0.6;
        var p = a.Pts[^1] + a.U * (gap / 2) + a.In * 0.01;
        return d.Cuts.Any(c => c.Class is IfcClass.Wall or IfcClass.Column && Inside(c, p));
    }

    static bool Inside(DPolygon c, Vec2 p)
    {
        var inside = false;
        foreach (var l in c.Loops)
            for (int i = 0, j = l.Length - 1; i < l.Length; j = i++)
                if ((l[i].Y > p.Y) != (l[j].Y > p.Y) && p.X < (l[j].X - l[i].X) * (p.Y - l[i].Y) / (l[j].Y - l[i].Y) + l[i].X) inside = !inside;
        return inside;
    }

    static bool InRoom(IReadOnlyList<Vec2> l, Vec2 p)
    {
        var inside = false;
        for (int i = 0, j = l.Count - 1; i < l.Count; j = i++)
            if ((l[i].Y > p.Y) != (l[j].Y > p.Y) && p.X < (l[j].X - l[i].X) * (p.Y - l[i].Y) / (l[j].Y - l[i].Y) + l[i].X) inside = !inside;
        return inside;
    }

    /// <summary>
    /// Each line carried through the exterior wall at its ends (forum topic 415): to the wall's outside face, its core's or its
    /// axis, as <paramref name="measureTo"/> says; an end at a wall with a room behind it stays.
    /// </summary>
    static void Ends(IModelView m, IQueryContext q, List<Line> lines, ViewDrawing d, string? storey, Dictionary<string, IReadOnlyList<Vec2>> outlines, string measureTo, Func<Vec2, Vec2, DimEndRef?> hold)
    {
        // Every room of the storey, so a wall with a room behind it is known as a partition.
        var all = outlines.Values.ToList();
        foreach (var r in m.OfClass(IfcClass.Space).Where(r => !outlines.ContainsKey(r.Id) && Spatial.StoreyOf(m, r.Id)?.Id == storey))
            if (q.Geometry(r.Id)?.Plan?.FirstOrDefault(p => p.Kind == "room") is { Points.Count: >= 3 } o) all.Add(o.Points);
        var cores = new Dictionary<string, string?>();
        foreach (var l in lines)
        {
            Vec2? Through(Vec2 end, Vec2 dir)
            {
                // A hair inside the room, clear of the corner the side's own wall makes.
                var from = end + l.In * 0.01;
                var probe = from + dir * 0.005;
                var wall = d.Cuts.FirstOrDefault(c => c.Class is IfcClass.Wall or IfcClass.Column && Inside(c, probe));
                if (wall == null) return null;
                // How far the ray goes before it leaves the wall's cut (every part of it).
                double Far(IEnumerable<DPolygon> parts)
                {
                    var t = 0.0;
                    foreach (var c in parts)
                        foreach (var loop in c.Loops)
                            for (var i = 0; i < loop.Length; i++)
                            {
                                var (a, b) = (loop[i], loop[(i + 1) % loop.Length]);
                                var e = b - a;
                                var den = Vec2.Cross(dir, e);
                                if (Math.Abs(den) < 1e-12) continue;
                                var tt = Vec2.Cross(a - from, e) / den;
                                var ss = Vec2.Cross(a - from, dir) / den;
                                if (tt > 1e-6 && tt < 2.0 && ss >= -1e-9 && ss <= 1 + 1e-9) t = Math.Max(t, tt);
                            }
                    return t;
                }
                var parts = d.Cuts.Where(c => c.Element == wall.Element).ToList();
                var face = Far(parts);
                if (face < 1e-3) return null;
                // A room behind the wall: a partition, not an exterior wall.
                if (all.Any(o => InRoom(o, from + dir * (face + 0.02)))) return null;
                switch (measureTo)
                {
                    case "axes":
                        if (m.Get(wall.Element) is { } e && Dimensions.Frame(e) is { } fr)
                        {
                            var den = Vec2.Cross(dir, fr.U);
                            if (Math.Abs(den) < 1e-9) return null;
                            var t = Vec2.Cross(fr.O - end, fr.U) / den;
                            return t > 0 && t <= face + 1e-6 ? end + dir * t : null;
                        }
                        return null;
                    case "core":
                        var core = parts.Where(c => ExteriorDimensions.MeasuresCore(m, d, c, cores)).ToList();
                        var tc = Far(core.Count > 0 ? core : parts);
                        return tc > 1e-3 ? end + dir * tc : null;
                    default:
                        return end + dir * face;
                }
            }
            if (Through(l.Pts[0], l.U * -1) is { } a) l.Pts.Insert(0, a);
            if (Through(l.Pts[^1], l.U) is { } b) l.Pts.Add(b);
            l.A = l.Pts[0];
        }
    }

    /// <summary>
    /// The strings that say what another already says left out (forum topic 415): a room's string whose points along its line
    /// are all in a parallel string the other way in, on the room's opposite side or across the wall it shares with another
    /// room. Which one stays: the one with more points; of two the same, a chain, else the one to the left or below on the
    /// sheet; a chain gives way only to a chain. Overall strings are weighed among overall strings.
    /// </summary>
    static List<(Line L, string Kind, List<Vec2> Pts, int K)> Dedupe(List<(Line L, string Kind, List<Vec2> Pts, int K)> made, List<(Line L, string Kind, List<Vec2> Pts, int K)> standing)
    {
        var gone = new HashSet<int>();
        bool Within(List<Vec2> a, List<Vec2> b, Vec2 u) => a.All(p => b.Any(q => Math.Abs(Vec2.Dot(p - q, u)) < 0.002));
        // Left or below on the sheet: the lower line of a string across, the one further left of a string up.
        double Place((Line L, string, List<Vec2>, int) x) => Math.Abs(x.L.U.X) >= Math.Abs(x.L.U.Y) ? x.L.A.Y : x.L.A.X;
        // Left and below first, so of strings that say the same the first kept is the one that stays, and the next across from
        // it (the other room's) is weighed against the kept one only.
        foreach (var i in Enumerable.Range(0, made.Count).OrderBy(i => Place(made[i])))
        {
            var x = made[i];
            var xChain = x.L.Rooms.Count > 1;
            for (var j = 0; j < made.Count; j++)
            {
                if (i == j || gone.Contains(j)) continue;
                var y = made[j];
                var yChain = y.L.Rooms.Count > 1;
                if (y.Kind != x.Kind || Vec2.Dot(x.L.In, y.L.In) > -0.9999 || (xChain && !yChain)) continue;
                var across = Math.Abs(x.L.C + y.L.C);
                var sameRoom = y.L.Rooms.Any(x.L.Rooms.Contains);
                if (!sameRoom && across > 1.0) continue;
                if (!Within(x.Pts, y.Pts, x.L.U)) continue;
                var equal = Within(y.Pts, x.Pts, x.L.U);
                if (!equal || (yChain && !xChain) || Place(y) < Place(x) - 1e-6) { gone.Add(i); break; }
            }
            // A string of a room not made again that says the same stays (rooms dimensioned again one by one, or kept live: D4).
            if (!gone.Contains(i) && standing.Any(y => y.Kind == x.Kind && Vec2.Dot(x.L.In, y.L.In) <= -0.9999 && !(xChain && y.L.Rooms.Count <= 1)
                    && (y.L.Rooms.Any(x.L.Rooms.Contains) || Math.Abs(x.L.C + y.L.C) <= 1.0) && Within(x.Pts, y.Pts, x.L.U)))
                gone.Add(i);
        }
        return made.Where((_, i) => !gone.Contains(i)).ToList();
    }

    /// <summary>The room strings of the plan a run leaves standing (other rooms'), as lines to weigh the new strings against.</summary>
    static List<(Line L, string Kind, List<Vec2> Pts, int K)> Standing(IModelView m, Entity view, List<Entity> olds)
    {
        var gone = olds.Select(o => o.Id).ToHashSet();
        var o = new List<(Line, string, List<Vec2>, int)>();
        foreach (var a in m.OfClass(IfcClass.Annotation))
        {
            if (a.PredefinedType != "DIMENSION" || a.Str("viewId") != view.Id || a.Str(RoomKey) is not { } room || gone.Contains(a.Id)) continue;
            var pts = Dimensions.Stations(a).Select(s => s.P).ToList();
            if (DimensionGroups.LieOf(a.Attrs, pts) is not { } lie) continue;
            var rooms = DimensionGroups.Sources(a.Attrs).Distinct().Select(m.Get).OfType<Entity>().ToList();
            if (rooms.Count == 0) continue;
            o.Add((new Line { Rooms = rooms, Pts = pts, U = lie.U, In = lie.N, A = pts[0], Off = lie.Offset }, a.Str(StringKey) ?? "details", pts, 0));
        }
        return o;
    }

    /// <summary>
    /// A room's string measured to its finish (forum topic 620): the side of the finished outline in front of the string's side
    /// (parallel, no more than half a metre in, along it the most), its ends where that side ends, kept in <see cref="Line.Fin"/>
    /// for the points at the walls' faces; the points between that the finished side leaves out dropped. A side the finish does
    /// not line (a room separation line) has its finished side on it, and keeps its ends; a side with none stays as it is.
    /// </summary>
    static void ToFinish(Line l, IReadOnlyList<Vec2> finished)
    {
        var (a0, lo, hi) = (l.Pts[0], l.Lo, l.Hi);
        var poly = Sides(finished);
        (double D, double S0, double S1, double Overlap)? best = null;
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            var e = b - a;
            if (e.Length < 1e-9 || Math.Abs(Vec2.Cross(e.Normalized(), l.U)) > 1e-6) continue;
            var d = Vec2.Dot(a - a0, l.In);
            if (d < -1e-6 || d > 0.5) continue;
            var (s0, s1) = (Math.Min(l.S(a), l.S(b)), Math.Max(l.S(a), l.S(b)));
            var overlap = Math.Min(hi, s1) - Math.Max(lo, s0);
            if (overlap <= 0) continue;
            if (best == null || overlap > best.Value.Overlap + 1e-6 || (overlap > best.Value.Overlap - 1e-6 && d < best.Value.D)) best = (d, s0, s1, overlap);
        }
        if (best is not { } f || Math.Abs(f.S0 - lo) > 0.5 || Math.Abs(f.S1 - hi) > 0.5 || f.S1 - f.S0 < MinSide) return;
        Vec2 At(double s) => a0 + l.U * (s - l.S(a0)) + l.In * f.D;
        var (first, last) = (l.Pts[0], l.Pts[^1]);
        l.Pts.RemoveAll(p => p != first && p != last && (l.S(p) <= f.S0 + 0.005 || l.S(p) >= f.S1 - 0.005));
        if ((At(f.S0) - first).Length > 1e-9) l.Fin[first] = At(f.S0);
        if ((At(f.S1) - last).Length > 1e-9) l.Fin[last] = At(f.S1);
    }

    /// <summary>Whether a string's point (along <paramref name="u"/>) is an opening's jamb: in line with it, within its wall.</summary>
    static bool Jamb(Vec2 p, Vec2 u, Vec2 jamb) => Math.Abs(Vec2.Dot(p - jamb, u)) <= OpeningHeights.Reach && Math.Abs(Vec2.Cross(u, p - jamb)) <= 1.0;

    /// <summary>The corners of what the plan cuts (walls, columns, doors and windows' openings), the rooms themselves left out.</summary>
    static List<Vec2> Corners(ViewDrawing? d, HashSet<string> rooms) =>
        d == null ? [] : d.Cuts.Where(p => !rooms.Contains(p.Element)).SelectMany(p => p.Loops.SelectMany(l => l)).ToList();

    /// <summary>
    /// The strings for one outline: for each side (sides in line merged, short ones left out), its points from end to end
    /// with the cut's corners on it between, a point of the dimension line, <paramref name="offset"/> in from the side
    /// (at most a quarter of the room's narrower extent, so two opposite strings do not cross), and the way in.
    /// </summary>
    public static List<(List<Vec2> Pts, Vec2 At, Vec2 In)> Strings(IReadOnlyList<Vec2> outline, IReadOnlyList<Vec2> corners, double offset)
    {
        var poly = Sides(outline);
        var o = new List<(List<Vec2>, Vec2, Vec2)>();
        if (poly.Count < 3) return o;
        var area = Polygon2.SignedArea(poly);
        if (Math.Abs(area) < 1e-9) return o;
        var (minX, maxX, minY, maxY) = (poly.Min(p => p.X), poly.Max(p => p.X), poly.Min(p => p.Y), poly.Max(p => p.Y));
        offset = Math.Min(offset, Math.Min(maxX - minX, maxY - minY) / 4);
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            var side = b - a;
            var len = side.Length;
            if (len < MinSide) continue;
            var u = side * (1 / len);
            // Inside: the left of an anticlockwise outline, the right of a clockwise one.
            var inward = area > 0 ? new Vec2(-u.Y, u.X) : new Vec2(u.Y, -u.X);
            var along = new List<double> { 0, len };
            foreach (var c in corners)
            {
                var t = Vec2.Dot(c - a, u);
                if (t <= OnSide || t >= len - OnSide) continue;
                if (Math.Abs(Vec2.Cross(u, c - a)) > OnSide) continue;
                along.Add(t);
            }
            along.Sort();
            var pts = new List<Vec2>();
            foreach (var t in along)
                if (pts.Count == 0 || Vec2.Dot(a + u * t - pts[^1], u) > 0.005) pts.Add(a + u * t);
            // The far end exact, not a point 5 mm short of it.
            pts[^1] = b;
            o.Add((pts, a + u * (len / 2) + inward * offset, inward));
        }
        return o;
    }

    /// <summary>The outline's sides: repeated points dropped and corners in line (within 0.5°) taken out.</summary>
    static List<Vec2> Sides(IReadOnlyList<Vec2> outline)
    {
        var pts = new List<Vec2>();
        foreach (var p in outline)
            if (pts.Count == 0 || (p - pts[^1]).Length > 1e-6) pts.Add(p);
        if (pts.Count > 1 && (pts[0] - pts[^1]).Length <= 1e-6) pts.RemoveAt(pts.Count - 1);
        var changed = true;
        while (changed && pts.Count >= 3)
        {
            changed = false;
            for (var i = 0; i < pts.Count; i++)
            {
                var (p, q, r) = (pts[(i + pts.Count - 1) % pts.Count], pts[i], pts[(i + 1) % pts.Count]);
                var (d1, d2) = (q - p, r - q);
                if (d1.Length < 1e-9 || d2.Length < 1e-9 || (Math.Abs(Vec2.Cross(d1.Normalized(), d2.Normalized())) < Math.Sin(Math.PI / 360) && Vec2.Dot(d1, d2) > 0))
                {
                    pts.RemoveAt(i);
                    changed = true;
                    break;
                }
            }
        }
        return pts;
    }
}
