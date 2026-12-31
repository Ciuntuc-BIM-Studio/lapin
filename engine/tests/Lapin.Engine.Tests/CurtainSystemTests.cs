using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Curtain systems (forum topics 345 and 332, docs/plan-curtain-systems.md, decisions 1460-1467): the curtain wall's grid engine on a
/// horizontal or sloped plane drawn as an outline in plan; members, panels, posts, quantities, IFC by use.
/// </summary>
public class CurtainSystemTests
{
    static JsonArray Pts(params (double X, double Y)[] p) => new(p.Select(q => (JsonNode)new JsonArray(q.X, q.Y)).ToArray());

    /// <summary>A glazed type: a 1 m grid both ways (max 1), 50 × 150 members, boundary members on.</summary>
    static string GridType(Fixture f, string use = "glazing", string join = "butt", string grid = "both", bool edge = true, JsonObject? extra = null)
    {
        var spec = CurtainSpec.Default with { U = new CurtainGrid("max", Spacing: 1), V = new CurtainGrid("max", Spacing: 1), Edge = edge };
        var system = new JsonObject { ["use"] = use, ["join"] = join, ["grid"] = grid, ["panel"] = "glass" };
        foreach (var (k, v) in extra ?? []) system[k] = v?.DeepClone();
        return (string)f.Run("architecture.createCurtainSystemType", new JsonObject { ["name"] = "Grid 1000", ["spec"] = spec.ToJson(), ["system"] = system })!["id"]!;
    }

    static string Add(Fixture f, string type, JsonArray points, double pitch = 0, double baseHeight = 3, int refEdge = 0) =>
        (string)f.Run("architecture.addCurtainSystem", new JsonObject { ["storeyId"] = f.Storey, ["points"] = points, ["pitch"] = pitch, ["baseHeight"] = baseHeight, ["refEdge"] = refEdge, ["typeId"] = type })!["id"]!;

    static double Q(Fixture f, string id, string set, string name) => f.Session.Quantities(id).Single(s => s.Name == set).Quantities.Single(q => q.Name == name).Value;

    static List<GeometryPart> Parts(Fixture f, string id, string role) => f.Session.Geometry(id)!.Parts.Where(p => p.Key!.StartsWith(role + ":", StringComparison.Ordinal)).ToList();

