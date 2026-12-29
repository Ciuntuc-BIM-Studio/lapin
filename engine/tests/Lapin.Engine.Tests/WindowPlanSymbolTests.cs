using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A window's plan symbol drawn as architectural plans draw it (Akani, forum chat 18.12.2026: "can we make it look more
/// professional?"): at LOD 100 the frame's outline with the glass along its middle, at LOD 200 the frame cut with one glass line
/// from member to member, at LOD 300 and up the glazing unit's faces as two thin lines (one for a single pane), the window's cut
/// lines a pen under the walls', and no line across the wall at the hole's edges, which the wall's cut draws with its reveals.
/// </summary>
public class WindowPlanSymbolTests
{
    static readonly JoinerySpec W = JoinerySpec.DefaultWindow();
    static (double Y0, double Y1) FrameFaces(JoinerySpec s) => (s.Frame.Offset - s.Frame.Depth / 2, s.Frame.Offset + s.Frame.Depth / 2);
    static bool Along(JStroke s) => !s.Closed && s.Pts.Count == 2 && Math.Abs(s.Pts[0].Y - s.Pts[1].Y) < 1e-9;

    [Fact]
    public void At_LOD_100_a_window_is_its_frame_outline_across_the_opening_with_the_glass_along_its_middle()
    {
        var plan = JoinerySymbols.Plan(W, level: PlanDetail.Coarse);
        var (y0, y1) = FrameFaces(W);
        var outline = Assert.Single(plan, s => s.Closed);
        Assert.Equal("thin", outline.Weight);
        var b = JoinerySymbols.Bounds([outline]);
        Assert.Equal(-W.Width / 2, b.Min.X, 9);
        Assert.Equal(W.Width / 2, b.Max.X, 9);
        Assert.Equal(y0, b.Min.Y, 9);
        Assert.Equal(y1, b.Max.Y, 9);
        var glass = Assert.Single(plan, Along);
        Assert.Equal(W.Frame.Offset, glass.Pts[0].Y, 9);
        // A closed door keeps its one line on the frame's plane.
        Assert.DoesNotContain(JoinerySymbols.Plan(JoinerySpec.DefaultDoor(), level: PlanDetail.Coarse, openMode: "closed"), s => s.Closed);
    }

    [Fact]
    public void At_LOD_200_the_glass_runs_from_frame_member_to_frame_member_without_stopping_where_a_sash_would_stand()
    {
        var plan = JoinerySymbols.Plan(W, level: PlanDetail.Medium);
        var glass = plan.Where(s => s.Weight == "thin" && Along(s)).Select(s => (Math.Min(s.Pts[0].X, s.Pts[1].X), Math.Max(s.Pts[0].X, s.Pts[1].X))).OrderBy(g => g.Item1).ToList();
        Assert.Equal(2, glass.Count);
        // The jambs' inner faces and the mullion's: 1200 wide, 60 frame, 80 mullion on the middle.
        var (jamb, mullion) = (W.Width / 2 - W.Frame.Width, W.Frame.Mullion / 2);
        Assert.Equal(-jamb, glass[0].Item1, 9);
        Assert.Equal(-mullion, glass[0].Item2, 9);
        Assert.Equal(mullion, glass[1].Item1, 9);
        Assert.Equal(jamb, glass[1].Item2, 9);
        // The frame is still cut: two jambs and the mullion.
        Assert.Equal(3, plan.Count(s => s.Weight == "cut"));
    }

    [Fact]
    public void At_LOD_300_a_double_glazing_unit_is_two_thin_lines_on_its_faces_and_a_single_pane_one_line()
    {
        var plan = JoinerySymbols.Plan(W);
        // No glass box closed at its ends: the two panes, each its unit's two faces.
        Assert.DoesNotContain(plan, s => s.Closed && s.Weight == "thin");
        var glass = plan.Where(s => s.Weight == "thin" && Along(s)).ToList();
        Assert.Equal(4, glass.Count);
        var faces = glass.Select(s => Math.Round(s.Pts[0].Y, 6)).Distinct().Order().ToList();
        Assert.Equal([Math.Round(W.Frame.Offset - W.Sash.GlassThickness / 2, 6), Math.Round(W.Frame.Offset + W.Sash.GlassThickness / 2, 6)], faces);
        var single = W with { Sash = W.Sash with { Glazing = "6" } };
        Assert.Equal(2, JoinerySymbols.Plan(single).Count(s => s.Weight == "thin" && Along(s)));
        var triple = W with { Sash = W.Sash with { Glazing = "4-12-4-12-4", Depth = 0.09 } };
        Assert.Equal(4, JoinerySymbols.Plan(triple).Count(s => s.Weight == "thin" && Along(s)));
    }

