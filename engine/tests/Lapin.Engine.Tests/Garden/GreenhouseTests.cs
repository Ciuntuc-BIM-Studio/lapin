using System.Text.Json.Nodes;
using Lapin.Civil;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Garden.Tests;

/// <summary>Polytunnels and greenhouses (stage G2a, decision 1137): their types, sizes, what they measure, IFC, commands and undo.</summary>
public class GreenhouseTests
{
    /// <summary>A greenhouse of <paramref name="type"/> drawn along x from the origin, <paramref name="length"/> long, standing to the right (y negative).</summary>
    static string Add(Fixture f, string type, double length, double width, JsonObject? more = null)
    {
        var a = new JsonObject { ["type"] = type, ["points"] = Fixture.Pts((0, 0), (length, 0), (0, -width)) };
        foreach (var (k, v) in more ?? []) a[k] = v?.DeepClone();
        return (string)f.Run("garden.addGreenhouse", a)!["id"]!;
    }

    [Fact]
    public void A_6_by_20_m_polytunnel_at_1_5_m_has_15_hoops_of_a_semicircle_and_its_film_with_burial_and_overlaps()
    {
        var f = new Fixture();
        var id = Add(f, "tunnel-6", 20, 6);
        var e = f.Get(id);
        // Drawn along a side: its first end's middle half its width in, its length and width as drawn.
        Assert.Equal(new Vec2(0, -3), Greenhouses.PlacementOf(e).Start);
        Assert.Equal((20.0, 6.0), (e.Num("length"), e.Num("width")));
        Assert.Equal("Polytunnel 1", e.Name);
        var q = Greenhouses.Measure(f.Model, e);
        // 20 / 1.5 = 13.3: 14 bays, 15 hoops 1.43 m apart.
        Assert.Equal(15, q.Frames);
        var l = Greenhouses.LayoutOf(f.Model, e);
        Assert.Equal(20.0 / 14, l.Frames[1] - l.Frames[0], 9);
        // A semicircle of 3 m: π·3 = 9.425 m a hoop, in chords no further than 1 mm from the arc (a millimetre or so short of it).
        Assert.Equal(3 * Math.PI, q.FrameLength, 2);
        Assert.True(q.FrameLength < 3 * Math.PI);
        Assert.Equal(15 * q.FrameLength, q.Members.Single(m => m.Role == "Hoops").Length, 9);
        // The film: across, the arch and 0.3 m buried at each foot (10.02 m: a 12 m roll), along, 20 m and 0.5 m round each end hoop;
        // the ends, their semicircles and 0.3 m buried along their foot.
        Assert.Equal(q.CoverLength + 0.6, q.FilmSheetWidth, 9);
        Assert.Equal(12, q.FilmRoll);
        var roof = q.FilmSheetWidth * 21;
        var ends = 2 * (q.EndArea + 6 * 0.3);
        Assert.Equal(roof + ends, q.FilmArea, 9);
        // In chords no more than 1 mm off the arc: the area under it some 6 cm² short of π·9/2.
        Assert.InRange(q.EndArea, Math.PI * 9 / 2 - 0.01, Math.PI * 9 / 2);
        Assert.InRange(q.FilmArea, 242.2, 242.5);
        // 120 m² covered, π·9/2 × 20 = 283 m³ of air, a stake under each foot, a door at each end, an end vent at each.
        Assert.Equal(120, q.Footprint, 9);
        Assert.Equal(q.EndArea * 20, q.Volume, 9);
        Assert.Equal(30, q.Stakes);
        Assert.Equal((2, 0, 2), (q.Doors, q.RoofVents, q.EndVents));
        // Ø40 × 1.5 hoops: 1.424 kg/m (indicative).
        Assert.Equal(Math.PI * 0.0385 * 0.0015 * 7850, q.Spec.Frame.MassPerMetre, 9);
    }

