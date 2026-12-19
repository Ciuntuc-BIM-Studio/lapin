using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Architecture.Stairs;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The space layout, stage 5 (docs/plan-space-layout.md §1.4–1.6, §1.10–1.11; decisions 3584–3586, 3591, 3592): rooms' doors and
/// windows by rules through the room configurator, the stair element, outdoor spaces' own configurator with their floors and edges,
/// terraces built from the storey comparison, the roof; GlobalIds kept, hand edits kept, one undo step.
/// </summary>
public class SpaceLayoutRulesTests
{
    /// <summary>Kitchen open to the living room west of B, a WC, the hall and the stair east; upstairs a bedroom, a bath and a terrace over the living room.</summary>
    const string House = """
        x: A=0, B=+4.20, C=+3.60
        y: 1=0, 2=+3.60, 3=+4.20

        living  = room Living 28 "Living room"
        kitchen = room Kitchen 12
        hall    = room Circulation 6 "Hall"
        stair   = stair
        wc      = room WC 3
        bed1    = room Bedroom 14 "Bedroom 1"
        bath    = room Bath 5
        deck    = outdoor terrace

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        P edge kitchen|living: open
        E: x@B [ y@2 [bed1, deck], y@2.40,4.80 [bath, hall, stair] ]
        """;

    /// <summary>A bedroom along the south, an inner bathroom between the hall (west) and the living room (east), the kitchen along the north.</summary>
    const string Inner = """
        x: A=0, B=+3, C=+2.40, D=+3
        y: 1=0, 2=+3.60, 3=+2.40, 4=+3.60

        bed1   = room Bedroom 14 "Bedroom"
        hall   = room Circulation 6 "Hall"
        inner  = room Bath 5 "Inner bath"
        living = room Living 16
        kitchen = room Kitchen 14

        P: y@2,3 [bed1, x@B,C [hall, inner, living], kitchen]
        """;

