using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Model;
using Lapin.Platform;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A long working session (in-app report #230, "slowly, slowly when you work on it"): hundreds of ordinary edits on an office
/// floor, with the section in front drawn again as the interface asks for it. What the session holds must not grow with the
/// work when the model does not: its entities, relationships and builds. (Measured on 05.12.2026: 53 entities and some
/// 0.4 GB live after 30 rounds and after 330; the growth the report saw was the plan's, in the interface: app/leanCallback.ts.)
/// </summary>
public sealed class LongSessionTests(ITestOutputHelper output)
{
    [Fact]
    public void Hundreds_of_edits_leave_the_session_no_bigger_than_the_model()
    {
        var f = new Fixture(new ArchitectureModule());
        var storey = f.Storey;
        var walls = new List<string>();
        for (var x = 0; x <= 18; x += 3) walls.Add(f.Wall(x, 0, x, 6, height: 3));
        for (var k = 0; k + 1 < walls.Count; k++)
        {
            var w = f.Wall(3 * k, 6, 3 * k + 3, 6, height: 3);
            f.Run("architecture.addDoor", new JsonObject { ["wallId"] = w, ["along"] = 1.5, ["width"] = 0.9, ["height"] = 2.1 });
        }
        var section = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["name"] = "X01", ["start"] = new JsonArray(4.5, -2), ["end"] = new JsonArray(4.5, 8) })!["id"]!;
        (int Entities, int Relations, int Builds, long Bytes, double Ms) Measure(int rounds)
        {
            var clock = Stopwatch.StartNew();
            for (var i = 0; i < rounds; i++)
            {
                var door = (string)f.Run("architecture.addDoor", new JsonObject { ["wallId"] = walls[i % walls.Count], ["along"] = 3, ["width"] = 0.8, ["height"] = 2.0 })!["id"]!;
                var id = f.Wall(1 + i % 5, 1, 1.6 + i % 5, 1, height: 2.8);
                f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(0.05, 0.05) });
                f.Run("element.setParam", new JsonObject { ["ids"] = new JsonArray(id), ["name"] = "Round", ["kind"] = "text", ["value"] = i.ToString() });
                f.Session.Undo();
                f.Session.Redo();
                f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
                f.Session.Undo();
                f.Session.Redo();
                f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(door) });
                f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(walls[i % walls.Count]), ["op"] = "move", ["by"] = new JsonArray(i % 2 == 0 ? 0.1 : -0.1, 0) });
                if (i % 10 == 0) f.Session.Query("view.drawing", new JsonObject { ["id"] = section });
            }
            var ms = clock.Elapsed.TotalMilliseconds / rounds;
            return (f.Model.Entities.Count(), f.Model.Relations.Count(), f.Session.BuiltCount, GC.GetTotalMemory(forceFullCollection: true), ms);
        }
        var first = Measure(20);
        output.WriteLine($"after 20 rounds: {first}");
        var later = Measure(60);
        output.WriteLine($"after 80 rounds: {later}");
        // Every round puts the model back as it was: nothing is left behind by the edits, their undoing and redoing.
        Assert.Equal(first.Entities, later.Entities);
        Assert.Equal(first.Relations, later.Relations);
        Assert.Equal(first.Builds, later.Builds);
    }
}
