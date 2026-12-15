using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Elements' parts named by what they mean (decision 3504, docs/plan-python-notebook-2.md §1.5): what <c>lapin.ref.edge</c>
/// and <c>lapin.ref.face</c> read. A wall's axis on its core and its exterior on its first layers' side, a floor's outline,
/// a beam's and a column's axis, a gable roof's ridge and eaves; the raw faces and edges marked fragile; a pick's part.
/// </summary>
public class ElementPartsTests
{
    static Fixture Make() => new(new ArchitectureModule(), new StructureModule());
    static JsonObject Part(Fixture f, string id, string part) => f.Session.Query("elements.part", new JsonObject { ["id"] = id, ["part"] = part })!.AsObject();
    static double[][] Points(JsonObject p) => p["points"]!.AsArray().Select(q => q!.AsArray().Select(x => Math.Round((double)x!, 4)).ToArray()).ToArray();
    static double[] Vec(JsonNode? n) => n!.AsArray().Select(x => Math.Round((double)x!, 4)).ToArray();
    static string[] Names(Fixture f, string id) =>
        f.Session.Query("elements.parts", new JsonObject { ["id"] = id })!["parts"]!.AsArray().Select(p => (string)p!["name"]!).ToArray();

    [Fact]
    public void A_wall_has_its_axis_on_the_core_and_its_exterior_on_its_first_layers_side()
    {
        var f = Make();
        var layered = f.Type("Plastered brick", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Insulation", 0.1, false));
        var w = f.Wall(0, 0, 6, 0, layered, height: 3);
        Assert.Equal(new[] { "axis", "exterior", "interior", "top", "bottom", "start", "end" }, Names(f, w));

        var axis = Part(f, w, "axis");
        Assert.Equal("edge", (string?)axis["kind"]);
        Assert.False((bool)axis["fragile"]!);
        Assert.Equal(new[] { new[] { 0.0, 0, 0 }, new[] { 6.0, 0, 0 } }, Points(axis));
        Assert.Equal(6, (double)axis["length"]!, 6);

        // The plaster (exterior) on the right of the axis: y = -0.145; the insulation (interior) on the left: y = 0.225.
        var ext = Part(f, w, "exterior");
        Assert.Equal("face", (string?)ext["kind"]);
        Assert.Equal(new[] { 0.0, -1, 0 }, Vec(ext["normal"]));
        Assert.All(Points(ext), p => Assert.Equal(-0.145, p[1], 4));
        Assert.Equal(18, (double)ext["area"]!, 6);
        Assert.All(Points(Part(f, w, "interior")), p => Assert.Equal(0.225, p[1], 4));
        Assert.All(Points(Part(f, w, "top")), p => Assert.Equal(3, p[2], 4));
        var bottom = Part(f, w, "bottom");
        Assert.Equal(new[] { 0.0, 0, -1 }, Vec(bottom["normal"]));
        Assert.All(Points(bottom), p => Assert.Equal(0, p[2], 4));
        Assert.Equal(new[] { -1.0, 0, 0 }, Vec(Part(f, w, "start")["normal"]));
        Assert.Equal(new[] { 1.0, 0, 0 }, Vec(Part(f, w, "end")["normal"]));
    }

    [Fact]
    public void A_floor_has_its_top_bottom_outline_and_sides()
    {
        var f = Make();
        var s = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)) })!["id"]!;
        var names = Names(f, s);
        Assert.Equal(new[] { "top", "outline", "bottom", "side[0]", "side[1]", "side[2]", "side[3]" }, names);
        var outline = Part(f, s, "outline");
        Assert.True((bool)outline["closed"]!);
        Assert.Equal(20, (double)outline["length"]!, 6);
        Assert.Equal(24, (double)Part(f, s, "top")["area"]!, 6);
        Assert.Equal(new[] { 0.0, 0, -1 }, Vec(Part(f, s, "bottom")["normal"]));
    }

    [Fact]
    public void A_beam_and_a_column_have_their_axis()
    {
        var f = Make();
        var b = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 })!["id"]!;
        var axis = Points(Part(f, b, "axis"));
        Assert.Equal(new[] { 0.0, 5 }, axis.Select(p => p[0]).ToArray());
        Assert.Contains("left", Names(f, b));
        Assert.Contains("bottom_left", Names(f, b));

        var c = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2, ["y"] = 1 })!["id"]!;
        var ca = Points(Part(f, c, "axis"));
        Assert.Equal(2, ca[0][0], 4);
        Assert.Equal(1, ca[0][1], 4);
        Assert.Equal(ca[0][0], ca[1][0], 4);
        Assert.True(ca[1][2] > ca[0][2]);
        Assert.Contains("side[0]", Names(f, c));
    }

    [Fact]
    public void A_gable_roof_has_its_ridge_over_the_middle_and_its_eaves_along_the_long_sides()
    {
        var f = Make();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey, ["style"] = "se_truss",   // a gable, 27°
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6)),
        })!["id"]!;
        var names = Names(f, roof);
        Assert.Contains("ridge", names);
        Assert.Contains("eave", names);
        Assert.Contains("top", names);
        Assert.Contains("outline", names);
        var ridge = Points(Part(f, roof, "ridge"));
        // The ridge along the long side, halfway across, above the eaves.
        Assert.Equal(ridge[0][1], ridge[1][1], 4);
        Assert.Equal(3, ridge[0][1], 1);
        var eave = Points(Part(f, roof, "eave"));
        Assert.True(ridge[0][2] > eave[0][2]);
        Assert.Equal("face", (string?)Part(f, roof, "top")["kind"]);
    }

    [Fact]
    public void Raw_faces_and_edges_are_there_and_fragile_and_an_unknown_part_is_refused_naming_the_parts()
    {
        var f = Make();
        var w = f.Wall(0, 0, 4, 0, height: 2.5);
        var all = f.Session.Query("elements.parts", new JsonObject { ["id"] = w })!.AsObject();
        Assert.True((int)all["faces"]! >= 6);
        Assert.True((int)all["edges"]! >= 12);
        var face = Part(f, w, "face:0");
        Assert.True((bool)face["fragile"]!);
        Assert.Equal("face", (string?)face["kind"]);
        var edge = Part(f, w, "edge:0");
        Assert.True((bool)edge["fragile"]!);
        Assert.Equal(2, Points(edge).Length);

        var ex = Assert.Throws<CommandException>(() => Part(f, w, "ridge"));
        Assert.Contains("axis", ex.Message);
        Assert.Null(f.Session.Query("elements.part", new JsonObject { ["id"] = "nothing", ["part"] = "axis" }));
    }

    [Fact]
    public void A_pick_takes_the_edge_near_it_else_the_named_face()
    {
        var f = Make();
        var w = f.Wall(0, 0, 4, 0, height: 2.5);              // of the default thickness, its axis at y = 0
        JsonObject? At(double[] p, double[]? n = null) => f.Session.Query("elements.partAt", new JsonObject
        {
            ["id"] = w, ["point"] = new JsonArray(p.Select(x => (JsonNode)x).ToArray()),
            ["normal"] = n == null ? null : new JsonArray(n.Select(x => (JsonNode)x).ToArray()),
        })?.AsObject();
        // In plan, on the axis: the axis; in 3D on the top, facing up: the top.
        Assert.Equal("axis", (string?)At([2, 0.01])!["name"]);
        var thick = Math.Abs(Points(Part(f, w, "exterior"))[0][1]);
        Assert.Equal("top", (string?)At([2, 0.02, 2.5], [0, 0, 1])!["name"]);
        Assert.Equal("exterior", (string?)At([2, -thick, 1.2], [0, -1, 0])!["name"]);
    }
}
