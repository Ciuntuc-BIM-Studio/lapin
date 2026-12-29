using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Free ends that keep the layers' priorities (GitHub #380, decision 4938): a cavity wall (render, a brick core ranked 60, an air
/// gap, a brick leaf ranked 50, plasterboard) whose ends return two layers of one face. A turned layer ranked as a core crosses the
/// layers ranked under it and stops at the first ranked as high or higher, which runs on to the end; a number of layers may take
/// the core in. Both faces, both ends, a flipped wall; the wall's outline and volume never move.
/// </summary>
public sealed class WallEndPriorityTests
{
    const double Length = 5, Height = 3;
    const double Render = 0.02, Core = 0.11, Air = 0.05, Leaf = 0.25, Board = 0.015;
    const double W = Render + Core + Air + Leaf + Board;

    static JsonObject L(string material, double thickness, bool core = false, int? priority = null)
    {
        var o = new JsonObject { ["material"] = material, ["thickness"] = thickness, ["core"] = core };
        if (priority is { } p) o["priority"] = p;
        return o;
    }

    static string Type(Fixture f, JsonObject endShape, bool ranked = true) =>
        (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Cavity brick",
            ["layers"] = new JsonArray(L("Render", Render), L("Brick", Core, true, ranked ? 60 : null), L("Air", Air), L("Brick", Leaf, priority: ranked ? 50 : null), L("Plasterboard", Board)),
            ["endShape"] = endShape,
        })!["id"]!;

    static JsonObject Return(string face, int? layers = null)
    {
        var o = new JsonObject { ["shape"] = "return", ["face"] = face };
        if (layers is { } n) o["layers"] = n;
        return o;
    }

    static List<GeometryPart> Parts(Fixture f, string id, string key) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == key).ToList();
    static List<Vec3> Vertices(Fixture f, string id, int layer) => Parts(f, id, $"layer:{layer}").SelectMany(p => p.Solid.Vertices).ToList();
    static double Volume(Fixture f, string id, int layer) => Parts(f, id, $"layer:{layer}").Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static double PlanArea(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Where(p => p.Kind == "cut").Sum(p => Math.Abs(Polygon2.SignedArea(p.Points)));
    static IReadOnlyList<string> Problems(Fixture f, string id) => f.Session.Geometry(id)!.Diagnostics ?? [];

    /// <summary>How far a layer stops short of the start and of the end.</summary>
    static (double Start, double End) Short(Fixture f, string id, int layer)
    {
        var v = Vertices(f, id, layer);
        return (v.Min(p => p.X), Length - v.Max(p => p.X));
    }

    static void Ends(Fixture f, string id, int layer, double shortBy)
    {
        var (s, e) = Short(f, id, layer);
        Assert.Equal(shortBy, s, 6);
        Assert.Equal(shortBy, e, 6);
    }

    [Fact]
    public void The_last_faces_leaf_turns_and_stops_at_the_core_ranked_higher()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Return("last", 2)), height: Height);
        Assert.Empty(Problems(f, wall));
        // Plasterboard and leaf turn, closing the cavity; the core (60 over the leaf's 50) and the render run on to both ends.
        Ends(f, wall, 4, 0);
        Ends(f, wall, 3, Board);
        Ends(f, wall, 2, Board + Leaf);
        Ends(f, wall, 1, 0);
        Ends(f, wall, 0, 0);
        // The leaf turns across the air gap only, the plasterboard over it to the core's face.
        Assert.Equal((Length - 2 * Board) * Leaf * Height + 2 * Leaf * Air * Height, Volume(f, wall, 3), 6);
        Assert.Equal(Length * Board * Height + 2 * Board * (Leaf + Air) * Height, Volume(f, wall, 4), 6);
        var board = Vertices(f, wall, 4);
        Assert.Equal(Board + Leaf + Air, board.Max(p => p.Y) - board.Min(p => p.Y), 6);
        Assert.Equal(Length * Core * Height, Volume(f, wall, 1), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        Assert.Equal(Length * W, PlanArea(f, wall), 6);
    }

    [Fact]
    public void Two_layers_of_the_first_face_take_the_core_round_the_end_over_the_lower_ranked_ones()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Return("first", 2)), height: Height);
        Assert.Empty(Problems(f, wall));
        // Render and core turn; the core (60) crosses the air, the leaf (50) and the plasterboard to the other face.
        Ends(f, wall, 0, 0);
        Ends(f, wall, 1, Render);
        foreach (var layer in new[] { 2, 3, 4 }) Ends(f, wall, layer, Render + Core);
        var core = Vertices(f, wall, 1);
        Assert.Equal(W - Render, core.Max(p => p.Y) - core.Min(p => p.Y), 6);
        Assert.Equal((Length - 2 * Render) * Core * Height + 2 * Core * (Air + Leaf + Board) * Height, Volume(f, wall, 1), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        // Every layer of the face, as before, stops at the core: the render alone.
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = f.Model.OfClass(IfcClass.WallType).Single().Id, ["endShape"] = Return("first") });
        Ends(f, wall, 1, Render);
        Ends(f, wall, 3, Render);
        Assert.Equal(W, Vertices(f, wall, 0).Max(p => p.Y) - Vertices(f, wall, 0).Min(p => p.Y), 6);
    }

    [Fact]
    public void Without_priorities_a_finish_wraps_over_all_and_a_returned_core_still_crosses_the_finishes()
    {
        var f = new Fixture();
        // No priorities: the leaf is a finish (0); plasterboard and leaf turn across the whole wall, as before.
        var wall = f.Wall(0, 0, Length, 0, Type(f, Return("last", 2), ranked: false), height: Height);
        Ends(f, wall, 4, 0);
        Ends(f, wall, 3, Board);
        foreach (var layer in new[] { 0, 1, 2 }) Ends(f, wall, layer, Board + Leaf);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        // The core (50 by default) taken in by a number crosses the layers ranked under it.
        var g = new Fixture();
        var other = g.Wall(0, 0, Length, 0, Type(g, Return("first", 2), ranked: false), height: Height);
        foreach (var layer in new[] { 2, 3, 4 }) Ends(g, other, layer, Render + Core);
    }

    [Fact]
    public void A_flipped_wall_turns_the_same_layers_from_the_other_side()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Return("last", 2)), height: Height);
        var before = Vertices(f, wall, 4).Average(p => p.Y);
        f.Run("architecture.flipWall", new JsonObject { ["ids"] = new JsonArray(wall) });
        Assert.True(Math.Sign(Vertices(f, wall, 4).Average(p => p.Y)) != Math.Sign(before));
        Ends(f, wall, 4, 0);
        Ends(f, wall, 3, Board);
        Ends(f, wall, 2, Board + Leaf);
        Ends(f, wall, 1, 0);
        Ends(f, wall, 0, 0);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        Assert.Equal(Length * W, PlanArea(f, wall), 6);
    }

    [Fact]
    public void Both_faces_returned_meet_in_the_gap_the_leaf_stopped_short_of_the_core()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, Return("both", 2)), height: Height);
        Assert.Empty(Problems(f, wall));
        // Render and core turn from the R face, plasterboard and leaf from the L face; the leaf may not cross the core, so they
        // meet on the middle of what they leave (in the air gap), the core's side going no further than its face.
        Ends(f, wall, 0, 0);
        Ends(f, wall, 4, 0);
        Ends(f, wall, 1, Render);
        Ends(f, wall, 3, Board);
        var core = Vertices(f, wall, 1);
        var board = Vertices(f, wall, 4);
        Assert.Equal(core.Max(p => p.Y), board.Min(p => p.Y), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        Assert.Equal(Length * W, PlanArea(f, wall), 6);
    }

    /// <summary>
    /// A wall with no finish on its outer face: a brick leaf (ranked 50, not the core) outside, an air gap, the core (60), a render.
    /// A plain Wrapped end turns that one layer (GitHub #380 follow-up, decision 4992).
    /// </summary>
    static string Bare(Fixture f, JsonObject endShape, int leafRank = 50, int coreRank = 60) =>
        (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Fair-faced leaf",
            ["layers"] = new JsonArray(L("Brick", Leaf, priority: leafRank), L("Air", Air), L("Brick", Core, true, coreRank), L("Render", Render)),
            ["endShape"] = endShape,
        })!["id"]!;

    static JsonObject Wrapped(string face) => new() { ["shape"] = "wrap", ["face"] = face };

    [Fact]
    public void A_plain_wrap_of_a_core_ranked_outer_layer_closes_the_gap_and_stops_at_the_core_ranked_higher()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Bare(f, Wrapped("first")), height: Height);
        Assert.Empty(Problems(f, wall));
        // The leaf (50) turns across the air only; the core (60) and the render run on to both ends.
        Ends(f, wall, 0, 0);
        Ends(f, wall, 1, Leaf);
        Ends(f, wall, 2, 0);
        Ends(f, wall, 3, 0);
        var leaf = Vertices(f, wall, 0);
        Assert.Equal(Leaf + Air, leaf.Max(p => p.Y) - leaf.Min(p => p.Y), 6);
        Assert.Equal(Length * Leaf * Height + 2 * Leaf * Air * Height, Volume(f, wall, 0), 6);
        var w = Leaf + Air + Core + Render;
        Assert.Equal(Length * w * Height, All(f, wall), 6);
        Assert.Equal(Length * w, PlanArea(f, wall), 6);
    }

    [Fact]
    public void A_plain_wrap_of_a_layer_ranked_over_the_core_crosses_it_and_a_finish_still_wraps_over_all()
    {
        // The leaf ranked 70 over the core's 60: it crosses the air, the core and the render to the other face.
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Bare(f, Wrapped("first"), leafRank: 70), height: Height);
        foreach (var layer in new[] { 1, 2, 3 }) Ends(f, wall, layer, Leaf);
        var w = Leaf + Air + Core + Render;
        Assert.Equal(w, Vertices(f, wall, 0).Max(p => p.Y) - Vertices(f, wall, 0).Min(p => p.Y), 6);
        Assert.Equal(Length * w * Height, All(f, wall), 6);
        // The render on the other face is a finish (0): wrapped alone it runs over the whole end, as before.
        var g = new Fixture();
        var other = g.Wall(0, 0, Length, 0, Bare(g, Wrapped("last")), height: Height);
        foreach (var layer in new[] { 0, 1, 2 }) Ends(g, other, layer, Render);
        Assert.Equal(w, Vertices(g, other, 3).Max(p => p.Y) - Vertices(g, other, 3).Min(p => p.Y), 6);
    }
}
