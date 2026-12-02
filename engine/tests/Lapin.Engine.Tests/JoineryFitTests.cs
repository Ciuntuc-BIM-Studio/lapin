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
}
