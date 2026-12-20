using System.Text.Json.Nodes;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// LAPI-129 slices 1 and 2, the educational switches of the Structure tab: the plane (2D) analysis, which holds the out-of-plane
/// freedoms of every node so a lone beam with a pin and a roller solves (6 m, 10 kN/m: Mmax = qL²/8 = 45.0 kNm at 3 m, reactions
/// 30 + 30 kN), and neglecting shear deformation, which gives Euler–Bernoulli's deflection 5qL⁴/384EI = 1.6364 mm where
/// Timoshenko's with shear gives 1.6625 mm; the options read back and are one undo step each. The textbook values are typed here,
/// the engine's results are compared with them.
/// </summary>
public class EducationalPlaneShearTests
{
    const string C30 = "Concrete C30/37";
    /// <summary>C30/37's E (33 GPa, EN 1992-1-1 Table 3.1), a 300 × 500 section's I = bh³/12 (m⁴), 10 kN/m, 6 m.</summary>
    const double E33 = 33e6, Q = 10, L = 6;
    static readonly double I = 0.3 * Math.Pow(0.5, 3) / 12;
    /// <summary>The textbook deflection at midspan in mm: 5qL⁴/384EI, Euler–Bernoulli (no shear).</summary>
    const double TextbookMm = 1.6364;
    /// <summary>What the engine gives with shear on, Timoshenko's: 1.6 % more, the shear's share of a short, stout beam (docs/plan-fem.md §9).</summary>
    const double ShearMm = 1.6625;

