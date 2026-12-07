using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Daylight;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Daylight studies (docs/plan-visualisation.md §5; GitHub issues 11 and 12; decisions 1430–1433). The maths ported from BimGo's
/// <c>DaylightTests</c> and <c>SunHoursAndCommentsTests</c> (MIT-0) with their numbers, then cases checkable by hand: an
/// unobstructed horizontal face gets every sun of the day and a daylight factor of 100 %, an unobstructed vertical one 39.6 % from
/// the CIE overcast sky and 10 % from the ground, a closed box gets nothing, and a box room with one window gets the BRE
/// split-flux IRC worked out from its own figures.
/// </summary>
public class DaylightTests
{
    // ─── The maths (BimGo's DaylightTests) ───────────────────────────────

    [Fact]
    public void Patches_cover_the_sky_and_round_trip()
    {
        var total = Enumerable.Range(0, DaylightMath.Patches).Sum(DaylightMath.PatchSolidAngle);
        Assert.Equal(2 * Math.PI, total, 9);
        for (var p = 0; p < DaylightMath.Patches; p++) Assert.Equal(p, DaylightMath.PatchOf(DaylightMath.PatchCentre(p)));
        Assert.Equal(-1, DaylightMath.PatchOf(new Vec3(1, 0, -0.1)));
        Assert.Equal(-1, DaylightMath.PatchOf(new Vec3(1, 0, 0)));
    }

    [Fact]
    public void The_overcast_sky_gives_an_unobstructed_horizontal_plane_one()
    {
        var l = DaylightMath.OvercastPatches();
        Assert.Equal(1.0, DaylightMath.HorizontalIlluminance(l), 6);
        // The zenith three times as bright as the horizon (2.5× between the top and bottom bands' centres).
        var ratio = l[(DaylightMath.AltBands - 1) * DaylightMath.AzBins] / l[0];
        Assert.InRange(ratio, 2.4, 3);
        // π/N Σ L over cosine-weighted rays: the whole sky, a daylight factor of 100 %.
        var rays = DaylightMath.CosineDirections(4096);
        Assert.Equal(1.0, Math.PI / rays.Length * rays.Sum(r => l[DaylightMath.PatchOf(r)]), 1.5);
        Assert.InRange(Math.PI / rays.Length * rays.Sum(r => l[DaylightMath.PatchOf(r)]), 0.97, 1.03);
    }

    [Fact]
    public void Cosine_directions_are_unit_upward_and_cosine_weighted()
    {
        var rays = DaylightMath.CosineDirections(1024);
        Assert.All(rays, r => { Assert.True(r.Z > 0); Assert.Equal(1, r.Length, 4); });
        Assert.Equal(2.0 / 3, rays.Average(r => r.Z), 2);
        Assert.InRange(rays.Average(r => r.X), -0.02, 0.02);
    }

    [Fact]
    public void The_clear_sky_is_bright_near_the_sun_and_scaled_to_the_diffuse_horizontal()
    {
        var sun = new Vec3(0, 1, 1).Normalized();
        var l = new double[DaylightMath.Patches];
        var diffuse = DaylightMath.ClearPatches(sun, l);
        Assert.Equal(DaylightMath.DiffuseHorizontalClear(sun.Z), diffuse, 6);
        Assert.InRange(DaylightMath.HorizontalIlluminance(l), diffuse * (1 - 1e-6), diffuse * (1 + 1e-6));
        Assert.True(l[DaylightMath.PatchOf(sun)] > 3 * l[DaylightMath.PatchOf(new Vec3(0, -1, 1).Normalized())]);
        Assert.Equal(0, DaylightMath.ClearPatches(new Vec3(0, 1, -0.1), l));

        Assert.InRange(DaylightMath.DirectNormalClear(Math.Sin(Math.PI / 3)), 90_000, 110_000);
        Assert.Equal(0, DaylightMath.DirectNormalClear(0.01));
        Assert.InRange(DaylightMath.DiffuseHorizontalClear(Math.Sin(Math.PI / 6)), 10_000, 13_000);
    }

