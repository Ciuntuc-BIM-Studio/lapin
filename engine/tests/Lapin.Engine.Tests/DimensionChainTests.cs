using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 415 (Rychlas): automatic dimensions on one line per building side, the side's whole length, no string that
/// repeats another (stage D1), and room strings chained across the walls between rooms, carried through the exterior walls,
/// without duplicates (stage D2). Every option off gives today's strings (the other dimension tests).
/// </summary>
public class DimensionChainTests
{
    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    static JsonArray Order(params string[] on) => new(DimensionRules.ExteriorKinds.OrderBy(k => Array.IndexOf(on, k) is var i && i < 0 ? 99 : i)
        .Select(k => (JsonNode)new JsonObject { ["kind"] = k, ["on"] = on.Contains(k) }).ToArray());

    static void Values(IEnumerable<double> want, IEnumerable<double> got) =>
        Assert.Equal(want.Select(v => Math.Round(v, 4)), got.Select(v => Math.Round(v, 4)));

    /// <summary>Every generated string of the plan: its kind, its values, its points as drawn, where its line lies.</summary>
    static List<(Entity Dim, string? Kind, List<double> Values, List<Vec2> Pts, Vec2 At)> All(Fixture f, string key)
    {
        var drawing = Views.Generate(f.Session.Reader, Views.Find(f.Model, Plan(f))!).Drawing!;
        return f.Model.OfClass(IfcClass.Annotation).Where(d => d.PredefinedType == "DIMENSION" && d.Str(key) != null).Select(d =>
        {
            var pts = Dimensions.Points(f.Model, "plan", d, drawing).Pts;
            return (d, d.Str(key == RoomDimensions.RoomKey ? RoomDimensions.StringKey : key), Dimensions.Values(d, pts), pts, Args.PointOf(d.Attrs["at"]));
        }).ToList();
    }

    // ---------------------------------------------------------------- D1: building sides

    /// <summary>The L of the exterior tests: 10 × 8 less its north-east 4 × 4 quarter, 30 cm walls on their axes. Its north and east sides are stepped.</summary>
    static Fixture L()
    {
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        f.Wall(0, 0, 10, 0, type); f.Wall(10, 0, 10, 4, type); f.Wall(10, 4, 6, 4, type);
        f.Wall(6, 4, 6, 8, type); f.Wall(6, 8, 0, 8, type); f.Wall(0, 8, 0, 0, type);
        return f;
    }

    static JsonObject Exterior(Fixture f, JsonObject settings) => f.Run("drafting.exteriorDimensions", new JsonObject { ["viewId"] = Plan(f), ["settings"] = settings })!.AsObject();

    /// <summary>The strings measuring along x above the building (the north side), nearest first.</summary>
    static List<(string? Kind, List<double> Values, double Y)> North(Fixture f) =>
        All(f, ExteriorDimensions.Key).Where(s => s.Pts.Max(p => p.X) - s.Pts.Min(p => p.X) > 1 && s.At.Y > 4.2)
            .OrderBy(s => s.At.Y).Select(s => (s.Kind, s.Values, s.At.Y)).ToList();

    [Fact]
    public void A_stepped_side_on_one_line_has_its_steps_and_the_whole_side()
    {
        var f = L();
        var r = Exterior(f, new JsonObject { ["strings"] = Order("overall", "building"), ["alignSides"] = true });
        var north = North(f);
        // The steps (the north facade's 6.30 and the notch's 4.00) on one line past the outermost facade, the whole side beyond.
        Assert.Equal(["overall", "building"], north.Select(s => s.Kind));
        Values([4.0, 6.3], north[0].Values.Order());
        Values([10.3], north[1].Values);
        Assert.Equal(8.15 + 1.0, north[0].Y, 6);
        Assert.Equal(0.7, north[1].Y - north[0].Y, 6);
        // The stepped east side alike; a straight side (south, west) is said by its building string alone (one step).
        var all = All(f, ExteriorDimensions.Key);
        var east = all.Where(s => s.At.X > 10.15).OrderBy(s => s.At.X).ToList();
        Values([4.0, 4.3], east[0].Values.Order());
        Values([8.3], east[1].Values);
        Assert.Equal(10.15 + 1.0, east[0].At.X, 6);
        Assert.Single(all, s => s.At.Y < -0.15);
        Assert.Equal("building", all.Single(s => s.At.Y < -0.15).Kind);
        Assert.Equal(6, (int)r["strings"]!);
        // Every point holds on something, and the strings measure square to the side.
        Assert.All(all, s => Assert.All(s.Dim.Attrs["refs"]!.AsArray(), x => Assert.NotNull(x)));
    }

