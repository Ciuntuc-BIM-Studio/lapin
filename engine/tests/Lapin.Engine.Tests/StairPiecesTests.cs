using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Architecture.Stairs;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #213, the rest (an architect; decision 1302): a schedule of the treads and risers to order, by the piece, with
/// their sizes as made (the nosing and the riser finish on the tread board), their finish, how many, and the step numbers the plan
/// writes beside them.
/// </summary>
public class StairPiecesTests
{
    const double T = 0.03, Nose = 0.02, Rt = 0.012, Bed = 0.01;

    static Fixture TwoStoreys()
    {
        var f = new Fixture(new ArchitectureModule());
        f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 });
        return f;
    }

    static string Place(Fixture f, StairSpec spec)
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
    }

    [Fact]
    public void Each_tread_and_riser_as_made_numbered_as_the_plan_numbers_its_steps()
    {
        var f = TwoStoreys();
        var spec = StairSpec.Default() with
        {
            Finish = StairSpec.Default().Finish with { TreadThickness = T, TreadMaterial = "Granite", Nosing = Nose, NosingOnFinish = true, RiserThickness = Rt, RiserMaterial = "Marble", Bed = Bed },
        };
        var id = Place(f, spec);
        var stair = f.Model.Get(id)!;
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        var pieces = StairPieces.Of(f.Model, stair);
        var treads = pieces.Where(p => p.Kind == "tread").ToList();
        var risers = pieces.Where(p => p.Kind == "riser").ToList();
        var flightRisers = r.Flights.Where(fl => fl.Risers >= 2).Sum(fl => fl.Risers);
        Assert.Equal(r.Flights.Sum(fl => Math.Max(0, fl.Risers - 1)), treads.Count);
        Assert.Equal(flightRisers, risers.Count);
        // The tread board: the going, the nosing in front, and back under the next riser's finish to its back face (report #280); the finish thick.
        Assert.All(treads, p => Assert.Equal((r.Width, r.Tread + Nose + Rt, T, "Granite", Nose), (p.Length, p.Depth, p.Thickness, p.Material, p.Nosing)));
        // The riser finish: the riser less the tread finish high, its own material.
        Assert.All(risers, p => Assert.Equal((r.RiserHeight - T, Rt, "Marble"), (p.Depth, p.Thickness, p.Material)));
        // The plan's step numbers: riser i of the stair and the tread on it, 1 to n.
        Assert.Equal(Enumerable.Range(1, r.Risers - 1), treads.Select(p => p.Step).Order());
        Assert.Equal(Enumerable.Range(1, r.Risers), risers.Select(p => p.Step).Order());
        // The same as the quantities say: the finish's depth and the riser finish's height.
        var q = f.Session.Quantities(id).First(x => x.Name == "Lapin_StairQuantities").Quantities;
        Assert.Equal(q.Single(x => x.Name == "TreadFinishDepth").Value, treads[0].Depth, 9);
        Assert.Equal(q.Single(x => x.Name == "RiserFinishHeight").Value, risers[0].Depth, 9);

        // The shipped schedule: a row per kind of piece of one size and finish, the steps it covers, the count.
        var made = f.Run("architecture.importSchedule", new JsonObject { ["builtin"] = "stairTreadsRisers" })!;
        var schedule = f.Model.Get((string)made["id"]!)!;
        Assert.Equal("Treads and risers", schedule.Name);
        var grid = new FieldSchedule().Grid(f.Session.Reader, schedule);
        Assert.Equal(["Stair", "Piece", "From step", "To step", "Length (mm)", "Depth / height (mm)", "Thickness (mm)", "Nosing (mm)", "Finish", "Count", "Area (m²)"], grid.Columns);
        var tread = grid.Rows.Single(x => x[1] == "Tread");
        Assert.Equal(("1", (r.Risers - 1).ToString(), Numbers.Mm(r.Width), Numbers.Mm(r.Tread + Nose + Rt), "30", "20", "Granite", (r.Risers - 1).ToString()), (tread[2], tread[3], tread[4], tread[5], tread[6], tread[7], tread[8], tread[9]));
        var riser = grid.Rows.Single(x => x[1] == "Riser");
        Assert.Equal(("1", r.Risers.ToString(), "12", "Marble", r.Risers.ToString()), (riser[2], riser[3], riser[6], riser[8], riser[9]));
        // Its source is offered with its fields; the ribbon's kind finds the template.
        var sources = (JsonArray)f.Session.Query("schedule.partSources", new JsonObject())!;
        Assert.Contains(sources.OfType<JsonObject>(), s => (string)s["source"]! == StairPieces.Source && s["fields"]!.AsArray().Any(x => (string)x!["key"]! == "stairPieceRef"));
        Assert.Equal("stairTreadsRisers", ScheduleEntity.Shipped(f.Session.Reader.Services, StairPieces.Source)!.Id);
    }

    [Fact]
    public void A_type_with_no_riser_finish_lists_its_treads_only_and_a_top_tread_apart()
    {
        var f = TwoStoreys();
        var spec = StairSpec.Default() with { Finish = StairSpec.Default().Finish with { TreadThickness = T, TopTread = true } };
        var stair = f.Model.Get(Place(f, spec))!;
        var pieces = StairPieces.Of(f.Model, stair);
        Assert.DoesNotContain(pieces, p => p.Kind == "riser");
        var top = Assert.Single(pieces, p => p.Kind == "topTread");
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        Assert.Equal(r.Risers, top.Step);
        // No nosing modelled: the board is the going.
        Assert.All(pieces.Where(p => p.Kind == "tread"), p => Assert.Equal(r.Tread, p.Depth, 9));
    }

    [Fact]
    public void Winders_are_shaped_treads_sized_by_their_board()
    {
        var f = TwoStoreys();
        var spec = StairSpec.Default() with { Shape = "l", Turn = "winders", Winders = 3, Finish = StairSpec.Default().Finish with { TreadThickness = T } };
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var id = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
        var stair = f.Model.Get(id)!;
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        var shaped = StairPieces.Of(f.Model, stair).Where(p => p.Shaped).ToList();
        Assert.Equal(r.Winders.Count, shaped.Count);
        Assert.All(shaped, p => { Assert.True(p.Length > 0 && p.Depth > 0); Assert.Equal(0, p.Flight); });
        Assert.Equal(r.Winders.Select(w => (int)Math.Round(w.Z / r.RiserHeight)).Order(), shaped.Select(p => p.Step).Order());
    }

    [Fact]
    public void Anything_but_a_stair_has_no_pieces()
    {
        var f = TwoStoreys();
        var wall = f.Wall(0, 0, 4, 0);
        Assert.Empty(StairPieces.Of(f.Model, f.Model.Get(wall)!));
    }
}
