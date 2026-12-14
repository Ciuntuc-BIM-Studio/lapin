using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Free bars hosted in a script's element (decision 3403, the bridge script's mail of 13.12.2026, point 2a): a girder or pier made
/// by element.createBody and changed by element.setBody hosts bars as a native beam does: its box in the frame its placement turns
/// it to, the bars carried when it moves, turns or deepens, the cover checked against its faces.
/// </summary>
public class FreeBarScriptHostTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    static JsonObject Describe(Fixture f, string id) => (JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = id })!;

    static readonly double Turn = Math.PI / 6;
    static readonly Vec3 At = new(100, 50, 0);

    /// <summary>A local point of the girder set at <see cref="At"/> turned by <paramref name="turn"/>.</summary>
    static Vec3 World(Vec3 l, double turn, Vec3 at) => new(at.X + l.X * Math.Cos(turn) - l.Y * Math.Sin(turn), at.Y + l.X * Math.Sin(turn) + l.Y * Math.Cos(turn), at.Z + l.Z);

    static JsonObject Placement(double turn, Vec3 at) => new() { ["at"] = new JsonArray(at.X, at.Y, at.Z), ["angle"] = turn * 180 / Math.PI };

    static JsonArray Points(params Vec3[] p) => new([.. p.Select(x => (JsonNode)FreeBars.J(x))]);

    /// <summary>A 10 × 1 × 2 m girder (an IfcBeam of a script) at (100, 50) turned 30°; a bottom bar and a top bar, Ø16, 60 mm in and 0.5 m from its ends.</summary>
    static (Fixture F, string Girder, string Bottom, string Top) Girder()
    {
        var f = F();
        var girder = (string)f.Run("element.createBody", new JsonObject
        {
            ["ifcClass"] = "IfcBeam", ["storey"] = f.Storey, ["body"] = ExternalBodyTests.Box(10, 1, 2), ["placement"] = Placement(Turn, At), ["owner"] = "script:bridge",
        })!["id"]!;
        string Bar(double z) => (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = Points(World(new(0.5, 0.5, z), Turn, At), World(new(9.5, 0.5, z), Turn, At)), ["diameter"] = 0.016, ["host"] = girder, ["cover"] = 0.04,
        })!["id"]!;
        return (f, girder, Bar(0.06), Bar(1.94));
    }

    // Points are kept to the micrometre (FreeBars.J): each carry may round once more.
    static void Near(Vec3 expected, Vec3 actual, double tol = 3e-6) => Assert.True((expected - actual).Length < tol, $"{expected} ≠ {actual}");

    [Fact]
    public void A_scripts_girder_hosts_bars_in_the_frame_its_placement_turns_it_to()
    {
        var (f, girder, bottom, _) = Girder();
        var box = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(girder)!)!;
        Assert.Equal(Turn, box.Angle, 9);
        Near(new Vec3(10, 1, 2), box.Max - box.Min, 1e-9);
        var corner = box.Local(At);
        Near(corner, box.Min, 1e-9);
        // Kept with the bar, and no issue: 52 mm of cover at the bottom, 0.5 m at the ends.
        Assert.NotNull(f.Model.Get(bottom)!.Attrs[FreeBarHosts.FrameKey]);
        Assert.Empty(Describe(f, bottom)["issues"]!.AsArray());
        // Found by itself: a bar whose first point lies in the girder.
        var auto = (string)f.Run("rebar.addBar", new JsonObject { ["points"] = Points(World(new(2, 0.5, 1), Turn, At), World(new(3, 0.5, 1), Turn, At)), ["host"] = "auto" })!["id"]!;
        Assert.Equal(girder, f.Model.Get(auto)!.Str("host"));
    }

    [Fact]
    public void Its_bars_follow_it_moved_turned_and_deepened_by_the_script()
    {
        var (f, girder, bottom, top) = Girder();
        Vec3 P(string bar, int i) => FreeBars.SpecOf(f.Model.Get(bar)!).Points[i];
        // Moved 1 m along x and 2 m along y: both bars with it, one undo step.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(girder), ["op"] = "move", ["by"] = new JsonArray(1, 2) });
        Near(World(new(0.5, 0.5, 0.06), Turn, At) + new Vec3(1, 2, 0), P(bottom, 0));
        Near(World(new(9.5, 0.5, 1.94), Turn, At) + new Vec3(1, 2, 0), P(top, 1));
        f.Session.Undo();
        Near(World(new(0.5, 0.5, 0.06), Turn, At), P(bottom, 0));
        // The script sets it again turned 45° about another point, 3 m deep (its top 1 m higher): the bottom bar keeps its 60 mm
        // from the bottom, the top bar its 60 mm from the top, both their 0.5 m from the ends.
        var turn = Math.PI / 4;
        var at = new Vec3(120, 40, 0.5);
        f.Run("element.setBody", new JsonObject { ["id"] = girder, ["body"] = ExternalBodyTests.Box(10, 1, 3), ["placement"] = Placement(turn, at) });
        Near(World(new(0.5, 0.5, 0.06), turn, at), P(bottom, 0));
        Near(World(new(9.5, 0.5, 0.06), turn, at), P(bottom, 1));
        Near(World(new(0.5, 0.5, 2.94), turn, at), P(top, 0));
        Near(World(new(9.5, 0.5, 2.94), turn, at), P(top, 1));
        Assert.Empty(Describe(f, bottom)["issues"]!.AsArray());
        // One undo takes the body and the bars back.
        f.Session.Undo();
        Near(World(new(9.5, 0.5, 1.94), Turn, At), P(top, 1));
    }

    [Fact]
    public void The_cover_is_checked_against_its_faces()
    {
        var (f, _, bottom, _) = Girder();
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bottom, ["cover"] = 0.06 });
        var issues = Describe(f, bottom)["issues"]!.AsArray();
        Assert.Equal(["cover", "cover"], issues.Select(x => (string)x!["code"]!));
        Assert.Equal("At point 1 the bar has 52 mm of cover, under the 60 mm asked.", (string)issues[0]!["message"]!);
        // Out of it: listed as outside.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bottom, ["points"] = Points(World(new(0.5, 0.5, 0.06), Turn, At), World(new(10.5, 0.5, 0.06), Turn, At)), ["cover"] = 0.04 });
        Assert.Equal(["outside"], Describe(f, bottom)["issues"]!.AsArray().Select(x => (string)x!["code"]!));
    }

    /// <summary>A round pier of radius 1 m, 64 sides, 4 m high, centred at (cx, cy).</summary>
    static JsonObject Pier(double cx, double cy)
    {
        const int n = 64;
        var p = new List<double>();
        var t = new List<int>();
        for (var k = 0; k < n; k++)
        {
            var a = 2 * Math.PI * k / n;
            p.AddRange([cx + Math.Cos(a), cy + Math.Sin(a), 0, cx + Math.Cos(a), cy + Math.Sin(a), 4]);
        }
        p.AddRange([cx, cy, 0, cx, cy, 4]);
        int bc = 2 * n, tc = 2 * n + 1;
        for (var k = 0; k < n; k++)
        {
            int b0 = 2 * k, t0 = 2 * k + 1, b1 = 2 * ((k + 1) % n), t1 = b1 + 1;
            t.AddRange([b0, b1, t1, b0, t1, t0, bc, b1, b0, tc, t0, t1]);
        }
        return new JsonObject { ["positions"] = new JsonArray([.. p.Select(v => (JsonNode)v)]), ["indices"] = new JsonArray([.. t.Select(v => (JsonNode)v)]) };
    }

    [Fact]
    public void A_round_piers_bar_is_measured_to_its_curved_face_not_to_its_box()
    {
        var f = F();
        var pier = (string)f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcColumn", ["storey"] = f.Storey, ["body"] = Pier(5, 5) })!["id"]!;
        // Its box has no direction of its own (a round plan): along x.
        Assert.Equal(0, HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(pier)!)!.Angle);
        // A vertical bar 0.9 m from its axis at 45°: 100 mm of concrete to the box's sides, 99.9 mm to the faces beside it.
        var (x, y) = (5 + 0.9 * Math.Cos(Math.PI / 4), 5 + 0.9 * Math.Sin(Math.PI / 4));
        var bar = (string)f.Run("rebar.addBar", new JsonObject { ["points"] = Points(new(x, y, 0.5), new(x, y, 3.5)), ["diameter"] = 0.016, ["host"] = pier, ["cover"] = 0.1 })!["id"]!;
        // To the faces: the apothem cos(π/64) less 0.9 cos(π/64) (the point lies on a vertex's ray), less the radius.
        var expected = (Math.Cos(Math.PI / 64) - 0.9 * Math.Cos(Math.PI / 64)) - 0.008;
        Assert.Equal(0.091880, expected, 6);
        var issues = Describe(f, bar)["issues"]!.AsArray();
        Assert.Equal("At point 1 the bar has 91.9 mm of cover, under the 100 mm asked.", (string)issues[0]!["message"]!);
        var mesh = HostMesh.Of(f.Model, f.Model.Get(pier)!)!;
        Assert.Equal(256, mesh.Count);
        // Its corners as kept, to 0.1 mm.
        Assert.Equal(expected + 0.008, mesh.Distance(new Vec3(x, y, 2)), 4);
        Assert.True(mesh.Inside(new Vec3(x, y, 2)));
        Assert.False(mesh.Inside(new Vec3(5.75, 5.75, 2)));
    }
}
