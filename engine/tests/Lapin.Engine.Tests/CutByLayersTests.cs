using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The cut order "by layers" (decision 1036): where two elements meet, each part is cut only by the other's layers whose material
/// outranks its own in the cut order's materials table, as Archicad intersects building materials; off, whole elements by rank.
/// </summary>
public class CutByLayersTests
{
    /// <summary>A brick wall 4 × 0.3 × 3 m standing into a floor 6 × 2 m of finish 20 mm, screed 50 mm and concrete 200 mm, its top 0.27 m up.</summary>
    static (Fixture F, string Wall, string Slab) Scene()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 4, 0, f.Type("Wall 300", ("Brick", 0.3, true)), height: 3);
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Finish", ["thickness"] = 0.02 },
                new JsonObject { ["material"] = "Screed", ["thickness"] = 0.05 },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var pts = new JsonArray(new JsonArray(-1, -1), new JsonArray(5, -1), new JsonArray(5, 1), new JsonArray(-1, 1));
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = pts, ["typeId"] = slabType, ["offset"] = 0.27 })!["id"]!;
        return (f, wall, slab);
    }

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static string Material(Fixture f, string name) => f.Model.OfClass(IfcClass.Material).Single(m => m.Name == name).Id;

    [Fact]
    public void Off_the_floor_ranked_over_the_wall_takes_its_foot_whole()
    {
        var (f, wall, slab) = Scene();
        Assert.False(CutOrder.ByLayers(f.Model));
        Assert.Equal(3.6 - 1.2 * 0.27, Volume(f, wall), 6);
        Assert.Equal(6 * 2 * 0.27, Volume(f, slab), 6);
    }

    [Fact]
    public void By_layers_the_concrete_takes_the_bricks_foot_and_the_brick_the_screed_and_the_finish()
    {
        var (f, wall, slab) = Scene();
        f.Run("cutOrder.set", new JsonObject
        {
            ["layers"] = true,
            ["materials"] = new JsonObject { [Material(f, "Brick")] = 60, [Material(f, "Concrete")] = 90, [Material(f, "Screed")] = 20, [Material(f, "Finish")] = 5 },
        });
        Assert.True(CutOrder.ByLayers(f.Model));
        // The wall gives the concrete its 0.2 m; the floor gives the wall its screed and finish, 0.07 m under its footprint.
        Assert.Equal(3.6 - 1.2 * 0.2, Volume(f, wall), 6);
        Assert.Equal(6 * 2 * 0.27 - 1.2 * 0.07, Volume(f, slab), 6);
        // Off again: as before.
        f.Run("cutOrder.set", new JsonObject { ["layers"] = false });
        Assert.Equal(3.6 - 1.2 * 0.27, Volume(f, wall), 6);
        Assert.Equal(6 * 2 * 0.27, Volume(f, slab), 6);
    }
}
