using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>Domes and panelled shells in Studio (docs/plan-studio-domes.md, decision 1138).</summary>
public class StudioDomeTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());

    static DomeShell Hemisphere(double span = 10) => DomeShell.Of("hemisphere", span, span, 0).Shell!;

    static (int V, int E, int F) Counts(DomeMesh m) => (m.Nodes.Count, m.Edges().Count, m.Cells.Count);

    [Fact]
    public void The_icosphere_has_ten_f_squared_plus_two_vertices()
    {
        var (v, f) = DomeTessellation.Icosphere(3);
        Assert.Equal(92, v.Count);
        Assert.Equal(180, f.Count);
    }

    [Theory]
    // 2V and 4V cut exactly at the equator (the classic hemispheres); 3V has no equator: the row it crosses is kept whole, the
    // 3V 5/8 net (61 hubs, 165 struts, 105 triangles), its lowest ring of fifteen slid up its meridians onto the base.
    [InlineData(2, 26, 65, 40)]
    [InlineData(3, 61, 165, 105)]
    [InlineData(4, 91, 250, 160)]
    public void A_geodesic_hemisphere_counts_its_nodes_members_and_cells(int frequency, int nodes, int edges, int cells)
    {
        var shell = Hemisphere();
        var m = DomeTessellation.Geodesic(shell, frequency);
        Assert.Equal((nodes, edges, cells), Counts(m));
        // A disc: V − E + F = 1. Every node on the sphere, the base level.
        Assert.Equal(1, nodes - edges + cells);
        Assert.True(DomePlanarity.ShellGap(m, shell) < 1e-9);
        Assert.All(Enumerable.Range(0, m.Nodes.Count), i => Assert.True(m.Nodes[i].Z > -1e-9));
        Assert.Equal(frequency * 5, Enumerable.Range(0, m.Nodes.Count).Count(m.OnBase));
    }

    [Fact]
    public void Goldberg_is_the_dual_of_the_geodesic_net_with_planar_cells_by_tangent_planes()
    {
        var shell = Hemisphere();
        var (seeds, ids) = DomeTessellation.GoldbergSeeds(shell, 3);
        var m = DomeTessellation.Tangent(shell, seeds, ids, balanced: true);
        // One cell per geodesic node above the base: the 3V net's 61 less the 15 of its base ring.
        Assert.Equal(46, seeds.Count);
        Assert.Equal(46, m.Cells.Count);
        // The apex and the upper ring's five are the pentagons; the rest hexagons (those on the base cut by it).
        var interior = m.Cells.Where(c => !c.Loop.Any(m.OnBase)).ToList();
        Assert.Equal(6, interior.Count(c => c.Loop.Length == 5));
        Assert.All(interior.Where(c => c.Loop.Length != 5), c => Assert.Equal(6, c.Loop.Length));
        Assert.True(DomePlanarity.PerCell(m).Max() < 1e-8);
        Assert.Equal(1, Counts(m).V - Counts(m).E + Counts(m).F);
    }

    [Fact]
    public void A_voronoi_dome_planarized_by_tangent_planes_is_planar_to_a_hundredth_of_a_millimetre()
    {
        var spec = DomeSpec.Read(null, new JsonObject { ["shell"] = "hemisphere", ["span"] = 12, ["tessellation"] = "voronoi", ["cellCount"] = 60, ["seed"] = 7, ["relax"] = 3 });
        var b = DomeBuild.Of(spec);
        Assert.Empty(b.Problems);
        Assert.Equal("tangent", b.Method);
        Assert.Equal(60, b.Cells.Count);
        // On the shell the cells are far from planar; their tangent planes make them planar (< 0.01 mm).
        Assert.True(b.PlanarityBefore > 0.005, $"before {b.PlanarityBefore * 1000:0.###} mm");
        Assert.True(b.PlanarityAfter < 1e-5, $"after {b.PlanarityAfter * 1000:0.#####} mm");
        // The planes moved in by half their gap: the polyhedron straddles the shell, within 3 % of the radius.
        Assert.True(b.ShellGap < 0.18, $"gap {b.ShellGap * 1000:0} mm");
        Assert.Equal(1, Counts(b.Mesh).V - Counts(b.Mesh).E + Counts(b.Mesh).F);
        // Seeded: the same settings give the same cells.
        var again = DomeTessellation.VoronoiSeeds(b.Shell!, 60, 7, 3, 0).Seeds;
        Assert.Equal(DomeTessellation.VoronoiSeeds(b.Shell!, 60, 7, 3, 0).Seeds, again);
    }

    [Fact]
    public void Voronoi_on_an_elliptic_cap_is_planar_too()
    {
        var spec = DomeSpec.Read(null, new JsonObject { ["shell"] = "cap", ["span"] = 14, ["spanY"] = 9, ["rise"] = 3, ["tessellation"] = "voronoi", ["cellCount"] = 40, ["gradient"] = 0.5 });
        var b = DomeBuild.Of(spec);
        Assert.Empty(b.Problems);
        Assert.True(b.PlanarityAfter < 1e-5);
        Assert.Equal(3, b.Shell!.Rise, 9);
    }

    [Fact]
    public void A_honeycomb_is_seeded_along_the_shells_arcs_and_planar()
    {
        var b = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["span"] = 10, ["tessellation"] = "honeycomb", ["cellSize"] = 1.5 }));
        Assert.Empty(b.Problems);
        // The hemisphere's 157 m² over hexagons of 1.95 m²: about eighty.
        Assert.InRange(b.Cells.Count, 70, 100);
        Assert.True(b.PlanarityAfter < 1e-5);
        Assert.True(b.ShellGap < 0.15, $"gap {b.ShellGap * 1000:0} mm");
        // The lattice's six-fold symmetry repeats the panels: far fewer shapes to cut than cells.
        Assert.True(b.DistinctPanels() * 3 < b.Cells.Count, $"{b.DistinctPanels()} shapes of {b.Cells.Count}");
    }

    [Fact]
    public void The_iterative_planarizer_brings_a_lamella_dome_under_a_millimetre()
    {
        var spec = DomeSpec.Read(null, new JsonObject
        {
            ["shell"] = "hemisphere", ["span"] = 10, ["tessellation"] = "lamella", ["meridians"] = 12, ["rings"] = 6, ["planarize"] = "iterative", ["tolerance"] = 1, ["closeness"] = 0.2,
        });
        var b = DomeBuild.Of(spec);
        Assert.Equal("iterative", b.Method);
        Assert.Empty(b.Problems);
        // The diamonds on the sphere are kites off their plane by centimetres; after, every one is within 1 mm.
        Assert.True(b.PlanarityBefore > 0.01, $"before {b.PlanarityBefore * 1000:0.#} mm");
        Assert.True(b.PlanarityAfter <= 0.001, $"after {b.PlanarityAfter * 1000:0.###} mm");
        // How close it stays to the hemisphere is reported (here within 3 % of the radius), the base nodes held on it.
        Assert.True(b.ShellGap < 0.15, $"gap {b.ShellGap * 1000:0} mm");
        Assert.All(Enumerable.Range(0, b.Mesh.Nodes.Count).Where(b.Mesh.OnBase), i => Assert.True(Math.Abs(b.Shell!.Distance(b.Mesh.Nodes[i])) < 1e-9));
    }

    [Fact]
    public void Triangles_and_round_ribbed_quads_need_no_correction()
    {
        Assert.Equal("triangles", DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "schwedler" })).Method);
        var ribbed = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "ribbed", ["planarize"] = "iterative" }));
        Assert.Equal("planar", ribbed.Method);
        Assert.True(ribbed.PlanarityAfter < 1e-9);
    }

    [Fact]
    public void A_random_fill_is_the_same_for_the_same_seed()
    {
        JsonObject S(int seed) => new() { ["tessellation"] = "geodesic", ["frequency"] = 4, ["fill"] = "random", ["fillShare"] = 30, ["fillSeed"] = seed, ["fillKind"] = "glass", ["fillOther"] = "opaque" };
        var a = DomeBuild.Of(DomeSpec.Read(null, S(5)));
        var c = DomeBuild.Of(DomeSpec.Read(null, S(6)));
        var kinds = (DomeBuild x) => string.Join(",", x.Cells.Select(k => k.Kind));
        Assert.Equal(kinds(a), kinds(DomeBuild.Of(DomeSpec.Read(null, S(5)), 0, 0)));
        Assert.NotEqual(kinds(a), kinds(c));
        // About the share asked: 160 cells, 30 % ± 8.
        Assert.InRange(a.Count("opaque"), 160 * 0.22, 160 * 0.38);
        Assert.Equal(160, a.Count("opaque") + a.Count("glass"));
    }

    [Fact]
    public void An_orientation_fill_makes_the_cells_facing_north_opaque()
    {
        var spec = DomeSpec.Read(null, new JsonObject { ["tessellation"] = "geodesic", ["frequency"] = 4, ["fill"] = "orientation", ["fillAzimuth"] = 0, ["fillSpread"] = 45, ["fillOther"] = "opaque" });
        var b = DomeBuild.Of(spec, northDeg: 0);
        Assert.True(b.Count("opaque") > 10);
        foreach (var c in b.Cells)
        {
            var az = Math.Abs(Math.Atan2(c.Normal.X, c.Normal.Y)) * 180 / Math.PI;
            if (Math.Abs(az - 45) < 0.5 || Math.Abs(Math.Abs(c.Normal.Z) - 0.97) < 0.005) continue;
            var facing = Math.Abs(c.Normal.Z) <= 0.97 && az <= 45;
            Assert.Equal(facing ? "opaque" : "glass", c.Kind);
        }
        // True north turned 90° (north is the plan's −x): other cells face it.
        var turned = DomeBuild.Of(spec, northDeg: 90);
        Assert.All(turned.Cells.Where(c => c.Kind == "opaque"), c => Assert.True(c.Normal.X < 0));
    }

    [Fact]
    public void A_height_band_and_an_entrance()
    {
        var b = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "geodesic", ["frequency"] = 4, ["fill"] = "height", ["fillHeight"] = 1, ["fillOther"] = "opaque" }));
        Assert.All(b.Cells, c => Assert.Equal(DomeTessellation.Centroid(c.Corners).Z < 1 ? "opaque" : "glass", c.Kind));
        var plain = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "geodesic", ["frequency"] = 4 }));
        var door = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "geodesic", ["frequency"] = 4, ["entranceWidth"] = 2, ["entranceHeight"] = 2.2, ["entranceAzimuth"] = 180 }));
        Assert.True(door.Count("open") >= 2);
        Assert.All(door.Cells.Where(c => c.Entrance), c => Assert.True(DomeTessellation.Centroid(c.Corners).Y < 0));
        Assert.True(door.Members.Count < plain.Members.Count);
    }

    [Fact]
    public void A_four_sided_pyramid_measures_as_worked_out_by_hand()
    {
        // Ribbed, four meridians and one ring: a square pyramid 5 m high on a circle of 5 m radius.
        var b = DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["tessellation"] = "ribbed", ["meridians"] = 4, ["rings"] = 1, ["span"] = 10 }));
        Assert.Equal(4, b.Cells.Count);
        Assert.Equal(50, b.Footprint, 6);
        Assert.Equal(250.0 / 3, b.Volume, 6);
        Assert.Equal(10 * Math.Sqrt(75), b.SurfaceArea, 6);
        Assert.Equal(10 * Math.Sqrt(75), b.Area("glass"), 6);
        Assert.Equal(8, b.Members.Count);
        Assert.Equal(8 * Math.Sqrt(50), b.MemberLength, 6);
        Assert.Equal(5, b.Nodes.Count);
        Assert.Equal(new SortedDictionary<int, int> { [3] = 4, [4] = 1 }, b.Valences());
        Assert.Equal(1, b.DistinctPanels());
        // A 2V hemisphere's 40 triangles are of two shapes.
        Assert.Equal(2, DomeBuild.Of(DomeSpec.Read(null, new JsonObject { ["frequency"] = 2 })).DistinctPanels());
    }

    static JsonObject Geodesic(double span) => new() { ["shell"] = "hemisphere", ["span"] = span, ["tessellation"] = "geodesic", ["frequency"] = 3, ["node"] = "none" };

    [Fact]
    public void Open_vents_turn_out_about_their_highest_side_and_shut_ones_stay_on_the_shell()
    {
        var f = F();
        JsonObject Spec(double open) { var s = Geodesic(10); s["fill"] = "all"; s["fillKind"] = "vent"; s["ventOpen"] = open; return s; }
        var shut = (string)f.Run("studio.addDome", new JsonObject { ["spec"] = Spec(0), ["at"] = new JsonArray(0.0, 0.0), ["storeyId"] = f.Storey })!["id"]!;
        var open = (string)f.Run("studio.addDome", new JsonObject { ["spec"] = Spec(30), ["at"] = new JsonArray(0.0, 0.0), ["storeyId"] = f.Storey })!["id"]!;
        Dictionary<string, Solid> Vents(string id) => f.Session.Geometry(id)!.Parts.Where(p => p.Key!.StartsWith("dome-panel:", StringComparison.Ordinal)).ToDictionary(p => p.Key!, p => p.Solid);
        var (a, b) = (Vents(shut), Vents(open));
        Assert.Equal(105, a.Count);
        Assert.Equal(a.Keys.ToHashSet(), b.Keys.ToHashSet());
        var moved = 0;
        foreach (var (key, s0) in a)
        {
            var s1 = b[key];
            // Turned about its top side: that side's two corners stay where they were, the panel's middle goes out from the dome's centre.
            Assert.True(Enumerable.Range(0, s0.Vertices.Length).Count(i => (s0.Vertices[i] - s1.Vertices[i]).Length < 1e-6) >= 2, $"{key}: no hinge kept");
            Vec3 Mid(Solid s) => s.Vertices.Aggregate(default(Vec3), (q, v) => q + v) * (1.0 / s.Vertices.Length);
            var (m0, m1) = (Mid(s0), Mid(s1));
            if ((m1 - m0).Length > 0.05) moved++;
            Assert.True(m1.Length >= m0.Length - 1e-6, $"{key}: in by {(m0.Length - m1.Length) * 1000:0} mm");
            Assert.Equal(Measure.Volume(s0), Measure.Volume(s1), 6);
        }
        Assert.Equal(a.Count, moved);

        // Each vent says its hinge and how it opens (element.bodies carries it): the shut panel turned by them is the open one.
        var bodies = f.Session.Query("element.bodies", new JsonObject { ["ids"] = new JsonArray(shut) })!;
        var part = bodies["elements"]![0]!["parts"]!.AsArray().First(p => ((string?)p!["key"])!.StartsWith("dome-panel:", StringComparison.Ordinal))!;
        var props = part["properties"]!;
        Assert.Equal("true", (string?)props["Operable"]);
        var h = ((string)props["Hinge"]!).Split(',').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var sense = int.Parse((string)props["OpeningSense"]!);
        var (ha, hb) = (new Vec3(h[0], h[1], h[2]), new Vec3(h[3], h[4], h[5]));
        var vent = (string)part["key"]!;
        var turned = a[vent].Vertices.Select(v => Features.Turn(v, ha, (hb - ha).Normalized(), sense * 30 * Math.PI / 180)).ToArray();
        Assert.All(Enumerable.Range(0, turned.Length), i => Assert.True((turned[i] - b[vent].Vertices[i]).Length < 1e-6));
    }

    [Fact]
    public void A_dome_is_one_undo_step_and_keeps_its_parts_keys_when_its_span_changes()
    {
        var f = F();
        var r = f.Run("studio.addDome", new JsonObject { ["spec"] = Geodesic(10), ["at"] = new JsonArray(20.0, 5.0), ["storeyId"] = f.Storey })!;
        var id = (string)r["id"]!;
        var keys = f.Session.Geometry(id)!.Parts.Select(p => p.Key).ToHashSet();
        Assert.Equal(105 + 165, keys.Count);
        Assert.Contains(keys, k => k!.StartsWith("dome-panel:g", StringComparison.Ordinal));
        // Where it stands: its base's middle at (20, 5).
        var bounds = Measure.Bounds(f.Session.Geometry(id)!.Parts.Select(p => p.Solid))!.Value;
        Assert.InRange((bounds.Min.X + bounds.Max.X) / 2, 19.8, 20.2);
        Assert.Equal(5, bounds.Max.Z, 1);

        f.Run("studio.updateDome", new JsonObject { ["id"] = id, ["spec"] = new JsonObject { ["span"] = 14.0 } });
        var after = f.Session.Geometry(id)!.Parts.Select(p => p.Key).ToHashSet();
        Assert.Equal(keys, after);
        Assert.Equal(7, Measure.Bounds(f.Session.Geometry(id)!.Parts.Select(p => p.Solid))!.Value.Max.Z, 1);

        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        Assert.Empty(f.Model.OfClass(Domes.TypeClass));
    }

    [Fact]
    public void Picked_cells_keep_their_fill_when_the_dome_is_rebuilt()
    {
        var f = F();
        var id = (string)f.Run("studio.addDome", new JsonObject { ["spec"] = Geodesic(10), ["storeyId"] = f.Storey })!["id"]!;
        // The cell at the apex, picked in plan: cycled from glass to opaque.
        var set = (JsonObject)f.Run("studio.setDomeCells", new JsonObject { ["id"] = id, ["point"] = new JsonArray(0.2, 0.1), ["kind"] = "cycle" })!["cells"]!;
        var cell = set.Single().Key;
        Assert.Equal("opaque", (string?)set[cell]);
        f.Run("studio.updateDome", new JsonObject { ["id"] = id, ["spec"] = new JsonObject { ["span"] = 12.0 } });
        var b = Domes.BuildOf(f.Model, f.Model.Get(id)!);
        Assert.Equal("opaque", b.Cells.Single(c => c.Id == cell).Kind);
        Assert.Equal(1, b.Count("opaque"));
        // Given back to the rule; undone, picked again.
        f.Run("studio.setDomeCells", new JsonObject { ["id"] = id, ["cells"] = new JsonArray(cell), ["kind"] = "rule" });
        Assert.Equal(0, Domes.BuildOf(f.Model, f.Model.Get(id)!).Count("opaque"));
        f.Session.Undo();
        Assert.Equal(1, Domes.BuildOf(f.Model, f.Model.Get(id)!).Count("opaque"));
    }

    [Fact]
    public void In_ifc_a_dome_is_an_assembly_of_members_and_plates_whose_globalids_survive_a_new_span()
    {
        var f = F();
        var id = (string)f.Run("studio.addDome", new JsonObject { ["spec"] = Geodesic(10), ["storeyId"] = f.Storey })!["id"]!;
        var dir = Directory.CreateTempSubdirectory("lapin-dome-ifc").FullName;
        try
        {
            HashSet<string> Ids(string text, string cls) => Regex.Matches(text, $"={cls}\\('([^']+)'").Select(x => x.Groups[1].Value).ToHashSet();
            var a = Path.Combine(dir, "a.ifc");
            IfcExport.Write(f.Session, a);
            var first = File.ReadAllText(a);
            Assert.Single(Ids(first, "IFCELEMENTASSEMBLY"));
            Assert.Equal(165, Ids(first, "IFCMEMBER").Count);
            Assert.Equal(105, Ids(first, "IFCPLATE").Count);
            f.Run("studio.updateDome", new JsonObject { ["id"] = id, ["spec"] = new JsonObject { ["span"] = 13.0 } });
            var b = Path.Combine(dir, "b.ifc");
            IfcExport.Write(f.Session, b);
            var second = File.ReadAllText(b);
            Assert.Equal(Ids(first, "IFCPLATE"), Ids(second, "IFCPLATE"));
            Assert.Equal(Ids(first, "IFCMEMBER"), Ids(second, "IFCMEMBER"));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_type_holds_the_system_and_the_dome_its_size()
    {
        var f = F();
        var r = f.Run("studio.addDome", new JsonObject { ["spec"] = Geodesic(10), ["storeyId"] = f.Storey })!;
        var (id, typeId) = ((string)r["id"]!, (string)r["typeId"]!);
        var type = f.Model.Get(typeId)!;
        Assert.Equal("geodesic", (string?)type.Attrs["spec"]!["tessellation"]);
        Assert.Null(type.Attrs["spec"]!["span"]);
        Assert.Equal(10.0, (double)f.Model.Get(id)!.Attrs["spec"]!["span"]!);
        // A second dome of the type follows the type's change of tessellation.
        var second = (string)f.Run("studio.addDome", new JsonObject { ["spec"] = new JsonObject { ["span"] = 6.0 }, ["typeId"] = typeId, ["at"] = new JsonArray(20.0, 0.0), ["storeyId"] = f.Storey })!["id"]!;
        f.Run("studio.updateDome", new JsonObject { ["id"] = id, ["spec"] = new JsonObject { ["tessellation"] = "voronoi", ["cellCount"] = 30 } });
        Assert.Equal(30, Domes.BuildOf(f.Model, f.Model.Get(second)!).Cells.Count);
        var report = (JsonObject)f.Session.Query("studio.domeReport", new JsonObject { ["id"] = second })!;
        Assert.Equal("tangent", (string?)report["method"]);
        Assert.Equal(30, (int)report["cells"]!);
        Assert.True(f.Session.Geometry(second)!.Parts.Count > 30);
    }
}
