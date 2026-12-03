using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// An architect's in-app reports on stairs (03.12.2026): #219, numbers only on the steps under the plan's cut (decision 1050);
/// #220, a stair that ends with a tread of its own flush with the upper floor (decision 1051); #218, a stair tag whose template
/// reads the stair's numbers, by default today's plan label (decision 1052).
/// </summary>
public class StairReportTests
{
    static Fixture TwoStoreys(out string upper)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Level 1", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        return f;
    }

    static string Place(Fixture f, StairSpec spec)
    {
        var type = (string)f.Run("architecture.createStairType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        return (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x"] = 0, ["y"] = 0, ["x2"] = 1, ["y2"] = 0 })!["id"]!;
    }

    static void Retype(Fixture f, string stair, StairSpec spec) =>
        f.Run("architecture.updateStairType", new JsonObject { ["id"] = f.Model.RelatingOf(stair, IfcClass.RelDefinesByType)!.Id, ["spec"] = spec.ToJson() });

    static List<string> Texts(Fixture f, string? view = null) =>
        ((JsonObject)f.Session.Query("view.drawing", view != null ? new JsonObject { ["id"] = view } : new JsonObject { ["storeyId"] = f.Storey })!)["pens"]!.AsArray()
            .OfType<JsonObject>().Where(p => p["texts"] != null).SelectMany(p => p["texts"]!.AsArray()).Select(t => (string)t!["text"]!).ToList();

    static List<int> Numbers(Fixture f) => Texts(f).Select(t => int.TryParse(t, out var n) ? n : -1).Where(n => n > 0).Order().ToList();

    // ------------------------------------------------------------ #219 numbers under the cut only

    [Fact]
    public void A_type_may_number_only_the_steps_under_the_cut()
    {
        var f = TwoStoreys(out _);
        var spec = StairSpec.Default() with { Symbols = new StairPlanSymbols(Numbers: true) };
        var id = Place(f, spec);
        var r = StairBuilder.Resolve(f.Model, f.Model.Get(id)!)!.Value.Resolved;
        // By default every step is numbered, those over the cut too (as before).
        Assert.Equal(Enumerable.Range(1, r.Risers), Numbers(f));

        Retype(f, id, spec with { Symbols = new StairPlanSymbols(Numbers: true, NumbersAboveCut: false) });
        var under = Numbers(f);
        // The steps up to the cut, from the first: 1…n with n treads' tops under the plan's cut (1.20 m over the floor).
        Assert.NotEmpty(under);
        Assert.Equal(Enumerable.Range(1, under.Count), under);
        Assert.True(under.Count < r.Risers);
        Assert.True(under[^1] * r.RiserHeight <= 1.2 + 1e-6 && (under[^1] + 1) * r.RiserHeight > 1.2 - 1e-6, $"last number {under[^1]}");
        // The part over the cut is still drawn, dashed.
        var pens = ((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = f.Storey })!)["pens"]!.ToJsonString();
        Assert.Contains("\"STAIR-OVERHEAD\"", pens);

        // A stair drawn whole has no cut: every step numbered.
        Retype(f, id, spec with { Symbols = new StairPlanSymbols(Numbers: true, AboveCut: "whole", NumbersAboveCut: false) });
        Assert.Equal(Enumerable.Range(1, r.Risers), Numbers(f));
    }

    [Fact]
    public void A_type_saved_before_the_choice_numbers_every_step_and_the_choice_is_kept()
    {
        var json = (StairSpec.Default() with { Symbols = new StairPlanSymbols(Numbers: true) }).ToJson();
        ((JsonObject)json["symbols"]!).Remove("numbersAboveCut");
        Assert.True(StairSpec.From(json)!.Symbols!.NumbersAboveCut);
        var off = StairSpec.Default() with { Symbols = new StairPlanSymbols(Numbers: true, NumbersAboveCut: false) };
        Assert.False(StairSpec.From(off.ToJson())!.Symbols!.NumbersAboveCut);
    }

    // ------------------------------------------------------------ #220 a top tread at the upper floor

    [Fact]
    public void A_top_tread_adds_a_tread_flush_with_the_upper_floor_and_keeps_the_risers()
    {
        var plain = StairSolver.Resolve(StairSpec.Default(), 3.0);
        var spec = StairSpec.Default() with { Finish = StairSpec.Default().Finish with { TopTread = true } };
        var r = StairSolver.Resolve(spec, 3.0);
        Assert.Equal(plain.Risers, r.Risers);
        Assert.Equal(plain.RiserHeight, r.RiserHeight, 12);
        Assert.Equal(plain.Tread, r.Tread, 12);
        Assert.True(r.TopTread);
        var fl = Assert.Single(r.Flights);
        Assert.True(r.EndsWithTread(fl));
        // The run one tread longer: risers − 1 treads between the risers, and the top tread past the last one.
        Assert.Equal(r.Risers * r.Tread, r.RunOf(fl), 9);
        Assert.Equal(plain.Top.At.X + r.Tread, r.Top.At.X, 9);
        Assert.Equal(r.Risers * r.Tread, r.FlightOutline(fl).Max(p => p.X), 9);

        // The plan: the top tread's sides and its back edge, where the floor starts.
        var s = StairPlan.Of(r, null);
        var back = r.Risers * r.Tread;
        Assert.Contains(s.Lines, l => l.Points.Length == 2 && l.Points.All(p => Math.Abs(p.X - back) < 1e-9) && Math.Abs(l.Points[0].Y - l.Points[1].Y) > 0.9);
        Assert.DoesNotContain(StairPlan.Of(plain, null).Lines, l => l.Points.Any(p => p.X > (plain.Risers - 1) * plain.Tread + 1e-9));
        // The last step's number stands on the top tread, as it stood on the floor before.
        Assert.Equal(r.Risers, StairMarks.StepCentres(r).Max(c => c.Number));
    }

    [Fact]
    public void A_top_tread_is_built_counted_and_cut_out_of_the_floor_above()
    {
        var f = TwoStoreys(out var upper);
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = upper, ["points"] = new JsonArray(new JsonArray(-2, -2), new JsonArray(10, -2), new JsonArray(10, 6), new JsonArray(-2, 6)) });
        var plainId = Place(f, StairSpec.Default());
        var g0 = f.Session.Geometry(plainId)!;
        var q0 = f.Session.Quantities(plainId);
        var o0 = StairBuilder.OpeningContour(f.Model, f.Model.Get(plainId)!)!;
        var r = StairBuilder.Resolve(f.Model, f.Model.Get(plainId)!)!.Value.Resolved;
        var (b, w, t) = (r.Tread, r.Width, StairSpec.Default().Finish.TreadThickness);

        Retype(f, plainId, StairSpec.Default() with { Finish = StairSpec.Default().Finish with { TopTread = true } });
        var g = f.Session.Geometry(plainId)!;
        double Vol(ElementGeometry x, string key) => x.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));
        // One more tread of the finish, as thick as the others, its top at the upper floor.
        Assert.Equal(Vol(g0, "finish") + b * w * t, Vol(g, "finish"), 4);
        var finishTop = g.Parts.Where(p => p.Key == "finish").Max(p => Measure.Bounds(p.Solid)!.Value.Max.Z);
        Assert.Equal(3.0, finishTop, 6);
        var flight = g.Parts.Single(p => p.Key == "flight:0");
        Assert.Equal(Measure.Bounds(g0.Parts.Single(p => p.Key == "flight:0").Solid)!.Value.Max.X + b, Measure.Bounds(flight.Solid)!.Value.Max.X, 6);
        Assert.True(Vol(g, "flight:0") > Vol(g0, "flight:0"), "the concrete runs on under the top tread");

        // Quantities (and so IFC's Pset_StairCommon): the risers the same, one more tread, the run a tread longer.
        var q = f.Session.Quantities(plainId);
        double Q(IEnumerable<QuantitySet> sets, string set, string name) => sets.First(x => x.Name == set).Quantities.Single(x => x.Name == name).Value;
        Assert.Equal(Q(q0, "Lapin_StairQuantities", "NumberOfRiser"), Q(q, "Lapin_StairQuantities", "NumberOfRiser"));
        Assert.Equal(Q(q0, "Qto_StairFlightBaseQuantities", "NumberOfTreads") + 1, Q(q, "Qto_StairFlightBaseQuantities", "NumberOfTreads"));
        Assert.Equal(Q(q0, "Lapin_StairQuantities", "Length") + b, Q(q, "Lapin_StairQuantities", "Length"), 6);
        Assert.Equal(Q(q0, "Lapin_StairQuantities", "FinishArea") + b * w, Q(q, "Lapin_StairQuantities", "FinishArea"), 6);

        // The opening in the floor above takes the top tread in.
        var o = StairBuilder.OpeningContour(f.Model, f.Model.Get(plainId)!)!;
        Assert.Equal(o0.Max(p => p.X) + b, o.Max(p => p.X), 6);
    }

    [Fact]
    public void A_top_tread_ends_the_last_flight_of_a_turning_stair_and_round_stairs_have_none()
    {
        foreach (var shape in new[] { "straight-landing", "l", "u" })
        {
            var spec = StairSpec.Default() with { Shape = shape, Finish = StairSpec.Default().Finish with { TopTread = true } };
            var r = StairSolver.Resolve(spec, 3.0);
            Assert.Equal(StairSolver.Resolve(spec with { Finish = StairSpec.Default().Finish }, 3.0).Risers, r.Risers);
            Assert.Equal(new[] { true }, r.Flights.Where(r.EndsWithTread).Select(_ => true));
            Assert.True(r.EndsWithTread(r.Flights[^1]), shape);
            var g = StairBuilder.FlightProfile(r, r.Flights[^1], 0.03, 0.15, topTread: true)!;
            Assert.Equal(r.Flights[^1].Risers * r.Tread, g.Max(p => p.U), 9);
        }
        foreach (var key in new[] { "spiral", "curved" })
        {
            var spec = StairSpec.Library[key]();
            Assert.False(StairSolver.Resolve(spec with { Finish = spec.Finish with { TopTread = true } }, 3.0).TopTread, key);
        }
        // Off by default, and a type saved before keeps it off.
        Assert.False(StairSpec.Default().Finish.TopTread);
        var json = StairSpec.Default().ToJson();
        ((JsonObject)json["finish"]!).Remove("topTread");
        Assert.False(StairSpec.From(json)!.Finish.TopTread);
    }

    // ------------------------------------------------------------ #218 a stair tag

    [Fact]
    public void A_stairs_numbers_are_fields_and_its_tag_writes_todays_label_by_default()
    {
        var f = TwoStoreys(out _);
        var id = Place(f, StairSpec.Default() with { Symbols = new StairPlanSymbols(Label: true) });
        var stair = f.Model.Get(id)!;
        var r = StairBuilder.Resolve(f.Model, stair)!.Value.Resolved;
        Assert.Equal(r.Risers.ToString(), TagText.Value(f.Model, stair, "stairRisers"));
        Assert.Equal(Lapin.Model.Numbers.Mm(r.RiserHeight), TagText.Value(f.Model, stair, "{stairRiserHeight}".Trim('{', '}')));
        Assert.Equal(Lapin.Model.Numbers.Mm(r.Tread), TagText.Value(f.Model, stair, "StairTread"));
        Assert.Equal((r.Risers - 1).ToString(), TagText.Value(f.Model, stair, "stairTreads"));
        Assert.Equal("1000", TagText.Value(f.Model, stair, "stairWidth"));
        Assert.Equal("3000", TagText.Value(f.Model, stair, "stairHeight"));
        // Its fire rating as any element's: the standard set's property, here the user's value in it.
        f.Run("element.setParam", new JsonObject { ["id"] = id, ["pset"] = "Pset_StairCommon", ["name"] = "FireRating", ["value"] = "R 60" });
        Assert.Equal("R 60", TagText.Value(f.Model, f.Model.Get(id)!, "Pset_StairCommon.FireRating"));

        // Today's label, written as it always was.
        var label = new[] { $"Risers {r.Risers} × {Lapin.Model.Numbers.Mm(r.RiserHeight)}", $"Tread {Lapin.Model.Numbers.Mm(r.Tread)}", "Width 1000" };
        var texts = Texts(f);
        Assert.All(label, l => Assert.Contains(l, texts));
        Assert.Equal(StairFields.LabelTemplate, Standards.DefaultStairTag.Template);

        // A tag of the stair, with no field asked for, takes the stair tag: the same lines.
        var view = "plan:" + f.Storey;
        var tag = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = view, ["element"] = id, ["at"] = new JsonArray(2, 2) })!["id"]!;
        Assert.Equal(StairFields.TagId, f.Model.Get(tag)!.Str("tagType"));
        Assert.All(label, l => Assert.Equal(2, Texts(f, view).Count(x => x == l)));

        // The office's own template: the tag and the plan's label both follow it.
        f.Run("standards.set", new JsonObject { ["kind"] = "tag", ["entry"] = new JsonObject
        {
            ["id"] = "stair", ["name"] = "Stair", ["classes"] = new JsonArray("IfcStair"),
            ["template"] = "{stairRisers} × {stairRiserHeight} / {stairTread}|{Pset_StairCommon.FireRating}",
        } });
        var own = $"{r.Risers} × {Lapin.Model.Numbers.Mm(r.RiserHeight)} / {Lapin.Model.Numbers.Mm(r.Tread)}";
        var after = Texts(f, view);
        Assert.Equal(2, after.Count(x => x == own));
        Assert.Equal(2, after.Count(x => x == "R 60"));
        Assert.DoesNotContain(label[0], after);
    }
}
