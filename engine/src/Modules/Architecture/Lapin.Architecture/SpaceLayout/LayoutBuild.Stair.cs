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
/// that fits when the first does not, a narrower width (down to 0.80 m) before that, else the first, said. The slab's void is the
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
                StairIn($"{s.Name}|stair|{sp.Space.Id}", s.Name, sp.Space.Id, storey, top, Shift(outline, built, slabOut: false), outline.Points.Count == 4);
            }
        }

        /// <summary>
        /// A stair in a block (<paramref name="pts"/>: inside its walls' faces), from <paramref name="storey"/> to <paramref name="top"/>,
        /// on a grid storey or a cut one. A block that is a rectangle on the axes takes it as before; a block of another shape (a cut
        /// storey's cell: a leaning side, a diagonal knife) takes the stair where it fits in the shape itself (<see cref="FitIn"/>),
        /// turned along one of its sides, rather than in its bounding box; a stair that fits nowhere in it is made as it is and said.
        /// </summary>
        void StairIn(string key, string storeyName, string spaceId, Entity storey, Entity top, List<Vec2> pts, bool rectangle)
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
                (Entity Type, double Width, double Rot, Vec2 At, double Dx, double Dy)? fit = null, first = null;
                foreach (var (type, shp) in types)
                {
                    var spec = StairSpec.From(type.Attrs["spec"]) ?? StairSpec.Default();
                    var w0 = asked ?? (shp == "u" ? Math.Min(spec.Width, Math.Max(0.8, (sht - spec.Gap) / 2)) : Math.Min(spec.Width, Math.Max(0.8, sht)));
                    for (var w = w0; w >= Math.Min(0.8, w0) - 1e-9; w -= 0.05)
                    {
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
                        var candidate = (type, w, rot, at, dx, dy);
                        first ??= candidate;
                        if (shaped)
                        {
                            // In the block's own shape: turned along one of its sides, where it fits nearest the block's middle.
                            if (FitIn(pts, lx1 - lx0, ly1 - ly0) is { } placed)
                            {
                                var a = placed.Rot * Math.PI / 180;
                                var cw = new Vec2(c.X * Math.Cos(a) - c.Y * Math.Sin(a), c.X * Math.Sin(a) + c.Y * Math.Cos(a));
                                fit = (type, w, placed.Rot, placed.Centre - cw, dx, dy);
                                break;
                            }
                        }
                        else if (dx <= bw + 1e-6 && dy <= bh + 1e-6) { fit = candidate; break; }
                        if (asked != null) break;
                    }
                    if (fit != null) break;
                }
                var chosen = fit ?? first!.Value;
                if (fit == null)
                    _warnings.Add(shaped
                        ? $"The stair „{spaceId}” on {storeyName} needs {chosen.Dx:0.00} × {chosen.Dy:0.00} m and does not fit in its block's shape ({bw:0.00} × {bh:0.00} m across, inside its walls): made as it is, larger than its block."
                        : $"The stair „{spaceId}” on {storeyName} needs {chosen.Dx:0.00} × {chosen.Dy:0.00} m, its block has {bw:0.00} × {bh:0.00} m inside its walls: made as it is, larger than its block.");
                var id = Make(key, IfcClass.Stair, () =>
                {
                    var made = Cmd("architecture.addStair", new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["typeId"] = chosen.Type.Id, ["x"] = Math.Round(chosen.At.X, 6), ["y"] = Math.Round(chosen.At.Y, 6),
                        ["rotation"] = chosen.Rot, ["turn"] = "left", ["width"] = Math.Round(chosen.Width, 4), ["topStoreyId"] = top.Id,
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
                });
            }
        }

        /// <summary>
        /// Where a rectangle <paramref name="ex"/> × <paramref name="ey"/> (a stair's footprint, its own x and y) lies inside a polygon
        /// (<paramref name="poly"/>, any shape, any turning): its turning (degrees, the rectangle's x along one of the polygon's sides
        /// or across it, the longest sides first) and its centre, the one nearest the polygon's middle on a 5 cm step; null when it fits
        /// nowhere. Pure and deterministic, so a block built again places its stair where it was.
        /// </summary>
        internal static (double Rot, Vec2 Centre)? FitIn(IReadOnlyList<Vec2> poly, double ex, double ey)
        {
            if (poly.Count < 3 || !(ex > 0) || !(ey > 0)) return null;
            var mid = Polygon2.Centroid(poly);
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
                    if (best is { } b) return (rot, u * b.C.X + v * b.C.Y);
                }
            return null;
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
