using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A floor's exposed edges finished like the walls (forum topic 390, decision 1204): a balcony slab whose front and side are
/// rendered and plastered as the facade is, its underside plastered. The edges and the soffit painted in one step from the
/// floor (<c>architecture.finishSlabEdges</c>) with a wall type's exterior finish (kept in step with the type); the edge finish
/// wraps the soffit's and is mitred where two finished edges meet; listed by <c>architecture.slabEdgeFinishes</c>.
/// </summary>
public class SlabEdgeFinishTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-slab-edge-finish-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    static JsonArray Ring(params (double X, double Y)[] pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]);

    static string Slab4x3(Fixture f) => (string)f.Run("architecture.addSlab", new JsonObject
    {
        ["storeyId"] = f.Storey, ["points"] = Ring((0, 0), (4, 0), (4, 3), (0, 3)),
    })!["id"]!;

    static List<Entity> Zones(Fixture f, string host) => f.Model.OfClass(FinishZones.Class).Where(e => e.Str("hostId") == host).ToList();

    static Entity ZoneOn(Fixture f, string host, string face) => Zones(f, host).Single(z => z.Str("face") == face);

    static double Volume(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));

    static double Net(Fixture f, string id) =>
        f.Session.Quantities(id).Single(q => q.Name == "Qto_CoveringBaseQuantities").Quantities.Single(q => q.Name == "NetArea").Value;

    static string Library(Fixture f, string name) => (string)f.Run("architecture.surfaceFinishTypeFromLibrary", new JsonObject { ["name"] = name })!["id"]!;

    /// <summary>The default wall type (render 20 mm on its exterior, the right; a 250 mm core; plaster 15 mm inside), made by drawing a wall.</summary>
    static string WallType(Fixture f)
    {
        f.Wall(10, 0, 15, 0, height: 3);
        return f.Model.OfClass(IfcClass.WallType).First().Id;
    }

    [Fact]
    public void The_palette_offers_a_wall_types_exterior_and_interior_finish_from_the_face_outward()
    {
        var f = new Fixture();
        var type = WallType(f);
        var palette = ((JsonArray)f.Session.Query("architecture.finishPalette", new JsonObject())!).OfType<JsonObject>().ToList();
        var exterior = palette.Single(x => (string?)x["typeId"] == type && (string?)x["part"] == "exterior");
        Assert.Equal("wall", (string?)exterior["kind"]);
        Assert.Equal(["Render"], ((JsonArray)exterior["layers"]!).Select(l => (string)l!["material"]!));
        Assert.Equal(0.02, (double)((JsonArray)exterior["layers"]!)[0]!["thickness"]!, 9);
        var interior = palette.Single(x => (string?)x["typeId"] == type && (string?)x["part"] == "interior");
        Assert.Equal(0.015, ((JsonArray)interior["layers"]!).Sum(l => (double)l!["thickness"]!), 9);
    }

    /// <summary>
    /// The tester's balcony: its front (Edge[0], along y = 0) and its side (Edge[1], along x = 4) finished with the walls' exterior
    /// render, its underside with lime plaster, in one step. The edges come down over the soffit's plaster (they wrap it), meet at
    /// the outer corner with a mitre (the corner filled once), and are measured on the edge itself.
    /// </summary>
    [Fact]
    public void A_balcony_slabs_edges_and_soffit_take_the_walls_exterior_finish_in_one_step_wrapping_the_soffit()
    {
        var f = new Fixture();
        var type = WallType(f);
        var slab = Slab4x3(f);
        var sb = f.Bounds(slab);
        var h = sb.Max.Z - sb.Min.Z;
        var plaster = Library(f, "Lime plaster 25");
        const double render = 0.02, lime = 0.025;

        var r = (JsonObject)f.Run("architecture.finishSlabEdges", new JsonObject
        {
            ["id"] = slab, ["edges"] = new JsonArray("Edge[0]", "Edge[1]"), ["finishType"] = type, ["part"] = "exterior",
            ["soffit"] = new JsonObject { ["finishType"] = plaster },
        })!;
        Assert.Equal(3, ((JsonArray)r["ids"]!).Count);
        Assert.Equal(["Edge[0]", "Edge[1]", "Soffit"], Zones(f, slab).Select(z => z.Str("face")!).Order());

        var front = ZoneOn(f, slab, "Edge[0]");
        Assert.Equal("CLADDING", front.PredefinedType);
        Assert.Equal($"{f.Model.Get(type)!.Name} · exterior", FinishZones.FinishOf(f.Model, front).Name);
        Assert.Equal("CEILING", ZoneOn(f, slab, "Soffit").PredefinedType);

        // The front: 20 mm out of the edge, from under the soffit's plaster to the slab's top.
        var b = f.Bounds(front.Id);
        Assert.Equal(-render, b.Min.Y, 6);
        Assert.Equal(0, b.Max.Y, 6);
        Assert.Equal(sb.Min.Z - lime, b.Min.Z, 6);
        Assert.Equal(sb.Max.Z, b.Max.Z, 6);
        // Mitred at the corner with the side (x up to 4 + 20 mm there), plain at the west end where nothing meets it.
        Assert.Equal(0, b.Min.X, 6);
        Assert.Equal(4 + render, b.Max.X, 6);
        // The two edges together: their faces' strips and the corner square once, all the way down over the plaster.
        var side = ZoneOn(f, slab, "Edge[1]");
        Assert.Equal((4 * render + 3 * render + render * render) * (h + lime), Volume(f, front.Id) + Volume(f, side.Id), 6);
        // Measured on the edge itself: the wrap and the mitre are no area of it.
        Assert.Equal(4 * h, Net(f, front.Id), 6);
        Assert.Equal(3 * h, Net(f, side.Id), 6);
        // The soffit's plaster stays under the slab, inside its outline (the edges cover its ends).
        var s = f.Bounds(ZoneOn(f, slab, "Soffit").Id);
        Assert.Equal(sb.Min.Z - lime, s.Min.Z, 6);
        Assert.Equal(4, s.Max.X, 6);

        // One undo step takes the three away.
        f.Session.Undo();
        Assert.Empty(Zones(f, slab));
    }

    [Fact]
    public void An_edge_finish_with_no_soffit_finish_stops_at_the_slabs_underside_and_a_lone_edge_is_not_mitred()
    {
        var f = new Fixture();
        var slab = Slab4x3(f);
        var sb = f.Bounds(slab);
        var paint = Library(f, "Paint");
        f.Run("architecture.finishSlabEdges", new JsonObject { ["id"] = slab, ["edges"] = new JsonArray("Edge[2]"), ["finishType"] = paint });
        var b = f.Bounds(ZoneOn(f, slab, "Edge[2]").Id);
        Assert.Equal(sb.Min.Z, b.Min.Z, 6);
        Assert.Equal(0, b.Min.X, 6);
        Assert.Equal(4, b.Max.X, 6);
    }

    [Fact]
    public void Every_edge_of_an_l_shaped_slab_finished_closes_its_outer_corners_and_meets_at_the_inner_one()
    {
        var f = new Fixture();
        // An L: 4 × 3 with a 2 × 1.5 notch out of its north-east corner (one inner corner, five outer ones).
        var slab = (string)f.Run("architecture.addSlab", new JsonObject
        {
            ["storeyId"] = f.Storey, ["points"] = Ring((0, 0), (4, 0), (4, 1.5), (2, 1.5), (2, 3), (0, 3)),
        })!["id"]!;
        var sb = f.Bounds(slab);
        var h = sb.Max.Z - sb.Min.Z;
        const double t = 0.01;
        f.Run("architecture.finishSlabEdges", new JsonObject
        {
            ["id"] = slab, ["layers"] = new JsonArray(new JsonObject { ["material"] = "Edge render", ["thickness"] = t }), ["name"] = "Render 10",
        });
        var zones = Zones(f, slab);
        Assert.Equal(6, zones.Count);
        // The ring round the L, t wide, filled once at every outer corner and not twice at the inner one: the L grown by t (its
        // two rectangles each grown, their overlap once) less the L.
        var grown = (4 + 2 * t) * (1.5 + 2 * t) + (2 + 2 * t) * (3 + 2 * t) - (2 + 2 * t) * (1.5 + 2 * t);
        var ring = grown - (4 * 1.5 + 2 * 1.5);
        Assert.Equal(ring * h, zones.Sum(z => Volume(f, z.Id)), 5);
    }

    [Fact]
    public void The_floors_edges_are_listed_with_their_finishes_and_cleared_in_one_step()
    {
        var f = new Fixture();
        var slab = Slab4x3(f);
        var paint = Library(f, "Paint");
        f.Run("architecture.finishSlabEdges", new JsonObject { ["id"] = slab, ["edges"] = new JsonArray("Edge[0]", "Edge[3]"), ["finishType"] = paint, ["soffit"] = true });
        var list = (JsonObject)f.Session.Query("architecture.slabEdgeFinishes", new JsonObject { ["id"] = slab })!;
        var edges = ((JsonArray)list["edges"]!).OfType<JsonObject>().ToList();
        Assert.Equal(4, edges.Count);
        Assert.Equal("Edge[0]", (string?)edges[0]["role"]);
        Assert.Equal("Edge 1", (string?)edges[0]["label"]);
        Assert.Equal(4, (double)edges[0]["length"]!, 6);
        // Edge 1 runs along y = 0: it faces south.
        Assert.Equal(-1, (double)((JsonArray)edges[0]["facing"]!)[1]!, 6);
        Assert.Equal("Paint", (string?)edges[0]["finish"]);
        Assert.Null(edges[1]["finish"]);
        Assert.Equal("Paint", (string?)edges[3]["finish"]);
        Assert.Equal("Paint", (string?)list["soffit"]!["finish"]);

        f.Run("architecture.finishSlabEdges", new JsonObject { ["id"] = slab, ["edges"] = new JsonArray("Edge[0]", "Edge[3]"), ["clear"] = true, ["soffit"] = true });
        Assert.Empty(Zones(f, slab));
        f.Session.Undo();
        Assert.Equal(3, Zones(f, slab).Count);
    }

    [Fact]
    public void An_edge_finished_from_a_wall_type_follows_the_type_and_goes_to_ifc_as_a_cladding_of_the_floor()
    {
        var f = new Fixture();
        var type = WallType(f);
        var slab = Slab4x3(f);
        f.Run("architecture.finishSlabEdges", new JsonObject { ["id"] = slab, ["edges"] = new JsonArray("Edge[0]"), ["finishType"] = type, ["part"] = "exterior" });
        var front = ZoneOn(f, slab, "Edge[0]");
        Assert.Equal(-0.02, f.Bounds(front.Id).Min.Y, 6);
        // The type's exterior render made 30 mm: the edge follows.
        var layers = LayerSets.LayersOf(f.Model, type).Select(l => LayerSets.SpecOf(f.Model, l)).ToList();
        var json = new JsonArray(layers.Select((l, i) => (JsonNode)new JsonObject
        {
            ["material"] = l.Material, ["thickness"] = i == 0 ? 0.03 : l.Thickness, ["core"] = l.Core,
        }).ToArray());
        f.Run("architecture.updateWallType", new JsonObject { ["id"] = type, ["layers"] = json });
        Assert.Equal(-0.03, f.Bounds(front.Id).Min.Y, 6);

        var path = Path.Combine(_dir, "edge.ifc");
        IfcExport.Write(f.Session, path);
        var step = StepFile.Read(path);
        var covering = Assert.Single(step.OfType("IFCCOVERING"));
        Assert.Equal(new StepEnum("CLADDING"), covering[8]);
        var rel = Assert.Single(step.OfType("IFCRELCOVERSBLDGELEMENTS"));
        Assert.Equal(step.OfType("IFCSLAB").Single().Id, ((StepRef)rel[4]!).Id);
    }
}
