using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Clash;

/// <summary>
/// A clash group a test keeps (GitHub issue #15, decision 1452; after BimGo's ClashGroup, MIT-0): a name, a status of its
/// own (new, active, reviewed, approved, resolved), who has it and notes, its member clashes by number, and the remark
/// (BCF topic) made of it. A group is kept from run to run, as its clashes are; a clash is in one kept group at most.
/// </summary>
public sealed record KeptGroup(string Id, string Name, string Status, IReadOnlyList<int> Members, string Created,
    string? Updated = null, string? AssignedTo = null, string? Notes = null, string? Remark = null)
{
    public JsonObject ToJson()
    {
        var o = new JsonObject
        {
            ["id"] = Id, ["name"] = Name, ["status"] = Status,
            ["members"] = new JsonArray(Members.Select(n => (JsonNode)n).ToArray()), ["created"] = Created,
        };
        if (Updated != null) o["updated"] = Updated;
        if (AssignedTo != null) o["assignedTo"] = AssignedTo;
        if (Notes != null) o["notes"] = Notes;
        if (Remark != null) o["remark"] = Remark;
        return o;
    }

    public static KeptGroup? From(JsonNode? n)
    {
        if (n is not JsonObject o || (string?)o["id"] is not { Length: > 0 } id) return null;
        var members = (o["members"] as JsonArray ?? []).Select(x => (int)(Json.Number(x) ?? 0)).Where(x => x > 0).Distinct().ToList();
        var status = (string?)o["status"] is { } s && ClashTests.Statuses.Contains(s) ? s : ClashTests.New;
        return new(id, (string?)o["name"] ?? "Group", status, members, (string?)o["created"] ?? "", (string?)o["updated"],
            (string?)o["assignedTo"], (string?)o["notes"], (string?)o["remark"]);
    }
}

/// <summary>
/// The kept groups of a test and what changes them (decision 1452). Every change keeps one group per clash: a clash
/// joining a group leaves the one it was in, and a group left with no member is removed. Its status is its own: making
/// a group takes the least advanced of its members' (new before active, before reviewed, approved, resolved), setting it
/// sets every member's, and a run resolves a group whose members are all resolved, turns a new one active and opens again
/// (active) a resolved group one of whose members is found again; otherwise a member's status changed alone leaves the group's (it reads
/// mixed).
/// </summary>
public static class KeptGroups
{
    /// <summary>The grouping by kept groups (clash.results' groupBy), and the name the clashes in none come under.</summary>
    public const string Mode = "kept";
    public const string Ungrouped = "Ungrouped clashes";

    public static List<KeptGroup> Read(Entity test) => (test.Attrs["groups"] as JsonArray ?? []).Select(KeptGroup.From).OfType<KeptGroup>().ToList();

    public static JsonArray ToJson(IEnumerable<KeptGroup> groups) => new(groups.Select(g => (JsonNode)g.ToJson()).ToArray());

    /// <summary>How far on a status is: new 0 … resolved 4.</summary>
    public static int Rank(string status) => Math.Max(0, Array.IndexOf(ClashTests.Statuses, status));

    /// <summary>The least advanced status of some clashes (new when there are none).</summary>
    public static string Least(IEnumerable<ClashRecord> clashes) =>
        clashes.Select(c => c.Status).DefaultIfEmpty(ClashTests.New).MinBy(Rank)!;

    /// <summary>A name not yet taken among the groups: "Wall" again becomes "Wall (2)".</summary>
    public static string Unique(IReadOnlyList<KeptGroup> groups, string name)
    {
        var taken = groups.Select(g => g.Name).ToHashSet(StringComparer.CurrentCultureIgnoreCase);
        if (!taken.Contains(name)) return name;
        for (var k = 2; ; k++) if (!taken.Contains($"{name} ({k})")) return $"{name} ({k})";
    }

    /// <summary>"Group N", the next number free among the groups.</summary>
    public static string NextName(IReadOnlyList<KeptGroup> groups)
    {
        var next = 1;
        foreach (var g in groups)
            if (g.Name.StartsWith("Group ", StringComparison.Ordinal) && int.TryParse(g.Name.AsSpan(6), out var n)) next = Math.Max(next, n + 1);
        return $"Group {next}";
    }

