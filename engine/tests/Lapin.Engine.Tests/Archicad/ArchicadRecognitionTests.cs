using System.Text.Json.Nodes;
using Lapin.Archicad;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// Recognition on a real Archicad house (decision 955; fixtures/casa-verde: "Casa Verde", Archicad 29, Tapir 2.0.1, recorded on
/// 30.11.2026 for the tutorial film): two storeys of composite exterior walls (Casa wall 300, its skins all brick) butted onto each
/// other's faces, basic partitions standing 0.1 m into the slabs with doors on the finished floor, a curved and a slanted garden wall,
/// slabs, columns, a beam, a hip roof, a stair, doors and windows; and three test rings drawn beside it for the recording (removed
/// after): four basic 0.3 m walls end to end, reference line Center (SW - 081…084), four walls of the stock "215 Block Insulated
/// Cavity Plastered" end to end, reference line Core Center (SW - 085…088), and four of it butted (SW - 089…092).
/// </summary>
public sealed class ArchicadRecognitionTests(ITestOutputHelper output)
{
    static Fixture Project(ArchicadAnswers? answers = null) =>
        new(new ArchitectureModule(), new StructureModule(), new ArchicadModule((answers ?? ArchicadAnswers.Load("casa-verde")).Transport()));

    static JsonObject Receive(Fixture f) => (JsonObject)f.Run("archicad.receive", new JsonObject { ["port"] = ArchicadClient.FirstPort })!;

    static JsonObject CheckOf(JsonObject r, Entity e) =>
        ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().First(c => (string?)c["id"] == e.Id);

    /// <summary>The received element named so (Archicad's element ID).</summary>
    static Entity Named(Fixture f, string name) =>
        f.Model.Entities.Single(e => e.Name == name && e.Attrs[ArchicadReceive.Key] is JsonObject meta && (string?)meta["role"] == null);

    static string? How(Entity e) => (string?)((JsonObject)e.Attrs[ArchicadReceive.Key]!)["recognition"];

    void AssertNative(Fixture f, JsonObject r, int from, int to)
    {
        for (var i = from; i <= to; i++)
        {
            var w = Named(f, $"SW - {i:000}");
            Assert.True(How(w) == "native", $"{w.Name}: {((JsonObject)w.Attrs[ArchicadReceive.Key]!)["why"]}");
            var c = CheckOf(r, w);
            output.WriteLine($"{w.Name}: {c.ToJsonString()}");
            Assert.Equal(IfcClass.Wall, w.Class);
            Assert.True(Math.Abs((double)c["volume"]!) < 1e-6, $"{w.Name} volume {c["volume"]}");
        }
    }

    [Fact]
    public void Exterior_walls_butted_at_the_corners_come_in_native_and_joined_as_Archicad_leaves_them()
    {
        var f = Project();
        var r = Receive(f);
        // Both storeys' exterior walls (067–074) and the partitions (075–078), each Archicad's body exactly.
        AssertNative(f, r, 67, 78);
        // Joined where they meet (a butt at each corner, a T where a partition ends on a wall), every layer ending where the
        // join cuts the whole body, as Archicad's bodies do: no plaster turning the corner, no partition core into the finish.
        var south = Named(f, "SW - 067");
        var joins = Joins.Of(f.Model, south.Id).ToList();
        Assert.Equal(3, joins.Count);
        Assert.All(joins, j => Assert.True(Joins.AsBodies(j)));
        Assert.Contains(joins, j => Joins.Other(j, south.Id) == Named(f, "SW - 075").Id && (string?)j.Attrs?["kind"] == "T");
        Assert.Equal(0, (double)CheckOf(r, south)["outlineMm"]!);
    }

    [Fact]
    public void First_floor_windows_stand_on_their_own_story_so_its_walls_keep_their_volume()
    {
        // verticalLinkStoryIndex counts from the opening's home story: a first-floor window "SillToStory 0" stands 0.9 m over the
        // first floor (3.9 m), as Archicad's body has it; read from the ground it stood under the wall and cut nothing (+14.8 %).
        var f = Project();
        var r = Receive(f);
        AssertNative(f, r, 71, 74);
        var south1 = Named(f, "SW - 071");
        var openings = f.Model.RelatedOf(south1.Id, IfcClass.RelVoidsElement).ToList();
        Assert.Equal(2, openings.Count);
        Assert.All(openings, o => Assert.Equal(0.9, o.Num("sill"), 6));
        Assert.Equal(8.01, (double)CheckOf(r, south1)["nativeM3"]!, 6);
    }

