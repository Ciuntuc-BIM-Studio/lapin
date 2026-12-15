using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #316: after a very long wall was made (31,000 km, report #315), the app froze and took no commands. The tools
/// that made it are limited now (decision 3485); a wall drawn or typed that long by hand is not, so everything that walks along
/// an element (its plan's hatches, its 3D build, the views) must stay quick whatever its length.
/// </summary>
public sealed class HugeExtentTests(ITestOutputHelper output)
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    static string InsulatedType(Fixture f) => f.Type("Insulated brick", ("Mineral wool", 0.10, false), ("Solid brick", 0.25, true), ("Plaster", 0.015, false));

    // 3,000 km: the batt's loop counts were all tried (300 million, 6.5 s) and the plan's edge grid sampled each face a million
    // times (16 s in all, Debug); 31,000 km: the edge grid alone (13 s). Both now well under a second.
    [Theory]
    [InlineData(3_000_000)]
    [InlineData(30_994_632)]
    public void A_plan_holding_a_wall_thousands_of_km_long_with_batt_insulation_comes_quickly(double length)
    {
        var f = F();
        var type = InsulatedType(f);
        var w = f.Wall(0, 0, length, 0, type);
        f.Wall(0, 0, 0, 5, type);
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        var clock = Stopwatch.StartNew();
        var r = Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!);
        output.WriteLine($"plan {length} m: {clock.Elapsed.TotalSeconds:0.00} s, {r.Pens.Sum(p => p.Segments.Count)} segments");
        Assert.NotEmpty(r.Pens);
        // A generous bound for a loaded machine.
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"{clock.Elapsed}");
        Assert.NotNull(f.Model.Get(w));
    }

    [Fact]
    public void Batting_along_a_line_thousands_of_km_long_is_drawn_plain_not_as_billions_of_loops()
    {
        var batting = LinePatterns.Builtin.Single(b => b.Name == "batting");
        var clock = Stopwatch.StartNew();
        var laid = LinePatterns.Lay([new Lapin.Geometry.Vec2(0, 0), new Lapin.Geometry.Vec2(3e7, 0)], batting, 1);
        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), $"{clock.Elapsed}");
        Assert.Single(laid.Strokes);
        // A line of ordinary length keeps its loops.
        Assert.True(LinePatterns.Lay([new Lapin.Geometry.Vec2(0, 0), new Lapin.Geometry.Vec2(1000, 0)], batting, 1).Strokes.Count > 100);
    }
}
