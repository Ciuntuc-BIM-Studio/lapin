using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>
/// Two-way edits (docs/plan-shell-volume.md §2.6a, decision 3751): a wall the shell built on a knife, moved by hand in model mode
/// (only moved: across its line, nothing else changed), goes back into the abstract model instead of the conflict question:
/// <list type="bullet">
/// <item>a free knife's wall moves the knife (<c>at</c>, on the 10 cm module); a diagonal knife's wall moves both its points;</item>
/// <item>a knife at an offset from an axis changes its offset;</item>
/// <item>a knife on an axis (a grid axis, or a knife bound to one with no offset) asks: move the axis, or keep the wall as it is;</item>
/// <item>a knife at a notebook's value, a wall on the footprint, or anything else changed by hand: the conflict question, as before.</item>
/// </list>
/// Walls only stretched along their own line beside a wall that follows (their joined ends moved with it) are built again with it.
/// What each wall was built for is recorded by each build (<c>built.walls</c>: its storey, its knife, its ends).
/// </summary>
public static class ShellFollow
{
    /// <summary>A wall moved by hand onto a new line: what it was built for and how far it moved across it.</summary>
    public sealed record Move(string Wall, string Storey, string Knife, string Kind, double By, string? Axis, char Dir);

    /// <summary>What a build records of its walls: <c>{wallId: {storey, knife?, a, b}}</c>.</summary>
    public static JsonObject Record(IModelView m, ShellRead read, List<Entity> made)
    {
        var o = new JsonObject();
        for (var i = 0; i < read.Storeys.Count; i++)
        {
            var s = read.Storeys[i];
            var here = made.Where(e => e.Class == IfcClass.Wall && Spatial.StoreyOf(m, e.Id)?.Id == s.Storey.Id).ToList();
            foreach (var w in here)
            {
                var (a, b) = (Walls.Start(w), Walls.End(w));
                var knife = s.Knives.FirstOrDefault(k => On(k, a) && On(k, b));
                var rec = new JsonObject { ["storey"] = s.Storey.Id, ["a"] = new JsonArray(Math.Round(a.X, 6), Math.Round(a.Y, 6)), ["b"] = new JsonArray(Math.Round(b.X, 6), Math.Round(b.Y, 6)) };
                if (knife != null) rec["knife"] = knife.Id;
                o[w.Id] = rec;
            }
        }
        return o;
    }

    static bool On(ShellKnife k, Vec2 p)
    {
        var l = ShellPolygons.Lines([k])[0];
        return Math.Abs(Vec2.Cross(l.D, p - l.P)) < 1e-3;
    }

    /// <summary>
    /// The walls the last build made that were only moved since (their ends, nothing else): each with the knife it was built on and
    /// how far across it it moved; <paramref name="stretched"/>: the walls only lengthened or shortened on their own line.
    /// </summary>
    public static List<Move> Moves(IModelView m, Entity shell, ShellRead read, out List<string> stretched)
    {
        stretched = [];
        var o = new List<Move>();
        if (shell.Attrs["built"]?["walls"] is not JsonObject walls || shell.Attrs["built"]?["hashes"] is not JsonObject hashes) return o;
        var kept = (shell.Attrs["built"]?["kept"] as JsonArray ?? []).Select(x => (string?)x).ToHashSet();
        foreach (var (id, node) in walls)
        {
            if (kept.Contains(id) || node is not JsonObject rec || m.Get(id) is not { Class: IfcClass.Wall } w || (string?)hashes[id] is not { } was) continue;
            var now = ScriptOutputs.Hash(w);
            if (now == was) continue;
            // Only moved: with its ends put back, it is what was built.
            var attrs = w.CloneAttrs();
            attrs["start"] = rec["a"]!.DeepClone();
            attrs["end"] = rec["b"]!.DeepClone();
            if (ScriptOutputs.Hash(w.With(attrs: attrs)) != was) continue;
            var (a0, b0) = (Args.PointOf(rec["a"]), Args.PointOf(rec["b"]));
            var (a1, b1) = (Walls.Start(w), Walls.End(w));
            var d = (b0 - a0).Normalized();
            if (Math.Abs(Vec2.Cross(d, (b1 - a1).Normalized())) > 1e-6) continue; // turned: not a move across its line
            var by = Vec2.Cross(d, a1 - a0); // across: to the left of a0 → b0
            if (Math.Abs(by) < 1e-4) { stretched.Add(id); continue; }
            if ((string?)rec["knife"] is not { } kid) continue;
            var storey = (string?)rec["storey"] ?? "";
            var k = read.Storeys.FirstOrDefault(s => s.Storey.Id == storey)?.Knives.FirstOrDefault(x => x.Id == kid);
            if (k == null) continue;
            // Across the knife: positive along +x for a knife across x, +y across y, the left of a → b for a diagonal.
            var n = k.Dir switch { 'x' => new Vec2(1, 0), 'y' => new Vec2(0, 1), _ => new Vec2(-(k.B - k.A).Normalized().Y, (k.B - k.A).Normalized().X) };
            var shift = Vec2.Dot(a1 - a0, n);
            var kind = k.Auto ? "axis" : k.Dir == 'd' ? "diagonal" : k.Kind;
            o.Add(new Move(id, storey, kid, kind, Math.Round(shift, 6), k.Auto ? k.Axis : kind == "axis" ? k.Axis : null, k.Dir));
        }
        return o;
    }

