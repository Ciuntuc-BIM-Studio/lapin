using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The engine's error contract (audit 24.12.2026, P16b): the codes a refusal carries, the user messages it says them with, and
/// the refusals the helpers throw (an id not in the model, of another class, a pinned element, a reference from a file). A user
/// message names no id and no IFC class: those travel as data (<see cref="CommandException.FocusIds"/>,
/// <see cref="CommandException.Class"/>), and the window fills <c>{name}</c> and <c>{class}</c> after translating the phrase, so
/// every phrase here is one the interface's languages translate (ui/src/i18n). The engine's own text stays the technical detail.
/// </summary>
public static partial class Refusal
{
    /// <summary>What the command names is not in the model (an element, a view, a type, a sheet).</summary>
    public const string NotFound = "not-found";
    /// <summary>It is, but of another kind than the command works on.</summary>
    public const string WrongKind = "wrong-kind";
    /// <summary>The command needs a selection or a pick it was not given.</summary>
    public const string NothingSelected = "nothing-selected";
    /// <summary>A value the command needs is missing or not one it takes.</summary>
    public const string InvalidArgument = "invalid-argument";
    /// <summary>The model has no project, or no storey, yet.</summary>
    public const string NoProject = "no-project";
    /// <summary>A guest of a shared session asked what only the host does.</summary>
    public const string HostOnly = "host-only";
    /// <summary>The element is pinned (decision 449), or a view pinned to its sheet.</summary>
    public const string Pinned = "refused-pinned";
    /// <summary>The element is a reference from a file, never edited until converted.</summary>
    public const string Reference = "refused-reference";
    /// <summary>A lock holds it: a locked layer, angle or alignment.</summary>
    public const string Locked = "refused-locked";
    /// <summary>The element goes with its host (a door with its wall): the host is what to select.</summary>
    public const string Hosted = "refused-hosted";
    /// <summary>The change would make a body cross or fold over itself.</summary>
    public const string SelfIntersect = "would-self-intersect";
    /// <summary>The change would leave a body that cannot be built (a face closed up, a solid left open).</summary>
    public const string Geometry = "refused-geometry";
    /// <summary>A paste with nothing to paste.</summary>
    public const string NothingToPaste = "nothing-to-paste";

    /// <summary>Every code, for the tests and the catalogue's readers.</summary>
    public static readonly IReadOnlyList<string> Codes =
        [NotFound, WrongKind, NothingSelected, InvalidArgument, NoProject, HostOnly, Pinned, Reference, Locked, Hosted, SelfIntersect, Geometry, NothingToPaste];

    // ─── The user messages (each one phrase of ui/src/i18n, in every language) ───────────────────────────────────────────────
    public const string GoneMessage = "That element is not in the model any more.";
    public const string GoneOfClassMessage = "There is no such {class} in the model.";
    public const string WrongKindMessage = "“{name}” is no {class}.";
    public const string PinnedMessage = "“{name}” is pinned: unpin it first (Modify → Unpin, or untick Pinned in its properties).";
    public const string ReferenceMessage = "“{name}” is a reference from a file: convert it to native first.";
    public const string InvalidMessage = "A value the command needs is missing or not one it takes.";
    public const string HostedMessage = "This is copied with “{name}”, which hosts it: select that.";
    public const string MoveRefusedMessage = "The move could not be made: move it less, or elsewhere.";
    public const string NotMovedHereMessage = "“{name}” is not a solid whose corners and edges are moved here: change it with its grips, its profile or its properties, or Make a Studio solid of it.";

    /// <summary>
    /// An element the command names that the model does not hold (<paramref name="ifcClass"/>: what it should have been).
    /// <paramref name="detail"/>: the engine's text, by default the one the command said before (<c>There is no {class} {id}.</c>).
    /// </summary>
    public static CommandException Gone(string? id, string? ifcClass = null, string? detail = null) =>
        new(NotFound, ifcClass != null ? GoneOfClassMessage : GoneMessage,
            detail ?? (ifcClass != null ? $"There is no {ifcClass} {id}." : $"There is no {id}."), id == null ? null : [id], ifcClass);

