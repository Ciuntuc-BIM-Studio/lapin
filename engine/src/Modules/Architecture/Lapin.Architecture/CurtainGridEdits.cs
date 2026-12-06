using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// One edit of a curtain wall's grid lines in one direction (forum topic 380, decision 1175): <c>move</c> a line the type's rule
/// made, <c>add</c> a line of the user's own, <c>remove</c> a line the rule made. A rule's line is named by its
/// <see cref="Index"/> counted from <see cref="From"/>, the edge it was nearer when edited (1: the first line in from that edge;
/// along: <c>start</c> or <c>end</c>; up: <c>base</c> or <c>top</c>); a position (<see cref="At"/>) is measured from that edge
/// too, so an edit near the end stays near the end when the wall grows. An added line has its own <see cref="Id"/> (<c>a1</c>,
/// <c>a2</c>…): it names the line in the pieces' keys, so it keeps its GlobalIds whatever else changes.
/// <see cref="Anchor"/> (forum topic 401, decision 1252): the reference its position is measured from when the user chose one, the
/// start, the middle or the end (along; up: the base, the middle or the top), <see cref="At"/> then the offset from it (from the
/// middle, signed: plus towards the end or the top). It is kept when the line is dragged again. Null: from <see cref="From"/>, the
/// edge it was nearer, as before.
/// <see cref="Line"/> (decision 1253): a line of a further grid division (or a division's end) moved or removed is named by its label
/// (<c>b.2</c>, <c>b.s</c>, <c>s</c>), which no other division's change renames; null: a line of the first division, by its index.
/// </summary>
public sealed record GridLineEdit(string Op, string From, double At = 0, int Index = 0, string? Id = null, string? Anchor = null, string? Line = null)
{
    /// <summary>The references a position may be measured from in a direction: its two edges and its middle.</summary>
    public static bool IsAnchor(string dir, string? anchor) => anchor == "middle" || anchor == CurtainGridEdits.Edges(dir).First || anchor == CurtainGridEdits.Edges(dir).Last;

    /// <summary>The line's place from the first edge in a direction <paramref name="extent"/> long.</summary>
    public double PositionIn(string dir, double extent)
    {
        var (first, _) = CurtainGridEdits.Edges(dir);
        var from = Anchor ?? From;
        return from == "middle" ? extent / 2 + At : from == first ? At : extent - At;
    }

    /// <summary>What a place <paramref name="at"/> from the first edge is measured as from <paramref name="anchor"/>.</summary>
    public static double Measured(string dir, string anchor, double at, double extent)
    {
        var (first, _) = CurtainGridEdits.Edges(dir);
        return Math.Round(anchor == "middle" ? at - extent / 2 : anchor == first ? at : extent - at, 6);
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["op"] = Op, ["from"] = From };
        if (Anchor != null && Op != "remove") o["anchor"] = Anchor;
        if (Op != "remove") o["at"] = Math.Round(At, 6);
        if (Op == "add") o["id"] = Id; else if (Line != null) o["line"] = Line; else o["index"] = Index;
        return o;
    }

    public static GridLineEdit? Read(JsonNode? n)
    {
        if (n is not JsonObject o || (string?)o["op"] is not ("move" or "add" or "remove") || (string?)o["from"] is not { } from) return null;
        var op = (string)o["op"]!;
        var at = Json.Number(o["at"]) ?? 0;
        if (!double.IsFinite(at)) return null;
        var anchor = (string?)o["anchor"] is "start" or "end" or "base" or "top" or "middle" ? (string)o["anchor"]! : null;
        if (op == "add") return (string?)o["id"] is { Length: > 0 } id ? new GridLineEdit(op, from, at, 0, id, anchor) : null;
        if ((string?)o["line"] is { Length: > 0 } line) return new GridLineEdit(op, from, at, 0, null, anchor, line);
        return Json.Number(o["index"]) is { } i && i >= 1 ? new GridLineEdit(op, from, at, (int)i, null, anchor) : null;
    }
}

