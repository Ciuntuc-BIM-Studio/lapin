using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A reveal of the wall's finish layers turns every one of them (GitHub #340, decision 4742): on each face the outermost layer returns as
/// it always did (at most 25 mm) and each finish layer inside it up to the first that is not a finish returns too, nested, each in its own
/// material; the wall's layers give way by the returns inside them. A face of one finish layer builds as before, so a wall with one
/// finish a side is unchanged; an insulation behind a render never turns; the core never.
/// </summary>
public sealed class RevealFinishLayersTests
{
    const double Render = 0.01, Eps = 0.15, Brick = 0.3, Plaster = 0.015, Skim = 0.005;

    static string Window(Fixture f, string wall) => (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
    static GeometryPart? Part(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.FirstOrDefault(p => p.Key == key);
    static List<GeometryPart> Reveals(Fixture f, string id, string side) => f.Session.Geometry(id)!.Parts.Where(p => p.Key?.StartsWith("reveal:" + side, StringComparison.Ordinal) == true).ToList();
    static string Name(Fixture f, GeometryPart p) => f.Model.Get(p.Material!)!.Name;
    static double Volume(GeometryPart p) => Measure.Volume(p.Solid);

    /// <summary>The gap a wall part leaves round the window's upper half (x = 3 its middle; above <paramref name="above"/>, clear of the sill and the board): its points nearest the middle on either side.</summary>
    static double Hole(Fixture f, string wall, string name, double above)
    {
        var xs = f.Session.Geometry(wall)!.Parts.Where(p => p.Name == name).SelectMany(p => p.Solid.Vertices).Where(v => Math.Abs(v.X - 3) < 1 && v.Z > above).Select(v => v.X).ToList();
        return xs.Where(x => x > 3).Min() - xs.Where(x => x < 3).Max();
    }

    [Fact]
    public void Two_finish_layers_inside_both_return_nested_and_the_render_alone_outside()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, f.Type("Two finishes", ("Render", Render, false), ("EPS", Eps, false), ("Brick", Brick, true), ("Plaster", Plaster, false), ("Gypsum skim", Skim, false)));
        var window = Window(f, wall);
        Assert.Empty(f.Session.Geometry(window)!.Diagnostics ?? []);
        // Inside: the skim (the face's layer) first, the plaster inside it second, each in its own material.
        var inside = Reveals(f, window, "inside");
        Assert.Equal(["Gypsum skim", "Plaster"], inside.Select(p => Name(f, p)).Distinct().OrderByDescending(n => n.StartsWith('G')).ToArray());
        Assert.NotNull(Part(f, window, "reveal:inside:2"));
        // Outside: the render returns, the EPS behind it does not (it is no finish).
        Assert.Equal(["Render"], Reveals(f, window, "outside").Select(p => Name(f, p)).Distinct().ToArray());
        // Each layer's body gives way by its own return and the returns outside it, which fill the reveal back to the opening's edge:
        // the skim by its 5 mm, the plaster by its 15 mm and the skim's.
        var spec = Openings.SpecOf(f.Model, window)!;
        var names = f.Session.Geometry(wall)!.Parts.Select(p => p.Name).Distinct().ToList();
        Assert.True(names.Contains("Plaster") && names.Contains("Gypsum skim"), string.Join(", ", names));
        Assert.Equal(spec.Width + 2 * (Skim + Plaster), Hole(f, wall, "Plaster", spec.SillHeight + spec.Height / 2), 6);
        Assert.Equal(spec.Width + 2 * Skim, Hole(f, wall, "Gypsum skim", spec.SillHeight + spec.Height / 2), 6);
    }

    [Fact]
    public void A_layer_marked_finish_by_its_category_turns_and_one_finish_a_side_builds_as_before()
    {
        // A second layer whose material's name says nothing, marked Finish in the type: it turns.
        var f = new Fixture();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Category",
            ["layers"] = new JsonArray(
                new JsonObject { ["material"] = "Brick", ["thickness"] = Brick, ["core"] = true },
                new JsonObject { ["material"] = "Plaster", ["thickness"] = Plaster },
                new JsonObject { ["material"] = "Lime wash coat", ["thickness"] = Skim, ["category"] = "Finish" }),
        })!["id"]!;
        var wall = f.Wall(0, 0, 6, 0, type);
        var window = Window(f, wall);
        Assert.Equal(2, Reveals(f, window, "inside").Select(p => p.Material).Distinct().Count());
        // One finish a side: the window builds exactly as a window with Lapin's Wall finish closure (decision 1281's equality).
        var g = new Fixture();
        var plain = g.Wall(0, 0, 6, 0, g.Type("One a side", ("Render", Render, false), ("Brick", Brick, true), ("Plaster", Plaster, false)));
        var other = g.Wall(0, 5, 6, 5, g.Model.OfClass(IfcClass.WallType).Single().Id);
        var a = Window(g, plain);
        var b = Window(g, other);
        g.Run("architecture.setClosure", new JsonObject { ["ids"] = new JsonArray(b), ["closureId"] = "lapin:wall-finish" });
        foreach (var key in new[] { "reveal:outside", "reveal:inside" })
            Assert.Equal(Volume(Part(g, a, key)!), Volume(Part(g, b, key)!), 9);
        Assert.Null(Part(g, a, "reveal:inside:2"));
    }
}
