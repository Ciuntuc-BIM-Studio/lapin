using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Studio's parts as boards (docs/plan-woodworking.md, decision 1570, stage S1): a <c>grain</c> and a <c>partType</c> on a body of a
/// part's definition, on a placed part or on a solid (the element's own wins, then its body's, then "along the longest side"); the
/// board facts the part list and STEP by property read (<see cref="IBoardFacts"/>); the grain laid on the bodies for the 3D view's
/// textures; the part list (<see cref="PartListSchedule"/>); and the set <c>Lapin_Woodworking</c> in IFC. Nothing derived is stored.
/// </summary>
public sealed class StudioBoards : IBoardFacts, IIfcElementSets
{
    public const string GrainKey = "grain";
    public const string PartTypeKey = "partType";
    public const string SetName = "Lapin_Woodworking";
    static readonly string[] FurnitureClasses = ["IfcFurnishingElement", "IfcFurniture", "IfcSystemFurnitureElement"];

    /// <summary>The part types the interface suggests (indicative: any word of the user's is kept).</summary>
    public static readonly string[] Suggested =
        ["Carcass side", "Top", "Bottom", "Shelf", "Back", "Front", "Door", "Drawer front", "Drawer side", "Drawer bottom", "Plinth", "Rail", "Stile", "Panel", "Solid wood", "Worktop"];

    static bool IsSolid(Entity e) => e.Str("operation") != null && StudioModule.Classes.Contains(e.Class);

    /// <summary>Whether its bodies are listed as boards: a placed part, or a solid of a furniture class or with a grain or part type of its own; never a cutter or a void.</summary>
    public static bool IsBoardElement(Entity e) =>
        IsSolid(e) && !StudioModule.IsVoid(e) && !Cutters.IsWhole(e)
        && (Parts.IsInstance(e) || FurnitureClasses.Contains(e.Class) || FurnitureClasses.Contains(e.Str("exportAs") ?? "") || e.Attrs[GrainKey] != null || e.Str(PartTypeKey) != null);

    /// <summary>The definition body a geometry part was built from (its key <c>part:&lt;name&gt;</c>), when it is a placed part's.</summary>
    static JsonObject? BodyOf(IModelView m, Entity e, GeometryPart p)
    {
        if (!Parts.IsInstance(e) || p.Key is not { } key || !key.StartsWith("part:", StringComparison.Ordinal)) return null;
        if (Parts.DefOf(Parts.TypeOf(m, e)) is not { } def) return null;
        var name = key["part:".Length..];
        return (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (b, i)).FirstOrDefault(x => string.Equals(Parts.BodyName(x.b, x.i + 1), name, StringComparison.OrdinalIgnoreCase)).b;
    }

    /// <summary>Its grain and part type: the element's own, then its body's; and whether a grain was set on either.</summary>
    static (Grain Grain, bool Set, string? PartType) Own(IModelView m, Entity e, GeometryPart p)
    {
        var body = BodyOf(m, e, p);
        var grain = Grain.Read(e.Attrs[GrainKey]) ?? Grain.Read(body?[GrainKey]);
        var type = e.Str(PartTypeKey) is { Length: > 0 } t ? t : (string?)body?[PartTypeKey] is { Length: > 0 } bt ? bt : null;
        return (grain ?? Grain.Default, grain != null, type);
    }

    /// <summary>A placed part's own X in the world (turned with it); a solid's is the world's.</summary>
    static Vec3 XOf(IModelView m, Entity e) => Parts.IsInstance(e) ? Parts.Placing(e, m).Dir(new Vec3(1, 0, 0)) : new Vec3(1, 0, 0);

