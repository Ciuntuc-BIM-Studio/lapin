using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app reports #353 and #355 (decisions 4131–4132): a placed part standing in a wall's opening is not cut by the wall (an
/// opening is a void: the wall's envelope less its openings cuts what ranks under it), one cut away whole says so; a part classed
/// as a window is a window for the fields and standard property sets too, as the IFC export writes it. Since decision 4334 a placed
/// part is cut by the cut order only when asked: the tests that cut one ask through the project's setting.
/// </summary>
public sealed class PartInOpeningTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)?.Parts.Sum(p => Measure.Volume(p.Solid)) ?? 0;

    // A frame-like slab 1.0 wide, 1.2 high and 0.1 deep, standing on xz.
    static JsonObject Frame() => new()
    {
        ["ifcClass"] = "IfcWindow",
        ["params"] = J(new JsonObject { ["key"] = "W", ["default"] = 1.0 }, new JsonObject { ["key"] = "H", ["default"] = 1.2 }, new JsonObject { ["key"] = "D", ["default"] = 0.1 }),
        ["bodies"] = J(new JsonObject { ["name"] = "Frame", ["plane"] = "xz", ["points"] = J(J(0, 0), J("W", 0), J("W", "H"), J(0, "H")), ["depth"] = "D" }),
    };

    static string Place(Fixture f, double x, double y, double z)
    {
        var part = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Window frame", ["def"] = Frame() })!["id"]!;
        return (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(x, y), ["z"] = z })!["id"]!;
    }

    [Fact]
    public void A_part_standing_in_a_wall_opening_keeps_its_body()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        // The opening: 2.4 to 3.6 along the wall, 0.9 to 2.3 up; the part 2.5 to 3.5 and 1.0 to 2.2, within the wall's thickness.
        f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 3.0, ["sill"] = 0.9, ["width"] = 1.2, ["height"] = 1.4 });
        var placed = Place(f, 2.5, -0.05, 1.0);
        var (min, max) = f.Bounds(placed);
        Assert.True(min.Y > -0.1 && max.Y < 0.1, "the part lies within the wall's thickness");
        Assert.Equal(1.0 * 1.2 * 0.1, Vol(f, placed), 6);
        Assert.Null(f.Session.Geometry(placed)!.Diagnostics);
    }

    [Fact]
    public void A_part_half_in_the_opening_is_cut_only_where_the_wall_is()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = 3.0, ["sill"] = 0.9, ["width"] = 1.2, ["height"] = 1.4 });
        // 2.0 to 3.0 along: 0.4 of it (2.0 to 2.4) in the wall's masonry, 0.6 in the opening. Placed parts cut by the cut order only
        // when asked (decision 4334): the project asks here.
        f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
        var placed = Place(f, 2.0, -0.05, 1.0);
        Assert.Equal(0.6 * 1.2 * 0.1, Vol(f, placed), 6);
    }

    [Fact]
    public void A_part_cut_away_whole_says_so()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
        var placed = Place(f, 2.5, -0.05, 1.0);
        Assert.Equal(0, Vol(f, placed), 9);
        Assert.Contains(f.Session.Geometry(placed)!.Diagnostics ?? [], d => d.Contains("cut order", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_part_classed_as_a_window_offers_the_window_standard_set()
    {
        var f = F();
        var placed = Place(f, 10, 0, 0);
        Assert.Equal("IfcWindow", IfcReclass.WrittenClass(f.Model, f.Model.Get(placed)!));
        var fields = f.Session.Query("params.fields", new JsonObject { ["id"] = placed })!.AsArray().Select(x => (string?)x!["field"]).ToList();
        Assert.Contains("Pset_WindowCommon.FireRating", fields);
        Assert.DoesNotContain(fields, x => x != null && x.StartsWith("Pset_BuildingElementProxyCommon", StringComparison.Ordinal));
        // So does the catalogue of a schedule's or a formula's fields, and setClass to the same class keeps it.
        f.Run("studio.setClass", new JsonObject { ["id"] = placed, ["class"] = "IfcWindow" });
        Assert.Equal("IfcWindow", IfcReclass.WrittenClass(f.Model, f.Model.Get(placed)!));
        var again = f.Session.Query("params.fields", new JsonObject { ["id"] = placed })!.AsArray().Select(x => (string?)x!["field"]).ToList();
        Assert.Contains("Pset_WindowCommon.FireRating", again);
    }

    [Fact]
    public void A_part_classed_as_a_window_is_written_with_its_overall_size()
    {
        // In-app report #384 (3): a Studio part written as an IfcWindow, with no type or opening to size it, has its body's size.
        var f = F();
        var placed = Place(f, 10, 0, 0);
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "part-window.ifc", new IfcExportOptions());
        var window = StepFile.Read(ms.ToArray()).OfType("IFCWINDOW").Single();
        Assert.Equal(1.2, Convert.ToDouble(window[8], System.Globalization.CultureInfo.InvariantCulture), 6);
        Assert.Equal(1.0, Convert.ToDouble(window[9], System.Globalization.CultureInfo.InvariantCulture), 6);
    }
}
