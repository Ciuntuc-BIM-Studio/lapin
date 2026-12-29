using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 528: an opening in a curved wall given a shaped head (a segmental arch, a semicircle…) kept cutting the wall as a
/// rectangle. Its hole is now its outline on the wall's developed face, carried across the wall on the lines across it (radial),
/// as a straight wall's takes its outline out (<see cref="WallOpeningTests"/>).
/// </summary>
public sealed class CurvedOpeningShapeTests
{
    const double R = 5;

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>A quarter circle of radius 5 round the origin, from (5, 0) to (0, 5).</summary>
    static string QuarterWall(Fixture f) =>
        (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = R, ["y1"] = 0, ["x2"] = 0, ["y2"] = R, ["arc"] = -R * (1 - Math.Cos(Math.PI / 4)) })!["id"]!;

    [Theory]
    // The same outlines and areas as a straight wall's (WallOpeningTests).
    [InlineData("round", null, 1.0, 2.1, 1.0 * 1.6 + Math.PI * 0.25 / 2)]
    [InlineData("segmental", 0.2, 1.2, 2.1, 1.2 * 1.9 + 0.6435011087932844 - 0.48)]
    [InlineData("elliptical", 0.5, 1.6, 2.2, 1.6 * 1.7 + Math.PI * 0.8 * 0.5 / 2)]
    [InlineData("radiused", 0.3, 1.2, 2.1, 1.2 * 2.1 - 2 * (1 - Math.PI / 4) * 0.3 * 0.3)]
    [InlineData("circle", null, 1.0, 1.0, Math.PI * 0.25)]
    [InlineData("pointed", 0.9, 1.0, 2.4, 2.1355517590704594)]
    public void A_shaped_head_changed_on_an_opening_in_a_curved_wall_takes_its_outline_out_of_the_wall(string kind, double? rise, double width, double height, double area)
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = QuarterWall(f);
        var full = Volume(f, wall);
        var along = PathCurve.Of(f.Model.Get(wall)!).Length / 2;
        var id = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = along, ["sill"] = 0.3, ["width"] = width, ["height"] = height })!["id"]!;
        var rect = full - Volume(f, wall);
        Assert.True(rect > 0.1);

        // The head changed afterwards, as the properties change it: the hole is the outline's, its area over the rectangle's.
        var args = new JsonObject { ["id"] = id, ["shape"] = kind };
        if (rise != null) args["rise"] = rise;
        f.Run("architecture.updateWallOpening", args);
        Assert.Equal(kind, f.Model.Get(id)!.Str("shape"));
        var shaped = full - Volume(f, wall);
        Assert.InRange(shaped / rect, area / (width * height) - 0.004, area / (width * height) + 0.004);

        // The opening's own body (as IFC takes it) is the same outline, bent with the wall: none of it off the wall's arc band.
        var placed = Openings.Place(f.Model, f.Model.Get(id)!);
        var body = Openings.CutterIn(f.Model, f.Model.Get(wall)!, placed)!;
        var box = Openings.CutterIn(f.Model, f.Model.Get(wall)!, placed with { Shape = null })!;
        Assert.InRange(Measure.Volume(body) / Measure.Volume(box), area / (width * height) - 0.004, area / (width * height) + 0.004);
        foreach (var v in body.Vertices)
        {
            var r = Math.Sqrt(v.X * v.X + v.Y * v.Y);
            Assert.InRange(r, R - 0.5, R + 0.5);
        }
    }

    [Fact]
    public void A_rectangular_opening_in_a_curved_wall_is_cut_as_before()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = QuarterWall(f);
        var along = PathCurve.Of(f.Model.Get(wall)!).Length / 2;
        var id = (string)f.Run("architecture.addWallOpening", new JsonObject { ["wallId"] = wall, ["along"] = along, ["width"] = 1.2, ["height"] = 2.1 })!["id"]!;
        var placed = Openings.Place(f.Model, f.Model.Get(id)!);
        Assert.Null(placed.Shape);
        var body = Openings.CutterIn(f.Model, f.Model.Get(wall)!, placed)!;
        var frame = Openings.FrameOf(f.Model, f.Model.Get(wall)!, along);
        var band = Prism.ExtrudeFootprint(PathCurve.Of(f.Model.Get(wall)!).Band(_ => along - 0.6, _ => along + 0.6, frame.YMin - 0.05, frame.YMax + 0.05), frame.Base + placed.Sill, 2.1)!;
        Assert.Equal(Measure.Volume(band), Measure.Volume(body), 9);
    }
}
