using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A 3D view on a sheet in colour and material tags (in-app question #236, Darlie: "3D view on sheet with color. If it can also
/// tag the material then perfect! just like revit"; decision 1197): a saved 3D view's drawing filled with its materials' colours
/// (flat or shaded by the faces' turn to the light) under its lines, so the sheet and its PDF print it so; tags drawn on a 3D
/// view's drawing, a material tag reading the material seen where its leader points (a wall's render, not its core) by its name
/// in a box, live, following its wall when it moves; Tag by category's Materials: one tag on each material the view shows.
/// </summary>
public class Material3dTagTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    static JsonObject Camera(bool ortho = true) => new()
    {
        ["azimuth"] = Math.PI / 4, ["pitch"] = -0.5, ["distance"] = 30, ["target"] = new JsonArray(4, 0, 1.5), ["ortho"] = ortho,
    };

    /// <summary>A wall rendered on both faces of a concrete core, a 3D view seeing its south face from the south-west, and that face's middle on the view.</summary>
    static (Fixture F, string Wall, string Render, string Concrete, string View, Vec2 Face) Scene(string? surfaces = null)
    {
        var f = F();
        var type = f.Type("Rendered 24", ("Lime render", 0.02, false), ("Concrete", 0.2, true), ("Lime render", 0.02, false));
        var wall = f.Wall(0, 0, 8, 0, type);
        var render = Materials.Find(f.Model, "Lime render")!.Id;
        var concrete = Materials.Find(f.Model, "Concrete")!.Id;
        f.Run("material.setData", new JsonObject { ["id"] = render, ["description"] = "Lime render, white, 2 cm" });
        var args = new JsonObject { ["kind"] = "3d", ["camera"] = Camera() };
        if (surfaces != null) args["surfaces"] = surfaces;
        var view = (string)f.Run("view.create", args)!["id"]!;
        var frame = Views.Render(f.Session.Reader, Views.Find(f.Model, view)!).Frame!;
        var (lo, hi) = f.Bounds(wall);
        return (f, wall, render, concrete, view, frame.Map(new Vec3(4, lo.Y, (lo.Z + hi.Z) / 2)));
    }

    static Views.Rendered Render(Fixture f, string view, bool print = false) => Views.Render(f.Session.Reader, Views.Find(f.Model, view)!, print: print);

    static List<Pen> Fills(Views.Rendered r) => [.. r.Pens.Where(p => p.Layer == View3dDrawings.ColourLayer)];

    [Fact]
    public void A_3D_view_draws_lines_alone_until_it_is_set_to_colours_then_its_faces_take_their_materials_colours()
    {
        var (f, _, render, _, view, _) = Scene();
        Assert.Equal(View3dDrawings.Lines, View3dDrawings.SurfacesOf(f.Model.Get(view)!));
        Assert.Empty(Fills(Render(f, view)));

        f.Run("view.setSurfaces3d", new JsonObject { ["id"] = view, ["surfaces"] = "colours" });
        var fills = Fills(Render(f, view, print: true));
        Assert.NotEmpty(fills);
        // Flat colours: the render's own colour, as the 3D shows it, under the lines.
        Assert.Contains(fills, p => string.Equals(p.Fill, Materials.ColorOf(f.Model, render), StringComparison.OrdinalIgnoreCase) && p.Loops.Count > 0);
        var r = Render(f, view);
        Assert.True(r.Pens.FindIndex(p => p.Layer == View3dDrawings.ColourLayer) < r.Pens.FindIndex(p => p.Segments.Count > 0 && p.Fill == null));

        // Shaded: the faces turned from the light darker, so the wall's south face and its top differ.
        f.Run("view.setSurfaces3d", new JsonObject { ["id"] = view, ["surfaces"] = "shaded" });
        Assert.True(Fills(Render(f, view)).Select(p => p.Fill).Distinct().Count() >= 2);

        // One undo step each; anything else refused.
        f.Session.Undo();
        Assert.Equal("colours", View3dDrawings.SurfacesOf(f.Model.Get(view)!));
        Assert.Throws<CommandException>(() => f.Run("view.setSurfaces3d", new JsonObject { ["id"] = view, ["surfaces"] = "rainbow" }));
        Assert.Throws<CommandException>(() => f.Run("view.setSurfaces3d", new JsonObject { ["id"] = "3d", ["surfaces"] = "colours" }));
    }

    [Fact]
    public void A_coloured_3D_view_on_a_sheet_prints_its_colours()
    {
        var (f, _, render, _, view, _) = Scene("colours");
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "3D", ["paper"] = "A3" })!["id"]!;
        var vp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = view, ["x"] = 150, ["y"] = 140 })!["viewportId"]!;
        var pens = Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.Where(p => p.Viewport == vp).ToList();
        Assert.Contains(pens, p => string.Equals(p.Fill, Materials.ColorOf(f.Model, render), StringComparison.OrdinalIgnoreCase) && p.Loops.Count > 0);
    }

    [Fact]
    public void A_click_inside_a_coloured_face_picks_its_element()
    {
        var (f, wall, _, _, view, face) = Scene("colours");
        var pick = Render(f, view).Marks.Single(m => m.Pick && m.Owner == wall);
        var loops = pick.Data!["loops"]!.AsArray();
        Assert.Contains(loops, l => Polygon2.Inside([Loop(l!.AsArray())], face));
    }

    static Vec2[] Loop(JsonArray a) => [.. Enumerable.Range(0, a.Count / 2).Select(i => new Vec2((double)a[2 * i]!, (double)a[2 * i + 1]!))];

    [Fact]
    public void A_material_tag_in_a_3D_view_writes_the_render_s_name_in_a_box_and_follows_the_wall()
    {
        var (f, wall, render, _, view, face) = Scene("colours");
        var tag = (string)f.Run("drafting.addTag", new JsonObject
        {
            ["viewId"] = view, ["element"] = wall, ["field"] = "materialName", ["frame"] = "box",
            ["at"] = new JsonArray(face.X + 2, face.Y + 2), ["pick"] = new JsonArray(face.X, face.Y),
        })!["id"]!;
        var t = f.Model.Get(tag)!;
        Assert.Equal("box", t.Str("frame"));
        Assert.Equal("Material tag", t.Name);
        ViewMark Mark() => Render(f, view, print: true).Marks.Single(m => m.Owner == tag);
        var mk = Mark();
        // The render seen where it points, not the core; printed (a sheet's drawing).
        Assert.Contains(mk.Texts, x => x.Text.Text == "Lime render");
        Assert.Equal(render, (string?)mk.Data!["material"]);
        // A box, not a key's circle.
        Assert.True(mk.Lines.Count(l => l.Layer == "TAG") < 20);
        // Renamed, the tag follows.
        f.Run("material.update", new JsonObject { ["id"] = render, ["name"] = "Lime plaster" });
        Assert.Contains(Mark().Texts, x => x.Text.Text == "Lime plaster");
        // The wall moved east: its tag goes with it, on the view as the camera sees the move.
        var before = P(Mark().Data!["end"]);
        var right = View3dDrawings.CameraOf(f.Model.Get(view)!, null).Right;
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(wall), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        var after = P(Mark().Data!["end"]);
        Assert.Equal(before.X + right.X, after.X, 3);
        Assert.Contains(Mark().Texts, x => x.Text.Text == "Lime plaster");
        // One step each: the move, the renaming, then the tag undone.
        f.Session.Undo();
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(tag));
        f.Session.Undo();
        Assert.Null(f.Model.Get(tag));
    }

    static Vec2 P(JsonNode? n) => new((double)n!.AsArray()[0]!, (double)n.AsArray()[1]!);

    [Fact]
    public void A_material_tag_s_text_is_the_user_s_own_with_material_tokens()
    {
        var (f, wall, _, _, view, face) = Scene();
        var tag = (string)f.Run("drafting.addTag", new JsonObject
        {
            ["viewId"] = view, ["element"] = wall, ["text"] = "{materialName}\n{materialDescription}", ["frame"] = "box",
            ["at"] = new JsonArray(face.X + 2, face.Y + 2), ["pick"] = new JsonArray(face.X, face.Y),
        })!["id"]!;
        // Lines alone (no colours): the tag still reads the face it points at.
        var mk = Render(f, view).Marks.Single(m => m.Owner == tag);
        Assert.Contains(mk.Texts, x => x.Text.Text == "Lime render");
        Assert.Contains(mk.Texts, x => x.Text.Text == "Lime render, white, 2 cm");
    }

    [Fact]
    public void Tag_by_category_tags_each_material_a_3D_view_shows_once()
    {
        var (f, _, render, concrete, view, _) = Scene("colours");
        var cats = f.Session.Query("view.tagCategories", new JsonObject { ["viewId"] = view })!.AsArray();
        Assert.Contains(cats, c => (string?)c!["id"] == "materials");
        var r = f.Run("view.tagByCategory", new JsonObject { ["viewId"] = view, ["categories"] = new JsonArray("materials") })!;
        var tags = f.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TAG" && x.Str("viewId") == view).ToList();
        Assert.Equal((int)r["tagged"]!, tags.Count);
        var drawn = Render(f, view).Marks.Where(m => tags.Any(t => t.Id == m.Owner)).ToList();
        var read = drawn.Select(m => (string?)m.Data!["material"]).ToList();
        // The render is seen (both faces' are one material: one tag); the core shows on the wall's ends only, a tag of its own.
        Assert.Single(read, x => x == render);
        Assert.All(read, x => Assert.True(x == render || x == concrete));
        Assert.All(drawn, m => Assert.DoesNotContain(m.Texts, x => x.Text.Text == "?"));
        // Again: nothing more, each material tagged already.
        Assert.Equal(0, (int)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = view, ["categories"] = new JsonArray("materials") })!["tagged"]!);
        // The first call undone in one step (the second placed nothing).
        f.Session.Undo();
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.Annotation), x => x.PredefinedType == "TAG" && x.Str("viewId") == view);
    }

    [Fact]
    public void Tag_by_category_tags_the_materials_an_elevation_sees()
    {
        var f = F();
        var type = f.Type("Rendered 24", ("Lime render", 0.02, false), ("Concrete", 0.2, true), ("Lime render", 0.02, false));
        f.Wall(0, 0, 8, 0, type);
        var render = Materials.Find(f.Model, "Lime render")!.Id;
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "elevation", ["direction"] = "south" })!["id"]!;
        Assert.Equal(1, (int)f.Run("view.tagByCategory", new JsonObject { ["viewId"] = view, ["categories"] = new JsonArray("materials") })!["tagged"]!);
        var tag = f.Model.OfClass(IfcClass.Annotation).Single(x => x.PredefinedType == "TAG" && x.Str("viewId") == view);
        var mk = Render(f, view).Marks.Single(m => m.Owner == tag.Id);
        Assert.Equal(render, (string?)mk.Data!["material"]);
        Assert.Contains(mk.Texts, x => x.Text.Text == "Lime render");
    }
}
