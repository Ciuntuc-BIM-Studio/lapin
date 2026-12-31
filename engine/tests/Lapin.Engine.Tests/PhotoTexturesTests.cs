using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Photographed textures for the materials without their own (forum topic 660, item 4; decision 5083): on in a new project, off in
/// one saved before (it has no mark), switched by project.setPhotoTextures in one undo step.
/// </summary>
public class PhotoTexturesTests
{
    [Fact]
    public void A_new_project_shows_photographed_textures_and_one_saved_before_keeps_its_drawn_ones()
    {
        var f = new Fixture();
        f.Wall(0, 0, 4, 0);
        Assert.True(PhotoTextures.On(f.Model));
        f.Run("project.setPhotoTextures", new JsonObject { ["on"] = false });
        Assert.False(PhotoTextures.On(f.Model));
        Assert.Equal(false, (bool?)Spatial.Project(f.Model)!.Attrs[PhotoTextures.Key]);
        f.Session.Undo();
        Assert.True(PhotoTextures.On(f.Model));
        Assert.Throws<CommandException>(() => f.Run("project.setPhotoTextures", new JsonObject { ["on"] = "yes" }));
        // A project saved before has no mark: off.
        var project = Spatial.Project(f.Model)!;
        var old = project.CloneAttrs();
        old.Remove(PhotoTextures.Key);
        Assert.False(PhotoTextures.On(project.With(attrs: old)));
    }
}
