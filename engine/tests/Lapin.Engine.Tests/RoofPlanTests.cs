using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A roof plan (forum topic 367, decision 1100; docs/plan-roof-drawings.md, stage 1): a plan that looks down on a roof (a level
/// over it, its range reaching down to it) draws the roof's body as seen from above, whatever storey the roof stands on, with an
/// arrow down each plane and its pitch; the roof's own storey's plan, its cut under the roof, draws its overhead symbols as before;
/// a plan that shows the roof's storey (View → Storeys shown) draws a roof over its cut by those symbols too.
/// </summary>
public sealed class RoofPlanTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static ViewDrawing Generate(Fixture f, string view)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!;
    }

    /// <summary>The roof's pitch as its arrows write it (the style a new roof takes: 28° today).</summary>
    static string Pitch(Fixture f, string roof) => Lapin.Architecture.Roofs.RoofPlanMarks.PitchText(Lapin.Architecture.Roofs.Roof.Resolve(f.Model.Get(roof)!, f.Model)!.Rules[0].Pitch);

    static List<string> Texts(JsonObject d) => d["pens"]!.AsArray().OfType<JsonObject>().Where(p => p["texts"] != null)
        .SelectMany(p => p["texts"]!.AsArray().Select(t => (string)t!["text"]!)).ToList();

    /// <summary>A hip roof on the ground floor (10 × 6 m), and a level whose floor is <paramref name="over"/> above the roof's top.</summary>
    static (Fixture F, string Roof, string Upper, double Top) Project(double over, string shape = "hip")
    {
        var f = new Fixture();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 6 })!["id"]!;
        if (shape != "hip") f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = shape, ["ridgeDirection"] = "x" } });
        var top = f.Session.Geometry(roof)!.Parts.Where(p => !PlanRoofs.Framing(p.Key)).SelectMany(p => p.Solid.Vertices).Max(v => v.Z);
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Roof plan", ["elevation"] = Math.Round(top + over, 3), ["height"] = 3.0 })!["id"]!;
        return (f, roof, upper, top);
    }

    [Fact]
    public void A_plan_over_a_roof_draws_it_seen_from_above_once_its_range_reaches_it()
    {
        var (f, roof, upper, _) = Project(over: 0.5);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper })!["id"]!;
        // Its range down to its own floor: the roof lies under it, so nothing of it is drawn (as before).
        Assert.DoesNotContain(Generate(f, plan).Lines, l => l.Element == roof);
        // Its range down to the level under it: the roof seen from above, its eaves, ridge and hips as seen lines.
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        var d = Generate(f, plan);
        var lines = d.Lines.Where(l => l.Element == roof).ToList();
        Assert.True(lines.Count(l => l.Role == LineRole.Projection) >= 4 + 5, $"{lines.Count} lines");
        // Not overhead, and the covering hides what lies under it without dashes.
        Assert.DoesNotContain(lines, l => l.Role is LineRole.Overhead or LineRole.Hidden or LineRole.Cut);
        // A line along the ridge (y = 3), seen.
        Assert.Contains(lines, l => Math.Abs(l.A.Y - 3) < 1e-3 && Math.Abs(l.B.Y - 3) < 1e-3 && Math.Abs(l.A.X - l.B.X) > 1);
        // An arrow down each of the four planes, with its pitch (at 1:100).
        var texts = Texts((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = plan })!);
        Assert.Equal(4, texts.Count(t => t == Pitch(f, roof)));
        // At 1:500, no arrows.
        var small = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper, ["scale"] = 500 })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = small, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        Assert.Contains(Generate(f, small).Lines, l => l.Element == roof);
        Assert.DoesNotContain(Pitch(f, roof), Texts((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = small })!));
    }

    [Fact]
    public void A_gable_roof_seen_from_above_gets_two_arrows_and_its_gutters()
    {
        var (f, roof, upper, _) = Project(over: 0.5, shape: "gable");
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        var lines = Generate(f, plan).Lines.Where(l => l.Element == roof).ToList();
        Assert.NotEmpty(lines);
        Assert.All(lines, l => Assert.Equal(LineRole.Projection, l.Role));
        var texts = Texts((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = plan })!);
        Assert.Equal(2, texts.Count(t => t == Pitch(f, roof)));
        // Level gutters: no fall arrows; falling 5 mm/m, an arrow towards each downpipe on either side of it along each gutter.
        Assert.DoesNotContain("0.50 %", texts);
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["gutterFall"] = 5 } });
        texts = Texts((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = plan })!);
        Assert.Equal(4, texts.Count(t => t == "0.50 %"));
    }

    /// <summary>A roof over the cut as plans drew it before: its eaves, ridge and hips overhead, its downpipes' feet as small circles, nothing else.</summary>
    static void Overhead(List<DLine> lines)
    {
        Assert.True(lines.Count(l => l.Role == LineRole.Overhead) >= 4 + 5);
        Assert.All(lines, l => Assert.True(l.Role == LineRole.Overhead || l.Role == LineRole.Projection && (l.B - l.A).Length < 0.05, $"{l.Role} {(l.B - l.A).Length}"));
    }

    [Fact]
    public void The_roofs_own_storey_plan_still_draws_it_overhead()
    {
        var (f, roof, _, _) = Project(over: 0.5);
        var d = Generate(f, "plan:" + f.Storey);
        var lines = d.Lines.Where(l => l.Element == roof).ToList();
        Overhead(lines);
        Assert.DoesNotContain(Pitch(f, roof), Texts((JsonObject)f.Session.Query("view.drawing", new JsonObject { ["storeyId"] = f.Storey })!));
    }

    [Fact]
    public void A_plan_showing_the_roofs_storey_draws_a_roof_over_its_cut_by_its_symbols()
    {
        // A level at the roof's eaves: its cut runs through the roof, which stands on the storey under it.
        var f = new Fixture();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 6 })!["id"]!;
        var low = f.Session.Geometry(roof)!.Parts.SelectMany(p => p.Solid.Vertices).Min(v => v.Z);
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Attic", ["elevation"] = Math.Round(low, 3), ["height"] = 3.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper })!["id"]!;
        Assert.DoesNotContain(Generate(f, plan).Lines, l => l.Element == roof);
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(f.Storey) });
        var lines = Generate(f, plan).Lines.Where(l => l.Element == roof).ToList();
        Overhead(lines);
    }
}
