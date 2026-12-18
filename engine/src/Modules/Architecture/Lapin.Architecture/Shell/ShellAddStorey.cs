using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// *Add storey above* (docs/plan-shell-simple.md §5e, decision 3885): a new storey on top of the shell's highest, a copy of it.
/// The project gets an <c>IfcBuildingStorey</c> at that storey's top, as high as it (made by <c>storey.create</c>, named after the storey below by <see cref="StoreyNames"/>, else as the
/// project browser names one), and the shell's spec carries the storey's plan up:
/// <list type="bullet">
/// <item>the footprint: nothing is written, the new storey is "as below" (linked: its sides follow the storey under it);</item>
/// <item>the lines: each knife of that storey only (not one on every storey, which is there already) copied as a knife of the new
/// storey, with the same reference (an axis and its offset, a notebook value, a place, a padlock's <c>ref</c>), the references
/// and T ends between copied knives pointing at the copies, so a line moved later on one storey moves there only;</item>
/// <item>the rooms: each room of the storey copied as a room of its own (the same kind, function, name, target and widths; its id
/// the original's with <c>_n</c>, n the new storey's place from the shell's lowest), given the new storey's cells over its
/// own; a stair keeps its id, so the build puts a stair between the two storeys;</item>
/// <item>the boundaries' roles of that storey (a whole boundary between two rooms, with the copies' ids; a piece of a line), copied.</item>
/// </list>
/// Not copied: double heights (the storey's voids open it to the one below; on the copy they would open over a room), and the
/// needs (they name rooms, not storeys). Nothing changes for a shell that does not use it: the copy is written only here.
/// </summary>
public static class ShellAddStorey
{
    /// <summary>
    /// The spec with storey <paramref name="fromId"/>'s plan carried onto <paramref name="toId"/> (a storey of the model, above it).
    /// Pure: the model is only read.
    /// </summary>
    public static JsonObject Carry(JsonObject spec, IModelView m, IServices? services, string fromId, string toId)
    {
        var o = (JsonObject)spec.DeepClone();
        var before = ShellModel.Read(m, services, null, spec);
        var from = before.Storeys.FirstOrDefault(s => s.Storey.Id == fromId) ?? throw new CommandException("The shell has no footprint on the storey copied.");

        // The lines: the storey's own knives copied, their ids new, the references between them mapped.
        if (o["knives"] is JsonArray knives)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            var copies = new List<JsonObject>();
            foreach (var k in knives.OfType<JsonObject>().ToList())
            {
                if (k["storeys"] is not JsonArray st || !st.Any(x => (string?)x == fromId)) continue;
                var c = (JsonObject)k.DeepClone();
                var id = ShellKnives.NextId(knives);
                map[(string)k["id"]!] = id;
                c["id"] = id;
                c["storeys"] = new JsonArray(toId);
                knives.Add((JsonNode)c);
                copies.Add(c);
            }
            foreach (var c in copies)
                foreach (var key in new[] { "ref", "from", "to" })
                    if ((string?)c[key] is { } was && map.TryGetValue(was, out var now)) c[key] = now;
        }

        // The rooms: read on the new storey once its knives are there, each cell given the room of the cell under it.
        var mid = ShellModel.Check(o, m);
        var after = ShellModel.Read(m, services, null, mid);
        var to = after.Storeys.FirstOrDefault(s => s.Storey.Id == toId) ?? throw new CommandException("The shell's body does not reach the new storey.");
        var place = after.Storeys.IndexOf(to) + 1;
        var programme = mid["programme"] as JsonArray;
        var rooms = new Dictionary<string, string>(StringComparer.Ordinal);
        string CopyOf(string space)
        {
            if (rooms.TryGetValue(space, out var had)) return had;
            var entry = programme!.OfType<JsonObject>().First(x => (string?)x["id"] == space);
            if ((string?)entry["kind"] == SpaceKinds.Stair) return rooms[space] = space; // the stair goes on up
            var taken = programme!.OfType<JsonObject>().Select(x => (string?)x["id"]).ToHashSet();
            var id = $"{space}_{place}";
            for (var i = 2; taken.Contains(id); i++) id = $"{space}_{place}_{i}";
            var copy = (JsonObject)entry.DeepClone();
            copy["id"] = id;
            copy.Remove("locked");
            programme!.Add((JsonNode)copy);
            return rooms[space] = id;
        }
        var given = new JsonObject();
        if (programme != null)
            foreach (var c in to.Cells)
                if (from.Cells.FirstOrDefault(b => b.Space != null && b.Contains(c.Seed)) is { Space: { } space } && programme.OfType<JsonObject>().Any(x => (string?)x["id"] == space))
                    given[c.Id] = CopyOf(space);
        if (given.Count > 0)
        {
            var assign = mid["assign"] as JsonObject ?? (JsonObject)(mid["assign"] = new JsonObject());
            assign[toId] = given;
        }

