using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Adjust last operation (docs/plan-adjust-last.md, decision 4801): the last step, when an adjustable command made it
/// (<see cref="AdjustLast.Commands"/>), done again with other values from the state before it, in its place: still one undo step,
/// and what it made keeps its ids (<see cref="IdReuse.Of"/>). Only the step's author adjusts it, and only while it is the last
/// step of the history: anyone's edit after it (a guest's, a delivery, a script's), an undo or a redo, a new or opened project end
/// the offer.
/// </summary>
public sealed partial class Session
{
    /// <summary>What adjusting is told when the last step cannot be adjusted.</summary>
    public const string NothingToAdjust = "The last step cannot be adjusted: only the last command's own values are, while nothing else has changed since.";

    /// <summary>The most ids <see cref="AdjustState.Ids"/> sends; past it none (the interface then does not tie the panel to the selection).</summary>
    public const int MaxAdjustIds = 5000;

    sealed record Adjustable(Transaction Step, string Command, JsonObject Args, string Author);

    Adjustable? _adjustable;

    /// <summary>The step a command just made noted as adjustable when its command is, else the offer dropped.</summary>
    void NoteAdjustable(Transaction t, string command, JsonObject args, string author) =>
        _adjustable = AdjustLast.Offered(command, args).Count > 0 ? new(t, command, (JsonObject)args.DeepClone(), author) : null;

    /// <summary>The offer, when <paramref name="author"/> made it and it is still the history's last step.</summary>
    Adjustable? LiveAdjustable(string author) =>
        _adjustable is { } a && a.Author == author && !_history.StepOpen && _history.Done is { Count: > 0 } done && ReferenceEquals(done[^1], a.Step) ? a : null;

    /// <summary>What Adjust last operation offers <paramref name="author"/> now (the state's <see cref="DocState.Adjust"/>); null when nothing.</summary>
    public AdjustState? AdjustFor(string author)
    {
        if (LiveAdjustable(author) is not { } a) return null;
        var values = AdjustLast.Offered(a.Command, a.Args).Select(x => new AdjustValue(x.Param.Name, x.Param.Kind, x.Value, x.Param.Min, x.Param.Max, x.Param.Options)).ToList();
        return new AdjustState(a.Command, a.Step.Label, a.Step.Seq, values, IdsOf(a));
    }

    /// <summary>The ids the step touched and the ids its arguments name (a copy's originals): what a selection may hold and the panel stay.</summary>
    static IReadOnlyList<string> IdsOf(Adjustable a)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var c in a.Step.Entities) ids.Add(c.Id);
        foreach (var key in new[] { "id", "ids", "a", "b" })
            switch (a.Args[key])
            {
                case JsonValue v when v.TryGetValue<string>(out var s): ids.Add(s); break;
                case JsonArray arr: foreach (var x in arr) if (x is JsonValue xv && xv.TryGetValue<string>(out var xs)) ids.Add(xs); break;
            }
        return ids.Count > MaxAdjustIds ? [] : [.. ids.Order(StringComparer.Ordinal)];
    }

    /// <summary>
    /// The builds of what <paramref name="t"/> touched and of what read it forgotten: the command run again reads the model's geometry
    /// (a push/pull picks a face of the element as the step found it), which the session's cache still holds as the step left it.
    /// Returned, by element: what the window still draws, and what a refused adjustment puts back.
    /// </summary>
    Dictionary<string, Built> ForgetBuilt(Transaction t)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var key in TouchedKeys(t.Entities, t.Relations))
        {
            ids.Add(key);
            ids.UnionWith(ReadersOf(key));
        }
        var forgotten = new Dictionary<string, Built>(StringComparer.Ordinal);
        foreach (var id in ids)
            if (_built.TryGetValue(id, out var built)) { forgotten[id] = built; Forget(id); }
        return forgotten;
    }

    /// <summary>
    /// The builds an adjustment forgot (<see cref="ForgetBuilt"/>) while its diff is made: the window still draws them, so each is
    /// built again as the step done again leaves it, and one whose element is gone leaves the window.
    /// </summary>
    Dictionary<string, Built>? _forgotten;

    /// <summary>
    /// The last step done again with <paramref name="values"/> (each an argument <see cref="AdjustFor"/> offers) over the arguments it
    /// was made with, in its place: one undo step still, its new entities keeping the ids the step had given them. Refused (the model
    /// and the history left as they were) when the step is no longer the caller's last, a value is not offered or out of bounds, or the
    /// command refuses the new values.
    /// </summary>
    public Diff AmendLast(JsonObject values, out JsonNode? result)
    {
        RefuseDuringStep(ownerToo: true);
        var a = LiveAdjustable(Author) ?? throw new CommandException(NothingToAdjust);
        var entry = _catalog.Command(a.Command) ?? throw new CommandException(NothingToAdjust);
        var offered = AdjustLast.Offered(a.Command, a.Args);
        var args = (JsonObject)a.Args.DeepClone();
        foreach (var (key, value) in values)
        {
            var (param, was) = offered.FirstOrDefault(x => x.Param.Name == key);
            if (param == null) throw new CommandException($"„{entry.Label}” cannot adjust „{key}”: it adjusts {string.Join(", ", offered.Select(x => x.Param.Name))}.");
            var next = param.Check(value, was);
            args[key] = next;
            // A move's drop point goes with its displacement: the same change.
            if (param.Carries is { } carried && args[carried] is JsonArray point && next is JsonArray now)
                args[carried] = new JsonArray([.. point.Select((x, i) => (JsonNode)JsonValue.Create((Json.Number(x) ?? 0) + (i < now.Count && i < was.Count ? (Json.Number(now[i]) ?? 0) - was[i] : 0)))]);
        }
        var allowLinked = a.Command.StartsWith("link.", StringComparison.Ordinal);
        JsonNode? r = null;
        Transaction t;
        Dictionary<string, Built> forgotten = [];
        _inEdit = true;
        try { t = _history.Amend(a.Step, LabelOf(entry, args), CommandBody(entry, a.Command, args, a.Author, allowLinked, null, x => r = x), IdReuse.Of(a.Step), () => forgotten = ForgetBuilt(a.Step)); }
        catch
        {
            // The step is back as it was, and so are its builds (in place of what the command built from the state before it): an
            // edit after this still finds what reads what it changes.
            foreach (var (id, built) in forgotten)
                if (_store.Get(id) is { } e)
                {
                    Register(e, built);
                    if (built.Released) _releasedCount++;
                }
            throw;
        }
        finally
        {
            Interlocked.Increment(ref _changes);
            _inEdit = _stampedInEdit = false;
        }
        var back = History.Backwards(a.Step);
        Changed(back);
        Changed(t);
        // The journal: the step undone, then the new one, as an undo followed by an edit would be recorded.
        Emit("undo", a.Step, a.Author);
        Emit("tx", t);
        _adjustable = a with { Step = t, Args = args };
        result = r != null && _history.LastRenamed is { Count: > 0 } renamed ? IdRewrite.Apply(r.DeepClone(), renamed) : r;
        _forgotten = forgotten;
        try { return DiffAfter(History.Fold(t.Label, [back, t])); }
        finally { _forgotten = null; }
    }
}
