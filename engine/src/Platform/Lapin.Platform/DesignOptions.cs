using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Whether two elements may affect each other (join, bound, cut, clash): true unless a module says no
/// (docs/plan-design-options.md, Keeping options apart). The platform's own places that pair elements read
/// <see cref="DesignOptions.Coexist(IModelView, Entity, Entity)"/>, whose rule lives in the elements' data alone.
/// </summary>
public interface IElementCoexistence
{
    bool Coexist(IModelView m, Entity a, Entity b);
}

/// <summary>
/// What an estimate of some of the model's elements comes to (docs/plan-design-options.md, Compare options): the cost module's,
/// when the product has it. Null: no estimate to work from (the project has none).
/// </summary>
public interface IElementsEstimate
{
    /// <summary>The derived lines' totals for the elements <paramref name="takes"/> takes (the user's own lines left out).</summary>
    JsonObject? Estimate(IQueryContext q, Func<Entity, bool> takes);
}

/// <summary>One option of a set: its id (unique in the project) and its name.</summary>
public sealed record DesignOption(string Id, string Name);

/// <summary>
/// A set of design options (<see cref="DesignOptions.SetClass"/>): its name, its options in order, and its primary option
/// (the first when the one stored is gone).
/// </summary>
public sealed record DesignOptionSet(string Id, string Name, IReadOnlyList<DesignOption> Options, string? StoredPrimary)
{
    public string? Primary => Options.Any(o => o.Id == StoredPrimary) ? StoredPrimary : Options.FirstOrDefault()?.Id;
    public bool Has(string? optionId) => optionId != null && Options.Any(o => o.Id == optionId);
    public DesignOption? Option(string? id) => Options.FirstOrDefault(o => o.Id == id);
}

/// <summary>
/// Design options (docs/plan-design-options.md, decision 1800; built by the open module <c>options</c>): mutually exclusive
/// alternatives of a part of the design. An element on a storey is in one option at most (its <see cref="Key"/>; none: the
/// main model, shared by every option); a door, a window or an opening without one of its own is in its host's. Two elements
/// coexist when either is in the main model, both in the same option, or in options of different sets; elements of two
/// options of one set never meet: they do not join, bound each other's rooms or clash. The rule reads the model alone, so
/// the platform's joins, rooms and exports keep options apart in any product (a product without the module only never makes
/// them). Everything here is derived on every ask; only the sets, the elements' options, the views' choices and the active
/// option are stored.
/// </summary>
public static class DesignOptions
{
    /// <summary>An option set's entity class (a resource of the project: not on a storey, not in a template).</summary>
    public const string SetClass = "LapinOptionSet";
    /// <summary>On an element: the option it is in.</summary>
    public const string Key = "optionId";
    /// <summary>On the project: the option being edited (new elements go into it), absent for the main model.</summary>
    public const string ActiveKey = "activeOptionId";
    /// <summary>On a view: what it shows of each set, <c>{setId: optionId}</c>; a set not named shows Automatic (the primary).</summary>
    public const string ViewKey = "designOptions";
    /// <summary>A schedule's choice for a set that lists every option of it (one schedule grouped by <c>option</c>).</summary>
    public const string AllOptions = "all";

    public static DesignOptionSet Read(Entity set)
    {
        var options = (set.Attrs["options"] as JsonArray ?? []).OfType<JsonObject>()
            .Where(o => (string?)o["id"] is { Length: > 0 })
            .Select(o => new DesignOption((string)o["id"]!, (string?)o["name"] ?? "")).ToList();
        return new DesignOptionSet(set.Id, set.Name, options, set.Str("primary"));
    }

    /// <summary>The project's option sets, in the order they were made.</summary>
    public static IReadOnlyList<DesignOptionSet> Sets(IModelView m) => [.. m.OfClass(SetClass).Select(Read)];

    /// <summary>Whether the project has any option set (the cheap test before any other).</summary>
    public static bool Any(IModelView m) => m.OfClass(SetClass).Any();

    /// <summary>The set an option belongs to; null when no set has it (a set deleted: its elements count as the main model's).</summary>
    public static DesignOptionSet? SetOf(IModelView m, string? optionId)
    {
        if (optionId == null) return null;
        foreach (var s in m.OfClass(SetClass))
            if (s.Attrs["options"] is JsonArray a && a.OfType<JsonObject>().Any(o => (string?)o["id"] == optionId)) return Read(s);
        return null;
    }

    /// <summary>The option an element names itself (none for the main model's).</summary>
    public static string? Own(Entity e) => e.Str(Key);

    /// <summary>
    /// The option an element is in: its own, else, for a door, a window or an opening, its host's (derived: a door follows its
    /// wall). Null: the main model.
    /// </summary>
    public static string? OptionOf(IModelView m, Entity e)
    {
        if (Own(e) is { } own) return own;
        if (e.Class == IfcClass.OpeningElement || m.RelatingOf(e.Id, IfcClass.RelFillsElement) != null)
            return Spatial.HostOf(m, e) is { } host && host.Id != e.Id ? Own(host) : null;
        return null;
    }

    /// <summary>
    /// The option an element is in within a command: as <see cref="OptionOf(IModelView, Entity)"/>, and an element made by the
    /// command, with none of its own yet, in the active option (the module writes it there after the command; until then the
    /// joins and rooms the command works out already see it there).
    /// </summary>
    public static string? OptionOf(IEdit edit, Entity e)
    {
        if (OptionOf(edit.Model, e) is { } o) return o;
        if (Active(edit.Model) is not { } active || !May(edit.Model, e)) return null;
        foreach (var c in edit is ICommandContext ctx ? ctx.CommandChanges : edit.EntityChanges)
            if (c.Id == e.Id) return c.Before == null ? active : null;
        return null;
    }

