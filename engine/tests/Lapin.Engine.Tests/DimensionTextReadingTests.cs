using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A vertical dimension's value reads from bottom to top, from the right of the drawing (ISO 129-1): its angle +90°,
/// anticlockwise on paper, whichever way the line was drawn; horizontal and slanted values keep today's folding.
/// </summary>
public class DimensionTextReadingTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    static double ValueAngle(Fixture f, double[] a, double[] b, double[] at, double[] dir)
    {
        var id = (string)f.Run("drafting.addDimension", new JsonObject
        {
            ["viewId"] = Plan(f),
            ["pts"] = new JsonArray(new JsonArray(a[0], a[1]), new JsonArray(b[0], b[1])),
            ["at"] = new JsonArray(at[0], at[1]), ["dir"] = new JsonArray(dir[0], dir[1]),
        })!["id"]!;
        return Views.Render(f.Session.Reader, Views.Find(f.Model, Plan(f))!, false).Marks.Single(m => m.Owner == id).Texts.Single().Text.Angle;
    }

    [Theory]
    [InlineData(0, 0, 0, 3, 0, 1)]
    [InlineData(0, 3, 0, 0, 0, 1)]
    [InlineData(0, 0, 0, 3, 0, -1)]
    [InlineData(0, 3, 0, 0, 0, -1)]
    public void A_vertical_value_reads_bottom_to_top(double ax, double ay, double bx, double by, double dx, double dy)
    {
        var f = F();
        Assert.Equal(90, ValueAngle(f, [ax, ay], [bx, by], [-2, 0], [dx, dy]), 6);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(-1, 0)]
    public void A_horizontal_value_is_unchanged(double dx, double dy)
    {
        var f = F();
        Assert.Equal(0, ValueAngle(f, [0, 0], [3, 0], [0, 2], [dx, dy]), 6);
    }

    [Fact]
    public void Slanted_values_fold_as_before()
    {
        var f = F();
        var r = 89 * Math.PI / 180;
        Assert.Equal(89, ValueAngle(f, [0, 0], [3 * Math.Cos(r), 3 * Math.Sin(r)], [-2, 0], [Math.Cos(r), Math.Sin(r)]), 6);
        Assert.Equal(89, ValueAngle(f, [0, 0], [3 * Math.Cos(r), 3 * Math.Sin(r)], [-2, 0], [-Math.Cos(r), -Math.Sin(r)]), 6);
        var s = 91 * Math.PI / 180;
        Assert.Equal(-89, ValueAngle(f, [0, 0], [3 * Math.Cos(s), 3 * Math.Sin(s)], [-2, 0], [Math.Cos(s), Math.Sin(s)]), 6);
        Assert.Equal(-89, ValueAngle(f, [0, 0], [3 * Math.Cos(s), 3 * Math.Sin(s)], [-2, 0], [-Math.Cos(s), -Math.Sin(s)]), 6);
    }

    [Theory]
    [InlineData(90, 90)]
    [InlineData(-90, 90)]
    [InlineData(270, 90)]
    [InlineData(0, 0)]
    [InlineData(180, 0)]
    [InlineData(89, 89)]
    [InlineData(91, -89)]
    [InlineData(-89, -89)]
    [InlineData(-91, 89)]
    [InlineData(90.0000001, 90.0000001)]
    [InlineData(-89.9999999, 90.0000001)]
    public void A_drawing_angle_reads_upright(double deg, double readable) =>
        Assert.Equal(readable, Standards.ReadableUpDeg(deg), 6);

    [Theory]
    [InlineData(90, -90)]
    [InlineData(-90, -90)]
    [InlineData(0, 0)]
    [InlineData(89, 89)]
    [InlineData(91, -89)]
    public void A_screen_angle_reads_upright(double deg, double readable) =>
        Assert.Equal(readable, Standards.ReadableDeg(deg), 9);
}
