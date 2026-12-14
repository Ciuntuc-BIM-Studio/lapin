using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// The bending schedule by the standard and the bending machines' file (docs/plan-user-extensibility.md §6.4). The schedule: each
/// mark's shape code (the user's shape's own code, else Lapin's), its dimensions A, B, C… (mm, the legs between corners), its count,
/// length and mass. The file: BVBS's (Bundesverband Bausoftware, „Datenaustausch von Bewehrungsdaten”, version 3.1, its public
/// guideline), a BF2D record a mark — header (project, plan, index, position, length, count, weight, diameter, steel, mandrel),
/// geometry (each leg's length on the outside, its bend's angle), checksum (96 − the sum of the record's characters to its C,
/// modulo 32) — one a line, CR LF, in a <c>.abs</c> file. Bars laid by a type (stirrups, column bars) have no drawn shape here
/// and are left out, said so.
/// </summary>
public static class RebarBvbs
{
    static string I(double v) => Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
    static string D(double v, string f = "0.###") => v.ToString(f, CultureInfo.InvariantCulture);

    /// <summary>A text as BVBS takes it: its separator and line ends left out.</summary>
    static string Clean(string? s) => (s ?? "").Replace("@", " ").Replace("\r", " ").Replace("\n", " ").Trim();

    /// <summary>The checksum of a record up to and with its C: 96 − (the sum of its characters' codes) mod 32.</summary>
    public static int Checksum(string upToC) => 96 - upToC.Sum(c => (int)c) % 32;

    /// <summary>
    /// A bar's legs as BVBS writes them (2D, outside dimensions): its nominal corners (hooks as legs), each leg's axis length plus half
    /// the diameter at each end that is a bend, then the angle it turns by at its end (°, counter-clockwise positive; the last 0). A
    /// 180° hook a half turn and its tail.
    /// </summary>
    public static List<(double LengthMm, double Turn)> Legs(RebarSpec s)
    {
        if (s.Shape == "dot") return [(s["length"] * 1000, 0)];
        var pts = RebarShapes.Nominal(s);
        var (start, end) = RebarShapes.HooksOf(s);
        var legs = new List<(double, double)>();
        var half = s.Diameter / 2;
        if (start is { Angle: >= RebarShapes.HalfTurn } h0) legs.Add(((h0.Length + half) * 1000, 180));
        for (var i = 0; i + 1 < pts.Count; i++)
        {
            var len = (pts[i + 1] - pts[i]).Length;
            if (len < 1e-9) continue;
            var bends = (i > 0 || start is { Angle: >= RebarShapes.HalfTurn } ? 1 : 0) + (i + 2 < pts.Count || end is { Angle: >= RebarShapes.HalfTurn } ? 1 : 0);
            double turn = 0;
            if (i + 2 < pts.Count)
            {
                var (u, v) = (pts[i + 1] - pts[i], pts[i + 2] - pts[i + 1]);
                turn = Math.Atan2(u.X * v.Y - u.Y * v.X, Vec2.Dot(u, v)) * 180 / Math.PI;
            }
            else if (end is { Angle: >= RebarShapes.HalfTurn }) turn = 180;
            legs.Add(((len + bends * half) * 1000, Math.Round(turn, 2)));
        }
        if (end is { Angle: >= RebarShapes.HalfTurn } h1) legs.Add(((h1.Length + half) * 1000, 0));
        return legs;
    }

    /// <summary>One mark's BF2D record, its checksum and CR LF.</summary>
    public static string Record(string project, string plan, string index, int mark, RebarSpec s, int count, string steel) =>
        Record(project, plan, index, mark.ToString(CultureInfo.InvariantCulture), s, count, steel);

    /// <summary>A BF2D record whose position is the mark as written (decision 729: R12), cleaned of the format's separators.</summary>
    public static string Record(string project, string plan, string index, string mark, RebarSpec s, int count, string steel)
    {
        var length = RebarShapes.Length(s);
        var weight = length * RebarShapes.MassPerMetre(s.Diameter);
        var sb = new StringBuilder("BF2D@H");
        sb.Append('j').Append(Clean(project)).Append('@')
          .Append('r').Append(Clean(plan)).Append('@')
          .Append('i').Append(Clean(index)).Append('@')
          .Append('p').Append(Clean(mark)).Append('@')
          .Append('l').Append(I(length * 1000)).Append('@')
          .Append('n').Append(count.ToString(CultureInfo.InvariantCulture)).Append('@')
          .Append('e').Append(D(weight)).Append('@')
          .Append('d').Append(I(s.Diameter * 1000)).Append('@')
          .Append('g').Append(Clean(steel)).Append('@')
          .Append('s').Append(I(RebarShapes.MandrelOf(s) * 1000)).Append('@')
          .Append("v@");
        sb.Append('G');
        foreach (var (len, turn) in Legs(s)) sb.Append('l').Append(I(len)).Append("@w").Append(D(turn, "0.##")).Append('@');
        sb.Append('C');
        var sum = Checksum(sb.ToString());
        sb.Append(sum.ToString(CultureInfo.InvariantCulture)).Append('@');
        return sb.ToString();
    }