    [Fact]
    public void Split_flux_matches_the_worked_example()
    {
        // 4 m² of glass in a 5 × 4 × 2.7 m room (A = 2·20 + 18·2.7 = 88.6 m²), R 0.5, Rfw 0.4, Rcw 0.6:
        // 0.85·4 / (88.6·0.5) · (39·0.4 + 5·0.6) = 1.4275… %
        Assert.Equal(1.4275, DaylightMath.InternalReflectedPercent(4, 88.6, 0.5, 0.4, 0.6), 3);
        Assert.Equal(0, DaylightMath.InternalReflectedPercent(0, 88.6, 0.5, 0.4, 0.6));
        Assert.Equal(10000.0 * 0.4 / (88.6 * 0.5), DaylightMath.FloorBounceLux(10000, 88.6, 0.5, 0.4), 2);
    }

    [Fact]
    public void Reflectance_follows_luminance_and_the_legend_runs_from_blue_to_red()
    {
        Assert.Equal(0.9, DaylightMath.ReflectanceOf(255, 255, 255));
        Assert.Equal(0.05, DaylightMath.ReflectanceOf(0, 0, 0));
        Assert.Equal(0.5, DaylightMath.ReflectanceOf(188, 188, 188), 1);
        Assert.Equal(((byte)75, (byte)107, (byte)169), DaylightMath.LegendColour(0, 7));
        Assert.Equal(((byte)234, (byte)38, (byte)0), DaylightMath.LegendColour(7, 7));
        Assert.Equal(DaylightMath.LegendColour(7, 7), DaylightMath.LegendColour(20, 7));
        Assert.Equal(DaylightMath.LegendColour(0, 7), DaylightMath.LegendColour(double.NaN, 7));
        Assert.Equal(9, DaylightMath.Step(5, 5));
        Assert.Equal(0, DaylightMath.Step(0.1, 5));
    }

    [Fact]
    public void Settings_are_clamped_and_presets_carry_their_targets()
    {
        var s = DaylightSettings.Read(new JsonObject { ["from"] = 15, ["to"] = 10, ["step"] = 7, ["grid"] = 0.3, ["workPlane"] = 9, ["rays"] = 300 });
        Assert.Equal(15.25, s.To);
        Assert.Equal(5, s.Step);
        Assert.Equal(0.25, s.Grid);
        Assert.Equal(2, s.WorkPlane);
        Assert.Equal(256, s.Rays);
        var order = DaylightSettings.Read(new JsonObject { ["preset"] = "order119" });
        Assert.Equal((DaylightSettings.SunHours, 12, 21, 1.5, 0.0), (order.Mode, order.Date.Month, order.Date.Day, order.Target!.Value, order.AreaShare));
        // A mode changed without a target takes the mode's own.
        var df = DaylightSettings.Read(new JsonObject { ["mode"] = DaylightSettings.Factor }, order);
        Assert.Equal((2.0, 50.0), (df.Target!.Value, df.AreaShare));
        // Read back as written.
        Assert.Equal(df.ToJson().ToJsonString(), DaylightSettings.Read(df.ToJson(), new DaylightSettings()).ToJson().ToJsonString());
        Assert.Throws<CommandException>(() => DaylightSettings.Read(new JsonObject { ["mode"] = "moonlight" }));
    }

    [Fact]
    public void A_material_says_its_visible_transmittance()
    {
        var glass = new Entity("g", "IfcMaterial", "Glass", []);
        Assert.Equal(0.702, MaterialLook.VisibleTransmittance(glass));
        Assert.Equal(0.45, MaterialLook.VisibleTransmittance(new Entity("t", "IfcMaterial", "Glass", new JsonObject { ["vlt"] = 0.45 })));
        Assert.Null(MaterialLook.VisibleTransmittance(new Entity("c", "IfcMaterial", "Concrete", [])));
        Assert.Equal(0.45, (double)MaterialLook.Of(glass).ToJson(new Entity("t", "IfcMaterial", "Glass", new JsonObject { ["vlt"] = 0.45 }))["vlt"]!);
    }

    // ─── On a model ──────────────────────────────────────────────────────

