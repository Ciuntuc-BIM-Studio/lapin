using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #213 (an architect, 04.12.2026; decision 1087): the nosing modelled on the tread finish, a riser finish of its own
/// thickness and material, and a bed of mortar or adhesive under the finishes; the concrete set back by them so the finished steps
/// keep the riser and the going. Off by default: a type made before builds as it did.
/// </summary>
public class StairFinishLayerTests
{
    const double T = 0.03, Nose = 0.02, Rt = 0.012, Bed = 0.01;

    static StairSpec Layered(StairSpec spec) => spec with
    {
        Finish = spec.Finish with { TreadThickness = T, Nosing = Nose, NosingOnFinish = true, RiserThickness = Rt, RiserMaterial = "Marble", Bed = Bed, BedMaterial = "Adhesive" },
    };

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

    static double Vol(ElementGeometry g, string key) => g.Parts.Where(p => p.Key == key).Sum(p => Measure.Volume(p.Solid));
    static (Vec3 Min, Vec3 Max) Box(ElementGeometry g, string key) => Measure.Bounds(g.Parts.Single(p => p.Key == key).Solid)!.Value;
    static double Q(IEnumerable<QuantitySet> sets, string name) => sets.First(x => x.Name == "Lapin_StairQuantities").Quantities.Single(x => x.Name == name).Value;
    static bool Has(IEnumerable<QuantitySet> sets, string name) => sets.First(x => x.Name == "Lapin_StairQuantities").Quantities.Any(x => x.Name == name);

    [Fact]
    public void Off_by_default_and_a_type_saved_before_builds_as_it_did()
    {
        var d = StairSpec.Default().Finish;
        Assert.False(d.NosingOnFinish);
        Assert.Equal(0, d.RiserThickness);
        Assert.Equal(0, d.Bed);
        var json = StairSpec.Default().ToJson();
        var fin = (JsonObject)json["finish"]!;
        foreach (var k in new[] { "nosingOnFinish", "riserThickness", "riserMaterial", "bed", "bedMaterial" }) fin.Remove(k);
        Assert.Equal(StairSpec.Default().Finish, StairSpec.From(json)!.Finish);
        // The kept choices come back.
        var layered = Layered(StairSpec.Default());
        Assert.Equal(layered.Finish, StairSpec.From(layered.ToJson())!.Finish);

        var f = TwoStoreys();
        var g = f.Session.Geometry(Place(f, StairSpec.Default()))!;
        Assert.DoesNotContain(g.Parts, p => p.Key is "risers" or "bed");
        var r = StairSolver.Resolve(StairSpec.Default(), 3.0);
        // Today's finish: each tread its going deep, flush with the riser line; the concrete's first riser on the line.
        Assert.Equal((r.Risers - 1) * r.Tread * r.Width * d.TreadThickness, Vol(g, "finish"), 6);
        Assert.Equal(0, Box(g, "flight:0").Min.X, 9);
        Assert.Equal(0, Box(g, "finish").Min.X, 9);
    }

    [Fact]
    public void The_finished_steps_keep_the_riser_and_going_and_the_concrete_is_set_back()
    {
        var f = TwoStoreys();
        var spec = Layered(StairSpec.Default());
        var id = Place(f, spec);
        var g = f.Session.Geometry(id)!;
        Assert.Null(g.Diagnostics?.FirstOrDefault(x => x.Contains("could not", StringComparison.Ordinal)));
        var r = StairBuilder.Resolve(f.Model, f.Model.Get(id)!)!.Value.Resolved;
        var (k, h, b, w) = (r.Risers, r.RiserHeight, r.Tread, r.Width);
        var e = Rt + Bed;

        // The tread finish: its nose the nosing over the first riser line, its top the finished tread, each board b + nosing + the
        // riser finish deep: it stops at the back of the riser finish standing on it, not at the concrete (in-app report #280).
        var finish = Box(g, "finish");
        Assert.Equal(-Nose, finish.Min.X, 9);
        Assert.Equal((k - 1) * b + Rt, finish.Max.X, 9);
        Assert.Equal((k - 1) * h, finish.Max.Z, 9);
        Assert.Equal((k - 1) * (b + Nose + Rt) * w * T, Vol(g, "finish"), 6);
        // The first tread's finish on its bed: its top h, the riser height kept.
        Assert.Equal(h - T, finish.Min.Z, 9);

        // The riser finish: its face on the riser line, as thick as asked, from the step below up under the tread's finish.
        var risers = g.Parts.Single(p => p.Key == "risers");
        Assert.Equal("Riser finish", risers.Name);
        Assert.Equal("Marble", f.Model.Get(risers.Material!)!.Name);
        Assert.Equal(0, Measure.Bounds(risers.Solid)!.Value.Min.X, 9);
        Assert.Equal(k * Rt * (h - T) * w, Measure.Volume(risers.Solid), 6);

        // The bed, under the treads' finish and behind the risers', each riser's bed down through the tread finish below to its bed
        // (the first on the floor): the gap between the riser finish and the concrete filled (report #280).
        var bed = g.Parts.Single(p => p.Key == "bed");
        Assert.Equal("Adhesive", f.Model.Get(bed.Material!)!.Name);
        Assert.Equal((k - 1) * (b) * w * Bed + Bed * (h - T) * w + (k - 1) * Bed * h * w, Measure.Volume(bed.Solid), 6);

        // The concrete: its first riser set back by the riser finish and its bed, its top under the finish and its bed.
        var flight = Box(g, "flight:0");
        Assert.Equal(e, flight.Min.X, 9);
        Assert.Equal(k * h - T - Bed, flight.Max.Z, 9);
        var plain = f.Session.Geometry(Place(f, StairSpec.Default()))!;
        Assert.True(Vol(g, "flight:0") < Vol(plain, "flight:0"));

        // Quantities: the board to make, the nosing, the riser finish, the bedding.
        var q = f.Session.Quantities(id);
        Assert.Equal(b + Nose + Rt, Q(q, "TreadFinishDepth"), 9);
        Assert.Equal(Nose, Q(q, "NosingLength"), 9);
        Assert.Equal(h - T, Q(q, "RiserFinishHeight"), 9);
        Assert.Equal(k * (h - T) * w, Q(q, "RiserFinishArea"), 6);
        Assert.Equal(Measure.Volume(bed.Solid), Q(q, "BeddingVolume"), 9);
        Assert.Equal((k - 1) * (b + Nose + Rt) * w, Q(q, "FinishArea"), 6);
        var q0 = f.Session.Quantities(f.Model.OfClass(IfcClass.Stair).First(s => s.Id != id).Id);
        Assert.False(Has(q0, "TreadFinishDepth") || Has(q0, "BeddingVolume") || Has(q0, "RiserFinishArea") || Has(q0, "NosingLength"));
        Assert.True(Q(q, "ConcreteVolume") < Q(q0, "ConcreteVolume"));

        // The plan: each tread's front edge is its nose, the nosing over the riser line.
        var plan = StairPlan.Of(r, null);
        Assert.Contains(plan.Lines, l => l.Points.Length == 2 && l.Points.All(p => Math.Abs(p.X + Nose) < 1e-9));
        Assert.Contains(plan.Lines, l => l.Points.Length == 2 && l.Points.All(p => Math.Abs(p.X - (b - Nose)) < 1e-9));
    }

