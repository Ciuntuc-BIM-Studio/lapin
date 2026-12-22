using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Sagrada Família example's findings 1 and 12: a placed part (a proxy) was cut, without a word, by a column, a wall or a part
/// classed as a roof that overlapped it, so its copies stopped being instances of one body and a cut could leave it open; and a
/// wall drawn past the corner it is joined at cut what stood beyond its body. A placed part is now cut by the cut order only when
/// asked (its own <c>cutByOthers</c>, its part type's, or the project's "placed parts are cut"); a cut asked for keeps the body
/// closed and names what cut it; a wall's envelope ends where its joins end it.
/// </summary>
public sealed class PartCutByOthersTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    /// <summary>The finding's tube: a ring 4 m outside, 3.4 m inside, 30 m high, revolved about z.</summary>
    static JsonObject Tube() => new()
    {
        ["ifcClass"] = IfcClass.BuildingElementProxy,
        ["params"] = new JsonArray(),
        ["bodies"] = J(new JsonObject
        {
            ["name"] = "Tube", ["op"] = "revolve", ["plane"] = "xz", ["points"] = J(J(4, 0), J(4, 30), J(3.4, 30), J(3.4, 0)),
            ["axis"] = new JsonObject { ["at"] = J(0, 0), ["dir"] = J(0, 1) },
        }),
    };

    /// <summary>The finding's bone: a smooth loft of 12-gons 1.04 × 0.9 m scaled 1, 0.75, 0.55, 0.5, 0.55, 0.75, 1 up to 20 m, leaning 8°.</summary>
    static JsonObject Bone(string ifcClass)
    {
        static JsonArray Gon(double s)
        {
            var a = new JsonArray();
            for (var i = 0; i < 12; i++) a.Add(J(Math.Round(0.52 * s * Math.Cos(i * Math.PI / 6), 6), Math.Round(0.45 * s * Math.Sin(i * Math.PI / 6), 6)));
            return a;
        }
        double[] scales = [0.75, 0.55, 0.5, 0.55, 0.75, 1.0];
        var profiles = new JsonArray();
        for (var k = 0; k < scales.Length; k++) profiles.Add(new JsonObject { ["plane"] = "xy", ["points"] = Gon(scales[k]), ["offset"] = J(0, 0, Math.Round(20.0 * (k + 1) / 6, 4)) });
        return new()
        {
            ["ifcClass"] = ifcClass,
            ["params"] = new JsonArray(),
            ["bodies"] = J(new JsonObject
            {
                ["name"] = "Bone", ["op"] = "loft", ["smooth"] = true, ["plane"] = "xy", ["points"] = Gon(1), ["profiles"] = profiles,
                ["origin"] = J(0, 0, 0), ["rotate"] = J(0, -8, 0),
            }),
        };
    }

    static string Part(Fixture f, string name, JsonObject def) => (string)f.Run("studio.createPart", new JsonObject { ["name"] = name, ["def"] = def })!["id"]!;

    static string Place(Fixture f, string part, double x, double y, double z = 0, double? rotation = null)
    {
        var a = new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(x, y), ["z"] = z };
        if (rotation != null) a["rotation"] = rotation;
        return (string)f.Run("studio.placePart", a)!["id"]!;
    }

    static int Triangles(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => p.Tessellate().Indices.Length / 3);
    static int Open(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.OpenEdges(p.Solid));
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>Finding 1's repro: the tube a proxy, the bone a column standing in its wall: the tube stays its part's instance.</summary>
    [Fact]
    public void A_proxy_overlapped_by_a_column_part_stays_an_instance()
    {
        var f = F();
        var tube = Part(f, "tube", Tube());
        var bone = Part(f, "bone", Bone(IfcClass.Column));
        var free = Place(f, tube, 100, 0);
        var held = Place(f, tube, 0, 0);
        Place(f, bone, -1, 3.6);
        var alone = Triangles(f, free);
        Assert.Equal(alone, Triangles(f, held));
        var g = f.Session.Geometry(held)!;
        Assert.NotNull(g.Instance);
        Assert.Equal(f.Session.Geometry(free)!.Instance!.Body, g.Instance!.Body);
        Assert.Equal(0, Open(f, held));
    }

    /// <summary>A native wall through a placed part's copy leaves it whole, and so does a native column.</summary>
    [Fact]
    public void Native_walls_and_columns_do_not_cut_a_placed_part()
    {
        var f = F();
        var tube = Part(f, "tube", Tube());
        var free = Place(f, tube, 100, 0);
        var held = Place(f, tube, 0, 0);
        f.Wall(-10, 0, 10, 0, height: 10);
        Assert.Equal(Vol(f, free), Vol(f, held), 6);
        Assert.NotNull(f.Session.Geometry(held)!.Instance);
    }

    /// <summary>Finding 12: a lean-to roof part running over the gables' heads leaves all of them copies of one body.</summary>
    [Fact]
    public void A_roof_part_over_gable_proxies_leaves_them_instances()
    {
        var f = F();
        var gable = Part(f, "gable", new JsonObject
        {
            ["ifcClass"] = IfcClass.BuildingElementProxy,
            ["params"] = new JsonArray(),
            ["bodies"] = J(new JsonObject { ["name"] = "Gable", ["plane"] = "xz", ["points"] = J(J(0, 0), J(6, 0), J(3, 3)), ["depth"] = 0.4 }),
        });
        var roof = Part(f, "roof · lean-to", new JsonObject
        {
            ["ifcClass"] = IfcClass.Roof,
            ["params"] = new JsonArray(),
            ["bodies"] = J(new JsonObject { ["name"] = "Roof", ["plane"] = "xy", ["points"] = J(J(0, 0), J(30, 0), J(30, 8), J(0, 8)), ["depth"] = 0.3 }),
        });
        var gables = Enumerable.Range(0, 4).Select(i => Place(f, gable, i * 7, 0)).ToList();
        // The roof over the second and third gables' heads, a few centimetres into them.
        Place(f, roof, 6.5, -2, 2.95);
        var bodies = gables.Select(id => f.Session.Geometry(id)!).ToList();
        Assert.All(bodies, g => Assert.NotNull(g.Instance));
        Assert.Single(bodies.Select(g => g.Instance!.Body).Distinct());
        Assert.Single(gables.Select(id => Triangles(f, id)).Distinct());
    }

    /// <summary>Asked for on the copy (cutByOthers), the cut is made, the body stays closed and it names what cut it; one undo step.</summary>
    [Fact]
    public void A_part_cut_when_asked_stays_closed_and_names_its_cutter()
    {
        var f = F();
        var tube = Part(f, "tube", Tube());
        var bone = Part(f, "bone", Bone(IfcClass.Column));
        var held = Place(f, tube, 0, 0);
        var column = Place(f, bone, -1, 3.6);
        var whole = Vol(f, held);
        var ids = f.Model.Entities.Select(e => (e.Id, e.Str("globalId"))).ToList();
        f.Run("element.update", new JsonObject { ["id"] = held, ["attrs"] = new JsonObject { ["cutByOthers"] = true } });
        var g = f.Session.Geometry(held)!;
        Assert.True(Vol(f, held) < whole - 1e-3, "the column cuts the tube");
        Assert.Null(g.Instance);
        Assert.Equal(0, Open(f, held));
        var name = f.Model.Get(column)!.Name;
        Assert.Contains(g.Diagnostics ?? [], d => d.Contains(name, StringComparison.Ordinal) && d.Contains("tube", StringComparison.Ordinal));
        // The GlobalIds are the same ones.
        Assert.All(ids, x => Assert.Equal(x.Item2, f.Model.Get(x.Id)?.Str("globalId")));
        f.Session.Undo();
        Assert.Equal(whole, Vol(f, held), 6);
        Assert.NotNull(f.Session.Geometry(held)!.Instance);
    }

    /// <summary>The part type's setting holds for each of its copies; the project's for every part.</summary>
    [Fact]
    public void The_type_and_the_project_may_ask_for_cuts()
    {
        var f = F();
        var tube = Part(f, "tube", Tube());
        var held = Place(f, tube, 0, 0);
        f.Wall(-10, 0, 10, 0, height: 10);
        var whole = Vol(f, held);
        f.Run("element.update", new JsonObject { ["id"] = tube, ["attrs"] = new JsonObject { ["cutByOthers"] = true } });
        Assert.True(Vol(f, held) < whole - 1e-3);
        // A copy's own false wins over its type's true.
        f.Run("element.update", new JsonObject { ["id"] = held, ["attrs"] = new JsonObject { ["cutByOthers"] = false } });
        Assert.Equal(whole, Vol(f, held), 6);
        f.Run("element.update", new JsonObject { ["id"] = held, ["attrs"] = new JsonObject { ["cutByOthers"] = null } });
        f.Run("element.update", new JsonObject { ["id"] = tube, ["attrs"] = new JsonObject { ["cutByOthers"] = null } });
        Assert.Equal(whole, Vol(f, held), 6);
        f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
        Assert.True(f.Session.Query("cutOrder.partsCut", new JsonObject())!.GetValue<bool>());
        Assert.True(Vol(f, held) < whole - 1e-3);
        f.Session.Undo();
        Assert.Equal(whole, Vol(f, held), 6);
    }

    /// <summary>A project saved before keeps cutting its placed parts as it did (the upgrade turns the project's setting on).</summary>
    [Fact]
    public void A_project_saved_before_keeps_its_parts_cut()
    {
        var entities = new List<Entity>
        {
            new("p", IfcClass.Project, "Project", new JsonObject()),
            new("t", StudioModule.TypeClass, "tube", new JsonObject { ["def"] = Tube() }),
            new("i", IfcClass.BuildingElementProxy, "tube 1", new JsonObject { ["operation"] = "part" }),
        };
        var (up, _) = new PartCutsUpgrade().Upgrade(entities, []);
        var order = Assert.Single(up, e => e.Class == CutOrder.Class);
        Assert.True(order.Attrs[CutOrder.PartsCutKey]!.GetValue<bool>());
        Assert.Equal(ProjectRevs.PartCuts, (int)Json.Number(up.Single(e => e.Class == IfcClass.Project).Attrs[ProjectRevs.PartCutsKey])!);
        // One without parts, or already marked, is only marked.
        var (plain, _) = new PartCutsUpgrade().Upgrade([new("p", IfcClass.Project, "Project", new JsonObject())], []);
        Assert.DoesNotContain(plain, e => e.Class == CutOrder.Class);
        // A new project is made marked.
        var f = F();
        Assert.Equal(ProjectRevs.PartCuts, (int)Json.Number(Spatial.Project(f.Model)!.Attrs[ProjectRevs.PartCutsKey])!);
        Assert.False(f.Session.Query("cutOrder.partsCut", new JsonObject())!.GetValue<bool>());
    }

    /// <summary>
    /// Finding 12's second half: a tall wall ending on a lower one's run (a T) stops at the lower one's face, up its whole height; its
    /// envelope squared at its axis' end reached past that face over the lower wall and cut what stood on it there. It ends where its
    /// body does now; within its body it cuts as before.
    /// </summary>
    [Fact]
    public void A_wall_joined_past_its_body_cuts_nothing_beyond_it()
    {
        var f = F();
        var low = f.Wall(10, -5, 10, 5, height: 1.5);
        var tall = f.Wall(0, 0, 10, 0, height: 3);
        Assert.NotEmpty(Joins.Of(f.Model, tall));
        var max = f.Bounds(tall).Max;
        Assert.True(max.X < 9.9, $"the tall wall ends at the low one's face ({max.X})");
        // A Studio box on the low wall, 9.9 to 10.1 along, 1.6 to 2.6 up: clear of both walls' bodies.
        var box = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = J(10, 0, 1.6), ["width"] = 0.2, ["length"] = 0.2, ["height"] = 1 })!["id"]!;
        var (bmin, bmax) = f.Bounds(box);
        Assert.True(bmin.X >= 9.9 - 1e-9 && bmin.Z >= f.Bounds(low).Max.Z, "the box stands clear of both walls");
        Assert.Equal(0.2 * 0.2 * 1, Vol(f, box), 6);
        // Within the wall's body a box is cut as before.
        var inside = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = J(5, 0, 1.6), ["width"] = 0.2, ["length"] = 0.2, ["height"] = 1 })!["id"]!;
        Assert.True(Vol(f, inside) < 0.2 * 0.2 - 1e-3);
    }
}
