using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>What the invariant sweep of 28.12.2026 (<see cref="InvariantSweepTests"/>) found, each narrowed to its case.</summary>
public class AuditInvariants20261228Tests
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    [Theory]
    [InlineData("window")]
    [InlineData("wall")]
    public void A_sunshade_goes_with_the_window_or_the_wall_it_is_on(string what)
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var shade = (string)f.Run("architecture.addSunshade", new JsonObject { ["hostId"] = window, ["kind"] = "shutter" })!["id"]!;
        Assert.NotEmpty(f.Session.Geometry(shade)!.Parts);
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(what == "window" ? window : wall) });
        // Before: the sunshade stayed, naming a window that was gone, with nothing built.
        Assert.Null(f.Model.Get(shade));
        f.Session.Undo();
        Assert.Equal(window, f.Model.Get(shade)!.Str("host"));
        Assert.NotEmpty(f.Session.Geometry(shade)!.Parts);
    }

    [Fact]
    public void A_curtain_walls_door_comes_back_from_ifc_in_its_cell()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createCurtainWallType", new JsonObject { ["name"] = "CW", ["spec"] = CurtainSpec.Default.ToJson() })!["id"]!;
        var wall = (string)f.Run("architecture.addCurtainWall", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["height"] = 3 })!["id"]!;
        f.Run("architecture.addCurtainDoor", new JsonObject { ["id"] = wall, ["keys"] = Ids("panel:1:0") });
        var door = f.Model.OfClass(IfcClass.Door).Single().Id;
        var parts = f.Session.Geometry(wall)!.Parts.Select(p => p.Key).ToList();
        Assert.DoesNotContain("panel:1:0", parts);

        var g = new Fixture();
        Lapin.Ifc.IfcImport.Run(g.Session, Lapin.Ifc.IfcExport.Bytes(f.Session, "curtain.ifc").Bytes, "curtain.ifc", null, out _);
        // Before: the door came back with its cell's name but not as a part of its wall, which glazed the cell as well.
        Assert.Equal(wall, g.Model.RelatingOf(door, IfcClass.RelAggregates)?.Id);
        Assert.Equal(parts, g.Session.Geometry(wall)!.Parts.Select(p => p.Key).ToList());
        Assert.Equal(Fixture_Volume(f, door), Fixture_Volume(g, door), 6);
    }

    [Fact]
    public void A_project_parameter_takes_its_number_as_a_number()
    {
        var f = new Fixture();
        // Before: InvalidOperationException from the cast to text, an internal error to a script or an agent.
        f.Run("project.setParameter", new JsonObject { ["key"] = "clear", ["type"] = "number", ["value"] = 2.4 });
        Assert.Equal("2.4", Lapin.Platform.Documents.ProjectInfo.Value(f.Model, "clear"));
        f.Run("project.setParameter", new JsonObject { ["key"] = "fee", ["type"] = "number", ["value"] = "1.5" });
        Assert.Equal("1.5", Lapin.Platform.Documents.ProjectInfo.Value(f.Model, "fee"));
        Assert.Throws<CommandException>(() => f.Run("project.setParameter", new JsonObject { ["key"] = "zone", ["type"] = "text", ["value"] = new JsonArray(1) }));
    }

    static JsonArray Pts(params (double X, double Y)[] p) => new([.. p.Select(q => (JsonNode)new JsonArray(q.X, q.Y))]);

    [Fact(Skip = "Proven, not fixed: a product decision (refuse deleting a system that has runs, delete them with it, or leave them without a system).")]
    public void A_deleted_system_leaves_no_run_naming_it()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Mep.MepModule());
        var system = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = Lapin.Mep.Services.Heating })!["id"]!;
        var run = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = Pts((1, 1), (5, 1)) })!["id"]!;
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(system) });
        // Today: the system goes and the run stays, its systemId naming an element that is gone.
        Assert.True(f.Model.Get(run) == null || f.Model.Get(f.Model.Get(run)!.Str("systemId") ?? "") != null);
    }

    [Fact(Skip = "Proven, not fixed: Lapin's own IFC file read back has no reader for the runs' connections (IfcRelConnectsPorts), so a branch comes back beside its main; it needs an import hook for modules' relationships.")]
    public void A_branch_comes_back_from_ifc_joined_to_its_main()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Mep.MepModule());
        var system = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = Lapin.Mep.Services.Heating })!["id"]!;
        var run = (string)f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = Pts((1, 1), (5, 1)) })!["id"]!;
        f.Run("mep.drawRun", new JsonObject { ["systemId"] = system, ["points"] = Pts((2, 3), (2, 1)), ["end"] = new JsonObject { ["runId"] = run, ["station"] = 1 } });
        var joins = f.Model.Relations.Count(r => r.Class == Lapin.Mep.Runs.Connects);
        Assert.True(joins > 0);

        var g = new Fixture(new ArchitectureModule(), new Lapin.Mep.MepModule());
        Lapin.Ifc.IfcImport.Run(g.Session, Lapin.Ifc.IfcExport.Bytes(f.Session, "runs.ifc").Bytes, "runs.ifc", null, out _);
        // Today: no connection comes back, so the tee is not built and the network is two runs apart.
        Assert.Equal(joins, g.Model.Relations.Count(r => r.Class == Lapin.Mep.Runs.Connects));
    }

    static double Fixture_Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Lapin.Geometry.Measure.Volume(p.Solid));
}
