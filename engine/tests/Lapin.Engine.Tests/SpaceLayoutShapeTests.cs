using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.SpaceLayout;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Shaped storeys (docs/plan-space-layout.md §1.12): polygon blocks with straight and arc sides (<c>P + id: poly …</c>,
/// <c>P - poly …</c>), the spaces as polygons with exact areas, the boundaries and their roles, the walls, and the build.
/// </summary>
public class SpaceLayoutShapeTests
{
    const string Axes = """
        x: A=0, B=+6
        y: S=0, N=+4
        living = room Living 20
        bed    = room Bedroom 8

        """;

    static LayoutPlan Plan(string text)
    {
        var p = LayoutPlan.Of(text);
        Assert.True(p.Ok, string.Join("\n", p.Diagnostics));
        return p;
    }

    static SpacePlan Space(StoreyPlan s, string id) => s.Spaces.Single(x => x.Space.Id == id);

    [Fact]
    public void A_polygon_block_is_read_and_written_back()
    {
        var text = Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\nP + bed: poly B,S  B+3,S  arc B+4,2  B+3,N  B,N\n";
        var l = LayoutText.Parse(text);
        Assert.True(l.Ok, string.Join("\n", l.Diagnostics));
        var ops = l.Storeys.Single().Ops.OfType<ShapeOp>().ToList();
        Assert.Equal(2, ops.Count);
        Assert.Null(ops[0].Space);
        Assert.Equal("bed", ops[1].Space);
        Assert.Equal(5, ops[1].Points.Count);
        Assert.True(ops[1].Points[2].Arc);
        var written = LayoutText.Write(l);
        Assert.Contains("P - poly A,S  A+1.5,S  A,S+1.5", written);
        Assert.Contains("P + bed: poly B,S  B+3,S  arc B+4,2  B+3,N  B,N", written);
        Assert.Equal(written, LayoutText.Write(LayoutText.Parse(written)));
    }

    [Fact]
    public void A_bad_polygon_is_said()
    {
        Assert.Contains(LayoutText.Parse(Axes + "P + bed: poly 0,0 1,0\n").Errors, d => d.Message.Contains("three corners"));
        Assert.Contains(LayoutText.Parse(Axes + "P + bed: poly 0,0 arc 1,1 arc 2,2 0,3\n").Errors, d => d.Message.Contains("arc"));
        Assert.Contains(LayoutText.Parse(Axes + "P + bed: poly 0 0, 1 0, 1 1\n").Errors, d => d.Message.Contains("x,y"));
        Assert.Contains(LayoutPlan.Of(Axes + "P + bed: poly 0,0 2,2 2,0 0,2\n").Diagnostics, d => d.Error && d.Message.Contains("cross"));
    }

    [Fact]
    public void A_polygons_corners_are_kept_as_written_not_snapped_to_the_module()
    {
        // A measured corner 2 cm off an axis stays there; a block's sides (A..B) still snap to the module (10 cm).
        var s = Plan(Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.23,S  A,S+0.77\n").Storeys.Single();
        Assert.Equal(24 - 1.23 * 0.77 / 2, Space(s, "living").Area, 9);
    }

    [Fact]
    public void A_cut_corner_leaves_a_leaning_shell_side_and_the_exact_area()
    {
        var s = Plan(Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\n").Storeys.Single();
        Assert.NotNull(s.Shape);
        Assert.Equal(24 - 1.5 * 1.5 / 2, Space(s, "living").Area, 9);
        Assert.Equal(24 - 1.5 * 1.5 / 2, s.Silhouette.Area, 9);
        // Five shell walls round it, the leaning one with the building on its left.
        var walls = s.Shape!.Walls;
        Assert.Equal(5, walls.Count);
        Assert.All(walls, w => Assert.Equal(SegmentRoles.Shell, w.Role));
        var lean = walls.Single(w => Math.Abs(w.A.X - w.B.X) > 1e-6 && Math.Abs(w.A.Y - w.B.Y) > 1e-6);
        Assert.Equal(1.5 * Math.Sqrt(2), lean.Length, 9);
        var mid = (lean.A + lean.B) * 0.5 + (lean.B - lean.A).Normalized().Perp * 0.1;
        Assert.Equal(Space(s, "living").Index, s.OwnerAt(mid.X * 1000, mid.Y * 1000));
    }

    [Fact]
    public void A_diagonal_partition_divides_two_rooms()
    {
        var s = Plan(Axes + "P + living: A..B, S..N\nP + bed: poly A+3,S  B,S  B,N\n").Storeys.Single();
        Assert.Equal(24 - 6, Space(s, "living").Area, 9);
        Assert.Equal(6, Space(s, "bed").Area, 9);
        var between = s.Shape!.Edges.Single(e => e.Left >= 0 && e.Right >= 0);
        Assert.Equal(SegmentRoles.Partition, between.Role);
        Assert.Equal(5, between.Length, 9);
        Assert.Contains(s.Shape.Walls, w => w.Role == SegmentRoles.Partition && w.Key == "P|partition|bed/living");
        // The shell: the living room's three sides and a piece of the south one, the bedroom's two.
        Assert.Equal(24, s.Silhouette.Area, 9);
    }

    [Fact]
    public void An_arc_side_keeps_its_arc_and_its_exact_area()
    {
        // A half-round bay on the east façade: radius 1, through B+1,2 between B,1 and B,3.
        var s = Plan(Axes + "P + living: A..B, S..N\nP + bed: poly B,1  arc B+1,2  B,3\n").Storeys.Single();
        Assert.Equal(Math.PI / 2, Space(s, "bed").Area, 9);
        Assert.Equal(24 + Math.PI / 2, s.Silhouette.Area, 9);
        var arc = Assert.Single(s.Shape!.Walls, w => w.Rise != 0);
        Assert.Equal(SegmentRoles.Shell, arc.Role);
        Assert.Equal(Math.PI, arc.Length, 6);
        Assert.Equal(1, arc.Curve.Radius, 9);
        // The bay against the living room: on axis B, structural.
        Assert.Contains(s.Shape.Walls, w => w.Role == SegmentRoles.Structural && w.Key == "P|structural|bed/living");
    }

    [Fact]
    public void A_round_room_is_a_whole_circle_of_two_half_arcs()
    {
        var s = Plan(Axes + "P + bed: poly A+1,2  arc A+3,4  A+5,2  arc A+3,0.0\n").Storeys.Single();
        Assert.True(Math.Abs(Math.PI * 4 - Space(s, "bed").Area) < 1e-9, string.Join(" | ", s.Shape!.Regions.Values.SelectMany(r => r).Select(r => string.Join(" ", r.Corners) + " / " + string.Join(" ", r.Rises))));
        Assert.All(s.Shape!.Walls, w => Assert.True(w.Curve.Sweep <= Math.PI + 1e-9));
        Assert.Equal(4 * Math.PI, s.Shape.Walls.Sum(w => w.Length), 6);
    }

    [Fact]
    public void A_shaped_storey_is_compared_with_the_one_below()
    {
        var s = Plan(Axes + "P + living: A..B, S..N\nE + bed: A..B, S..N\nE - poly A,S  A+2,S  A,S+2\n");
        var e = s.Storeys[1];
        var t = Assert.Single(e.Comparison!.Terraces);
        Assert.Equal(2, t.Loop.Area, 6);
        Assert.Empty(e.Comparison.Cantilevers);
    }

    // ─── Building ────────────────────────────────────────────────────────

    static JsonObject Build(Fixture f, string text) =>
        f.Run("architecture.buildLayout", new JsonObject { ["text"] = text, ["rules"] = new JsonObject { ["openingDefaults"] = false, ["stair"] = false } })!.AsObject();

    [Fact]
    public void A_cut_corner_builds_a_leaning_wall_and_a_floor_that_follows_it()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\n");
        var walls = f.Model.OfClass(IfcClass.Wall).ToList();
        Assert.Equal(5, walls.Count);
        var lean = Assert.Single(walls, w => Math.Abs(Walls.Start(w).X - Walls.End(w).X) > 1e-6 && Math.Abs(Walls.Start(w).Y - Walls.End(w).Y) > 1e-6);
        Assert.Equal(1.5 * Math.Sqrt(2), (Walls.End(lean) - Walls.Start(lean)).Length, 6);
        var slab = Assert.Single(f.Model.OfClass(IfcClass.Slab));
        Assert.Equal(5, Slabs.Contour(slab).Count);
        Assert.True(f.Model.OfClass(IfcClass.Space).Count() == 1, r["warnings"]!.ToJsonString());
        var room = f.Model.OfClass(IfcClass.Space).Single();
        Assert.Equal("Living", room.Str("function"));
        var area = r["areas"]!.AsArray().Single();
        Assert.Equal(24 - 1.125, (double)area!["axes"]!, 6);
        // Net: inside the walls (0.30 shell by default), less than on the lines.
        Assert.InRange((double)area["net"]!, 18, 23);
        // Built again: the same ids.
        var ids = f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).OrderBy(x => x).ToList();
        Build(f, Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\n");
        Assert.Equal(ids, f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] != null).Select(e => e.Id).OrderBy(x => x).ToList());
    }

    [Fact]
    public void A_round_bay_builds_a_curved_wall_and_a_floor_with_its_arc()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, Axes + "P + living: A..B, S..N\nP + bed: poly B,1  arc B+1,2  B,3\n");
        var curved = Assert.Single(f.Model.OfClass(IfcClass.Wall), w => PathCurve.Of(w).IsArc);
        Assert.Equal(1, PathCurve.Of(curved).Radius, 6);
        Assert.Equal(Math.PI, PathCurve.Of(curved).Length, 6);
        var slab = Assert.Single(f.Model.OfClass(IfcClass.Slab));
        Assert.True(ArcOutline.HasArcs(ArcOutline.RisesOf(slab)));
        // The bay's floor out to the curved wall's core: its arc 0.15 m further out (half of 0.30).
        Assert.InRange(ArcOutline.AreaOf(slab), 24 + Math.PI / 2 + 1, 24 + Math.PI / 2 + 0.15 * (20 + Math.PI) + 0.1);
        var bay = r["areas"]!.AsArray().Single(x => (string?)x!["space"] == "bed")!;
        Assert.Equal(Math.PI / 2, (double)bay["axes"]!, 3);
        Assert.Equal(2, f.Model.OfClass(IfcClass.Space).Count());
    }

    [Fact]
    public void A_turned_shaped_storey_is_placed_by_its_frame()
    {
        var text = Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\n";
        var plain = new Fixture(new ArchitectureModule());
        Build(plain, text);
        var turned = new Fixture(new ArchitectureModule());
        Build(turned, "frame: 60, 5, 25\n" + text);
        var place = new LayoutFrames.Placed(60, 5, 25);
        var a = plain.Model.OfClass(IfcClass.Wall).ToDictionary(w => (string)w.Attrs[LayoutBuild.Key]!["key"]!, w => Walls.Start(w));
        var b = turned.Model.OfClass(IfcClass.Wall).ToDictionary(w => (string)w.Attrs[LayoutBuild.Key]!["key"]!, w => Walls.Start(w));
        Assert.Equal(a.Keys.OrderBy(k => k), b.Keys.OrderBy(k => k));
        foreach (var (k, p) in a) Assert.True((place.Place(p.X, p.Y) - b[k]).Length < 1e-6, k);
    }

    [Fact]
    public void A_shaped_storey_over_a_grid_one_proposes_the_roof_it_leaves()
    {
        var f = new Fixture(new ArchitectureModule());
        var r = Build(f, Axes + "P + living: A..B, S..N\nE + bed: A..B, S..N\nE - poly A,S  A+2,S  A,S+2\n");
        Assert.Equal(2, f.Model.OfClass(IfcClass.Space).Count());
        var t = Assert.Single(r["terraces"]!.AsArray());
        Assert.Equal(2, (double)t!["area"]!, 6);
    }

    [Fact]
    public void A_shaped_storey_is_read_with_its_arcs_written_as_given_and_not_adjusted()
    {
        var f = new Fixture(new ArchitectureModule());
        var text = Axes + "P + living: A..B, S..N\nP + bed: poly B,1  arc B+1,2  B,3\n";
        var read = f.Session.Query("architecture.readLayout", new JsonObject { ["text"] = text })!.AsObject();
        Assert.True((bool)read["ok"]!);
        var st = read["storeys"]!.AsArray().Single()!;
        Assert.True((bool)st["shaped"]!);
        Assert.Equal(7, (double)st["bounds"]![2]!, 6);
        Assert.Single(st["segments"]!.AsArray(), x => (double)x!["rise"]! != 0);
        var bed = st["spaces"]!.AsArray().Single(x => (string?)x!["id"] == "bed")!;
        Assert.Equal(Math.PI / 2, (double)bed["area"]!, 4);
        Assert.Contains(bed["rings"]![0]!["rises"]!.AsArray(), x => Math.Abs((double)x! + 1) < 1e-6 || Math.Abs((double)x! - 1) < 1e-6);
        var blocks = f.Session.Query("architecture.layoutText", new JsonObject { ["text"] = text, ["form"] = "blocks" })!.AsObject();
        Assert.Contains("P + bed: poly B,1  arc B+1,2  B,3", (string)blocks["text"]!);
        var adjust = f.Session.Query("architecture.adjustLayout", new JsonObject { ["text"] = text })!.AsObject();
        Assert.False((bool)adjust["ok"]!);
        Assert.Contains("poly", adjust["errors"]![0]!["message"]!.ToString());
    }

    [Fact]
    public void The_checks_read_a_shaped_storey_s_sides_leaning_and_curved_too()
    {
        // The bay's curved side faces east; the cut corner's leaning side south-west; the bedroom over the living room in part.
        var p = Plan(Axes + "P + living: A..B, S..N\nP - poly A,S  A+1.5,S  A,S+1.5\nP + bed: poly B,1  arc B+1,2  B,3\n"
            + "E + living: A..B, S..N\nE + bed: poly A,S  A+3,S  A,S+3\n"
            + "need living facade S\nneed bed facade E\nneed living facade SW\nneed bed ~ living\nneed bed over living\nneed bed door living\n");
        var checks = LayoutChecks.Of(p, 0, null);
        LayoutCheck C(string need) => checks.Single(c => c.Need == need);
        Assert.True(C("living facade S").Ok, C("living facade S").Why);
        Assert.True(C("bed facade E").Ok, C("bed facade E").Why);
        Assert.True(C("living facade SW").Ok, C("living facade SW").Why);
        Assert.True(C("bed ~ living").Ok, C("bed ~ living").Why);
        Assert.True(C("bed door living").Ok, C("bed door living").Why);
        // The triangle on E is over the living room on P but for the corner cut away there.
        Assert.True(C("bed over living").Ok, C("bed over living").Why);
        Assert.Contains("3.38 m²", C("bed over living").Why);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_layout_moved_by_its_frame_is_built_again_with_all_its_rooms(bool shaped)
    {
        var f = new Fixture(new ArchitectureModule());
        var text = "x: A=0, B=+4, C=+3, D=+4\ny: S=0, N=+5\nP + a: A..B, S..N\nP + b: B..C, S..N\nP + c: C..D, S..N\n"
            + (shaped ? "P + d: poly B,N  arc B+1.5,N+1.2  C,N\n" : "");
        var first = Build(f, text);
        Assert.DoesNotContain(first["warnings"]!.AsArray(), w => w!.ToString().Contains("room here"));
        var moved = Build(f, "frame: 60, 0, 30\n" + text);
        Assert.DoesNotContain(moved["warnings"]!.AsArray(), w => w!.ToString().Contains("room here"));
        Assert.Equal(shaped ? 4 : 3, f.Model.OfClass(IfcClass.Space).Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Rooms_that_trade_places_are_built_again_without_meeting_their_old_selves(bool shaped)
    {
        // Each room keeps its id, so the one placed first must not be found where it stood in the last build.
        var f = new Fixture(new ArchitectureModule());
        var axes = "x: A=0, B=+4, C=+4\ny: S=0, N=+5\n" + (shaped ? "P + t: poly A,N  arc A+2,N+1.2  B,N\n" : "");
        Build(f, axes + "P + a: A..B, S..N\nP + b: B..C, S..N\n");
        var again = Build(f, axes + "P + a: B..C, S..N\nP + b: A..B, S..N\n");
        Assert.DoesNotContain(again["warnings"]!.AsArray(), w => w!.ToString().Contains("room here"));
        Assert.Equal(shaped ? 3 : 2, f.Model.OfClass(IfcClass.Space).Count(r => r.Attrs["contour"] is JsonArray { Count: >= 3 }));
    }
}

