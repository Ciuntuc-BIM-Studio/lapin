using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Architecture.Shell;
using Lapin.Architecture.SpaceLayout;
using Lapin.Drafting;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// What a shell builds is one group (decision 3811): named as the shell, the same group at every build, its membership the
/// shell's; Ungroup explodes it into plain elements a later build leaves alone; the IFC export writes them as plain elements.
/// </summary>
public class ShellGroupTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-shellgroup-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    /// <summary>One storey, a 12 × 9 shell cut into four cells: a living room (two), a kitchen and a terrace; built.</summary>
    static (Fixture F, string Shell, JsonObject Built) Built()
    {
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        f.Run("storey.update", new JsonObject { ["id"] = first.Id, ["name"] = "P", ["elevation"] = 0, ["height"] = 3 });
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["name"] = "House", ["rectangle"] = new JsonArray(0, 0, 12, 9) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 6, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "y", ["at"] = 4.5, ["every"] = true });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "living", ["function"] = "Living", ["target"] = 40 });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "kitchen", ["function"] = "Kitchen", ["target"] = 25 });
        Op(f, id, new JsonObject { ["op"] = "room", ["id"] = "terrace", ["kind"] = "outdoor", ["function"] = "terrace" });
        var cells = f.Session.Query("architecture.readShell", new JsonObject { ["id"] = id })!["storeys"]![0]!["cells"]!.AsArray();
        var west = cells.Where(c => (double)c!["seed"]![0]! < 6).Select(c => (JsonNode)(string)c!["id"]!).ToArray();
        var east = cells.Where(c => (double)c!["seed"]![0]! > 6).OrderBy(c => (double)c!["seed"]![1]!).Select(c => (string)c!["id"]!).ToArray();
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = first.Id, ["space"] = "living", ["cells"] = new JsonArray(west) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = first.Id, ["space"] = "kitchen", ["cells"] = new JsonArray(east[0]) });
        Op(f, id, new JsonObject { ["op"] = "assign", ["storeyId"] = first.Id, ["space"] = "terrace", ["cells"] = new JsonArray(east[1]) });
        var built = f.Run("architecture.applyShell", new JsonObject { ["id"] = id })!.AsObject();
        return (f, id, built);
    }

    static void Op(Fixture f, string id, JsonObject op) => f.Run("architecture.editShell", new JsonObject { ["id"] = id, ["op"] = op });
    static JsonArray Ids(params string[] ids) => new([.. ids.Select(x => (JsonNode)x)]);
    static List<Entity> Marked(Fixture f) => [.. f.Model.Entities.Where(e => ShellGroups.ShellOf(e) != null)];

    [Fact]
    public void What_a_shell_builds_is_one_group_named_as_the_shell_and_kept_on_every_build()
    {
        var (f, shell, built) = Built();
        var group = Assert.Single(Groups.All(f.Model));
        Assert.Equal("House", group.Name);
        Assert.Equal(shell, group.Str(ShellGroups.Key));
        Assert.Equal(group.Id, (string?)built["group"]);
        var members = Groups.MembersOf(f.Model, group.Id).ToHashSet();
        // Everything it built that may be in a group: walls, floors, rooms, doors and windows; openings come with their walls.
        foreach (var e in Marked(f).Where(e => e.Class != IfcClass.OpeningElement)) Assert.Contains(e.Id, members);
        Assert.Contains(members, x => f.Model.Get(x)!.Class == IfcClass.Wall);
        Assert.Contains(members, x => f.Model.Get(x)!.Class == IfcClass.Space);
        Assert.Contains(members, x => f.Model.Get(x)!.Class is IfcClass.Door or IfcClass.Window);
        Assert.DoesNotContain(members, x => f.Model.Get(x)!.Class == IfcClass.OpeningElement);
        // The terrace's own parts (its floor, its railings) are the shell's too.
        foreach (var part in f.Model.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) != null)) Assert.Contains(part.Id, members);

        // Built again (whether or not it changed), and after an edit: the same group, holding what it built now.
        f.Run("architecture.buildShell", new JsonObject { ["id"] = shell });
        Op(f, shell, new JsonObject { ["op"] = "room", ["id"] = "kitchen", ["function"] = "Kitchen", ["target"] = 30 });
        f.Run("element.rename", new JsonObject { ["id"] = shell, ["name"] = "Villa" });
        var again = f.Run("architecture.applyShell", new JsonObject { ["id"] = shell, ["name"] = "Villa" })!;
        var same = Assert.Single(Groups.All(f.Model));
        Assert.Equal(group.Id, same.Id);
        Assert.Equal(group.Id, (string?)again["group"]);
        Assert.Equal("Villa", same.Name);
        members = Groups.MembersOf(f.Model, same.Id).ToHashSet();
        foreach (var e in Marked(f).Where(e => e.Class != IfcClass.OpeningElement)) Assert.Contains(e.Id, members);
        Assert.All(members, x => Assert.NotNull(f.Model.Get(x)));
    }

    [Fact]
    public void Its_membership_is_the_shells_and_the_group_is_not_moved_as_one()
    {
        var (f, _, _) = Built();
        var group = Groups.All(f.Model).Single();
        var wall = Groups.MembersOf(f.Model, group.Id).First(x => f.Model.Get(x)!.Class == IfcClass.Wall);
        var other = f.Wall(20, 0, 24, 0);
        Assert.Throws<CommandException>(() => f.Run("group.create", new JsonObject { ["ids"] = Ids(wall, other) }));
        Assert.Throws<CommandException>(() => f.Run("group.create", new JsonObject { ["ids"] = Ids(group.Id, other) }));
        Assert.Throws<CommandException>(() => f.Run("group.remove", new JsonObject { ["ids"] = Ids(wall) }));
        Assert.Throws<CommandException>(() => f.Run("group.add", new JsonObject { ["id"] = group.Id, ["ids"] = Ids(other) }));
        Assert.Throws<CommandException>(() => f.Run("element.transform", new JsonObject { ["ids"] = Ids(group.Id), ["by"] = new JsonArray(1, 0) }));
        // A copy is a plain element: a later build of the shell does not find it.
        var before = f.Model.Entities.Select(e => e.Id).ToHashSet();
        f.Run("element.transform", new JsonObject { ["ids"] = Ids(wall), ["op"] = "copy", ["by"] = new JsonArray(0, 20) });
        var copy = Assert.Single(f.Model.Entities, e => !before.Contains(e.Id) && e.Class == IfcClass.Wall);
        Assert.Null(copy.Attrs[LayoutBuild.Key]);
        Assert.Null(Groups.Of(f.Model, copy.Id));
    }

    [Fact]
    public void Exploded_its_elements_are_plain_and_a_later_build_leaves_them_alone()
    {
        var (f, shell, _) = Built();
        var group = Groups.All(f.Model).Single();
        var members = Groups.MembersOf(f.Model, group.Id).ToList();
        var count = f.Model.Entities.Count();
        var r = f.Run("group.ungroup", new JsonObject { ["ids"] = Ids(group.Id) })!;
        Assert.Equal(members.Count, r["ids"]!.AsArray().Count);
        Assert.Empty(Groups.All(f.Model));
        Assert.Empty(Marked(f));
        Assert.All(members, x => Assert.Null(f.Model.Get(x)!.Attrs[LayoutBuild.RuleKeysKey]));
        Assert.Equal(count - 1, f.Model.Entities.Count());
        // The shell stays, unbuilt.
        Assert.Null(f.Model.Get(shell)!.Attrs["built"]);
        // Plain elements: moved aside as any (the build would meet them where they stood).
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray([.. members.Select(x => (JsonNode)x)]), ["by"] = new JsonArray(0, 40) });
        var plain = members.ToDictionary(x => x, x => f.Model.Get(x)!.Attrs.ToJsonString());

        // Built again: a new set in a new group; the exploded elements untouched.
        var again = f.Run("architecture.applyShell", new JsonObject { ["id"] = shell })!;
        Assert.True((bool)again["built"]!);
        var fresh = Assert.Single(Groups.All(f.Model));
        Assert.NotEqual(group.Id, fresh.Id);
        foreach (var (id, attrs) in plain) Assert.Equal(attrs, f.Model.Get(id)!.Attrs.ToJsonString());
        Assert.DoesNotContain(Groups.MembersOf(f.Model, fresh.Id), plain.ContainsKey);

        // One undo step each: undone (the build, the move, the explode), the group is back as it was.
        f.Session.Undo();
        f.Session.Undo();
        f.Session.Undo();
        Assert.Equal(group.Id, Assert.Single(Groups.All(f.Model)).Id);
        Assert.NotEmpty(Marked(f));
    }

    [Fact]
    public void A_deleted_shell_leaves_its_elements_plain()
    {
        var (f, shell, _) = Built();
        var members = Groups.MembersOf(f.Model, Groups.All(f.Model).Single().Id).ToList();
        f.Run("architecture.deleteShell", new JsonObject { ["id"] = shell });
        Assert.Empty(Groups.All(f.Model));
        Assert.Empty(Marked(f));
        Assert.All(members, x => Assert.NotNull(f.Model.Get(x)));
    }

    [Fact]
    public void The_IFC_export_writes_the_shells_elements_as_plain_ones()
    {
        var (f, _, _) = Built();
        var a = f.Wall(20, 0, 24, 0);
        var b = f.Wall(24, 0, 24, 3);
        f.Run("group.create", new JsonObject { ["ids"] = Ids(a, b), ["name"] = "Shed" });
        var path = Path.Combine(_dir, "house.ifc");
        IfcExport.Write(f.Session, path);
        var text = File.ReadAllText(path);
        Assert.DoesNotContain("'House'", text);
        Assert.DoesNotContain("spaceLayout", text);
        Assert.DoesNotContain("shell:", text);
        // A user's own group goes out as before.
        Assert.Contains("'Shed'", text);
        Assert.Single(text.Split('\n'), l => l.Contains("IFCGROUP("));
        Assert.True(text.Split('\n').Count(l => l.Contains("IFCWALL")) >= 6);
    }

    [Fact]
    public void An_older_projects_built_shell_is_grouped_as_it_opens()
    {
        var (f, shell, _) = Built();
        var group = Groups.All(f.Model).Single();
        var members = Groups.MembersOf(f.Model, group.Id).ToHashSet();
        // As an older build saved it: no group.
        var es = f.Model.Entities.Where(e => e.Id != group.Id).ToList();
        var rs = f.Model.Relations.Where(r => r.Relating != group.Id).ToList();
        var (ues, urs) = new ShellGroups.GroupUpgrade().Upgrade(es, rs);
        var made = Assert.Single(ues, ShellGroups.IsShellGroup);
        Assert.Equal(shell, made.Str(ShellGroups.Key));
        Assert.Equal("House", made.Name);
        Assert.Equal(members, urs.Single(r => r.Relating == made.Id && r.Class == Groups.Rel).Related.ToHashSet());
        // Upgraded again: nothing more.
        var (twice, _) = new ShellGroups.GroupUpgrade().Upgrade(ues, urs);
        Assert.Equal(ues.Count, twice.Count);
        // The same file loaded again makes the same group, relation included (audit 24.12.2026, E4).
        var (ues2, urs2) = new ShellGroups.GroupUpgrade().Upgrade(es, rs);
        Assert.Equal(made.Id, Assert.Single(ues2, ShellGroups.IsShellGroup).Id);
        Assert.Equal(urs.Select(r => r.Id), urs2.Select(r => r.Id));
    }

    [Fact]
    public void A_cut_storeys_walls_stay_the_shells_and_in_its_group()
    {
        // A leaning façade and a knife: the storey is built from cut cells (pieces that may share a key), none taken for a copy.
        var f = new Fixture(new ArchitectureModule(), new DraftingModule(), new StudioModule());
        var first = Spatial.Storeys(f.Model).First();
        foreach (var extra in Spatial.Storeys(f.Model).Skip(1).ToList()) f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(extra.Id) });
        var id = (string)f.Run("architecture.createShell", new JsonObject { ["footprint"] = new JsonArray(new JsonArray(0, 0), new JsonArray(12, 0), new JsonArray(10, 9), new JsonArray(0, 9)) })!["id"]!;
        Op(f, id, new JsonObject { ["op"] = "knife", ["dir"] = "x", ["at"] = 5, ["every"] = true });
        f.Run("architecture.applyShell", new JsonObject { ["id"] = id });
        var walls = Marked(f).Where(e => e.Class == IfcClass.Wall).Select(e => e.Id).ToHashSet();
        Assert.True(walls.Count >= 5, $"{walls.Count} walls");
        var group = Groups.All(f.Model).Single();
        Assert.Superset(walls, Groups.MembersOf(f.Model, group.Id).Where(x => f.Model.Get(x)!.Class == IfcClass.Wall).ToHashSet());
        Assert.Subset(Groups.MembersOf(f.Model, group.Id).ToHashSet(), walls);
        f.Run("architecture.buildShell", new JsonObject { ["id"] = id });
        Assert.Equal(walls, Marked(f).Where(e => e.Class == IfcClass.Wall).Select(e => e.Id).ToHashSet());
        Assert.Equal(f.Model.OfClass(IfcClass.Wall).Count(), walls.Count);
    }
}
