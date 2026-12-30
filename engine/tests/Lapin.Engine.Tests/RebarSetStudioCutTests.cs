using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// GitHub #307: a rebar set on a native wall whose end was chamfered with Studio (a triangle sketched on its face and pushed
/// through) is laid in the wall's real body, the one plans, sections and quantities read: each bar ends the cover inside the
/// nearest face, the slanted one included, at its local length; a wall left whole lays its bars as before.
/// </summary>
public class RebarSetStudioCutTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule(), new RebarModule());
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r) => (string)r!["id"]!;

    /// <summary>A 5 m wall 3 m high along x, its top east corner cut off through its thickness: the end slants from (4, 3) to (5, 1).</summary>
    static (Fixture F, string Wall, double Y0, double Y1) Chamfered()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var (min, max) = f.Bounds(wall);
        Assert.Equal(5, max.X, 6);
        Assert.Equal(0, min.Z, 6);
        Assert.Equal(3, max.Z - min.Z, 6);
        var y = min.Y;
        var before = f.Session.Geometry(wall)!.Parts.Sum(p => Measure.Volume(p.Solid));
        var r = f.Run("studio.onFace", new JsonObject
        {
            ["id"] = wall, ["point"] = J3(4.8, y, 2.5), ["normal"] = J3(0, -1, 0), ["distance"] = -(max.Y - min.Y),
            ["outline"] = new JsonArray(J3(4, y, 3), J3(5, y, 3), J3(5, y, 1)),
        })!;
        Assert.Equal("cut", (string)r["how"]!);
        // The wall's own body follows the cut: the triangle (1 × 2 / 2) through its thickness is gone.
        var after = f.Session.Geometry(wall)!.Parts.Sum(p => Measure.Volume(p.Solid));
        Assert.Equal(before - 1.0 * (max.Y - min.Y), after, 4);
        return (f, wall, min.Y, max.Y);
    }

    static RebarSets.Laid Lay(Fixture f, string set) => RebarSets.Lay(f.Model, f.Session.Geometry, f.Model.Get(set)!, RebarSettings.Of(f.Model))!;

    /// <summary>Where the slanted end stands at height z (x), and at x (z).</summary>
    static double SlantX(double z) => 5 - (z - 1) / 2;
    static double SlantZ(double x) => 1 + 2 * (5 - x);

    [Fact]
    public void Horizontal_bars_stop_the_cover_inside_the_slanted_end()
    {
        var (f, wall, _, _) = Chamfered();
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E1", ["direction"] = "horizontal", ["step"] = 0.2, ["diameter"] = 0.01, ["splice"] = false }));
        var laid = Lay(f, set);
        var c = RebarSettings.Of(f.Model).Cover;
        Assert.NotEmpty(laid.Pieces);
        foreach (var p in laid.Pieces)
        {
            var (a, b) = p.A.X < p.B.X ? (p.A, p.B) : (p.B, p.A);
            var z = a.Z;
            Assert.Equal(c, a.X, 6);
            // Below the cut, the cover off the plumb end; across it, the cover off the slanted face, measured square to it
            // (√5/2 of it along a level bar), so the bar is no longer than the concrete it lies in.
            var end = Math.Min(5 - c, SlantX(z) - c * Math.Sqrt(5) / 2);
            Assert.Equal(end, b.X, 6);
            Assert.Equal(b.X - a.X, p.Length, 6);
        }
        // A bar high in the wall is shorter than one at its foot.
        Assert.True(laid.Pieces.Max(p => p.Length) - laid.Pieces.Min(p => p.Length) > 0.5);
    }

    [Fact]
    public void Vertical_bars_reach_the_slanted_top_at_their_local_length()
    {
        var (f, wall, _, _) = Chamfered();
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E2", ["direction"] = "vertical", ["step"] = 0.2, ["diameter"] = 0.01, ["splice"] = false }));
        var laid = Lay(f, set);
        var c = RebarSettings.Of(f.Model).Cover;
        Assert.NotEmpty(laid.Pieces);
        foreach (var p in laid.Pieces)
        {
            var (a, b) = p.A.Z < p.B.Z ? (p.A, p.B) : (p.B, p.A);
            var x = a.X;
            Assert.Equal(c, a.Z, 6);
            // The cover off the slanted face is √5 of it along a plumb bar.
            var top = Math.Min(3 - c, SlantZ(x) - c * Math.Sqrt(5));
            // The last bar is measured a hair (1e-7) inside the set, as every edge bar is.
            Assert.Equal(top, b.Z, 5);
            // Every bar stands inside the concrete left.
            Assert.True(b.Z < SlantZ(x) + 1e-9);
        }
        Assert.Contains(laid.Pieces, p => p.A.X > 4.2);
    }

    [Fact]
    public void A_set_laid_before_the_cut_follows_it_and_the_cut_undone_gives_the_full_bars_back()
    {
        // The other order: the set first, the corner pushed away after it; the set reads the wall as it is now, and undoing the
        // push/pull (one step) lays the bars from end to end again.
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E1", ["direction"] = "horizontal", ["step"] = 0.2, ["diameter"] = 0.01, ["splice"] = false }));
        var c = RebarSettings.Of(f.Model).Cover;
        Assert.All(Lay(f, set).Pieces, p => Assert.Equal(5 - 2 * c, p.Length, 9));
        var (min, max) = f.Bounds(wall);
        var y = min.Y;
        f.Run("studio.onFace", new JsonObject
        {
            ["id"] = wall, ["point"] = J3(4.8, y, 2.5), ["normal"] = J3(0, -1, 0), ["distance"] = -(max.Y - min.Y),
            ["outline"] = new JsonArray(J3(4, y, 3), J3(5, y, 3), J3(5, y, 1)),
        });
        var cut = Lay(f, set);
        Assert.Contains(cut.Pieces, p => p.Length < 5 - 2 * c - 0.5);
        Assert.All(cut.Pieces, p => Assert.True(Math.Max(p.A.X, p.B.X) <= Math.Min(5 - c, SlantX(p.A.Z) - c * Math.Sqrt(5) / 2) + 1e-6));
        f.Session.Undo();
        Assert.All(Lay(f, set).Pieces, p => Assert.Equal(5 - 2 * c, p.Length, 9));
    }

    [Fact]
    public void A_whole_wall_lays_its_bars_from_end_to_end_as_before()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E1", ["direction"] = "horizontal", ["step"] = 0.2, ["diameter"] = 0.01, ["splice"] = false }));
        var laid = Lay(f, set);
        var c = RebarSettings.Of(f.Model).Cover;
        Assert.All(laid.Pieces, p => Assert.Equal(5 - 2 * c, p.Length, 9));
    }

    /// <summary>
    /// GitHub #385: a wall's foot cut off at its east end (the end slants from (4, 0) up to (5, 2)), a vertical set on its face.
    /// The structural plan, cut at 1.2 m and seen from above, draws only the bars there at its cut or below it: the bars past
    /// the slant at the cut stand wholly above the cut, in the part of the wall the plan does not see, and are left out.
    /// </summary>
    [Fact]
    public void A_plan_draws_no_bar_of_a_wall_set_standing_wholly_above_its_cut()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var (min, max) = f.Bounds(wall);
        var y = min.Y;
        var r = f.Run("studio.onFace", new JsonObject
        {
            ["id"] = wall, ["point"] = J3(4.8, y, 0.5), ["normal"] = J3(0, -1, 0), ["distance"] = -(max.Y - min.Y),
            ["outline"] = new JsonArray(J3(4, y, 0), J3(5, y, 0), J3(5, y, 2)),
        })!;
        Assert.Equal("cut", (string)r["how"]!);
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E1", ["direction"] = "vertical", ["step"] = 0.1, ["diameter"] = 0.01, ["splice"] = false }));
        var laid = Lay(f, set);
        var c = RebarSettings.Of(f.Model).Cover;
        // The set itself: the bars past the slant at 1.2 m start above it (3D and sections show them so).
        Assert.Contains(laid.Pieces, p => Math.Min(p.A.Z, p.B.Z) > 1.2);
        Assert.Contains(laid.Pieces, p => Math.Min(p.A.Z, p.B.Z) < 1.2);
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["discipline"] = "Structure" }));
        f.Run("view.setRange", new JsonObject { ["id"] = plan, ["cutHeight"] = 1.2 });
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = plan })!;
        // The dots' centres (x), from the set's fills.
        var xs = new List<double>();
        foreach (var pen in ((JsonArray)d["pens"]!).OfType<JsonObject>())
        {
            if (pen["fill"] == null || pen["loops"] is not JsonArray loops) continue;
            foreach (var loop in loops.OfType<JsonArray>())
            {
                var flat = loop.Select(n => (double)n!).ToList();
                var v = Enumerable.Range(0, flat.Count / 2).Select(k => new Vec2(flat[2 * k], flat[2 * k + 1])).ToList();
                if (v.Count < 6) continue;
                var (cx, cy) = (v.Average(q => q.X), v.Average(q => q.Y));
                if (v.Max(q => (q - new Vec2(cx, cy)).Length) < 0.1) xs.Add(cx);
            }
        }
        var expected = laid.Pieces.Where(p => Math.Min(p.A.Z, p.B.Z) <= 1.2).Select(p => p.A.X).ToList();
        Assert.NotEmpty(xs);
        Assert.Equal(expected.Count, xs.Count);
        // None past where the slant crosses the cut (x = 4.6), less the cover measured square to it.
        Assert.All(xs, x => Assert.True(x < 4.6 + 1e-6, $"a bar at x = {x} stands wholly above the cut"));
    }
}
