using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Steel;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>
/// The steel commands the interface gives by hand (the command triage of 24.12.2026, WIRE): Steel → Connection… on the members
/// picked (<c>steel.addNode</c>, its ends worked out from where they lie), and a member type's section or name changed in Steel
/// types (<c>steel.updateType</c>), its members following.
/// </summary>
public class SteelHandCommandsTests
{
    static Fixture F() => new(new StructureModule(), new SteelModule(), new DraftingModule(), new StudioModule());

    static string Member(Fixture f, double x1, double y1, double z1, double x2, double y2, double z2, string? type = null)
    {
        var a = new JsonObject { ["storeyId"] = f.Storey, ["x1"] = x1, ["y1"] = y1, ["z1"] = z1, ["x2"] = x2, ["y2"] = y2, ["z2"] = z2 };
        if (type != null) a["typeId"] = type;
        return (string)f.Run("steel.addMember", a)!["id"]!;
    }

    static JsonObject Auto(string kind, params string[] ids) =>
        new() { ["kind"] = kind, ["members"] = new JsonArray([.. ids.Select(id => (JsonNode)new JsonObject { ["id"] = id, ["end"] = "auto" })]) };

    static List<SteelNodes.Joined> Joined(Fixture f, JsonNode? r) => SteelNodes.MembersOf(f.Model.Get((string)r!["id"]!)!);

    static IEnumerable<Lapin.Geometry.Vec3> Body(Fixture f, string id) => f.Session.Geometry(id)!.Parts.Where(p => p.Key == "body").SelectMany(p => p.Solid.Vertices);

    [Fact]
    public void A_splice_by_hand_on_two_members_in_line_takes_the_ends_that_meet_and_sets_them_back()
    {
        var f = F();
        var (a, b) = (Member(f, 0, 0, 3, 4, 0, 3), Member(f, 4, 0, 3, 9, 0, 3));
        var steps = f.Session.Memory().UndoSteps;
        var r = f.Run("steel.addNode", Auto("splice", b, a));
        Assert.Equal(steps + 1, f.Session.Memory().UndoSteps);
        var js = Joined(f, r);
        Assert.Equal([(b, "start"), (a, "end")], js.Select(j => (j.Id, j.End)).ToArray());
        // The same setbacks as the splice Find connections makes (SteelNodeTests): each member back by its 20 mm plate.
        Assert.Equal(4 - 0.02, Body(f, a).Max(p => p.X), 6);
        Assert.Equal(4 + 0.02, Body(f, b).Min(p => p.X), 6);
        // Undone, the connection goes and the members stand as drawn.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(SteelNodes.Class));
        Assert.Equal(4, Body(f, a).Max(p => p.X), 6);
    }

    [Fact]
    public void A_base_takes_its_columns_lower_end_and_a_cleat_the_beams_end_at_the_column()
    {
        var f = F();
        // Drawn top down, the column's lower end is its end.
        var column = Member(f, 0, 0, 3, 0, 0, 0);
        Assert.Equal([(column, "end")], Joined(f, f.Run("steel.addNode", Auto("base", column))).Select(j => (j.Id, j.End)).ToArray());
        // A beam from 6 m away to the column's face: the first picked joined along its side, the beam by its end there.
        var beam = Member(f, 6, 0, 2.5, 0.15, 0, 2.5);
        Assert.Equal([(column, (string?)null), (beam, "end")], Joined(f, f.Run("steel.addNode", Auto("cleat", column, beam))).Select(j => (j.Id, j.End)).ToArray());
        // An end given stays as given; none, the member is joined along its side.
        var given = new JsonObject { ["kind"] = "fly", ["members"] = new JsonArray(new JsonObject { ["id"] = beam }, new JsonObject { ["id"] = column, ["end"] = "start" }) };
        Assert.Equal([(beam, (string?)null), (column, "start")], Joined(f, f.Run("steel.addNode", given)).Select(j => (j.Id, j.End)).ToArray());
        // A kind the engine does not know is refused, naming the kinds.
        Assert.Contains("column base", Assert.Throws<CommandException>(() => f.Run("steel.addNode", Auto("bracket", column))).Message);
    }

    [Fact]
    public void A_member_types_section_changed_takes_its_members_and_its_name_with_it()
    {
        var f = F();
        var type = (string)f.Run("steel.createType", new JsonObject { ["section"] = "IPE 200" })!["id"]!;
        Assert.Equal("Member IPE 200", f.Model.Get(type)!.Name);
        var m = Member(f, 0, 0, 3, 5, 0, 3, type);
        double Depth() => Body(f, m).Max(p => p.Z) - Body(f, m).Min(p => p.Z);
        Assert.Equal(0.2, Depth(), 6);
        var steps = f.Session.Memory().UndoSteps;
        f.Run("steel.updateType", new JsonObject { ["id"] = type, ["section"] = "IPE 300" });
        Assert.Equal(steps + 1, f.Session.Memory().UndoSteps);
        // Named after its section, it takes the new one's name; its member is an IPE 300 now.
        Assert.Equal("Member IPE 300", f.Model.Get(type)!.Name);
        Assert.Equal(0.3, Depth(), 6);
        // A name of its own stays when the section changes again; a name given alone changes only the name.
        f.Run("steel.updateType", new JsonObject { ["id"] = type, ["name"] = "Purlins" });
        f.Run("steel.updateType", new JsonObject { ["id"] = type, ["section"] = "IPE 200" });
        Assert.Equal("Purlins", f.Model.Get(type)!.Name);
        Assert.Equal(0.2, Depth(), 6);
        Assert.Contains("no such member type", Assert.Throws<CommandException>(() => f.Run("steel.updateType", new JsonObject { ["id"] = m, ["section"] = "IPE 300" })).Message);
    }
}
