using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// What a shell builds is one group (docs/plan-shell-volume.md, Built as one group; decision 3811): an <c>IfcGroup</c> named after
/// the shell and marked with its id (<see cref="Key"/>), its members the walls, floors, rooms, doors, windows, stairs, roofs and
/// outdoor parts the build made (those that may be in a group: <see cref="Groups.Groupable"/>; openings come with their hosts).
/// Every build keeps the same group (same GlobalId) and settles its members. A pick selects it; a double-click opens the shell's
/// edit mode. Membership is the shell's: its elements are not put in another group, taken out one by one or made a component,
/// and nothing else is put in its group. Exploding it (Ungroup) makes them plain elements with no reference to the shell
/// (<see cref="Explode"/>), and the shell stays, unbuilt. The IFC export writes them as plain elements: no group, no
/// <c>spaceLayout</c> in their Lapin_Intent (<see cref="Drive"/> as an <see cref="IIfcExportFilter"/>).
/// </summary>
public static class ShellGroups
{
    /// <summary>The attribute on the group: the id of the shell whose group it is.</summary>
    public const string Key = "shell";

    /// <summary>What ties an element to the shell that built it: its layout's key, and the layout's own keys of a room's openings.</summary>
    static readonly string[] RefKeys = [LayoutBuild.Key, LayoutBuild.RuleKeysKey];

    /// <summary>What shells' builds made in the command running (the rest carrying a shell's key is a copy: <see cref="Drive.After"/>).</summary>
    [ThreadStatic] static HashSet<string>? builtSet;
    static HashSet<string> builtNow => builtSet ??= [];

    /// <summary>What the shells' builds made in the command that just ran, kept from <see cref="Drive.After"/> for <see cref="Guard"/>.</summary>
    [ThreadStatic] static HashSet<string>? lastBuilt;

    /// <summary>
    /// Whether the shell's last build was made under the guard (decision 3841): every build from stage A on marks it
    /// (<c>built.guard</c>). An older project's shells are not guarded until they are built again, so they open as they were.
    /// </summary>
    public static bool Guarded(Entity? shell) => shell?.Attrs["built"] is JsonObject b && b["guard"] is JsonValue g && g.TryGetValue<bool>(out var on) && on;

    /// <summary>What a command aimed at an element the shell built is told (decision 3841).</summary>
    public static string Refused(string element, string shell) =>
        $"„{element}” is built by the shell „{shell}”: change it in the shell (double-click the house), or Explode its group to edit its elements as plain ones.";

    public static bool IsShellGroup(Entity e) => e.Class == Groups.Class && e.Str(Key) is { Length: > 0 };

    /// <summary>The shell's group, if it has one.</summary>
    public static Entity? GroupOf(IModelView m, string shellId) => Groups.All(m).FirstOrDefault(g => g.Str(Key) == shellId);

    /// <summary>The shell an element was built by (its <c>spaceLayout.layout</c> is <c>shell:&lt;id&gt;</c>), if any.</summary>
    public static string? ShellOf(Entity e) =>
        e.Attrs[LayoutBuild.Key] is JsonObject o && (string?)o["layout"] is { } layout && layout.StartsWith("shell:", StringComparison.Ordinal) ? layout[6..] : null;

    /// <summary>What the shell's group holds: what it built (its outdoor spaces' floors, railings and parapets too) that may be in a group.</summary>
    public static List<string> Members(IModelView m, string shellId)
    {
        var built = Shells.BuiltBy(m, shellId);
        var spaces = built.Where(e => e.Class == IfcClass.Space).Select(e => e.Id).ToHashSet();
        var parts = spaces.Count == 0 ? [] : m.Entities.Where(e => e.Str(OutdoorSpaces.OfKey) is { } s && spaces.Contains(s));
        return [.. built.Concat(parts).Where(e => Groups.Groupable(m, e)).Select(e => e.Id).Distinct()];
    }

