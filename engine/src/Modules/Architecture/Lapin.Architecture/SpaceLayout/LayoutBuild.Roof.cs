using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.Roofs;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The roof (docs/plan-space-layout.md §1.10, decision 3592; stage 5): on the top storey's silhouette (its walls' line; its
/// outdoor spaces left out, so a terrace stays open), through the roof engine (<c>architecture.addRoof</c>, <c>updateRoof</c>), which
/// works out the hips, ridges and valleys of any outline (a rectangle hipped unaided, an L its valley) and the eaves past the walls;
/// the walls under it follow it as they do any roof of their storey (their <c>roofTop</c>, auto: a gable wall rises to it). Built
/// again, it keeps its GlobalId. <c>rules.roof</c>: <c>"hipped"</c>, or <c>{kind: hipped | gable | shed | flat, pitch (°), overhang
/// (m), gableOverhang, type (a roof type by name or id), style (a roof style's id), parapet (m)}</c>; none without it. A flat roof's
/// <c>parapet</c> (decision 3812): the top storey's shell walls go up past the roof's top by that much, an attic round it.
/// </summary>
public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        readonly JsonArray _roofs = [];

        static readonly Dictionary<string, string> RoofShapes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["hipped"] = "hip", ["hip"] = "hip", ["gable"] = "gable", ["gabled"] = "gable", ["shed"] = "shed", ["mono"] = "shed", ["flat"] = "flat",
            ["mansard"] = "mansard", ["barrel"] = "barrel", ["halfhip"] = "halfhip", ["half-hip"] = "halfhip", ["jerkinhead"] = "halfhip",
        };

        void Roof()
        {
            var spec = rules["roof"];
            if (spec == null || (spec is JsonValue v && v.TryGetValue<bool>(out var on) && !on)) return;
            var o = spec as JsonObject ?? [];
            var kind = spec is JsonValue sv && sv.TryGetValue<string>(out var named) ? named : (string?)o["kind"] ?? "hipped";
            if (!RoofShapes.TryGetValue(kind, out var shape)) throw new CommandException($"A layout's roof is hipped, gable, shed or flat, not „{kind}”.");
            var top = plan.Storeys[^1];
            var storey = _storeys[top.Name];
            var style = (string?)o["style"] ?? (shape == "flat" ? "modern_minimalist" : null);
            string? type = null;
            if ((string?)o["type"] is { Length: > 0 } tn)
                type = (ctx.Model.Get(tn) is { Class: RoofTypes.Class } byId ? byId : ctx.Model.OfClass(RoofTypes.Class).FirstOrDefault(x => x.Name == tn))?.Id
                    ?? throw new CommandException($"There is no roof type „{tn}”.");
            var loops = top.Silhouette.Loops;
            if (loops.Any(l => l.Hole)) _warnings.Add($"The roof over {top.Name} covers its courtyards: a roof with a hole is not made from a layout yet.");
            var k = 0;
            var tops = new List<double>();
            foreach (var loop in loops.Where(l => !l.Hole))
            {
                var key = k++ == 0 ? $"{top.Name}|roof" : $"{top.Name}|roof#{k}";
                Wanted.Add(key);
                var id = Make(key, IfcClass.Roof, () =>
                {
                    var add = new JsonObject { ["storeyId"] = storey, ["points"] = Points(loop.Points.Select(V)) };
                    if (style != null) add["style"] = style;
                    if (type != null) add["typeId"] = type;
                    var made = Cmd("architecture.addRoof", add);
                    var attrs = new JsonObject { ["shape"] = shape };
                    foreach (var f in new[] { "pitch", "overhang", "gableOverhang" }) if (Json.Number(o[f]) is { } x) attrs[f] = x;
                    Cmd("architecture.updateRoof", new JsonObject { ["id"] = (string)made!["id"]!, ["attrs"] = attrs });
                    return made;
                });
                Count("roofs");
                var roof = ctx.Model.Get(id)!;
                if (Roofs.Roof.Resolve(roof, ctx.Model) is { } solved) tops.Add(solved.BaseZ + solved.Thickness);
                _roofs.Add((JsonNode)new JsonObject
                {
                    ["storey"] = top.Name, ["id"] = id, ["shape"] = roof.Str("shape"), ["pitch"] = roof.NumOrNull("pitch"), ["overhang"] = roof.NumOrNull("overhang"),
                    ["corners"] = loop.Points.Count,
                });
            }
            if (shape == "flat" && Json.Number(o["parapet"]) is { } parapet && parapet > 0 && tops.Count > 0) Parapet(top.Name, tops.Max() + parapet);
        }

        /// <summary>The top storey's shell walls raised to <paramref name="level"/> (absolute): the parapet round a flat roof.</summary>
        void Parapet(string label, double level)
        {
            foreach (var (run, id) in _built.GetValueOrDefault(label) ?? [])
            {
                // Over a double height's glass: a wall of its own from the storey's top up (the glass stops under the roof).
                if (run.Role == SegmentRoles.Glazed && ctx.Model.Get(_storeys[label]) is { } storey && ctx.Model.Get(id) is { } glass)
                {
                    var (g1, g2) = (V(run.A), V(run.B));
                    var top = storey.Num("height", 3);
                    var up = level - storey.Num("elevation") - top;
                    if (up <= 0.01) continue;
                    var key = run.Key + "|parapet";
                    Wanted.Add(key);
                    Make(key, IfcClass.Wall, () => Cmd("architecture.addWall", new JsonObject
                    {
                        ["storeyId"] = storey.Id, ["typeId"] = _shellType, ["x1"] = g1.X, ["y1"] = g1.Y, ["x2"] = g2.X, ["y2"] = g2.Y,
                        ["height"] = Math.Round(up, 4), ["baseOffset"] = top,
                    }));
                    Count("walls");
                    continue;
                }
                if (run.Role != SegmentRoles.Shell || ctx.Model.Get(id) is not { } wall) continue;
                var height = level - WallTop.Base(ctx.Model, wall);
                if (height > wall.Num("height") + 1e-6) Cmd("architecture.updateWall", new JsonObject { ["id"] = id, ["height"] = Math.Round(height, 4) });
            }
        }
    }
}
