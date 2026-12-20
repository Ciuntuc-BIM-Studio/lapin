using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A space layout turned in the project (<c>frame:</c>, docs/plan-space-layout.md §1.12): its grid stays square in its own
/// coordinates, the build places it by its origin and angle (or the project's UCS), the façade checks count the angle.
/// </summary>
public class SpaceLayoutFrameTests
{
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

        P: x@B [ y@2 [kitchen, living], y@2.40,4.80 [wc, hall, stair] ]
        E: x@B [ bed1, y@2.40,4.80 [bath, hall, stair] ]
        need living facade S
        """;

    static string Framed(string frame) => "frame: " + frame + "\n" + House;

    static JsonObject Build(Fixture f, string text) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = new JsonObject { ["openingDefaults"] = false } })!.AsObject();

    /// <summary>Each built wall by its key: its two ends in the plan.</summary>
    static Dictionary<string, (Vec2 A, Vec2 B)> WallsByKey(Fixture f) => f.Model.OfClass(IfcClass.Wall)
        .ToDictionary(w => (string)w.Attrs[LayoutBuild.Key]!["key"]!, w => (Walls.Start(w), Walls.End(w)));

    [Fact]
    public void The_frame_line_is_read_and_written_back()
    {
        var l = LayoutText.Parse(Framed("60, 0, 23.5"));
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        Assert.Equal(new LayoutFrame(false, 60, 0, 23.5, 1), l.Frame);
        var text = LayoutText.Write(l);
        Assert.StartsWith("frame: 60, 0, 23.5\n", text);
        Assert.Equal(text, LayoutText.Write(LayoutText.Parse(text)));
        Assert.True(LayoutText.Parse(Framed("ucs")).Frame!.Ucs);
        Assert.Equal(0, LayoutText.Parse(Framed("12.5, -3")).Frame!.Angle);
        Assert.Equal(-30, LayoutText.Parse(Framed("0, 0, -30°")).Frame!.Angle);
        // The blocks an editor writes keep it too.
        var plan = LayoutPlan.Of(l);
        Assert.StartsWith("frame: 60, 0, 23.5\n", LayoutText.WriteBlocks(l, plan));
    }

    [Fact]
    public void A_bad_frame_is_said()
    {
        Assert.Contains(LayoutText.Parse(Framed("north")).Errors, d => d.Message.Contains("frame: is the project's UCS"));
        Assert.Contains(LayoutText.Parse(Framed("1, 2, 3, 4")).Errors, d => d.Line == 1);
        Assert.Contains(LayoutText.Parse("frame: ucs\n" + Framed("ucs")).Errors, d => d.Message.Contains("One frame"));
    }

    [Fact]
    public void A_turned_layout_builds_the_same_house_turned_and_moved()
    {
        var plain = new Fixture(new ArchitectureModule());
        var p = Build(plain, House);
        var turned = new Fixture(new ArchitectureModule());
        var t = Build(turned, Framed("60, 10, 30"));
        var place = new LayoutFrames.Placed(60, 10, 30);

        // Every wall where the plain one is, placed by the frame.
        var (a, b) = (WallsByKey(plain), WallsByKey(turned));
        Assert.Equal(a.Keys.OrderBy(k => k), b.Keys.OrderBy(k => k));
        foreach (var (key, (s, e)) in a)
        {
            var (ts, te) = b[key];
            Assert.True((place.Place(s.X, s.Y) - ts).Length < 1e-6, $"{key} starts at {ts}, not {place.Place(s.X, s.Y)}");
            Assert.True((place.Place(e.X, e.Y) - te).Length < 1e-6, $"{key} ends at {te}, not {place.Place(e.X, e.Y)}");
        }
        // The same rooms with the same net areas; the same floors.
        foreach (var x in p["areas"]!.AsArray())
        {
            var y = t["areas"]!.AsArray().Single(z => (string?)z!["storey"] == (string?)x!["storey"] && (string?)z!["space"] == (string?)x["space"]);
            Assert.True(Math.Abs((double)x!["net"]! - (double)y!["net"]!) <= 0.0015, $"{x["space"]}: {x["net"]} and {y["net"]}");   // the report rounds to 0.001 m²
        }
        Assert.Equal(plain.Model.OfClass(IfcClass.Slab).Count(), turned.Model.OfClass(IfcClass.Slab).Count());
        Assert.Equal(Slabs.Contour(plain.Model.OfClass(IfcClass.Slab).First()).Select(q => place.Place(q.X, q.Y)).Sum(q => q.X + q.Y),
            Slabs.Contour(turned.Model.OfClass(IfcClass.Slab).First()).Sum(q => q.X + q.Y), 4);
        // The stair turned with it, where the plain one is.
        var (ps, ts2) = (plain.Model.OfClass(IfcClass.Stair).Single(), turned.Model.OfClass(IfcClass.Stair).Single());
        var (pa, ta) = (Args.PointOf(ps.Attrs["at"]), Args.PointOf(ts2.Attrs["at"]));
        var at = place.Place(pa.X, pa.Y);
        Assert.Equal(at.X, ta.X, 5);
        Assert.Equal(at.Y, ta.Y, 5);
        Assert.Equal(((ps.Num("rotation") + 30) % 360 + 360) % 360, ts2.Num("rotation"), 6);
    }

    [Fact]
    public void A_layout_on_the_ucs_follows_the_project_s_ucs()
    {
        var given = new Fixture(new ArchitectureModule());
        Build(given, Framed("5, -2, 40"));
        var ucs = new Fixture(new ArchitectureModule());
        ucs.Run("project.location", new JsonObject { ["ucs"] = new JsonObject { ["x"] = 5, ["y"] = -2, ["angle"] = 40 } });
        Build(ucs, Framed("ucs"));
        var (a, b) = (WallsByKey(given), WallsByKey(ucs));
        foreach (var (key, (s, e)) in a)
        {
            Assert.True((b[key].A - s).Length < 1e-6 && (b[key].B - e).Length < 1e-6, key);
        }
        var read = ucs.Session.Query("architecture.readLayout", new JsonObject { ["text"] = Framed("ucs") })!.AsObject();
        Assert.Equal(40, (double)read["frame"]!["angle"]!, 9);
        Assert.True((bool)read["frame"]!["ucs"]!);
        // With no UCS in the project the layout lies on its axes.
        var none = new Fixture(new ArchitectureModule());
        var r2 = none.Session.Query("architecture.readLayout", new JsonObject { ["text"] = Framed("ucs") })!.AsObject();
        Assert.Equal(0, (double)r2["frame"]!["angle"]!, 9);
        Assert.Null(none.Session.Query("architecture.readLayout", new JsonObject { ["text"] = House })!["frame"]);
    }

    [Fact]
    public void The_facade_checks_count_the_layout_s_turn()
    {
        // The living room's outer sides face west and north on the grid: not south.
        var f = new Fixture(new ArchitectureModule());
        bool Facing(string text) => f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text, ["north"] = 0 })!["checks"]!.AsArray()
            .Single(c => (string?)c!["kind"] == NeedKinds.Facade)!["ok"]!.GetValue<bool>();
        Assert.False(Facing(House));
        // Turned a quarter anticlockwise, its west side faces south.
        Assert.True(Facing(Framed("0, 0, 90")));
        // The same by true north: a project turned the other way.
        Assert.True(f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = House, ["north"] = -90 })!["checks"]!.AsArray()
            .Single(c => (string?)c!["kind"] == NeedKinds.Facade)!["ok"]!.GetValue<bool>());
        Assert.Equal(-90, LayoutFrames.NorthInGrid(0, new LayoutFrames.Placed(0, 0, 90)), 9);
    }

    [Fact]
    public void The_openings_name_the_facades_a_turned_layout_faces()
    {
        // A window asked on the south façade of the living room: on the grid it has none; turned a quarter, its west side is.
        var rules = new JsonObject
        {
            ["openingDefaults"] = false,
            ["openings"] = new JsonObject { ["living"] = new JsonArray(new JsonObject { ["kind"] = "window", ["facade"] = "S" }) },
        };
        var f = new Fixture(new ArchitectureModule());
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = Framed("0, 0, 90"), ["rules"] = rules });
        var window = Assert.Single(f.Model.OfClass(IfcClass.Window));
        var wall = Openings.WallOf(f.Model, Openings.OpeningOf(f.Model, window.Id)!.Id)!;
        // The layout's west side (x = 0, y 3.60 to 7.80) turned a quarter: y = 0, x from −3.60 to −7.80.
        Assert.Equal(0, Walls.Start(wall).Y, 6);
        Assert.Equal(0, Walls.End(wall).Y, 6);
    }
}