    [Fact]
    public void Without_one_line_the_steps_stay_at_their_facades_and_the_building_goes_outermost()
    {
        var f = L();
        Exterior(f, new JsonObject { ["strings"] = Order("overall", "building") });
        var north = North(f);
        Assert.Equal(["overall", "overall", "building"], north.Select(s => s.Kind));
        Values([4.0], north[0].Values);
        Assert.Equal(4.15 + 1.0, north[0].Y, 6);
        Values([6.3], north[1].Values);
        Assert.Equal(8.15 + 1.0, north[1].Y, 6);
        Values([10.3], north[2].Values);
        Assert.Equal(8.15 + 1.7, north[2].Y, 6);
    }

    [Fact]
    public void The_options_off_give_todays_strings_facade_by_facade()
    {
        var f = L();
        Exterior(f, new JsonObject { ["strings"] = Order("overall") });
        Assert.Equal(6, All(f, ExteriorDimensions.Key).Count);
        Assert.DoesNotContain(All(f, ExteriorDimensions.Key), s => s.Kind == "building" || s.Dim.Attrs["dir"] != null);
    }

    [Fact]
    public void A_string_that_repeats_the_one_inside_it_is_left_out()
    {
        // Grid axes through the windows' centres: the axes string says what the openings string says.
        var f = New();
        var type = f.Type("Brick 30", ("Brick", 0.3, true));
        string[] walls = [f.Wall(0, 0, 10, 0, type), f.Wall(10, 0, 10, 8, type), f.Wall(10, 8, 0, 8, type), f.Wall(0, 8, 0, 0, type)];
        foreach (var x in new[] { 2.5, 7.5 })
        {
            f.Run("architecture.addWindow", new JsonObject { ["wallId"] = walls[0], ["along"] = x });
            f.Run("drafting.addAxis", new JsonObject { ["x1"] = x, ["y1"] = -3, ["x2"] = x, ["y2"] = 11, ["tag"] = x.ToString() });
        }
        List<string?> South() => All(f, ExteriorDimensions.Key).Where(s => s.At.Y < -0.15 && s.Pts.Max(p => p.X) - s.Pts.Min(p => p.X) > 1).OrderBy(s => -s.At.Y).Select(s => s.Kind).ToList();
        Exterior(f, new JsonObject { ["strings"] = Order("openings", "axes", "overall") });
        Assert.Equal(["openings", "axes", "overall"], South());
        Exterior(f, new JsonObject { ["strings"] = Order("openings", "axes", "overall", "building") });
        Assert.Equal(["openings", "building"], South());
    }

    // ---------------------------------------------------------------- D2: room chains