    /// <summary>
    /// The shell's group made or kept, holding what it built now (taken out of any other group, which goes when emptied), named as
    /// the shell; none when it built nothing. Its id.
    /// </summary>
    public static string? Settle(ICommandContext ctx, Entity shell)
    {
        var m = ctx.Model;
        foreach (var e in Shells.BuiltBy(m, shell.Id)) builtNow.Add(e.Id);
        var members = Members(m, shell.Id);
        var group = GroupOf(m, shell.Id);
        if (members.Count == 0)
        {
            if (group != null) ctx.Remove(group.Id);
            return null;
        }
        if (group == null)
        {
            group = new Entity(ctx.NewId(), Groups.Class, shell.Name, new JsonObject { [Key] = shell.Id });
            ctx.Add(group);
        }
        else if (group.Name != shell.Name) ctx.Replace(group.With(name: shell.Name));
        var set = members.ToHashSet();
        foreach (var x in Groups.MembersOf(m, group.Id).Where(x => !set.Contains(x)).ToList()) ctx.Unrelate(Groups.Rel, x);
        var left = members.Select(x => Groups.Of(m, x)?.Id).OfType<string>().Where(g => g != group.Id).Distinct().ToList();
        ctx.RelateAll(Groups.Rel, group.Id, members);
        Groups.DropEmpty(ctx, left);
        return group.Id;
    }

    /// <summary>
    /// The shell's elements made plain (Explode): their references to it taken off, so no later build finds or replaces them, the
    /// group taken out, and the shell left unbuilt (building it again makes new elements, in a new group). Its members.
    /// </summary>
    public static List<string> Explode(ICommandContext ctx, string shellId)
    {
        var m = ctx.Model;
        var group = GroupOf(m, shellId);
        var members = group == null ? [] : Groups.MembersOf(m, group.Id).ToList();
        foreach (var e in Shells.BuiltBy(m, shellId)) Strip(ctx, e);
        if (group != null) ctx.Remove(group.Id);
        if (m.Get(shellId) is { } shell && shell.Attrs["built"] != null)
        {
            var attrs = shell.CloneAttrs();
            attrs.Remove("built");
            ctx.Replace(shell.With(attrs: attrs));
        }
        return members;
    }

    /// <summary>An element's references to the shell (and its layout) taken off.</summary>
    static void Strip(IEdit edit, Entity e)
    {
        if (!RefKeys.Any(k => e.Attrs.ContainsKey(k))) return;
        var attrs = e.CloneAttrs();
        foreach (var k in RefKeys) attrs.Remove(k);
        edit.Replace(e.With(attrs: attrs));
    }

    /// <summary>
    /// The shell's side of the generic commands (docs/overrides.md, Driven elements) and of the IFC export: Ungroup on its group
    /// explodes it; its elements stay out of other groups and components, and nothing else goes into its group; the group is not
    /// moved as one (the shell places it); a copy of a built element is a plain element; the export leaves the group and the
    /// references out.
    /// </summary>
    public sealed class Drive : IDrivenElements, IIfcExportFilter
    {
        public bool Drives(IModelView m, Entity e) => IsShellGroup(e) || ShellOf(e) != null;

        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome)
        {
            var m = ctx.Model;
            foreach (var id in edit.Ids)
            {
                if (m.Get(id) is not { } e) continue;
                if (IsShellGroup(e))
                {
                    var shellName = m.Get(e.Str(Key)!)?.Name ?? e.Name;
                    switch (edit.Command)
                    {
                        case "group.ungroup":
                            Explode(ctx, e.Str(Key)!);
                            outcome.Handled.Add(id);
                            break;
                        case "group.create" or "group.add" or "component.make":
                            throw new CommandException($"„{e.Name}” holds what the shell „{shellName}” builds: explode it (Ungroup) first to group its elements otherwise.");
                        case "element.transform" when !edit.Copy:
                            throw new CommandException($"„{e.Name}” stands where the shell „{shellName}” builds it: change the shell in its edit mode (double-click it), or explode its group to move its elements as plain ones.");
                    }
                    continue;
                }
                if (edit.Command is "group.create" or "group.add" or "group.remove" or "component.make" && ShellOf(e) is { } shellId)
                    throw new CommandException($"„{e.Name}” is built by the shell „{m.Get(shellId)?.Name ?? shellId}”: change it in the shell's edit mode, or explode the shell's group (Ungroup) to make its elements plain ones.");
            }
        }