/// <summary>
/// A curtain wall's own grid (forum topic 380, decision 1175, docs/plan-curtain-unlock.md): "generate, then unlock". The grid is
/// laid by its type's rules; unlocked (the whole wall, <see cref="Unlocked"/>, or chosen lines, members and cells,
/// <see cref="Unlock"/>), its lines are moved, removed or added (<see cref="U"/> along, <see cref="V"/> up) and its cells merged
/// (<see cref="Gaps"/>: the member segments taken out between them, <c>mullion:line:row</c> and <c>transom:bay:level</c>). The
/// edits are kept apart from the rules, each anchored to the edge it was nearer: when the wall's length, height or boundary
/// changes the rules lay the grid again and the edits go back on; an edit whose line is gone (or would come too close to
/// another) waits, kept and said, until it can stand again. Without the attribute the wall is as its type lays it.
/// </summary>
/// <para>
/// <see cref="Open"/> (decision 1227, Revit's grid segment with no mullion or transom): member segments left out with the cells either side
/// kept apart, each panel running to the grid line (<c>mullion:line:row</c>, <c>transom:bay:level</c>, as <see cref="Gaps"/> name them).
/// <see cref="Corners"/>: the wall's corners where its bottom or top member runs over the end mullion to that mullion's grid line (its
/// middle) and the end mullion stops at the member's face (Revit's corner join): <c>startBottom</c>, <c>startTop</c>, <c>endBottom</c>,
/// <c>endTop</c>. Both empty: every segment has its member and every end mullion runs the wall's whole height, as before.
/// </para>
public sealed record CurtainGridEdits(bool Unlocked, IReadOnlyList<string> Unlock, IReadOnlyList<GridLineEdit> U, IReadOnlyList<GridLineEdit> V, IReadOnlyList<string> Gaps, int Next)
{
    /// <summary>The corners a bottom or top member may run over the end mullion at.</summary>
    public static readonly string[] CornerNames = ["startBottom", "startTop", "endBottom", "endTop"];

    /// <summary>Member segments left out, the cells either side kept apart (decision 1227).</summary>
    public IReadOnlyList<string> Open { get; init; } = [];

    /// <summary>The corners whose bottom or top member runs over the end mullion to its grid line (decision 1227).</summary>
    public IReadOnlyList<string> Corners { get; init; } = [];

    /// <summary>
    /// The wall's own copy of its type's divisions (decision 1253, stage D3), along and up; null: its type's. Taken once its grid is
    /// unlocked and changed on that wall alone; not kept in step with later changes to the type (the recommended answer to the plan's
    /// question 3); <c>Reset grid</c> gives the type's back.
    /// </summary>
    public CurtainGrid? OwnU { get; init; }

    /// <summary>The wall's own divisions up (decision 1253); null: its type's.</summary>
    public CurtainGrid? OwnV { get; init; }

    /// <summary>The spec with the wall's own divisions in place of its type's (none: the spec as it is).</summary>
    public CurtainSpec Applied(CurtainSpec spec) => OwnU == null && OwnV == null ? spec : spec with { U = OwnU ?? spec.U, V = OwnV ?? spec.V };

    /// <summary>The attribute a curtain wall keeps its own grid in.</summary>
    public const string Key = "curtainGrid";

    public static readonly CurtainGridEdits None = new(false, [], [], [], [], 1);

    /// <summary>Whether it changes the grid at all (a lock alone does not).</summary>
    public bool Edits => U.Count > 0 || V.Count > 0 || Gaps.Count > 0 || Open.Count > 0 || Corners.Count > 0 || OwnU != null || OwnV != null;

    public static CurtainGridEdits Of(Entity w) => From(w.Attrs[Key]);

    /// <summary>A grid's edits as their JSON keeps them (a wall's attribute, a recognised wall's intent); none: <see cref="None"/>.</summary>
    public static CurtainGridEdits From(JsonNode? n)
    {
        if (n is not JsonObject o) return None;
        static List<GridLineEdit> Lines(JsonNode? n) => (n as JsonArray)?.Select(GridLineEdit.Read).OfType<GridLineEdit>().ToList() ?? [];
        static List<string> Strings(JsonNode? n) => (n as JsonArray)?.Select(x => (string?)x).OfType<string>().Distinct().ToList() ?? [];
        return new CurtainGridEdits(o["unlocked"] is JsonValue u && u.TryGetValue<bool>(out var b) && b, Strings(o["unlock"]), Lines(o["u"]), Lines(o["v"]), Strings(o["gaps"]),
            Math.Max(1, (int)(Json.Number(o["next"]) ?? 1)))
        {
            Open = Strings(o["open"]),
            Corners = Strings(o["corners"]).Where(c => CornerNames.Contains(c)).ToList(),
            OwnU = o["divisions"]?["u"] is JsonObject du ? CurtainGrid.From(du, CurtainSpec.Default.U) : null,
            OwnV = o["divisions"]?["v"] is JsonObject dv ? CurtainGrid.From(dv, CurtainSpec.Default.V) : null,
        };
    }

