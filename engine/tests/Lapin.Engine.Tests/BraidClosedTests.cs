using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Booleans;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// A long braid closed, and its tube's sides the user's to choose (the Trei Ierarhi example's finding 8, decisions 4295–4299).
/// The church's median belt, a three-strand rope 79.6 m round the building, came out of the union of its strands with 32 open
/// edges: where the three strands' surfaces meet in one point the boolean leaves a triangle a few microns across, too small to
/// be a face (under Tolerance.Area), and the read-back dropped it, leaving its edges open. A closed mesh read back now keeps
/// every face that has an area, however small. The tube's sides were the one rule for curves' only (24 for the rope's 27.5 mm
/// radius: 480,000 triangles); a braid may now give its own count, the rule's when it gives none.
/// </summary>
public class BraidClosedTests
{
    /// <summary>The belt's path as the example's notebook makes it: the outline moved out, its corners rounded 0.35 m, 0.2 m steps.</summary>
    static List<Vec3> BeltPath() =>
        [.. JsonSerializer.Deserialize<double[][]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "braid-belt-path.json")))!
            .Select(p => new Vec3(p[0], p[1], p[2]))];

    static BraidOptions Belt(int sides = 0) => new(Pattern: "rope", Strands: 3, Pitch: 0.3, Amplitude: 0.033, Profile: "circle",
        ProfileWidth: 0.055, ProfileHeight: 0.055, ClosedPath: true, Sides: sides);

    static int Triangles(Solid s) => Measure.Triangles(s).Count();

    [Fact]
    public void The_belts_three_strand_rope_round_the_church_is_one_closed_body()
    {
        var booleans = new ManifoldBooleans();
        var strands = Braids.Build(BeltPath(), Belt());
        Assert.Equal(3, strands.Count);
        Assert.All(strands, s => Assert.Equal(0, Measure.OpenEdges(s)));
        var rope = booleans.Union(strands)!;
        Assert.Equal(0, Measure.OpenEdges(rope));
        // Its volume, by inclusion and exclusion of the strands' own (none of it read from the union).
        var v = strands.Select(Measure.Volume).ToArray();
        double Common(params Solid[] s)
        {
            var acc = s[0];
            foreach (var o in s.Skip(1)) if (booleans.Intersection(acc, o) is { } c) acc = c; else return 0;
            return Measure.Volume(acc);
        }
        var (a, b, c) = (strands[0], strands[1], strands[2]);
        var expected = v.Sum() - Common(a, b) - Common(b, c) - Common(a, c) + Common(a, b, c);
        Assert.InRange(Measure.Volume(rope), expected * 0.995, expected * 1.005);
    }

    [Fact]
    public void A_speck_where_three_surfaces_meet_is_kept_as_a_face_not_dropped()
    {
        // An octahedron with its top corner cut by a triangle a micron across (its area 2.5e-13 m², under Tolerance.Area): the
        // faces round it end on its edges. Read back, the speck had no face and its three edges were open.
        const double e = 5e-7;
        var v = new List<Vec3>
        {
            new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, -1),
            new(e, 0, 1 - e), new(0, e, 1 - e), new(-e * 0.5, -e * 0.5, 1 - e),
        };
        // The top corner (0, 0, 1) replaced by the speck 5–6–7; the four upper faces fanned to its corners.
        var t = new List<(int A, int B, int C)>
        {
            (0, 2, 6), (0, 6, 5), (2, 1, 7), (2, 7, 6), (1, 3, 7), (3, 0, 5), (3, 5, 7),
            (5, 6, 7),
            (0, 4, 2), (2, 4, 1), (1, 4, 3), (3, 4, 0),
        };
        var s = SolidFromMesh.Build(v, t)!;
        Assert.Equal(0, Measure.OpenEdges(s));
        Assert.InRange(Measure.Volume(s), 4.0 / 3 * 0.999, 4.0 / 3 * 1.001);
    }

    [Fact]
    public void A_braids_tube_takes_the_sides_it_is_given_and_the_chord_rule_when_none()
    {
        // The one rule's count (base commit c89fd2e55): 24 sides for the belt's 27.5 mm tube, 4,235 rings round the path (16 a
        // pitch since decision 4297; 2,001 before).
        Assert.Equal(Chords.Circle(0.0275), Braids.ProfileRing(Belt()).Count);
        Assert.Equal(24, Braids.ProfileRing(Belt()).Count);
        var path = BeltPath();
        var plain = Braids.Build(path, Belt());
        Assert.All(plain, s => Assert.Equal(24 * 4235, s.Vertices.Length));
        Assert.All(plain, s => Assert.Equal(48 * 4235, s.Faces.Length));
        // Eight sides: a third of the rings' corners, a third of the triangles; still closed.
        var light = Braids.Build(path, Belt(sides: 8));
        Assert.All(light, s => Assert.Equal(8 * 4235, s.Vertices.Length));
        Assert.All(light, s => Assert.Equal(16 * 4235, Triangles(s)));
        Assert.All(light, s => Assert.Equal(0, Measure.OpenEdges(s)));
        // Kept in range; an ellipse takes them too, a rectangle stays four.
        Assert.Equal(Braids.MaxSides, Braids.ProfileRing(Belt(sides: 500)).Count);
        Assert.Equal(12, Braids.ProfileRing(new BraidOptions(Profile: "ellipse", ProfileWidth: 0.02, ProfileHeight: 0.01, Sides: 12)).Count);
        Assert.Equal(4, Braids.ProfileRing(new BraidOptions(Profile: "rect", Sides: 12)).Count);
        // A braid as it was saved (no sides): the same body as before, vertex for vertex.
        var again = Braids.Build(path, Belt(sides: 0));
        Assert.Equal(plain[0].Vertices, again[0].Vertices);
    }

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());

    static JsonArray Points(IEnumerable<Vec3> path) => new([.. path.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);

    [Fact]
    public void The_belt_as_a_placed_part_is_closed_and_its_sides_change_in_one_undo_step_keeping_its_ids()
    {
        var f = F();
        var body = new JsonObject
        {
            ["name"] = "Rope", ["op"] = "braid", ["mode"] = "new", ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(0.01, 0), new JsonArray(0, 0.01)),
            ["points3d"] = Points(BeltPath()), ["closedPath"] = true, ["pattern"] = "rope", ["strands"] = 3, ["pitch"] = 0.3,
            ["amplitude"] = 0.033, ["profile"] = "circle", ["profileWidth"] = 0.055, ["profileHeight"] = 0.055,
        };
        var part = (string)f.Run("studio.createPart", new JsonObject
        {
            ["name"] = "Median belt", ["def"] = new JsonObject { ["params"] = new JsonArray(), ["bodies"] = new JsonArray(body.DeepClone()) },
        })!["id"]!;
        var placed = (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = new JsonArray(0, 0) })!["id"]!;
        int Tris() => f.Session.Geometry(placed)!.Parts.Sum(p => Triangles(p.Solid));
        var rope = Assert.Single(f.Session.Geometry(placed)!.Parts).Solid;
        Assert.Equal(0, Measure.OpenEdges(rope));
        var before = Tris();

        // Eight sides: the part changed, the placed belt lighter, still closed, the same element.
        var lighter = (JsonObject)body.DeepClone();
        lighter["sides"] = 8;
        f.Run("studio.updatePart", new JsonObject { ["id"] = part, ["def"] = new JsonObject { ["params"] = new JsonArray(), ["bodies"] = new JsonArray(lighter) } });
        Assert.Equal(8, (int)f.Model.Get(part)!.Attrs["def"]!["bodies"]![0]!["sides"]!);
        Assert.NotNull(f.Model.Get(placed));
        var after = Tris();
        Assert.InRange(after, before / 4, before / 2);
        Assert.Equal(0, Measure.OpenEdges(Assert.Single(f.Session.Geometry(placed)!.Parts).Solid));

        // One undo step: the rule's sides again, the same body.
        f.Session.Undo();
        Assert.Null(f.Model.Get(part)!.Attrs["def"]!["bodies"]![0]!["sides"]);
        Assert.Equal(before, Tris());

        // Out of range is refused, saying so.
        var bad = (JsonObject)body.DeepClone();
        bad["sides"] = 2;
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.updatePart", new JsonObject { ["id"] = part, ["def"] = new JsonObject { ["params"] = new JsonArray(), ["bodies"] = new JsonArray(bad) } }));
        Assert.Contains("3 to 96", ex.Message);
    }
}
