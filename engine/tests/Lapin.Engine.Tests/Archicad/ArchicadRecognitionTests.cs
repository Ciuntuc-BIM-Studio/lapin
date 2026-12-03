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
    public void References_of_what_Archicad_intersects_cut_as_their_bodies_stand()
    {
        // Decision 1008: a wall, slab, column, beam or roof left a reference cuts the native elements it overlaps as its body stands
        // (Archicad's bodies never overlap); anything else, a stair, an object, a door, cuts nothing. Casa Verde with one garden wall
        // of a complex profile, which Lapin leaves Archicad's.
        var answers = ArchicadAnswers.Load("casa-verde");
        var wall = answers.Details.OfType<JsonObject>().First(d => (string?)d["type"] == "Wall" && (string?)d["id"] == "SW - 071");
        wall["details"]!["profileType"] = "Complex";
        var f = Project(answers);
        Receive(f);
        var refs = f.Model.Entities.Where(e => e.Attrs[ArchicadReceive.Key] is JsonObject meta && (string?)meta["recognition"] == "reference" && (string?)meta["role"] == null && StoredBodies.Has(e)).ToList();
        string TypeOf(Entity e) => (string?)((JsonObject)e.Attrs[ArchicadReceive.Key]!)["type"] ?? "";
        var construction = new[] { "Wall", "Slab", "Column", "Beam", "Roof", "Shell" };
        output.WriteLine(string.Join(", ", refs.Select(e => $"{TypeOf(e)} {e.Name}")));
        Assert.True(StoredBodies.Cuts(Named(f, "SW - 071")));
        Assert.All(refs, e => Assert.Equal(construction.Contains(TypeOf(e)), StoredBodies.Cuts(e)));
        Assert.DoesNotContain(f.Model.Entities, e => e.Attrs.ContainsKey(StoredBodies.CutsKey) && (string?)((JsonObject?)e.Attrs[ArchicadReceive.Key])?["recognition"] == "native");
    }

    [Fact]
    public void A_window_s_sill_is_over_its_wall_s_base_however_it_is_linked()
    {
        // Tapir's sillHeight is Archicad's own, over the wall's base, whatever the sill or head is linked to (decision 1001, measured on
        // Hillside House's walls set off their stories): linked otherwise, Casa Verde's windows stand where their bodies do.
        var answers = ArchicadAnswers.Load("casa-verde");
        var relinked = 0;
        foreach (var d in answers.Details.OfType<JsonObject>().Where(d => (string?)d["type"] == "Window"))
        {
            d["details"]!["verticalLink"] = relinked++ % 2 == 0 ? "HeaderToWallBottom" : "SillToStory";
            d["details"]!["verticalLinkStoryIndex"] = 2;
        }
        Assert.True(relinked > 0);
        var f = Project(answers);
        var r = Receive(f);
        AssertNative(f, r, 71, 74);
        var openings = f.Model.RelatedOf(Named(f, "SW - 071").Id, IfcClass.RelVoidsElement).ToList();
        Assert.All(openings, o => Assert.Equal(0.9, o.Num("sill"), 6));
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

    /// <summary>The checks of the received elements named so, doors and windows included (each check once: the last said).</summary>
    static List<JsonObject> ChecksNamed(JsonObject r, string name) =>
        [.. ((JsonArray)r["recognition"]!["fidelity"]!["elements"]!).OfType<JsonObject>().Where(c => (string?)c["name"] == name).GroupBy(c => (string)c["id"]!).Select(g => g.Last())];

    [Fact]
    public void Windows_come_in_native_from_their_bodies_measured_by_their_parts()
    {
        // Decision 970, AC1 (the user's choice (b)): Casa Verde's 13 windows (Archicad's "Window": a 50 × 50 mm frame 20 mm in from
        // the wall's face, a sash standing on the frame's face 25 mm proud of it, 20 mm glass) read from their bodies into the
        // configurator, each part where Archicad's is; the profiles' volume differs and is said, not gated.
        var f = Project();
        var r = Receive(f);
        var windows = f.Model.OfClass(IfcClass.Window).ToList();
        Assert.Equal(13, windows.Count);
        Assert.All(windows, w => Assert.Equal("native", How(w)));
        var checks = ChecksNamed(r, "WD - 002");
        Assert.Equal(13, checks.Count);
        foreach (var c in checks)
        {
            output.WriteLine(c.ToJsonString());
            Assert.True((bool)c["pass"]!);
            Assert.Equal(0, (double)c["boxMm"]!, 3);
            Assert.InRange((double)c["volume"]!, 0.0, 0.1);
            Assert.Contains("measured by its parts", (string)c["reason"]!);
        }
        // The type as it was read: its frame, its sash lapping over the frame and standing off its centre, its glass, one sash, no handle.
        var type = f.Model.RelatingOf(windows[0].Id, IfcClass.RelDefinesByType)!;
        var spec = JoinerySpec.From(type.Attrs["spec"])!;
        Assert.Equal(0.05, spec.Frame.Width, 6);
        Assert.Equal(0.05, spec.Frame.Depth, 6);
        // It opens towards the wall's right (Archicad's oSide false, decision 973), so Lapin places it flipped: its exterior the wall's
        // left face, from which the frame stands 0.3 - 0.02 - 0.05 = 0.23 m in (20 mm from the right face, as Archicad's).
        Assert.Equal(new JoineryPosition("exterior", 0.23), spec.Position);
        Assert.True(windows.All(w => w.Bool("flipSide")));
        Assert.Equal(0.025, spec.Sash.Width, 6);
        Assert.Equal(0.05, spec.Sash.Depth, 6);
        Assert.Equal(-0.025, spec.Sash.Offset!.Value, 6);     // towards the wall's right, Lapin's interior once flipped
        Assert.Equal(0.025, spec.Sash.Lap!.Value, 6);
        Assert.Equal(0.02, spec.Sash.GlassThickness, 6);
        Assert.Single(spec.Panels);
        Assert.Equal("none", spec.Hardware!.Handle);
    }

    [Fact]
    public void Doors_come_in_native_with_their_lining_architraves_and_glass_panel()
    {
        // Decision 972: Casa Verde's doors (Archicad's "Door": a 40 mm frame flush with the wall's face, a 25 mm lining from it to the
        // other face, an architrave 50 × 19 mm on each face reaching 13 mm into the opening, a 40 mm leaf lapping 12 mm over the
        // frame at its sides and head, its glass panel set in 100 mm at the sides and top and 200 mm at the bottom), each part where
        // Archicad's is.
        var f = Project();
        var r = Receive(f);
        var doors = f.Model.OfClass(IfcClass.Door).ToList();
        Assert.Equal(4, doors.Count);
        Assert.All(doors, d => Assert.Equal("native", How(d)));
        foreach (var c in ChecksNamed(r, "DOO - 003"))
        {
            output.WriteLine(c.ToJsonString());
            Assert.True((bool)c["pass"]!);
            Assert.True((double)c["boxMm"]! <= 1);
        }
        var spec = JoinerySpec.From(f.Model.RelatingOf(doors[0].Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!;
        Assert.Equal(0.04, spec.Frame.Width, 6);
        Assert.Equal(0.025, spec.Details!.Lining!.Width, 6);
        var a = spec.Details.Architrave!;
        Assert.True(a.Inside && a.Outside);
        Assert.Equal(0.05, a.Width, 6);
        Assert.Equal(0.019, a.Thickness, 6);
        Assert.Equal(0.013, a.Overlap, 6);
        Assert.Equal(0.04, spec.Sash.LeafThickness, 6);
        Assert.Equal(0.012, spec.Sash.Lap!.Value, 6);
        Assert.Equal(0.1, spec.Sash.Width, 6);
        Assert.Equal(0.2, spec.Sash.GlassBottom!.Value, 6);
        Assert.Equal(0.1, spec.Sash.GlassTop!.Value, 6);
        Assert.Equal(0.012, spec.Sash.GlassThickness, 6);
        Assert.Equal("none", spec.Hardware!.Handle);
    }
}

