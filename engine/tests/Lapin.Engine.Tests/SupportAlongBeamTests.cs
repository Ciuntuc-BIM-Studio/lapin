using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Analysis.Solver;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Steel;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A support placed at any point of a beam (the user's ask: supports "arbitrarily in any place of the beam", as SAP2000, ETABS, Robot
/// and RFEM allow): the analysis cuts the bar at the support, the beam stays one element for its results, and the zone groups and
/// the moving point load of the earlier supports and loads work on it. The reference is a 24 m beam with supports 6 m and 18 m from
/// its left end, so a 6 m cantilever each side and a 12 m span between them, under 10 kN/m: M = −q·a²/2 = −180 kN·m over each support,
/// q·L²/8 − q·a²/2 = 0 at mid-span (the cantilevers' hogging cancels the span's sagging), each support carrying q·24/2 = 120 kN; with q
/// on the span alone, M = q·L²/8 = +180 kN·m at mid-span, 12 m from the beam's first end.
/// </summary>
public class SupportAlongBeamTests
{
    const double Q = 10, Cantilever = 6, Span = 12;
    static readonly string[] Pin = ["held", "held", "held", "held", "free", "free"];

    static double Z(Fixture f) => (double)NodeSupportTests.NodeOf(f, 0, 0)["at"]![2]!;

    /// <summary>The 24 m beam without self weight, so the loads' alone give the forces the hand calculation does.</summary>
    static (Fixture F, string Ground, string Beam, double Z) Beam24()
    {
        var (f, ground, beam, _) = NodeSupportTests.SingleBeam(24);
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        return (f, ground, beam, Z(f));
    }

    static string PlaceAt(Fixture f, double x, double z, JsonObject? more = null)
    {
        var a = more ?? [];
        a["at"] = new JsonArray(x, 0, z);
        a["dofs"] = new JsonArray(Pin.Select(s => (JsonNode)s).ToArray());
        return (string)f.Run("analysis.placeSupport", a)!["id"]!;
    }

    static (Fixture F, string Ground, string Beam, double Z) SupportedBeam24()
    {
        var t = Beam24();
        PlaceAt(t.F, Cantilever, t.Z);
        PlaceAt(t.F, Cantilever + Span, t.Z);
        return t;
    }

    static void LineLoad(Fixture f, string storey, double z, double x1, double x2, string caseId, string? zone = null)
    {
        var a = new JsonObject { ["storeyId"] = storey, ["a"] = new JsonArray(x1, 0), ["b"] = new JsonArray(x2, 0), ["z"] = z, ["value"] = Q, ["caseId"] = caseId };
        if (zone != null) a["zone"] = zone;
        f.Run("analysis.addLineLoad", a);
    }

    static JsonObject Member(JsonObject results, string sourceId) =>
        results["members"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == sourceId);

    static List<JsonObject> Frames(JsonObject results, string sourceId) =>
        results["frames"]!.AsArray().Select(x => x!.AsObject()).Where(x => (string?)x["sourceId"] == sourceId).OrderBy(x => (int)x["piece"]!).ToList();

    static double Ext(JsonObject member, string quantity, string key) => (double)member["extremes"]![quantity]![key]!;

    [Fact]
    public void A_support_placed_along_a_beam_cuts_it_there_and_the_beam_stays_one_element()
    {
        var (f, _, beam, z) = Beam24();
        var left = PlaceAt(f, Cantilever, z);
        var right = PlaceAt(f, Cantilever + Span, z);

        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).ToList();
        Assert.Equal(2, placed.Count);
        Assert.All(placed, s =>
        {
            Assert.False((bool)s["detached"]!);
            Assert.Equal(beam, (string?)s["hostId"]);
            Assert.NotNull((string?)s["node"]);
        });
        Assert.Equal([Cantilever, Cantilever + Span], placed.Select(s => (double)s["nodeAt"]![0]!).OrderBy(x => x));
        Assert.Contains(left, placed.Select(s => (string?)s["id"]));
        Assert.Contains(right, placed.Select(s => (string?)s["id"]));

        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });
        // Three pieces of the one beam, end to end: the cantilever, the span, the cantilever.
        var pieces = Frames(res, beam);
        Assert.Equal([1, 2, 3], pieces.Select(p => (int)p["piece"]!));
        Assert.All(pieces, p => Assert.Equal(3, (int)p["pieces"]!));
        Assert.Equal([Cantilever, Span, Cantilever], pieces.Select(p => (double)p["length"]!));
        Assert.Equal([0, Cantilever, Cantilever + Span], pieces.Select(p => (double)p["offset"]!));
        // The element reads whole: one member, the length of the beam.
        var member = Member(res, beam);
        Assert.Equal(3, (int)member["pieces"]!);
        Assert.Equal(24, (double)member["length"]!, 6);
    }

    [Fact]
    public void A_support_along_a_beam_is_listed_in_the_storey_the_beam_is_drawn_in_though_its_node_belongs_to_the_level_above()
    {
        var (f, ground, _, z) = Beam24();
        // A storey whose level the beam's axis is next to: the analysis gives its nodes to that level (a beam carries the slab above it).
        f.Run("storey.create", new JsonObject { ["name"] = "Upper", ["elevation"] = z + 0.05, ["height"] = 3 });
        var id = PlaceAt(f, Cantilever, z);

        var listed = NodeSupportTests.Supports(f);
        var node = listed["nodes"]!.AsArray().Select(n => n!.AsObject()).Single(n => Math.Abs((double)n["at"]![0]! - Cantilever) < 1e-6);
        Assert.NotEqual(ground, (string?)node["storeyId"]);
        var placed = listed["supports"]!.AsArray().Select(p => p!.AsObject()).Single(p => (string?)p["id"] == id);
        Assert.Equal(ground, (string?)placed["storeyId"]);
        // At the beam's end the node's own storey still holds: only a point between the ends is the beam's.
        var end = PlaceAt(f, 0, z);
        Assert.NotEqual(ground, (string?)NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(p => p!.AsObject()).Single(p => (string?)p["id"] == end)["storeyId"]);
    }

    [Fact]
    public void The_beam_cut_by_its_supports_gives_the_hand_calculation_of_a_beam_with_two_cantilevers()
    {
        var (f, ground, beam, z) = SupportedBeam24();
        LineLoad(f, ground, z, 0, 24, LoadCaseTests.IdOf(f, "Q-A"));
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });

        var member = Member(res, beam);
        // Hogging −q·a²/2 over a support (places measured along the whole 24 m beam), and nothing sagging: the span's q·L²/8 less the
        // cantilevers' q·a²/2 is zero at mid-span.
        Assert.Equal(-Q * Cantilever * Cantilever / 2, Ext(member, "Mz", "min"), 3);
        Assert.Contains(Math.Round(Ext(member, "Mz", "xMin")), new[] { Cantilever, Cantilever + Span });
        Assert.Equal(Q * Span * Span / 8 - Q * Cantilever * Cantilever / 2, Ext(member, "Mz", "max"), 3);
        // The shear at a support, from the cantilever's q·a to the span's side: q·a − R = 60 − 120 = −60 on the span side.
        Assert.Equal(Q * Cantilever, Ext(member, "Vy", "max"), 3);
        Assert.Equal(-Q * Cantilever, Ext(member, "Vy", "min"), 3);

        var reactions = res["reactions"]!.AsArray().Select(r => r!.AsObject()).ToList();
        Assert.Equal(2, reactions.Count);
        Assert.All(reactions, r => Assert.Equal(Q * 24 / 2, (double)r["f"]![2]!, 4));
        Assert.Equal([Cantilever, Cantilever + Span], reactions.Select(r => (double)r["at"]![0]!).OrderBy(x => x));
    }

    [Fact]
    public void A_place_on_a_piece_is_told_along_the_whole_beam()
    {
        var (f, ground, beam, z) = SupportedBeam24();
        // q on the span alone: sagging q·L²/8 = 180 kN·m at mid-span, which is the middle piece's 6 m and the beam's 12 m.
        LineLoad(f, ground, z, 6, 18, LoadCaseTests.IdOf(f, "Q-A"));
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });

        var middle = Frames(res, beam)[1];
        Assert.Equal(Q * Span * Span / 8, (double)middle["extremes"]!["Mz"]!["max"]!, 3);
        Assert.Equal(Span / 2, (double)middle["extremes"]!["Mz"]!["xMax"]!, 2);
        var member = Member(res, beam);
        Assert.Equal(Q * Span * Span / 8, Ext(member, "Mz", "max"), 3);
        Assert.Equal(Cantilever + Span / 2, Ext(member, "Mz", "xMax"), 2);
    }

    [Fact]
    public void A_beam_cut_by_its_supports_gives_the_results_of_the_same_beam_drawn_in_pieces()
    {
        var (f, ground, beam, z) = SupportedBeam24();
        LineLoad(f, ground, z, 0, 24, LoadCaseTests.IdOf(f, "Q-A"));
        var cut = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });

        // The exercise's workaround until now: three beams meeting at the supports.
        var (g, gGround, _, _) = NodeSupportTests.SingleBeam(24);
        g.Run("material.setData", new JsonObject
        {
            ["id"] = g.Model.OfClass(IfcClass.Material).First(m => m.Name == AnalysisRunTests.Concrete).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 0 }),
        });
        g.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(g.Model.OfClass(IfcClass.Beam).Single().Id) });
        var type = g.Model.OfClass("IfcBeamType").Single().Id;
        foreach (var (x1, x2) in new[] { (0.0, 6.0), (6.0, 18.0), (18.0, 24.0) })
            g.Run("structure.addBeam", new JsonObject { ["storeyId"] = gGround, ["x1"] = x1, ["y1"] = 0, ["x2"] = x2, ["y2"] = 0, ["typeId"] = type });
        PlaceAt(g, 6, z);
        PlaceAt(g, 18, z);
        LineLoad(g, gGround, z, 0, 24, LoadCaseTests.IdOf(g, "Q-A"));
        var run = NodeSupportTests.Run(g);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var pieces = NodeSupportTests.Results(g, new JsonObject { ["case"] = "Q-A" });

        var member = Member(cut, beam);
        Assert.Equal(pieces["frames"]!.AsArray().Max(x => (double)x!["extremes"]!["Mz"]!["max"]!), Ext(member, "Mz", "max"), 6);
        Assert.Equal(pieces["frames"]!.AsArray().Min(x => (double)x!["extremes"]!["Mz"]!["min"]!), Ext(member, "Mz", "min"), 6);
        Assert.Equal(pieces["frames"]!.AsArray().Max(x => (double)x!["deflection"]!["max"]!), cut["frames"]!.AsArray().Max(x => (double)x!["deflection"]!["max"]!), 9);
    }

    [Fact]
    public void Zoned_variable_loads_work_on_the_beam_cut_by_its_supports()
    {
        var (f, ground, beam, z) = SupportedBeam24();
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        f.Run("analysis.updateCase", new JsonObject { ["id"] = qa, ["zoneGroup"] = new JsonArray("L", "C", "R") });
        LineLoad(f, ground, z, 0, 6, qa, "L");
        LineLoad(f, ground, z, 6, 18, qa, "C");
        LineLoad(f, ground, z, 18, 24, qa, "R");
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());

        double Mz(string combination, string key) => Ext(Member(NodeSupportTests.Results(f, new JsonObject { ["combination"] = combination }), beam), "Mz", key);
        // q on the span alone (the central zone): it is simply supported between the supports, the unloaded cantilevers carry no moment.
        Assert.Equal(1.5 * Q * Span * Span / 8, Mz($"uls/{qa}:C", "max"), 3);
        Assert.Equal(0, Mz($"uls/{qa}:C", "min"), 3);
        // q on both cantilevers (L+R): hogging −q·a²/2 at each support, held over the span between.
        Assert.Equal(-1.5 * Q * Cantilever * Cantilever / 2, Mz($"uls/{qa}:L+R", "min"), 3);
    }

    [Fact]
    public void A_moving_point_load_is_tried_along_the_beam_cut_by_its_supports()
    {
        var (f, ground, beam, z) = SupportedBeam24();
        var qa = LoadCaseTests.IdOf(f, "Q-A");
        // The exercise's concentrated load, tried at mid-span and at the cantilever's tip.
        f.Run("analysis.addPointLoad", new JsonObject
        {
            ["storeyId"] = ground, ["at"] = new JsonArray(12, 0), ["z"] = z, ["value"] = 15, ["caseId"] = qa,
            ["moving"] = true, ["positions"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0)),
        });
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());

        double Mz(string combination, string key) => Ext(Member(NodeSupportTests.Results(f, new JsonObject { ["combination"] = combination }), beam), "Mz", key);
        // 15 kN at mid-span: P·L/4 on the span, none on the cantilevers; at the tip: −P·a over the support.
        Assert.Equal(1.5 * 15 * Span / 4, Mz($"uls/{qa}:@2", "max"), 3);
        Assert.Equal(-1.5 * 15 * Cantilever, Mz($"uls/{qa}:@1", "min"), 3);
    }

    [Fact]
    public void A_point_that_no_node_or_bar_axis_is_within_a_centimetre_of_is_refused_and_so_is_a_second_support_there()
    {
        var (f, _, _, z) = Beam24();
        var off = Assert.Throws<CommandException>(() => f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(6, 0, z + 0.05) }));
        Assert.Contains("no analysis node and no bar", off.Message);
        Assert.Empty(NodeSupportTests.Supports(f)["supports"]!.AsArray());

        PlaceAt(f, 6, z);
        var twice = Assert.Throws<CommandException>(() => PlaceAt(f, 6.004, z));
        Assert.Contains("already a support", twice.Message);
        Assert.Single(NodeSupportTests.Supports(f)["supports"]!.AsArray());
    }

    [Fact]
    public void Two_bars_through_one_point_ask_for_the_host_and_the_host_chooses()
    {
        var (f, ground, beam, z) = Beam24();
        var type = f.Model.OfClass("IfcBeamType").Single().Id;
        // A second beam over the first for its middle third: both axes pass through 12 m, with no node there.
        var other = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 9, ["y1"] = 0, ["x2"] = 15, ["y2"] = 0, ["typeId"] = type })!["id"]!;
        var ask = Assert.Throws<CommandException>(() => f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(12, 0, z) }));
        Assert.Contains("host", ask.Message);

        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(12, 0, z), ["host"] = other })!["id"]!;
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);
        Assert.Equal(other, (string?)placed["hostId"]);
        Assert.False((bool)placed["detached"]!);
        Assert.NotEqual(beam, (string?)placed["hostId"]);
        // The host says whom the support belongs to; the node is the point's, as any node is, so the other bar through it meets it too.
        var frames = AnalysisRun.Of(f.Session.Reader).Problem.Frames;
        Assert.Contains(frames, x => x.Source.SourceId == other && Math.Abs(x.J.At.X - 12) < 1e-6);
        Assert.Contains(frames, x => x.Source.SourceId == beam && Math.Abs(x.J.At.X - 12) < 1e-6);
    }

    [Fact]
    public void Undo_takes_the_support_and_the_cut_away_together()
    {
        var (f, _, beam, z) = Beam24();
        var id = PlaceAt(f, Cantilever, z);
        int PiecesOfBeam()
        {
            var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
            return am.Frames.Count(x => x.Source.SourceId == beam && x.Piece > 0);
        }
        Assert.Equal(2, PiecesOfBeam());
        f.Session.Undo();
        Assert.Empty(NodeSupportTests.Supports(f)["supports"]!.AsArray());
        Assert.Equal(1, PiecesOfBeam());
        f.Session.Redo();
        Assert.Equal(2, PiecesOfBeam());
        Assert.Equal(id, (string?)NodeSupportTests.Supports(f)["supports"]!.AsArray().Single()!["id"]);
    }

    [Fact]
    public void A_support_along_a_beam_moves_with_it_and_keeps_the_cut()
    {
        var (f, _, beam, z) = Beam24();
        PlaceAt(f, Cantilever, z);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam), ["op"] = "move", ["by"] = new JsonArray(0, 3) });
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Single()!.AsObject();
        Assert.False((bool)placed["detached"]!);
        Assert.Equal([Cantilever, 3, z], placed["nodeAt"]!.AsArray().Select(v => Math.Round((double)v!, 6)));
    }

    [Fact]
    public void Shortening_a_beam_past_a_support_along_it_leaves_the_support_detached()
    {
        var (f, _, beam, z) = Beam24();
        PlaceAt(f, 18, z);
        f.Run("structure.updatePath", new JsonObject { ["id"] = beam, ["x2"] = 12, ["y2"] = 0 });
        Assert.True((bool)NodeSupportTests.Supports(f)["supports"]!.AsArray().Single()!["detached"]!);
        var run = NodeSupportTests.Run(f);
        Assert.False((bool)run["ok"]!);
        Assert.Contains("detached", run["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_exports_carry_the_cut_and_the_restraint_at_the_support_along_the_beam()
    {
        var (f, _, beam, z) = SupportedBeam24();
        var report = f.Session.Query("jg.export", new JsonObject { ["units"] = "contract" })!.AsObject();
        var doc = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String((string)report["data"]!)))!.AsObject();
        // The exchange file's nodes are in centimetres: the restraint stands at the node 6 m along the beam.
        var held = doc["nodes"]!.AsArray().Select(n => n!.AsObject()).Where(n => n["restraints"] is JsonArray r && r.Any(x => (bool)x!)).ToList();
        Assert.Equal([600, 1800], held.Select(n => Math.Round((double)n["coordinates"]![0]!)).OrderBy(x => x));
        // The beam is three pieces of one element: the same GlobalId, numbered 1 to 3.
        var pieces = doc["frames"]!.AsArray().Select(x => x!["lapin"]!.AsObject()).Where(l => (string?)l["globalId"] == beam).ToList();
        Assert.Equal([1, 2, 3], pieces.Select(l => (int)l["piece"]!).OrderBy(x => x));
        Assert.All(pieces, l => Assert.Equal(3, (int)l["pieces"]!));
    }

    [Fact]
    public void A_support_between_the_ends_of_a_column_cuts_it_and_holds_the_node()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        var foot = NodeSupportTests.NodeOf(f, 0, 0, 0);
        var head = NodeSupportTests.NodeOf(f, 0, 0, 2.75);
        var mid = ((double)foot["at"]![2]! + (double)head["at"]![2]!) / 2;
        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(0, 0, mid), ["preset"] = "pinned" })!["id"]!;
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);
        Assert.Equal(t.Columns[0], (string?)placed["hostId"]);
        Assert.False((bool)placed["detached"]!);
        var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
        Assert.Equal(2, am.Frames.Count(x => x.Source.SourceId == t.Columns[0] && x.Piece > 0));
    }

    // The review of the pull request (the points below are its findings, each checked against the code before it was fixed).

    [Fact]
    public void A_column_drawn_from_its_top_down_keeps_its_footing_at_its_foot_when_a_support_cuts_it()
    {
        // A steel member runs from the point it was drawn from, so a column may be drawn top down: its first piece is then the upper one.
        var f = new Fixture(new ArchitectureModule(), new StructureModule(), new SteelModule(), new AnalysisModule());
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        var column = (string)f.Run("steel.addMember", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["z1"] = 4, ["x2"] = 0, ["y2"] = 0, ["z2"] = 0 })!["id"]!;
        f.Run("analysis.defaultCases", []);
        ANode Foot() => AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions()).Nodes.MinBy(n => n.At.Z)!;
        Assert.NotNull(Foot().Footing);

        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(0, 0, 2), ["preset"] = "pinned" })!["id"]!;
        var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
        Assert.Equal(2, am.Frames.Count(x => x.Source.SourceId == column && x.Piece > 0));
        var foot = am.Nodes.MinBy(n => n.At.Z)!;
        Assert.Equal(0, foot.At.Z, 6);
        Assert.NotNull(foot.Footing);
        Assert.NotNull(foot.Restraints);
        Assert.Equal(id, am.Nodes.Single(n => Math.Abs(n.At.Z - 2) < 1e-6).Placed?.Id);
    }

    [Fact]
    public void The_members_of_a_framed_roof_share_its_id_but_each_is_one_member_with_its_own_places()
    {
        // Every rafter, plate and purlin of a framed roof carries the roof's id: they are not pieces of one beam end to end.
        var f = FramedRoofLoadTests.House([(0, 0), (12, 0), (12, 8), (0, 8)], "traditional_moldova");
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run["mechanism"]?.ToJsonString());
        var res = NodeSupportTests.Results(f, new JsonObject { ["case"] = "G1" });
        var members = res["frames"]!.AsArray().Select(x => x!.AsObject()).GroupBy(x => (string)x["name"]!).ToList();
        Assert.True(members.Count > 10, $"{members.Count} members");
        // Each member's first piece starts at 0, the next where the one before it ends.
        foreach (var g in members)
        {
            var run0 = 0.0;
            foreach (var piece in g.OrderBy(x => (int)x["piece"]!))
            {
                Assert.Equal(run0, (double)piece["offset"]!, 1e-4);
                run0 += (double)piece["length"]!;
            }
        }
        var listed = res["members"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(members.Count, listed.Count);
        Assert.All(listed, m => Assert.Equal(m["frames"]!.AsArray().Sum(id => (double)res["frames"]!.AsArray().Single(x => (string)x!["id"]! == (string)id!)!["length"]!), (double)m["length"]!, 1e-4));
    }

    [Fact]
    public void A_support_placed_at_a_node_two_beams_share_honours_the_host_asked_for_and_refuses_one_that_does_not_touch_it()
    {
        var (f, ground, beam, z) = Beam24();
        var type = f.Model.OfClass("IfcBeamType").Single().Id;
        var second = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 24, ["y1"] = 0, ["x2"] = 24, ["y2"] = 6, ["typeId"] = type })!["id"]!;
        var apart = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 0, ["y1"] = 10, ["x2"] = 6, ["y2"] = 10, ["typeId"] = type })!["id"]!;

        var refused = Assert.Throws<CommandException>(() => f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(24, 0, z), ["host"] = apart }));
        Assert.Contains("host", refused.Message);
        Assert.Empty(NodeSupportTests.Supports(f)["supports"]!.AsArray());

        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(24, 0, z), ["host"] = second })!["id"]!;
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);
        Assert.Equal(second, (string?)placed["hostId"]);
        Assert.NotEqual(beam, (string?)placed["hostId"]);
    }

    [Fact]
    public void A_cut_that_holds_nothing_does_not_change_the_largest_deflection_of_the_beam()
    {
        // A support that holds no freedom still cuts the bar for the analysis, and the beam is the same structure: its deflection is
        // measured from the chord of the span between the supports that hold it, not from each piece's own chord (which would take the
        // node's sag out of it).
        (double Value, double Span) Largest(Fixture f, string ground, double z)
        {
            LineLoad(f, ground, z, 0, 24, LoadCaseTests.IdOf(f, "Q-A"));
            var run = NodeSupportTests.Run(f);
            Assert.True((bool)run["ok"]!, run.ToJsonString());
            var res = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });
            var largest = res["maxima"]!["deflection"]!;
            var piece = res["frames"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == (string?)largest["frame"]);
            // The span is told where it is longer than the piece; otherwise the piece is the span.
            return ((double)largest["value"]!, (double?)largest["span"] ?? (double)piece["length"]!);
        }

        var (whole, wholeGround, _, wholeZ) = SupportedBeam24();
        var uncut = Largest(whole, wholeGround, wholeZ);
        Assert.True(uncut.Value > 1e-4, "the reference deflection is a number to compare with");

        var (cut, cutGround, _, cutZ) = SupportedBeam24();
        cut.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(12, 0, cutZ), ["dofs"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode)"free").ToArray()) });
        var split = Largest(cut, cutGround, cutZ);
        Assert.Equal(uncut.Value, split.Value, 9);
        // The span the ratio is read against is the 12 m between the supports (or a cantilever's 6 m), whichever of the pieces cut at 12 m carries it.
        Assert.Equal(uncut.Span, split.Span, 6);
    }

    [Fact]
    public void A_support_on_a_spring_holds_the_direction_of_its_spring_so_a_deflection_span_ends_there()
    {
        // A support at 12 m whose vertical translation is a spring (kN/m) holds the beam up there, as a stiff one does, though no
        // translation is held outright (review of the pull request): the span a deflection is measured over ends at it, as it does at a
        // held one, and is told only where an all-free support of the same place leaves it running through (the 12 m between the
        // supports at 6 m and 18 m).
        (JsonObject Piece, double Span) Middle(bool spring)
        {
            var (f, ground, beam, z) = SupportedBeam24();
            var dofs = new JsonArray(Enumerable.Range(0, 6).Select(d => (JsonNode)(spring && d == 2 ? "spring" : "free")).ToArray());
            var placed = new JsonObject { ["at"] = new JsonArray(12, 0, z), ["dofs"] = dofs };
            if (spring) placed["springs"] = new JsonArray(null, null, 5000, null, null, null);
            f.Run("analysis.placeSupport", placed);
            LineLoad(f, ground, z, 0, 24, LoadCaseTests.IdOf(f, "Q-A"));
            var run = NodeSupportTests.Run(f);
            Assert.True((bool)run["ok"]!, run.ToJsonString());
            var piece = Frames(NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" }), beam)[1];
            Assert.Equal(Cantilever, (double)piece["offset"]!, 6);
            Assert.Equal(Cantilever, (double)piece["length"]!, 6);
            return (piece, (double?)piece["deflection"]!["span"] ?? (double)piece["length"]!);
        }

        Assert.Equal(Span, Middle(spring: false).Span, 6);
        var held = Middle(spring: true);
        Assert.Equal(Cantilever, held.Span, 6);
        Assert.Null(held.Piece["deflection"]!["span"]);
    }

    [Fact]
    public void A_compression_only_support_that_lifts_in_a_combination_leaves_the_span_running_through_it_there()
    {
        // A support at 12 m that works in compression only, under a load whose cantilevers pull the beam off it (q on all 24 m: the
        // continuous beam over 6, 12 and 18 m has −15 kN there): in that combination it holds nothing, so the beam is the same structure
        // as one with a free node there and its deflection reads the same (review of the pull request) — over the 12 m between the
        // supports at 6 m and 18 m, not over the 6 m either side of the lifted one. Where the load seats it (the same q upward) it holds.
        (JsonObject Row, JsonObject Piece) Under(bool compressionOnly, string direction = "down")
        {
            var (f, ground, beam, z) = Beam24();
            PlaceAt(f, Cantilever, z);
            PlaceAt(f, Cantilever + Span, z);
            if (compressionOnly) PlaceAt(f, Cantilever + Span / 2, z, new JsonObject { ["compressionOnly"] = true });
            else f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(Cantilever + Span / 2, 0, z), ["dofs"] = new JsonArray(Enumerable.Range(0, 6).Select(_ => (JsonNode)"free").ToArray()) });
            f.Run("analysis.addLineLoad", new JsonObject
            {
                ["storeyId"] = ground, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(24, 0), ["z"] = z, ["value"] = Q, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"), ["direction"] = direction,
            });
            var run = NodeSupportTests.Run(f);
            Assert.True((bool)run["ok"]!, run.ToJsonString());
            // The characteristic combination: where the support lifts, its row says so; the free node has no nonlinear row.
            var key = (string)run["combinations"]!.AsArray().Select(c => c!.AsObject()).First(c => (string?)c["kind"] == "sls-characteristic")["key"]!;
            var row = run["nonlinear"]?["combinations"]?.AsArray().Select(c => c!.AsObject()).FirstOrDefault(c => (string?)c["key"] == key) ?? [];
            var piece = Frames(NodeSupportTests.Results(f, new JsonObject { ["combination"] = key }), beam).Single(p => Math.Abs((double)p["offset"]! - Cantilever) < 1e-6);
            return (row, piece);
        }
        double SpanOf(JsonObject piece) => (double?)piece["deflection"]!["span"] ?? (double)piece["length"]!;

        var lifted = Under(compressionOnly: true);
        Assert.Single(lifted.Row["lifted"]!.AsArray());
        var free = Under(compressionOnly: false);
        Assert.Equal(Span, SpanOf(lifted.Piece), 6);
        Assert.Equal((double)free.Piece["deflection"]!["max"]!, (double)lifted.Piece["deflection"]!["max"]!, 9);
        Assert.Equal((double)free.Piece["deflection"]!["x"]!, (double)lifted.Piece["deflection"]!["x"]!, 6);

        var seated = Under(compressionOnly: true, direction: "up");
        Assert.Empty(seated.Row["lifted"]!.AsArray());
        Assert.Equal(Cantilever, SpanOf(seated.Piece), 6);
    }

    [Fact]
    public void A_results_ask_for_one_piece_of_a_cut_beam_still_describes_the_beam_whole()
    {
        // A piece asked for by its own id gives that piece's frame, and the member it belongs to is still the whole beam: its length and
        // the places of its extremes agree (review of the pull request).
        var (f, ground, beam, z) = SupportedBeam24();
        LineLoad(f, ground, z, 0, 24, LoadCaseTests.IdOf(f, "Q-A"));
        var run = NodeSupportTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var whole = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" });
        var pieces = Frames(whole, beam);
        Assert.Equal(3, pieces.Count);

        var asked = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A", ["elementId"] = (string)pieces[2]["id"]! });
        Assert.Equal([(string)pieces[2]["id"]!], asked["frames"]!.AsArray().Select(x => (string)x!["id"]!));
        var member = Member(asked, beam);
        var reference = Member(whole, beam);
        Assert.Equal(3, (int)member["pieces"]!);
        Assert.Equal(24, (double)member["length"]!, 6);
        Assert.Equal(pieces.Select(p => (string)p["id"]!), member["frames"]!.AsArray().Select(x => (string)x!));
        foreach (var q in new[] { "N", "Vy", "Mz" })
            foreach (var key in new[] { "max", "xMax", "min", "xMin" })
                Assert.Equal(Ext(reference, q, key), Ext(member, q, key), 6);
        Assert.InRange(Ext(member, "Mz", "xMax"), 0, 24);
        Assert.InRange(Ext(member, "Mz", "xMin"), 0, 24);
        // The maxima of a piece's ask are the piece's own.
        Assert.Equal((string)pieces[2]["id"]!, (string)asked["maxima"]!["Mz"]!["max"]!["frame"]!);
    }

    [Fact]
    public void A_support_cut_into_a_steel_beam_shortens_only_the_unbraced_lengths_it_holds()
    {
        // An IPE 300 over 6 m with a support cut in at 3 m. One that holds only the vertical translation braces the strong axis (the beam
        // bends along it) but leaves the weak axis and the compression flange as free as before, so their length is the whole 6 m; one
        // that also holds the horizontal translations braces both and the length is the piece's 3 m.
        (JsonObject Lengths, double Ltb)[] Pieces(string[] dofs)
        {
            var (f, _, _, beam, _) = BucklingLengthAnalysisTests.Portal();
            var z = AnalysisRun.Of(f.Session.Reader).Problem.Model.Frames.First(x => x.Source.SourceId == beam).I.At.Z;
            f.Run("analysis.addLineLoad", new JsonObject { ["storeyId"] = f.Storey, ["a"] = new JsonArray(0.0, 0.0), ["b"] = new JsonArray(6.0, 0.0), ["z"] = z, ["value"] = 10, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
            f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(3, 0, z), ["dofs"] = new JsonArray(dofs.Select(d => (JsonNode)d).ToArray()) });
            var members = f.Session.Query("analysis.check", new JsonObject { ["id"] = beam })!["members"]!.AsArray().Select(m => m!.AsObject()).ToList();
            Assert.Equal(2, members.Count);
            return members.Select(m =>
            {
                var ltb = m["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.ltb");
                return (m["lengths"]!.AsObject(), (double)ltb["values"]!.AsArray().Single(v => (string?)v!["name"] == "L (unrestrained)")!["value"]!);
            }).ToArray();
        }

        foreach (var (lengths, ltb) in Pieces(["free", "free", "held", "free", "free", "free"]))
        {
            Assert.Equal(3, (double)lengths["y"]!["used"]!, 6);
            Assert.Equal(6, (double)lengths["z"]!["used"]!, 6);
            Assert.Equal(6, ltb, 6);
        }
        foreach (var (lengths, ltb) in Pieces(["held", "held", "held", "free", "free", "free"]))
        {
            Assert.Equal(3, (double)lengths["y"]!["used"]!, 6);
            Assert.Equal(3, (double)lengths["z"]!["used"]!, 6);
            Assert.Equal(3, ltb, 6);
        }
    }

    [Fact]
    public void A_support_cut_into_a_timber_beam_shortens_only_the_lateral_torsional_length_and_deflection_span_it_holds()
    {
        // A C24 beam 100 × 300 over 6 m under 10 kN/m, a support cut in at 3 m. One that holds nothing leaves the beam as it was: the
        // lateral torsional length is the whole 6 m (the unreduced span, Table 6.1's reductions being for one span) and the deflection
        // limits L/300 and L/250 read on 6 m. One that holds the vertical translation ends the deflection's span there (the beam bends
        // along it), but not the lateral torsional length, which lateral bracing alone shortens; one that holds both ends both.
        (double Lef, double LimitInst, double Winst) Piece(string[]? dofs)
        {
            var f = LoadCaseTests.F();
            f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
            var type = (string)f.Run("structure.createBeamType", new JsonObject
            {
                ["name"] = "T10x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.1, ["depth"] = 0.3 }, ["material"] = "Timber C24",
            })!["id"]!;
            var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = type })!["id"]!;
            f.Run("analysis.defaultCases", []);
            var z = Z(f);
            PlaceAt(f, 0, z);
            PlaceAt(f, 6, z);
            LineLoad(f, f.Storey, z, 0, 6, LoadCaseTests.IdOf(f, "Q-A"));
            if (dofs != null) f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(3, 0, z), ["dofs"] = new JsonArray(dofs.Select(d => (JsonNode)d).ToArray()) });
            var members = f.Session.Query("analysis.check", new JsonObject { ["id"] = beam })!["members"]!.AsArray().Select(m => m!.AsObject()).ToList();
            Assert.Equal(dofs == null ? 1 : 2, members.Count);
            double Value(JsonObject m, string key, string name) =>
                (double)m["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == key)["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]!;
            if (members.Count == 2)
            {
                Assert.Equal(Value(members[0], "timber.ltb", "lef"), Value(members[1], "timber.ltb", "lef"), 6);
                Assert.Equal(Value(members[0], "timber.deflection", "limit inst"), Value(members[1], "timber.deflection", "limit inst"), 6);
            }
            return (Value(members[0], "timber.ltb", "lef"), Value(members[0], "timber.deflection", "limit inst"), Value(members[0], "timber.deflection", "winst"));
        }

        var uncut = Piece(null);
        Assert.Equal(6.0 / 300 * 1000, uncut.LimitInst, 6);
        Assert.True(uncut.Winst > 1, "the reference deflection is a number to compare with");

        var nothing = Piece(["free", "free", "free", "free", "free", "free"]);
        Assert.Equal(6, nothing.Lef, 6);
        Assert.Equal(uncut.LimitInst, nothing.LimitInst, 6);
        // The beam is the same structure: the cut did not take the node's sag out of its deflection.
        Assert.Equal(uncut.Winst, nothing.Winst, 5);

        var vertical = Piece(["free", "free", "held", "free", "free", "free"]);
        Assert.Equal(6, vertical.Lef, 6);
        Assert.Equal(3.0 / 300 * 1000, vertical.LimitInst, 6);

        var both = Piece(["free", "held", "held", "free", "free", "free"]);
        Assert.True(both.Lef <= 3 + 1e-9, $"lef {both.Lef}");
        Assert.Equal(3.0 / 300 * 1000, both.LimitInst, 6);
    }

    [Fact]
    public void A_timber_beam_cut_by_a_support_that_holds_one_direction_is_judged_in_each_direction_against_its_own_span()
    {
        // A C24 beam 100 × 300 over 6 m with a support at 3 m that holds only the horizontal translation: the weak axis' span is the 3 m
        // piece, the strong axis' the whole 6 m. The horizontal deflection is checked on 3 m and the vertical on 6 m, so a vertical one
        // larger in millimetres must not take the horizontal one's shorter span with it: the beam under both loads is never judged
        // less than under either alone (review of the pull request).
        (double Inst, double Limit, double Ratio, double Span, double Shown) Under(double? vertical, double? horizontal)
        {
            var f = LoadCaseTests.F();
            f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
            var type = (string)f.Run("structure.createBeamType", new JsonObject
            {
                ["name"] = "T10x30", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.1, ["depth"] = 0.3 }, ["material"] = "Timber C24",
            })!["id"]!;
            var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = type })!["id"]!;
            f.Run("analysis.defaultCases", []);
            var z = Z(f);
            PlaceAt(f, 0, z);
            PlaceAt(f, 6, z);
            f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(3, 0, z), ["dofs"] = new JsonArray("free", "held", "free", "free", "free", "free") });
            foreach (var (value, direction) in new[] { (vertical, "down"), (horizontal, "+y") })
                if (value is { } v)
                    f.Run("analysis.addLineLoad", new JsonObject
                    {
                        ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(6, 0), ["z"] = z, ["value"] = v,
                        ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"), ["direction"] = direction,
                    });
            var members = f.Session.Query("analysis.check", new JsonObject { ["id"] = beam })!["members"]!.AsArray().Select(m => m!.AsObject()).ToList();
            var checks = members.Select(m => m["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "timber.deflection")).ToList();
            double Val(JsonObject c, string name) => (double)c["values"]!.AsArray().Single(x => (string?)x!["name"] == name)!["value"]!;
            var worst = checks.MaxBy(c => Val(c, "winst") / Val(c, "limit inst"))!;
            // What the results tell: the largest deflection over the span it is judged on (the piece's own length where no span is told).
            var run = NodeSupportTests.Run(f);
            Assert.True((bool)run["ok"]!, run.ToJsonString());
            var shown = NodeSupportTests.Results(f, new JsonObject { ["case"] = "Q-A" })["frames"]!.AsArray().Select(x => x!.AsObject()).Where(x => (string?)x["sourceId"] == beam)
                .Max(x => (double)x["deflection"]!["max"]! / ((double?)x["deflection"]!["span"] ?? (double)x["length"]!));
            return (Val(worst, "winst"), Val(worst, "limit inst"), Val(worst, "winst") / Val(worst, "limit inst"), Val(worst, "limit inst") * 300 / 1000, shown);
        }

        var vertical = Under(10, null);
        var horizontal = Under(null, 25);
        var both = Under(10, 25);
        Assert.Equal(6, vertical.Span, 3);
        Assert.Equal(3, horizontal.Span, 3);
        Assert.True(horizontal.Ratio > vertical.Ratio, $"the load is chosen so that the horizontal deflection, on its short span, is the one that governs ({horizontal.Ratio} against {vertical.Ratio})");
        // The vertical deflection in millimetres is the larger one under both loads, which the dominant component's span took as the span.
        Assert.True(vertical.Inst > horizontal.Inst, $"the vertical deflection ({vertical.Inst}) is the larger in millimetres than the horizontal ({horizontal.Inst})");
        Assert.True(both.Ratio >= horizontal.Ratio - 1e-9, $"under both {both.Ratio}, horizontal alone {horizontal.Ratio}");
        Assert.True(both.Ratio >= vertical.Ratio - 1e-9, $"under both {both.Ratio}, vertical alone {vertical.Ratio}");
        Assert.True(both.Ratio <= vertical.Ratio + horizontal.Ratio + 1e-9, $"the two directions add as a vector, never more than their sum: {both.Ratio}");
        // The results' largest deflection over its span reads the same way.
        Assert.True(horizontal.Shown > vertical.Shown, $"{horizontal.Shown} against {vertical.Shown}");
        Assert.True(both.Shown >= horizontal.Shown - 1e-12, $"results: under both {both.Shown}, horizontal alone {horizontal.Shown}");
        Assert.True(both.Shown >= vertical.Shown - 1e-12, $"results: under both {both.Shown}, vertical alone {vertical.Shown}");
        Assert.True(both.Shown <= vertical.Shown + horizontal.Shown + 1e-12, $"results: the two directions add as a vector, never more than their sum: {both.Shown}");
    }

    [Fact]
    public void A_support_cut_into_a_chord_of_a_curved_steel_beam_that_holds_nothing_sideways_leaves_the_chords_unbraced_length_whole()
    {
        // An IPE 300 arc of 6 m with a 1.5 m rise is several chords of one bar, each with the unbraced length of its own. A support that
        // holds only the vertical translation, cut into the middle of one, braces nothing sideways: the two pieces are that chord as before,
        // not two half chords (review of the pull request).
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var type = (string)f.Run("structure.createBeamType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S235" })!["id"]!;
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = type, [PathCurve.Key] = 1.5 })!["id"]!;
        f.Run("analysis.defaultCases", []);
        var z = Z(f);
        PlaceAt(f, 0, z);
        PlaceAt(f, 6, z);
        var problem = AnalysisRun.Of(f.Session.Reader).Problem;
        var chords = Enumerable.Range(0, problem.Members.Count).Where(k => problem.Frames[k].Source.SourceId == beam).ToList();
        Assert.True(chords.Count >= 6, $"the arc is {chords.Count} chords");
        var chord = (Length: problem.Members[chords[chords.Count / 2]].L, From: problem.Frames[chords[chords.Count / 2]].I.At, To: problem.Frames[chords[chords.Count / 2]].J.At);
        var middle = (chord.From + chord.To) * 0.5;

        double[] Unbraced()
        {
            var members = f.Session.Query("analysis.check", new JsonObject { ["id"] = beam })!["members"]!.AsArray().Select(m => m!.AsObject()).ToList();
            return members.Select(m => (double)m["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.ltb")["values"]!.AsArray().Single(v => (string?)v!["name"] == "L (unrestrained)")!["value"]!).ToArray();
        }
        var before = Unbraced();
        Assert.Equal(chords.Count, before.Length);
        Assert.Equal(chord.Length, before[chords.Count / 2], 3);

        f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(middle.X, middle.Y, middle.Z), ["dofs"] = new JsonArray("free", "free", "held", "free", "free", "free") });
        var after = Unbraced();
        Assert.Equal(chords.Count + 1, after.Length);
        Assert.Equal(chord.Length, after[chords.Count / 2], 3);
        Assert.Equal(chord.Length, after[chords.Count / 2 + 1], 3);
        // The other chords are the ones they were.
        Assert.Equal(before.Take(chords.Count / 2), after.Take(chords.Count / 2));
        Assert.Equal(before.Skip(chords.Count / 2 + 1), after.Skip(chords.Count / 2 + 2));
    }

    [Fact]
    public void A_placement_by_node_checks_the_node_is_still_where_the_caller_read_it()
    {
        // Node ids are ranks (N1…): a support cut into the beam by another caller renumbers every node above it, so an id read earlier
        // may now name another point. The caller says where it read the node (nodeAt) and the engine refuses when the id is elsewhere.
        var (f, _, _, z) = Beam24();
        PlaceAt(f, 12, z);
        var end = NodeSupportTests.NodeOf(f, 24, 0);
        var (endId, endAt) = ((string)end["node"]!, end["at"]!.DeepClone());

        PlaceAt(f, 6, z);
        Assert.NotEqual(endId, (string)NodeSupportTests.NodeOf(f, 24, 0)["node"]!);
        var stale = Assert.Throws<CommandException>(() => f.Run("analysis.placeSupport", new JsonObject { ["node"] = endId, ["nodeAt"] = endAt.DeepClone() }));
        Assert.Contains("no longer", stale.Message);
        Assert.Equal(2, NodeSupportTests.Supports(f)["supports"]!.AsArray().Count);

        var current = NodeSupportTests.NodeOf(f, 24, 0);
        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["node"] = (string)current["node"]!, ["nodeAt"] = current["at"]!.DeepClone() })!["id"]!;
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        Assert.Equal((string)current["node"]!, (string?)placed["node"]);
    }

    [Fact]
    public void A_point_beside_a_beams_axis_near_its_end_is_taken_by_the_end_node_not_refused()
    {
        var (f, _, beam, z) = Beam24();
        // 9 mm from the axis and 9 mm along it: 12.7 mm from the end node, so no node within 1 cm, yet the axis is within it.
        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(0.009, 0.009, z), ["preset"] = "pinned" })!["id"]!;
        var placed = NodeSupportTests.Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);
        Assert.False((bool)placed["detached"]!);
        Assert.Equal(beam, (string?)placed["hostId"]);
        Assert.Equal((string)NodeSupportTests.NodeOf(f, 0, 0)["node"]!, (string?)placed["node"]);
        // It cuts nothing: the beam is still one piece.
        var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
        Assert.Equal(1, am.Frames.Count(x => x.Source.SourceId == beam && x.Piece > 0));
    }
}
