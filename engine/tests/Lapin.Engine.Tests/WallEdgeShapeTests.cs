using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's free top and bottom shaped as its free ends (GitHub #381, decisions 4993–4996; docs/plan-opening-wraps.md §7, stage 1):
/// wrapped and returned layers at the top and the bottom, one face or both, the layers' priorities (decision 4938), the bottom
/// only when free or set free (a bearing pad), the outer layer one body round the corner with a returned end, the old
/// <c>wrapTop</c> built as before, the wall's outline and volume unmoved, one undo step, GlobalIds kept.
/// </summary>
public sealed class WallEdgeShapeTests
{
    const double Length = 5, Height = 3;
    const double Render = 0.02, Insulation = 0.10, Brick = 0.20, Plaster = 0.015;
    const double W = Render + Insulation + Brick + Plaster;

    static JsonObject L(string material, double thickness, bool core = false, int? priority = null)
    {
        var o = new JsonObject { ["material"] = material, ["thickness"] = thickness, ["core"] = core };
        if (priority is { } p) o["priority"] = p;
        return o;
    }

    /// <summary>An insulated wall: render, insulation, a brick core, plaster (layer 0 is the render, layer 1's face is R).</summary>
    static string Type(Fixture f, JsonObject? top = null, JsonObject? bottom = null, string? wrapTop = null)
    {
        var a = new JsonObject { ["name"] = "Insulated brick", ["layers"] = new JsonArray(L("Render", Render), L("EPS", Insulation), L("Brick", Brick, true), L("Plaster", Plaster)) };
        if (top != null) a["topShape"] = top;
        if (bottom != null) a["bottomShape"] = bottom;
        if (wrapTop != null) a["wrapTop"] = wrapTop;
        return (string)f.Run("architecture.createWallType", a)!["id"]!;
    }

    static JsonObject Shape(string shape, string face = "first", int? layers = null, bool free = false)
    {
        var o = new JsonObject { ["shape"] = shape, ["face"] = face };
        if (layers is { } n) o["layers"] = n;
        if (free) o["free"] = true;
        return o;
    }