    /// <summary>An element that is not of the class the command works on.</summary>
    public static CommandException NotOfKind(Entity e, string ifcClass, string? detail = null) =>
        new(WrongKind, WrongKindMessage, detail ?? $"There is no {ifcClass} {e.Id}: it is {e.Class}.", [e.Id], ifcClass);

    /// <summary>An element pinned where it is (<see cref="Pins"/>).</summary>
    public static CommandException PinnedElement(Entity e) => new(Pinned, PinnedMessage, Pins.Message(e), [e.Id]);

    /// <summary>A reference from a file, edited only once converted to native.</summary>
    public static CommandException ReferenceElement(Entity e, string? detail = null) =>
        new(Reference, ReferenceMessage, detail ?? $"„{e.Name}” is a reference from a file: convert it to native first.", [e.Id]);

    /// <summary>A command argument missing or malformed (<see cref="Args"/>): the detail names the argument.</summary>
    public static CommandException Invalid(string detail) => new(InvalidArgument, InvalidMessage, detail);

    /// <summary>An element copied only with its host (a door with its wall).</summary>
    public static CommandException HostedBy(Entity e, Entity host) =>
        new(Hosted, HostedMessage, $"„{e.Name}” is copied with „{host.Name}”: select that.", [host.Id, e.Id]);

    // ─── The common texts, given their code where they are thrown as text ──────────────────────────────────────────────────

    static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal)
    {
        ["The model has no project."] = NoProject,
        ["The project has no storey."] = NoProject,
        ["The project has no storey to paste onto."] = NoProject,
        ["Only the host can do that."] = HostOnly,
        ["The clip holds nothing to paste."] = NothingToPaste,
        ["Nothing to paste: copy elements first."] = NothingToPaste,
        ["Something chosen is gone."] = NotFound,
        ["The element is not in the project."] = NotFound,
        ["Its part is gone."] = NotFound,
        ["no id"] = NothingSelected,
        ["Not a view."] = WrongKind,
        ["Not a 3D view."] = WrongKind,
        ["Not a run."] = WrongKind,
        ["A colour is #rrggbb."] = InvalidArgument,
    };

    [GeneratedRegex(@"^There is no such [^.:]+(\.| to )")]
    private static partial Regex NoSuch();
    [GeneratedRegex(@"^(Select |Which |Pick |Choose )")]
    private static partial Regex Asks();
    [GeneratedRegex(@"^(Missing \S+\.|\S+ (is a number|is a text|is true or false|is on or off|must be a number|is between .+ and .+|is one of .+)\.)$")]
    private static partial Regex BadValue();
    [GeneratedRegex(@"^(Unknown command|Unknown method) ")]
    private static partial Regex Unknown();
    [GeneratedRegex(@" is pinned( to the sheet)?[:.]")]
    private static partial Regex IsPinned();
    [GeneratedRegex(@" is a reference from (a|an IFC) file")]
    private static partial Regex IsReference();
    [GeneratedRegex(@"(^The layer „[^”]*” is locked\.$| is locked at |^The locked angles cannot)")]
    private static partial Regex IsLocked();

    /// <summary>
    /// The code of a refusal thrown as text, when it is one of the common ones (no project yet, a selection asked for, a value
    /// malformed, a pinned element): its user message is the text itself, which names no id. Null for any other text.
    /// </summary>
    public static (string? Code, string? UserMessage) Classify(string message)
    {
        if (string.IsNullOrEmpty(message)) return (null, null);
        var code = Exact.GetValueOrDefault(message)
            ?? (NoSuch().IsMatch(message) ? NotFound
            : Asks().IsMatch(message) ? NothingSelected
            : BadValue().IsMatch(message) || Unknown().IsMatch(message) ? InvalidArgument
            : IsPinned().IsMatch(message) ? Pinned
            : IsReference().IsMatch(message) ? Reference
            : IsLocked().IsMatch(message) ? Locked
            : null);
        return (code, null);
    }
}
