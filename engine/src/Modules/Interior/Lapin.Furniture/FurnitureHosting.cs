using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Furniture;

/// <summary>
/// Furniture in the one host relation (docs/plan-hosting.md H4, decision 1662): what hangs on a wall (a wall-hung WC, bidet or basin,
/// a vanity or floating casework, a bathroom accessory, a mirror, a model mounted over the floor) is At its wall's face, carried
/// with it; what stands on the floor (tables, beds, sofas, wardrobes, equipment) is in the Room it stands in. Its middle is its
/// <c>at</c>, its front its local −y (<see cref="FurnitureModule"/>), its bottom its <c>offset</c> over its storey's level.
/// A kitchen run is left as it is: it is drawn along its wall and fitted to it by its own commands.
/// </summary>
sealed class FurnitureHostKind : IHostedKind
{
    static readonly string[] classes = [FurnitureModule.Class];
    public IReadOnlyCollection<string> Classes => classes;

    public bool Handles(IModelView m, Entity e) => e.Class == FurnitureModule.Class && Args.TryPoint(e.Attrs["at"]) != null;

    static Spec SpecOf(IModelView m, Entity e) => new(FurnitureModule.TypeOf(m, e)?.Attrs["spec"] as JsonObject);

    public Vec3 Size(IModelView m, Entity e)
    {
        var spec = SpecOf(m, e);
        var (w, d) = FurnitureBodies.Footprint(spec, e.NumOrNull("length"));
        return new Vec3(w, d, spec.H);
    }

    public Vec2 Position(Entity e) => Args.TryPoint(e.Attrs["at"]) ?? new Vec2(0, 0);
    public double Rotation(Entity e) => e.Num("rotation");
    public double Elevation(IModelView m, Entity e) => e.Num("offset");

    public JsonObject Placed(IModelView m, Entity e, JsonObject attrs, Vec2 at, double rotation, double elevation)
    {
        attrs["at"] = new JsonArray(at.X, at.Y);
        attrs["rotation"] = rotation;
        if (Math.Abs(elevation) > 1e-9) attrs["offset"] = elevation; else attrs.Remove("offset");
        return attrs;
    }

    public bool MountsOnWalls(IModelView m, Entity e) => WallMounted(SpecOf(m, e));

    /// <summary>Whether a type's pieces hang on a wall rather than stand on the floor.</summary>
    public static bool WallMounted(Spec s) => s.Kind.Key switch
    {
        Sanitary.AccessoryKey => true,
        "toilet" or "bidet" => s.Str("mount") == "wallHung",
        "washbasin" => s.Str("mount") == "wall",
        "vanity" => s.Str("base") == "wallHung",
        Casework.Key => s.Str("base") == "floating",
        FurnitureModels.Key => FurnitureModels.Of(s).Mount > 0,
        _ => false,
    };

    /// <summary>A kind left unhosted by placing (a kitchen run: fitted to its wall by its own commands).</summary>
    public static bool Unhostable(Spec s) => s.Kind.Key == "kitchen";
}
