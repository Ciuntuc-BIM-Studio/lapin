using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 620 (Olnei_Portela): a room's dimensions measured to the walls' faces, as before, or to the room's finished faces
/// (its walls' finish at the floor taken in, as its area is), a room without a finish keeping the walls' faces. The strings stay
/// held on the walls, so they follow them, and are made again with the finish when generated dimensions are kept up to date.
/// </summary>
public class RoomDimensionFinishTests
{
    static Fixture New() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());
    static string Plan(Fixture f) => "plan:" + f.Storey;

    /// <summary>20 cm walls on axes 10 cm out of a 5 × 4 m rectangle: a room of 5 × 4 m between their faces.</summary>
    static (Fixture F, string Room, string[] Walls) Box()
    {
        var f = New();
        var type = f.Type("Core 20", ("Brick", 0.2, true));
        string[] walls = [f.Wall(-0.1, -0.1, 5.1, -0.1, type), f.Wall(5.1, -0.1, 5.1, 4.1, type), f.Wall(5.1, 4.1, -0.1, 4.1, type), f.Wall(-0.1, 4.1, -0.1, -0.1, type)];
        var room = (string)f.Run("architecture.addRoom", new JsonObject { ["storeyId"] = f.Storey, ["x"] = 2.5, ["y"] = 2 })!["id"]!;
        return (f, room, walls);
    }

    /// <summary>A finish whose walls are 1.5 cm at the floor: tile adhesive 5 mm and tiles 10 mm.</summary>
    static string Tiled(Fixture f, double tiles = 0.01) => (string)f.Run("architecture.createRoomFinishType", new JsonObject
    {
        ["spec"] = new RoomFinishSpec("Bath",
            Floor: [new("Ceramic tiles", 0.01)],
            Walls: [new("Tile adhesive", 0.005), new("Ceramic tiles", tiles)],
            Ceiling: null).ToJson(),
    })!["id"]!;

    static void Finish(Fixture f, string room, string type) => f.Run("architecture.applyRoomFinish", new JsonObject { ["roomId"] = room, ["typeId"] = type });

    static JsonObject Rules(string measureTo, bool more = false)
    {
        var o = new JsonObject { ["measureTo"] = measureTo, ["roomDedupe"] = false };
        if (more) { o["roomChains"] = true; o["roomChainEnds"] = true; }
        return o;
    }

    static void Dimension(Fixture f, string measureTo, bool more = false) =>
        f.Run("drafting.dimensionRooms", new JsonObject { ["viewId"] = Plan(f), ["settings"] = Rules(measureTo, more) });

    /// <summary>The room strings of the plan, as drawn: their points and values.</summary>
    static List<(Entity Dim, List<Vec2> Pts, List<double> Values)> Strings(Fixture f)
    {
        var drawing = Views.Generate(f.Session.Reader, Views.Find(f.Model, Plan(f))!).Drawing!;
        return f.Model.OfClass(IfcClass.Annotation).Where(d => d.PredefinedType == "DIMENSION" && d.Str(RoomDimensions.RoomKey) != null)
            .Select(d => { var pts = Dimensions.Points(f.Model, "plan", d, drawing).Pts; return (d, pts, Dimensions.Values(d, pts)); }).ToList();
    }

    /// <summary>The lengths the room's strings say, along x and along y.</summary>
    static (List<double> X, List<double> Y) Lengths(Fixture f)
    {
        var all = Strings(f);
        List<double> Of(Func<Vec2, double> along) => all.Where(s => Math.Abs(along(s.Pts[^1] - s.Pts[0])) > 0.5).Select(s => Math.Round(s.Values.Sum(), 4)).Order().ToList();
        return (Of(v => v.X), Of(v => v.Y));
    }

    [Fact]
    public void A_finished_room_measured_to_its_finishes_says_3_97_by_4_97_and_to_the_walls_4_by_5()
    {
        var (f, room, _) = Box();
        Finish(f, room, Tiled(f));
        Dimension(f, "faces");
        var (x, y) = Lengths(f);
        Assert.Equal([5.0, 5.0], x);
        Assert.Equal([4.0, 4.0], y);

        Dimension(f, "finishes");
        Assert.Equal(4, Strings(f).Count);
        (x, y) = Lengths(f);
        Assert.Equal([4.97, 4.97], x);
        Assert.Equal([3.97, 3.97], y);
        // Every point held on a wall; the south string's ends on the finished corners.
        var strings = Strings(f);
        Assert.All(strings, s => Assert.All(s.Dim.Attrs["refs"]!.AsArray(), r => Assert.NotNull(r)));
        var south = strings.Single(s => s.Pts.All(p => p.Y < 0.1)).Pts.OrderBy(p => p.X).ToList();
        Assert.True((south[0] - new Vec2(0.015, 0.015)).Length < 1e-6, $"{south[0]}");
        Assert.True((south[^1] - new Vec2(4.985, 0.015)).Length < 1e-6, $"{south[^1]}");
    }

    [Fact]
    public void A_room_without_a_finish_is_measured_to_its_walls_either_way()
    {
        var (f, _, _) = Box();
        Dimension(f, "finishes");
        var (x, y) = Lengths(f);
        Assert.Equal([5.0, 5.0], x);
        Assert.Equal([4.0, 4.0], y);
        Assert.All(Strings(f), s => Assert.All(s.Dim.Attrs["refs"]!.AsArray(), r => Assert.Null(r!["off"])));
    }

    [Fact]
    public void The_finished_strings_follow_a_wall_moved()
    {
        var (f, room, walls) = Box();
        Finish(f, room, Tiled(f));
        Dimension(f, "finishes");
        f.Run("architecture.updateWall", new JsonObject { ["id"] = walls[1], ["x1"] = 6.1, ["y1"] = -0.1, ["x2"] = 6.1, ["y2"] = 4.1 });
        var (x, _) = Lengths(f);
        Assert.Equal([5.97, 5.97], x);
        // A wall of another type: the strings kept say what strings made again say, 3 cm in from the walls' faces.
        var thick = f.Type("Core 30", ("Brick", 0.3, true));
        f.Run("architecture.updateWall", new JsonObject { ["id"] = walls[3], ["typeId"] = thick });
        var followed = Lengths(f).X;
        Dimension(f, "finishes");
        Assert.Equal(Lengths(f).X, followed);
        Dimension(f, "faces");
        Assert.Equal(followed.Select(v => Math.Round(v + 0.03, 4)), Lengths(f).X);
    }

    [Fact]
    public void Kept_up_to_date_the_strings_follow_the_finish_changed_or_taken_off()
    {
        var (f, room, _) = Box();
        var type = Tiled(f);
        Finish(f, room, type);
        f.Run("drafting.setDimensionRules", new JsonObject { [DimensionRules.LiveKey] = true });
        Dimension(f, "finishes");
        Assert.Equal([4.97, 4.97], Lengths(f).X);
        // Tiles 2.5 cm: the walls' finish 3 cm.
        var spec = RoomFinishes.SpecOf(f.Model, f.Model.Get(type)!)! with { Walls = [new FinishLayer("Tile adhesive", 0.005), new FinishLayer("Ceramic tiles", 0.025)] };
        f.Run("architecture.updateRoomFinishType", new JsonObject { ["id"] = type, ["spec"] = spec.ToJson() });
        Assert.Equal([4.94, 4.94], Lengths(f).X);
        Assert.Equal([3.94, 3.94], Lengths(f).Y);
        Assert.Equal(4, Strings(f).Count);
        // Taken off: to the walls again.
        f.Run("architecture.removeRoomFinish", new JsonObject { ["roomId"] = room });
        Assert.Equal([5.0, 5.0], Lengths(f).X);
        Assert.Equal(4, Strings(f).Count);
        // Laid again: to the finish.
        Finish(f, room, type);
        Assert.Equal([4.94, 4.94], Lengths(f).X);
    }

    [Fact]
    public void Through_the_exterior_walls_the_wall_and_its_finish_are_the_end_segments()
    {
        var (f, room, _) = Box();
        Finish(f, room, Tiled(f));
        Dimension(f, "finishes", more: true);
        var south = Strings(f).Single(s => s.Pts.All(p => p.Y < 0.1));
        Assert.Equal([0.215, 4.97, 0.215], south.Values.Select(v => Math.Round(v, 4)));
        Assert.All(south.Dim.Attrs["refs"]!.AsArray(), r => Assert.NotNull(r));
    }

    [Fact]
    public void Measure_to_is_saved_with_the_room_rules_and_older_projects_read_the_walls_faces()
    {
        var (f, _, _) = Box();
        var rules = f.Session.Query("drafting.dimensionRules", new JsonObject())!;
        Assert.Equal("faces", (string?)rules["rooms"]!["measureTo"]);
        Assert.Equal("faces", (string?)rules["defaults"]!["rooms"]!["measureTo"]);
        // Rules saved before forum topic 620 have no measure to for rooms: the walls' faces.
        var saved = f.Model.Entities.Select(e =>
        {
            if (e.Class != IfcClass.Project) return e;
            var a = e.CloneAttrs();
            a[DimensionRules.Key] = new JsonObject { ["rooms"] = new JsonObject { ["offset"] = 6, ["roomChains"] = true } };
            return e.With(attrs: a);
        }).ToList();
        f.Session.Load(saved, f.Model.Relations.ToList(), null);
        Assert.Equal("faces", DimensionRules.Rooms(f.Model).MeasureTo);
        Assert.Equal(6, DimensionRules.Rooms(f.Model).Offset);

        f.Run("drafting.setDimensionRules", new JsonObject { ["rooms"] = new JsonObject { ["measureTo"] = "finishes" } });
        Assert.Equal("finishes", (string?)f.Session.Query("drafting.dimensionRules", new JsonObject())!["rooms"]!["measureTo"]);
        Assert.Equal("finishes", DimensionRules.Rooms(f.Model).MeasureTo);
        // The exterior rules keep their own.
        Assert.Equal("faces", DimensionRules.Exterior(f.Model).MeasureTo);
        Assert.Throws<CommandException>(() => f.Run("drafting.setDimensionRules", new JsonObject { ["rooms"] = new JsonObject { ["measureTo"] = "core" } }));
        Assert.Throws<CommandException>(() => f.Run("drafting.setDimensionRules", new JsonObject { ["exterior"] = new JsonObject { ["measureTo"] = "finishes" } }));
        // Undone: back to the walls' faces.
        f.Session.Undo();
        Assert.Equal("faces", DimensionRules.Rooms(f.Model).MeasureTo);
    }
}
