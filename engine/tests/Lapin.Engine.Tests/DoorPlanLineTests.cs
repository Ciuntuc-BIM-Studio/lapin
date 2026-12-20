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
/// Forum topic 549 (decisions 4144, 4146–4147): a door in a plan draws no lines across its gap unless asked. The lintel over it,
/// above the cut, is drawn by the view style's <c>lintels</c> (off by default, full outline, or only inside the opening); the
/// wall's and the floor's edges at floor level in the gap are not drawn. A window's sill lines stay.
/// </summary>
public class DoorPlanLineTests
{
    /// <summary>A 6 m wall of the default type with a door at 3 m (its gap 2.53–3.47, the wall's faces at y = ±0.125), and a floor under it if asked.</summary>
    static (Fixture F, string Wall, string Door) Setup(bool slab = false)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        if (slab) f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(-2, -3), new JsonArray(8, -3), new JsonArray(8, 3), new JsonArray(-2, 3)) });
        return (f, wall, door);
    }

    static string Plan(Fixture f) => "plan:" + f.Storey;

    static List<DLine> Lines(Fixture f, string? view = null)
    {
        var (d, _, problem) = Views.Generate(f.Session.Reader, Views.Find(f.Model, view ?? Plan(f))!);
        Assert.True(d != null, problem);
        return d!.Lines;
    }

    /// <summary>Lines along the wall (horizontal) whose middle lies in the door's gap, of the bodies (not the door's own symbol).</summary>
    static List<DLine> Across(List<DLine> lines, Fixture f, string role) => lines.Where(l =>
    {
        var c = (l.A + l.B) * 0.5;
        return l.Role == role && Math.Abs(l.A.Y - l.B.Y) < 1e-6 && c.X > 2.6 && c.X < 3.4 && Math.Abs(c.Y) < 0.2 && f.Model.Get(l.Element)?.Class != IfcClass.Door;
    }).ToList();

    [Fact]
    public void The_lintel_over_a_door_is_not_drawn_by_default_and_drawn_whole_or_inside_the_opening_when_asked()
    {
        var (f, wall, _) = Setup();
        Assert.Empty(Across(Lines(f), f, LineRole.Overhead));
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 50 })!["id"]!;
        Assert.Empty(Across(Lines(f, plan), f, LineRole.Overhead));

        // Full outline: as every overhead part, into the wall over its bearings.
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["lintels"] = "full" });
        var full = Lines(f, plan).Where(l => l.Role == LineRole.Overhead && l.Element == wall).ToList();
        Assert.Equal(2, Across(full, f, LineRole.Overhead).Count);
        Assert.Contains(full, l => Math.Min(l.A.X, l.B.X) < 2.5);

        // Only inside the opening: the same two lines, from jamb to jamb, nothing over the wall's cut.
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["lintels"] = "inside" });
        var inside = Lines(f, plan).Where(l => l.Role == LineRole.Overhead && l.Element == wall).ToList();
        Assert.Equal(2, inside.Count);
        Assert.All(inside, l =>
        {
            Assert.InRange(Math.Min(l.A.X, l.B.X), 2.525, 2.54);
            Assert.InRange(Math.Max(l.A.X, l.B.X), 3.46, 3.475);
        });

        // The style's choice, and its default: off; a wrong value is refused.
        f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["lintels"] = null });
        Assert.Empty(Across(Lines(f, plan), f, LineRole.Overhead));
        Assert.Equal("off", ViewStyles.Of(f.Model, Views.Find(f.Model, plan)!).Lintels);
        Assert.Throws<CommandException>(() => f.Run("view.setStyle", new JsonObject { ["id"] = plan, ["lintels"] = "dashed" }));
        f.Run("viewStyle.update", new JsonObject { ["id"] = "architectural", ["lintels"] = "full" });
        Assert.Equal(2, Across(Lines(f, plan), f, LineRole.Overhead).Count);
    }

    [Fact]
    public void The_floor_and_the_wall_draw_no_edges_in_a_door_gap()
    {
        var (f, _, _) = Setup(slab: true);
        var lines = Lines(f);
        Assert.Empty(Across(lines, f, LineRole.Projection));
        Assert.Empty(Across(lines, f, LineRole.Hidden));
        // The wall's cut beside the gap and the door's own symbol are still drawn.
        Assert.Contains(lines, l => l.Role == LineRole.Cut && f.Model.Get(l.Element)?.Class == IfcClass.Wall);
        Assert.Contains(lines, l => f.Model.Get(l.Element)?.Class == IfcClass.Door);
    }

    [Fact]
    public void A_window_keeps_its_sill_lines()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule());
        var wall = f.Wall(0, 0, 6, 0);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 });
        var seen = Lines(f).Where(l =>
        {
            var c = (l.A + l.B) * 0.5;
            return l.Element == wall && l.Role == LineRole.Projection && Math.Abs(l.A.Y - l.B.Y) < 1e-6 && Math.Abs(c.X - 3) < 0.3;
        }).ToList();
        Assert.NotEmpty(seen);
    }
}
