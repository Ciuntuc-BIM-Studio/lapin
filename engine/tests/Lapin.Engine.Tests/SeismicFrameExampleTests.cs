using System.Text.Json.Nodes;
using Lapin.Model;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// The worked seismic example, pinned: the project in docs/examples/seismic-frame (seismic-frame.lapin) and the video
/// tutorial "Seismic analysis: concrete frames" (lapin-film, themes/structural-analysis-3.mjs), built here by the same
/// commands. A three-storey reinforced concrete frame on a 5 m grid, 3 × 2 bays (15 × 10 m): columns 45×45, beams 30×50,
/// 15 cm slabs as shells, C25/30 at 2500 kg/m³, on pad footings; the default cases; P100-1/2013 with ag 0.3 g, TC 1.6 s,
/// importance class II, q 6.75 (5 αu/α1, a DCH multi-bay frame), the rest default (CQC, the 30 % rule, accidental torsion
/// 0.05, concrete cracked at 0.5, no imposed diaphragm, a 0.5 m mesh). The numbers were measured on an arm64 Mac (Debug,
/// 08.12.2026) and are compared within tolerances that hold on x64: periods 10⁻³, masses 10⁻⁴, shears and drifts 10⁻³
/// relative, utilisations ±0.005. Modes 1 and 2 are not a tie (the plan is 15 × 10 m), so their directions are compared.
/// </summary>
public class SeismicFrameExampleTests(ITestOutputHelper output)
{
    static JsonObject Q(Fixture f, string name, JsonObject? a = null) => f.Session.Query($"analysis.{name}", a ?? [])!.AsObject();

    static void Near(double expected, double actual, double rel, string what) =>
        Assert.True(Math.Abs(actual - expected) <= rel * Math.Abs(expected), $"{what}: expected {expected} ± {rel:0.#####} rel, got {actual}");

    static double D(JsonNode? n) => (double)n!;

    const double Bay = 5, Edge = 0.225;

