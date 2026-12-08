using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall type's assembly data (forum topics 411 and 412, decision 1670): U-value, Rw, fire rating, vapour control and rows of the
/// user's own as free text on the type, a wall's own value over it; tags and schedules read them; an empty U-value is the one worked
/// out from the layers; IFC takes the fire rating and a numeric U into Pset_WallCommon, Rw as its AcousticRating, the rest in Lapin_Wall.
/// </summary>
public sealed class WallDataTests
{
    static Fixture F() => new(new ArchitectureModule());

    static (Fixture F, string Type, string Wall, string Other) Walls()
    {
        var f = F();
        var type = f.Type("Party wall", ("Plaster", 0.015, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        return (f, type, f.Wall(0, 0, 6, 0, type), f.Wall(0, 3, 6, 3, type));
    }

    static string Export(Fixture f)
    {
        var path = Path.Combine(Path.GetTempPath(), $"wall-data-{Guid.NewGuid():N}.ifc");
        try { IfcExport.Write(f.Session, path); return File.ReadAllText(path); }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_data_is_free_text_on_the_type_with_a_walls_own_over_it()
    {
        var (f, type, wall, other) = Walls();
        f.Run("architecture.setWallData", new JsonObject
        {
            ["typeId"] = type,
            ["data"] = new JsonObject { ["rw"] = "52 dB", ["fireRating"] = "REI 90", ["vapourControl"] = "none" },
            ["extras"] = new JsonArray(new JsonObject { ["name"] = "Reaction to fire", ["value"] = "A1" }),
        });
        var ps = ((JsonArray)f.Model.Get(type)!.Attrs["params"]!).OfType<JsonObject>().ToList();
        Assert.Equal(4, ps.Count);
        Assert.Equal("Pset_WallCommon", (string)ps.Single(p => (string)p["name"]! == "FireRating")["pset"]!);
        Assert.All(ps.Where(p => (string)p["name"]! != "FireRating"), p => Assert.Equal("Lapin_Wall", (string)p["pset"]!));
        string Tag(string id, string field) => TagText.Value(f.Model, f.Model.Get(id)!, field);
        Assert.Equal("52 dB", Tag(wall, "Rw"));
        Assert.Equal("REI 90", Tag(wall, "Fire rating"));
        Assert.Equal("A1", Tag(other, "Reaction to fire"));
        // The built-in Acoustic rating tag reads Rw.
        Assert.Equal("52 dB", Tag(wall, "AcousticRating"));
        // One wall's own value wins; empty, it falls back to the type's.
        f.Run("architecture.setWallData", new JsonObject { ["ids"] = new JsonArray(wall), ["data"] = new JsonObject { ["fireRating"] = "REI 120" } });
        Assert.Equal("REI 120", Tag(wall, "Fire rating"));
        Assert.Equal("REI 90", Tag(other, "Fire rating"));
        f.Run("architecture.setWallData", new JsonObject { ["ids"] = new JsonArray(wall), ["data"] = new JsonObject { ["fireRating"] = "" } });
        Assert.Equal("REI 90", Tag(wall, "Fire rating"));
        // A fixed field is not an extra; walls only; one undo step.
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallData", new JsonObject { ["typeId"] = type, ["extras"] = new JsonArray(new JsonObject { ["name"] = "rw", ["value"] = "1" }) }));
        Assert.Throws<CommandException>(() => f.Run("architecture.setWallData", new JsonObject { ["typeId"] = wall, ["data"] = new JsonObject { ["rw"] = "1" } }));
        f.Session.Undo();
        Assert.Equal("REI 120", Tag(wall, "Fire rating"));
    }

    [Fact]
    public void An_empty_u_value_is_the_worked_out_one_and_a_typed_one_wins()
    {
        var (f, type, wall, other) = Walls();
        var worked = Thermal.Of(f.Model, f.Model.Get(wall)!)!.U!.Value;
        string Tag(string id, string field) => TagText.Value(f.Model, f.Model.Get(id)!, field);
        // Nothing typed: {U-value} is the layers' value (the derived UValue).
        Assert.Equal(Tag(wall, "UValue"), Tag(wall, "U-value"));
        f.Run("architecture.setWallData", new JsonObject { ["typeId"] = type, ["data"] = new JsonObject { ["uValue"] = "0,24 W/m²K" } });
        Assert.Equal("0,24 W/m²K", Tag(wall, "U-value"));
        Assert.Equal(0.24, Thermal.Typed(f.Model, f.Model.Get(wall)!));
        Assert.Equal("0.24", Tag(wall, "ThermalTransmittance"));
        // A measured value on one wall wins over its type's.
        f.Run("architecture.setWallData", new JsonObject { ["ids"] = new JsonArray(other), ["data"] = new JsonObject { ["uValue"] = "0.31" } });
        Assert.Equal(0.31, Thermal.Typed(f.Model, f.Model.Get(other)!));
        Assert.Equal(0.24, Thermal.Typed(f.Model, f.Model.Get(wall)!));
        // The worked-out value stays what the layers give.
        Assert.Equal(worked, Thermal.Of(f.Model, f.Model.Get(wall)!)!.U!.Value, 9);
    }

    [Fact]
    public void A_field_schedule_of_walls_shows_the_data()
    {
        var (f, type, _, _) = Walls();
        f.Run("architecture.setWallData", new JsonObject { ["typeId"] = type, ["data"] = new JsonObject { ["rw"] = "52 dB", ["fireRating"] = "REI 90" } });
        var id = (string)f.Run("architecture.createSchedule", new JsonObject
        {
            ["kind"] = "fields", ["name"] = "Wall data",
            ["fields"] = new JsonObject
            {
                ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcWall") },
                ["columns"] = new JsonArray(new JsonObject { ["field"] = "type" }, new JsonObject { ["field"] = "Rw" }, new JsonObject { ["field"] = "Fire rating" }),
            },
        })!["id"]!;
        var g = new FieldSchedule().Grid(f.Session.Reader, f.Model.Get(id)!);
        Assert.Contains(g.Rows, r => r[0] == "Party wall" && r[1] == "52 dB" && r[2] == "REI 90");
    }

    [Fact]
    public void Ifc_takes_the_fire_rating_a_numeric_u_and_rw_into_the_common_set_and_the_rest_into_Lapin_Wall()
    {
        var (f, type, wall, _) = Walls();
        f.Run("architecture.setWallData", new JsonObject
        {
            ["typeId"] = type,
            ["data"] = new JsonObject { ["uValue"] = "0,24", ["rw"] = "Rw 52 dB", ["fireRating"] = "REI 90", ["vapourControl"] = "sd 100 m inside" },
        });
        var text = Export(f);
        Assert.Contains("'Pset_WallCommon'", text);
        Assert.Contains("'FireRating'", text);
        Assert.Contains("REI 90", text);
        Assert.Contains("'ThermalTransmittance',$,IFCTHERMALTRANSMITTANCEMEASURE(0.24)", text);
        Assert.Contains("'AcousticRating',$,IFCLABEL('Rw 52 dB')", text);
        Assert.Contains("'Lapin_Wall'", text);
        Assert.Contains("sd 100 m inside", text);
        Assert.DoesNotContain("'Pset_Lapin", text);
        // A U-value that is no number: the worked-out one is written, the text kept in Lapin_Wall.
        f.Run("architecture.setWallData", new JsonObject { ["typeId"] = type, ["data"] = new JsonObject { ["uValue"] = "see the report" } });
        var u = Math.Round(Thermal.Of(f.Model, f.Model.Get(wall)!)!.U!.Value, 4);
        text = Export(f);
        Assert.Contains($"IFCTHERMALTRANSMITTANCEMEASURE({u.ToString(System.Globalization.CultureInfo.InvariantCulture)})", text);
        Assert.Contains("see the report", text);
    }
}