    [Fact]
    public void A_slab_ranks_under_the_walls_standing_in_it_and_a_door_hole_goes_down_to_the_partition_base()
    {
        // The slab's top skin (Internal Cladding, 200) ranks under every wall's building material (Brick, 540; Brick − Structural, 720):
        // the partitions standing 0.1 m into it cut it, as in Archicad, and keep their whole height; under a door the slab is whole
        // and the partition's hole goes down to its base (Archicad's body), the door standing on the finished floor at 0.1 m.
        var f = Project();
        var r = Receive(f);
        var slab = Named(f, "SLA - 015");
        Assert.Equal("native", How(slab));
        Assert.Equal(40, slab.Num("cutPriority"));
        Assert.True(Math.Abs((double)CheckOf(r, slab)["volume"]!) < 0.005);
        var partition = Named(f, "SW - 075");
        Assert.Equal("native", How(partition));
        var hole = Assert.Single(f.Model.RelatedOf(partition.Id, IfcClass.RelVoidsElement));
        Assert.Equal(0, hole.Num("sill"), 6);
        Assert.Equal(2.2, hole.NumOrNull("height") ?? hole.Num(Openings.HoleHeightKey), 6);
    }

    [Fact]
    public void Walls_end_to_end_come_in_native_basic_ones_joined_composite_ones_with_their_skins_ends()
    {
        var f = Project();
        var r = Receive(f);
        AssertNative(f, r, 81, 92);
        // Basic walls end to end: Archicad runs one on to the corner, the other stops at its face; Lapin's butt join, read from the bodies.
        var basic = Named(f, "SW - 081");
        Assert.Equal(2, Joins.Of(f.Model, basic.Id).Count());
        Assert.Null(basic.Attrs[Lapin.Architecture.Walls.LayerEndsKey]);
        // The stock composite end to end: each skin turns the corner its own way (the brick runs to the outer corner, the plaster
        // stops at the other wall's core), so the wall keeps each skin's ends as Archicad's body has them and takes no join there.
        var composite = Named(f, "SW - 085");
        Assert.Empty(Joins.Of(f.Model, composite.Id));
        var ends = Assert.IsType<JsonArray>(composite.Attrs[Lapin.Architecture.Walls.LayerEndsKey]);
        Assert.Equal(5, ends.Count);
        Assert.Equal(0.2825, (double)ends[0]![0]!, 6);   // the brick, out to the corner
        Assert.Equal(0.1075, (double)ends[3]![2]!, 6);   // the block core, to the other wall's outer core face
        Assert.Equal(-0.1075, (double)ends[4]![3]!, 6);  // the plaster, short of the corner by the other's core
        // Butted onto each other's faces, the stock composite: joined, every skin ending with the body.
        var butted = Joins.Of(f.Model, Named(f, "SW - 089").Id).ToList();
        Assert.NotEmpty(butted);
        Assert.All(butted, j => Assert.True(Joins.AsBodies(j)));
    }

    [Fact]
    public void A_curved_wall_is_measured_against_the_arc_both_facetings_follow()
    {
        // Archicad facets the arc (13 facets over 1.1 rad, corners 1.3 mm outside it), Lapin makes it of its own chords (within
        // 1 mm, Lapin.Geometry/Chords): 2.2 mm apart, both the same arc. The gate allows for the file's own faceting, measured.
        var f = Project();
        var r = Receive(f);
        var curved = Named(f, "SW - 079");
        var c = CheckOf(r, curved);
        output.WriteLine(c.ToJsonString());
        Assert.Equal("native", How(curved));
        Assert.True(PathCurve.Of(curved).IsArc);
        Assert.InRange((double)c["outlineMm"]!, 1.0, 3.0);
        Assert.InRange((double)c["facetMm"]!, 2.0, 3.0);
    }

    [Fact]
    public void A_body_that_is_not_the_arc_s_faceting_gets_no_allowance()
    {
        // The same curved wall, its body pushed 10 mm off the arc: no facet of it is a chord of the arc, so nothing is allowed for
        // and the wall stays Archicad's body (the gate is not loosened for what is not two facetings of one curve).
        var answers = ArchicadAnswers.Load("casa-verde");
        var index = answers.Details.Select((d, i) => (Id: (string?)d!["id"], i)).First(x => x.Id == "SW - 079").i;
        var guid = (string)answers.All[index]!["elementId"]!["guid"]!;
        foreach (var body in (JsonArray)answers.GeometryOf(guid)["bodies"]!)
            foreach (var v in ((JsonArray)body!["vertices"]!).OfType<JsonObject>())
            {
                // Away from the arc's centre (12.5,1 → 12.5,7 turning 1.1 rad, bulging to +x: its centre at 7.607, 4).
                var (x, y) = ((double)v["x"]!, (double)v["y"]!);
                var d = new Vec2(x - 7.606876, y - 4).Normalized();
                v["x"] = x + d.X * 0.01;
                v["y"] = y + d.Y * 0.01;
            }
        var f = Project(answers);
        var r = Receive(f);
        var curved = Named(f, "SW - 079");
        var c = CheckOf(r, curved);
        output.WriteLine(c.ToJsonString());
        Assert.Equal("reference", How(curved));
        Assert.Null(c["facetMm"]);
    }
}