    /// <summary>
    /// Rooms in a row, 4 m apart along x, 4 m deep: 30 cm exterior walls on their axes, 20 cm partitions between them
    /// (the rooms' insides 3.75, 3.80, … 3.75 wide, 3.70 deep). A door in the first room's north wall when asked.
    /// </summary>
    static (Fixture F, string[] Rooms) Row(int count, bool door = false, bool old = false)
    {
        var f = New();
        var ext = f.Type("Brick 30", ("Brick", 0.3, true));
        var part = f.Type("Brick 20", ("Brick", 0.2, true));
        var w = 4.0 * count;
        string[] walls = [f.Wall(0, 0, w, 0, ext), f.Wall(w, 0, w, 4, ext), f.Wall(w, 4, 0, 4, ext), f.Wall(0, 4, 0, 0, ext)];
        for (var i = 1; i < count; i++) f.Wall(4 * i, 0, 4 * i, 4, part);
        if (door) f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[2], ["along"] = w - 2 });
        var rooms = Enumerable.Range(0, count).Select(i => (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 4 * i + 2, ["y"] = 2 })!["id"]!).ToArray();
        if (old)
        {
            // As a project made before forum topic 415 is opened: no mark of the rules' new defaults.
            var saved = f.Model.Entities.Select(e =>
            {
                if (e.Class != IfcClass.Project) return e;
                var a = e.CloneAttrs();
                a.Remove(ProjectRevs.DimRulesKey);
                return e.With(attrs: a);
            }).ToList();
            f.Session.Load(saved, f.Model.Relations.ToList(), null);
        }
        return (f, rooms);
    }

    static JsonObject Rooms(Fixture f, JsonObject? settings = null)
    {
        var a = new JsonObject { ["viewId"] = Plan(f) };
        if (settings != null) a["settings"] = settings;
        return f.Run("drafting.dimensionRooms", a)!.AsObject();
    }

    [Fact]
    public void Rooms_in_a_row_are_one_chain_with_the_walls_between_them()
    {
        var (f, rooms) = Row(3);
        Rooms(f, new JsonObject { ["roomChains"] = true, ["roomDedupe"] = false });
        var all = All(f, RoomDimensions.RoomKey);
        // The south and north chains cross all three rooms; each room keeps its own west and east strings.
        var chains = all.Where(s => s.Dim.Attrs[RoomDimensions.ChainKey] is JsonArray).ToList();
        Assert.Equal(2, chains.Count);
        Assert.All(chains, c => Values([3.75, 0.2, 3.8, 0.2, 3.75], c.Values));
        Assert.All(chains, c => Assert.Equal(rooms.Order(), c.Dim.Attrs[RoomDimensions.ChainKey]!.AsArray().Select(x => (string)x!).Order()));
        Assert.Equal(8, all.Count);
        // Asked again for one room: the chains it is in are made again whole, nothing doubled.
        f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = Plan(f), ["ids"] = new JsonArray(rooms[1]), ["settings"] = new JsonObject { ["roomChains"] = true, ["roomDedupe"] = false } });
        Assert.Equal(8, All(f, RoomDimensions.RoomKey).Count);
        Assert.Equal(2, All(f, RoomDimensions.RoomKey).Count(s => s.Dim.Attrs[RoomDimensions.ChainKey] is JsonArray));
    }

    [Fact]
    public void The_chain_ends_go_through_the_exterior_walls_as_the_rules_measure()
    {
        var (f, _) = Row(3);
        Rooms(f, new JsonObject { ["roomChains"] = true, ["roomChainEnds"] = true, ["roomDedupe"] = false });
        var south = All(f, RoomDimensions.RoomKey).Single(s => s.Dim.Attrs[RoomDimensions.ChainKey] is JsonArray && s.At.Y < 2);
        Values([0.3, 3.75, 0.2, 3.8, 0.2, 3.75, 0.3], south.Values);
        Assert.All(south.Dim.Attrs["refs"]!.AsArray(), x => Assert.NotNull(x));
        // A room's own string across the plan: through the south and north walls too, but not through a partition.
        var west = All(f, RoomDimensions.RoomKey).Where(s => s.Pts.All(p => Math.Abs(p.X - 0.15) < 1e-6)).ToList();
        Assert.Single(west);
        Values([0.3, 3.7, 0.3], west[0].Values);
        var partition = All(f, RoomDimensions.RoomKey).Where(s => s.Pts.All(p => Math.Abs(p.X - 3.9) < 1e-6)).ToList();
        Values([0.3, 3.7, 0.3], partition.Single().Values);
        // Measured to the axes (the exterior rules'): half the wall.
        f.Run("drafting.setDimensionRules", new JsonObject { ["exterior"] = new JsonObject { ["measureTo"] = "axes" } });
        Rooms(f, new JsonObject { ["roomChains"] = true, ["roomChainEnds"] = true, ["roomDedupe"] = false });
        south = All(f, RoomDimensions.RoomKey).Single(s => s.Dim.Attrs[RoomDimensions.ChainKey] is JsonArray && s.At.Y < 2);
        Values([0.15, 3.75, 0.2, 3.8, 0.2, 3.75, 0.15], south.Values);
    }

    [Fact]
    public void Two_rooms_sharing_a_wall_measure_it_once()
    {
        var (f, _) = Row(2);
        // A new project leaves out duplicates by default: each room's south and west sides (the east of the first, at the
        // shared wall, says what the second's west says; the north what the south says).
        Assert.True((bool)f.Session.Query("drafting.dimensionRules", new JsonObject())!["rooms"]!["roomDedupe"]!);
        var r = Rooms(f);
        Assert.Equal(4, (int)r["strings"]!);
        var all = All(f, RoomDimensions.RoomKey);
        Assert.Single(all, s => s.Pts.All(p => Math.Abs(p.X - 3.9) < 1e-6 || Math.Abs(p.X - 4.1) < 1e-6));
        Assert.Equal(2, all.Count(s => s.Pts.All(p => Math.Abs(p.Y - 0.15) < 1e-6)));
        Assert.DoesNotContain(all, s => s.Pts.All(p => Math.Abs(p.Y - 3.85) < 1e-6));
    }

    [Fact]
    public void A_rectangular_rooms_lengths_are_said_once_the_side_with_more_points_staying()
    {
        // The door in the north wall: the north side has the jambs, so it stays though the south is below.
        var (f, _) = Row(1, door: true);
        Rooms(f);
        var all = All(f, RoomDimensions.RoomKey);
        Assert.Equal(2, all.Count);
        Assert.Contains(all, s => s.Pts.Count == 4 && s.Pts.All(p => Math.Abs(p.Y - 3.85) < 1e-6));
        Assert.Contains(all, s => s.Pts.All(p => Math.Abs(p.X - 0.15) < 1e-6));
    }

    [Fact]
    public void A_project_made_before_keeps_every_string_until_asked()
    {
        var (f, _) = Row(2, old: true);
        Assert.False((bool)f.Session.Query("drafting.dimensionRules", new JsonObject())!["rooms"]!["roomDedupe"]!);
        Assert.Equal(8, (int)Rooms(f)["strings"]!);
        Assert.Equal(4, (int)Rooms(f, new JsonObject { ["roomDedupe"] = true })["strings"]!);
    }

    [Fact]
    public void Chained_and_deduplicated_rooms_in_a_row_are_one_chain_and_one_string_across_each()
    {
        var (f, _) = Row(3);
        Rooms(f, new JsonObject { ["roomChains"] = true });
        var all = All(f, RoomDimensions.RoomKey);
        // The south chain (the north one says the same), and each room's west side.
        Assert.Equal(4, all.Count);
        Assert.Single(all, s => s.Dim.Attrs[RoomDimensions.ChainKey] is JsonArray && s.At.Y < 2);
        Assert.Equal([0.15, 4.1, 8.1], all.Where(s => s.Dim.Attrs[RoomDimensions.ChainKey] is not JsonArray).Select(s => Math.Round(s.Pts[0].X, 4)).Order());
    }

    [Fact]
    public void The_new_rules_are_kept_on_the_project_and_checked()
    {
        var f = New();
        f.Run("drafting.setDimensionRules", new JsonObject
        {
            ["exterior"] = new JsonObject { ["alignSides"] = true },
            ["rooms"] = new JsonObject { ["roomChains"] = true, ["roomChainEnds"] = true, ["roomDedupe"] = false },
        });
        var rules = f.Session.Query("drafting.dimensionRules", new JsonObject())!;
        Assert.True((bool)rules["exterior"]!["alignSides"]!);
        Assert.True((bool)rules["rooms"]!["roomChains"]!);
        Assert.True((bool)rules["rooms"]!["roomChainEnds"]!);
        Assert.False((bool)rules["rooms"]!["roomDedupe"]!);
        // The building string is known, off by default and after the others.
        Assert.Equal("building", (string)rules["defaults"]!["exterior"]!["strings"]!.AsArray()[^1]!["kind"]!);
        Assert.False((bool)rules["defaults"]!["exterior"]!["strings"]!.AsArray()[^1]!["on"]!);
        Assert.False((bool)rules["defaults"]!["exterior"]!["alignSides"]!);
        Assert.Throws<CommandException>(() => f.Run("drafting.setDimensionRules", new JsonObject { ["exterior"] = new JsonObject { ["alignSides"] = "yes" } }));
    }
}