        public void After(ICommandContext ctx, IEdit edit, string command)
        {
            // What the builds made in this command, for the guard that runs next with the command's arguments (Guard).
            lastBuilt = builtSet is { Count: > 0 } made ? [.. made] : null;
            var added = edit.EntityChanges.Where(c => c.Before == null && c.After != null).Select(c => c.After!).ToList();
            if (added.Count == 0) { builtSet?.Clear(); return; }
            // What a shell's build did not make in this command and yet carries a shell's key is a copy of a built element (a copy,
            // Copy to storeys, a storey duplicated): a plain element, so no later build finds it.
            foreach (var e in added)
                if (ShellOf(e) != null && !builtNow.Contains(e.Id) && edit.Model.Get(e.Id) is { } now) Strip(edit, now);
            builtNow.Clear();
            // An outdoor space's parts made again (its settings changed in Properties) go back into its shell's group.
            foreach (var p in added.Where(e => e.Str(OutdoorSpaces.OfKey) != null))
                if (edit.Model.Get(p.Id) is { } part && Groups.Of(edit.Model, part.Id) == null && edit.Model.Get(part.Str(OutdoorSpaces.OfKey)!) is { } space
                    && Groups.Of(edit.Model, space.Id) is { } g && IsShellGroup(g) && Groups.Groupable(edit.Model, part))
                    edit.Relate(Groups.Rel, g.Id, part.Id);
        }

        public bool SkipsGroup(IModelView model, Entity group) => IsShellGroup(group);

