using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The Christmas model's findings (1,544 bulbs placed as Studio parts on the garden test project): placing a part cost a time that
/// grew with the model (decision 4495); an array whose step climbs made each copy a body of its own (a move step instead of its z,
/// decision 4496); a part near a wall, not cut by it, was built as its own body when the project cuts placed parts (decision 4497).
/// </summary>
public sealed class PlacementInstancingTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    /// <summary>A small closed body: an octahedron 4 cm across, a fixed mesh as the Christmas bulbs were.</summary>
    static string Bulb(Fixture f, string name = "Bulb")
    {
        const double r = 0.02;
        var v = J(r, 0, 0, -r, 0, 0, 0, r, 0, 0, -r, 0, 0, 0, r, 0, 0, -r);
        var t = J(0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5);
        var def = new JsonObject
        {
            ["ifcClass"] = "IfcFurnishingElement",
            ["sketches"] = new JsonArray(),
            ["bodies"] = J(new JsonObject { ["name"] = name, ["op"] = "mesh", ["mesh"] = new JsonObject { ["parts"] = J(new JsonObject { ["name"] = name, ["color"] = "#ffffff", ["v"] = v, ["t"] = t }) } }),
        };
        return (string)f.Run("studio.createPart", new JsonObject { ["name"] = name, ["def"] = def })!["id"]!;
    }

    static string Place(Fixture f, string part, double x, double y, double z) =>
        (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(x, y), ["z"] = z })!["id"]!;

    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>What one placed part's diff builds again: itself, not the parts placed before it.</summary>
    [Fact]
    public void Placing_a_part_builds_only_it()
    {
        var f = F();
        f.Wall(0, 0, 20, 0, height: 3);
        f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
        var bulb = Bulb(f);
        for (var i = 0; i < 40; i++) Place(f, bulb, i * 0.2, 5, 0.5);
        f.Session.Snapshot();
        var kept = f.Session.Catalog.CandidatesKept;
        var d = f.RunDiff("studio.placePart", new JsonObject { ["typeId"] = bulb, ["storeyId"] = f.Storey, ["at"] = J(30, 5), ["z"] = 0.5 });
        Assert.True(d.Render.Count <= 3, $"the diff drew {d.Render.Count} elements again");
        // The parts placed before are the same possible cutters as before (their storey's containment grew, nothing they read of it).
        Assert.True(f.Session.Catalog.CandidatesKept - kept >= 40, $"{f.Session.Catalog.CandidatesKept - kept} cutters kept of 40");
    }

    /// <summary>Finding 2a: an array whose step climbs gives its copies their z, not a move step: copies of one shared body.</summary>
    [Fact]
    public void An_array_climbing_keeps_its_copies_instances()
    {
        var f = F();
        var bulb = Bulb(f);
        var first = Place(f, bulb, 0, 0, 1);
        var r = f.Run("element.array", new JsonObject { ["id"] = first, ["kind"] = "row", ["fit"] = J(2.0, 0, 2.0), ["count"] = 5 })!;
        var ids = ((JsonArray)r["ids"]!).Select(x => (string)x!).Where(x => x != first).ToList();
        Assert.Equal(4, ids.Count);
        var body = f.Session.Geometry(first)!.Instance!.Body;
        foreach (var id in ids)
        {
            var e = f.Model.Get(id)!;
            Assert.Null(e.Attrs["features"]);
            var g = f.Session.Geometry(id)!;
            Assert.NotNull(g.Instance);
            Assert.Equal(body, g.Instance!.Body);
        }
        // Each a step up and along: the top copy at z 3.
        var zs = ids.Select(id => f.Model.Get(id)!.Num("z")).Order().ToList();
        Assert.Equal([1.5, 2.0, 2.5, 3.0], zs.Select(z => Math.Round(z, 6)).ToList());
        var top = f.Bounds(ids.First(id => Math.Abs(f.Model.Get(id)!.Num("z") - 3) < 1e-6));
        Assert.Equal(3.0, (top.Min.Z + top.Max.Z) / 2, 6);
        Assert.Equal(2.0, (top.Min.X + top.Max.X) / 2, 6);
    }

    /// <summary>A placed part moved up (3D Move) goes up by its z too.</summary>
    [Fact]
    public void A_part_moved_up_keeps_its_shared_body()
    {
        var f = F();
        var bulb = Bulb(f);
        var a = Place(f, bulb, 0, 0, 1);
        var b = Place(f, bulb, 1, 0, 1);
        f.Run("element.transform", new JsonObject { ["ids"] = J(b), ["op"] = "move", ["by"] = J(0, 0), ["up"] = 0.75 });
        Assert.Null(f.Model.Get(b)!.Attrs["features"]);
        Assert.Equal(1.75, f.Model.Get(b)!.Num("z"), 9);
        Assert.Equal(f.Session.Geometry(a)!.Instance!.Body, f.Session.Geometry(b)!.Instance!.Body);
    }

    /// <summary>Opened, a placed part whose steps are upright moves (an old array's) has them on its z, the same id and GlobalId.</summary>
    [Fact]
    public void An_old_climbing_copy_is_put_back_on_its_z_when_opened()
    {
        var f = F();
        var bulb = Bulb(f);
        var a = Place(f, bulb, 0, 0, 1);
        var b = Place(f, bulb, 1, 0, 1);
        var c = Place(f, bulb, 2, 0, 1);
        var es = f.Model.Entities.ToList();
        var rs = f.Model.Relations.ToList();
        Entity Old(Entity e, params JsonObject[] steps)
        {
            var attrs = e.CloneAttrs();
            attrs["features"] = new JsonArray([.. steps]);
            return e.With(attrs: attrs);
        }
        static JsonObject Move(double x, double y, double z) => new() { ["op"] = "move", ["by"] = J(x, y, z) };
        es = [.. es.Select(e => e.Id == b ? Old(e, Move(0, 0, 0.5), Move(0, 0, 0.25)) : e.Id == c ? Old(e, Move(0.1, 0, 0.5)) : e)];
        var gids = es.ToDictionary(e => e.Id, e => e.Str("globalId"));
        var g = F();
        g.Session.Load(es, rs, null);
        var nb = g.Model.Get(b)!;
        Assert.Null(nb.Attrs["features"]);
        Assert.Equal(1.75, nb.Num("z"), 9);
        Assert.Equal(gids[b], nb.Str("globalId"));
        Assert.Equal(g.Session.Geometry(a)!.Instance!.Body, g.Session.Geometry(b)!.Instance!.Body);
        // A move with a sideways part is left as it was: its own step.
        Assert.NotNull(g.Model.Get(c)!.Attrs["features"]);
        Assert.Equal(1.0, g.Model.Get(c)!.Num("z"), 9);
    }

    /// <summary>
    /// Finding 2b: with the project's "Cut placed parts" on (an older project's), a part 2 cm off a wall's face (its box within the
    /// wall's) is not cut, so it stays a copy of its shared body; one that does go into the wall is cut and is its own body.
    /// </summary>
    [Fact]
    public void A_part_near_a_wall_but_not_in_it_stays_an_instance()
    {
        var f = F();
        // A wall whose box takes in the bulbs: from (0, 0) to (6, 3), so its box is 6 × 3 in plan.
        var wall = f.Wall(0, 0, 6, 3, height: 3);
        f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
        var bulb = Bulb(f);
        var free = Place(f, bulb, 50, 50, 1);
        // Beside the wall's face along its length, 2 cm clear of the face: inside its box, outside its body.
        var dir = new Vec2(6, 3).Normalized();
        var n = new Vec2(-dir.Y, dir.X);
        var face = Vol(f, wall) / (Math.Sqrt(45) * 3) / 2; // half the wall's thickness: its face from its axis
        var at = dir * 3 + n * (face + 0.02 + 0.02); // the bulb's radius, then 2 cm clear
        var near = Place(f, bulb, at.X, at.Y, 1);
        var gn = f.Session.Geometry(near)!;
        Assert.NotNull(gn.Instance);
        Assert.Equal(f.Session.Geometry(free)!.Instance!.Body, gn.Instance!.Body);
        // One sunk half into the wall's face is cut, and says so.
        var sunk = dir * 2 + n * face;
        var into = Place(f, bulb, sunk.X, sunk.Y, 1);
        var gi = f.Session.Geometry(into)!;
        Assert.Null(gi.Instance);
        Assert.True(Vol(f, into) < Vol(f, free) - 1e-9);
        Assert.Contains(gi.Diagnostics ?? [], d => d.Contains("is cut by", StringComparison.Ordinal));
    }
}

