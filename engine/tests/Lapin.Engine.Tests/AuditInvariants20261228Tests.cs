using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>What the invariant sweep of 28.12.2026 (<see cref="InvariantSweepTests"/>) found, each narrowed to its case.</summary>
public class AuditInvariants20261228Tests
{
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);

    [Theory]
    [InlineData("window")]
    [InlineData("wall")]
    public void A_sunshade_goes_with_the_window_or_the_wall_it_is_on(string what)
    {
        var f = new Fixture();
        var wall = f.Wall(0, 0, 6, 0);
        var window = (string)f.Run("architecture.addWindow", new JsonObject { ["wallId"] = wall, ["along"] = 3 })!["id"]!;
        var shade = (string)f.Run("architecture.addSunshade", new JsonObject { ["hostId"] = window, ["kind"] = "shutter" })!["id"]!;
        Assert.NotEmpty(f.Session.Geometry(shade)!.Parts);
        f.Run("element.delete", new JsonObject { ["ids"] = Ids(what == "window" ? window : wall) });
        // Before: the sunshade stayed, naming a window that was gone, with nothing built.
        Assert.Null(f.Model.Get(shade));
        f.Session.Undo();
        Assert.Equal(window, f.Model.Get(shade)!.Str("host"));
        Assert.NotEmpty(f.Session.Geometry(shade)!.Parts);
    }
}
