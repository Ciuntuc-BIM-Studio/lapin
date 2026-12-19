using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.Stairs;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The stair block made a stair (docs/plan-space-layout.md §1.6, decision 3586; stage 5): on each storey whose stair goes on to
/// the next one, an <c>IfcStair</c> from that storey to the next, fitted in the block (inside its walls' faces): straight when the
/// block is long and narrow (its long side at least twice its short one), else a dog-leg (two flights and a half landing); the one
/// that fits when the first does not, a narrower width (down to 0.80 m) before that, else the first, said. Turned to the way the
/// block is used (decision 3814): it arrives where the block is left on the storey above (onto the hall), and starts where it is
/// entered on its own (its open sides, or a door a need puts in its wall; a hall's first), straight through the side or alongside
/// it, the arrival first; what cannot be met is said; a block with nothing known of its access keeps the flights along its long
/// side from its west or south end, turning left, as before. The slab's void is the
/// block's (made from the storey above, stage 1), so the stair asks for none of its own. <c>rules.stair</c>: <c>false</c> (none),
/// or <c>{shape: auto | straight | dogleg, width, type}</c> (a stair type by name, its shape then kept).
/// </summary>
public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        readonly JsonArray _stairs = [];

        void Stair(int si, StoreyPlan s, Entity storey, List<(Run Run, string Id)> built)
        {
            var nextLabel = Beside(s.Name, +1);
            if (StoreyOf(nextLabel) is not { } top) return;
            foreach (var sp in s.Spaces.Where(x => x.Space.Kind == SpaceKinds.Stair && HasSpace(nextLabel, x.Space.Id)))
            {
                var outline = sp.Outline.First(l => !l.Hole);
                // Worked out in the layout's own grid (a turned layout's block is still a rectangle on its axes), placed by its frame.
                StairIn($"{s.Name}|stair|{sp.Space.Id}", s.Name, sp.Space.Id, storey, top, [.. Shift(outline, built, slabOut: false).Select(_frame.Local)], outline.Points.Count == 4, inGrid: true);
            }
        }

        /// <summary>
        /// A stair in a block (<paramref name="pts"/>: inside its walls' faces), from <paramref name="storey"/> to <paramref name="top"/>,
        /// on a grid storey or a cut one. A block that is a rectangle on the axes takes it as before; a block of another shape (a cut
        /// storey's cell: a leaning side, a diagonal knife) takes the stair where it fits in the shape itself (<see cref="FitIn"/>),
        /// turned along one of its sides, rather than in its bounding box; a stair that fits nowhere in it is made as it is and said.
        /// </summary>
        /// <para>With <paramref name="inGrid"/> the block is given in the layout's grid (<see cref="LayoutFrames.Placed.Local"/>): the stair is worked out there and placed by the frame.</para>
        void StairIn(string key, string storeyName, string spaceId, Entity storey, Entity top, List<Vec2> pts, bool rectangle, bool inGrid = false)
        {
            var cfg = rules["stair"];
            if (cfg is JsonValue v && v.TryGetValue<bool>(out var on) && !on) return;
            var o = cfg as JsonObject;
            {
                Wanted.Add(key);
                var (x0, x1, y0, y1) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
                // A rectangle on the axes (a grid storey's block): its box is its shape. Any other: the shape itself.
                var shaped = !(rectangle && pts.Count == 4 && Enumerable.Range(0, 4).All(i => Math.Abs(pts[i].X - pts[(i + 1) % 4].X) < 1e-6 || Math.Abs(pts[i].Y - pts[(i + 1) % 4].Y) < 1e-6));
                var (bw, bh) = (x1 - x0, y1 - y0);
                var height = top.Num("elevation") - storey.Num("elevation");
                if (height <= 0.3) { _warnings.Add($"The storey over {storeyName} is not above it: no stair."); return; }

                // The candidates: the type named (its own shape), else straight and dog-leg in the order the block's proportions say.
                var (lng, sht) = (Math.Max(bw, bh), Math.Min(bw, bh));
                var shape = ((string?)o?["shape"])?.ToLowerInvariant() ?? "auto";
                List<(Entity Type, string Shape)> types;
                if ((string?)o?["type"] is { Length: > 0 } named)
                {
                    var t = (ctx.Model.Get(named) is { Class: IfcClass.StairType } byId ? byId : ctx.Model.OfClass(IfcClass.StairType).FirstOrDefault(x => x.Name == named))
                        ?? throw new CommandException($"There is no stair type „{named}”.");
                    types = [(t, (StairSpec.From(t.Attrs["spec"]) ?? StairSpec.Default()).Shape)];
                }
                else
                {
                    var straight = lng >= 2 * sht;
                    var order = shape switch
                    {
                        "straight" => new[] { "concrete" },
                        "dogleg" or "dog-leg" or "u" => ["dogleg"],
                        _ => straight ? ["concrete", "dogleg"] : ["dogleg", "concrete"],
                    };
                    types = [.. order.Select(k => (Type: (Entity)StairsModule.LibraryType(ctx, k), Shape: k == "concrete" ? "straight" : "u"))];
                }
                var asked = Json.Number(o?["width"]);
                // Where the block is entered on its storey and left on the one above (its open sides, or a door a need puts in
                // a wall of it, toward a hall first): the stair turned so it starts at the one and arrives at the other.
                Access? InGrid(Access? x) => x == null || !inGrid ? x : x with { Sides = [.. x.Sides.Select(p => (_frame.Local(p.A), _frame.Local(p.B)))] };
                var below = InGrid(AccessAt(storeyName, spaceId));
                var upLabel = Beside(storeyName, +1);
                var above = InGrid(AccessAt(upLabel, spaceId));
                var aware = below != null || above != null;
                var mid = shaped ? Polygon2.Centroid(pts) : new Vec2((x0 + x1) / 2, (y0 + y1) / 2);
                var (wantStart, wantArrive) = (below != null ? 2 : 0, above != null ? 2 : 0);
                Placed? fit = null, first = null;
                var done = false;
                var group = 0;
                foreach (var (type, shp) in types)
                {
                    var spec = StairSpec.From(type.Attrs["spec"]) ?? StairSpec.Default();
                    var w0 = asked ?? (shp == "u" ? Math.Min(spec.Width, Math.Max(0.8, (sht - spec.Gap) / 2)) : Math.Min(spec.Width, Math.Max(0.8, sht)));
                    for (var w = w0; w >= Math.Min(0.8, w0) - 1e-9; w -= 0.05)
                    {
                        group++;
                        var r = StairSolver.Resolve(spec, height, new StairInputs(Width: w), turnLeft: true);
                        var foot = r.Footprint().SelectMany(x => x).ToList();
                        var (lx0, lx1, ly0, ly1) = (foot.Min(p => p.X), foot.Max(p => p.X), foot.Min(p => p.Y), foot.Max(p => p.Y));
                        // The flights along the block's long side, starting at its west or south end.
                        var alongX = (lx1 - lx0 >= ly1 - ly0) == (bw >= bh);
                        var rot = alongX ? 0.0 : 90.0;
                        var (dx, dy) = alongX ? (lx1 - lx0, ly1 - ly0) : (ly1 - ly0, lx1 - lx0);
                        var c = new Vec2((lx0 + lx1) / 2, (ly0 + ly1) / 2);
                        var cr = alongX ? c : new Vec2(-c.Y, c.X);
                        var at = new Vec2((x0 + x1) / 2, (y0 + y1) / 2) - cr;
                        var candidate = new Placed(type, w, rot, at, dx, dy, true, 0, 0, 0, group);
                        first ??= candidate;
                        if (aware)
                        {
                            // Every turning that fits (both ways round, each turn of a dog-leg), today's first: the one whose arrival
                            // and then whose start meet the block's access best, the nearest them on a tie, else the earlier.
                            foreach (var left in new[] { true, false })
                            {
                                var rr = left ? r : StairSolver.Resolve(spec, height, new StairInputs(Width: w), turnLeft: false);
                                var fp = rr.Footprint().SelectMany(x => x).ToList();
                                var (ex, ey) = (fp.Max(p => p.X) - fp.Min(p => p.X), fp.Max(p => p.Y) - fp.Min(p => p.Y));
                                var cl = new Vec2((fp.Min(p => p.X) + fp.Max(p => p.X)) / 2, (fp.Min(p => p.Y) + fp.Max(p => p.Y)) / 2);
                                var parts = Parts(rr);
                                foreach (var (deg, centre, pdx, pdy) in Placements(pts, shaped, (x0, x1, y0, y1), mid, rot, ex, ey, below, above))
                                {
                                    var a = deg * Math.PI / 180;
                                    var u = new Vec2(Math.Cos(a), Math.Sin(a));
                                    Vec2 World(Vec2 q) => u * q.X + u.Perp * q.Y;
                                    var pAt = centre - World(cl);
                                    // Whether a rectangle in plan is clear of the stair's parts: none over it, or none lower over it than
                                    // the headroom (one walks under the upper flight's end to the first step).
                                    bool Clear(Vec2[] q)
                                    {
                                        var lq = q.Select(p => new Vec2(Vec2.Dot(p - pAt, u), Vec2.Dot(p - pAt, u.Perp))).ToList();
                                        var (qx0, qx1, qy0, qy1) = (lq.Min(p => p.X) + 1e-4, lq.Max(p => p.X) - 1e-4, lq.Min(p => p.Y) + 1e-4, lq.Max(p => p.Y) - 1e-4);
                                        return !parts.Any(b => b.X0 < qx1 && b.X1 > qx0 && b.Y0 < qy1 && b.Y1 > qy0
                                            && b.Under(Math.Max(b.X0, qx0), Math.Min(b.X1, qx1), Math.Max(b.Y0, qy0), Math.Min(b.Y1, qy1)) < spec.Rules.Headroom - 1e-6);
                                    }
                                    var (fa, fd, fl, fw) = rr.Foot;
                                    var st = Meets(below, mid, pAt + World(fa), World(fd), World(fl), fw, rr.Tread, leaving: false, Clear);
                                    var (ta, td) = rr.Top;
                                    var tw = rr.Flights.Count > 0 ? rr.WidthOf(rr.Flights[^1]) : rr.Width;
                                    var ar = Meets(above, mid, pAt + World(ta), World(td), World(td).Perp, tw, rr.Tread, leaving: true, Clear);
                                    var p = new Placed(type, w, deg, pAt, pdx, pdy, left, st.Score, ar.Score, st.Off + ar.Off, group);
                                    // A narrower width or the other type only when it meets the access better; within one, the nearest.
                                    if (fit is not { } b || (p.Arrive, p.Start).CompareTo((b.Arrive, b.Start)) > 0
                                        || (p.Arrive, p.Start) == (b.Arrive, b.Start) && p.Group == b.Group && p.Off < b.Off - 1e-9) fit = p;
                                }
                            }
                            done = fit is { } best && best.Start == wantStart && best.Arrive == wantArrive;
                            if (done || asked != null) break;
                            continue;
                        }
                        if (shaped)
                        {
                            // In the block's own shape: turned along one of its sides, where it fits nearest the block's middle.
                            if (FitIn(pts, lx1 - lx0, ly1 - ly0) is { } placed)
                            {
                                var a = placed.Rot * Math.PI / 180;
                                var cw = new Vec2(c.X * Math.Cos(a) - c.Y * Math.Sin(a), c.X * Math.Sin(a) + c.Y * Math.Cos(a));
                                fit = candidate with { Rot = placed.Rot, At = placed.Centre - cw };
                                break;
                            }
                        }
                        else if (dx <= bw + 1e-6 && dy <= bh + 1e-6) { fit = candidate; break; }
                        if (asked != null) break;
                    }
                    if (done || (!aware && fit != null)) break;
                }
                var chosen = fit ?? first!.Value;
                if (fit == null)
                    _warnings.Add(shaped
                        ? $"The stair „{spaceId}” on {storeyName} needs {chosen.Dx:0.00} × {chosen.Dy:0.00} m and does not fit in its block's shape ({bw:0.00} × {bh:0.00} m across, inside its walls): made as it is, larger than its block."
                        : $"The stair „{spaceId}” on {storeyName} needs {chosen.Dx:0.00} × {chosen.Dy:0.00} m, its block has {bw:0.00} × {bh:0.00} m inside its walls: made as it is, larger than its block.");
                else if (aware)
                {
                    if (above != null && chosen.Arrive == 0)
                        _warnings.Add($"The stair „{spaceId}” from {storeyName} does not arrive onto {above.Toward} on {upLabel}: no turning of it that does fits in its block ({bw:0.00} × {bh:0.00} m inside its walls).");
                    if (below != null && chosen.Start == 0)
                        _warnings.Add($"The stair „{spaceId}” on {storeyName} does not have its first step toward {below.Toward}: no turning of it that does fits in its block" +
                            (above != null && chosen.Arrive > 0 ? $" with its arrival onto {above.Toward} on {upLabel}, which comes first." : $" ({bw:0.00} × {bh:0.00} m inside its walls)."));
                }
                // In the plan: placed and turned by the layout's frame when worked out in its grid.
                var (placedAt, rotation) = inGrid && !_frame.IsIdentity ? (_frame.Place(chosen.At.X, chosen.At.Y), Turned(chosen.Rot + _frame.Angle)) : (chosen.At, chosen.Rot);
                var id = Make(key, IfcClass.Stair, () =>
                {
                    var made = Cmd("architecture.addStair", new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["typeId"] = chosen.Type.Id, ["x"] = Math.Round(placedAt.X, 6), ["y"] = Math.Round(placedAt.Y, 6),
                        ["rotation"] = rotation, ["turn"] = chosen.Left ? "left" : "right", ["width"] = Math.Round(chosen.Width, 4), ["topStoreyId"] = top.Id,
                    });
                    // The block's void in the floor above is the stair's opening: it asks for none of its own.
                    Cmd("architecture.updateStair", new JsonObject { ["id"] = (string)made!["id"]!, ["noOpening"] = true });
                    return made;
                });
                Count("stairs");
                _stairs.Add((JsonNode)new JsonObject
                {
                    ["storey"] = storeyName, ["space"] = spaceId, ["id"] = id, ["type"] = chosen.Type.Name, ["width"] = Math.Round(chosen.Width, 3),
                    ["fits"] = fit != null, ["footprint"] = new JsonArray(Math.Round(chosen.Dx, 3), Math.Round(chosen.Dy, 3)), ["block"] = new JsonArray(Math.Round(bw, 3), Math.Round(bh, 3)),
                    ["rotation"] = rotation, ["turn"] = chosen.Left ? "left" : "right",
                    ["start"] = below == null ? null : AccessWord(chosen.Start), ["arrival"] = above == null ? null : AccessWord(chosen.Arrive),
                });
            }
        }

        /// <summary>
        /// A stair's flights and landings in its own frame, each with its box and how low its underside comes over a part of that box
        /// (a flight's soffit rising with its treads, from its waist; a landing's from its thickness).
        /// </summary>
        static List<(double X0, double X1, double Y0, double Y1, Func<double, double, double, double, double> Under)> Parts(Resolved r)
        {
            var c = r.Spec.Construction;
            static (double, double, double, double) Box(Vec2[] q) => (q.Min(p => p.X), q.Max(p => p.X), q.Min(p => p.Y), q.Max(p => p.Y));
            var o = new List<(double, double, double, double, Func<double, double, double, double, double>)>();
            foreach (var f in r.Flights)
            {
                var (x0, x1, y0, y1) = Box(r.FlightOutline(f));
                o.Add((x0, x1, y0, y1, (a0, a1, b0, b1) =>
                {
                    // The nearest the flight's start over that part, where its soffit is lowest.
                    var s = new[] { new Vec2(a0, b0), new Vec2(a1, b0), new Vec2(a1, b1), new Vec2(a0, b1) }.Min(p => Vec2.Dot(p - f.Start, f.Dir));
                    return f.Z0 + Math.Max(0, s) / Math.Max(r.Tread, 1e-6) * r.RiserHeight - c.Waist * 1.2;
                }));
            }
            foreach (var l in r.Landings)
            {
                var (x0, x1, y0, y1) = Box(l.Outline);
                o.Add((x0, x1, y0, y1, (_, _, _, _) => l.Z - c.LandingThickness));
            }
            foreach (var w in r.Winders)
            {
                var (x0, x1, y0, y1) = Box(w.Outline);
                o.Add((x0, x1, y0, y1, (_, _, _, _) => w.Z - r.RiserHeight - c.Waist * 1.2));
            }
            return o;
        }

        /// <summary>A stair as it may be placed in its block: its type, width, turning, foot, extent, turn, how its start and its arrival meet the block's access (<see cref="Meets"/>), and which of the types and widths tried it is (the first, the widest of the first type).</summary>
        readonly record struct Placed(Entity Type, double Width, double Rot, Vec2 At, double Dx, double Dy, bool Left, int Start, int Arrive, double Off, int Group);

        /// <summary>The sides a stair block is reached by on a storey, and the spaces they lead to (named in what is said).</summary>
        sealed record Access(List<(Vec2 A, Vec2 B)> Sides, string Toward);

        /// <summary>An angle in degrees brought into [0, 360), rounded as the stair tool keeps it.</summary>
        static double Turned(double deg) => Math.Round(((deg % 360) + 360) % 360, 9);

        static string AccessWord(int score) => score switch { 2 => "ahead", 1 => "beside", _ => "none" };

        /// <summary>
        /// How a stair block is entered on a storey (a grid one or a cut one): its sides toward a room that are open (no wall: the
        /// role open or none) or in a wall a <c>need … door</c> line puts a door in from that room; those toward a circulation room
        /// (a hall, a corridor) alone when there are any. Null when nothing is known: the block not on that storey, no such side.
        /// </summary>
        Access? AccessAt(string? label, string spaceId)
        {
            if (label == null) return null;
            List<Side> sides;
            if (plan.Storeys.FirstOrDefault(s => s.Name == label) is { } st)
            {
                if (st.Spaces.FirstOrDefault(x => x.Space.Id == spaceId) is not { } sp) return null;
                sides = Sides(st, sp);
            }
            else if ((rules["raw"]?[label]?["rooms"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(r => (string?)r["space"] == spaceId) is { } rec) sides = RawSides(rec);
            else return null;
            var k = plan.Layout.Programme.Select((p, i) => (p.Id, i)).Where(x => x.Id == spaceId).Select(x => x.i).DefaultIfEmpty(-1).First();
            bool DoorFrom(int other) => k >= 0 && plan.Layout.Needs.Any(n => n.Kind == NeedKinds.Door && n.B != null
                && LayoutChecks.Resolve(plan.Layout, n.A).Contains(other) && LayoutChecks.Resolve(plan.Layout, n.B!).Contains(k));
            var ways = sides.Where(p => p.Other >= 0 && p.Other != k && Prog(p.Other).Kind == SpaceKinds.Room && p.Length > 0.3
                && (p.Role is SegmentRoles.Open or SegmentRoles.None || (SegmentRoles.IsWall(p.Role) && p.Role != SegmentRoles.Shell && DoorFrom(p.Other)))).ToList();
            if (ways.Count == 0) return null;
            var halls = ways.Where(p => Fn(Prog(p.Other)) == "circulation").ToList();
            if (halls.Count > 0) ways = halls;
            return new Access([.. ways.Select(p => (p.A, p.B))], string.Join(", ", ways.Select(p => $"„{Prog(p.Other).DisplayName}”").Distinct()));
        }

        /// <summary>
        /// The places a stair's footprint (<paramref name="ex"/> × <paramref name="ey"/> in its own frame) may take in its block, each
        /// a turning (degrees), the footprint's centre and its extent across x and y: a rectangle on the axes each quarter turn that
        /// fits (today's <paramref name="rot0"/> first, then its half turn, then the others), centred or flush with either end of
        /// each axis; a block of another shape each turning <see cref="FitAll"/> finds, nearest its middle or the middle of a side
        /// it is entered or left by, and its half turn. In the same order on every build.
        /// </summary>
        static IEnumerable<(double Rot, Vec2 Centre, double Dx, double Dy)> Placements(List<Vec2> pts, bool shaped, (double X0, double X1, double Y0, double Y1) box,
            Vec2 mid, double rot0, double ex, double ey, Access? below, Access? above)
        {
            var seen = new HashSet<(double, double, double)>();
            bool New(double rot, Vec2 c) => seen.Add((Math.Round(rot, 6), Math.Round(c.X, 6), Math.Round(c.Y, 6)));
            if (!shaped)
            {
                var (bw, bh) = (box.X1 - box.X0, box.Y1 - box.Y0);
                foreach (var turn in new[] { rot0, rot0 + 180, rot0 + 90, rot0 + 270 })
                {
                    var rot = turn % 360;
                    var (dx, dy) = rot % 180 == 0 ? (ex, ey) : (ey, ex);
                    if (dx > bw + 1e-6 || dy > bh + 1e-6) continue;
                    foreach (var cx in new[] { mid.X, box.X0 + dx / 2, box.X1 - dx / 2 })
                        foreach (var cy in new[] { mid.Y, box.Y0 + dy / 2, box.Y1 - dy / 2 })
                            if (New(rot, new Vec2(cx, cy))) yield return (rot, new Vec2(cx, cy), dx, dy);
                }
                yield break;
            }
            var targets = new List<Vec2> { mid };
            foreach (var access in new[] { below, above })
                foreach (var (a, b) in access?.Sides ?? []) targets.Add((a + b) * 0.5);
            foreach (var target in targets)
                foreach (var (rot, centre) in FitAll(pts, ex, ey, target))
                    foreach (var r in new[] { rot, (rot + 180) % 360 })
                        if (New(r, centre)) yield return (r, centre, ex, ey);
        }

        /// <summary>
        /// How a stair's end meets a block's access (<paramref name="access"/>; <paramref name="mid"/>: a point inside the block): 2
        /// straight through one of its sides (climbing into the block from it; or, <paramref name="leaving"/>, walking out of the
        /// block through it), 1 alongside one (the first or last tread's edge toward it, the flight running along it), 0 neither;
        /// and how far the end is off that side. <paramref name="at"/>, <paramref name="dir"/>: the middle of the first riser and the
        /// way one climbs, or the arrival and the way one walks off; <paramref name="lat"/> across the flight. The arrival is on the
        /// storey above, where the block is the floor's void: it must be on the side (within 0.30 m). The start is on the block's own
        /// floor: it may stand back from the side, the floor between them clear of the stair (<paramref name="clear"/>: whether a
        /// plan rectangle, given by its four corners, is clear of the stair's parts).
        /// </summary>
        static (int Score, double Off) Meets(Access? access, Vec2 mid, Vec2 at, Vec2 dir, Vec2 lat, double width, double tread, bool leaving, Func<Vec2[], bool> clear)
        {
            if (access == null) return (0, 0);
            const double near = 0.30;
            (int Score, double Off) best = (0, 0);
            foreach (var (a, b) in access.Sides)
            {
                var len = (b - a).Length;
                if (len < 1e-6) continue;
                var t = (b - a) * (1 / len);
                var n = t.Perp;
                if (Vec2.Dot(mid - a, n) < 0) n = -n;
                // How far p is in from the side, and whether it lies across from it (between its ends).
                double In(Vec2 p) => Vec2.Dot(p - a, n);
                bool Across(Vec2 p) => Vec2.Dot(p - a, t) is var s && s >= -1e-6 && s <= len + 1e-6;
                bool Reached(Vec2 p, Vec2[] strip, out double off)
                {
                    off = In(p);
                    if (off < -near || !Across(p)) return false;
                    if (off <= near) { off = Math.Abs(off); return true; }
                    return !leaving && clear(strip);
                }
                var into = Vec2.Dot(dir, n) * (leaving ? -1 : 1);
                if (into > 0.99)
                {
                    var d = Math.Max(0, In(at));
                    var (l, r) = (lat * (width / 2), n * -d);
                    if (Reached(at, [at - l, at + l, at + l + r, at - l + r], out var off) && (best.Score < 2 || off < best.Off)) best = (2, off);
                }
                else if (Math.Abs(into) < 0.01 && best.Score < 2)
                    foreach (var side in new[] { -1.0, 1.0 })
                    {
                        var edge = lat * (side * width / 2);
                        if (Vec2.Dot(edge, n) > 0) continue;
                        var q = at + dir * (leaving ? -tread / 2 : tread / 2) + edge;
                        var (e0, e1) = (at + edge, at + edge + dir * (leaving ? -tread : tread));
                        var r = n * -Math.Max(0, In(q));
                        if (Reached(q, [e0, e1, e1 + r, e0 + r], out var off) && (best.Score < 1 || off < best.Off)) best = (1, off);
                    }
            }
            return best;
        }

        /// <summary>
        /// Where a rectangle <paramref name="ex"/> × <paramref name="ey"/> (a stair's footprint, its own x and y) lies inside a polygon
        /// (<paramref name="poly"/>, any shape, any turning): its turning (degrees, the rectangle's x along one of the polygon's sides
        /// or across it, the longest sides first) and its centre, the one nearest the polygon's middle on a 5 cm step; null when it fits
        /// nowhere. Pure and deterministic, so a block built again places its stair where it was.
        /// </summary>
        internal static (double Rot, Vec2 Centre)? FitIn(IReadOnlyList<Vec2> poly, double ex, double ey)
        {
            foreach (var placed in FitAll(poly, ex, ey)) return placed;
            return null;
        }

        /// <summary>
        /// Every turning <see cref="FitIn"/> tries where the rectangle fits, in its order, each with the centre nearest
        /// <paramref name="target"/> (the polygon's middle when none is given) on the same 5 cm step.
        /// </summary>
        internal static IEnumerable<(double Rot, Vec2 Centre)> FitAll(IReadOnlyList<Vec2> poly, double ex, double ey, Vec2? target = null)
        {
            if (poly.Count < 3 || !(ex > 0) || !(ey > 0)) yield break;
            var mid = target ?? Polygon2.Centroid(poly);
            var sides = Enumerable.Range(0, poly.Count).Select(i => poly[(i + 1) % poly.Count] - poly[i]).Where(d => d.Length > 1e-6)
                .Select(d => (Len: d.Length, Deg: Math.Round(Math.Atan2(d.Y, d.X) * 180 / Math.PI, 6)))
                .OrderByDescending(x => Math.Round(x.Len, 6)).ThenBy(x => ((x.Deg % 180) + 180) % 180).ToList();
            var tried = new HashSet<double>();
            const double step = 0.05, eps = 1e-4;
            foreach (var side in sides)
                foreach (var turn in new[] { side.Deg, side.Deg + 90 })
                {
                    var rot = Math.Round(((turn % 360) + 360) % 360, 6);
                    if (Math.Abs(rot - 360) < 1e-9) rot = 0;
                    // A turning and its half-turn hold the same rectangle.
                    if (!tried.Add(Math.Round(rot % 180, 6))) continue;
                    var a = rot * Math.PI / 180;
                    var (u, v) = (new Vec2(Math.Cos(a), Math.Sin(a)), new Vec2(-Math.Sin(a), Math.Cos(a)));
                    var q = poly.Select(p => new Vec2(Vec2.Dot(p, u), Vec2.Dot(p, v))).ToList();
                    var (u0, u1, v0, v1) = (q.Min(p => p.X), q.Max(p => p.X), q.Min(p => p.Y), q.Max(p => p.Y));
                    if (u1 - u0 < ex - 1e-9 || v1 - v0 < ey - 1e-9) continue;
                    var m = new Vec2(Vec2.Dot(mid, u), Vec2.Dot(mid, v));
                    (Vec2 C, double D)? best = null;
                    var nu = (int)Math.Floor((u1 - u0 - ex) / step + 1e-9);
                    var nv = (int)Math.Floor((v1 - v0 - ey) / step + 1e-9);
                    for (var i = 0; i <= nu + 1; i++)
                        for (var j = 0; j <= nv + 1; j++)
                        {
                            // On the step from the low ends, and flush with the high ends last.
                            var s0 = i <= nu ? u0 + i * step : u1 - ex;
                            var t0 = j <= nv ? v0 + j * step : v1 - ey;
                            if (!RectIn(q, s0 + eps, t0 + eps, s0 + ex - eps, t0 + ey - eps)) continue;
                            var c = new Vec2(s0 + ex / 2, t0 + ey / 2);
                            var d = (c - m).Length;
                            if (best == null || d < best.Value.D - 1e-9) best = (c, d);
                        }
                    if (best is { } b) yield return (rot, u * b.C.X + v * b.C.Y);
                }
        }

        /// <summary>Whether an axis-aligned rectangle lies inside a polygon: its corners in, no corner of the polygon in it, no side across it.</summary>
        static bool RectIn(List<Vec2> q, double x0, double y0, double x1, double y1)
        {
            Vec2[] r = [new(x0, y0), new(x1, y0), new(x1, y1), new(x0, y1)];
            if (!r.All(p => Polygon2.Contains(q, p))) return false;
            if (q.Any(p => p.X > x0 && p.X < x1 && p.Y > y0 && p.Y < y1)) return false;
            for (var i = 0; i < q.Count; i++)
            {
                var (a, b) = (q[i], q[(i + 1) % q.Count]);
                for (var k = 0; k < 4; k++)
                    if (Crosses(a, b, r[k], r[(k + 1) % 4])) return false;
            }
            return true;
        }

        static bool Crosses(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
        {
            double O(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
            var (d1, d2, d3, d4) = (O(c, d, a), O(c, d, b), O(a, b, c), O(a, b, d));
            return ((d1 > 1e-12 && d2 < -1e-12) || (d1 < -1e-12 && d2 > 1e-12)) && ((d3 > 1e-12 && d4 < -1e-12) || (d3 < -1e-12 && d4 > 1e-12));
        }
    }
}