    /// <summary>The groups with these clashes taken out of them, those left with no member removed.</summary>
    public static List<KeptGroup> Without(IEnumerable<KeptGroup> groups, IReadOnlySet<int> numbers) =>
        groups.Select(g => g.Members.Any(numbers.Contains) ? g with { Members = g.Members.Where(n => !numbers.Contains(n)).ToList() } : g)
            .Where(g => g.Members.Count > 0).ToList();

    /// <summary>
    /// A group made of some of the test's clashes (those not in the test left out), each leaving the group it was in; its
    /// status the least advanced of theirs, its assignee theirs when they all share one. Null when no clash is given.
    /// </summary>
    public static (List<KeptGroup> Groups, KeptGroup? Made) Make(IReadOnlyList<KeptGroup> groups, IReadOnlyList<ClashRecord> clashes, IEnumerable<int> numbers, string? name, string id, string now)
    {
        var want = numbers.ToHashSet();
        var members = clashes.Where(c => want.Contains(c.Number)).OrderBy(c => c.Number).ToList();
        if (members.Count == 0) return (groups.ToList(), null);
        var rest = Without(groups, members.Select(c => c.Number).ToHashSet());
        var assignees = members.Select(c => c.AssignedTo).Distinct().ToList();
        var made = new KeptGroup(id, Unique(rest, name is { Length: > 0 } ? name : NextName(rest)), Least(members), members.Select(c => c.Number).ToList(), now,
            AssignedTo: assignees.Count == 1 ? assignees[0] : null);
        rest.Add(made);
        return (rest, made);
    }

    /// <summary>
    /// The groups after a run merged the test's clashes: members the test no longer has dropped (and a group left empty);
    /// all members resolved resolves the group, a member open again (found again) opens a resolved group (active).
    /// </summary>
    public static List<KeptGroup> AfterRun(IEnumerable<KeptGroup> groups, IReadOnlyList<ClashRecord> clashes, string now)
    {
        var byNumber = clashes.ToDictionary(c => c.Number);
        var o = new List<KeptGroup>();
        foreach (var g in groups)
        {
            var members = g.Members.Where(byNumber.ContainsKey).ToList();
            if (members.Count == 0) continue;
            var allResolved = members.All(n => byNumber[n].Status == ClashTests.Resolved);
            // As a clash's: a new group found again turns active, a resolved one with a member found again opens again.
            var status = allResolved ? ClashTests.Resolved : g.Status is ClashTests.Resolved or ClashTests.New ? ClashTests.Active : g.Status;
            o.Add(g with { Members = members, Status = status, Updated = status != g.Status ? now : g.Updated });
        }
        return o;
    }

    /// <summary>A group as clash.results gives it: what it keeps, its members' counts by status and whether any differs from its own.</summary>
    public static JsonObject Summary(KeptGroup g, IReadOnlyDictionary<int, ClashRecord> byNumber)
    {
        var o = g.ToJson();
        var members = g.Members.Where(byNumber.ContainsKey).Select(n => byNumber[n]).ToList();
        o["counts"] = ClashTests.Counts(members);
        o["mixed"] = members.Any(c => c.Status != g.Status);
        return o;
    }

    /// <summary>Each clash's kept group's name (its number → the name), for grouping the list and the reports by them.</summary>
    public static Dictionary<int, string> Names(IReadOnlyList<KeptGroup> groups, IReadOnlyList<ClashRecord> clashes)
    {
        var o = new Dictionary<int, string>();
        foreach (var g in groups) foreach (var n in g.Members) o.TryAdd(n, g.Name);
        foreach (var c in clashes) o.TryAdd(c.Number, Ungrouped);
        return o;
    }

    /// <summary>The remark's status for a group's (BCF's usual topic statuses, Manage → Remarks): open until reviewed, closed once approved.</summary>
    public static string TopicStatus(string status) => status switch
    {
        ClashTests.Reviewed => "In progress",
        ClashTests.Approved => "Closed",
        ClashTests.Resolved => "Resolved",
        _ => "Open",
    };
}
