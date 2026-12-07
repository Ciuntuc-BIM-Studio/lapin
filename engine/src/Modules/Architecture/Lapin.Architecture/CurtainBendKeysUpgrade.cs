using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A project from before the stable bend keys (docs/plan-curtain-wall-attach.md C2, decisions 1556-1557): a curtain wall of one grid division
/// under a boundary (its own drawn top, or a roof it is attached to) keyed every line along by its place, the lines laid where the
/// boundary bends among them, so the pieces right of a bend were renamed whenever a bend came, went or crossed a line (a roof moved).
/// Today a bend line is keyed after the line before it (<c>3.1</c>) and the type's lines keep their places' labels. This upgrade, run
/// once as the project opens (the project then marked <see cref="ProjectRevs.CurtainKeys"/>), works out each such wall's grid both
/// ways, renames what the wall and what names its pieces keep by key (its cells' panel types, its members' styles, its grid's merges,
/// segments left out and unlocks, its doors' and windows' cells, the tags on its pieces), and writes the labels the pieces had
/// (<see cref="CurtainWalls.IdLabelsKey"/>), so each piece keeps the IFC GlobalId it was exported with. What it cannot match it
/// lists in the project's <see cref="ReportKey"/>: a wall attached to a body other than a roof (read only with the session's services,
/// which an upgrade has not), whose pieces right of a bend may take new GlobalIds. A stored key naming a line the grid does not have
/// now stays as it was (it waits, as before).
/// </summary>
public sealed class CurtainBendKeysUpgrade : IProjectUpgrade
{
    /// <summary>The project's list of what the upgrade could not match (absent when it matched everything).</summary>
    public const string ReportKey = "curtainKeysReport";

