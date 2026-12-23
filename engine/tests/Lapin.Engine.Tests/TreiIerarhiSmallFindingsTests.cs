using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Trei Ierarhi geometry stress test's small findings (9-12): a part body's hole that touches or crosses its outline is taken
/// out of the outline (a U shape), never an open solid; a part body's inline corners take an arc side by its bulge
/// (<c>[x, y, bulge]</c>, as a profile's corners), laid by the one rule for curves; a body's key nobody reads is refused with the
/// nearest known one; a wall opening of its own outline takes its profile in the wall's coordinates or, with
/// <c>profileIn: "opening"</c>, relative to the opening as it is stored.
/// </summary>
public sealed class TreiIerarhiSmallFindingsTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static JsonArray Pts(params double[][] p) => new([.. p.Select(q => (JsonNode)new JsonArray([.. q.Select(x => (JsonNode)x)]))]);

    static IEnumerable<Solid> Solids(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Select(p => p.Solid);
    static double Volume(Fixture f, string id) => Solids(f, id).Sum(Measure.Volume);
    static int Open(Fixture f, string id) => Solids(f, id).Sum(Measure.OpenEdges);

    static string Part(Fixture f, JsonObject def, bool constrain = false)
    {
        var a = O(("name", "Part"), ("def", def));
        if (constrain) a["constrain"] = true;
        var part = (string)f.Run("studio.createPart", a)!["id"]!;
        return (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
    }

    static JsonObject Def(params JsonObject[] bodies) => O(("bodies", new JsonArray([.. bodies])));

    // ------------------------------------------------------------ 9: a hole touching its outline

    static JsonObject Portal(JsonArray hole) => O(("name", "Portal"), ("plane", "xz"), ("depth", 0.5),
        ("points", Pts([-1.5, 0], [1.5, 0], [1.5, 4], [-1.5, 4])), ("holes", J(hole)));

    static JsonObject Lintel() => O(("name", "Lintel"), ("plane", "xz"), ("depth", 0.5), ("mode", "join"),
        ("points", Pts([-1.5, 4], [1.5, 4], [1.5, 4.5], [-1.5, 4.5])));

    [Fact]
    public void A_hole_touching_its_outline_is_taken_out_of_it_and_the_body_joins_closed()
    {
        var f = F();
        // The finding's repro: the hole's bottom on the outline's, then any join.
        var id = Part(f, Def(Portal(Pts([-1.3, 0], [1.3, 0], [1.3, 3.8], [-1.3, 3.8])), Lintel()));
        Assert.Equal((12 - 2.6 * 3.8 + 1.5) * 0.5, Volume(f, id), 6);
        Assert.Equal(0, Open(f, id));
    }

    [Fact]
    public void A_hole_running_out_of_its_outline_cuts_it_as_a_notch()
    {
        var f = F();
        // Past the bottom by half a metre: the same U.
        var id = Part(f, Def(Portal(Pts([-1.3, -0.5], [1.3, -0.5], [1.3, 3.8], [-1.3, 3.8])), Lintel()));
        Assert.Equal((12 - 2.6 * 3.8 + 1.5) * 0.5, Volume(f, id), 6);
        Assert.Equal(0, Open(f, id));
    }

    [Fact]
    public void A_hole_covering_its_whole_outline_is_refused_naming_the_body_and_the_hole()
    {
        var f = F();
        var ex = Assert.Throws<CommandException>(() => Part(f, Def(Portal(Pts([-2, -1], [2, -1], [2, 5], [-2, 5])))));
        Assert.Contains("Portal", ex.Message);
        Assert.Contains("hole 1", ex.Message);
    }

    // ------------------------------------------------------------ 11: arcs in inline corners

    [Fact]
    public void Inline_corners_take_an_arc_side_by_its_bulge()
    {
        var f = F();
        // A round-headed window 2 m wide: the side from (1, 2) to (-1, 2) a semicircle (bulge 1), and a round hole of two half circles.
        var body = O(("name", "Window"), ("plane", "xz"), ("depth", 0.2),
            ("points", Pts([-1, 0], [1, 0], [1, 2, 1], [-1, 2])),
            ("holes", J(Pts([-0.3, 1, 1], [0.3, 1, 1]))));
        var id = Part(f, Def(body));
        var area = 4 + Math.PI / 2 - Math.PI * 0.09;
        Assert.True(Math.Abs(Volume(f, id) - area * 0.2) / (area * 0.2) < 0.002, $"{Volume(f, id)} vs {area * 0.2}");
        Assert.Equal(0, Open(f, id));
        // Made a sketch of the part's own (as the editor makes every part), the arcs stay arcs.
        var g = F();
        var sketched = Part(g, Def((JsonObject)body.DeepClone()), constrain: true);
        Assert.Equal(Volume(f, id), Volume(g, sketched), 6);
    }

    [Fact]
    public void An_inline_corner_of_four_numbers_is_refused()
    {
        var f = F();
        var ex = Assert.Throws<CommandException>(() => Part(f, Def(O(("plane", "xy"), ("depth", 1), ("points", Pts([0, 0], [1, 0, 0, 1], [1, 1]))))));
        Assert.Contains("bulge", ex.Message);
    }

    // ------------------------------------------------------------ 12: unknown keys

    static JsonObject Braid(string closedKey) => O(("name", "Rope"), ("op", "braid"),
        ("points3d", Pts([0, 0, 0], [4, 0, 0], [4, 4, 0], [0, 4, 0])), (closedKey, true), ("pattern", "rope"), ("strands", 3),
        ("pitch", 0.3), ("amplitude", 0.03), ("profile", "circle"), ("profileWidth", 0.05), ("sides", 6));

    [Fact]
    public void A_body_key_nobody_reads_is_refused_with_the_nearest_known_one()
    {
        var f = F();
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.createPart", O(("name", "Belt"), ("def", Def(Braid("closed"))))));
        Assert.Contains("closed", ex.Message);
        Assert.Contains("closedPath", ex.Message);
        Assert.Contains("Rope", ex.Message);
        var typo = Assert.Throws<CommandException>(() => f.Run("studio.createPart", O(("name", "Box"), ("def", Def(O(("plane", "xy"), ("dpeth", 1), ("depth", 1), ("points", Pts([0, 0], [1, 0], [1, 1]))))))));
        Assert.Contains("did you mean depth", typo.Message);
        // The right key is taken.
        f.Run("studio.createPart", O(("name", "Belt"), ("def", Def(Braid("closedPath")))));
    }

    [Fact]
    public void A_key_a_part_already_had_is_kept_and_a_file_brought_in_is_never_refused_for_one()
    {
        var f = F();
        var made = (string)f.Run("studio.createPart", O(("name", "Box"), ("def", Def(O(("plane", "xy"), ("depth", 1), ("points", Pts([0, 0], [1, 0], [1, 1])))))))!["id"]!;
        var text = (string)f.Session.Query("studio.exportPart", O(("id", made)))!["text"]!;
        // A file of an older or another build, a key of its own on its body: brought in as it is.
        var file = JsonNode.Parse(text)!.AsObject();
        file["def"]!["bodies"]![0]!["legacyNote"] = "from another build";
        var g = F();
        var id = (string)g.Run("studio.importPart", O(("text", file.ToJsonString())))!["id"]!;
        var def = (JsonObject)g.Model.Get(id)!.Attrs["def"]!.DeepClone();
        Assert.Equal("from another build", (string?)def["bodies"]![0]!["legacyNote"]);
        // Its definition sent back changed (the editor's round trip) keeps it; a new unknown key is still refused.
        def["bodies"]![0]!["depth"] = 2;
        g.Run("studio.updatePart", O(("id", id), ("def", def.DeepClone())));
        def["bodies"]![0]!["closed"] = true;
        Assert.Throws<CommandException>(() => g.Run("studio.updatePart", O(("id", id), ("def", def))));
    }

    // ------------------------------------------------------------ 10: an outlined wall opening's coordinates

    [Fact]
    public void An_outlined_opening_takes_its_profile_relative_to_itself_with_profileIn_opening()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0, height: 3);
        var thick = Walls.Section(f.Model, f.Model.Get(wall)!).Sum(b => b.To - b.From);
        var whole = Volume(f, wall);
        // The same triangle as the wall's (3, 1), (5, 1), (4, 2.5): across from its middle, up from its sill, at 4 m along, 1 m up.
        var r = f.Run("architecture.addWallOpening", O(("wallId", wall), ("profileIn", "opening"), ("along", 4), ("sill", 1),
            ("profile", Pts([-1, 0], [1, 0], [0, 1.5]))))!;
        var o = f.Model.Get((string)r["id"]!)!;
        Assert.Equal(4, o.Num("along"), 9);
        Assert.Equal(1, o.Num("sill"), 9);
        Assert.Equal(2, o.Num("width"), 9);
        Assert.Equal(whole - 1.5 * thick, Volume(f, wall), 6);
        // What it gives back is what it stores: the profile relative to the opening, with its place.
        Assert.True(JsonNode.DeepEquals(o.Attrs["profile"], r["profile"]));
        Assert.Equal(4, (double)r["along"]!, 9);
        Assert.Equal(1, (double)r["sill"]!, 9);
        // The default stays the wall's coordinates; another word is refused.
        var g = F();
        var w2 = g.Wall(0, 0, 8, 0, height: 3);
        var r2 = g.Run("architecture.addWallOpening", O(("wallId", w2), ("profile", Pts([3, 1], [5, 1], [4, 2.5]))))!;
        Assert.True(JsonNode.DeepEquals(o.Attrs["profile"], r2["profile"]));
        Assert.Throws<CommandException>(() => g.Run("architecture.addWallOpening", O(("wallId", w2), ("profileIn", "face"), ("profile", Pts([3, 1], [5, 1], [4, 2.5])))));
    }
}