    [Fact]
    public void A_3_by_4_m_gable_greenhouse_is_covered_by_12_polycarbonate_panels_cut_from_5_sheets()
    {
        var f = new Fixture();
        var id = Add(f, "gable-3x4", 4, 3);
        var q = Greenhouses.Measure(f.Model, f.Get(id));
        // Frames 1 m apart: 5. Its walls 2 m and its pitches 1.62 m, each 4 m long: two 2.1 m columns each (8); its ends two columns each (4).
        Assert.Equal(5, q.Frames);
        Assert.Equal(12, q.Panels);
        // From 6 m sheets, the longest pieces first: 2.6 + 2.6, 2.36 + 2.36, 2 + 2 + 2, 2 + 1.62 + 1.62, 1.62 + 1.62.
        Assert.Equal(5, q.Sheets);
        Assert.Equal(0, q.FilmArea);
        // Its eaves and ridge purlins (3), two posts and two rafters a frame: 2 + 2 + 1.616 × 2 = 7.23 m.
        Assert.Equal(3, q.Members.Single(m => m.Role == "Purlins").Count);
        Assert.Equal(4 + 2 * Math.Sqrt(1.5 * 1.5 + 0.6 * 0.6), q.FrameLength, 9);
        Assert.Equal(12, q.Footprint, 9);
        // Ends of 3 × 2 m and a gable 0.6 m high: 6.9 m², 27.6 m³ of air.
        Assert.Equal(6.9, q.EndArea, 9);
        Assert.Equal(27.6, q.Volume, 9);
        Assert.Equal("Gable greenhouse", f.Get(id).Str("objectType"));
    }

