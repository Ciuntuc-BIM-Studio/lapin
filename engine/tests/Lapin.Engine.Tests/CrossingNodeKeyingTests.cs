using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Analysis.Design;
using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// Issue #164's residual: a ring beam crossing a wall top at half its depth. The piece of beam beside the crossing is keyed
/// to the node on the beam's own axis - the slab's node there - not to the wall's top, so the slab's mesh cuts it, the slab's
/// load reaches it, and the design takes it as the slab's T beam, laterally restrained. The wall stays tied to the beam by
/// the zero-length link between the two nodes.
/// </summary>
public class CrossingNodeKeyingTests
{
    const string Concrete = "Concrete C25/30";
    static readonly Vec3 Crossing = new(3, 3, 2.825);
    static readonly Vec3 WallTop = new(3, 3, 2.70);

    /// <summary>
    /// A wall N-S at x = 3 standing 2.70 m, a beam E-W at y = 3 whose top is 2.95 (axis 2.825, half its 0.25 m depth above the
    /// wall's top), and a 0.12 m concrete slab at 2.885 whose mid-plane is the beam's axis, its corner at the crossing. A second
    /// wall under the slab's east edge holds the slab, so it does not tip about the beam (the crossing's support stays the
    /// wall's top, with no column there).
    /// </summary>
    static (Fixture F, string Wall, string Beam, string Slab) Build()
    {
        var f = LoadCaseTests.F();
        f.Run("storey.update", new JsonObject { ["id"] = f.Storey, ["elevation"] = 0.0, ["height"] = 3.0 });
        var wall = f.Wall(3, 0, 3, 6, height: 2.70);
        f.Wall(6, 3, 6, 6, height: 2.825);
        var beamType = (string)f.Run("structure.createBeamType", new JsonObject
        {
            ["name"] = "B20x25", ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.20, ["depth"] = 0.25 }, ["material"] = Concrete,
        })!["id"]!;
        var beam = (string)f.Run("structure.addBeam", new JsonObject
        {
            ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 3, ["x2"] = 6, ["y2"] = 3, ["typeId"] = beamType, ["topOffset"] = -0.05,
        })!["id"]!;
        var slabType = (string)f.Run("architecture.createSlabType", new JsonObject
        {
            ["name"] = "Floor 12", ["layers"] = new JsonArray(new JsonObject { ["material"] = Concrete, ["thickness"] = 0.12, ["core"] = true }),
        })!["id"]!;
        var slab = (string)f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = f.Storey, ["typeId"] = slabType, ["offset"] = 2.885,
            ["points"] = new JsonArray(new JsonArray(3, 3), new JsonArray(6, 3), new JsonArray(6, 6), new JsonArray(3, 6)),
        })!["id"]!;
        f.Run("analysis.defaultCases", []);
        return (f, wall, beam, slab);
    }

    static bool At(Vec3 p, Vec3 q) => (p - q).Length <= 1e-3;

    static string Show(AFrame f) => string.Create(CultureInfo.InvariantCulture,
        $"{f.Id} {f.Piece}/{f.Pieces} I=({f.I.At.X:0.###},{f.I.At.Y:0.###},{f.I.At.Z:0.###}) J=({f.J.At.X:0.###},{f.J.At.Y:0.###},{f.J.At.Z:0.###}) offI={f.OffI.Length:0.###} offJ={f.OffJ.Length:0.###}");

    [Fact]
    public void The_piece_beside_an_eccentric_crossing_is_keyed_to_the_beams_axis_node_and_the_wall_ties_to_it()
    {
        var (f, _, beam, _) = Build();
        var run = AnalysisRun.Fresh(f.Session.Reader);
        var mech = run.Solution?.Mechanism;
        Assert.True(run.Ok, mech is { } m
            ? $"mechanism at {run.Problem.Problem.Nodes[m.Node]} dof {m.Dof}; notes {string.Join("; ", run.Notes)}"
            : $"the analysis did not run; notes {string.Join("; ", run.Notes)}");
        var sp = run.Problem;
        var am = sp.Model;

        var frames = am.Frames.Where(x => x.Source.SourceId == beam).ToList();
        var pieces = frames.Where(x => x.Piece > 0).ToList();
        var tie = frames.Where(x => x.Piece == 0).ToList();
        var dump = string.Join("\n", frames.Select(Show));

        // The beam's own pieces are keyed to its axis node at the crossing, none to the wall's top node.
        Assert.All(pieces, x => Assert.False(At(x.I.At, WallTop) || At(x.J.At, WallTop), $"a beam piece is keyed to the wall's top node:\n{dump}"));
        Assert.Contains(pieces, x => At(x.I.At, Crossing) || At(x.J.At, Crossing));
        Assert.True(pieces.Count == 2, $"the beam should be two pieces, one each side of the crossing:\n{dump}");

        // The wall's node is still there, and a zero-length tie with the beam's node joins the two.
        var link = Assert.Single(tie);
        Assert.True(At(link.I.At + link.OffI, Crossing) && At(link.J.At + link.OffJ, Crossing), $"the tie's own ends do not meet at the crossing:\n{dump}");
        Assert.Contains(new[] { link.I.At, link.J.At }, p => At(p, Crossing));
        Assert.Contains(new[] { link.I.At, link.J.At }, p => At(p, WallTop));

        // The analysis turned that tie into a rigid link between the two nodes, and nothing else.
        var made = Assert.Single(sp.Problem.Links, l => l.Id.Contains("#tie"));
        var (a, b) = (sp.Problem.Nodes[made.Nodes[0]], sp.Problem.Nodes[made.Nodes[1]]);
        Assert.True(At(a, Crossing) && At(b, WallTop) || At(a, WallTop) && At(b, Crossing), "the link does not join the beam's axis node to the wall's top node");

        // The piece beside the crossing is cut at the slab's mesh nodes along the beam's axis.
        var east = Assert.Single(am.Frames, x => x.Source.SourceId == beam && x.Piece > 0 && At(x.I.At, Crossing));
        var k = sp.Members.Select((e, i) => (e, i)).Single(t => t.e.Id == east.Id).i;
        Assert.True(sp.PieceMap[k].Count > 1, $"the piece beside the crossing is not cut at the slab's mesh nodes ({sp.PieceMap[k].Count} piece)");
        foreach (var piece in sp.PieceMap[k])
        {
            var e = sp.Problem.Elements[piece.Element];
            Assert.InRange(Math.Abs(sp.Problem.Nodes[e.I].Z - Crossing.Z), 0, 1e-3);
            Assert.InRange(Math.Abs(sp.Problem.Nodes[e.J].Z - Crossing.Z), 0, 1e-3);
        }

        // The design sees the slab's T beam: laterally restrained by the slab it carries.
        var design = DesignRun.Of(f.Session.Reader);
        var member = Assert.Single(design.Members.Where(x => x.SourceId == beam), x => x.Index == k);
        Assert.Contains(member.Notes, n => n.Contains("Laterally restrained by the slab it carries", StringComparison.Ordinal));
    }
}