    static List<GeometryPart> Parts(Fixture f, string id, int layer) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == $"layer:{layer}").ToList();
    static List<Vec3> Vertices(Fixture f, string id, int layer) => Parts(f, id, layer).SelectMany(p => p.Solid.Vertices).ToList();
    static double Volume(Fixture f, string id, int layer) => Parts(f, id, layer).Sum(p => Measure.Volume(p.Solid));
    static double All(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static double Top(Fixture f, string id, int layer) => Vertices(f, id, layer).Max(v => v.Z);
    static double Bottom(Fixture f, string id, int layer) => Vertices(f, id, layer).Min(v => v.Z);
    static IReadOnlyList<string> Problems(Fixture f, string id) => f.Session.Geometry(id)!.Diagnostics ?? [];
    /// <summary>How wide a layer is across the wall at a height (its vertices there).</summary>
    static double WidthAt(Fixture f, string id, int layer, double z)
    {
        var at = Vertices(f, id, layer).Where(v => Math.Abs(v.Z - z) < 1e-6).ToList();
        return at.Max(v => v.Y) - at.Min(v => v.Y);
    }

    [Fact]
    public void A_returned_top_turns_the_render_and_the_insulation_over_the_core_and_the_wall_keeps_its_volume()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, top: Shape("return")), height: Height);
        Assert.Empty(Problems(f, wall));
        // Every layer of the face up to the core turns: the render over all, the insulation inside it; core and plaster stop under them.
        Assert.Equal(Height, Top(f, wall, 0), 6);
        Assert.Equal(Height - Render, Top(f, wall, 1), 6);
        Assert.Equal(Height - Render - Insulation, Top(f, wall, 2), 6);
        Assert.Equal(Height - Render - Insulation, Top(f, wall, 3), 6);
        Assert.Single(Parts(f, wall, 0));
        Assert.Single(Parts(f, wall, 1));
        Assert.Equal(W, WidthAt(f, wall, 0, Height), 6);
        Assert.Equal(W - Render, WidthAt(f, wall, 1, Height - Render), 6);
        Assert.Equal(Length * Height * Render + Length * (W - Render) * Render, Volume(f, wall, 0), 6);
        Assert.Equal(Length * (Height - Render) * Insulation + Length * (Brick + Plaster) * Insulation, Volume(f, wall, 1), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        // The bottom stays straight: nothing set there.
        foreach (var layer in new[] { 0, 1, 2, 3 }) Assert.Equal(0, Bottom(f, wall, layer), 6);
    }

    [Fact]
    public void Turned_layers_at_the_top_keep_the_priorities_and_a_plain_wrap_of_a_ranked_leaf_stops_at_the_core()
    {
        var f = new Fixture();
        // The cavity wall of GitHub #380: render, a core ranked 60, air, a leaf ranked 50, plasterboard; two layers of the L face.
        const double R = 0.02, C = 0.11, A = 0.05, Lf = 0.25, B = 0.015;
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Cavity brick",
            ["layers"] = new JsonArray(L("Render", R), L("Brick", C, true, 60), L("Air", A), L("Brick", Lf, priority: 50), L("Plasterboard", B)),
            ["topShape"] = Shape("return", "last", 2),
        })!["id"]!;
        var wall = f.Wall(0, 0, Length, 0, type, height: Height);
        Assert.Empty(Problems(f, wall));
        Assert.Equal(Height, Top(f, wall, 4), 6);
        Assert.Equal(Height - B, Top(f, wall, 3), 6);
        Assert.Equal(Height - B - Lf, Top(f, wall, 2), 6);
        // The core outranks the leaf: it and the render run on to the top.
        Assert.Equal(Height, Top(f, wall, 1), 6);
        Assert.Equal(Height, Top(f, wall, 0), 6);
        Assert.Equal(B + Lf + A, WidthAt(f, wall, 4, Height), 6);
        Assert.Equal(Length * (R + C + A + Lf + B) * Height, All(f, wall), 6);
    }

    [Fact]
    public void Both_faces_returned_at_the_top_meet_on_the_core_and_close_round_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, Length, 0, Type(f, top: Shape("return", "both")), height: Height);
        Assert.Empty(Problems(f, wall));
        // Render and insulation from the R face, plaster from the L face, each over the core to the middle of what they leave.
        Assert.Equal(Height, Top(f, wall, 0), 6);
        Assert.Equal(Height, Top(f, wall, 3), 6);
        var leave = W - (Render + Insulation) - Plaster;
        var render = Vertices(f, wall, 0).Where(v => Math.Abs(v.Z - Height) < 1e-6).ToList();
        var plaster = Vertices(f, wall, 3).Where(v => Math.Abs(v.Z - Height) < 1e-6).ToList();
        // The two tops meet: the render's reach is the plaster's start, on the middle of the core.
        Assert.Equal(W, render.Max(v => v.Y) - render.Min(v => v.Y) + plaster.Max(v => v.Y) - plaster.Min(v => v.Y), 6);
        Assert.Equal(Render + Insulation + leave / 2, render.Max(v => v.Y) - render.Min(v => v.Y), 6);
        // The core stops as each side's turns: deepest on the R side, less under the plaster, in one body.
        Assert.Equal(Height - Plaster, Top(f, wall, 2), 6);
        Assert.Single(Parts(f, wall, 2));
        Assert.Equal(Length * (Brick * Height - leave / 2 * (Render + Insulation) - leave / 2 * Plaster), Volume(f, wall, 2), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
    }

    [Fact]
    public void A_bottom_is_shaped_when_nothing_is_under_it_or_when_set_free_on_a_bearing_pad()
    {
        var f = new Fixture();
        var type = Type(f, bottom: Shape("wrap"));
        var wall = f.Wall(0, 0, Length, 0, type, height: Height);
        Assert.Empty(Problems(f, wall));
        // Nothing under it: the render caps the bottom, every other layer stands its thickness over the base.
        Assert.Equal(0, Bottom(f, wall, 0), 6);
        foreach (var layer in new[] { 1, 2, 3 }) Assert.Equal(Render, Bottom(f, wall, layer), 6);
        Assert.Equal(W, WidthAt(f, wall, 0, 0), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
        // A floor under it: its bottom is not free, so it is straight.
        static JsonArray P(double x, double y) => new(x, y);
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(P(-1, -1), P(6, -1), P(6, 1), P(-1, 1)), ["offset"] = 0 });
        foreach (var layer in new[] { 0, 1, 2, 3 }) Assert.Equal(0, Bottom(f, wall, layer), 6);
        // Set free (a precast panel on a bearing pad): shaped whatever it stands on, one undo step.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["bottomShape"] = Shape("wrap", free: true) });
        foreach (var layer in new[] { 1, 2, 3 }) Assert.Equal(Render, Bottom(f, wall, layer), 6);
        f.Session.Undo();
        Assert.Equal(0, Bottom(f, wall, 2), 6);
    }

    [Fact]
    public void A_returned_end_meeting_a_returned_top_has_its_outer_layer_round_the_corner_in_one_piece()
    {
        var f = new Fixture();
        var type = (string)f.Run("architecture.createWallType", new JsonObject
        {
            ["name"] = "Panel",
            ["layers"] = new JsonArray(L("Render", Render), L("EPS", Insulation), L("Brick", Brick, true), L("Plaster", Plaster)),
            ["endShape"] = Shape("return"),
            ["topShape"] = Shape("return"),
        })!["id"]!;
        var wall = f.Wall(0, 0, Length, 0, type, height: Height);
        Assert.Empty(Problems(f, wall));
        // The render: one body over both ends and the top; the insulation one body inside it; the core short of all three.
        Assert.Single(Parts(f, wall, 0));
        Assert.Single(Parts(f, wall, 1));
        var core = Vertices(f, wall, 2);
        Assert.Equal(Height - Render - Insulation, core.Max(v => v.Z), 6);
        Assert.Equal(Render + Insulation, core.Min(v => v.X), 6);
        Assert.Equal(Length - Render - Insulation, core.Max(v => v.X), 6);
        // The render at the corner: its top goes on to the wall's end, its end up to the wall's top.
        var render = Vertices(f, wall, 0);
        Assert.Equal(0, render.Min(v => v.X), 6);
        Assert.Equal(Length, render.Max(v => v.X), 6);
        Assert.Equal(Height, render.Max(v => v.Z), 6);
        Assert.Equal(Length * W * Height, All(f, wall), 6);
    }

    [Fact]
    public void The_old_wrap_at_top_builds_as_before_and_a_wall_with_no_shape_is_unchanged()
    {
        var f = new Fixture();
        var plain = f.Wall(0, 0, Length, 0, Type(f), height: Height);
        foreach (var layer in new[] { 0, 1, 2, 3 })
        {
            Assert.Equal(Height, Top(f, plain, layer), 6);
            Assert.Equal(0, Bottom(f, plain, layer), 6);
            Assert.Single(Parts(f, plain, layer));
        }
        var old = f.Wall(0, 3, Length, 3, Type(f, wrapTop: "first"), height: Height);
        var shaped = f.Wall(0, 6, Length, 6, Type(f, top: Shape("wrap")), height: Height);
        foreach (var layer in new[] { 0, 1, 2, 3 })
        {
            Assert.Equal(Top(f, old, layer), Top(f, shaped, layer), 6);
            Assert.Equal(Volume(f, old, layer), Volume(f, shaped, layer), 6);
        }
        Assert.Equal(Height - Render, Top(f, old, 2), 6);
        Assert.Equal(Length * Height * Render + Length * (W - Render) * Render, Volume(f, old, 0), 6);
    }

    [Fact]
    public void The_old_wrap_at_top_reads_neither_the_priorities_nor_the_marks_and_a_top_shape_reads_both()
    {
        var f = new Fixture();
        // A fair-faced leaf ranked 50 outside, insulation, a core ranked 60: the old wrap ran over the whole width, a top shape stops at the core.
        JsonObject Ranked(string? wrapTop, JsonObject? top) => new()
        {
            ["name"] = "Leaf " + (wrapTop ?? "shape"),
            ["layers"] = new JsonArray(L("Brick", 0.1, priority: 50), L("EPS", Insulation), L("Concrete", Brick, true, 60)),
            ["wrapTop"] = wrapTop, ["topShape"] = top,
        };
        var oldType = (string)f.Run("architecture.createWallType", Ranked("first", null))!["id"]!;
        var newType = (string)f.Run("architecture.createWallType", Ranked(null, Shape("wrap")))!["id"]!;
        var old = f.Wall(0, 0, Length, 0, oldType, height: Height);
        var shaped = f.Wall(0, 3, Length, 3, newType, height: Height);
        Assert.Equal(Height - 0.1, Top(f, old, 2), 6);
        Assert.Equal(0.1 + Insulation + Brick, WidthAt(f, old, 0, Height), 6);
        Assert.Equal(Height, Top(f, shaped, 2), 6);
        Assert.Equal(Height - 0.1, Top(f, shaped, 1), 6);
        Assert.Equal(0.1 + Insulation, WidthAt(f, shaped, 0, Height), 6);
        Assert.Equal(Length * (0.1 + Insulation + Brick) * Height, All(f, shaped), 6);
    }

    [Fact]
    public void A_walls_own_shape_wins_over_its_types_in_one_undo_step_and_keeps_its_global_ids()
    {
        var f = new Fixture();
        var type = Type(f);
        var wall = f.Wall(0, 0, Length, 0, type, height: Height);
        var ids = f.Model.Entities.Select(e => e.Id).ToHashSet();
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["topShape"] = Shape("return", "last") });
        // The plaster caps the top (the L face, up to the core).
        Assert.Equal(Height, Top(f, wall, 3), 6);
        Assert.Equal(Height - Plaster, Top(f, wall, 0), 6);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["topShape"] = Shape("return", "first", 1) });
        Assert.Equal(Height, Top(f, wall, 0), 6);
        Assert.Equal(Height - Render, Top(f, wall, 3), 6);
        Assert.True(ids.IsSubsetOf(f.Model.Entities.Select(e => e.Id).ToHashSet()));
        f.Session.Undo();
        Assert.Equal(Height - Plaster, Top(f, wall, 0), 6);
        // Null gives it back to its type; straight on the wall wins over the type; anything else is refused.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["topShape"] = "straight" });
        Assert.Equal(Height, Top(f, wall, 0), 6);
        Assert.Equal(Height, Top(f, wall, 3), 6);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["topShape"] = null });
        Assert.Equal(Height - Plaster, Top(f, wall, 0), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["topShape"] = "chamfer" }));
        Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["bottomShape"] = Shape("return", "middle") }));
        // Turned layers deeper than a quarter of the height leave the top straight, and the Problems panel says why.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["height"] = 0.4 });
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["topShape"] = Shape("return", "first", 3) });
        Assert.Contains(Problems(f, wall), p => p.Contains("its top") && p.Contains("quarter"));
    }
}
