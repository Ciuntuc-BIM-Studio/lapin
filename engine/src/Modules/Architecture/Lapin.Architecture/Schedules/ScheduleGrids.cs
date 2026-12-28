using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Schedules;

/// <summary>A column of an editable table: its key (<c>c:</c> and the model's label, or <c>custom:</c> and the schedule's own id) and label.</summary>
public sealed record GridColumn(string Key, string Label, bool Custom);

/// <summary>
/// A row of an editable table: its key (<c>r:</c> what it lists, or its first cells, and which of that; <c>m:</c> a row of the
/// schedule's own), its cells, the ones typed over the model's. <see cref="Total"/>: a totals or subtotals line (the module
/// keyed it null), which no merge crosses.
/// </summary>
public sealed record GridRow(string Key, bool Manual, List<string> Cells, HashSet<string> Typed)
{
    public bool Total { get; init; }
}

/// <summary>A cell merged over the rows under it (forum topic 121): its row and column (places in the table's body) and how many rows it spans (2 or more).</summary>
public sealed record CellSpan(int Row, int Column, int Rows);

/// <summary>
/// Repeated values merged (forum topic 121, decision 4462): in each merged column, left to right, consecutive rows with the same
/// text are one cell spanning them; a run never crosses a row that cannot merge (a totals or subtotals line, the schedule's own
/// rows, a group's heading) nor a boundary of a merged column to its left (nested as an outline: apartment 1 of one storey and
/// apartment 1 of the next stay two cells). Columns that do not merge do not break the runs to their right. An empty cell is
/// never a merged cell, though a run of empty cells is one group for the columns to its right.
/// </summary>
public static class ScheduleMerge
{
    public static List<CellSpan> Spans(IReadOnlyList<IReadOnlyList<string>> rows, IEnumerable<int> columns, Func<int, bool> mergeable)
    {
        var spans = new List<CellSpan>();
        var n = rows.Count;
        // breaks[r]: no run carries from row r - 1 into row r.
        var breaks = new bool[n];
        for (var r = 0; r < n; r++) breaks[r] = r == 0 || !mergeable(r) || !mergeable(r - 1);
        foreach (var c in columns.Where(c => c >= 0).Distinct().Order())
        {
            string Cell(int r) => c < rows[r].Count ? rows[r][c] ?? "" : "";
            var starts = new List<int>();
            for (var r = 0; r < n;)
            {
                var end = r + 1;
                if (mergeable(r))
                    while (end < n && !breaks[end] && string.Equals(Cell(end), Cell(r), StringComparison.Ordinal)) end++;
                if (end - r > 1 && Cell(r).Trim().Length > 0) spans.Add(new CellSpan(r, c, end - r));
                starts.Add(r);
                r = end;
            }
            foreach (var r in starts) breaks[r] = true;
        }
        return spans;
    }
}

/// <summary>A module's table as the schedule shows it: its columns and rows with the schedule's own added and typed over.</summary>
public sealed record EditableGrid(string Title, List<GridColumn> Columns, List<GridRow> Rows)
{
    /// <summary>The keys of the columns whose repeated values merge (<see cref="ScheduleGrid.Merge"/>).</summary>
    public IReadOnlyList<string> Merged { get; init; } = [];

    /// <summary>The keys of the columns not drawn on sheets (<see cref="ScheduleGrid.SheetHidden"/>).</summary>
    public IReadOnlyList<string> SheetHidden { get; init; } = [];

    /// <summary>The table as a sheet draws it: without the columns hidden on sheets (decision 4883); itself when there are none.</summary>
    public EditableGrid ForSheet()
    {
        if (SheetHidden.Count == 0) return this;
        var keep = Columns.Select((c, i) => (c, i)).Where(x => !SheetHidden.Contains(x.c.Key)).Select(x => x.i).ToList();
        return new EditableGrid(Title, [.. keep.Select(i => Columns[i])],
            [.. Rows.Select(r => r with { Cells = [.. keep.Select(i => i < r.Cells.Count ? r.Cells[i] : "")] })])
        { Merged = [.. Merged.Where(k => !SheetHidden.Contains(k))] };
    }

    public ScheduleGrid ToGrid() => new(Title, Columns.Select(c => c.Label).ToList(), Rows.Select(r => (IReadOnlyList<string>)r.Cells).ToList());

    /// <summary>The rows that are a group's heading (<see cref="ScheduleGrid.HeadingKey"/>), by their place.</summary>
    public HashSet<int> Headings() => [.. Rows.Select((r, i) => (r, i)).Where(x => ScheduleGrids.IsHeading(x.r.Key)).Select(x => x.i)];

    /// <summary>The merged cells as the table shows them (<see cref="ScheduleMerge"/>): after the cells typed over and the order chosen.</summary>
    public List<CellSpan> Spans() => Merged.Count == 0 ? [] : ScheduleMerge.Spans(Rows.Select(r => (IReadOnlyList<string>)r.Cells).ToList(),
        Merged.Select(k => Columns.FindIndex(c => c.Key == k)), r => !Rows[r].Manual && !Rows[r].Total && !ScheduleGrids.IsHeading(Rows[r].Key));
}

/// <summary>
/// A module's table (a room, rebar or timber schedule) made the user's own (decision 251): columns of its own after the
/// module's, rows of its own before the totals line, any cell typed over the model's value (kept by what the row lists, so
/// it stays with its room while the model changes), and its rows sorted by a column.
/// </summary>
public static class ScheduleGrids
{
    public const string ManualRow = "m:";

