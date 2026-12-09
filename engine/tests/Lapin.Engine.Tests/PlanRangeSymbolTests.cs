using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Stairs;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 367, ravk's post 5 (decision 2390): an element of another storey a plan's view range holds under its level is drawn as
/// its own storey's plan draws it, by its symbol at the view's level of development (a stair's treads, walking line and handrails, a
/// sofa's outline, a door's swing), seen from above and never cut, instead of its body's edges; the symbol is hidden where something
/// the plan sees lies over it (a floor between, the wall over a door). An element whose class draws by its body (a wall) keeps
/// drawing by its body, seen from above (decision 1186).
/// </summary>
public sealed class PlanRangeSymbolTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new FurnitureModule());
    static JsonArray P(double x, double y) => new(x, y);

    static List<DLine> Lines(Fixture f, string view, string element)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!.Lines.Where(l => l.Element == element).ToList();
    }

    static string Storey(Fixture f, string name, double elevation) =>
        (string)f.Run("storey.create", new JsonObject { ["name"] = name, ["elevation"] = elevation, ["height"] = 3.0 })!["id"]!;

    /// <summary>A plan of <paramref name="storey"/> at 1:50 whose range reaches down without limit (ravk's Level 3).</summary>
    static string Unlimited(Fixture f, string storey)
    {
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = storey, ["scale"] = 50 })!["id"]!;
        f.Run("view.setRange", new JsonObject
        {
            ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "unlimited", ["offset"] = 0 }, ["depth"] = new JsonObject { ["level"] = "unlimited", ["offset"] = 0 },
        });
        return plan;
    }

    static string Own(Fixture f, string storey) =>
        (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = storey, ["scale"] = 50 })!["id"]!;

    static string Sofa(Fixture f, string storey, double x = 0, double y = 0)
    {
        var type = (string)f.Run("furniture.createType", new JsonObject { ["kind"] = "sofa", ["spec"] = new JsonObject { ["seats"] = 3 } })!["id"]!;
        return (string)f.Run("furniture.place", new JsonObject { ["storeyId"] = storey, ["typeId"] = type, ["x"] = x, ["y"] = y, ["against"] = false })!["id"]!;
    }

    /// <summary>A drawing's lines as rounded segments, either way round, for comparing two plans' drawings of one element.</summary>
    static List<string> Segments(IEnumerable<DLine> lines) => lines.Select(l =>
    {
        string K(Vec2 p) => $"{Math.Round(p.X, 4):F4},{Math.Round(p.Y, 4):F4}";
        var (a, b) = (K(l.A), K(l.B));
        return string.CompareOrdinal(a, b) < 0 ? a + " " + b : b + " " + a;
    }).Order(StringComparer.Ordinal).ToList();

    [Fact]
    public void A_sofa_two_storeys_down_draws_its_plan_symbol_as_its_own_storey_s_plan_does()
    {
        var f = F();
        var sofa = Sofa(f, f.Storey);
        Storey(f, "Level 1", 3.0);
        var plan = Unlimited(f, Storey(f, "Level 3", 6.0));
        var own = Lines(f, Own(f, f.Storey), sofa);
        Assert.NotEmpty(own);
        var held = Lines(f, plan, sofa);
        // The same lines as on its own storey (the symbol, at the same level of development), seen: never its body's cushions.
        Assert.Equal(Segments(own), Segments(held));
        Assert.All(held, l => Assert.Equal(LineRole.Projection, l.Role));
    }

    [Fact]
    public void A_stair_two_storeys_down_draws_its_whole_symbol_with_its_walking_line_and_handrails()
    {
        var f = F();
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["x2"] = 4, ["y2"] = 0, ["width"] = 1.2 })!["id"]!;
        Storey(f, "Level 1", 3.0);
        var plan = Unlimited(f, Storey(f, "Level 3", 6.0));
        var held = Lines(f, plan, stair);
        Assert.NotEmpty(held);
        Assert.All(held, l => Assert.Equal(LineRole.Projection, l.Role));
        // Its symbol with no cut (its pick lines: treads, sides, the walking line and its arrow) and its handrails, nothing of its body.
        var outline = f.Session.Geometry(stair)!.Plan!.Where(i => i.Kind == "outline").ToList();
        var rails = new[] { "left", "right" }.SelectMany(side => StairBuilder.RailingLines(f.Model, f.Model.Get(stair)!, side)).ToList();
        var expected = outline.SelectMany(i => Pairs(i.Points, i.Closed)).Concat(rails.SelectMany(r => Pairs(r.Select(x => x.P).ToList(), false)))
            .Where(s => (s.B - s.A).Length > 1e-6).Select(s => new DLine(s.A, s.B, LineRole.Projection, stair, IfcClass.Stair));
        Assert.Equal(Segments(expected), Segments(held));
    }

    static IEnumerable<(Vec2 A, Vec2 B)> Pairs(IReadOnlyList<Vec2> p, bool closed)
    {
        for (var i = 0; i + 1 < p.Count + (closed ? 1 : 0); i++) yield return (p[i], p[(i + 1) % p.Count]);
    }

    [Fact]
    public void A_stair_reaching_the_plan_s_level_stays_its_marks_with_no_body_drawn_twice()
    {
        var f = F();
        // From the ground floor up to Level 1: Level 1's plan draws it from its marks (DN); a range reaching down adds nothing of its body.
        var stair = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["x2"] = 4, ["y2"] = 0, ["width"] = 1.2 })!["id"]!;
        var plan = Unlimited(f, Storey(f, "Level 1", 3.0));
        Assert.Empty(Lines(f, plan, stair));
    }

    [Fact]
    public void A_floor_between_hides_the_symbol_under_it_as_it_hides_a_body()
    {
        var f = F();
        var sofa = Sofa(f, f.Storey);
        var level1 = Storey(f, "Level 1", 3.0);
        var plan = Unlimited(f, Storey(f, "Level 3", 6.0));
        Assert.NotEmpty(Lines(f, plan, sofa));
        // A floor on Level 1 over the whole sofa: nothing of it seen from Level 3.
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = level1, ["points"] = new JsonArray(P(-3, -3), P(3, -3), P(3, 3), P(-3, 3)) });
        Assert.Empty(Lines(f, plan, sofa));
    }

    [Fact]
    public void A_door_below_draws_its_swing_seen_its_leaf_in_the_wall_hidden_by_the_wall_over_it()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        Storey(f, "Level 1", 3.0);
        var plan = Unlimited(f, Storey(f, "Level 3", 6.0));
        var held = Lines(f, plan, door);
        // Its swing, seen (never cut: the plan's cut is far over it).
        Assert.NotEmpty(held);
        Assert.All(held, l => Assert.Equal(LineRole.Projection, l.Role));
        Assert.Contains(held, l => Math.Abs(l.A.Y) > 0.3 || Math.Abs(l.B.Y) > 0.3);
        // Nothing of it within the wall, whose top lies over it.
        var (min, max) = f.Bounds(wall);
        Assert.DoesNotContain(held, l => { var c = (l.A + l.B) * 0.5; return c.Y > min.Y + 1e-3 && c.Y < max.Y - 1e-3 && c.X > min.X && c.X < max.X; });
        // The wall still by its body, seen from above (decision 1186).
        Assert.Contains(Lines(f, plan, wall), l => l.Role == LineRole.Projection);
    }

    [Fact]
    public void A_plan_with_its_default_range_draws_nothing_of_the_storeys_below()
    {
        var f = F();
        var sofa = Sofa(f, f.Storey);
        var level3 = Storey(f, "Level 3", 6.0);
        Assert.Empty(Lines(f, Own(f, level3), sofa));
    }
}
