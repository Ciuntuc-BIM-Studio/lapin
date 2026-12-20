using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Which project storey each storey of a layout is built on: one given (rules.storeys) or named as a project storey anchors
/// it, <c>ground: P1</c> puts that one at ±0.00, the others follow by order, up above and down into the basements below.
/// </summary>
public class SpaceLayoutStoreyTests
{
    const string Grid = "x: A=0, B=+5\ny: S=0, N=+4\n";

    static string Text(string head, params string[] storeys) => head + Grid + string.Concat(storeys.Select(s => $"{s} + r{s}: A..B, S..N\n"));

    static Fixture Project(params (string Name, double Elevation, double Height)[] storeys)
    {
        var f = new Fixture(new ArchitectureModule());
        foreach (var (name, elevation, height) in storeys)
            // The new project's own ground floor renamed, the others made.
            if (Spatial.Storeys(f.Model).FirstOrDefault(x => Math.Abs(x.Num("elevation") - elevation) < 1e-9) is { } there)
                f.Run("storey.update", new JsonObject { ["id"] = there.Id, ["name"] = name, ["height"] = height });
            else f.Run("storey.create", new JsonObject { ["name"] = name, ["elevation"] = elevation, ["height"] = height });
        return f;
    }

    static void Build(Fixture f, string text) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = new JsonObject { ["openingDefaults"] = false, ["stair"] = false } });

    /// <summary>The project storey each layout storey's room stands on (its name, then its elevation).</summary>
    static string On(Fixture f, string layoutStorey)
    {
        var room = f.Model.OfClass(IfcClass.Space).Single(r => r.Name == $"r{layoutStorey}" || (string?)((JsonObject?)r.Attrs[LayoutBuild.Key])?["key"] == $"{layoutStorey}|space|r{layoutStorey}");
        var s = Spatial.StoreyOf(f.Model, room.Id)!;
        return $"{s.Name} {s.Num("elevation"):0.##}";
    }

    [Fact]
    public void A_basement_named_as_the_projects_is_built_there_and_the_storeys_above_go_up_from_it()
    {
        // Kirkegata 7: U1 matched by name; P1 then takes the next storey above it (±0.00), not the second at or above ±0.00.
        var f = Project(("U1", -2.2, 2.2), ("Plan 1", 0, 3), ("Plan 2", 3, 3), ("Plan 3", 6, 3));
        Build(f, Text("", "U1", "P1", "P2", "P3"));
        Assert.Equal("U1 -2.2", On(f, "U1"));
        Assert.Equal("Plan 1 0", On(f, "P1"));
        Assert.Equal("Plan 2 3", On(f, "P2"));
        Assert.Equal("Plan 3 6", On(f, "P3"));
        Assert.Equal(4, Spatial.Storeys(f.Model).Count());
    }

    [Fact]
    public void Ground_puts_its_storey_at_zero_and_the_ones_written_before_it_into_the_basements()
    {
        var f = Project(("Kjeller", -3, 3), ("Plan 1", 0, 3), ("Plan 2", 3, 3));
        Build(f, Text("ground: P1\n", "K1", "P1", "P2"));
        Assert.Equal("Kjeller -3", On(f, "K1"));
        Assert.Equal("Plan 1 0", On(f, "P1"));
        Assert.Equal("Plan 2 3", On(f, "P2"));
    }

    [Fact]
    public void A_basement_the_project_does_not_have_is_made_under_the_ground_floor()
    {
        var f = Project(("Plan 1", 0, 3));
        Build(f, Text("ground: P1\n", "K1", "P1", "P2"));
        Assert.Equal("K1 -3", On(f, "K1"));
        Assert.Equal("Plan 1 0", On(f, "P1"));
        Assert.Equal("P2 3", On(f, "P2"));
    }

    [Fact]
    public void Without_ground_or_names_the_first_storey_is_at_zero_as_before()
    {
        var f = Project(("Kjeller", -3, 3), ("Plan 1", 0, 3), ("Plan 2", 3, 3));
        Build(f, Text("", "A1", "A2"));
        Assert.Equal("Plan 1 0", On(f, "A1"));
        Assert.Equal("Plan 2 3", On(f, "A2"));
    }

    [Fact]
    public void Ground_is_read_written_back_and_must_name_a_storey()
    {
        var l = LayoutText.Parse(Text("ground: P1\n", "K1", "P1"));
        Assert.DoesNotContain(l.Errors, d => true);
        Assert.Equal("P1", l.Ground);
        Assert.Contains("ground: P1\n", LayoutText.Write(l));
        Assert.Contains(LayoutText.Parse(Text("ground: P9\n", "K1", "P1")).Errors, d => d.Message.Contains("ground: P9") && d.Message.Contains("K1, P1"));
        Assert.Contains(LayoutText.Parse(Text("ground: P1\nground: K1\n", "K1", "P1")).Errors, d => d.Message.Contains("One ground:"));
    }
}
