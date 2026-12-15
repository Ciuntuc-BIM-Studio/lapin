using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 537 (ravk): to see a roof's framing in a drawing, or to change how it looks, the roof had to be split into separate
/// members. A reflected ceiling plan drew nothing of a roof (a roof draws in plan by its symbols, and a ceiling plan draws none);
/// Visibility / Graphics had no way to reach the framing of a roof. Now a ceiling plan draws the roof by its body seen from below,
/// the roofs category has the subcategories Covering and Framing (shown, hidden, their graphics, in every view and the 3D), and a
/// plan looking down on a roof whose covering the view hides draws the framing (a roof framing plan).
/// </summary>
public sealed class RoofFramingDisplayTests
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

    static (Fixture F, string Roof) Roof()
    {
        var f = new Fixture();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 6 })!["id"]!;
        Assert.Contains(f.Session.Geometry(roof)!.Parts, p => PlanRoofs.Framing(p.Key));
        return (f, roof);
    }

    [Fact]
    public void A_reflected_ceiling_plan_draws_the_roof_over_it_seen_from_below()
    {
        var (f, roof) = Roof();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["look"] = "up", ["top"] = new JsonObject { ["level"] = "unlimited" } });
        var lines = Generate(f, plan).Lines.Where(l => l.Element == roof).ToList();
        // Its framing and the underside of its eaves, as seen lines; nothing dashed behind them.
        Assert.True(lines.Count(l => l.Role == LineRole.Projection) > 40, $"{lines.Count} lines");
        Assert.DoesNotContain(lines, l => l.Role == LineRole.Hidden);

        // Its framing hidden by the view's Visibility / Graphics: some hundreds fewer lines (the covering's underside, the gutters stay).
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = "roofs", ["sub"] = "framing", ["value"] = new JsonObject { ["hidden"] = true } });
        var bare = Generate(f, plan).Lines.Count(l => l.Element == roof);
        Assert.True(bare > 0 && bare < lines.Count - 200, $"{bare} of {lines.Count}");
    }

    [Fact]
    public void A_plan_looking_down_on_a_roof_whose_covering_is_hidden_draws_its_framing()
    {
        var (f, roof) = Roof();
        var top = f.Session.Geometry(roof)!.Parts.Where(p => !PlanRoofs.Framing(p.Key)).SelectMany(p => p.Solid.Vertices).Max(v => v.Z);
        var upper = (string)f.Run("storey.create", new JsonObject { ["name"] = "Roof plan", ["elevation"] = Math.Round(top + 0.5, 3), ["height"] = 3.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = upper })!["id"]!;
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "below", ["offset"] = 0 } });
        var covered = Generate(f, plan).Lines.Count(l => l.Element == roof);
        Assert.True(covered > 0);

        // The covering hidden: the framing under it is seen (a roof framing plan), where before nothing was left but the gutters.
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["category"] = "roofs", ["sub"] = "covering", ["value"] = new JsonObject { ["hidden"] = true } });
        var framing = Generate(f, plan).Lines.Where(l => l.Element == roof).ToList();
        Assert.True(framing.Count > covered * 2, $"{framing.Count} against {covered}");
        Assert.All(framing, l => Assert.Equal(LineRole.Projection, l.Role));

        // The roof's own storey's plan is unchanged: its symbols overhead.
        Assert.All(Generate(f, "plan:" + f.Storey).Lines.Where(l => l.Element == roof), l => Assert.True(l.Role is LineRole.Overhead or LineRole.Projection));
    }

    [Fact]
    public void The_roofs_category_offers_covering_and_framing_and_rules_the_parts_by_them()
    {
        var (f, roof) = Roof();
        Assert.Contains("framing", VisibilityGraphics.SubcategoriesOf["roofs"]);
        Assert.Contains("covering", VisibilityGraphics.SubcategoriesOf["roofs"]);
        var e = f.Model.Get(roof)!;
        var g = new JsonObject { ["categories"] = new JsonObject { ["roofs"] = new JsonObject { ["sub"] = new JsonObject { ["framing"] = new JsonObject { ["hidden"] = true } } } } };
        var vg = VisibilityGraphics.From(f.Model, g, false);
        var parts = f.Session.Geometry(roof)!.Parts;
        Assert.All(parts.Where(p => PlanRoofs.Framing(p.Key)), p => Assert.True(vg.HidesPart(e, p.Key)));
        Assert.All(parts.Where(p => !PlanRoofs.Framing(p.Key)), p => Assert.False(vg.HidesPart(e, p.Key)));
        Assert.Equal("covering", vg.SubOf(e, "covering"));
        // Another element's part of the same key goes with its element, as before.
        var wall = f.Model.Get(f.Wall(0, 0, 5, 0))!;
        Assert.Null(vg.SubOf(wall, "timber:rafter:1"));

        // The 3D's look of the view hides the framing parts too.
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("view.graphics", new JsonObject { ["id"] = view, ["category"] = "roofs", ["sub"] = "framing", ["value"] = new JsonObject { ["fillColor"] = "#ff0000" } });
        Assert.Equal("#ff0000", (string?)VisibilityGraphics.Of(f.Model, Views.Find(f.Model, view)!).SubGraphics(e, parts.First(p => PlanRoofs.Framing(p.Key)).Key)?.Sub["fillColor"]);
    }
}
