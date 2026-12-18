using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// Temporary dimensions on the shell's lines (docs/plan-shell-engine.md §2.8, S2, decision 3832; built as docs/plan-shell-simple.md
/// item 4, decision 3848): a knife or a façade measured to the nearest axis, knife or side on each side, its own reference always
/// among them; a value typed moves it exactly; the padlock makes the dimension its reference (an axis, a knife, the façade), and
/// opened, sets it free where it stands.
/// </summary>
public class ShellDimsTests
{
    static (Fixture F, string Shell, string[] Storeys, string[] Ax, string[] Ay) Project()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        f.Run("storey.createMany", new JsonObject { ["heights"] = new JsonArray(3.0), ["name"] = "E{n}", ["start"] = 1 });
        f.Run("drafting.makeGrid", new JsonObject { ["x"] = new JsonArray(6, 6), ["y"] = new JsonArray(9) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "Body", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        var axes = Read(f, id)["axes"]!;
        return (f, id, [.. Spatial.Storeys(f.Model).Select(s => s.Id)],
            [.. axes["x"]!.AsArray().Select(a => (string)a!["name"]!)], [.. axes["y"]!.AsArray().Select(a => (string)a!["name"]!)]);
    }

    static JsonObject Read(Fixture f, string id) => f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!.AsObject();
    static JsonObject StoreyOf(JsonObject read, string storeyId) => read["storeys"]!.AsArray().Select(s => s!.AsObject()).Single(s => (string?)s["storeyId"] == storeyId);
    static double At(Fixture f, string shell, string storey, string knife) => (double)StoreyOf(Read(f, shell), storey)["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!["at"]!;
    static JsonObject Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op })!.AsObject();
    static JsonObject Spec(Fixture f, string id, string knife) => ShellModel.SpecOf(f.Model.Get(id)!)["knives"]!.AsArray().Single(k => (string?)k!["id"] == knife)!.AsObject();
    static List<JsonObject> Dims(Fixture f, string id, string storey, string? knife = null, string? side = null)
    {
        var a = new JsonObject { ["id"] = id, ["storeyId"] = storey };
        if (knife != null) a["knife"] = knife;
        if (side != null) a["side"] = side;
        return [.. f.Session.Query("architecture.shellDims", a)!["dims"]!.AsArray().Select(d => d!.AsObject())];
    }

