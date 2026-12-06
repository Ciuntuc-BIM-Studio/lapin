using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The object styles' All categories row (report #76, decision 1300): Finland draws what lies above a plan's cut (stairs,
/// beams) dash-dot, not dashed. The row gives a role's lines to every category whose own row leaves them empty; the
/// category's own row, a view's Visibility / Graphics and an element's line still win; nothing set draws as before.
/// </summary>
public class OverheadLineTypeTests
{
    static readonly double[] DashDot = LineStyles.DashOf("dashdot");

    [Fact]
    public void The_all_categories_row_styles_every_category_under_its_own_row()
    {
        var resolve = LineStyles.For(new JsonObject
        {
            [LineStyles.AllCategories] = new JsonObject { ["overhead"] = new JsonObject { ["pattern"] = "dashdot", ["pen"] = 3 } },
            ["stairs"] = new JsonObject { ["overhead"] = new JsonObject { ["pattern"] = "center" } },
        }, null, null, null, 100)!;
        Assert.Equal(DashDot, resolve("overhead", "IfcBeam", null)!.Dash);
        Assert.Equal(DashDot, resolve("overhead", "IfcSlab", null)!.Dash);
        // A line of no category (an annotation's own class) takes the row too.
        Assert.Equal(DashDot, resolve("overhead", "LapinSomethingElse", null)!.Dash);
        // The stairs' own pattern wins; the pen they leave empty comes from the row.
        var stair = resolve("overhead", "IfcStair", null)!;
        Assert.Equal(LineStyles.DashOf("center"), stair.Dash);
        Assert.Equal(LineStyles.PenWidth(LineStyles.DefaultPenTable(), 3, 100), stair.WidthMm);
        // Other roles are left alone.
        Assert.Null(resolve("cut", "IfcBeam", null));
    }

    [Fact]
    public void A_beam_over_the_cut_draws_dash_dot_once_the_row_says_so_and_dashed_before()
    {
        var f = new Fixture(new ArchitectureModule(), new StructureModule());
        var type = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = type });
        var plan = "plan:" + f.Storey;
        List<Pen> Overhead() => Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Pens.Where(p => p.Layer == PenLayer.Overhead).ToList();
        var before = Overhead();
        Assert.NotEmpty(before);
        Assert.All(before, p => Assert.Equal(new double[] { 2, 1 }, p.Dash));

        // The dialog lists dash-dot among the patterns, and takes the row.
        var patterns = f.Session.Query("view.objectStyles", new JsonObject())!["patterns"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Contains("dashdot", patterns);
        Assert.Equal("solid", patterns[0]);
        Assert.DoesNotContain("continuous", patterns);
        f.Run("view.objectStyle", new JsonObject { ["category"] = "all", ["role"] = "overhead", ["spec"] = new JsonObject { ["pattern"] = "dashdot" } });
        var after = Overhead();
        Assert.NotEmpty(after);
        Assert.All(after, p => Assert.Equal(DashDot, p.Dash));

        // Undone, as before.
        f.Session.Undo();
        Assert.All(Overhead(), p => Assert.Equal(new double[] { 2, 1 }, p.Dash));
        Assert.Throws<CommandException>(() => f.Run("view.objectStyle", new JsonObject { ["category"] = "everything", ["role"] = "overhead", ["spec"] = new JsonObject { ["pattern"] = "dashdot" } }));
    }
}
