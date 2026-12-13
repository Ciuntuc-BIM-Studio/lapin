using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Faces and edges as a selection in 3D (docs/plan-direct-3d-modelling.md, stage 2, decision 3222): <c>studio.subAt</c>
/// names the edge within reach of the point picked, else the face.
/// </summary>
public class DirectSubPickTests
{
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];

    static (Fixture F, string Cube) Cube()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var sq = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(1, 0), J(1, 1), J(0, 1)), ["closed"] = true };
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = sq })!["ids"]![0]!;
        return (f, (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1 })!["id"]!);
    }

    static JsonObject? At(Fixture f, string id, double x, double y, double z, bool edges, bool faces = true, double reach = 0.05) =>
        f.Session.Query("studio.subAt", new JsonObject { ["id"] = id, ["point"] = J3(x, y, z), ["normal"] = J3(0, 0, 1), ["edges"] = edges, ["faces"] = faces, ["reach"] = reach }) as JsonObject;

    [Fact]
    public void An_edge_within_reach_is_taken_else_the_face()
    {
        var (f, cube) = Cube();
        // 3 cm from the top's east edge, edges asked for: that edge, 1 m long, on the top.
        var e = At(f, cube, 0.97, 0.5, 1, edges: true)!;
        Assert.Equal("edge", (string)e["kind"]!);
        Assert.Equal(1, (double)e["length"]!, 9);
        Assert.Equal(1, (double)e["a"]![0]!, 9); Assert.Equal(1, (double)e["b"]![0]!, 9);
        // Beyond reach, or edges not asked for: the top face.
        var top = At(f, cube, 0.8, 0.5, 1, edges: true)!;
        Assert.Equal("face", (string)top["kind"]!);
        Assert.Equal("top face", (string)top["side"]!);
        Assert.Equal(4, top["outline"]!.AsArray().Count);
        Assert.Equal("face", (string)At(f, cube, 0.97, 0.5, 1, edges: false)!["kind"]!);
        // Edges only, away from one: nothing.
        Assert.Null(At(f, cube, 0.5, 0.5, 1, edges: true, faces: false));
        // A wider reach takes the edge from further in.
        Assert.Equal("edge", (string)At(f, cube, 0.8, 0.5, 1, edges: true, reach: 0.25)!["kind"]!);
    }
}
