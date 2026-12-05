using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// 3D to BIM (docs/plan-bimify.md, decision 1193; in-app idea #232): solids modelled freely, classed by their shape (a standing plate a
/// wall, a lying one a slab, a leaning one a roof, an upright bar a column, a level one a beam), the classes confirmed, and the boxes made
/// native walls, slabs, columns and beams within the fidelity gate; what differs stays the solid, classed. One undo step, ids kept.
/// </summary>
public class BimifyTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new StudioModule());

    static string Box(Fixture f, double x, double y, double width, double length, double height, double z = 0) =>
        (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "box", ["at"] = new JsonArray(x, y, z), ["width"] = width, ["length"] = length, ["height"] = height })!["id"]!;

    static JsonObject Item(JsonNode survey, string id) => survey["items"]!.AsArray().OfType<JsonObject>().Single(i => (string?)i["id"] == id);

    static JsonNode Classify(Fixture f, params string[] ids) => f.Session.Query("studio.classify", new JsonObject { ["ids"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]) })!;

    static JsonObject Bimify(Fixture f, bool convert, params (string Id, string Class)[] items) =>
        (JsonObject)f.Run("studio.bimify", new JsonObject
        {
            ["items"] = new JsonArray([.. items.Select(i => (JsonNode)new JsonObject { ["id"] = i.Id, ["class"] = i.Class })]),
            ["convert"] = convert,
        })!;

    [Fact]
    public void Boxes_are_read_as_walls_slabs_columns_and_beams_by_how_thin_or_long_they_are_and_how_they_stand()
    {
        var f = F();
        var wall = Box(f, 0, 0, 5, 0.3, 3);
        var slab = Box(f, 10, 0, 6, 4, 0.2);
        var column = Box(f, 20, 0, 0.4, 0.4, 3);
        var beam = Box(f, 30, 0, 0.3, 6, 0.5, 2.5);
        var cube = Box(f, 40, 0, 1, 1, 1);
        var round = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "cylinder", ["at"] = new JsonArray(50, 0), ["radius"] = 0.2, ["height"] = 3 })!["id"]!;
        var survey = Classify(f, wall, slab, column, beam, cube, round);
        Assert.Equal(IfcClass.Wall, (string?)Item(survey, wall)["class"]);
        Assert.Equal("standing", (string?)Item(survey, wall)["stands"]);
        Assert.Equal(0.3, (double)Item(survey, wall)["thickness"]!, 6);
        Assert.Equal(1, (double)Item(survey, wall)["confidence"]!);
        Assert.Equal(IfcClass.Slab, (string?)Item(survey, slab)["class"]);
        Assert.Equal(0.2, (double)Item(survey, slab)["thickness"]!, 6);
        Assert.Equal(IfcClass.Column, (string?)Item(survey, column)["class"]);
        Assert.Equal(IfcClass.Beam, (string?)Item(survey, beam)["class"]);
        // A cube says nothing: a proxy, little confidence; a round column fills less of its box, still a column.
        Assert.Equal(IfcClass.BuildingElementProxy, (string?)Item(survey, cube)["class"]);
        Assert.True((double)Item(survey, cube)["confidence"]! < 0.5);
        Assert.Equal(IfcClass.Column, (string?)Item(survey, round)["class"]);
        Assert.InRange((double)Item(survey, round)["confidence"]!, 0.7, 0.8);
        Assert.Equal("solid", (string?)Item(survey, wall)["kind"]);
        Assert.True((bool)Item(survey, wall)["convertible"]!);
        // A native wall is no free solid: left out, counted.
        var native = f.Wall(0, 10, 5, 10);
        Assert.Equal(1, (int)Classify(f, native)["skipped"]!["native"]!);
    }

    [Fact]
    public void A_plate_leaning_between_level_and_plumb_is_a_roof_and_a_leaning_bar_a_member()
    {
        // A 6 × 4 m plate 0.25 thick, pitched 30° about x.
        var (c, s) = (Math.Cos(Math.PI / 6), Math.Sin(Math.PI / 6));
        Vec3 P(double x, double y) => new(x, y * c, y * s);
        var normal = new Vec3(0, -s, c);
        var plate = Solids.Extrude([P(0, 0), P(6, 0), P(6, 4), P(0, 4)], [], normal * 0.25)!;
        var roof = BimifyShapes.Suggest([plate]);
        Assert.Equal(IfcClass.Roof, roof.Class);
        Assert.Equal("leaning", roof.Stands);
        Assert.Equal(0.25, roof.Box!.Thickness, 6);
        Assert.Equal(1, roof.Confidence);
        // A 0.2 × 0.2 rafter 5 m along the slope.
        var rafter = Solids.Extrude([P(0, 0), P(0.2, 0), P(0.2, 5), P(0, 5)], [], normal * 0.2)!;
        var member = BimifyShapes.Suggest([rafter]);
        Assert.Equal("IfcMember", member.Class);
        Assert.Equal(BimifyShapes.Bar, member.Shape);
    }

    [Fact]
    public void Confirmed_boxes_become_native_walls_slabs_columns_and_beams_keeping_their_ids_in_one_undo_step()
    {
        var f = F();
        var wall = Box(f, 2.5, 0, 5, 0.3, 3);
        var slab = Box(f, 10, 0, 6, 4, 0.2);
        var column = Box(f, 20, 0, 0.4, 0.4, 3);
        var beam = Box(f, 30, 0, 0.3, 6, 0.5, 2.5);
        // A wall extruded from a rectangle drawn on the plan: its sketch goes with it, as deleting it would.
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var rect = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(new JsonArray(0, 5), new JsonArray(4, 5), new JsonArray(4, 5.25), new JsonArray(0, 5.25)), ["closed"] = true };
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = rect })!["ids"]![0]!;
        var drawn = (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 2.8 })!["id"]!;
        var survey = Classify(f, drawn);
        Assert.Equal(IfcClass.Wall, (string?)Item(survey, drawn)["class"]);
        var made = Bimify(f, true, (drawn, "IfcWall"));
        Assert.Equal(drawn, (string?)Assert.Single(made["converted"]!.AsArray()));
        Assert.Equal(IfcClass.Wall, f.Model.Get(drawn)!.Class);
        Assert.Null(f.Model.Get(profile));
        var before = new[] { wall, slab, column, beam }.ToDictionary(id => id, f.Bounds);
        var r = Bimify(f, true, (wall, "IfcWall"), (slab, "IfcSlab"), (column, "IfcColumn"), (beam, "IfcBeam"));
        Assert.Equal(4, (int)r["classified"]!);
        Assert.Equal(4, r["converted"]!.AsArray().Count);
        Assert.Empty(r["kept"]!.AsArray());
        foreach (var (id, cls) in new[] { (wall, IfcClass.Wall), (slab, IfcClass.Slab), (column, IfcClass.Column), (beam, IfcClass.Beam) })
        {
            var e = f.Model.Get(id)!;
            Assert.Equal(cls, e.Class);
            Assert.Null(e.Str("operation"));
            Assert.False(StoredBodies.Has(e));
            Assert.Null(e.Attrs["imported"]);
            Assert.NotNull(Spatial.StoreyOf(f.Model, id));
            var (lo, hi) = f.Bounds(id);
            Assert.Equal(before[id].Min.X, lo.X, 3); Assert.Equal(before[id].Max.X, hi.X, 3);
            Assert.Equal(before[id].Min.Y, lo.Y, 3); Assert.Equal(before[id].Max.Y, hi.Y, 3);
            Assert.Equal(before[id].Min.Z, lo.Z, 3); Assert.Equal(before[id].Max.Z, hi.Z, 3);
        }
        // One undo step: the four solids back as they were.
        f.Session.Undo();
        foreach (var id in new[] { wall, slab, column, beam })
        {
            Assert.Equal("primitive", f.Model.Get(id)!.Str("operation"));
            Assert.Equal(IfcClass.BuildingElementProxy, f.Model.Get(id)!.Class);
            Assert.Null(f.Model.Get(id)!.Str("exportAs"));
        }
    }

    [Fact]
    public void A_shape_no_native_element_reproduces_stays_the_solid_classed_and_the_IFC_export_writes_its_class()
    {
        var f = F();
        // A wedge called a wall: no prism a wall is built from, so it stays a Studio solid, written as IfcWall.
        var wedge = (string)f.Run("studio.primitive", new JsonObject { ["shape"] = "wedge", ["at"] = new JsonArray(0, 0), ["width"] = 4, ["length"] = 0.3, ["height"] = 2 })!["id"]!;
        var group = (string)f.Run("group.create", new JsonObject { ["ids"] = new JsonArray(wedge), ["name"] = "Massing" })!["id"]!;
        var r = Bimify(f, true, (wedge, "IfcWall"));
        Assert.Empty(r["converted"]!.AsArray());
        var kept = Assert.Single(r["kept"]!.AsArray());
        Assert.False(string.IsNullOrEmpty((string?)kept!["why"]));
        var e = f.Model.Get(wedge)!;
        Assert.Equal("primitive", e.Str("operation"));
        Assert.Equal(IfcClass.Wall, e.Str("exportAs"));
        Assert.NotNull(Spatial.StoreyOf(f.Model, wedge));
        Assert.Contains(wedge, Groups.MembersOf(f.Model, group));
        // Classed only (convert off): a box stays a solid too, as the class asked.
        var box = Box(f, 10, 0, 6, 4, 0.2);
        r = Bimify(f, false, (box, "SLAB"));
        Assert.Equal(IfcClass.Slab, f.Model.Get(box)!.Str("exportAs"));
        Assert.Equal("primitive", f.Model.Get(box)!.Str("operation"));
        var dir = Directory.CreateTempSubdirectory("lapin-bimify").FullName;
        try
        {
            var path = Path.Combine(dir, "b.ifc");
            IfcExport.Write(f.Session, path);
            var text = File.ReadAllText(path);
            Assert.Contains("IFCWALL(", text);
            Assert.Contains("IFCSLAB(", text);
        }
        finally { Directory.Delete(dir, true); }
        // The survey now says each is classed already: its class stays the suggestion, whole.
        var survey = Classify(f, wedge);
        Assert.Equal(IfcClass.Wall, (string?)Item(survey, wedge)["class"]);
        Assert.True((bool)Item(survey, wedge)["classed"]!);
    }

    /// <summary>
    /// A slab whose edges a taper slopes (an extrusion 0.3 thick, flared out 10°): read by its face as a prism, the native slab is more
    /// than the gate allows off the solid (1 mm, 0.5 %), so the solid stays, classed, with why.
    /// </summary>
    [Fact]
    public void A_tapered_slab_measured_off_the_solid_by_the_fidelity_gate_stays_the_solid_classed()
    {
        var f = F();
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        var rect = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(6, 0), new JsonArray(6, 4), new JsonArray(0, 4)), ["closed"] = true };
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = rect })!["ids"]![0]!;
        var solid = (string)f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 0.3, ["taper"] = -10 })!["id"]!;
        Assert.Equal(IfcClass.Slab, (string?)Item(Classify(f, solid), solid)["class"]);
        var r = Bimify(f, true, (solid, "IfcSlab"));
        Assert.Empty(r["converted"]!.AsArray());
        Assert.StartsWith("it differs from the solid more than the gate allows", (string?)r["kept"]![0]!["why"]);
        var e = f.Model.Get(solid)!;
        Assert.Equal("extrude", e.Str("operation"));
        Assert.Equal(IfcClass.Slab, e.Str("exportAs"));
        // Its sketch stays with it.
        Assert.NotNull(f.Model.Get(profile));
    }

    [Fact]
    public void Each_item_may_say_it_stays_a_solid_while_the_others_become_native()
    {
        var f = F();
        var (a, b) = (Box(f, 0, 0, 5, 0.3, 3), Box(f, 0, 5, 5, 0.3, 3));
        var r = (JsonObject)f.Run("studio.bimify", new JsonObject
        {
            ["items"] = new JsonArray(new JsonObject { ["id"] = a, ["class"] = "IfcWall" }, new JsonObject { ["id"] = b, ["class"] = "IfcWall", ["native"] = false }),
        })!;
        Assert.Equal(a, (string?)Assert.Single(r["converted"]!.AsArray()));
        Assert.Equal(IfcClass.Wall, f.Model.Get(a)!.Class);
        Assert.Equal("primitive", f.Model.Get(b)!.Str("operation"));
        Assert.Equal(IfcClass.Wall, f.Model.Get(b)!.Str("exportAs"));
    }

    [Fact]
    public void A_solid_in_a_boolean_is_classed_but_not_made_native()
    {
        var f = F();
        var wall = Box(f, 0, 0, 5, 0.3, 3);
        var hole = Box(f, 0, 0, 1, 1, 2);
        f.Run("studio.boolean", new JsonObject { ["op"] = "subtract", ["target"] = wall, ["tools"] = new JsonArray(hole) });
        Assert.False((bool)Item(Classify(f, wall), wall)["convertible"]!);
        var r = Bimify(f, true, (wall, "IfcWall"));
        Assert.Empty(r["converted"]!.AsArray());
        Assert.Equal("it takes part in a boolean", (string?)r["kept"]![0]!["why"]);
        Assert.Equal(IfcClass.Wall, f.Model.Get(wall)!.Str("exportAs"));
        Assert.Single(f.Model.Relations, x => x.Class == IfcClass.RelInterferesElements && x.Relating == wall);
    }

    [Fact]
    public void A_mesh_from_another_program_is_classed_and_made_a_native_slab()
    {
        // A 6 × 4 × 0.2 m box as another program meshes it (an OBJ).
        var pts = new[] { (0.0, 0.0, 0.0), (6, 0, 0), (6, 4, 0), (0, 4, 0), (0, 0, 0.2), (6, 0, 0.2), (6, 4, 0.2), (0, 4, 0.2) };
        var obj = new System.Text.StringBuilder("o Floor\n");
        foreach (var (x, y, z) in pts) obj.Append(System.FormattableString.Invariant($"v {x} {y} {z}\n"));
        foreach (var (a, b, c) in new[] { (1, 3, 2), (1, 4, 3), (5, 6, 7), (5, 7, 8), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 4, 8), (3, 8, 7), (4, 1, 5), (4, 5, 8) })
            obj.Append($"f {a} {b} {c}\n");
        var f = F();
        MeshImport.Run(f.Session, System.Text.Encoding.UTF8.GetBytes(obj.ToString()), "floor.obj", new JsonObject { ["up"] = "z" }, null, out _);
        var mesh = f.Model.Entities.Single(x => x.Str("source") == "floor.obj").Id;
        var item = Item(Classify(f, mesh), mesh);
        Assert.Equal("reference", (string?)item["kind"]);
        Assert.Equal(IfcClass.Slab, (string?)item["class"]);
        var r = Bimify(f, true, (mesh, (string)item["class"]!));
        Assert.Equal(mesh, (string?)Assert.Single(r["converted"]!.AsArray()));
        var slab = f.Model.Get(mesh)!;
        Assert.Equal(IfcClass.Slab, slab.Class);
        Assert.False(StoredBodies.Has(slab));
        var (lo, hi) = f.Bounds(mesh);
        Assert.Equal(6, hi.X - lo.X, 3); Assert.Equal(4, hi.Y - lo.Y, 3); Assert.Equal(0.2, hi.Z - lo.Z, 3);
    }
}
