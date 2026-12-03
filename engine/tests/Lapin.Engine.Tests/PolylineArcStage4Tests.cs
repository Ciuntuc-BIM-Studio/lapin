using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Polylines with arc sides, stage 4 (forum topic 344, decision 998): symbols and title blocks keep a polyline's arc sides (its
/// bulges as an item's <c>bulges</c>), drawn in chords by the one rule where they land, written to DXF as the polyline with its
/// bulges, and exploded or edited on their boards as polylines with arcs again; a polyline's heights on its arc sides go
/// between a side's ends by the length along the arc, in 3D, for converters, civil linework and a DXF's bent 3D polylines.
/// </summary>
public class PolylineArcStage4Tests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonObject Pl(bool closed, double[] bulges, params (double X, double Y)[] pts) => new Polyline(pts.Select(p => new Vec2(p.X, p.Y)).ToList(), closed, bulges).ToJson();
    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey, ["scale"] = 100 })!["id"]!;
    static string Draw(Fixture f, string view, JsonObject shape) =>
        (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(shape) })!["ids"]![0]!;
    static ViewMark Mark(Fixture f, string view, string id) => Views.Render(f.Session.Reader, f.Model.Get(view)!).Marks.Single(m => m.Owner == id);

    // A 2 × 2 square whose bottom bends out by bulge 1: a half circle about (1, 0), r 1, down to y = −1.
    static JsonObject BentSquare() => Pl(true, [1, 0, 0, 0], (0, 0), (2, 0), (2, 2), (0, 2));

    [Fact]
    public void Drafting_saved_as_a_symbol_keeps_its_arc_sides_draws_them_on_their_circle_writes_them_to_dxf_and_explodes_back()
    {
        var f = F();
        var plan = Plan(f);
        var id = Draw(f, plan, BentSquare());
        var made = f.Run("drafting.toSymbol", new JsonObject { ["viewId"] = plan, ["ids"] = new JsonArray(id), ["base"] = J(0, 0), ["name"] = "Bay", ["category"] = "other" })!;
        var symbol = (string)made["symbolId"]!;
        var instance = (string)made["instanceId"]!;
        // At 1:100 a metre is 10 paper mm; the bulges stay as they were.
        var item = Assert.Single(Symbols.DefOf(f.Model, symbol)!.Items)!.AsObject();
        Assert.Equal("polyline", (string?)item["type"]);
        Assert.Equal(4, item["pts"]!.AsArray().Count);
        Assert.Equal(20, (double)item["pts"]![1]![0]!, 6);
        Assert.Equal([1.0, 0, 0, 0], item["bulges"]!.AsArray().Select(b => (double)b!));

        // Drawn: the bent side's chords all on the circle about (1, 0), r 1, reaching y = −1.
        var lines = Mark(f, plan, instance).Lines.Where(l => l.Layer != "PICK").ToList();
        var low = lines.SelectMany(l => new[] { l.A, l.B }).Where(p => p.Y < -1e-9).ToList();
        Assert.True(low.Count > 4);
        Assert.All(low, p => Assert.Equal(1, (p - new Vec2(1, 0)).Length, 6));
        Assert.Equal(-1, lines.Min(l => Math.Min(l.A.Y, l.B.Y)), 6);
        // DXF: one LWPOLYLINE with its bulge, not chords.
        var dxf = Encoding.UTF8.GetString(Views.Dxf(f.Session.Reader, f.Model.Get(plan)!)).Replace("\r", "");
        Assert.Contains("\nLWPOLYLINE\n", dxf);
        Assert.Matches(@"\n\s*42\n", dxf);

        // Exploded: the polyline with its arc side again, as long and as big.
        var parts = f.Run("drafting.explodeSymbol", new JsonObject { ["id"] = instance })!["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
        var back = Assert.IsType<Polyline>(Drafts.ShapeOf(Assert.Single(parts)));
        Assert.True(back.HasArcs);
        Assert.Equal(4 + Math.PI / 2, Geo.Area(back)!.Value, 6);
        Assert.Equal(6 + Math.PI, Geo.Length(back), 6);
    }

    [Fact]
    public void A_symbol_turned_over_explodes_with_its_bulges_turned_round()
    {
        var f = F();
        var plan = Plan(f);
        var def = new JsonObject
        {
            ["scale"] = "annotation", ["category"] = "other",
            ["items"] = new JsonArray(new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(20, 0)), ["bulges"] = new JsonArray(1, 0), ["closed"] = false, ["stroke"] = 0.25 }),
        };
        var symbol = (string)f.Run("symbols.create", new JsonObject { ["name"] = "Arch", ["def"] = def })!["id"]!;
        var instance = (string)f.Run("drafting.placeSymbol", new JsonObject { ["viewId"] = plan, ["symbolId"] = symbol, ["at"] = J(0, 0), ["flipY"] = true })!["id"]!;
        // Bulge 1 from (0, 0) to (2, 0) bends below; turned over across its x it bends above.
        var top = Mark(f, plan, instance).Lines.Where(l => l.Layer != "PICK").Max(l => Math.Max(l.A.Y, l.B.Y));
        Assert.Equal(1, top, 6);
        var parts = f.Run("drafting.explodeSymbol", new JsonObject { ["id"] = instance })!["ids"]!.AsArray().Select(x => f.Model.Get((string)x!)!).ToList();
        var back = Assert.IsType<Polyline>(Drafts.ShapeOf(Assert.Single(parts)));
        Assert.Equal(-1, back.BulgeOf(0), 9);
        Assert.Equal(Math.PI, Geo.Length(back), 6);
    }

    [Fact]
    public void A_symbols_bulges_are_checked()
    {
        var f = F();
        JsonObject Def(JsonNode bulges) => new()
        {
            ["scale"] = "annotation", ["category"] = "other",
            ["items"] = new JsonArray(new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(20, 0)), ["bulges"] = bulges }),
        };
        Assert.Throws<CommandException>(() => f.Run("symbols.create", new JsonObject { ["name"] = "Bad", ["def"] = Def(new JsonArray(1, 0, 0)) }));
        Assert.Throws<CommandException>(() => f.Run("symbols.create", new JsonObject { ["name"] = "Bad", ["def"] = Def(new JsonArray("x", 0)) }));
        Assert.Throws<CommandException>(() => f.Run("symbols.create", new JsonObject { ["name"] = "Bad", ["def"] = Def(new JsonArray(1e9, 0)) }));
        f.Run("symbols.create", new JsonObject { ["name"] = "Good", ["def"] = Def(new JsonArray(0.5, 0)) });
    }

    [Fact]
    public void A_symbol_board_lays_arc_sides_as_arcs_and_an_edit_keeps_them()
    {
        var f = F();
        var def = new JsonObject
        {
            ["scale"] = "annotation", ["category"] = "other",
            ["items"] = new JsonArray(
                new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(20, 0), J(20, 20), J(0, 20)), ["bulges"] = new JsonArray(1, 0, 0, 0), ["closed"] = true, ["stroke"] = 0.25 },
                new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(30, 0), J(50, 0), J(50, 20)), ["bulges"] = new JsonArray(-1, 0, 0), ["closed"] = true, ["fill"] = "#ff0000", ["stroke"] = 0 }),
        };
        var symbol = (string)f.Run("symbols.create", new JsonObject { ["name"] = "Bent", ["def"] = def })!["id"]!;
        var before = f.Model.Get(symbol)!.Attrs["def"]!.ToJsonString();
        var view = (string)f.Run("drafting.editSymbol", new JsonObject { ["symbolId"] = symbol })!["viewId"]!;
        var shapes = Drafts.On(f.Model, view).Select(e => (e, Drafts.ShapeOf(e))).ToList();
        Assert.All(shapes, s => Assert.True(Assert.IsType<Polyline>(s.Item2).HasArcs));
        // Finished unchanged: the same, byte for byte.
        f.Run("drafting.finishSymbol", new JsonObject { ["viewId"] = view });
        Assert.Equal(before, f.Model.Get(symbol)!.Attrs["def"]!.ToJsonString());

        // Both moved 1 mm up: still bent, the filled one still filled.
        view = (string)f.Run("drafting.editSymbol", new JsonObject { ["symbolId"] = symbol })!["viewId"]!;
        var ids = new JsonArray([.. Drafts.On(f.Model, view).Select(e => (JsonNode)e.Id)]);
        f.Run("drafting.transform", new JsonObject { ["ids"] = ids, ["op"] = "move", ["by"] = J(0, 0.001) });
        f.Run("drafting.finishSymbol", new JsonObject { ["viewId"] = view });
        var items = Symbols.DefOf(f.Model, symbol)!.Items.Select(x => x!.AsObject()).ToList();
        Assert.Equal(1, (double)items[0]["bulges"]![0]!, 9);
        Assert.Equal(1, (double)items[0]["pts"]![0]![1]!, 6);
        Assert.Equal(-1, (double)items[1]["bulges"]![0]!, 9);
        Assert.Equal("#ff0000", (string?)items[1]["fill"]);
        Assert.Equal(1, (double)items[1]["pts"]![0]![1]!, 6);
    }

    [Fact]
    public void A_title_blocks_polyline_keeps_its_arc_sides_on_paper_and_in_dxf()
    {
        var f = F();
        var template = new JsonObject
        {
            ["w"] = 180, ["h"] = 50, ["anchor"] = "bottomRight",
            ["items"] = new JsonArray(new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(10, 10), J(30, 10)), ["bulges"] = new JsonArray(1, 0), ["closed"] = false, ["stroke"] = 0.25 }),
        };
        var id = (string)f.Run("titleBlock.create", new JsonObject { ["name"] = "Arched", ["template"] = template.DeepClone() })!["id"]!;
        var t = TitleBlockTemplate.From(f.Model.Get(id)!.Attrs["template"])!;
        Assert.Equal(1, Json.Number(t.Items[0]!["bulges"]![0]));
        // On paper (y down, the block's bottom-left at (0, 100)): a half circle about (20, 90), r 10, its chords on it, and one path.
        var pens = TitleBlocks.DrawItems(f.Model, t, 0, 100, _ => (false, null), []);
        var pen = pens.Single(p => p.Segments.Count > 0);
        Assert.True(pen.Segments.Count > 4);
        Assert.All(pen.Segments, s => Assert.Equal(10, (s.A - new Vec2(20, 90)).Length, 6));
        var path = Assert.Single(pen.Paths);
        // The page's y down turns the bulge round.
        Assert.Equal(-1, path.Bulges[0], 9);
        Assert.Single(pen.Curves);

        // On its board: a polyline with its arc side; refused bulges refuse the template.
        var view = (string)f.Run("drafting.editTitleBlock", new JsonObject { ["id"] = id })!["viewId"]!;
        Assert.Contains(Drafts.On(f.Model, view), e => Drafts.ShapeOf(e) is Polyline { HasArcs: true });
        f.Run("drafting.cancelTitleBlock", new JsonObject { ["viewId"] = view });
        template["items"]![0]!["bulges"] = new JsonArray(1, 0, 0);
        Assert.Throws<CommandException>(() => f.Run("titleBlock.create", new JsonObject { ["name"] = "Bad", ["template"] = template.DeepClone() }));
    }

    // An open polyline: a half circle below (0, 0)–(2, 0) (bulge 1, length π), then a straight side to (4, 0); heights 0, 1, 3.
    static Entity Sloped(double[] zs) => new("p", IfcClass.Annotation, "Polyline", new JsonObject
    {
        ["viewId"] = "v", ["layer"] = "0", ["shape"] = Pl(false, [1, 0, 0], (0, 0), (2, 0), (4, 0)), ["heights"] = new JsonArray([.. zs.Select(z => (JsonNode)z)]),
    }, Drafts.Predefined);

    [Fact]
    public void Heights_on_an_arc_side_go_by_the_length_along_the_arc_in_3d_for_converters_and_for_civil_linework()
    {
        var f = new Fixture(new DraftingModule(), new CivilModule());
        var e = Sloped([0, 1, 3]);
        // In 3D: the arc's chords, the height rising evenly along it (its lowest point, halfway, at 0.5), then the straight side.
        var run = Assert.Single(Drafts.Geometry3d(e, f.Model, null!)!.Lines!);
        Assert.True(run.Count > 4);
        var mid = run.Single(p => Math.Abs(p.X - 1) < 1e-9 && Math.Abs(p.Y + 1) < 1e-9);
        Assert.Equal(0.5, mid.Z, 9);
        Assert.All(run.Where(p => p.Y < -1e-9), p => Assert.Equal((Math.PI - Math.Atan2(-p.Y, p.X - 1)) / Math.PI, p.Z, 9));
        Assert.Equal(3, run[^1].Z, 9);
        Assert.Equal(new Vec3(4, 0, 3), run[^1]);

        // Converters read one height a chord point; civil linework the same points and heights.
        var s = LineworkConvert.Of(f.Model, e)!;
        Assert.Equal(s.Points.Count, s.Heights!.Count);
        Assert.Equal(run.Select(p => p.Z), s.Heights);
        var civil = LineworkElements.Points(e)!;
        Assert.Equal(run.Count, civil.Count);
        Assert.All(civil.Zip(run), x => Assert.Equal(x.Second.Z, x.First.Z, 9));

        // Heights that do not match the points draw nothing in space (as a straight polyline's).
        Assert.Null(Drafts.Geometry3d(Sloped([0, 1]), f.Model, null!));
    }

    [Fact]
    public void A_dxf_polyline_with_arc_sides_keeps_its_elevation()
    {
        static string Dxf(string entities) => string.Join("\n", "0", "SECTION", "2", "HEADER", "9", "$INSUNITS", "70", "6", "0", "ENDSEC", "0", "SECTION", "2", "ENTITIES", entities, "0", "ENDSEC", "0", "EOF");
        var pl = string.Join("\n", "0", "LWPOLYLINE", "8", "CONTOUR", "90", "3", "70", "0", "38", "102.5", "10", "0", "20", "0", "42", "1", "10", "2", "20", "0", "10", "4", "20", "0");
        var f = new Fixture(new DraftingModule(), new CivilModule());
        var plan = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;
        f.Run("drafting.importDxf", new JsonObject { ["viewId"] = plan, ["name"] = "contour.dxf", ["data"] = Convert.ToBase64String(Encoding.UTF8.GetBytes(Dxf(pl))) });
        var line = f.Model.OfClass(IfcClass.Annotation).Single(e => e.Attrs["shape"] is JsonObject);
        Assert.True(Assert.IsType<Polyline>(Drafts.ShapeOf(line)).HasArcs);
        Assert.Equal([102.5, 102.5, 102.5], ((JsonArray)line.Attrs["heights"]!).Select(z => Json.Number(z)!.Value));
        Assert.All(Assert.Single(Drafts.Geometry3d(line, f.Model, f.Session.Reader.Services)!.Lines!), p => Assert.Equal(102.5, p.Z, 9));
    }

    // A part: a W × 1 outline whose top side (vertex 2 to 3) bends out, its radius W (an arc of 60°), pushed 0.1.
    static JsonObject Arched()
    {
        static JsonObject Dim(string kind, string part, JsonNode v)
        {
            var o = new JsonObject { ["kind"] = kind, ["refs"] = new JsonArray(new JsonObject { ["shape"] = "o", ["part"] = part }) };
            if (v is JsonValue jv && jv.TryGetValue<string>(out var t)) o["formula"] = t; else o["value"] = v.DeepClone();
            return o;
        }
        return new()
        {
            ["params"] = new JsonArray(new JsonObject { ["key"] = "W", ["default"] = 2 }),
            ["sketches"] = new JsonArray(new JsonObject
            {
                ["id"] = "base", ["name"] = "Base", ["plane"] = "xy",
                ["shapes"] = new JsonArray(new JsonObject { ["id"] = "o", ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2, 1), J(0, 1)), ["closed"] = true, ["bulges"] = new JsonArray(0, 0, 0.3, 0) }),
                ["constraints"] = new JsonArray(
                    Dim("distanceX", "vertex:0", 0), Dim("distanceY", "vertex:0", 0),
                    Dim("distanceX", "vertex:1", "W"), Dim("distanceY", "vertex:1", 0),
                    Dim("distanceX", "vertex:2", "W"), Dim("distanceY", "vertex:2", 1),
                    Dim("distanceX", "vertex:3", 0), Dim("distanceY", "vertex:3", 1),
                    Dim("radius", "edge:2", "W")),
            }),
            ["bodies"] = new JsonArray(new JsonObject { ["name"] = "Arch", ["sketch"] = "base", ["depth"] = 0.1 }),
        };
    }

    [Fact]
    public void A_part_sketchs_constraints_hold_on_an_arc_side_with_each_placed_parts_values()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var part = (string)f.Run("studio.createPart", new JsonObject { ["name"] = "Arch", ["def"] = Arched() })!["id"]!;
        double Volume(string id) => f.Session.Quantities(id).SelectMany(q => q.Quantities).Single(q => q.Name == "NetVolume").Value;
        string Place(double w, double x) => (string)f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(x, 0), ["values"] = new JsonObject { ["W"] = w } })!["id"]!;
        // The arc side a solver arc, its bulge given back: W = 2 an arc of 60° and radius 2 on a 2 × 1, W = 3 radius 3 on a 3 × 1.
        static double Segment(double r) => r * r / 2 * (Math.PI / 3 - Math.Sqrt(3) / 2);
        var two = Place(2, 0);
        var three = Place(3, 5);
        // Faceted by the one rule: within a thousandth.
        Assert.InRange(Volume(two) / ((2 + Segment(2)) * 0.1), 0.999, 1.0);
        Assert.InRange(Volume(three) / ((3 + Segment(3)) * 0.1), 0.999, 1.0);
        var tree = f.Session.Query("studio.partTree", new JsonObject { ["id"] = three })!["sketches"]!.AsArray().Single(x => (string?)x!["id"] == "base")!.AsObject();
        Assert.Equal("solved", (string?)tree["status"] + (string?)tree["problem"]);
        var shape = tree["shapes"]!.AsArray().Single(x => (string?)x!["id"] == "o")!;
        Assert.Equal(Math.Tan(Math.PI / 12), (double)shape["bulges"]![2]!, 6);
        Assert.Equal(3, (double)shape["pts"]![2]![0]!, 6);
        // The radius's reference is the arc side: its centre and radius, as a view's arc.
        var radius = tree["constraints"]!.AsArray().Single(x => (string?)x!["kind"] == "radius")!;
        Assert.Equal(3, (double)radius["refs"]![0]!["r"]!, 6);
        Assert.Equal(1.5, (double)radius["refs"]![0]!["c"]![0]!, 6);
        Assert.Equal(1 - 3 * Math.Sqrt(3) / 2, (double)radius["refs"]![0]!["c"]![1]!, 6);
        Assert.Equal(3, (double)radius["value"]!, 9);

        // On the part's board: the outline drafted with its arc side, the radius on it; finished, the sketch keeps both.
        var view = (string)f.Run("studio.editPartSketch", new JsonObject { ["partId"] = three, ["sketchId"] = "base" })!["viewId"]!;
        Assert.Contains(Drafts.On(f.Model, view), e => Drafts.ShapeOf(e) is Polyline { HasArcs: true });
        f.Run("studio.finishPartSketch", new JsonObject { ["viewId"] = view });
        var sketch = PartSketches.Find(f.Model.Get(part)!.Attrs["def"]!.AsObject(), "base")!;
        Assert.Contains(sketch["shapes"]!.AsArray(), x => x!["bulges"] is JsonArray);
        Assert.Contains(sketch["constraints"]!.AsArray(), x => (string?)x!["kind"] == "radius" && (string?)x["refs"]![0]!["part"] == "edge:2");
    }
}
