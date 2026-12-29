using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ideation;

/// <summary>
/// A board's levels (decisions 4410–4419): one board sketches several storeys of the project, each a level of it. The board
/// keeps them as <c>levels: [{storeyId, sameAs?}]</c>; a board without it has one level, its storey (<c>storeyId</c>, else the
/// project's lowest), so a board saved before reads as it was. A room or a note names its level by <c>storeyId</c>; one without
/// it is on the board's own storey (the first level). A level <b>same as</b> another (a typical floor) has no rooms of its own:
/// it shows and builds the other's, so editing either edits the one layout; <b>Make independent</b> copies them onto it.
/// </summary>
public static class IdeationLevels
{
    public sealed record Level(Entity Storey, string? SameAs)
    {
        public string Id => Storey.Id;
    }

    /// <summary>The board's own storey: where its rooms without a level are.</summary>
    public static string Primary(IModelView m, Entity board) => IdeationShell.BoardStorey(m, board).Id;

    /// <summary>The board's levels, lowest first; a storey gone from the project is left out.</summary>
    public static List<Level> Of(IModelView m, Entity board)
    {
        var primary = Primary(m, board);
        var o = new List<Level>();
        if (board.Attrs["levels"] is JsonArray arr)
            foreach (var x in arr.OfType<JsonObject>())
                if ((string?)x["storeyId"] is { } sid && m.Get(sid) is { Class: IfcClass.BuildingStorey } st && o.All(l => l.Id != sid))
                    o.Add(new(st, (string?)x["sameAs"] is { Length: > 0 } same && same != sid ? same : null));
        if (o.All(l => l.Id != primary)) o.Add(new(m.Get(primary)!, null));
        // A link to a level not on the board any more is dropped.
        o = [.. o.Select(l => l.SameAs != null && o.All(x => x.Id != l.SameAs) ? l with { SameAs = null } : l)];
        return [.. o.OrderBy(l => l.Storey.Num("elevation")).ThenBy(l => l.Storey.Name, StringComparer.Ordinal)];
    }

    /// <summary>The level an item is on.</summary>
    public static string LevelOf(Entity item, string primary) => item.Str("storeyId") ?? primary;

    /// <summary>The level whose rooms a level shows: its own, or those of the level it is the same as (followed to the end).</summary>
    public static string Source(IReadOnlyList<Level> levels, string storeyId)
    {
        var seen = new HashSet<string>();
        var at = storeyId;
        while (seen.Add(at) && levels.FirstOrDefault(l => l.Id == at)?.SameAs is { } next) at = next;
        return at;
    }

    /// <summary>The rooms kept on a level (its own, not those it shows by a link).</summary>
    public static IEnumerable<Entity> OwnCells(IModelView m, Entity board, string storeyId)
    {
        var primary = Primary(m, board);
        return Ideations.Items(m, board.Id, Ideations.CellClass).Where(c => LevelOf(c, primary) == storeyId);
    }

    /// <summary>The rooms a level shows and builds.</summary>
    public static IEnumerable<Entity> CellsOn(IModelView m, Entity board, IReadOnlyList<Level> levels, string storeyId) =>
        OwnCells(m, board, Source(levels, storeyId));

    public static Level Find(IReadOnlyList<Level> levels, string? storeyId) =>
        levels.FirstOrDefault(l => l.Id == storeyId) ?? throw new CommandException("That storey is not a level of the board.");

    /// <summary>The levels as kept, the board's own storey made explicit, so it stays put when levels are added.</summary>
    public static void Write(JsonObject attrs, IEnumerable<Level> levels, string primary)
    {
        attrs["storeyId"] = primary;
        attrs["levels"] = new JsonArray([.. levels.Select(l =>
        {
            var o = new JsonObject { ["storeyId"] = l.Id };
            if (l.SameAs != null) o["sameAs"] = l.SameAs;
            return (JsonNode)o;
        })]);
    }

