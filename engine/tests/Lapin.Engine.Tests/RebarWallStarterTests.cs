using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's vertical set ending at its top as a column's bars do (GitHub #338, decision 4754): by the wall above (on into it by the
/// lap past its foot, else hooked inside the top), as starter bars past the top, or hooked; the schedule counts the longer bars; the
/// starter bars that meet no bar of the wall above are told.
/// </summary>
public class RebarWallStarterTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static RebarSets.Laid Lay(Fixture f, string set) => RebarSets.Lay(f.Model, f.Session.Geometry, f.Model.Get(set)!, RebarSettings.Of(f.Model))!;
    static double Top(RebarSets.Piece p) => p.Chain.Max(q => q.Z);

    [Fact]
    public void A_wall_s_vertical_bars_run_on_into_the_wall_above_by_the_lap_or_are_hooked_where_none_stands()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "E1", ["direction"] = "vertical", ["step"] = 0.2, ["diameter"] = 0.01 }));
        var body = f.Session.Geometry(wall)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        var (z0, z1) = (body.Min(v => v.Z), body.Max(v => v.Z));
        var thickness = body.Max(v => v.Y) - body.Min(v => v.Y);
        // As always: the cover under the top, straight.
        var before = Lay(f, set);
        Assert.All(before.Pieces, p => Assert.Equal(z1 - 0.025, Top(p), 9));
        var bars = before.Lines;
        // By the wall above, with none there: a 90° hook inside the top (12Ø), towards the other face.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["top"] = "auto" });
        var hook = Math.Min(RebarRuleSection.HookLength(f.Model, 0.01, 90), thickness - 0.05 - 0.01);
        var hooked = Lay(f, set);
        Assert.Equal(bars, hooked.Lines);
        Assert.All(hooked.Pieces, p =>
        {
            Assert.NotNull(p.LegB);
            Assert.Equal(z1 - 0.025, p.LegB!.Value.Z, 9);
            Assert.Equal(hook, (p.LegB.Value - p.B).Length, 9);
            Assert.True(p.LegB.Value.Y > p.B.Y, "the hook turns towards the interior face");
            Assert.Equal(z1 - 0.025 - (z0 + 0.025) + hook, p.Length, 9);
        });
        Assert.Contains(RebarSchedule.Entries(f.Model, f.Session.Geometry), x => x.Shape == "L bar" && x.Count == bars);
        // A wall standing on it on the storey above: the bars run on 50Ø (the settings' lap) past its foot, straight.
        var above = Id(f.Run("storey.create", new JsonObject { ["name"] = "Above", ["elevation"] = 3.0, ["height"] = 3.0 }));
        var upper = Id(f.Run("architecture.addWall", new JsonObject { ["storeyId"] = above, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0, ["height"] = 3 }));
        var foot = f.Session.Geometry(upper)!.Parts.SelectMany(p => p.Solid.Vertices).Min(v => v.Z);
        var starters = Lay(f, set);
        Assert.All(starters.Pieces, p => { Assert.Null(p.LegB); Assert.Equal(foot + 0.5, Top(p), 9); });
        Assert.Contains(RebarSchedule.Entries(f.Model, f.Session.Geometry), x => x.Shape == "Straight bar" && x.Count == bars && Math.Abs(x.Length - (foot + 0.5 - z0 - 0.025)) < 1e-6);
        // Staggered: every other bar 1.3 laps farther, so the laps are not all in one section.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = true });
        var staggered = Lay(f, set);
        Assert.Equal(foot + 0.5, Top(staggered.Pieces.First(p => p.Position == 0)), 9);
        Assert.Equal(foot + 0.5 + 0.65, Top(staggered.Pieces.First(p => p.Position == 1)), 9);
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["stagger"] = false });
        // No bar of the wall above to lap with: every starter told; the upper wall's own vertical set at the same spacing meets them all.
        var describe = (JsonObject)f.Session.Query("rebar.describeSet", new JsonObject { ["id"] = set })!;
        Assert.Equal(bars, ((JsonArray)describe["unmatched"]!).Count);
        f.Run("rebar.addSet", new JsonObject { ["host"] = upper, ["layer"] = "E1", ["direction"] = "vertical", ["step"] = 0.2, ["diameter"] = 0.01 });
        describe = (JsonObject)f.Session.Query("rebar.describeSet", new JsonObject { ["id"] = set })!;
        Assert.Empty((JsonArray)describe["unmatched"]!);
        // Starter bars past the top by a length of their own, and hooks always, whatever stands above; each one undo step.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["top"] = "starter", ["starter"] = 0.8 });
        Assert.All(Lay(f, set).Pieces, p => Assert.Equal(z1 + 0.8, Top(p), 9));
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["top"] = "hooks" });
        Assert.All(Lay(f, set).Pieces, p => Assert.NotNull(p.LegB));
        f.Session.Undo();
        Assert.All(Lay(f, set).Pieces, p => Assert.Equal(z1 + 0.8, Top(p), 9));
        // Back to none: as before; a slab's set has no top to run past, and a choice that is none refused.
        f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["top"] = "none", ["starter"] = null });
        Assert.Null(f.Model.Get(set)!.Attrs["top"]);
        Assert.All(Lay(f, set).Pieces, p => Assert.Equal(z1 - 0.025, Top(p), 9));
        Assert.Throws<CommandException>(() => f.Run("rebar.updateSet", new JsonObject { ["id"] = set, ["top"] = "up" }));
        var slab = Id(f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 1), new JsonArray(4, 1), new JsonArray(4, 4), new JsonArray(0, 4)) }));
        Assert.Throws<CommandException>(() => f.Run("rebar.addSet", new JsonObject { ["host"] = slab, ["layer"] = "B1", ["top"] = "auto" }));
    }

    [Fact]
    public void Horizontal_bars_and_a_wall_without_the_choice_are_laid_as_before()
    {
        var f = F();
        var wall = f.Wall(0, 0, 5, 0, height: 3);
        var set = Id(f.Run("rebar.addSet", new JsonObject { ["host"] = wall, ["layer"] = "I1", ["direction"] = "horizontal", ["top"] = "auto" }));
        var laid = Lay(f, set);
        Assert.All(laid.Pieces, p => { Assert.Null(p.LegB); Assert.Equal(p.A.Z, p.B.Z, 9); });
    }
}
