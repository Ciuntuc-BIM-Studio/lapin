using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Furniture;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The one host relation for furniture (docs/plan-hosting.md §2 and H4, decision 1662): a wall-hung piece At its wall's face,
/// carried with the wall, re-measured when the wall is trimmed or split, let go in place when the wall goes (the problem said),
/// undo restoring both; a table In the room it stands in, let go when the room goes or no longer holds it; Pick host and Detach;
/// IFC with "Mounted on" and the space's reference, read back.
/// </summary>
public sealed class FurnitureHostTests
{
    static Fixture F() => new(new ArchitectureModule(), new FurnitureModule());

    static JsonObject Place(Fixture f, JsonObject a) { a["storeyId"] ??= f.Storey; return (JsonObject)f.Run("furniture.place", a)!; }

    static Entity E(Fixture f, string id) => f.Model.Get(id)!;
    static Vec2 At(Fixture f, string id) => Args.PointOf(E(f, id).Attrs["at"]);

    /// <summary>A wall-hung WC against the left face of a wall along x, clicked at x.</summary>
    static string Wc(Fixture f, double x) => (string)Place(f, new JsonObject { ["kind"] = "toilet", ["x"] = x, ["y"] = 0.5 })["id"]!;

    static string Room(Fixture f, double x1, double y1, double x2, double y2, string name = "Kitchen") => (string)f.Run("architecture.addRoom", new JsonObject
    {
        ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["x2"] = x2, ["y2"] = y2, ["name"] = name, ["function"] = name,
    })!["id"]!;

