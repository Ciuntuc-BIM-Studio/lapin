using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// A cut storey as the build takes it (docs/plan-shell-volume.md stage 6, its parity with the grid's storeys: decision 3749): the
/// shell works out what lies where, the layout's build makes it (<see cref="LayoutBuild"/>'s <c>rules.raw</c>), so a cut storey
/// gets what a grid storey gets:
/// <list type="bullet">
/// <item>walls by the spaces on their two sides: the footprint's sides shell walls where a room or a double height is inside (none
/// along an outdoor space: its own edge, a parapet or a railing, is the outdoor space's); between two rooms a partition (structural
/// on a grid axis); a room against an outdoor space a shell wall (the building on its left); a double height against a room a
/// railing; the shell's own edges (<c>edges</c>) override the role between two spaces;</item>
/// <item>the floor on the rooms' cells (the outdoor ones left out), its voids over the double heights;</item>
/// <item>each space with its sides (what the doors and windows go in: the role, the space on the other side, the façade), the
/// outdoor ones with their open sides and whether a room is under or over them, the stair with its block;</item>
/// <item>the terraces the storey leaves on the storey below's roof, with their open sides.</item>
/// </list>
/// </summary>
public static class ShellRaw
{
    /// <summary>The kind a cell's space has on a cut storey: a room (rooms and the stair, inside), an outdoor space, a double height.</summary>
    public enum Kind { Room, Outdoor, Void }

