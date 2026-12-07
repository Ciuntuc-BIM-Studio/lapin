using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Curtain systems, the rest of S5 and S6 (docs/plan-curtain-systems.md, decisions 1466-1467, 1490-1493): the slope arrow off the members,
/// the grid's own angle and origin, posts every n-th line with sloped tops, members' own styles, holes and arcs in the outline, and a
/// system laid on a picked face.
/// </summary>
public class CurtainSystemMoreTests
{
    static JsonArray Pts(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    static string GridType(Fixture f, CurtainGrid? u = null, CurtainGrid? v = null, bool edge = true, JsonObject? system = null)
    {
        var spec = CurtainSpec.Default with { U = u ?? new CurtainGrid("max", Spacing: 1), V = v ?? new CurtainGrid("max", Spacing: 1), Edge = edge };
        return (string)f.Run("architecture.createCurtainSystemType", new JsonObject { ["spec"] = spec.ToJson(), ["system"] = system ?? new JsonObject { ["use"] = "glazing" } })!["id"]!;
    }

    static string Add(Fixture f, string type, JsonArray points, double pitch = 0, double baseHeight = 3, JsonObject? more = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["points"] = points, ["pitch"] = pitch, ["baseHeight"] = baseHeight, ["typeId"] = type };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addCurtainSystem", a)!["id"]!;
    }

    static List<GeometryPart> Parts(Fixture f, string id, string role) => f.Session.Geometry(id)!.Parts.Where(p => p.Key!.StartsWith(role + ":", StringComparison.Ordinal)).ToList();
    static double Q(Fixture f, string id, string set, string name) => f.Session.Quantities(id).Single(s => s.Name == set).Quantities.Single(q => q.Name == name).Value;

    static double Dist(Vec2 q, Vec2 s, Vec2 t)
    {
        var d = t - s;
        var k = Math.Clamp(Vec2.Dot(q - s, d) / Vec2.Dot(d, d), 0, 1);
        return (q - (s + d * k)).Length;
    }

    [Fact]
    public void The_slope_arrow_stands_off_the_mullions()
    {
        var f = new Fixture();
        // 5 m on a 1.25 m grid: a mullion stands at 2.5, the reference edge's middle, where the arrow stood before.
        var id = Add(f, GridType(f, u: new CurtainGrid("max", Spacing: 1.25)), Pts((0, 0), (5, 0), (5, 3.5), (0, 3.5)), pitch: 15);
        var arrow = f.Session.Geometry(id)!.Plan!.First(p => !p.Closed && p.Points.Count == 2 && p.Kind is "overhead" or "symbol");
        var mullions = CurtainSystems.LayoutOf(f.Model, f.Model.Get(id)!)!.Pieces.Where(p => p.Role == "mullion").ToList();
        Assert.Equal(3, mullions.Count);
        foreach (var m in mullions)
            foreach (var q in arrow.Points)
                Assert.True(Dist(q, new Vec2(m.From.X, 0), new Vec2(m.To.X, 3.5)) > m.Section.Width / 2 + 0.04, $"the arrow at {q} is on mullion {m.Key}");
    }

