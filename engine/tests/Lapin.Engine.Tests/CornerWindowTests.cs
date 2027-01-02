using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The forum's topic 677 (Goe: „two normal windows on a corner”): one corner window wrapping the L corner where two walls meet, a
/// leg in each wall, cutting both walls through to the corner, the join trimmed with them. Two walls 300 mm thick, centred on their
/// axes, meet at (0, 0): wall A along +x, wall B along +y; the outer corner is (−0.15, −0.15). The default window's frame (70 mm
/// deep) stands in the middle of the wall, 115 mm in from the outer face.
/// </summary>
public sealed class CornerWindowTests
{
    const double T = 0.3, H = 3.0, In = 0.115, Depth = 0.07;

    /// <summary>Two 300 mm walls in an L at the origin; with no lintels unless asked, so the cuts' volumes are the boxes'.</summary>
    static (Fixture F, string A, string B) L(bool lintels = false)
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 300", ("Brick", T, true));
        if (!lintels) f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["lintels"] = new JsonObject { ["mode"] = "none", ["bearing"] = 0, ["height"] = 0.25 } });
        var a = f.Wall(0, 0, 5, 0, type, height: H);
        var b = f.Wall(0, 0, 0, 4, type, height: H);
        Assert.Equal("L", (string?)Joins.Between(f.Model, a, b)?.Attrs?["kind"]);
        return (f, a, b);
    }

    static (string A, string B) Corner(Fixture f, string a, string b, double legA = 1.2, double legB = 0.9, double post = 0, double sill = 0.9, double height = 1.5)
    {
        var r = f.Run("architecture.addCornerWindow", new JsonObject
        {
            ["wallA"] = a, ["wallB"] = b, ["legA"] = legA, ["legB"] = legB, ["post"] = post, ["sill"] = sill, ["height"] = height,
        })!;
        return ((string)r["id"]!, (string)r["legB"]!);
    }

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>A wall's plan cut (at the default 1.2 m, inside the window's height), all its points.</summary>
    static List<Vec2> Cut(Fixture f, string wall) => [.. f.Session.Geometry(wall)!.Plan!.Where(p => p.Kind == "cut").SelectMany(p => p.Points)];

    [Fact]
    public void A_corner_window_on_an_L_has_a_leg_in_each_wall_of_one_type()
    {
        var (f, a, b) = L();
        var (wa, wb) = Corner(f, a, b);
        var (fa, fb) = (f.Model.Get(wa)!, f.Model.Get(wb)!);
        Assert.True(CornerWindows.IsLeg(fa) && CornerWindows.IsLeg(fb));
        Assert.Equal(IfcClass.Window, fa.Class);
        Assert.Equal(a, Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, wa)!.Id)!.Id);
        Assert.Equal(b, Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, wb)!.Id)!.Id);
        Assert.Equal(f.Model.RelatingOf(wa, IfcClass.RelDefinesByType)!.Id, f.Model.RelatingOf(wb, IfcClass.RelDefinesByType)!.Id);
        Assert.Equal(fa.Name, fb.Name);
        // Leg A runs on to leg B's frame face (115 mm from the corner); leg B stops against leg A's frame (115 + 70 mm).
        Assert.Equal(1.2 - In, Openings.SpecOf(f.Model, wa)!.Width, 9);
        Assert.Equal(0.9 - In - Depth, Openings.SpecOf(f.Model, wb)!.Width, 9);
        Assert.Equal(1.5, Openings.SpecOf(f.Model, wa)!.Height, 9);
        // Leg A's window from 115 mm past the outer corner (x = −0.15) to 1.2 m from it: its middle along wall A.
        var pa = Openings.Place(f.Model, Openings.OpeningOf(f.Model, wa)!);
        Assert.Equal(-0.15 + (1.2 + In) / 2, pa.Along, 9);
        Assert.Equal(0.9, pa.Sill, 9);
        // Both exteriors to the outside of the L: wall A's right face (y < 0), wall B's left one (x < 0).
        Assert.False(fa.Bool("flipSide"));
        Assert.True(fb.Bool("flipSide"));
        var q = f.Session.Query("architecture.cornerWindow", new JsonObject { ["id"] = wb })!;
        Assert.Equal(wa, (string?)q["primary"]);
        Assert.Equal(-0.15, Json.Number(q["corner"]![0])!.Value, 9);
        Assert.Equal(-0.15, Json.Number(q["corner"]![1])!.Value, 9);
    }

    [Fact]
    public void Placed_by_a_click_near_the_corner_leg_A_goes_in_the_wall_clicked()
    {
        var (f, a, b) = L();
        var r = f.Run("architecture.addCornerWindow", new JsonObject { ["x"] = 0.05, ["y"] = 0.6 })!;
        Assert.Equal(b, Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, (string)r["id"]!)!.Id)!.Id);
        Assert.Equal(a, Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, (string)r["legB"]!)!.Id)!.Id);
    }

    [Fact]
    public void Refused_where_the_walls_do_not_meet_in_a_right_angled_L()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 300", ("Brick", T, true));
        // A T: the wall stops on the other's run.
        var run = f.Wall(0, 0, 6, 0, type, height: H);
        var stem = f.Wall(3, 0, 3, 4, type, height: H);
        var e = Assert.Throws<CommandException>(() => Corner(f, run, stem));
        Assert.Contains("T", e.Message);
        // Not joined at all.
        var far = f.Wall(10, 0, 14, 0, type, height: H);
        Assert.Contains("not joined", Assert.Throws<CommandException>(() => Corner(f, run, far)).Message);
        // Two walls at 60°.
        var p = f.Wall(20, 0, 25, 0, type, height: H);
        var q = f.Wall(20, 0, 20 + 4 * Math.Cos(Math.PI / 3), 4 * Math.Sin(Math.PI / 3), type, height: H);
        Assert.Contains("right-angled", Assert.Throws<CommandException>(() => Corner(f, p, q)).Message);
        // No corner near the click.
        Assert.Throws<CommandException>(() => f.Run("architecture.addCornerWindow", new JsonObject { ["x"] = 50.0, ["y"] = 50.0 }));
        Assert.Empty(f.Model.OfClass(IfcClass.Window));
    }

    [Fact]
    public void Both_walls_are_cut_to_the_corner_and_the_join_with_them()
    {
        var (f, a, b) = L();
        // Whole: wall A 5 m along its axis (its mitred half of the corner), wall B 4 m, 300 mm thick, 3 m high.
        Assert.Equal(5 * T * H, Volume(f, a), 6);
        Assert.Equal(4 * T * H, Volume(f, b), 6);
        Corner(f, a, b);
        // Each wall gives up its strip from the mitre to the leg's far jamb (1.05 m along wall A, 0.75 m along wall B), 1.5 m high.
        Assert.Equal(5 * T * H - 1.05 * T * 1.5, Volume(f, a), 6);
        Assert.Equal(4 * T * H - 0.75 * T * 1.5, Volume(f, b), 6);
        // In plan (cut at 1.2 m): nothing of the walls inside the window's box, the corner open.
        Assert.All(Cut(f, a), p => Assert.True(p.X >= 1.05 - 1e-6, $"wall A at {p}"));
        Assert.All(Cut(f, b), p => Assert.True(p.Y >= 0.75 - 1e-6, $"wall B at {p}"));
    }

    [Fact]
    public void The_lintels_over_both_legs_meet_at_the_corner_without_overlapping()
    {
        // The default rule (precast, 250 mm high): a lintel over each leg and its reach; at the corner one runs through and the
        // other stops against it (LintelJoins), so the two walls hold the same volume as with no lintels, nothing counted twice.
        var (f, a, b) = L(lintels: true);
        Corner(f, a, b);
        var lintels = f.Session.Geometry(a)!.Parts.Concat(f.Session.Geometry(b)!.Parts).Where(p => p.Name.Contains("intel")).ToList();
        Assert.True(lintels.Count >= 2, $"{lintels.Count} lintels");
        Assert.Equal((5 + 4) * T * H - (1.05 + 0.75) * T * 1.5, Volume(f, a) + Volume(f, b), 6);
    }

    [Fact]
    public void A_corner_post_stands_where_the_walls_met()
    {
        var (f, a, b) = L();
        Assert.Throws<CommandException>(() => Corner(f, a, b, post: 0.05));
        var (wa, wb) = Corner(f, a, b, post: 0.1);
        // Both legs against the post: 115 mm in and the post's 100 mm.
        Assert.Equal(1.2 - In - 0.1, Openings.SpecOf(f.Model, wa)!.Width, 9);
        Assert.Equal(0.9 - In - 0.1, Openings.SpecOf(f.Model, wb)!.Width, 9);
        var post = f.Session.Geometry(wa)!.Parts.Single(p => p.Name == "Corner post");
        var box = Measure.Bounds(post.Solid)!.Value;
        Assert.Equal(-0.15 + In, box.Min.X, 9);
        Assert.Equal(-0.15 + In + 0.1, box.Max.X, 9);
        Assert.Equal(-0.15 + In, box.Min.Y, 9);
        Assert.Equal(-0.15 + In + 0.1, box.Max.Y, 9);
        Assert.Equal(0.9, box.Min.Z, 9);
        Assert.Equal(2.4, box.Max.Z, 9);
        Assert.Equal(0.1 * 0.1 * 1.5, Measure.Volume(post.Solid), 9);
        // In plan: cut.
        Assert.Contains(f.Session.Geometry(wa)!.Plan!, p => p.Kind == "heavy" && p.Closed && p.Points.Count == 4 && p.Points.All(q => q.X > -0.15 && q.X < 0.1 && q.Y > -0.15 && q.Y < 0.1));
        // None again: the post goes, the legs run to the corner.
        f.Run("architecture.updateCornerWindow", new JsonObject { ["id"] = wb, ["post"] = 0.0 });
        Assert.DoesNotContain(f.Session.Geometry(wa)!.Parts, p => p.Name == "Corner post");
        Assert.Equal(1.2 - In, Openings.SpecOf(f.Model, wa)!.Width, 9);
    }

    [Fact]
    public void Legs_sill_and_height_change_together_in_one_step_each()
    {
        var (f, a, b) = L();
        var (wa, wb) = Corner(f, a, b);
        f.Run("architecture.updateCornerWindow", new JsonObject { ["id"] = wa, ["legA"] = 1.5, ["legB"] = 1.0 });
        Assert.Equal(1.5 - In, Openings.SpecOf(f.Model, wa)!.Width, 9);
        Assert.Equal(1.0 - In - Depth, Openings.SpecOf(f.Model, wb)!.Width, 9);
        Assert.Equal(5 * T * H - 1.35 * T * 1.5, Volume(f, a), 6);
        // The window's own width (its grip, its Properties): that leg's window, the leg measured from the corner follows.
        f.Run("architecture.setJoinerySize", new JsonObject { ["id"] = wb, ["width"] = 0.6 });
        Assert.Equal(0.6, Openings.SpecOf(f.Model, wb)!.Width, 9);
        Assert.Equal(0.6 + In + Depth, CornerWindows.ValuesOf(f.Model, f.Model.Get(wa)!).LegB, 9);
        // Sill and height: both legs.
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = wb, ["sill"] = 0.6 });
        Assert.Equal(0.6, Openings.Place(f.Model, Openings.OpeningOf(f.Model, wa)!).Sill, 9);
        f.Run("architecture.setJoinerySize", new JsonObject { ["id"] = wa, ["height"] = 1.8 });
        Assert.Equal(1.8, Openings.SpecOf(f.Model, wb)!.Height, 9);
        // Moved along: refused, it stays at its corner; flipped: refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.moveOpening", new JsonObject { ["id"] = wa, ["along"] = 3.0 }));
        // Past the wall's end: refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.updateCornerWindow", new JsonObject { ["id"] = wa, ["legB"] = 6.0 }));
        // Each change one undo step.
        f.Session.Undo(f.Session.Author);
        Assert.Equal(1.5, Openings.SpecOf(f.Model, wb)!.Height, 9);
        f.Session.Undo(f.Session.Author);
        Assert.Equal(0.9, Openings.Place(f.Model, Openings.OpeningOf(f.Model, wa)!).Sill, 9);
    }

    [Fact]
    public void The_legs_follow_the_corner_when_a_wall_moves_and_refuse_a_corner_broken()
    {
        var (f, a, b) = L();
        var (wa, wb) = Corner(f, a, b);
        // Wall B moved 1 m along x with its corner (wall A's start follows, the join kept): the legs stay at the corner.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["x1"] = 1.0, ["x2"] = 1.0 });
        var pa = Openings.Place(f.Model, Openings.OpeningOf(f.Model, wa)!);
        var fa = Openings.FrameOf(f.Model, f.Model.Get(a)!);
        var middle = fa.Start + fa.Dir * pa.Along;
        Assert.Equal(1.0 - 0.15 + (1.2 + In) / 2, middle.X, 6);
        Assert.Equal(1.0, Walls.Start(f.Model.Get(a)!).X, 9);
        Assert.Equal(4 * T * H - 1.05 * T * 1.5, Volume(f, a), 6);
        // Wall B turned off square: refused with the reason.
        var e = Assert.Throws<CommandException>(() => f.Run("architecture.updateWall", new JsonObject { ["id"] = b, ["x2"] = 2.5 }));
        Assert.Contains("corner window", e.Message);
    }

    [Fact]
    public void Deleting_a_leg_or_a_wall_takes_the_whole_corner_window()
    {
        var (f, a, b) = L();
        var (wa, _) = Corner(f, a, b);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(wa) });
        Assert.Empty(f.Model.OfClass(IfcClass.Window));
        Assert.Empty(f.Model.OfClass(IfcClass.OpeningElement));
        f.Session.Undo(f.Session.Author);
        Assert.Equal(2, f.Model.OfClass(IfcClass.Window).Count());
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(b) });
        Assert.Empty(f.Model.OfClass(IfcClass.Window));
        Assert.Empty(f.Model.OfClass(IfcClass.OpeningElement));
        Assert.Equal(5 * T * H, Volume(f, a), 6);
    }

    [Fact]
    public void One_undo_step_and_the_globalids_stay_through_a_rebuild()
    {
        var (f, a, b) = L();
        var before = f.Model.OfClass(IfcClass.Window).Count();
        var (wa, wb) = Corner(f, a, b);
        var openings = f.Model.OfClass(IfcClass.OpeningElement).Select(o => o.Id).OrderBy(x => x).ToList();
        f.Run("architecture.updateCornerWindow", new JsonObject { ["id"] = wa, ["legA"] = 1.4, ["post"] = 0.1 });
        Assert.NotNull(f.Model.Get(wa));
        Assert.NotNull(f.Model.Get(wb));
        Assert.Equal(openings, f.Model.OfClass(IfcClass.OpeningElement).Select(o => o.Id).OrderBy(x => x));
        f.Session.Undo(f.Session.Author);
        f.Session.Undo(f.Session.Author);
        Assert.Equal(before, f.Model.OfClass(IfcClass.Window).Count());
        Assert.Equal(5 * T * H, Volume(f, a), 6);
    }

    [Fact]
    public void One_row_in_the_window_schedule_with_both_legs()
    {
        var (f, a, b) = L();
        var (wa, _) = Corner(f, a, b);
        var data = Lapin.Architecture.Schedules.Schedules.Joinery(f.Model, "window");
        var entry = Assert.Single(data.Entries, e => e.Total > 0);
        Assert.Equal(1, entry.Total);
        Assert.Equal(wa, entry.Occurrences.Single().Id);
        Assert.Equal(2.1, entry.Width, 9);
        Assert.Equal(1.5, entry.Height, 9);
        Assert.Contains("corner", entry.Name);
        // Its quantities: both legs' windows and glass.
        var sets = f.Session.Quantities(wa);
        var corner = Assert.Single(sets, s => s.Name == "Lapin_CornerWindow");
        Assert.Equal(1.2, corner.Quantities.Single(x => x.Name == "LegA").Value, 9);
        Assert.Equal(0.9, corner.Quantities.Single(x => x.Name == "LegB").Value, 9);
        Assert.True(corner.Quantities.Single(x => x.Name == "GlassArea").Value > 0);
    }

    [Fact]
    public void Ifc_has_a_window_per_leg_each_filling_its_wall_and_the_walls_voided_to_the_corner()
    {
        var (f, a, b) = L();
        Corner(f, a, b, post: 0.1);
        string Export()
        {
            using var ms = new MemoryStream();
            IfcExport.Write(f.Session, ms, "corner.ifc", new IfcExportOptions("IFC4", "group", null));
            return Encoding.UTF8.GetString(ms.ToArray());
        }
        var ifc = Export();
        Assert.Equal(2, ifc.Split("IFCWINDOW(").Length - 1);
        // Each leg's opening, and each wall's reach to the corner.
        Assert.Equal(4, ifc.Split("IFCOPENINGELEMENT(").Length - 1);
        Assert.Equal(4, ifc.Split("IFCRELVOIDSELEMENT(").Length - 1);
        Assert.Equal(2, ifc.Split("IFCRELFILLSELEMENT(").Length - 1);
        // The pair told in Lapin's intent, the same GlobalIds at every export.
        Assert.Contains("corner", ifc);
        static IEnumerable<string> Ids(string t) => t.Split('\n').Where(l => l.Contains("IFCOPENINGELEMENT(", StringComparison.Ordinal)).Select(l => l.Split('\'')[1]);
        Assert.Equal(Ids(ifc), Ids(Export()));
    }
}
