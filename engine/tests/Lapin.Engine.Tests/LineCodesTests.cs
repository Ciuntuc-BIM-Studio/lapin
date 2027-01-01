using Lapin.Civil;
using Lapin.Geometry;
using Shot = Lapin.Civil.LineCodes.Shot;

namespace Lapin.Engine.Tests;

/// <summary>Lines from survey codes (issue #293): invented jobs.</summary>
public class LineCodesTests
{
    static Shot S(string point, string code, double x, double y, double z) => new(point, code, new Vec3(x, y, z));
    static List<LineCodes.Doubt> Doubts(params Shot[] shots) => LineCodes.Doubts(LineCodes.Lines(shots), ["wall", "steps"]);

    /// <summary>Wall 1, its foot and its top 2 m above, points 10 m apart.</summary>
    static readonly Shot[] Good =
    [
        S("1", "wall1 F", 0, 0, 100), S("2", "wall1 F", 10, 0, 100), S("3", "wall1 F", 20, 0, 100),
        S("4", "wall1 T", 0, 0.2, 102), S("5", "wall1 T", 10, -0.1, 102), S("6", "wall1 T", 20, 0.2, 102),
    ];

    [Theory]
    [InlineData("wall1 T", "wall", "1", true)]
    [InlineData(" WALL 01  f ", "WALL", "1", false)]
    [InlineData("dry wall12 F", "dry wall", "12", false)]
    public void A_code_with_a_number_and_a_letter_is_a_lines(string code, string name, string number, bool top) =>
        Assert.Equal(new LineCodes.Code(name, number, top), LineCodes.Read(code));

    [Theory]
    [InlineData("wall")]
    [InlineData("wall1")]
    [InlineData("wall T")]
    [InlineData("wall1 X")]
    [InlineData("PF/01/A")]
    [InlineData("12 T")]
    [InlineData("")]
    public void Any_other_code_is_not(string code) => Assert.Null(LineCodes.Read(code));

    [Fact]
    public void The_letters_are_the_projects()
    {
        Assert.Equal(new LineCodes.Code("muro", "1", false), LineCodes.Read("muro1 P", "T", "P"));
        Assert.Null(LineCodes.Read("muro1 F", "T", "P"));
    }

    [Fact]
    public void Points_join_in_the_order_shot_whatever_is_shot_between_them_and_two_numbers_never_join()
    {
        var lines = LineCodes.Lines([S("1", "wall1 T", 0, 0, 1), S("2", "wall2 T", 0, 5, 1), S("3", "spot height", 3, 3, 0),
            S("4", "Wall1 t", 9, 0, 1), S("5", "wall1 F", 9, 0, 0), S("6", "wall01 T", 4, 0, 1), S("7", "wall", 1, 1, 1)]);
        Assert.Equal(["1,4,6", "2", "5"], lines.Select(l => string.Join(",", l.Shots.Select(s => s.Point))));
    }

    [Fact]
    public void A_wall_shot_well_raises_nothing_though_its_top_and_foot_cross_in_plan() => Assert.Empty(Doubts(Good));

    [Fact]
    public void Each_mistake_is_said_with_its_point()
    {
        // A name one slip away from a known one, a line of one point, a top without a foot.
        var d = Doubts([.. Good, S("7", "wlal1 T", 30, 0, 102)]);
        Assert.Equal([new("near", "wlal1 T", "7", "wall"), new("single", "wlal1 T", "7"), new("unpaired", "wlal1 T", "7")], d);
        // A foot and a top swapped: the foot is above the top there.
        Assert.Contains(new LineCodes.Doubt("upside", "wall1 F", "2", "wall1 T"), Doubts([Good[0], Good[1] with { At = new Vec3(10, 0, 102.5) }, .. Good[2..]]));
        // Within the survey's own precision it is not.
        Assert.Empty(Doubts([Good[0], Good[1] with { At = new Vec3(10, 0, 102.03) }, .. Good[2..]]));
        // A point of another wall typed as this one's: far away.
        Assert.Contains(new LineCodes.Doubt("long", "wall1 F", "8"), Doubts([.. Good, S("7", "wall1 F", 30, 0, 100), S("8", "wall1 F", 130, 0, 100)]));
        // Another wall across it, and a line across itself; walls that meet at a corner do not cross.
        Assert.Contains(new LineCodes.Doubt("crosses", "wall2 F", "8", "wall1 F"), Doubts([.. Good, S("7", "wall2 F", 5, -5, 100), S("8", "wall2 F", 5, 5, 100)]));
        Assert.Contains(new LineCodes.Doubt("crosses", "steps1 F", "4", "steps1 F"), Doubts(S("1", "steps1 F", 0, 0, 0), S("2", "steps1 F", 10, 0, 0), S("3", "steps1 F", 10, 5, 0), S("4", "steps1 F", 5, -5, 0)));
        Assert.DoesNotContain(Doubts([.. Good, S("7", "wall2 F", 20, 0, 100), S("8", "wall2 F", 20, 9, 100)]), x => x.Kind == "crosses");
    }

    [Fact]
    public void Lines_that_meet_clash_only_where_their_heights_do()
    {
        LineCodes.Line L(params (double X, double Y, double Z)[] p) => LineCodes.Of(p.Select(q => new Vec3(q.X, q.Y, q.Z)));
        var wall = L((0, 0, 100), (10, 0, 100));
        // A corner shot once for each, the survey's few centimetres apart; one a step higher; a line across at one height, and at another.
        Assert.False(LineCodes.Clash(wall, L((10, 0.005, 100.03), (10, 9, 100))));
        Assert.True(LineCodes.Clash(wall, L((10, 0.005, 100.3), (10, 9, 100))));
        Assert.False(LineCodes.Clash(wall, L((5, -5, 99), (5, 5, 101))));
        Assert.True(LineCodes.Clash(wall, L((5, -5, 101), (5, 5, 101))));
        // A line that comes back onto itself higher up; a loop closed within the survey's precision.
        Assert.True(LineCodes.CrossesItself(L((0, 0, 0), (10, 0, 0), (10, 5, 0), (5, 0, 5))));
        Assert.False(LineCodes.CrossesItself(L((0, 0, 0), (10, 0, 0), (10, 5, 0), (0, 0.005, 0.03))));
    }

    [Fact]
    public void A_misshapen_code_is_said_with_the_name_it_has() =>
        Assert.All(new string[][] { ["wall", "walling"], ["walling", "wall"] }, names => Assert.Equal("walling1 T", Assert.Single(LineCodes.Misshapen([("1", "walling1T")], names)).Other));
}
