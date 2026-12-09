using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// What a dimension placed with the Dimension tool holds on (forum topic 432): at a corner or a T the face across the string,
/// and the reference the tool was told to hold on (a face, a core face, the centre of the core, the axis), so a placed
/// dimension drives its walls as one made from a temporary dimension does.
/// </summary>
public class DimensionHoldTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    /// <summary>A room's south and west walls and a partition from the south wall at x = 3, all 250 mm of one layer.</summary>
    static (Fixture F, string South, string West, string Middle) Room()
    {
        var f = F();
        var type = f.Type("Block 25", ("Concrete", 0.25, true));
        var south = f.Wall(0, 0, 6, 0, type);
        var west = f.Wall(0, 5, 0, 0, type);
        var middle = f.Wall(3, 0, 3, 5, type);
        return (f, south, west, middle);
    }

    static string View(Fixture f) => "plan:" + f.Storey;

    static List<DimEndRef?> Refs(Fixture f, string dim) => Dimensions.Stations(f.Model.Get(dim)!).Select(s => s.Ref).ToList();

    static (List<Vec2> Pts, bool Orphan) Drawn(Fixture f, string dim)
    {
        var drawing = Views.Generate(f.Session.Reader, Views.Find(f.Model, View(f))!).Drawing!;
        return Dimensions.Points(f.Model, "plan", f.Model.Get(dim)!, drawing);
    }

    static double X(Fixture f, string wall) => f.Model.Get(wall)!.Attrs["start"]![0]!.GetValue<double>();

    [Fact]
    public void A_point_on_a_corner_or_a_T_holds_on_the_face_across_the_string_and_typing_the_value_moves_that_wall()
    {
        var (f, _, west, middle) = Room();
        // The room's outer south-west corner and the corner where the partition meets the south wall's inner face, as the
        // Endpoint snap gives them: each lies on two faces, the south wall's and the one across the string.
        var dim = (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = View(f), ["pts"] = new JsonArray(new JsonArray(-0.125, -0.125), new JsonArray(2.875, 0.125)), ["at"] = new JsonArray(1.5, 2.5), ["dir"] = new JsonArray(1, 0),
        })!["id"]!;
        var refs = Refs(f, dim);
        Assert.Equal(west, refs[0]!.Element);
        Assert.Equal(middle, refs[1]!.Element);
        f.Run("drafting.setDimensionValue", new JsonObject { ["id"] = dim, ["value"] = 3.5 });
        Assert.Equal(3.5, X(f, middle), 6);
        Assert.Equal(0, X(f, west), 6);
        // An aligned dimension (no dir) measures along its points: the same faces.
        var aligned = (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = View(f), ["a"] = new JsonArray(-0.125, -0.125), ["b"] = new JsonArray(3.375, -0.125), ["at"] = new JsonArray(1.5, -1),
        })!["id"]!;
        Assert.Equal(west, Refs(f, aligned)[0]!.Element);
    }

    /// <summary>Two walls of plaster 20, brick 250 (core) and insulation 100 along y at x = 0 and x = 5; their core centred on the axis.</summary>
    static (Fixture F, string W1, string W2) Layered()
    {
        var f = F();
        var type = f.Type("Layered 370", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Insulation", 0.1, false));
        return (f, f.Wall(0, 0, 0, 5, type), f.Wall(5, 0, 5, 5, type));
    }

    static string Dim(Fixture f, (double X, double Y)[] pts, string?[]? holds = null)
    {
        var a = new JsonObject
        {
            ["viewId"] = View(f), ["pts"] = new JsonArray(pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y)).ToArray()), ["at"] = new JsonArray(2.5, 4), ["dir"] = new JsonArray(1, 0),
        };
        if (holds != null) a["holds"] = new JsonArray(holds.Select(h => h == null ? null : (JsonNode)JsonValue.Create(h)!).ToArray());
        return (string)f.Run("drafting.addDimension", a)!["id"]!;
    }

    static double[] Faces(Fixture f, string wall) =>
        f.Session.Query("view.dimLines", new JsonObject { ["id"] = wall })!["lines"]!.AsArray().OfType<JsonObject>().First(l => (string)l["id"]! == wall)["faces"]!.AsArray().Select(x => (double)x!).ToArray();

    [Fact]
    public void A_point_told_to_hold_on_a_wall_keeps_the_reference_it_was_placed_on_even_one_the_view_does_not_draw()
    {
        var (f, w1, w2) = Layered();
        // The walls run along +y: left of the axis is −x. The plaster's face (layer 1, right) at x = +0.145, the core's at ±0.125.
        var faces = Faces(f, w1);
        Assert.Equal(-0.145, faces.Min(), 6);
        // The plaster face, the core face of the other wall and the other wall's axis.
        var dim = Dim(f, [(0.145, 2), (4.875, 2), (5, 2)], [w1, w2, w2]);
        var refs = Refs(f, dim);
        Assert.All(refs, r => Assert.NotNull(r));
        var (pts, orphan) = Drawn(f, dim);
        Assert.False(orphan);
        Assert.Equal([0.145, 4.875, 5.0], pts.Select(p => Math.Round(p.X, 6)));
        Assert.Equal("axis", refs[2]!.Kind);
        // The first wall moved 1 m east: its point goes with it, still on the plaster's line.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = w1, ["x1"] = 1, ["y1"] = 0, ["x2"] = 1, ["y2"] = 5 });
        Assert.Equal(1.145, Drawn(f, dim).Pts[0].X, 6);
        // Typing the first segment's value moves the second wall (and what follows it), its core face kept 3000 from the plaster.
        f.Run("drafting.setDimensionValue", new JsonObject { ["id"] = dim, ["value"] = 3, ["segment"] = 0 });
        Assert.Equal(4.27, X(f, w2), 6);
        Assert.Equal([1.145, 4.145, 4.27], Drawn(f, dim).Pts.Select(p => Math.Round(p.X, 6)));
    }

    [Fact]
    public void Without_holds_a_point_is_found_as_before()
    {
        var (f, w1, w2) = Layered();
        var dim = Dim(f, [(0.125, 2), (4.875, 2)]);
        var refs = Refs(f, dim);
        Assert.Equal(w1, refs[0]!.Element);
        Assert.Equal(w2, refs[1]!.Element);
        Assert.Equal("edge", refs[0]!.Kind);
        // Told to hold on an element it is not on (or one that is gone): found as any point is.
        var other = Dim(f, [(0.125, 3), (4.875, 3)], [w2, "nothing"]);
        Assert.Equal(w1, Refs(f, other)[0]!.Element);
        Assert.Equal(w2, Refs(f, other)[1]!.Element);
    }

    [Fact]
    public void A_line_beside_an_axis_and_a_point_in_an_element_s_frame_go_to_the_file_and_back()
    {
        var axis = new DimEndRef("axis", "w", default, default, S: 1.5, S2: 2.5, Off: -0.05);
        var back = DimEndRef.From(axis.ToJson())!;
        Assert.Equal(-0.05, back.Off, 9);
        Assert.Equal(2.5, back.S2!.Value, 9);
        Assert.NotEqual(DimensionSegments.RefKey(back), DimensionSegments.RefKey(axis with { Off = 0 }));
        var local = new DimEndRef("local", "c", default, default, new Vec2(0.1, -0.2));
        var again = DimEndRef.From(local.ToJson())!;
        Assert.Equal("local", again.Kind);
        Assert.Equal(new Vec2(0.1, -0.2), again.Local);
    }
}
