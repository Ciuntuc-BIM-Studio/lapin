using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform.ProfileLibraries;

/// <summary>
/// What a profile is for (docs/plan-profile-manager.md, P1): its usage flags, any number of them. They are a filter, not a rule
/// (the plan's answer 2): a picker for a use lists the profiles flagged for it first, then those without flags whose kind fits,
/// and "Show all" the rest. A profile keeps its flags in <c>uses</c> (a library's profile, a project's copy) or, a project's 2D
/// profile (<see cref="Profiles"/>, decision 297), in its <c>uses</c> attribute beside its one <c>use</c>.
/// </summary>
public static class ProfileUses
{
    public static readonly string[] All =
    [
        "beam", "column", "member", "mullion", "transom", "frame", "sash", "leaf", "bead", "threshold", "sill",
        "handrail", "rail", "post", "baluster", "baseShoe", "cap", "skirting", "cornice", "sweep", "reveal", "channel", "kerb",
        "footing", "wallEnd", "drawerRunner", "handleRail", "gutter", "fascia", "nosing", "stud",
    ];

    /// <summary>The known flags of a JSON list, each once, in the vocabulary's order; unknown ones are left out.</summary>
    public static List<string> From(JsonNode? n) =>
        n is JsonArray a ? All.Where(u => a.Any(x => x is JsonValue v && v.TryGetValue<string>(out var s) && s == u)).ToList() : [];

    public static JsonArray Json(IEnumerable<string> uses) => new(uses.Select(u => (JsonNode)u).ToArray());

    /// <summary>
    /// Whether a profile of <paramref name="kind"/> without flags is offered for <paramref name="use"/>: any closed section goes
    /// anywhere a closed outline is swept or extruded, the open thin-walled steel sections only where bars go.
    /// </summary>
    public static bool KindFits(string kind, string use) => use switch
    {
        "beam" or "column" or "member" or "stud" or "post" => true,
        _ => kind is "rectangle" or "circle" or "ellipse" or "outline" or "RHS" or "CHS" or "U" or "C" or "L" or "T",
    };

    /// <summary>
    /// <c>profiles.setUses {id, uses}</c>: a project's copy of a library profile (<c>LapinSectionProfile</c>) or a project's 2D profile
    /// (<c>LapinProfile</c>) flagged for its uses, one undo step. The flags change no geometry and no type that uses it.
    /// </summary>
    public static void Set(ICommandContext ctx, string? id, JsonNode? uses)
    {
        var e = ctx.Model.Get(id ?? "") ?? throw new CommandException("No such profile.");
        var flags = From(uses);
        var attrs = e.CloneAttrs();
        switch (e.Class)
        {
            case ProjectProfiles.Class:
                if (attrs["profile"] is not JsonObject p) throw new CommandException($"„{e.Name}” has no profile.");
                if (flags.Count > 0) p["uses"] = Json(flags); else p.Remove("uses");
                break;
            case Profiles.Class:
                if (flags.Count > 0) attrs["uses"] = Json(flags); else attrs.Remove("uses");
                break;
            default:
                throw new CommandException($"„{e.Name}” is not a profile.");
        }
        ctx.Replace(e.With(attrs: attrs));
    }
}
