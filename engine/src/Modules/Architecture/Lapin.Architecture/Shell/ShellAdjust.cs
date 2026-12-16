using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// Adjust on a shell (docs/plan-shell-volume.md §2.4, §3; stage 3): the space layout's Adjust (decision 3588) run on the text the
/// shell makes, its lines moved back onto the knives. Only free knives move where Adjust puts them; a knife on an axis stays on
/// its axis, a knife at an offset from an axis moves only by its offset, a knife at a notebook's value and the footprint's sides
/// stay (the body is the source). A knife on several storeys takes the move of the lowest storey it moved on.
/// </summary>
public static class ShellAdjust
{
    /// <summary>The proposal, not applied: <c>{ok, spec, adjust, knives: [{id, from, to, kind, offset?, at?}], message?}</c>.</summary>
    public static JsonObject Run(IModelView m, IServices? services, Entity? shell, JsonObject spec, JsonObject? options, double north)
    {
        var read = ShellModel.Read(m, services, shell, spec);
        ShellLayout.Result text;
        try { text = ShellLayout.Text(read); }
        catch (CommandException ex) { return new JsonObject { ["ok"] = false, ["message"] = ex.Message }; }
        var o = AdjustOptions.From(options, spec["rules"] as JsonObject, m);
        o.North = north;
        foreach (var (st, d, at) in text.Fixed) o.FixedLines.Add((st, d, Mm.Of(at)));
        var r = LayoutAdjust.Run(text.Text, SpaceLayouts.Inputs(text.Inputs), o);
        var next = (JsonObject)spec.DeepClone();
        var moves = new JsonArray();
        if (r.Ok)
            foreach (var k in (next["knives"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var id = (string?)k["id"];
                for (var i = 0; i < read.Storeys.Count; i++)
                {
                    if (read.Storeys[i].Knives.FirstOrDefault(x => x.Id == id) is not { } knife || knife.Kind is "axis" or "value") continue;
                    var label = ShellLayout.Label(i);
                    var mv = r.Moved.FirstOrDefault(x => x.Storey == label && x.Dir == knife.Dir && Math.Abs(x.From - knife.At) < 1e-4);
                    if (mv == null) continue;
                    var move = new JsonObject { ["id"] = id, ["kind"] = knife.Kind, ["from"] = Math.Round(knife.At, 6), ["to"] = Math.Round(mv.To, 6) };
                    if (knife.Kind == "offset")
                    {
                        var off = Math.Round(knife.Offset + (mv.To - knife.At), 4);
                        if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
                        move["offset"] = off;
                    }
                    else { k["at"] = Math.Round(mv.To, 4); move["at"] = Math.Round(mv.To, 4); }
                    moves.Add((JsonNode)move);
                    break;
                }
            }
        var json = r.ToJson();
        json.Remove("text");
        return new JsonObject
        {
            ["ok"] = r.Ok, ["spec"] = next, ["adjust"] = json, ["knives"] = moves,
            ["message"] = r.Ok && moves.Count == 0 ? "Adjust moves free knives and knives at an offset only; none of them needed to move." : null,
        };
    }
}