    [Fact]
    public void A_flat_4_by_3_rectangle_on_a_1_m_grid_has_3_and_2_inner_lines_12_panels_and_12_m2()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)));
        Assert.Equal(3, Parts(f, id, "mullion").Count);
        // Butted: across each of the 4 bays at each of the 2 inner levels.
        Assert.Equal(8, Parts(f, id, "transom").Count);
        Assert.Equal(12, Parts(f, id, "panel").Count);
        Assert.Equal(4, Parts(f, id, "edge").Count);
        Assert.Equal(12, Q(f, id, "Lapin_CurtainSystemQuantities", "PlanArea"), 9);
        Assert.Equal(12, Q(f, id, "Lapin_CurtainSystemQuantities", "TrueArea"), 9);
        Assert.Equal(14, Q(f, id, "Lapin_CurtainSystemQuantities", "Perimeter"), 9);
        // Flat at 3 m: every part within the members' depth of the plane.
        var zs = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).Select(v => v.Z).ToList();
        Assert.InRange(zs.Min(), 3 - 0.076, 3);
        Assert.InRange(zs.Max(), 3, 3 + 0.076);
        // The panels, members and boundary members cover the outline once: no glass where a member stands.
        var spec = CurtainSpec.Default;
        var panels = Q(f, id, "Lapin_CurtainSystemParts", "GlassArea");
        var members = (Q(f, id, "Lapin_CurtainSystemParts", "MullionLength") + Q(f, id, "Lapin_CurtainSystemParts", "TransomLength")) * spec.Mullion.Width;
        var boundary = 12 - (4 - 2 * spec.Mullion.Width) * (3 - 2 * spec.Mullion.Width);
        Assert.Equal(12, panels + members + boundary, 6);
        Assert.Equal(0, Q(f, id, "Lapin_CurtainSystemParts", "OpenAreaRatio"), 6);
    }

    [Fact]
    public void At_30_degrees_the_grid_divides_true_lengths_and_the_top_edge_stands_3_tan_30_higher()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)), pitch: 30);
        var cos = Math.Cos(Math.PI / 6);
        Assert.Equal(12, Q(f, id, "Lapin_CurtainSystemQuantities", "PlanArea"), 9);
        Assert.Equal(12 / cos, Q(f, id, "Lapin_CurtainSystemQuantities", "TrueArea"), 9);
        // 3 / cos 30° = 3.46 m up the slope: 4 bays of 0.87 m (3 inner levels), 16 panels.
        Assert.Equal(16, Parts(f, id, "panel").Count);
        var plane = CurtainSystems.PlaneOf(f.Model, f.Model.Get(id)!);
        Assert.Equal(3 + 3 * Math.Tan(Math.PI / 6), plane.ZAt(new Vec2(2, 3)), 9);
        Assert.Equal(3, plane.ZAt(new Vec2(2, 0)), 9);
        // The top boundary member reaches the top edge (within its depth across the plane).
        var top = Parts(f, id, "edge").Single(p => p.Key == "edge:2").Solid.Vertices.Max(v => v.Z);
        Assert.InRange(top, 3 + 3 * Math.Tan(Math.PI / 6), 3 + 3 * Math.Tan(Math.PI / 6) + 0.08);
        // Mullions run up the slope: each from the bottom boundary member to the top one, 3.46 m less the two.
        Assert.All(Parts(f, id, "mullion"), m => Assert.InRange(m.Solid.Vertices.Max(v => v.Z) - m.Solid.Vertices.Min(v => v.Z), 1.6, 1.85));
    }

    [Fact]
    public void A_triangle_is_covered_once_by_its_clipped_panels_and_members()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (0, 3)));
        var e = f.Model.Get(id)!;
        var l = CurtainSystems.LayoutOf(f.Model, e)!;
        double Area(IReadOnlyList<Vec2> p) => Math.Abs(Polygon2.SignedArea(p));
        var panels = l.Pieces.Where(p => p.Role == "panel").Sum(p => Area(p.Outline!));
        var edges = l.Pieces.Where(p => p.Role == "edge").Sum(p => Area(p.Outline!));
        var members = l.Pieces.Where(p => p.Role is "mullion" or "transom").Sum(p => p.Length * p.Section.Width);
        Assert.True(panels > 2, $"panels {panels}");
        // Within the slivers where a member's square end meets the slanted boundary and the cells under 20 mm dropped.
        Assert.InRange(panels + edges + members, 5.9, 6.05);
    }

    [Fact]
    public void Moving_one_corner_within_its_cell_keeps_every_key()
    {
        var f = new Fixture();
        var type = GridType(f);
        var id = Add(f, type, Pts((0, 0), (4, 0), (4, 3), (0, 3)));
        var before = f.Session.Geometry(id)!.Parts.Select(p => p.Key!).Where(k => !k.StartsWith("edge:")).ToHashSet();
        f.Run("architecture.updateCurtainSystem", new JsonObject { ["id"] = id, ["points"] = Pts((0, 0), (4, 0), (3.9, 2.95), (0, 3)), ["arcs"] = new JsonArray(0, 0, 0, 0) });
        var after = f.Session.Geometry(id)!.Parts.Select(p => p.Key!).Where(k => !k.StartsWith("edge:")).ToHashSet();
        Assert.Equal(before, after);
    }

    [Fact]
    public void A_cell_made_empty_by_its_key_leaves_its_panel_out_and_opens_the_area()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)));
        f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("panel:1:1"), ["kind"] = "empty" });
        Assert.Equal(11, Parts(f, id, "panel").Count);
        Assert.DoesNotContain(Parts(f, id, "panel"), p => p.Key == "panel:1:1");
        Assert.True(Q(f, id, "Lapin_CurtainSystemParts", "OpenAreaRatio") > 0.05);
        Assert.Throws<CommandException>(() => f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("panel:9:9"), ["kind"] = "opaque" }));
    }

    [Fact]
    public void Its_panels_and_members_dialog_reads_every_piece_in_plan_by_its_key_and_what_is_set_on_the_system()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)), pitch: 30);
        JsonArray Pieces() => (JsonArray)((JsonObject)f.Session.Query("architecture.curtainSystemCells", new JsonObject { ["id"] = id })!)["pieces"]!;
        JsonObject Piece(string key) => Pieces().OfType<JsonObject>().Single(p => (string)p["key"]! == key);
        var panels = Pieces().OfType<JsonObject>().Where(p => (string)p["role"]! == "panel").ToList();
        // One per panel built (the 3 m up the slope is longer than 3 m, so more rows than flat).
        var built = Parts(f, id, "panel").Count;
        Assert.True(built >= 12);
        Assert.Equal(built, panels.Count);
        Assert.All(panels, p => Assert.False((bool)p["own"]!));
        // In plan: the panels lie within the 4 × 3 m outline, sloped or not.
        Assert.All(panels, p => Assert.All((JsonArray)p["points"]!, q => { Assert.InRange((double)q![0]!, -1e-6, 4 + 1e-6); Assert.InRange((double)q[1]!, -1e-6, 3 + 1e-6); }));
        // A cell emptied stays listed, so it can be given its type's panel again.
        f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("panel:1:1"), ["kind"] = "empty" });
        Assert.True((bool)Piece("panel:1:1")["own"]!);
        Assert.Equal("panel:1:1", (string)Piece("panel:1:1")["cell"]!);
        f.Run("architecture.setCurtainSystemPanels", new JsonObject { ["id"] = id, ["keys"] = new JsonArray("panel:1:1"), ["kind"] = null });
        Assert.False((bool)Piece("panel:1:1")["own"]!);
        Assert.Equal(built, Parts(f, id, "panel").Count);
        // A member given a profile of its own reads as the system's own.
        var mullion = Pieces().OfType<JsonObject>().First(p => (string)p["role"]! == "mullion");
        var key = (string)mullion["key"]!;
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = new JsonArray(key), ["profile"] = new JsonObject { ["width"] = 0.08, ["depth"] = 0.2 } });
        Assert.True((bool)Piece(key)["own"]!);
        f.Run("architecture.setCurtainSystemMembers", new JsonObject { ["id"] = id, ["keys"] = new JsonArray(key), ["clear"] = true });
        Assert.False((bool)Piece(key)["own"]!);
    }

    [Fact]
    public void A_3_by_4_pergola_has_2_beams_under_its_rafters_and_4_posts_to_the_floor()
    {
        var f = new Fixture();
        var id = (string)f.Run("architecture.createCurtainSystemType", new JsonObject { ["preset"] = "pergola" })!["id"]!;
        var sys = Add(f, id, Pts((0, 0), (3, 0), (3, 4), (0, 4)), baseHeight: 2.6);
        var beams = Parts(f, sys, "mullion");
        var rafters = Parts(f, sys, "transom");
        Assert.Equal(2, beams.Count);
        // Rafters at 0.45 m up the 4 m (the rule's lines), and one on each edge.
        Assert.Equal(new CurtainGrid("spacing", Spacing: 0.45).Lines(4).Count + 2, rafters.Count);
        Assert.All(rafters, r => Assert.Equal(3, r.Solid.Vertices.Max(v => v.X) - r.Solid.Vertices.Min(v => v.X), 6));
        // Stacked: the beams under the plane, the rafters over it.
        Assert.All(beams, b => Assert.Equal(2.6, b.Solid.Vertices.Max(v => v.Z), 6));
        Assert.All(rafters, r => Assert.Equal(2.6, r.Solid.Vertices.Min(v => v.Z), 6));
        var posts = Parts(f, sys, "post");
        Assert.Equal(4, posts.Count);
        Assert.All(posts, p => { Assert.Equal(0, p.Solid.Vertices.Min(v => v.Z), 6); Assert.Equal(2.6 - 0.2, p.Solid.Vertices.Max(v => v.Z), 6); });
        Assert.Equal(4, Q(f, sys, "Lapin_CurtainSystemParts", "Posts"));
        Assert.Equal(4 * 2.4, Q(f, sys, "Lapin_CurtainSystemParts", "PostLength"), 6);
        Assert.Empty(Parts(f, sys, "panel"));
        // Over the plan's cut: drawn as overhead in plan, the posts cut.
        var plan = f.Session.Geometry(sys)!.Plan!;
        Assert.Contains(plan, p => p.Kind == "overhead");
        Assert.Equal(4, plan.Count(p => p.Kind == "heavy"));
    }

    [Fact]
    public void Louvres_at_45_degrees_leave_the_open_area_their_turned_width_leaves()
    {
        var f = new Fixture();
        // Blades only (one direction), 180 × 30 at 0.16 m, turned 45°, no edge members, open.
        var spec = CurtainSpec.Default with { V = new CurtainGrid("spacing", Spacing: 0.16), Transom = new CurtainSection(0.18, 0.03), Edge = false };
        var type = (string)f.Run("architecture.createCurtainSystemType", new JsonObject
        {
            ["spec"] = spec.ToJson(), ["system"] = new JsonObject { ["use"] = "shading", ["join"] = "stacked", ["grid"] = "v", ["panel"] = "empty", ["louvre"] = 45 },
        })!["id"]!;
        var id = Add(f, type, Pts((0, 0), (3, 0), (3, 3.2), (0, 3.2)));
        var blades = Parts(f, id, "transom");
        var n = blades.Count;
        var cover = n * 3 * 0.18 * Math.Cos(Math.PI / 4) + n * 3 * 0.03 * Math.Sin(Math.PI / 4);
        Assert.Equal(1 - cover / (3 * 3.2), Q(f, id, "Lapin_CurtainSystemParts", "OpenAreaRatio"), 6);
        // A blade turned 45° stands as high as its width and depth turned.
        var h = blades[1].Solid.Vertices.Max(v => v.Z) - blades[1].Solid.Vertices.Min(v => v.Z);
        Assert.Equal((0.18 + 0.03) * Math.Sin(Math.PI / 4), h, 6);
    }

    static string Ifc(Fixture f)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public void Sloped_glazing_is_written_as_an_IfcRoof_SHED_ROOF_over_its_members_and_plates_and_comes_back()
    {
        var f = new Fixture();
        var id = Add(f, GridType(f), Pts((0, 0), (4, 0), (4, 3), (0, 3)), pitch: 30);
        var ifc = Ifc(f);
        Assert.Contains(".SHED_ROOF.", ifc);
        Assert.Equal(1, ifc.Split("IFCROOF(").Length - 1);
        Assert.Equal(3, ifc.Split(".MULLION.").Length - 1);
        Assert.Contains("'TRANSOM'", ifc);
        Assert.Equal(16, ifc.Split(".CURTAIN_PANEL.").Length - 1);
        Assert.Contains("'LapinClass'", ifc);
        Assert.DoesNotContain("IFCBUILDINGELEMENTPROXY(", ifc);
        // The same GlobalIds at every export.
        Assert.Equal(ifc.Split('\n').Where(l => l.Contains("IFCPLATE(")).Select(l => l.Split(',')[0]), Ifc(f).Split('\n').Where(l => l.Contains("IFCPLATE(")).Select(l => l.Split(',')[0]));
        var path = Path.Combine(Path.GetTempPath(), $"cs-{Guid.NewGuid():N}.ifc");
        File.WriteAllText(path, ifc);
        try
        {
            var g = new Fixture();
            IfcImport.Run(g.Session, path, null, out _);
            var back = g.Model.OfClass(CurtainSystems.Class).Single();
            Assert.Equal(30, back.Num("pitch"), 9);
            Assert.Equal(4, CurtainSystems.Contour(back).Count);
            Assert.Equal(16, g.Session.Geometry(back.Id)!.Parts.Count(p => p.Key!.StartsWith("panel:")));
            Assert.Empty(g.Model.OfClass("IfcPlate"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_flat_glazed_roof_is_a_FLAT_ROOF_a_pergola_a_shading_device_with_beams_rafters_and_columns()
    {
        var f = new Fixture();
        Add(f, GridType(f), Pts((0, 0), (2, 0), (2, 2), (0, 2)));
        var pergola = (string)f.Run("architecture.createCurtainSystemType", new JsonObject { ["preset"] = "pergola" })!["id"]!;
        Add(f, pergola, Pts((5, 0), (8, 0), (8, 4), (5, 4)), baseHeight: 2.6);
        var ifc = Ifc(f);
        Assert.Contains(".FLAT_ROOF.", ifc);
        Assert.Contains("IFCSHADINGDEVICE(", ifc);
        Assert.Contains("'PERGOLA'", ifc);
        Assert.Contains("IFCBEAM(", ifc);
        Assert.Contains(".RAFTER.", ifc);
        Assert.Equal(4, ifc.Split("IFCCOLUMN(").Length - 1);
    }

    [Fact]
    public void A_curtain_system_too_small_for_its_boundary_members_or_too_steep_is_refused()
    {
        var f = new Fixture();
        var type = GridType(f);
        Assert.Throws<CommandException>(() => Add(f, type, Pts((0, 0), (0.08, 0), (0.08, 0.08), (0, 0.08))));
        Assert.Throws<CommandException>(() => Add(f, type, Pts((0, 0), (4, 0), (4, 3), (0, 3)), pitch: 85));
        Assert.Throws<CommandException>(() => Add(f, type, Pts((0, 0), (4, 0))));
    }
}
