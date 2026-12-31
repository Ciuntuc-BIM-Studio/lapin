using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// Parts that follow a master sketch (docs/plan-sketch-regions-parts.md §3, stage R3): Make parts from regions on a plan's lines (a
/// part each, a part per group, one part of bodies, into a part), each linked to the lines: a line moved rebuilds every linked part
/// in the same undo step, ids kept; a dimension published is the parts' parameter; Unlink lets a part go; a region lost is a
/// Problem, picked again with Re-pick.
/// </summary>
public sealed class PartMasterTests
{
    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);
    static JsonArray P(double x, double y) => [x, y];
    static string Draw(Fixture f, string view, JsonObject shape) => (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shape"] = shape })!["ids"]![0]!;
    static JsonObject Rect(double x0, double y0, double x1, double y1) =>
        new() { ["type"] = "polyline", ["pts"] = J(P(x0, y0), P(x1, y0), P(x1, y1), P(x0, y1)), ["closed"] = true };
    static JsonObject Line(double x0, double y0, double x1, double y1) => new() { ["type"] = "line", ["a"] = P(x0, y0), ["b"] = P(x1, y1) };
    static JsonObject At(string view, double x, double y) => new() { ["viewId"] = view, ["point"] = new JsonArray(x, y, 0) };
    static double Vol(Fixture f, string instance) => f.Session.Geometry(instance)!.Parts.Sum(p => Measure.Volume(p.Solid));

    /// <summary>A plan's 6 × 2 rectangle split by lines at x = 2 and x = 4: three regions.</summary>
    static (Fixture F, string Plan, string Left, string Right) Master()
    {
        var f = F();
        var plan = "plan:" + f.Storey;
        Draw(f, plan, Rect(0, 0, 6, 2));
        var left = Draw(f, plan, Line(2, 0, 2, 2));
        var right = Draw(f, plan, Line(4, 0, 4, 2));
        return (f, plan, left, right);
    }

    static List<(string Type, string Instance)> Made(JsonNode r) =>
        [.. r["parts"]!.AsArray().Select(x => ((string)x!["id"]!, (string?)x["instance"] ?? ""))];

    static void Move(Fixture f, string line, double x) =>
        f.Run("drafting.updateDraft", new JsonObject { ["ids"] = J(line), ["shape"] = Line(x, 0, x, 2) });

    [Fact]
    public void Three_parts_from_one_master_follow_a_line_moved_in_one_undo_step_their_ids_kept()
    {
        var (f, plan, left, _) = Master();
        var r = f.Run("studio.partsFromRegions", new JsonObject
        {
            ["picks"] = J(At(plan, 1, 1), At(plan, 3, 1), At(plan, 5, 1)), ["depth"] = 0.5, ["how"] = "groups", ["groups"] = J(J(0), J(1), J(2)), ["name"] = "Slab",
        })!;
        var parts = Made(r);
        Assert.Equal(3, parts.Count);
        Assert.All(parts, p => Assert.Equal(2 * 2 * 0.5, Vol(f, p.Instance), 6));
        // Placed where their regions are.
        Assert.Equal(2, (double)f.Model.Get(parts[1].Instance)!.Attrs["at"]![0]!, 9);
        // The line at x = 2 moved to 2.5: the first part is wider, the second narrower, the third the same; all kept.
        Move(f, left, 2.5);
        Assert.Equal(2.5 * 2 * 0.5, Vol(f, parts[0].Instance), 6);
        Assert.Equal(1.5 * 2 * 0.5, Vol(f, parts[1].Instance), 6);
        Assert.Equal(2 * 2 * 0.5, Vol(f, parts[2].Instance), 6);
        Assert.All(parts, p => { Assert.NotNull(f.Model.Get(p.Type)); Assert.NotNull(f.Model.Get(p.Instance)); });
        // One undo step takes the line and the parts back together.
        f.Session.Undo();
        Assert.Equal(2 * 2 * 0.5, Vol(f, parts[0].Instance), 6);
        Assert.Equal(2 * 2 * 0.5, Vol(f, parts[1].Instance), 6);
    }

    [Fact]
    public void Each_makes_a_part_for_each_separate_outline_and_one_makes_one_part_of_bodies()
    {
        var (f, plan, _, _) = Master();
        // Left and right are apart, the middle not picked: two parts.
        var each = Made(f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 1, 1), At(plan, 5, 1)), ["depth"] = 1 })!);
        Assert.Equal(2, each.Count);
        // Left and middle touch: one part of one outline 4 × 2.
        var merged = Made(f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 1, 1), At(plan, 3, 1)), ["depth"] = 1 })!);
        Assert.Single(merged);
        Assert.Equal(8, Vol(f, merged[0].Instance), 6);
        // One part with a body for each outline.
        var one = f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 1, 1), At(plan, 5, 1)), ["depth"] = 1, ["how"] = "one" })!;
        var p = Made(one).Single();
        Assert.Equal(2, one["parts"]![0]!["bodies"]!.AsArray().Count);
        Assert.Equal(8, Vol(f, p.Instance), 6);
    }

    [Fact]
    public void Into_adds_bodies_to_a_placed_part_linked_to_the_master_too()
    {
        var (f, plan, _, right) = Master();
        var p = Made(f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 1, 1)), ["depth"] = 1 })!).Single();
        f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 5, 1)), ["depth"] = 1, ["how"] = "into", ["partId"] = p.Instance });
        Assert.Equal(8, Vol(f, p.Instance), 6);
        Move(f, right, 4.5);
        Assert.Equal(4 + 3, Vol(f, p.Instance), 6);
    }

    [Fact]
    public void A_dimension_published_is_the_parts_parameter_read_from_the_master()
    {
        var (f, plan, left, _) = Master();
        // The left line's length, 2, a driving dimension of the master.
        var d = (string)f.Run("studio.addConstraint", new JsonObject { ["kind"] = "distance", ["refs"] = J(new JsonObject { ["shape"] = left, ["part"] = "whole" }), ["value"] = 2 })!["id"]!;
        var p = Made(f.Run("studio.partsFromRegions", new JsonObject
        {
            ["picks"] = J(At(plan, 5, 1)), ["depth"] = "=W / 4", ["publish"] = J(new JsonObject { ["constraint"] = d, ["name"] = "W" }),
        })!).Single();
        var def = Parts.DefOf(f.Model.Get(p.Type))!;
        Assert.Equal(2, (double)def["params"]![0]!["default"]!, 9);
        Assert.Equal(2 * 2 * 0.5, Vol(f, p.Instance), 6);
        // The dimension changed on the master: W follows, and the depth with it.
        f.Run("studio.updateConstraint", new JsonObject { ["id"] = d, ["value"] = 3 });
        Assert.Equal(3, (double)Parts.DefOf(f.Model.Get(p.Type))!["params"]![0]!["default"]!, 9);
        Assert.Equal(2 * 2 * 0.75, Vol(f, p.Instance), 6);
    }

    [Fact]
    public void Unlink_lets_a_part_go_and_a_region_lost_is_a_problem_picked_again()
    {
        var (f, plan, left, right) = Master();
        var parts = Made(f.Run("studio.partsFromRegions", new JsonObject { ["picks"] = J(At(plan, 1, 1), At(plan, 5, 1)), ["depth"] = 1 })!);
        // The left part let go: the line moved no longer changes it.
        f.Run("studio.unlinkPartMaster", new JsonObject { ["partId"] = parts[0].Instance });
        Move(f, left, 2.5);
        Assert.Equal(4, Vol(f, parts[0].Instance), 6);
        // The right line deleted: the right region is gone (it is part of the middle one now), a Problem of the part.
        f.Run("element.delete", new JsonObject { ["ids"] = J(right) });
        Assert.Contains(f.Session.Geometry(parts[1].Instance)!.Diagnostics ?? [], x => x.Contains("lost", StringComparison.OrdinalIgnoreCase));
        // Re-picked on the master: the region from 2.5 to 6 now, seen from the part's origin at 4.
        f.Run("studio.repickPartRegions", new JsonObject { ["partId"] = parts[1].Instance, ["picks"] = J(At(plan, 5, 1)) });
        Assert.Null(f.Session.Geometry(parts[1].Instance)!.Diagnostics);
        Assert.Equal(3.5 * 2, Vol(f, parts[1].Instance), 6);
    }
}
