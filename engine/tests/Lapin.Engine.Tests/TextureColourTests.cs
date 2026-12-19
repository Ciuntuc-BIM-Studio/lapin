using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Package;
using Lapin.Protocol;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// A photo-textured material on drawings and sheets (GitHub issue #236): its materials (Tijolo, Reboco) had photos but no colour of
/// their own, so a 3D view set to its materials' colours printed Lapin's grey placeholder on a sheet while the 3D showed the photos.
/// Each image now keeps its average colour (worked out by the interface from its pixels: the engine decodes no image), and a
/// material with an image and no colour of its own fills its faces with it wherever its colour fills: a 3D view in colour on a
/// sheet, a cut's "material" fill, the materials list. A colour set by the user always wins; a material without an image, or
/// with an image whose average is not known yet, draws as before.
/// </summary>
public class TextureColourTests
{
    /// <summary>A 1 × 1 PNG.</summary>
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule());

    /// <summary>A wall of Tijolo (a name Lapin does not know: the grey placeholder), its material given a photo whose average is <paramref name="average"/>.</summary>
    static (Fixture F, string Wall, string Material, string Image) Scene(string? average = "#a0522d")
    {
        var f = F();
        var type = f.Type("Tijolo 20", ("Tijolo", 0.2, true));
        var wall = f.Wall(0, 0, 8, 0, type);
        var mat = Materials.Find(f.Model, "Tijolo")!.Id;
        var args = new JsonObject { ["name"] = "tijolo.png", ["mime"] = "image/png", ["data"] = Png };
        if (average != null) args["average"] = average;
        var img = (string)f.Run("image.add", args)!["id"]!;
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureImage"] = img });
        return (f, wall, mat, img);
    }

    [Fact]
    public void A_material_with_an_image_and_no_colour_of_its_own_takes_the_image_s_average()
    {
        var (f, _, mat, img) = Scene("#A0522D");
        Assert.Equal(Materials.Placeholder, f.Model.Get(mat)!.Str("color"));
        Assert.Equal("#a0522d", Images.AverageOf(f.Model.Get(img)!));
        Assert.Equal("#a0522d", Materials.ColorOf(f.Model, mat));
        // The materials list shows it so.
        var list = (JsonArray)f.Session.Query("material.list", [])!;
        Assert.Contains(list, m => (string?)m!["id"] == mat && (string?)m["color"] == "#a0522d");
    }

    [Fact]
    public void A_colour_set_by_the_user_always_wins_over_the_image()
    {
        var (f, _, mat, _) = Scene();
        f.Run("material.update", new JsonObject { ["id"] = mat, ["color"] = "#336699" });
        Assert.Equal("#336699", Materials.ColorOf(f.Model, mat));
    }

    [Fact]
    public void Without_an_image_or_its_average_a_material_draws_as_before()
    {
        var (f, _, mat, img) = Scene(average: null);
        Assert.Null(Images.AverageOf(f.Model.Get(img)!));
        Assert.Equal(Materials.Placeholder, Materials.ColorOf(f.Model, mat));
        // Its average known, the photo's colour; taken off, the image's colour goes with it.
        f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [img] = "#804020" } });
        Assert.Equal("#804020", Materials.ColorOf(f.Model, mat));
        f.Run("material.update", new JsonObject { ["id"] = mat, ["textureImage"] = null });
        Assert.Equal(Materials.Placeholder, Materials.ColorOf(f.Model, mat));
        // A material made with a name Lapin knows was given that name's colour (it is stored): it keeps it under a photo.
        var brick = (string)f.Run("material.create", new JsonObject { ["name"] = "Brick wall" })!["id"]!;
        var img2 = (string)f.Run("image.add", new JsonObject { ["name"] = "b.png", ["mime"] = "image/png", ["data"] = Png, ["average"] = "#804020" })!["id"]!;
        f.Run("material.update", new JsonObject { ["id"] = brick, ["textureImage"] = img2 });
        Assert.Equal("#b5654a", Materials.ColorOf(f.Model, brick));
    }

    [Fact]
    public void A_coloured_3D_view_on_a_sheet_prints_the_photo_s_average_not_grey()
    {
        var (f, _, mat, _) = Scene("#a0522d");
        var camera = new JsonObject { ["azimuth"] = Math.PI / 4, ["pitch"] = -0.5, ["distance"] = 30, ["target"] = new JsonArray(4, 0, 1.5), ["ortho"] = true };
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "3d", ["camera"] = camera, ["surfaces"] = "colours" })!["id"]!;
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "3D", ["paper"] = "A3" })!["id"]!;
        var vp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = view, ["x"] = 150, ["y"] = 140 })!["viewportId"]!;
        var fills = Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.Where(p => p.Viewport == vp && p.Fill != null && p.Loops.Count > 0).Select(p => p.Fill!.ToLowerInvariant()).ToList();
        Assert.Contains("#a0522d", fills);
        Assert.DoesNotContain(Materials.Placeholder, fills);
    }

    [Fact]
    public void A_sheet_drawn_before_the_average_came_follows_it()
    {
        var (f, _, _, img) = Scene(average: null);
        var camera = new JsonObject { ["azimuth"] = Math.PI / 4, ["pitch"] = -0.5, ["distance"] = 30, ["target"] = new JsonArray(4, 0, 1.5), ["ortho"] = true };
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "3d", ["camera"] = camera, ["surfaces"] = "colours" })!["id"]!;
        var sheet = (string)f.Run("sheet.create", new JsonObject { ["name"] = "3D", ["paper"] = "A3" })!["id"]!;
        var vp = (string)f.Run("sheet.addViewport", new JsonObject { ["id"] = sheet, ["viewId"] = view, ["x"] = 150, ["y"] = 140 })!["viewportId"]!;
        List<string> Fills() => Sheets.Compose(f.Session.Reader, f.Model.Get(sheet)!).Pens.Where(p => p.Viewport == vp && p.Fill != null && p.Loops.Count > 0).Select(p => p.Fill!.ToLowerInvariant()).ToList();
        Assert.Contains(Materials.Placeholder, Fills());
        f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [img] = "#a0522d" } });
        Assert.Contains("#a0522d", Fills());
        Assert.DoesNotContain(Materials.Placeholder, Fills());
    }

    [Fact]
    public void A_cut_filled_with_its_material_s_colour_takes_the_photo_s_average()
    {
        var (f, _, mat, _) = Scene("#a0522d");
        f.Run("material.update", new JsonObject { ["id"] = mat, ["section"] = new JsonObject { ["fill"] = "material" } });
        Assert.Equal("#a0522d", new ViewMaterialGraphics(f.Model, "section", 50).Material(mat)!.Fill);
        // Its own colour, once set, as before.
        f.Run("material.update", new JsonObject { ["id"] = mat, ["color"] = "#336699" });
        Assert.Equal("#336699", new ViewMaterialGraphics(f.Model, "section", 50).Material(mat)!.Fill);
        // The material tier alone: the stored colour unless an image's is given.
        var m = f.Model.Get(mat)!;
        Assert.Equal("#336699", MaterialGraphics.Resolve(m, "section").Fill);
        Assert.Null(Materials.FillTextureColour(f.Model, m));
    }

    [Fact]
    public void An_image_s_average_is_set_once_in_one_undo_step_and_bad_colours_are_refused()
    {
        var (f, _, mat, img) = Scene(average: null);
        f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [img] = "#112233" } });
        Assert.Equal("#112233", Materials.ColorOf(f.Model, mat));
        Assert.Equal("Image colours", f.Session.History.UndoLabel);
        f.Session.Undo();
        Assert.Equal(Materials.Placeholder, Materials.ColorOf(f.Model, mat));
        f.Session.Redo();
        Assert.Equal("#112233", Materials.ColorOf(f.Model, mat));
        // The same again changes nothing: no undo step.
        f.Run("material.update", new JsonObject { ["id"] = mat, ["name"] = "Tijolo maciço" });
        f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [img] = "#112233" } });
        Assert.Equal("Change material", f.Session.History.UndoLabel);
        Assert.Throws<CommandException>(() => f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [img] = "brown" } }));
        Assert.Throws<CommandException>(() => f.Run("image.average", new JsonObject { ["averages"] = new JsonObject { [mat] = "#112233" } }));
        Assert.Throws<CommandException>(() => f.Run("image.average", new JsonObject { ["averages"] = new JsonObject() }));
        Assert.Throws<CommandException>(() => f.Run("image.add", new JsonObject { ["name"] = "x.png", ["mime"] = "image/png", ["data"] = Png, ["average"] = "#12345" }));
    }

    [Fact]
    public void A_texture_set_s_colour_map_brings_its_average()
    {
        var f = F();
        var mat = (string)f.Run("material.create", new JsonObject { ["name"] = "Reboco" })!["id"]!;
        f.Run("material.textures", new JsonObject
        {
            ["id"] = mat, ["size"] = new JsonArray(1, 1),
            ["maps"] = new JsonObject { ["color"] = new JsonObject { ["name"] = "reboco.png", ["mime"] = "image/png", ["data"] = Png, ["average"] = "#D8D0C0" } },
        });
        Assert.Equal("#d8d0c0", Materials.ColorOf(f.Model, mat));
    }

    [Fact]
    public void The_average_is_saved_with_the_image_and_opened_again()
    {
        var (f, _, mat, _) = Scene("#a0522d");
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        var back = F();
        var content = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        back.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.Equal("#a0522d", Materials.ColorOf(back.Model, mat));
    }
}
