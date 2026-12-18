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
                    if (read.Storeys[i].Knives.FirstOrDefault(x => x.Id == id) is not { } knife || knife.Kind is "axis" or "value" or "ref" || knife.Locked) continue;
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
        // The cut storeys (stage 6, decision 3754): their free and offset knives moved on the module toward the targets.
        var anyCut = read.Storeys.Any(x => x.Grid == null);
        if (anyCut) Cut(read, next, moves, o);
        var ok = r.Ok || (anyCut && !read.Storeys.Any(x => x.Grid != null));
        var json = r.ToJson();
        json.Remove("text");
        return new JsonObject
        {
            ["ok"] = ok, ["spec"] = next, ["adjust"] = json, ["knives"] = moves,
            ["message"] = ok && moves.Count == 0 ? "Adjust moves free knives and knives at an offset only; none of them needed to move." : null,
        };
    }

    /// <summary>
    /// Adjust on the cut storeys (a leaning side, a diagonal knife: decision 3754): each free or offset knife across x or y moved on
    /// the 10 cm module, as far as the options' <c>maxMove</c>, to bring the spaces' areas on that storey (on the knives' lines, as the
    /// cells count them) nearest their targets; the cells it bounds keep their ids (no knife crosses another or a corner), a locked
    /// space keeps its area, a diagonal knife stays through its points on the module, and a knife already moved on a storey below
    /// keeps that move.
    /// </summary>
    static void Cut(ShellRead read, JsonObject next, JsonArray moves, AdjustOptions o)
    {
        var programme = ShellRooms.Programme(read.Spec);
        var targets = programme.Where(p => p.Target is > 0).ToDictionary(p => p.Id, p => o.Spaces.TryGetValue(p.Id, out var rule) && rule.Target is > 0 ? rule.Target.Value : p.Target!.Value, StringComparer.Ordinal);
        foreach (var (id, rule) in o.Spaces) if (rule.Target is > 0 && !targets.ContainsKey(id)) targets[id] = rule.Target.Value;
        var locked = programme.Where(p => p.Locked || o.Locked.Contains(p.Id)).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        var moved = moves.Select(x => (string?)x?["id"]).OfType<string>().ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            if (s.Grid != null) continue;
            var assign = read.Spec["assign"]?[s.Storey.Id] as JsonObject;
            var knives = s.Knives;
            var ids = s.Cells.Select(c => c.Id).Order(StringComparer.Ordinal).ToList();
            var start = Areas(s.Cells);
            if (!start.Keys.Any(targets.ContainsKey)) continue;
            Dictionary<string, double> Areas(List<ShellCell> cells) =>
                cells.Where(c => c.Space != null).GroupBy(c => c.Space!).ToDictionary(g => g.Key, g => g.Sum(c => c.Area), StringComparer.Ordinal);
            double? Score(JsonObject spec)
            {
                var ks = ShellKnives.On(spec, s.Storey.Id, s.Rings, read.AxesX, read.AxesY, [], s.Storey.Name);
                var cells = ShellPolygons.Cells(s.Rings, ks, assign, read.AxesX, read.AxesY);
                if (!cells.Select(c => c.Id).Order(StringComparer.Ordinal).SequenceEqual(ids) || cells.Any(c => c.Area < 1.0)) return null;
                var a = Areas(cells);
                if (locked.Any(l => Math.Abs(a.GetValueOrDefault(l) - start.GetValueOrDefault(l)) > 1e-6)) return null;
                return targets.Where(t => a.ContainsKey(t.Key)).Sum(t => Math.Pow((a[t.Key] - t.Value) / t.Value, 2));
            }
            var movable = knives.Where(k => !k.Auto && k.Dir != 'd' && k.Kind is "free" or "offset" && !k.Locked && !moved.Contains(k.Id)).ToList();
            if (movable.Count == 0) continue;
            // A knife put at a position: a free one's at, an offset one's offset.
            static void Put(JsonObject spec, ShellKnife k, double at)
            {
                var o = (spec["knives"] as JsonArray ?? []).OfType<JsonObject>().First(x => (string?)x["id"] == k.Id);
                if (k.Kind == "offset")
                {
                    var off = Math.Round(k.Offset + (at - k.At), 4);
                    if (Math.Abs(off) < 1e-9) o.Remove("offset"); else o["offset"] = off;
                }
                else o["at"] = Math.Round(at, 4);
            }
            var cur = (JsonObject)next.DeepClone();
            var best = Score(cur) ?? double.MaxValue;
            var pos = movable.ToDictionary(k => k.Id, k => k.At, StringComparer.Ordinal);
            for (var pass = 0; pass < 6; pass++)
            {
                var better = false;
                foreach (var k in movable)
                {
                    var (bestAt, bestScore) = (pos[k.Id], best);
                    // Coarse steps of a metre, then the module round the best; never further than maxMove from where it was.
                    foreach (var step in new[] { 1.0, 0.1 })
                    {
                        var centre = bestAt;
                        for (var m = -10; m <= 10; m++)
                        {
                            if (m == 0) continue;
                            var at = Math.Round(Math.Round((centre + m * step) / ShellKnives.Module) * ShellKnives.Module, 6);
                            if (Math.Abs(at - k.At) > o.MaxMove + 1e-9) continue;
                            var trial = (JsonObject)cur.DeepClone();
                            Put(trial, k, at);
                            if (Score(trial) is { } v && v < bestScore - 1e-12) (bestAt, bestScore) = (at, v);
                        }
                    }
                    if (bestScore < best - 1e-12)
                    {
                        Put(cur, k, bestAt);
                        pos[k.Id] = bestAt;
                        best = bestScore;
                        better = true;
                    }
                }
                if (!better) break;
            }
            foreach (var k in movable)
            {
                if (Math.Abs(pos[k.Id] - k.At) < 1e-9) continue;
                Put(next, k, pos[k.Id]);
                var move = new JsonObject { ["id"] = k.Id, ["kind"] = k.Kind, ["from"] = Math.Round(k.At, 6), ["to"] = Math.Round(pos[k.Id], 6), ["storey"] = s.Storey.Id };
                var spec = (next["knives"] as JsonArray ?? []).OfType<JsonObject>().First(x => (string?)x["id"] == k.Id);
                if (k.Kind == "offset") move["offset"] = Json.Number(spec["offset"]) ?? 0; else move["at"] = Json.Number(spec["at"]);
                moves.Add((JsonNode)move);
                moved.Add(k.Id);
            }
        }
    }
}