    [Fact]
    public void A_knife_is_measured_to_the_nearest_line_on_each_side_and_to_its_own_reference()
    {
        var (f, id, st, ax, _) = Project();
        // A free knife at 2.40 between the west façade (on axis A, x = 0) and the middle axis (x = 6).
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 2.4, ["every"] = true });
        var d = Dims(f, id, st[0], knife: "k1");
        Assert.Equal(2, d.Count);
        var west = d.Single(x => (int)x["side"]! == -1);
        var east = d.Single(x => (int)x["side"]! == 1);
        // The façade lies on axis A: the knife's line and the side measure the same; the nearest is taken (a side before an axis).
        Assert.Equal(2.4, (double)west["value"]!, 6);
        Assert.Equal(3.6, (double)east["value"]!, 6);
        Assert.Equal(ShellKnives.AxisId(ax[1]), (string)east["to"]!);
        Assert.Equal("axis", (string)east["kind"]!);
        Assert.False((bool)east["parent"]!);
        // A second knife between them: it is nearer on the east.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 4.0, ["every"] = true });
        Assert.Equal("k2", (string)Dims(f, id, st[0], knife: "k1").Single(x => (int)x["side"]! == 1)["to"]!);
        // On an axis by an offset: the dimension to its axis is its own reference, shown however near the others are.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[2], ["offset"] = -1.2, ["every"] = true });
        var k3 = Dims(f, id, st[0], knife: "k3");
        var toAxis = k3.Single(x => (string)x["to"]! == ShellKnives.AxisId(ax[2]));
        Assert.True((bool)toAxis["parent"]!);
        Assert.False((bool)toAxis["locked"]!); // an axis's offset is Adjust's until the padlock keeps it
        Assert.Equal(1.2, (double)toAxis["value"]!, 6);
    }

    [Fact]
    public void A_value_typed_moves_the_knife_exactly_and_sets_its_own_offset_when_measured_to_its_parent()
    {
        var (f, id, st, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 2.4, ["every"] = true });   // k1, free
        // 2.37 from the middle axis, typed: exact (not on the module), on the side of the axis where it is.
        Op(f, id, new JsonObject { ["op"] = "setDim", ["id"] = "k1", ["to"] = ShellKnives.AxisId(ax[1]), ["value"] = 2.37, ["storeyId"] = st[0] });
        Assert.Equal(3.63, At(f, id, st[0], "k1"), 6);
        Assert.True((bool)Spec(f, id, "k1")["exact"]!);
        Assert.Equal(3.63, (double)Spec(f, id, "k1")["at"]!, 6);
        // On an axis by an offset, measured to another line: the offset changes, the axis stays its reference.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["axis"] = ax[1], ["offset"] = 1.2, ["every"] = true }); // k2 at 7.2
        Op(f, id, new JsonObject { ["op"] = "setDim", ["id"] = "k2", ["to"] = "side:" + EastSide(f, id, st[0]), ["value"] = 3.333, ["storeyId"] = st[0] });
        Assert.Equal(12 - 3.333, At(f, id, st[0], "k2"), 6);
        Assert.Equal(ax[1], (string?)Spec(f, id, "k2")["axis"]);
        Assert.Equal(2.667, (double)Spec(f, id, "k2")["offset"]!, 6);
        // Measured to its own axis: its offset is the value typed.
        Op(f, id, new JsonObject { ["op"] = "setDim", ["id"] = "k2", ["to"] = ShellKnives.AxisId(ax[1]), ["value"] = 1.5, ["storeyId"] = st[0] });
        Assert.Equal(1.5, (double)Spec(f, id, "k2")["offset"]!, 6);
        // A façade's dimension typed pushes the side: the east face 7.00 from the middle axis, pulled out by 1.00.
        Op(f, id, new JsonObject { ["op"] = "setDim", ["side"] = EastSide(f, id, st[0]), ["to"] = ShellKnives.AxisId(ax[1]), ["value"] = 7.0, ["storeyId"] = st[0] });
        Assert.Equal(13 * 9, (double)StoreyOf(Read(f, id), st[0])["area"]!, 6);
        Assert.Throws<CommandException>(() => Op(f, id, new JsonObject { ["op"] = "setDim", ["id"] = "k2", ["to"] = "k1", ["value"] = -1 }));
    }

    static string EastSide(Fixture f, string id, string storey) =>
        (string)StoreyOf(Read(f, id), storey)["segments"]!.AsArray().Single(s => (string?)s!["facing"] == "E")!["id"]!;

    [Fact]
    public void The_padlock_makes_the_dimension_the_knifes_reference_and_opened_sets_it_free_where_it_stands()
    {
        var (f, id, st, ax, _) = Project();
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 2.0, ["every"] = true });   // k1, the hall's line
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 3.5, ["every"] = true });   // k2
        // Locked to k1: "1.50 from the hall's line", for good.
        Op(f, id, new JsonObject { ["op"] = "lock", ["id"] = "k2", ["to"] = "k1", ["storeyId"] = st[0] });
        var k2 = Spec(f, id, "k2");
        Assert.Equal("k1", (string?)k2["ref"]);
        Assert.Equal(1.5, (double)k2["offset"]!, 6);
        Assert.True((bool)k2["lock"]!);
        Assert.Null(k2["at"]);
        var toK1 = Dims(f, id, st[0], knife: "k2").Single(x => (string)x["to"]! == "k1");
        Assert.True((bool)toK1["parent"]!);
        Assert.True((bool)toK1["locked"]!);
        Op(f, id, new JsonObject { ["op"] = "moveKnife", ["id"] = "k1", ["to"] = 2.6 });
        Assert.Equal(4.1, At(f, id, st[0], "k2"), 6);
        // Opened: free where it stands.
        Op(f, id, new JsonObject { ["op"] = "unlock", ["id"] = "k2", ["storeyId"] = st[0] });
        k2 = Spec(f, id, "k2");
        Assert.Null(k2["ref"]);
        Assert.Null(k2["lock"]);
        Assert.Equal(4.1, (double)k2["at"]!, 6);
        // Locked to an axis: its axis and offset, held; opened, it keeps them and Adjust may move it again.
        Op(f, id, new JsonObject { ["op"] = "lock", ["id"] = "k2", ["to"] = ShellKnives.AxisId(ax[1]), ["storeyId"] = st[0] });
        k2 = Spec(f, id, "k2");
        Assert.Equal(ax[1], (string?)k2["axis"]);
        Assert.Equal(-1.9, (double)k2["offset"]!, 6);
        Assert.True((bool)k2["lock"]!);
        Op(f, id, new JsonObject { ["op"] = "unlock", ["id"] = "k2" });
        Assert.Equal(ax[1], (string?)Spec(f, id, "k2")["axis"]);
        Assert.Null(Spec(f, id, "k2")["lock"]);
        // Locked to the north façade (the storey's outermost side facing north): kept as that face, on each storey its own.
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 8.1, ["every"] = true });   // k3
        var north = (string)StoreyOf(Read(f, id), st[0])["segments"]!.AsArray().Single(s => (string?)s!["facing"] == "N")!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "lock", ["id"] = "k3", ["to"] = "side:" + north, ["storeyId"] = st[0] });
        Assert.Equal("face:N", (string?)Spec(f, id, "k3")["ref"]);
        Assert.Equal(-0.9, (double)Spec(f, id, "k3")["offset"]!, 6);
        Assert.Equal("side:" + north, (string)Dims(f, id, st[0], knife: "k3").Single(x => (bool)x["parent"]!)["to"]!);
    }
}