    static JsonArray Pt(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));
    static JsonArray Loop(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)Pt(p))]);

    /// <summary>A storey's cells joined by space: each region (an outline counter-clockwise, its holes clockwise).</summary>
    public static List<FootRing> Union(IEnumerable<ShellCell> cells)
    {
        var segs = new List<RegionBooleans.Seg>();
        var operand = 0;
        foreach (var c in cells)
        {
            foreach (var r in c.Rings ?? [])
                for (var i = 0; i < r.Count; i++) segs.Add(new(r[i], r[(i + 1) % r.Count], 0, operand));
            operand++;
        }
        return operand == 0 ? [] : ShellFootprints.FromRegions(RegionBooleans.Apply(segs, operand, RegionBooleans.Op.Union, 1e-7));
    }

    /// <summary>A cut storey's walls, floors, voids, spaces and terraces (<c>rules.raw[label]</c>).</summary>
    public static JsonObject Of(ShellRead read, int index, string label, Dictionary<string, string> spaces, List<LayoutSpace> programme)
    {
        var s = read.Storeys[index];
        Kind KindOf(string space) => space.StartsWith($"v{index + 1}_", StringComparison.Ordinal) ? Kind.Void
            : programme.FirstOrDefault(p => p.Id == space)?.Kind == SpaceKinds.Outdoor ? Kind.Outdoor : Kind.Room;
        var cells = s.Cells;
        string Sp(ShellCell c) => spaces[c.Id];
        var edgeRoles = (read.Spec["edges"] as JsonArray ?? []).OfType<JsonObject>().Where(e => (string?)e["storeyId"] == s.Storey.Id)
            .Select(e => ((string?)e["a"] ?? "", (string?)e["b"] ?? "", (string?)e["role"] ?? SegmentRoles.Partition)).ToList();
        string? EdgeRole(string a, string b) => edgeRoles.Where(e => (e.Item1 == a && e.Item2 == b) || (e.Item1 == b && e.Item2 == a)).Select(e => e.Item3).LastOrDefault();

        var walls = new JsonArray();
        // Each space's sides: (a, b, role, other), the space on the left of a → b.
        var sides = new Dictionary<string, List<(Vec2 A, Vec2 B, string Role, string Other)>>(StringComparer.Ordinal);
        void SideOf(string space, Vec2 a, Vec2 b, string role, string other) =>
            (sides.TryGetValue(space, out var l) ? l : sides[space] = []).Add((a, b, role, other));

        // The footprint's sides: cut where the cell inside changes; a wall where a room or a double height is inside, joined by role.
        for (var ri = 0; ri < s.Rings.Count; ri++)
        {
            var p = s.Rings[ri].Points;
            for (var j = 0; j < p.Count; j++)
            {
                var (a, b) = (p[j], p[(j + 1) % p.Count]);
                var d = (b - a).Normalized();
                var len = (b - a).Length;
                var stretches = new List<(double T0, double T1, string Space)>();
                foreach (var c in cells)
                    foreach (var ring in c.Rings ?? [])
                        foreach (var (u, v) in Shared(ring, [a, b]))
                        {
                            var (t0, t1) = (Vec2.Dot(u - a, d), Vec2.Dot(v - a, d));
                            stretches.Add((Math.Min(t0, t1), Math.Max(t0, t1), Sp(c)));
                        }
                stretches.Sort((x, y) => x.T0.CompareTo(y.T0));
                // The spaces' sides (joined while the space goes on), then the walls (joined while the role goes on).
                var bySpace = Join(stretches, x => x.Space);
                foreach (var (t0, t1, space) in bySpace)
                {
                    var role = KindOf(space) == Kind.Outdoor ? SegmentRoles.None : SegmentRoles.Shell;
                    SideOf(space, a + d * t0, a + d * t1, role, LayoutText.Outside);
                }
                var byRole = Join(stretches.Select(x => (x.T0, x.T1, Space: KindOf(x.Space) == Kind.Outdoor ? "" : SegmentRoles.Shell)).ToList(), x => x.Space)
                    .Where(x => x.Item3.Length > 0).ToList();
                var full = byRole.Count == 1 && byRole[0].Item1 < 1e-6 && byRole[0].Item2 > len - 1e-6;
                for (var k = 0; k < byRole.Count; k++)
                {
                    var key = full ? $"side|{ShellModel.SegmentId(ri, j)}" : $"side|{ShellModel.SegmentId(ri, j)}|{k + 1}";
                    walls.Add((JsonNode)new JsonObject { ["key"] = key, ["a"] = Pt(a + d * byRole[k].Item1), ["b"] = Pt(a + d * byRole[k].Item2), ["role"] = SegmentRoles.Shell });
                }
            }
        }

        // Between cells of different spaces.
        var axes = s.Knives.Where(k => k.Auto).ToList();
        for (var i = 0; i < cells.Count; i++)
            for (var j = i + 1; j < cells.Count; j++)
            {
                var (si, sj) = (Sp(cells[i]), Sp(cells[j]));
                if (si == sj) continue;
                var (ki, kj) = (KindOf(si), KindOf(sj));
                foreach (var ri in cells[i].Rings ?? [])
                    foreach (var rj in cells[j].Rings ?? [])
                        foreach (var (u, v) in Shared(ri, rj))
                        {
                            // Along cell i's ring, so cell i is on the left.
                            var onAxis = axes.Any(k => k.Dir == 'x' ? Math.Abs(u.X - k.At) < 1e-6 && Math.Abs(v.X - k.At) < 1e-6 : k.Dir == 'y' && Math.Abs(u.Y - k.At) < 1e-6 && Math.Abs(v.Y - k.At) < 1e-6);
                            var role = (ki, kj) switch
                            {
                                (Kind.Room, Kind.Room) => onAxis ? SegmentRoles.Structural : SegmentRoles.Partition,
                                (Kind.Void, Kind.Room) or (Kind.Room, Kind.Void) => SegmentRoles.Railing,
                                (Kind.Outdoor, Kind.Room) or (Kind.Room, Kind.Outdoor) or (Kind.Outdoor, Kind.Void) or (Kind.Void, Kind.Outdoor) => SegmentRoles.Shell,
                                _ => SegmentRoles.None,
                            };
                            if (EdgeRole(si, sj) is { } given) role = given;
                            SideOf(si, u, v, role, sj);
                            SideOf(sj, v, u, role, si);
                            if (role == SegmentRoles.None) continue;
                            // A shell wall has the building on its left: from the outdoor space's side, turned.
                            var (wa, wb) = role == SegmentRoles.Shell && ki == Kind.Outdoor ? (v, u) : (u, v);
                            var pair = string.CompareOrdinal(si, sj) < 0 ? $"{si}|{sj}" : $"{sj}|{si}";
                            walls.Add((JsonNode)new JsonObject { ["key"] = $"{pair}|{cells[i].Id}|{cells[j].Id}", ["a"] = Pt(wa), ["b"] = Pt(wb), ["role"] = role });
                        }
            }

        // The floor on the rooms' and double heights' cells; the voids over the double heights.
        var inside = cells.Where(c => KindOf(Sp(c)) != Kind.Outdoor).ToList();
        var floorRings = Union(inside);
        var floors = new JsonArray();
        var n = 0;
        foreach (var outer in floorRings.Where(r => !r.Hole))
        {
            var loops = new JsonArray(Loop(outer.Points));
            foreach (var h in floorRings.Where(r => r.Hole && Polygon2.Contains(outer.Points, r.Points[0]))) loops.Add((JsonNode)Loop(h.Points));
            floors.Add((JsonNode)new JsonObject { ["key"] = n++ == 0 ? $"{label}|slab" : $"{label}|slab#{n}", ["loops"] = loops });
        }
        var voids = new JsonArray([.. Union(cells.Where(c => KindOf(Sp(c)) == Kind.Void)).Where(r => !r.Hole).Select(r => (JsonNode)Loop(r.Points))]);

        // Each space: its point, its outline, its sides; an outdoor space its open sides and what is under and over it.
        var below = index > 0 ? read.Storeys[index - 1] : null;
        var above = index + 1 < read.Storeys.Count ? read.Storeys[index + 1] : null;
        bool In(ShellStorey? st, Vec2 p) => st != null && Polygon2.Inside(st.Rings.Select(r => r.Points.ToArray()).ToList(), p);
        bool Indoor(Vec2 p) => inside.Any(c => c.Contains(p));
        var rooms = new JsonArray();
        foreach (var g in cells.GroupBy(Sp))
        {
            var kind = KindOf(g.Key);
            if (kind == Kind.Void) continue;
            var big = g.OrderByDescending(c => c.Area).First();
            var p = programme.FirstOrDefault(x => x.Id == g.Key);
            var outline = Union(g).Where(r => !r.Hole).OrderByDescending(r => r.Area).First();
            var room = new JsonObject
            {
                ["key"] = $"{label}|space|{g.Key}", ["space"] = g.Key, ["at"] = Pt(big.Seed),
                ["name"] = p?.DisplayName ?? (cells.Count == 1 ? s.Storey.Name : big.Id),
                ["kind"] = p?.Kind ?? SpaceKinds.Room, ["area"] = Math.Round(g.Sum(c => c.Area), 6), ["loop"] = Loop(outline.Points),
                ["sides"] = new JsonArray([.. (sides.GetValueOrDefault(g.Key) ?? []).Select(x => (JsonNode)new JsonObject
                {
                    ["a"] = Pt(x.A), ["b"] = Pt(x.B), ["role"] = x.Role, ["other"] = x.Other,
                })]),
            };
            if (p?.RoomFunction is { Length: > 0 } f) room["function"] = f;
            if (kind == Kind.Outdoor)
            {
                room["outdoor"] = true;
                room["open"] = new JsonArray([.. OpenChains(outline.Points, Indoor, cells.SelectMany(c => c.Rings ?? []).SelectMany(r => r)).Select(c => (JsonNode)Loop(c))]);
                room["over"] = g.All(c => In(below, c.Seed));
                room["covered"] = g.All(c => In(above, c.Seed));
            }
            rooms.Add((JsonNode)room);
        }

        // The storey below's roof this storey leaves uncovered: proposed terraces, their open sides away from this storey.
        var terraces = new JsonArray();
        var t = 0;
        var footprint = s.Rings.Select(r => r.Points.ToArray()).ToList();
        foreach (var r in s.Terraces.Where(r => !r.Hole))
            terraces.Add((JsonNode)new JsonObject
            {
                ["key"] = $"{label}|terrace#{++t}", ["loop"] = Loop(r.Points), ["area"] = Math.Round(r.Area, 6),
                ["open"] = new JsonArray([.. OpenChains(r.Points, q => Polygon2.Inside(footprint, q), s.Rings.SelectMany(x => x.Points)).Select(c => (JsonNode)Loop(c))]),
            });

        return new JsonObject
        {
            ["storeyId"] = s.Storey.Id, ["ground"] = index == 0,
            ["walls"] = walls, ["floors"] = floors, ["voids"] = voids, ["rooms"] = rooms, ["terraces"] = terraces,
        };
    }

    /// <summary>Stretches along a line (t from, t to, what) joined end to end while <paramref name="what"/> stays the same.</summary>
    static List<(double, double, string)> Join(List<(double T0, double T1, string Space)> xs, Func<(double T0, double T1, string Space), string> what)
    {
        var o = new List<(double, double, string)>();
        foreach (var x in xs)
        {
            var w = what(x);
            if (o.Count > 0 && o[^1].Item3 == w && Math.Abs(o[^1].Item2 - x.T0) < 1e-6) o[^1] = (o[^1].Item1, x.T1, w);
            else o.Add((x.T0, x.T1, w));
        }
        return o;
    }

    /// <summary>The stretches two outlines share (collinear sides that overlap), each once, along the first one's sides.</summary>
    public static IEnumerable<(Vec2 A, Vec2 B)> Shared(IReadOnlyList<Vec2> p, IReadOnlyList<Vec2> q)
    {
        var closedQ = q.Count > 2;
        for (var i = 0; i < p.Count; i++)
        {
            var (a, b) = (p[i], p[(i + 1) % p.Count]);
            if ((b - a).Length < 1e-9) continue;
            var d = (b - a).Normalized();
            var len = (b - a).Length;
            for (var j = 0; j < (closedQ ? q.Count : q.Count - 1); j++)
            {
                var (c, e) = (q[j], q[(j + 1) % q.Count]);
                if (Math.Abs(Vec2.Cross(d, c - a)) > 1e-5 || Math.Abs(Vec2.Cross(d, e - a)) > 1e-5) continue;
                var (t0, t1) = (Vec2.Dot(c - a, d), Vec2.Dot(e - a, d));
                var (lo, hi) = (Math.Max(0, Math.Min(t0, t1)), Math.Min(len, Math.Max(t0, t1)));
                if (hi - lo > 1e-4) yield return (a + d * lo, a + d * hi);
            }
        }
    }

    /// <summary>
    /// A loop's open sides (its region on its left): each side cut where another outline's corner lies on it, a piece open when the
    /// point just outside it is not <paramref name="closed"/>; joined into polylines along the loop.
    /// </summary>
    public static List<List<Vec2>> OpenChains(IReadOnlyList<Vec2> loop, Func<Vec2, bool> closed, IEnumerable<Vec2>? cuts = null)
    {
        var subs = new List<(Vec2 A, Vec2 B, bool Open)>();
        var extra = cuts?.ToList() ?? [];
        for (var i = 0; i < loop.Count; i++)
        {
            var (a, b) = (loop[i], loop[(i + 1) % loop.Count]);
            var d = (b - a).Normalized();
            var len = (b - a).Length;
            var ts = new List<double> { 0, len };
            foreach (var c in extra) if (Math.Abs(Vec2.Cross(d, c - a)) < 1e-5 && Vec2.Dot(c - a, d) is var t && t > 1e-5 && t < len - 1e-5) ts.Add(t);
            ts.Sort();
            var right = new Vec2(d.Y, -d.X);
            for (var k = 0; k + 1 < ts.Count; k++)
            {
                if (ts[k + 1] - ts[k] < 1e-6) continue;
                var mid = a + d * ((ts[k] + ts[k + 1]) / 2) + right * 1e-3;
                subs.Add((a + d * ts[k], a + d * ts[k + 1], !closed(mid)));
            }
        }
        var o = new List<List<Vec2>>();
        if (subs.Count == 0 || subs.All(x => !x.Open)) return o;
        var start = subs.FindIndex(x => !x.Open) + 1;
        if (start == 0)
        {
            o.Add(Straight([.. subs.Select(x => x.A), subs[0].A]));
            return o;
        }
        List<Vec2>? cur = null;
        for (var k = 0; k < subs.Count; k++)
        {
            var x = subs[(start + k) % subs.Count];
            if (!x.Open) { if (cur != null) o.Add(Straight(cur)); cur = null; continue; }
            cur ??= [x.A];
            cur.Add(x.B);
        }
        if (cur != null) o.Add(Straight(cur));
        return o;
    }

    static List<Vec2> Straight(List<Vec2> pts)
    {
        var o = new List<Vec2>();
        foreach (var p in pts)
        {
            if (o.Count > 0 && (p - o[^1]).Length < 1e-9) continue;
            if (o.Count >= 2 && Math.Abs(Vec2.Cross((o[^1] - o[^2]).Normalized(), (p - o[^1]).Normalized())) < 1e-9 && Vec2.Dot(o[^1] - o[^2], p - o[^1]) > 0) o[^1] = p;
            else o.Add(p);
        }
        return o;
    }
}
