using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Group Manager (in-app report #269): a group shown, grey or hidden for the whole project, and a view's own display of it
/// over the project's; named groups listed before the numbered ones.
/// </summary>
public class GroupDisplayTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray Ids(params string[] ids) => [.. ids.Select(x => (JsonNode)x)];

    static JsonObject Drawing(Fixture f, string view) => (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static HashSet<string> Shown(Fixture f, string view) => [.. Drawing(f, view)["marks"]!.AsArray().Select(m => (string)m!["id"]!)];

    [Fact]
    public void A_group_hidden_or_grey_in_the_project_is_so_in_every_view_and_in_3d()
    {
        var f = F();
        var (a, b, c) = (f.Wall(0, 0, 4, 0), f.Wall(4, 0, 4, 3), f.Wall(10, 0, 14, 0));
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(a, b), ["name"] = "Trees" })!["id"]!;
        var plan = "plan:" + f.Storey;
        Assert.Contains(a, Shown(f, plan));

        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "hidden" });
        Assert.Equal("hidden", f.Model.Get(g)!.Str(GroupDisplay.Key));
        var shown = Shown(f, plan);
        Assert.DoesNotContain(a, shown);
        Assert.DoesNotContain(b, shown);
        Assert.Contains(c, shown);
        var looks = (JsonObject)f.Session.Query("view.looks3d", new JsonObject())!;
        Assert.True((bool)looks[a]!["hidden"]!);

        // Grey: drawn in the halftone grey, its 3D faces see-through.
        f.Run("group.setDisplay", new JsonObject { ["ids"] = Ids(g), ["display"] = "grey" });
        Assert.Contains(a, Shown(f, plan));
        var pens = Drawing(f, plan)["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string?)p["layer"] == "CUT").ToList();
        Assert.Contains(pens, p => (string?)p["stroke"] == Halftones.ColorOf(f.Model));
        looks = (JsonObject)f.Session.Query("view.looks3d", new JsonObject())!;
        Assert.NotNull(looks[a]?["opacity"]);
        Assert.Null(looks[c]);

        // Visible again: the key goes. One undo step each.
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "visible" });
        Assert.Null(f.Model.Get(g)!.Str(GroupDisplay.Key));
        f.Session.Undo();
        Assert.Equal("grey", f.Model.Get(g)!.Str(GroupDisplay.Key));
        Assert.Throws<CommandException>(() => f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "pink" }));
        Assert.Throws<CommandException>(() => f.Run("group.setDisplay", new JsonObject { ["id"] = a, ["display"] = "hidden" }));
    }

    [Fact]
    public void A_view_keeps_its_own_display_over_the_project_and_follows_it_again_when_cleared()
    {
        var f = F();
        var (a, b) = (f.Wall(0, 0, 4, 0), f.Wall(10, 0, 14, 0));
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(a) })!["id"]!;
        var plan = "plan:" + f.Storey;
        // The default plan becomes the level's plan view to keep it.
        var own = (string)f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "hidden", ["viewId"] = plan })!["id"]!;
        Assert.NotEqual(plan, own);
        Assert.Equal("hidden", GroupDisplay.InView(f.Model.Get(own)!, g));
        Assert.DoesNotContain(a, Shown(f, own));
        // Another plan of the level follows the project: shown there.
        var other = (string)f.Run("view.duplicate", new JsonObject { ["id"] = own })!["id"]!;
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["viewId"] = other, ["display"] = null });
        Assert.Contains(a, Shown(f, other));
        // Hidden in the project, but this view says visible: shown here, hidden elsewhere.
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "visible", ["viewId"] = own });
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "hidden" });
        Assert.Contains(a, Shown(f, own));
        Assert.DoesNotContain(a, Shown(f, other));
        Assert.Contains(b, Shown(f, other));
        // Cleared: it follows the project again.
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = null, ["viewId"] = own });
        Assert.Null(f.Model.Get(own)!.Attrs[GroupDisplay.ViewKey]);
        Assert.DoesNotContain(a, Shown(f, own));
        // The project's 3D view keeps its own too.
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "visible", ["viewId"] = GraphicsSets.View3d });
        var looks = (JsonObject)f.Session.Query("view.looks3d", new JsonObject())!;
        Assert.Null(looks[a]);
    }

    [Fact]
    public void A_grouped_drafted_line_hides_and_greys_with_its_group()
    {
        var f = F();
        f.Wall(0, 0, 4, 0);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = new JsonArray(0, 5), ["b"] = new JsonArray(4, 5) } })!["ids"]![0]!;
        var g = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(line), ["name"] = "Sketch" })!["id"]!;
        Assert.Contains(line, Shown(f, plan));
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "hidden", ["viewId"] = plan });
        Assert.DoesNotContain(line, Shown(f, plan));
        f.Run("group.setDisplay", new JsonObject { ["id"] = g, ["display"] = "grey", ["viewId"] = plan });
        var pen = Drawing(f, plan)["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string?)p["layer"] != "PICK" && (string?)p["layer"] != "CUT").ToList();
        Assert.Contains(pen, p => (string?)p["stroke"] == Halftones.ColorOf(f.Model));
    }

    [Fact]
    public void The_list_puts_named_groups_first_then_the_numbered_ones_in_order()
    {
        var f = F();
        var walls = Enumerable.Range(0, 4).Select(i => f.Wall(i * 5, 0, i * 5 + 4, 0)).ToList();
        var g1 = (string)f.Run("group.create", new JsonObject { ["ids"] = Ids(walls[0]) })!["id"]!;
        f.Run("group.create", new JsonObject { ["ids"] = Ids(walls[1]), ["name"] = "Trees" });
        f.Run("group.create", new JsonObject { ["ids"] = Ids(walls[2]) });
        f.Run("group.create", new JsonObject { ["ids"] = Ids(walls[3]), ["name"] = "Bushes" });
        var rows = f.Session.Query("group.list", new JsonObject { ["viewId"] = "plan:" + f.Storey })!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal(["Bushes", "Trees", "Group 1", "Group 2"], rows.Select(r => (string)r["name"]!));
        Assert.Equal([true, true, false, false], rows.Select(r => (bool)r["named"]!));
        Assert.All(rows, r => Assert.Equal("visible", (string?)r["display"]));
        Assert.All(rows, r => Assert.Null(r["viewDisplay"]));
        // Renamed in place, it joins the named ones.
        f.Run("element.rename", new JsonObject { ["id"] = g1, ["name"] = "Furniture" });
        rows = f.Session.Query("group.list", new JsonObject())!.AsArray().OfType<JsonObject>().ToList();
        Assert.Equal(["Bushes", "Furniture", "Trees", "Group 2"], rows.Select(r => (string)r["name"]!));
        Assert.Equal(f.Storey, (string?)rows[0]["storeys"]![0]);
    }
}