        // The boundaries' roles of the storey copied.
        if (mid["edges"] is JsonArray edges)
            foreach (var e in edges.OfType<JsonObject>().Where(e => (string?)e["storeyId"] == fromId).ToList())
            {
                var c = (JsonObject)e.DeepClone();
                c["storeyId"] = toId;
                if (ShellRooms.Piece(e) == null)
                {
                    // A whole boundary between two rooms: between their copies (the outside stays the outside).
                    if (!Mapped((string?)e["a"], out var a) || !Mapped((string?)e["b"], out var b)) continue;
                    c["a"] = a;
                    c["b"] = b;
                }
                edges.Add((JsonNode)c);
            }
        return ShellModel.Check(mid, m);

        bool Mapped(string? space, out string id)
        {
            id = space ?? "";
            if (space == null) return false;
            if (rooms.TryGetValue(space, out var r)) { id = r; return true; }
            return space == "outside";
        }
    }

    /// <summary>
    /// A storey taken out of a spec (<c>{op: "dropStorey", storeyId}</c>, edit mode's *Remove top storey* before the storey it made
    /// goes): its knives (those on it alone; one on several storeys loses it), cells given, roles, double heights and overrides, and
    /// the rooms that had cells on it and nowhere else (a stair or a room kept on the programme with no area stays).
    /// </summary>
    public static JsonObject Drop(JsonObject spec, string storeyId)
    {
        var o = (JsonObject)spec.DeepClone();
        if (o["knives"] is JsonArray knives)
        {
            foreach (var k in knives.OfType<JsonObject>().ToList())
                if (k["storeys"] is JsonArray st && st.Any(x => (string?)x == storeyId))
                {
                    var kept = st.Where(x => (string?)x != storeyId).Select(x => (JsonNode)(string)x!).ToArray();
                    if (kept.Length == 0) knives.Remove(k); else k["storeys"] = new JsonArray(kept);
                }
            if (knives.Count == 0) o.Remove("knives");
        }
        var assign = o["assign"] as JsonObject;
        var there = (assign?[storeyId] as JsonObject)?.Select(kv => (string?)kv.Value).OfType<string>().ToHashSet() ?? [];
        assign?.Remove(storeyId);
        var elsewhere = assign?.SelectMany(kv => (kv.Value as JsonObject)?.Select(x => (string?)x.Value) ?? []).OfType<string>().ToHashSet() ?? [];
        if (assign is { Count: 0 }) o.Remove("assign");
        if (o["programme"] is JsonArray programme)
        {
            foreach (var p in programme.OfType<JsonObject>().ToList())
                if ((string?)p["id"] is { } id && there.Contains(id) && !elsewhere.Contains(id) && (string?)p["kind"] != SpaceKinds.Stair) programme.Remove(p);
            if (programme.Count == 0) o.Remove("programme");
        }
        if (o["edges"] is JsonArray edges)
        {
            foreach (var e in edges.OfType<JsonObject>().Where(e => (string?)e["storeyId"] == storeyId).ToList()) edges.Remove(e);
            if (edges.Count == 0) o.Remove("edges");
        }
        foreach (var key in new[] { "voids", "storeys" })
            if (o[key] is JsonObject by) { by.Remove(storeyId); if (by.Count == 0 && key == "voids") o.Remove(key); }
        return o;
    }
}
