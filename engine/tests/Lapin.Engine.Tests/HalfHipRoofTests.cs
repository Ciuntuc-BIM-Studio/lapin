using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The half-hip roof (Krüppelwalm, IFC's HIPPED_GABLE_ROOF): a gable whose top is hipped. On a 10.67 × 7.50 house with
/// 45° eaves the ridge stands 3.75 m over the plate; a 45° half-hip 2 m high has its foot at 1.75 m over the gable's wall
/// line and meets the ridge 2 m in, its eave out by the rake.
/// </summary>
public class HalfHipRoofTests
{
    static readonly Vec2[] House = [new(0, 0), new(10.67, 0), new(10.67, 7.5), new(0, 7.5)];

    static List<EdgeRule> Rules(HalfHip? hip, double rake = 0.3) =>
    [
        new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, rake, Hip: hip),
        new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, rake, Hip: hip),
    ];

    [Fact]
    public void The_half_hips_rise_from_their_foot_to_the_ridge_and_the_ridge_shortens_by_them()
    {
        var s = RoofSolver.Solve(House, Rules(new HalfHip(45, 2.0)));
        Assert.Equal(4, s.Planes.Count);
        Assert.Equal(3.75, s.Height, 6);
        var ridge = Assert.Single(s.Lines, l => l.Kind == LineKind.Ridge);
        Assert.Equal(10.67 - 4, ridge.Length, 6);
        Assert.Equal(2, Math.Min(ridge.A.X, ridge.B.X), 6);
        Assert.Equal(4, s.Lines.Count(l => l.Kind == LineKind.Hip));
        // Over the hip, 1 m in from the west wall: 1.75 + 1; over the south slope, 1 m in from its eave line: 1.
        Assert.Equal(2.75, s.HeightAt(new Vec2(1, 3.75))!.Value, 6);
        Assert.Equal(1, s.HeightAt(new Vec2(5, 1))!.Value, 6);
        // The hip's eave: level, at the rake (0.3 out), 0.3 below the foot.
        var westEave = Assert.Single(s.Lines, l => l.Kind == LineKind.Eave && Math.Abs(l.A.X + 0.3) < 1e-6 && Math.Abs(l.B.X + 0.3) < 1e-6);
        Assert.Equal(1.45, westEave.A.Z, 6);
        Assert.Equal(1.45, westEave.B.Z, 6);
    }

    [Fact]
    public void The_side_slopes_stop_at_the_rake_and_meet_the_hip_there()
    {
        var s = RoofSolver.Solve(House, Rules(new HalfHip(45, 2.0)));
        var south = Assert.Single(s.Planes, p => p.Edge == 0);
        Assert.Equal(-0.3, south.Points.Min(q => q.X), 6);
        Assert.Equal(10.67 + 0.3, south.Points.Max(q => q.X), 6);
        // The hip line's low end: on the rake line, at the hip's eave height, where the south slope is that high.
        var hip = s.Lines.Where(l => l.Kind == LineKind.Hip).MinBy(l => l.A.X + l.A.Y)!;
        Assert.Equal(-0.3, hip.A.X, 6);
        Assert.Equal(1.45, hip.A.Y, 6);
        Assert.Equal(1.45, hip.A.Z, 6);
        Assert.Equal(new Vec3(2, 3.75, 3.75).X, hip.B.X, 6);
        Assert.Equal(3.75, hip.B.Z, 6);
    }

    [Fact]
    public void The_gable_wall_stops_level_at_the_foot()
    {
        var s = RoofSolver.Solve(House, Rules(new HalfHip(45, 2.0)));
        Assert.Equal(2, s.Gables.Count);
        foreach (var (_, pts) in s.Gables)
        {
            Assert.Equal(1.75, pts.Max(q => q.Z), 6);
            // A trapezoid: 7.5 at the plate, 4 at the foot.
            var top = pts.Where(q => Math.Abs(q.Z - 1.75) < 1e-6).Select(q => q.Y).ToList();
            Assert.Equal(4, top.Max() - top.Min(), 6);
        }
    }

    [Fact]
    public void A_hip_that_reaches_the_plate_is_a_full_hip_and_none_at_all_is_a_plain_gable()
    {
        var full = RoofSolver.Solve(House, Rules(new HalfHip(45, 10)));
        var hipped = RoofSolver.Solve(House, [.. Rules(null).Select(r => r with { Kind = EdgeKind.Eave, Overhang = 0.3 })]);
        Assert.Empty(full.Gables);
        Assert.Equal(hipped.Lines.Single(l => l.Kind == LineKind.Ridge).Length, full.Lines.Single(l => l.Kind == LineKind.Ridge).Length, 6);

        var none = RoofSolver.Solve(House, Rules(new HalfHip(45, 0)));
        var gable = RoofSolver.Solve(House, Rules(null));
        Assert.Equal(gable.Planes.Count, none.Planes.Count);
        Assert.Equal(10.67 + 0.6, none.Lines.Single(l => l.Kind == LineKind.Ridge).Length, 6);
    }

    [Fact]
    public void Without_a_height_the_hip_takes_a_third_of_the_gable()
    {
        var s = RoofSolver.Solve(House, Rules(new HalfHip(45)));
        Assert.Equal(3.75 * 2 / 3, s.Gables.Max(g => g.Points.Max(q => q.Z)), 6);
    }

    [Fact]
    public void A_steeper_hip_meets_the_ridge_sooner()
    {
        var s = RoofSolver.Solve(House, Rules(new HalfHip(60, 2.0)));
        var ridge = Assert.Single(s.Lines, l => l.Kind == LineKind.Ridge);
        var run = 2.0 / Math.Tan(60 * Math.PI / 180);
        Assert.Equal(run, Math.Min(ridge.A.X, ridge.B.X), 6);
    }

    [Fact]
    public void A_half_hip_roof_builds_and_its_gable_walls_rise_to_the_foot()
    {
        var f = new Fixture(new ArchitectureModule());
        (double, double, double, double)[] rect = [(0, 0, 10.67, 0), (10.67, 0, 10.67, 7.5), (10.67, 7.5, 0, 7.5), (0, 7.5, 0, 0)];
        var walls = rect.Select(w => f.Wall(w.Item1, w.Item2, w.Item3, w.Item4)).ToList();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10.67, 0), new JsonArray(10.67, 7.5), new JsonArray(0, 7.5)),
        })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["attrs"] = new JsonObject { ["shape"] = "halfhip", ["ridgeDirection"] = "x", ["pitch"] = 45, ["hipPitch"] = 45, ["hipHeight"] = 2.0 },
        });
        var g = f.Session.Geometry(roof)!;
        Assert.Null(g.Diagnostics);
        Assert.NotEmpty(g.Parts);
        var r = Roof.Resolve(f.Session.Model.Get(roof)!, f.Session.Model)!;
        Assert.All(r.Rules.Where(x => x.Kind == EdgeKind.Gable), x => Assert.Equal(new HalfHip(45, 2.0), x.Hip));
        var (shape, problem) = Roof.Solve(r);
        Assert.Null(problem);
        Assert.Equal(4, shape!.Planes.Count);
        // Gutters on the two eaves only: none on the hips' short eaves, whose downpipes ran down the gables through their windows.
        var gutters = RoofParts.Gutters(r, shape);
        Assert.Equal(2, gutters.Count);
        Assert.All(gutters, x => Assert.True(Math.Abs(x.B.Y - x.A.Y) < 1e-6, "a gutter along an eave (x)"));
        // No downpipe in front of a gable wall: the eaves' own stand by the corners, past the gable walls' ends.
        Assert.DoesNotContain(g.Parts, p => p.Key?.StartsWith("downpipe") == true && Measure.Bounds(p.Solid)!.Value is var (lo, hi)
            && (hi.X < 1 || lo.X > 9.67) && lo.Y > 0.3 && hi.Y < 7.2);

        // The gable walls (x = 10.67 and x = 0) rise to the foot of the hip under the middle, not to the ridge.
        double Top(string id) => f.Session.Geometry(id)!.Parts.Max(p => Measure.Bounds(p.Solid)!.Value.Max.Z);
        var foot = r.BaseZ + 1.75;
        Assert.InRange(Top(walls[1]), foot - 0.3, foot + 0.05);
        Assert.InRange(Top(walls[3]), foot - 0.3, foot + 0.05);
    }

    [Fact]
    public void An_edge_can_be_half_hipped_alone()
    {
        var f = new Fixture(new ArchitectureModule());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10.67, 0), new JsonArray(10.67, 7.5), new JsonArray(0, 7.5)),
        })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["attrs"] = new JsonObject { ["shape"] = "gable", ["ridgeDirection"] = "x", ["pitch"] = 45 },
            ["edges"] = new JsonArray(null, new JsonObject { ["kind"] = "halfhip", ["hipHeight"] = 1.5 }, null, null),
        });
        var r = Roof.Resolve(f.Session.Model.Get(roof)!, f.Session.Model)!;
        var (shape, problem) = Roof.Solve(r);
        Assert.Null(problem);
        Assert.Equal(3, shape!.Planes.Count);
        Assert.Equal(2, shape.Gables.Count);
        Assert.Equal(2, shape.Lines.Count(l => l.Kind == LineKind.Hip));
    }

    [Fact]
    public void A_gable_kept_at_the_other_end_stays_under_a_flat_hip()
    {
        // Only the east end half-hipped, its hip 5° from 1.75 m: at the west wall that plane is 1.75 + 10.67 · tan 5° high,
        // under the plain ridge (3.75), so the west gable wall stops there.
        List<EdgeRule> rules = [new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3, Hip: new HalfHip(5, 2.0)), new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3)];
        var s = RoofSolver.Solve(House, rules);
        var west = Assert.Single(s.Gables, g => g.Points.All(q => Math.Abs(q.X) < 1e-6));
        var top = 1.75 + 10.67 * Math.Tan(5 * Math.PI / 180);
        Assert.Equal(top, west.Points.Max(q => q.Z), 6);
        // Every corner of it under the roof there (looked up 1 cm inside the wall, where a slope may stand up to 1 cm lower).
        Assert.All(west.Points, q => Assert.True(q.Z <= s.HeightAt(new Vec2(0.01, Math.Clamp(q.Y, 0.01, 7.49)))!.Value + 0.011));
    }

    [Fact]
    public void A_full_hip_is_built_as_an_eave_with_its_wall_plate_and_gutter()
    {
        var full = RoofSolver.Solve(House, Rules(new HalfHip(45, 10)));
        Assert.All(full.Rules, r => Assert.Equal(EdgeKind.Eave, r.Kind));
        Assert.All(full.Rules, r => Assert.Null(r.Hip));
        // A raised half-hip stays a gable with its hip.
        var raised = RoofSolver.Solve(House, Rules(new HalfHip(45, 2.0)));
        Assert.Equal(EdgeKind.Gable, raised.Rules[1].Kind);
        Assert.NotNull(raised.Rules[1].Hip);

        var f = new Fixture(new ArchitectureModule());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10.67, 0), new JsonArray(10.67, 7.5), new JsonArray(0, 7.5)),
        })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["attrs"] = new JsonObject { ["shape"] = "halfhip", ["ridgeDirection"] = "x", ["pitch"] = 45, ["hipPitch"] = 45, ["hipHeight"] = 10.0 },
        });
        var r = Roof.Resolve(f.Session.Model.Get(roof)!, f.Session.Model)!;
        var (shape, problem) = Roof.Solve(r);
        Assert.Null(problem);
        // Gutters all round, each on its outline edge; a wall plate under each of the four eaves.
        var gutters = RoofParts.Gutters(r, shape!);
        Assert.Equal(4, gutters.Count);
        Assert.All(gutters, x => Assert.True(x.Edge >= 0));
        Assert.Equal(4, RoofParts.Framing(r, shape!).Count(x => x.Role == "plate"));
    }

    [Fact]
    public void A_barrel_roof_refuses_a_half_hipped_end()
    {
        var f = new Fixture(new ArchitectureModule());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10.67, 0), new JsonArray(10.67, 7.5), new JsonArray(0, 7.5)),
        })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "barrel", ["ridgeDirection"] = "x" } });
        var e = Assert.ThrowsAny<Exception>(() => f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["edges"] = new JsonArray(null, new JsonObject { ["kind"] = "halfhip" }, null, null),
        }));
        Assert.Contains("half-hip", e.Message);
    }

    /// <summary>The gable wall's top at an end: the highest corner of the gable on the wall line x.</summary>
    static double GableTop(RoofShape s, double x) => s.Gables.Single(g => g.Points.All(q => Math.Abs(q.X - x) < 1e-6)).Points.Max(q => q.Z);

    [Fact]
    public void A_raised_half_hip_stays_under_a_flatter_hip_at_the_other_end()
    {
        // East: a 1° hip from 1.75 m, at the west wall 1.75 + 10.67 · tan 1° high; west: its foot at 2.5 m, above that.
        List<EdgeRule> rules = [new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3, Hip: new HalfHip(1, 2)), new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3, Hip: new HalfHip(45, 1.25))];
        var s = RoofSolver.Solve(House, rules);
        Assert.Equal(1.75 + 10.67 * Math.Tan(Math.PI / 180), GableTop(s, 0), 6);
    }

    [Fact]
    public void A_gable_without_a_rake_is_cut_under_the_hip_at_the_other_end_either_way_round()
    {
        // The slopes end on the gable's wall line (no rake): the planes over it are found on their edges too.
        var top = 1.75 + 10.67 * Math.Tan(5 * Math.PI / 180);
        List<EdgeRule> west = [new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0), new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3, Hip: new HalfHip(5, 2))];
        Assert.Equal(top, GableTop(RoofSolver.Solve(House, west), 10.67), 6);
        List<EdgeRule> east = [new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0.3, Hip: new HalfHip(5, 2)), new(EdgeKind.Eave, 45, 0.5), new(EdgeKind.Gable, 45, 0)];
        Assert.Equal(top, GableTop(RoofSolver.Solve(House, east), 0), 6);
    }

    [Fact]
    public void A_mansard_refuses_a_half_hipped_end()
    {
        Assert.Throws<ArgumentException>(() => RoofSolver.Solve(House, Rules(new HalfHip(45, 1.25)), new Mansard(30, 1.5)));
        var f = new Fixture(new ArchitectureModule());
        var roof = (string)f.Run("architecture.addRoof", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(10.67, 0), new JsonArray(10.67, 7.5), new JsonArray(0, 7.5)),
        })!["id"]!;
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "mansard" } });
        var e = Assert.ThrowsAny<Exception>(() => f.Run("architecture.updateRoof", new JsonObject
        {
            ["id"] = roof,
            ["edges"] = new JsonArray(null, new JsonObject { ["kind"] = "halfhip" }, null, null),
        }));
        Assert.Contains("half-hip", e.Message);
    }

    [Fact]
    public void A_roof_type_leaves_a_roofs_hips_alone()
    {
        // The hips are the roof's shape, as its pitch is: a type's build-up neither carries nor replaces them.
        Assert.DoesNotContain(Roof.HipPitchKey, RoofTypes.Fields);
        Assert.DoesNotContain(Roof.HipHeightKey, RoofTypes.Fields);
        Assert.Contains(Roof.HipPitchKey, ProjectRoofStyles.Fields);
    }
}
