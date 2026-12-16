using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Architecture.SpaceLayout;

namespace Lapin.Architecture.Shell;

/// <summary>
/// A layout drawn from a shell (docs/plan-shell-volume.md §2.5, decision 3672; stage 5): a notebook's <c>[layout]</c> cell that
/// says <c>shell: Body</c> takes its outline, axes and knives from the project's shell, and holds only what it adds: programme
/// lines (they replace the shell's entries of the same id), <c>assign</c> lines (the shell's cells given to spaces), needs and
/// edges. The two are composed into a shell spec, and the space layout's queries read the text that spec makes, so the shell
/// is the link between the project's layout and the notebook's: a knife moved in the project and Run all draws the cell again.
/// </summary>
public static class ShellCompose
{
    /// <summary>What a <c>shell:</c> layout composes to: the shell, its spec with the text's additions, the text it makes.</summary>
    public sealed record Composed(Entity Shell, JsonObject Spec, string Text, JsonObject Storeys, JsonObject Inputs);

    /// <summary>
    /// The text read for a layout: itself when it names no shell; else the shell's text with the layout's additions. Throws
    /// (a <see cref="CommandException"/> saying why) when the shell is not in the project or an assignment names no such storey.
    /// </summary>
    public static Composed? Expand(IModelView m, IServices? services, string text, JsonNode? inputs)
    {
        var layout = LayoutText.Parse(text);
        if (layout.Shell is not { } name) return null;
        var shell = m.Get(name) is { Class: ShellModel.Class } byId ? byId
            : m.OfClass(ShellModel.Class).FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new CommandException($"The project has no shell „{name}” (shell: names one of Architecture → Building shell's).");
        if (!layout.Ok) throw new CommandException(string.Join(" ", layout.Errors.Take(3)));
        var spec = ShellModel.SpecOf(shell);
        var before = ShellModel.Read(m, services, shell, spec);
        // The storeys a line names: the project's storey by its name, or L1, L2… as the shell's text labels them.
        string StoreyId(string label, int line)
        {
            for (var i = 0; i < before.Storeys.Count; i++)
                if (ShellLayout.Label(i) == label || string.Equals(before.Storeys[i].Storey.Name, label, StringComparison.OrdinalIgnoreCase)) return before.Storeys[i].Storey.Id;
            throw new CommandException($"Line {line}: the shell „{shell.Name}” has no storey „{label}” (its storeys: {string.Join(", ", before.Storeys.Select(s => s.Storey.Name))}).");
        }
        // Programme lines: the text's entries over the shell's of the same id.
        var programme = (spec["programme"] as JsonArray)?.DeepClone() as JsonArray ?? [];
        foreach (var p in layout.Programme)
        {
            // A space only named by an assign line keeps the shell's entry when it has one.
            if (!p.Declared && programme.OfType<JsonObject>().Any(x => (string?)x["id"] == p.Id)) continue;
            var entry = new JsonObject { ["id"] = p.Id, ["kind"] = p.Kind };
            if (p.Function is { } f) entry["function"] = f;
            if (p.Target is { } t) entry["target"] = t;
            if (p.Name is { } n) entry["name"] = n;
            if (p.MinWidth is { } w) entry["width"] = w;
            if (p.MaxRatio is { } r) entry["ratio"] = r;
            if (p.Locked) entry["locked"] = true;
            if (p.Style is { } st) entry["style"] = st;
            var old = programme.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == p.Id);
            if (old != null) programme[programme.IndexOf(old)] = entry; else programme.Add((JsonNode)entry);
        }
        if (programme.Count > 0) spec["programme"] = programme;
        // Assignments: the text's over the shell's, cell by cell.
        var assign = (spec["assign"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        foreach (var a in layout.Assigns)
        {
            var sid = StoreyId(a.Storey, a.Line);
            var s = before.Storeys.First(x => x.Storey.Id == sid);
            var mine = assign[sid] as JsonObject ?? (JsonObject)(assign[sid] = new JsonObject());
            foreach (var c in a.Cells)
            {
                if (s.Cells.All(x => x.Id != c)) throw new CommandException($"Line {a.Line}: the shell has no cell {c} on {s.Storey.Name} (its cells: {string.Join(", ", s.Cells.Select(x => x.Id))}).");
                mine[c] = a.Space;
            }
        }
        if (assign.Count > 0) spec["assign"] = assign;
        // Needs and edges: the text's after the shell's.
        var needs = (spec["needs"] as JsonArray)?.DeepClone() as JsonArray ?? [];
        foreach (var n in layout.Needs) needs.Add((JsonNode)n.ToString());
        if (needs.Count > 0) spec["needs"] = needs;
        var edges = (spec["edges"] as JsonArray)?.DeepClone() as JsonArray ?? [];
        foreach (var s in layout.Storeys)
            foreach (var e in s.Ops.OfType<EdgeBetweenOp>())
                edges.Add((JsonNode)new JsonObject { ["storeyId"] = StoreyId(s.Name, e.Line), ["a"] = e.A, ["b"] = e.B, ["role"] = e.Role });
        if (edges.Count > 0) spec["edges"] = edges;
        // The notebook's values: the knives that name one follow them.
        if (inputs is JsonObject io && io.Count > 0)
        {
            var into = (spec["inputs"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var (k, v) in SpaceLayouts.Inputs(io)) into[k] = v;
            spec["inputs"] = into;
        }
        spec = ShellModel.Check(spec, m);
        var read = ShellModel.Read(m, services, shell, spec);
        var made = ShellLayout.Text(read);
        return new Composed(shell, spec, made.Text, made.Storeys, made.Inputs);
    }
}
