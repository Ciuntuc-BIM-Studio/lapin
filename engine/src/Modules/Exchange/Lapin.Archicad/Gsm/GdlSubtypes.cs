using System.Text.Json.Nodes;

namespace Lapin.Archicad.Gsm;

/// <summary>
/// A library part's subtype (docs/gsm-format.md): its ancestry lists the subtype GUIDs it descends from, the most general ("General GDL
/// Object") first; the subtypes Archicad 29 builds in are named in <c>Rules/archicad-subtypes.json</c>. What Lapin makes of a part follows
/// the most specific one it knows: a door, a window, a column, a beam, an object (furniture and equipment), else nothing (a macro, a
/// label, a marker, a stair's or railing's component, a skylight).
/// </summary>
public static class GdlSubtypes
{
    static Dictionary<Guid, string>? _names;

    /// <summary>Archicad's built-in subtypes by main GUID.</summary>
    public static IReadOnlyDictionary<Guid, string> Names
    {
        get
        {
            if (_names != null) return _names;
            using var s = typeof(GdlSubtypes).Assembly.GetManifestResourceStream("archicad-subtypes.json") ?? throw new InvalidOperationException("The Archicad subtypes are missing.");
            var o = (JsonObject)JsonNode.Parse(new StreamReader(s).ReadToEnd())!;
            return _names = ((JsonObject)o["subtypes"]!).ToDictionary(kv => Guid.Parse(kv.Key), kv => (string)kv.Value!);
        }
    }

    public static readonly Guid Door = Guid.Parse("11E85B84-8DD1-491B-A2FE-337454A91545");
    public static readonly Guid DoorOpening = Guid.Parse("2EC5287F-2262-4CAB-BE0A-0C3307066128");
    public static readonly Guid Window = Guid.Parse("4ABD0A6E-634B-4931-B3AA-9BEE01F35CDF");
    public static readonly Guid CornerWindow = Guid.Parse("7DDE9DC4-66BD-41C8-8376-46D0B352F69B");
    public static readonly Guid WindowOpening = Guid.Parse("BCEF86BC-954F-4861-8913-7B183C964396");
    public static readonly Guid Skylight = Guid.Parse("0E0831DD-3766-4A60-BBE7-19A9537F76E3");
    public static readonly Guid Column = Guid.Parse("ADE7F174-1585-45D7-ABEE-E84158A7C238");
    public static readonly Guid Beam = Guid.Parse("37669729-B714-4F9B-B074-6C4DE055DAE0");
    public static readonly Guid ModelElement = Guid.Parse("103E8D2C-8230-42E1-9597-46F84CCE28C0");
    public static readonly Guid GeneralObject = Guid.Parse("F938E33A-329D-4A36-BE3E-85E126820996");
    public static readonly Guid DocumentationElement = Guid.Parse("B176ABF1-5813-478F-926B-28EE7C5DC1F7");
    public static readonly Guid Opening = Guid.Parse("6ACDA889-69B2-4EC5-936C-CB1DA7032A92");

    /// <summary>The subtypes that are not objects of their own: a stair's, railing's or curtain wall's parts, openings in slabs and roofs.</summary>
    static readonly HashSet<string> Components =
    [
        "Stair", "Design Stair", "Railing", "Design Railing", "Curtain Wall", "Curtain Wall Frame", "Curtain Wall Panel", "Curtain Wall Junction",
        "Curtain Wall Accessory", "Roof Opening", "Slab Opening", "Wall End", "Wall Extra (Window)", "Dormer", "Element Component", "Patch",
    ];

    /// <summary>The name of the most specific subtype Archicad builds in that the part descends from; null when none is known.</summary>
    public static string? Name(GdlPart p)
    {
        for (var i = p.Ancestry.Count - 1; i >= 0; i--) if (Names.TryGetValue(p.Ancestry[i], out var n)) return n;
        return null;
    }

    /// <summary>
    /// What Lapin makes of it: <c>door</c>, <c>window</c>, <c>column</c>, <c>beam</c>, <c>object</c> (a placeable model element of no
    /// other kind: furniture, equipment, a generic object); <c>macro</c> (not placeable: called by others), <c>annotation</c> (labels,
    /// markers, 2D symbols), <c>skylight</c>, <c>component</c> (a stair's, railing's or curtain wall's part), <c>other</c>.
    /// </summary>
    public static string Kind(GdlPart p)
    {
        var has = p.Ancestry.ToHashSet();
        if (!p.Placeable) return "macro";
        if (has.Contains(Door) || has.Contains(DoorOpening)) return "door";
        if (has.Contains(Skylight)) return "skylight";
        if (has.Contains(Window) || has.Contains(CornerWindow) || has.Contains(WindowOpening)) return "window";
        if (has.Contains(Column)) return "column";
        if (has.Contains(Beam)) return "beam";
        if (p.Ancestry.Any(g => Names.TryGetValue(g, out var n) && Components.Contains(n))) return "component";
        if (has.Contains(Opening)) return "other";
        if (has.Contains(DocumentationElement)) return "annotation";
        if (has.Contains(ModelElement)) return "object";
        return has.Contains(GeneralObject) || p.Ancestry.Count == 0 ? "object" : "other";
    }
}
