using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Schedules;
using Lapin.Clash;
using Lapin.Cost;
using Lapin.Host;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Options;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Design options (docs/plan-design-options.md, stages O1–O2; decisions 4020–4029): the cases the plan names. O1: a set of two
/// options; a plan shows the primary only; a view set to B shows B; moving into an option keeps the GlobalId; each command one
/// undo step; a door follows its wall's option; a main-model door in an option wall is refused. O2: walls of options A and B
/// crossing do not join; each joins the main model's wall it meets; a room of A is bounded by A's walls only; a main-model room
/// takes the primary's walls; clash skips A × B. O4: one schedule listing both options; the compare table's lengths, areas and
/// volumes for a known model. O5: primary only writes no element of B; every option writes two groups; a cycle rebuilds the set with
/// the same GlobalIds. O6: accept keeps the primary's GlobalIds, deletes the others, removes the set, leaves a version whose Restore
/// brings them back.
/// </summary>
public class DesignOptionTests
{
    static Fixture F() => new(new ArchitectureModule(), new OptionsModule());

    static (string Set, string A, string B) Set(Fixture f, string name = "Kitchen layout")
    {
        var r = (JsonObject)f.Run("options.createSet", new JsonObject { ["name"] = name, ["options"] = new JsonArray("A", "B") })!;
        var o = r["options"]!.AsArray();
        return ((string)r["id"]!, (string)o[0]!, (string)o[1]!);
    }

    static void Assign(Fixture f, string option, params string[] ids) =>
        f.Run("options.assign", new JsonObject { ["ids"] = new JsonArray([.. ids.Select(x => (JsonNode)x)]), ["optionId"] = option });

