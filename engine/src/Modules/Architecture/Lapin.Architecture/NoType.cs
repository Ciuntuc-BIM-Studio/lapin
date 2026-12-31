using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Walls and floors of no type (forum chat, Akani 18.12.2026, reminded 26.12): an element with no IfcRelDefinesByType whose
/// usage points at a layer set of its own (<see cref="LayerSets.LayOutOwn"/>), so its thickness and material are edited on it
/// alone, with no type to make first. Everything that reads an element's layers reads them through its usage (joins, seams,
/// drawings, quantities, the IFC export's IfcMaterialLayerSetUsage), so it is built as a typed one is. Made of no type, an
/// element keeps the build-up it had; one drawn so has one layer, its material and thickness. Given a type again
/// (<see cref="Walls.SetType"/>, <see cref="Slabs.SetType"/>) it is a typed one again; <see cref="MakeType"/> makes a type of
/// its build-up.
/// </summary>
public static class NoType
{
    /// <summary>The name a wall or a floor of no type takes when it was named after its type.</summary>
    public const string WallName = "Wall", FloorName = "Floor";
    public const string WallMaterial = "Brick", FloorMaterial = "Reinforced concrete";
    public const double FloorThickness = 0.2;

    /// <summary>Whether a command asks for elements of no type (<c>noType: true</c>).</summary>
    public static bool Asked(JsonObject a) => a["noType"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>The one layer a wall or floor drawn of no type has: {material? (a name or a material's id), thickness?}, else the defaults.</summary>
    public static List<MaterialLayer> Drawn(IEdit edit, JsonObject a, bool wall)
    {
        var t = Json.Number(a["thickness"]) ?? (wall ? Walls.DefaultThickness : FloorThickness);
        if (!(t > 0) || double.IsInfinity(t)) throw new CommandException("The thickness must be positive.");
        return [new MaterialLayer(MaterialId(edit, (string?)a["material"]) ?? Materials.Ensure(edit, wall ? WallMaterial : FloorMaterial).Id, t, true, ExtendDown: wall ? true : null)];
    }

    /// <summary>A material by its id, else by its name (made when the project has none); null when none is said.</summary>
    static string? MaterialId(IEdit edit, string? material)
    {
        if (string.IsNullOrWhiteSpace(material)) return null;
        if (edit.Model.Get(material) is { Class: IfcClass.Material } m) return m.Id;
        return Materials.Ensure(edit, material.Trim()).Id;
    }

    static Entity Require(IModelView m, string id) =>
        m.Get(id) is { Class: IfcClass.Wall or IfcClass.Slab } e ? e : throw new CommandException("Only walls and floors can be of no type.");

    static string TypeClass(Entity e) => e.Class == IfcClass.Wall ? IfcClass.WallType : IfcClass.SlabType;

    /// <summary>The element's layers now: those its usage lays (its type's or its own), else one of its own thickness.</summary>
    static List<MaterialLayer> LayersNow(IEdit edit, Entity e)
    {
        var laid = LayerSets.UsedLayersOf(edit.Model, e.Id);
        if (laid.Count > 0) return [.. laid];
        var wall = e.Class == IfcClass.Wall;
        var t = e.NumOrNull("thickness") ?? (wall ? Walls.DefaultThickness : FloorThickness);
        return [new MaterialLayer(Materials.Ensure(edit, wall ? WallMaterial : FloorMaterial).Id, t, true, ExtendDown: wall ? true : null)];
    }

    /// <summary>The layers with the core (else the thickest layer) resized to make <paramref name="thickness"/> and of <paramref name="material"/>, each when given.</summary>
    static List<MaterialLayer> Changed(IEdit edit, IReadOnlyList<MaterialLayer> layers, double? thickness, string? material)
    {
        var o = thickness is { } t ? WallThickness.Resized(layers, t) : [.. layers];
        if (MaterialId(edit, material) is { } mat)
        {
            var core = o.FirstOrDefault(l => l.Core) ?? o.MaxBy(l => l.Thickness)!;
            o[o.IndexOf(core)] = core with { Material = mat };
        }
        return o;
    }

    /// <summary>The element's usage pointed at its own set holding <paramref name="layers"/>: a wall's axis on their core (round the line it keeps), a floor's from its top down.</summary>
    static void LayOut(IEdit edit, Entity e, IReadOnlyList<MaterialLayer> layers, IReadOnlyDictionary<string, int>? users)
    {
        if (e.Class == IfcClass.Wall)
        {
            var before = WallReference.Before(edit.Model, e);
            LayerSets.LayOutOwn(edit, e, layers, "AXIS2", Layers.CoreOffset, users: users);
            WallReference.Keep(edit, e.Id, before);
        }
        else LayerSets.LayOutOwn(edit, e, layers, "AXIS3", (_, _) => 0, negativeWhenNew: true, users: users);
    }

    /// <summary>A new element's own layers, as it is made (<see cref="Walls.AddUnjoined"/>, <see cref="Slabs.Add"/>).</summary>
    internal static void LayOutNew(IEdit edit, Entity e, IReadOnlyList<MaterialLayer> layers) => LayOut(edit, e, layers, new Dictionary<string, int>());

    /// <summary>
    /// The walls and floors made of no type (<c>architecture.setNoType</c>): each keeps the build-up it has (its type's copied
    /// into a set of its own), its core resized and of another material when <paramref name="thickness"/> or
    /// <paramref name="material"/> say so; named "Wall" or "Floor" when it was named after its type; a wall's type sweeps go.
    /// </summary>
    public static void Apply(IEdit edit, IEnumerable<string> ids, double? thickness = null, string? material = null)
    {
        var users = LayerSets.Users(edit.Model);
        foreach (var id in ids.Distinct())
        {
            var e = Require(edit.Model, id);
            var type = Types.Of(edit.Model, e, TypeClass(e));
            var layers = Changed(edit, LayersNow(edit, e), thickness, material);
            if (type != null)
            {
                edit.Unrelate(IfcClass.RelDefinesByType, e.Id);
                if (e.Name == type.Name) edit.Replace(e = e.With(name: e.Class == IfcClass.Wall ? WallName : FloorName));
            }
            LayOut(edit, e, layers, users);
            if (e.Class == IfcClass.Wall) WallSweepTypes.Rebuild(edit, edit.Model.Get(e.Id)!);
        }
    }

    /// <summary>
    /// The thickness or the material of walls and floors of no type, changed on each alone (<c>architecture.setOwnLayers</c>):
    /// the core resized (the other layers kept), the core of the material. A typed one is refused: its type says them.
    /// </summary>
    public static void SetOwn(IEdit edit, IEnumerable<string> ids, double? thickness, string? material)
    {
        if (thickness == null && string.IsNullOrWhiteSpace(material)) throw new CommandException("Give a thickness or a material.");
        var users = LayerSets.Users(edit.Model);
        foreach (var id in ids.Distinct())
        {
            var e = Require(edit.Model, id);
            if (Types.Of(edit.Model, e, TypeClass(e)) is { } type)
                throw new CommandException($"\u201e{e.Name}\u201d is of the type \u201e{type.Name}\u201d, which says its layers: choose No type first, or edit the type.");
            LayOut(edit, e, Changed(edit, LayersNow(edit, e), thickness, material), users);
        }
    }

    /// <summary>
    /// A type made of an element of no type's build-up (<c>architecture.makeTypeFrom</c>): a wall type or a floor type named
    /// <paramref name="name"/> (else after its core and thickness, kept unique), the element given it; its own set, once no
    /// usage points at it, removed.
    /// </summary>
    public static Entity MakeType(IEdit edit, string id, string? name)
    {
        var e = Require(edit.Model, id);
        var cls = TypeClass(e);
        if (Types.Of(edit.Model, e, cls) is { } had) throw new CommandException($"\u201e{e.Name}\u201d is already of the type \u201e{had.Name}\u201d.");
        var own = LayerSets.UsedSetOf(edit.Model, e.Id)?.Id;
        var specs = LayersNow(edit, e).Select(l => LayerSets.SpecOf(edit.Model, l)).ToList();
        var taken = edit.Model.OfClass(cls).Select(t => t.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Entity type;
        if (e.Class == IfcClass.Wall)
        {
            var wanted = string.IsNullOrWhiteSpace(name) ? WallTypes.DefaultName(specs) : name.Trim();
            type = WallTypes.Create(edit, Names.Free(taken.Contains, wanted), specs);
            Walls.SetType(edit, edit.Model.Get(e.Id)!, type);
        }
        else
        {
            var core = specs.FirstOrDefault(l => l.Core) ?? specs.MaxBy(l => l.Thickness)!;
            var wanted = string.IsNullOrWhiteSpace(name) ? $"{core.Material} floor {LayerSets.Millimetres(specs.Sum(l => l.Thickness))}" : name.Trim();
            type = Slabs.CreateType(edit, Names.Free(taken.Contains, wanted), specs);
            if (e.PredefinedType is { } kind && Slabs.Kinds.Contains(kind) && kind != "FLOOR") Slabs.SetTypeKind(edit, type, kind);
            Slabs.SetType(edit, edit.Model.Get(e.Id)!, type);
        }
        DropUnused(edit, own == null ? [] : [own]);
        return edit.Model.Get(type.Id)!;
    }

    /// <summary>The layer sets of elements of no type that no usage points at any more (they were given a type), removed.</summary>
    public static void DropUnused(IEdit edit, IReadOnlyCollection<string> setIds)
    {
        if (setIds.Count == 0) return;
        var users = LayerSets.Users(edit.Model);
        foreach (var id in setIds.Distinct())
            if (edit.Model.Get(id) is { Class: IfcClass.MaterialLayerSet } && !LayerSets.IsTypes(edit.Model, id) && users.GetValueOrDefault(id) == 0) edit.Remove(id);
    }

    /// <summary>The own layer sets of the elements among <paramref name="ids"/> that have no type: what <see cref="DropUnused"/> looks at after they are given one.</summary>
    public static List<string> OwnSets(IModelView m, IEnumerable<string> ids) =>
        [.. ids.Select(id => m.Get(id)).OfType<Entity>().Where(e => e.Class is IfcClass.Wall or IfcClass.Slab && Types.Of(m, e, TypeClass(e)) == null)
            .Select(e => LayerSets.UsedSetOf(m, e.Id)?.Id).OfType<string>()];
}
