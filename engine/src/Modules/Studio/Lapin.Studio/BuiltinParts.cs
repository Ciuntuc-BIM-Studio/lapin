using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Lapin's own parts for the Library (decision 1233, docs/plan-cutter-bodies.md §4): a cabinet carcass, its shelf pin holes (a
/// cutter) and an adjustable shelf that drills its own pin holes, the two inserts following the carcass's width, depth, height and
/// panel thickness. Their numbers are indicative (the 32 mm system: holes 5 mm across, 37 mm from the front and the back edges).
/// A part added to the project keeps <c>builtin</c> (its key), so adding it again gives the one already there.
/// </summary>
public static class BuiltinParts
{
    public sealed record Builtin(string Key, string Name, string Description, JsonObject Def);

    public const string Key = "builtin";

    static JsonArray A(params JsonNode?[] v) => new(v);
    static JsonObject P(string key, string label, double value, string group, string kind = "length", bool follows = false, string? description = null, bool? instance = null)
    {
        var o = new JsonObject { ["key"] = key, ["label"] = label, ["kind"] = kind, ["default"] = value, ["group"] = group };
        if (follows) { o["follows"] = true; o["published"] = false; o["description"] = description ?? "Follows the carcass it is inserted into."; }
        else if (description != null) o["description"] = description;
        if (instance is { } i) o["instance"] = i;
        return o;
    }
    static JsonObject F(string key, string label, string formula, string group, string kind = "length") =>
        new() { ["key"] = key, ["label"] = label, ["kind"] = kind, ["formula"] = formula, ["group"] = group };
    static JsonObject Box(string name, string plane, JsonArray points, JsonNode depth, JsonArray? offset = null)
    {
        var o = new JsonObject { ["name"] = name, ["plane"] = plane, ["points"] = points, ["depth"] = depth };
        if (offset != null) o["offset"] = offset;
        return o;
    }
    static JsonArray Rect(JsonNode x0, JsonNode y0, JsonNode x1, JsonNode y1) =>
        A(A(x0.DeepClone(), y0.DeepClone()), A(x1.DeepClone(), y0.DeepClone()), A(x1.DeepClone(), y1.DeepClone()), A(x0.DeepClone(), y1.DeepClone()));

    /// <summary>The carcass's sizes, which the inserts follow.</summary>
    static IEnumerable<JsonObject> Carcass(bool follows) =>
    [
        P("W", "Width", 0.6, "Carcass", follows: follows),
        P("D", "Depth", 0.56, "Carcass", follows: follows),
        P("H", "Height", 0.72, "Carcass", follows: follows),
        P("T", "Panel thickness", 0.018, "Carcass", follows: follows),
        P("B", "Back thickness", 0.008, "Carcass", follows: follows),
    ];

    /// <summary>The 32 mm system's holes: how far apart, where the rows start and stop, how far in from the edges, how big.</summary>
    static IEnumerable<JsonObject> Holes() =>
    [
        P("Pitch", "Hole spacing", 0.032, "Holes"),
        P("First", "First hole height", 0.1, "Holes", description: "From the carcass's bottom to the first hole's centre."),
        P("Last", "Last hole from the top", 0.1, "Holes", description: "From the carcass's top to the last hole's centre, at least."),
        P("SetF", "Setback from the front", 0.037, "Holes"),
        P("SetB", "Setback from the back", 0.037, "Holes"),
        P("Dia", "Hole diameter", 0.005, "Holes"),
        P("HoleDepth", "Hole depth", 0.012, "Holes"),
        P("BackRow", "Back row", 1, "Holes", kind: "bool"),
        F("Count", "Holes in a row", "max(1; floor((H - First - Last) / Pitch + 0.0001) + 1)", "Holes", kind: "integer"),
    ];

    /// <summary>A hole's sketch: a circle on the side's plane (yz) whose radius is half the diameter.</summary>
    static JsonObject HoleSketch(string id, string name) => new()
    {
        ["id"] = id, ["name"] = name, ["plane"] = "yz",
        ["shapes"] = A(new JsonObject { ["id"] = "h", ["type"] = "circle", ["c"] = A(0, 0), ["r"] = 0.0025 }),
        ["constraints"] = A(
            new JsonObject { ["kind"] = "fix", ["refs"] = A(new JsonObject { ["shape"] = "h", ["part"] = "center" }) },
            new JsonObject { ["kind"] = "diameter", ["refs"] = A(new JsonObject { ["shape"] = "h", ["part"] = "whole" }), ["formula"] = "Dia", ["driving"] = true }),
    };

    /// <summary>
    /// A cutter body of holes drilled into both sides from inside (the left side's inner face at x = T, the right's at W − T): one hole
    /// at <paramref name="z"/>, arrayed up by the pitch, to the back row and across to the other side.
    /// </summary>
    static JsonObject HoleBody(string name, string sketch, string z, string? when = null)
    {
        var o = new JsonObject
        {
            ["name"] = name, ["sketch"] = sketch, ["shape"] = "h", ["mode"] = PartBodies.Cutter, ["depth"] = "HoleDepth",
            ["offset"] = A("T - HoleDepth", "SetF", z),
        };
        if (when != null) o["when"] = when;
        return o;
    }

    static JsonObject HoleArray(string on, JsonNode count) => new()
    {
        ["op"] = "array", ["on"] = on, ["count"] = count, ["step"] = A(0, 0, "Pitch"),
        ["rows"] = "1 + BackRow", ["rowStep"] = A(0, "D - SetF - SetB", 0),
        ["levels"] = 2, ["levelStep"] = A("W - 2 * T + HoleDepth", 0, 0),
    };