    /// <summary>The film's frame: a new project's storeys kept and set to the frame's levels, the Second floor and the Roof made.</summary>
    static Fixture Build()
    {
        var f = LoadCaseTests.F();
        f.Session.New();
        string Level(string name, double elevation, double height)
        {
            var s = f.Model.OfClass(IfcClass.BuildingStorey).FirstOrDefault(x => x.Name == name);
            if (s == null) return (string)f.Run("storey.create", new JsonObject { ["name"] = name, ["elevation"] = elevation, ["height"] = height })!["id"]!;
            f.Run("storey.update", new JsonObject { ["id"] = s.Id, ["elevation"] = elevation, ["height"] = height });
            return s.Id;
        }
        var ground = Level("Ground floor", 0, 3);
        string[] storeys = [ground, Level("First floor", 3, 3), Level("Second floor", 6, 3)];
        var roof = Level("Roof", 9, 0.5);
        var c = AnalysisRunTests.Concrete;
        var colT = (string)f.Run("structure.createColumnType", new JsonObject { ["name"] = "C45x45", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.45, ["depth"] = 0.45 }, ["material"] = c })!["id"]!;
        var beamT = (string)f.Run("structure.createBeamType", new JsonObject { ["name"] = "B30x50", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.5 }, ["material"] = c })!["id"]!;
        var slabT = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Slab 15", ["layers"] = new JsonArray(new JsonObject { ["material"] = c, ["thickness"] = 0.15, ["core"] = true }),
        })!["id"]!;
        f.Run("material.setData", new JsonObject
        {
            ["id"] = f.Model.OfClass(IfcClass.Material).First(m => m.Name == c).Id,
            ["params"] = new JsonArray(new JsonObject { ["pset"] = "Pset_MaterialCommon", ["name"] = "MassDensity", ["value"] = 2500 }),
        });
        var grid = new List<(double X, double Y)>();
        for (var j = 0; j <= 2; j++) for (var i = 0; i <= 3; i++) grid.Add((i * Bay, j * Bay));
        void Beam(string s, double x1, double y1, double x2, double y2) =>
            f.Run("structure.addBeam", new JsonObject { ["storeyId"] = s, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["typeId"] = beamT });
        foreach (var s in storeys)
        {
            foreach (var (x, y) in grid) f.Run("structure.addColumn", new JsonObject { ["storeyId"] = s, ["x"] = x, ["y"] = y, ["typeId"] = colT });
            for (var j = 0; j <= 2; j++) for (var i = 0; i < 3; i++) Beam(s, i * Bay, j * Bay, (i + 1) * Bay, j * Bay);
            for (var i = 0; i <= 3; i++) for (var j = 0; j < 2; j++) Beam(s, i * Bay, j * Bay, i * Bay, (j + 1) * Bay);
        }
        foreach (var s in storeys.Skip(1).Append(roof))
            f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = s, ["points"] = AnalysisRunTests.Rect(-Edge, -Edge, 3 * Bay + Edge, 2 * Bay + Edge), ["typeId"] = slabT });
        foreach (var (x, y) in grid) f.Run("structure.addPadFooting", new JsonObject { ["storeyId"] = ground, ["x"] = x, ["y"] = y });
        Assert.Equal(36, f.Model.OfClass(IfcClass.Column).Count());
        Assert.Equal(51, f.Model.OfClass(IfcClass.Beam).Count());
        Assert.Equal(3, f.Model.OfClass(IfcClass.Slab).Count());
        f.Run("analysis.defaultCases", []);
        f.Run("analysis.setSeismic", new JsonObject { ["code"] = "P100-1/2013", ["ag"] = 0.3, ["tc"] = 1.6, ["importance"] = "II", ["q"] = 6.75 });
        return f;
    }

    [Fact]
    public void The_three_storey_concrete_frame_keeps_its_modes_shears_drifts_and_checks()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var f = Build();

        // The static run: the three slabs meshed at 0.5 m, every case balanced.
        var run = AnalysisRunTests.Run(f);
        Assert.True((bool)run["ok"]!, run.ToJsonString());
        Assert.Equal(1800, (int)run["shells"]!["quads"]!);
        Assert.Equal(1800, (int)run["shells"]!["elements"]!);
        Assert.All(run["cases"]!.AsArray(), c => Assert.True((bool)c!["balanced"]!, c.ToJsonString()));

        // The modes.
        var modal = Q(f, "modal");
        Assert.True((bool)modal["ok"]!, modal.ToJsonString());
        Assert.True((bool)modal["reached"]!);
        Near(309.7097, D(modal["totalMass"]![0]), 1e-4, "total mass");
        Near(8.8847, D(modal["supportMass"]), 1e-4, "mass on the supports");
        var modes = modal["modes"]!.AsArray().Select(x => x!.AsObject()).ToList();
        foreach (var m in modes) Assert.Equal(1, D(m["rayleigh"]), 6);
        double[] periods = [0.385136, 0.377716, 0.320538, 0.123257, 0.121592];
        for (var i = 0; i < periods.Length; i++) Near(periods[i], D(modes[i]["T"]), 1e-3, $"mode {i + 1} T");
        // Mode 1 sways along Y (the short side), mode 2 along X, mode 3 twists: no translational mass.
        Near(0.85448, D(modes[0]["ratio"]![1]), 1e-3, "mode 1 Y ratio");
        Assert.True(D(modes[0]["ratio"]![0]) < 1e-3, modes[0].ToJsonString());
        Near(0.85706, D(modes[1]["ratio"]![0]), 1e-3, "mode 2 X ratio");
        Assert.True(D(modes[1]["ratio"]![1]) < 1e-3, modes[1].ToJsonString());
        Assert.True(D(modes[2]["ratio"]![0]) < 1e-3 && D(modes[2]["ratio"]![1]) < 1e-3, modes[2].ToJsonString());

        // The base shear by CQC and the lateral-force method's for comparison.
        var seismic = Q(f, "seismic");
        Assert.True((bool)seismic["ok"]!, seismic.ToJsonString());
        Near(361.3, D(seismic["base"]![0]), 1e-3, "base shear X");
        Near(360.546, D(seismic["base"]![1]), 1e-3, "base shear Y");
        Near(344.218, D(seismic["equivalent"]![0]), 1e-3, "lateral force X");
        Near(344.218, D(seismic["equivalent"]![1]), 1e-3, "lateral force Y");

        // The storeys: mass, SLS drifts, θ (below 0.1: P-Δ neglected).
        var storeys = seismic["storeys"]!.AsArray().Select(x => x!.AsObject()).ToDictionary(x => (string)x["name"]!);
        (string Name, double Mass, double SlsX, double SlsY)[] expected =
        [
            ("Ground floor", 106.122, 0.0066166, 0.0067902),
            ("First floor", 106.35, 0.0084763, 0.0088368),
            ("Second floor", 97.238, 0.0055581, 0.0058531),
        ];
        foreach (var e in expected)
        {
            var s = storeys[e.Name];
            Near(e.Mass, D(s["mass"]), 1e-4, $"{e.Name} mass");
            Near(e.SlsX, D(s["sls"]![0]), 1e-3, $"{e.Name} SLS drift X");
            Near(e.SlsY, D(s["sls"]![1]), 1e-3, $"{e.Name} SLS drift Y");
            Assert.True((bool)s["slsOk"]! && (bool)s["ulsOk"]!, s.ToJsonString());
        }
        var theta = storeys.Values.SelectMany(s => s["theta"]!.AsArray().Select(D)).Max();
        Near(0.04016, theta, 1e-3, "θ max");

        // EN 1992 checks with the seismic combination: the columns governed by axial force and biaxial bending under G1 + AEd.
        var checks = Q(f, "checks");
        Assert.True((bool)checks["ok"]!, checks.ToJsonString());
        var members = checks["members"]!.AsArray().Select(x => x!.AsObject()).ToList();
        var columns = members.Where(x => (string?)x["kind"] == "column").OrderByDescending(x => D(x["utilisation"])).ToList();
        var beams = members.Where(x => (string?)x["kind"] == "beam").OrderByDescending(x => D(x["utilisation"])).ToList();
        Assert.Equal(36, columns.Count);
        Assert.Equal(51, beams.Count);
        Assert.InRange(D(columns[0]["utilisation"]), 0.175 - 0.005, 0.175 + 0.005);
        Assert.Equal("Axial force and biaxial bending", (string?)columns[0]["governing"]!["name"]);
        Assert.Equal("G1 + AEd", (string?)columns[0]["governing"]!["combinationName"]);
        // The slabs twist the beams, so torsion with shear (EN 1992-1-1 6.3.2, eq. 6.29) governs them: the row's TEd and VEd against
        // 30 × 50's TRd,max = 70.70 kN·m and VRd,max = 551.6 kN at cot θ = 1 in C25/30, worked by hand in Ec2TorsionTests.
        Assert.InRange(D(beams[0]["utilisation"]), 0.196 - 0.005, 0.196 + 0.005);
        Assert.Equal("Torsion", (string?)beams[0]["governing"]!["name"]);
        var worstBeam = Q(f, "check", new JsonObject { ["id"] = (string)beams[0]["id"]! })["members"]!.AsArray().Single(m => (string?)m!["id"] == (string?)beams[0]["id"])!;
        var torsion = worstBeam["checks"]!.AsArray().Single(c => (string?)c!["key"] == "concrete.torsion")!;
        double Shown(string name) => D(torsion["values"]!.AsArray().Single(v => (string?)v!["name"] == name)!["value"]);
        Assert.Equal(Shown("TEd") / 70.697 + Shown("VEd") / 551.61, D(beams[0]["utilisation"]), 1e-3);
        output.WriteLine($"columns max {D(columns[0]["utilisation"]):0.###} {(string?)columns[0]["governing"]!["name"]} ({(string?)columns[0]["governing"]!["combinationName"]}); " +
            $"beams max {D(beams[0]["utilisation"]):0.###} {(string?)beams[0]["governing"]!["name"]} ({(string?)beams[0]["governing"]!["combinationName"]})");

        // The slabs sit on beams on every grid line: a beam-and-slab floor, not a flat slab, so no punching check at any of the twelve
        // columns of each (6.4 is for slabs on columns; the beams carry the slab's load to them), and each slab's note says why.
        var slabs = checks["surfaces"]!.AsArray().Select(x => x!.AsObject()).Where(x => (string?)x["kind"] == "slab").ToList();
        Assert.Equal(3, slabs.Count);
        foreach (var summary in slabs)
        {
            var s = Q(f, "check", new JsonObject { ["id"] = (string)summary["sourceId"]! })["surfaces"]!.AsArray()[0]!.AsObject();
            var lines = s["checks"]!.AsArray().Select(c => c!.AsObject()).ToList();
            Assert.DoesNotContain(lines, c => ((string?)c["key"])?.StartsWith("concrete.punching") == true);
            // All of one type, so each is named on its own by its node: the note says which twelve, and why.
            var left = (string)s["notes"]!.AsArray().Single(n => ((string?)n)!.StartsWith("Punching (6.4) is not checked at 12 columns ("))!;
            Assert.StartsWith("Punching (6.4) is not checked at 12 columns (C45x45 · node N", left);
            Assert.Contains("): beams frame into the column, so the slab is not a flat slab there", left);
            var worst = lines.OrderByDescending(c => D(c["utilisation"])).First();
            output.WriteLine($"slab {(string?)s["name"]}: max {D(s["utilisation"]):0.###}, {(string?)worst["name"]} {D(worst["utilisation"]):0.###} ({(string?)worst["combinationName"]})");
        }
        // What governs them then is the one-way shear off the beams' lines, under G1 + AEd.
        Assert.InRange(slabs.Max(s => D(s["utilisation"])), 0.263 - 0.005, 0.263 + 0.005);
        output.WriteLine($"{sw.ElapsedMilliseconds} ms; modal {D(modal["ms"]):0} ms, {(int)modal["dofs"]!} dofs");
    }
}
