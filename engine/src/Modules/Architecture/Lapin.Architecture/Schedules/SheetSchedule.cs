using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Cde;

namespace Lapin.Architecture.Schedules;

/// <summary>
/// The sheet index (in-app idea #300, decision 3320): a schedule of the project's sheets, worked out from them on every ask (nothing
/// stored but its options), so a sheet added, renumbered or retitled shows in it at once, on screen, on the sheet it sits on (a cover
/// sheet's drawing list), in the PDF, the CSV and the workbook, as every module's table.
/// <para>Its columns are chosen from <see cref="Columns"/> (<c>sheetColumns</c>; none: <see cref="DefaultColumns"/>): the number,
/// the title, the discipline, the kind of drawing (Sheet numbering's), the scales of the views on it, the title block's revision and
/// status (an issue writes them), the last issue's date and name, the paper. Its rows go by number (numbers as numbers), grouped by
/// discipline under a heading row each (<c>groupBy</c>: none, grouped; <c>[]</c>, one list), the disciplines in the order the user
/// types (<c>disciplineOrder</c>: names or Sheet numbering's codes, „A, P, M, E, G”), the others after them in the project's order.
/// Sheets of the kinds in <c>excludeKinds</c> are left out (shop drawings). The number, title and discipline typed in the table
/// go into the sheet itself.</para>
/// </summary>
public sealed class SheetSchedule : IScheduleSource
{
    public const string KindId = "sheets";
    public const string ColumnsKey = "sheetColumns", OrderKey = "disciplineOrder", ExcludeKey = "excludeKinds";
    public string Kind => KindId;
    public string Label => "Sheet index";

    public sealed record Column(string Id, string Label);

    /// <summary>Every column the index can show, in the order the picker offers them.</summary>
    public static readonly Column[] Columns =
    [
        new("number", "Number"), new("title", "Title"), new("discipline", "Discipline"), new("kind", "Kind"), new("scale", "Scale"),
        new("revision", "Revision"), new("status", "Status"), new("date", "Issue date"), new("issue", "Last issue"), new("paper", "Paper"),
    ];

    public static readonly string[] DefaultColumns = ["number", "title", "scale", "revision", "date"];

    static List<string> Strings(JsonNode? n) => n is JsonArray a ? a.Select(x => x is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null).OfType<string>().Where(s => s.Length > 0).ToList() : [];

    /// <summary>The columns a schedule shows, known ones only, each once; none chosen (or none known), the defaults.</summary>
    public static List<Column> ColumnsOf(Entity? s)
    {
        var ids = Strings(s?.Attrs[ColumnsKey]).Distinct(StringComparer.OrdinalIgnoreCase).Select(id => Columns.FirstOrDefault(c => string.Equals(c.Id, id, StringComparison.OrdinalIgnoreCase))).OfType<Column>().ToList();
        return ids.Count > 0 ? ids : [.. DefaultColumns.Select(id => Columns.First(c => c.Id == id))];
    }

    /// <summary>Whether the index is grouped by discipline: unless its <c>groupBy</c> is a list without „discipline”.</summary>
    public static bool Grouped(Entity? s) => s?.Attrs["groupBy"] is not JsonArray a || Strings(a).Contains("discipline", StringComparer.OrdinalIgnoreCase);

    /// <summary>A sheet's discipline: its own, else the first discipline (where the project browser files it).</summary>
    public static string DisciplineOf(Entity sheet) => sheet.Str("discipline")?.Trim() is { Length: > 0 } d ? d : Views.Disciplines[0];

    /// <summary>
    /// The disciplines in the index's order: those named in <paramref name="order"/> (by name or Sheet numbering's code) first, as
    /// typed; the others after, in the project's disciplines' order, then Sheet numbering's, then by name.
    /// </summary>
    public static List<string> Ordered(IEnumerable<string> disciplines, IReadOnlyList<string> order, SheetNumbering.Scheme scheme)
    {
        int Rank(string d)
        {
            var code = scheme.CodeOf(d);
            var i = order.ToList().FindIndex(o => string.Equals(o, d, StringComparison.OrdinalIgnoreCase) || string.Equals(o, code, StringComparison.OrdinalIgnoreCase));
            return i < 0 ? int.MaxValue : i;
        }
        int Known(string d)
        {
            var i = Array.FindIndex(Views.Disciplines, x => string.Equals(x, d, StringComparison.OrdinalIgnoreCase));
            if (i >= 0) return i;
            var j = scheme.Disciplines.ToList().FindIndex(x => string.Equals(x.Name, d, StringComparison.OrdinalIgnoreCase));
            return j < 0 ? int.MaxValue : Views.Disciplines.Length + j;
        }
        return [.. disciplines.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(Rank).ThenBy(Known).ThenBy(d => d, NaturalOrder.IgnoreCase)];
    }

    /// <summary>The sheets the index lists: all but those of a kind it leaves out, by number (numbers as numbers), then as made.</summary>
    public static List<Entity> Listed(IModelView m, Entity? s)
    {
        var scheme = SheetNumbering.Of(m);
        var exclude = Strings(s?.Attrs[ExcludeKey]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. m.OfClass(Sheets.Class).Where(sh => exclude.Count == 0 || !exclude.Contains(SheetNumbering.TypeOf(m, sh, scheme)))
            .OrderBy(sh => sh.Str("number") ?? "", NaturalOrder.IgnoreCase).ThenBy(sh => m.Order(sh.Id))];
    }