    /// <summary>Whether a row's key is a group's heading's (<see cref="ScheduleGrid.HeadingKey"/>).</summary>
    public static bool IsHeading(string rowKey) => rowKey.StartsWith("r:" + ScheduleGrid.HeadingKey, StringComparison.Ordinal);

    public static List<(string Id, string Label)> CustomColumns(Entity s) => s.Attrs["customColumns"] is JsonArray a
        ? a.OfType<JsonObject>().Where(o => (string?)o["id"] != null).Select(o => ((string)o["id"]!, (string?)o["label"] ?? "")).ToList() : [];

    public static List<string> ManualRows(Entity s) => s.Attrs["manualRows"] is JsonArray a ? a.Select(x => (string?)x).OfType<string>().ToList() : [];

    public static EditableGrid Apply(ScheduleGrid grid, Entity s)
    {
        var table = ScheduleTable.Of(s);
        var columns = grid.Columns.Select(c => new GridColumn("c:" + c, c, false)).ToList();
        columns.AddRange(CustomColumns(s).Select(c => new GridColumn("custom:" + c.Id, c.Label, true)));
        GridRow Row(string key, bool manual, IReadOnlyList<string> model)
        {
            var typed = table.Cells.GetValueOrDefault(key);
            var set = new HashSet<string>();
            var cells = columns.Select((c, i) =>
            {
                if (typed?.TryGetValue(c.Key, out var t) == true) { if (!c.Custom && !manual) set.Add(c.Key); return t; }
                return !c.Custom && i < model.Count ? model[i] : "";
            }).ToList();
            return new GridRow(key, manual, cells, set);
        }
        var seen = new Dictionary<string, int>();
        var rows = new List<GridRow>();
        GridRow? total = null;
        for (var i = 0; i < grid.Rows.Count; i++)
        {
            var r = grid.Rows[i];
            // What the row lists, when the module says (a room's id); else its first cells, and which of that name.
            var first = grid.Keys is { } ks && i < ks.Count && ks[i] is { } id ? id : string.Join("|", r.Take(3));
            var n = seen[first] = seen.GetValueOrDefault(first) + 1;
            var row = Row($"r:{first}#{n}", false, r) with { Total = grid.Keys is { } tk && i < tk.Count && tk[i] == null };
            if (i == grid.Rows.Count - 1 && grid.Rows.Count > 1 && ScheduleCharts.IsTotal(r)) total = row; else rows.Add(row);
        }
        rows.AddRange(ManualRows(s).Select(id => Row(ManualRow + id, true, [])));
        if (s.Str("sortBy") is { } by && columns.FindIndex(c => c.Key == by) is var ci and >= 0)
        {
            var desc = s.Attrs["sortDesc"] is JsonValue d && d.TryGetValue<bool>(out var b) && b;
            int Compare(GridRow x, GridRow y)
            {
                var (a, c) = (x.Cells[ci], y.Cells[ci]);
                var r = ScheduleCharts.Number(a) is { } na && ScheduleCharts.Number(c) is { } nc ? na.CompareTo(nc)
                    : Lapin.Model.NaturalOrder.Ordinal.Compare(a, c);
                return desc ? -r : r;
            }
            // Grouped under headings (decision 3320): each group's rows sorted under its heading, the headings where they are; a
            // subtotals line amid the rows (a footer under its group, decisions 4862, 4881) stays where it is too, its rows above it.
            var sorted = new List<GridRow>();
            var run = new List<GridRow>();
            void Flush() { sorted.AddRange(run.Order(Comparer<GridRow>.Create(Compare))); run.Clear(); }
            bool Fixed(GridRow r) => IsHeading(r.Key) || r.Total;
            foreach (var r in rows.Where(r => !r.Manual))
            {
                if (Fixed(r)) { Flush(); sorted.Add(r); } else run.Add(r);
            }
            Flush();
            var manual = rows.Where(r => r.Manual).ToList();
            rows = sorted.Any(Fixed) ? [.. sorted, .. manual.Order(Comparer<GridRow>.Create(Compare))] : [.. rows.Order(Comparer<GridRow>.Create(Compare))];
        }
        if (total != null) rows.Add(total with { Total = true });
        return new EditableGrid(grid.Title, columns, rows)
        {
            Merged = [.. (grid.Merge ?? []).Where(i => i >= 0 && i < grid.Columns.Count).Select(i => columns[i].Key)],
            SheetHidden = [.. (grid.SheetHidden ?? []).Where(i => i >= 0 && i < grid.Columns.Count).Select(i => columns[i].Key)],
        };
    }

    public static JsonObject ToJson(EditableGrid g) => new()
    {
        ["columns"] = new JsonArray(g.Columns.Select(c =>
        {
            var o = new JsonObject { ["key"] = c.Key, ["label"] = c.Label, ["custom"] = c.Custom };
            // Hidden on sheets (decision 4883): the editor greys it.
            if (g.SheetHidden.Contains(c.Key)) o["sheetHidden"] = true;
            return (JsonNode)o;
        }).ToArray()),
        ["rows"] = new JsonArray(g.Rows.Select(r => (JsonNode)new JsonObject
        {
            ["key"] = r.Key, ["manual"] = r.Manual,
            ["cells"] = new JsonArray(r.Cells.Select(c => (JsonNode)c).ToArray()),
            ["typed"] = new JsonArray(r.Typed.Select(t => (JsonNode)t).ToArray()),
        }).ToArray()),
        // The merged cells (forum topic 121): the table editor spans them as the drawing does.
        ["merges"] = new JsonArray([.. g.Spans().Select(m => (JsonNode)new JsonObject { ["row"] = m.Row, ["column"] = m.Column, ["rows"] = m.Rows })]),
    };
}
