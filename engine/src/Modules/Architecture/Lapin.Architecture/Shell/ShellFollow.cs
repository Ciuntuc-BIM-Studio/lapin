using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>
/// Two-way edits (docs/plan-shell-volume.md §2.6a, decision 3756): a wall the shell built on a knife, moved by hand in model mode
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
    /// <remarks>
    /// <c>Kind</c> <c>side</c> (decision 3763): a wall on the footprint's side, moved across it; <c>Knife</c> is then the side's id
    /// when it was built, <c>Axis</c> its facing (N, S, E, W), <c>A</c>, <c>B</c> the wall's ends as built (where the side is found again).
    /// </remarks>
    public sealed record Move(string Wall, string Storey, string Knife, string Kind, double By, string? Axis, char Dir)
    {
        public Vec2 A { get; init; }
        public Vec2 B { get; init; }
    }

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
                else if (SideOf(s.Rings, a, b) is { } side) { rec["side"] = side.Id; rec["facing"] = side.Facing; }
                o[w.Id] = rec;
            }
        }
        return o;
    }

    /// <summary>
    /// The footprint's side a wall was built on (decision 3763): an orthogonal side parallel to it, within its thickness (0.6 m) and
    /// along it; null when none (a leaning side, or no side there).
    /// </summary>
    static (string Id, string Facing)? SideOf(List<FootRing> rings, Vec2 a, Vec2 b)
    {
        var d = (b - a).Normalized();
        (string, string)? best = null;
        var bestD = 0.6;
        for (var r = 0; r < rings.Count; r++)
            for (var k = 0; k < rings[r].Points.Count; k++)
            {
                var (p, q) = (rings[r].Points[k], rings[r].Points[(k + 1) % rings[r].Points.Count]);
                if (ShellFootprints.Facing(ShellFootprints.Outward(p, q)) is not { } facing) continue;
                var e = (q - p).Normalized();
                if (Math.Abs(Vec2.Cross(d, e)) > 1e-6) continue;
                var dist = Math.Abs(Vec2.Cross(e, a - p));
                var (t0, t1) = (Vec2.Dot(a - p, e), Vec2.Dot(b - p, e));
                var len = (q - p).Length;
                if (Math.Max(t0, t1) < 0.05 || Math.Min(t0, t1) > len - 0.05) continue;
                if (dist < bestD) { bestD = dist; best = (ShellModel.SegmentId(r, k), facing); }
            }
        return best;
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
            var storey = (string?)rec["storey"] ?? "";
            // A wall on the footprint's side (decision 3763): the side pushed by as far, along its outward normal.
            if ((string?)rec["side"] is { } side && (string?)rec["facing"] is { } facing)
            {
                var nf = facing switch { "N" => new Vec2(0, 1), "S" => new Vec2(0, -1), "E" => new Vec2(1, 0), _ => new Vec2(-1, 0) };
                o.Add(new Move(id, storey, side, "side", Math.Round(Vec2.Dot(a1 - a0, nf), 6), facing, 's') { A = a0, B = b0 });
                continue;
            }
            if ((string?)rec["knife"] is not { } kid) continue;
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

    /// <summary>
    /// The moves a spec takes in (free, offset and diagonal knives); a knife two walls moved differently is left to the question.
    /// A knife the draft has already changed from <paramref name="stored"/> (the shell as written: edit mode took the moves in, or
    /// the user moved it there) is left as the draft has it, its moves counted as taken, so taking them in twice moves nothing twice.
    /// <paramref name="exact"/> (decision 3763): a free or diagonal knife goes exactly where its walls were put (to the millimetre,
    /// marked exact) instead of onto the 10 cm module; a knife already exact always does.
    /// </summary>
    public static (JsonObject Spec, List<Move> Taken) Take(JsonObject spec, IEnumerable<Move> moves, JsonObject? stored = null, bool exact = false)
    {
        var next = (JsonObject)spec.DeepClone();
        var taken = new List<Move>();
        foreach (var g in moves.Where(x => x.Kind is "free" or "offset" or "diagonal").GroupBy(x => x.Knife))
        {
            if (g.Select(x => Math.Round(x.By, 3)).Distinct().Count() > 1) continue;
            var k = (next["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == g.Key);
            if (k == null) continue;
            var was = (stored?["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == g.Key);
            if (stored != null && was != null && !JsonNode.DeepEquals(was, k)) { taken.AddRange(g); continue; }
            var by = g.First().By;
            var ex = exact || k["exact"] is JsonValue kv && kv.TryGetValue<bool>(out var kb) && kb;
            if (ex && g.First().Kind is "free" or "diagonal") k["exact"] = true;
            switch (g.First().Kind)
            {
                case "free":
                    k["at"] = ShellKnives.Snap((Json.Number(k["at"]) ?? 0) + by, ex);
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
                    JsonArray P(Vec2 p) => new(ShellKnives.Snap(p.X, ex), ShellKnives.Snap(p.Y, ex));
                    k["a"] = P(a + shift);
                    k["b"] = P(b + shift);
                    break;
                }
            }
            taken.AddRange(g);
        }
        return (next, taken);
    }

    /// <summary>
    /// Whether taking a move in would put a free or diagonal knife off the 10 cm module (the walls moved by a distance that is not a
    /// whole number of modules), so the user may choose to keep it exact (decision 3763).
    /// </summary>
    public static bool OffModule(JsonObject spec, IEnumerable<Move> moves)
    {
        static bool Off(double v) => Math.Abs(v - Math.Round(v / ShellKnives.Module) * ShellKnives.Module) > 5e-4;
        foreach (var x in moves.Where(x => x.Kind is "free" or "diagonal"))
        {
            var k = (spec["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(y => (string?)y["id"] == x.Knife);
            if (k == null || k["exact"] is JsonValue ev && ev.TryGetValue<bool>(out var e) && e) continue;
            if (x.Kind == "free" ? Off((Json.Number(k["at"]) ?? 0) + x.By) : Off(x.By)) return true;
        }
        return false;
    }

    /// <summary>
    /// The footprint's sides moved by hand taken in (decision 3763): the walls of one side moved alike push the side (a <c>push</c>
    /// edit on that storey), the whole side when they were the whole of it, else the part between their ends (a step); a side
    /// whose walls moved differently, a leaning side, or a push the footprint refuses is left to the question.
    /// </summary>
    public static (JsonObject Spec, List<Move> Taken) TakeSides(IModelView m, IServices? services, Entity shell, JsonObject spec, IEnumerable<Move> moves)
    {
        var next = spec;
        var taken = new List<Move>();
        var stored = ShellModel.SpecOf(shell);
        foreach (var g in moves.Where(x => x.Kind == "side").GroupBy(x => (x.Storey, x.Knife)))
        {
            if (g.Select(x => Math.Round(x.By, 3)).Distinct().Count() > 1) continue;
            var first = g.First();
            // Already in the draft (edit mode took it in): a push that way, as far, the shell as written does not have.
            bool Has(JsonObject sp) => (sp["storeys"]?[first.Storey]?["edits"] as JsonArray ?? []).OfType<JsonObject>()
                .Any(e => (string?)e["kind"] == "push" && (string?)e["dir"] == first.Axis && Math.Abs((Json.Number(e["by"]) ?? 0) - first.By) < 1e-4);
            if (Has(next) && !Has(stored)) { taken.AddRange(g); continue; }
            try
            {
                var read = ShellModel.Read(m, services, shell, next);
                var s = read.Storeys.FirstOrDefault(x => x.Storey.Id == first.Storey);
                if (s == null) continue;
                var mid = (first.A + first.B) * 0.5;
                if (ShellModel.Find(s.Rings, first.Knife, first.Axis, mid) is not { } side) continue;
                var ring = s.Rings[side.Ring].Points;
                var (p, q) = (ring[side.Side], ring[(side.Side + 1) % ring.Count]);
                var alongX = first.Axis is "N" or "S";
                double Along(Vec2 v) => alongX ? v.X : v.Y;
                var (s0, s1) = (Math.Min(Along(p), Along(q)), Math.Max(Along(p), Along(q)));
                // The whole side when the walls moved ran from end to end, else the part they ran along (a curtain wall or an
                // opening's piece beside them stays).
                var lo = g.Min(x => Math.Min(Along(x.A), Along(x.B)));
                var hi = g.Max(x => Math.Max(Along(x.A), Along(x.B)));
                var op = new JsonObject { ["op"] = "push", ["storeyId"] = first.Storey, ["segment"] = ShellModel.SegmentId(side.Ring, side.Side), ["by"] = first.By };
                var whole = lo <= s0 + 0.35 && hi >= s1 - 0.35;
                if (!whole) { op["from"] = Math.Round(Math.Max(lo, s0), 4); op["to"] = Math.Round(Math.Min(hi, s1), 4); }
                next = ShellModel.Apply(next, op, read, m);
                taken.AddRange(g);
            }
            catch (CommandException) { }
        }
        return (next, taken);
    }

    public static JsonObject ToJson(Move x) => new()
    {
        ["wall"] = x.Wall, ["storeyId"] = x.Storey, ["knife"] = x.Kind == "side" ? null : x.Knife, ["kind"] = x.Kind, ["by"] = x.By,
        ["axis"] = x.Kind == "side" ? null : x.Axis, ["side"] = x.Kind == "side" ? x.Knife : null, ["facing"] = x.Kind == "side" ? x.Axis : null,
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