    [Fact]
    public void A_grid_turned_90_degrees_runs_its_mullions_along_the_reference_edge()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)), more: new JsonObject { ["gridAngle"] = 90 });
        var mullions = Parts(f, id, "mullion");
        // Lines across the 3 m up the slope now: 2 inner mullions, each along x.
        Assert.Equal(2, mullions.Count);
        Assert.All(mullions, m => Assert.True(m.Solid.Vertices.Max(v => v.X) - m.Solid.Vertices.Min(v => v.X) > 3.5));
        Assert.Equal(12, Parts(f, id, "panel").Count);
    }

    [Fact]
    public void A_grid_laid_from_its_own_origin_counts_its_lines_from_there()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f, u: new CurtainGrid("spacing", Spacing: 1, Justify: "start"), v: new CurtainGrid("count", 1)), Pts((0, 0), (4.5, 0), (4.5, 3), (0, 3)),
            more: new JsonObject { ["gridOrigin"] = new JsonArray(2.2, 0) });
        var l = CurtainSystems.LayoutOf(f.Model, f.Model.Get(id)!)!;
        var xs = l.Pieces.Where(p => p.Role == "mullion").Select(p => Math.Round(CurtainSystems.PlaneOf(f.Model, f.Model.Get(id)!).At(p.From.X, p.From.Y).X, 6)).OrderBy(x => x).ToList();
        Assert.Equal([0.2, 1.2, 2.2, 3.2, 4.2], xs);
        Assert.Contains(l.Pieces, p => p.Key == "mullion:0");
        Assert.Contains(l.Pieces, p => p.Key == "mullion:-1");
    }

    [Fact]
    public void Posts_every_line_stand_under_each_beam_end_their_tops_following_the_slope()
    {
        var f = new Fixture();
        var spec = CurtainSpec.Default with { U = new CurtainGrid("max", Spacing: 1.5), V = new CurtainGrid("spacing", Spacing: 0.5), Mullion = new CurtainSection(0.08, 0.2), Transom = new CurtainSection(0.05, 0.12), Edge = false };
        var type = (string)f.Run("architecture.createCurtainSystemType", new JsonObject
        {
            ["spec"] = spec.ToJson(),
            ["system"] = new JsonObject { ["use"] = "pergola", ["join"] = "stacked", ["panel"] = "empty", ["posts"] = new JsonObject { ["size"] = 0.12, ["every"] = 1 } },
        })!["id"]!;
        var id = Add(f, type, Pts((0, 0), (3, 0), (3, 6), (0, 6)), pitch: 10, baseHeight: 2.4);
        var posts = Parts(f, id, "post");
        // The four corners, and the middle beam's two ends.
        Assert.Equal(6, posts.Count);
        var tan = Math.Tan(10 * Math.PI / 180);
        foreach (var p in posts)
        {
            var top = p.Solid.Vertices.Where(v => v.Z > 1).ToList();
            Assert.Equal(0.12 * tan, top.Max(v => v.Z) - top.Min(v => v.Z), 6);
        }
    }

    [Fact]
    public void A_member_given_its_own_place_turns_alone()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)));
        double Width(string key) { var s = Parts(f, id, "mullion").Single(p => p.Key == key).Solid; return s.Vertices.Max(v => v.X) - s.Vertices.Min(v => v.X); }
        Assert.Equal(0.05, Width("mullion:1"), 6);
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("mullion:1"), ["place"] = new JsonObject { ["rotate"] = 90 } });
        Assert.Equal(0.15, Width("mullion:1"), 6);
        Assert.Equal(0.05, Width("mullion:2"), 6);
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("mullion:9"), ["plain"] = true }));
    }

    [Fact]
    public void A_hole_leaves_its_cells_open_and_is_framed_by_boundary_members()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (6, 0), (6, 4), (0, 4)), more: new JsonObject { ["holes"] = new JsonArray(Pts((2.3, 1.3), (3.7, 1.3), (3.7, 2.7), (2.3, 2.7))) });
        Assert.Equal(24 - 1.4 * 1.4, Q(f, id, "Lapin_CurtainSystemQuantities", "PlanArea"), 6);
        var l = CurtainSystems.LayoutOf(f.Model, f.Model.Get(id)!)!;
        Assert.Equal(4, l.Pieces.Count(p => p.Key.StartsWith("hole:0:")));
        // Nothing of glass over the hole's middle, and no member through it.
        bool Covers(CurtainSystemPiece p, Vec2 q) => Polygon2.Contains(p.Outline!, q) && !(p.Holes ?? []).Any(h => Polygon2.Contains(h, q));
        Assert.DoesNotContain(l.Pieces, p => p.Role == "panel" && Covers(p, new Vec2(3, 2)));
        Assert.DoesNotContain(l.Pieces, p => p.Role is "mullion" or "transom" && Dist(new Vec2(3, 2), p.From, p.To) < 0.6);
        // The glass, members and boundary members still cover what is left once.
        var spec = CurtainSpec.Default;
        double Area(IReadOnlyList<Vec2> o) => Math.Abs(Polygon2.SignedArea(o));
        var total = l.Pieces.Where(p => p.Role is "panel" or "edge").Sum(p => Area(p.Outline!) - (p.Holes ?? []).Sum(Area)) + l.Pieces.Where(p => p.Role is "mullion" or "transom").Sum(p => p.Length * p.Section.Width);
        Assert.Equal(24 - 1.4 * 1.4, total, 2);
        Assert.NotNull(f.Session.Geometry(id));
    }

    [Fact]
    public void An_arched_edge_is_laid_in_chords_its_boundary_members_named_by_the_edge()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)), more: new JsonObject { ["arcs"] = new JsonArray(0, 0, 0.6, 0) });
        var e = f.Model.Get(id)!;
        Assert.True(CurtainSystems.Built(e).Ring.Count > 6);
        Assert.True(Math.Abs(Q(f, id, "Lapin_CurtainSystemQuantities", "PlanArea") - 12) > 1);
        var edges = Parts(f, id, "edge").Select(p => p.Key!).ToList();
        Assert.Contains("edge:2", edges);
        Assert.Contains("edge:2.1", edges);
        Assert.Contains("edge:3", edges);
    }

    [Fact]
    public void On_a_roof_plane_the_system_lies_in_it_and_on_a_slab_flat_on_its_top()
    {
        var f = new Fixture();
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts((0, 0), (10, 0), (10, 6), (0, 6)) })!["id"]!;
        var type = GridType(f);
        var r = f.Run("architecture.addCurtainSystemOnFace", new JsonObject { ["hostId"] = roof, ["x"] = 5, ["y"] = 1, ["typeId"] = type, ["offset"] = 0 })!;
        var id = (string)r["id"]!;
        var e = f.Model.Get(id)!;
        var plane = CurtainSystems.PlaneOf(f.Model, e);
        Assert.True(e.Num("pitch") > 5);
        var tris = BodySampler.TrianglesOf(f.Model.Get(roof)!, f.Model, f.Session.Catalog);
        foreach (var q in new[] { new Vec2(5, 1), new Vec2(3, 0.8), new Vec2(7, 1.5) })
        {
            var top = tris.Where(t => t.Up).Select(t => BodySampler.ZAt(t, q)).OfType<double>().Max();
            Assert.Equal(top, plane.ZAt(q), 3);
        }
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Pts((20, 0), (24, 0), (24, 3), (20, 3)) })!["id"]!;
        var flat = (string)f.Run("architecture.addCurtainSystemOnFace", new JsonObject { ["hostId"] = slab, ["x"] = 22, ["y"] = 1, ["typeId"] = type })!["id"]!;
        var fe = f.Model.Get(flat)!;
        Assert.Equal(0, fe.Num("pitch"), 6);
        Assert.Equal(12, Q(f, flat, "Lapin_CurtainSystemQuantities", "PlanArea"), 3);
        var slabTop = BodySampler.TrianglesOf(f.Model.Get(slab)!, f.Model, f.Session.Catalog).Where(t => t.Up).Max(t => t.A.Z);
        Assert.Equal(slabTop + 0.075, CurtainSystems.PlaneOf(f.Model, fe).Z, 6);
    }
}
