using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Support tool's choices (the Supports group's split button): Fixed, Pinned, Roller allowing X and Y, Roller allowing only X,
/// Roller allowing only Y, and Custom. Each places the six degrees of freedom it stands for and reads back as its own kind, and a
/// roller allowing one direction holds the other horizontal direction.
/// </summary>
public class SupportPresetTests
{
    const string Held = "held", Free = "free";

    static (Fixture F, string Ground, string Beam) Beam(bool alongY, double length = 6.0)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B20x40",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.2, ["depth"] = 0.4 },
            ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var beam = (string)f.Run("structure.addBeam", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = alongY ? 0 : length, ["y2"] = alongY ? length : 0, ["typeId"] = beamType,
        })!["id"]!;
        f.Run("analysis.defaultCases", []);
        return (f, f.Storey, beam);
    }

    static JsonObject Supports(Fixture f) => f.Session.Query("analysis.supports", [])!.AsObject();

    static JsonObject NodeAt(Fixture f, double x, double y) =>
        Supports(f)["nodes"]!.AsArray().Select(n => n!.AsObject())
            .Where(n => Math.Abs((double)n["at"]![0]! - x) < 1e-4 && Math.Abs((double)n["at"]![1]! - y) < 1e-4)
            .OrderBy(n => (double)n["at"]![2]!).First();

    static string Place(Fixture f, JsonObject node, string preset) =>
        (string)f.Run("analysis.placeSupport", new JsonObject { ["node"] = (string)node["node"]!, ["preset"] = preset })!["id"]!;

    static JsonObject Placed(Fixture f, string id) =>
        Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);

    static string[] Dofs(JsonObject support) => support["dofs"]!.AsArray().Select(x => (string)x!).ToArray();

    [Theory]
    [InlineData("fixed", "fixed", new[] { Held, Held, Held, Held, Held, Held })]
    [InlineData("pinned", "pinned", new[] { Held, Held, Held, Free, Free, Free })]
    [InlineData("roller", "roller", new[] { Free, Free, Held, Free, Free, Free })]
    [InlineData("rollerAlongX", "rollerAlongX", new[] { Free, Held, Held, Free, Free, Free })]
    [InlineData("rollerAlongY", "rollerAlongY", new[] { Held, Free, Held, Free, Free, Free })]
    [InlineData("custom", "custom", new[] { Free, Free, Free, Free, Free, Free })]
    public void Each_preset_the_Support_tool_offers_places_its_six_degrees_of_freedom_and_reads_back_as_its_kind(string preset, string kind, string[] dofs)
    {
        var (f, _, _) = Beam(alongY: false);
        var id = Place(f, NodeAt(f, 0, 0), preset);
        var support = Placed(f, id);
        Assert.Equal(dofs, Dofs(support));
        Assert.Equal(kind, (string?)support["kind"]);
        Assert.Equal(dofs.Count(s => s == Held), (int)support["held"]!);
    }

    [Fact]
    public void Choosing_a_roller_for_a_placed_support_changes_its_degrees_of_freedom_in_one_undo_step()
    {
        var (f, _, _) = Beam(alongY: false);
        var id = Place(f, NodeAt(f, 0, 0), "pinned");
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = id, ["preset"] = "rollerAlongX" });
        Assert.Equal(["free", "held", "held", "free", "free", "free"], Dofs(Placed(f, id)));
        Assert.Equal("rollerAlongX", (string?)Placed(f, id)["kind"]);
        f.Session.Undo();
        Assert.Equal("pinned", (string?)Placed(f, id)["kind"]);
    }

    [Fact]
    public void Six_states_written_one_by_one_that_make_a_roller_allowing_one_direction_are_read_as_that_roller()
    {
        var (f, _, _) = Beam(alongY: false);
        var id = (string)f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = (string)NodeAt(f, 0, 0)["node"]!,
            ["dofs"] = new JsonArray(Held, Free, Held, Free, Free, Free),
        })!["id"]!;
        Assert.Equal("rollerAlongY", (string?)Placed(f, id)["kind"]);
        // A spring on the free direction is no longer a plain roller: it is Custom.
        f.Run("analysis.setNodeSupport", new JsonObject
        {
            ["id"] = id,
            ["dofs"] = new JsonArray(Held, "spring", Held, Free, Free, Free),
            ["springs"] = new JsonArray(null, 500, null, null, null, null),
        });
        Assert.Equal("custom", (string?)Placed(f, id)["kind"]);
    }

    [Fact]
    public void An_unknown_preset_is_refused_and_the_refusal_names_every_roller()
    {
        var (f, _, _) = Beam(alongY: false);
        var ex = Assert.Throws<CommandException>(() => Place(f, NodeAt(f, 0, 0), "rollerSideways"));
        Assert.Contains("rollerAlongX", ex.Message);
        Assert.Contains("rollerAlongY", ex.Message);
        Assert.Empty(Supports(f)["supports"]!.AsArray());
    }

    /// <summary>
    /// A beam fixed at one end and carrying a load along its own axis at midspan, a placed support at its other end: the support's
    /// direction along the beam decides whether it takes part of the load (held) or none (free to slide). The fixed end keeps the
    /// beam from turning, which a roller free to slide across it would otherwise allow.
    /// </summary>
    static double AxialReactionAtFarEnd(bool alongY, string preset)
    {
        var (f, ground, _) = Beam(alongY);
        var near = NodeAt(f, 0, 0);
        var far = alongY ? NodeAt(f, 0, 6) : NodeAt(f, 6, 0);
        var z = (double)near["at"]![2]!;
        Place(f, near, "fixed");
        Place(f, far, preset);
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = ground, ["at"] = new JsonArray(alongY ? 0 : 3, alongY ? 3 : 0), ["z"] = z, ["value"] = 10, ["direction"] = alongY ? "+y" : "+x",
        });
        var run = f.Session.Query("analysis.run", [])!.AsObject();
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = f.Session.Query("analysis.results", new JsonObject { ["case"] = "Q-A" })!.AsObject();
        var reaction = res["reactions"]!.AsArray().Select(x => x!.AsObject()).Single(r => (string?)r["node"] == (string)far["node"]!);
        return Math.Abs((double)reaction["f"]![alongY ? 1 : 0]!);
    }

    [Theory]
    [InlineData(false, "rollerAlongX", 0.0)]
    [InlineData(false, "rollerAlongY", 5.0)]
    [InlineData(false, "roller", 0.0)]
    [InlineData(true, "rollerAlongY", 0.0)]
    [InlineData(true, "rollerAlongX", 5.0)]
    [InlineData(true, "roller", 0.0)]
    public void A_roller_slides_along_the_direction_it_allows_and_holds_the_other_one(bool alongY, string preset, double expected)
    {
        // 10 kN along the beam at midspan: a support that holds the beam's axis shares it with the fixed end (5 kN each), one free to slide there takes none.
        Assert.Equal(expected, AxialReactionAtFarEnd(alongY, preset), 4);
    }
}
