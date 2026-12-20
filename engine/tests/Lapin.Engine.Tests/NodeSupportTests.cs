using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Explicit supports placed on analysis nodes: a pinned beam end on an unmodelled wall makes it a simple span; fixed and pinned
/// differ; Roller Z holds only UZ; a placed support overrides a footing and says so; a detached support refuses the run; undo
/// restores the state; and the JG and IFC structural exports follow the placed restraints.
/// </summary>
public class NodeSupportTests
{
    const string Concrete = AnalysisRunTests.Concrete;

    internal static (Fixture F, string Ground, string Beam, string BeamType) SingleBeam(double length = 6.0)
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B20x40",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.2, ["depth"] = 0.4 },
            ["material"] = Concrete,
        })!["id"]!;
        var beam = (string)f.Run("structure.addBeam", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = length, ["y2"] = 0, ["typeId"] = beamType,
        })!["id"]!;
        f.Run("analysis.defaultCases", []);
        return (f, f.Storey, beam, beamType);
    }

    internal static JsonObject Supports(Fixture f) => f.Session.Query("analysis.supports", [])!.AsObject();
    internal static JsonObject Run(Fixture f) => f.Session.Query("analysis.run", [])!.AsObject();
    internal static JsonObject Results(Fixture f, JsonObject a) => f.Session.Query("analysis.results", a)!.AsObject();

    internal static JsonObject NodeOf(Fixture f, double x, double y, double? z = null)
    {
        var nodes = Supports(f)["nodes"]!.AsArray().Select(n => n!.AsObject()).ToList();
        return nodes.Where(n => Math.Abs((double)n["at"]![0]! - x) < 1e-4 && Math.Abs((double)n["at"]![1]! - y) < 1e-4)
            .OrderBy(n => z is { } zz ? Math.Abs((double)n["at"]![2]! - zz) : 0).ThenBy(n => (double)n["at"]![2]!)
            .First();
    }

    static string Place(Fixture f, string node, string preset = "pinned", JsonObject? more = null)
    {
        var a = more ?? [];
        a["node"] = node;
        a["preset"] = preset;
        return (string)f.Run("analysis.placeSupport", a)!["id"]!;
    }

    static void PointLoad(Fixture f, string storey, double x, double y, double z, double value)
    {
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = storey, ["at"] = new JsonArray(x, y), ["z"] = z, ["value"] = value, ["direction"] = "down" });
    }

    static double[] V(JsonArray a) => a.Select(x => (double)x!).ToArray();

    [Fact]
    public void A_pinned_beam_end_on_an_unmodelled_wall_acts_as_a_simply_supported_beam()
    {
        var (f, ground, beam, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        var z = (double)a["at"]![2]!;
        Place(f, (string)a["node"]!);
        Place(f, (string)b["node"]!);
        PointLoad(f, ground, 3, 0, z, 10);
        var run = Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = Results(f, new JsonObject { ["case"] = "Q-A" });
        var frame = res["frames"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["sourceId"] == beam);
        var stations = frame["stations"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(0, (double)stations[0]["Mz"]!, 6);
        Assert.Equal(0, (double)stations[^1]["Mz"]!, 6);
        Assert.Equal(15, (double)stations[stations.Count / 2]["Mz"]!, 4); // P·L/4 = 10 × 6 / 4
        var reactions = res["reactions"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(2, reactions.Count);
        Assert.All(reactions, r => Assert.Equal(5, (double)r["f"]![2]!, 5));
        Assert.All(reactions, r => Assert.Equal(0, (double)r["f"]![0]!, 6));
        Assert.All(reactions, r => Assert.Equal(0, (double)r["f"]![1]!, 6));
    }

    [Fact]
    public void Fixed_and_pinned_differ_at_a_column_foot_and_a_placed_support_overrides_the_footing()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var foot = NodeOf(f, 0, 0, 0);
        var footId = (string)foot["node"]!;
        var before = Supports(f);
        var derivedFoot = before["derived"]!.AsArray().Select(d => d!.AsObject()).Single(d => (string?)d["node"] == footId && (string?)d["kind"] == "fixed");
        var derivedName = (string?)derivedFoot["name"];

        var baseline = Run(f);
        Assert.True((bool)baseline["ok"]!, baseline.ToJsonString());
        var fixedRes = Results(f, new JsonObject { ["case"] = "Q-A" });
        var fixedFrame = fixedRes["frames"]!.AsArray().Select(x => x!.AsObject()).First(x => (string?)x["sourceId"] == t.Columns[0]);
        var fixedMoment = Math.Abs((double)fixedFrame["stations"]![0]!["Mz"]!);

        Place(f, footId, "pinned");
        var after = Supports(f);
        var placed = after["supports"]!.AsArray().Single(s => (string?)s!["node"] == footId)!;
        Assert.Equal("pinned", (string?)placed["kind"]);
        Assert.Equal(3, (int)placed["held"]!);
        Assert.Equal(derivedName, (string?)placed["overrides"]);
        Assert.DoesNotContain(after["derived"]!.AsArray(), d => (string?)d!["node"] == footId);

        var run = Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = Results(f, new JsonObject { ["case"] = "Q-A" });
        var frame = res["frames"]!.AsArray().Select(x => x!.AsObject()).First(x => (string?)x["sourceId"] == t.Columns[0]);
        var pinnedMoment = Math.Abs((double)frame["stations"]![0]!["Mz"]!);
        Assert.True(fixedMoment > 1e-3, $"fixed moment {fixedMoment}");
        Assert.Equal(0, pinnedMoment, 5);
        var r0 = res["reactions"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["node"] == footId);
        Assert.Equal(0, (double)r0["f"]![3]!, 4);
        Assert.Equal(0, (double)r0["f"]![4]!, 4);
        Assert.Equal(0, (double)r0["f"]![5]!, 4);
    }

    [Fact]
    public void Roller_Z_holds_only_UZ_and_custom_six_degrees_of_freedom_edit_and_export()
    {
        var (f, ground, _, beamType) = SingleBeam();
        // A second beam meets the first at midspan; pinned ends hold the beam out of plane, the middle node carries the roller.
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 3, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0, ["typeId"] = beamType });
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        var mid = NodeOf(f, 3, 0);
        var z = (double)a["at"]![2]!;
        Place(f, (string)a["node"]!, "pinned");
        Place(f, (string)b["node"]!, "pinned");
        var roller = Place(f, (string)mid["node"]!, "roller");
        var sup = Supports(f)["supports"]!.AsArray().Single(s => (string?)s!["id"] == roller)!;
        Assert.Equal("roller", (string?)sup["kind"]);
        Assert.Equal(["free", "free", "held", "free", "free", "free"], sup["dofs"]!.AsArray().Select(x => (string)x!).ToArray());
        PointLoad(f, ground, 1.5, 0, z, 10);
        var run = Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        var res = Results(f, new JsonObject { ["case"] = "Q-A" });
        // The roller node is free along x and to turn; held only in Z.
        var rollerAt = res["nodes"]!.AsArray().Select(x => x!.AsObject()).Single(n => Math.Abs((double)n["at"]![0]! - 3) < 1e-4 && Math.Abs((double)n["at"]![2]! - z) < 1e-4);
        var u = V(rollerAt["d"]!.AsArray());
        Assert.Equal(0, u[2], 6);
        Assert.True(Math.Abs(u[3]) + Math.Abs(u[4]) + Math.Abs(u[5]) > 1e-9);
        var rollerId = (string)rollerAt["id"]!;
        var reaction = res["reactions"]!.AsArray().Select(x => x!.AsObject()).Single(n => (string?)n["node"] == rollerId);
        var fv = V(reaction["f"]!.AsArray());
        Assert.True(fv[2] > 1, $"roller reaction {fv[2]}");
        Assert.Equal(0, fv[0], 6);
        Assert.Equal(0, fv[1], 6);
        Assert.Equal(0, fv[3], 6);
        Assert.Equal(0, fv[4], 6);
        Assert.Equal(0, fv[5], 6);

        // Choosing Custom frees all six, then editing rows makes a vertical spring at the middle node.
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = roller, ["preset"] = "custom" });
        var freedCustom = Supports(f)["supports"]!.AsArray().Single(s => (string?)s!["id"] == roller)!;
        Assert.Equal("custom", (string?)freedCustom["kind"]);
        Assert.Equal(["free", "free", "free", "free", "free", "free"], freedCustom["dofs"]!.AsArray().Select(x => (string)x!).ToArray());
        f.Run("analysis.setNodeSupport", new JsonObject
        {
            ["id"] = roller,
            ["dofs"] = new JsonArray("free", "free", "spring", "free", "free", "free"),
            ["springs"] = new JsonArray(null, null, 2000, null, null, null),
        });
        var custom = Supports(f)["supports"]!.AsArray().Single(s => (string?)s!["id"] == roller)!;
        Assert.Equal("custom", (string?)custom["kind"]);
        Assert.Equal(2000, (double)custom["springs"]![2]!);
        var run2 = Run(f);
        Assert.True((bool)run2["ok"]!, run2.ToJsonString());
        var res2 = Results(f, new JsonObject { ["case"] = "Q-A" });
        var rz = res2["nodes"]!.AsArray().Select(x => x!.AsObject()).Single(n => (string?)n["id"] == rollerId);
        Assert.NotEqual(0, (double)rz["d"]![2]!);
    }


    [Fact]
    public void A_support_placed_at_an_anchor_resolves_the_node_under_it_and_its_host()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        var foot = NodeOf(f, 0, 0, 0);
        var id = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = foot["at"]!.DeepClone(), ["preset"] = "pinned" })!["id"]!;
        var placed = Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == id);
        Assert.Equal((string?)foot["node"], (string?)placed["node"]);
        Assert.False((bool)placed["detached"]!);
        Assert.Equal("pinned", (string?)placed["kind"]);
        Assert.False(string.IsNullOrEmpty((string?)placed["hostId"]));
        Assert.False(string.IsNullOrEmpty((string?)placed["overrides"]));
    }

    [Fact]
    public void A_detached_support_refuses_the_run_and_undo_restores_the_prior_state()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        var foot = NodeOf(f, 0, 0, 0);
        var footId = (string)foot["node"]!;
        var before = Run(f);
        Assert.True((bool)before["ok"]!, before.ToJsonString());
        var id = Place(f, footId, "fixed");
        Assert.Single(Supports(f)["supports"]!.AsArray());
        var runWith = Run(f);
        Assert.True((bool)runWith["ok"]!, runWith.ToJsonString());

        f.Session.Undo();
        Assert.Empty(Supports(f)["supports"]!.AsArray());
        var restored = Run(f);
        Assert.True((bool)restored["ok"]!);
        Assert.Equal(before["cases"]!.ToJsonString(), restored["cases"]!.ToJsonString());
        f.Session.Redo();
        Assert.Single(Supports(f)["supports"]!.AsArray());

        // Deleting every bar and the column that meet at the node leaves the support with no node within 1 cm: the run is refused, naming it.
        var s = Supports(f)["supports"]!.AsArray().Single()!;
        Assert.Equal(id, (string?)s["id"]);
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(t.Columns[0], t.Beams[0], t.Beams[3]) });
        var freed = Run(f);
        Assert.False((bool)freed["ok"]!);
        var detached = freed["detachedSupports"]!.AsArray();
        Assert.Single(detached);
        Assert.Equal((string?)s["name"], (string?)detached[0]!["name"]);
        Assert.Contains("detached", freed["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Null(freed["mechanism"]);
    }

    [Fact]
    public void JG_and_IFC_exports_follow_the_placed_support()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var node = (string)a["node"]!;
        Place(f, node, "pinned");
        var report = f.Session.Query("jg.export", new JsonObject { ["units"] = "contract" })!.AsObject();
        var doc = JsonNode.Parse(System.Text.Encoding.UTF8.GetString(Convert.FromBase64String((string)report["data"]!)))!.AsObject();
        var at = V(a["at"]!.AsArray());
        var exported = doc["nodes"]!.AsArray().Select(n => n!.AsObject()).Single(n => V(n["coordinates"]!.AsArray()).Zip(at, (x, y) => Math.Abs(x - y * 100)).All(d => d < 1e-3));
        Assert.Equal([true, true, true, false, false, false], exported["restraints"]!.AsArray().Select(x => (bool)x!).ToArray());
        Assert.Equal("pinned", (string?)exported["lapin"]!["support"]);
        Assert.Contains("placed support", (string?)exported["lapin"]!["source"]);

        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "supports.ifc", new IfcExportOptions("IFC4", Structural: true));
        var step = StepFile.Read(ms.ToArray());
        var conditions = step.OfType("IFCBOUNDARYNODECONDITION").ToList();
        Assert.Contains(conditions, c => (string?)c[0] == "pinned"
            && c[1] is StepTyped { Value: var b1 } && b1 is StepEnum { Value: "T" }
            && c[2] is StepTyped { Value: var b2 } && b2 is StepEnum { Value: "T" }
            && c[3] is StepTyped { Value: var b3 } && b3 is StepEnum { Value: "T" }
            && c[4] is StepTyped { Value: var b4 } && b4 is StepEnum { Value: "F" }
            && c[5] is StepTyped { Value: var b5 } && b5 is StepEnum { Value: "F" }
            && c[6] is StepTyped { Value: var b6 } && b6 is StepEnum { Value: "F" });
    }

    [Fact]
    public void A_placed_fixed_support_on_a_footing_keeps_the_same_results_as_the_derived_support()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        f.Run("analysis.addAreaLoad", new JsonObject { ["storeyId"] = t.First, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["value"] = 5 });
        var foot = NodeOf(f, 0, 0, 0);
        var baseline = Run(f);
        Assert.True((bool)baseline["ok"]!, baseline.ToJsonString());
        var before = Results(f, new JsonObject { ["case"] = "Q-A" });
        Place(f, (string)foot["node"]!, "fixed");
        var after = Run(f);
        Assert.True((bool)after["ok"]!, after.ToJsonString());
        var now = Results(f, new JsonObject { ["case"] = "Q-A" });
        Assert.Equal(before["reactions"]!.ToJsonString(), now["reactions"]!.ToJsonString());
        Assert.Equal(before["frames"]!.ToJsonString(), now["frames"]!.ToJsonString());
    }

    [Fact]
    public void Structured_support_fields_are_read_only_through_element_update()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        var id = Place(f, (string)a["node"]!, "pinned");
        Place(f, (string)b["node"]!, "pinned");
        var before = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        foreach (var (key, value) in new (string, JsonNode?)[] { ("at", "0,0,0"), ("appliedCondition", "free"), ("appliedCondition", new JsonObject { ["translational"] = new JsonArray(false, false, false), ["rotational"] = new JsonArray(false, false, false) }) })
        {
            var attrs = new JsonObject { [key] = value };
            Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = attrs }));
        }
        Assert.Throws<CommandException>(() => f.Run("element.update", new JsonObject { ["id"] = id, ["attrs"] = new JsonObject { ["appliedCondition"] = null } }));
        var after = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        Assert.Equal(before["at"]!.ToJsonString(), after["at"]!.ToJsonString());
        Assert.Equal(before["dofs"]!.ToJsonString(), after["dofs"]!.ToJsonString());
        Assert.Equal(before["springs"]!.ToJsonString(), after["springs"]!.ToJsonString());
        Assert.True((bool)Run(f)["ok"]!);
    }

    [Fact]
    public void Placing_with_dofs_and_no_preset_keeps_their_springs()
    {
        var (f, _, _, _) = SingleBeam();
        var a = (string)NodeOf(f, 0, 0)["node"]!;
        var id = (string)f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = a,
            ["dofs"] = new JsonArray("free", "free", "spring", "free", "free", "free"),
            ["springs"] = new JsonArray(null, null, 2000, null, null, null),
        })!["id"]!;
        var placed = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        Assert.Equal("custom", (string?)placed["kind"]);
        Assert.Equal("spring", (string?)placed["dofs"]![2]);
        Assert.Equal(2000, (double)placed["springs"]![2]!);
        Assert.Throws<CommandException>(() => f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = (string)NodeOf(f, 6, 0)["node"]!,
            ["preset"] = "pinned",
            ["dofs"] = new JsonArray("free", "free", "free", "free", "free", "free"),
        }));
        var other = (string)NodeOf(f, 6, 0)["node"]!;
        var defaultId = (string)f.Run("analysis.placeSupport", new JsonObject { ["node"] = other })!["id"]!;
        var defaulted = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == defaultId);
        Assert.Equal("pinned", (string?)defaulted["kind"]);
    }

    [Fact]
    public void Compression_only_toggles_without_changing_dofs_or_springs()
    {
        var (f, _, _, _) = SingleBeam();
        var a = (string)NodeOf(f, 0, 0)["node"]!;
        var id = (string)f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = a,
            ["dofs"] = new JsonArray("free", "free", "spring", "free", "free", "free"),
            ["springs"] = new JsonArray(null, null, 2000, null, null, null),
        })!["id"]!;
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = id, ["compressionOnly"] = true });
        var on = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        Assert.True((bool)on["compressionOnly"]!);
        Assert.Equal("spring", (string?)on["dofs"]![2]);
        Assert.Equal(2000, (double)on["springs"]![2]!);
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = id, ["compressionOnly"] = false });
        var off = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == id);
        Assert.False((bool)off["compressionOnly"]!);
        Assert.Equal("spring", (string?)off["dofs"]![2]);
        Assert.Equal(2000, (double)off["springs"]![2]!);
        Assert.Throws<CommandException>(() => f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = id, ["compressionOnly"] = "yes" }));
    }

    [Fact]
    public void Two_supports_resolving_to_one_node_refuse_the_run_and_are_reported()
    {
        var (f, ground, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        Place(f, (string)a["node"]!, "pinned");
        var second = Place(f, (string)b["node"]!, "pinned");
        PointLoad(f, ground, 3, 0, (double)a["at"]![2]!, 10);
        Assert.True((bool)Run(f)["ok"]!);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(second), ["op"] = "move", ["by"] = new JsonArray(-6, 0) });
        var supports = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).ToList();
        Assert.Equal(2, supports.Count);
        Assert.All(supports, s => Assert.True((bool)s["conflict"]!));
        var run = Run(f);
        Assert.False((bool)run["ok"]!);
        Assert.Equal(2, run["conflictingSupports"]!.AsArray().Count);
        Assert.Contains("conflict", run["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void An_all_free_support_does_not_bear_or_suppress_free_end_and_floating_diagnostics()
    {
        var (f, ground, _, beamType) = SingleBeam();
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 0, ["y1"] = 5, ["x2"] = 6, ["y2"] = 5, ["typeId"] = beamType });
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 0, 5);
        Place(f, (string)a["node"]!, "pinned");
        var free = Place(f, (string)b["node"]!, "custom");
        var report = f.Session.Query("jg.preview", [])!.AsObject();
        Assert.False((bool)report["ready"]!);
        Assert.Contains("not connected", report["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(3, (int)report["counts"]!["cantilevers"]!);
        Assert.Equal(1, (int)report["counts"]!["supports"]!);

        // Restoring an effective degree of freedom makes the support bear again: the second beam joins the supported part.
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = free, ["preset"] = "pinned" });
        var held = f.Session.Query("jg.preview", [])!.AsObject();
        Assert.DoesNotContain("not connected", held["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, (int)held["counts"]!["supports"]!);
    }

    [Fact]
    public void Compression_only_is_owned_by_the_placed_support_not_the_overridden_physical_support()
    {
        var t = AnalysisRunTests.Frame6x4();
        var f = t.F;
        AnalysisRunTests.NoShells(f);
        var footings = f.Model.OfClass(IfcClass.Footing).Select(e => e.Id).ToArray();
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(footings.Select(x => (JsonNode)x).ToArray()), ["compressionOnly"] = true });
        var baseLift = (int)Run(f)["supports"]!["compressionOnly"]!;
        Assert.True(baseLift >= 4, $"lifting {baseLift}");

        var foot = NodeOf(f, 0, 0, 0);
        var placed = Place(f, (string)foot["node"]!, "fixed");
        var placedRun = Run(f);
        Assert.True((bool)placedRun["ok"]!, placedRun.ToJsonString());
        Assert.Equal(baseLift - 1, (int)placedRun["supports"]!["compressionOnly"]!);

        // The reverse: the physical footings no longer lift, and the placed support alone sets compression only.
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(footings.Select(x => (JsonNode)x).ToArray()), ["compressionOnly"] = false });
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = placed, ["compressionOnly"] = true });
        var placedOnly = Run(f);
        Assert.True((bool)placedOnly["ok"]!, placedOnly.ToJsonString());
        Assert.Contains("compression only", placedOnly["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        f.Run("analysis.setNodeSupport", new JsonObject { ["id"] = placed, ["compressionOnly"] = false });
        var none = Run(f);
        Assert.True((bool)none["ok"]!, none.ToJsonString());
        Assert.DoesNotContain("compression only", none["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JG_readiness_requires_a_held_restraint_in_every_connected_component()
    {
        var (f, ground, _, beamType) = SingleBeam();
        // A second, disconnected beam at y = 5 carries only a spring support: internally it bears, but JG writes no spring
        // stiffness, so its component has no held restraint in the file.
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = ground, ["x1"] = 0, ["y1"] = 5, ["x2"] = 6, ["y2"] = 5, ["typeId"] = beamType });
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        Place(f, (string)a["node"]!, "pinned");
        Place(f, (string)b["node"]!, "pinned");
        var c = NodeOf(f, 0, 5);
        f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = (string)c["node"]!,
            ["dofs"] = new JsonArray("free", "free", "spring", "free", "free", "free"),
            ["springs"] = new JsonArray(null, null, 1000.0, null, null, null),
        });
        var report = f.Session.Query("jg.preview", new JsonObject { ["units"] = "si" })!.AsObject();
        Assert.False((bool)report["ready"]!);
        Assert.Contains("no held restraint", report["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void JG_reports_placed_supports_outside_the_export_scope_apart_from_detached_ones()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        Place(f, (string)a["node"]!, "pinned");
        var report = f.Session.Query("jg.preview", new JsonObject { ["kinds"] = new JsonArray("columns", "supports") })!.AsObject();
        var placed = report["placedSupports"]!.AsObject();
        Assert.Equal(1, (int)placed["outOfScope"]!);
        Assert.Equal(0, (int)placed["detached"]!);
        var warnings = report["warnings"]!.AsArray().Select(w => (string)w!).ToList();
        Assert.Contains(warnings, w => w.Contains("outside this export's scope", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(warnings, w => w.Contains("detached", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void JG_export_without_the_supports_kind_leaves_placed_restraints_out()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        Place(f, (string)a["node"]!, "pinned");
        Place(f, (string)b["node"]!, "pinned");
        var exported = f.Session.Query("jg.export", new JsonObject { ["units"] = "si", ["kinds"] = new JsonArray("beams") })!.AsObject();
        var doc = JsonNode.Parse(Encoding.UTF8.GetString(Convert.FromBase64String((string)exported["data"]!)))!.AsObject();
        Assert.All(doc["nodes"]!.AsArray(), n => Assert.Null(n!["restraints"]));
        Assert.Equal(0, (int)exported["report"]!["counts"]!["supports"]!);
    }

    [Fact]
    public void A_support_anchored_between_two_close_nodes_stays_with_its_host_when_an_export_leaves_that_host_out()
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var columnType = (string)f.Run("structure.createColumnType", new JsonObject
        {
            ["name"] = "C30x30",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.3 },
            ["material"] = Concrete,
        })!["id"]!;
        var first = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = columnType })!["id"]!;
        var second = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0.015, ["typeId"] = columnType })!["id"]!;
        f.Run("analysis.defaultCases", []);
        var placedId = (string)f.Run("analysis.placeSupport", new JsonObject { ["at"] = new JsonArray(0, 0.0075, 0), ["preset"] = "fixed" })!["id"]!;
        var placed = Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["id"] == placedId);
        var hostId = (string)placed["hostId"]!;
        Assert.Contains(hostId, new[] { first, second });

        // The host left out of the export must not move the restraint onto the other column's node within 1 cm.
        var scoped = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions(Exclude: new HashSet<string> { hostId }));
        var p = scoped.PlacedSupports.Single();
        Assert.True(p.OutOfScope);
        Assert.False(p.Detached);
        Assert.All(scoped.Nodes, n => Assert.Null(n.Placed));

        using var ms = new MemoryStream();
        var ifc = IfcExport.Write(f.Session, ms, "scoped.ifc", new IfcExportOptions("IFC4", Structural: true, Exclude: new HashSet<string> { hostId }));
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.DoesNotContain("IFCBOUNDARYNODECONDITION", text);
        // The warning is in the export's notes and warnings, never in the file's IfcStructuralAnalysisModel.
        Assert.DoesNotContain("WARNING:", text);
        Assert.Contains(ifc.Notes, n => n.Contains("outside this export's scope", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(ifc.Warnings!, n => n.Contains("outside this export's scope", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Shortening_a_beam_to_merge_its_ends_leaves_its_placed_support_detached()
    {
        var (f, _, beam, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        Place(f, (string)a["node"]!, "pinned");
        f.Run("structure.updatePath", new JsonObject { ["id"] = beam, ["x2"] = 0.005, ["y2"] = 0 });
        var placed = Supports(f)["supports"]!.AsArray().Select(s => s!.AsObject()).Single();
        Assert.True((bool)placed["detached"]!);
        var run = Run(f);
        Assert.False((bool)run["ok"]!);
        Assert.Contains("detached", run["notes"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Browser_IFC_export_reply_carries_the_placed_support_warnings_and_not_every_note()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var id = Place(f, (string)a["node"]!, "pinned");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        var frame = d.Handle("""{"id":1,"method":"project.exportIfc","params":{"binary":true,"structural":true}}""").Reply;
        var (header, buffers) = BinaryFrame.Decode(frame);
        var result = header.RootElement.GetProperty("result");
        var warnings = result.GetProperty("warnings").EnumerateArray().Select(x => x.GetString()).OfType<string>().ToList();
        Assert.Contains(warnings, n => n.Contains("detached", StringComparison.OrdinalIgnoreCase));
        // The notes about what the export did stay out of the reply a browser shows from.
        Assert.False(result.TryGetProperty("notes", out _));
        var bytes = BinaryFrame.Bytes(result.GetProperty("data"), buffers);
        var text = Encoding.UTF8.GetString(bytes);
        var model = text.Split('\n').First(l => l.Contains("IFCSTRUCTURALANALYSISMODEL", StringComparison.Ordinal));
        Assert.DoesNotContain("WARNING", model);
    }

    [Fact]
    public void A_placed_support_is_an_IfcStructuralPointConnection_whose_applied_condition_is_its_IFC_boundary_condition()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var pinned = Place(f, (string)a["node"]!, "pinned");
        var entity = f.Model.Get(pinned)!;
        Assert.Equal("IfcStructuralPointConnection", entity.Class);
        Assert.Equal("""{"translational":[true,true,true],"rotational":[false,false,false]}""", entity.Attrs["appliedCondition"]!.ToJsonString());
        var b = NodeOf(f, 6, 0);
        var sprung = (string)f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = (string)b["node"]!,
            ["dofs"] = new JsonArray("held", "held", "spring", "free", "spring", "free"),
            ["springs"] = new JsonArray(null, null, 2000, null, 500, null),
        })!["id"]!;
        Assert.Equal("""{"translational":[true,true,2000],"rotational":[false,500,false]}""", f.Model.Get(sprung)!.Attrs["appliedCondition"]!.ToJsonString());
        // Read back from the entity, not from a cache: the query reports the six states the condition says.
        var read = Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).Single(x => (string?)x["id"] == sprung);
        Assert.Equal(["held", "held", "spring", "free", "spring", "free"], read["dofs"]!.AsArray().Select(x => (string)x!).ToArray());
        Assert.Equal(2000, (double)read["springs"]![2]!);
        Assert.Equal(500, (double)read["springs"]![4]!);
    }

    [Fact]
    public void A_placed_support_follows_its_host_moved_or_turned_in_plan_and_stays_when_the_host_is_copied()
    {
        var (f, _, beam, _) = SingleBeam();
        var z = (double)NodeOf(f, 0, 0)["at"]![2]!;
        var a = Place(f, (string)NodeOf(f, 0, 0)["node"]!, "pinned");
        // Pinned at both ends: a roller at one would leave the beam free to turn about the vertical, a mechanism the run refuses.
        var b = Place(f, (string)NodeOf(f, 6, 0)["node"]!, "pinned");
        string At(double x, double y) => $"False:{x},{y},{z}";
        string[] Details() => Supports(f)["supports"]!.AsArray().Select(x => x!.AsObject()).OrderBy(x => (string)x["name"]!, StringComparer.Ordinal)
            .Select(x => $"{(bool)x["detached"]!}:{string.Join(',', x["at"]!.AsArray().Select(v => Math.Round((double)v!, 3)))}").ToArray();

        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam), ["op"] = "move", ["by"] = new JsonArray(0, 2) });
        Assert.Equal([At(0, 2), At(6, 2)], Details());
        var moved = Run(f);
        Assert.True((bool)moved["ok"]!, moved.ToJsonString());

        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam), ["op"] = "rotate", ["center"] = new JsonArray(0, 2), ["angle"] = 90 });
        Assert.Equal([At(0, 2), At(0, 8)], Details());
        var turned = Run(f);
        Assert.True((bool)turned["ok"]!, turned.ToJsonString());

        // A copy carries no support: the originals stay on their beam, which stays where it is.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam), ["op"] = "copy", ["by"] = new JsonArray(10, 0) });
        Assert.Equal([At(0, 2), At(0, 8)], Details());

        // Moved together, a support and its host move once, not twice.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam, a, b), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal([At(1, 2), At(1, 8)], Details());
    }

    [Fact]
    public void IFC_export_writes_a_spring_as_its_stiffness_in_SI_and_compression_only_in_Lapin_Intent()
    {
        var (f, _, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        f.Run("analysis.placeSupport", new JsonObject
        {
            ["node"] = (string)a["node"]!,
            ["dofs"] = new JsonArray("held", "held", "spring", "free", "spring", "free"),
            ["springs"] = new JsonArray(null, null, 2000, null, 500, null),
            ["compressionOnly"] = true,
        });
        Place(f, (string)b["node"]!, "pinned");
        using var ms = new MemoryStream();
        var ifc = IfcExport.Write(f.Session, ms, "springs.ifc", new IfcExportOptions("IFC4", Structural: true));
        var lines = Encoding.UTF8.GetString(ms.ToArray()).Split('\n');
        var conditions = lines.Where(l => l.Contains("IFCBOUNDARYNODECONDITION(", StringComparison.Ordinal)).ToList();
        // kN/m and kN·m/rad as IFC's N/m and N·m/rad; the held and free degrees of freedom stay IfcBoolean.
        var custom = Assert.Single(conditions, l => l.Contains("IFCLINEARSTIFFNESSMEASURE", StringComparison.Ordinal));
        Assert.Contains("'custom',IFCBOOLEAN(.T.),IFCBOOLEAN(.T.),IFCLINEARSTIFFNESSMEASURE(2000000.),IFCBOOLEAN(.F.),IFCROTATIONALSTIFFNESSMEASURE(500000.),IFCBOOLEAN(.F.)", custom);
        Assert.Contains(conditions, l => l.Contains("'pinned',IFCBOOLEAN(.T.),IFCBOOLEAN(.T.),IFCBOOLEAN(.T.),IFCBOOLEAN(.F.),IFCBOOLEAN(.F.),IFCBOOLEAN(.F.)", StringComparison.Ordinal));
        // The file says the stiffnesses' units: N/m and N·m/rad in its unit assignment.
        Assert.Contains(lines, l => l.Contains("IFCDERIVEDUNIT(", StringComparison.Ordinal) && l.Contains(".LINEARSTIFFNESSUNIT.", StringComparison.Ordinal));
        var rotational = Assert.Single(lines, l => l.Contains("IFCDERIVEDUNIT(", StringComparison.Ordinal) && l.Contains(".ROTATIONALSTIFFNESSUNIT.", StringComparison.Ordinal));
        var unitAssignment = Assert.Single(lines, l => l.Contains("IFCUNITASSIGNMENT(", StringComparison.Ordinal));
        Assert.Matches($"{rotational[..rotational.IndexOf('=', StringComparison.Ordinal)]}(?![0-9])", unitAssignment[(unitAssignment.IndexOf('=') + 1)..]);
        // Compression only, which an IfcBoundaryNodeCondition cannot say, rides in the support's Lapin_Intent; the pinned one has none to write.
        string IdOf(string line) => line[..line.IndexOf('=', StringComparison.Ordinal)];
        bool Refers(string line, string id) => System.Text.RegularExpressions.Regex.IsMatch(line[(line.IndexOf('=', StringComparison.Ordinal) + 1)..], $"{id}(?![0-9])");
        var flag = Assert.Single(lines, l => l.Contains("IFCPROPERTYSINGLEVALUE('compressionOnly'", StringComparison.Ordinal));
        Assert.Contains("IFCBOOLEAN(.T.)", flag);
        var intent = Assert.Single(lines, l => l.Contains("IFCPROPERTYSET(", StringComparison.Ordinal) && l.Contains("'Lapin_Intent'", StringComparison.Ordinal) && Refers(l, IdOf(flag)));
        var connection = Assert.Single(lines, l => l.Contains("IFCSTRUCTURALPOINTCONNECTION(", StringComparison.Ordinal) && Refers(l, IdOf(custom)));
        Assert.Contains(lines, l => l.Contains("IFCRELDEFINESBYPROPERTIES(", StringComparison.Ordinal) && Refers(l, IdOf(connection)) && Refers(l, IdOf(intent)));
        Assert.Empty(ifc.Warnings ?? []);
    }

    [Fact]
    public void JG_readiness_counts_only_restraints_its_file_writes_not_ground_springs()
    {
        var f = LoadCaseTests.F();
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Ground 20", ["layers"] = new JsonArray(new JsonObject { ["material"] = Concrete, ["thickness"] = 0.2, ["core"] = true }),
        })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = AnalysisRunTests.Rect(0, 0, 6, 4), ["typeId"] = slabType })!["id"]!;
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setSupport", new JsonObject { ["ids"] = new JsonArray(slab), ["winkler"] = 20000 });
        // The slab rests on Winkler's bed internally, but the JG file has no spring stiffness and its node restraints stay null.
        var report = f.Session.Query("jg.preview", [])!.AsObject();
        Assert.Equal(0, (int)report["counts"]!["supports"]!);
        Assert.False((bool)report["ready"]!);
        Assert.Contains("No node is restrained", report["warnings"]!.ToJsonString());
    }

    [Fact]
    public void Export_diagnostics_name_conflicting_and_detached_placed_supports()
    {
        var (f, ground, _, _) = SingleBeam();
        var a = NodeOf(f, 0, 0);
        var b = NodeOf(f, 6, 0);
        Place(f, (string)a["node"]!, "pinned");
        var second = Place(f, (string)b["node"]!, "pinned");
        PointLoad(f, ground, 3, 0, (double)a["at"]![2]!, 10);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(second), ["op"] = "move", ["by"] = new JsonArray(-6, 0) });

        var report = f.Session.Query("jg.preview", [])!.AsObject();
        Assert.False((bool)report["ready"]!);
        Assert.Contains("in conflict", report["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        var exported = f.Session.Query("jg.export", new JsonObject { ["units"] = "contract" })!.AsObject();
        Assert.False((bool)exported["report"]!["ready"]!);
        Assert.Contains("in conflict", exported["report"]!["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);

        using (var ms = new MemoryStream())
        {
            var ifc = IfcExport.Write(f.Session, ms, "conflicts.ifc", new IfcExportOptions("IFC4", Structural: true));
            Assert.Contains(ifc.Notes, n => n.Contains("in conflict", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ifc.Warnings!, n => n.Contains("in conflict", StringComparison.OrdinalIgnoreCase));
            var model = Encoding.UTF8.GetString(ms.ToArray()).Split('\n').First(l => l.Contains("IFCSTRUCTURALANALYSISMODEL", StringComparison.Ordinal));
            Assert.DoesNotContain("WARNING", model);
        }

        // Detaching one support is reported by both handoffs too: move it off the beam, beyond the node tolerance.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(second), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        var detachedReport = f.Session.Query("jg.preview", [])!.AsObject();
        Assert.False((bool)detachedReport["ready"]!);
        Assert.Equal(1, (int)detachedReport["placedSupports"]!["detached"]!);
        Assert.Equal(0, (int)detachedReport["placedSupports"]!["outOfScope"]!);
        Assert.Contains("detached", detachedReport["warnings"]!.ToJsonString(), StringComparison.OrdinalIgnoreCase);
        using (var ms = new MemoryStream())
        {
            var ifc = IfcExport.Write(f.Session, ms, "detached.ifc", new IfcExportOptions("IFC4", Structural: true));
            Assert.Contains(ifc.Notes, n => n.Contains("detached", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(ifc.Warnings!, n => n.Contains("detached", StringComparison.OrdinalIgnoreCase));
            var model = Encoding.UTF8.GetString(ms.ToArray()).Split('\n').First(l => l.Contains("IFCSTRUCTURALANALYSISMODEL", StringComparison.Ordinal));
            Assert.DoesNotContain("WARNING", model);
        }
    }
}
