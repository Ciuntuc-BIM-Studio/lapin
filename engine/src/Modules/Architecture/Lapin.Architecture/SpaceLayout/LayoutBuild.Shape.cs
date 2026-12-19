using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.Shell;

namespace Lapin.Architecture.SpaceLayout;

public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        /// <summary>A point of the layout's grid (m) in the plan.</summary>
        Vec2 W(Vec2 p) => _frame.Place(p.X, p.Y);

        /// <summary>
        /// The shaped storeys (docs/plan-space-layout.md §1.12) as the build takes a storey given as it is (<c>rules.raw</c>, the
        /// shell's cut storeys' way, decision 3754): their walls on the runs with their arcs, the floor on the silhouette, the
        /// spaces with their sides, the outdoor spaces with their open sides, the storey below's roof they leave uncovered; placed
        /// by the layout's frame. Each keyed by the spaces it lies between, so built again it keeps its id.
        /// </summary>
        void ShapedStoreys(Dictionary<string, string> storeys)
        {
            var shaped = plan.Storeys.Select((s, i) => (s, i)).Where(x => x.s.Shape != null).ToList();
            if (shaped.Count == 0) return;
            var raw = rules["raw"] as JsonObject ?? (JsonObject)(rules["raw"] = new JsonObject());
            foreach (var (s, si) in shaped)
            {
                var o = ShapedRaw(s, si, storeys[s.Name]);
                raw[s.Name] = o;
                foreach (var list in new[] { "walls", "rooms" })
                    foreach (var item in o[list] as JsonArray ?? []) if ((string?)item?["key"] is { } rk) Wanted.Add(rk);
            }
        }

        JsonObject ShapedRaw(StoreyPlan s, int si, string storeyId)
        {
            var shape = s.Shape!;
            string Name(int k) => k < 0 ? LayoutText.Outside : Prog(k).Id;
            var walls = new JsonArray();
            foreach (var w in shape.Walls)
            {
                var wall = new JsonObject { ["key"] = w.Key, ["a"] = J(W(w.A)), ["b"] = J(W(w.B)), ["role"] = w.Role };
                if (w.Rise != 0) wall["arc"] = Math.Round(w.Rise, 6);
                walls.Add((JsonNode)wall);
            }

            // The floor on the silhouette: each outline with its holes, their arcs beside them.
            var floors = new JsonArray();
            var n = 0;
            foreach (var group in Groups(shape.Silhouette))
            {
                var floor = new JsonObject
                {
                    ["key"] = n++ == 0 ? $"{s.Name}|slab" : $"{s.Name}|slab#{n}",
                    ["loops"] = new JsonArray([.. group.Select(r => (JsonNode)new JsonArray([.. r.Corners.Select(p => (JsonNode)J(W(p)))]))]),
                };
                if (group.Any(r => r.HasArcs)) floor["arcs"] = new JsonArray([.. group.Select(r => (JsonNode)new JsonArray([.. r.Rises.Select(x => (JsonNode)Math.Round(x, 6))]))]);
                floors.Add((JsonNode)floor);
            }

            // Each space: a point inside it, its outline (in chords: what a void, an outdoor space's floor and a stair are cut to),
            // its exact area, its sides (straight ones: what doors and windows go in).
            var below = si > 0 ? plan.Storeys[si - 1] : null;
            var above = si + 1 < plan.Storeys.Count ? plan.Storeys[si + 1] : null;
            var rooms = new JsonArray();
            foreach (var sp in s.Spaces)
            {
                var k = sp.Index;
                var rings = shape.Regions[k];
                var outer = rings.Where(r => !r.Hole).MaxBy(r => r.Area)!;
                var sides = new JsonArray();
                foreach (var e in shape.Edges.Where(e => e.Left == k || e.Right == k))
                {
                    var x = e.Left == k ? e : e.Flipped();
                    if (x.Rise != 0) continue;
                    sides.Add((JsonNode)new JsonObject { ["a"] = J(W(x.A)), ["b"] = J(W(x.B)), ["role"] = x.Role, ["other"] = Name(x.Right) });
                }
                var seed = new Vec2(Mm.M(sp.Seed.X), Mm.M(sp.Seed.Y));
                var room = new JsonObject
                {
                    ["key"] = $"{s.Name}|space|{sp.Space.Id}", ["space"] = sp.Space.Id, ["at"] = J(W(seed)), ["name"] = sp.Space.DisplayName,
                    ["kind"] = sp.Space.Kind, ["area"] = Math.Round(sp.Area, 6),
                    ["loop"] = new JsonArray([.. outer.Points().Select(p => (JsonNode)J(W(p)))]),
                    ["sides"] = sides,
                };
                if (sp.Space.RoomFunction is { Length: > 0 } f) room["function"] = f;
                if (!SpaceKinds.Inside(sp.Space.Kind))
                {
                    room["outdoor"] = true;
                    var loop = outer.Points().Select(W).ToList();
                    var inside = shape.Silhouette.Select(r => r.Points().Select(W).ToArray()).ToList();
                    room["open"] = new JsonArray([.. ShellRaw.OpenChains(loop, q => Polygon2.Inside(inside, q), shape.Regions.Values.SelectMany(x => x).SelectMany(r => r.Points().Select(W)))
                        .Select(c => (JsonNode)new JsonArray([.. c.Select(p => (JsonNode)J(p))]))]);
                    bool RoomAt(StoreyPlan? other) => other != null && other.OwnerAt(sp.Seed.X, sp.Seed.Y) is var o && o >= 0 && SpaceKinds.Inside(Prog(o).Kind);
                    room["over"] = RoomAt(below);
                    room["covered"] = RoomAt(above);
                }
                rooms.Add((JsonNode)room);
            }

            // The storey below's roof it leaves uncovered: proposed terraces, their open sides away from this storey.
            var terraces = new JsonArray();
            var t = 0;
            var footprint = shape.Silhouette.Select(r => r.Points().Select(W).ToArray()).ToList();
            foreach (var (loop, _) in s.Comparison?.Terraces ?? [])
            {
                var pts = loop.Points.Select(p => W(new Vec2(Mm.M(p.X), Mm.M(p.Y)))).ToList();
                terraces.Add((JsonNode)new JsonObject
                {
                    ["key"] = $"{s.Name}|terrace#{++t}", ["loop"] = new JsonArray([.. pts.Select(p => (JsonNode)J(p))]), ["area"] = Math.Round(loop.Area, 6),
                    ["open"] = new JsonArray([.. ShellRaw.OpenChains(pts, q => Polygon2.Inside(footprint, q), footprint.SelectMany(r => r)).Select(c => (JsonNode)new JsonArray([.. c.Select(p => (JsonNode)J(p))]))]),
                });
            }
            return new JsonObject
            {
                ["storeyId"] = storeyId, ["ground"] = si == 0,
                ["walls"] = walls, ["floors"] = floors, ["voids"] = new JsonArray(), ["rooms"] = rooms, ["terraces"] = terraces,
            };
        }

        /// <summary>Rings as outlines, each with the holes after it.</summary>
        static IEnumerable<List<ShapeRing>> Groups(IReadOnlyList<ShapeRing> rings)
        {
            List<ShapeRing>? cur = null;
            foreach (var r in rings)
            {
                if (!r.Hole) { if (cur != null) yield return cur; cur = [r]; }
                else cur?.Add(r);
            }
            if (cur != null) yield return cur;
        }

        /// <summary>
        /// A loop with arcs (its region on its left) with each side moved off its line or circle by the wall built on it, as
        /// <see cref="ShiftPoly"/> does for straight ones: a straight side along its line, an arc to a circle round the same centre;
        /// the corners where the moved sides meet, nearest the corners they were; the arcs' rises through their middles moved.
        /// </summary>
        (List<Vec2> Corners, double[] Rises) ShiftArcs(IReadOnlyList<Vec2> pts, IReadOnlyList<double> rises, IReadOnlyList<string> walls, bool outward, bool core = false)
        {
            var n = pts.Count;
            var sides = new (PathCurve C, double D)[n];
            for (var i = 0; i < n; i++)
            {
                var c = new PathCurve(pts[i], pts[(i + 1) % n], rises[i]);
                var d = 0.0;
                Entity? best = null;
                var bestOverlap = 1e-3;
                foreach (var id in walls)
                {
                    if (ctx.Model.Get(id) is not { } w) continue;
                    var wc = PathCurve.Of(w);
                    if (wc.IsArc != c.IsArc) continue;
                    if (c.IsArc ? (wc.Centre - c.Centre).Length > 1e-3 || Math.Abs(wc.Radius - c.Radius) > 1e-3
                        : Math.Abs(Vec2.Cross((c.End - c.Start).Normalized(), wc.Start - c.Start)) > 1e-3 || Math.Abs(Vec2.Cross((c.End - c.Start).Normalized(), wc.End - c.Start)) > 1e-3) continue;
                    var (t0, t1) = (c.Project(wc.Start), c.Project(wc.End));
                    var overlap = Math.Min(Math.Max(t0, t1), c.Length) - Math.Max(Math.Min(t0, t1), 0);
                    if (overlap > bestOverlap) (best, bestOverlap) = (w, overlap);
                }
                if (best != null)
                {
                    var wc = PathCurve.Of(best);
                    var same = c.IsArc ? Math.Sign(wc.Rise) == Math.Sign(c.Rise) : Vec2.Dot(wc.End - wc.Start, c.End - c.Start) > 0;
                    var (left, rightFace) = Faces(best, outward || core);
                    d = outward ? (same ? rightFace : left) : -(same ? left : rightFace);
                }
                sides[i] = (c, d);
            }
            // Each moved side as a carrier: a line (point, direction) or a circle (centre, radius).
            (bool Arc, Vec2 P, Vec2 D, double R) Carrier(int i)
            {
                var (c, d) = sides[i];
                if (!c.IsArc) { var dir = (c.End - c.Start).Normalized(); return (false, c.Start + new Vec2(dir.Y, -dir.X) * d, dir, 0); }
                // To its right: away from the centre when it turns anticlockwise (the centre on its left), toward it else.
                return (true, c.Centre, default, c.Radius + (c.Rise < 0 ? d : -d));
            }
            Vec2 MoveOnto(int i, Vec2 p)
            {
                var k = Carrier(i);
                return k.Arc ? k.P + (p - k.P).Normalized() * k.R : k.P + k.D * Vec2.Dot(p - k.P, k.D);
            }
            var corners = new List<Vec2>(n);
            for (var i = 0; i < n; i++)
            {
                var (p, q) = (Carrier((i + n - 1) % n), Carrier(i));
                var hint = MoveOnto(i, pts[i]);
                var meet = Meet2(p, q, hint);
                corners.Add(meet ?? hint);
            }
            var outRises = new double[n];
            for (var i = 0; i < n; i++)
            {
                var c = sides[i].C;
                if (!c.IsArc) continue;
                var mid = MoveOnto(i, c.PointAt(c.Length / 2));
                outRises[i] = Math.Round(PathCurve.RiseThrough(corners[i], corners[(i + 1) % n], mid), 9);
            }
            return (corners, outRises);
        }

        static Vec2? Meet2((bool Arc, Vec2 P, Vec2 D, double R) a, (bool Arc, Vec2 P, Vec2 D, double R) b, Vec2 hint)
        {
            List<Vec2> pts;
            if (!a.Arc && !b.Arc)
            {
                var den = Vec2.Cross(a.D, b.D);
                if (Math.Abs(den) < 1e-12) return null;
                return a.P + a.D * (Vec2.Cross(b.P - a.P, b.D) / den);
            }
            if (a.Arc && b.Arc)
            {
                var d = (b.P - a.P).Length;
                if (d < 1e-12 || d > a.R + b.R + 1e-9 || d < Math.Abs(a.R - b.R) - 1e-9) return null;
                var t = (a.R * a.R - b.R * b.R + d * d) / (2 * d);
                var h = Math.Sqrt(Math.Max(0, a.R * a.R - t * t));
                var u = (b.P - a.P) * (1 / d);
                var m = a.P + u * t;
                pts = [m + u.Perp * h, m - u.Perp * h];
            }
            else
            {
                var (line, circle) = a.Arc ? (b, a) : (a, b);
                var f = line.P - circle.P;
                var bb = Vec2.Dot(f, line.D);
                var disc = bb * bb - (Vec2.Dot(f, f) - circle.R * circle.R);
                if (disc < -1e-9) return null;
                var sq = Math.Sqrt(Math.Max(0, disc));
                pts = [line.P + line.D * (-bb - sq), line.P + line.D * (-bb + sq)];
            }
            return pts.MinBy(p => (p - hint).Length);
        }
    }
}