        public bool IsPrivate(Entity element, string key) => RefKeys.Contains(key) && ShellOf(element) != null;
    }

    /// <summary>
    /// A notebook run again (decision 3895): what a shell builds (its elements, their outdoor parts, its group) and a built shell itself
    /// are the shell's, never a cell's outputs to delete and make again. A re-run leaves them in place, the cell that gets the shell by
    /// name (<c>lapin.shell.get</c>, else <c>create</c>) finds it, and its build updates the house with the same GlobalIds. A shell not
    /// built yet is replaced as any cell's output.
    /// </summary>
    public sealed class Outputs : IScriptOutputOwner
    {
        public bool Owns(IModelView m, Entity e) =>
            ShellOf(e) != null || IsShellGroup(e) || (e.Class == ShellModel.Class && e.Attrs["built"] != null)
            || (e.Str(OutdoorSpaces.OfKey) is { } space && m.Get(space) is { } s && ShellOf(s) != null)
            // An opening comes with its host and its door or window: one of the house's is the shell's too (deleted, it would take them).
            || (e.Class == IfcClass.OpeningElement && m.RelationsOf(e.Id).Any(r => r.Related.Prepend(r.Relating).Any(x => x != e.Id && m.Get(x) is { } o && ShellOf(o) != null)));
    }

    /// <summary>
    /// The built house is the shell's (docs/plan-shell-simple.md §2.2, decision 3841): after every command, in its undo step, a
    /// change or a delete of an element a guarded shell built is refused when the command was aimed at it (its id is among the
    /// command's arguments) and the shell's own build did not make it. What follows from another edit (a neighbour's join, a room
    /// recomputed, an axis moved) is not aimed at it and goes through: the shell's next build makes it again. A copy is added, not
    /// changed, and stays plain (<see cref="Drive.After"/>); Explode takes the shell's key off and is not a change of the shell's.
    /// </summary>
    public sealed class Guard : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var made = lastBuilt;
            lastBuilt = null;
            HashSet<string>? named = null;
            foreach (var c in edit.EntityChanges)
            {
                if (c.Before is not { } before || ShellOf(before) is not { } shellId) continue;
                if (c.After != null && (ShellOf(c.After) == null || ScriptOutputs.Hash(before) == ScriptOutputs.Hash(c.After))) continue;
                if (made?.Contains(c.Id) == true) continue;
                var shell = edit.Model.Get(shellId) ?? (ctx.Model.Get(shellId));
                if (!Guarded(shell)) continue;
                named ??= Named(args);
                if (!named.Contains(c.Id)) continue;
                throw new CommandException(Refused(before.Name, shell!.Name));
            }
            return result;
        }

        /// <summary>Every string the arguments hold (ids among them), however deep.</summary>
        static HashSet<string> Named(JsonNode? n)
        {
            var set = new HashSet<string>(StringComparer.Ordinal);
            void Walk(JsonNode? x)
            {
                switch (x)
                {
                    case JsonObject o: foreach (var (_, v) in o) Walk(v); break;
                    case JsonArray a: foreach (var v in a) Walk(v); break;
                    case JsonValue v when v.TryGetValue<string>(out var str): set.Add(str); break;
                }
            }
            Walk(n);
            return set;
        }
    }

    /// <summary>
    /// A project whose shells were built before their elements were grouped (decision 3811): each built shell's elements that are in
    /// no group made its group as it opens. One in another group joins the shell's at its next build.
    /// </summary>
    public sealed class GroupUpgrade : IProjectUpgrade
    {
        public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
        {
            var shells = entities.Where(e => e.Class == ShellModel.Class).ToList();
            if (shells.Count == 0) return (entities, relations);
            var grouped = entities.Where(IsShellGroup).Select(g => g.Str(Key)!).ToHashSet();
            var pending = shells.Where(s => !grouped.Contains(s.Id)).Select(s => s.Id).ToHashSet();
            if (pending.Count == 0) return (entities, relations);
            var inGroup = relations.Where(r => r.Class == Groups.Rel).SelectMany(r => r.Related).ToHashSet();
            var byShell = new Dictionary<string, List<string>>();
            var spaceShell = new Dictionary<string, string>();
            foreach (var e in entities)
                if (ShellOf(e) is { } sid && pending.Contains(sid))
                {
                    if (e.Class == IfcClass.Space) spaceShell[e.Id] = sid;
                    if (e.Class is IfcClass.OpeningElement || inGroup.Contains(e.Id)) continue;
                    (byShell.TryGetValue(sid, out var l) ? l : byShell[sid] = []).Add(e.Id);
                }
            if (spaceShell.Count > 0)
                foreach (var e in entities)
                    if (e.Str(OutdoorSpaces.OfKey) is { } s && spaceShell.TryGetValue(s, out var sid) && !inGroup.Contains(e.Id) && e.Class != IfcClass.OpeningElement)
                        (byShell.TryGetValue(sid, out var l) ? l : byShell[sid] = []).Add(e.Id);
            if (byShell.Count == 0) return (entities, relations);
            var es = entities.ToList();
            var rs = relations.ToList();
            foreach (var shell in shells)
                if (byShell.TryGetValue(shell.Id, out var members) && members.Count > 0)
                {
                    // Ids derived from the shell's, so every load of the same file makes the same group (audit 24.12.2026, E4).
                    var group = new Entity(GlobalId.Derive(shell.Id, "shellGroup"), Groups.Class, shell.Name, new JsonObject { [Key] = shell.Id });
                    es.Add(group);
                    rs.Add(new Relation(GlobalId.Derive(shell.Id, "shellGroup/members"), Groups.Rel, group.Id, [.. members.Distinct()]));
                }
            return (es, rs);
        }
    }
}
