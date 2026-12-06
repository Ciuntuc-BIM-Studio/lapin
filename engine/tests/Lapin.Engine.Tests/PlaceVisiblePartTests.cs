using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum chat, Akani 06.12.2026, point 10 (decision 1305): the part of a view zoomed to on the screen placed on a sheet, cropped
/// to it: the region made a named boundary of the view and placed as it in one undo step, the view on a sheet already or not.
/// </summary>
public class PlaceVisiblePartTests
{
    static JsonObject Region(double x0, double y0, double x1, double y1) => new() { ["a"] = new JsonArray(x0, y0), ["b"] = new JsonArray(x1, y1) };

    [Fact]
    public void The_visible_part_goes_on_a_sheet_as_a_boundary_of_its_view_in_one_step()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Wall(0, 0, 20, 0);
        f.Wall(20, 0, 20, 12);
        var plan = "plan:" + f.Storey;
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "Plans", ["paper"] = "A1" })!["id"]!;
        // The whole plan on the sheet first; the part shown can still go on it (or another), as a boundary.
        f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan });
        var before = f.Model.OfClass(ViewBoundaries.Class).Count();
        var r = f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = plan, ["region"] = Region(18, -1, 22, 4) })!;
        var boundary = Assert.Single(f.Model.OfClass(ViewBoundaries.Class));
        Assert.Equal(before + 1, f.Model.OfClass(ViewBoundaries.Class).Count());
        Assert.Equal((new Lapin.Geometry.Vec2(18, -1), new Lapin.Geometry.Vec2(22, 4)), ViewBoundaries.Box(boundary));
        var vps = Sheets.Viewports(f.Model.Get(sheet)!);
        Assert.Equal(2, vps.Count);
        var placed = vps.Single(v => v.Id == (string)r["viewportId"]!);
        Assert.Equal(boundary.Id, placed.Boundary);
        // Its box on the paper is the region at the view's scale (1:100: 4 m × 5 m is 40 × 50 mm).
        var pl = Sheets.Place(f.Session.Reader, f.Model.Get(sheet)!).Single(p => p.Viewport.Id == placed.Id);
        Assert.Equal(40, pl.X1 - pl.X0, 6);
        Assert.Equal(50, pl.Y1 - pl.Y0, 6);
        // One undo takes the viewport and the boundary away together.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(ViewBoundaries.Class));
        Assert.Single(Sheets.Viewports(f.Model.Get(sheet)!));
    }

    [Fact]
    public void A_new_sheet_with_the_visible_part_and_a_region_too_small_is_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Wall(0, 0, 10, 0);
        var plan = "plan:" + f.Storey;
        var made = f.Run("sheet.create", new JsonObject { ["name"] = "Detail", ["paper"] = "A3", ["viewId"] = plan, ["region"] = Region(0, -2, 6, 2) })!;
        var vp = Assert.Single(Sheets.Viewports(f.Model.Get((string)made["id"]!)!));
        Assert.NotNull(vp.Boundary);
        Assert.Throws<CommandException>(() => f.Run("sheet.addViewport", new JsonObject { ["id"] = (string)made["id"]!, ["viewId"] = plan, ["region"] = Region(0, 0, 0.01, 0.01) }));
    }
}
