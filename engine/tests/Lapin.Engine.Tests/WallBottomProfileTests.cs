using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall's own bottom (forum topic 407, Leo9idas; decision 1562): <c>bottomProfile</c> as its top's, a stepped foundation or a
/// wall on sloping ground; the body the region between its bottom and its top, its openings cut, its quantities, IFC there and
/// back; flat by default; the top kept 50 mm over it; drawn on the profile's board with the storey's level and the base labelled.
/// </summary>
public class WallBottomProfileTests
{
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonArray P(params double[] uv) => new([.. Enumerable.Range(0, uv.Length / 2).Select(i => (JsonNode)new JsonArray(uv[2 * i], uv[2 * i + 1]))]);
    static double NetVolume(Fixture f, string id) =>
        f.Session.Quantities(id).First(x => x.Name == "Qto_WallBaseQuantities").Quantities.Single(x => x.Name == "NetVolume").Value;

    [Fact]
    public void A_stepped_bottom_takes_the_wall_down_and_up_its_base_height_and_openings_kept_and_flat_again()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var plain = Vol(f, wall);
        var plainQ = NetVolume(f, wall);
        // 0.5 m under the base for the first 3 m, 0.4 over it for the last 2 m (a stepped foundation).
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, -0.5, 3, -0.5, 3, 0, 4, 0, 4, 0.4, 6, 0.4) });
        Assert.Equal("Wall profile", f.Session.History.UndoLabel);
        var (min, max) = f.Bounds(wall);
        Assert.Equal(-0.5, min.Z, 3);
        Assert.Equal(3, max.Z, 6);
        Assert.Equal(plain * (18 + 1.5 - 0.8) / 18, Vol(f, wall), 2);
        // The quantities are the body's.
        Assert.Equal(plainQ * (18 + 1.5 - 0.8) / 18, NetVolume(f, wall), 2);
        // Only the body changes: its base and height stay; the top untouched (no top given).
        var w = f.Model.Get(wall)!;
        Assert.Equal(0, w.Num("baseOffset"), 9);
        Assert.Null(w.Attrs[WallTops.TopProfileKey]);
        // A window still cuts it.
        var before = Vol(f, wall);
        f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 1.5 });
        Assert.True(Vol(f, wall) < before - 0.05);
        // A top given with it keeps the bottom; the top 50 mm over the bottom everywhere, else refused, nothing changed.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["top"] = P(0, 3, 6, 2) });
        Assert.NotNull(f.Model.Get(wall)!.Attrs[WallBottoms.BottomProfileKey]);
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, 0, 6, 1.98) }));
        Assert.ThrowsAny<Exception>(() => f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, 0, 4, 0, 2, 0) }));
        Assert.Equal(-0.5, f.Bounds(wall).Min.Z, 3);
        // Flat on the base again: no bottom of its own kept.
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, 0, 6, 0) });
        Assert.Null(f.Model.Get(wall)!.Attrs[WallBottoms.BottomProfileKey]);
        Assert.Equal(0, f.Bounds(wall).Min.Z, 3);
        f.Session.Undo();
        Assert.Equal(-0.5, f.Bounds(wall).Min.Z, 3);
    }

    [Fact]
    public void The_clearance_between_a_top_and_a_bottom_reads_both_sides_of_a_step()
    {
        List<(double, double)> top = [(0, 3), (6, 3)];
        Assert.Equal(3.5, BodySampler.Clearance(top, [(0, -0.5), (6, -0.5)]), 9);
        // A step in the bottom up to 2.9 at u 3: its higher side counts.
        Assert.Equal(0.1, BodySampler.Clearance(top, [(0, 0), (3, 0), (3, 2.9), (6, 2.9)]), 9);
        // A step down in the top at u 2 over a slope: its lower side counts there.
        Assert.Equal(0.5, BodySampler.Clearance([(0, 3), (2, 3), (2, 1), (6, 3)], [(0, 0.5), (6, 0.5)]), 9);
    }

    [Fact]
    public void A_wall_reversed_keeps_its_bottom_where_it_was()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, -0.5, 2, -0.5, 2, 0, 6, 0) });
        var vol = Vol(f, wall);
        f.Run("architecture.reverseWall", new JsonObject { ["ids"] = new JsonArray(wall) });
        var bottom = f.Model.Get(wall)!.Attrs[WallBottoms.BottomProfileKey]!.AsArray().Select(q => ((double)q![0]!, (double)q[1]!)).ToList();
        Assert.Equal((0.0, 0.0), bottom[0]);
        Assert.Equal((6.0, -0.5), bottom[^1]);
        Assert.Equal(vol, Vol(f, wall), 4);
    }

    [Fact]
    public void A_wall_with_its_own_bottom_goes_to_IFC_and_comes_back_the_same_native_wall()
    {
        var f = new Fixture(new ArchitectureModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        f.Run("architecture.setWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, -0.6, 6, 0) });
        var vol = Vol(f, wall);
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "x.ifc", new IfcExportOptions());
        var ifc = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("'bottomProfile'", ifc);
        var path = Path.Combine(Path.GetTempPath(), $"wall-bottom-{Guid.NewGuid():N}.ifc");
        File.WriteAllText(path, ifc);
        try
        {
            var g = new Fixture(new ArchitectureModule());
            var r = IfcImport.Run(g.Session, path, null, out _);
            Assert.Equal(0, r.References);
            var back = g.Model.OfClass(IfcClass.Wall).Single();
            Assert.Null(back.Attrs["reference"]);
            Assert.NotNull(back.Attrs[WallBottoms.BottomProfileKey]);
            Assert.Equal(-0.6, g.Bounds(back.Id).Min.Z, 3);
            Assert.Equal(vol, Vol(g, back.Id), 3);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void The_profile_board_draws_the_bottom_the_level_and_the_base_labelled_and_finishes_the_bottom_drawn()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        f.Run("architecture.updateWall", new JsonObject { ["id"] = wall, ["baseOffset"] = -0.3 });
        var r = f.Run("studio.editWallProfile", new JsonObject { ["id"] = wall })!;
        var view = (string)r["viewId"]!;
        var ids = r["ids"]!.AsArray().Select(x => (string)x!).ToList();
        // The top, then the bottom flat on the base, both drawn lines; the base, the ends and the level as construction lines.
        var bottom = Assert.IsType<Polyline>(Drafts.ShapeOf(f.Model.Get(ids[1])!));
        Assert.All(bottom.Pts, p => Assert.Equal(0, p.Y, 9));
        var guides = Drafts.On(f.Model, view).Where(d => d.Str("role") == "draft").Select(d => Drafts.ShapeOf(d)).OfType<Line>().ToList();
        Assert.Contains(guides, l => Math.Abs(l.A.Y - 0.3) < 1e-9 && Math.Abs(l.B.Y - 0.3) < 1e-9);
        var labels = f.Model.OfClass(IfcClass.Annotation).Where(t => t.PredefinedType == "TEXT" && t.Str("viewId") == view).Select(t => t.Str("text")).ToList();
        Assert.Contains("Wall base −300 mm", labels);
        Assert.Contains(labels, t => t!.StartsWith("Level: "));
        // Finished untouched: nothing written.
        var board = f.Session.Query("studio.profileBoard", new JsonObject { ["viewId"] = view })!;
        Assert.Equal(2, board["bottom"]!.AsArray().Count);
        // The bottom stepped down 0.5 m for its first 2 m; finished: the wall's own bottom, one step, the board and its labels gone.
        f.Run("studio.setBoardShapes", new JsonObject
        {
            ["viewId"] = view,
            ["shapes"] = new JsonArray(new Polyline([new Vec2(0, 3), new Vec2(6, 3)], false).ToJson(), new Polyline([new Vec2(0, -0.5), new Vec2(2, -0.5), new Vec2(2, 0), new Vec2(6, 0)], false).ToJson()),
        });
        f.Run("studio.finishWallProfile", new JsonObject { ["viewId"] = view });
        var w = f.Model.Get(wall)!;
        Assert.Null(w.Attrs[WallTops.TopProfileKey]);
        Assert.Equal(4, w.Attrs[WallBottoms.BottomProfileKey]!.AsArray().Count);
        Assert.Equal(-0.8, f.Bounds(wall).Min.Z, 3);
        Assert.Null(f.Model.Get(view));
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Annotation), t => t.Str("viewId") == view);
        // Opened again: the bottom as it is now; drawn crossing the top, refused, the board kept.
        var again = (string)f.Run("studio.editWallProfile", new JsonObject { ["id"] = wall })!["viewId"]!;
        f.Run("studio.setBoardShapes", new JsonObject
        {
            ["viewId"] = again,
            ["shapes"] = new JsonArray(new Polyline([new Vec2(0, 3), new Vec2(6, 3)], false).ToJson(), new Polyline([new Vec2(0, 0), new Vec2(6, 3.2)], false).ToJson()),
        });
        Assert.ThrowsAny<Exception>(() => f.Run("studio.finishWallProfile", new JsonObject { ["viewId"] = again }));
        Assert.NotNull(f.Model.Get(again));
    }

    [Fact]
    public void A_bottom_previewed_builds_the_wall_as_it_would_be_without_changing_it()
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0, height: 3);
        var revision = f.Session.Model.Revision;
        var r = (JsonObject)f.Session.Query("architecture.previewWallProfile", new JsonObject { ["id"] = wall, ["bottom"] = P(0, -1, 6, 0) })!;
        var zs = ((JsonArray)r["parts"]!).SelectMany(p => ((JsonArray)p!["positions"]!).Select((x, i) => (x, i)).Where(t => t.i % 3 == 2).Select(t => (double)t.x!)).ToList();
        Assert.Equal(-1, zs.Min(), 3);
        Assert.Equal(revision, f.Session.Model.Revision);
        Assert.Equal(0, f.Bounds(wall).Min.Z, 3);
    }
}
