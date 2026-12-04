using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>A door's or window's frame, sash or leaf and glass read from its parts (decision 970, AC1), and the configurator's sash standing off the frame and lapping over it.</summary>
public class JoineryFitTests
{
    /// <summary>A box's eight corners, x along the wall, y across it (its left +), z up.</summary>
    static IReadOnlyList<Vec3> B(double x0, double x1, double y0, double y1, double z0, double z1) =>
        [new(x0, y0, z0), new(x1, y0, z0), new(x1, y1, z0), new(x0, y1, z0), new(x0, y0, z1), new(x1, y0, z1), new(x1, y1, z1), new(x0, y1, z1)];

    [Fact]
    public void A_window_s_frame_sash_and_glass_are_read_from_its_parts()
    {
        // A 1.5 × 1.4 window in a wall whose right face is y = -0.15: frame 50 × 50 mm, 20 mm in from that face; a sash 25 mm over
        // the frame's inner edge, 50 mm deep, 25 mm proud of the frame; 20 mm glass; a handle.
        IReadOnlyList<IReadOnlyList<Vec3>> parts =
        [
            B(0, 0.05, -0.13, -0.08, 0, 1.4), B(1.45, 1.5, -0.13, -0.08, 0, 1.4), B(0.05, 1.45, -0.13, -0.08, 1.35, 1.4), B(0.05, 1.45, -0.13, -0.08, 0, 0.05),
            B(0.025, 1.475, -0.155, -0.105, 0.025, 1.375),
            B(0.075, 1.425, -0.14, -0.12, 0.075, 1.325),
            B(1.3, 1.33, -0.07, -0.05, 0.6, 0.72),
        ];
        var fit = JoineryFits.Read(parts, default(Vec2), new Vec2(1, 0), new Vec2(0, 1), -0.15, door: false)!;
        Assert.Equal(["frame", "frame", "frame", "frame", "sash", "glass", "hardware"], fit.Roles);
        Assert.Equal(0.05, fit.FrameWidth, 9);
        Assert.Equal(0.05, fit.FrameDepth, 9);
        Assert.Equal(0.02, fit.FrameFromRight, 9);
        Assert.Equal(new JoineryFitSash(0.025, 0.05, 0.025, 0.025), fit.Sash);
        Assert.Equal(new JoineryFitGlass(0.02, 0.025), fit.Glass);
    }

    [Fact]
    public void A_body_without_a_frame_at_its_edges_reads_as_nothing()
    {
        Assert.Null(JoineryFits.Read([B(0, 1, -0.1, 0.1, 0, 2)], default(Vec2), new Vec2(1, 0), new Vec2(0, 1), -0.15, door: true));
    }

    [Fact]
    public void A_sash_stands_off_the_frame_and_laps_over_it_with_its_glass()
    {
        var plain = JoinerySpec.DefaultWindow() with { Columns = [1], Rows = [1], Panels = [new JoineryPanel(0, 0, "side-left")], Hardware = new JoineryHardware("none"),
            Frame = new JoineryFrame(0.05, 0.05, 0.05, 0.05, 0), Sash = new JoinerySash(0.025, 0.05, 0.04, 0.02), Width = 1.5, Height = 1.4 };
        var lapped = plain with { Sash = plain.Sash with { Offset = 0.025, Lap = 0.025 } };
        (Vec3 Min, Vec3 Max) Of(JoinerySpec s, string role)
        {
            var bs = Joinery.Boxes(s).Where(b => b.Role == role).ToList();
            return (new(bs.Min(b => b.Min.X), bs.Min(b => b.Min.Y), bs.Min(b => b.Min.Z)), new(bs.Max(b => b.Max.X), bs.Max(b => b.Max.Y), bs.Max(b => b.Max.Z)));
        }
        // Centred in the frame, inside its inner edge, as before.
        var (p0, p1) = Of(plain, "sash");
        Assert.Equal(-0.7, p0.X, 9); Assert.Equal(0.7, p1.X, 9);
        Assert.Equal(-0.025, p0.Y, 9); Assert.Equal(0.025, p1.Y, 9);
        Assert.Equal(0.05, p0.Z, 9); Assert.Equal(1.35, p1.Z, 9);
        // Stood 25 mm towards the exterior and 25 mm over the frame on every side; the glass with it.
        var (min, max) = Of(lapped, "sash");
        Assert.Equal(-0.725, min.X, 9); Assert.Equal(0.725, max.X, 9);
        Assert.Equal(0.025, min.Z, 9); Assert.Equal(1.375, max.Z, 9);
        Assert.Equal(0, min.Y, 9); Assert.Equal(0.05, max.Y, 9);
        var glass = Of(lapped, "glass");
        Assert.Equal(0.015, glass.Min.Y, 9); Assert.Equal(0.035, glass.Max.Y, 9);
    }

