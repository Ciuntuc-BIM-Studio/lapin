using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// A Studio solid's edges and vertices moved with their faces following (docs/plan-studio-move-edges.md S2, decisions 4427–4438):
/// <c>studio.moveSub</c> as a step of a solid with a history, found again after its sketch or depth changes, or the stored body of a
/// plain body solid rewritten; a line drawn across a face raised into a ridge and absorbed; successive moves of the same corners one
/// step; what cannot be moved refused with where to edit it. The box is x 0–2, y 0–1, z 0–1 m (2 m³).
/// </summary>
[Collection(Scaling.Serial)]
public class StudioMoveSubTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(double x, double y) => [x, y];
    static JsonArray J3(double x, double y, double z) => [x, y, z];
    static string Id(JsonNode? r, string key = "id") => (string)r![key]!;
    static Solid Body(Fixture f, string id) => Assert.Single(f.Session.Geometry(id)!.Parts).Solid;
    static double Vol(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Sum(p => Measure.Volume(p.Solid));
    static JsonArray Steps(Fixture f, string id) => f.Model.Get(id)!.Attrs["features"] as JsonArray ?? [];

    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = new JsonArray(J(x0, y0), J(x1, y0), J(x1, y1), J(x0, y1)), ["closed"] = true };

    /// <summary>The 2 × 1 rectangle drawn on a plan and extruded 1 m: the box, a solid with a history.</summary>
    static (Fixture F, string Box, string Profile) Box()
    {
        var f = F();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = Rect(0, 0, 2, 1) })!["ids"]![0]!;
        return (f, Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1 })), profile);
    }

    /// <summary>A line drawn across the box's top at x = 1, from its front edge to its back edge.</summary>
    static string TopLine(Fixture f, string box) => Id(f.Run("studio.onFace", new JsonObject
    {
        ["id"] = box, ["point"] = J3(1, 0.5, 1), ["normal"] = J3(0, 0, 1), ["open"] = true, ["outline"] = new JsonArray(J3(1, 0, 1), J3(1, 1, 1)),
    }), "sketchId");

    static JsonObject Move(string id, JsonObject pick, double dx, double dy, double dz) =>
        new() { ["id"] = id, ["picks"] = new JsonArray(pick), ["by"] = J3(dx, dy, dz) };
    static JsonObject Line(string draft) => new() { ["kind"] = "line", ["draftId"] = draft };
    static JsonObject Edge(double ax, double ay, double az, double bx, double by, double bz) => new() { ["kind"] = "edge", ["a"] = J3(ax, ay, az), ["b"] = J3(bx, by, bz) };
    static JsonObject Vertex(double x, double y, double z) => new() { ["kind"] = "vertex", ["point"] = J3(x, y, z) };

    static void Sound(Solid s)
    {
        Assert.Equal(0, Measure.OpenEdges(s));
        for (var i = 0; i < s.Faces.Length; i++) Assert.True(Measure.FacePlanarity(s, i) < 1e-6, $"face {i} is not flat");
    }

    [Fact]
    public void A_line_across_the_top_raised_is_a_gable_step_the_line_absorbed_and_undo_brings_both_back()
    {
        var (f, box, _) = Box();
        var line = TopLine(f, box);
        // Picked as a line, not as the face: it splits the top from edge to edge.
        var at = (JsonObject)f.Session.Query("studio.subAt", new JsonObject { ["id"] = box, ["point"] = J3(1.01, 0.5, 1), ["normal"] = J3(0, 0, 1), ["edges"] = true })!;
        Assert.Equal("line", (string)at["kind"]!);
        Assert.Equal(line, (string)at["draftId"]!);
        Assert.True((bool)at["across"]!);
        var cls = f.Model.Get(box)!.Class;

        var r = f.Run("studio.moveSub", Move(box, Line(line), 0, 0, 0.5))!;
        Assert.Equal("step", (string)r["route"]!);
        Assert.Equal(line, (string)r["absorbed"]![0]!);
        Assert.Equal(2.5, Vol(f, box), 9);
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(7, s.Faces.Length);
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
        // The same solid (its id is its GlobalId), one step, the line gone.
        Assert.Equal(cls, f.Model.Get(box)!.Class);
        var step = Assert.Single(Steps(f, box))!.AsObject();
        Assert.Equal("moveSub", (string)step["op"]!);
        Assert.Equal("Move line 0.50 m ↑", Features.Label(step));
        Assert.Null(f.Model.Get(line));

        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.NotNull(f.Model.Get(line));
        Assert.Empty(Steps(f, box));
        f.Session.Redo();
        Assert.Equal(2.5, Vol(f, box), 9);
        Assert.Null(f.Model.Get(line));
    }

    [Fact]
    public void The_gable_is_found_again_when_the_depth_changes()
    {
        var (f, box, _) = Box();
        f.Run("studio.moveSub", Move(box, Line(TopLine(f, box)), 0, 0, 0.5));
        f.Run("element.update", new JsonObject { ["id"] = box, ["attrs"] = new JsonObject { ["depth"] = 1.2 } });
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(7, s.Faces.Length);
        Assert.Equal(1.7, s.Vertices.Max(v => v.Z), 9);
        Assert.Equal(2.9, Vol(f, box), 9);
        Assert.Null(f.Session.Geometry(box)!.Diagnostics);
    }

    [Fact]
    public void A_pick_no_longer_found_after_a_sketch_change_is_a_problem_and_the_step_is_passed_over()
    {
        var (f, box, profile) = Box();
        var r = f.Run("studio.moveSub", Move(box, Vertex(2, 1, 1), 0, 0, 0.5))!;
        Assert.Equal(2 + 1.0 / 6, Vol(f, box), 9);
        Assert.Equal(1, (int)r["folded"]!);
        // The corner's east face turned by the sketch: no corner where faces facing east, north and up meet.
        f.Run("drafting.updateDraft", new JsonObject
        {
            ["ids"] = new JsonArray(profile),
            ["shape"] = new JsonObject { ["type"] = "polyline", ["pts"] = new JsonArray(J(0, 0), J(2, 0), J(2.5, 1), J(0, 1)), ["closed"] = true },
        });
        var g = f.Session.Geometry(box)!;
        Assert.Equal(2.25, g.Parts.Sum(p => Measure.Volume(p.Solid)), 9);
        var problem = Assert.Single(g.Diagnostics!);
        Assert.Contains("Move vertex", problem);
        Assert.Contains("(2, 1, 1) is not found", problem);
        Assert.Single(Steps(f, box));
    }

    [Fact]
    public void A_plain_body_solid_has_its_stored_body_rewritten_and_no_step()
    {
        var f = F();
        var mesh = Id(f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcMember", ["storey"] = f.Storey, ["body"] = ExternalBodyTests.Box(2, 1, 1), ["name"] = "Block" }));
        var solid = (string)f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(mesh), ["keep"] = true })!["ids"]![0]!;
        Assert.Equal("body", f.Model.Get(solid)!.Str("operation"));
        var before = f.Model.Get(solid)!.Attrs[StudioModule.BodyKey]!.ToJsonString();

        var r = f.Run("studio.moveSub", Move(solid, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.5))!;
        Assert.Equal("body", (string)r["route"]!);
        Assert.Equal(2.5, Vol(f, solid), 9);
        var s = Body(f, solid);
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        Assert.Empty(Steps(f, solid));
        Assert.NotEqual(before, f.Model.Get(solid)!.Attrs[StudioModule.BodyKey]!.ToJsonString());
        // A step asked for on it is a step; the body route on a solid with a history is refused.
        f.Session.Undo();
        Assert.Equal(2, Vol(f, solid), 9);
        var (g, box, _) = Box();
        var ex = Assert.ThrowsAny<Exception>(() => g.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Vertex(2, 1, 1)), ["by"] = J3(0, 0, 0.5), ["route"] = "body" }));
        Assert.Contains("has a history", ex.Message);
    }

    [Fact]
    public void A_body_solid_of_several_parts_is_not_moved_into_one()
    {
        // Audit E11: a window's slots, an OBJ's groups, each part its own name, colour and material.
        var f = F();
        var mesh = Id(f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcMember", ["storey"] = f.Storey, ["body"] = ExternalBodyTests.Box(2, 1, 1), ["name"] = "Block" }));
        var solid = (string)f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(mesh), ["keep"] = true })!["ids"]![0]!;
        Vec3[] Cube(double x0) => [new(x0, 0, 0), new(x0 + 1, 0, 0), new(x0 + 1, 1, 0), new(x0, 1, 0), new(x0, 0, 1), new(x0 + 1, 0, 1), new(x0 + 1, 1, 1), new(x0, 1, 1)];
        (int, int, int)[] tris = [(0, 2, 1), (0, 3, 2), (4, 5, 6), (4, 6, 7), (0, 1, 5), (0, 5, 4), (1, 2, 6), (1, 6, 5), (2, 3, 7), (2, 7, 6), (3, 0, 4), (3, 4, 7)];
        f.Session.Edit("two parts", ed =>
        {
            var e = ed.Model.Get(solid)!;
            var a = e.CloneAttrs();
            a[StudioModule.BodyKey] = StoredBodies.Write([("Frame", "#ffffff", Cube(0), tris), ("Glass", "#88ccee", Cube(2), tris)], ["Wood", "Glass"]);
            ed.Replace(e.With(attrs: a));
        });
        var before = f.Model.Get(solid)!.Attrs[StudioModule.BodyKey]!.ToJsonString();
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.moveSub", Move(solid, Vertex(1, 0, 1), 0, 0, 0.5)));
        Assert.Contains("2 parts", ex.Message);
        Assert.Equal(before, f.Model.Get(solid)!.Attrs[StudioModule.BodyKey]!.ToJsonString());
    }

    [Fact]
    public void Two_moves_of_the_same_edge_in_a_row_are_one_step_and_two_undo_steps()
    {
        var (f, box, _) = Box();
        f.Run("studio.moveSub", Move(box, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.25));
        Assert.Equal(2.25, Vol(f, box), 9);
        // The edge where the first move left it.
        var r = f.Run("studio.moveSub", Move(box, Edge(0, 0, 1.25, 2, 0, 1.25), 0, 0, 0.25))!;
        Assert.True((bool)r["merged"]!);
        var step = Assert.Single(Steps(f, box))!.AsObject();
        Assert.Equal(0.5, (double)step["by"]![2]!, 9);
        Assert.Equal("Move edge 0.50 m ↑", Features.Label(step));
        Assert.Equal(2.5, Vol(f, box), 9);
        Assert.Equal(6, Body(f, box).Faces.Length);

        f.Session.Undo();
        Assert.Equal(2.25, Vol(f, box), 9);
        Assert.Equal(0.25, (double)Assert.Single(Steps(f, box))!["by"]![2]!, 9);
        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.Empty(Steps(f, box));
        // Another corner after it is a step of its own.
        f.Run("studio.moveSub", Move(box, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.25));
        f.Run("studio.moveSub", Move(box, Vertex(2, 1, 1), 0, 0, 0.25));
        Assert.Equal(2, Steps(f, box).Count);
    }

    [Fact]
    public void A_pinned_line_across_a_face_is_neither_slid_nor_absorbed_by_a_move()
    {
        // A pinned shape is not moved nor deleted until unpinned (decision 449): sliding the line along its face moves it, and raising
        // it into a ridge removes it (absorbed), so both are refused, the solid and the line left as they were.
        var (f, box, _) = Box();
        var line = TopLine(f, box);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(line), ["pinned"] = true });
        var shape = f.Model.Get(line)!.Attrs["shape"]!.ToJsonString();
        foreach (var by in new[] { J3(0.5, 0, 0), J3(0, 0, 0.5) })
        {
            var ex = Assert.Throws<CommandException>(() => f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Line(line)), ["by"] = by }));
            Assert.Contains("pinned", ex.Message);
        }
        Assert.Equal(shape, f.Model.Get(line)!.Attrs["shape"]!.ToJsonString());
        Assert.Empty(Steps(f, box));
        Assert.Equal(2, Vol(f, box), 9);
        // Unpinned, it is raised and absorbed as any line.
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(line), ["pinned"] = false });
        f.Run("studio.moveSub", Move(box, Line(line), 0, 0, 0.5));
        Assert.Null(f.Model.Get(line));
    }

    [Fact]
    public void A_pinned_solid_takes_no_move_of_its_edges_nor_a_push_or_pull_of_its_faces()
    {
        // Decision 5359 (1), audit P1: a pinned Studio solid, whose grips the view hides, still took studio.moveSub and
        // studio.pushPull. Both are refused as a move of it is; unpinned, both work.
        var (f, box, _) = Box();
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(box), ["pinned"] = true });
        var moved = Assert.Throws<CommandException>(() => f.Run("studio.moveSub", Move(box, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.25)));
        Assert.Equal(Refusal.Pinned, moved.Code);
        var dry = Move(box, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.25);
        dry["dryRun"] = true;
        Assert.Equal(Refusal.Pinned, Assert.Throws<CommandException>(() => f.Run("studio.moveSub", dry)).Code);
        var push = new JsonObject { ["id"] = box, ["point"] = J3(1, 0.5, 1), ["normal"] = J3(0, 0, 1), ["distance"] = 0.5 };
        Assert.Equal(Refusal.Pinned, Assert.Throws<CommandException>(() => f.Run("studio.pushPull", push)).Code);
        Assert.Contains("pinned", (string)f.Session.Query("studio.subStar", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Edge(0, 0, 1, 2, 0, 1)) })!["refused"]!);
        Assert.Empty(Steps(f, box));
        Assert.Equal(2, Vol(f, box), 9);
        f.Run("element.pin", new JsonObject { ["ids"] = new JsonArray(box), ["pinned"] = false });
        f.Run("studio.pushPull", (JsonObject)push.DeepClone());
        Assert.Equal(3, Vol(f, box), 6);
        f.Run("studio.moveSub", Move(box, Edge(0, 0, 1.5, 2, 0, 1.5), 0, 0, 0.25));
    }

    [Fact]
    public void A_line_drawn_on_another_solid_is_not_moved_as_an_edge_of_the_one_named()
    {
        // Audit P11: moveSub checked only that a line picked lies on a face's plane, not on the solid named by id.
        var (f, box, _) = Box();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var profile = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = Rect(3, 0, 5, 1) })!["ids"]![0]!;
        var other = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = profile, ["depth"] = 1 }));
        var line = Id(f.Run("studio.onFace", new JsonObject
        {
            ["id"] = other, ["point"] = J3(4, 0.5, 1), ["normal"] = J3(0, 0, 1), ["open"] = true, ["outline"] = new JsonArray(J3(4, 0, 1), J3(4, 1, 1)),
        }), "sketchId");
        foreach (var by in new[] { J3(0.2, 0, 0), J3(0, 0, 0.5) })
        {
            var ex = Assert.Throws<CommandException>(() => f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Line(line)), ["by"] = by }));
            Assert.Contains("not drawn on a face", ex.Message);
        }
        Assert.Empty(Steps(f, box));
        Assert.NotNull(f.Model.Get(line));
        // On its own solid it rises as a ridge.
        f.Run("studio.moveSub", Move(other, Line(line), 0, 0, 0.5));
        Assert.Null(f.Model.Get(line));
    }

    [Fact]
    public void A_move_undone_by_the_next_move_of_the_same_corners_leaves_no_step()
    {
        // Up 0.25 then down 0.25 merges into one step moving by nothing: the step goes, the box as it was, one undo step each.
        var (f, box, _) = Box();
        f.Run("studio.moveSub", Move(box, Edge(0, 0, 1, 2, 0, 1), 0, 0, 0.25));
        var r = f.Run("studio.moveSub", Move(box, Edge(0, 0, 1.25, 2, 0, 1.25), 0, 0, -0.25))!;
        Assert.True((bool)r["merged"]!);
        Assert.Empty(Steps(f, box));
        Assert.Equal(2, Vol(f, box), 9);
        f.Session.Undo();
        Assert.Equal(0.25, (double)Assert.Single(Steps(f, box))!["by"]![2]!, 9);
    }

    [Fact]
    public void A_line_moved_within_its_face_slides_and_a_dry_run_writes_nothing()
    {
        var (f, box, _) = Box();
        var line = TopLine(f, box);
        var r = f.Run("studio.moveSub", Move(box, Line(line), 0.5, 0, 0))!;
        Assert.Equal("slide", (string)r["route"]!);
        Assert.Empty(Steps(f, box));
        var shape = Assert.IsType<Lapin.Drafting.Cad.Line>(Drafts.ShapeOf(f.Model.Get(line)!));
        var plane = RefPlanes.Of(f.Model.Get(f.Model.Get(line)!.Str("viewId")!)!);
        Assert.Equal(1.5, plane.World(shape.A).X, 9);
        Assert.Equal(2, Vol(f, box), 9);

        var dry = f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Line(line)), ["by"] = J3(0, 0, 1), ["dryRun"] = true })!;
        Assert.True((bool)dry["dryRun"]!);
        Assert.Empty(Steps(f, box));
        Assert.NotNull(f.Model.Get(line));
        // Refused the same as the move: the corner pushed through the bottom.
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Vertex(2, 1, 1)), ["by"] = J3(0, 0, -1.5), ["dryRun"] = true }));
        Assert.Contains("cross itself", ex.Message);
        Assert.Empty(Steps(f, box));
    }

    [Fact]
    public void Walls_SubD_thick_solids_placed_parts_and_references_are_refused_with_where_to_edit_them()
    {
        var f = F();
        string Refused(string id, JsonObject pick) => Assert.ThrowsAny<Exception>(() => f.Run("studio.moveSub", Move(id, pick, 0, 0, 0.5))).Message;

        var wall = f.Wall(0, 5, 4, 5, height: 3);
        Assert.Contains("is a wall: change it with its grips", Refused(wall, Vertex(0, 5, 3)));

        var subd = Id(f.Run("studio.subdCreate", new JsonObject { ["shape"] = "box", ["at"] = J3(10, 0, 0) }));
        Assert.Contains("SubD solid: move its points, edges and faces in its cage", Refused(subd, Vertex(10, 0, 1)));

        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var outline = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = Rect(20, 0, 24, 3) })!["ids"]![0]!;
        var thick = Id(f.Run("studio.box", new JsonObject { ["profileId"] = outline, ["thickness"] = 0.2, ["height"] = 2 }));
        Assert.Contains("thick solid", Refused(thick, Vertex(20, 0, 2)));

        var part = Id(f.Run("studio.createPart", new JsonObject
        {
            ["name"] = "Block",
            ["def"] = new JsonObject { ["bodies"] = new JsonArray(new JsonObject { ["name"] = "Body", ["plane"] = "xy", ["points"] = new JsonArray(J(0, 0), J(1, 0), J(1, 1), J(0, 1)), ["depth"] = 1 }) },
        }));
        var placed = Id(f.Run("studio.placePart", new JsonObject { ["typeId"] = part, ["storeyId"] = f.Storey, ["at"] = J(30, 0) }));
        Assert.Contains("placed part: change its part in the Parts editor", Refused(placed, Vertex(31, 1, 1)));

        // The query says the same, so the 3D view's chip can.
        var star = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = wall, ["picks"] = new JsonArray(Vertex(0, 5, 3)) })!;
        Assert.Contains("is a wall", (string)star["refused"]!);

        // A reference: the gable exported to IFC and opened in another project.
        var (g, box, _) = Box();
        g.Run("studio.moveSub", Move(box, Line(TopLine(g, box)), 0, 0, 0.5));
        var dir = Directory.CreateTempSubdirectory("lapin-movesub").FullName;
        try
        {
            var path = Path.Combine(dir, "gable.ifc");
            IfcExport.Write(g.Session, path, new IfcExportOptions(Geometry: "brep"));
            var h = F();
            IfcImport.Run(h.Session, path, null, out _);
            var reference = h.Model.Get(box)!;
            Assert.Null(reference.Str("operation"));
            var why = Assert.ThrowsAny<Exception>(() => h.Run("studio.moveSub", Move(box, Vertex(0, 0, 1), 0, 0, 0.5))).Message;
            Assert.Contains("reference from a file", why);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void The_gable_is_written_to_IFC_as_a_faceted_brep_of_its_seven_faces_and_volume()
    {
        var (f, box, _) = Box();
        f.Run("studio.moveSub", Move(box, Line(TopLine(f, box)), 0, 0, 0.5));
        var dir = Directory.CreateTempSubdirectory("lapin-movesub-ifc").FullName;
        try
        {
            var path = Path.Combine(dir, "gable.ifc");
            IfcExport.Write(f.Session, path, new IfcExportOptions(Geometry: "brep"));
            var text = File.ReadAllText(path);
            Assert.Contains($"'{box}'", text);
            Assert.DoesNotContain("IFCEXTRUDEDAREASOLID", text);
            var file = StepFile.Read(path);
            var brep = Assert.Single(file.OfType("IFCFACETEDBREP"));
            var faces = ((List<object?>)file.Get(brep[0])![0]!).Select(x => file.Get(x)!).ToList();
            Assert.Equal(7, faces.Count);
            var scale = text.Contains(".MILLI.,.METRE.") ? 1e-3 : 1;
            double volume = 0;
            foreach (var face in faces)
            {
                var bound = file.Get(((List<object?>)face[0]!)[0])!;
                var loop = file.Get(bound[0])!;
                var pts = ((List<object?>)loop[0]!).Select(x => (List<object?>)file.Get(x)![0]!).Select(c => new Vec3(Convert.ToDouble(c[0]), Convert.ToDouble(c[1]), Convert.ToDouble(c[2])) * scale).ToList();
                if (bound[1] is StepEnum { Value: "F" }) pts.Reverse();
                for (var i = 1; i + 1 < pts.Count; i++) volume += Vec3.Dot(pts[0], Vec3.Cross(pts[i], pts[i + 1])) / 6;
            }
            Assert.Equal(2.5, Math.Abs(volume), 9);
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Vertices_are_picked_before_edges_and_not_inside_a_curved_face()
    {
        var (f, box, _) = Box();
        JsonObject? At(double x, double y, double z, double nx, double ny, double nz, string id) => f.Session.Query("studio.subAt", new JsonObject
        {
            ["id"] = id, ["point"] = J3(x, y, z), ["normal"] = J3(nx, ny, nz), ["edges"] = true, ["vertices"] = true, ["reach"] = 0.05,
        }) as JsonObject;
        var v = At(1.98, 0.98, 1, 0, 0, 1, box)!;
        Assert.Equal("vertex", (string)v["kind"]!);
        Assert.Equal(2, (double)v["point"]![0]!, 9);
        Assert.Equal(3, v["normals"]!.AsArray().Count);
        Assert.Equal("edge", (string)At(1, 0.02, 1, 0, 0, 1, box)!["kind"]!);

        // A cylinder: a corner on its side passes over to the face; a facet seam is not an edge to move.
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var circle = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(10, 0), ["r"] = 1 } })!["ids"]![0]!;
        var cyl = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = circle, ["depth"] = 1 }));
        var side = Body(f, cyl).Faces.Select(fc => fc).First(fc => Math.Abs(fc.Normal.Normalized().Z) < 1e-6);
        var s = Body(f, cyl);
        var corner = s.Vertices[side.Outer[0]];
        var n = side.Normal.Normalized();
        var hit = At(corner.X - n.X * 1e-6, corner.Y - n.Y * 1e-6, 0.5, n.X, n.Y, n.Z, cyl)!;
        Assert.Equal("face", (string)hit["kind"]!);
        var top = At(corner.X * 0.999 + 10 * 0.001, corner.Y * 0.999, 1, 0, 0, 1, cyl)!;
        Assert.NotEqual("vertex", (string)top["kind"]!);
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("studio.moveSub", Move(cyl, Vertex(corner.X, corner.Y, 1), 0, 0, 0.5)));
        Assert.Contains("curved face", ex.Message);
    }

    [Fact]
    public void Sub_star_gives_the_corners_and_the_faces_round_them()
    {
        var (f, box, _) = Box();
        var star = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Edge(0, 0, 1, 2, 0, 1)) })!;
        Assert.Equal(2, star["vertices"]!.AsArray().Count);
        // The top, the front and the two ends.
        Assert.Equal(4, star["faces"]!.AsArray().Count);
        Assert.Equal(4, star["planes"]!.AsArray().Count);
        Assert.Null(star["refused"]);
        Assert.All(star["faces"]!.AsArray(), x => Assert.False((bool)x!["curved"]!));
    }

    /// <summary>A body solid: a block whose top is an n × n grid of tilted triangles (2 n² faces) with a peak in its middle (docs/plan-studio-move-edges.md §7).</summary>
    static string TerrainBlock(Fixture f, int n)
    {
        var rnd = new Random(601);
        var pos = new List<double>();
        var tri = new List<int>();
        // The top grid's points (heights 1 to 1.3 m), then the four bottom corners.
        for (var j = 0; j <= n; j++)
            for (var i = 0; i <= n; i++) pos.AddRange([i * 0.1, j * 0.1, i == n / 2 && j == n / 2 ? 2 : 1 + rnd.NextDouble() * 0.3]);
        int Top(int i, int j) => j * (n + 1) + i;
        var b0 = pos.Count / 3;
        pos.AddRange([0, 0, 0, n * 0.1, 0, 0, n * 0.1, n * 0.1, 0, 0, n * 0.1, 0]);
        for (var j = 0; j < n; j++)
            for (var i = 0; i < n; i++)
            {
                tri.AddRange([Top(i, j), Top(i + 1, j), Top(i + 1, j + 1)]);
                tri.AddRange([Top(i, j), Top(i + 1, j + 1), Top(i, j + 1)]);
            }
        tri.AddRange([b0, b0 + 2, b0 + 1, b0, b0 + 3, b0 + 2]);
        // The sides: fans from a bottom corner along the top's border.
        void Side(int c0, int c1, Func<int, int> along)
        {
            for (var k = 0; k < n; k++) tri.AddRange([c0, along(k + 1), along(k)]);
            tri.AddRange([c0, c1, along(n)]);
        }
        Side(b0, b0 + 1, k => Top(k, 0));
        Side(b0 + 1, b0 + 2, k => Top(n, k));
        Side(b0 + 2, b0 + 3, k => Top(n - k, n));
        Side(b0 + 3, b0, k => Top(0, n - k));
        var body = new JsonObject { ["positions"] = new JsonArray([.. pos.Select(v => (JsonNode)v)]), ["indices"] = new JsonArray([.. tri.Select(v => (JsonNode)v)]) };
        var mesh = Id(f.Run("element.createBody", new JsonObject { ["ifcClass"] = "IfcMember", ["storey"] = f.Storey, ["body"] = body, ["name"] = "Terrain block" }));
        return (string)f.Run("studio.fromElement", new JsonObject { ["ids"] = new JsonArray(mesh), ["keep"] = true })!["ids"]![0]!;
    }

    /// <summary>
    /// A vertex of a body solid of 20 000 faces moves in a time that grows with the body, not with its square (docs/plan-studio-move-edges.md §7,
    /// decision 4434: the vertex finding is one pass over the vertices, never one per face). Timed as a ratio against a body a quarter the size
    /// (Scaling, issue #81), not against the plan's 50 ms: that is an optimized build on an M1 Max, and CI's Debug build takes 35 to 130 ms
    /// for the same move, more when other tests share the runner.
    /// </summary>
    [Fact]
    public void A_vertex_of_a_twenty_thousand_face_body_moves_within_the_budget()
    {
        var f = F();
        var solid = TerrainBlock(f, 100);
        var s0 = Body(f, solid);
        Assert.True(s0.Faces.Length >= 20_000, $"{s0.Faces.Length} faces");
        Assert.Equal(0, Measure.OpenEdges(s0));
        var v0 = Vol(f, solid);

        // Its sides, fans from a bottom corner over the top's ragged edge, fold back where the edge climbs: each is still read as
        // one flat face (SolidFromMesh's folded fans), so the bottom corner, where two of them meet the bottom, is a corner of three
        // faces only.
        Assert.Equal(4, s0.Faces.Count(fc => Math.Abs(fc.Normal.Z) < 1e-9));
        // The bottom corner at the origin lowered 5 cm, as nudges are, 1 cm at a time: the two sides it is on slide in their planes,
        // the bottom folds at its ear (a triangle of 50 m² in plan, its apex 5 cm down); the stored body rewritten each time.
        for (var k = 0; k < 5; k++) f.Run("studio.moveSub", Move(solid, Vertex(0, 0, -0.01 * k), 0, 0, -0.01));
        Sound(Body(f, solid));
        Assert.Equal(v0 + 50 * 0.05 / 3, Vol(f, solid), 6);
        // The peak in the middle of the top (its six faces steep, so it is no corner of a curved face) raised 2 cm at a time.
        var v1 = Vol(f, solid);
        for (var k = 0; k < 4; k++) f.Run("studio.moveSub", Move(solid, Vertex(5, 5, 2 + 0.02 * k), 0, 0, 0.02));
        // Six triangles of 0.005 m² in plan each, raised 8 cm at their apex.
        Assert.Equal(v1 + 6 * 0.005 * 0.08 / 3, Vol(f, solid), 6);
        Sound(Body(f, solid));
        // The move's own work (its picks found, the kernel's move and every check, as the commit runs them; the dry run of §7) on this body
        // and on one of 5 000 faces, the same corner each: four times the faces, so four times the time when the move is a pass over the
        // body (measured 3.8 to 4 in Debug, idle or on four shared cores, and up to 6 in Release, where the small body takes 2 ms), sixteen
        // when it is a pass per face. Rebuilding and sending the element after any edit (a plain studio.place of it costs as much) is the
        // session's, not the move's.
        var small = F();
        var little = TerrainBlock(small, 50);
        Assert.True(Body(small, little).Faces.Length >= 5_000, "the small body is a quarter of the big one");
        void Dry(Fixture fx, string id, double z) =>
            fx.Run("studio.moveSub", new JsonObject { ["id"] = id, ["picks"] = new JsonArray(Vertex(0, 0, z)), ["by"] = J3(0, 0, -0.02), ["dryRun"] = true });
        Dry(small, little, 0); Dry(f, solid, -0.05);
        var best = Scaling.Best(6, () => Dry(small, little, 0), () => Dry(f, solid, -0.05));
        Assert.True(best[1] < best[0] * 9, $"the move took {best[0]:0.0} ms on 5 000 faces and {best[1]:0.0} ms on 20 000");
    }

    // S4 (docs/plan-studio-move-edges.md §9): several picks moved together, a hip ridge, a circle raised as a plateau, a curved edge whole.

    static string OnTop(Fixture f, string box, params double[][] pts) => Id(f.Run("studio.onFace", new JsonObject
    {
        ["id"] = box, ["point"] = J3(1, 0.5, 1), ["normal"] = J3(0, 0, 1), ["open"] = true,
        ["outline"] = new JsonArray([.. pts.Select(p => (JsonNode)J3(p[0], p[1], p[2]))]),
    }), "sketchId");

    [Fact]
    public void Two_opposite_top_edges_moved_together_are_one_step_and_one_undo_step()
    {
        var (f, box, _) = Box();
        var r = f.Run("studio.moveSub", new JsonObject
        {
            ["id"] = box, ["picks"] = new JsonArray(Edge(0, 0, 1, 2, 0, 1), Edge(0, 1, 1, 2, 1, 1)), ["by"] = J3(0, 0, 0.5),
        })!;
        Assert.Equal("step", (string)r["route"]!);
        Assert.Equal(3, Vol(f, box), 9);
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        var step = Assert.Single(Steps(f, box))!.AsObject();
        Assert.Equal("Move 2 edges 0.50 m ↑", Features.Label(step));
        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.Empty(Steps(f, box));
    }

    [Fact]
    public void A_hip_ridge_from_lines_drawn_on_the_top_raises_its_two_points_the_lines_absorbed()
    {
        var (f, box, _) = Box();
        double[] r1 = [0.5, 0.5, 1], r2 = [1.5, 0.5, 1];
        var lines = new[]
        {
            OnTop(f, box, r1, r2), OnTop(f, box, [0, 0, 1], r1), OnTop(f, box, [0, 1, 1], r1), OnTop(f, box, r2, [2, 0, 1]), OnTop(f, box, r2, [2, 1, 1]),
        };
        // The ridge's end is picked as a vertex of the lines drawn there, though it is no corner of the box yet.
        var at = (JsonObject)f.Session.Query("studio.subAt", new JsonObject
        {
            ["id"] = box, ["point"] = J3(0.51, 0.49, 1), ["normal"] = J3(0, 0, 1), ["edges"] = true, ["vertices"] = true, ["reach"] = 0.05,
        })!;
        Assert.Equal("vertex", (string)at["kind"]!);
        Assert.Equal(0.5, (double)at["point"]![0]!, 9);
        var draft = (string)at["draftId"]!;
        Assert.Contains(draft, lines);
        // The lines met there, and those meeting them: the ridge and its four hips.
        Assert.Equal(5, at["lines"]!.AsArray().Count);
        Assert.Null(at["moveRefused"]);

        JsonObject OnLine(double[] p) => new() { ["kind"] = "vertex", ["point"] = J3(p[0], p[1], p[2]), ["draftId"] = draft };
        var r = f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(OnLine(r1), OnLine(r2)), ["by"] = J3(0, 0, 0.5) })!;
        Assert.Equal(5, r["absorbed"]!.AsArray().Count);
        Assert.All(lines, l => Assert.Null(f.Model.Get(l)));
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(9, s.Faces.Length);
        Assert.Equal(0, (int)r["folded"]!);
        Assert.Equal(2 + 2.5 / 6, Vol(f, box), 9);
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
        Assert.Single(Steps(f, box));

        // Found again on a deeper box: the ridge 0.5 m over its top.
        f.Run("element.update", new JsonObject { ["id"] = box, ["attrs"] = new JsonObject { ["depth"] = 1.2 } });
        Assert.Null(f.Session.Geometry(box)!.Diagnostics);
        Assert.Equal(2.4 + 2.5 / 6, Vol(f, box), 9);
        Assert.Equal(1.7, Body(f, box).Vertices.Max(v => v.Z), 9);

        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.All(lines, l => Assert.NotNull(f.Model.Get(l)));
    }

    [Fact]
    public void A_hip_roof_drawn_by_hand_one_chain_and_two_lines_meeting_its_ends_within_a_millimetre_is_raised()
    {
        // As the Line tool draws it (a tutorial film's find, 01.01.2027): a corner to the ridge's ends to the other corner in one
        // chain, then the two other hips, their ends clicked on the ridge's within 0.4 mm and on the corners within 0.3 mm. Before,
        // the hips were looked for only exactly at the ridge's ends: "the line does not reach the face's edges at both ends".
        var (f, box, _) = Box();
        double[] r1 = [0.5, 0.5, 1], r2 = [1.5, 0.5, 1];
        var chain = OnTop(f, box, [0, 0, 1], r1, r2, [2, 0, 1]);
        var hips = new[] { OnTop(f, box, [0.0003, 1, 1], [0.5003, 0.4998, 1]), OnTop(f, box, [1.4997, 0.5002, 1], [2, 0.9997, 1]) };
        JsonObject OnLine(double[] p) => new() { ["kind"] = "vertex", ["point"] = J3(p[0], p[1], p[2]), ["draftId"] = chain };
        var r = f.Run("studio.moveSub", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(OnLine(r1), OnLine(r2)), ["by"] = J3(0, 0, 0.5) })!;
        Assert.Equal(3, r["absorbed"]!.AsArray().Count);
        Assert.Null(f.Model.Get(chain));
        Assert.All(hips, l => Assert.Null(f.Model.Get(l)));
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(9, s.Faces.Length);
        Assert.Equal(2 + 2.5 / 6, Vol(f, box), 3);
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
        // The step kept finds the hips' ends again (welded to the corners and the ridge's ends) on a deeper box.
        f.Run("element.update", new JsonObject { ["id"] = box, ["attrs"] = new JsonObject { ["depth"] = 1.2 } });
        Assert.Null(f.Session.Geometry(box)!.Diagnostics);
        Assert.Equal(9, Body(f, box).Faces.Length);
        Assert.Equal(1.7, Body(f, box).Vertices.Max(v => v.Z), 9);
    }

    [Fact]
    public void A_circle_drawn_on_the_top_raised_is_a_cylinder_standing_on_it()
    {
        var (f, box, _) = Box();
        var circle = Id(f.Run("studio.onFace", new JsonObject
        {
            ["id"] = box, ["point"] = J3(1, 0.5, 1), ["normal"] = J3(0, 0, 1), ["circle"] = new JsonObject { ["center"] = J3(1, 0.5, 1), ["radius"] = 0.3 },
        }), "sketchId");
        var at = (JsonObject)f.Session.Query("studio.subAt", new JsonObject
        {
            ["id"] = box, ["point"] = J3(1.3, 0.5, 1), ["normal"] = J3(0, 0, 1), ["edges"] = true, ["reach"] = 0.05,
        })!;
        Assert.Equal("line", (string)at["kind"]!);
        Assert.True((bool)at["closed"]!);
        Assert.True((bool)at["across"]!);

        var r = f.Run("studio.moveSub", Move(box, Line(circle), 0, 0, 0.4))!;
        Assert.Equal("step", (string)r["route"]!);
        Assert.Equal(circle, (string)r["absorbed"]![0]!);
        var s = Body(f, box);
        Sound(s);
        var disc = s.Faces.Single(fc => fc.Normal.Normalized().Z > 0.999 && fc.Outer.All(i => Math.Abs(s.Vertices[i].Z - 1.4) < 1e-9));
        var sides = disc.Outer.Length;
        Assert.True(sides >= 16, $"the circle's chords: {sides}");
        // The box's six faces, the disc and one flat side per chord of the circle drawn.
        Assert.Equal(6 + 1 + sides, s.Faces.Length);
        var area = VecMath.NewellNormal([.. disc.Outer.Select(i => s.Vertices[i])]).Length;
        Assert.Equal(2 + area * 0.4, Vol(f, box), 9);
        Assert.Equal(Math.PI * 0.09, area, 2);
        Assert.Equal("Move line 0.40 m ↑", Features.Label(Assert.Single(Steps(f, box))!.AsObject()));
        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.NotNull(f.Model.Get(circle));
    }

    [Fact]
    public void A_cylinders_rim_is_picked_as_one_curved_edge_and_moved_whole()
    {
        var (f, _, _) = Box();
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var circle = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(10, 0), ["r"] = 1 } })!["ids"]![0]!;
        var cyl = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = circle, ["depth"] = 1 }));
        var before = Body(f, cyl);
        var rim = before.Vertices.Where(v => v.Z > 0.5).ToList();
        // A chord of the top circle, picked near its middle: the whole circle, movable.
        var a = rim.OrderBy(v => Math.Atan2(v.Y, v.X - 10)).First();
        var b = rim.Where(v => v != a).OrderBy(v => (v - a).Length).First();
        var mid = (a + b) * 0.5;
        var at = (JsonObject)f.Session.Query("studio.subAt", new JsonObject
        {
            ["id"] = cyl, ["point"] = J3(mid.X + (10 - mid.X) * 0.01, mid.Y * 0.99, 1), ["normal"] = J3(0, 0, 1), ["edges"] = true, ["reach"] = 0.05,
        })!;
        Assert.Equal("edge", (string)at["kind"]!);
        Assert.Null(at["moveRefused"]);
        Assert.Equal(rim.Count, at["chain"]!.AsArray().Count);
        Assert.True((bool)at["closed"]!);
        var star = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = cyl, ["picks"] = new JsonArray(Edge(a.X, a.Y, a.Z, b.X, b.Y, b.Z)) })!;
        Assert.Equal(rim.Count, star["vertices"]!.AsArray().Count);

        var r = f.Run("studio.moveSub", Move(cyl, Edge(a.X, a.Y, a.Z, b.X, b.Y, b.Z), 0.3, 0, 0))!;
        Assert.Equal(0, (int)r["folded"]!);
        var s = Body(f, cyl);
        Sound(s);
        // An oblique cylinder: its facets those of the drawn circle, still flat, its volume the same.
        Assert.Equal(before.Faces.Length, s.Faces.Length);
        Assert.Equal(Measure.Volume(before), Vol(f, cyl), 9);
        Assert.Equal(11.3, s.Vertices.Where(v => v.Z > 0.5).Max(v => v.X), 6);
        Assert.Equal("Move curved edge 0.30 m", Features.Label(Assert.Single(Steps(f, cyl))!.AsObject()));
        // Found again when the cylinder is taller.
        f.Run("element.update", new JsonObject { ["id"] = cyl, ["attrs"] = new JsonObject { ["depth"] = 1.5 } });
        Assert.Null(f.Session.Geometry(cyl)!.Diagnostics);
        Assert.Equal(11.3, Body(f, cyl).Vertices.Where(v => v.Z > 1.2).Max(v => v.X), 6);
    }

    static JsonObject Face(double px, double py, double pz, double nx, double ny, double nz) => new() { ["kind"] = "face", ["point"] = J3(px, py, pz), ["normal"] = J3(nx, ny, nz) };

    /// <summary>
    /// A face picked and moved by the gizmo's arrow (decision 5314): its outline moves whole, its neighbours following. Along its normal
    /// the top is pushed up (a push/pull); along X the top slides, the ends lean and stay flat; one step ("Move face"), one undo step,
    /// found again when the depth changes, and the star gives the face's four corners.
    /// </summary>
    [Fact]
    public void A_face_moved_along_its_normal_is_pushed_and_across_it_slides_the_neighbours_leaning()
    {
        var (f, box, _) = Box();
        var star = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = box, ["picks"] = new JsonArray(Face(1, 0.5, 1, 0, 0, 1)) })!;
        Assert.Null(star["refused"]);
        Assert.Equal(4, star["vertices"]!.AsArray().Count);
        Assert.All(star["vertices"]!.AsArray(), v => Assert.Equal(1, (double)v![2]!, 9));
        // The top and its four sides.
        Assert.Equal(5, star["faces"]!.AsArray().Count);

        var r = f.Run("studio.moveSub", Move(box, Face(1, 0.5, 1, 0, 0, 1), 0, 0, 0.5))!;
        Assert.Equal("step", (string)r["route"]!);
        Assert.Equal(0, (int)r["folded"]!);
        Assert.Equal(3, Vol(f, box), 9);
        var s = Body(f, box);
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        Assert.Equal(1.5, s.Vertices.Max(v => v.Z), 9);
        var step = Assert.Single(Steps(f, box))!.AsObject();
        Assert.Equal("Move face 0.50 m ↑", Features.Label(step));
        f.Session.Undo();
        Assert.Equal(2, Vol(f, box), 9);
        Assert.Empty(Steps(f, box));

        // Across its normal: the top slides 0.5 m along X, the ends lean, the volume unchanged (a parallelepiped).
        f.Run("studio.moveSub", Move(box, Face(1, 0.5, 1, 0, 0, 1), 0.5, 0, 0));
        s = Body(f, box);
        Sound(s);
        Assert.Equal(6, s.Faces.Length);
        Assert.Equal(2, Vol(f, box), 9);
        Assert.Equal(2.5, s.Vertices.Where(v => v.Z > 0.5).Max(v => v.X), 9);
        Assert.Equal(2, s.Vertices.Where(v => v.Z < 0.5).Max(v => v.X), 9);
        // Found again when the box is taller: the top still slid.
        f.Run("element.update", new JsonObject { ["id"] = box, ["attrs"] = new JsonObject { ["depth"] = 1.5 } });
        Assert.Null(f.Session.Geometry(box)!.Diagnostics);
        Assert.Equal(2.5, Body(f, box).Vertices.Where(v => v.Z > 1.2).Max(v => v.X), 9);
    }

    [Fact]
    public void A_side_face_moved_out_and_a_cylinders_top_moved_whole_and_a_curved_facet_refused()
    {
        var (f, box, _) = Box();
        // The east end (x = 2) pushed 0.5 m east: the box 2.5 m long.
        f.Run("studio.moveSub", Move(box, Face(2, 0.5, 0.5, 1, 0, 0), 0.5, 0, 0));
        Assert.Equal(2.5, Vol(f, box), 9);
        Sound(Body(f, box));

        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var circle = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = plan, ["shape"] = new JsonObject { ["type"] = "circle", ["c"] = J(10, 0), ["r"] = 1 } })!["ids"]![0]!;
        var cyl = Id(f.Run("studio.extrude", new JsonObject { ["profileId"] = circle, ["depth"] = 1 }));
        var before = Body(f, cyl);
        var rim = before.Vertices.Count(v => v.Z > 0.5);
        // A facet of the side is the chord rule's: refused, in the kernel's words, by the star and by the command.
        var facet = before.Faces.First(x => Math.Abs(x.Normal.Normalized().Z) < 0.1);
        var c = facet.Outer.Aggregate(Vec3.Zero, (acc, i) => acc + before.Vertices[i]) * (1.0 / facet.Outer.Length);
        var n = facet.Normal.Normalized();
        var side = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = cyl, ["picks"] = new JsonArray(Face(c.X, c.Y, c.Z, n.X, n.Y, n.Z)) })!;
        Assert.Contains("curved face", (string)side["refused"]!);
        var ex = Assert.ThrowsAny<Exception>(() => f.Run("studio.moveSub", Move(cyl, Face(c.X, c.Y, c.Z, n.X, n.Y, n.Z), n.X * 0.1, n.Y * 0.1, 0)));
        Assert.Contains("curved face", ex.Message);

        var star = (JsonObject)f.Session.Query("studio.subStar", new JsonObject { ["id"] = cyl, ["picks"] = new JsonArray(Face(10, 0, 1, 0, 0, 1)) })!;
        Assert.Null(star["refused"]);
        Assert.Equal(rim, star["vertices"]!.AsArray().Count);
        // The top moved 0.3 m east: an oblique cylinder, its rim one curve in the step.
        f.Run("studio.moveSub", Move(cyl, Face(10, 0, 1, 0, 0, 1), 0.3, 0, 0));
        var s = Body(f, cyl);
        Sound(s);
        Assert.Equal(Measure.Volume(before), Vol(f, cyl), 9);
        Assert.Equal(11.3, s.Vertices.Where(v => v.Z > 0.5).Max(v => v.X), 6);
        var step = Assert.Single(Steps(f, cyl))!.AsObject();
        Assert.Equal("curve", (string)Assert.Single(step["picks"]!.AsArray())!["kind"]!);
        Assert.Equal("Move face 0.30 m", Features.Label(step));
    }
}
