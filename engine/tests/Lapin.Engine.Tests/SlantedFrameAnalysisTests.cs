using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// The analysis of slanted members (docs/plan-slanted-members.md S5, decisions 3781, 4163–4165, forum topic 544): euch's portal frame,
/// two columns leaning 10° inwards on pad footings and a beam sloping from the left column's top (3 m) to the right one's (4 m). The
/// analytical model puts each on its own axis in space and joins the beam's ends to the columns' tops where the axes cross; the
/// frame made statically determinate (the left foot hinged, the right column a strut hinged at its foot and under the beam's
/// hinged end) carries a point load as a hand calculation says: the strut's thrust along its axis, its horizontal part the vertical
/// share times tan 10°. The fixed frame is dumped for the PyNite cross-check (SavDumpTests' <c>portal-leaning</c>).
/// </summary>
public class SlantedFrameAnalysisTests
{
    static readonly double Tan10 = Math.Tan(10 * Math.PI / 180), Cos10 = Math.Cos(10 * Math.PI / 180);

    internal sealed record Portal(Fixture F, string Left, string Right, string Beam);

    /// <summary>The portal: columns 40 × 40 at x = 0 (3 m, leaning towards +x) and x = 6 (4 m, leaning towards −x), each on a pad; a beam 30 × 50 between their tops.</summary>
    internal static Portal Build()
    {
        var f = LoadCaseTests.F();
        string Type(string kind, string name, double w, double d) => (string)f.Run(kind == "column" ? "structure.createColumnType" : "structure.createBeamType", new JsonObject
        {
            ["name"] = name, ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = w, ["depth"] = d }, ["material"] = AnalysisRunTests.Concrete,
        })!["id"]!;
        var col = Type("column", "C40x40", 0.4, 0.4);
        string Column(double x, double toward, double height)
        {
            f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0 });
            return (string)f.Run("structure.addColumn", new JsonObject
            {
                ["storeyId"] = f.Storey, ["x"] = x, ["y"] = 0, ["typeId"] = col, ["lean"] = 10, ["leanToward"] = toward, ["height"] = height,
            })!["id"]!;
        }
        var left = Column(0, 0, 3);
        var right = Column(6, 180, 4);
        // The beam drawn from the left top's plan point to the right one's, its top at 3 m rising to 4 m (the storey is 3 m high).
        var beam = (string)f.Run("structure.addBeam", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = 3 * Tan10, ["y1"] = 0, ["x2"] = 6 - 4 * Tan10, ["y2"] = 0, ["topOffset"] = 0, ["topOffsetEnd"] = 1, ["typeId"] = Type("beam", "B30x50", 0.3, 0.5),
        })!["id"]!;
        f.Run("analysis.defaultCases", []);
        return new Portal(f, left, right, beam);
    }

    [Fact]
    public void The_portals_columns_and_sloped_beam_meet_where_their_axes_cross_and_stand_on_their_footings()
    {
        var p = Build();
        var am = AnalyticalModel.Build(p.F.Model, p.F.Session.Reader.Services, new AnalyticalOptions());
        Assert.Equal(3, am.Frames.Count);
        var (l, r, b) = (am.Frames.Single(x => x.Source.SourceId == p.Left), am.Frames.Single(x => x.Source.SourceId == p.Right), am.Frames.Single(x => x.Source.SourceId == p.Beam));
        // Four nodes: two feet, two knees each shared by a column's top and an end of the beam.
        Assert.Equal(4, new[] { l.I, l.J, r.I, r.J, b.I, b.J }.Distinct().Count());
        Assert.Contains(b.I, new[] { l.I, l.J });
        Assert.Contains(b.J, new[] { r.I, r.J });
        // Each knee on both axes: the column's tilted one and the beam's centre line (half its vertical depth under its top).
        var knee = new[] { l.I, l.J }.MaxBy(n => n.At.Z)!.At;
        Assert.Equal(knee.Z * Tan10, knee.X, 6);
        var slope = 1 / (6 - 7 * Tan10);
        var vd = 0.5 * Math.Sqrt(1 + slope * slope);
        Assert.Equal(3 - vd / 2 + slope * (knee.X - 3 * Tan10), knee.Z, 6);
        var far = new[] { r.I, r.J }.MaxBy(n => n.At.Z)!.At;
        Assert.Equal(6 - far.Z * Tan10, far.X, 6);
        // Both feet held by their pads.
        Assert.All(new[] { l, r }, c => Assert.NotNull(new[] { c.I, c.J }.MinBy(n => n.At.Z)!.Restraints));
        var run = AnalysisRunTests.Run(p.F);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString());
        Assert.All(run["cases"]!.AsArray(), c => Assert.True((bool)(c!["balanced"] ?? true)));
    }

    [Fact]
    public void Hinged_so_it_is_determinate_the_frame_carries_a_point_load_as_the_hand_calculation_says()
    {
        // The left foot hinged in the frame's plane (the column's local 2 is y: its in-plane turning is index 4), the right column
        // hinged at its foot and under the beam's end hinged in the plane (the beam's local 3 is y: index 5): the right column is a
        // strut, its force along its axis. 20 kN down at x = 3 (case G2, no self weight): moments about the left foot give the
        // strut's vertical part P·3 / 6 = 10 kN, its horizontal part 10·tan 10° inwards, the left foot the rest.
        var p = Build();
        var f = p.F;
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(p.Left, p.Right), ["i"] = new JsonArray(false, false, false, false, true, false) });
        f.Run("analysis.setReleases", new JsonObject { ["ids"] = new JsonArray(p.Beam), ["j"] = new JsonArray(false, false, false, false, false, true) });
        var z = 3 + 1.0 * (3 - 3 * Tan10) / (6 - 7 * Tan10);
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(3, 0), ["z"] = z, ["value"] = 20, ["direction"] = "down", ["caseId"] = LoadCaseTests.IdOf(f, "G2") });
        var run = AnalysisRunTests.Run(f);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString());
        var res = f.Session.Query("analysis.results", new JsonObject { ["case"] = "G2" })!.AsObject();
        var reactions = res["reactions"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(20, reactions.Sum(x => (double)x["f"]![2]!), 6);
        Assert.Equal(0, reactions.Sum(x => (double)x["f"]![0]!), 6);
        JsonArray At(double x) => reactions.Single(r => Math.Abs((double)r["at"]![0]! - x) < 0.05)["f"]!.AsArray();
        var (a, b) = (At(0), At(6));
        Assert.Equal(10, (double)b[2]!, 6);
        Assert.Equal(-10 * Tan10, (double)b[0]!, 6);
        Assert.Equal(10, (double)a[2]!, 6);
        Assert.Equal(10 * Tan10, (double)a[0]!, 6);
        // The strut: 10 / cos 10° = 10.154 kN of compression all along, no bending.
        var strut = res["frames"]!.AsArray().Single(x => (string)x!["sourceId"]! == p.Right)!;
        Assert.All(strut["stations"]!.AsArray(), s =>
        {
            Assert.Equal(10 / Cos10, Math.Abs((double)s!["N"]!), 6);
            Assert.Equal(0, (double)s["My"]!, 6);
            Assert.Equal(0, (double)s["Mz"]!, 6);
        });
        // Its length from its foot to the knee on the beam's centre line, along its tilted axis.
        var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
        var r = am.Frames.Single(x => x.Source.SourceId == p.Right);
        Assert.Equal(Math.Max(r.I.At.Z, r.J.At.Z) / Cos10, (double)strut["length"]!, 6);
    }

    [Fact]
    public void Self_weight_runs_along_the_true_lengths_of_the_leaning_columns_and_the_sloped_beam()
    {
        // G1's self weight: each bar's section × its true length × 2500 kg/m³ × g, balanced by the two pads.
        var p = Build();
        p.F.Run("material.setData", new JsonObject
        {
            ["id"] = p.F.Model.OfClass(Lapin.Model.IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 2500 }),
        });
        var run = AnalysisRunTests.Run(p.F);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString());
        var am = AnalyticalModel.Build(p.F.Model, p.F.Session.Reader.Services, new AnalyticalOptions());
        var res = p.F.Session.Query("analysis.results", new JsonObject { ["case"] = "G1" })!.AsObject();
        var lengths = am.Frames.ToDictionary(x => x.Source.SourceId, x => (x.J.At + x.OffJ - x.I.At - x.OffI).Length);
        // Each column from its foot up its tilted axis to the knee, where it meets the beam's centre line.
        double Knee(string id) { var c = am.Frames.Single(x => x.Source.SourceId == id); return Math.Max(c.I.At.Z, c.J.At.Z); }
        Assert.Equal(Knee(p.Left) / Cos10, lengths[p.Left], 6);
        Assert.Equal(Knee(p.Right) / Cos10, lengths[p.Right], 6);
        var frames = res["frames"]!.AsArray().ToDictionary(x => (string)x!["sourceId"]!, x => (double)x!["length"]!);
        Assert.Equal(lengths[p.Beam], frames[p.Beam], 6);
        Assert.True(lengths[p.Beam] > 6 - 7 * Tan10 + 0.01, "the beam is longer than its plan");
        var sum = res["reactions"]!.AsArray().Sum(x => (double)x!["f"]![2]!);
        var volume = 0.16 * (lengths[p.Left] + lengths[p.Right]) + 0.15 * lengths[p.Beam];
        Assert.Equal(volume * 2500 * 9.80665 / 1000, sum, 6);
    }
}
