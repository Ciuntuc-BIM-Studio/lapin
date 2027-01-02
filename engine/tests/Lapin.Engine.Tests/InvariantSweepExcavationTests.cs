using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Phases;
using Lapin.Platform;
using Lapin.SiteWorks;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// The invariant sweep (<see cref="InvariantSweep"/>) over foundations under walls and the excavations dug for them on a terrain
/// (audit 02.01.2027): made, laid out again, saved and opened, through IFC and back, each deleted; a footing deleted no longer
/// stays named in its excavations.
/// </summary>
public class InvariantSweepExcavationTests
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static JsonObject O(params (string Key, JsonNode? Value)[] p) => new(p.Select(x => new KeyValuePair<string, JsonNode?>(x.Key, x.Value)));

    [Fact]
    public void Foundations_under_walls_and_their_excavations_on_a_terrain()
    {
        var s = new InvariantSweep(() => [new ArchitectureModule(), new StructureModule(), new PhasesModule(), new CivilModule(), new SiteWorksModule()]);
        var w = new[]
        {
            s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 0), ("x2", 6), ("y2", 0))),
            s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 0), ("x2", 6), ("y2", 4))),
            s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 6), ("y1", 4), ("x2", 0), ("y2", 4))),
            s.Id("architecture.addWall", O(("storeyId", s.Storey), ("x1", 0), ("y1", 4), ("x2", 0), ("y2", 0))),
        };
        var terrain = s.Id("civil.addFlatTerrain", O(("storeyId", s.Storey), ("x1", -20), ("y1", -20), ("x2", 20), ("y2", 20), ("elevation", 0)));
        var r = s.Run("structure.footingsUnderWalls", O());
        var footings = ((JsonArray)r!["ids"]!).Select(x => (string)x!).ToArray();
        var d = s.Run("sitework.excavationFromFoundations", O(("topsoil", 0.2)));
        var dig = (string)d!["ids"]![0]!;
        var top = (string)d!["topsoilIds"]![0]!;
        s.Run("sitework.updateExcavation", O(("id", dig), ("slope", 0.5)));
        s.Run("architecture.updateWall", O(("id", w[0]), ("x1", 0), ("y1", -0.5), ("x2", 6), ("y2", -0.5)));
        s.Run("structure.footingsUnderWalls", O());
        s.Run("sitework.excavationFromFoundations", O(("kind", "pit")));
        s.SaveOpen();
        s.IfcRoundTrip([.. footings, dig, top]);
        s.DeleteEach(dig, top, footings[0], terrain);
        s.UndoEverything();
        s.Done();
    }
}