    static readonly string[] Roles = ["mullion", "transom", "panel", "frame"];

    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        if (entities.FirstOrDefault(e => e.Class == IfcClass.Project) is not { } project) return (entities, relations);
        if ((Json.Number(project.Attrs[ProjectRevs.CurtainKeysKey]) ?? 0) >= ProjectRevs.CurtainKeys) return (entities, relations);
        var changed = new Dictionary<string, Entity>();
        var report = new List<string>();
        var walls = entities.Where(e => e.Class == CurtainWalls.Class).ToList();
        if (walls.Count > 0)
        {
            var m = new ModelSnapshot(entities, relations);
            foreach (var w in walls)
            {
                if (Renamed(m, w, report) is not { Count: > 0 } map) continue;
                changed[w.Id] = Rewrite(w, map);
                // Its doors and windows in their cells.
                foreach (var fill in CurtainCells.FillsOf(m, w))
                    if (fill.Str(CurtainCells.CellKey) is { } cell && Rename(cell, map) is var now && now != cell)
                    {
                        var a = fill.CloneAttrs();
                        a[CurtainCells.CellKey] = now;
                        changed[fill.Id] = fill.With(attrs: a);
                    }
                // The tags on its pieces.
                foreach (var t in entities.Where(e => e.Str("element") == w.Id && e.Str("part") is not null))
                    if (Rename(t.Str("part")!, map) is var part && part != t.Str("part"))
                    {
                        var a = t.CloneAttrs();
                        a["part"] = part;
                        changed[t.Id] = t.With(attrs: a);
                    }
            }
        }
        var attrs = project.CloneAttrs();
        attrs[ProjectRevs.CurtainKeysKey] = ProjectRevs.CurtainKeys;
        if (report.Count > 0) attrs[ReportKey] = new JsonArray([.. report.Select(r => (JsonNode)r)]);
        changed[project.Id] = project.With(attrs: attrs);
        return (entities.Select(e => changed.TryGetValue(e.Id, out var c) ? c : e).ToList(), relations);
    }

    static string Name(Entity w) => $"The curtain wall {(string.IsNullOrEmpty(w.Name) ? w.Id : w.Name)}";

    /// <summary>
    /// The wall's labels along as they were and as they are now ({ then: now }, only those that differ); null or empty when its keys
    /// stay (no boundary, no bend line, or a grid of several divisions, keyed stably already).
    /// </summary>
    internal static Dictionary<string, string>? Renamed(IModelView m, Entity w, List<string>? report = null)
    {
        var c = PathCurve.Of(w);
        if (c.Chord < 0.1) return null;
        var profile = CurtainWalls.ProfileOf(m, w, null);
        if (profile is not { Count: >= 2 }) return null;
        var spec = CurtainWalls.SpecOf(m, w);
        var (length, height, edits) = (c.Length, w.Num("height", Walls.DefaultHeight), CurtainGridEdits.Of(w));
        var then = CurtainWalls.Layout(spec, length, height, profile, edits, legacyKeys: true);
        var now = CurtainWalls.Layout(spec, length, height, profile, edits, legacyKeys: false);
        if (then.U.Count != now.U.Count) return null;
        var map = new Dictionary<string, string>();
        for (var i = 0; i < now.U.Count; i++)
            if (then.UL(i) != now.UL(i)) map[then.UL(i)] = now.UL(i);
        if (map.Count == 0) return null;
        // Attached to a body other than a roof: its underside is read with the session's services, so the bends the upgrade saw may
        // not be those the wall has; said, and its pieces right of a bend take new GlobalIds.
        if (w.Str("roofTop") == "attach" && (w.Attrs["roofIds"] as JsonArray)?.Select(x => (string?)x).Any(id => id != null && m.Get(id)?.Class is { } cls && cls != IfcClass.Roof) == true)
        {
            report?.Add($"{Name(w)} is attached to a body other than a roof, which the upgrade cannot read: its pieces right of a bend line may take new GlobalIds ({string.Join(", ", map.Select(x => $"{x.Key} → {x.Value}"))}).");
        }
        return map;
    }

    /// <summary>A key with its label along renamed (<c>panel:4:0</c> → <c>panel:3.1:0</c>, <c>u:4</c> → <c>u:3.1</c>); any other as it is.</summary>
    internal static string Rename(string key, IReadOnlyDictionary<string, string> map)
    {
        var parts = key.Split(':');
        if (parts.Length < 2 || !(Roles.Contains(parts[0]) || parts[0] == "u")) return key;
        if (!map.TryGetValue(parts[1], out var now)) return key;
        parts[1] = now;
        return string.Join(':', parts);
    }

    /// <summary>The wall with its keys renamed and the labels its pieces were exported under (<see cref="CurtainWalls.IdLabelsKey"/>).</summary>
    static Entity Rewrite(Entity w, Dictionary<string, string> map)
    {
        var attrs = w.CloneAttrs();
        JsonObject? Keys(JsonNode? n)
        {
            if (n is not JsonObject o) return null;
            var r = new JsonObject();
            foreach (var (k, v) in o) r[Rename(k, map)] = v?.DeepClone();
            return r;
        }
        if (Keys(attrs[CurtainCells.PanelTypesKey]) is { } panels) attrs[CurtainCells.PanelTypesKey] = panels;
        if (Keys(attrs[CurtainWalls.MemberStylesKey]) is { } styles) attrs[CurtainWalls.MemberStylesKey] = styles;
        if (attrs[CurtainGridEdits.Key] is JsonObject)
        {
            var e = CurtainGridEdits.From(attrs[CurtainGridEdits.Key]);
            List<string> All(IEnumerable<string> keys) => [.. keys.Select(k => Rename(k, map))];
            var renamed = e with { Unlock = All(e.Unlock), Gaps = All(e.Gaps), Open = All(e.Open) };
            if (renamed.ToJson() is { } j) attrs[CurtainGridEdits.Key] = j;
        }
        var ids = new JsonObject();
        foreach (var (then, now) in map) ids[now] = then;
        attrs[CurtainWalls.IdLabelsKey] = ids;
        return w.With(attrs: attrs);
    }
}