    /// <summary>The moves a spec takes in (free, offset and diagonal knives); a knife two walls moved differently is left to the question.</summary>
    public static (JsonObject Spec, List<Move> Taken) Take(JsonObject spec, IEnumerable<Move> moves)
    {
        var next = (JsonObject)spec.DeepClone();
        var taken = new List<Move>();
        foreach (var g in moves.Where(x => x.Kind is "free" or "offset" or "diagonal").GroupBy(x => x.Knife))
        {
            if (g.Select(x => Math.Round(x.By, 3)).Distinct().Count() > 1) continue;
            var k = (next["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == g.Key);
            if (k == null) continue;
            var by = g.First().By;
            switch (g.First().Kind)
            {
                case "free":
                    k["at"] = Math.Round(Math.Round(((Json.Number(k["at"]) ?? 0) + by) / ShellKnives.Module) * ShellKnives.Module, 4);
                    break;
                case "offset":
                    var off = Math.Round((Json.Number(k["offset"]) ?? 0) + by, 4);
                    if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
                    break;
                default:
                {
                    var (a, b) = (Args.PointOf(k["a"]), Args.PointOf(k["b"]));
                    var d = (b - a).Normalized();
                    var shift = new Vec2(-d.Y, d.X) * by;
                    JsonArray P(Vec2 p) => new(Math.Round(Math.Round(p.X / ShellKnives.Module) * ShellKnives.Module, 4), Math.Round(Math.Round(p.Y / ShellKnives.Module) * ShellKnives.Module, 4));
                    k["a"] = P(a + shift);
                    k["b"] = P(b + shift);
                    break;
                }
            }
            taken.AddRange(g);
        }
        return (next, taken);
    }

    public static JsonObject ToJson(Move x) => new()
    {
        ["wall"] = x.Wall, ["storeyId"] = x.Storey, ["knife"] = x.Knife, ["kind"] = x.Kind, ["by"] = x.By, ["axis"] = x.Axis,
    };

    /// <summary>A grid axis moved across by <paramref name="by"/> (m): the drafting module's own command, so what follows the axis follows it.</summary>
    public static void MoveAxis(ICommandContext ctx, string tag, char dir, double by)
    {
        var catalog = ctx.Services as ModuleCatalog ?? throw new CommandException("Axes are moved in a session.");
        foreach (var g in ctx.Model.OfClass(IfcClass.Grid))
            foreach (var a in (g.Attrs["axes"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if ((string?)a["tag"] != tag) continue;
                var (p, q) = (Args.PointOf(a["a"]), Args.PointOf(a["b"]));
                var vertical = Math.Abs(p.X - q.X) < 1e-6;
                if ((dir == 'x') != vertical) continue;
                var (dx, dy) = dir == 'x' ? (by, 0.0) : (0.0, by);
                (catalog.Command("drafting.updateAxis") ?? throw new CommandException("This edition has no grid axes to move."))
                    .Handler(ctx, new JsonObject { ["gridId"] = g.Id, ["tag"] = tag, ["x1"] = p.X + dx, ["y1"] = p.Y + dy, ["x2"] = q.X + dx, ["y2"] = q.Y + dy });
                return;
            }
        throw new CommandException($"There is no grid axis {tag} to move.");
    }
}
