using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A window's sill and reveal in plan, and a sill of a fixed depth (forum topic 393, benlungu's picture of a Lapin plan; decisions
/// 1640–1642): the parapet's layer lines under a sill are hidden by it; a reveal lined in the wall's face material joins the wall's
/// layer in plan as it does in 3D; a sill's depth measured past the wall's face (one type for any wall) or from the frame (a fixed depth).
/// </summary>
public class OpeningSillPlanTests
{
    // The wall runs along +x at y = 0 with its exterior at −y: render −0.31…−0.30, EPS …−0.15, brick …0.15, plaster …0.165.
    const double Render = 0.01;

    static (Fixture F, string Wall, string Window) Scene(JoineryDetails details, double brick = 0.3, bool every = false)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        if (every) f.EveryLayerInPlans();
        var type = f.Type("ETICS " + brick, ("Render", Render, false), ("EPS", 0.15, false), ("Brick", brick, true), ("Plaster", 0.015, false));
        var wall = f.Wall(0, 0, 6, 0, type);
        var spec = JoinerySpec.DefaultWindow("W " + brick) with { Details = details };
        var t = (string)f.Run("architecture.createJoineryType", new JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var w = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3, ["typeId"] = t })!["id"]!;
        f.Run("architecture.setJoineryPosition", new JsonObject { ["ids"] = new JsonArray(w), ["from"] = "core", ["distance"] = 0 });
        return (f, wall, w);
    }

    /// <summary>The plan's segments on the pens of a layer (CUT, SEEN, HIDDEN), as (a, b).</summary>
    static List<(Vec2 A, Vec2 B)> Segments(Fixture f, params string[] layers)
    {
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = "plan:" + f.Storey })!;
        var o = new List<(Vec2, Vec2)>();
        foreach (var pen in d["pens"]!.AsArray().OfType<JsonObject>())
            if (layers.Contains((string?)pen["layer"]) && pen["segments"] is JsonArray s)
                for (var k = 0; k + 3 < s.Count; k += 4) o.Add((new Vec2((double)s[k]!, (double)s[k + 1]!), new Vec2((double)s[k + 2]!, (double)s[k + 3]!)));
        return o;
    }

    /// <summary>Whether a segment runs along y = <paramref name="y"/> over x = <paramref name="x"/>.</summary>
    static bool AlongY(List<(Vec2 A, Vec2 B)> segs, double y, double x) =>
        segs.Any(s => Math.Abs(s.A.Y - y) < 1e-6 && Math.Abs(s.B.Y - y) < 1e-6 && Math.Min(s.A.X, s.B.X) < x && Math.Max(s.A.X, s.B.X) > x);

    /// <summary>Whether a segment runs along x = <paramref name="x"/> over y = <paramref name="y"/>.</summary>
    static bool AlongX(List<(Vec2 A, Vec2 B)> segs, double x, double y) =>
        segs.Any(s => Math.Abs(s.A.X - x) < 1e-6 && Math.Abs(s.B.X - x) < 1e-6 && Math.Min(s.A.Y, s.B.Y) < y && Math.Max(s.A.Y, s.B.Y) > y);

    [Fact]
    public void An_exterior_sill_hides_the_parapets_layer_lines_under_it_in_plan()
    {
        // Without a sill the parapet's top shows its layers seen under the cut: the render's back at y = −0.30 across the opening.
        var (bare, _, _) = Scene(new JoineryDetails());
        Assert.True(AlongY(Segments(bare, "SEEN"), -0.30, 3.3));
        // An exterior sill from the frame (on the core's face, y = −0.15) to 40 mm past the facade covers it: no line seen or hidden there.
        var (f, _, w) = Scene(new JoineryDetails(SillOutside: new JoinerySill(true, 0.04, 0.02, 0.02, 5)));
        var under = Segments(f, "SEEN", "HIDDEN", "BEYOND");
        Assert.False(AlongY(under, -0.30, 3.3));
        Assert.DoesNotContain(under, s => s.A.Y < -0.155 && s.A.Y > -0.345 && s.B.Y < -0.155 && s.B.Y > -0.345 && Math.Abs(s.A.Y - s.B.Y) < 1e-6 && s.A.X > 2.45 && s.A.X < 3.55);
        // The sill's own outline is still drawn: its front edge 40 mm past the facade.
        Assert.True(AlongY(Segments(f, "SEEN"), -0.35, 3.3));
        // The wall's cut is untouched: its render's back runs on beside the opening.
        Assert.True(AlongY(Segments(f, "CUT"), -0.30, 1.0));
        Assert.Contains(f.Session.Geometry(w)!.Parts, p => p.Key == "sill:outside" && p.CoversInPlan);
    }

    [Fact]
    public void A_reveal_in_the_walls_face_material_joins_the_walls_layer_in_plan()
    {
        // The reveal lined with the render (10 mm), as the wall's face layer: the wall is cut back to x = 2.39, the reveal between
        // 2.39 and the opening's side at 2.40.
        var (f, _, w) = Scene(new JoineryDetails(new JoineryReveal("material", "Render", Render)), every: true);
        Assert.Contains(f.Session.Geometry(w)!.Parts, p => p.Key == "reveal:outside" && p.CutInPlan);
        var cut = Segments(f, "CUT");
        // The reveal is cut in plan: its face to the opening is a cut line, over the render's band (y −0.31…−0.30) …
        Assert.True(AlongX(cut, 2.40, -0.305));
        // … and where it meets the wall's render there is no line: one material, one band.
        Assert.False(AlongX(cut, 2.39, -0.305));
        // Against the EPS behind it (another material), the line stays.
        Assert.True(AlongX(cut, 2.39, -0.2));
        // In a material of its own, the line between them stays too.
        var (g, _, _) = Scene(new JoineryDetails(new JoineryReveal("material", "Stone", Render)), every: true);
        Assert.True(AlongX(Segments(g, "CUT"), 2.39, -0.305));
        // A plan showing the walls without their finishes leaves the reveal's finish out too, as before.
        var (h, _, _) = Scene(new JoineryDetails(new JoineryReveal("material", "Render", Render)));
        Assert.False(AlongX(Segments(h, "CUT"), 2.40, -0.305));
    }

    [Fact]
    public void A_sill_of_a_fixed_depth_from_the_frame_is_as_deep_in_every_wall_and_one_past_the_face_follows_the_wall()
    {
        double Depth(JoinerySill sill, double brick)
        {
            var (f, _, w) = Scene(new JoineryDetails(SillOutside: sill), brick);
            return WindowSills.Of(f.Model, f.Model.Get(w)!).Single(s => s.Side == "exterior").Depth;
        }
        // Past the face (as always): 40 mm past the facade, from the frame on the core's face through 150 mm of EPS and 10 mm of render.
        var face = new JoinerySill(true, 0.04, 0.02, 0.02, 5);
        Assert.Equal(0.2, Depth(face, 0.3), 6);
        Assert.Equal(0.2, Depth(face, 0.4), 6);
        // From the frame: 250 mm whatever the wall; 50 mm of it past the facade.
        var fixedDepth = face with { Projection = 0.25, From = "frame" };
        Assert.Equal(0.25, Depth(fixedDepth, 0.3), 6);
        var (f, wall, w) = Scene(new JoineryDetails(SillOutside: fixedDepth));
        var part = f.Session.Geometry(w)!.Parts.Single(p => p.Key == "sill:outside");
        // In the world, the exterior at −y: the frame's face at −0.15, the sill's front 250 mm out.
        Assert.Equal(-0.40, Measure.Bounds(part.Solid)!.Value.Min.Y, 6);
        // Round trip: the type keeps it.
        var spec = Openings.SpecOf(f.Model, w)!;
        Assert.Equal("frame", spec.Details!.SillOutside!.From);
        Assert.Equal("frame", JoinerySpec.From(spec.ToJson())!.Details!.SillOutside!.From);
        // Shorter than the wall in front of the frame: the sill stops at the facade, never inside the wall.
        Assert.Equal(0.16, Depth(face with { Projection = 0.1, From = "frame" }, 0.3), 6);
        _ = wall;
    }
}