    static (Fixture F, string Wall, string Window, string Door) House()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var type = f.Type("Rendered", ("Render", 0.02, false), ("Brick", 0.25, true), ("Plaster", 0.015, false));
        var wall = f.Wall(0, 0, 6, 0, type);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 1.5, ["sill"] = 0.9 })!["id"]!;
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 4.5 })!["id"]!;
        return (f, wall, window, door);
    }

    [Fact]
    public void A_window_draws_no_line_across_the_wall_at_its_jambs_and_a_door_keeps_its()
    {
        var (f, _, window, door) = House();
        static int Across(IEnumerable<PlanItem> items) => items.Count(i => i.Kind == "symbol" && !i.Closed && i.Points.Count == 2
            && Math.Abs(i.Points[0].X - i.Points[1].X) < 1e-9 && Math.Abs(Math.Abs(i.Points[0].Y - i.Points[1].Y) - 0.285) < 1e-6);
        Assert.Equal(0, Across(f.Session.Geometry(window)!.Plan!));
        Assert.Equal(2, Across(f.Session.Geometry(door)!.Plan!));
    }

    [Fact]
    public void A_window_is_cut_with_a_pen_under_the_walls_unless_the_object_styles_say_otherwise()
    {
        var (f, _, window, _) = House();
        var plan = "plan:" + f.Storey;
        List<Pen> Cut() => [.. Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Pens.Where(p => p.Layer == PenLayer.Cut && p.Segments.Count + p.Loops.Count > 0)];
        Assert.Contains(Cut(), p => Math.Abs(p.Width - Pens.WindowCut) < 1e-9);
        Assert.Contains(Cut(), p => Math.Abs(p.Width - Pens.Default.Cut) < 1e-9);
        f.Run("view.objectStyle", new JsonObject { ["category"] = "windows", ["role"] = "cut", ["spec"] = new JsonObject { ["pen"] = 7 } });
        var pen7 = LineStyles.PenWidth(LineStyles.DefaultPenTable(), 7, Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Scale);
        Assert.DoesNotContain(Cut(), p => Math.Abs(p.Width - Pens.WindowCut) < 1e-9);
        Assert.Contains(Cut(), p => Math.Abs(p.Width - pen7) < 1e-9);
        Assert.NotNull(window);
    }

    [Fact]
    public void Under_1_50_a_plan_draws_the_simple_window_unless_its_view_sets_a_level_or_the_project_draws_by_the_level()
    {
        var (f, _, window, _) = House();
        string Plan(double scale) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = scale })!["id"]!;
        int Cut(string view) => Views.Generate(f.Session.Reader, Views.Find(f.Model, view)!).Drawing!.Lines.Count(l => l.Element == window && l.Role == LineRole.Cut);
        var (at50, at100) = (Plan(50), Plan(100));
        // 1:50 (LOD 350, the style's): the frame, the mullion and the sashes cut; 1:100: the frame and the mullion only.
        var (detailed, simple) = (Cut(at50), Cut(at100));
        Assert.True(simple < detailed, $"1:100 {simple}, 1:50 {detailed}");
        Assert.Equal(3 * 4, simple);
        // A view's own level is drawn whatever its scale.
        f.Run("view.setStyle", new JsonObject { ["id"] = at100, ["detail"] = 300 });
        Assert.Equal(detailed, Cut(at100));
        f.Run("view.setStyle", new JsonObject { ["id"] = at100, ["detail"] = null });
        Assert.Equal(simple, Cut(at100));
        // The project draws windows by the level alone: 1:100 as 1:50, as before.
        Assert.Equal("auto", WindowPlan.Of(f.Model));
        f.Run("architecture.joinerySymbols", new JsonObject { ["windowPlan"] = "level" });
        Assert.Equal(detailed, Cut(at100));
        Assert.Throws<CommandException>(() => f.Run("architecture.joinerySymbols", new JsonObject { ["windowPlan"] = "sometimes" }));
        f.Session.Undo();
        Assert.Equal(simple, Cut(at100));
    }
}
