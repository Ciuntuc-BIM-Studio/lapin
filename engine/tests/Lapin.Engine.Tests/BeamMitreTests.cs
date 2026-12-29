using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Two beams mitred at a corner (in-app report #391): each body is cut on the plane halving the corner, in 3D and in plan,
/// whatever the section (a rectangle, a steel profile, a hollow one), at a right angle or not, level or sloped.
/// </summary>
public class BeamMitreTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule());

    static string Type(Fixture f, string? profile) => profile == null
        ? (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.25, ["depth"] = 0.4 } })!["id"]!
        : (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = profile })!["id"]!;

    static string Beam(Fixture f, string type, double x1, double y1, double x2, double y2, string style = "mitre", double? topEnd = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["typeId"] = type, ["joinStyle"] = style };
        if (topEnd != null) a["topOffsetEnd"] = topEnd;
        return (string)f.Run("structure.addBeam", a)!["id"]!;
    }

    static IReadOnlyList<Vec3> Body(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Single(p => p.Key == "body").Solid.Vertices;

    static IReadOnlyList<Vec2> PlanOutline(Fixture f, string id) => f.Session.Geometry(id)!.Plan!.Single(p => p.Kind == "outline").Points;

    /// <summary>The signed distance of a plan point from the vertical plane through <paramref name="o"/> with normal <paramref name="n"/>.</summary>
    static double Side(Vec2 p, Vec2 o, Vec2 n) => Vec2.Dot(p - o, n.Normalized());

    [Theory]
    [InlineData(null, 0.25)]
    [InlineData("IPE 300", 0.15)]
    [InlineData("HEA 240", 0.24)]
    [InlineData("RHS 200×100×8", 0.1)]
    public void A_right_angle_corner_cuts_both_beams_on_the_diagonal(string? profile, double width)
    {
        var f = F();
        var t = Type(f, profile);
        var a = Beam(f, t, 0, 0, 5, 0);
        var b = Beam(f, t, 5, 0, 5, 4);
        Assert.Equal("mitre", (string?)Joins.Of(f.Model, a).Single().Attrs?["style"]);
        // The bisector of the corner at (5, 0): x + y = 5. a keeps x + y ≤ 5, b keeps x + y ≥ 5.
        var n = new Vec2(1, 1);
        var o = new Vec2(5, 0);
        foreach (var v in Body(f, a)) Assert.True(Side(v.Xy, o, n) <= 1e-6, $"{profile ?? "rectangle"}: a's {v} lies past the mitre");
        foreach (var v in Body(f, b)) Assert.True(Side(v.Xy, o, n) >= -1e-6, $"{profile ?? "rectangle"}: b's {v} lies past the mitre");
        // Both reach the outer corner (5 + w/2, −w/2) and stop at the inner one (5 − w/2, w/2).
        Assert.Equal(5 + width / 2, Body(f, a).Max(v => v.X), 6);
        Assert.Equal(-width / 2, Body(f, b).Min(v => v.Y), 6);
        // In plan, the outline is cut the same way.
        foreach (var p in PlanOutline(f, a)) Assert.True(Side(p, o, n) <= 1e-6, $"{profile ?? "rectangle"}: a's plan point {p} lies past the mitre");
        Assert.Equal(5 + width / 2, PlanOutline(f, a).Max(p => p.X), 6);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("IPE 300")]
    public void A_corner_of_sixty_degrees_is_cut_on_its_bisector(string? profile)
    {
        var f = F();
        var t = Type(f, profile);
        // a along +x to (5, 0), b on from there at 60° to the left: the turn is 60°, the corner's inside angle 120°.
        var (dx, dy) = (Math.Cos(Math.PI / 3), Math.Sin(Math.PI / 3));
        var a = Beam(f, t, 0, 0, 5, 0);
        var b = Beam(f, t, 5, 0, 5 + 4 * dx, 4 * dy);
        // The mitre plane holds the corner's bisector: its normal is the sum of the two directions, a's (1, 0) and b's (dx, dy).
        var n = new Vec2(1 + dx, dy);
        var o = new Vec2(5, 0);
        foreach (var v in Body(f, a)) Assert.True(Side(v.Xy, o, n) <= 1e-6, $"a's {v} lies past the mitre");
        foreach (var v in Body(f, b)) Assert.True(Side(v.Xy, o, n) >= -1e-6, $"b's {v} lies past the mitre");
        // a runs past x 5 on its outer (right) face: not cut square at the axis's end.
        Assert.True(Body(f, a).Max(v => v.X) > 5 + 1e-3);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("IPE 300")]
    public void A_sloped_beam_mitred_to_a_level_one_is_cut_plumb_on_the_bisector(string? profile)
    {
        var f = F();
        var t = Type(f, profile);
        var a = Beam(f, t, 0, 0, 5, 0);
        var b = Beam(f, t, 5, 0, 5, 4, topEnd: 1);
        var n = new Vec2(1, 1);
        var o = new Vec2(5, 0);
        foreach (var v in Body(f, a)) Assert.True(Side(v.Xy, o, n) <= 1e-6, $"a's {v} lies past the mitre");
        foreach (var v in Body(f, b)) Assert.True(Side(v.Xy, o, n) >= -1e-6, $"b's {v} lies past the mitre");
        Assert.True(Body(f, b).Min(v => v.Y) < -1e-3, "b reaches the outer corner");
    }

    [Fact]
    public void A_mitred_steel_beam_keeps_its_section_times_its_axis_length()
    {
        // A mitre takes a wedge inside and adds the same outside: the volume stays area × axis length, as a rectangle's does.
        var f = F();
        var t = Type(f, "IPE 300");
        var a = Beam(f, t, 0, 0, 5, 0, style: "butt");
        var square = Measure.Volume(f.Session.Geometry(a)!.Parts.Single(p => p.Key == "body").Solid);
        var g = F();
        var t2 = Type(g, "IPE 300");
        var am = Beam(g, t2, 0, 0, 5, 0);
        Beam(g, t2, 5, 0, 5, 4);
        Assert.Equal(square, Measure.Volume(g.Session.Geometry(am)!.Parts.Single(p => p.Key == "body").Solid), 6);
    }
}