    sealed class F
    {
        public readonly Session Session;
        public F()
        {
            ILapinModule[] use = [new ArchitectureModule(), new DaylightModule()];
            Session = new Session(ModuleCatalog.Create(use), new ProductManifest("test", "Test", ["core", .. use.Select(m => m.Id)]));
        }
        public IModelView Model => Session.Model;
        public string Storey => Spatial.Storeys(Model).First().Id;
        public JsonNode? Run(string c, JsonObject a) { Session.Execute(c, a, out var r); return r; }
        public JsonNode? Query(string q, JsonObject? a = null) => Session.Query(q, a ?? []);
        public string Wall(double x1, double y1, double x2, double y2) =>
            (string)Run("architecture.addWall", new JsonObject { ["storeyId"] = Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["join"] = true })!["id"]!;
        public string Slab(double x0, double y0, double x1, double y1, double offset = 0) =>
            (string)Run("architecture.addSlab", new JsonObject { ["storeyId"] = Storey, ["offset"] = offset, ["points"] = new JsonArray(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1)) })!["id"]!;
        public string Study(JsonObject a) => (string)Run("daylight.addStudy", a)!["id"]!;
        public JsonObject Results(string id) => (JsonObject)Query("daylight.results", new JsonObject { ["id"] = id })!;
        /// <summary>A 5 × 4 m box room, 3 m high: four joined walls, a floor and a ceiling slab; the room placed inside.</summary>
        public (string Room, string South) Box()
        {
            var south = Wall(0, 0, 5, 0);
            Wall(5, 0, 5, 4); Wall(5, 4, 0, 4); Wall(0, 4, 0, 0);
            Slab(-0.5, -0.5, 5.5, 4.5);
            Slab(-0.5, -0.5, 5.5, 4.5, 3.0);
            var room = (string)Run("architecture.addRoom", new JsonObject { ["storeyId"] = Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
            return (room, south);
        }
    }

    static List<(Vec3 P, Vec3 N, double V)> Cells(JsonObject r)
    {
        var p = r["positions"]!.AsArray().Select(x => (double)x!).ToArray();
        var n = r["normals"]!.AsArray().Select(x => (double)x!).ToArray();
        var v = r["values"]!.AsArray().Select(x => (double)x!).ToArray();
        return Enumerable.Range(0, v.Length).Select(i => (new Vec3(p[3 * i], p[3 * i + 1], p[3 * i + 2]), new Vec3(n[3 * i], n[3 * i + 1], n[3 * i + 2]), v[i])).ToList();
    }

    [Fact]
    public void An_unobstructed_horizontal_face_gets_every_sun_of_the_day()
    {
        var f = new F();
        var slab = f.Slab(0, 0, 2, 2);
        var id = f.Study(new JsonObject { ["mode"] = "sunHours", ["date"] = "2026-06-21", ["from"] = 0, ["to"] = 24, ["step"] = 10, ["utcOffset"] = 2, ["summerTime"] = false, ["grid"] = 0.5, ["elements"] = new JsonArray(slab), ["target"] = null });
        f.Run("daylight.run", new JsonObject { ["id"] = id });
        var top = Cells(f.Results(id)).Where(c => c.N.Z > 0.9).ToList();
        Assert.Equal(16, top.Count);
        // By hand: each 10-minute sample whose sun stands higher than the grazing limit (sin α > 0.02) over the place.
        var (lon, lat, _) = Sun.Place(f.Model);
        var lit = 0;
        for (var minutes = 5.0; minutes < 24 * 60; minutes += 10)
            if (Sun.At(Sun.Utc(new DateOnly(2026, 6, 21), minutes / 60, 2, false), lat, lon) is { Up: true } s && Math.Sin(s.Altitude * Math.PI / 180) > DaylightMath.Grazing) lit++;
        Assert.All(top, c => Assert.Equal(lit / 6.0, c.V, 3));
        // Bucharest on the summer solstice: about 15 hours of sun.
        Assert.InRange(lit / 6.0, 14.5, 15.8);
    }

    [Fact]
    public void A_closed_box_gets_neither_sun_nor_daylight()
    {
        var f = new F();
        var (room, _) = f.Box();
        var sun = f.Study(new JsonObject { ["preset"] = "order119", ["rooms"] = new JsonArray(room), ["grid"] = 0.5 });
        f.Run("daylight.run", new JsonObject { ["id"] = sun });
        var r = f.Results(sun);
        Assert.NotEmpty(Cells(r));
        Assert.All(Cells(r), c => Assert.Equal(0, c.V));
        var owner = r["owners"]!.AsArray().Single()!;
        Assert.False((bool)owner["pass"]!);

        var df = f.Study(new JsonObject { ["mode"] = "daylightFactor", ["rooms"] = new JsonArray(room), ["grid"] = 0.5, ["rays"] = 128 });
        f.Run("daylight.run", new JsonObject { ["id"] = df });
        var d = f.Results(df);
        Assert.All(Cells(d), c => Assert.Equal(0, c.V, 6));
        Assert.Equal(0, (double)d["owners"]![0]!["light"]!["windowArea"]!);
    }

    [Fact]
    public void An_unobstructed_face_sees_the_overcast_sky_as_the_cie_formula_says()
    {
        var f = new F();
        var wall = f.Wall(0, 0, 6, 0);
        // A floor 200 m away, its top unobstructed (the wall's 3 m hide less than 0.1 % of its sky).
        var slab = f.Slab(200, 0, 201, 1);
        var id = f.Study(new JsonObject { ["mode"] = "daylightFactor", ["grid"] = 0.5, ["rays"] = 512, ["elements"] = new JsonArray(wall, slab) });
        f.Run("daylight.run", new JsonObject { ["id"] = id });
        var cells = Cells(f.Results(id));
        // Its top: the whole sky, a daylight factor of 100 %.
        var top = cells.Where(c => c.N.Z > 0.9).ToList();
        Assert.NotEmpty(top);
        Assert.All(top, c => Assert.InRange(c.V, 97, 103));
        // A face standing up: the CIE overcast sky gives a vertical plane 39.6 % of the horizontal; the ground (ρ 0.2) under its lower
        // half 0.5 × 0.2 = 10 %: 49.6 % in all. The long faces' middle cells (the wall's ends see the same).
        var side = cells.Where(c => Math.Abs(c.N.Y) > 0.9).ToList();
        Assert.NotEmpty(side);
        Assert.InRange(side.Average(c => c.V), 47.6, 51.6);
    }

    [Fact]
    public void A_box_room_with_one_window_gets_the_split_flux_irc_of_its_own_figures()
    {
        var f = new F();
        var (room, south) = f.Box();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south, ["along"] = 2.5 });
        var id = f.Study(new JsonObject { ["preset"] = "df2", ["rooms"] = new JsonArray(room), ["grid"] = 0.5, ["rays"] = 256 });
        var reply = (JsonObject)f.Run("daylight.run", new JsonObject { ["id"] = id })!;
        Assert.Null(reply["data"]);
        var r = f.Results(id);
        var owner = r["owners"]![0]!;
        var light = owner["light"]!;
        double W = (double)light["windowArea"]!, A = (double)light["totalArea"]!, F0 = (double)light["floorArea"]!, vlt = (double)light["vlt"]!;
        // The glazing found is the window's glass, one face of each pane: under the window's own opening.
        Assert.InRange(W, 0.5, 2.5);
        Assert.Equal(0.702, vlt, 3);
        // A = 2 F + P H with the room's own outline and its 3 m.
        var outline = Rooms.Of(f.Model.Get(room)!, f.Model, f.Session.Geometry)!;
        Assert.Equal(2 * outline.NetArea + outline.NetPerimeter * 3, A, 3);
        Assert.Equal(outline.NetArea, F0, 3);
        // The split-flux formula by hand with the standard reflectances (0.7, 0.5, 0.2; the glass 0.1).
        var wall = A - 2 * F0;
        var R = (0.2 * F0 + 0.7 * F0 + 0.5 * (wall - W) + 0.1 * W) / A;
        var Rfw = (0.2 * F0 + 0.5 * wall / 2) / (F0 + wall / 2);
        var Rcw = (0.7 * F0 + 0.5 * wall / 2) / (F0 + wall / 2);
        var irc = vlt * W / (A * (1 - R)) * (39 * Rfw + 5 * Rcw);
        Assert.Equal(irc, (double)light["irc"]!, 3);
        // Every cell gets at least the IRC; the cells by the window more, through it from the sky.
        var cells = Cells(r);
        Assert.All(cells, c => Assert.True(c.V >= irc - 1e-3, $"{c.V} < {irc}"));
        var near = cells.Where(c => c.P.Y < 1).Average(c => c.V);
        var far = cells.Where(c => c.P.Y > 3).Average(c => c.V);
        Assert.True(near > far && near > irc + 0.5, $"near {near}, far {far}, IRC {irc}");
        Assert.Equal(cells.Average(c => c.V), (double)owner["mean"]!, 2);
        Assert.Equal(Math.Round(cells.Min(c => c.V) / cells.Average(c => c.V), 3), (double)owner["uniformity"]!, 2);
    }

    [Fact]
    public void A_run_is_kept_shown_out_of_date_once_the_model_changes_and_goes_out_as_csv_and_a_schedule()
    {
        var f = new F();
        var (room, south) = f.Box();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south, ["along"] = 2.5 });
        var id = f.Study(new JsonObject { ["preset"] = "en17037-sun", ["rooms"] = new JsonArray(room), ["grid"] = 0.5 });
        f.Run("daylight.run", new JsonObject { ["id"] = id });
        var cells = Cells(f.Results(id));
        Assert.Contains(cells, c => c.V > 0);
        Assert.False((bool)f.Results(id)["stale"]!);
        Assert.False((bool)((JsonObject)f.Query("daylight.studies")!)["studies"]![0]!["stale"]!);

        var csv = ((string)f.Query("daylight.csv", new JsonObject { ["id"] = id })!["text"]!).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(cells.Count + 1, csv.Length);
        Assert.StartsWith("cell,surface,id,name,x,y,z,nx,ny,nz,value (h),pass", csv[0]);
        Assert.Contains(",room,", csv[1]);

        var grid = f.Session.Catalog.All<IScheduleSource>().Single(s => s.Kind == "daylightRooms").Grid(f.Session.Reader);
        Assert.Equal(2, grid.Rows.Count);
        Assert.Equal("Pass", grid.Rows[0][^1]);

        // Undone, the study is as it was before the run; run again, then the model changes: out of date, its numbers kept.
        f.Session.Undo();
        Assert.False((bool)f.Results(id)["ran"]!);
        f.Session.Redo();
        Assert.True((bool)f.Results(id)["ran"]!);
        f.Wall(10, 10, 12, 10);
        Assert.True((bool)f.Results(id)["stale"]!);
        // Its settings changed: out of date too.
        f.Session.Undo();
        Assert.False((bool)f.Results(id)["stale"]!);
        f.Run("daylight.setStudy", new JsonObject { ["id"] = id, ["step"] = 15 });
        Assert.True((bool)f.Results(id)["stale"]!);
    }

    [Fact]
    public void A_run_stopped_writes_nothing()
    {
        var f = new F();
        var (room, _) = f.Box();
        var id = f.Study(new JsonObject { ["mode"] = "daylightFactor", ["rooms"] = new JsonArray(room) });
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        f.Session.Cancellation = stop.Token;
        var ex = Assert.Throws<CommandException>(() => f.Run("daylight.run", new JsonObject { ["id"] = id }));
        Assert.StartsWith("Cancelled", ex.Message);
        f.Session.Cancellation = default;
        Assert.False((bool)f.Results(id)["ran"]!);
    }

    [Fact]
    public void Illuminance_reaches_the_target_by_the_window_for_its_share_of_the_day()
    {
        var f = new F();
        var (room, south) = f.Box();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south, ["along"] = 2.5 });
        var id = f.Study(new JsonObject { ["preset"] = "en17037-lux", ["rooms"] = new JsonArray(room), ["grid"] = 0.5, ["rays"] = 128, ["step"] = 15, ["date"] = "2026-03-21" });
        f.Run("daylight.run", new JsonObject { ["id"] = id });
        var r = f.Results(id);
        var cells = Cells(r);
        Assert.All(cells, c => Assert.True(c.V > 0));
        // By the window more than at the back; the cells reaching 300 lx for half the daylight hours are marked.
        Assert.True(cells.Where(c => c.P.Y < 1).Average(c => c.V) > cells.Where(c => c.P.Y > 3).Average(c => c.V));
        Assert.Equal(cells.Count, r["reach"]!.AsArray().Count);
        Assert.Contains(r["reach"]!.AsArray(), x => (int)x! == 1);
    }

    [Fact]
    public void Plans_of_the_rooms_storey_draw_the_map_and_its_legend()
    {
        var f = new F();
        var (room, south) = f.Box();
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = south, ["along"] = 2.5 });
        var id = f.Study(new JsonObject { ["preset"] = "order119", ["rooms"] = new JsonArray(room), ["grid"] = 0.5 });
        f.Run("daylight.run", new JsonObject { ["id"] = id });
        var view = "plan:" + f.Storey;
        string Drawn() => f.Query("view.drawing", new JsonObject { ["id"] = view })!.ToJsonString();
        var drawn = Drawn();
        Assert.Contains(DaylightMath.Fail, drawn);
        Assert.Contains("Sun hours (h)", drawn);
        Assert.Contains("Indicative, not a compliance check", drawn);
        // Off plans: nothing.
        f.Run("daylight.setStudy", new JsonObject { ["id"] = id, ["onPlans"] = false });
        Assert.DoesNotContain("Indicative, not a compliance check", Drawn());
    }
}