    [Fact]
    public void A_door_s_frame_lining_architraves_leaf_and_glass_panel_are_read_from_its_parts()
    {
        // A 1.0 × 2.1 door in a 0.3 m wall (faces at y = ±0.15): a 40 mm frame flush with the right face, 115 mm deep; a 25 mm lining
        // from it to the left face; 50 × 19 mm architraves on both faces reaching 13 mm in; a 40 mm leaf 12 mm over the frame at its
        // sides and head; its glass 12 mm, set in 100 mm at the sides and top, 200 mm at the bottom.
        IReadOnlyList<IReadOnlyList<Vec3>> parts =
        [
            B(0, 0.04, -0.15, -0.035, 0, 2.1), B(0.96, 1, -0.15, -0.035, 0, 2.1), B(0, 1, -0.15, -0.035, 2.06, 2.1),
            B(0, 0.025, -0.035, 0.15, 0, 2.1), B(0.975, 1, -0.035, 0.15, 0, 2.1), B(0, 1, -0.035, 0.15, 2.075, 2.1),
            B(-0.037, 0.013, -0.169, -0.15, 0, 2.137), B(0.987, 1.037, -0.169, -0.15, 0, 2.137), B(-0.037, 1.037, -0.169, -0.15, 2.087, 2.137),
            B(-0.037, 0.013, 0.15, 0.169, 0, 2.137), B(0.987, 1.037, 0.15, 0.169, 0, 2.137), B(-0.037, 1.037, 0.15, 0.169, 2.087, 2.137),
            B(0.028, 0.972, -0.15, -0.11, 0, 2.072),
            B(0.128, 0.872, -0.136, -0.124, 0.2, 1.972),
        ];
        var fit = JoineryFits.Read(parts, default(Vec2), new Vec2(1, 0), new Vec2(0, 1), -0.15, door: true, leftFace: 0.15)!;
        Assert.Equal(["frame", "frame", "frame", "lining", "lining", "lining", "architrave", "architrave", "architrave", "architrave", "architrave", "architrave", "leaf", "glass"], fit.Roles);
        Assert.Equal(0.04, fit.FrameWidth, 9);
        Assert.Equal(0.115, fit.FrameDepth, 9);
        Assert.Equal(0, fit.FrameFromRight, 9);
        Assert.Equal(0.025, fit.Lining!.Value, 9);
        Assert.Equal(new JoineryFitArchitrave(true, true, 0.05, 0.019, 0.013), fit.Architrave);
        Assert.Equal(new JoineryFitSash(0.1, 0.04, 0.0375, 0.012, 0.2, 0.1), fit.Sash);
    }