    /// <summary>The marks drawn (bars and distributions), each its first bar's shape, all its bars counted.</summary>
    /// <remarks>
    /// Marks as written (decision 729), sorted by their letters then their number. A set's bars (decision 730) come as straight bars
    /// (or U bars with their legs), one record per length: a set whose bars differ in length (an opening, a skewed edge) writes
    /// its mark with a letter for each (12a, 12b…), as a bending shop reads sub-marks.
    /// </remarks>
    static List<(string Mark, RebarSpec Spec, int Count, Entity First)> Marks(IModelView m, Func<string, ElementGeometry?>? geometry)
    {
        bool Drawn(Entity e) => !e.Bool("excludeSchedule") && Views.Find(m, e.Str("viewId") ?? "") != null;
        var st = RebarSettings.Of(m);
        var o = new List<(string Mark, int No, RebarSpec Spec, int Count, Entity First)>();
        foreach (var e in m.OfClass(Rebars.Class).Where(Drawn)) o.Add((RebarMarks.TextOf(st, e), Rebars.Mark(e), Rebars.SpecOf(e), Rebars.Pieces(e), e));
        foreach (var e in m.OfClass(Rebars.RunClass).Where(Drawn))
        {
            var s = Rebars.SpecOf(e);
            var (_, positions, _, _) = Rebars.RunOf(e, s);
            o.Add((RebarMarks.TextOf(st, e), Rebars.Mark(e), s, positions.Count * Rebars.Count(e), e));
        }
        foreach (var e in m.OfClass(RebarSets.Class))
        {
            var pieces = RebarSets.PieceSpecs(m, st, e, geometry);
            var mark = RebarMarks.TextOf(st, e);
            for (var i = 0; i < pieces.Count; i++)
                o.Add((pieces.Count > 1 ? mark + (char)('a' + Math.Min(i, 25)) : mark, Rebars.Mark(e), pieces[i].Spec, pieces[i].Count, e));
        }
        // The free bars lying in a plane (decision 928), as 2D bars in it; those bent in 3D cannot be written as BF2D (FreeIn3d).
        foreach (var e in FreeBars.Of(m).Where(e => !e.Bool("excludeSchedule")))
        {
            FreeBarShape shape;
            try { shape = FreeBars.ShapeOf(m, e); } catch (CommandException) { continue; }
            if (FreeBars.Flat(e, shape) is { } flat) o.Add((RebarMarks.TextOf(st, e), Rebars.Mark(e), flat, FreeBars.Offsets(e, shape).Count, e));
        }
        return [.. o.GroupBy(x => x.Mark).OrderBy(g => new string([.. g.Key.Where(c => !char.IsDigit(c))]), StringComparer.Ordinal).ThenBy(g => g.First().No).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (g.Key, g.First().Spec, g.Sum(x => x.Count), g.First().First))];
    }

    /// <summary>
    /// The free bars bent in 3D (decision 928): what BF2D cannot hold, scheduled with their nominal length and no dimensions, one row
    /// a mark as the planar ones (decision 3464: a bridge's 54 marks were 233 rows, a row for each set bent in 3D). A mark whose
    /// bars come in several diameters or lengths writes a row for each, lettered (12a, 12b…) as a set's lengths are; the count summed.
    /// </summary>
    static List<(string Mark, double Diameter, int Count, double Length, double Kg)> FreeIn3d(IModelView m) => FreeIn3d(m, out _);

    static List<(string Mark, double Diameter, int Count, double Length, double Kg)> FreeIn3d(IModelView m, out int bars)
    {
        var st = RebarSettings.Of(m);
        var each = new List<(string Mark, int No, double Diameter, int Count, double Length, double Kg)>();
        foreach (var e in FreeBars.Of(m).Where(e => !e.Bool("excludeSchedule")))
        {
            FreeBarShape shape;
            try { shape = FreeBars.ShapeOf(m, e); } catch (CommandException) { continue; }
            if (!shape.Planar) each.Add((RebarMarks.TextOf(st, e), Rebars.Mark(e), e.NumOrNull("diameter") ?? 0.012, FreeBars.Offsets(e, shape).Count, shape.NominalLength, FreeBars.MassPerMetre(e)));
        }
        bars = each.Count;
        var o = new List<(string, double, int, double, double)>();
        foreach (var g in each.GroupBy(x => x.Mark).OrderBy(g => new string([.. g.Key.Where(c => !char.IsDigit(c))]), StringComparer.Ordinal).ThenBy(g => g.First().No).ThenBy(g => g.Key, StringComparer.Ordinal))
        {
            // Within a mark, its bars by diameter and length to the millimetre (and mass per metre: a strand's own).
            var kinds = g.GroupBy(x => (Math.Round(x.Diameter * 1000, 1), Math.Round(x.Length, 3), Math.Round(x.Kg, 4))).OrderBy(k => k.Key.Item2).ThenBy(k => k.Key.Item1).ToList();
            for (var i = 0; i < kinds.Count; i++)
            {
                var k = kinds[i];
                o.Add((kinds.Count > 1 ? g.Key + (char)('a' + Math.Min(i, 25)) : g.Key, k.First().Diameter, k.Sum(x => x.Count), k.First().Length, k.First().Kg));
            }
        }
        return o;
    }

    static string CodeOf(RebarSpec s, Entity e) =>
        FreeBars.Is(e) ? FreeBars.CodeOf(e) : e.Attrs["shapeDef"] is JsonObject d ? $"{(string?)d["standard"]} {(string?)d["code"]}".Trim() : s.Shape;

    public static void Register(IModuleRegistry r)
    {
        // The bending schedule by the standard: mark, Ø, shape code, A…, count, length, total, mass, one row a mark.
        r.Query("bendingSchedule", (q, _) =>
        {
            var marks = Marks(q.Model, q.Geometry);
            var n = RebarSettings.Of(q.Model).Notation;
            string H(string key) => n.Format(key, _ => null);
            var most = marks.Count == 0 ? 0 : marks.Max(x => RebarShapeData.Dims(x.Spec).Count);
            var dims = Enumerable.Range(0, Math.Min(most, 8)).Select(i => ((char)('A' + i)).ToString()).ToList();
            var rows = new JsonArray();
            foreach (var (mark, s, count, first) in marks)
            {
                var d = RebarShapeData.Dims(s);
                var len = RebarShapes.Length(s);
                var row = new JsonArray((JsonNode)mark, (JsonNode)Math.Round(s.Diameter * 1000), (JsonNode)CodeOf(s, first));
                for (var i = 0; i < dims.Count; i++) row.Add((JsonNode?)(i < d.Count ? d[i].Mm : null));
                var kg = FreeBars.Is(first) ? FreeBars.MassPerMetre(first) : RebarShapes.MassPerMetre(s.Diameter);
                row.Add((JsonNode)count); row.Add((JsonNode)Math.Round(len, 3)); row.Add((JsonNode)Math.Round(len * count, 3)); row.Add((JsonNode)Math.Round(len * count * kg, 2));
                rows.Add((JsonNode)row);
            }
            foreach (var (mark, dia, count, len, kg) in FreeIn3d(q.Model))
            {
                var row = new JsonArray((JsonNode)mark, (JsonNode)Math.Round(dia * 1000), (JsonNode)"free");
                for (var i = 0; i < dims.Count; i++) row.Add((JsonNode?)null);
                row.Add((JsonNode)count); row.Add((JsonNode)Math.Round(len, 3)); row.Add((JsonNode)Math.Round(len * count, 3)); row.Add((JsonNode)Math.Round(len * count * kg, 2));
                rows.Add((JsonNode)row);
            }
            return new JsonObject
            {
                ["columns"] = new JsonArray(new[] { H("heading.mark"), H("heading.diameter"), H("heading.shape") }.Concat(dims.Select(x => x + " (mm)")).Concat([H("heading.count"), H("heading.length"), H("heading.total"), H("heading.mass")]).Select(c => (JsonNode)c).ToArray()),
                ["rows"] = rows,
            };
        });

        // The marks as a BVBS file (.abs): a BF2D record a mark; the plan its first bar's view, the index given.
        r.Query("exportBvbs", (q, a) =>
        {
            var m = q.Model;
            var project = Spatial.Project(m)?.Name ?? "";
            var sb = new StringBuilder();
            var count = 0;
            foreach (var (mark, s, n, first) in Marks(m, q.Geometry))
            {
                var plan = Views.Find(m, first.Str("viewId") ?? "")?.Name ?? (first.Str("host") is { } h ? Spatial.StoreyOf(m, h)?.Name : null) ?? "";
                sb.Append(Record(project, (string?)a["plan"] ?? plan, (string?)a["index"] ?? "", mark, s, n, first.Str("steel") ?? RebarShapes.DefaultSteel)).Append("\r\n");
                count++;
            }
            var laid = TypeStirrups.Entries(m).Count() + ColumnBars.Entries(m).Count() + PileBars.Entries(m).Count();
            FreeIn3d(m, out var in3d);
            if (count == 0) throw new CommandException(laid > 0 ? "Only bars laid by types: they have no drawn shape to write." : in3d > 0 ? "Only bars bent in 3D: BF2D cannot hold them." : "There are no bars to write.");
            var result = new JsonObject { ["text"] = sb.ToString(), ["file"] = (Clean(project) is { Length: > 0 } p ? p : "bars") + ".abs", ["records"] = count, ["leftOut"] = laid };
            // Free bars bent in 3D (decision 928): not in the file, said so.
            if (in3d > 0) result["leftOut3d"] = in3d;
            return result;
        });
    }
}
