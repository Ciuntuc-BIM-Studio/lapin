using System.Text.Json.Nodes;
using Lapin.Analysis;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Issues #120 and #121: the CC0 reference house (Fixtures/reference-house) end to end, as the script attached to #121 takes it:
/// the IFC file opened as a project through the dispatcher, the standard load cases added, the analysis run and the design checks
/// read. The expected numbers are the file's own: its elements, their materials and its rooms.
/// </summary>
public class ReferenceHouseTests(ReferenceHouseTests.House house) : IClassFixture<ReferenceHouseTests.House>
{
    /// <summary>The file taken through once, for every test to read.</summary>
    public sealed class House
    {
        public JsonNode Imported { get; }
        public JsonNode Run { get; }
        public JsonNode Checks { get; }

        public House()
        {
            var session = new Fixture(new ArchitectureModule(), new StructureModule(), new AnalysisModule()).Session;
            var dispatcher = new EngineDispatcher(session, PackageFiles.Create());
            JsonNode? Call(string method, JsonObject p)
            {
                var (reply, _) = dispatcher.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
                var answer = JsonNode.Parse(BinaryFrame.HeaderText(reply))!;
                Assert.Null((string?)answer["error"]);
                return answer["result"];
            }
            JsonNode Ask(string query) => Call("doc.query", new JsonObject { ["name"] = query, ["args"] = new JsonObject() })!;
            void Execute(string command) => Call("doc.execute", new JsonObject { ["command"] = command, ["args"] = new JsonObject() });

            var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", "reference-house", "reference-house.ifc");
            Imported = Call("project.importIfc", new JsonObject { ["path"] = path, ["asProject"] = true, ["mode"] = "auto", ["group"] = false })!;
            Execute("analysis.defaultCases");
            Execute("analysis.addMissingCases");
            Run = Ask("analysis.run");
            Checks = Ask("analysis.checks");
        }
    }

    static Dictionary<string, int> Counts(JsonNode? byClass) => byClass!.AsObject().ToDictionary(x => x.Key, x => (int)x.Value!);

    [Fact]
    public void Every_wall_column_beam_slab_footing_room_and_opening_comes_in_as_Lapins_own_and_matches_the_file()
    {
        var r = house.Imported;
        Assert.Equal(new Dictionary<string, int>
        {
            ["IfcWall"] = 10, ["IfcColumn"] = 19, ["IfcBeam"] = 233, ["IfcSlab"] = 13, ["IfcFooting"] = 7, ["IfcSpace"] = 8, ["IfcOpeningElement"] = 5,
        }, Counts(r["recognizedByClass"]));
        // The hollow blocks and the concrete placed over the joists: Lapin has no element of its own for a part.
        Assert.Equal(new Dictionary<string, int> { ["IfcBuildingElementPart"] = 70 }, Counts(r["referencesByClass"]));
        // The walls, columns, beams, slabs and footings, each measured against the file's body.
        Assert.Equal(10 + 19 + 233 + 13 + 7, (int)r["fidelity"]!["measured"]!);
        Assert.Equal(0, (int)r["fidelity"]!["failed"]!);
    }

    [Fact]
    public void The_analysis_solves_the_house_with_every_case_balanced_and_all_the_rooms_load_accounted_for()
    {
        var run = house.Run;
        Assert.Null(run["mechanism"]);
        Assert.True((bool)run["ok"]!);
        var cases = run["cases"]!.AsArray().ToDictionary(c => (string)c!["code"]!, c => c!);
        foreach (var c in cases.Values) Assert.True((bool?)c["balanced"], (string?)c["code"]);
        // Category A, 2 kN/m², over the file's rooms: the basement's 99.66 m², 60 and 47.7 m² on each of the two floors above, and
        // the stair's 9.62 m² on three storeys. What stands over the stair's openings or on the slab on grade is left out and said.
        var imposed = -(double)cases["Q-A"]["sumLoads"]![2]! + (double)cases["Q-A"]["unmapped"]!;
        Assert.Equal(2 * (99.66 + 2 * (60 + 47.7) + 3 * 9.62), imposed, 2);
    }

    [Fact]
    public void Every_column_beam_load_bearing_slab_and_wall_is_designed_with_the_files_concrete()
    {
        var checks = house.Checks;
        Assert.True((bool)checks["ok"]!);
        var members = checks["members"]!.AsArray();
        Assert.All(members, m => Assert.True((bool)m!["done"]!, (string?)m["name"]));
        // By element, not by piece: a beam is split where others meet it. The joists are the HP-45 beams.
        var elements = members.Select(m => (Kind: (string)m!["kind"]!, Grade: (string)m["grade"]!, Id: (string)m["sourceId"]!)).Distinct()
            .GroupBy(m => (m.Kind, m.Grade)).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(new Dictionary<(string, string), int> { [("column", "HA-25")] = 19, [("beam", "HA-25")] = 201, [("beam", "HP-45")] = 32 }, elements);
        // A surface is designed only when its concrete has a strength. The thirteenth slab is the basement's slab on grade.
        var surfaces = checks["surfaces"]!.AsArray().Select(s => (Kind: (string)s!["kind"]!, Id: (string)s["sourceId"]!)).Distinct()
            .GroupBy(s => s.Kind).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(new Dictionary<string, int> { ["slab"] = 12, ["wall"] = 10 }, surfaces);
    }
}
