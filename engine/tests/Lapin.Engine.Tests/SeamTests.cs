using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Platform;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Visual seams across storeys (asked 25.10.2026): where one material's surface
/// goes on from one element into another in the same plane — a facade's render
/// over the storey above — no line is drawn between them, in 3D as in the
/// elevations and sections; the elements stay apart. A different finish above,
/// or a material whose joints are drawn, keeps its line.
/// </summary>
public class SeamTests
{
    static Fixture Full() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule());

    /// <summary>A wall on the ground floor and one on a new storey above it, each of its type.</summary>
    static (Fixture F, string Below, string Above, string Storey1) Stacked(Fixture f, string typeBelow, string? typeAbove = null, double x2Above = 6)
    {
        var below = f.Wall(0, 0, 6, 0, typeBelow);
        var s1 = (string)f.Run("storey.create", new JsonObject())!["id"]!;
        var above = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = s1, ["x1"] = 0, ["y1"] = 0, ["x2"] = x2Above, ["y2"] = 0, ["typeId"] = typeAbove ?? typeBelow })!["id"]!;
        return (f, below, above, s1);
    }

    static string Rendered(Fixture f) => f.Type("Rendered", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Render", 0.02, false));

    /// <summary>The part's edge segments lying in the horizontal plane z, as (x0, x1) along the wall.</summary>
    static List<(double X0, double X1)> AlongAtZ(RenderPart p, double z)
    {
        var o = new List<(double, double)>();
        var e = p.Edges;
        for (var i = 0; i + 5 < e.Length; i += 6)
            if (Math.Abs(e[i + 2] - z) < 1e-4 && Math.Abs(e[i + 5] - z) < 1e-4 && Math.Abs(e[i] - e[i + 3]) > 1e-4)
                o.Add((Math.Min(e[i], e[i + 3]), Math.Max(e[i], e[i + 3])));
        return o;
    }

    static RenderItem Item(Diff d, string id) => d.Render.Single(r => r.NodeId == id);
    static RenderPart Part(RenderItem item, string name) => item.Parts!.Single(p => p.Name == name);

    /// <summary>The drawing's segments of one pen layer that run horizontally at <paramref name="y"/>, as (x0, x1).</summary>
    static List<(double X0, double X1)> HorizontalAt(JsonObject d, string layer, double y)
    {
        var o = new List<(double, double)>();
        foreach (var p in d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string)p["layer"]! == layer))
        {
            if (p["segments"] is not JsonArray a) continue;
            for (var i = 0; i + 3 < a.Count; i += 4)
            {
                double x0 = (double)a[i]!, y0 = (double)a[i + 1]!, x1 = (double)a[i + 2]!, y1 = (double)a[i + 3]!;
                if (Math.Abs(y0 - y) < 1e-6 && Math.Abs(y1 - y) < 1e-6) o.Add((Math.Min(x0, x1), Math.Max(x0, x1)));
            }
        }
        return o;
    }

    static JsonObject View(Fixture f, string kind, JsonObject args)
    {
        args["kind"] = kind;
        var id = (string)f.Run("view.create", args)!["id"]!;
        return (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = id })!;
    }

    [Fact]
    public void One_type_on_two_storeys_shows_no_seam_in_3D_and_the_walls_stay_two_elements()
    {
        var f = Full();
        var (g, below, above, _) = Stacked(f, Rendered(f));
        var snap = g.Session.Snapshot();
        foreach (var id in new[] { below, above })
            foreach (var part in Item(snap, id).Parts!)
                Assert.Empty(AlongAtZ(part, 3));
        // Where nothing goes on, the edges stay: the bottom of the lower wall, the top of the upper.
        Assert.NotEmpty(AlongAtZ(Part(Item(snap, below), "Render"), 0));
        Assert.NotEmpty(AlongAtZ(Part(Item(snap, above), "Render"), 6));
        Assert.Equal(2, g.Model.OfClass(Lapin.Model.IfcClass.Wall).Count());
    }

    /// <summary>An item's joints of one part (by its name) lying at height z, as (x0, x1, owners).</summary>
    static List<(double X0, double X1, string[] By)> JointsAtZ(RenderItem item, string part, double z)
    {
        var o = new List<(double, double, string[])>();
        var index = item.Parts!.ToList().FindIndex(p => p.Name == part);
        foreach (var j in item.Joints ?? [])
        {
            if (j.Part != index) continue;
            var e = j.Edges;
            for (var i = 0; i + 5 < e.Length; i += 6)
                if (Math.Abs(e[i + 2] - z) < 1e-4 && Math.Abs(e[i + 5] - z) < 1e-4 && Math.Abs(e[i] - e[i + 3]) > 1e-4)
                    o.Add((Math.Min(e[i], e[i + 3]), Math.Max(e[i], e[i + 3]), [.. j.By]));
        }
        return o;
    }

    [Fact]
    public void The_joint_a_neighbour_takes_away_travels_with_its_owner_so_the_3D_can_bring_it_back()
    {
        // GitHub #263: the 3D view hid the joint for good; hiding the storey below left the upper wall without its bottom edge.
        var f = Full();
        var (g, below, above, _) = Stacked(f, Rendered(f));
        var snap = g.Session.Snapshot();
        foreach (var part in new[] { "Plaster", "Brick", "Render" })
        {
            // The upper wall's bottom edge (z 3, the whole 6 m) is a joint the lower wall takes away, and the other way round.
            var up = JointsAtZ(Item(snap, above), part, 3);
            Assert.NotEmpty(up);
            Assert.All(up, j => Assert.Equal([below], j.By));
            Assert.All(up, j => Assert.True(Math.Abs(j.X0) < 1e-6 && Math.Abs(j.X1 - 6) < 1e-6, $"a joint {j.X0}–{j.X1}"));
            var down = JointsAtZ(Item(snap, below), part, 3);
            Assert.NotEmpty(down);
            Assert.All(down, j => Assert.Equal([above], j.By));
            // The edges that stay are not joints: nothing at the lower wall's foot nor at the upper wall's top.
            Assert.Empty(JointsAtZ(Item(snap, below), part, 0));
            Assert.Empty(JointsAtZ(Item(snap, above), part, 6));
        }
    }

    [Fact]
    public void A_different_finish_above_has_no_joint_and_a_shorter_wall_above_owns_only_its_stretch()
    {
        var f = Full();
        var stone = f.Type("Stone-faced", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Stone", 0.02, false));
        var (g, below, above, _) = Stacked(f, Rendered(f), stone);
        var snap = g.Session.Snapshot();
        // The render meets stone: its edge stays a line, so nothing to bring back; the plaster goes on, its joint named.
        Assert.Empty(JointsAtZ(Item(snap, below), "Render", 3));
        Assert.Empty(JointsAtZ(Item(snap, above), "Stone", 3));
        Assert.NotEmpty(JointsAtZ(Item(snap, below), "Plaster", 3));

        var f2 = Full();
        var (g2, below2, above2, _) = Stacked(f2, Rendered(f2), x2Above: 4);
        var joints = JointsAtZ(Item(g2.Session.Snapshot(), below2), "Render", 3);
        Assert.NotEmpty(joints);
        // Its outer and inner faces' top edges, each a joint from 0 to 4 only; 4 to 6 stays a line.
        Assert.All(joints, j => Assert.True(Math.Abs(j.X0) < 1e-6 && Math.Abs(j.X1 - 4) < 1e-6 && j.By.SequenceEqual([above2]), $"a joint {j.X0}–{j.X1} by {string.Join(",", j.By)}"));
    }

    [Fact]
    public void A_shorter_wall_above_leaves_the_rest_of_the_edge_below()
    {
        var f = Full();
        var (g, below, _, _) = Stacked(f, Rendered(f), x2Above: 4);
        var render = Part(Item(g.Session.Snapshot(), below), "Render");
        // The outer face's top edge runs on only where the wall above is not: 4 to 6.
        var along = AlongAtZ(render, 3);
        Assert.All(along, s => Assert.True(s.X0 >= 4 - 1e-6, $"an edge from {s.X0}"));
        Assert.Contains(along, s => Math.Abs(s.X0 - 4) < 1e-6 && Math.Abs(s.X1 - 6) < 1e-6);
    }

    [Fact]
    public void A_different_finish_above_keeps_its_edge_in_3D_and_its_line_in_the_elevation_and_the_section()
    {
        var f = Full();
        var stone = f.Type("Stone-faced", ("Plaster", 0.02, false), ("Brick", 0.25, true), ("Stone", 0.02, false));
        var (g, below, above, _) = Stacked(f, Rendered(f), stone);
        var snap = g.Session.Snapshot();
        // Plaster and brick go on; the render meets stone.
        Assert.Empty(AlongAtZ(Part(Item(snap, below), "Plaster"), 3));
        Assert.Empty(AlongAtZ(Part(Item(snap, below), "Brick"), 3));
        Assert.NotEmpty(AlongAtZ(Part(Item(snap, below), "Render"), 3));
        Assert.NotEmpty(AlongAtZ(Part(Item(snap, above), "Stone"), 3));
        // The elevation of the render face shows the change of material; the plaster face shows none.
        // Layers run from the right of the drawn direction (south) to its left: render and stone make the north facade.
        var north = View(g, "elevation", new JsonObject { ["direction"] = "north" });
        var south = View(g, "elevation", new JsonObject { ["direction"] = "south" });
        var line = HorizontalAt(north, "SEEN", 3);
        Assert.Single(line);
        Assert.Equal(6, line[0].X1 - line[0].X0, 6);
        Assert.Empty(HorizontalAt(south, "SEEN", 3));
        // Across the wall, the cut shows the storey line only through the finish that changes: 2 cm, not the whole wall.
        var section = View(g, "section", new JsonObject { ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2) });
        var cut = HorizontalAt(section, "CUT", 3);
        Assert.NotEmpty(cut);
        Assert.All(cut, s => Assert.True(s.X1 - s.X0 <= 0.02 + 1e-6, $"a cut line {s.X1 - s.X0} m long at the storey"));
    }

    [Fact]
    public void One_type_on_two_storeys_shows_no_storey_line_in_the_elevation_nor_in_the_section()
    {
        var f = Full();
        var (g, _, _, _) = Stacked(f, Rendered(f));
        foreach (var dir in new[] { "north", "south" })
            Assert.Empty(HorizontalAt(View(g, "elevation", new JsonObject { ["direction"] = dir }), "SEEN", 3));
        var section = View(g, "section", new JsonObject { ["start"] = new JsonArray(3, -2), ["end"] = new JsonArray(3, 2) });
        Assert.Empty(HorizontalAt(section, "CUT", 3));
    }

    [Fact]
    public void Taking_the_wall_above_away_brings_the_edge_below_back_through_the_diff_and_undo_takes_it_again()
    {
        var f = Full();
        var (g, below, above, _) = Stacked(f, Rendered(f));
        g.Session.Snapshot();
        // The lower wall is not edited, yet its look changes: the diff carries it again.
        var gone = g.RunDiff("element.delete", new JsonObject { ["ids"] = new JsonArray(above) });
        Assert.Contains(above, gone.RenderRemoved);
        Assert.NotEmpty(AlongAtZ(Part(Item(gone, below), "Render"), 3));
        var back = g.Session.Undo();
        Assert.Empty(AlongAtZ(Part(Item(back, below), "Render"), 3));
        Assert.Empty(AlongAtZ(Part(Item(back, above), "Render"), 3));
    }

    [Fact]
    public void A_material_whose_joints_are_drawn_keeps_its_seams_as_lines()
    {
        var f = Full();
        var (g, below, above, _) = Stacked(f, Rendered(f));
        var snap = g.Session.Snapshot();
        var render = Part(Item(snap, below), "Render").Material!;
        var d = g.RunDiff("material.update", new JsonObject { ["id"] = render, ["drawJoints"] = true });
        Assert.NotEmpty(AlongAtZ(Part(Item(d, below), "Render"), 3));
        Assert.NotEmpty(AlongAtZ(Part(Item(d, above), "Render"), 3));
        Assert.Empty(AlongAtZ(Part(Item(d, below), "Brick"), 3));
        var north = View(g, "elevation", new JsonObject { ["direction"] = "north" });
        Assert.Single(HorizontalAt(north, "SEEN", 3));
    }

    /// <summary>Vertical edges of the part strictly inside the box (x0, x1) × (y0, y1): a curved face's facets show as these.</summary>
    static int VerticalInside(RenderPart p, double x0, double x1, double y0, double y1)
    {
        var n = 0;
        var e = p.Edges;
        for (var i = 0; i + 5 < e.Length; i += 6)
            if (Math.Abs(e[i] - e[i + 3]) < 1e-4 && Math.Abs(e[i + 1] - e[i + 4]) < 1e-4 && Math.Abs(e[i + 2] - e[i + 5]) > 1e-3
                && e[i] > x0 && e[i] < x1 && e[i + 1] > y0 && e[i + 1] < y1) n++;
        return n;
    }

    /// <summary>
    /// Forum topic 292: a curved wall alone shows its contour in 3D, its facets one surface; joined to another wall (its edges then
    /// trimmed for seams) it showed every facet. The seams keep the tessellator's crease rule.
    /// </summary>
    [Fact]
    public void A_curved_wall_joined_to_another_keeps_its_facets_as_one_surface()
    {
        var f = Full();
        var type = Rendered(f);
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 0, ["arc"] = 2, ["typeId"] = type })!["id"]!;
        Assert.Equal(0, VerticalInside(Part(Item(f.Session.Snapshot(), arc), "Render"), 0.5, 9.5, -5, 5));

        f.Wall(10, 0, 10, 6, type);
        var joined = Part(Item(f.Session.Snapshot(), arc), "Render");
        Assert.NotEmpty(joined.Edges);
        Assert.Equal(0, VerticalInside(joined, 0.5, 9.5, -5, 5));
    }

    /// <summary>The drawing's segments of one pen layer that run vertically, as their x.</summary>
    static List<double> VerticalXs(JsonObject d, string layer)
    {
        var o = new List<double>();
        foreach (var p in d["pens"]!.AsArray().OfType<JsonObject>().Where(p => (string)p["layer"]! == layer))
        {
            if (p["segments"] is not JsonArray a) continue;
            for (var i = 0; i + 3 < a.Count; i += 4)
            {
                double x0 = (double)a[i]!, y0 = (double)a[i + 1]!, x1 = (double)a[i + 2]!, y1 = (double)a[i + 3]!;
                if (Math.Abs(x0 - x1) < 1e-6 && Math.Abs(y0 - y1) > 1e-3) o.Add(x0);
            }
        }
        return o;
    }

    /// <summary>
    /// In-app report #212 (decision 1071): a curved wall running tangentially into a straight one of the same type shows no line
    /// where they meet, in 3D as in the elevation, as the coplanar seams; a material whose joints are drawn keeps it.
    /// </summary>
    [Fact]
    public void A_curved_wall_going_on_tangentially_into_a_straight_one_shows_no_line_where_they_meet()
    {
        var f = Full();
        var type = Rendered(f);
        // A half circle from (0, 0) to (10, 0): at (10, 0) its tangent is along y, the straight wall goes on from there.
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 10, ["y2"] = 0, ["arc"] = 5, ["typeId"] = type })!["id"]!;
        var way = f.Bounds(arc).Min.Y < -1 ? 1 : -1;
        var straight = f.Wall(10, 0, 10, 6 * way, type);
        bool AtJoint(RenderPart p) => VerticalInside(p, 9.5, 10.5, -0.02, 0.02) > 0;
        var snap = f.Session.Snapshot();
        foreach (var id in new[] { arc, straight })
            foreach (var name in new[] { "Render", "Plaster" })
                Assert.False(AtJoint(Part(Item(snap, id), name)), $"{name} of {(id == arc ? "the curved wall" : "the straight wall")} shows the joint");
        // The elevation looking at the straight wall's faces: as many vertical lines as without the curve's tangent joint.
        var dir = "east";
        var before = VerticalXs(View(f, "elevation", new JsonObject { ["direction"] = dir }), "SEEN").Count;
        var render = Part(Item(snap, straight), "Render").Material!;
        var plaster = Part(Item(snap, straight), "Plaster").Material!;
        f.Run("material.update", new JsonObject { ["id"] = render, ["drawJoints"] = true });
        var d = f.RunDiff("material.update", new JsonObject { ["id"] = plaster, ["drawJoints"] = true });
        var joints = f.Session.Snapshot();
        Assert.True(AtJoint(Part(Item(joints, straight), "Render")) || AtJoint(Part(Item(joints, arc), "Render")));
        var after = VerticalXs(View(f, "elevation", new JsonObject { ["direction"] = dir }), "SEEN").Count;
        Assert.True(after > before, $"the elevation drew {before} vertical lines with the joint hidden, {after} with it drawn");
        _ = d;
    }

    /// <summary>Two straight walls meeting at a gentle fold (10°, not a curve's chord) keep their line: a fold drawn is no tangent.</summary>
    [Fact]
    public void Two_straight_walls_at_a_gentle_fold_keep_their_line()
    {
        var f = Full();
        var type = Rendered(f);
        var a = f.Wall(0, 0, 6, 0, type);
        var t = 10 * Math.PI / 180;
        var b = f.Wall(6, 0, 6 + 6 * Math.Cos(t), 6 * Math.Sin(t), type);
        var snap = f.Session.Snapshot();
        Assert.True(VerticalInside(Part(Item(snap, a), "Render"), 5.5, 6.5, -0.5, 0.5) + VerticalInside(Part(Item(snap, b), "Render"), 5.5, 6.5, -0.5, 0.5) > 0);
    }
    /// <summary>
    /// In-app report #254 (decision 1770): a 3D view on a sheet, seen at an angle, drew the line between two walls of one type
    /// going on in one plane and the one where a straight wall goes on tangentially into a curved one, which the 3D view hides.
    /// Seen obliquely, each wall's end face buried against the next wall's end turns to the eye too; the front face still goes
    /// on into the next wall's, so the edge is a seam in the drawing as in 3D. The free end keeps its line; a material whose
    /// joints are drawn keeps the joint.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_3D_view_on_a_sheet_seen_at_an_angle_draws_no_line_between_walls_that_go_on_in_one_surface(bool ortho)
    {
        var f = Full();
        var type = Rendered(f);
        var a = f.Wall(0, 0, 4, 0, type);
        f.Wall(4, 0, 8, 0, type);
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 8, ["y1"] = 0, ["x2"] = 8, ["y2"] = 4, ["arc"] = -2, ["typeId"] = type })!["id"]!;
        // A half circle bulging east, going on tangentially from the straight walls (as the report's wall).
        Assert.True(f.Bounds(arc).Max.X > 9.9, "the curve bulges west, over the straight wall");
        f.Wall(8, 4, 4, 4, type);
        var face = f.Bounds(a).Min.Y;
        var camera = new View3dDrawings.Camera3d(Math.PI / 4 + 0.3, -0.4, 20, new Lapin.Geometry.Vec3(5, 2, 1.5), ortho);
        var view = (string)f.Run("view.create", new JsonObject
        {
            ["kind"] = "3d",
            ["camera"] = new JsonObject { ["azimuth"] = camera.Azimuth, ["pitch"] = camera.Pitch, ["distance"] = camera.Distance, ["target"] = new JsonArray(5, 2, 1.5), ["ortho"] = ortho },
        })!["id"]!;
        // Where a world point lands in the view's drawing (the perspective's plane through the target, as View3dDrawings maps it).
        Lapin.Geometry.Vec2 At(Lapin.Geometry.Vec3 p)
        {
            if (ortho) { var q = p - camera.Target; return new(Lapin.Geometry.Vec3.Dot(q, camera.Right), Lapin.Geometry.Vec3.Dot(q, camera.Up)); }
            var e = p - camera.Eye;
            var z = Lapin.Geometry.Vec3.Dot(e, camera.Look);
            return new(Lapin.Geometry.Vec3.Dot(e, camera.Right) * camera.Distance / z, Lapin.Geometry.Vec3.Dot(e, camera.Up) * camera.Distance / z);
        }
        static double Dist(Lapin.Geometry.Vec2 p, Lapin.Drawing.Views.DLine l)
        {
            var d = l.B - l.A;
            var t = Math.Clamp(Lapin.Geometry.Vec2.Dot(p - l.A, d) / Math.Max(1e-12, Lapin.Geometry.Vec2.Dot(d, d)), 0, 1);
            return (l.A + d * t - p).Length;
        }
        bool LineThrough(Lapin.Drawing.Views.ViewDrawing d, double x) =>
            d.Lines.Any(l => Dist(At(new Lapin.Geometry.Vec3(x, face, 1.5)), l) < 1e-3);
        Lapin.Drawing.Views.ViewDrawing Drawing() => Views.Generate(f.Session.Reader, Views.Find(f.Model, view)!).Drawing!;

        var drawn = Drawing();
        Assert.True(LineThrough(drawn, 0), "the free end is drawn");
        Assert.False(LineThrough(drawn, 4), "the joint between the two straight walls is drawn");
        Assert.False(LineThrough(drawn, 8), "the tangent joint into the curved wall is drawn");

        foreach (var name in new[] { "Render", "Plaster" })
            f.Run("material.update", new JsonObject { ["id"] = Part(Item(f.Session.Snapshot(), a), name).Material!, ["drawJoints"] = true });
        Assert.True(LineThrough(Drawing(), 4), "a material whose joints are drawn keeps the joint");
    }

    /// <summary>
    /// GitHub #201 (in-app report #254, decision 2150): raised off its level, the curved wall showed the joint the seams hide and
    /// lost its outline; far off, its flats showed as lines. Neither was the wall's: the 3D view drew a coarser copy of the curve
    /// (docs/plan-display-precision.md) with the copy's own folds as edges, untouched by the seams, and no silhouettes. A model
    /// solid's copies now send no edges of their own: each draws the part's, as the seams left them, which the copy holds (its
    /// corners on them), raised or not.
    /// </summary>
    [Theory]
    [InlineData(0.0)]
    [InlineData(0.1192)]
    public void A_curved_walls_coarser_copies_draw_its_own_edges_as_the_seams_left_them_raised_or_not(double raised)
    {
        var f = Full();
        var type = Rendered(f);
        var a = f.Wall(0, 0, 8, 0, type);
        var arc = (string)f.Run("architecture.addWall", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 8, ["y1"] = 0, ["x2"] = 8, ["y2"] = 4, ["arc"] = -2, ["typeId"] = type })!["id"]!;
        var b = f.Wall(8, 4, 4, 4, type);
        f.Session.Snapshot();
        var d = f.RunDiff("element.update", new JsonObject { ["ids"] = new JsonArray(a, arc, b), ["attrs"] = new JsonObject { ["baseOffset"] = raised } });
        var copies = 0;
        foreach (var name in new[] { "Render", "Plaster", "Brick" })
        {
            var p = Part(Item(d, arc), name);
            Assert.NotNull(p.Soft);
            Assert.Equal(0, VerticalInside(p, 7.5, 10.5, -0.5, 4.5));
            foreach (var l in p.Lods ?? [])
            {
                copies++;
                Assert.Empty(l.Edges);
                // The part's edges lie on the copy: each end within the copy's error of its surface (its folds hold them).
                var tris = new List<(Lapin.Geometry.Vec3 A, Lapin.Geometry.Vec3 B, Lapin.Geometry.Vec3 C)>();
                Lapin.Geometry.Vec3 At(int k) => new(l.Positions[3 * k], l.Positions[3 * k + 1], l.Positions[3 * k + 2]);
                for (var t = 0; 9 * t + 8 < l.Positions.Length; t++) tris.Add((At(3 * t), At(3 * t + 1), At(3 * t + 2)));
                for (var i = 0; i + 2 < p.Edges.Length; i += 3)
                {
                    var q = new Lapin.Geometry.Vec3(p.Edges[i], p.Edges[i + 1], p.Edges[i + 2]);
                    Assert.True(tris.Min(t => Off(q, t.A, t.B, t.C)) <= l.Error + 1e-4, $"{name}: an edge's end {q} off its copy");
                }
            }
        }
        Assert.True(copies > 0, "the curve has no coarser copy to draw far off");
        // The straight walls' joints into the curve stay seams.
        foreach (var id in new[] { a, b })
            foreach (var name in new[] { "Render", "Plaster" })
                Assert.Equal(0, VerticalInside(Part(Item(d, id), name), 7.5, 8.5, -0.5, 4.5));
    }

    /// <summary>How far <paramref name="p"/> lies from the triangle a, b, c (its closest point, as in Ericson's Real-Time Collision Detection, 5.1.5).</summary>
    static double Off(Lapin.Geometry.Vec3 p, Lapin.Geometry.Vec3 a, Lapin.Geometry.Vec3 b, Lapin.Geometry.Vec3 c)
    {
        static double Dot(Lapin.Geometry.Vec3 u, Lapin.Geometry.Vec3 v) => Lapin.Geometry.Vec3.Dot(u, v);
        Lapin.Geometry.Vec3 ab = b - a, ac = c - a, ap = p - a;
        double d1 = Dot(ab, ap), d2 = Dot(ac, ap);
        if (d1 <= 0 && d2 <= 0) return ap.Length;
        var bp = p - b;
        double d3 = Dot(ab, bp), d4 = Dot(ac, bp);
        if (d3 >= 0 && d4 <= d3) return bp.Length;
        var vc = d1 * d4 - d3 * d2;
        if (vc <= 0 && d1 >= 0 && d3 <= 0) return (a + ab * (d1 / (d1 - d3)) - p).Length;
        var cp = p - c;
        double d5 = Dot(ab, cp), d6 = Dot(ac, cp);
        if (d6 >= 0 && d5 <= d6) return cp.Length;
        var vb = d5 * d2 - d1 * d6;
        if (vb <= 0 && d2 >= 0 && d6 <= 0) return (a + ac * (d2 / (d2 - d6)) - p).Length;
        var va = d3 * d6 - d5 * d4;
        if (va <= 0 && d4 - d3 >= 0 && d5 - d6 >= 0) return (b + (c - b) * ((d4 - d3) / (d4 - d3 + (d5 - d6))) - p).Length;
        var den = 1 / (va + vb + vc);
        return (a + ab * (vb * den) + ac * (vc * den) - p).Length;
    }
}
