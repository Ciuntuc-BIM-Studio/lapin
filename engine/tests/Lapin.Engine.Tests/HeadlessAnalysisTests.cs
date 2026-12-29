using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// A headless job (docs/headless-run.md) solves a frame as the session does: a 24 m beam (two
/// 12 m beams of 400 × 600 mm, Concrete C30/37, pinned at 6 m and 18 m, 6 kN/m along the whole length) run once through the job's
/// guest dispatcher and once on the session directly reads the same displacements. The job that read zero had one mistake: a load's
/// <c>z</c> is its height above its storey, not an elevation of the project.
/// </summary>
public class HeadlessAnalysisTests
{
    static Session NewSession()
    {
        ILapinModule[] use = [new ArchitectureModule(), new StructureModule(), new AnalysisModule()];
        return new Session(ModuleCatalog.Create(use), new ProductManifest("test", "Test", ["core", .. use.Select(m => m.Id)]));
    }

    static JsonObject Step(string method, JsonObject p) => new() { ["method"] = method, ["params"] = p };
    static JsonObject Exec(string command, JsonObject args) => Step("doc.execute", new JsonObject { ["command"] = command, ["args"] = args });
    static JsonObject Ask(string query, JsonObject? args = null) => Step("doc.query", new JsonObject { ["name"] = query, ["args"] = args ?? [] });
    static JsonObject From(int step, string path) => new() { ["$step"] = step, ["path"] = path };

    const int Results = 10, Run = 11;

    /// <summary>
    /// The beam's steps, one list for both ways of running them. The storey is made at 3 m and 3 m high, so a beam's axis lies 2.7 m
    /// above it (its top at the storey's top, 0.3 m above its axis): that is the load's <paramref name="loadHeight"/> when it is
    /// right. The supports take the elevation of the node they stand on from the model, so the steps do not depend on where a new
    /// project puts its storeys.
    /// </summary>
    static JsonArray Steps(double loadHeight)
    {
        var pin = new JsonArray("held", "held", "held", "held", "free", "free");
        JsonObject Beam(double x1, double x2) => new() { ["storeyId"] = From(0, "id"), ["x1"] = x1, ["y1"] = 0, ["x2"] = x2, ["y2"] = 0, ["typeId"] = From(1, "id") };
        JsonObject Support(double x) => new() { ["at"] = new JsonArray(x, 0, From(6, "nodes.0.at.2")), ["dofs"] = pin.DeepClone() };
        JsonObject g1() => From(4, "ids.0");
        return
        [
            Exec("storey.create", new JsonObject { ["name"] = "Ground floor", ["elevation"] = 3, ["height"] = 3 }),
            Exec("structure.createBeamType", new JsonObject { ["name"] = "B40x60", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.4, ["depth"] = 0.6 }, ["material"] = "Concrete C30/37" }),
            Exec("structure.addBeam", Beam(0, 12)),
            Exec("structure.addBeam", Beam(12, 24)),
            Exec("analysis.defaultCases", []),
            Exec("analysis.setOptions", new JsonObject { ["shells"] = "none" }),
            Ask("analysis.supports"),
            Exec("analysis.placeSupport", Support(6)),
            Exec("analysis.placeSupport", Support(18)),
            Exec("analysis.addLineLoad", new JsonObject
            {
                ["storeyId"] = From(0, "id"), ["a"] = new JsonArray(0, 0), ["b"] = new JsonArray(24, 0), ["z"] = loadHeight, ["value"] = 6, ["caseId"] = g1(),
            }),
            Ask("analysis.results", new JsonObject { ["case"] = g1() }),
            Ask("analysis.run"),
        ];
    }

    /// <summary>The steps run on the session itself, each step's params taking earlier answers as a job's do: the answer of each step.</summary>
    static List<JsonNode?> OnSession(Session session, JsonArray steps)
    {
        var answers = new List<JsonNode?>();
        foreach (var step in steps)
        {
            var p = (JsonObject)HeadlessRun.Resolve(step!["params"], answers, new HashSet<int>())!;
            if ((string?)step["method"] == "doc.execute")
            {
                session.Execute((string)p["command"]!, (JsonObject)p["args"]!, out var result);
                answers.Add(result);
            }
            else answers.Add(session.Query((string)p["name"]!, (JsonObject)p["args"]!));
        }
        return answers;
    }

    static async Task<List<JsonNode?>> AsJob(JsonArray steps)
    {
        var answer = await HeadlessRun.Run(NewSession(), PackageFiles.Create(), new JsonObject { ["steps"] = steps });
        Assert.True((bool)answer["ok"]!, answer.ToJsonString());
        var list = answer["steps"]!.AsArray().ToList();
        Assert.All(list, s => Assert.Null(s!["error"]));
        return list.Select(s => s!["result"]).ToList();
    }

    /// <summary>The vertical displacement in mm of the node at <paramref name="x"/>, from an <c>analysis.results</c> answer.</summary>
    static double Dz(JsonNode? results, double x) =>
        1000 * (double)results!["nodes"]!.AsArray().Single(n => Math.Abs((double)n!["at"]![0]! - x) < 1e-6)!["d"]![2]!;

    /// <summary>
    /// The job reads what the session reads, and what a hand calculation gives. Under the permanent 6 kN/m of the 24 m beam the
    /// tip is 9.585 mm down and midspan 1.324 mm up (an independent reference calculation of this beam). By hand, with
    /// EI = 33 GPa × 0.4 × 0.6³ / 12 = 237 600 kN·m²: the 6 m overhang's own sag w a⁴ / 8 EI is 4.091 mm, the turn of the support
    /// (M L / 2 EI − w L³ / 24 EI, with M = w a² / 2 = 108 kN·m) carries the tip down 5.455 mm more, 9.545 mm; the shear flexibility
    /// of the beam adds 0.039 mm.
    /// </summary>
    [Fact]
    public async Task A_headless_job_reads_the_displacements_of_a_beam_on_two_supports_that_the_session_reads()
    {
        var job = await AsJob(Steps(loadHeight: 2.7));
        var session = OnSession(NewSession(), Steps(loadHeight: 2.7));

        Assert.Equal(0, (double)job[Run]!["cases"]!.AsArray()[0]!["unmapped"]!);
        Assert.Equal(-9.585, Dz(job[Results], 0), 0.005);
        Assert.Equal(1.324, Dz(job[Results], 12), 0.005);
        foreach (var x in new[] { 0.0, 6, 12, 18, 24 })
            Assert.Equal(Dz(session[Results], x), Dz(job[Results], x), 1e-9);
    }

    /// <summary>
    /// The same loads given an elevation of the project (the node's 5.7 m) instead of their height above their storey (2.7 m above a
    /// storey at 3 m) lie 3 m over the beams: they find nothing under them, are left out, and every displacement reads zero, with
    /// the run's note naming the load. This is how a headless job of this beam read zero.
    /// </summary>
    [Fact]
    public async Task A_load_given_the_projects_elevation_instead_of_its_height_above_the_storey_is_left_out_and_the_run_says_so()
    {
        var job = await AsJob(Steps(loadHeight: 5.7));

        Assert.Equal(144, (double)job[Run]!["cases"]!.AsArray()[0]!["unmapped"]!);
        Assert.Contains(job[Run]!["notes"]!.AsArray(), n => ((string)n!).Contains("144 kN of 1 load find nothing under them"));
        Assert.Equal(0, Dz(job[Results], 0), 1e-9);
        Assert.Equal(0, Dz(job[Results], 12), 1e-9);
    }
}