    static Fixture LoneBeam()
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B30x50",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 },
            ["material"] = C30,
        })!["id"]!;
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = L, ["y2"] = 0, ["typeId"] = beamType });
        f.Run("analysis.defaultCases", []);
        // A load is mapped to a beam at its level: the beam's own height, read from its analysis node.
        var z = (double)f.Session.Query("analysis.supports", [])!.AsObject()["nodes"]!.AsArray().First()!.AsObject()["at"]![2]!;
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(L, 0), ["z"] = z, ["value"] = Q,
            ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
        });
        return f;
    }

    static JsonObject Run(Fixture f) => f.Session.Query("analysis.run", [])!.AsObject();
    static JsonObject Results(Fixture f) => f.Session.Query("analysis.results", new JsonObject { ["case"] = "Q-A" })!.AsObject();

    /// <summary>A pin at one end and a roller at the other, both on the beam's ends.</summary>
    static void PinAndRoller(Fixture f)
    {
        var nodes = f.Session.Query("analysis.supports", [])!.AsObject()["nodes"]!.AsArray().Select(n => n!.AsObject()).ToList();
        string At(double x) => (string)nodes.Single(n => Math.Abs((double)n["at"]![0]! - x) < 1e-4)["node"]!;
        f.Run("analysis.placeSupport", new JsonObject { ["node"] = At(0), ["preset"] = "pinned" });
        f.Run("analysis.placeSupport", new JsonObject { ["node"] = At(L), ["preset"] = "roller" });
    }

    static double MidspanDeflectionMm(JsonObject results)
    {
        var beam = results["frames"]!.AsArray().Select(x => x!.AsObject()).Single();
        return Math.Abs((double)beam["deflection"]!["max"]!) * 1000;
    }

    [Fact]
    public void Without_plane_mode_a_lone_beam_on_a_pin_and_a_roller_is_a_mechanism()
    {
        var f = LoneBeam();
        PinAndRoller(f);
        var run = Run(f);
        Assert.False((bool)run["ok"]!, run.ToJsonString());
        // The mechanism is named: a refusal for any other reason would not say where.
        Assert.NotNull(run["mechanism"]);
    }

    [Fact]
    public void Plane_mode_lets_a_lone_beam_on_a_pin_and_a_roller_solve_to_the_textbook_moment_and_reactions()
    {
        var f = LoneBeam();
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        PinAndRoller(f);
        var run = Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());

        var res = Results(f);
        // qL²/8 = 10 · 6² / 8 = 45.0 kNm at midspan, 3 m from the pin.
        var mz = res["frames"]!.AsArray().Single()!["extremes"]!["Mz"]!;
        Assert.Equal(10 * L * L / 8.0, Math.Abs((double)mz["max"]!), 2);
        Assert.Equal(L / 2.0, (double)mz["xMax"]!, 6);
        // Each support takes half the load: qL/2 = 30 kN.
        var reactions = res["reactions"]!.AsArray().Select(r => r!.AsObject()).ToList();
        Assert.Equal(2, reactions.Count);
        foreach (var r in reactions) Assert.Equal(Q * L / 2.0, (double)r["f"]![2]!, 6);
        Assert.Equal(Q * L, reactions.Sum(r => (double)r["f"]![2]!), 6);
    }

    /// <summary>Two bars meeting at the middle, 3 m each, under one line load along both: a joint with no support between the pin and the roller.</summary>
    static Fixture TwoSpans()
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B30x50",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 },
            ["material"] = C30,
        })!["id"]!;
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = L / 2, ["y2"] = 0, ["typeId"] = beamType });
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = L / 2, ["y1"] = 0, ["x2"] = L, ["y2"] = 0, ["typeId"] = beamType });
        f.Run("analysis.defaultCases", []);
        var z = (double)f.Session.Query("analysis.supports", [])!.AsObject()["nodes"]!.AsArray().First()!.AsObject()["at"]![2]!;
        f.Run("analysis.addLineLoad", new JsonObject
        {
            ["storeyId"] = f.Storey, ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(L, 0), ["z"] = z, ["value"] = Q,
            ["caseId"] = LoadCaseTests.IdOf(f, "Q-A"),
        });
        return f;
    }

    [Fact]
    public void Plane_mode_lists_a_reaction_only_at_each_support_when_a_joint_between_two_bars_has_none()
    {
        var f = TwoSpans();
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        PinAndRoller(f);
        var run = Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        // The middle joint is held by the plane only, so it lists no reaction: the old listing gave it a zero row too.
        var reactions = Results(f)["reactions"]!.AsArray().Select(r => r!.AsObject()).ToList();
        Assert.Equal(2, reactions.Count);
        Assert.Equal(Q * L, reactions.Sum(r => (double)r["f"]![2]!), 6);
    }

    [Fact]
    public void Shear_on_is_the_default_and_neglecting_it_gives_the_textbook_deflection()
    {
        var f = LoneBeam();
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        PinAndRoller(f);
        Assert.True((bool)Run(f)["ok"]!);
        var shear = MidspanDeflectionMm(Results(f));
        // Shear on is the default: the solver keeps Timoshenko's shear, as before.
        Assert.InRange(shear, ShearMm - 0.0005, ShearMm + 0.0005);

        f.Run("analysis.setOptions", new JsonObject { ["neglectShear"] = true });
        Assert.True((bool)Run(f)["ok"]!);
        var euler = MidspanDeflectionMm(Results(f));
        // 5qL⁴/384EI, with E = 33 GPa and I = 300 × 500³ / 12 mm⁴; the textbook value, typed here.
        var expected = 5 * Q * Math.Pow(L, 4) / (384 * E33 * I) * 1000;
        Assert.Equal(TextbookMm, euler, 4);
        Assert.Equal(TextbookMm, expected, 4);
        Assert.True(shear > euler);
    }

    [Fact]
    public void The_educational_options_default_off_read_back_and_refuse_a_value_that_is_not_true_or_false()
    {
        var f = LoneBeam();
        var defaults = f.Session.Query("analysis.options", [])!.AsObject();
        Assert.False((bool)defaults["planeMode"]!);
        Assert.False((bool)defaults["neglectShear"]!);

        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true, ["neglectShear"] = true });
        var set = f.Session.Query("analysis.options", [])!.AsObject();
        Assert.True((bool)set["planeMode"]!);
        Assert.True((bool)set["neglectShear"]!);
        // One undo step takes both back, and the redo puts them again.
        f.Session.Undo();
        var undone = f.Session.Query("analysis.options", [])!.AsObject();
        Assert.False((bool)undone["planeMode"]!);
        Assert.False((bool)undone["neglectShear"]!);
        f.Session.Redo();
        Assert.True((bool)f.Session.Query("analysis.options", [])!.AsObject()["planeMode"]!);

        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = null, ["neglectShear"] = null });
        var cleared = f.Session.Query("analysis.options", [])!.AsObject();
        Assert.False((bool)cleared["planeMode"]!);
        Assert.False((bool)cleared["neglectShear"]!);

        Assert.Throws<CommandException>(() => f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = "yes" }));
    }

    /// <summary>A bar along y is outside the x–z plane: plane mode refuses it by name, rather than analysing it as fixed at both ends.</summary>
    [Fact]
    public void Plane_mode_refuses_a_bar_whose_ends_differ_in_y()
    {
        var f = LoadCaseTests.F();
        f.Run("analysis.setOptions", new JsonObject { ["shells"] = "none" });
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B30x50",
            ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 },
            ["material"] = C30,
        })!["id"]!;
        f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 0, ["y2"] = L, ["typeId"] = beamType });
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        var run = Run(f);
        Assert.False((bool)run["ok"]!, run.ToJsonString());
        var refused = run["refused"]!.AsArray().Select(r => r!.AsObject()).Single();
        Assert.Contains("x–z plane", (string?)refused["reason"]);
    }

    /// <summary>
    /// The design checks read a support from the supports alone: a cantilever column (fixed foot, free head) keeps its k = 2.0 with
    /// plane mode on, so its buckling lengths are 2h about both axes as without it (DesignRunTests' IPE 300 column).
    /// </summary>
    [Fact]
    public void Plane_mode_keeps_a_cantilever_columns_end_factors_in_the_design_checks()
    {
        var f = LoadCaseTests.F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        var col = (string)f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type })!["id"]!;
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var frame = Assert.Single(AnalysisRun.Of(f.Session.Reader).Problem.Model.Frames);
        var h = frame.J.At.Z - frame.I.At.Z;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 50, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 5, ["direction"] = "+x", ["caseId"] = LoadCaseTests.IdOf(f, "W") });
        double Lcr(string axis)
        {
            var member = f.Session.Query("analysis.check", new JsonObject { ["id"] = col })!.AsObject()["members"]!.AsArray()[0]!.AsObject();
            var buckling = member["checks"]!.AsArray().Select(c => c!.AsObject()).Single(c => (string?)c["key"] == "steel.buckling");
            return (double)buckling["values"]!.AsArray().Single(v => (string?)v!["name"] == axis)!["value"]!;
        }
        Assert.Equal(2 * h, Lcr("Lcr,y"), 3);
        Assert.Equal(2 * h, Lcr("Lcr,z"), 3);
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        Assert.True((bool)Run(f)["ok"]!);
        Assert.Equal(2 * h, Lcr("Lcr,y"), 3);
        Assert.Equal(2 * h, Lcr("Lcr,z"), 3);
    }

    /// <summary>
    /// Plane (2D) has no Y motion, so the seismic analysis does not run in it: the modal result is absent and the note says why,
    /// rather than a Y drift that passes with nothing checked.
    /// </summary>
    [Fact]
    public void Plane_mode_does_not_run_the_seismic_analysis_and_says_why()
    {
        var f = LoneBeam();
        PinAndRoller(f);
        f.Run("analysis.setSeismic", new JsonObject { ["ag"] = 0.30, ["tc"] = 0.7, ["q"] = 1 });
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true });
        var modal = f.Session.Query("analysis.modal", [])!.ToJsonString();
        Assert.Contains("does not run in Plane (2D) mode", modal);
        Assert.DoesNotContain("\"modes\":[{", modal);
    }

    /// <summary>
    /// With the imperfections on, a column in the x–z plane takes its ±X variants only: a ±Y variant would load it out of the plane,
    /// so the note says the combination is solved twice and names the one direction.
    /// </summary>
    [Fact]
    public void Plane_mode_runs_only_the_x_imperfection_variants_of_a_column()
    {
        var f = LoadCaseTests.F();
        var type = (string)f.Run("structure.createColumnType", new JsonObject { ["section"] = "IPE 300", ["material"] = "S355" })!["id"]!;
        f.Run("structure.addColumn", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0, ["typeId"] = type });
        f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 0, ["y"] = 0 });
        f.Run("analysis.defaultCases", []);
        var frame = Assert.Single(AnalysisRun.Of(f.Session.Reader).Problem.Model.Frames);
        var h = frame.J.At.Z - frame.I.At.Z;
        f.Run("analysis.addPointLoad", new JsonObject { ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0), ["z"] = h, ["value"] = 500, ["caseId"] = LoadCaseTests.IdOf(f, "Q-A") });
        f.Run("analysis.setOptions", new JsonObject { ["planeMode"] = true, ["secondOrder"] = true });
        Assert.True((bool)Run(f)["ok"]!, Run(f).ToJsonString());
        var rows = Run(f)["nonlinear"]!["combinations"]!.AsArray().Select(r => r!.AsObject()).Where(r => r["variants"] != null).ToList();
        Assert.NotEmpty(rows);
        foreach (var r in rows)
            Assert.Equal(["+X", "-X"], r["variants"]!.AsArray().Select(v => (string)v!["variant"]!).ToArray());
        Assert.Contains(Run(f)["notes"]!.AsArray(), n => ((string?)n)!.Contains("twice, ±X only"));
    }

    /// <summary>
    /// With plane mode off, a node no bar uses takes the load put on it and lists its reaction, so the run balances. The layout holds
    /// all six freedoms of such a node; only a plane hold is kept out of its reaction (LAPI-129), never the layout's own.
    /// </summary>
    [Fact]
    public void Default_mode_lists_the_reaction_at_an_unused_node_that_takes_a_load_and_balances()
    {
        var p = new FrameProblem();
        bool[] fixedEnd = [true, true, true, true, true, true];
        var a = p.AddNode(new Vec3(0, 0, 0), "A", fixedEnd);
        var b = p.AddNode(new Vec3(6, 0, 0), "B", fixedEnd);
        var u = p.AddNode(new Vec3(3, 3, 0), "U", [false, false, true, false, false, false]);
        p.Elements.Add(new FrameElement
        {
            Id = "beam", I = a, J = b, Local2 = new Vec3(0, 1, 0), E = E33, G = E33 / 2.4, A = 0.15,
            I22 = 0.3 * Math.Pow(0.5, 3) / 12, I33 = I, Jt = 0.0025,
        });
        var c = new CaseLoads("P");
        c.AddNodal(u, new Vec3(5, 0, 0));
        p.Cases.Add(c);
        var solution = FrameSolver.Solve(p);
        Assert.True(solution.Ok, solution.Refused ?? solution.Mechanism?.ToString());
        var result = solution.Cases[0];
        Assert.True(result.Reactions.ContainsKey(u), "the unused node's reaction is listed");
        Assert.True(result.Balance < 1e-9, $"the reactions balance the load, balance {result.Balance}");
    }
}
