using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Architecture;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Roof cut-outs (decision 1155, docs/plan-roof-cutout.md): a recessed balcony cut into a slope, kept on its roof as a third kind
/// of roof opening. On a 10 × 6 m barn roof (gable, 42°, no overhangs, the ridge along x at y = 3) the cut-out on the south slope
/// stands from y = 0.8 to 2.4, x 3.75 to 6.25.
/// </summary>
public class RoofCutoutTests
{
    static JsonArray P(double x, double y) => new(x, y);
    static JsonArray House10x6 => new(P(0, 0), P(10, 0), P(10, 6), P(0, 6));
    static double Tan(double deg) => Math.Tan(deg * Math.PI / 180);
    static double Cos(double deg) => Math.Cos(deg * Math.PI / 180);

    static string AddRoof(Fixture f, string style) =>
        (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House10x6, ["style"] = style })!["id"]!;

    static double Q(Fixture f, string id, string name, string? part = null) =>
        f.Session.Quantities(id).Where(s => s.Part == part).SelectMany(s => s.Quantities).Where(q => q.Name == name).Sum(q => q.Value);

    static string AddCutout(Fixture f, string roof, double x, double y, JsonObject? more = null)
    {
        var a = new JsonObject { ["roofId"] = roof, ["kind"] = "cutout", ["x"] = x, ["y"] = y, ["width"] = 2.5, ["depth"] = 1.6 };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("architecture.addRoofOpening", a)!["id"]!;
    }

    static List<string> Keys(Fixture f, string roof) => f.Session.Geometry(roof)!.Parts.Select(p => p.Key ?? "").ToList();

    static Entity? BackWall(Fixture f, string id) => f.Model.OfClass(IfcClass.Wall).SingleOrDefault(w => RoofCutouts.LinkOf(w)?.Id == id);

    static JsonObject Entry(Fixture f, string roof, string id) =>
        (JsonObject)((JsonArray)f.Model.Get(roof)!.Attrs["openings"]!).Single(x => (string?)x!["id"] == id)!;

    [Fact]
    public void A_cut_out_opens_the_slope_and_builds_its_balcony_with_a_back_wall_of_its_own()
    {
        var f = new Fixture();
        f.Run("storey.create", new JsonObject { ["name"] = "Attic" });            // +3.00
        var roof = AddRoof(f, "modern_barn");
        var gross = Q(f, roof, "GrossArea");
        var rafters = Q(f, roof, "RafterLength", "timber");
        var entities = f.Model.Entities.Count();
        var id = AddCutout(f, roof, 5, 0.8);

        // Every setting written out, as Properties show them.
        var e = Entry(f, roof, id);
        Assert.Equal("cutout", (string?)e["kind"]);
        Assert.Equal("Roof cut-out 1", (string?)e["name"]);
        Assert.Equal("setback", (string?)e["front"]);
        Assert.Equal("parapet", (string?)e["floorMode"]);
        Assert.Equal(1.0, (double)e["floorValue"]!);
        Assert.Equal("wall", (string?)e["backWall"]);

        // The covering less the hole: 2.5 × 1.6 in plan, on the 42° slope.
        Assert.Equal(gross - 2.5 * 1.6 / Cos(42), Q(f, roof, "NetArea"), 6);
        // The rafters it crosses stop at it, on trimmers above and below it.
        Assert.True(Q(f, roof, "RafterLength", "timber") < rafters - 3 * 1.6 / Cos(42) + 1e-6);
        Assert.True(Q(f, roof, "TrimmerLength", "timber") >= 2 * 2.5);

        // Its balcony: the floor, the cheeks, the roof's cut front closed by a parapet, the covering returned over them; each keyed by it.
        var keys = Keys(f, roof);
        foreach (var k in new[] { "floor", "walls", "parapet", "flashing" }) Assert.Contains(RoofCutouts.Key(k, id), keys);
        // The roof's own cut front is 1 m over the floor: guard enough, no railing.
        Assert.DoesNotContain(RoofCutouts.Key("railing", id), keys);
        Assert.DoesNotContain(RoofCutouts.Key("backwall", id), keys);
        Assert.Equal(1, Q(f, roof, "RoofCutouts", "openings"));
        Assert.Equal((2.5 - 0.4) * (1.6 - 0.2), Q(f, roof, "CutoutFloorArea", "openings"), 6);
        Assert.True(Q(f, roof, "CutoutWallArea", "openings") > 2 * 1.6);

        // The back wall: a wall on the attic, its face on the back line, from the floor's top to the roof's underside.
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var zTopFront = r.BaseZ + 0.8 * Tan(42) + r.Thickness / Cos(42);
        var zf = zTopFront - 1.0 + 0.015 * 1.6;
        var wall = BackWall(f, id)!;
        Assert.Equal("Attic", Spatial.StoreyOf(f.Model, wall.Id)!.Name);
        Assert.Equal("none", wall.Str("roofTop"));
        var b = f.Bounds(wall.Id);
        Assert.Equal(2.4, b.Min.Y, 6);
        Assert.Equal(3.75, b.Min.X, 6);
        Assert.Equal(6.25, b.Max.X, 6);
        Assert.Equal(zf, b.Min.Z, 6);
        Assert.Equal(r.BaseZ + 2.4 * Tan(42), b.Max.Z, 6);

        // One undo step: the cut-out and its wall together.
        f.Session.Undo();
        Assert.Null(f.Model.Get(roof)!.Attrs["openings"]);
        Assert.Null(BackWall(f, id));
        Assert.Equal(entities, f.Model.Entities.Count());
        Assert.Equal(gross, Q(f, roof, "NetArea"), 6);
    }

    [Fact]
    public void The_back_wall_follows_its_cut_out_keeps_its_door_and_its_id_and_goes_with_it()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var id = AddCutout(f, roof, 5, 0.8);
        var wall = BackWall(f, id)!.Id;
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.25 })!["id"]!;
        var floorPart = f.Session.Geometry(roof)!.Parts.Single(p => p.Key == RoofCutouts.Key("floor", id));

        // Wider and deeper: the same wall (its GlobalId), longer and further up the slope, its door in it.
        f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["width"] = 3.0, ["depth"] = 1.8 });
        Assert.Equal(wall, BackWall(f, id)!.Id);
        Assert.Equal(3.5, f.Bounds(wall).Min.X, 6);
        Assert.Equal(6.5, f.Bounds(wall).Max.X, 6);
        Assert.Equal(2.6, f.Bounds(wall).Min.Y, 6);
        Assert.NotNull(f.Model.Get(door));
        Assert.Contains(RoofCutouts.Key("floor", id), Keys(f, roof));

        // Moved by hand, it goes back to its cut-out.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Equal(2.6, f.Bounds(wall).Min.Y, 6);

        // The roof moved: the cut-out and its wall with it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(roof), ["op"] = "move", ["by"] = new JsonArray(2, 0) });
        Assert.Equal(5.5, f.Bounds(wall).Min.X, 6);
        Assert.Equal(wall, BackWall(f, id)!.Id);

        // Its type changed by hand becomes the cut-out's walls' type.
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        f.Run("architecture.setWallType", new JsonObject { ["ids"] = new JsonArray(wall), ["typeId"] = type });
        Assert.Equal(type, (string?)Entry(f, roof, id)["wallTypeId"]);
        Assert.Equal(2.6, f.Bounds(wall).Min.Y, 6);

        // Deleted by hand: the cut-out builds it with the roof.
        f.Run("element.delete", new JsonObject { ["id"] = wall });
        Assert.Equal("part", (string?)Entry(f, roof, id)["backWall"]);
        Assert.Contains(RoofCutouts.Key("backwall", id), Keys(f, roof));
        Assert.Null(BackWall(f, id));
        f.Session.Undo();
        Assert.Equal(wall, BackWall(f, id)!.Id);
        Assert.NotNull(f.Model.Get(door));

        // The cut-out removed: its wall and the door in it go too.
        f.Run("architecture.removeRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id });
        Assert.Null(f.Model.Get(wall));
        Assert.Null(f.Model.Get(door));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(wall));
        // The roof deleted: the wall with it.
        f.Run("element.delete", new JsonObject { ["id"] = roof });
        Assert.Null(f.Model.Get(wall));
    }

    [Fact]
    public void Refused_where_it_does_not_fit_with_its_reason()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var window = (string)f.Run("architecture.addRoofOpening", new JsonObject { ["x"] = 2, ["y"] = 1.5 })!["id"]!;
        // Over the ridge and past the north eave (one over the ridge alone opens the roof through, decision 4200); past the
        // gable's verge; over the roof window; a floor over the roof; too low at the back.
        Assert.Contains("does not fit", Assert.Throws<CommandException>(() => AddCutout(f, roof, 5, 1.8, new JsonObject { ["depth"] = 4.2 })).Message);
        Assert.Contains("does not fit", Assert.Throws<CommandException>(() => AddCutout(f, roof, 1.2, 0.8)).Message);
        Assert.Contains("overlaps", Assert.Throws<CommandException>(() => AddCutout(f, roof, 2.5, 0.8)).Message);
        Assert.Contains("above the roof", Assert.Throws<CommandException>(() => AddCutout(f, roof, 6, 0.8, new JsonObject { ["floorValue"] = -0.5 })).Message);
        Assert.Contains("under 1 m", Assert.Throws<CommandException>(() => AddCutout(f, roof, 6, 0.8, new JsonObject { ["floorValue"] = 0.1, ["depth"] = 0.9 })).Message);
        Assert.Throws<CommandException>(() => AddCutout(f, roof, 6, 0.8, new JsonObject { ["width"] = 0.5 }));
        Assert.Throws<CommandException>(() => AddCutout(f, roof, 6, 0.8, new JsonObject { ["guard"] = "fence" }));
        Assert.Single((JsonArray)f.Model.Get(roof)!.Attrs["openings"]!);
        Assert.Empty(f.Model.OfClass(IfcClass.Wall));
        // A style it would not fit (a hip roof, its slope narrower at the top) is refused by its name.
        var id = AddCutout(f, roof, 7.4, 0.8);
        f.Run("architecture.removeRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = window });
        Assert.Contains("Roof cut-out 1", Assert.Throws<CommandException>(() => f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "hip" } })).Message);
        Assert.Equal("gable", f.Model.Get(roof)!.Str("shape"));
        Assert.NotNull(BackWall(f, id));
    }

    [Fact]
    public void At_the_eave_it_notches_the_slope_and_takes_a_railing()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var gross = Q(f, roof, "GrossArea");
        // Clicked at y = 0.5, its front goes onto the eave (y = 0): its floor at the storey's top, a railing 1 m over it.
        var id = AddCutout(f, roof, 5, 0.5, new JsonObject { ["front"] = "eave" });
        var e = Entry(f, roof, id);
        Assert.Equal("level", (string?)e["floorMode"]);
        Assert.Equal(0.0, (double)e["floorValue"]!);
        Assert.Equal(gross - 2.5 * 1.6 / Cos(42), Q(f, roof, "NetArea"), 6);
        var keys = Keys(f, roof);
        Assert.Contains(RoofCutouts.Key("railing", id), keys);
        Assert.DoesNotContain(RoofCutouts.Key("parapet", id), keys);
        Assert.Equal(2.5 - 0.4, Q(f, roof, "CutoutRailingLength", "openings"), 6);
        // The covering is notched, not holed: none of it over the cut-out.
        var covering = f.Session.Geometry(roof)!.Parts.Single(p => p.Key == "covering").Solid;
        var over = covering.Vertices.Where(v => v.X > 3.76 && v.X < 6.24 && v.Y < 1.59).ToList();
        Assert.Empty(over);
        // The floor at the top of the storey (3 m) at its front, rising to the back.
        var floor = f.Session.Geometry(roof)!.Parts.Single(p => p.Key == RoofCutouts.Key("floor", id)).Solid;
        Assert.Equal(3.0, floor.Vertices.Where(v => v.Y < 1e-6).Max(v => v.Z), 6);
        Assert.Equal(3.0 + 0.015 * 1.6, floor.Vertices.Max(v => v.Z), 6);
        // A parapet in its place: no railing.
        f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["guard"] = "parapet", ["guardHeight"] = 1.1 });
        keys = Keys(f, roof);
        Assert.Contains(RoofCutouts.Key("parapet", id), keys);
        Assert.DoesNotContain(RoofCutouts.Key("railing", id), keys);
        var parapet = f.Session.Geometry(roof)!.Parts.Single(p => p.Key == RoofCutouts.Key("parapet", id)).Solid;
        Assert.Equal(3.0 + 1.1, parapet.Vertices.Max(v => v.Z), 6);
    }

    [Theory]
    [InlineData("traditional_campie", 5, 0.2)]   // a hip roof, 28°, 600 mm eaves: the south slope a trapezoid
    [InlineData("ro_saxon", 5, 0.4)]             // a gable roof, 45°, its eaves 300 mm out
    public void It_sits_on_hip_and_gable_slopes(string style, double x, double y)
    {
        var f = new Fixture();
        var roof = AddRoof(f, style);
        if (style == "ro_saxon") f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["ridgeDirection"] = "x" } });
        var gross = Q(f, roof, "GrossArea");
        var id = AddCutout(f, roof, x, y, new JsonObject { ["width"] = 2.0, ["depth"] = 1.4 });
        var pitch = f.Model.Get(roof)!.Num("pitch");
        Assert.Equal(gross - 2.0 * 1.4 / Cos(pitch), Q(f, roof, "NetArea"), 6);
        Assert.Contains(RoofCutouts.Key("floor", id), Keys(f, roof));
        Assert.NotNull(BackWall(f, id));
    }

    [Fact]
    public void On_a_shed_roof_and_with_the_roof_kept_over_its_back()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["shape"] = "shed", ["pitch"] = 25, ["ridgeDirection"] = "x" } });
        var gross = Q(f, roof, "GrossArea");
        var id = AddCutout(f, roof, 5, 2.0, new JsonObject { ["depth"] = 2.4, ["covered"] = 0.8 });
        // Only 1.6 of its 2.4 m are open; its floor and back wall go the whole depth.
        Assert.Equal(gross - 2.5 * 1.6 / Cos(25), Q(f, roof, "NetArea"), 6);
        Assert.Equal((2.5 - 0.4) * (2.4 - 0.2), Q(f, roof, "CutoutFloorArea", "openings"), 6);
        Assert.Equal(4.4, f.Bounds(BackWall(f, id)!.Id).Min.Y, 6);
        // All of it covered: refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["covered"] = 2.2 }));
    }

    [Fact]
    public void Split_and_copied_it_stays_with_its_part()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var id = AddCutout(f, roof, 7, 0.8);
        var wall = BackWall(f, id)!.Id;
        var pieces = ((JsonArray)f.Run("element.splitOutline", new JsonObject { ["id"] = roof, ["a"] = P(4, -1), ["b"] = P(4, 7), ["keep"] = P(1, 1) })!["ids"]!).Select(x => (string)x!).ToList();
        var holder = pieces.Single(p => (f.Model.Get(p)!.Attrs["openings"] as JsonArray)?.Count == 1);
        // Its wall goes with it to the part it stands on, the same wall.
        Assert.Equal(holder, RoofCutouts.LinkOf(f.Model.Get(wall)!)!.Value.RoofId);
        Assert.Contains(RoofCutouts.Key("floor", id), Keys(f, holder));
        // A copy of the part: a cut-out of its own, and a back wall of its own.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(holder), ["op"] = "move", ["by"] = new JsonArray(0, 10), ["copy"] = true });
        Assert.Equal(2, f.Model.OfClass(IfcClass.Wall).Count(w => RoofCutouts.LinkOf(w)?.Id == id));
    }

    [Fact]
    public void Written_to_IFC_with_its_void_its_slab_walls_and_railing_and_their_GlobalIds_stay()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var id = AddCutout(f, roof, 5, 0.5, new JsonObject { ["front"] = "eave" });
        string Export()
        {
            using var ms = new MemoryStream();
            Lapin.Ifc.IfcExport.Write(f.Session, ms, "cutout.ifc", new Lapin.Ifc.IfcExportOptions("IFC4", "group", null));
            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }
        static string? Guid(string ifc, string entity, string name) =>
            Regex.Match(ifc, $@"{entity}\('([^']+)',[^,]*,'[^']*{Regex.Escape(name)}'").Groups[1] is { Success: true } g ? g.Value : null;
        var ifc = Export();
        // The roof's covering written cut, as round its roof windows and dormers (no opening element).
        Assert.Matches(@"IFCSLAB\([^;]*\.ROOF\.\)", ifc);
        Assert.Matches(@"IFCSLAB\([^;]*\.FLOOR\.\)", ifc);
        Assert.Matches(@"IFCRAILING\([^;]*\.GUARDRAIL\.\)", ifc);
        var floor = Guid(ifc, "IFCSLAB", "Cut-out floor");
        var cheeks = Guid(ifc, "IFCWALL", "Cut-out cheeks");
        Assert.NotNull(floor);
        Assert.NotNull(cheeks);
        // The back wall an IfcWall of its own, by its id.
        Assert.Contains($"IFCWALL('{BackWall(f, id)!.Id}'", ifc);
        // Resized and rebuilt: the same GlobalIds.
        f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["width"] = 3.0 });
        var again = Export();
        Assert.Equal(floor, Guid(again, "IFCSLAB", "Cut-out floor"));
        Assert.Equal(cheeks, Guid(again, "IFCWALL", "Cut-out cheeks"));
    }

    [Fact]
    public void The_preview_is_the_section_the_engine_builds()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var id = AddCutout(f, roof, 5, 0.8);
        var p = (JsonObject)f.Session.Query("architecture.roofCutoutPreview", new JsonObject { ["roofId"] = roof, ["id"] = id, ["floorValue"] = 1.2 })!;
        Assert.Null(p["problem"]);
        // z over the floor's top at the back: the parapet's top 1.2 m over the floor at the front, the roof cut behind and before it.
        var parapet = ((JsonArray)p["parapet"]!).Select(q => (double)q![1]!).ToList();
        Assert.Equal(1.2 - 0.015 * 1.6, parapet.Max(), 4);
        Assert.Equal(2, ((JsonArray)p["roof"]!).Count);
        Assert.NotNull(p["summary"]);
        // A draft that would not fit says why; nothing changes.
        var bad = (JsonObject)f.Session.Query("architecture.roofCutoutPreview", new JsonObject { ["roofId"] = roof, ["id"] = id, ["depth"] = 5.5 })!;
        Assert.Contains("does not fit", (string?)bad["problem"]);
        Assert.Equal(1.6, (double)Entry(f, roof, id)["depth"]!);
    }

    [Fact]
    public void The_preview_follows_a_drafted_width_and_place_as_Apply_would()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "modern_barn");
        var id = AddCutout(f, roof, 5, 0.8);
        JsonObject Preview(JsonObject? more = null)
        {
            var a = new JsonObject { ["roofId"] = roof, ["id"] = id };
            foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
            return (JsonObject)f.Session.Query("architecture.roofCutoutPreview", a)!;
        }
        static string Floor(JsonObject p) => (string)((JsonArray)p["summary"]!)[0]![1]!;
        var before = Floor(Preview());
        // A wider draft: its floor area follows, the summary the one Apply leaves.
        var wider = Preview(new JsonObject { ["width"] = 3.0 });
        Assert.Null(wider["problem"]);
        Assert.NotEqual(before, Floor(wider));
        Assert.Equal(2.5, (double)Entry(f, roof, id)["width"]!);
        f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["width"] = 3.0 });
        Assert.Equal(Floor(wider), Floor(Preview()));
        // Too wide for the slope: the same problem Apply reports, nothing changed.
        var bad = Preview(new JsonObject { ["width"] = 12.0 });
        var refused = Assert.Throws<CommandException>(() => f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["width"] = 12.0 }));
        Assert.Equal(refused.Message, (string?)bad["problem"]);
        Assert.Equal(3.0, (double)Entry(f, roof, id)["width"]!);
        // Moved past the slope's edge in the draft: refused as Apply would.
        var moved = Preview(new JsonObject { ["x"] = 1.2 });
        var movedRefused = Assert.Throws<CommandException>(() => f.Run("architecture.updateRoofOpening", new JsonObject { ["roofId"] = roof, ["id"] = id, ["x"] = 1.2 }));
        Assert.Equal(movedRefused.Message, (string?)moved["problem"]);
        // Too narrow: the settings' own refusal.
        Assert.Contains("800 mm", (string?)Preview(new JsonObject { ["width"] = 0.5 })["problem"]);
    }
}