    static JsonObject Build(Fixture f, string text, JsonObject? rules = null) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = rules ?? new JsonObject() })!.AsObject();

    static Dictionary<string, string> Made(Fixture f) =>
        f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).ToDictionary(e => (string)e.Attrs[LayoutBuild.Key]!["key"]!, e => e.Id);

    static Entity Room(Fixture f, string name) => f.Model.OfClass(IfcClass.Space).Single(r => r.Name == name);

    /// <summary>A room's configurator entries, and each one's door or window.</summary>
    static List<(JsonObject Item, Entity? Fill)> Items(Fixture f, Entity room) =>
        [.. ((f.Model.Get(room.Id)!.Attrs[RoomOpenings.Key] as JsonObject)?["items"] as JsonArray ?? []).OfType<JsonObject>()
            .Select(i => (i, (string?)i["fill"] is { } id ? f.Model.Get(id) : null))];

    static Entity WallOf(Fixture f, Entity fill) => Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, fill.Id)!.Id)!;
    static Vec2 PointOf(Fixture f, Entity fill)
    {
        var wall = WallOf(f, fill);
        var (a, b) = (Walls.Start(wall), Walls.End(wall));
        return a + (b - a).Normalized() * Openings.Place(f.Model, Openings.OpeningOf(f.Model, fill.Id)!).Along;
    }
    static JoinerySpec SpecOf(Fixture f, Entity fill) => JoinerySpec.From(f.Model.RelatingOf(fill.Id, IfcClass.RelDefinesByType)!.Attrs["spec"])!;

    // ─── Doors and windows by rules ──────────────────────────────────────

    [Fact]
    public void A_bedroom_gets_a_door_toward_the_hall_and_windows_of_an_eighth_of_its_floor_an_inner_bath_no_window()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, Inner, new JsonObject { ["entrance"] = "W" });
        var bed = Room(f, "Bedroom");
        var items = Items(f, bed);
        // One door, toward the hall: in the wall on y = 3.60 between x = 0 and 3 (the hall's side), at its middle.
        var door = Assert.Single(items, i => (string?)i.Item["kind"] == "door");
        Assert.Equal("door", (string?)door.Item["key"]);
        var at = PointOf(f, door.Fill!);
        Assert.Equal(1.5, at.X, 6);
        Assert.Equal(3.6, at.Y, 6);
        // Windows on its shell sides, their area at least 1/8 of its net floor (indicative), said in the result.
        var windows = items.Where(i => (string?)i.Item["kind"] == "window").ToList();
        Assert.NotEmpty(windows);
        var net = Rooms.Live(f.Model.Get(bed.Id)!, f.Model, f.Session.Catalog)!.NetArea;
        var glazed = windows.Sum(w => SpecOf(f, w.Fill!).Width * SpecOf(f, w.Fill!).Height);
        Assert.True(glazed >= net / 8, $"{glazed} m² for {net} m²");
        var g = r["glazing"]!.AsArray().Single(x => (string?)x!["space"] == "bed1")!;
        Assert.True((bool)g["ok"]!);
        Assert.Equal(net / 8, (double)g["needed"]!, 3);
        Assert.All(windows, w => Assert.True(Math.Abs(PointOf(f, w.Fill!).Y) < 1e-6 || Math.Abs(PointOf(f, w.Fill!).X) < 1e-6 || Math.Abs(PointOf(f, w.Fill!).X - 8.4) < 1e-6));
        // The inner bath: a door toward the hall, no window.
        var inner = Items(f, Room(f, "Inner bath"));
        Assert.Equal(["door"], inner.Select(i => (string)i.Item["kind"]!));
        Assert.Equal(LayoutBuild.NarrowDoorTypeName, f.Model.RelatingOf(inner[0].Fill!.Id, IfcClass.RelDefinesByType)!.Name);
        // The entrance: on the hall's west side (rules.entrance), an entrance door.
        var entrance = Items(f, Room(f, "Hall")).Single(i => (string?)i.Item["key"] == "entrance");
        Assert.Equal(0, PointOf(f, entrance.Fill!).X, 6);
        Assert.Equal(LayoutBuild.EntranceTypeName, f.Model.RelatingOf(entrance.Fill!.Id, IfcClass.RelDefinesByType)!.Name);
        // The living room has no hall beside it: its door goes to the kitchen; the kitchen's to the hall.
        var living = Items(f, Room(f, "Living"));
        Assert.Single(living, i => (string?)i.Item["kind"] == "door");
        Assert.Equal(6.0, PointOf(f, living.Single(i => (string?)i.Item["kind"] == "door").Fill!).Y, 6);
        Assert.Contains(Items(f, Room(f, "Kitchen")), i => (string?)i.Item["kind"] == "door" && Math.Abs(PointOf(f, i.Fill!).X - 1.5) < 1e-6);
        // Each door and window is the room configurator's: it shows them.
        var read = f.Session.Query("architecture.roomOpenings", new JsonObject { ["id"] = bed.Id })!;
        Assert.True((bool)read["on"]!);
        Assert.Equal(items.Count, read["items"]!.AsArray().Count);
    }

    [Fact]
    public void An_open_kitchen_and_living_room_take_one_door_to_the_hall()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House);
        Assert.DoesNotContain(Items(f, Room(f, "Kitchen")), i => (string?)i.Item["kind"] == "door");
        var door = Items(f, Room(f, "Living room")).Single(i => (string?)i.Item["kind"] == "door");
        Assert.Equal(4.2, PointOf(f, door.Fill!).X, 6);
        Assert.Equal(4.2, PointOf(f, door.Fill!).Y, 6);
        // The WC on the shell: a small window high up.
        var wc = Items(f, Room(f, "WC"));
        var w = wc.Single(i => (string?)i.Item["kind"] == "window");
        Assert.Equal(LayoutBuild.SmallWindowTypeName, f.Model.RelatingOf(w.Fill!.Id, IfcClass.RelDefinesByType)!.Name);
        // The hall of the ground floor only has the entrance: on its east (its only shell side).
        var ground = Spatial.Storeys(f.Model).First().Id;
        var hall = f.Model.OfClass(IfcClass.Space).Single(r => r.Name == "Hall" && Spatial.StoreyOf(f.Model, r.Id)!.Id == ground);
        Assert.Equal(["entrance"], Items(f, hall).Select(i => (string)i.Item["key"]!));
        Assert.Equal(7.8, PointOf(f, Items(f, hall)[0].Fill!).X, 6);
        // Upstairs, the hall has none.
        Assert.Empty(Items(f, f.Model.OfClass(IfcClass.Space).Single(r => r.Name == "Hall" && Spatial.StoreyOf(f.Model, r.Id)!.Id != ground)));
    }

    [Fact]
    public void Rules_by_function_and_by_room_replace_the_defaults()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, Inner, new JsonObject
        {
            ["openings"] = new JsonObject
            {
                // Every bedroom: one door 800, 0.60 m from the start of the side toward the hall (its west end).
                ["bedroom"] = new JsonArray(new JsonObject { ["kind"] = "door", ["toward"] = "hall", ["from"] = "start", ["offset"] = 0.6, ["type"] = "Door 800×2100" }),
                // The living room: two windows on its east façade, and a glazed share asked on the north one.
                ["living"] = new JsonArray(
                    new JsonObject { ["kind"] = "window", ["facade"] = "E", ["count"] = 2 },
                    new JsonObject { ["kind"] = "door", ["toward"] = new JsonArray("hall", "kitchen") }),
                ["P/inner"] = new JsonArray(),
            },
        });
        var bed = Items(f, Room(f, "Bedroom"));
        var door = Assert.Single(bed);
        Assert.Equal("Door 800×2100", f.Model.RelatingOf(door.Fill!.Id, IfcClass.RelDefinesByType)!.Name);
        Assert.Equal(0.6, PointOf(f, door.Fill!).X, 6);
        var living = Items(f, Room(f, "Living"));
        Assert.Equal(["window1.1", "window1.2", "door2"], living.Select(i => (string)i.Item["key"]!));
        Assert.All(living.Take(2), w => Assert.Equal(8.4, PointOf(f, w.Fill!).X, 6));
        Assert.Equal([4.2, 5.4], living.Take(2).Select(w => Math.Round(PointOf(f, w.Fill!).Y, 6)).Order());
        Assert.Empty(Items(f, Room(f, "Inner bath")));
        // No defaults at all.
        var g = new Fixture(new ArchitectureModule());
        Build(g, Inner, new JsonObject { ["openingDefaults"] = false });
        Assert.Empty(g.Model.OfClass(IfcClass.Door));
        Assert.Empty(g.Model.OfClass(IfcClass.Window));
    }

    [Fact]
    public void Doors_and_windows_keep_their_GlobalIds_when_built_again_outside_a_notebook()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House);
        var fills = f.Model.OfClass(IfcClass.Door).Concat(f.Model.OfClass(IfcClass.Window)).ToList();
        Assert.True(fills.Count > 8);
        var first = Made(f);
        var openings = fills.ToDictionary(x => x.Id, x => Openings.OpeningOf(f.Model, x.Id)!.Id);
        var names = fills.ToDictionary(x => x.Id, x => x.Name);
        var r = Build(f, House);
        Assert.Equal(first, Made(f));
        Assert.Equal(fills.Count, (int)r["keptOpenings"]!);
        foreach (var (fill, opening) in openings)
        {
            Assert.Equal(opening, Openings.OpeningOf(f.Model, fill)!.Id);
            Assert.Equal(names[fill], f.Model.Get(fill)!.Name);
        }
        // A cut moved: the WC grows, its door and the hall's stay theirs.
        Build(f, House.Replace("y@2.40,4.80 [wc, hall, stair]", "y@2.70,4.80 [wc, hall, stair]"));
        var moved = Made(f);
        Assert.Equal(first.Keys.Order(), moved.Keys.Order());
        Assert.Equal(first, moved);
    }

    [Fact]
    public void A_door_moved_and_turned_by_hand_keeps_its_place_and_its_swing_when_built_again()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, Inner);
        var door = Items(f, Room(f, "Bedroom")).Single(i => (string?)i.Item["key"] == "door").Fill!;
        var place = Openings.Place(f.Model, Openings.OpeningOf(f.Model, door.Id)!);
        f.Run("architecture.moveOpening", new JsonObject { ["ids"] = new JsonArray(door.Id), ["along"] = place.Along + 0.8 });
        f.Run("architecture.flipJoinery", new JsonObject { ["ids"] = new JsonArray(door.Id), ["axis"] = "x" });
        var at = PointOf(f, f.Model.Get(door.Id)!);
        var hand = f.Model.Get(door.Id)!.Bool("flipHand");
        Build(f, Inner);
        var again = f.Model.Get(door.Id)!;
        Assert.Equal(at.X, PointOf(f, again).X, 6);
        Assert.Equal(at.Y, PointOf(f, again).Y, 6);
        Assert.Equal(hand, again.Bool("flipHand"));
        // The configurator reads where it stands.
        var read = f.Session.Query("architecture.roomOpenings", new JsonObject { ["id"] = Room(f, "Bedroom").Id })!;
        Assert.Equal(door.Id, (string?)read["items"]!.AsArray().Single(i => (string?)i!["key"] == "door")!["fill"]);
    }

    [Fact]
    public void A_door_placed_by_hand_in_a_built_wall_stays_while_its_wall_does()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House, new JsonObject { ["openingDefaults"] = false });
        // A door between the kitchen and the WC, in the structural wall on axis B (x = 4.20), with the ordinary tool.
        var wall = f.Model.Get(Made(f)["P|structural|hall/kitchen+hall/living+kitchen/wc+living/stair"])!;
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall.Id, ["x"] = 4.2, ["y"] = 1.2 })!["id"]!;
        var opening = Openings.OpeningOf(f.Model, door)!.Id;
        var r = Build(f, House, new JsonObject { ["openingDefaults"] = false });
        Assert.NotNull(f.Model.Get(door));
        Assert.Equal(wall.Id, WallOf(f, f.Model.Get(door)!).Id);
        Assert.Equal(opening, Openings.OpeningOf(f.Model, door)!.Id);
        Assert.Equal(1.2, PointOf(f, f.Model.Get(door)!).Y, 6);
        Assert.DoesNotContain(r["warnings"]!.AsArray(), w => ((string)w!).Contains("placed by hand"));
        // The WC gone and the kitchen across the whole width: that wall is made anew under another key, the door goes and it is said.
        var changed = House.Replace("y@2.40,4.80 [wc, hall, stair]", "y@2.40,4.80 [kitchen, hall, stair]");
        var r2 = Build(f, changed, new JsonObject { ["openingDefaults"] = false });
        Assert.Null(f.Model.Get(door));
        Assert.Contains(r2["warnings"]!.AsArray(), w => ((string)w!).Contains("placed by hand"));
    }

    [Fact]
    public void An_entry_the_user_added_in_the_configurator_stays_when_built_again()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, Inner);
        var bed = Room(f, "Bedroom");
        var items = ((JsonArray)f.Model.Get(bed.Id)!.Attrs[RoomOpenings.Key]!["items"]!).DeepClone().AsArray();
        items.Add((JsonNode)new JsonObject { ["key"] = "mine", ["kind"] = "window", ["at"] = new JsonArray(0.0, 1.2) });
        f.Run("architecture.setRoomOpenings", new JsonObject { ["id"] = bed.Id, ["items"] = items });
        var mine = Items(f, bed).Single(i => (string?)i.Item["key"] == "mine").Fill!.Id;
        Build(f, Inner);
        var again = Items(f, Room(f, "Bedroom")).Single(i => (string?)i.Item["key"] == "mine");
        Assert.Equal(mine, again.Fill!.Id);
        Assert.Equal(1.2, PointOf(f, again.Fill).Y, 6);
    }

    // ─── The stair ───────────────────────────────────────────────────────

    [Fact]
    public void The_stair_block_becomes_a_dog_leg_stair_from_storey_to_storey_inside_its_walls()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, House);
        var stair = Assert.Single(f.Model.OfClass(IfcClass.Stair));
        var (p, e) = (Spatial.Storeys(f.Model).First(), Spatial.Storeys(f.Model).Skip(1).First());
        Assert.Equal(p.Id, Spatial.StoreyOf(f.Model, stair.Id)!.Id);
        Assert.Equal(e.Id, stair.Str("topStoreyId"));
        Assert.True(stair.Bool("noOpening"));
        Assert.Equal("Dog-leg stair", f.Model.RelatingOf(stair.Id, IfcClass.RelDefinesByType)!.Name);
        Assert.True((bool)r["stairs"]![0]!["fits"]!);
        // Its footprint inside the block's walls: x 4.20 + 0.125 to 7.80 − 0.15, y 4.80 + 0.05 to 7.80 − 0.15.
        var (res, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        var pts = res.Footprint().SelectMany(x => x).Select(q => place.At + place.Dir * q.X + place.Dir.Perp * q.Y).ToList();
        Assert.InRange(pts.Min(q => q.X), 4.325 - 1e-6, 7.65);
        Assert.InRange(pts.Max(q => q.X), 4.325, 7.65 + 1e-6);
        Assert.InRange(pts.Min(q => q.Y), 4.85 - 1e-6, 7.65);
        Assert.InRange(pts.Max(q => q.Y), 4.85, 7.65 + 1e-6);
        Assert.Equal(3.0, res.Height, 6);
        // Built again: the same stair.
        var id = stair.Id;
        Build(f, House);
        Assert.Equal(id, f.Model.OfClass(IfcClass.Stair).Single().Id);
        // stair: false, none.
        Build(f, House, new JsonObject { ["stair"] = false });
        Assert.Empty(f.Model.OfClass(IfcClass.Stair));
    }

    [Fact]
    public void A_long_narrow_block_takes_a_straight_stair_in_the_same_place_on_every_storey()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, """
            x: A=0, B=+5, C=+1.40
            y: 1=0, 2=+6
            stair = stair
            P: x@B [y@3 [kitchen, living], stair]
            E: x@B [y@3 [bed1, bed2], stair]
            M: x@B [y@3 [bed3, bed4], stair]
            """);
        var stairs = f.Model.OfClass(IfcClass.Stair).ToList();
        Assert.Equal(2, stairs.Count);
        Assert.All(stairs, s => Assert.Equal("Concrete stair 100", f.Model.RelatingOf(s.Id, IfcClass.RelDefinesByType)!.Name));
        Assert.Equal(stairs[0].Attrs["at"]!.ToJsonString(), stairs[1].Attrs["at"]!.ToJsonString());
        Assert.Equal(stairs[0].Num("rotation"), stairs[1].Num("rotation"));
        Assert.Equal(90, stairs[0].Num("rotation"), 6);
        Assert.All(r["stairs"]!.AsArray(), s => Assert.True((bool)s!["fits"]!));
    }

    /// <summary>A built stair's foot (the middle of its first riser, the way one climbs) and top (where it arrives, the way one walks off), in plan.</summary>
    static ((Vec2 At, Vec2 Dir) Foot, (Vec2 At, Vec2 Dir) Top) Ends(Fixture f, Entity stair)
    {
        var (res, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        Vec2 D(Vec2 d) => place.Dir * d.X + place.Dir.Perp * d.Y;
        return ((place.World(res.Foot.At), D(res.Foot.Dir)), (place.World(res.Top.At), D(res.Top.Dir)));
    }

    [Fact]
    public void A_straight_stair_starts_on_the_side_its_block_is_entered_from_and_arrives_where_it_is_left_upstairs()
    {
        // The stair block along the north, x 2..8: entered from the hall east of it on P, left onto the landing west of it on E.
        var f = new Fixture(new ArchitectureModule());
        var text = """
            x: A=0, B=+2, C=+6, D=+2
            y: 1=0, 2=+3, 3=+1.60
            hall    = room Circulation 4 "Hall"
            landing = room Circulation 4 "Landing"
            stair   = stair
            P: y@2 [living, x@B,C [office, stair, hall]]
            P edge hall|stair: open
            E: y@2 [bed1, x@B,C [landing, stair, bath]]
            E edge landing|stair: open
            """;
        var r = Build(f, text);
        var stair = f.Model.OfClass(IfcClass.Stair).Single();
        Assert.Equal("Concrete stair 100", f.Model.RelatingOf(stair.Id, IfcClass.RelDefinesByType)!.Name);
        var (foot, top) = Ends(f, stair);
        // The first step facing the hall (x = 8), the floor between them clear, climbing west; the arrival on the landing's side
        // (x = 2), walking on west onto it (the stair, 4.76 m long, shorter than its block: flush with the end it arrives at).
        Assert.Equal(-1, foot.Dir.X, 6);
        Assert.InRange(foot.At.X, 6.0, 8.0 + 1e-6);
        var (res, place, _) = StairBuilder.Resolve(f.Model, stair)!.Value;
        Assert.All(res.Footprint().SelectMany(x => x).Select(q => place.World(q)), q => Assert.True(q.X <= foot.At.X + 1e-6));
        Assert.InRange(top.At.X, 2.0 - 1e-6, 2.3);
        Assert.Equal(-1, top.Dir.X, 6);
        Assert.Equal(180, stair.Num("rotation"), 6);
        Assert.True((bool)r["stairs"]![0]!["fits"]!);
        Assert.DoesNotContain(r["warnings"]!.AsArray(), w => ((string)w!).Contains("first step") || ((string)w!).Contains("arrive"));
        // Built again: the same stair, in the same place.
        var (id, at) = (stair.Id, stair.Attrs["at"]!.ToJsonString());
        Build(f, text);
        var again = f.Model.OfClass(IfcClass.Stair).Single();
        Assert.Equal(id, again.Id);
        Assert.Equal(at, again.Attrs["at"]!.ToJsonString());
    }

    [Fact]
    public void A_block_entered_from_the_north_takes_its_first_step_there_with_nothing_said_of_the_storey_above()
    {
        // The stair block x 3..4.40, y 0..6, the hall north of it on P; on E it is walled all round (nothing known of its way out).
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, """
            x: A=0, B=+3, C=+1.40
            y: 1=0, 2=+6, 3=+1.60
            hall  = room Circulation 4 "Hall"
            stair = stair
            P: x@B [living, y@2 [stair, hall]]
            P edge hall|stair: open
            E: x@B [bed1, y@2 [stair, bath]]
            """);
        var stair = f.Model.OfClass(IfcClass.Stair).Single();
        var (foot, _) = Ends(f, stair);
        Assert.InRange(foot.At.Y, 5.7, 6.0 + 1e-6);
        Assert.Equal(-1, foot.Dir.Y, 6);
        Assert.Equal(270, stair.Num("rotation"), 6);
        Assert.True((bool)r["stairs"]![0]!["fits"]!);
    }

    [Fact]
    public void A_dog_leg_entered_from_the_north_starts_there_and_arrives_beside_its_start_onto_the_hall_upstairs()
    {
        // The stair block x 4..7, y 0..3.80, the hall north of it on both storeys, open to it.
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, """
            x: A=0, B=+4, C=+3
            y: 1=0, 2=+3.80, 3=+1.50
            hall  = room Circulation 4 "Hall"
            stair = stair
            P: x@B [living, y@2 [stair, hall]]
            P edge hall|stair: open
            E: x@B [bed1, y@2 [stair, hall]]
            E edge hall|stair: open
            """);
        var stair = f.Model.OfClass(IfcClass.Stair).Single();
        Assert.Equal("Dog-leg stair", f.Model.RelatingOf(stair.Id, IfcClass.RelDefinesByType)!.Name);
        var (foot, top) = Ends(f, stair);
        // The first step at the hall's side (y = 3.80) climbing south; the arrival there too, walking north onto the upper hall.
        Assert.InRange(foot.At.Y, 3.5, 3.8 + 1e-6);
        Assert.Equal(-1, foot.Dir.Y, 6);
        Assert.InRange(top.At.Y, 3.5, 3.8 + 1e-6);
        Assert.Equal(1, top.Dir.Y, 6);
        Assert.True((bool)r["stairs"]![0]!["fits"]!);
        Assert.DoesNotContain(r["warnings"]!.AsArray(), w => ((string)w!).Contains("first step") || ((string)w!).Contains("arrive"));
    }

    // ─── Outdoor spaces ──────────────────────────────────────────────────

    [Fact]
    public void A_terrace_over_a_room_gets_a_roof_terrace_floor_falling_to_a_drain_and_parapets_on_its_open_sides()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House);
        var deck = f.Model.OfClass(IfcClass.Space).Single(x => x.PredefinedType == "EXTERNAL");
        Assert.Equal("terrace", deck.Str(OutdoorSpaces.KindKey));
        Assert.Equal("roof", deck.Str(OutdoorSpaces.SlabKey));
        Assert.Equal("parapet", deck.Str(OutdoorSpaces.EdgeKey));
        Assert.False(deck.Bool(OutdoorSpaces.CoveredKey));
        var parts = f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id).ToList();
        var slab = parts.Single(x => x.Class == IfcClass.Slab);
        Assert.Equal(OutdoorSpaces.RoofTypeName, f.Model.RelatingOf(slab.Id, IfcClass.RelDefinesByType)!.Name);
        Assert.True(FloorSlopes.Has(slab));
        // Its open sides, north and west (toward the bedroom and the stair it is against the shell): one parapet wall on each.
        var parapets = parts.Where(x => x.Class == IfcClass.Wall).ToList();
        Assert.Equal(2, parapets.Count);
        Assert.All(parapets, w => Assert.Equal(1.0, Walls.HeightOf(f.Model, w), 6));
        // Its floor reaches the shell's core face on the bedroom's side (y = 3.60 + 0.15).
        Assert.Equal(3.6 + 0.15, Slabs.Contour(slab).Min(q => q.Y), 6);
        // Changed in Properties to a railing: the parapets go, a railing comes, the floor keeps its id.
        f.Run("element.update", new JsonObject { ["id"] = deck.Id, ["attrs"] = new JsonObject { [OutdoorSpaces.EdgeKey] = "railing" } });
        var now = f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id).ToList();
        Assert.DoesNotContain(now, x => x.Class == IfcClass.Wall);
        Assert.Single(now, x => x.Class == Railings.Class);
        Assert.Equal(slab.Id, now.Single(x => x.Class == IfcClass.Slab).Id);
        // Built again without a rule, the user's railing stays; a rule wins over it.
        Build(f, House);
        Assert.Equal("railing", f.Model.Get(deck.Id)!.Str(OutdoorSpaces.EdgeKey));
        Assert.Equal(slab.Id, f.Model.Entities.Single(e => e.Str(OutdoorSpaces.OfKey) == deck.Id && e.Class == IfcClass.Slab).Id);
        Build(f, House, new JsonObject { ["outdoor"] = new JsonObject { ["deck"] = new JsonObject { ["edge"] = "none", ["slab"] = "own", ["fall"] = 0 } } });
        var ruled = f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == deck.Id).ToList();
        var own = Assert.Single(ruled);
        Assert.Equal(OutdoorSpaces.OwnTypeName, f.Model.RelatingOf(own.Id, IfcClass.RelDefinesByType)!.Name);
        Assert.False(FloorSlopes.Has(own));
    }

    [Fact]
    public void The_outdoor_space_s_settings_are_in_its_Lapin_Intent()
    {
        var f = new Fixture(new ArchitectureModule());
        Build(f, House, new JsonObject { ["outdoor"] = new JsonObject { ["terrace"] = new JsonObject { ["edgeHeight"] = 1.1 } } });
        using var ms = new MemoryStream();
        Lapin.Ifc.IfcExport.Write(f.Session, ms, "house.ifc", new Lapin.Ifc.IfcExportOptions());
        var text = System.Text.Encoding.UTF8.GetString(ms.ToArray());
        foreach (var key in new[] { "outdoorSlab", "outdoorEdge", "outdoorEdgeHeight", "outdoorFall", "outdoorCovered" })
            Assert.Contains($"'{key}'", text);
        Assert.DoesNotContain("'Pset_Lapin", text);
        var deck = f.Model.OfClass(IfcClass.Space).Single(x => x.PredefinedType == "EXTERNAL");
        Assert.Equal(1.1, deck.Num(OutdoorSpaces.EdgeHeightKey), 9);
    }

    [Fact]
    public void A_terrace_the_storeys_propose_is_built_when_the_rules_accept_it()
    {
        const string text = """
            x: A=0, B=+4, C=+4
            y: 1=0, 2=+4
            P: x@B [living, kitchen]
            E: x@B [bed1, .]
            """;
        var f = new Fixture(new ArchitectureModule());
        var proposed = Build(f, text);
        var t = Assert.Single(proposed["terraces"]!.AsArray())!;
        Assert.False((bool)t["built"]!);
        Assert.Equal(16, (double)t["area"]!, 6);
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Space), x => x.PredefinedType == "EXTERNAL");
        var r = Build(f, text, new JsonObject { ["terraces"] = "build" });
        var terrace = Assert.Single(f.Model.OfClass(IfcClass.Space), x => x.PredefinedType == "EXTERNAL");
        Assert.Equal("roof", terrace.Str(OutdoorSpaces.SlabKey));
        var parts = f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == terrace.Id).ToList();
        Assert.Single(parts, x => x.Class == IfcClass.Slab);
        // Open on three sides (north, east, south), against the bedroom on the west: three parapet walls in one run round it.
        Assert.Equal(3, parts.Count(x => x.Class == IfcClass.Wall));
        Assert.True((double)r["outdoorArea"]! > 14);
        // Built again: the same terrace and parts.
        var ids = parts.Select(x => x.Id).Order().ToList();
        Build(f, text, new JsonObject { ["terraces"] = "build" });
        Assert.Equal(terrace.Id, f.Model.OfClass(IfcClass.Space).Single(x => x.PredefinedType == "EXTERNAL").Id);
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) == terrace.Id).Select(x => x.Id).Order().ToList());
        // Not asked any more: the terrace and its parts go.
        Build(f, text);
        Assert.DoesNotContain(f.Model.Entities, e => e.Str(OutdoorSpaces.OfKey) != null);
    }

    // ─── The roof ────────────────────────────────────────────────────────

    [Fact]
    public void A_rectangle_takes_a_hipped_roof_and_an_L_its_valley_keeping_their_ids()
    {
        var f = new Fixture(new ArchitectureModule());
        const string box = """
            x: A=0, B=+4.20, C=+3.60
            y: 1=0, 2=+3.60, 3=+4.20
            P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
            """;
        var r = Build(f, box, new JsonObject { ["roof"] = new JsonObject { ["kind"] = "hipped", ["pitch"] = 30, ["overhang"] = 0.5 } });
        var roof = Assert.Single(f.Model.OfClass(IfcClass.Roof));
        Assert.Equal("hip", roof.Str("shape"));
        Assert.Equal(30, roof.Num("pitch"), 6);
        Assert.Equal(0.5, roof.Num("overhang"), 6);
        Assert.Equal(4, Lapin.Architecture.Roofs.Roof.Contour(roof).Count);
        Assert.Equal(Spatial.Storeys(f.Model).First().Id, Spatial.StoreyOf(f.Model, roof.Id)!.Id);
        Assert.Equal(1, (int)r["counts"]!["roofs"]!);
        Assert.NotNull(f.Session.Geometry(roof.Id));
        Build(f, box, new JsonObject { ["roof"] = "hipped" });
        Assert.Equal(roof.Id, f.Model.OfClass(IfcClass.Roof).Single().Id);

        // The house's upper floor is an L (the terrace left out): six corners, a valley; on the top storey.
        var g = new Fixture(new ArchitectureModule());
        Build(g, House, new JsonObject { ["roof"] = new JsonObject { ["kind"] = "hipped" } });
        var l = Assert.Single(g.Model.OfClass(IfcClass.Roof));
        Assert.Equal(6, Lapin.Architecture.Roofs.Roof.Contour(l).Count);
        Assert.Equal("E", Spatial.StoreyOf(g.Model, l.Id)!.Name);
        var geometry = g.Session.Geometry(l.Id)!;
        Assert.NotEmpty(geometry.Parts);
    }

    [Fact]
    public void A_gable_roof_raises_the_gable_walls_under_it()
    {
        var f = new Fixture(new ArchitectureModule());
        const string box = """
            x: A=0, B=+6
            y: 1=0, 2=+10
            P: y@5 [living, kitchen]
            """;
        Build(f, box, new JsonObject { ["roof"] = new JsonObject { ["kind"] = "gable", ["pitch"] = 35 }, ["openingDefaults"] = false });
        var shell = f.Model.OfClass(IfcClass.Wall).Where(w => ((string)w.Attrs[LayoutBuild.Key]!["key"]!).Contains("|shell|")).ToList();
        var tops = shell.Select(w => f.Bounds(w.Id).Max.Z).ToList();
        Assert.Contains(tops, z => z > 3 + 1);
        Assert.Contains(tops, z => Math.Abs(z - 3) < 0.5);
    }

    [Fact]
    public void Everything_of_stage_five_is_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var before = f.Model.Entities.Count();
        Build(f, House, new JsonObject { ["roof"] = "hipped", ["terraces"] = "build" });
        Assert.NotEmpty(f.Model.OfClass(IfcClass.Stair));
        Assert.NotEmpty(f.Model.OfClass(IfcClass.Roof));
        Assert.NotEmpty(f.Model.OfClass(IfcClass.Door));
        f.Session.Undo();
        Assert.Equal(before, f.Model.Entities.Count());
        Assert.Empty(f.Model.OfClass(IfcClass.Door));
    }
}
