using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 381 (decisions 1177–1178): 3D paths (points in space, or model edges joined end to end), Follow Me with a
/// ready-made profile or a custom sketch along them, the section kept upright, and the path hidden while the solid says so.
/// </summary>
public class StudioSweepPathTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static JsonArray Edge(JsonArray a, JsonArray b) => [a, b];
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static string Id(JsonNode? r, string key = "id") => (string)r![key]!;

    /// <summary>A 0.2 × 0.1 rectangle centred on the path (u across, v up).</summary>
    static JsonObject Rect(double w = 0.2, double h = 0.1) => new()
    {
        ["name"] = "Flat bar",
        ["rings"] = new JsonArray(new JsonArray(new JsonArray(-w / 2, -h / 2), new JsonArray(w / 2, -h / 2), new JsonArray(w / 2, h / 2), new JsonArray(-w / 2, h / 2))),
    };

    [Fact]
    public void Edges_picked_in_any_order_and_either_way_join_into_one_3D_path_and_a_broken_chain_is_refused()
    {
        var f = F();
        // Three edges of an L climbing a corner, given out of order and the middle one reversed.
        var r = f.Run("studio.path3d", new JsonObject
        {
            ["edges"] = new JsonArray(Edge(J3(4, 0, 0), J3(4, 3, 0)), Edge(J3(4, 3, 2), J3(4, 3, 0)), Edge(J3(0, 0, 0), J3(4, 0, 0))),
        })!;
        var path = f.Model.Get(Id(r))!;
        Assert.Equal(StudioModule.Path3DClass, path.Class);
        var line = StudioModule.Path3DLine(path);
        Assert.Equal(4, line.Count);
        var length = line.Zip(line.Skip(1), (a, b) => (b - a).Length).Sum();
        Assert.Equal(9, length, 9);
        // Seen in 3D as its line, in plan as its shadow.
        var g = f.Session.Geometry(path.Id)!;
        Assert.Single(g.Lines!);
        Assert.Equal(4, g.Lines![0].Count);
        Assert.Throws<CommandException>(() => f.Run("studio.path3d", new JsonObject { ["edges"] = new JsonArray(Edge(J3(0, 0, 0), J3(1, 0, 0)), Edge(J3(5, 5, 5), J3(6, 5, 5))) }));
        // A smooth path through four points passes through them.
        var s = f.Model.Get(Id(f.Run("studio.path3d", new JsonObject { ["points"] = new JsonArray(J3(0, 0, 0), J3(2, 1, 1), J3(4, 0, 2), J3(6, 1, 3)), ["smooth"] = true })))!;
        var curve = StudioModule.Path3DLine(s);
        Assert.True(curve.Count > 10);
        Assert.Contains(curve, p => (p - new Vec3(2, 1, 1)).Length < 1e-6);
        Assert.True((curve[^1] - new Vec3(6, 1, 3)).Length < 1e-9);
        // In IFC: an annotation with its 3D curve, never a building element.
        var file = Path.Combine(Path.GetTempPath(), $"path3d-{Guid.NewGuid():N}.ifc");
        try
        {
            Lapin.Ifc.IfcExport.Write(f.Session, file);
            var text = File.ReadAllText(file);
            Assert.Contains("IFCANNOTATION", text);
            Assert.Contains("3DPath", text);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void A_ready_made_profile_swept_along_edges_round_a_corner_and_up()
    {
        var f = F();
        // 4 m along x, then 3 m straight up: the bar's mitred elbow keeps its volume, the section's area times the centre line.
        var r = f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = Rect(),
            ["path"] = new JsonObject { ["edges"] = new JsonArray(Edge(J3(0, 0, 0), J3(4, 0, 0)), Edge(J3(4, 0, 0), J3(4, 0, 3))) },
        })!;
        var id = Id(r);
        var e = f.Model.Get(id)!;
        Assert.Equal("followMe", e.Str("operation"));
        Assert.Equal(StudioModule.Path3DClass, f.Model.Get(Id(r, "pathId"))!.Class);
        Assert.Equal(0.2 * 0.1 * 7, Vol(f, id), 6);
        var b = f.Bounds(id);
        // Placed square to the path's start: 0.2 across (y), 0.1 high (z), the path on its middle.
        Assert.Equal(-0.1, b.Min.Y, 6); Assert.Equal(0.1, b.Max.Y, 6);
        Assert.Equal(-0.05, b.Min.Z, 6); Assert.Equal(3, b.Max.Z, 6);
        Assert.Equal(4.05, b.Max.X, 6);
    }

    [Fact]
    public void Kept_upright_the_section_does_not_roll_where_a_path_bends_and_climbs()
    {
        var f = F();
        // 4 m along x, then along y climbing 2 m: carried round the bend the section rolls; kept upright, its width stays level.
        double EndRise(bool upright)
        {
            var path = Id(f.Run("studio.path3d", new JsonObject { ["points"] = new JsonArray(J3(0, 0, 0), J3(4, 0, 0), J3(4, 4, 2)) }));
            var id = Id(f.Run("studio.followMe", new JsonObject { ["profile"] = Rect(0.4, 0.1), ["path"] = new JsonObject { ["id"] = path }, ["upright"] = upright }));
            var ends = f.Session.Geometry(id)!.Parts.SelectMany(p => p.Solid.Vertices).Where(v => v.Y > 3.8).ToList();
            return ends.Max(v => v.Z) - ends.Min(v => v.Z);
        }
        // Level width: only the 0.1 height tilts with the climb, 0.1 × cos(atan(0.5)) = 0.0894.
        Assert.Equal(0.1 * 2 / Math.Sqrt(5), EndRise(true), 4);
        Assert.True(EndRise(false) > 0.15);
    }

    [Fact]
    public void A_custom_sketch_swept_up_a_3D_path_and_the_path_hidden_then_shown()
    {
        var f = F();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        // A 1 × 0.5 rectangle drafted on the plan, swept 3 m straight up from its corner: a 1.5 m³ block.
        var sketch = (string)f.Run("drafting.draw", new JsonObject
        {
            ["viewId"] = plan,
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(new JsonArray(0, 0), new JsonArray(1, 0), new JsonArray(1, 0.5), new JsonArray(0, 0.5)), ["closed"] = true },
        })!["ids"]![0]!;
        var r = f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["sketchId"] = sketch },
            ["path"] = new JsonObject { ["points"] = new JsonArray(J3(0, 0, 0), J3(0, 0, 3)) },
            ["hidePath"] = true,
        })!;
        var id = Id(r);
        var pathId = Id(r, "pathId");
        Assert.Equal(1.5, Vol(f, id), 6);
        // Hidden: not drawn in 3D (nor in plan), but still what the solid follows and what the 3D view shows while it is selected.
        Assert.True(f.Model.Get(id)!.Bool("hidePath"));
        Assert.True(f.Model.Get(pathId)!.Bool(StudioModule.HiddenKey));
        Assert.Empty(f.Session.Geometry(pathId)!.Lines ?? []);
        var shown = f.Session.Query("studio.sweepPath", new JsonObject { ["id"] = id })!;
        Assert.Equal(2, shown["points"]!.AsArray().Count);
        f.Run("studio.hidePath", new JsonObject { ["id"] = id, ["hide"] = false });
        Assert.False(f.Model.Get(pathId)!.Bool(StudioModule.HiddenKey));
        Assert.Single(f.Session.Geometry(pathId)!.Lines!);
        f.Session.Undo();
        Assert.True(f.Model.Get(pathId)!.Bool(StudioModule.HiddenKey));

        // A drafted path hidden is left out of the plan's drawing too.
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "line", ["a"] = new JsonArray(5, 0), ["b"] = new JsonArray(9, 0) } })!["ids"]![0]!;
        var bar = Id(f.Run("studio.followMe", new JsonObject { ["profile"] = Rect(), ["path"] = new JsonObject { ["id"] = line } }));
        Assert.Equal(0.2 * 0.1 * 4, Vol(f, bar), 6);
        f.Run("studio.hidePath", new JsonObject { ["id"] = bar, ["hide"] = true });
        Assert.True(f.Model.Get(line)!.Bool(StudioModule.HiddenKey));
        Assert.DoesNotContain(Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks, mk => mk.Owner == line);
        Assert.Contains(Views.Render(f.Session.Reader, Views.Find(f.Model, plan)!).Marks, mk => mk.Owner == sketch);
    }

    [Fact]
    public void A_ready_made_profile_on_a_3D_path_moves_and_copies_with_its_path()
    {
        var f = F();
        var r = f.Run("studio.followMe", new JsonObject { ["profile"] = Rect(), ["path"] = new JsonObject { ["points"] = new JsonArray(J3(0, 0, 1), J3(5, 0, 1)) } })!;
        var (id, path) = (Id(r), Id(r, "pathId"));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(0, 2) });
        Assert.Equal(new Vec3(0, 2, 1), StudioModule.Path3DLine(f.Model.Get(path)!)[0]);
        Assert.Equal(1.9, f.Bounds(id).Min.Y, 6);
        var copy = (string)f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "copy", ["by"] = new JsonArray(0, 3) })!["ids"]!.AsArray().Select(x => (string)x!).First(x => f.Model.Get(x)!.Str("operation") == "followMe");
        var copied = f.Model.Get(copy)!;
        Assert.NotEqual(path, copied.Str("guide"));
        Assert.Equal(new Vec3(0, 5, 1), StudioModule.Path3DLine(f.Model.Get(copied.Str("guide")!)!)[0]);
        // Deleted, its path goes with it.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
        Assert.Null(f.Model.Get(path));
    }

    [Fact]
    public void A_steel_section_of_the_library_swept_along_a_line()
    {
        var f = F();
        var name = Lapin.Platform.ProfileLibraries.BuiltInProfiles.All.First(p => p.Name.StartsWith("IPE 200")).Name;
        var r = f.Run("studio.followMe", new JsonObject
        {
            ["profile"] = new JsonObject { ["section"] = name },
            ["path"] = new JsonObject { ["points"] = new JsonArray(J3(0, 0, 0), J3(0, 0, 4)) },
        })!;
        var e = f.Model.Get(Id(r))!;
        Assert.Equal(name, (string)e.Attrs[StudioModule.LibraryKey]!["name"]!);
        // An IPE 200 is 28.5 cm² (with its root radii): 4 m of it.
        Assert.Equal(28.48e-4 * 4, Vol(f, e.Id), 4);
    }
}
