using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// GitHub issues #196 and #197 (decisions 1610–1611): File → Export IFC lists every storey, an empty one unticked, and a storey
/// not chosen is not written, nor what stands on it (its walls, a door by its wall's storey, its spaces), the grids going on the
/// lowest storey written; Export selected objects reads the same IFC options as Export IFC (one reading, IfcExportOptions.From).
/// </summary>
public sealed class IfcExportStoreysTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-ifc-storeys").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static JsonObject Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        var o = (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
        if (o["error"] is { } err) throw new InvalidOperationException((string)err!);
        return (JsonObject)o["result"]!;
    }

    static JsonArray Rect(double x0, double y0, double x1, double y1) =>
        new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    [Fact]
    public void Every_storey_is_listed_an_empty_one_unticked_and_one_not_chosen_is_not_written()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var ground = f.Storey;
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 });
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 })!["id"]!;
        f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 });
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = first, ["points"] = Rect(0, 0, 6, 4) });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = 0, ["y1"] = -1, ["x2"] = 0, ["y2"] = 5 });
        f.Run("drafting.addAxis", new JsonObject { ["x1"] = -1, ["y1"] = 0, ["x2"] = 7, ["y2"] = 0 });
        var foundations = (string)f.Run("storey.create", new JsonObject { ["name"] = "Foundations", ["elevation"] = -1.5 })!["id"]!;

        // The survey lists the three, the empty one with no element and unticked.
        var storeys = ModelSurvey.Of(f.Session)["storeys"]!.AsArray().OfType<JsonObject>().ToDictionary(s => (string)s["id"]!);
        Assert.Equal(3, storeys.Count);
        Assert.Equal(0, (int)storeys[foundations]["count"]!);
        Assert.True((bool)storeys[foundations]["off"]!);
        Assert.Null(storeys[ground]["off"]);
        Assert.Equal(2, (int)storeys[ground]["count"]!);

        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        StepFile Export(string name, JsonObject p)
        {
            var path = Path.Combine(_dir, name);
            p["path"] = path;
            Call(d, "project.exportIfc", p);
            return StepFile.Read(path);
        }
        static List<string?> Names(StepFile s, string type) => s.OfType(type).Select(e => (string?)e[2]).ToList();

        // Nothing chosen: every storey, as before.
        Assert.Equal(3, Export("all.ifc", new JsonObject()).OfType("IFCBUILDINGSTOREY").Count());
        // As the dialog sends it: the empty storey left out of the file, the rest as before.
        var two = Export("two.ifc", new JsonObject { ["storeys"] = new JsonArray(ground, first) });
        Assert.Equal(["Ground floor", "First floor"], Names(two, "IFCBUILDINGSTOREY").Order().Reverse());
        Assert.DoesNotContain(foundations, File.ReadAllText(Path.Combine(_dir, "two.ifc")));
        Assert.Equal(2, two.OfType("IFCWALL").Count());
        Assert.Single(two.OfType("IFCDOOR"));
        Assert.Single(two.OfType("IFCGRID"));
        // The ground floor alone: the first floor and what stands on it not written; the grid on the ground floor.
        var one = Export("one.ifc", new JsonObject { ["storeys"] = new JsonArray(ground) });
        Assert.Equal(["Ground floor"], Names(one, "IFCBUILDINGSTOREY"));
        Assert.Single(one.OfType("IFCWALL"));
        Assert.Single(one.OfType("IFCDOOR"));
        Assert.Empty(one.OfType("IFCSLAB"));
        Assert.Single(one.OfType("IFCGRID"));
        // Every relationship refers to what the file holds.
        foreach (var rel in one.OfType("IFCRELCONTAINEDINSPATIALSTRUCTURE"))
            Assert.Equal(ground, (string?)one.Get(rel[5])![0]);
        // The first floor alone: the door goes with its wall's storey, out.
        var upper = Export("upper.ifc", new JsonObject { ["storeys"] = new JsonArray(first) });
        Assert.Equal(["First floor"], Names(upper, "IFCBUILDINGSTOREY"));
        Assert.Empty(upper.OfType("IFCDOOR"));
        Assert.Single(upper.OfType("IFCSLAB"));
        Assert.Single(upper.OfType("IFCGRID"));
    }

    [Fact]
    public void Export_selected_objects_takes_the_options_of_export_ifc()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 6, 0);
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(0, 0, 10, 6), ["style"] = "ro_saxon" })!["id"]!;
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        StepFile Export(string name, JsonObject p)
        {
            var path = Path.Combine(_dir, name);
            p["ids"] = new JsonArray(wall, roof);
            p["path"] = path;
            Call(d, "project.exportSelection", p);
            return StepFile.Read(path);
        }
        static int RoofSlabs(StepFile s) => s.OfType("IFCSLAB").Count(x => x[8] is StepEnum { Value: "ROOF" });

        // As before: one covering, no owner history.
        var plain = Export("plain.ifc", new JsonObject());
        Assert.Equal(1, RoofSlabs(plain));
        Assert.Empty(plain.OfType("IFCOWNERHISTORY"));
        // The options of Export IFC: one slab per slope, an owner history; the kinds and storeys of the whole export do not apply.
        var chosen = Export("chosen.ifc", new JsonObject { ["roofSlopes"] = true, ["ownerHistory"] = true, ["storeys"] = new JsonArray(), ["kinds"] = new JsonArray() });
        Assert.True(RoofSlabs(chosen) > 1);
        Assert.Single(chosen.OfType("IFCOWNERHISTORY"));
        Assert.Single(chosen.OfType("IFCWALL"));
        Assert.Single(chosen.OfType("IFCBUILDINGSTOREY"));
        // The same as the whole project's export with those options.
        var options = IfcExportOptions.From(f.Session, new JsonObject { ["roofSlopes"] = true, ["floorBody"] = true, ["floorBodyEdgeBeams"] = true, ["typePropertiesOnOccurrences"] = true, ["mirroredSameType"] = true, ["lintelBeams"] = true, ["ownerHistory"] = false });
        Assert.True(options.RoofSlopes && options.FloorBody && options.FloorBodyEdgeBeams && options.TypePropertiesOnOccurrences && options.MirroredSameType && options.LintelBeams);
        Assert.False(options.OwnerHistory);
        Assert.Null(options.Storeys);
        Assert.Null(IfcExportOptions.From(f.Session, new JsonObject()).OwnerHistory);
    }
}
