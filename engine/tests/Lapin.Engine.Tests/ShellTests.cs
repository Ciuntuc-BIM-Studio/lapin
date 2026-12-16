using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Architecture.SpaceLayout;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The shell (Anvelopă, docs/plan-shell-volume.md, decisions 3668–3669, 3676; stages 1 and 2): a parametric part cut at the
/// project's storeys into footprints, "as below" with overrides, terraces and cantilevers, its edits one undo step each, applied
/// and built through the space layout's build with the same GlobalIds.
/// </summary>
public class ShellTests
{
    /// <summary>A project of <paramref name="n"/> storeys of 3 m from ±0.00 (P, E1, E2…).</summary>
    static Fixture Project(int n = 2)
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        if (n > 1) f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray([.. Enumerable.Range(0, n - 1).Select(_ => (JsonNode)3.0)]), ["name"] = "E{n}", ["start"] = 1 });
        return f;
    }

    static List<Entity> Storeys(Fixture f) => [.. Spatial.Storeys(f.Model)];

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();

    static JsonObject StoreyOf(JsonObject read, string storeyId) =>
        read["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == storeyId);

    static double Area(JsonObject read, string storeyId) => (double)StoreyOf(read, storeyId)["area"]!;

    static string Side(JsonObject storey, string facing) =>
        (string)storey["segments"]!.AsArray().Single(s => (string?)s!["facing"] == facing)!["id"]!;

    static string Shell(Fixture f, double w = 12, double d = 9) =>
        (string)f.Run("architecture.createShell", new JsonObject { ["rectangle"] = new JsonArray(0, 0, w, d) })!["id"]!;

    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();

    [Fact]
    public void A_parametric_part_is_cut_at_each_storeys_plan_cut_into_its_footprints()
    {
        var f = Project(2);
        var (p, e) = (Storeys(f)[0], Storeys(f)[1]);
        // Two bodies: the ground floor's 12 × 9 to 3 m, the upper one's 12 × 6 from 3 to 6 m (its south 3 m set back).
        var def = new JsonObject
        {
            ["params"] = new JsonArray(
                new JsonObject { ["key"] = "W", ["kind"] = "length", ["default"] = 12 },
                new JsonObject { ["key"] = "D", ["kind"] = "length", ["default"] = 9 },
                new JsonObject { ["key"] = "S", ["kind"] = "length", ["default"] = 3 }),
            ["bodies"] = new JsonArray(
                new JsonObject { ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray("W", 0), new JsonArray("W", "D"), new JsonArray(0, "D")), ["depth"] = 3 },
                new JsonObject { ["plane"] = "xy", ["points"] = new JsonArray(new JsonArray(0, "S"), new JsonArray("W", "S"), new JsonArray("W", "D"), new JsonArray(0, "D")), ["depth"] = 3, ["offset"] = new JsonArray(0, 0, 3) }),
        };
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["spec"] = new JsonObject { ["source"] = new JsonObject { ["def"] = def } } })!["id"]!;
        var r = Read(f, id);
        Assert.True((bool)r["ok"]!);
        Assert.Equal(2, r["storeys"]!.AsArray().Count);
        Assert.Equal(108, Area(r, p.Id), 6);
        Assert.Equal(72, Area(r, e.Id), 6);
        // Read at the plan's cut: 1.20 m over each level.
        Assert.Equal(4.2, (double)StoreyOf(r, e.Id)["cut"]!, 6);
        // The upper storey's setback is a terrace on the roof below (decision 3584): 12 × 3.
        var terrace = StoreyOf(r, e.Id)["terraces"]!.AsArray().Single()!;
        Assert.Equal(36, (double)terrace["area"]!, 6);
        Assert.Empty(StoreyOf(r, e.Id)["cantilevers"]!.AsArray());
        // A parameter changed: the footprints follow, nothing else to do.
        Op(f, id, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["W"] = 15 } });
        r = Read(f, id);
        Assert.Equal(135, Area(r, p.Id), 6);
        Assert.Equal(90, Area(r, e.Id), 6);
        Assert.Contains(r["params"]!.AsArray(), x => (string?)x!["key"] == "W" && (double)x["value"]! == 15 && (bool)x["own"]!);
        // Each side has its id, facing and length; the first ring starts at its lowest corner and turns counter-clockwise.
        var segs = StoreyOf(r, p.Id)["segments"]!.AsArray();
        Assert.Equal(["l0s0", "l0s1", "l0s2", "l0s3"], segs.Select(s => (string)s!["id"]!).ToArray());
        Assert.Equal(["S", "E", "N", "W"], segs.Select(s => (string)s!["facing"]!).ToArray());
        // The shell is the project's only: no IFC entity, and no geometry.
        Assert.Null(f.Session.Geometry(id));
    }

    [Fact]
    public void The_body_reaches_the_storeys_as_they_are_and_follows_them()
    {
        var f = Project(2);
        var id = Shell(f);
        Assert.Equal(2, Read(f, id)["storeys"]!.AsArray().Count);
        // A storey added on top: the shell's Top follows the project (nothing copied), so the body reaches it.
        f.Run("storey.create", new JsonObject { ["name"] = "E2", ["height"] = 3 });
        var r = Read(f, id);
        Assert.Equal(3, r["storeys"]!.AsArray().Count);
        Assert.True(r["params"]!.AsArray().Single(x => (string?)x!["key"] == ShellModel.TopParam)!["project"]!.GetValue<bool>());
        Assert.Equal(9, (double)r["params"]!.AsArray().Single(x => (string?)x!["key"] == ShellModel.TopParam)!["value"]!, 6);
        // The top storey made lower than its plan cut: the body ends below the cut, so that storey has no footprint.
        var top = Storeys(f)[2];
        f.Run("storey.update", new JsonObject { ["id"] = top.Id, ["height"] = 1.0 });
        Assert.Equal(2, Read(f, id)["storeys"]!.AsArray().Count);
        // A plan cut raised on a storey's own floor plan is where it is read.
        f.Run("storey.update", new JsonObject { ["id"] = top.Id, ["height"] = 3.0 });
        Assert.Equal(7.2, (double)StoreyOf(Read(f, id), top.Id)["cut"]!, 6);
    }

    [Fact]
    public void A_storey_is_as_below_until_it_has_its_own_and_Shift_carries_an_edit_up()
    {
        var f = Project(3);
        var (p, e1, e2) = (Storeys(f)[0], Storeys(f)[1], Storeys(f)[2]);
        var id = Shell(f);
        var r = Read(f, id);
        Assert.All(r["storeys"]!.AsArray(), s => Assert.False((bool)s!["own"]!));
        // E1's south side pushed in 2 m (a setback) on E1 only: E2 keeps what it had, its overrides written as its own.
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = e1.Id, ["segment"] = Side(StoreyOf(r, e1.Id), "S"), ["by"] = -2 });
        r = Read(f, id);
        Assert.Equal(108, Area(r, p.Id), 6);
        Assert.Equal(84, Area(r, e1.Id), 6);
        Assert.Equal(108, Area(r, e2.Id), 6);
        Assert.True((bool)StoreyOf(r, e1.Id)["own"]!);
        Assert.True((bool)StoreyOf(r, e2.Id)["own"]!);
        Assert.Equal(24, (double)StoreyOf(r, e1.Id)["terraces"]!.AsArray().Single()!["area"]!, 6);
        // E2 over the setback is a cantilever over E1's terrace.
        Assert.Equal(24, (double)StoreyOf(r, e2.Id)["cantilevers"]!.AsArray().Single()!["area"]!, 6);
        // E2 back to "as below": it takes E1's setback.
        Op(f, id, new JsonObject { ["op"] = "reset", ["storeyId"] = e2.Id });
        r = Read(f, id);
        Assert.False((bool)StoreyOf(r, e2.Id)["own"]!);
        Assert.Equal(e1.Id, (string?)StoreyOf(r, e2.Id)["from"]);
        Assert.Equal(84, Area(r, e2.Id), 6);
        // Shift (above): E1's east side pulled out 1 m on E1 and every storey above it.
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = e1.Id, ["segment"] = Side(StoreyOf(r, e1.Id), "E"), ["by"] = 1, ["above"] = true });
        r = Read(f, id);
        Assert.Equal(13 * 7, Area(r, e1.Id), 6);
        Assert.Equal(13 * 7, Area(r, e2.Id), 6);
        Assert.Equal(108, Area(r, p.Id), 6);
        // A cantilever over P's east side: 1 × 7.
        Assert.Equal(7, (double)StoreyOf(r, e1.Id)["cantilevers"]!.AsArray().Single()!["area"]!, 6);
        // The source changed under the overrides: they are found again by their facing, and follow.
        Op(f, id, new JsonObject { ["op"] = "values", ["values"] = new JsonObject { ["D"] = 10 } });
        r = Read(f, id);
        Assert.Equal(13 * 8, Area(r, e1.Id), 6);
        Assert.Empty(StoreyOf(r, e1.Id)["problems"]!.AsArray());
    }

    [Fact]
    public void A_push_too_far_is_refused_and_a_leaning_footprint_is_said()
    {
        var f = Project(2);
        var e = Storeys(f)[1];
        var id = Shell(f);
        var r = Read(f, id);
        var ex = Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = e.Id, ["segment"] = Side(StoreyOf(r, e.Id), "S"), ["by"] = -9.5 }));
        Assert.Contains("Pushed that far", ex.Message);
        // A footprint drawn with a leaning side: read and said, never built in this stage.
        Op(f, id, new JsonObject { ["op"] = "outline", ["storeyId"] = e.Id, ["loops"] = new JsonArray(new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(10, 9), new JsonArray(0, 9))) });
        r = Read(f, id);
        Assert.False((bool)StoreyOf(r, e.Id)["orthogonal"]!);
        Assert.Contains("not orthogonal", (string)StoreyOf(r, e.Id)["problems"]!.AsArray().First()!);
        var build = Assert.Throws<CommandException>(() => f.Run("architecture.buildShell", new JsonObject { ["id"] = id }));
        Assert.Contains("not orthogonal", build.Message);
    }

    [Fact]
    public void Each_edit_is_one_undo_step_and_a_draft_changes_nothing()
    {
        var f = Project(2);
        var e = Storeys(f)[1];
        var id = Shell(f);
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        var r = Read(f, id);
        // A draft edit (edit mode): the answer has the new spec and read, the model is as it was.
        var draft = f.Session.Query("architecture.shellOp", new JsonObject
        {
            ["id"] = id, ["spec"] = r["spec"]!.DeepClone(),
            ["op"] = new JsonObject { ["op"] = "push", ["storeyId"] = e.Id, ["segment"] = Side(StoreyOf(r, e.Id), "N"), ["by"] = 2 },
        })!.AsObject();
        Assert.Equal(12 * 11, Area(draft["read"]!.AsObject(), e.Id), 6);
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
        // The same edit made: one undo step.
        Op(f, id, new JsonObject { ["op"] = "push", ["storeyId"] = e.Id, ["segment"] = Side(StoreyOf(r, e.Id), "N"), ["by"] = 2 });
        Assert.Equal(132, Area(Read(f, id), e.Id), 6);
        f.Session.Undo();
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
        // Deleted and brought back.
        f.Run("architecture.deleteShell", new JsonObject { ["id"] = id });
        Assert.Null(f.Model.Get(id));
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(id));
    }

    static List<Entity> Built(Fixture f, string id) =>
        [.. f.Model.Entities.Where(e => e.Attrs[LayoutBuild.Key] is JsonObject o && (string?)o["layout"] == Shells.LayoutName(id))];

    [Fact]
    public void Applied_it_builds_once_keeps_its_ids_and_maps_its_sides_to_their_walls()
    {
        var f = Project(2);
        var (p, e) = (Storeys(f)[0], Storeys(f)[1]);
        var id = Shell(f);
        var spec = Read(f, id)["spec"]!.AsObject();
        // Edit mode left: the draft applied and built in one undo step.
        var r = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone() })!.AsObject();
        Assert.True((bool)r["built"]!);
        Assert.False((bool)r["changed"]!);
        var made = Built(f, id);
        Assert.Equal(8, made.Count(x => x.Class == IfcClass.Wall));
        Assert.Equal(2, made.Count(x => x.Class == IfcClass.Space));
        Assert.Equal(2, made.Count(x => x.Class == IfcClass.Slab));
        Assert.All(made.Where(x => x.Class == IfcClass.Wall && Spatial.StoreyOf(f.Model, x.Id)!.Id == p.Id), w => Assert.Equal(3, w.Num("height"), 6));
        // The abstract model mapped to what it built: each side its wall, each storey its room and floor.
        var read = Read(f, id);
        Assert.True((bool)read["upToDate"]!);
        var builtP = StoreyOf(read, p.Id)["built"]!.AsObject();
        Assert.Equal(4, builtP["walls"]!.AsObject().Count);
        Assert.Single(builtP["rooms"]!.AsArray());
        // Applied again unchanged: nothing is rebuilt.
        var again = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = spec.DeepClone() })!.AsObject();
        Assert.False((bool)again["built"]!);
        // A setback on E applied: built again, every element keeping its GlobalId; P's walls the same.
        var ids = made.Select(x => x.Id).ToHashSet();
        var pWalls = builtP["walls"]!.AsObject().ToDictionary(kv => kv.Key, kv => kv.Value!.AsArray().Select(x => (string)x!).ToList());
        var draft = f.Session.Query("architecture.shellOp", new JsonObject
        {
            ["id"] = id, ["spec"] = spec.DeepClone(),
            ["op"] = new JsonObject { ["op"] = "push", ["storeyId"] = e.Id, ["segment"] = Side(StoreyOf(read, e.Id), "S"), ["by"] = -2 },
        })!.AsObject();
        var applied = f.Run("architecture.applyShell", new JsonObject { ["id"] = id, ["spec"] = draft["spec"]!.DeepClone() })!.AsObject();
        Assert.True((bool)applied["changed"]!);
        Assert.True((bool)applied["built"]!);
        var remade = Built(f, id);
        Assert.Equal(ids.Count, remade.Count);
        Assert.All(remade, x => Assert.Contains(x.Id, ids));
        read = Read(f, id);
        var pAfter = StoreyOf(read, p.Id)["built"]!["walls"]!.AsObject().ToDictionary(kv => kv.Key, kv => kv.Value!.AsArray().Select(x => (string)x!).ToList());
        Assert.Equal(pWalls.Keys.Order(), pAfter.Keys.Order());
        foreach (var k in pWalls.Keys) Assert.Equal(pWalls[k], pAfter[k]);
        Assert.Equal(84, Area(read, e.Id), 6);
        // Undo: the shell's spec and its build as they were, in one step.
        f.Session.Undo();
        Assert.Equal(108, Area(Read(f, id), e.Id), 6);
        Assert.Equal(ids.Count, Built(f, id).Count);
        // A storey's height changed: the walls' heights follow when applied (the build depends on them).
        f.Run("storey.update", new JsonObject { ["id"] = p.Id, ["height"] = 3.5 });
        Assert.False((bool)Read(f, id)["upToDate"]!);
        var follow = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!.AsObject();
        Assert.True((bool)follow["built"]!);
        Assert.All(Built(f, id).Where(x => x.Class == IfcClass.Wall && Spatial.StoreyOf(f.Model, x.Id)!.Id == p.Id), w => Assert.Equal(3.5, w.Num("height"), 6));
    }

    [Fact]
    public void The_footprints_geometry_pushes_compares_and_lays_out_rectangles()
    {
        var l = ShellFootprints.FromLoops([new List<Vec2> { new(0, 9), new(0, 0), new(12, 0), new(12, 9) }]);
        var ring = Assert.Single(l);
        Assert.Equal(new Vec2(0, 0), ring.Points[0]);
        Assert.True(Polygon2.SignedArea(ring.Points) > 0);
        // The east side pushed in 4 m.
        var pushed = ShellFootprints.Push(l, 0, 1, -4);
        Assert.Equal(8 * 9, ShellFootprints.Area(pushed), 6);
        var lShape = ShellFootprints.FromLoops([new List<Vec2> { new(0, 0), new(12, 0), new(12, 4), new(6, 4), new(6, 9), new(0, 9) }]);
        Assert.Equal(12 * 4 + 6 * 5, ShellFootprints.Area(lShape), 6);
        var rects = ShellFootprints.Rectangles(lShape);
        Assert.Equal(ShellFootprints.Area(lShape), rects.Sum(x => (x.X2 - x.X1) * (x.Y2 - x.Y1)), 6);
        // A courtyard is a hole, turned clockwise: its sides face into it (its west side east).
        var court = ShellFootprints.FromLoops([new List<Vec2> { new(0, 0), new(12, 0), new(12, 12), new(0, 12) }, new List<Vec2> { new(4, 4), new(8, 4), new(8, 8), new(4, 8) }]);
        Assert.Equal(2, court.Count);
        Assert.True(court[1].Hole);
        Assert.Equal(144 - 16, ShellFootprints.Area(court), 6);
        Assert.Equal("E", ShellFootprints.Facing(ShellFootprints.Outward(court[1].Points[0], court[1].Points[1])));
        Assert.Equal(144 - 16, ShellFootprints.Rectangles(court).Sum(x => (x.X2 - x.X1) * (x.Y2 - x.Y1)), 6);
        // Below less above: the terrace.
        Assert.Equal(12 * 4 + 6 * 5 - 6 * 5, ShellFootprints.Area(ShellFootprints.Subtract(lShape, ShellFootprints.FromLoops([new List<Vec2> { new(0, 4), new(6, 4), new(6, 9), new(0, 9) }]))), 6);
    }
}