    [Fact]
    public void A_lining_and_architraves_dress_a_door_in_its_wall()
    {
        var d = new Fixture(new ArchitectureModule());
        var type = d.Type("Wall 300", ("Brick", 0.3, true));
        var wall = d.Wall(0, 0, 4, 0, type);
        var spec = JoinerySpec.DefaultDoor() with
        {
            Width = 1, Height = 2.1, Frame = new JoineryFrame(0.115, 0.04, 0.04, 0.04, 0), Position = new JoineryPosition("exterior", 0),
            Details = new JoineryDetails(Reveal: new JoineryReveal("none"), Lining: new JoineryLining(true, 0.025), Architrave: new JoineryArchitrave(true, true, 0.05, 0.019, 0.013)),
            Threshold = 0,
        };
        var typeId = (string)d.Run("architecture.createJoineryType", new System.Text.Json.Nodes.JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var door = (string)d.Run("architecture.addDoor", new System.Text.Json.Nodes.JsonObject { ["wallId"] = wall, ["along"] = 2, ["typeId"] = typeId })!["id"]!;
        var g = d.Session.Geometry(door)!;
        (Vec3 Min, Vec3 Max) Of(string key) { var vs = g.Parts.Where(p => p.Key == key).SelectMany(p => p.Solid.Vertices).ToList(); return (new(vs.Min(v => v.X), vs.Min(v => v.Y), vs.Min(v => v.Z)), new(vs.Max(v => v.X), vs.Max(v => v.Y), vs.Max(v => v.Z))); }
        // The lining inside the opening, from the frame's interior face to the wall's other face; nothing between the frame and its own face.
        var lining = Of("lining");
        Assert.Equal(1.5, lining.Min.X, 6); Assert.Equal(2.5, lining.Max.X, 6);
        Assert.Equal(0.185, lining.Max.Y - lining.Min.Y, 6);
        Assert.Equal(2.1, lining.Max.Z - lining.Min.Z, 6);
        // The architraves on both faces, 19 mm proud, 37 mm out past the opening and 13 mm in.
        var arc = Of("architrave");
        Assert.Equal(1.5 - 0.037, arc.Min.X, 6); Assert.Equal(2.5 + 0.037, arc.Max.X, 6);
        Assert.Equal(0.3 + 2 * 0.019, arc.Max.Y - arc.Min.Y, 6);
        Assert.Equal(2.1 + 0.037, arc.Max.Z - arc.Min.Z, 6);
    }

    [Fact]
    public void A_window_s_board_architrave_without_a_bottom_and_shutters_beside_it_are_read_from_its_parts()
    {
        // Archicad's Window 27 as Hillside House has it (decision 1001): a 1.5 × 1.4 window in a 0.3 m wall (faces at y = ±0.15), its
        // frame 50 mm, 70 mm deep; a window board inside, two flat pieces under it from the frame's inner face, 55 mm thick from
        // 5 mm under the frame; architraves on the left face on its jambs and head only, the jambs from 20 mm up; a panel of 18 boards
        // slid open beside it on the right face, 25 mm proud; a rose on the left face.
        var parts = new List<IReadOnlyList<Vec3>>
        {
            B(0, 0.05, -0.1, -0.03, 0, 1.4), B(1.45, 1.5, -0.1, -0.03, 0, 1.4), B(0.05, 1.45, -0.1, -0.03, 1.35, 1.4), B(0.05, 1.45, -0.1, -0.03, 0, 0.05),
            B(0.025, 1.475, -0.115, -0.065, 0.025, 1.375),
            B(0.075, 1.425, -0.1, -0.08, 0.075, 1.325),
            B(0, 1.5, -0.03, 0.13, 0, 0.005), B(0, 1.5, -0.03, 0.18, -0.005, 0.05),
            B(0, 0.025, 0.15, 0.175, 0.02, 1.4), B(1.475, 1.5, 0.15, 0.175, 0.02, 1.4), B(0, 1.5, 0.15, 0.175, 1.375, 1.4),
            B(1.3, 1.35, 0.15, 0.16, 0.6, 0.73),
        };
        for (var i = 0; i < 18; i++) parts.Add(B(1.5 + i * 0.081, 1.5 + i * 0.081 + 0.076, -0.175, -0.15, 0.057, 1.38));
        var fit = JoineryFits.Read(parts, default(Vec2), new Vec2(1, 0), new Vec2(0, 1), -0.15, door: false, leftFace: 0.15)!;
        Assert.Equal(["frame", "frame", "frame", "frame", "sash", "glass", "board", "board", "architrave", "architrave", "architrave", "hardware", .. Enumerable.Repeat("shutters", 18)], fit.Roles);
        Assert.Null(fit.Lining);
        Assert.Equal(new JoineryFitBoard(0.21, 0, 0.055, -0.005), fit.Board);
        Assert.Equal(new JoineryFitArchitrave(false, true, 0.025, 0.025, 0.025, 0.02), fit.Architrave);
        var sh = fit.Shutters!;
        Assert.Equal([(0.75, 0.75 + 17 * 0.081 + 0.076)], sh.Leaves.Select(l => (Math.Round(l.A, 6), Math.Round(l.B, 6))));
        Assert.Equal((0, 0.025, 0.057, 1.323), (sh.Gap, sh.Thickness, sh.Rise, sh.Height));
        // Flipped (it opens to the wall's right, Lapin's type turned round): the panel on the type's other side.
        var flipped = JoineryFits.Read(parts.Select(p => (IReadOnlyList<Vec3>)[.. p.Select(v => new Vec3(v.X, -v.Y, v.Z))]).ToList(), default(Vec2), new Vec2(1, 0), new Vec2(0, -1), -0.15, door: false, leftFace: 0.15)!;
        Assert.Equal([(-0.75 - 17 * 0.081 - 0.076, -0.75)], flipped.Shutters!.Leaves.Select(l => (Math.Round(l.A, 6), Math.Round(l.B, 6))));
    }

    [Fact]
    public void A_door_s_threshold_is_read_and_the_far_side_rose_is_hardware_not_an_architrave()
    {
        // Archicad's Door 27 as Hillside House has it (decision 1001): a 1.0 × 2.1 door, its frame 40 mm, a 12 mm threshold across the
        // wall under the leaf, the leaf on it; the handle's rose and lever on the far face, past the wall.
        IReadOnlyList<IReadOnlyList<Vec3>> parts =
        [
            B(0, 1, -0.15, 0.15, 0, 0.012), B(0, 0.04, -0.03, 0.02, 0, 2.06), B(0.96, 1, -0.03, 0.02, 0, 2.06), B(0, 1, -0.03, 0.02, 2.06, 2.1),
            B(0.04, 0.96, -0.02, 0.02, 0.012, 2.06),
            B(0.8, 0.85, 0.15, 0.16, 0.95, 1.08), B(0.72, 0.85, 0.16, 0.21, 1.0, 1.02),
        ];
        var fit = JoineryFits.Read(parts, default(Vec2), new Vec2(1, 0), new Vec2(0, 1), -0.15, door: true, leftFace: 0.15)!;
        Assert.Equal(["frame", "frame", "frame", "frame", "leaf", "hardware", "hardware"], fit.Roles);
        Assert.Null(fit.Architrave);
        Assert.Equal(0.012, fit.Threshold!.Value, 9);
    }

    [Fact]
    public void A_window_board_set_low_an_architrave_on_its_jambs_and_a_narrow_shutter_dress_a_window_in_its_wall()
    {
        var d = new Fixture(new ArchitectureModule());
        var type = d.Type("Wall 300", ("Brick", 0.3, true));
        var wall = d.Wall(0, 0, 6, 0, type);
        var spec = JoinerySpec.DefaultWindow() with
        {
            Width = 1.5, Height = 1.4, SillHeight = 0.9, Frame = new JoineryFrame(0.07, 0.05, 0.05, 0.05, 0), Position = new JoineryPosition("exterior", 0.05),
            Board = new JoineryBoard(0.21, 0, 0.055, -0.005),
            Details = new JoineryDetails(Reveal: new JoineryReveal("none"), Architrave: new JoineryArchitrave(true, false, 0.025, 0.025, 0.025, Foot: 0.02),
                Shutters: new JoineryShutters(On: true, Style: "planks", Leaves: 1, Open: true, Thickness: 0.025, Gap: 0, Overlap: 0, Rise: 0.057, Height: 1.323, Width: 1.453)),
        };
        var typeId = (string)d.Run("architecture.createJoineryType", new System.Text.Json.Nodes.JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
        var window = (string)d.Run("architecture.addWindow", new System.Text.Json.Nodes.JsonObject { ["wallId"] = wall, ["along"] = 2, ["typeId"] = typeId, ["sill"] = 0.9 })!["id"]!;
        var g = d.Session.Geometry(window)!;
        (Vec3 Min, Vec3 Max) Of(string key) { var vs = g.Parts.Where(p => p.Key == key).SelectMany(p => p.Solid.Vertices).ToList(); return (new(vs.Min(v => v.X), vs.Min(v => v.Y), vs.Min(v => v.Z)), new(vs.Max(v => v.X), vs.Max(v => v.Y), vs.Max(v => v.Z))); }
        // The board 55 mm thick from 5 mm under the window's bottom, across its width.
        var board = Of("board");
        Assert.Equal((0.895, 0.95), (Math.Round(board.Min.Z, 6), Math.Round(board.Max.Z, 6)));
        Assert.Equal((1.25, 2.75), (Math.Round(board.Min.X, 6), Math.Round(board.Max.X, 6)));
        Assert.Equal(0.21, board.Max.Y - board.Min.Y, 6);
        // The architrave on its jambs and head only, the jambs from 20 mm up: nothing under the window.
        var arc = Of("architrave");
        Assert.Equal((0.92, 2.3), (Math.Round(arc.Min.Z, 6), Math.Round(arc.Max.Z, 6)));
        // The shutter 1.453 m wide from the window's end, as high as asked.
        var sh = Of("shutters");
        Assert.Equal((2.75, 4.203), (Math.Round(sh.Min.X, 6), Math.Round(sh.Max.X, 6)));
        Assert.Equal((0.957, 2.28), (Math.Round(sh.Min.Z, 6), Math.Round(sh.Max.Z, 6)));
        Assert.Equal(0.025, sh.Max.Y - sh.Min.Y, 6);
    }

    /// <summary>
    /// Revit's fire-exit door (decision 1098) as its body comes: a 910 × 2110 opening in a 125 mm wall whose right face is y = 0; its frame
    /// one piece, 70 mm jambs and head 114 mm deep flush with that face, its jambs running on 25 mm past the opening over it, 30 mm
    /// proud, 73 mm wide from the frame's outer edge (48 mm into the opening), at the sides only; a 44 mm leaf 19 mm over the frame, 58
    /// mm off the floor; a handle each side.
    /// </summary>
    internal static List<IReadOnlyList<Vec3>> FireExitDoor(double x0 = 0)
    {
        IReadOnlyList<Vec3> M(params IReadOnlyList<Vec3>[] bs) => [.. bs.SelectMany(b => b).Select(v => new Vec3(v.X + x0, v.Y, v.Z))];
        return
        [
            M(B(-0.025, 0.048, -0.03, 0, 0, 2.11), B(0, 0.07, 0, 0.114, 0, 2.11), B(0.07, 0.84, 0, 0.114, 2.04, 2.11), B(0.84, 0.91, 0, 0.114, 0, 2.11), B(0.862, 0.935, -0.03, 0, 0, 2.11)),
            M(B(0.051, 0.859, 0.025, 0.069, 0.058, 2.059)),
            M(B(0.78, 0.83, -0.03, -0.025, 1.0, 1.05)),
            M(B(0.78, 0.83, 0.075, 0.08, 1.0, 1.05)),
        ];
    }

    [Fact]
    public void A_one_piece_frame_with_wings_and_a_raised_leaf_are_read_from_its_parts()
    {
        var fit = JoineryFits.Read(FireExitDoor(), default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.125)!;
        Assert.Equal(["frame", "leaf", "hardware", "hardware"], fit.Roles);
        Assert.Equal(0.07, fit.FrameWidth, 9);
        Assert.Equal(0.114, fit.FrameDepth, 9);
        Assert.Equal(0, fit.FrameFromRight, 9);
        Assert.Equal(new JoineryFitWings(true, 0.025, 0.03, 0.048, false), fit.Wings);
        Assert.Equal(0.019, fit.Sash!.Lap, 9);
        Assert.Equal(0.058, fit.Sash.Rise!.Value, 9);
        Assert.Equal(0.044, fit.Sash.Depth, 9);
    }

    [Fact]
    public void A_door_s_frame_may_have_wings_and_its_leaf_stand_off_the_floor_and_none_without_them()
    {
        var d = new Fixture(new ArchitectureModule());
        var type = d.Type("Wall 125", ("Block", 0.125, true));
        var wall = d.Wall(0, 0, 4, 0, type);
        var plain = JoinerySpec.DefaultDoor() with { Width = 0.91, Height = 2.11, Frame = new JoineryFrame(0.114, 0.07, 0.07, 0.07, 0), Threshold = 0 };
        Assert.Null(plain.ToJson()["details"]?["wings"]);
        Assert.Null(plain.ToJson()["sash"]?["rise"]);
        var winged = plain with
        {
            Details = (plain.Details ?? new JoineryDetails()) with { Wings = new JoineryWings(true, 0.025, 0.03, 0.048, false) },
            Sash = plain.Sash with { Rise = 0.058 },
        };
        Assert.Equal(winged.ToJson().ToJsonString(), JoinerySpec.From(winged.ToJson())!.ToJson().ToJsonString());
        (Vec3 Min, Vec3 Max) Of(JoinerySpec spec, string key)
        {
            var typeId = (string)d.Run("architecture.createJoineryType", new System.Text.Json.Nodes.JsonObject { ["spec"] = spec.ToJson() })!["id"]!;
            var door = (string)d.Run("architecture.addDoor", new System.Text.Json.Nodes.JsonObject { ["wallId"] = wall, ["along"] = 2, ["typeId"] = typeId })!["id"]!;
            var vs = d.Session.Geometry(door)!.Parts.Where(p => p.Key == key).SelectMany(p => p.Solid.Vertices).ToList();
            d.Run("element.delete", new System.Text.Json.Nodes.JsonObject { ["ids"] = new System.Text.Json.Nodes.JsonArray(door) });
            return (new(vs.Min(v => v.X), vs.Min(v => v.Y), vs.Min(v => v.Z)), new(vs.Max(v => v.X), vs.Max(v => v.Y), vs.Max(v => v.Z)));
        }
        var (p0, p1) = Of(plain, "frame");
        Assert.Equal(1.545, p0.X, 6); Assert.Equal(2.455, p1.X, 6);
        Assert.Equal(0, Of(plain, "leaf").Min.Z, 6);
        // The wings: 25 mm past the opening each side, 30 mm off the exterior face, as high as the opening, one part with the frame.
        var (w0, w1) = Of(winged, "frame");
        Assert.Equal(1.52, w0.X, 6); Assert.Equal(2.48, w1.X, 6);
        Assert.Equal(2.11, w1.Z, 6);
        var wv = d.Session.Geometry(wall)!.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        Assert.True(Math.Abs(w0.Y - (wv.Min(v => v.Y) - 0.03)) < 1e-6 || Math.Abs(w1.Y - (wv.Max(v => v.Y) + 0.03)) < 1e-6);
        Assert.Equal(0.058, Of(winged, "leaf").Min.Z, 6);
    }

    /// <summary>
    /// Revit's fire-exit door as its body really is (decision 1102, measured on "revit model"): a 1010 × 2110 opening in a wall whose right
    /// face is y = 0, its frame one piece: jambs and head of an L section (70 × 89 mm, 25 mm in from that face, a 22 × 47 mm rebate on the
    /// face side), a 55 mm threshold across, feet 25 mm past the opening and 30 mm proud at the bottom (47 mm high); a 44 mm leaf 19 mm
    /// over the frame, 3 mm over the threshold.
    /// </summary>
    internal static List<IReadOnlyList<Vec3>> FireExitDoorAsBuilt()
    {
        IReadOnlyList<Vec3> M(params IReadOnlyList<Vec3>[] bs) => [.. bs.SelectMany(b => b)];
        return
        [
            M(B(0, 0.048, 0.025, 0.114, 0.055, 2.11), B(0.048, 0.07, 0.072, 0.114, 0.055, 2.11), B(0.94, 0.962, 0.072, 0.114, 0.055, 2.11), B(0.962, 1.01, 0.025, 0.114, 0.055, 2.11),
              B(0.07, 0.94, 0.072, 0.114, 2.015, 2.11), B(0.048, 0.962, 0.025, 0.072, 2.036, 2.11),
              B(0, 1.01, 0.025, 0.114, 0, 0.055), B(0, 1.01, 0, 0.025, 0, 0.047),
              B(-0.025, 0, -0.03, 0, 0, 0.047), B(1.01, 1.035, -0.03, 0, 0, 0.047)),
            M(B(0.051, 0.959, 0.025, 0.069, 0.058, 2.034)),
            M(B(0.88, 0.93, -0.03, -0.025, 1.0, 1.05)),
        ];
    }

    [Fact]
    public void A_one_piece_frame_s_section_threshold_and_feet_are_read_from_its_parts()
    {
        var fit = JoineryFits.Read(FireExitDoorAsBuilt(), default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.3)!;
        Assert.Equal(["frame", "leaf", "hardware"], fit.Roles);
        Assert.Equal(0.07, fit.FrameWidth, 9);
        Assert.Equal(0.089, fit.FrameDepth, 9);
        Assert.Equal(0.025, fit.FrameFromRight, 9);
        Assert.Equal(0.055, fit.Threshold!.Value, 9);
        Assert.Equal(new JoineryFitWings(true, 0.025, 0.03, 0, false, 0.047), fit.Wings);
        Assert.Equal(0.003, fit.Sash!.Rise!.Value, 9);
        // Its section: the L of the jambs, 70 × 89, the rebate on the face side.
        var section = fit.FrameSection!;
        Assert.Equal("outline", (string?)section["kind"]);
        Assert.Equal(0.07, (double)section["width"]!, 9);
        Assert.Equal(0.089, (double)section["depth"]!, 9);
        var ring = section["rings"]![0]!.AsArray();
        Assert.True(ring.Count >= 6);
        var outline = ring.Select(p => new Vec2((double)p![0]!, (double)p[1]!)).ToList();
        Assert.Equal(0.07 * 0.089 - 0.022 * 0.047, Polygon2.SignedArea(outline), 6);
    }

    [Fact]
    public void A_door_takes_its_frame_s_section_a_plain_threshold_short_wings_and_a_head_lap_of_its_own()
    {
        // The section read from Revit's fire-exit door (70 × 89, its rebate on the exterior side), a 55 mm threshold, feet 47 mm high.
        var section = new System.Text.Json.Nodes.JsonObject
        {
            ["kind"] = "outline", ["name"] = "Read from its body", ["width"] = 0.07, ["depth"] = 0.089, ["threshold"] = "plain",
            ["rings"] = System.Text.Json.Nodes.JsonNode.Parse("[[[-0.035,0.0445],[-0.035,-0.0445],[0.035,-0.0445],[0.035,-0.0025],[0.013,-0.0025],[0.013,0.0445]]]"),
        };
        var spec = JoinerySpec.DefaultDoor() with
        {
            Width = 1.01, Height = 2.11, Threshold = 0.055, Frame = new JoineryFrame(0.089, 0.07, 0.07, 0.07, 0), FrameSection = section,
            Columns = [1], Rows = [1], Panels = [new JoineryPanel(0, 0, "swing-left")], Hardware = new JoineryHardware("none"),
            Sash = JoinerySpec.DefaultDoor().Sash with { LeafThickness = 0.044, Lap = 0.019, LapTop = 0.018, Rise = 0.003 },
        };
        (Vec3 Min, Vec3 Max) Of(string role)
        {
            var bs = Joinery.Boxes(spec).Where(b => b.Role == role).ToList();
            return (new(bs.Min(b => b.Min.X), bs.Min(b => b.Min.Y), bs.Min(b => b.Min.Z)), new(bs.Max(b => b.Max.X), bs.Max(b => b.Max.Y), bs.Max(b => b.Max.Z)));
        }
        // The threshold a plain bar on the floor, not the jamb's section turned (which hung 8 mm under it).
        Assert.Equal(0, Of("frame").Min.Z, 9);
        var leaf = Of("leaf");
        Assert.Equal(0.058, leaf.Min.Z, 9);
        Assert.Equal(2.11 - 0.07 + 0.018, leaf.Max.Z, 9);
        Assert.Equal(-1.01 / 2 + 0.07 - 0.019, leaf.Min.X, 9);
        // Without "plain" the threshold keeps the frame's section, as before.
        var turned = spec with { FrameSection = (System.Text.Json.Nodes.JsonObject)section.DeepClone() };
        turned.FrameSection!.Remove("threshold");
        Assert.True(Joinery.Boxes(turned).Where(b => b.Role == "frame").Count() >= Joinery.Boxes(spec).Count(b => b.Role == "frame"));
        // Short wings: up to their height only.
        var d = new Fixture(new ArchitectureModule());
        var wall = d.Wall(0, 0, 4, 0, d.Type("Wall 300", ("Block", 0.3, true)));
        var winged = spec with { Details = (spec.Details ?? new JoineryDetails()) with { Wings = new JoineryWings(true, 0.025, 0.03, 0, false, 0.047) } };
        var typeId = (string)d.Run("architecture.createJoineryType", new System.Text.Json.Nodes.JsonObject { ["spec"] = winged.ToJson() })!["id"]!;
        var door = (string)d.Run("architecture.addDoor", new System.Text.Json.Nodes.JsonObject { ["wallId"] = wall, ["along"] = 2, ["typeId"] = typeId })!["id"]!;
        var wings = d.Session.Geometry(door)!.Parts.Single(p => p.Name == "Frame wings").Solid.Vertices;
        Assert.Equal(0.047, wings.Max(v => v.Z) - wings.Min(v => v.Z), 6);
        Assert.Equal(1.01 + 0.05, wings.Max(v => v.X) - wings.Min(v => v.X), 6);
    }

    [Fact]
    public void A_leaf_off_the_frame_s_centre_along_the_wall_is_read_and_built()
    {
        // The as-built fire-exit door with its leaf 0.9 mm off towards the frame's start: its laps the mean of its sides, the rest its shift.
        var parts = FireExitDoorAsBuilt();
        parts[1] = B(0.051 - 0.0009, 0.959 - 0.0009, 0.025, 0.069, 0.058, 2.034);
        var fit = JoineryFits.Read(parts, default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.3)!;
        Assert.Equal(-0.0009, fit.Sash!.Shift!.Value, 6);
        Assert.Equal(0.019, fit.Sash.Lap, 6);
        // Built: the leaf moved so along the type's X; none without it.
        var plain = JoinerySpec.DefaultDoor() with { Columns = [1], Rows = [1], Panels = [new JoineryPanel(0, 0, "swing-left")], Hardware = new JoineryHardware("none") };
        double LeafX(JoinerySpec s) => Joinery.Boxes(s).Where(b => b.Role == "leaf").Min(b => b.Min.X);
        Assert.Equal(LeafX(plain) + 0.002, LeafX(plain with { Sash = plain.Sash with { Shift = 0.002 } }), 9);
        Assert.Null(plain.ToJson()["sash"]?["shift"]);
    }

    /// <summary>
    /// A double door's parts (decision 1128), 1.81 × 2.11 in a 0.2 m wall whose right face is y = 0: a frame of 50 × 100 mm, 20 mm in
    /// from that face; two 44 mm leaves, the given lap over the frame's inner edge (under 0: inside it), 3 mm apart; a handle on each.
    /// </summary>
    static List<IReadOnlyList<Vec3>> DoubleDoor(double lap)
    {
        const double w = 1.81, h = 2.11, f = 0.05, gap = 0.003;
        var mid = w / 2;
        return
        [
            B(0, f, 0.02, 0.12, 0, h), B(w - f, w, 0.02, 0.12, 0, h), B(f, w - f, 0.02, 0.12, h - f, h),
            B(f - lap, mid - gap / 2, 0.05, 0.094, 0, h - f + lap), B(mid + gap / 2, w - f + lap, 0.05, 0.094, 0, h - f + lap),
            B(mid - 0.1, mid - 0.05, 0.094, 0.15, 1.02, 1.08), B(mid + 0.05, mid + 0.1, 0.094, 0.15, 1.02, 1.08),
        ];
    }

    [Fact]
    public void A_double_door_s_two_leaves_are_read_as_a_pair()
    {
        var fit = JoineryFits.Read(DoubleDoor(0.019), default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.2)!;
        Assert.Equal(["frame", "frame", "frame", "leaf", "leaf", "hardware", "hardware"], fit.Roles);
        Assert.Equal(new JoineryFitPair(0.855, 0.855, 0.003), fit.Pair);
        Assert.Equal(0.019, fit.Sash!.Lap, 6);
        Assert.Null(fit.Sash.Shift);
        Assert.Null(fit.Glass);
        // Leaves 3 mm inside the frame's inner edge: a clearance, the lap under 0.
        var inside = JoineryFits.Read(DoubleDoor(-0.003), default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.2)!;
        Assert.Equal(-0.003, inside.Sash!.Lap, 6);
        Assert.Equal(new JoineryFitPair(0.855, 0.855, 0.003), inside.Pair);
        // One leaf with its glass is no pair, as before.
        var single = JoineryFits.Read([B(0, 0.05, 0.02, 0.12, 0, 2.11), B(0.96, 1.01, 0.02, 0.12, 0, 2.11), B(0.05, 0.96, 0.02, 0.12, 2.06, 2.11),
            B(0.05, 0.96, 0.05, 0.094, 0, 2.06), B(0.15, 0.86, 0.065, 0.079, 0.3, 1.9)], default(Vec2), new Vec2(1, 0), new Vec2(0, 1), 0, door: true, 0.2)!;
        Assert.Null(single.Pair);
        Assert.Equal(["frame", "frame", "frame", "leaf", "glass"], single.Roles);
    }

    [Fact]
    public void A_pair_of_leaves_with_a_gap_between_them_is_built_so()
    {
        var spec = JoinerySpec.DefaultDoor() with
        {
            Width = 1.81, Height = 2.11, Frame = new JoineryFrame(0.1, 0.05, 0.05, 0.05, 0), Columns = [1, 1], Rows = [1], Mullions = [0],
            Panels = [new JoineryPanel(0, 0, "swing-left", Infill: "solid"), new JoineryPanel(1, 0, "swing-right", Infill: "solid")],
            Hardware = new JoineryHardware("none"), Sash = JoinerySpec.DefaultDoor().Sash with { Lap = 0.019, LeafThickness = 0.044 },
        };
        List<(double X0, double X1)> Leaves(JoinerySpec s) => [.. Joinery.Boxes(s).Where(b => b.Role == "leaf").Select(b => (b.Min.X, b.Max.X)).OrderBy(x => x.Item1)];
        // A gap between the leaves (butt, no bolts): each stops half of it short of the meeting line, lapping the frame at its outer edge only.
        var gapped = spec with { Meeting = new JoineryMeeting("butt", Bolts: false, Gap: 0.003) };
        Assert.Null(Joinery.Problem(gapped));
        var two = Leaves(gapped);
        Assert.Equal(2, two.Count);
        Assert.Equal(-0.905 + 0.05 - 0.019, two[0].X0, 9);
        Assert.Equal(-0.0015, two[0].X1, 9);
        Assert.Equal(0.0015, two[1].X0, 9);
        Assert.Equal(0.905 - 0.05 + 0.019, two[1].X1, 9);
        // Without a gap the leaves lap at every edge, as before.
        var before = Leaves(spec);
        Assert.Equal(0.019, before[0].X1, 9);
        Assert.Null(spec.ToJson()["meeting"]?["gap"]);
        // A clearance (a lap under 0): the leaf inside the frame's inner edge.
        var clear = Leaves(gapped with { Sash = gapped.Sash with { Lap = -0.003 } });
        Assert.Equal(-0.905 + 0.05 + 0.003, clear[0].X0, 9);
        Assert.Equal(-0.0015, clear[0].X1, 9);
        Assert.NotNull(Joinery.Problem(gapped with { Meeting = gapped.Meeting! with { Gap = 0.05 } }));
    }
}