    /// <summary>The option being edited (new elements go into it); null for the main model or when its set is gone.</summary>
    public static string? Active(IModelView m) =>
        Spatial.Project(m)?.Str(ActiveKey) is { } a && SetOf(m, a) != null ? a : null;

    /// <summary>Whether an element may be in an option: what stands on a storey (a wall, a door, a room, furniture, a solid), not the spatial structure, a type, a view or a link's.</summary>
    public static bool May(IModelView m, Entity e) =>
        e.Class is not (IfcClass.Project or IfcClass.Site or IfcClass.Building or IfcClass.BuildingStorey or Groups.Class or SetClass or Views.Class)
        && Spatial.StoreyOf(m, e, followHost: true) != null && e.Str(Links.Key) == null;

    /// <summary>Whether elements in these options may meet: either the main model's, the same option, or options of different sets.</summary>
    public static bool Coexist(IModelView m, string? a, string? b)
    {
        if (a == null || b == null || a == b) return true;
        var sa = SetOf(m, a);
        return sa == null || !sa.Has(b);
    }

    /// <summary>Whether two elements may affect each other (<see cref="Coexist(IModelView, string?, string?)"/>).</summary>
    public static bool Coexist(IModelView m, Entity a, Entity b) =>
        (Own(a) == null && Own(b) == null && !Hosted(m, a) && !Hosted(m, b)) || Coexist(m, OptionOf(m, a), OptionOf(m, b));

    static bool Hosted(IModelView m, Entity e) => e.Class == IfcClass.OpeningElement || m.RelatingOf(e.Id, IfcClass.RelFillsElement) != null;

    /// <summary>
    /// Whether an element in <paramref name="option"/> is there seen from <paramref name="from"/> (an option, or null: the main
    /// model with every set's primary): the main model's always; an option's own; another option of the same set never; an
    /// option of another set when it is that set's primary. What a room bounds itself by (docs/plan-design-options.md: a room
    /// in option A by the main model and A; a main-model room by the main model and the primary options).
    /// </summary>
    public static bool Seen(IModelView m, string? option, string? from)
    {
        if (option == null || option == from) return true;
        if (SetOf(m, option) is not { } set) return true;
        if (from != null && set.Has(from)) return false;
        return set.Primary == option;
    }

    /// <summary>A view's own choices, <c>setId → optionId</c> (only the sets and options that still are).</summary>
    public static Dictionary<string, string> ViewChoices(IModelView m, Entity view)
    {
        var o = new Dictionary<string, string>();
        if (view.Attrs[ViewKey] is not JsonObject chosen) return o;
        foreach (var (setId, v) in chosen)
            if (v is JsonValue j && j.TryGetValue<string>(out var opt) && m.Get(setId) is { Class: SetClass } s && Read(s).Has(opt)) o[setId] = opt;
        return o;
    }

    /// <summary>
    /// The option a view shows of a set: its own choice; else, on Automatic, the active option when it is this set's (the view
    /// follows the option being edited), else the set's primary. A null view is the whole model: the primary.
    /// </summary>
    public static string? Shown(IModelView m, Entity? view, DesignOptionSet set)
    {
        if (view?.Attrs[ViewKey] is JsonObject chosen && (string?)chosen[set.Id] is { } own && set.Has(own)) return own;
        if (view != null && Active(m) is { } active && set.Has(active)) return active;
        return set.Primary;
    }

    /// <summary>Whether a view leaves the element out: it is in an option the view does not show (a null view: the whole model, primaries only).</summary>
    public static bool HiddenIn(IModelView m, Entity? view, Entity e)
    {
        if (OptionOf(m, e) is not { } option || SetOf(m, option) is not { } set) return false;
        return Shown(m, view, set) != option;
    }

    /// <summary>
    /// Whether a schedule lists the element (docs/plan-design-options.md, Schedules): an element of an option by the schedule's choice
    /// for its set (<see cref="ViewKey"/>: an option, or <see cref="AllOptions"/>), else on Automatic the set's primary. Schedules do
    /// not follow the option being edited: they count the design as it stands. A null schedule: the primary options.
    /// </summary>
    public static bool ListedIn(IModelView m, Entity? schedule, Entity e)
    {
        if (OptionOf(m, e) is not { } option || SetOf(m, option) is not { } set) return true;
        if (schedule?.Attrs[ViewKey] is JsonObject chosen && (string?)chosen[set.Id] is { } c)
        {
            if (c == AllOptions) return true;
            if (set.Has(c)) return c == option;
        }
        return set.Primary == option;
    }

    /// <summary>An element's option and set by name, as a field reads them (<c>option</c>, <c>optionSet</c>); empty for the main model.</summary>
    public static (string Option, string Set) Names(IModelView m, Entity e) =>
        OptionOf(m, e) is { } option && SetOf(m, option) is { } set ? (set.Option(option)?.Name ?? option, set.Name) : ("", "");

    /// <summary>Whether the element is the design as it stands (the main model, or a primary option): what an export of the whole model writes.</summary>
    public static bool InPrimary(IModelView m, Entity e) =>
        OptionOf(m, e) is not { } option || SetOf(m, option) is not { } set || set.Primary == option;
}
