using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// GitHub issue #244: the 3D section box's caps drawn as a sheet ("Hatches") took every material's Cut (section) graphics, so a
/// box's level face showed a brick's diagonal section hatch where its Cut (plan) says solid grey. A level cap is a plan's cut and
/// takes the material's plan graphics; an upright cap stays a section's.
/// </summary>
public class SectionBoxPlanCapTests
{
    const string Grey = "#808080";

    static (Fixture F, string Wall, string Brick) Wall()
    {
        var f = new Fixture();
        var type = f.Type("Brick 25", ("Brick", 0.25, true));
        var wall = f.Wall(0, 0, 5, 0, type);
        var brick = f.Model.OfClass(IfcClass.Material).First(m => m.Name == "Brick").Id;
        f.Run("material.update", new JsonObject { ["id"] = brick, ["section"] = new JsonObject { ["hatch"] = "LINES45" }, ["plan"] = new JsonObject { ["hatch"] = "SOLID", ["fill"] = Grey } });
        return (f, wall, brick);
    }

    [Fact]
    public void A_level_cap_takes_the_material_s_plan_graphics_and_an_upright_one_its_section_s()
    {
        var (f, wall, brick) = Wall();
        // The box's top face: level, keeping what is below 1.2 m.
        var level = f.Session.Caps([ClipPlane.Through(new Vec3(0, 0, 1.2), new Vec3(0, 0, -1))], drawing: true).Single(c => c.NodeId == wall).Parts.Single(p => p.Material == brick);
        Assert.Equal(Grey, level.Fill);
        Assert.Empty(level.Hatch!);
        // A side face: upright, the section's diagonal hatch on white.
        var upright = f.Session.Caps([ClipPlane.Through(new Vec3(2.5, 0, 0), new Vec3(-1, 0, 0))], drawing: true).Single(c => c.NodeId == wall).Parts.Single(p => p.Material == brick);
        Assert.Equal("#ffffff", upright.Fill);
        Assert.NotEmpty(upright.Hatch!);
    }

    [Fact]
    public void A_part_cut_by_a_level_and_an_upright_face_hatches_each_face_by_its_own_kind()
    {
        var (f, wall, brick) = Wall();
        var parts = f.Session.Caps([ClipPlane.Through(new Vec3(0, 0, 1.2), new Vec3(0, 0, -1)), ClipPlane.Through(new Vec3(2.5, 0, 0), new Vec3(-1, 0, 0))], drawing: true)
            .Single(c => c.NodeId == wall).Parts.Where(p => p.Material == brick).ToList();
        // Two caps of the one part: the level face filled grey as the plan, the upright one hatched on white as the section.
        Assert.Equal(2, parts.Count);
        var level = parts.Single(p => p.Fill == Grey);
        Assert.Empty(level.Hatch!);
        Assert.All(Enumerable.Range(0, level.Positions.Length / 3), i => Assert.Equal(1.2, level.Positions[3 * i + 2], 2));
        var upright = parts.Single(p => p.Fill == "#ffffff");
        Assert.NotEmpty(upright.Hatch!);
        Assert.All(Enumerable.Range(0, upright.Positions.Length / 3), i => Assert.Equal(2.5, upright.Positions[3 * i], 2));
    }
}