    public JsonObject? ToJson()
    {
        if (!Unlocked && Unlock.Count == 0 && !Edits) return null;
        var o = new JsonObject();
        if (Unlocked) o["unlocked"] = true;
        if (Unlock.Count > 0) o["unlock"] = new JsonArray(Unlock.Select(k => (JsonNode)k).ToArray());
        if (U.Count > 0) o["u"] = new JsonArray(U.Select(e => (JsonNode)e.ToJson()).ToArray());
        if (V.Count > 0) o["v"] = new JsonArray(V.Select(e => (JsonNode)e.ToJson()).ToArray());
        if (Gaps.Count > 0) o["gaps"] = new JsonArray(Gaps.Select(k => (JsonNode)k).ToArray());
        if (Open.Count > 0) o["open"] = new JsonArray(Open.Select(k => (JsonNode)k).ToArray());
        if (Corners.Count > 0) o["corners"] = new JsonArray(Corners.Select(k => (JsonNode)k).ToArray());
        if (Next > 1) o["next"] = Next;
        if (OwnU != null || OwnV != null)
        {
            var d = new JsonObject();
            if (OwnU != null) d["u"] = OwnU.ToJson();
            if (OwnV != null) d["v"] = OwnV.ToJson();
            o["divisions"] = d;
        }
        return o;
    }

    /// <summary>The wall with these edits kept (none left: the attribute gone).</summary>
    public Entity On(Entity w)
    {
        var attrs = w.CloneAttrs();
        if (ToJson() is { } j) attrs[Key] = j; else attrs.Remove(Key);
        return w.With(attrs: attrs);
    }

    /// <summary>Whether the wall, or one of <paramref name="keys"/> (a line <c>u:3</c>, a member, a cell), is unlocked.</summary>
    public bool Allows(params string[] keys) => Unlocked || keys.Any(k => Unlock.Contains(k));

    public IReadOnlyList<GridLineEdit> Of(string dir) => dir == "u" ? U : V;

    public CurtainGridEdits With(string dir, IReadOnlyList<GridLineEdit> edits) => dir == "u" ? this with { U = edits } : this with { V = edits };

    /// <summary>The edges a direction's edits are measured from: along, the start and the end; up, the base and the top.</summary>
    public static (string First, string Last) Edges(string dir) => dir == "u" ? ("start", "end") : ("base", "top");
}

/// <summary>A direction of a curtain wall's grid as laid: its lines with the edges (ascending), each line's label, and the edits that wait.</summary>
public sealed record GridAxis(IReadOnlyList<double> At, IReadOnlyList<string> Labels, IReadOnlyList<string> Kinds, IReadOnlyList<string> Waiting)
{
    /// <summary>
    /// The lines the type's rule lays (<paramref name="generated"/>, inside the extent, ascending) with the edits on them. A rule's
    /// line is labelled by its place among the rule's lines (1 …, the edges 0 and n + 1: the keys every curtain wall had), an added
    /// line by its id. A moved line too close to another stays where the rule put it; an added one too close is left out; a line
    /// named that the rule no longer lays: each of those waits (<see cref="Waiting"/>). <paramref name="adds"/> false: added and
    /// removed lines wait (a wall under a boundary, stage 1).
    /// </summary>
    public static GridAxis Resolve(string dir, IReadOnlyList<double> generated, double extent, IReadOnlyList<GridLineEdit> edits, double minGap, bool adds = true) =>
        Resolve(dir, generated, [], extent, edits, minGap, adds);

    /// <summary>As <see cref="Resolve(string, IReadOnlyList{double}, double, IReadOnlyList{GridLineEdit}, double, bool)"/>, with a grid's divisions (decision 1253).</summary>
    public static GridAxis Resolve(string dir, CurtainGrid grid, double extent, IReadOnlyList<GridLineEdit> edits, double minGap, bool adds = true) =>
        Resolve(dir, grid.Lines(extent), grid.DivisionLines(extent), extent, edits, minGap, adds);