    /// <summary>
    /// The rooms of level <paramref name="from"/> copied onto level <paramref name="to"/> (new keys, the same shapes, names and
    /// functions), with the connectors between them; the new rooms' ids.
    /// </summary>
    public static List<string> CopyRooms(ICommandContext ctx, Entity board, string from, string to)
    {
        var map = new Dictionary<string, string>();
        foreach (var c in OwnCells(ctx.Model, board, from).ToList())
        {
            var attrs = c.CloneAttrs();
            attrs["storeyId"] = to;
            attrs["key"] = Ideations.NextKey(ctx.Model, board.Id);
            var e = new Entity(ctx.NewId(), Ideations.CellClass, c.Name, attrs);
            ctx.Add(e);
            map[c.Id] = e.Id;
        }
        foreach (var l in Ideations.Items(ctx.Model, board.Id, Ideations.LinkClass).ToList())
            if (map.TryGetValue(l.Str("fromId") ?? "", out var f) && map.TryGetValue(l.Str("toId") ?? "", out var t))
            {
                var attrs = l.CloneAttrs();
                attrs["fromId"] = f;
                attrs["toId"] = t;
                ctx.Add(new Entity(ctx.NewId(), Ideations.LinkClass, l.Name, attrs));
            }
        return [.. map.Values];
    }

    /// <summary>The levels as the interface draws them: storey, name, elevation, height, link, rooms and area (a linked level's are its source's).</summary>
    public static JsonArray ToJson(IModelView m, Entity board, IReadOnlyList<Level> levels, IReadOnlyDictionary<string, CellComplex> complexes)
    {
        var primary = Primary(m, board);
        return new JsonArray([.. levels.Select(l =>
        {
            var c = complexes.GetValueOrDefault(Source(levels, l.Id));
            return (JsonNode)new JsonObject
            {
                ["storeyId"] = l.Id, ["name"] = l.Storey.Name, ["elevation"] = Math.Round(l.Storey.Num("elevation"), 4), ["height"] = Math.Round(l.Storey.Num("height", 3), 4),
                ["sameAs"] = l.SameAs, ["primary"] = l.Id == primary,
                ["cells"] = c?.Cells.Count ?? 0, ["area"] = Math.Round(c?.TotalArea ?? 0, 3),
            };
        })]);
    }

    /// <summary>Each level's cell complex, the linked ones by their source's (worked out once).</summary>
    public static Dictionary<string, CellComplex> Complexes(IModelView m, Entity board, IReadOnlyList<Level> levels)
    {
        var o = new Dictionary<string, CellComplex>();
        foreach (var l in levels)
        {
            var src = Source(levels, l.Id);
            if (!o.ContainsKey(src)) o[src] = CellComplex.Of(OwnCells(m, board, src));
        }
        return o;
    }

    /// <summary>
    /// The board's cell complexes as one answer (what <c>ideation.read</c> and <c>analyze</c> give): counts and areas summed over
    /// the levels (a linked level counting its source's again), the pieces, touching and overlaps of each level with its
    /// <c>storeyId</c>; overlaps between levels are none, each level being read alone.
    /// </summary>
    public static JsonObject ComplexJson(IReadOnlyList<Level> levels, IReadOnlyDictionary<string, CellComplex> complexes)
    {
        var o = new JsonObject { ["cellCount"] = 0, ["totalArea"] = 0.0, ["outline"] = new JsonArray(), ["partitions"] = new JsonArray(), ["adjacencies"] = new JsonArray(), ["overlaps"] = new JsonArray(), ["rooms"] = new JsonArray() };
        var (count, total) = (0, 0.0);
        foreach (var l in levels)
        {
            var src = Source(levels, l.Id);
            if (!complexes.TryGetValue(src, out var c)) continue;
            count += c.Cells.Count;
            total += c.TotalArea;
            if (src != l.Id) continue;
            var j = c.ToJson();
            foreach (var k in new[] { "outline", "partitions", "adjacencies", "overlaps", "rooms" })
                foreach (var x in j[k]!.AsArray())
                {
                    var y = x!.DeepClone().AsObject();
                    y["storeyId"] = l.Id;
                    o[k]!.AsArray().Add((JsonNode)y);
                }
        }
        o["cellCount"] = count;
        o["totalArea"] = Math.Round(total, 3);
        return o;
    }
}
