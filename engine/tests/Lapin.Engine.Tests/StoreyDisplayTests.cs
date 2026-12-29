using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A new project's storeys, and what a plan shows of the other storeys: its
/// own storey's elements by default; those of the storeys it lists, or of
/// every storey, when its view says so, halftone if asked; drawn by the
/// engine, so a sheet prints what the screen shows.
/// </summary>
public sealed class StoreyDisplayTests
{
    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    [Fact]
    public void A_new_project_has_foundations_a_ground_floor_and_a_first_floor()
    {
        var f = new Fixture();
        f.Session.New();
        var storeys = Spatial.Storeys(f.Model).Select(s => (s.Name, s.Num("elevation"), s.Num("height"))).ToList();
        Assert.Equal([("Foundations", -1.5, 1.5), ("Ground floor", 0.0, 3.0), ("First floor", 3.0, 3.0)], storeys);
        Assert.False(f.Session.History.CanUndo);
        Assert.False(f.Session.History.Dirty);
        // A project another file fills starts with a ground floor alone.
        f.Session.New(plain: true);
        Assert.Equal(["Ground floor"], Spatial.Storeys(f.Model).Select(s => s.Name));
    }

    /// <summary>
    /// A ground floor with a wall, a foundation storey under it with a wall rising through the ground floor's cut plane and a
    /// plinth wall under the cut, and a plan of the ground floor.
    /// </summary>
    static (Fixture F, string Ground, string Below, string GroundWall, string BelowWall, string LowWall, string Plan) Project()
    {
        var f = new Fixture();
        var ground = f.Storey;
        var below = (string)f.Run("storey.create", new JsonObject { ["name"] = "Foundations", ["elevation"] = -1.5, ["height"] = 1.5 })!["id"]!;
        // (Fixture.Storey is the lowest storey: the foundations now.)
        var groundWall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = ground, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5, ["y2"] = 0 })!["id"]!;
        // From −1.50 up to +1.50: the ground floor's cut plane (+1.20) goes through it.
        var belowWall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = below, ["x1"] = 0, ["y1"] = 3, ["x2"] = 5, ["y2"] = 3, ["height"] = 3.0 })!["id"]!;
        // From −1.50 up to +0.50: a plinth under the ground floor's cut, seen from it when its storey is shown.
        var lowWall = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = below, ["x1"] = 0, ["y1"] = 6, ["x2"] = 5, ["y2"] = 6, ["height"] = 2.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = ground })!["id"]!;
        return (f, ground, below, groundWall, belowWall, lowWall, plan);
    }

    static HashSet<string> Drawn(Fixture f, string view)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!.Cuts.Select(c => c.Element).Concat(d.Lines.Select(l => l.Element)).ToHashSet();
    }

    [Fact]
    public void A_plan_shows_its_own_storeys_elements_by_default()
    {
        var (f, ground, _, groundWall, belowWall, lowWall, plan) = Project();
        var drawn = Drawn(f, plan);
        Assert.Contains(groundWall, drawn);
        // Decision 4730 (in-app report #383, the user's answer of 27.12.2026): a wall of another storey rising through the plan's
        // cut is cut by it as its own storey's walls are, whatever storey it is contained in (before, only columns were, and this
        // test pinned the foundation wall out of the ground floor's plan). One under the cut (the plinth) still shows only when the
        // view lists its storey.
        Assert.Contains(belowWall, CutBy(f, plan));
        Assert.DoesNotContain(lowWall, drawn);
        // The storey's implicit plan too.
        Assert.Contains(belowWall, CutBy(f, "plan:" + ground));
        Assert.DoesNotContain(lowWall, Drawn(f, "plan:" + ground));
        // A section shows every storey.
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(2.5, -1), ["end"] = new JsonArray(2.5, 7) })!["id"]!;
        var cut = Drawn(f, section);
        Assert.Contains(groundWall, cut);
        Assert.Contains(belowWall, cut);
        Assert.Contains(lowWall, cut);
    }

    static List<DPolygon> CutsOf(Fixture f, string view, string element)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!.Cuts.Where(c => c.Element == element).ToList();
    }

    static HashSet<string> CutBy(Fixture f, string view)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!.Cuts.Select(c => c.Element).ToHashSet();
    }

    [Fact]
    public void A_plan_shows_the_storeys_its_view_lists_or_all()
    {
        var (f, ground, below, groundWall, belowWall, lowWall, plan) = Project();
        var risingCut = CutsOf(f, plan, belowWall).Count;
        Assert.True(risingCut > 0);
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(below) });
        Assert.Contains(lowWall, Drawn(f, plan));
        // The wall rising through the cut (decision 4730) is drawn once, cut, whether or not its storey is shown as well.
        Assert.Equal(risingCut, CutsOf(f, plan, belowWall).Count);
        // The plan's own storey is never listed: it is always shown.
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["ids"] = new JsonArray(below, ground) });
        Assert.Equal([below], ((JsonArray)f.Model.Get(plan)!.Attrs["storeys"]!["ids"]!).Select(x => (string)x!));
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "all", ["ids"] = new JsonArray() });
        Assert.Contains(lowWall, Drawn(f, plan));
        Assert.Contains(groundWall, Drawn(f, plan));
        Assert.Equal(risingCut, CutsOf(f, plan, belowWall).Count);
        // Back to its own storey: the setting goes from the view.
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "home", ["halftone"] = false });
        Assert.Null(f.Model.Get(plan)!.Attrs["storeys"]);
        Assert.DoesNotContain(lowWall, Drawn(f, plan));
        Assert.Contains(belowWall, CutBy(f, plan));
        // Undo brings the setting back.
        f.Session.Undo();
        Assert.Contains(lowWall, Drawn(f, plan));
    }

    [Fact]
    public void Another_storeys_elements_print_halftone_when_asked()
    {
        var (f, _, below, groundWall, belowWall, lowWall, plan) = Project();
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(below), ["halftone"] = true });
        var rendered = Views.Render(new Q(f), Views.Find(f.Model, plan)!, print: true);
        // (Lines beyond the view's bottom draw in the same grey: only the cut and seen pens count here.)
        bool Drawn(Pen p) => p.Layer is PenLayer.Cut or PenLayer.Seen;
        var grey = rendered.Pens.Where(p => Drawn(p) && p.Stroke == Links.Halftone).SelectMany(p => p.Segments).ToList();
        Assert.NotEmpty(grey);
        // The grey lines are the low foundation wall's (y = 6 ± its thickness). The ground floor's wall keeps its own pens, and so
        // does the foundation wall rising through the cut (y = 3, decision 4730): cut here as the plan's own, never greyed.
        Assert.All(grey, s => Assert.True(s.A.Y > 5 && s.B.Y > 5, $"{s.A} {s.B}"));
        var black = rendered.Pens.Where(p => Drawn(p) && p.Stroke != Links.Halftone).SelectMany(p => p.Segments).ToList();
        Assert.Contains(black, s => s.A.Y < 1 && s.B.Y < 1);
        Assert.Contains(black, s => s.A.Y > 2 && s.A.Y < 4 && s.B.Y > 2 && s.B.Y < 4);
        Assert.NotNull(groundWall);
        Assert.NotNull(belowWall);
        Assert.NotNull(lowWall);
    }

    /// <summary>A wall on the ground floor with a door and a window, a first floor over it and a plan of the first floor (in-app report #329).</summary>
    static (Fixture F, string Ground, string Door, string Window, string Plan) Openings()
    {
        var f = new Fixture();
        var ground = f.Storey;
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.5 })!["id"]!;
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 4.5 })!["id"]!;
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = first })!["id"]!;
        return (f, ground, door, window, plan);
    }

    static List<DLine> LinesOf(Fixture f, string view, string element)
    {
        var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
        Assert.True(d != null, problem);
        return d!.Lines.Where(l => l.Element == element).ToList();
    }

    static void ReachDown(Fixture f, string plan) => f.Run("view.setRange", new JsonObject
    {
        ["id"] = plan, ["bottom"] = new JsonObject { ["level"] = "unlimited", ["offset"] = 0 }, ["depth"] = new JsonObject { ["level"] = "unlimited", ["offset"] = 0 },
    });

    [Fact]
    public void Doors_and_windows_of_a_storey_shown_draw_their_symbols_halftone()
    {
        var (f, ground, door, window, plan) = Openings();
        // Neither shown nor in the range: nothing of them.
        Assert.Empty(LinesOf(f, plan, door));
        Assert.Empty(LinesOf(f, plan, window));
        f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(ground), ["halftone"] = true });
        var doorLines = LinesOf(f, plan, door);
        var windowLines = LinesOf(f, plan, window);
        Assert.NotEmpty(doorLines);
        Assert.NotEmpty(windowLines);
        // As the ground floor's own plan draws them, seen (never cut by this plan): the door's swing out of the wall too.
        Assert.All(doorLines.Concat(windowLines), l => Assert.NotEqual(LineRole.Cut, l.Role));
        Assert.Contains(doorLines, l => Math.Abs(l.A.Y) > 0.3 || Math.Abs(l.B.Y) > 0.3);
        Assert.Equal(LinesOf(f, "plan:" + ground, door).Count, doorLines.Count);
        Assert.Equal(LinesOf(f, "plan:" + ground, window).Count, windowLines.Count);
        // Halftone, as the storey's other elements.
        var view = Views.Find(f.Model, plan)!;
        Assert.True(Views.ShowsByStorey(f.Model, view, f.Model.Get(door)!));
        var rendered = Views.Render(new Q(f), view, print: true);
        Assert.Contains(rendered.Pens.Where(p => p.Stroke == Links.Halftone).SelectMany(p => p.Segments), s => Math.Abs(s.A.Y) > 0.3 || Math.Abs(s.B.Y) > 0.3);
        // A range reaching down besides changes nothing of them: still whole, the plan's own floor hides nothing the user asked to see.
        ReachDown(f, plan);
        Assert.Equal(doorLines.Count, LinesOf(f, plan, door).Count);
        Assert.Equal(windowLines.Count, LinesOf(f, plan, window).Count);
        // Nor does the first floor's slab over them (decision 2390's hiding is for what the range alone shows).
        var first = f.Model.Get(plan)!.Str("storeyId")!;
        f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = first, ["points"] = new JsonArray(new JsonArray(-1, -2), new JsonArray(7, -2), new JsonArray(7, 2), new JsonArray(-1, 2)) });
        Assert.Equal(doorLines.Count, LinesOf(f, plan, door).Count);
        Assert.Equal(windowLines.Count, LinesOf(f, plan, window).Count);
    }

    [Fact]
    public void Doors_and_windows_a_range_reaching_down_holds_draw_their_symbols()
    {
        var (f, _, door, window, plan) = Openings();
        ReachDown(f, plan);
        var doorLines = LinesOf(f, plan, door);
        Assert.NotEmpty(doorLines);
        Assert.All(doorLines, l => Assert.Equal(LineRole.Projection, l.Role));
        Assert.Contains(doorLines, l => Math.Abs(l.A.Y) > 0.3 || Math.Abs(l.B.Y) > 0.3);
        Assert.All(LinesOf(f, plan, window), l => Assert.Equal(LineRole.Projection, l.Role));
    }

    [Fact]
    public void Storeys_shown_are_refused_for_what_is_not_a_plan_or_a_storey()
    {
        var (f, _, _, groundWall, _, _, plan) = Project();
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "some", ["ids"] = new JsonArray(groundWall) }));
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = plan, ["mode"] = "below" }));
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, -1), ["end"] = new JsonArray(0, 4) })!["id"]!;
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = section, ["mode"] = "all" }));
    }

    [Fact]
    public void A_3d_view_keeps_the_storeys_it_shows_and_a_saved_copy_takes_them()
    {
        var (f, ground, below, _, _, _, _) = Project();
        // {3D}: on the project, all storeys by default.
        Assert.True(Views.Storeys3d.Of(GraphicsSets.As3dView(f.Model)).IsDefault);
        f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["mode"] = "below", ["cut"] = 1.2 });
        var s = Views.Storeys3d.Of(GraphicsSets.As3dView(f.Model));
        Assert.Equal(("below", true, (double?)1.2), (s.Mode, s.Unplaced, s.Cut));
        Assert.Null(Spatial.Project(f.Model)!.Attrs["view3d"]!["kind"]);
        // A saved 3D view made from {3D} takes its setting, and keeps its own after.
        var saved = (string)f.Run("view.duplicate", new JsonObject { ["id"] = "3d" })!["id"]!;
        Assert.Equal("below", Views.Storeys3d.Of(f.Model.Get(saved)!).Mode);
        f.Run("view.setStoreys", new JsonObject { ["id"] = saved, ["mode"] = "some", ["ids"] = new JsonArray(below, ground), ["unplaced"] = false, ["cut"] = null });
        var own = Views.Storeys3d.Of(f.Model.Get(saved)!);
        Assert.Equal(("some", false, (double?)null), (own.Mode, own.Unplaced, own.Cut));
        Assert.Equal(new[] { below, ground }.Order(StringComparer.Ordinal), own.Storeys.Order(StringComparer.Ordinal));
        Assert.Equal("3d", f.Model.Get(saved)!.Str("kind"));
        Assert.Equal("below", Views.Storeys3d.Of(GraphicsSets.As3dView(f.Model)).Mode);
        // Everything shown again: the setting goes from the view; undo brings it back.
        f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["mode"] = "all", ["cut"] = null });
        Assert.Null(Spatial.Project(f.Model)!.Attrs["view3d"]?["storeys"]);
        f.Session.Undo();
        Assert.Equal("below", Views.Storeys3d.Of(GraphicsSets.As3dView(f.Model)).Mode);
        // A plan's modes are not a 3D view's, nor are an element or an empty pick storeys.
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["mode"] = "home" }));
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = saved, ["mode"] = "some", ["ids"] = new JsonArray() }));
        Assert.Throws<CommandException>(() => f.Run("view.setStoreys", new JsonObject { ["id"] = "3d", ["cut"] = 80 }));
    }

    [Fact]
    public void A_plan_keeps_its_reference_level()
    {
        var (f, ground, below, _, _, _, plan) = Project();
        f.Run("view.setUnderlay", new JsonObject { ["id"] = plan, ["storeyId"] = below });
        Assert.Equal(below, f.Model.Get(plan)!.Str("underlay"));
        Assert.Throws<CommandException>(() => f.Run("view.setUnderlay", new JsonObject { ["id"] = plan, ["storeyId"] = ground }));
        f.Run("view.setUnderlay", new JsonObject { ["id"] = plan, ["storeyId"] = null });
        Assert.Null(f.Model.Get(plan)!.Attrs["underlay"]);
    }
}
