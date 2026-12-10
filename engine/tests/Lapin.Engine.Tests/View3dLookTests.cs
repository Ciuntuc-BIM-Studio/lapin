using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// A 3D view's sun and render preset, kept with the view in the project, and the project's default day and hour (T3 step 4b,
/// decisions 2630-2633; before, the sun lived in the session and the preset on the computer): one undo step each, the old
/// default for a view and a project that keep none, saved and opened again.
/// </summary>
public class View3dLookTests
{
    static string Saved3d(Fixture f) => (string)f.Run("view.create", new JsonObject { ["kind"] = "3d", ["name"] = "Street" })!["id"]!;

    [Fact]
    public void A_view_and_a_project_that_keep_none_show_the_sun_off_today_at_14()
    {
        var f = new Fixture();
        var v = f.Model.Get(Saved3d(f))!;
        Assert.Equal((false, (string?)null, View3dLook.DefaultHour), View3dLook.SunOf(f.Model, v));
        Assert.Equal((false, (string?)null, View3dLook.DefaultHour), View3dLook.SunOf(f.Model, GraphicsSets.As3dView(f.Model)));
        // A project saved before decision 2630: nothing to upgrade, the attributes are simply missing.
        Assert.Null(v.Attrs[View3dLook.SunKey]);
        Assert.Null(v.Attrs[View3dLook.RenderKey]);
        Assert.Null(Spatial.Project(f.Model)!.Attrs[View3dLook.SunDefaultsKey]);
    }