    /// <summary>
    /// The first division's lines (<paramref name="generated"/>) with the edits naming them by index, then the further divisions'
    /// lines (<paramref name="more"/>, decision 1253) in their order, each with the edits naming it by label: a line within a member's
    /// width of one laid before it waits and is said (a division's end there is left out: the line there marks it), then the added lines.
    /// </summary>
    public static GridAxis Resolve(string dir, IReadOnlyList<double> generated, IReadOnlyList<DivisionLine> more, double extent, IReadOnlyList<GridLineEdit> edits, double minGap, bool adds = true)
    {
        var (first, _) = CurtainGridEdits.Edges(dir);
        var n = generated.Count;
        var waiting = new List<string>();
        string Name(GridLineEdit e) => e.Op == "add" ? $"the added line {e.Id}" : e.Line != null ? $"line {e.Line}" : $"line {e.Index} from the {e.From}";
        int LabelOf(GridLineEdit e) => e.From == first ? e.Index : n + 1 - e.Index;
        double PosOf(GridLineEdit e) => e.PositionIn(dir, extent);
        var removed = new HashSet<int>();
        var moved = new Dictionary<int, double>();
        foreach (var e in edits)
        {
            if (e.Op == "add" || e.Line != null) continue;
            var label = LabelOf(e);
            if (!adds && e.Op == "remove") { waiting.Add($"{dir}: {Name(e)} is removed once the curtain wall has no drawn boundary."); continue; }
            if (label < 1 || label > n) { waiting.Add($"{dir}: {Name(e)} is not in the grid now."); continue; }
            if (e.Op == "remove") { removed.Add(label); moved.Remove(label); }
            else if (!removed.Contains(label)) moved[label] = PosOf(e);
        }
        var lines = new List<(double At, string Label, string Kind)> { (0, "0", "edge"), (extent, $"{n + 1}", "edge") };
        bool Clear(double at, int skip = -1) => at > minGap - 1e-9 && at < extent - minGap + 1e-9 && lines.All(l => Math.Abs(l.At - at) >= minGap - 1e-9);
        for (var k = 1; k <= n; k++)
            if (!removed.Contains(k) && !moved.ContainsKey(k)) lines.Add((generated[k - 1], $"{k}", "rule"));
        foreach (var (label, at) in moved)
        {
            if (Clear(at)) { lines.Add((at, $"{label}", "moved")); continue; }
            waiting.Add($"{dir}: line {label} moved to {Numbers.Mm(at)} mm comes too close to another line or an edge; it stays where its rule puts it.");
            if (Clear(generated[label - 1])) lines.Add((generated[label - 1], $"{label}", "rule"));
        }
        // The divisions' lines (decision 1253), each named by its label: an earlier division's line wins over a later one's.
        var byLabel = edits.Where(e => e.Line != null && e.Op != "add").GroupBy(e => e.Line!).ToDictionary(g => g.Key, g => g.Last());
        foreach (var d in more)
        {
            byLabel.TryGetValue(d.Label, out var e);
            if (e?.Op == "remove")
            {
                if (adds) continue;
                waiting.Add($"{dir}: {Name(e)} is removed once the curtain wall has no drawn boundary.");
            }
            if (e?.Op == "move")
            {
                var at = PosOf(e);
                if (Clear(at)) { lines.Add((at, d.Label, "moved")); continue; }
                waiting.Add($"{dir}: line {d.Label} moved to {Numbers.Mm(at)} mm comes too close to another line or an edge; it stays where its division puts it.");
            }
            if (Clear(d.At)) { lines.Add((d.At, d.Label, "rule")); continue; }
            // A division's end where a line stands already is that line; a line at its own division's end (or the wall's edge) is that end.
            var prefix = d.Label[..(d.Label.IndexOf('.') + 1)];
            var near = lines.Where(l => Math.Abs(l.At - d.At) < minGap - 1e-9).ToList();
            if (d.Boundary || near.All(l => l.Kind == "edge" || l.Label == prefix + "s" || l.Label == prefix + "e")) continue;
            waiting.Add($"{dir}: line {d.Label} of the division {d.Division} at {Numbers.Mm(d.At)} mm comes within a member's width of a line laid before it; it waits.");
        }
        foreach (var label in byLabel.Keys.Where(k => more.All(d => d.Label != k)))
            waiting.Add($"{dir}: {Name(byLabel[label])} is not in the grid now.");
        foreach (var e in edits.Where(x => x.Op == "add"))
        {
            if (!adds) { waiting.Add($"{dir}: {Name(e)} stands once the curtain wall has no drawn boundary."); continue; }
            var at = PosOf(e);
            if (Clear(at)) lines.Add((at, e.Id!, "added"));
            else waiting.Add($"{dir}: {Name(e)} at {Numbers.Mm(at)} mm is outside the wall or too close to another line.");
        }
        lines = lines.OrderBy(l => l.At).ToList();
        return new GridAxis(lines.Select(l => l.At).ToList(), lines.Select(l => l.Label).ToList(), lines.Select(l => l.Kind).ToList(), waiting);
    }

    /// <summary>Positional labels (0 … n): a grid without edits, as every curtain wall had.</summary>
    public static GridAxis Plain(IReadOnlyList<double> at) =>
        new(at, Enumerable.Range(0, at.Count).Select(i => $"{i}").ToList(), at.Select((_, i) => i == 0 || i == at.Count - 1 ? "edge" : "rule").ToList(), []);
}
