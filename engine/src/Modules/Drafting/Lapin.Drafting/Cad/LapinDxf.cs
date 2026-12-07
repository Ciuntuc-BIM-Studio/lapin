using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing.Export;
using Lapin.Drawing.Import;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A DXF Lapin wrote, recognised when it is imported (forum topic 361, docs/plan-dxf-interop.md §3, D8, decision 1523): the header
/// comment names its profile and layer map; the map read backwards says which of its layers were walls, floors, columns… and
/// proposes their conversions (the user confirms them in Convert layers…, nothing is converted silently); its XDATA names each
/// element's GlobalId, class and type, so the import reports which elements are this project's (none is changed: updating the
/// model from a DXF is a later, explicit command) and keeps a GlobalId on the drafting it makes (<c>dxfGuid</c>).
/// </summary>
public static class LapinDxf
{
    public const string GuidKey = "dxfGuid";

    /// <summary>The GlobalId an entity's Lapin XDATA names; null: none.</summary>
    public static string? GuidOf(DxfEntity e) => Field(e, "guid");

    static string? Field(DxfEntity e, string key) =>
        e.XData != null && e.XData.TryGetValue(DxfWriter.AppId, out var x) ? x.FirstOrDefault(v => v.StartsWith(key + "=", StringComparison.Ordinal))?[(key.Length + 1)..] : null;

    static readonly Regex Profile = new(@"· profile (.+?) \(([^)]+)\)", RegexOptions.Compiled);
    static readonly Regex Layers = new(@"· layers (.+?) \(([^)]+)\)", RegexOptions.Compiled);

    /// <summary>The converter a category's cut or seen lines become (<see cref="LineworkConverter"/> ids); none: left as drafting.</summary>
    static readonly Dictionary<string, (string Converter, string Class)> Converts = new()
    {
        ["walls"] = ("walls", "IfcWall"), ["slabs"] = ("floor", "IfcSlab"), ["columns"] = ("columns", "IfcColumn"), ["beams"] = ("beams", "IfcBeam"),
        ["roofs"] = ("roof", "IfcRoof"), ["stairs"] = ("stair", "IfcStair"), ["railings"] = ("railing", "IfcRailing"), ["spaces"] = ("room", "IfcSpace"),
    };

    /// <summary>
    /// A map read backwards: for each convertible category, the layer its cut (else seen) lines land on under the map, when that
    /// layer is the category's alone (a map that puts walls and columns on CUT says nothing).
    /// </summary>
    public static Dictionary<string, string> Backwards(DxfLayerMap map)
    {
        var byLayer = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var categories = Converts.Keys.Concat(["doors", "windows", "furniture", "coverings", "topography", "other"]).ToList();
        string Of(string cat, string role) =>
            DxfLayers.Resolve(map, new DxfLayerKey(role, Converts.TryGetValue(cat, out var c) ? c.Class : "IfcBuildingElementProxy", cat)).Name;
        foreach (var cat in categories)
            foreach (var role in new[] { "CUT", "SEEN" })
            {
                var name = Of(cat, role);
                if (!byLayer.TryGetValue(name, out var set)) byLayer[name] = set = [];
                set.Add(cat);
            }
        var o = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var cat in Converts.Keys)
            foreach (var role in new[] { "CUT", "SEEN" })
            {
                var name = Of(cat, role);
                if (byLayer[name].Count == 1 && !o.ContainsKey(name)) o[name] = cat;
            }
        return o;
    }

    /// <summary>
    /// What a file says of having been written by Lapin, or null when nothing does: the profile and map its comment names (or the
    /// map whose layers it holds most of), the conversions proposed for its layers, and its elements by GlobalId.
    /// </summary>
    public static JsonObject? Recognise(IModelView m, DxfDocument doc)
    {
        var comment = doc.Comment ?? "";
        var byLapin = comment.StartsWith("Lapin", StringComparison.Ordinal);
        var maps = DxfExports.Maps(m);
        var profile = Profile.Match(comment);
        var named = Layers.Match(comment);
        var map = named.Success ? maps.FirstOrDefault(x => x.Id == named.Groups[2].Value) : null;
        var fileLayers = doc.Layers.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        // No map named (an older Lapin, or another program): the map whose convertible layers the file holds most of, two at least.
        if (map == null && !named.Success)
            map = maps.Where(x => !x.Classic).Select(x => (Map: x, Hits: Backwards(x).Keys.Count(fileLayers.Contains))).Where(x => x.Hits >= 2)
                .OrderByDescending(x => x.Hits).Select(x => x.Map).FirstOrDefault();
        var guids = new Dictionary<string, (string? Class, string? Type, int Count)>();
        foreach (var e in doc.Entities)
            if (GuidOf(e) is { } g)
            {
                var had = guids.GetValueOrDefault(g);
                guids[g] = (had.Class ?? Field(e, "class"), had.Type ?? Field(e, "type"), had.Count + 1);
            }
        if (!byLapin && map == null && guids.Count == 0) return null;
        var proposals = new JsonArray();
        if (map != null)
            foreach (var (layer, cat) in Backwards(map).Where(kv => fileLayers.Contains(kv.Key)).OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
                proposals.Add((JsonNode)new JsonObject { ["layer"] = layer, ["converter"] = Converts[cat].Converter, ["category"] = cat });
        var mine = guids.Where(kv => m.Get(kv.Key) != null).ToList();
        var elements = new JsonArray(mine.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv =>
        {
            var e = m.Get(kv.Key)!;
            var o = new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["class"] = e.Class, ["entities"] = kv.Value.Count };
            if (kv.Value.Class != null && kv.Value.Class != e.Class) o["fileClass"] = kv.Value.Class;
            if (kv.Value.Type is { } t && Types.Of(m, e)?.Name is { } now && now != t) o["fileType"] = t;
            return (JsonNode)o;
        }).ToArray());
        // The blocks named by an element's type the project has (by its id in the XDATA, else by name), for Convert to… and the report.
        var types = new JsonArray();
        foreach (var ins in doc.Entities.OfType<DxfInsert>().GroupBy(i => i.Block, StringComparer.OrdinalIgnoreCase))
        {
            var first = ins.First();
            var typeId = Field(first, "typeId");
            var type = typeId != null ? m.Get(typeId) : null;
            if (type == null && Field(first, "type") is { } tn)
                type = m.Entities.FirstOrDefault(x => x.Class.EndsWith("Type", StringComparison.Ordinal) && x.Name == tn);
            if (type != null) types.Add((JsonNode)new JsonObject { ["block"] = ins.Key, ["typeId"] = type.Id, ["type"] = type.Name, ["inserts"] = ins.Count() });
        }
        return new JsonObject
        {
            ["byLapin"] = byLapin,
            ["profile"] = profile.Success ? profile.Groups[1].Value : null,
            ["profileId"] = profile.Success ? profile.Groups[2].Value : null,
            ["map"] = map?.Name ?? (named.Success ? named.Groups[1].Value : null),
            ["mapId"] = map?.Id ?? (named.Success ? named.Groups[2].Value : null),
            ["proposals"] = proposals,
            ["elements"] = elements,
            ["otherElements"] = guids.Count - mine.Count,
            ["types"] = types,
        };
    }
}