    [Fact]
    public void Each_kind_has_its_section_feet_on_the_ground_its_top_at_its_height_its_curves_in_chords()
    {
        foreach (var t in GreenhouseTypes.Builtin)
        {
            var sec = Greenhouses.Section(t);
            Assert.Equal(new Vec2(-t.Width / 2, 0), sec[0]);
            Assert.Equal(t.Width / 2, sec[^1].X, 9);
            Assert.Equal(0, sec[^1].Y, 9);
            Assert.Equal(t.Height, sec.Max(p => p.Y), 6);
            if (t.Kind != "leanto")
                // Symmetric: every point has its mirror.
                Assert.All(sec, p => Assert.Contains(sec, o => Math.Abs(o.X + p.X) < 1e-6 && Math.Abs(o.Y - p.Y) < 1e-6));
            else Assert.Equal(new Vec2(t.Width / 2, t.Height), sec[^2]);
        }
        // An elliptical tunnel 4 m wide, 2.3 m high: its chords within 1 mm of its ellipse.
        var ell = GreenhouseTypes.Shipped("tunnel-4")!;
        var pts = Greenhouses.Section(ell);
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var m = (pts[i] + pts[i + 1]) * 0.5;
            var r = Math.Sqrt(m.X * m.X / 4 + m.Y * m.Y / (2.3 * 2.3));
            Assert.InRange(r, 0.999, 1.0 + 1e-9);
        }
        // A gothic tunnel: its legs 1.5 m, then two arcs meeting at a point (no flat top).
        var g = Greenhouses.Section(GreenhouseTypes.Shipped("gothic-8")!);
        var apex = g.IndexOf(g.MaxBy(p => p.Y));
        Assert.True(g[apex].Y - g[apex - 1].Y > 0.01);
        Assert.Equal(new Vec2(-4, 1.5), g[1]);
    }

    [Fact]
    public void A_greenhouse_keeps_its_ids_and_its_parts_GlobalIds_when_its_values_change()
    {
        var f = new Fixture();
        var id = Add(f, "tunnel-6", 20, 6);
        HashSet<string> Members(out string asm, out int covering)
        {
            var path = Path.Combine(Path.GetTempPath(), $"lapin-greenhouse-{Guid.NewGuid():N}.ifc");
            try
            {
                IfcExport.Write(f.Session, path, new IfcExportOptions("IFC4"));
                var step = StepFile.Read(path);
                var a = Assert.Single(step.OfType("IFCELEMENTASSEMBLY"));
                Assert.Equal("Polytunnel", a[4] as string);
                asm = (string)a[0]!;
                covering = step.OfType("IFCCOVERING").Count();
                Assert.Equal(2, step.OfType("IFCDOOR").Count());
                Assert.Contains(step.OfType("IFCDISCRETEACCESSORY"), x => x[4] as string == "Ground anchor");
                return [.. step.OfType("IFCMEMBER").Where(x => x[4] as string == "Hoop").Select(x => (string)x[0]!)];
            }
            finally { File.Delete(path); }
        }
        var before = Members(out var asm0, out var cov0);
        Assert.Equal(15, before.Count);
        // The film over the hoops a roofing, each end a cladding.
        Assert.Equal(3, cov0);
        // Longer (17 hoops) and on wider spacing of its own (2 m: 13): its id, the assembly's and the hoops that remain keep theirs.
        f.Run("garden.updateGreenhouse", new JsonObject { ["id"] = id, ["length"] = 24 });
        var longer = Members(out var asm1, out _);
        Assert.Equal(17, longer.Count);
        Assert.Equal(asm0, asm1);
        Assert.Subset(longer, before);
        f.Run("garden.updateGreenhouse", new JsonObject { ["id"] = id, ["own"] = new JsonObject { ["spacing"] = 2.0 } });
        var wider = Members(out var asm2, out _);
        Assert.Equal(13, wider.Count);
        Assert.Equal(asm0, asm2);
        Assert.Subset(before, wider);
        Assert.Single(f.Model.OfClass(Greenhouses.Class));
    }

    [Fact]
    public void Each_command_is_one_undo_step()
    {
        var f = new Fixture();
        var materials = f.Model.OfClass(IfcClass.Material).Count();
        var id = Add(f, "tunnel-6", 20, 6);
        // Its film seen through: the material made with it, with a look of its own.
        var film = Materials.Find(f.Model, Greenhouses.FilmMaterial)!;
        Assert.True(film.Num("transparency") > 0.5);
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
        Assert.Equal(materials, f.Model.OfClass(IfcClass.Material).Count());

        id = Add(f, "tunnel-6", 20, 6);
        f.Run("garden.updateGreenhouse", new JsonObject { ["id"] = id, ["width"] = 8, ["length"] = 30 });
        Assert.Equal(8, f.Get(id).Num("width"));
        f.Session.Undo();
        Assert.Equal((6.0, 20.0), (f.Get(id).Num("width"), f.Get(id).Num("length")));

        // Filled with beds 1.2 m wide, paths of 0.5 m, 0.3 m in from its sides: three beds 19 m long, all in one step.
        var beds = (JsonArray)f.Run("garden.fillGreenhouse", new JsonObject { ["id"] = id, ["crop"] = "tomato" })!["ids"]!;
        Assert.Equal(3, beds.Count);
        Assert.All(beds, b => Assert.Equal(1.2 * 19, Beds.LayoutOf(f.Model, f.Get((string)b!)).Area, 6));
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(Beds.Class));

        // A type of the project's own, then back: each one step.
        f.Run("garden.setGreenhouseType", new JsonObject { ["type"] = new JsonObject { ["key"] = "tunnel-6", ["spacing"] = 1.0 } });
        Assert.Equal(21, Greenhouses.Measure(f.Model, f.Get(id)).Frames);
        f.Session.Undo();
        Assert.Equal(15, Greenhouses.Measure(f.Model, f.Get(id)).Frames);

        Assert.Throws<CommandException>(() => f.Run("garden.addGreenhouse", new JsonObject { ["type"] = "no-such", ["points"] = Fixture.Pts((0, 0), (10, 0)) }));
        Assert.Throws<CommandException>(() => f.Run("garden.addGreenhouse", new JsonObject { ["points"] = Fixture.Pts((0, 0), (0.5, 0)) }));
        Assert.Throws<CommandException>(() => f.Run("garden.addGreenhouse", new JsonObject { ["points"] = Fixture.Pts((0, 0), (10, 0), (5, 0.2)) }));
        Assert.Single(f.Model.OfClass(Greenhouses.Class));
    }

    [Fact]
    public void The_type_library_takes_the_projects_own_types_and_gives_Lapins_back()
    {
        var f = new Fixture();
        var id = Add(f, "gable-3x4", 4, 3);
        var key = (string)f.Run("garden.setGreenhouseType", new JsonObject { ["type"] = new JsonObject { ["name"] = "Seră de grădină 2.5 × 3", ["kind"] = "gable", ["width"] = 2.5, ["length"] = 3, ["covering"] = "glass" } })!["key"]!;
        var types = (JsonArray)f.Query("garden.greenhouseTypes")!["types"]!;
        Assert.Equal(GreenhouseTypes.Builtin.Count + 1, types.Count);
        Assert.Equal("project", (string?)types.Single(t => (string?)t!["key"] == key)!["source"]);
        // A greenhouse of it, which keeps the type from going; the shipped one changed and given back.
        f.Run("garden.updateGreenhouse", new JsonObject { ["id"] = id, ["type"] = key });
        Assert.Equal("glass", Greenhouses.SpecOf(f.Model, f.Get(id)).Covering);
        Assert.Throws<CommandException>(() => f.Run("garden.removeGreenhouseType", new JsonObject { ["key"] = key }));
        f.Run("garden.importGreenhouseTypes", new JsonObject { ["types"] = new JsonArray(new JsonObject { ["key"] = "tunnel-6", ["height"] = 3.2 }, new JsonObject { ["name"] = "Tunel mic", ["kind"] = "tunnel", ["width"] = 3 }) });
        Assert.Equal(3.2, GreenhouseTypes.Find(f.Model, "tunnel-6")!.Height);
        Assert.Equal("changed", (string?)((JsonArray)f.Query("garden.greenhouseTypes")!["types"]!).Single(t => (string?)t!["key"] == "tunnel-6")!["source"]);
        f.Run("garden.removeGreenhouseType", new JsonObject { ["key"] = "tunnel-6" });
        Assert.Equal(3, GreenhouseTypes.Find(f.Model, "tunnel-6")!.Height);
        Assert.Throws<CommandException>(() => f.Run("garden.removeGreenhouseType", new JsonObject { ["key"] = "gable-3x4" }));
    }

    [Fact]
    public void Drawn_from_either_side_it_stands_on_the_side_of_the_third_point_and_a_lean_tos_back_is_the_side_drawn()
    {
        var f = new Fixture();
        // Along x, its width to the north (the third point on the left): turned round, so it stands to the right of its direction.
        var id = (string)f.Run("garden.addGreenhouse", new JsonObject { ["type"] = "leanto-2x4", ["points"] = Fixture.Pts((0, 0), (4, 0), (1, 2)) })!["id"]!;
        var p = Greenhouses.PlacementOf(f.Get(id));
        Assert.Equal(180, f.Get(id).Num("angle"), 6);
        Assert.Equal(new Vec2(4, 1), new Vec2(Math.Round(p.Start.X, 9), Math.Round(p.Start.Y, 9)));
        // Its footprint 0 ≤ x ≤ 4, 0 ≤ y ≤ 2, and its high back (t = +W/2) on the line drawn, y = 0.
        var c = p.Corners;
        Assert.Equal(8, Math.Abs(Polygon2.SignedArea(c)), 9);
        Assert.All(c, q => { Assert.InRange(q.X, -1e-9, 4 + 1e-9); Assert.InRange(q.Y, -1e-9, 2 + 1e-9); });
        Assert.Equal(0, p.At(2, p.Width / 2).Y, 9);
        // Turned 90° about the origin and mirrored: carried by the moves (IElementPlacement).
        var place = new GreenhousePlacement();
        var turned = place.Carried(f.Model, f.Get(id), Placement2D.Rotate(new Vec2(0, 0), Math.PI / 2))!;
        Assert.Equal(-90, (double)turned["angle"]!, 6);
        var mirrored = Greenhouses.PlacementOf(f.Get(id).With(attrs: place.Carried(f.Model, f.Get(id), Placement2D.Mirror(new Vec2(0, 5), new Vec2(1, 5)))!));
        // Mirrored about y = 5: its back on y = 10, its body 8 ≤ y ≤ 10.
        Assert.Equal(10, mirrored.At(2, mirrored.Width / 2).Y, 9);
        Assert.All(mirrored.Corners, q => Assert.InRange(q.Y, 8 - 1e-9, 10 + 1e-9));
    }

    [Fact]
    public void Beds_under_a_greenhouse_are_protected_and_counted_under_cover()
    {
        var f = new Fixture();
        var id = Add(f, "tunnel-6", 20, 6);
        var inside = f.Bed(4, 1.2, "lettuce", new JsonObject { ["points"] = Fixture.Pts((2, -2), (6, -2), (6, -0.8), (2, -0.8)) });
        var outside = f.Bed(4, 1.2, "lettuce", new JsonObject { ["points"] = Fixture.Pts((2, 2), (6, 2), (6, 3.2), (2, 3.2)) });
        Assert.True((bool)f.Query("garden.bed", new JsonObject { ["id"] = inside })!["protected"]!);
        Assert.Equal(id, (string?)f.Query("garden.bed", new JsonObject { ["id"] = inside })!["cover"]!["id"]);
        Assert.False((bool)f.Query("garden.bed", new JsonObject { ["id"] = outside })!["protected"]!);
        var summary = f.Query("garden.greenhouse", new JsonObject { ["id"] = id })!;
        Assert.Equal(inside, (string?)summary["beds"]![0]!["id"]);
        Assert.Equal(4.8, f.Session.Quantities(id).First().Quantities.Single(x => x.Name == "BedArea").Value, 6);
        var grid = new GreenhouseSchedule().Grid(new QueryOf(f.Model));
        Assert.Equal(["Polytunnel 1", "Polytunnel 6 m, round", "Polytunnel", "6", "20", "3", "15"], grid.Rows[0].Take(7).ToArray());
        Assert.Equal("4.8", grid.Rows[0][12]);
        var members = new GreenhouseMemberSchedule().Grid(new QueryOf(f.Model));
        Assert.Contains(members.Rows, r => r[1] == "Hoops" && r[2] == "Ø40×1.5" && r[3] == "15");
    }

    [Fact]
    public void Its_parts_are_its_frames_purlins_braces_doors_vents_covering_and_anchors_and_its_plan_shows_them_whatever_its_height()
    {
        var f = new Fixture(new GardenModule(), new CivilModule());
        // On a terrain rising 10 cm a metre along x: it stands on the lowest ground under its corners.
        var pts = new JsonArray();
        for (var i = 0; i <= 15; i++) for (var j = -10; j <= 10; j++) pts.Add(new JsonArray(i * 2.0, j * 1.0, i * 0.2));
        f.Run("civil.addTerrain", new JsonObject { ["points"] = pts, ["datum"] = 0, ["interval"] = 0.5, ["majorEvery"] = 2, ["depth"] = 1 });
        var id = Add(f, "tunnel-6", 20, 6);
        var g = f.Session.Geometry(id)!;
        var keys = g.Parts.Select(p => p.Key!).ToList();
        Assert.Equal(15, keys.Count(k => k.StartsWith("hoop:")));
        Assert.Equal(3, keys.Count(k => k.StartsWith("purlin:")));
        // One braced bay at each end, both sides.
        Assert.Equal(4, keys.Count(k => k.StartsWith("brace:")));
        Assert.Contains("door:front:1", keys);
        Assert.Contains("door:back:1", keys);
        Assert.Contains("vent:front:1", keys);
        Assert.Contains("cover:roof", keys);
        Assert.Contains("anchors", keys);
        Assert.All(g.Parts, p => Assert.NotNull(p.Ifc));
        // The hoops' feet on the ground (0 m at x = 0), the stakes 0.6 m into it, the top 3 m over it and the film on the hoops.
        var hoop = g.Parts.First(p => p.Key == "hoop:1").Solid.Vertices;
        Assert.InRange(hoop.Max(v => v.Z), 3.015, 3.02 + 1e-9);
        Assert.Equal(-0.6, g.Parts.First(p => p.Key == "anchors").Solid.Vertices.Min(v => v.Z), 6);
        Assert.Equal(Materials.Find(f.Model, Greenhouses.FilmMaterial)!.Id, g.Parts.First(p => p.Key == "cover:roof").Material);
        // In plan: its footprint, its 13 inner hoops, its doors' leaves and swings.
        Assert.Contains(g.Plan!, p => p.Closed && p.Points.Count == 4);
        Assert.Equal(13, g.Plan!.Count(p => !p.Closed && p.Points.Count == 2 && Math.Abs(p.Points[0].X - p.Points[1].X) < 1e-9 && p.Points[0].X > 0.1 && p.Points[0].X < 19.9));
        Assert.True(Generator.SymbolicInPlan.Contains(Greenhouses.Class));
    }

    [Fact]
    public void The_configurator_preview_is_the_greenhouse_the_engine_builds_unsaved_in_a_scratch_project()
    {
        var f = new Fixture();
        var before = f.Model.Revision;
        var draft = GreenhouseTypes.ToJson(GreenhouseTypes.Shipped("gable-3x4")!);
        draft["spacing"] = 0.5;
        var r = (JsonObject)f.Query("types.preview", new JsonObject { ["class"] = GreenhouseTypes.Class, ["type"] = draft, ["views"] = new JsonArray("plan", "section", "3d") })!;
        Assert.Null(r["problem"]);
        var mesh = (JsonArray)r["mesh"]!;
        // Nine frames at 0.5 m over 4 m, drawn as the model draws them; the project itself untouched.
        Assert.Equal(9, mesh.Count(p => ((string?)p!["key"])?.StartsWith("frame:") == true));
        Assert.NotNull(r["plan"]);
        Assert.NotNull(r["section"]);
        Assert.Equal(before, f.Model.Revision);
        Assert.Empty(f.Model.OfClass(Greenhouses.Class));
    }
}
