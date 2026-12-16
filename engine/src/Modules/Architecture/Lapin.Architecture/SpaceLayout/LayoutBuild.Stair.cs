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
        /// fitted in the block's bounding box (a block not a rectangle said), on a grid storey or a cut one.
        /// </summary>
        void StairIn(string key, string storeyName, string spaceId, Entity storey, Entity top, List<Vec2> pts, bool rectangle)
        {
            var cfg = rules["stair"];
            if (cfg is JsonValue v && v.TryGetValue<bool>(out var on) && !on) return;
            var o = cfg as JsonObject;
            {
                Wanted.Add(key);
                var (x0, x1, y0, y1) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
                if (!rectangle) _warnings.Add($"The stair „{spaceId}” on {storeyName} is not a rectangle: the stair is fitted in its bounding box.");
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
                        if (dx <= bw + 1e-6 && dy <= bh + 1e-6) { fit = candidate; break; }
                        if (asked != null) break;
                    }
                    if (fit != null) break;
                }
                var chosen = fit ?? first!.Value;
                if (fit == null) _warnings.Add($"The stair „{spaceId}” on {storeyName} needs {chosen.Dx:0.00} × {chosen.Dy:0.00} m, its block has {bw:0.00} × {bh:0.00} m inside its walls: made as it is, larger than its block.");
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
    }
}