/// <summary>
/// Finding 1 timed (decision 4495): the time of one placement does not grow with the parts already placed, as a ratio (Scaling: a
/// placement beside 450 parts against one beside 50, the best of several tries each, interleaved, the collection run alone). The bulbs
/// hang 2 cm off a long wall's face, in its box, so each one built asks the booleans whether the wall cuts it: before, every part
/// placed built every other again (the ratio past 3), now only itself and what its box meets.
/// </summary>
[Collection(Scaling.Serial)]
public sealed class PlacementCostTests
{
    static JsonArray J(params JsonNode?[] v) => new(v);

    sealed class Run
    {
        readonly Fixture _f = new(new ArchitectureModule(), new StructureModule(), new StudioModule());
        readonly string _bulb;
        readonly double _face;
        int _n;

        public Run(int parts)
        {
            var wall = _f.Wall(0, 0, 60, 60, height: 3);
            _f.Run("cutOrder.set", new JsonObject { ["partsCut"] = true });
            const double r = 0.02;
            var def = new JsonObject
            {
                ["ifcClass"] = "IfcFurnishingElement",
                ["sketches"] = new JsonArray(),
                ["bodies"] = J(new JsonObject
                {
                    ["name"] = "Bulb", ["op"] = "mesh",
                    ["mesh"] = new JsonObject { ["parts"] = J(new JsonObject { ["name"] = "Bulb", ["color"] = "#ffffff", ["v"] = J(r, 0, 0, -r, 0, 0, 0, r, 0, 0, -r, 0, 0, 0, r, 0, 0, -r), ["t"] = J(0, 2, 4, 2, 1, 4, 1, 3, 4, 3, 0, 4, 2, 0, 5, 1, 2, 5, 3, 1, 5, 0, 3, 5) }) },
                }),
            };
            _bulb = (string)_f.Run("studio.createPart", new JsonObject { ["name"] = "Bulb", ["def"] = def })!["id"]!;
            _face = _f.Session.Geometry(wall)!.Parts.Sum(p => Measure.Volume(p.Solid)) / (Math.Sqrt(7200) * 3) / 2 + 0.04;
            for (var i = 0; i < parts; i++) Place();
        }

        public void Place()
        {
            var (dir, side) = (new Vec2(1, 1).Normalized(), new Vec2(-1, 1).Normalized());
            var at = dir * (0.5 + _n % 450 * 0.17) + side * _face;
            _f.Run("studio.placePart", new JsonObject { ["typeId"] = _bulb, ["storeyId"] = _f.Storey, ["at"] = J(at.X, at.Y), ["z"] = 0.3 + _n / 450 * 0.2 });
            _n++;
        }

        public string Last => _f.Model.OfClass(IfcClass.BuildingElementProxy).Last().Id;
        public Fixture F => _f;
    }

    [Fact]
    public void Placing_a_part_costs_the_same_with_many_parts_placed()
    {
        var (few, many) = (new Run(50), new Run(450));
        void Five(Run r) { for (var i = 0; i < 5; i++) r.Place(); }
        Five(few); Five(many); // warm
        var best = Scaling.Best(6, () => Five(few), () => Five(many));
        Assert.True(best[1] < best[0] * 3, $"five placements took {best[0]:0.0} ms beside 50 parts and {best[1]:0.0} ms beside 450");
        Assert.NotNull(many.F.Session.Geometry(many.Last)!.Instance);
    }
}