    public BoardFacts? Of(IModelView m, Entity e, GeometryPart part)
    {
        if (!IsBoardElement(e) || part.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) == true) return null;
        var (grain, set, type) = Own(m, e, part);
        return new BoardFacts(grain, type, XOf(m, e), Vec3.UnitZ, set);
    }

    /// <summary>
    /// The grain laid on the bodies whose grain is set (the world's for the parts, the part's own for a shared body, whose key then
    /// carries the element's own grain so only placed parts of the same grain share it); the geometry as it was when none is set.
    /// </summary>
    internal static ElementGeometry WithGrain(Entity e, IModelView m, ElementGeometry g)
    {
        if (g.Parts.Count == 0 || !IsBoardElement(e)) return g;
        var any = false;
        GeometryPart Laid(GeometryPart p, Vec3 x)
        {
            if (p.Key?.StartsWith(Cutters.KeyPrefix, StringComparison.Ordinal) == true) return p;
            var (grain, set, _) = Own(m, e, p);
            if (!set) return p;
            any = true;
            return p with { Grain = Boards.Measure(p.Solid, x, Vec3.UnitZ, grain).Along };
        }
        var x = XOf(m, e);
        var parts = g.Parts.Select(p => Laid(p, x)).ToList();
        if (!any) return g;
        var instance = g.Instance;
        if (instance?.Local is { } local)
        {
            var own = Grain.Read(e.Attrs[GrainKey]);
            instance = new SharedInstance(own != null ? $"{instance.Body}|grain:{own.ToJson().ToJsonString()}" : instance.Body, instance.Xf)
            {
                Local = [.. local.Select(p => Laid(p, new Vec3(1, 0, 0)))],
            };
        }
        return g with { Parts = parts, Instance = instance };
    }

    // ------------------------------------------------------------ IFC

    public IEnumerable<IfcStandardSet> Sets(IModelView model, Entity element)
    {
        if (!IsBoardElement(element)) yield break;
        var props = new List<IfcStandardProperty>();
        if (Grain.Read(element.Attrs[GrainKey]) is { } g) props.Add(new IfcStandardProperty("Grain", "IFCLABEL", g.Label, "The grain of its boards"));
        if (element.Str(PartTypeKey) is { Length: > 0 } t) props.Add(new IfcStandardProperty("PartType", "IFCLABEL", t, null));
        if (Parts.IsInstance(element) && Parts.DefOf(Parts.TypeOf(model, element)) is { } def)
            foreach (var (b, i) in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (b, i)))
            {
                var name = Parts.BodyName(b, i + 1);
                if (Grain.Read(b[GrainKey]) is { } bg && element.Attrs[GrainKey] == null) props.Add(new IfcStandardProperty($"{name} grain", "IFCLABEL", bg.Label, null));
                if ((string?)b[PartTypeKey] is { Length: > 0 } bt && element.Str(PartTypeKey) == null) props.Add(new IfcStandardProperty($"{name} part type", "IFCLABEL", bt, null));
            }
        if (props.Count > 0) yield return new IfcStandardSet(SetName, props);
    }

    // ------------------------------------------------------------ commands

    internal static void Register(IModuleRegistry r)
    {
        var boards = new StudioBoards();
        r.Service<IBoardFacts>(boards);
        r.Service<IIfcElementSets>(boards);
        r.Service<IScheduleSource>(new PartListSchedule());

        // {ids, grain?: longest | vertical | horizontal | [x, y, z] | null, partType?: text | null}: Studio solids and placed parts
        // given a grain and a part type of their own (null or empty: their part's again). One undo step.
        r.Command("setBoard", "Grain and part type", (ctx, a) =>
        {
            var ids = Args.Ids(a);
            if (ids.Count == 0) throw new CommandException("Select a Studio solid or a placed part.");
            Grain? grain = a.ContainsKey("grain") && a["grain"] != null ? Grain.Check(a["grain"]) : null;
            var partType = ((string?)a["partType"])?.Trim();
            foreach (var id in ids)
            {
                var e = ctx.Model.Get(id) is { } x && IsSolid(x) ? x : throw new CommandException("A grain and a part type go on a Studio solid or a placed part.");
                var attrs = e.CloneAttrs();
                if (a.ContainsKey("grain")) { if (grain != null) attrs[GrainKey] = grain.ToJson(); else attrs.Remove(GrainKey); }
                if (a.ContainsKey("partType")) { if (partType is { Length: > 0 }) attrs[PartTypeKey] = partType; else attrs.Remove(PartTypeKey); }
                ctx.Replace(e.With(attrs: attrs));
            }
            return null;
        });

        // {id} → [{board, part, partType, material, length, width, thickness (m), grain, grainLabel, grainSet, along}]: its boards as measured.
        r.Query("studio.boards", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such element.");
            return new JsonArray([.. BoardList.Of(q, [e]).Select(b => (JsonNode)new JsonObject
            {
                ["board"] = b.Board, ["partType"] = b.PartType, ["material"] = b.Material,
                ["length"] = Math.Round(b.Size.Length, 6), ["width"] = Math.Round(b.Size.Width, 6), ["thickness"] = Math.Round(b.Size.Thickness, 6),
                ["grain"] = b.Grain.ToJson(), ["grainLabel"] = b.Grain.Label, ["grainSet"] = b.GrainSet,
                ["along"] = new JsonArray(Math.Round(b.Size.Along.X, 6), Math.Round(b.Size.Along.Y, 6), Math.Round(b.Size.Along.Z, 6)),
            })]);
        });
        r.Query("studio.partTypes", (_, _) => new JsonArray([.. Suggested.Select(s => (JsonNode)s)]));
    }

    /// <summary>A body's grain and part type as given to <c>addPartBody</c> or <c>updatePartBody</c> (null or empty clears), checked.</summary>
    internal static void BodyFields(JsonObject body, JsonObject a)
    {
        if (a.ContainsKey(GrainKey)) { if (a[GrainKey] != null) body[GrainKey] = Grain.Check(a[GrainKey]).ToJson(); else body.Remove(GrainKey); }
        if (a.ContainsKey(PartTypeKey)) { if (((string?)a[PartTypeKey])?.Trim() is { Length: > 0 } t) body[PartTypeKey] = t; else body.Remove(PartTypeKey); }
    }
}

