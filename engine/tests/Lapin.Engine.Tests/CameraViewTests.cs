using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Cameras (forum topic 660, docs/plan-render.md S8, decisions 5040–5042): a camera is a saved 3D view placed on a level, its
/// eye derived from its camera (never kept), drawn in that level's plans on the screen as a body, a view cone and a target,
/// hidden by the Cameras annotation category; <c>view.setCamera</c> takes part of a camera (the eye, the target, the lens),
/// and {3D} keeps its lens.
/// </summary>
public sealed class CameraViewTests
{
    static Fixture F() => new(new ArchitectureModule());
    static string Id(JsonNode? r) => (string)r!["id"]!;
    static JsonObject Cam(Fixture f, string id) => (JsonObject)f.Model.Get(id)!.Attrs["camera"]!;
    static double N(JsonNode? n) => Json.Number(n) ?? double.NaN;
    static JsonObject Drawing(Fixture f, string view) =>
        (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = view })!;
    static JsonObject? Mark(JsonObject d, string id) => ((JsonArray)d["marks"]!).Select(m => (JsonObject)m!).FirstOrDefault(m => (string?)m["id"] == id);

    static string Place(Fixture f, double ex = 0, double ey = 0, double tx = 10, double ty = 0) =>
        Id(f.Run("view.placeCamera", new JsonObject { ["eye"] = new JsonArray(ex, ey), ["target"] = new JsonArray(tx, ty), ["storeyId"] = f.Storey }));

    [Fact]
    public void A_camera_placed_in_plan_is_a_saved_3d_view_looking_level_from_eye_height()
    {
        var f = F();
        var id = Place(f, 0, 0, 10, 0);
        var v = f.Model.Get(id)!;
        Assert.Equal("3d", v.Str("kind"));
        Assert.Equal(f.Storey, v.Str(Cameras.StoreyKey));
        Assert.Equal("Camera 1", v.Name);
        var c = Cam(f, id);
        // Looking east, level, 10 m to its target; both at 1.60 m above the level (at 0).
        Assert.Equal(0, N(c["azimuth"]), 9);
        Assert.Equal(0, N(c["pitch"]), 9);
        Assert.Equal(10, N(c["distance"]), 9);
        Assert.Equal(1.6, N(c["target"]![2]), 9);
        var eye = Cameras.Eye(c);
        Assert.Equal(0, eye.X, 9); Assert.Equal(0, eye.Y, 9); Assert.Equal(1.6, eye.Z, 9);
        // The second one is Camera 2; one undo step takes it away.
        Assert.Equal("Camera 2", f.Model.Get(Place(f, 1, 1, 2, 5))!.Name);
        f.Session.Undo();
        Assert.Single(f.Model.OfClass(Views.Class), x => x.Str(Cameras.StoreyKey) != null);
    }

    [Fact]
    public void The_eye_and_the_target_are_derived_from_the_camera_and_back()
    {
        var c = Cameras.FromLook(new Lapin.Geometry.Vec3(2, 3, 1.5), new Lapin.Geometry.Vec3(2, 13, 4));
        var eye = Cameras.Eye(c);
        Assert.Equal(2, eye.X, 9); Assert.Equal(3, eye.Y, 9); Assert.Equal(1.5, eye.Z, 9);
        Assert.Equal(Math.PI / 2, N(c["azimuth"]), 9);
        Assert.Equal(Math.Atan2(2.5, 10), N(c["pitch"]), 9);
        Assert.Equal(Math.Sqrt(100 + 6.25), N(c["distance"]), 9);
        Assert.Throws<CommandException>(() => Cameras.FromLook(new Lapin.Geometry.Vec3(1, 1, 1), new Lapin.Geometry.Vec3(1, 1, 1)));
    }

    [Fact]
    public void Part_of_a_camera_set_keeps_the_rest_the_eye_keeps_the_target_and_the_target_the_eye()
    {
        var f = F();
        var id = Place(f, 0, 0, 10, 0);
        // The eye moved: the target stays where it was.
        f.Run("view.setCamera", new JsonObject { ["id"] = id, ["camera"] = new JsonObject { ["eye"] = new JsonArray(0, -10, 1.6) } });
        var c = Cam(f, id);
        Assert.Equal(10, N(c["target"]![0]), 9);
        Assert.Equal(0, N(c["target"]![1]), 9);
        Assert.Equal(Math.Sqrt(200), N(c["distance"]), 9);
        Assert.Equal(Math.PI / 4, N(c["azimuth"]), 9);
        // The target moved alone: the eye stays.
        f.Run("view.setCamera", new JsonObject { ["id"] = id, ["camera"] = new JsonObject { ["target"] = new JsonArray(0, 0, 1.6) } });
        var eye = Cameras.Eye(Cam(f, id));
        Assert.Equal(0, eye.X, 9); Assert.Equal(-10, eye.Y, 9);
        Assert.Equal(Math.PI / 2, N(Cam(f, id)["azimuth"]), 9);
        // The lens alone: the pose stays; a two-point perspective kept only when on.
        f.Run("view.setCamera", new JsonObject { ["id"] = id, ["camera"] = new JsonObject { ["fov"] = 60, ["twoPoint"] = true } });
        Assert.Equal(60, N(Cam(f, id)["fov"]), 9);
        Assert.True((bool)Cam(f, id)["twoPoint"]!);
        Assert.Equal(10, N(Cam(f, id)["distance"]), 9);
        f.Run("view.setCamera", new JsonObject { ["id"] = id, ["camera"] = new JsonObject { ["twoPoint"] = false, ["ortho"] = true } });
        Assert.Null(Cam(f, id)["twoPoint"]);
        Assert.True((bool)Cam(f, id)["ortho"]!);
        // Each change one undo step.
        f.Session.Undo();
        Assert.True((bool)Cam(f, id)["twoPoint"]!);
        // The eye on its target is refused.
        Assert.Throws<CommandException>(() => f.Run("view.setCamera", new JsonObject { ["id"] = id, ["camera"] = new JsonObject { ["eye"] = new JsonArray(0, 0, 1.6) } }));
    }

    [Fact]
    public void A_whole_camera_is_kept_as_before()
    {
        var f = F();
        var v = Id(f.Run("view.create", new JsonObject { ["kind"] = "3d" }));
        var camera = new JsonObject { ["azimuth"] = 0.8, ["pitch"] = -0.4, ["distance"] = 25, ["target"] = new JsonArray(3, 2, 1), ["ortho"] = true };
        f.Run("view.setCamera", new JsonObject { ["id"] = v, ["camera"] = camera.DeepClone() });
        Assert.Equal(camera.ToJsonString(), Cam(f, v).ToJsonString());
    }

    [Fact]
    public void The_project_3d_view_keeps_its_lens_only_and_nothing_until_it_is_set()
    {
        var f = F();
        Assert.Null(GraphicsSets.As3dView(f.Model).Attrs["camera"]);
        f.Run("view.setCamera", new JsonObject { ["id"] = "3d", ["camera"] = new JsonObject { ["fov"] = 35, ["ortho"] = false, ["azimuth"] = 1, ["pitch"] = -0.3, ["distance"] = 20, ["target"] = new JsonArray(0, 0, 0) } });
        var lens = (JsonObject)GraphicsSets.As3dView(f.Model).Attrs["camera"]!;
        Assert.Equal(35, N(lens["fov"]), 9);
        Assert.Null(lens["azimuth"]);
        Assert.Null(lens["target"]);
        f.Run("view.setCamera", new JsonObject { ["id"] = "3d", ["camera"] = new JsonObject { ["twoPoint"] = true } });
        lens = (JsonObject)GraphicsSets.As3dView(f.Model).Attrs["camera"]!;
        Assert.Equal(35, N(lens["fov"]), 9);
        Assert.True((bool)lens["twoPoint"]!);
        // Saved as a view of its own, the copy takes no lens without a pose (the interface sets the camera it shows).
        var copy = Id(f.Run("view.duplicate", new JsonObject { ["id"] = "3d" }));
        Assert.Null(f.Model.Get(copy)!.Attrs["camera"]);
        f.Session.Undo(); f.Session.Undo();
        Assert.Null(((JsonObject)GraphicsSets.As3dView(f.Model).Attrs["camera"]!)["twoPoint"]);
    }

    [Fact]
    public void A_placed_camera_is_drawn_in_its_level_plans_on_the_screen_and_hidden_by_its_category()
    {
        var f = F();
        var id = Place(f, 0, 0, 10, 0);
        var plan = Id(f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = f.Storey }));
        var mark = Mark(Drawing(f, plan), id);
        Assert.NotNull(mark);
        var data = (JsonObject)mark!["data"]!;
        Assert.Equal(0, N(data["eye"]![0]), 6);
        Assert.Equal(10, N(data["target"]![0]), 6);
        Assert.Equal(1.6, N(data["eyeHeight"]), 6);
        // Not on paper: a camera is a view, never printed.
        Assert.DoesNotContain(Views.Render(f.Session.Reader, f.Model.Get(plan)!, print: true).Marks, m => m.Owner == id);
        // A saved 3D view not placed draws nothing.
        var free = Id(f.Run("view.create", new JsonObject { ["kind"] = "3d", ["camera"] = new JsonObject { ["azimuth"] = 0, ["pitch"] = 0, ["distance"] = 5, ["target"] = new JsonArray(0, 0, 0) } }));
        Assert.Null(Mark(Drawing(f, plan), free));
        // Cameras hidden in the plan's graphics.
        Assert.Contains("cameras", VisibilityGraphics.AnnotationCategories);
        f.Run("view.graphics", new JsonObject { ["id"] = plan, ["annotation"] = "cameras", ["value"] = new JsonObject { ["hidden"] = true } });
        Assert.Null(Mark(Drawing(f, plan), id));
    }

    [Fact]
    public void A_saved_3d_view_is_put_in_plan_and_taken_out()
    {
        var f = F();
        var v = Id(f.Run("view.create", new JsonObject { ["kind"] = "3d", ["camera"] = new JsonObject { ["azimuth"] = 0, ["pitch"] = -0.2, ["distance"] = 5, ["target"] = new JsonArray(4, 0, 1) } }));
        f.Run("view.placeCamera", new JsonObject { ["id"] = v, ["storeyId"] = f.Storey });
        Assert.Equal(f.Storey, f.Model.Get(v)!.Str(Cameras.StoreyKey));
        Assert.Equal(5, N(Cam(f, v)["distance"]), 9);
        f.Run("view.placeCamera", new JsonObject { ["id"] = v, ["storeyId"] = null });
        Assert.Null(f.Model.Get(v)!.Str(Cameras.StoreyKey));
    }

    [Fact]
    public void Move_and_rotate_carry_the_eye_and_the_target_together()
    {
        var f = F();
        var id = Place(f, 0, 0, 10, 0);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(2, 3) });
        var eye = Cameras.Eye(Cam(f, id));
        Assert.Equal(2, eye.X, 6); Assert.Equal(3, eye.Y, 6); Assert.Equal(1.6, eye.Z, 6);
        Assert.Equal(12, N(Cam(f, id)["target"]![0]), 6);
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = new JsonArray(2, 3), ["angle"] = 90 });
        eye = Cameras.Eye(Cam(f, id));
        Assert.Equal(2, eye.X, 6); Assert.Equal(3, eye.Y, 6);
        Assert.Equal(Math.PI / 2, N(Cam(f, id)["azimuth"]), 6);
        Assert.Equal(13, N(Cam(f, id)["target"]![1]), 6);
    }
}
