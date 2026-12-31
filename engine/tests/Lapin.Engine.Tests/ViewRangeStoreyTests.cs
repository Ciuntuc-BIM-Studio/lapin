using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Platform;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>A plan's view range set on any storey of the project, not only this, above, below or unlimited (forum topic 640).</summary>
public class ViewRangeStoreyTests
{
    static void Near(double? a, double b) => Assert.True(a is { } x && Math.Abs(x - b) < 1e-9, $"{a} ≉ {b}");
    static readonly double[] Levels = [0, 3, 6, 9, 12];

    [Fact]
    public void An_edge_on_a_storey_resolves_at_that_storeys_elevation_plus_its_offset()
    {
        var at = new Dictionary<string, double> { ["s9"] = 9, ["s3"] = 3 };
        var r = ViewRanges.Resolve(3, 1.2, new ViewRange(new("storey:s9", 0.5), new("self", 0), new("storey:s3", -0.2)), Levels, id => at.TryGetValue(id, out var e) ? e : null);
        Near(r.Top, 9.5); Near(r.Bottom, 3); Near(r.Depth, 2.8);
        Assert.Null(r.Missing);
        Assert.Empty(ViewRanges.Problems(r));
        // The relative levels resolve as before when storeys are looked up too.
        Near(ViewRanges.Resolve(3, 1.2, new ViewRange(new("above", 0), new("self", 0), new("below", 0)), Levels, _ => null).Top, 6);
    }

    [Fact]
    public void An_edge_on_a_storey_that_is_gone_falls_back_to_the_defaults_level_and_says_so()
    {
        var r = ViewRanges.Resolve(3, 1.2, new ViewRange(new("storey:gone", 0), new("storey:gone", 0), new("storey:gone", -0.5)), Levels, _ => null);
        Near(r.Top, 6);       // the level above
        Near(r.Bottom, 3);    // the plan's own
        Near(r.Depth, 2.5);   // the plan's own, its offset kept
        Assert.Equal(["topStoreyMissing", "bottomStoreyMissing", "depthStoreyMissing"], ViewRanges.Problems(r));
    }

    [Fact]
    public void A_range_edge_names_its_storey_in_its_level_and_reads_back()
    {
        var e = RangeEdge.From(new JsonObject { ["level"] = "storey:abc", ["offset"] = 0.3 })!;
        Assert.Equal("abc", e.Storey);
        Assert.Equal("storey:abc", (string)e.ToJson()["level"]!);
        Assert.Null(RangeEdge.From(new JsonObject { ["level"] = "storey:", ["offset"] = 0 }));
        Assert.Null(new RangeEdge("above", 0).Storey);
    }

    [Fact]
    public void A_plan_takes_any_storey_and_a_deleted_one_falls_back_in_one_undo_step()
    {
        var f = new Fixture();
        var ground = f.Storey;
        f.Run("storey.create", new JsonObject { ["name"] = "First", ["elevation"] = 3, ["height"] = 3 });
        f.Run("storey.create", new JsonObject { ["name"] = "Second", ["elevation"] = 6, ["height"] = 3 });
        var roof = (string)f.Run("storey.create", new JsonObject { ["name"] = "Roof", ["elevation"] = 9, ["height"] = 3 })!["id"]!;
        var v = (string)f.Run("view.create", new JsonObject { ["kind"] = "plan", ["storeyId"] = ground })!["id"]!;
        JsonObject Range() => (JsonObject)f.Session.Query("view.range", new JsonObject { ["id"] = v })!;

        var r = f.Run("view.setRange", new JsonObject { ["id"] = v, ["top"] = new JsonObject { ["level"] = $"storey:{roof}", ["offset"] = 0.4 } })!;
        Assert.Empty(r["problems"]!.AsArray());
        Near((double?)Range()["resolved"]!["top"], 9.4);
        Assert.Equal($"storey:{roof}", (string)Range()["range"]!["top"]!["level"]!);
        // The plan is drawn with it (overhead up to the roof storey).
        Assert.NotNull(f.Session.Query("view.drawing", new JsonObject { ["id"] = v }));
        // Not a storey: refused, nothing changed.
        Assert.ThrowsAny<Exception>(() => f.Run("view.setRange", new JsonObject { ["id"] = v, ["top"] = new JsonObject { ["level"] = $"storey:{v}" } }));
        Assert.Equal($"storey:{roof}", (string)Range()["range"]!["top"]!["level"]!);

        // The roof storey deleted: the range falls back to the level above, says so, and the plan still draws.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(roof) });
        Assert.Null(f.Model.Get(roof));
        var after = Range();
        Near((double?)after["resolved"]!["top"], 3.4);
        Assert.Contains("topStoreyMissing", after["problems"]!.AsArray().Select(x => (string)x!));
        Assert.NotNull(f.Session.Query("view.drawing", new JsonObject { ["id"] = v }));
        // One undo step brings the storey back, and the range reaches it again.
        f.Session.Undo();
        Near((double?)Range()["resolved"]!["top"], 9.4);
        Assert.Empty(Range()["problems"]!.AsArray());
    }
}
