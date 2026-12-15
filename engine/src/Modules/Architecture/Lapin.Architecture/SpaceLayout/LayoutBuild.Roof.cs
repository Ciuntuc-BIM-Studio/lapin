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
/// (m), gableOverhang, type (a roof type by name or id), style (a roof style's id)}</c>; none without it.
/// </summary>
public static partial class LayoutBuild
{
    sealed partial class Builder
    {
        readonly JsonArray _roofs = [];

        static readonly Dictionary<string, string> RoofShapes = new(StringComparer.OrdinalIgnoreCase)
        {
            ["hipped"] = "hip", ["hip"] = "hip", ["gable"] = "gable", ["gabled"] = "gable", ["shed"] = "shed", ["mono"] = "shed", ["flat"] = "flat",
            ["mansard"] = "mansard", ["barrel"] = "barrel",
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
                _roofs.Add((JsonNode)new JsonObject
                {
                    ["storey"] = top.Name, ["id"] = id, ["shape"] = roof.Str("shape"), ["pitch"] = roof.NumOrNull("pitch"), ["overhang"] = roof.NumOrNull("overhang"),
                    ["corners"] = loop.Points.Count,
                });
            }
        }
    }
}
