using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Phases;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Direct modelling (docs/plan-direct-3d-modelling.md, in-app idea #297): Ctrl + Push/Pull and DME make a new solid of
/// a face, leaving the element it came from as it was (decision 3220); closed regions of 2D outlines on a plan, a
/// rectangle split by a line through it (decision 3221), extruded the same way.
/// </summary>
public class DirectModellingTests
{
    static Fixture F(bool phases = false) => phases
        ? new(new ArchitectureModule(), new DraftingModule(), new StudioModule(), new PhasesModule())
        : new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };
    static JsonObject Line(double x1, double y1, double x2, double y2) => new() { ["type"] = "line", ["a"] = J(x1, y1), ["b"] = J(x2, y2) };
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Pick(string id, Vec3 p, Vec3 n, double d) => new() { ["id"] = id, ["point"] = J3(p.X, p.Y, p.Z), ["normal"] = J3(n.X, n.Y, n.Z), ["distance"] = d };

    /// <summary>A 1 × 1 square on the plan extruded 1 m up: a unit cube.</summary>
    static (Fixture F, string Plan, string Cube) Cube(bool phases = false)
    {
        var f = F(phases);
        var plan = Plan(f);
        var cube = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = Draw(f, plan, Rect(0, 0, 1, 1)), ["depth"] = 1 }));
        return (f, plan, cube);
    }

    // ------------------------------------------------------------ a face made a new solid

    [Fact]
    public void A_face_extruded_as_new_is_a_solid_of_its_own_and_the_original_is_unchanged()
    {
        var (f, _, cube) = Cube();
        var depthBefore = f.Model.Get(cube)!.Num("depth");
        var r = f.Run("studio.extrudeNew", Pick(cube, new Vec3(0.5, 0.5, 1), Vec3.UnitZ, 0.5))!;
        Assert.Equal("new", (string)r["how"]!);
        var made = Id(r);
        Assert.NotEqual(cube, made);
        // The cube keeps its depth, its volume and no step; the new solid is its true size, standing on its top.
        Assert.Equal(depthBefore, f.Model.Get(cube)!.Num("depth"));
        Assert.Null(f.Model.Get(cube)!.Attrs["features"]);
        Assert.Equal(1, Vol(f, cube), 6);
        Assert.Equal(0.5, Vol(f, made), 6);
        var b = f.Bounds(made);
        Assert.Equal(1, b.Min.Z, 9); Assert.Equal(1.5, b.Max.Z, 9);
        // Nothing ties them: no host, no boolean.
        Assert.Null(f.Model.Get(made)!.Str("host"));
        Assert.DoesNotContain(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements);
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, made)!.Id);
        // One undo step takes it away again.
        f.Session.Undo();
        Assert.Null(f.Model.Get(made));
        Assert.Equal(1, Vol(f, cube), 6);
    }

    [Fact]
    public void Extruded_into_the_element_it_stays_a_solid_and_cuts_nothing()
    {
        var (f, _, cube) = Cube();
        var made = Id(f.Run("studio.extrudeNew", Pick(cube, new Vec3(0.5, 0.5, 1), Vec3.UnitZ, -0.25)));
        Assert.Equal(0.25, Vol(f, made), 6);
        Assert.Equal(1, Vol(f, cube), 6);
        Assert.Equal(0.75, f.Bounds(made).Min.Z, 9);
        // Its distance changed through the inspector: still a solid of its own, out of the top again.
        f.Run("studio.setPush", new JsonObject { ["id"] = made, ["distance"] = 0.4 });
        Assert.Equal(0.4, Vol(f, made), 6);
        f.Run("studio.setPush", new JsonObject { ["id"] = made, ["distance"] = -0.1 });
        Assert.Null(f.Model.Get(made)!.Attrs["void"]);
        Assert.Equal(0.1, Vol(f, made), 6);
        Assert.Equal(1, Vol(f, cube), 6);
        Assert.Throws<CommandException>(() => f.Run("studio.extrudeNew", Pick(cube, new Vec3(0.5, 0.5, 1), Vec3.UnitZ, 0)));
    }

    [Fact]
    public void A_wall_face_extruded_as_new_takes_its_material_and_is_written_as_a_wall_unless_a_class_is_given()
    {
        var f = F();
        var wall = f.Wall(0, 0, 4, 0);
        var before = Vol(f, wall);
        var box = f.Bounds(wall);
        var made = Id(f.Run("studio.extrudeNew", Pick(wall, new Vec3(2, box.Min.Y, 1), new Vec3(0, -1, 0), 0.1)));
        var e = f.Model.Get(made)!;
        Assert.Equal(IfcClass.BuildingElementProxy, e.Class);
        Assert.Equal("IfcWall", e.Str("exportAs"));
        Assert.NotNull(e.Str("material"));
        Assert.Equal(4 * 0.1 * (box.Max.Z - box.Min.Z), Vol(f, made), 4);
        Assert.Equal(before, Vol(f, wall), 6);
        // A class given wins: a plate.
        var plate = f.Model.Get(Id(f.Run("studio.extrudeNew", With(Pick(wall, new Vec3(2, box.Max.Y, 1), new Vec3(0, 1, 0), 0.05), "class", "PLATE"))))!;
        Assert.Equal("IfcPlate", plate.Class);
        Assert.Null(plate.Str("exportAs"));
    }

    static JsonObject With(JsonObject o, string key, JsonNode? v) { o[key] = v; return o; }

    [Fact]
    public void The_new_solid_is_created_in_the_phase_given()
    {
        var (f, _, cube) = Cube(phases: true);
        f.Run("phases.assign", new JsonObject { ["ids"] = new JsonArray(cube), ["created"] = "existing" });
        var made = Id(f.Run("studio.extrudeNew", With(Pick(cube, new Vec3(1, 0.5, 0.5), new Vec3(1, 0, 0), 0.6), "phase", "new-construction")));
        Assert.Equal("new-construction", f.Model.Get(made)!.Str("phaseCreated"));
        Assert.Equal("existing", f.Model.Get(cube)!.Str("phaseCreated"));
        // Left out: no phase of its own (it counts as the default phase, as every element drawn does).
        Assert.Null(f.Model.Get(Id(f.Run("studio.extrudeNew", Pick(cube, new Vec3(0, 0.5, 0.5), new Vec3(-1, 0, 0), 0.2))))!.Str("phaseCreated"));
        Assert.Throws<CommandException>(() => f.Run("studio.extrudeNew", With(Pick(cube, new Vec3(0.5, 0, 0.5), new Vec3(0, -1, 0), 0.2), "phase", "nowhere")));
    }

    [Fact]
    public void A_phase_without_the_phases_module_is_refused()
    {
        var (f, _, cube) = Cube();
        Assert.Throws<CommandException>(() => f.Run("studio.extrudeNew", With(Pick(cube, new Vec3(0.5, 0.5, 1), Vec3.UnitZ, 0.2), "phase", "existing")));
    }

    [Fact]
    public void A_region_of_a_face_split_by_a_sketched_line_is_the_part_extruded()
    {
        var (f, _, cube) = Cube();
        // A line across the top, sketched on the face (decision 375): x = 0.25 splits it.
        f.Run("studio.onFace", new JsonObject { ["id"] = cube, ["point"] = J3(0.5, 0.5, 1), ["normal"] = J3(0, 0, 1), ["open"] = true, ["outline"] = new JsonArray(J3(0.25, 0, 1), J3(0.25, 1, 1)) });
        var made = Id(f.Run("studio.extrudeNew", Pick(cube, new Vec3(0.1, 0.5, 1), Vec3.UnitZ, 1)));
        Assert.Equal(0.25, Vol(f, made), 6);
        Assert.Equal(1, Vol(f, cube), 6);
    }
}
