using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Family Types and Flex (docs/plan-parts-editor-window.md §4.3, stage P3): every size of a part built on a copy and told as building
/// or not with its reason (<c>studio.flexSizes</c>, nothing kept), labelled planes driven past each other refused, a placed part's
/// test values put back to the defaults in one step (<c>studio.resetPartValues</c>), and the bounds of a parameter held on sizes.
/// </summary>
public sealed class PartFlexTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonObject O(params (string K, JsonNode? V)[] kv) { var o = new JsonObject(); foreach (var (k, v) in kv) o[k] = v; return o; }
    static double N(JsonNode? n) => double.Parse(n!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// A desk W × D × 0.75 between the planes Left (0.1) and Right (W − 0.2 from Left), W at least 0.1, a derived half-width; sizes Small
    /// (W 0.6), Large (W 1.8), and three that do not build, as a file may bring them (a definition given whole is not flexed): Odd (D 0, no
    /// body), Tiny (W 0.05, under its minimum) and Crossed (W 0.15: Right left of Left).
    /// </summary>
    static (string Part, string Placed) Desk(Fixture f)
    {
        var part = (string)f.Run("studio.createPart", O(("name", "Desk"), ("def", O(
            ("params", J(
                O(("key", "W"), ("default", 1.2), ("min", 0.1)),
                O(("key", "D"), ("default", 0.6)),
                O(("key", "Half"), ("formula", "W / 2")))),
            ("planes", J(
                O(("name", "Left"), ("plane", "yz"), ("offset", 0.1)),
                O(("name", "Right"), ("plane", "yz"), ("offset", "W - 0.2"), ("from", "Left")))),
            ("bodies", J(O(("name", "Top"), ("plane", "xy"), ("points", J(J(0, 0), J("W", 0), J("W", "D"), J(0, "D"))), ("depth", 0.75)))),
            ("sizes", J(
                O(("name", "Small"), ("values", O(("W", 0.6)))),
                O(("name", "Large"), ("values", O(("W", 1.8)))),
                O(("name", "Odd"), ("values", O(("D", 0)))),
                O(("name", "Tiny"), ("values", O(("W", 0.05)))),
                O(("name", "Crossed"), ("values", O(("W", 0.15))))))))))!["id"]!;
        var placed = (string)f.Run("studio.placePart", O(("typeId", part), ("storeyId", f.Storey), ("at", J(0, 0))))!["id"]!;
        f.Run("studio.setPartSize", O(("ids", J(placed)), ("size", "Large")));
        return (part, placed);
    }

    static JsonObject Flex(Fixture f, string id, bool build = true) =>
        f.Session.Query("studio.flexSizes", O(("partId", id), ("build", build)))!.AsObject();

    static double Value(JsonNode size, string key) => N(size["values"]!.AsArray().First(v => (string)v!["key"]! == key)!["value"]);

    [Fact]
    public void Flex_all_sizes_builds_each_size_and_tells_which_fails_and_why_without_changing_anything()
    {
        var f = F();
        var (part, placed) = Desk(f);
        var before = f.Model.Get(part)!.Attrs["def"]!.ToJsonString();
        var canUndo = f.Session.Snapshot().State.CanUndo;
        var r = Flex(f, part);
        var sizes = r["sizes"]!.AsArray();
        // The defaults first, then each size in its order.
        Assert.Equal([null, "Small", "Large", "Odd", "Tiny", "Crossed"], sizes.Select(s => (string?)s!["name"]));
        Assert.True((bool)sizes[0]!["ok"]!);
        Assert.Equal(1.2 * 0.6 * 0.75, N(sizes[0]!["volume"]), 6);
        Assert.Equal(0.6 * 0.6 * 0.75, N(sizes[1]!["volume"]), 6);
        Assert.Equal(1.8 * 0.6 * 0.75, N(sizes[2]!["volume"]), 6);
        // The derived parameter worked out per size (the table's read-only formulas).
        Assert.Equal(0.3, Value(sizes[1]!, "Half"), 9);
        Assert.Equal(0.9, Value(sizes[2]!, "Half"), 9);
        // Odd's body does not build: told, with the engine's reason.
        Assert.False((bool)sizes[3]!["ok"]!);
        Assert.False(string.IsNullOrWhiteSpace((string?)sizes[3]!["reason"]));
        // Nothing changed: the part, the placed part, the undo list.
        Assert.Equal(before, f.Model.Get(part)!.Attrs["def"]!.ToJsonString());
        Assert.Equal("Large", f.Model.Get(placed)!.Str("size"));
        Assert.Equal(canUndo, f.Session.Snapshot().State.CanUndo);
        // Asked on the placed part: its test values too.
        var test = Flex(f, placed)["test"]!;
        Assert.Equal("Large", (string?)test["name"]);
        Assert.True((bool)test["ok"]!);
        // Without building: the values only, no volume.
        var light = Flex(f, part, build: false)["sizes"]!.AsArray();
        Assert.Null(light[1]!["volume"]);
        Assert.Equal(0.3, Value(light[1]!, "Half"), 9);
    }

    [Fact]
    public void A_size_out_of_a_parameters_bounds_is_told_in_flex_refused_as_it_is_added_and_refused_on_a_placed_part()
    {
        var f = F();
        var (part, placed) = Desk(f);
        var tiny = Flex(f, part)["sizes"]!.AsArray().First(s => (string?)s!["name"] == "Tiny")!;
        Assert.False((bool)tiny["ok"]!);
        Assert.Contains("at least 0.1", (string)tiny["reason"]!);
        // Edited in Family Types, a size that would not build is refused with why, nothing changed (as every edit of a part is).
        var added = Assert.Throws<CommandException>(() => f.Run("studio.addPartSize", O(("partId", part), ("name", "Tinier"), ("values", O(("W", 0.02))))));
        Assert.Contains("„Tinier” would not build", added.Message);
        var ex = Assert.Throws<CommandException>(() => f.Run("studio.setPartValues", O(("ids", J(placed)), ("values", O(("W", 0.05))))));
        Assert.Contains("at least 0.1", ex.Message);
    }

    [Fact]
    public void A_labelled_plane_driven_past_another_is_refused_and_told_with_where_each_stands()
    {
        var f = F();
        var (part, placed) = Desk(f);
        // W = 0.3 puts Right at 0.1 + 0.1 = 0.2, still right of Left (0.1); W = 0.2 makes them meet; W = 0.15 crosses.
        f.Run("studio.setPartValues", O(("ids", J(placed)), ("values", O(("W", 0.3)))));
        var meet = Assert.Throws<CommandException>(() => f.Run("studio.setPartValues", O(("ids", J(placed)), ("values", O(("W", 0.2))))));
        Assert.Contains("meets", meet.Message);
        Assert.Contains("„Right”", meet.Message);
        var cross = Assert.Throws<CommandException>(() => f.Run("studio.setPartValues", O(("ids", J(placed)), ("values", O(("W", 0.15))))));
        Assert.Contains("crosses", cross.Message);
        Assert.Contains("„Left”", cross.Message);
        // The refused values were not kept.
        Assert.Equal(0.3, N(f.Model.Get(placed)!.Attrs["values"]!["W"]), 9);
        // Flex all sizes tells it too.
        var crossed = Flex(f, part)["sizes"]!.AsArray().First(s => (string?)s!["name"] == "Crossed")!;
        Assert.False((bool)crossed["ok"]!);
        Assert.Contains("crosses", (string)crossed["reason"]!);
    }

    [Fact]
    public void Planes_in_the_order_of_the_defaults_are_no_refusal_and_a_part_without_planes_is_never_checked()
    {
        var def = O(("params", J(O(("key", "W"), ("default", 1)))),
            ("planes", J(O(("name", "A"), ("plane", "xz"), ("offset", "-W")), O(("name", "B"), ("plane", "xz"), ("offset", "W")))));
        Assert.Null(PartPlanes.Crossing(def, new Dictionary<string, double> { ["W"] = 3 }));
        // W = 0: A and B meet on the origin plane.
        Assert.Contains("meets", PartPlanes.Crossing(def, new Dictionary<string, double> { ["W"] = 0 })!);
        Assert.Contains("crosses", PartPlanes.Crossing(def, new Dictionary<string, double> { ["W"] = -1 })!);
        Assert.Null(PartPlanes.Crossing(O(("params", J())), new Dictionary<string, double>()));
    }

    [Fact]
    public void Reset_puts_a_placed_part_back_to_the_defaults_in_one_undo_step()
    {
        var f = F();
        var (_, placed) = Desk(f);
        f.Run("studio.setPartValues", O(("ids", J(placed)), ("values", O(("D", 0.8)))));
        Assert.Equal("Large", f.Model.Get(placed)!.Str("size"));
        f.Run("studio.resetPartValues", O(("ids", J(placed))));
        var e = f.Model.Get(placed)!;
        Assert.Null(e.Str("size"));
        Assert.Null(e.Attrs["values"]);
        Assert.True((bool)Flex(f, placed)["test"]!["ok"]!);
        Assert.Null((string?)Flex(f, placed)["test"]!["name"]);
        // One step: undo brings the size and the own value back together.
        f.Session.Undo();
        e = f.Model.Get(placed)!;
        Assert.Equal("Large", e.Str("size"));
        Assert.Equal(0.8, N(e.Attrs["values"]!["D"]), 9);
    }
}
