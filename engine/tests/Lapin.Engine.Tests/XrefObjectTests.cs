using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A linked DXF as an object of the plan (in-app report #274): Move and Rotate place it again, Copy makes another link of the
/// same file with its own placement, Delete unlinks it, each one undo step; a link placed by the map is not moved, none is
/// mirrored, and the file is never written.
/// </summary>
public class XrefObjectTests
{
    const string Dxf = "0\nSECTION\n2\nHEADER\n9\n$INSUNITS\n70\n4\n0\nENDSEC\n0\nSECTION\n2\nENTITIES\n0\nLINE\n8\nWALLS\n10\n0\n20\n0\n11\n5000\n21\n0\n0\nENDSEC\n0\nEOF";

    static (Fixture F, string Link) Linked()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var id = (string)f.Run("drafting.linkDxf", new JsonObject { ["name"] = "site.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf)), ["viewId"] = plan })!["id"]!;
        return (f, id);
    }

    static double[] Bounds(Fixture f, string id)
    {
        var row = f.Session.Query("drafting.xrefs", new JsonObject { ["storeyId"] = f.Storey })!.AsArray().OfType<JsonObject>().Single(x => (string?)x["id"] == id);
        return [.. row["bounds"]!.AsArray().Select(x => (double)x!)];
    }

    [Fact]
    public void Moved_and_turned_by_the_transform_its_placement_follows_in_one_step()
    {
        var (f, id) = Linked();
        Assert.Equal([0, 0, 5, 0], Bounds(f, id).Select(x => Math.Round(x, 6)));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(2, 3) });
        var p = DxfXrefs.PlacingOf(f.Model.Get(id)!);
        Assert.Equal(2, p.At.X, 9);
        Assert.Equal(3, p.At.Y, 9);
        Assert.Equal([2, 3, 7, 3], Bounds(f, id).Select(x => Math.Round(x, 6)));
        // Turned a quarter round its origin: the line now goes up.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = new JsonArray(2, 3), ["angle"] = 90 });
        Assert.Equal(90, DxfXrefs.PlacingOf(f.Model.Get(id)!).Rotation, 6);
        Assert.Equal([2, 3, 2, 8], Bounds(f, id).Select(x => Math.Round(x, 6)));
        f.Session.Undo();
        Assert.Equal(0, DxfXrefs.PlacingOf(f.Model.Get(id)!).Rotation, 9);
        // Never mirrored.
        Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "mirror", ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(0, 1) }));
    }

    [Fact]
    public void Copied_it_is_another_link_of_the_same_file_and_deleted_it_is_unlinked()
    {
        var (f, id) = Linked();
        f.Run("drafting.updateXref", new JsonObject { ["id"] = id, ["layersOff"] = new JsonArray("TEXT") });
        var made = f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "copy", ["by"] = new JsonArray(10, 0) })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        var copy = Assert.Single(made);
        Assert.NotEqual(id, copy);
        var c = f.Model.Get(copy)!;
        Assert.True(DxfXrefs.Is(c));
        Assert.Equal(f.Model.Get(id)!.Str("key"), c.Str("key"));
        Assert.Contains("TEXT", DxfXrefs.LayersOff(c));
        Assert.Equal([10, 0, 15, 0], Bounds(f, copy).Select(x => Math.Round(x, 6)));
        Assert.Equal([0, 0, 5, 0], Bounds(f, id).Select(x => Math.Round(x, 6)));
        Assert.Equal(2, DxfXrefs.All(f.Model).Count());
        // Deleted: the copy's link goes, the first stays.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(copy) });
        Assert.Null(f.Model.Get(copy));
        Assert.NotNull(f.Model.Get(id));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(copy));
    }

    [Fact]
    public void One_placed_by_the_map_is_not_moved_and_one_is_never_grouped()
    {
        var (f, id) = Linked();
        var link = f.Model.Get(id)!;
        var attrs = link.CloneAttrs();
        var options = (JsonObject)attrs["options"]!;
        options["map"] = true;
        f.Session.Edit("map", e => e.Replace(link.With(attrs: attrs)));
        var ex = Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(1, 0) }));
        Assert.Contains("map", ex.Message);
        var wall = f.Wall(0, 0, 4, 0);
        Assert.Throws<CommandException>(() => f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(id, wall) }));
    }
}
