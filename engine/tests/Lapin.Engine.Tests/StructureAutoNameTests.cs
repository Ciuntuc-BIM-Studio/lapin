using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A structure type made without a name is named after its size in the project's length unit (in-app report #286: a
/// 400 × 400 mm column type was named „Column 40x40”, in centimetres, while walls are named in millimetres).
/// </summary>
public class StructureAutoNameTests
{
    static Fixture Both() => new(new ArchitectureModule(), new StructureModule());

    static JsonObject Rect(double w, double d) => new() { ["kind"] = "rectangle", ["width"] = w, ["depth"] = d };

    static string Column(Fixture f, double w, double d) =>
        f.Model.Get((string)f.Run("structure.createColumnType", new JsonObject { ["section"] = Rect(w, d) })!["id"]!)!.Name;

    static void Units(Fixture f, string unit) => f.Run("standards.options", new JsonObject { ["units"] = unit });

    [Fact]
    public void A_column_type_is_named_in_millimetres_in_a_project_in_millimetres()
    {
        var f = Both();
        Assert.Equal("Column 400×400", Column(f, 0.4, 0.4));
        Units(f, "mm");
        Assert.Equal("Column 250×450", Column(f, 0.25, 0.45));
        // A round column was already named in millimetres.
        var round = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "circle", ["width"] = 0.4, ["depth"] = 0.4 } })!["id"]!;
        Assert.Equal("Column Ø400", f.Model.Get(round)!.Name);
    }

    [Fact]
    public void A_column_type_is_named_in_centimetres_or_metres_when_the_project_is()
    {
        var f = Both();
        Units(f, "cm");
        Assert.Equal("Column 40×40", Column(f, 0.4, 0.4));
        Units(f, "m");
        Assert.Equal("Column 0.4×0.45", Column(f, 0.4, 0.45));
    }

    [Fact]
    public void Beams_piles_and_footings_follow_the_project_unit_too()
    {
        var f = Both();
        var beam = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = Rect(0.25, 0.4) })!["id"]!;
        Assert.Equal("Beam 250×400", f.Model.Get(beam)!.Name);
        var pad = (string)f.Run("structure.createPadType", new JsonObject { ["steps"] = new JsonArray(new JsonObject { ["length"] = 1.5, ["width"] = 1.2, ["height"] = 0.5 }) })!["id"]!;
        Assert.Equal("PF 1500×1200", f.Model.Get(pad)!.Name);
        var strip = (string)f.Run("structure.createStripType", new JsonObject { ["layers"] = new JsonArray(new JsonObject { ["material"] = "Reinforced concrete", ["thickness"] = 0.3, ["core"] = true }) })!["id"]!;
        Assert.Equal("SF 300", f.Model.Get(strip)!.Name);
        var pile = (string)f.Run("structure.createPileType", new JsonObject { ["section"] = Rect(0.3, 0.3), ["length"] = 10 })!["id"]!;
        Assert.Equal("Pile 300×300 L10", f.Model.Get(pile)!.Name);
        Units(f, "cm");
        var beamCm = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = Rect(0.25, 0.4) })!["id"]!;
        Assert.Equal("Beam 25×40", f.Model.Get(beamCm)!.Name);
    }

    [Fact]
    public void A_name_made_in_another_unit_stays_until_the_size_changes_and_is_then_renamed_in_the_project_unit()
    {
        var f = Both();
        Units(f, "cm");
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = Rect(0.4, 0.4) })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0 })!["id"]!;
        Assert.Equal("Column 40×40", f.Model.Get(col)!.Name);
        // The unit changed: nothing is renamed by it.
        Units(f, "mm");
        Assert.Equal("Column 40×40", f.Model.Get(type)!.Name);
        f.Run("structure.updateType", new JsonObject { ["id"] = type, ["material"] = "Glued laminated timber" });
        Assert.Equal("Column 40×40", f.Model.Get(type)!.Name);
        // Its size changed: still named after its size, it takes the new one, in the project's unit, with its columns.
        f.Run("structure.updateType", new JsonObject { ["id"] = type, ["section"] = Rect(0.45, 0.45) });
        Assert.Equal("Column 450×450", f.Model.Get(type)!.Name);
        Assert.Equal("Column 450×450", f.Model.Get(col)!.Name);
    }
}
