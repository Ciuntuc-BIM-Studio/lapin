using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using static Lapin.Ifc.Step;

namespace Lapin.Engine.Tests;

/// <summary>
/// The building summary, stage 1 (docs/plan-building-summary.md, forum topic 200, Rychlas; decision 4971): the figures a permit
/// asks for, worked out on every ask from a small house and checked against numbers worked out by hand: the footprint (PN-ISO
/// 9836's vertical projection and the area schemes'), the gross floor area with its switches, the usable area with the room's
/// Usable, the outdoor areas, the gross volume, the heights from a reference ground level, the storeys above and below, the roof
/// pitches, the site and the coverage ratio; values typed over figures (one undo step, refused when they do not fit), the area
/// schemes' formulas reading them (building.coverage), the schedule and Lapin_BuildingSummary on the IfcBuilding.
/// </summary>
public sealed class BuildingSummaryTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-building-summary").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    static JsonArray Rect(double x0, double y0, double x1, double y1) => new(new JsonArray(x0, y0), new JsonArray(x1, y0), new JsonArray(x1, y1), new JsonArray(x0, y1));

    /// <summary>A ring of 0.30 m walls whose outer faces are the rectangle 0..x1 × 0..y1 (their lines 0.15 m in).</summary>
    static List<string> Ring(Fixture f, string storey, string type, double x1, double y1)
    {
        var (a, b, c, d) = (0.15, 0.15, x1 - 0.15, y1 - 0.15);
        return new[] { (a, b, c, b), (c, b, c, d), (c, d, a, d), (a, d, a, b) }
            .Select(w => (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = storey, ["x1"] = w.Item1, ["y1"] = w.Item2, ["x2"] = w.Item3, ["y2"] = w.Item4, ["typeId"] = type })!["id"]!).ToList();
    }

    static string Room(Fixture f, string storey, string name, string function, double x0, double y0, double x1, double y1) =>
        (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = storey, ["name"] = name, ["function"] = function, ["points"] = Rect(x0, y0, x1, y1) })!["id"]!;

    sealed record House(Fixture F, string Basement, string Ground, string First, string Attic, string Living, string Technical, string Hall, string Door, string Roof);

    /// <summary>
    /// The fixture house, every measure chosen so the figures can be worked out by hand. Walls 0.30 m thick, their outer faces on
    /// round numbers. Storeys: a basement at −3.00 (3.00 high), the ground floor at ±0.00, the first floor at +3.00, an attic at
    /// +6.00 (1.00 high: its knee walls), each to the next one 3.00 m.
    /// <list type="bullet">
    /// <item>Basement: outer faces 12 × 8 = 96 m²; one room, a garage, 11.40 × 7.40 = 84.36 m² (an underground garage).</item>
    /// <item>Ground floor: outer faces 10 × 8 = 80 m²; Living 5.65 × 7.40 = 41.81 m² (usable), Technical 3.65 × 2.70 = 9.855 m²
    /// and Hall (circulation) 3.65 × 4.70 = 17.155 m² (not usable by function); an entrance door in the south wall; a terrace
    /// outside, 3 × 4 = 12 m² (an outdoor space), under a flat porch roof; a stair inside, from the ground to the first floor.</item>
    /// <item>First floor: 10 × 8 = 80 m²; Bedroom 9.40 × 6.40 = 60.16 m² (usable), a Shaft 1.00 × 1.00 = 1.00 m² (not usable); a
    /// balcony on the north face, 4.00 × 1.50 = 6.00 m².</item>
    /// <item>Attic: 10 × 8 = 80 m²; a storage room 9.40 × 7.40 = 69.56 m² (usable); its south knee wall a parapet 1.50 m high
    /// (top +7.50); a gable roof over 10 × 8 at 45°, no overhangs, its ridge along x, on the attic's wall plates at +7.00.</item>
    /// </list>
    /// </summary>
    static House Make()
    {
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 30", ("Brick", 0.30, true));
        var ground = f.Storey;
        f.Run("storey.update", new JsonObject { ["id"] = ground, ["name"] = "Ground floor", ["height"] = 3.0 });
        var basement = (string)f.Run("storey.create", new JsonObject { ["name"] = "Basement", ["elevation"] = -3.0, ["height"] = 3.0 })!["id"]!;
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var attic = (string)f.Run("storey.create", new JsonObject { ["name"] = "Attic", ["elevation"] = 6.0, ["height"] = 1.0 })!["id"]!;
        Ring(f, basement, type, 12, 8);
        var groundWalls = Ring(f, ground, type, 10, 8);
        Ring(f, first, type, 10, 8);
        var atticWalls = Ring(f, attic, type, 10, 8);
        // The south knee wall of the attic: a parapet, 1.50 m high (its top at +7.50), standing through the roof's edge (its top
        // its own, not cut to the roof: roofTop none).
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(atticWalls[0]), ["attrs"] = new JsonObject { ["height"] = 1.5, ["roofTop"] = "none" } });
        f.Session.Edit("parapet", e => e.Replace(f.Model.Get(atticWalls[0])!.With(predefinedType: "PARAPET")));

        Room(f, basement, "Garage", "Garage", 0.30, 0.30, 11.70, 7.70);
        var living = Room(f, ground, "Living", "Living", 0.30, 0.30, 5.95, 7.70);
        var technical = Room(f, ground, "Technical", "Technical", 6.05, 0.30, 9.70, 3.00);
        var hall = Room(f, ground, "Hall", "Circulation", 6.05, 3.00, 9.70, 7.70);
        Room(f, first, "Bedroom", "Bedroom", 0.30, 0.30, 9.70, 6.70);
        Room(f, first, "Shaft", "Shaft", 0.30, 6.70, 1.30, 7.70);
        Room(f, attic, "Storage", "Storage", 0.30, 0.30, 9.70, 7.70);
        // The terrace: an outdoor space (IfcSpace EXTERNAL), as a space layout makes one.
        var terrace = Room(f, ground, "Terrace", "Terrace", 10, 0, 13, 4);
        f.Session.Edit("terrace", e =>
        {
            var t = f.Model.Get(terrace)!;
            var attrs = t.CloneAttrs();
            attrs["outdoor"] = "terrace";
            e.Replace(t.With(attrs: attrs, predefinedType: "EXTERNAL"));
        });
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = groundWalls[0], ["along"] = 3 })!["id"]!;
        f.Run("architecture.addStair", new JsonObject { ["storeyId"] = ground, ["x"] = 2, ["y"] = 1, ["x2"] = 2, ["y2"] = 4, ["width"] = 1.0, ["topStoreyId"] = first });
        f.Run("architecture.addBalcony", new JsonObject { ["storeyId"] = first, ["style"] = "cantilever", ["contour"] = Rect(3, 8, 7, 9.5) });
        var roof = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = attic, ["points"] = Rect(0, 0, 10, 8) })!["id"]!;
        // A gable roof at 45°, its ridge along x, no overhangs, a deck (no rafters on plates): its planes start at the plate, +7.00.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(roof), ["attrs"] = new JsonObject { ["shape"] = "gable", ["pitch"] = 45, ["overhang"] = 0, ["gableOverhang"] = 0, ["structure"] = "none" } });
        // The porch's flat roof over the terrace: its pitch 0°.
        var porch = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = ground, ["points"] = Rect(10, 0, 13, 4) })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(porch), ["attrs"] = new JsonObject { ["shape"] = "flat" } });
        return new House(f, basement, ground, first, attic, living, technical, hall, door, roof);
    }

    static BuildingSummary.Summary Sum(Fixture f) => BuildingSummary.Evaluate(f.Model, f.Session.Catalog, f.Session.Geometry);

    static void Set(Fixture f, JsonObject a) => f.Run("architecture.updateBuildingSummary", a);

    static double V(BuildingSummary.Summary s, string key) => s.Value(key) ?? throw new Xunit.Sdk.XunitException($"{key} has no value");

    [Fact]
    public void Every_figure_of_the_fixture_house_matches_the_numbers_worked_out_by_hand()
    {
        var h = Make();
        var f = h.F;
        Set(f, new JsonObject { ["reference"] = -0.45, ["site"] = new JsonObject { ["area"] = 500 } });
        var s = Sum(f);

        // Footprint: the projection of the ground floor, first floor and attic, each 10 × 8, one union = 80 m² (the basement's
        // 12 × 8 is below ground, the balcony and the terrace's steps left out); the area schemes' footprint the same outline.
        Assert.Equal(80, V(s, "footprintProjection"), 3);
        Assert.Equal(80, V(s, "footprintScheme"), 3);
        Assert.Equal(80, V(s, "footprint"), 3);
        // Gross floor area: 96 + 80 + 80 + 80 = 336 m², per storey in the schedule.
        Assert.Equal(336, V(s, "grossArea"), 3);
        Assert.Equal([96.0, 80, 80, 80], s.Storeys.Select(r => Math.Round(r.Gross, 3)));
        Assert.Equal([true, false, false, false], s.Storeys.Select(r => r.Below));
        Assert.True(s.Storeys[0].Garage);
        Assert.True(s.Storeys[3].Attic);
        // Usable floor area: Garage 84.36 + Living 41.81 + Bedroom 60.16 + Storage 69.56 = 255.89 m² (Technical, Hall and Shaft not usable by their function).
        Assert.Equal(255.89, V(s, "usableArea"), 3);
        // Outdoor areas: the terrace 12 m², the balcony 6 m², 18 m² in all.
        Assert.Equal(12, V(s, "terraceArea"), 3);
        Assert.Equal(6, V(s, "balconyArea"), 3);
        Assert.Equal(0, V(s, "loggiaArea"), 9);
        Assert.Equal(18, V(s, "outdoorArea"), 3);
        // Gross volume: basement 96 × 3 = 288, ground 80 × 3 = 240, first 80 × 3 = 240, attic 80 × 1 = 80 (to the wall plate at
        // +7.00), and under the gable roof: a triangle 8 m wide and 4 m high (45°) along 10 m, 8 × 4 / 2 × 10 = 160; 1008 m³.
        Assert.Equal(1008, V(s, "volume"), 1);
        // Heights from the reference ground level −0.45: the parapet's top +7.50 → 7.95 m; the cornice, where the gable roof meets the walls
        // edge at its plate +7.00 → 7.45 m; the ridge: the roof's highest point, over the planes' ridge at +11.00 by the build-up.
        Assert.Equal(-0.45, V(s, "referenceLevel"), 9);
        Assert.Equal(7.95, V(s, "parapetHeight"), 3);
        Assert.Equal(7.45, V(s, "corniceHeight"), 2);
        var ridge = V(s, "ridgeHeight");
        Assert.InRange(ridge, 11.45, 12.5);
        Assert.Equal(f.Bounds(h.Roof).Max.Z + 0.45, ridge, 6);
        Assert.Equal(ridge, V(s, "height"), 9);
        // Storeys: the basement's middle at −1.50 is under −0.45, so one below and three above.
        Assert.Equal(3, V(s, "storeysAbove"));
        Assert.Equal(1, V(s, "storeysBelow"));
        // Roof pitch: the gable's 45° and the porch's flat roof 0°.
        Assert.Equal(0, V(s, "roofPitchMin"), 9);
        Assert.Equal(45, V(s, "roofPitchMax"), 9);
        // The site typed 500 m², the coverage 80 / 500 = 0.16.
        Assert.Equal(500, V(s, "siteArea"), 9);
        Assert.Equal(0.16, V(s, "coverage"), 6);
        // Each figure says how it was measured; nothing typed.
        Assert.All(s.Figures, x => Assert.False(string.IsNullOrWhiteSpace(x.How)));
        Assert.DoesNotContain(s.Figures, x => x.IsTyped);
        Assert.Contains("PN-ISO 9836", s["footprintProjection"].How);
        Assert.Equal(["parts below ground", "outside steps and ramps", "open balconies"], s["footprintProjection"].Out);
    }

    [Fact]
    public void The_switches_change_the_totals_and_say_what_they_leave_out()
    {
        var h = Make();
        var f = h.F;
        // Basements out: 336 − 96 = 240; the basement is still in the volume and below ground.
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["grossBasements"] = false } });
        var s = Sum(f);
        Assert.Equal(240, V(s, "grossArea"), 3);
        Assert.Equal(["basements"], s["grossArea"].Out);
        Assert.Equal(1008, V(s, "volume"), 1);
        // Basements in again, underground garages out: the basement is a garage, 240 again.
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["grossBasements"] = true, ["grossGarages"] = false } });
        Assert.Equal(240, V(Sum(f), "grossArea"), 3);
        // Attics out, garages in: 336 − 80 = 256; terraces and balconies in: + 12 + 6 = 274.
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["grossGarages"] = true, ["grossAttics"] = false } });
        Assert.Equal(256, V(Sum(f), "grossArea"), 3);
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["grossTerraces"] = true, ["grossBalconies"] = true } });
        s = Sum(f);
        Assert.Equal(274, V(s, "grossArea"), 3);
        Assert.Equal(["terraces", "balconies and loggias"], s["grossArea"].In);

        // The footprint with what is below ground: the basement's 12 × 8 over the 10 × 8 above, 96 m²; with the open balcony
        // too, 96 + 4 × 1.5 = 102 m². The coverage follows the footprint (site 600: 102 / 600 = 0.17).
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["footprintBelowGround"] = true }, ["site"] = new JsonObject { ["area"] = 600 } });
        Assert.Equal(96, V(Sum(f), "footprintProjection"), 3);
        Set(f, new JsonObject { ["switches"] = new JsonObject { ["footprintBalconies"] = true } });
        s = Sum(f);
        Assert.Equal(102, V(s, "footprintProjection"), 3);
        Assert.Equal(0.17, V(s, "coverage"), 6);
        // The area schemes' footprint read instead: the walls on the ground storey, 80 m² (80 / 600).
        Set(f, new JsonObject { ["footprintFrom"] = "scheme" });
        s = Sum(f);
        Assert.Equal(80, V(s, "footprint"), 3);
        Assert.Equal(80.0 / 600, V(s, "coverage"), 6);
        // The steps: the stair inside adds nothing to the projection (it stands inside the outline).
        Set(f, new JsonObject { ["footprintFrom"] = "projection", ["switches"] = new JsonObject { ["footprintStairs"] = true, ["footprintBalconies"] = false } });
        Assert.Equal(96, V(Sum(f), "footprintProjection"), 3);
        // Outside steps, 1 m wide, standing apart east of the terrace: their print comes in, no more than their box in plan.
        var steps = (string)f.Run("architecture.addStair", new JsonObject { ["storeyId"] = h.Ground, ["x"] = 15, ["y"] = 1, ["x2"] = 15, ["y2"] = 2, ["width"] = 1.0, ["topStoreyId"] = h.First })!["id"]!;
        var sb = f.Bounds(steps);
        var withSteps = V(Sum(f), "footprintProjection");
        Assert.InRange(withSteps, 96 + 0.9 * (sb.Max.Y - sb.Min.Y), 96 + (sb.Max.X - sb.Min.X) * (sb.Max.Y - sb.Min.Y) + 1e-6);
        f.Session.Undo();

        // The height to the cornice, then to the parapet; the reference at the door's foot (±0.00): +7.00 and +7.50.
        Set(f, new JsonObject { ["heightTo"] = "cornice", ["referenceDoor"] = h.Door });
        s = Sum(f);
        Assert.Equal(0, V(s, "referenceLevel"), 3);
        Assert.Equal(7.0, V(s, "height"), 2);
        Set(f, new JsonObject { ["heightTo"] = "parapet" });
        Assert.Equal(7.5, V(Sum(f), "height"), 3);
        // A reference high enough puts the ground floor under it too: +1.60 is over its middle at +1.50.
        Set(f, new JsonObject { ["referenceDoor"] = null, ["reference"] = 1.6 });
        s = Sum(f);
        Assert.Equal((2.0, 2.0), (V(s, "storeysAbove"), V(s, "storeysBelow")));
    }

    [Fact]
    public void A_fence_on_the_ground_storey_is_not_the_building()
    {
        // Decision 5308 (rehearsing the building summary film on garden-farm-test, whose fence is walls on the ground storey): a
        // closed ring of 0.20 m walls, 1.50 m high, round the house (its lines 28 × 22 m), encloses no room. Before, it took the
        // ground floor's outline (the ring's outer loop, over 600 m², the house inside it) into the footprint and the gross area.
        var h = Make();
        var f = h.F;
        Set(f, new JsonObject { ["site"] = new JsonObject { ["area"] = 800 } });
        var fence = new[] { (-9.0, -7.0, 19.0, -7.0), (19.0, -7.0, 19.0, 15.0), (19.0, 15.0, -9.0, 15.0), (-9.0, 15.0, -9.0, -7.0) }
            .Select(w => (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = h.Ground, ["x1"] = w.Item1, ["y1"] = w.Item2, ["x2"] = w.Item3, ["y2"] = w.Item4, ["thickness"] = 0.2, ["height"] = 1.5 })!["id"]!).ToList();
        var s = Sum(f);
        Assert.Equal(80, V(s, "footprintProjection"), 3);
        Assert.Equal(80, V(s, "footprintScheme"), 3);
        Assert.Equal(336, V(s, "grossArea"), 3);
        Assert.Equal(0.1, V(s, "coverage"), 6);
        // Each says so.
        Assert.Contains(BuildingSummary.NotBuildingWalls, s["footprintProjection"].Out!);
        Assert.Contains(BuildingSummary.NotBuildingWalls, s["grossArea"].Out!);
        Assert.Equal(80, AreaPlans.FootprintOf(f.Model, f.Session.Catalog, null, "m2").Area, 3);

        // The user says the fence is the building (its role external): it counts, the ring's outer outline (28.2 × 22.2 m and more).
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray([.. fence.Select(x => (JsonNode)x)]), ["attrs"] = new JsonObject { [AreaPlans.RoleKey] = "external" } });
        s = Sum(f);
        Assert.True(V(s, "footprintProjection") > 28.2 * 22.2 - 1e-6);
        Assert.DoesNotContain(BuildingSummary.NotBuildingWalls, s["footprintProjection"].Out!);
        // Set to the site role, it is out again.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray([.. fence.Select(x => (JsonNode)x)]), ["attrs"] = new JsonObject { [AreaPlans.RoleKey] = "site" } });
        Assert.Equal(80, V(Sum(f), "footprintProjection"), 3);

        // A storey without rooms keeps all its walls (what else would say which is the building?), its site-role ones aside.
        var shed = (string)f.Run("storey.create", new JsonObject { ["name"] = "Sheds", ["elevation"] = 20.0, ["height"] = 3.0 })!["id"]!;
        Ring(f, shed, f.Model.OfClass(IfcClass.Wall).Select(w => Types.Of(f.Model, w)?.Id).First(x => x != null)!, 4, 3);
        Assert.Equal(12, Sum(f).Storeys.Single(r => r.Storey.Id == shed).Gross, 3);
    }

    [Fact]
    public void A_site_wall_left_out_keeps_the_walls_of_the_storey_below_that_rise_through_the_storey()
    {
        // Audit 02.01.2027: a storey's outline is found among every wall across its plane, those standing on the storey below
        // and rising through it too (a two-storey wall). A wall left out of the building (a garden wall, role site) made the
        // outline again from the storey's own walls only, so the walls from below went with it: the first floor measured 0 m².
        var f = new Fixture(new ArchitectureModule());
        var type = f.Type("Brick 30", ("Brick", 0.30, true));
        f.Run("storey.update", new JsonObject { ["id"] = f.Storey, ["name"] = "Ground floor", ["height"] = 3.0 });
        var first = (string)f.Run("storey.create", new JsonObject { ["name"] = "First floor", ["elevation"] = 3.0, ["height"] = 3.0 })!["id"]!;
        var walls = Ring(f, f.Storey, type, 10, 8);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray([.. walls.Select(x => (JsonNode)x)]), ["attrs"] = new JsonObject { ["height"] = 6.0 } });
        Room(f, f.Storey, "Living", "Living", 0.30, 0.30, 9.70, 7.70);
        Room(f, first, "Bedroom", "Bedroom", 0.30, 0.30, 9.70, 7.70);
        Assert.Equal(80, Sum(f).Storeys.Single(r => r.Storey.Id == first).Gross, 3);
        // A garden wall on the first floor's terrace, set to the site role: left out, and the rest as it was.
        var garden = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = first, ["x1"] = 12, ["y1"] = 0, ["x2"] = 16, ["y2"] = 0, ["thickness"] = 0.2, ["height"] = 1.5 })!["id"]!;
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(garden), ["attrs"] = new JsonObject { [AreaPlans.RoleKey] = "site" } });
        var s = Sum(f);
        Assert.Equal(80, s.Storeys.Single(r => r.Storey.Id == first).Gross, 3);
        Assert.Equal(160, V(s, "grossArea"), 3);
    }

    [Fact]
    public void A_rooms_usable_says_yes_or_no_over_its_function_and_the_functions_are_the_users()
    {
        var h = Make();
        var f = h.F;
        // Living marked not usable: 255.89 − 41.81 = 214.08; Technical marked usable: + 9.855 = 223.935.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(h.Living), ["attrs"] = new JsonObject { ["usable"] = "no" } });
        Assert.Equal(214.08, V(Sum(f), "usableArea"), 3);
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(h.Technical), ["attrs"] = new JsonObject { ["usable"] = "yes" } });
        Assert.Equal(223.935, V(Sum(f), "usableArea"), 3);
        // Circulation usable by function: the Hall's 17.155 too, 241.09.
        Set(f, new JsonObject { ["notUsable"] = new JsonArray("Technical", "Shaft") });
        Assert.Equal(241.09, V(Sum(f), "usableArea"), 3);
        // Back to by its function: the Living counts again.
        f.Run("element.update", new JsonObject { ["ids"] = new JsonArray(h.Living), ["attrs"] = new JsonObject { ["usable"] = null } });
        Assert.Equal(282.9, V(Sum(f), "usableArea"), 3);
    }

    /// <summary>A module that writes the project's summary settings as given, past the commands' checks (a file written by other software, a script).</summary>
    sealed class RawSettings : ILapinModule
    {
        public string Id => "raw";
        public string Name => "Raw settings";

        public void Register(IModuleRegistry r) =>
            r.Command("set", "Set raw", (ctx, a) =>
            {
                var project = Spatial.Project(ctx.Model)!;
                var attrs = project.CloneAttrs();
                attrs[BuildingSummary.Key] = a["value"]!.DeepClone();
                ctx.Replace(project.With(attrs: attrs));
                return null;
            });
    }

    [Fact]
    public void Switches_written_as_something_other_than_an_object_read_as_their_defaults()
    {
        // Audit P6: Read indexed switches by key whatever it was, so a list or a number written in the project threw.
        var f = new Fixture(new ArchitectureModule(), new RawSettings());
        foreach (JsonNode bad in new JsonNode[] { new JsonArray(1, 2), JsonValue.Create(3) })
        {
            f.Run("raw.set", new JsonObject { ["value"] = new JsonObject { ["switches"] = bad.DeepClone() } });
            var settings = BuildingSummary.Read(f.Model);
            Assert.All(BuildingSummary.Switches, x => Assert.Equal(x.Default, settings[x.Key]));
            BuildingSummary.Evaluate(f.Model, f.Session.Catalog, f.Session.Geometry);
        }
    }

    [Fact]
    public void A_typed_value_stands_over_the_measured_one_in_one_undo_step_and_a_bad_one_is_refused()
    {
        var h = Make();
        var f = h.F;
        Set(f, new JsonObject { ["site"] = new JsonObject { ["area"] = 500 } });
        Set(f, new JsonObject { ["overrides"] = new JsonObject { ["volume"] = 1000, ["footprint"] = 90 } });
        var s = Sum(f);
        Assert.Equal(1000, V(s, "volume"), 9);
        Assert.True(s["volume"].IsTyped);
        Assert.Equal(1008, s["volume"].Measured!.Value, 1);
        // The coverage reads the footprint typed: 90 / 500.
        Assert.Equal(0.18, V(s, "coverage"), 6);
        // One undo step: both gone together.
        f.Session.Undo();
        s = Sum(f);
        Assert.False(s["volume"].IsTyped);
        Assert.False(s["footprint"].IsTyped);
        // Null clears one.
        Set(f, new JsonObject { ["overrides"] = new JsonObject { ["storeysAbove"] = 4 } });
        Assert.Equal(4, V(Sum(f), "storeysAbove"));
        Set(f, new JsonObject { ["overrides"] = new JsonObject { ["storeysAbove"] = null } });
        Assert.Equal(3, V(Sum(f), "storeysAbove"));

        // Refused, and nothing changed: a negative height, a half storey, a coverage over 1, an angle over 90°, a figure the
        // summary has not, the reference level (a setting), a word; a switch it has not, a door that is a wall.
        foreach (var (key, value) in new (string, JsonNode?)[] { ("height", -1), ("storeysAbove", 2.5), ("coverage", 1.5), ("roofPitchMax", 95), ("floors", 3), ("referenceLevel", 0.3), ("volume", "a lot") })
            Assert.Throws<CommandException>(() => Set(f, new JsonObject { ["overrides"] = new JsonObject { [key] = value } }));
        Assert.Throws<CommandException>(() => Set(f, new JsonObject { ["switches"] = new JsonObject { ["grossCellars"] = false } }));
        Assert.Throws<CommandException>(() => Set(f, new JsonObject { ["referenceDoor"] = f.Model.OfClass(IfcClass.Wall).First().Id }));
        Assert.Throws<CommandException>(() => Set(f, new JsonObject { ["heightTo"] = "chimney" }));
        Assert.DoesNotContain(Sum(f).Figures, x => x.IsTyped);
    }

    [Fact]
    public void The_schedule_lists_the_figures_and_a_value_typed_in_it_goes_over_the_figure()
    {
        var h = Make();
        var f = h.F;
        var id = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "buildingSummary" })!["id"]!;
        Assert.Equal("Building summary", f.Model.Get(id)!.Name);
        var grid = BuildingSummarySchedule.Table(new Q(f));
        Assert.Equal(["Figure", "Value", "Unit", "How it is measured", "Typed"], grid.Columns);
        var gross = grid.Rows.Single(r => r[0] == "Gross floor area");
        Assert.Equal(["336.00", "m²"], new[] { gross[1], gross[2] });
        // The storeys after the total, the basement marked.
        var at = grid.Rows.ToList().IndexOf(gross);
        Assert.Equal(["  Basement", "96.00", "m²", "below ground"], grid.Rows[at + 1].Take(4));
        Assert.Equal("  Attic", grid.Rows[at + 4][0]);
        Assert.Equal("3", grid.Rows.Single(r => r[0] == "Storeys above ground")[1]);
        Assert.Equal("45.0", grid.Rows.Single(r => r[0] == "Greatest roof pitch")[1]);
        Assert.Equal("—", grid.Rows.Single(r => r[0] == "Coverage ratio")[1]);
        // Typed in its Value cell: the volume, then emptied again.
        var row = grid.Keys!.ToList().IndexOf("volume");
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = $"r:volume#0", ["row"] = "c:Value", ["text"] = "1000" });
        grid = BuildingSummarySchedule.Table(new Q(f));
        Assert.Equal(["1000.00", "typed"], new[] { grid.Rows[row][1], grid.Rows[row][4] });
        f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = $"r:volume#0", ["row"] = "c:Value", ["text"] = "" });
        Assert.Equal("1008.00", BuildingSummarySchedule.Table(new Q(f)).Rows[row][1]);
        Assert.Throws<CommandException>(() => f.Run("architecture.scheduleCell", new JsonObject { ["id"] = id, ["entry"] = $"r:height#0", ["row"] = "c:Value", ["text"] = "-3" }));
        // The query the panel reads: its figures, storeys, switches and the doors of the ground floor.
        var q = (JsonObject)f.Session.Query("architecture.buildingSummary", new JsonObject())!;
        Assert.Equal(BuildingSummary.Figures.Count, q["figures"]!.AsArray().Count);
        Assert.Equal(4, q["storeys"]!.AsArray().Count);
        Assert.Equal(BuildingSummary.Switches.Count, q["switches"]!.AsArray().Count);
        Assert.Equal(h.Door, (string)q["doors"]![0]!["id"]!);
    }

    [Fact]
    public void Area_scheme_formulas_read_the_figures_by_name()
    {
        var h = Make();
        var f = h.F;
        Set(f, new JsonObject { ["site"] = new JsonObject { ["area"] = 500 } });
        var scheme = (string)f.Run("architecture.createAreaScheme", new JsonObject { ["preset"] = "far-pool" })!["id"]!;
        f.Run("architecture.updateAreaScheme", new JsonObject
        {
            ["id"] = scheme,
            ["coefficients"] = new JsonArray(new JsonObject { ["name"] = "maxFar", ["value"] = 1.5 }, new JsonObject { ["name"] = "exemptCap", ["value"] = 0.3 },
                new JsonObject { ["name"] = "maxCoverage", ["value"] = 0.4 }, new JsonObject { ["name"] = "maxHeight", ["value"] = 9 }),
            ["checks"] = new JsonArray(new JsonObject { ["name"] = "Coverage", ["formula"] = "building.coverage <= maxCoverage" }, new JsonObject { ["name"] = "Height", ["formula"] = "{= building.height <= maxHeight}" }),
        });
        var ev = AreaPlans.Evaluate(f.Model, f.Session.Catalog, AreaPlans.Find(f.Model, scheme)!, null, f.Session.Geometry);
        // 0.16 ≤ 0.40 holds; the ridge, over 11 m, does not stay under 9.
        Assert.Equal([true, false], ev.Checks.Select(c => c.Holds));
        // A name the summary has not is refused as any unknown name.
        Assert.Throws<CommandException>(() => f.Run("architecture.updateAreaScheme", new JsonObject
        {
            ["id"] = scheme, ["checks"] = new JsonArray(new JsonObject { ["name"] = "Floors", ["formula"] = "building.floors <= 3" }),
        }));
        // The scheme's site stands for the summary's when it has none of its own: 400 m², 80 / 400.
        f.Run("architecture.updateAreaScheme", new JsonObject { ["id"] = scheme, ["site"] = new JsonObject { ["area"] = 400 } });
        Set(f, new JsonObject { ["site"] = null });
        var s = Sum(f);
        Assert.Equal(400, V(s, "siteArea"), 9);
        Assert.Equal(0.2, V(s, "coverage"), 6);
    }

    [Fact]
    public void Ifc_writes_the_figures_on_the_building_as_lapins_own_set()
    {
        var h = Make();
        var f = h.F;
        Set(f, new JsonObject { ["reference"] = -0.45, ["site"] = new JsonObject { ["area"] = 500 }, ["overrides"] = new JsonObject { ["volume"] = 1000 } });
        var path = Path.Combine(_dir, "summary.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(File.ReadAllBytes(path));
        var building = Assert.Single(file.OfType("IFCBUILDING"));
        var set = file.OfType("IFCPROPERTYSET").Single(p => (string?)p[2] == "Lapin_BuildingSummary"
            && file.OfType("IFCRELDEFINESBYPROPERTIES").Any(r => ((List<object?>)r[4]!).Contains(new StepRef(building.Id)) && ((StepRef)r[5]!).Id == p.Id));
        var props = ((List<object?>)set[4]!).Select(x => file.Get(x)!).ToDictionary(p => (string)p[0]!, p => p[2]);
        Assert.Equal(336, IfcModel.Num(props["GrossFloorArea"]), 3);
        Assert.Equal(80, IfcModel.Num(props["Footprint"]), 3);
        Assert.Equal(255.89, IfcModel.Num(props["UsableFloorArea"]), 3);
        Assert.Equal(1000, IfcModel.Num(props["GrossVolume"]), 6);
        Assert.Equal(7.95, IfcModel.Num(props["ParapetHeight"]), 3);
        Assert.Equal(3, IfcModel.Num(props["StoreysAboveGround"]), 9);
        Assert.Equal(1, IfcModel.Num(props["StoreysBelowGround"]), 9);
        // Angles in the file's unit, radians: 45° = π/4.
        Assert.Equal(Math.PI / 4, IfcModel.Num(props["RoofPitchMax"]), 9);
        Assert.Equal(0.16, IfcModel.Num(props["CoverageRatio"]), 6);
        Assert.Equal("IFCAREAMEASURE", ((StepTyped)props["GrossFloorArea"]!).Type);
        Assert.Equal("ridge", (string?)((StepTyped)props["HeightTo"]!).Value);
        Assert.Equal("GrossVolume", (string?)((StepTyped)props["Typed"]!).Value);
        Assert.DoesNotContain(file.OfType("IFCPROPERTYSET"), p => ((string?)p[2])!.StartsWith("Pset_Lapin", StringComparison.Ordinal) || (string?)p[2] == "Pset_BuildingSummary");
    }

    [Fact]
    public void A_project_without_storeys_that_hold_anything_has_no_figures_to_write()
    {
        var f = new Fixture(new ArchitectureModule());
        var s = Sum(f);
        Assert.Empty(s.Storeys);
        Assert.Equal(0, V(s, "grossArea"), 9);
        Assert.Null(s.Value("height"));
        Assert.Null(s.Value("coverage"));
        var path = Path.Combine(_dir, "empty.ifc");
        IfcExport.Write(f.Session, path);
        var file = StepFile.Read(File.ReadAllBytes(path));
        Assert.DoesNotContain(file.OfType("IFCPROPERTYSET"), p => (string?)p[2] == "Lapin_BuildingSummary");
    }
}