    static string Plan(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey })!["id"]!;

    /// <summary>The ids a view draws (its drawing's elements).</summary>
    static HashSet<string> Drawn(Fixture f, string view)
    {
        var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
        var ids = new HashSet<string>();
        void Walk(JsonNode? n)
        {
            switch (n)
            {
                case JsonObject o:
                    foreach (var (k, v) in o) { if (k is "id" or "element" or "elementId" && v is JsonValue jv && jv.TryGetValue<string>(out var s)) ids.Add(s); Walk(v); }
                    break;
                case JsonArray a: foreach (var x in a) Walk(x); break;
            }
        }
        Walk(d);
        return ids;
    }

    [Fact]
    public void A_set_of_two_options_the_first_primary()
    {
        var f = F();
        var (set, a, b) = Set(f);
        var s = DesignOptions.Sets(f.Model).Single();
        Assert.Equal(set, s.Id);
        Assert.Equal("Kitchen layout", s.Name);
        Assert.Equal([a, b], s.Options.Select(o => o.Id));
        Assert.Equal(a, s.Primary);
        var listed = (JsonObject)f.Session.Query("options.sets", [])!;
        Assert.Equal("A", (string)listed["sets"]![0]!["options"]![0]!["name"]!);
        // Each command is one undo step.
        f.Run("options.setPrimary", new JsonObject { ["optionId"] = b });
        Assert.Equal(b, DesignOptions.Sets(f.Model).Single().Primary);
        f.Session.Undo();
        Assert.Equal(a, DesignOptions.Sets(f.Model).Single().Primary);
        f.Session.Undo();
        Assert.Empty(DesignOptions.Sets(f.Model));
    }

    [Fact]
    public void A_plan_shows_the_primary_only_and_a_view_set_to_B_shows_B()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var wa = f.Wall(2, 2, 2, 5);
        var wb = f.Wall(5, 2, 5, 5);
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        var plan = Plan(f);
        var drawn = Drawn(f, plan);
        Assert.Contains(main, drawn);
        Assert.Contains(wa, drawn);
        Assert.DoesNotContain(wb, drawn);
        f.Run("options.viewOption", new JsonObject { ["id"] = plan, ["setId"] = set, ["optionId"] = b });
        drawn = Drawn(f, plan);
        Assert.Contains(main, drawn);
        Assert.Contains(wb, drawn);
        Assert.DoesNotContain(wa, drawn);
        // Back to Automatic, then B made primary: the plan follows.
        f.Run("options.viewOption", new JsonObject { ["id"] = plan, ["setId"] = set, ["optionId"] = null });
        f.Run("options.setPrimary", new JsonObject { ["optionId"] = b });
        Assert.Contains(wb, Drawn(f, plan));
        // The 3D's look leaves out what it does not show.
        var look = (JsonObject)f.Session.Query("options.look", [])!;
        Assert.True(look.ContainsKey(wa));
        Assert.False(look.ContainsKey(wb));
        Assert.False(look.ContainsKey(main));
    }

    [Fact]
    public void Moving_into_an_option_keeps_the_GlobalId_and_is_one_undo_step()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var (_, a, _) = Set(f);
        var count = f.Model.Entities.Count();
        Assign(f, a, wall);
        Assert.Equal(a, f.Model.Get(wall)!.Str(DesignOptions.Key));
        Assert.Equal(count, f.Model.Entities.Count());
        f.Run("options.assign", new JsonObject { ["ids"] = new JsonArray(wall), ["optionId"] = null });
        Assert.Null(f.Model.Get(wall)!.Str(DesignOptions.Key));
        f.Session.Undo();
        Assert.Equal(a, f.Model.Get(wall)!.Str(DesignOptions.Key));
        f.Session.Undo();
        Assert.Null(f.Model.Get(wall)!.Str(DesignOptions.Key));
    }

    [Fact]
    public void A_door_follows_its_wall_and_a_main_model_door_in_an_option_wall_is_refused()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 1.5 })!["id"]!;
        var (_, a, b) = Set(f);
        Assign(f, a, wall);
        Assert.Equal(a, DesignOptions.OptionOf(f.Model, f.Model.Get(door)!));
        // Its own option stays none: it follows the wall.
        Assert.Null(f.Model.Get(door)!.Str(DesignOptions.Key));
        Assert.Throws<CommandException>(() => Assign(f, b, door));
        Assert.Throws<CommandException>(() => f.Run("options.assign", new JsonObject { ["ids"] = new JsonArray(door), ["optionId"] = null }));
        // A door of option B in a main-model wall is allowed (a new opening in an existing wall).
        var other = f.Wall(0, 4, 6, 4);
        var door2 = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = other, ["along"] = 1.5 })!["id"]!;
        Assign(f, b, door2);
        Assert.Equal(b, DesignOptions.OptionOf(f.Model, f.Model.Get(door2)!));
        Assert.Null(DesignOptions.OptionOf(f.Model, f.Model.Get(other)!));
    }

    [Fact]
    public void New_elements_go_into_the_active_option()
    {
        var f = F();
        var (_, a, b) = Set(f);
        f.Run("options.setActive", new JsonObject { ["optionId"] = b });
        var wall = f.Wall(0, 0, 6, 0);
        Assert.Equal(b, f.Model.Get(wall)!.Str(DesignOptions.Key));
        f.Run("options.setActive", new JsonObject { ["optionId"] = null });
        var main = f.Wall(0, 3, 6, 3);
        Assert.Null(f.Model.Get(main)!.Str(DesignOptions.Key));
        Assert.NotEqual(a, b);
    }

    [Fact]
    public void Add_to_set_with_copies_and_duplicate_option()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var inner = f.Wall(4, 0, 4, 5);
        var (set, a, b) = Set(f);
        var r = (JsonObject)f.Run("options.add", new JsonObject { ["ids"] = new JsonArray(inner), ["setId"] = set, ["copies"] = true })!;
        Assert.Equal(a, f.Model.Get(inner)!.Str(DesignOptions.Key));
        var copy = (string)r["copies"]![b]![0]!;
        Assert.NotEqual(inner, copy);
        Assert.Equal(b, f.Model.Get(copy)!.Str(DesignOptions.Key));
        // The copy joins the main model's wall it meets, not the original.
        Assert.NotNull(Joins.Between(f.Model, main, copy));
        Assert.Null(Joins.Between(f.Model, inner, copy));
        var dup = (JsonObject)f.Run("options.duplicate", new JsonObject { ["optionId"] = b, ["name"] = "C" })!;
        var c = (string)dup["id"]!;
        Assert.Equal(1, (int)dup["copies"]!);
        Assert.Single(f.Model.Entities, e => e.Str(DesignOptions.Key) == c);
        Assert.Equal(["A", "B", "C"], DesignOptions.Sets(f.Model).Single().Options.Select(o => o.Name));
    }

    [Fact]
    public void Deleting_an_option_deletes_its_elements_and_frees_its_views()
    {
        var f = F();
        var wb = f.Wall(5, 2, 5, 5);
        var (set, a, b) = Set(f);
        Assign(f, b, wb);
        var plan = Plan(f);
        f.Run("options.viewOption", new JsonObject { ["id"] = plan, ["setId"] = set, ["optionId"] = b });
        Assert.Throws<CommandException>(() => f.Run("options.deleteOption", new JsonObject { ["optionId"] = a }));
        f.Run("options.deleteOption", new JsonObject { ["optionId"] = b });
        Assert.Null(f.Model.Get(wb));
        Assert.Null(f.Model.Get(plan)!.Attrs[DesignOptions.ViewKey]);
        Assert.Single(DesignOptions.Sets(f.Model).Single().Options);
    }

    [Fact]
    public void The_IFC_export_writes_the_primary_options_only()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var wa = f.Wall(2, 2, 2, 5);
        var wb = f.Wall(5, 2, 5, 5);
        var (_, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "options.ifc");
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains(main, text);
        Assert.Contains(wa, text);
        Assert.DoesNotContain(wb, text);
    }

    // ------------------------------------------------------------------ O2: keeping options apart

    [Fact]
    public void Walls_of_options_A_and_B_crossing_do_not_join_and_each_joins_the_main_model_s_wall()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var (_, a, b) = Set(f);
        // Each option's wall drawn while it is edited: from the main wall up, crossing the other option's.
        f.Run("options.setActive", new JsonObject { ["optionId"] = a });
        var wa = f.Wall(2, 0, 6, 4);
        f.Run("options.setActive", new JsonObject { ["optionId"] = b });
        var wb = f.Wall(6, 0, 2, 4);
        f.Run("options.setActive", new JsonObject { ["optionId"] = null });
        Assert.Equal(a, f.Model.Get(wa)!.Str(DesignOptions.Key));
        Assert.Equal(b, f.Model.Get(wb)!.Str(DesignOptions.Key));
        Assert.Null(Joins.Between(f.Model, wa, wb));
        Assert.NotNull(Joins.Between(f.Model, main, wa));
        Assert.NotNull(Joins.Between(f.Model, main, wb));
        // Asked for by hand: refused.
        Assert.Throws<CommandException>(() => f.Run("architecture.joinWalls", new JsonObject { ["a"] = wa, ["b"] = wb }));
    }

    [Fact]
    public void Walls_joined_before_part_when_they_go_into_two_options_of_one_set()
    {
        var f = F();
        var w1 = f.Wall(0, 0, 6, 0);
        var w2 = f.Wall(6, 0, 6, 4);
        Assert.NotNull(Joins.Between(f.Model, w1, w2));
        var (_, a, b) = Set(f);
        Assign(f, a, w1);
        Assert.NotNull(Joins.Between(f.Model, w1, w2));
        Assign(f, b, w2);
        Assert.Null(Joins.Between(f.Model, w1, w2));
    }

    static double RoomArea(Fixture f, string room) =>
        Rooms.Live(f.Model.Get(room)!, f.Model, f.Session.Catalog) is { } o ? Math.Abs(Lapin.Geometry.Polygon2.SignedArea(o.Outer)) : 0;

    [Fact]
    public void A_room_of_option_A_is_bounded_by_A_s_walls_and_a_main_model_room_by_the_primary_s()
    {
        var f = F();
        // A 10 × 6 box of the main model; option A splits it at x = 4, option B at x = 6.
        f.Wall(0, 0, 10, 0); f.Wall(10, 0, 10, 6); f.Wall(10, 6, 0, 6); f.Wall(0, 6, 0, 0);
        var (_, a, b) = Set(f);
        f.Run("options.setActive", new JsonObject { ["optionId"] = a });
        f.Wall(4, 0, 4, 6);
        var roomA = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 3 })!["id"]!;
        f.Run("options.setActive", new JsonObject { ["optionId"] = b });
        f.Wall(6, 0, 6, 6);
        // A room of B at the same point: A's room does not stand in its way, and B's wall bounds it.
        var roomB = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 1, ["y"] = 3 })!["id"]!;
        f.Run("options.setActive", new JsonObject { ["optionId"] = null });
        Assert.Equal(a, f.Model.Get(roomA)!.Str(DesignOptions.Key));
        Assert.Equal(b, f.Model.Get(roomB)!.Str(DesignOptions.Key));
        var areaA = RoomArea(f, roomA);
        var areaB = RoomArea(f, roomB);
        Assert.True(areaB > areaA + 5, $"A {areaA:0.00} m², B {areaB:0.00} m²");
        // A plan on Automatic draws the primary's room, not the other's (rooms draw as their marks).
        var plan = Plan(f);
        var drawn = Drawn(f, plan);
        Assert.Contains(roomA, drawn);
        Assert.DoesNotContain(roomB, drawn);
        // A main-model room on the right: bounded by the primary's (A's) wall at x = 4.
        var right = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 9, ["y"] = 3 })!["id"]!;
        var withA = RoomArea(f, right);
        f.Run("options.setPrimary", new JsonObject { ["optionId"] = b });
        var withB = RoomArea(f, right);
        Assert.True(withA > withB + 5, $"primary A {withA:0.00} m², primary B {withB:0.00} m²");
    }

    [Fact]
    public void An_option_s_wall_leaves_the_main_model_s_floor_whole()
    {
        var f = F();
        f.Wall(0, 0, 12, 0); f.Wall(12, 0, 12, 8); f.Wall(12, 8, 0, 8); f.Wall(0, 8, 0, 0);
        var slab = (string)f.Run("architecture.addSlab", new JsonObject { ["storeyId"] = f.Storey, ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(12, 8), new JsonArray(0, 8)) })!["id"]!;
        int Faces() => f.Session.Geometry(slab)!.Parts.Sum(p => p.Solid.Faces.Length);
        var before = Faces();
        var (_, _, b) = Set(f);
        f.Run("options.setActive", new JsonObject { ["optionId"] = b });
        f.Wall(4.5, 0, 4.5, 8);
        f.Run("options.setActive", new JsonObject { ["optionId"] = null });
        // The wall's layers reaching down into a floor (and so the floor's seen lines along its faces) only in its own option.
        Assert.Equal(before, Faces());
    }

    [Fact]
    public void Clash_skips_A_against_B()
    {
        ILapinModule[] use = [new ArchitectureModule(), new ClashModule(), new OptionsModule()];
        var f = new Fixture(use);
        var (_, a, b) = Set(f);
        // Two walls crossing, unjoined: a clash of the architecture with itself, until they are two options of one set.
        var w1 = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 2, ["x2"] = 6, ["y2"] = 2, ["join"] = false })!["id"]!;
        var w2 = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 3, ["y1"] = 0, ["x2"] = 3, ["y2"] = 4, ["join"] = false })!["id"]!;
        f.Run("clash.seed", new JsonObject());
        var arch = (string)((JsonObject)f.Session.Query("clash.list", [])!)["sets"]!.AsArray().OfType<JsonObject>().Single(s => (string?)s["name"] == "Architecture")["id"]!;
        var test = (string)f.Run("clash.setTest", new JsonObject { ["setA"] = arch, ["kind"] = "hard", ["tolerance"] = 0.001 })!["id"]!;
        int Found() => (int)((JsonArray)f.Run("clash.run", new JsonObject { ["ids"] = new JsonArray(test) })!)[0]!["found"]!;
        Assert.Equal(1, Found());
        Assign(f, a, w1);
        Assert.Equal(1, Found());
        Assign(f, b, w2);
        Assert.Equal(0, Found());
    }

    // ------------------------------------------------------------------ O4: schedules and comparison

    static string Schedule(Fixture f, JsonObject fields) =>
        (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "fields", ["name"] = "Walls", ["fields"] = fields })!["id"]!;

    static ScheduleGrid Grid(Fixture f, string id) => new FieldSchedule().Grid(f.Session.Reader, f.Model.Get(id)!);

    [Fact]
    public void A_schedule_lists_the_primary_or_a_chosen_option_or_every_option_grouped_by_it()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var wa = f.Wall(0, 3, 4, 3);
        var wb = f.Wall(0, 6, 6, 6);
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        var id = Schedule(f, new JsonObject
        {
            ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcWall") },
            ["columns"] = new JsonArray(new JsonObject { ["field"] = "option" }, new JsonObject { ["field"] = "Length", ["decimals"] = 1 }),
        });
        HashSet<string?> Keys() => [.. Grid(f, id).Keys!.Where(k => k != null)];
        // Automatic: the primary (A) and the main model.
        Assert.Equal([main, wa], Keys());
        // Set to B, then to every option.
        f.Run("options.viewOption", new JsonObject { ["id"] = id, ["setId"] = set, ["optionId"] = b });
        Assert.Equal([main, wb], Keys());
        f.Run("options.viewOption", new JsonObject { ["id"] = id, ["setId"] = set, ["optionId"] = DesignOptions.AllOptions });
        Assert.Equal([main, wa, wb], Keys());
        // Grouped by option: a row per option (the main model's without one), their lengths added up.
        f.Run("architecture.updateSchedule", new JsonObject
        {
            ["id"] = id,
            ["fields"] = new JsonObject
            {
                ["filter"] = new JsonObject { ["classes"] = new JsonArray("IfcWall") },
                ["groupBy"] = new JsonArray("option"),
                ["columns"] = new JsonArray(new JsonObject { ["field"] = "Length", ["aggregate"] = "sum", ["decimals"] = 1 }),
            },
        });
        // Whatever the update kept of the choice, every option listed.
        f.Run("options.viewOption", new JsonObject { ["id"] = id, ["setId"] = set, ["optionId"] = DesignOptions.AllOptions });
        var g = Grid(f, id);
        var rows = g.Rows.ToDictionary(r => r[0], r => r[^1]);
        Assert.Equal("4.0", rows["A"]);
        Assert.Equal("6.0", rows["B"]);
        // The facets: a filter on the option by its name, and on its set.
        var ctx = new ElementFilter.Context(f.Session.Reader);
        Assert.Contains("B", ElementFacets.Values(ctx, f.Model.Get(wb)!, "@option"));
        Assert.Contains("Kitchen layout", ElementFacets.Values(ctx, f.Model.Get(wb)!, "@optionSet"));
        Assert.Empty(ElementFacets.Values(ctx, f.Model.Get(main)!, "@option"));
        // A view takes no "every option".
        Assert.Throws<CommandException>(() => f.Run("options.viewOption", new JsonObject { ["id"] = Plan(f), ["setId"] = set, ["optionId"] = DesignOptions.AllOptions }));
    }

    [Fact]
    public void The_takeoff_counts_the_primary_option_only()
    {
        var f = F();
        f.Wall(0, 0, 8, 0);
        var wa = f.Wall(0, 3, 4, 3);
        var wb = f.Wall(0, 6, 6, 6);
        var (_, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        var takeoff = (string)f.Run("architecture.createSchedule", new JsonObject { ["kind"] = "quantities" })!["id"]!;
        var g = new QuantityTakeoff().Grid(f.Session.Reader, f.Model.Get(takeoff)!);
        var row = g.Rows.First(r => r.Contains("2"));
        var length = g.Columns.ToList().IndexOf("Length (m)");
        Assert.Equal("12.00", row[length]);
    }

    [Fact]
    public void Compare_gives_each_option_s_lengths_areas_and_volumes_and_its_estimate()
    {
        ILapinModule[] use = [new ArchitectureModule(), new CostModule(), new OptionsModule()];
        var f = new Fixture(use);
        f.Wall(0, 0, 10, 0);
        var wa = f.Wall(0, 3, 4, 3);
        var wb1 = f.Wall(0, 6, 3, 6);
        var wb2 = f.Wall(5, 6, 8, 6);
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb1, wb2);
        // Each wall's own side area and volume, read from its quantities: 4 m, then 3 + 3 m of the same section.
        double Q(string id, string name) => f.Session.Reader.Quantities(id).First(x => x.Part == null).Quantities.First(x => x.Name == name).Value;
        var height = Q(wa, "NetSideArea") / 4;
        var thickness = Q(wa, "NetVolume") / Q(wa, "NetSideArea");
        Assert.True(height > 2 && thickness > 0.05, $"height {height}, thickness {thickness}");
        Assert.Equal(6 * height, Q(wb1, "NetSideArea") + Q(wb2, "NetSideArea"), 3);
        var r = (JsonObject)f.Session.Query("options.compare", new JsonObject { ["setId"] = set })!;
        var options = r["options"]!.AsArray().OfType<JsonObject>().ToDictionary(o => (string)o["name"]!);
        JsonObject Walls(string name) => options[name]["classes"]!.AsArray().OfType<JsonObject>().Single(c => (string)c["class"]! == IfcClass.Wall);
        Assert.True((bool)options["A"]["primary"]!);
        Assert.Equal(1, (int)Walls("A")["count"]!);
        Assert.Equal(2, (int)Walls("B")["count"]!);
        Assert.Equal(4, (double)Walls("A")["length"]!, 3);
        Assert.Equal(6, (double)Walls("B")["length"]!, 3);
        Assert.Equal(4 * height, (double)Walls("A")["area"]!, 2);
        Assert.Equal(6 * height, (double)Walls("B")["area"]!, 2);
        Assert.Equal(4 * height * thickness, (double)Walls("A")["volume"]!, 3);
        Assert.Equal(6 * height * thickness, (double)Walls("B")["volume"]!, 3);
        // With the cost module and no estimate in the project: none said.
        Assert.Null(options["A"]["estimate"]);
        f.Run("cost.createEstimate", new JsonObject());
        r = (JsonObject)f.Session.Query("options.compare", new JsonObject { ["setId"] = set })!;
        var est = r["options"]![0]!["estimate"] as JsonObject;
        Assert.NotNull(est);
        Assert.NotNull(est!["currency"]);
    }

    [Fact]
    public void Tags_of_an_option_a_view_does_not_show_go_with_it()
    {
        var f = new Fixture(new ArchitectureModule(), new Lapin.Drafting.DraftingModule(), new OptionsModule());
        var wa = f.Wall(0, 0, 6, 0);
        var wb = f.Wall(0, 4, 6, 4);
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        var plan = Plan(f);
        var tagA = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = wa, ["at"] = new JsonArray(3, 1) })!["id"]!;
        var tagB = (string)f.Run("drafting.addTag", new JsonObject { ["viewId"] = plan, ["element"] = wb, ["at"] = new JsonArray(3, 5) })!["id"]!;
        var drawn = Drawn(f, plan);
        Assert.Contains(tagA, drawn);
        Assert.DoesNotContain(tagB, drawn);
        f.Run("options.viewOption", new JsonObject { ["id"] = plan, ["setId"] = set, ["optionId"] = b });
        drawn = Drawn(f, plan);
        Assert.Contains(tagB, drawn);
        Assert.DoesNotContain(tagA, drawn);
    }

    // ------------------------------------------------------------------ O5: IFC, every option

    static string Ifc(Fixture f, IfcExportOptions? o = null)
    {
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "options.ifc", o);
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    [Fact]
    public void Every_option_writes_a_group_per_option_and_a_cycle_rebuilds_the_set_with_the_same_GlobalIds()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var wa = f.Wall(2, 2, 2, 5);
        var wb = f.Wall(5, 2, 5, 5);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wb, ["along"] = 1.0 })!["id"]!;
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        f.Run("options.addOption", new JsonObject { ["setId"] = set, ["name"] = "C" });
        // Primary only (the default): nothing of B, no option group.
        var primary = Ifc(f);
        Assert.DoesNotContain(wb, primary);
        Assert.DoesNotContain(IfcExport.DesignOptionSetName, primary);
        // Every option: each element, a group per option (three, the empty C too), each element's intent naming its option.
        var all = Ifc(f, new IfcExportOptions(AllOptions: true));
        Assert.Contains(wb, all);
        Assert.Contains(door, all);
        Assert.Equal(3, all.Split('\n').Count(l => l.Contains("IFCGROUP(") && l.Contains(IfcExport.DesignOptionSetName)));
        Assert.Contains("'Kitchen layout: A'", all);
        Assert.Contains("'Kitchen layout: B'", all);
        Assert.Contains("'designOptionPrimary'", all);
        Assert.Equal(2, all.Split('\n').Count(l => l.Contains("IFCRELASSIGNSTOGROUP(") && l.Contains("$,#")));

        // Read back into a new project: the set again, with its ids, its options in order, its primary, the elements in them.
        var path = Path.Combine(Path.GetTempPath(), $"lapin-options-{Guid.NewGuid():N}.ifc");
        File.WriteAllText(path, all);
        try
        {
            var g = F();
            IfcImport.Run(g.Session, path, null, out _);
            var back = DesignOptions.Sets(g.Model).Single();
            Assert.Equal(set, back.Id);
            Assert.Equal("Kitchen layout", back.Name);
            Assert.Equal(["A", "B", "C"], back.Options.Select(o => o.Name));
            Assert.Equal([a, b], back.Options.Take(2).Select(o => o.Id));
            Assert.Equal(a, back.Primary);
            Assert.Null(DesignOptions.OptionOf(g.Model, g.Model.Get(main)!));
            Assert.Equal(a, DesignOptions.OptionOf(g.Model, g.Model.Get(wa)!));
            Assert.Equal(b, DesignOptions.OptionOf(g.Model, g.Model.Get(wb)!));
            Assert.Equal(b, DesignOptions.OptionOf(g.Model, g.Model.Get(door)!));
            // The keys said for other readers are not attributes of the elements.
            Assert.Null(g.Model.Get(wb)!.Attrs[IfcExport.DesignOptionKey]);
        }
        finally { File.Delete(path); }
    }

    // ------------------------------------------------------------------ O6: accepting

    [Fact]
    public void Accept_keeps_the_primary_s_GlobalIds_deletes_the_others_removes_the_set_and_a_version_brings_them_back()
    {
        var f = F();
        var main = f.Wall(0, 0, 8, 0);
        var wa = f.Wall(2, 2, 2, 5);
        var wb = f.Wall(5, 2, 5, 5);
        var doorB = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wb, ["along"] = 1.0 })!["id"]!;
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        var plan = Plan(f);
        f.Run("options.viewOption", new JsonObject { ["id"] = plan, ["setId"] = set, ["optionId"] = b });
        var dir = Directory.CreateTempSubdirectory("lapin-options-accept-").FullName;
        try
        {
            var files = PackageFiles.Create();
            files.Save(f.Session, Path.Combine(dir, "house.lapin"));
            // The version the interface saves before accepting.
            files.SaveVersion(f.Session, "Before accepting Kitchen layout", null, asBytes: false);
            var r = (JsonObject)f.Run("options.accept", new JsonObject { ["setId"] = set })!;
            Assert.Equal(a, (string)r["accepted"]!);
            Assert.Empty(DesignOptions.Sets(f.Model));
            Assert.NotNull(f.Model.Get(main));
            Assert.Null(f.Model.Get(wa)!.Str(DesignOptions.Key));
            Assert.Null(f.Model.Get(wb));
            Assert.Null(f.Model.Get(doorB));
            Assert.Null(f.Model.Get(plan)!.Attrs[DesignOptions.ViewKey]);
            // One undo step.
            f.Session.Undo();
            Assert.Single(DesignOptions.Sets(f.Model));
            Assert.NotNull(f.Model.Get(wb));
            f.Session.Redo();
            Assert.Null(f.Model.Get(wb));
            // Restore brings the other options back, with their GlobalIds.
            files.RestoreVersion(f.Session, 1, null);
            Assert.NotNull(f.Model.Get(wb));
            Assert.NotNull(f.Model.Get(doorB));
            Assert.Equal(b, f.Model.Get(wb)!.Str(DesignOptions.Key));
            Assert.Single(DesignOptions.Sets(f.Model));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Accepting_another_option_and_deleting_a_set_accepts_its_primary()
    {
        var f = F();
        var wa = f.Wall(2, 2, 2, 5);
        var wb = f.Wall(5, 2, 5, 5);
        var (set, a, b) = Set(f);
        Assign(f, a, wa);
        Assign(f, b, wb);
        f.Run("options.accept", new JsonObject { ["setId"] = set, ["optionId"] = b });
        Assert.Null(f.Model.Get(wa));
        Assert.Null(f.Model.Get(wb)!.Str(DesignOptions.Key));
        f.Session.Undo();
        // Deleting the set is accepting its primary (A).
        f.Run("options.deleteSet", new JsonObject { ["setId"] = set });
        Assert.NotNull(f.Model.Get(wa));
        Assert.Null(f.Model.Get(wb));
        Assert.Empty(DesignOptions.Sets(f.Model));
    }
}
