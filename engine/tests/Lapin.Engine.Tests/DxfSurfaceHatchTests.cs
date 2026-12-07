using System.Text.Json.Nodes;
using Lapin.Drawing.Import;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The hatches a view's own code lays as native DXF HATCH when the profile keeps hatches (forum topic 361, decision 1521): a floor
/// seen from above (FLOOR-HATCH) and a room's floor finish (FINISH-HATCH) as one HATCH with the pattern's line families; the
/// classic DXF keeps them as lines.
/// </summary>
public sealed class DxfSurfaceHatchTests
{
    static (Fixture F, string Plan) Floored()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Parquet on concrete",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Parquet", ["thickness"] = 0.02, ["core"] = false },
                new JsonObject { ["material"] = "Concrete", ["thickness"] = 0.18, ["core"] = true }),
        })!["id"]!;
        f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = f.Storey, ["typeId"] = type,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)),
        });
        foreach (var (name, hatch) in new[] { ("Parquet", (JsonNode?)"LINES45"), ("Concrete", null) })
            f.Run("material.update", new JsonObject { ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == name).Id, ["elevation"] = new JsonObject { ["hatch"] = hatch } });
        var brick = f.Type("Brick", ("Brick", 0.25, true));
        foreach (var ((x1, y1), (x2, y2)) in new[] { ((0.0, 2.0), (0.0, 4.0)), ((0.0, 4.0), (2.0, 4.0)), ((2.0, 4.0), (2.0, 2.0)), ((2.0, 2.0), (0.0, 2.0)) })
            f.Wall(x1, y1, x2, y2, brick, height: 3);
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 3 })!["id"]!;
        f.Run("architecture.applyRoomFinish", new JsonObject
        {
            ["roomId"] = room, ["typeId"] = (string)f.Run("architecture.roomFinishTypeFromLibrary", new JsonObject { ["name"] = "Bathroom" })!["id"]!,
        });
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        return (f, plan);
    }

    static DxfDocument Read(Fixture f, string plan, string? profile) => DxfReader.Read(Views.Dxf(f.Session.Reader, Views.Find(f.Model, plan)!, "internal", profile));

    [Fact]
    public void Floor_and_finish_hatches_are_HATCH_entities_in_a_profile_that_keeps_hatches()
    {
        var (f, plan) = Floored();
        var doc = Read(f, plan, "clean-plot");
        Assert.Contains(doc.Entities.OfType<DxfHatch>(), h => h.Layer == SurfaceHatches.FloorLayer && h.Pattern == "LINES45" && h.Definition.Count > 0);
        Assert.Contains(doc.Entities.OfType<DxfHatch>(), h => h.Layer == Lapin.Architecture.Rooms.FinishLayer && !h.Solid);
        Assert.DoesNotContain(doc.Entities, e => e is DxfLine && e.Layer is SurfaceHatches.FloorLayer or Lapin.Architecture.Rooms.FinishLayer);
        // Classic: lines, no HATCH there.
        var classic = Read(f, plan, null);
        Assert.Contains(classic.Entities, e => e is DxfLine && e.Layer == SurfaceHatches.FloorLayer);
        Assert.DoesNotContain(classic.Entities, e => e is DxfHatch && e.Layer is SurfaceHatches.FloorLayer or Lapin.Architecture.Rooms.FinishLayer);
    }
}
