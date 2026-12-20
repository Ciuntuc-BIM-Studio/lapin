using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Ideation;

/// <summary>
/// A board summed up for the assistant and MCP (<c>ideation.context</c>, served through <c>session.catalogue</c> as every query
/// is): the cells as rooms with their areas, who touches whom, the notes and decisions, the connectors, and the log when it is on
/// and asked for; as data and as Markdown a prompt can take whole.
/// </summary>
public static class IdeationContext
{
    public static JsonObject Of(IModelView m, Entity board, bool includeLog)
    {
        var complex = CellComplex.Of(m, board.Id);
        var cj = complex.ToJson();
        var read = Ideations.Read(m, board);
        var notes = read["notes"]!.AsArray();
        var links = read["links"]!.AsArray();
        var decisions = new JsonArray([.. notes.Where(n => (string?)n!["kind"] == "decision").Select(n => n!.DeepClone())]);
        var names = Ideations.AllItems(m, board.Id).ToDictionary(e => e.Id, e => e.Name);
        string Name(string? id) => id != null && names.TryGetValue(id, out var n) ? n : id ?? "?";
        var log = includeLog && IdeationLog.On(board) ? IdeationLog.Entries(board) : [];

        var md = new StringBuilder();
        md.AppendLine($"# Ideation board: {board.Name}");
        if (board.Str("storeyId") is { } sid && m.Get(sid) is { } st) md.AppendLine($"- Storey: {st.Name}");
        md.AppendLine($"- Cells: {complex.Cells.Count} | Total area: {complex.TotalArea:0.##} m² | Outline sides: {complex.Outline.Count} | Partitions: {complex.Partitions.Count}");
        if (read["shellId"] is JsonValue shell && m.Get((string)shell!) is { } se) md.AppendLine($"- Shell built from it: {se.Name}");
        md.AppendLine();
        md.AppendLine("## Cells (rooms)");
        foreach (var c in complex.Cells)
            md.AppendLine($"- **{c.Entity.Name}** (`{c.Entity.Str("function") ?? "Room"}`, {c.Area:0.##} m², status: `{c.Entity.Str("status") ?? "draft"}`)");
        if (complex.Adjacencies.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Touching");
            foreach (var (a, b, len) in complex.Adjacencies)
                md.AppendLine($"- {complex.Cells[a].Entity.Name} ↔ {complex.Cells[b].Entity.Name} (shared side: {len:0.##} m)");
        }
        if (complex.Overlaps.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Overlapping (to fix before building)");
            foreach (var (a, b, area) in complex.Overlaps) md.AppendLine($"- {complex.Cells[a].Entity.Name} and {complex.Cells[b].Entity.Name}: {area:0.##} m²");
        }
        if (notes.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Notes, decisions and logic nodes");
            foreach (var n in notes) md.AppendLine($"- [{n!["kind"]}] **{n["title"]}** ({n["status"]}): {n["text"]}");
        }
        if (links.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Connectors");
            foreach (var l in links)
            {
                var arrow = (bool)l!["directed"]! ? "→" : "↔";
                var label = (string?)l["label"] is { Length: > 0 } t ? $": {t}" : "";
                md.AppendLine($"- {Name((string?)l["fromId"])} {arrow} {Name((string?)l["toId"])} ({l["kind"]}{label})");
            }
        }
        if (log.Count > 0)
        {
            md.AppendLine();
            md.AppendLine("## Log");
            foreach (var e in log.OfType<JsonObject>())
            {
                var on = (string?)e["itemName"] is { Length: > 0 } item ? $" on **{item}**" : "";
                var why = (string?)e["decision"] is { Length: > 0 } d ? $" | Decision: {d}" : "";
                md.AppendLine($"- {e["at"]} [{e["author"]}] {e["action"]}{on}{why}");
            }
        }

        return new JsonObject
        {
            ["board"] = new JsonObject { ["id"] = board.Id, ["name"] = board.Name, ["storeyId"] = board.Str("storeyId"), ["log"] = IdeationLog.On(board), ["shellId"] = read["shellId"]?.DeepClone() },
            ["complex"] = cj,
            ["notes"] = notes.DeepClone(),
            ["decisions"] = decisions,
            ["links"] = links.DeepClone(),
            ["log"] = log.DeepClone(),
            ["markdown"] = md.ToString(),
        };
    }
}
