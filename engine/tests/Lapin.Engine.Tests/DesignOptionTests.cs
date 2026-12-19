using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Clash;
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
/// takes the primary's walls; clash skips A × B.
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
}
