using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>The Quad's sets kept in the project (in-app report #296, decision 4181): none by default, cleaned, one undo step per change.</summary>
public class QuadSettingsTests
{
    static JsonNode? Props(Fixture f) => f.Session.Snapshot().Nodes.Single(n => n.Type == "IfcProject").Props[QuadSettings.Key];

    [Fact]
    public void A_project_keeps_none_by_default_so_each_persons_own_apply()
    {
        var f = new Fixture(new ArchitectureModule());
        Assert.Null(QuadSettings.Of(f.Session.Model));
        Assert.Null(Props(f));
    }

    [Fact]
    public void The_sets_are_kept_cleaned_and_taken_out_again_each_one_undo_step()
    {
        var f = new Fixture(new ArchitectureModule());
        var given = JsonNode.Parse("""
        { "version": 1, "classes": {
            "LapinViewport": { "levels": { "quad.vp.pin": 1, "quad.vp.remove": 0, "bad": 7, "half": 1.5 } },
            "IfcAnnotation.TEXT": { "added": [ { "command": "ALIGN", "tab": "edit", "level": 2 }, { "command": "ALIGN", "tab": "edit", "level": 3 },
                                              { "command": "X", "tab": "sideways", "level": 1 }, { "command": "", "tab": "edit", "level": 1 } ] },
            "IfcWall": { "levels": { "quad.move": "1" } },
            "": { "levels": { "quad.move": 1 } } } }
        """)!.AsObject();
        f.Run("project.setQuadSettings", new JsonObject { ["settings"] = given });
        var kept = QuadSettings.Of(f.Session.Model)!;
        Assert.Equal(1, (int)kept["version"]!);
        var classes = kept["classes"]!.AsObject();
        Assert.Equal(["LapinViewport", "IfcAnnotation.TEXT"], classes.Select(c => c.Key).ToArray());
        Assert.Equal(1, (int)classes["LapinViewport"]!["levels"]!["quad.vp.pin"]!);
        Assert.Equal(0, (int)classes["LapinViewport"]!["levels"]!["quad.vp.remove"]!);
        Assert.Equal(2, classes["LapinViewport"]!["levels"]!.AsObject().Count);
        var added = classes["IfcAnnotation.TEXT"]!["added"]!.AsArray();
        Assert.Single(added);
        Assert.Equal("ALIGN", (string?)added[0]!["command"]);
        Assert.Equal(2, (int)added[0]!["level"]!);
        Assert.NotNull(Props(f));

        // Kept with no classes still means "in the project": everyone has the default table.
        f.Run("project.setQuadSettings", new JsonObject { ["settings"] = new JsonObject { ["version"] = 1, ["classes"] = new JsonObject() } });
        Assert.Empty(QuadSettings.Of(f.Session.Model)!["classes"]!.AsObject());
        f.Run("project.setQuadSettings", new JsonObject { ["settings"] = null });
        Assert.Null(QuadSettings.Of(f.Session.Model));

        f.Session.Undo();
        Assert.NotNull(QuadSettings.Of(f.Session.Model));
        f.Session.Undo();
        Assert.Equal(2, QuadSettings.Of(f.Session.Model)!["classes"]!.AsObject().Count);
        f.Session.Undo();
        Assert.Null(QuadSettings.Of(f.Session.Model));
    }

    [Fact]
    public void What_is_not_a_set_is_refused()
    {
        var f = new Fixture(new ArchitectureModule());
        Assert.Throws<CommandException>(() => f.Run("project.setQuadSettings", new JsonObject()));
        Assert.Throws<CommandException>(() => f.Run("project.setQuadSettings", new JsonObject { ["settings"] = "levels" }));
        Assert.Null(QuadSettings.Of(f.Session.Model));
    }
}