    public static readonly IReadOnlyList<Builtin> All =
    [
        new("cabinet-carcass", "Cabinet carcass", "Two sides, a bottom and a top between them, a back set between the sides: width, depth, height and the panels' thickness as parameters.", new JsonObject
        {
            ["ifcClass"] = "IfcFurnishingElement",
            ["description"] = "A cabinet's carcass of panels (indicative sizes).",
            ["params"] = new JsonArray([.. Carcass(false)]),
            ["bodies"] = A(
                Box("Left side", "yz", Rect(0, 0, "D", "H"), "T"),
                Box("Right side", "yz", Rect(0, 0, "D", "H"), "T", A("W - T", 0, 0)),
                Box("Bottom", "xy", Rect("T", 0, "W - T", "D - B"), "T"),
                Box("Top", "xy", Rect("T", 0, "W - T", "D - B"), "T", A(0, 0, "H - T")),
                Box("Back", "xz", Rect("T", "T", "W - T", "H - T"), "B", A(0, "D - B", 0))),
        }),
        new("shelf-pin-holes", "Shelf pin holes", "A cutter: two rows of holes up each side of the carcass it is inserted into, 32 mm apart; they follow its height and thickness.", new JsonObject
        {
            ["ifcClass"] = IfcClass.BuildingElementProxy,
            ["description"] = "Shelf pin holes drilled into a carcass's sides (a cutter, the 32 mm system; indicative).",
            ["cutFilter"] = "side",
            ["params"] = new JsonArray([.. Carcass(true), .. Holes()]),
            ["sketches"] = A(HoleSketch("hole", "Hole")),
            ["bodies"] = A(HoleBody("Holes", "hole", "First")),
            ["features"] = A(HoleArray("Holes", "Count")),
        }),
        new("adjustable-shelf", "Adjustable shelf", "A shelf on four pins, between the sides of the carcass it is inserted into, with its pin holes drilled into them: the full 32 mm rows, or only its own four.", new JsonObject
        {
            ["ifcClass"] = "IfcFurnishingElement",
            ["description"] = "An adjustable shelf with its pin holes (cutters; indicative).",
            ["cutFilter"] = "side",
            ["params"] = new JsonArray([
                .. Carcass(true),
                P("ShelfZ", "Shelf height", 0.36, "Shelf", description: "Its underside over the carcass's bottom; on full rows it sits on the nearest hole."),
                P("ST", "Shelf thickness", 0.018, "Shelf"),
                P("Gap", "Side clearance", 0.001, "Shelf"),
                P("System", "Full rows (32 mm system)", 1, "Holes", kind: "bool"),
                .. Holes(),
                F("PinZ", "Pin height", "if(System; First + Pitch * clamp(round((ShelfZ - Dia / 2 - First) / Pitch); 0; Count - 1); ShelfZ - Dia / 2)", "Shelf"),
            ]),
            ["sketches"] = A(HoleSketch("pin", "Pin hole"), HoleSketch("row", "Row hole")),
            ["bodies"] = A(
                Box("Shelf", "xy", Rect("T + Gap", 0.002, "W - T - Gap", "D - B - 0.002"), "ST", A(0, 0, "PinZ + Dia / 2")),
                HoleBody("Pin holes", "pin", "PinZ", when: "1 - System"),
                HoleBody("System holes", "row", "First", when: "System")),
            ["features"] = A(HoleArray("Pin holes", 1), HoleArray("System holes", "Count")),
        }),
    ];

    /// <summary>A built-in part by its key.</summary>
    public static Builtin? Of(string? key) => All.FirstOrDefault(b => b.Key == key);

    /// <summary>A built-in part as a .lapinpart file's text.</summary>
    public static string FileText(Builtin b) =>
        LibraryFile.Write(LibraryFile.Of(Parts.FileFormat), new JsonObject { ["name"] = b.Name, ["def"] = Parts.Check(b.Def.DeepClone()) }, "Lapin")
            .ToJsonString(new JsonSerializerOptions { WriteIndented = true });

    /// <summary>
    /// The built-in parts of these keys in the project (<c>studio.addBuiltinPart</c>): the one added before (by its key) or a new one,
    /// its corners drawn as sketches of its own as the Parts editor makes every part. Their ids, in order.
    /// </summary>
    public static List<string> Add(ICommandContext ctx, IEnumerable<string> keys)
    {
        PartBodies.Use(ctx.Services);
        var o = new List<string>();
        foreach (var key in keys)
        {
            var b = Of(key) ?? throw new CommandException($"Lapin has no part „{key}”.");
            if (ctx.Model.OfClass(Parts.TypeClass).FirstOrDefault(t => t.Str(Key) == key && Parts.DefOf(t) != null) is { } had) { o.Add(had.Id); continue; }
            var def = Parts.Sketched(Parts.Check(b.Def.DeepClone()));
            var taken = ctx.Model.OfClass(Parts.TypeClass).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var name = b.Name;
            for (var i = 2; taken.Contains(name); i++) name = $"{b.Name} {i}";
            var e = new Entity(ctx.NewId(), Parts.TypeClass, name, new JsonObject { ["def"] = def, [Key] = key, ["description"] = b.Description });
            ctx.Add(e);
            o.Add(e.Id);
        }
        return o;
    }
}