    /// <summary>A sheet's value under a column, as the index writes it.</summary>
    public static string Value(IModelView m, Entity sheet, string column, SheetNumbering.Scheme scheme)
    {
        switch (column)
        {
            case "number": return sheet.Str("number") ?? "";
            case "title": return sheet.Name;
            case "discipline": return DisciplineOf(sheet);
            case "kind": return scheme.Type(SheetNumbering.TypeOf(m, sheet, scheme))?.Name ?? "";
            case "scale":
                var book = DraftingResources.Book(m);
                return string.Join(", ", Sheets.Viewports(sheet).Select(vp => Views.Find(m, vp.ViewId)?.NumOrNull("scale")).OfType<double>().Where(x => x > 0).Distinct().Order()
                    .Select(x => Lapin.Drawing.Standards.ScaleText(book, x)));
            case "revision": return CdeCheckContext.Field(sheet, "revision") ?? "";
            case "status": return CdeCheckContext.Field(sheet, "status") ?? "";
            case "date": return Sheets.RevisionRows(m, sheet, null) is { Count: > 0 } rd ? rd[^1].Date : "";
            case "issue": return Sheets.RevisionRows(m, sheet, null) is { Count: > 0 } ri ? ri[^1].Name : "";
            case "paper":
                var paper = sheet.Str("paper") ?? "A1";
                if (paper != Sheets.Custom) return paper;
                var (w, h) = Sheets.PaperOf(sheet);
                return $"{w:0} × {h:0}";
            default: return "";
        }
    }

    public ScheduleGrid Grid(IQueryContext query) => Grid(query, null);

    public ScheduleGrid Grid(IQueryContext query, Entity? schedule)
    {
        var m = query.Model;
        var scheme = SheetNumbering.Of(m);
        var columns = ColumnsOf(schedule);
        var sheets = Listed(m, schedule);
        var rows = new List<IReadOnlyList<string>>();
        var keys = new List<string?>();
        IReadOnlyList<string> Row(Entity sh) => [.. columns.Select(c => Value(m, sh, c.Id, scheme))];
        if (Grouped(schedule))
        {
            var order = Strings(schedule?.Attrs[OrderKey]);
            var byDiscipline = sheets.GroupBy(DisciplineOf, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            foreach (var d in Ordered(byDiscipline.Keys, order, scheme))
            {
                // The discipline's heading row: its name in the first cell, drawn across the table (ScheduleGrid.HeadingKey).
                rows.Add([d, .. Enumerable.Repeat("", columns.Count - 1)]);
                keys.Add(ScheduleGrid.HeadingKey + d);
                foreach (var sh in byDiscipline[d]) { rows.Add(Row(sh)); keys.Add(sh.Id); }
            }
        }
        else foreach (var sh in sheets) { rows.Add(Row(sh)); keys.Add(sh.Id); }
        return new ScheduleGrid(Label, [.. columns.Select(c => c.Label)], rows, keys);
    }

    /// <summary>The number, title and discipline typed in a sheet's row go into the sheet (one undo step); the others stay typed on the index.</summary>
    public bool Write(ICommandContext ctx, string key, string column, string? text)
    {
        if (key.StartsWith(ScheduleGrid.HeadingKey, StringComparison.Ordinal) || ctx.Model.Get(key) is not { Class: Sheets.Class } sheet) return false;
        var id = Columns.FirstOrDefault(c => c.Label == column)?.Id;
        var value = text?.Trim() ?? "";
        switch (id)
        {
            case "number":
            {
                if (value.Length == 0) throw new CommandException("A sheet needs a number.");
                if (SheetNumbering.Taken(ctx.Model, new HashSet<string> { sheet.Id }).Contains(value)) throw new CommandException($"Another sheet is numbered {value}.");
                var attrs = sheet.CloneAttrs();
                attrs["number"] = value;
                ctx.Replace(sheet.With(attrs: attrs));
                return true;
            }
            case "title":
                if (value.Length == 0) throw new CommandException("A sheet needs a title.");
                ctx.Replace(sheet.With(name: value));
                return true;
            case "discipline":
            {
                var attrs = sheet.CloneAttrs();
                if (value.Length > 0) attrs["discipline"] = value; else attrs.Remove("discipline");
                ctx.Replace(sheet.With(attrs: attrs));
                return true;
            }
            default: return false;
        }
    }

    /// <summary>What the index's settings choose from: its columns, the kinds of drawing and the disciplines the sheets have (with counts).</summary>
    public static JsonObject Options(IModelView m)
    {
        var scheme = SheetNumbering.Of(m);
        var sheets = m.OfClass(Sheets.Class).ToList();
        var kinds = sheets.GroupBy(sh => SheetNumbering.TypeOf(m, sh, scheme)).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var disciplines = sheets.GroupBy(DisciplineOf, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        return new JsonObject
        {
            ["columns"] = new JsonArray([.. Columns.Select(c => (JsonNode)new JsonObject { ["id"] = c.Id, ["label"] = c.Label })]),
            ["defaultColumns"] = new JsonArray([.. DefaultColumns.Select(c => (JsonNode)c)]),
            ["kinds"] = new JsonArray([.. scheme.Types.Select(t => (JsonNode)new JsonObject { ["id"] = t.Id, ["name"] = t.Name, ["count"] = kinds.GetValueOrDefault(t.Id) })]),
            ["disciplines"] = new JsonArray([.. Ordered(disciplines.Keys, [], scheme).Select(d => (JsonNode)new JsonObject { ["name"] = d, ["code"] = scheme.CodeOf(d), ["count"] = disciplines[d] })]),
        };
    }
}