/// <summary>
/// The part list (docs/plan-woodworking.md §3.3, decision 1570): every board of the placed parts and of the solids that are boards
/// (<see cref="StudioBoards.IsBoardElement"/>), as built (cut by cutters, steps done), grouped as the casework cut list groups: equal
/// in assembly, part, board, part type, material, sizes and grain, one row with its count. Sizes in whole millimetres, the length
/// along the grain. Derived on every ask.
/// </summary>
public sealed class PartListSchedule : IScheduleSource
{
    public string Kind => "partList";
    public string Label => "Part list";

    public static readonly string[] Columns = ["Assembly", "Part", "Board", "Part type", "Material", "Length (mm)", "Width (mm)", "Thickness (mm)", "Grain", "Count"];

    public ScheduleGrid Grid(IQueryContext q)
    {
        var m = q.Model;
        var boards = BoardList.Of(q, m.Entities.Where(StudioBoards.IsBoardElement));
        string PartName(Entity e) => Parts.IsInstance(e) && Parts.TypeOf(m, e) is { } t ? t.Name : e.Name;
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        foreach (var g in boards
            .GroupBy(b => (Assembly: b.Assembly ?? "", Part: PartName(b.Element), b.Board, PartType: b.PartType ?? "", b.Material, L: Boards.Mm(b.Size.Length), W: Boards.Mm(b.Size.Width), T: Boards.Mm(b.Size.Thickness), Grain: b.Grain.Label))
            .OrderBy(g => g.Key.Assembly, NaturalOrder.IgnoreCase).ThenBy(g => g.Key.Part, NaturalOrder.IgnoreCase).ThenBy(g => g.Min(b => b.Index)).ThenBy(g => g.Key.Board, NaturalOrder.IgnoreCase))
        {
            var k = g.Key;
            rows.Add([k.Assembly, k.Part, k.Board, k.PartType, k.Material, k.L, k.W, k.T, k.Grain, g.Count().ToString(CultureInfo.InvariantCulture)]);
            keys.Add(g.First().Element.Id);
        }
        return new ScheduleGrid(Label, Columns, rows, keys);
    }
}
