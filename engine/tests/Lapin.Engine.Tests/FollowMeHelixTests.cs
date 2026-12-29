using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Follow Me along a path in space made of short chords (the Sagrada Família example's finding 2): a helicoid stair, a spiral
/// ramp and a helical rail sweep closed, of their volume by Pappus (the section's area times the length its centroid runs
/// round the axis), while a section reaching past the centre the path turns about is still refused, and the mitre rule's
/// refusal of a notch too tight is unchanged (<see cref="FollowMeReentrantTests"/>).
/// </summary>
public class FollowMeHelixTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    /// <summary>A helix about the z axis from (r, 0, 0): <paramref name="perTurn"/> points a turn, rising <paramref name="pitch"/> a turn.</summary>
    static List<Vec3> Helix(double r, int perTurn, double pitch, double turns) =>
        [.. Enumerable.Range(0, (int)Math.Round(perTurn * turns) + 1).Select(k => { var a = 2 * Math.PI * k / perTurn; return new Vec3(r * Math.Cos(a), r * Math.Sin(a), pitch * k / perTurn); })];

    /// <summary>An upright section in the plane y = 0, from radius x0 to x1 and z0 to z1.</summary>
    static List<Vec3> Upright(double x0, double x1, double z0, double z1) => [new(x0, 0, z0), new(x1, 0, z0), new(x1, 0, z1), new(x0, 0, z1)];

    /// <summary>Pappus for a section in a plane through the axis carried round it: its area times the way its centroid goes round (2π r̄ a turn).</summary>
    static double Pappus(double x0, double x1, double z0, double z1, double turns) => (x1 - x0) * (z1 - z0) * 2 * Math.PI * (x0 + x1) / 2 * turns;

    static void Closed(Solids.SweepResult r, double want)
    {
        Assert.Null(r.Problem);
        Assert.Equal(0, Measure.OpenEdges(r.Solid!));
        Assert.InRange(Measure.SignedVolume(r.Solid!), want * 0.995, want * 1.005);
    }

    [Fact]
    public void The_findings_helicoid_stair_sweeps_closed_round_its_core()
    {
        // FINDINGS.md: a band 1.1 m wide and 0.2 m deep, its inner edge at r = 0.35 m, along a helix of radius 0.9 m, 48 points a
        // turn, rising 3.2 m a turn, six turns. Refused before (the first side, by 0.026 m); upright it is a helicoid.
        var path = Helix(0.9, 48, 3.2, 6);
        var up = Solids.FollowMe(Upright(0.35, 1.45, 0, 0.2), [], path, new Solids.SweepShape { Upright = true }, Vec3.UnitZ);
        Closed(up, Pappus(0.35, 1.45, 0, 0.2, 6));
        // Upright, a helicoid: every point stays at its radius (a warped quad's middle on its chord, 7.5° a piece).
        Assert.All(up.Solid!.Vertices, v => Assert.InRange(Math.Sqrt(v.X * v.X + v.Y * v.Y), 0.35 * Math.Cos(Math.PI / 48) - 1e-4, 1.45 + 1e-6));
        // Not kept upright the section rolls about the path (rotation-minimising), and still sweeps closed.
        Closed(Solids.FollowMe(Upright(0.35, 1.45, 0, 0.2), [], path), Pappus(0.35, 1.45, 0, 0.2, 6));
        // Finer points no longer make it worse.
        Closed(Solids.FollowMe(Upright(0.35, 1.45, 0, 0.2), [], Helix(0.9, 192, 3.2, 2), new Solids.SweepShape { Upright = true }, Vec3.UnitZ), Pappus(0.35, 1.45, 0, 0.2, 2));
    }

    [Fact]
    public void A_section_across_the_helix_axis_is_refused_saying_it_goes_past_the_centre()
    {
        // FINDINGS.md's numbers taken as written: the section from x = −0.55 to 0.55 stands where it is drawn, across the helix's
        // axis, so its far half would go round backwards (as a revolve's outline across its axis).
        var r = Solids.FollowMe(Upright(-0.55, 0.55, 0, 0.2), [], Helix(0.9, 48, 3.2, 6), new Solids.SweepShape { Upright = true }, Vec3.UnitZ);
        Assert.Null(r.Solid);
        Assert.StartsWith(Solids.FoldPrefix, r.Problem);
        Assert.Contains("past the centre", r.Problem);
    }

    [Fact]
    public void A_spiral_ramp_and_a_helical_rail_sweep_closed()
    {
        // A ramp 1.5 m wide round a 2 m well, 0.25 m thick, rising 3 m in three quarters of a turn, its path by the one rule for curves.
        var ramp = Helix(2.75, Chords.Circle(2.75), 4, 0.75);
        Closed(Solids.FollowMe(Upright(2, 3.5, -0.25, 0), [], ramp, new Solids.SweepShape { Upright = true }, Vec3.UnitZ), Pappus(2, 3.5, -0.25, 0, 0.75));
        // A rail 50 mm square on a helix of radius 1 m, rising 3.2 m a turn, two turns: its section square to the path at its start.
        var rail = Helix(1, 48, 3.2, 2);
        var d = (rail[1] - rail[0]).Normalized();
        var side = Vec3.Cross(d, new Vec3(1, 0, 0)).Normalized();
        List<Vec3> square = [rail[0] + new Vec3(-0.025, 0, 0) - side * 0.025, rail[0] + new Vec3(0.025, 0, 0) - side * 0.025, rail[0] + new Vec3(0.025, 0, 0) + side * 0.025, rail[0] + new Vec3(-0.025, 0, 0) + side * 0.025];
        var length = 2 * Math.Sqrt(Math.Pow(2 * Math.PI, 2) + 3.2 * 3.2);
        foreach (var upright in new[] { true, false })
        {
            var r = Solids.FollowMe(square, [], rail, new Solids.SweepShape { Upright = upright }, Vec3.UnitZ);
            Closed(r, 0.05 * 0.05 * length);
            Assert.All(r.Solid!.Vertices, v => Assert.InRange(Math.Sqrt(v.X * v.X + v.Y * v.Y), 0.95, 1.05));
        }
    }

    [Fact]
    public void A_part_sweeps_the_helicoid_upright_one_undo_step_its_ids_kept()
    {
        var f = F();
        var helix = Helix(0.9, 48, 3.2, 6);
        var path = new JsonArray([.. helix.Select(p => (JsonNode)J(p.X, p.Y, p.Z))]);
        var body = new JsonObject
        {
            ["name"] = "Helicoid", ["op"] = "sweep", ["plane"] = "xz",
            ["points"] = J(J(0.35, 0), J(1.45, 0), J(1.45, 0.2), J(0.35, 0.2)),
            ["path"] = new JsonObject { ["points"] = path }, ["upright"] = true,
        };
        var count = f.Model.Entities.Count();
        var part = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Helicoid stair", ["def"] = new JsonObject { ["bodies"] = J(body) } })!["id"]!;
        var placed = (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(0, 0) })!["id"]!;
        var parts = f.Session.Geometry(placed)!.Parts;
        Assert.Single(parts);
        Closed(new(parts[0].Solid, null), Pappus(0.35, 1.45, 0, 0.2, 6));
        // One undo step takes the placing away; redone, the same element (its GlobalId) with the same body.
        f.Session.Undo();
        Assert.Null(f.Model.Get(placed));
        f.Session.Redo();
        Assert.NotNull(f.Model.Get(placed));
        Assert.Equal(parts[0].Solid.Vertices.Length, f.Session.Geometry(placed)!.Parts.Single().Solid.Vertices.Length);
        // The next undo takes the part type away too.
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(count, f.Model.Entities.Count());
    }
}
