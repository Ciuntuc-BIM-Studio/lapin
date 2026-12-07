using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drawing.Import;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// WBLOCK (in-app report #238, decisions 1212–1213): the objects selected as a file of their own, IFC by default or DXF, with
/// what they need (a wall's doors, their types, materials and storeys) and nothing else; the name suggested numbered in the folder.
/// </summary>
public class SelectionExportTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-wblock").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static string Text(byte[] b) => Encoding.UTF8.GetString(b);
    static List<string> Ids(string ifc, string cls) =>
        Regex.Matches(ifc, $"=IFC{cls}\\('([^']+)'").Select(x => x.Groups[1].Value).ToList();

    [Fact]
    public void A_wall_goes_with_its_door_type_material_and_storey_and_nothing_else()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var brick = f.Type("Brick 25", ("Brick", 0.25, true));
        var stone = f.Type("Stone 40", ("Unused stone", 0.4, true));
        var wall = f.Wall(0, 0, 6, 0, brick);
        var other = f.Wall(0, 3, 6, 3, stone);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 1 });
        f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 });

        var (bytes, r) = SelectionExport.Bytes(f.Session, [wall], "ifc", "House_Export_001.ifc");
        var ifc = Text(bytes);
        Assert.Equal("ifc", r.Format);
        Assert.Equal(1, r.Selected);
        Assert.Equal(2, r.Elements);
        // The wall with its GlobalId, its door filling its opening; the other wall, the column and the empty storey left out.
        Assert.Equal([wall], Ids(ifc, "WALL"));
        Assert.Equal([door], Ids(ifc, "DOOR"));
        Assert.Contains("=IFCOPENINGELEMENT(", ifc);
        Assert.Contains("=IFCRELFILLSELEMENT(", ifc);
        Assert.DoesNotContain(other, ifc);
        Assert.DoesNotContain("=IFCCOLUMN(", ifc);
        Assert.Single(Ids(ifc, "BUILDINGSTOREY"));
        Assert.Contains(f.Storey, ifc);
        // Its type and material; the other wall's material, used by nothing exported, not.
        Assert.Contains("=IFCWALLTYPE(", ifc);
        Assert.Contains("'Brick'", ifc);
        Assert.DoesNotContain("Unused stone", ifc);
        Assert.Contains("=IFCPROJECT(", ifc);
        Assert.Contains("=IFCSITE(", ifc);
        Assert.Contains("=IFCBUILDING(", ifc);
        Assert.Contains("FILE_NAME('House_Export_001.ifc'", ifc);

        // Opened again, a project of its own: the same GlobalIds.
        var path = Path.Combine(_dir, "House_Export_001.ifc");
        File.WriteAllBytes(path, bytes);
        var back = new Fixture(new ArchitectureModule(), new StructureModule());
        IfcImport.Run(back.Session, path, null, out _);
        Assert.NotNull(back.Model.Get(wall));
        Assert.NotNull(back.Model.Get(door));
        Assert.Null(back.Model.Get(other));
        Assert.Empty(back.Model.OfClass(IfcClass.Column));
        // The project itself is as it was: no element added or changed by the export.
        Assert.NotNull(f.Model.Get(other));
    }

    [Fact]
    public void A_door_without_its_wall_goes_alone_and_the_file_says_so()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 })!["id"]!;
        var (bytes, r) = SelectionExport.Bytes(f.Session, [door], "ifc", "door.ifc");
        var ifc = Text(bytes);
        Assert.Equal([door], Ids(ifc, "DOOR"));
        Assert.Empty(Ids(ifc, "WALL"));
        Assert.DoesNotContain("=IFCOPENINGELEMENT(", ifc);
        Assert.Contains(r.Notes, n => n.Contains("without its wall"));
        // The door's storey is its wall's.
        Assert.Single(Ids(ifc, "BUILDINGSTOREY"));
    }

    [Fact]
    public void Only_the_storeys_the_selection_stands_on()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 });
        var first = Spatial.Storeys(f.Model).Single(s => s.Name == "First floor").Id;
        var low = f.Wall(0, 0, 4, 0);
        var up = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 0, ["y1"] = 0, ["x2"] = 4, ["y2"] = 0 })!["id"]!;
        var (bytes, _) = SelectionExport.Bytes(f.Session, [up], "ifc", "up.ifc");
        var ifc = Text(bytes);
        Assert.Equal([first], Ids(ifc, "BUILDINGSTOREY"));
        Assert.Equal([up], Ids(ifc, "WALL"));
        Assert.DoesNotContain(low, ifc);
    }

    [Fact]
    public void Nothing_selected_or_nothing_of_the_model_is_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        Assert.Throws<CommandException>(() => SelectionExport.Bytes(f.Session, [], "ifc", "x.ifc"));
        Assert.Throws<CommandException>(() => SelectionExport.Bytes(f.Session, ["no-such-id"], "ifc", "x.ifc"));
        Assert.Throws<CommandException>(() => SelectionExport.Bytes(f.Session, [f.Wall(0, 0, 4, 0)], "dwg", "x.dwg"));
    }

    [Fact]
    public void A_dxf_has_the_bodies_as_3d_faces_on_a_layer_per_class()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var wall = f.Wall(0, 0, 6, 0, height: 2.8);
        f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 2 });
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 2 });
        var (bytes, r) = SelectionExport.Bytes(f.Session, [wall], "dxf", "House_Export_002.dxf");
        Assert.Equal("dxf", r.Format);
        Assert.Equal(2, r.Elements);
        var doc = DxfReader.Read(bytes);
        Assert.Equal(4, doc.Units);
        Assert.True(doc.Layers.ContainsKey("IfcWall"));
        Assert.True(doc.Layers.ContainsKey("IfcDoor"));
        Assert.False(doc.Layers.ContainsKey("IfcColumn"));
        var faces = doc.Entities.OfType<DxfSurface>().ToList();
        Assert.NotEmpty(faces);
        Assert.All(faces, s => Assert.Equal(DxfSurface.Face3d, s.Kind));
        Assert.Equal(["IfcDoor", "IfcWall"], faces.Select(s => s.Layer).Distinct().Order(StringComparer.Ordinal));
        // In millimetres, z up: the wall runs 6000 mm along x and stands 2800 mm high.
        var wallPts = faces.Where(s => s.Layer == "IfcWall").SelectMany(s => s.Vertices).ToList();
        Assert.Equal(6000, wallPts.Max(p => p.X) - wallPts.Min(p => p.X), 0);
        Assert.Equal(2800, wallPts.Max(p => p.Z) - wallPts.Min(p => p.Z), 0);
    }

    [Fact]
    public void The_name_is_the_project_and_the_next_free_number_in_the_folder()
    {
        Assert.Equal("House_Export_001.ifc", SelectionExport.SuggestName("House", _dir, "ifc"));
        Assert.Equal("House_Export_001.dxf", SelectionExport.SuggestName("House", null, "dxf"));
        File.WriteAllText(Path.Combine(_dir, "House_Export_001.ifc"), "");
        File.WriteAllText(Path.Combine(_dir, "House_Export_004.dxf"), "");
        File.WriteAllText(Path.Combine(_dir, "Other_Export_009.ifc"), "");
        // IFC and DXF counted together, another project's left alone.
        Assert.Equal("House_Export_005.ifc", SelectionExport.SuggestName("House", _dir, "ifc"));
        Assert.Equal("House_Export_005.dxf", SelectionExport.SuggestName("House", _dir, "dxf"));
    }

    [Fact]
    public void The_engine_call_writes_the_file_suggests_the_next_name_and_changes_nothing()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 4, 0);
        var project = Path.Combine(_dir, "House.lapin");
        var dispatcher = new EngineDispatcher(f.Session, PackageFiles.Create());
        JsonObject Call(string method, JsonObject p)
        {
            var (reply, _) = dispatcher.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
            var o = (JsonObject)JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
            if (o["error"] is { } err) throw new InvalidOperationException((string)err!);
            return (JsonObject)o["result"]!;
        }
        Call("project.save", new JsonObject { ["path"] = project });
        var name = Call("project.exportSelectionName", new JsonObject { ["format"] = "dxf" });
        Assert.Equal("House_Export_001.dxf", (string)name["name"]!);
        Assert.Equal(Path.GetDirectoryName(Path.GetFullPath(project)), (string)name["folder"]!);
        var before = f.Session.Model.Entities.Count();
        var r = Call("project.exportSelection", new JsonObject { ["ids"] = new JsonArray(wall), ["path"] = (string)name["path"]! });
        Assert.Equal("dxf", (string)r["format"]!);
        Assert.True(File.Exists((string)name["path"]!));
        // The model did not change (nothing to undo).
        Assert.Equal(before, f.Session.Model.Entities.Count());
        Assert.Equal("House_Export_002.ifc", (string)Call("project.exportSelectionName", new JsonObject { ["format"] = "ifc" })["name"]!);
        // A file already there is not replaced unless asked (decision 1560): the reply says it exists and its bytes stay.
        var path = (string)name["path"]!;
        File.WriteAllText(path, "mine");
        var asked = Call("project.exportSelection", new JsonObject { ["ids"] = new JsonArray(wall), ["path"] = path });
        Assert.True((bool)asked["exists"]!);
        Assert.Equal("mine", File.ReadAllText(path));
        var replaced = Call("project.exportSelection", new JsonObject { ["ids"] = new JsonArray(wall), ["path"] = path, ["overwrite"] = true });
        Assert.Equal("dxf", (string)replaced["format"]!);
        Assert.Null(replaced["exists"]);
        Assert.NotEqual("mine", File.ReadAllText(path));
        // A guest of a shared session gets the bytes, never a path on the host, nor the host's folder.
        Assert.Null(EngineDispatcher.AllowedRemote("project.exportSelection", new JsonObject { ["ids"] = new JsonArray(wall) }, "viewer"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("project.exportSelection", new JsonObject { ["ids"] = new JsonArray(wall), ["path"] = "/tmp/x.ifc" }, "editor"));
        Assert.NotNull(EngineDispatcher.AllowedRemote("project.exportSelectionName", [], "editor"));
    }

    [Fact]
    public void The_whole_project_export_is_as_before_without_a_selection()
    {
        var f = new Fixture(new ArchitectureModule());
        var stone = f.Type("Stone 40", ("Unused stone", 0.4, true));
        f.Wall(0, 0, 4, 0);
        f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3 });
        var (bytes, _) = IfcExport.Bytes(f.Session, "all.ifc");
        var ifc = Text(bytes);
        Assert.Equal(2, Ids(ifc, "BUILDINGSTOREY").Count);
        Assert.Contains("Unused stone", ifc);
        Assert.NotNull(stone);
    }
}
