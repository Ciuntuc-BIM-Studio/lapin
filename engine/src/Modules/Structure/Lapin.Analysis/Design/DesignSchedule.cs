using System.Globalization;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Analysis.Design;

/// <summary>
/// The design checks' utilisation as a schedule (docs/plan-fem.md §12.7, decision 1412): a row per checked bar, slab and wall —
/// its storey, kind and material, the check that governs it, the clause, the combination, the utilisation and whether it passes —
/// the worst first, so it can be placed on a sheet as the members' report. Derived from <c>analysis.checks</c> on every ask,
/// never stored; indicative, as the checks are.
/// </summary>
public sealed class DesignSchedule : IScheduleSource
{
    public const string KindKey = "designChecks";
    public string Kind => KindKey;
    public string Label => "Design checks";

    public static readonly string[] Columns = ["Element", "Storey", "Kind", "Material", "Governing check", "Clause", "Combination", "Utilisation", "Result"];

    /// <summary>A row: what it lists (the element's id), its cells, and the utilisation it is sorted by.</summary>
    public sealed record Row(string Key, string[] Cells, double Utilisation);

    public ScheduleGrid Grid(IQueryContext q)
    {
        var rows = Rows(q);
        return new ScheduleGrid("Design checks (indicative)", Columns, [.. rows.Select(r => (IReadOnlyList<string>)r.Cells)], [.. rows.Select(r => (string?)r.Key)]);
    }

    public static List<Row> Rows(IQueryContext q)
    {
        var m = q.Model;
        var run = DesignRun.Of(q);
        var o = new List<Row>();
        string Storey(string? id) => id != null && m.Get(id) is { } s ? s.Name : "";
        static string Result(Check? g) => g == null ? "Not checked" : !g.Done ? "Not verified" : g.Utilisation <= 1 + 1e-9 ? "OK" : "Fails";
        static string U(Check? g) => g == null || !double.IsFinite(g.Utilisation) ? "" : g.Utilisation.ToString("0.00", CultureInfo.InvariantCulture);
        string[] Cells(string name, string? storey, string kind, string material, Check? g) =>
            [name, Storey(storey), kind, material, g?.Name ?? "", g?.Clause ?? "", g?.CombinationName ?? g?.Combination ?? "", U(g), Result(g)];

        // A bar of several pieces is one row: its worst piece, as its checks report it. A piece with no axial check is told before
        // the pieces that pass, and after one that fails.
        foreach (var g in run.Members.GroupBy(x => x.SourceId))
        {
            var worst = g.MaxBy(x => x.Governing is { Done: true } ? x.Utilisation : -1)!;
            if (!(worst.Utilisation > 1 + 1e-9) && g.FirstOrDefault(x => x.Unverified) is { } open) worst = open;
            var material = worst.Grade is { Length: > 0 } grade ? $"{worst.Material} {grade}" : worst.Material;
            o.Add(new(g.Key, Cells(worst.Name, worst.StoreyId, worst.Kind, material, worst.Governing), worst.Governing?.Utilisation ?? -1));
        }
        // A concrete wall is a shell and a row of the walls' table: listed once, as its shell.
        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var s in run.Surfaces.Where(s => listed.Add(s.SourceId)))
            o.Add(new(s.SourceId, Cells(s.Name, s.StoreyId, s.Kind, s.Material, s.Done ? s.Governing ?? s.Checks.MaxBy(c => c.Utilisation) : s.Checks.FirstOrDefault(c => !c.Done)), s.Done ? s.Governing?.Utilisation ?? -1 : -1));
        foreach (var w in run.Walls.Where(w => listed.Add(w.SourceId)))
            o.Add(new(w.SourceId, Cells(w.Name, w.StoreyId, "wall", w.Material, w.Governing ?? w.Checks.MaxBy(c => c.Utilisation)), w.Governing?.Utilisation ?? -1));
        return [.. o.OrderByDescending(r => r.Utilisation).ThenBy(r => r.Cells[0], StringComparer.OrdinalIgnoreCase).ThenBy(r => r.Key, StringComparer.Ordinal)];
    }
}
