using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// The sky and landscape of the realistic view (<see cref="SkyScene"/>): the project's own attributes, absent in a project
/// that never chose (its clear sky and no landscape), one undo step a change, and the pictures it names kept while used.
/// </summary>
public class SkySceneTests
{
    /// <summary>A 1 × 1 PNG.</summary>
    const string Png = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    static Entity Project(Fixture f) => Spatial.Project(f.Session.Model)!;

    [Fact]
    public void A_project_that_never_chose_has_no_sky_attributes_and_a_change_is_one_undo_step()
    {
        var f = new Fixture();
        foreach (var k in new[] { "skyClouds", "landscape", "landscapeHaze", "skyImage", "landscapeImage" }) Assert.Null(Project(f).Attrs[k]);
        f.Run("project.setSky", new JsonObject { ["clouds"] = "scattered", ["landscape"] = "hills", ["haze"] = 0.7, ["cloudSeed"] = 12.4 });
        Assert.Equal("scattered", Project(f).Str("skyClouds"));
        Assert.Equal("hills", Project(f).Str("landscape"));
        Assert.Equal(0.7, Json.Number(Project(f).Attrs["landscapeHaze"]));
        Assert.Equal(12, Json.Number(Project(f).Attrs["skyCloudSeed"]));
        // What is not given stays.
        f.Run("project.setSky", new JsonObject { ["clouds"] = "overcast" });
        Assert.Equal("hills", Project(f).Str("landscape"));
        f.Session.Undo();
        Assert.Equal("scattered", Project(f).Str("skyClouds"));
        f.Session.Undo();
        Assert.Null(Project(f).Attrs["skyClouds"]);
        Assert.Null(Project(f).Attrs["landscape"]);
        // The defaults leave no attribute behind: the project reads as before.
        f.Run("project.setSky", new JsonObject { ["clouds"] = "cloudy", ["haze"] = 0.2 });
        f.Run("project.setSky", new JsonObject { ["clouds"] = "clear", ["haze"] = 0.5 });
        Assert.Null(Project(f).Attrs["skyClouds"]);
        Assert.Null(Project(f).Attrs["landscapeHaze"]);
    }

    [Fact]
    public void Bad_values_are_refused()
    {
        var f = new Fixture();
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["clouds"] = "stormy" }));
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["landscape"] = "sea" }));
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["haze"] = 2 }));
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["turn"] = -5 }));
        // A picture of one's own needs its picture, and one of the project's images.
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["clouds"] = "image" }));
        Assert.Throws<CommandException>(() => f.Run("project.setSky", new JsonObject { ["landscape"] = "image", ["landscapeImage"] = "nope" }));
        Assert.Null(Project(f).Attrs["skyClouds"]);
    }

    [Fact]
    public void A_picture_is_kept_while_the_sky_or_the_landscape_uses_it_and_goes_after()
    {
        var f = new Fixture();
        var sky = (string)f.Run("image.add", new JsonObject { ["name"] = "sky.png", ["mime"] = "image/png", ["data"] = Png })!["id"]!;
        f.Run("project.setSky", new JsonObject { ["clouds"] = "image", ["skyImage"] = sky, ["landscape"] = "image", ["landscapeImage"] = sky });
        Assert.Equal(sky, Project(f).Str("skyImage"));
        // The landscape lets it go: the sky still has it.
        f.Run("project.setSky", new JsonObject { ["landscape"] = "hills", ["landscapeImage"] = null });
        Assert.NotNull(f.Session.Model.Get(sky));
        // Replaced: the old one goes with the change, and comes back with its undo.
        var other = (string)f.Run("image.add", new JsonObject { ["name"] = "sky2.png", ["mime"] = "image/png", ["data"] = Png })!["id"]!;
        f.Run("project.setSky", new JsonObject { ["skyImage"] = other });
        Assert.Null(f.Session.Model.Get(sky));
        f.Session.Undo();
        Assert.NotNull(f.Session.Model.Get(sky));
        Assert.Equal(sky, Project(f).Str("skyImage"));
    }
}