    [Fact]
    public void A_saved_3d_views_sun_is_its_own_each_change_one_undo_step()
    {
        var f = new Fixture();
        var id = Saved3d(f);
        var other = Saved3d(f);
        f.Run("view.setSun", new JsonObject { ["id"] = id, ["on"] = true });
        f.Run("view.setSun", new JsonObject { ["id"] = id, ["date"] = "2026-06-21", ["hour"] = 9.6 });
        Assert.Equal((true, "2026-06-21", 9.5), View3dLook.SunOf(f.Model, f.Model.Get(id)!));
        // The other view is untouched.
        Assert.Equal((false, (string?)null, View3dLook.DefaultHour), View3dLook.SunOf(f.Model, f.Model.Get(other)!));
        f.Session.Undo();
        Assert.Equal((true, (string?)null, View3dLook.DefaultHour), View3dLook.SunOf(f.Model, f.Model.Get(id)!));
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs[View3dLook.SunKey]);
    }

    [Fact]
    public void The_projects_3d_view_keeps_its_sun_in_the_project()
    {
        var f = new Fixture();
        f.Run("view.setSun", new JsonObject { ["id"] = GraphicsSets.View3d, ["on"] = true, ["hour"] = 17 });
        Assert.Equal((true, (string?)null, 17.0), View3dLook.SunOf(f.Model, GraphicsSets.As3dView(f.Model)));
        Assert.NotNull((Spatial.Project(f.Model)!.Attrs["view3d"] as JsonObject)?[View3dLook.SunKey]);
        f.Session.Undo();
        Assert.False(View3dLook.SunOf(f.Model, GraphicsSets.As3dView(f.Model)).On);
    }

    [Fact]
    public void A_view_that_says_no_day_or_hour_shows_the_projects_default_and_its_own_wins()
    {
        var f = new Fixture();
        var id = Saved3d(f);
        f.Run("project.setSunDefaults", new JsonObject { ["date"] = "2026-12-21", ["hour"] = 11 });
        Assert.Equal((false, "2026-12-21", 11.0), View3dLook.SunOf(f.Model, f.Model.Get(id)!));
        f.Run("view.setSun", new JsonObject { ["id"] = id, ["hour"] = 16 });
        Assert.Equal((false, "2026-12-21", 16.0), View3dLook.SunOf(f.Model, f.Model.Get(id)!));
        // Taken off again: the default once more.
        f.Run("view.setSun", new JsonObject { ["id"] = id, ["hour"] = null });
        Assert.Equal(11.0, View3dLook.SunOf(f.Model, f.Model.Get(id)!).Hour);
        f.Run("project.setSunDefaults", new JsonObject { ["date"] = null, ["hour"] = null });
        Assert.Null(Spatial.Project(f.Model)!.Attrs[View3dLook.SunDefaultsKey]);
        f.Session.Undo();
        Assert.Equal((false, "2026-12-21", 11.0), View3dLook.SunOf(f.Model, f.Model.Get(id)!));
    }

    [Fact]
    public void A_bad_day_hour_or_view_is_refused()
    {
        var f = new Fixture();
        var id = Saved3d(f);
        Assert.ThrowsAny<Exception>(() => f.Run("view.setSun", new JsonObject { ["id"] = id, ["date"] = "21 June" }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setSun", new JsonObject { ["id"] = id, ["hour"] = 24 }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setSun", new JsonObject { ["id"] = id, ["on"] = "yes" }));
        Assert.ThrowsAny<Exception>(() => f.Run("project.setSunDefaults", new JsonObject { ["date"] = "2026-02-30" }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setSun", new JsonObject { ["id"] = "plan:" + f.Storey, ["on"] = true }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setRenderPreset", new JsonObject { ["id"] = "plan:" + f.Storey, ["dof"] = true }));
        Assert.Null(f.Model.Get(id)!.Attrs[View3dLook.SunKey]);
    }

    [Fact]
    public void The_render_preset_is_kept_with_the_view_one_step_a_change_defaults_leaving_no_field()
    {
        var f = new Fixture();
        var id = Saved3d(f);
        f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["resolution"] = "custom", ["width"] = 2400.4, ["height"] = 1600, ["format"] = "jpeg" });
        f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["dof"] = true, ["fStop"] = 4, ["focus"] = 12.5, ["ev"] = 1.5, ["wb"] = 4200 });
        var p = (JsonObject)f.Model.Get(id)!.Attrs[View3dLook.RenderKey]!;
        Assert.Equal("custom", (string?)p["resolution"]);
        Assert.Equal(2400, (double)p["width"]!);
        Assert.Equal("jpeg", (string?)p["format"]);
        Assert.True((bool)p["dof"]!);
        Assert.Equal(4200, (double)p["wb"]!);
        // The view's exposure and white balance again: the fields go.
        f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["ev"] = null, ["wb"] = "view" });
        p = (JsonObject)f.Model.Get(id)!.Attrs[View3dLook.RenderKey]!;
        Assert.Null(p["ev"]);
        Assert.Null(p["wb"]);
        f.Session.Undo();
        f.Session.Undo();
        Assert.Null(((JsonObject)f.Model.Get(id)!.Attrs[View3dLook.RenderKey]!)["dof"]);
        f.Session.Undo();
        Assert.Null(f.Model.Get(id)!.Attrs[View3dLook.RenderKey]);
        Assert.ThrowsAny<Exception>(() => f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["resolution"] = "12k" }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["samples"] = 512 }));
        Assert.ThrowsAny<Exception>(() => f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["wb"] = 50000 }));
        // {3D} keeps its own in the project.
        f.Run("view.setRenderPreset", new JsonObject { ["id"] = GraphicsSets.View3d, ["format"] = "png16" });
        Assert.Equal("png16", (string?)(GraphicsSets.As3dView(f.Model).Attrs[View3dLook.RenderKey] as JsonObject)?["format"]);
    }

    [Fact]
    public void Saved_and_opened_again_the_view_and_the_project_keep_them_and_a_duplicate_takes_them()
    {
        var f = new Fixture();
        var id = Saved3d(f);
        f.Run("view.setSun", new JsonObject { ["id"] = id, ["on"] = true, ["date"] = "2026-03-21", ["hour"] = 8.25 });
        f.Run("view.setRenderPreset", new JsonObject { ["id"] = id, ["resolution"] = "4k", ["dof"] = true });
        f.Run("project.setSunDefaults", new JsonObject { ["hour"] = 10 });
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        var g = new Fixture();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes, content.Extensions);
        Assert.Equal((true, "2026-03-21", 8.25), View3dLook.SunOf(g.Model, g.Model.Get(id)!));
        Assert.Equal("4k", (string?)(g.Model.Get(id)!.Attrs[View3dLook.RenderKey] as JsonObject)?["resolution"]);
        Assert.Equal(10.0, View3dLook.SunOf(g.Model, GraphicsSets.As3dView(g.Model)).Hour);
        var copy = (string)f.Run("view.duplicate", new JsonObject { ["id"] = id })!["id"]!;
        Assert.Equal((true, "2026-03-21", 8.25), View3dLook.SunOf(f.Model, f.Model.Get(copy)!));
    }

    [Fact]
    public void An_editor_guest_may_change_them_a_viewer_may_not()
    {
        foreach (var command in new[] { "view.setSun", "view.setRenderPreset", "project.setSunDefaults" })
        {
            var p = new JsonObject { ["command"] = command, ["args"] = new JsonObject { ["id"] = "v" } };
            Assert.Null(EngineDispatcher.AllowedRemote("doc.execute", p, "editor"));
            Assert.NotNull(EngineDispatcher.AllowedRemote("doc.execute", p, "viewer"));
        }
    }
}