    [Fact]
    public void A_landing_leaves_room_for_the_last_risers_finish_and_runs_its_finish_over_it()
    {
        var spec = Layered(StairSpec.Default() with { Shape = "straight-landing", LandingLength = 1.2 });
        var f = TwoStoreys();
        var id = Place(f, spec);
        var g = f.Session.Geometry(id)!;
        Assert.Null(g.Diagnostics?.FirstOrDefault(x => x.Contains("could not", StringComparison.Ordinal)));
        var r = StairBuilder.Resolve(f.Model, f.Model.Get(id)!)!.Value.Resolved;
        var fl = r.Flights[0];
        var end = (fl.Risers - 1) * r.Tread;
        var e = Rt + Bed;
        // The landing's slab starts behind the first flight's last riser finish and its bed; its finish over that riser by the nosing.
        var slab = Box(g, "landing:0");
        Assert.Equal(end + e, slab.Min.X, 9);
        var landingFinish = Polygon2.SignedArea(StairBuilder.LandingOutline(r, r.Landings[0], -Nose, e));
        Assert.Equal(Math.Abs(Polygon2.SignedArea(r.Landings[0].Outline)) + (Nose + e) * r.Width, Math.Abs(landingFinish), 6);
        // Every part has a volume and the flights build.
        Assert.All(g.Parts, p => Assert.True(Measure.Volume(p.Solid) > 0, p.Name));
        Assert.Contains(g.Parts, p => p.Key == "flight:1");
    }

    [Fact]
    public void Pushing_a_landings_edge_over_part_of_its_length_steps_the_outline()
    {
        // A U's landing 2.1 wide, one flight 1.0 wide arriving over its first metre: only that stretch moves.
        Vec2[] rect = [new(0, 0), new(1, 0), new(1, 2.1), new(0, 2.1)];
        var pushed = StairBuilder.Push(rect, new Vec2(0, 0.5), new Vec2(1, 0), new Vec2(0, 1), 0.5, 0.02);
        Assert.Equal(6, pushed.Length);
        Assert.Equal(2.1 - 0.02 * 1.0, Math.Abs(Polygon2.SignedArea(pushed)), 9);
        Assert.Same(rect, StairBuilder.LandingOutline(StairSolver.Resolve(StairSpec.Default() with { Shape = "u" }, 3.0), new Landing(rect, 1.5), 0, 0));
    }

    [Theory]
    [InlineData("l")]
    [InlineData("u")]
    [InlineData("dogleg")]
    [InlineData("winder")]
    [InlineData("spiral")]
    [InlineData("cantilever")]
    [InlineData("entrance")]
    public void Every_shape_builds_with_the_layers_and_exports_them(string key)
    {
        var spec = Layered(key is "l" or "u" ? StairSpec.Default() with { Shape = key } : StairSpec.Library[key]());
        var f = TwoStoreys();
        var id = Place(f, spec);
        var g = f.Session.Geometry(id)!;
        Assert.NotEmpty(g.Parts);
        Assert.All(g.Parts, p => Assert.True(Measure.Volume(p.Solid) > 0, $"{key}: {p.Name} has no volume"));
        Assert.DoesNotContain(g.Diagnostics ?? [], d => d.Contains("could not", StringComparison.Ordinal));
        // Riser finish on concrete flights only; never on winders, a spiral or open treads.
        Assert.Equal(key is "l" or "u" or "dogleg" or "entrance", g.Parts.Any(p => p.Key == "risers"));
        var path = Path.Combine(Path.GetTempPath(), $"stair-layers-{key}-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var text = File.ReadAllText(path);
            Assert.Single(StepFile.Read(path).OfType("IFCSTAIR"));
            if (key is "l" or "u") Assert.Contains(".CLADDING.", text);
            Assert.Contains("'Bedding'", text);
            if (key is "l" or "u") Assert.Contains("'NosingLength'", text);
        }
        finally { File.Delete(path); }
    }
}
