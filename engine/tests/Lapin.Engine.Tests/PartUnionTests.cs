using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Two findings of the Sagrada Família stress test on parts' definitions (decisions 4367-4368): a step that unites a part's bodies
/// (<c>{op: "union", of?}</c>), so a column made of twisted sections, each the intersection of two bodies, ends as one closed body
/// (finding 9); and a formula in a part's definition written with the Parts editor's leading <c>=</c> (finding 10).
/// </summary>
public sealed class PartUnionTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static JsonArray Pts(IEnumerable<Vec2> pts) => new([.. pts.Select(p => (JsonNode)J(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]);

    static List<Solid> Solids(Fixture f, string id) => [.. f.Session.Geometry(id)!.Parts.Select(p => p.Solid)];

    /// <summary>The notebook's granite star (8 points, Ø 1.40 m): the column's section.</summary>
    static List<Vec2> Star() => TwistedExtrusionTests.Star();

    /// <summary>The notebook's column: a square base, then two shaft sections, each the star twisted one way and the other, intersected.</summary>
    static JsonArray Column()
    {
        var b = new JsonArray(O(("name", "Base"), ("points", Pts([new(-0.5, -0.5), new(0.5, -0.5), new(0.5, 0.5), new(-0.5, 0.5)])), ("depth", 0.5)));
        for (var k = 0; k < 2; k++)
        {
            var z = 0.5 + k * 1.5;
            b.Add(O(("name", $"Section {k + 1} +"), ("points", Pts(Star())), ("depth", 1.5), ("twist", 11.25), ("offset", J(0, 0, z))));
            b.Add(O(("name", $"Section {k + 1} -"), ("points", Pts(Star())), ("depth", 1.5), ("twist", -11.25), ("offset", J(0, 0, z)), ("mode", "intersect")));
        }
        return b;
    }

    static (string Type, string Placed) Part(Fixture f, JsonObject def)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Column"), ("def", def)))!["id"]!;
        return (part, (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!);
    }

    [Fact]
    public void A_union_step_makes_a_column_of_intersected_sections_one_closed_body()
    {
        var f = F();
        var (_, apart) = Part(f, O(("bodies", Column())));
        var pieces = Solids(f, apart);
        Assert.Equal(3, pieces.Count);
        var whole = pieces.Sum(Measure.Volume);

        // Every body united: one closed body of the pieces' volume (they only touch).
        var (_, one) = Part(f, O(("bodies", Column()), ("features", J(O(("op", "union"))))));
        var body = Assert.Single(Solids(f, one));
        Assert.Equal(0, Measure.OpenEdges(body));
        Assert.Equal(whole, Measure.Volume(body), 3);

        // Only those named: the base stays apart; a later step on a united body's name reaches the body it went into.
        var (_, two) = Part(f, O(("bodies", Column()), ("features", J(O(("op", "union"), ("of", J("Section 1 +", "Section 2 +"))), O(("op", "move"), ("on", "Section 2 +"), ("by", J(0, 0, 1)))))));
        var left = Solids(f, two);
        Assert.Equal(2, left.Count);
        Assert.All(left, s => Assert.Equal(0, Measure.OpenEdges(s)));
        Assert.Equal(whole, left.Sum(Measure.Volume), 3);
        Assert.Contains(left, s => Measure.Bounds(s)!.Value.Max.Z > 3.5 + 1 - 1e-6);

        // A name that is not a body of the part, or a union of one body, refused when the definition is checked.
        Assert.Throws<CommandException>(() => f.Run("studio.createPart", O(("name", "Bad"), ("def", O(("bodies", Column()), ("features", J(O(("op", "union"), ("of", J("Section 1 +", "Nothing"))))))))));
        Assert.Throws<CommandException>(() => f.Run("studio.createPart", O(("name", "Bad"), ("def", O(("bodies", Column()), ("features", J(O(("op", "union"), ("of", J("Base"))))))))));
    }

    [Fact]
    public void The_editors_union_of_a_body_an_intersection_follows_adds_a_union_step()
    {
        var f = F();
        var (type, placed) = Part(f, O(("bodies", Column())));
        // Section 2 + joined to Section 1 + as a join would cut Section 1 away (Section 2 − intersects what it joined); a union step instead.
        f.Run("studio.boolean", O(("target", $"{type}#part:Section 1 +"), ("tools", J($"{type}#part:Section 2 +")), ("op", "union")));
        var def = Parts.DefOf(f.Model.Get(type)!)!;
        var step = Assert.Single((def["features"] as JsonArray ?? []).OfType<JsonObject>());
        Assert.Equal("union", (string?)step["op"]);
        Assert.Null(def["bodies"]![3]!["mode"]);
        var left = Solids(f, placed);
        Assert.Equal(2, left.Count);
        Assert.All(left, s => Assert.Equal(0, Measure.OpenEdges(s)));

        // A body nothing intersects afterwards is joined as before.
        var (plainType, _) = Part(f, O(("bodies", J(O(("name", "A"), ("points", Pts([new(0, 0), new(1, 0), new(1, 1), new(0, 1)])), ("depth", 1)),
            O(("name", "B"), ("points", Pts([new(0.5, 0), new(1.5, 0), new(1.5, 1), new(0.5, 1)])), ("depth", 1))))));
        f.Run("studio.boolean", O(("target", $"{plainType}#part:A"), ("tools", J($"{plainType}#part:B")), ("op", "union")));
        var plain = Parts.DefOf(f.Model.Get(plainType)!)!;
        Assert.Equal("join", (string?)plain["bodies"]![1]!["mode"]);
        Assert.Null(plain["features"]);
    }

    [Fact]
    public void A_formula_in_a_parts_definition_may_start_with_an_equals_sign()
    {
        var f = F();
        JsonObject Def(string half, string top) => O(("params", J(O(("key", "W"), ("default", 1.2)), O(("key", "H"), ("default", 2)))),
            ("bodies", J(O(("name", "Massing"), ("points", J(J("-" + half, "0"), J(half, "0"), J(half, top), J("-" + half, top))), ("depth", "=W/4")))));
        // As the Parts editor asks for it (=W), and without, the same body.
        var (_, withEq) = Part(f, Def("W/2", "=H"));
        var (_, without) = Part(f, Def("W/2", "H"));
        var (_, leading) = Part(f, O(("params", J(O(("key", "W"), ("default", 1.2)), O(("key", "H"), ("default", 2)))),
            ("bodies", J(O(("name", "Massing"), ("points", J(J("=-W/2", "=0"), J("=W/2", "0"), J("= W/2", "=H"), J("=-W/2", "H"))), ("depth", "=W/4"))))));
        Assert.Equal(1.2 * 2 * 0.3, Solids(f, withEq).Sum(Measure.Volume), 9);
        Assert.Equal(1.2 * 2 * 0.3, Solids(f, without).Sum(Measure.Volume), 9);
        Assert.Equal(1.2 * 2 * 0.3, Solids(f, leading).Sum(Measure.Volume), 9);
        // A derived parameter's formula too.
        var (_, derived) = Part(f, O(("params", J(O(("key", "W"), ("default", 1.2)), O(("key", "D"), ("formula", "=W/4")))),
            ("bodies", J(O(("name", "Massing"), ("points", J(J(0, 0), J(1, 0), J(1, 1), J(0, 1))), ("depth", "D"))))));
        Assert.Equal(0.3, Solids(f, derived).Sum(Measure.Volume), 9);
        // An equals sign alone is still refused.
        Assert.Throws<CommandException>(() => Part(f, O(("bodies", J(O(("name", "Massing"), ("points", J(J(0, 0), J(1, 0), J(1, 1), J(0, 1))), ("depth", "=")))))));
    }
}
