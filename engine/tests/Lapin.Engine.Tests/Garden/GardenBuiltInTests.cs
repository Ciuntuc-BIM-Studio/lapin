using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Garden.Tests;

/// <summary>
/// The garden built in (decision 1232), first the extension <c>ro.ciuntucbimstudio.garden</c>: a project saved while the module came
/// in that extension opens in a Lapin that has it built in with its beds, greenhouses and libraries as they were (same module id,
/// classes and attributes, the same GlobalIds), nothing reported absent, and its next save records the module as Lapin's own.
/// </summary>
public class GardenBuiltInTests
{
    static byte[] Save(Session s)
    {
        using var ms = new MemoryStream();
        ProjectPackage.Write(s, ms);
        return ms.ToArray();
    }

    [Fact]
    public void A_project_made_with_the_garden_extension_opens_unchanged_and_is_saved_as_built_in()
    {
        // Made with the extension: the same module, marked as the extension's as the host marks a loaded extension's module.
        var made = new Fixture();
        made.Session.Catalog.MarkExtension("garden", "ro.ciuntucbimstudio.garden", "0.1.0");
        var bed = made.Bed(4, 1.2, "carrot");
        var gh = (string)made.Run("garden.addGreenhouse", new JsonObject { ["type"] = "tunnel-6", ["points"] = Fixture.Pts((0, 0), (20, 0), (0, -6)) })!["id"]!;
        made.Run("garden.setCrop", new JsonObject { ["crop"] = new JsonObject { ["name"] = "Pepper Kapia", ["inRow"] = 0.4 } });
        var bytes = Save(made.Session);
        var read = LapinPackage.Read(new MemoryStream(bytes));
        Assert.Equal(("ro.ciuntucbimstudio.garden", "0.1.0"), (read.Extensions["garden"].Id, read.Extensions["garden"].Version));

        // Opened where the garden is built in.
        var open = new Fixture();
        open.Session.Load(read.Entities, read.Relations, null, read.Classes, read.Extensions);
        Assert.Empty(open.Session.AbsentExtensions());
        Assert.Empty(open.Session.AbsentModules());
        foreach (var id in new[] { bed, gh })
            Assert.True(JsonNode.DeepEquals(made.Get(id).Attrs, open.Get(id).Attrs), id);
        Assert.True(JsonNode.DeepEquals(made.Query("garden.bed", new JsonObject { ["id"] = bed }), open.Query("garden.bed", new JsonObject { ["id"] = bed })));
        Assert.True(JsonNode.DeepEquals(made.Query("garden.greenhouse", new JsonObject { ["id"] = gh }), open.Query("garden.greenhouse", new JsonObject { ["id"] = gh })));
        Assert.Contains(open.Query("garden.crops")!["crops"]!.AsArray(), c => (string?)c!["name"] == "Pepper Kapia");
        // The IFC as the extension wrote it: the bed's, the assembly's and its parts' GlobalIds the same.
        Assert.Equal(GlobalIds(made), GlobalIds(open));

        // Saved again: the module is Lapin's own, no extension named.
        var again = LapinPackage.Read(new MemoryStream(Save(open.Session)));
        Assert.Empty(again.Extensions);
        Assert.Equal(open.Model.OfClass(Greenhouses.Class).Count(), again.Entities.Count(e => e.Class == Greenhouses.Class));
    }

    static string GlobalIds(Fixture f)
    {
        var path = Path.Combine(Path.GetTempPath(), $"lapin-garden-builtin-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path, new IfcExportOptions("IFC4"));
            var step = StepFile.Read(path);
            var ids = new[] { "IFCGEOGRAPHICELEMENT", "IFCELEMENTASSEMBLY", "IFCMEMBER", "IFCCOVERING", "IFCDOOR", "IFCDISCRETEACCESSORY" }
                .SelectMany(t => step.OfType(t).Select(x => $"{t}:{x[0]}")).Order(StringComparer.Ordinal).ToList();
            Assert.True(ids.Count > 20, $"{ids.Count} elements");
            return string.Join(",", ids);
        }
        finally { File.Delete(path); }
    }
}