    [Fact]
    public void A_wall_hung_piece_is_at_its_wall_and_carried_with_it_keeping_its_place_on_it()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var placed = Place(f, new JsonObject { ["kind"] = "toilet", ["x"] = 2, ["y"] = 0.5 });
        var wc = (string)placed["id"]!;
        Assert.Equal(wall, (string?)placed["host"]);
        var e = E(f, wc);
        Assert.Equal(wall, e.Str("host"));
        Assert.Equal("left", e.Str("hostFace"));
        Assert.Equal(Hosts.MountedOn, e.Str("hostRelation"));
        Assert.Equal(2, e.Num("along"), 6);
        Assert.Equal(HostMode.At, Hosts.ModeOf(f.Model, f.Session.Catalog, e));
        var y0 = At(f, wc).Y;
        var r0 = e.Num("rotation");
        // Moved and turned with its wall: it keeps its place along it and faces out of it.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(1, 2) });
        Assert.Equal(3, At(f, wc).X, 6);
        Assert.Equal(y0 + 2, At(f, wc).Y, 6);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "rotate", ["center"] = new JsonArray(1, 2), ["angle"] = 90 });
        Assert.Equal(1 - y0, At(f, wc).X, 6);
        Assert.Equal(4, At(f, wc).Y, 6);
        Assert.Equal(((r0 + 90) % 360 + 360) % 360, E(f, wc).Num("rotation"), 4);
        // Moved with its wall in one selection: carried once.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall, wc), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(2 - y0, At(f, wc).X, 6);
        Assert.Equal(4, At(f, wc).Y, 6);
    }

    [Fact]
    public void A_piece_moved_on_its_own_slides_along_its_wall_and_a_trimmed_wall_keeps_it_where_it_is()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var wc = Wc(f, 2);
        var y0 = At(f, wc).Y;
        // Dragged along and a little off: back on the face, 1 m further.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wc), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(3, E(f, wc).Num("along"), 6);
        Assert.Equal(y0, At(f, wc).Y, 6);
        // The wall shortened from its start: the piece stays at x = 3, its along measured from the new start.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 1, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 });
        Assert.Equal(2, E(f, wc).Num("along"), 6);
        Assert.Equal(3, At(f, wc).X, 6);
    }

    [Fact]
    public void A_split_wall_puts_the_piece_on_its_part_and_a_deleted_one_lets_it_go_in_place_with_the_problem_said()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var wc = Wc(f, 4);
        var before = At(f, wc);
        var ids = ((JsonArray)f.Run("element.split", new JsonObject { ["id"] = wall, ["at"] = new JsonArray(3, 0) })!["ids"]!).Select(n => (string)n!).ToList();
        var second = ids.Single(i => i != wall);
        Assert.Equal(second, E(f, wc).Str("host"));
        Assert.Equal(1, E(f, wc).Num("along"), 6);
        Assert.Equal(before.X, At(f, wc).X, 6);
        var name = E(f, second).Name;
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(second) });
        var e = E(f, wc);
        Assert.Null(e.Str("host"));
        Assert.Equal(name, e.Str(Hosts.UnhostedFromKey));
        Assert.Equal(before.X, At(f, wc).X, 6);
        Assert.Equal(before.Y, At(f, wc).Y, 6);
        var why = (JsonArray)f.Session.Query("element.why", new JsonObject { ["id"] = wc })!["items"]![0]!["reasons"]!;
        Assert.Contains(why, r => (string?)r!["kind"] == "unhosted" && (string?)r["args"]!["host"] == name && (string?)r["action"]!["command"] == "host.set");
        // Undo brings both back, the piece on its wall.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(second));
        Assert.Equal(second, E(f, wc).Str("host"));
        Assert.Null(E(f, wc).Str(Hosts.UnhostedFromKey));
    }

    [Fact]
    public void A_table_is_in_the_room_it_stands_in_and_let_go_when_the_room_goes_or_no_longer_holds_it()
    {
        var f = F();
        var room = Room(f, 0, 0, 4, 3);
        var placed = Place(f, new JsonObject { ["kind"] = "table", ["x"] = 0.8, ["y"] = 0.7, ["against"] = false });
        var table = (string)placed["id"]!;
        Assert.Equal(room, (string?)placed["host"]);
        var e = E(f, table);
        Assert.Equal(HostMode.Room, Hosts.ModeOf(f.Model, f.Session.Catalog, e));
        Assert.Null(e.Str("hostRelation"));
        // Its place from the room's nearest corner, derived on asking.
        var of = (JsonObject)f.Session.Query("host.of", new JsonObject { ["ids"] = new JsonArray(table) })!["items"]![0]!;
        Assert.Equal("room", (string?)of["mode"]);
        Assert.Equal("bottomLeft", (string?)of["anchor"]);
        Assert.Equal(0.8, (double)of["dx"]!, 6);
        Assert.Equal(0.7, (double)of["dy"]!, 6);
        // Moved into another room: in that one.
        var other = Room(f, 5, 0, 9, 3, "Living");
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(table), ["op"] = "move", ["by"] = new JsonArray(5, 0) });
        Assert.Equal(other, E(f, table).Str("host"));
        // The room redrawn away from it: free where it stands, the problem said.
        f.Run("architecture.updateRoom", new JsonObject { ["id"] = other, ["points"] = new JsonArray(new JsonArray(7, 0), new JsonArray(9, 0), new JsonArray(9, 3), new JsonArray(7, 3)) });
        Assert.Null(E(f, table).Str("host"));
        Assert.Equal("Living", E(f, table).Str(Hosts.UnhostedFromKey));
        Assert.Equal(5.8, At(f, table).X, 9);
        // Pick host: in the room it stands in again, nothing moved.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(table), ["op"] = "move", ["by"] = new JsonArray(-5, 0) });
        f.Run("host.set", new JsonObject { ["ids"] = new JsonArray(table) });
        Assert.Equal(room, E(f, table).Str("host"));
        Assert.Null(E(f, table).Str(Hosts.UnhostedFromKey));
        Assert.Equal(0.8, At(f, table).X, 9);
        // The room deleted: free where it is.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(room) });
        Assert.Null(E(f, table).Str("host"));
        Assert.Equal("Kitchen", E(f, table).Str(Hosts.UnhostedFromKey));
        Assert.Equal(0.8, At(f, table).X, 9);
    }

    [Fact]
    public void Pick_host_detach_and_change_side_keep_the_piece_where_it_is()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var mirror = (string)Place(f, new JsonObject { ["kind"] = "bathAccessory", ["x"] = 2, ["y"] = 0.3, ["host"] = "none" })["id"]!;
        Assert.Null(E(f, mirror).Str("host"));
        var p0 = At(f, mirror);
        f.Run("host.set", new JsonObject { ["ids"] = new JsonArray(mirror), ["host"] = "wall" });
        Assert.Equal(wall, E(f, mirror).Str("host"));
        Assert.Equal(p0.X, At(f, mirror).X, 6);
        Assert.Equal(p0.Y, At(f, mirror).Y, 6);
        f.Run("host.flipSide", new JsonObject { ["ids"] = new JsonArray(mirror) });
        Assert.Equal("right", E(f, mirror).Str("hostFace"));
        Assert.True(At(f, mirror).Y < 0);
        f.Run("host.detach", new JsonObject { ["ids"] = new JsonArray(mirror) });
        Assert.Null(E(f, mirror).Str("host"));
        var p1 = At(f, mirror);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(0, 1) });
        Assert.Equal(p1, At(f, mirror));
        // A kitchen run is not hosted.
        var kitchen = (JsonObject)f.Run("furniture.kitchen", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0.5, ["y1"] = 1.3, ["x2"] = 3, ["y2"] = 1.3 })!;
        Assert.Null(E(f, (string)kitchen["id"]!).Str("host"));
    }

    [Fact]
    public void A_height_given_in_properties_becomes_its_mount_over_the_finished_floor()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var wc = Wc(f, 2);
        Assert.Equal(0, E(f, wc).Num("mount"), 6);
        f.Run("element.update", new JsonObject { ["id"] = wc, ["attrs"] = new JsonObject { ["offset"] = 0.1 } });
        Assert.Equal(0.1, E(f, wc).Num("mount"), 6);
        Assert.Equal(0.1, E(f, wc).Num("offset"), 6);
    }

    [Fact]
    public void The_ifc_says_what_a_piece_is_mounted_on_and_references_a_room_piece_in_its_space_and_reads_them_back()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var room = Room(f, 0, 0.2, 6, 4);
        var wc = Wc(f, 2);
        var table = (string)Place(f, new JsonObject { ["kind"] = "table", ["x"] = 3, ["y"] = 2, ["against"] = false })["id"]!;
        Assert.Equal(room, E(f, table).Str("host"));
        var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "furniture.ifc");
        var ifc = StepFile.Read(ms.ToArray());
        var mounted = ifc.OfType("IFCRELCONNECTSELEMENTS").Where(r => StepFile.Decode((string)r[2]!) == Hosts.MountedOn).ToList();
        Assert.Single(mounted);
        var inRoom = Assert.Single(ifc.OfType("IFCRELREFERENCEDINSPATIALSTRUCTURE"), r => StepFile.Decode((string)r[2]!) == "In room");
        var space = Assert.Single(ifc.OfType("IFCSPACE"));
        Assert.Equal(space.Id, ((StepRef)inRoom[5]!).Id);
        // Contained in the storey as before, not in the space.
        Assert.DoesNotContain(ifc.OfType("IFCRELCONTAINEDINSPATIALSTRUCTURE"), r => r[5] is StepRef s && s.Id == space.Id);
        var path = Path.Combine(Path.GetTempPath(), $"furniture-{Guid.NewGuid():N}.ifc");
        File.WriteAllBytes(path, ms.ToArray());
        try
        {
            var g = F();
            IfcImport.Run(g.Session, path, null, out _);
            Assert.Equal(wall, g.Model.Get(wc)!.Str("host"));
            Assert.Equal(room, g.Model.Get(table)!.Str("host"));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Center_on_host_puts_a_door_and_a_wall_hung_piece_in_the_middle_of_their_clear_span_a_T_junction_splitting_it()
    {
        var f = F();
        var wall = f.Wall(0, 0, 8, 0);
        f.Wall(3, 0, 3, 4);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 5 })!["id"]!;
        var wc = Wc(f, 1);
        var spans = HostFrames.ClearSpans(f.Model, f.Session.Catalog, E(f, wall), "left");
        Assert.Equal(2, spans.Count);
        Assert.True(spans[0].To < 3 && spans[1].From > 3, "the T-junction's faces split the wall");
        f.Run("host.center", new JsonObject { ["ids"] = new JsonArray(door, wc) });
        Assert.Equal((spans[1].From + spans[1].To) / 2, (double)Hosts.AlongOnHost(f.Model, f.Session.Catalog, E(f, door))!.Value.Along, 6);
        Assert.Equal((spans[0].From + spans[0].To) / 2, E(f, wc).Num("along"), 6);
        // The whole host's middle when asked; one undo step.
        f.Run("host.center", new JsonObject { ["ids"] = new JsonArray(wc), ["whole"] = true });
        Assert.Equal(4, E(f, wc).Num("along"), 6);
        Assert.Equal(4, At(f, wc).X, 6);
        f.Session.Undo();
        Assert.Equal((spans[0].From + spans[0].To) / 2, E(f, wc).Num("along"), 6);
        // host.move: along and height (a door's sill, a piece's mount) in one step.
        f.Run("host.move", new JsonObject { ["items"] = new JsonArray(new JsonObject { ["id"] = wc, ["along"] = 1.2, ["height"] = 0.05 }, new JsonObject { ["id"] = door, ["along"] = 6 }) });
        Assert.Equal(1.2, At(f, wc).X, 6);
        Assert.Equal(0.05, E(f, wc).Num("offset"), 6);
        Assert.Equal(6, (double)Hosts.AlongOnHost(f.Model, f.Session.Catalog, E(f, door))!.Value.Along, 6);
    }

    static JsonObject HostOf(Fixture f, string id) => (JsonObject)((JsonArray)f.Session.Query("host.of", new JsonObject { ["ids"] = new JsonArray(id) })!["items"]!)[0]!;
    static double Along(Fixture f, string id) => Hosts.AlongOnHost(f.Model, f.Session.Catalog, E(f, id))!.Value.Along;

    [Fact]
    public void A_stored_reference_survives_the_hosts_trim_and_a_kept_formula_follows_a_lengthened_wall()
    {
        var f = F();
        var wall = f.Wall(0, 0, 6, 0);
        var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = wall, ["along"] = 4 })!["id"]!;
        var width = Hosts.AlongOnHost(f.Model, f.Session.Catalog, E(f, door))!.Value.Width;
        // Measured from the wall's end to the door's end (its edge nearer that end): stored with the distance it has.
        f.Run("host.setRef", new JsonObject { ["ids"] = new JsonArray(door), ["along"] = new JsonObject { ["from"] = "end", ["to"] = "start" } });
        var d = 6 - (4 + width / 2);
        Assert.Equal(d, (double)HostOf(f, door)["ref"]!["along"]!["distance"]!, 6);
        // The wall trimmed at its end: the door keeps its distance from that end; without the reference it would stay at 4.
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["x1"] = 0, ["y1"] = 0, ["x2"] = 5.5, ["y2"] = 0 });
        Assert.Equal(5.5 - d - width / 2, Along(f, door), 6);
        var r = HostOf(f, door)["ref"]!;
        Assert.True((bool)r["stored"]!);
        Assert.Equal("end", (string)r["along"]!["from"]!);
        Assert.Equal(d, (double)r["along"]!["distance"]!, 6);
        // Moved by hand: its distance is measured again (and kept from then on).
        f.Run("architecture.moveOpening", new JsonObject { ["id"] = door, ["along"] = 2 });
        Assert.Equal(5.5 - (2 + width / 2), (double)HostOf(f, door)["ref"]!["along"]!["distance"]!, 6);

        // A kept formula: the wall's middle (measured from the start to the door's centre, the default), worked out again as the wall grows.
        var wall2 = f.Wall(0, 5, 6, 5);
        var win = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall2, ["along"] = 1.5 })!["id"]!;
        f.Run("host.setFormula", new JsonObject { ["id"] = win, ["field"] = "along", ["formula"] = "= host.length / 2", ["keep"] = true });
        Assert.Equal(3, Along(f, win), 6);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall2, ["x1"] = 0, ["y1"] = 5, ["x2"] = 8, ["y2"] = 5 });
        Assert.Equal(4, Along(f, win), 6);
        Assert.Equal("host.length / 2", (string)HostOf(f, win)["formulas"]!["along"]!);
        // Once, without keep: worked out and not stored.
        var win2 = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall2, ["along"] = 7 })!["id"]!;
        f.Run("host.setFormula", new JsonObject { ["id"] = win2, ["field"] = "along", ["formula"] = "host.length - 1", ["keep"] = false });
        Assert.Equal(7, Along(f, win2), 6);
        Assert.Null(HostOf(f, win2)["formulas"]);
        // A formula that does not read is refused, the window left where it was.
        Assert.ThrowsAny<Exception>(() => f.Run("host.setFormula", new JsonObject { ["id"] = win, ["field"] = "along", ["formula"] = "host.length / " }));
        Assert.Equal(4, Along(f, win), 6);
        // Taken off: the formula forgotten, the window where it is.
        f.Run("host.setFormula", new JsonObject { ["id"] = win, ["field"] = "along", ["formula"] = "" });
        Assert.Null(HostOf(f, win)["formulas"]);
        f.Session.Undo();
        Assert.Equal("host.length / 2", (string)HostOf(f, win)["formulas"]!["along"]!);
    }

    [Fact]
    public void The_host_sections_vertical_and_within_values_place_a_wall_hung_piece()
    {
        var f = F();
        f.Wall(0, 0, 6, 0);
        var wc = Wc(f, 2);
        var tall = Hosts.KindOf(f.Session.Catalog, f.Model, E(f, wc))!.Size(f.Model, E(f, wc)).Z;
        // Its top measured: 0.8 over the floor puts its bottom at 0.8 − its height.
        f.Run("host.setRef", new JsonObject { ["ids"] = new JsonArray(wc), ["vertical"] = new JsonObject { ["to"] = "top" } });
        f.Run("host.place", new JsonObject { ["id"] = wc, ["height"] = 0.8 });
        Assert.Equal(0.8 - tall, E(f, wc).Num("offset"), 6);
        Assert.Equal(0.8, (double)HostOf(f, wc)["ref"]!["vertical"]!["distance"]!, 6);
        // Along from the wall's centre to its start; off its face by 20 mm.
        f.Run("host.setRef", new JsonObject { ["ids"] = new JsonArray(wc), ["along"] = new JsonObject { ["from"] = "centre", ["to"] = "centre" } });
        f.Run("host.place", new JsonObject { ["id"] = wc, ["along"] = -1, ["offset"] = 0.02 });
        Assert.Equal(2, At(f, wc).X, 6);
        Assert.Equal(0.02, E(f, wc).Num("faceOffset"), 6);
    }
}
