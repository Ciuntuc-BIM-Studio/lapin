using System.Globalization;
using System.Text;

namespace Lapin.Drawing.Import;

/// <summary>
/// AutoCAD's line type files (<c>.lin</c>, its public format): a header <c>*NAME, description</c>, then a line <c>A, 12.7, -6.35, 0, -6.35</c>
/// — a dash (positive), a gap (negative), a dot (0) — in the file's unit (acadiso.lin: mm; acad.lin: inches). Complex types'
/// elements (forum topic 372, decision 1110): a text <c>["GAS",STANDARD,S=2.54,R=0.0,X=-2.54,Y=-1.27]</c> is kept (its height S,
/// its rotation R= relative, A= absolute, U= upright, its offsets X and Y, in the file's unit) at its place along the pattern;
/// the shapes of AutoCAD's own <c>ltypeshp.shx</c> are read as Lapin's: ZIG a zigzag and BAT batting (a run along the whole
/// line, AutoCAD's ZIGZAG and BATTING types), BOX a box, CIRC1 a circle, TRACK1 a tick. Any other shape is left out (its type
/// keeps its dashes, the shape read as the gap around it) and named in <see cref="Read.Unknown"/>. Written back the same way
/// (<see cref="Write"/>).
/// </summary>
public static class LinFile
{
    /// <summary>
    /// A line type read: its name, description, dashes on paper (mm: dash, gap, dash…; a dot 0.1 mm; none under a run or with
    /// marks along a solid line), whether it had elements, the ones kept (<see cref="LineElement"/>), the marks' repeat when it
    /// has no dashes, and the shapes left out.
    /// </summary>
    public sealed record Read(string Name, string? Description, double[] Dashes, bool Complex)
    {
        public IReadOnlyList<LineElement>? Elements { get; init; }
        public double? Repeat { get; init; }
        public IReadOnlyList<string> Unknown { get; init; } = [];

        public LineTypeDef Def(string name) => new(name, name, Dashes, Description) { Elements = Elements, Repeat = Elements != null ? Repeat : null };
    }

    public const double Dot = 0.1;

    /// <summary>AutoCAD's ltypeshp.shx shapes Lapin draws as its own: the shape's name and Lapin's element.</summary>
    public static readonly IReadOnlyDictionary<string, string> Shapes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["ZIG"] = "zigzag", ["BAT"] = "batting", ["BOX"] = "box", ["CIRC1"] = "circle", ["TRACK1"] = "tick",
    };

    /// <summary>One bracketed element as the file gives it: a text (quoted) or a shape, its style or shape file, its S, rotation, X and Y.</summary>
    sealed record Raw(string? Text, string? Shape, double Scale, double Rotation, string Rotate, double X, double Y);

    static Raw? ReadElement(string part)
    {
        var inner = part.Trim().TrimStart('[').TrimEnd(']');
        var fields = new List<string>();
        var quoted = false;
        var cur = new StringBuilder();
        foreach (var ch in inner)
        {
            if (ch == '"') quoted = !quoted;
            if (ch == ',' && !quoted) { fields.Add(cur.ToString().Trim()); cur.Clear(); continue; }
            cur.Append(ch);
        }
        fields.Add(cur.ToString().Trim());
        if (fields.Count == 0 || fields[0].Length == 0) return null;
        string? text = null, shape = null;
        if (fields[0].StartsWith('"')) text = fields[0].Trim('"');
        else shape = fields[0];
        double scale = 1, rotation = 0, x = 0, y = 0;
        var rotate = "relative";
        foreach (var f in fields.Skip(2))
        {
            var eq = f.IndexOf('=');
            if (eq <= 0) continue;
            var key = f[..eq].Trim().ToUpperInvariant();
            var val = f[(eq + 1)..].Trim();
            // A rotation may be given in degrees (the default), radians (r) or grads (g).
            var unit = val.EndsWith('r') || val.EndsWith('R') ? 180 / Math.PI : val.EndsWith('g') || val.EndsWith('G') ? 0.9 : 1;
            if (unit != 1 || val.EndsWith('d') || val.EndsWith('D')) val = val[..^1];
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) continue;
            switch (key)
            {
                case "S": scale = v; break;
                case "X": x = v; break;
                case "Y": y = v; break;
                case "R": rotation = v * unit; rotate = "relative"; break;
                case "A": rotation = v * unit; rotate = "absolute"; break;
                case "U": rotation = v * unit; rotate = "upright"; break;
            }
        }
        return new Raw(text, shape, scale, rotation, rotate, x, y);
    }

    /// <summary>The line types of a file, <paramref name="mmPerUnit"/> mm a file unit (1 for acadiso.lin, 25.4 for acad.lin); what cannot be read is listed in <paramref name="skipped"/>.</summary>
    public static List<Read> Parse(string text, double mmPerUnit, List<string>? skipped = null)
    {
        var o = new List<Read>();
        string? name = null, description = null;
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";;", StringComparison.Ordinal)) continue;
            if (line.StartsWith('*'))
            {
                var comma = line.IndexOf(',');
                name = (comma > 0 ? line[1..comma] : line[1..]).Trim();
                description = comma > 0 ? line[(comma + 1)..].Trim() : null;
                if (description is { Length: 0 }) description = null;
                continue;
            }
            if (name == null || !line.StartsWith("A", StringComparison.OrdinalIgnoreCase)) continue;
            var values = new List<double>();
            var placed = new List<(double At, Raw E)>();
            // The elements after "A,": numbers, or bracketed text/shape elements.
            var body = line[1..].TrimStart().TrimStart(',');
            var parts = new List<string>();
            var depth = 0;
            var quoted = false;
            var cur = new StringBuilder();
            foreach (var ch in body)
            {
                if (ch == '"') quoted = !quoted;
                if (!quoted && ch == '[') depth++;
                if (!quoted && ch == ']') depth--;
                if (ch == ',' && depth == 0 && !quoted) { parts.Add(cur.ToString().Trim()); cur.Clear(); continue; }
                cur.Append(ch);
            }
            if (cur.Length > 0) parts.Add(cur.ToString().Trim());
            var pos = 0.0;
            foreach (var part in parts)
            {
                if (part.StartsWith('['))
                {
                    if (ReadElement(part) is { } e) placed.Add((pos, e));
                    continue;
                }
                if (double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var v))
                {
                    values.Add(v * mmPerUnit);
                    pos += Math.Abs(v) * mmPerUnit;
                }
            }
            var (dashes, shift) = Pattern(values);
            var total = values.Sum(Math.Abs);
            var (elements, unknown) = Elements(placed, total, mmPerUnit);
            if (elements != null && elements.Any(e => e.IsRun()))
            {
                o.Add(new Read(name, description, [], true) { Elements = elements, Unknown = unknown });
            }
            else if (elements != null)
            {
                // The marks where the file puts them, along the pattern as Lapin starts it (a leading gap moved to its end).
                var period = dashes?.Sum() ?? total;
                var marks = elements.Select(e => period > 0 ? e with { At = Math.Round(((e.At - shift) % period + period) % period, 4) } : e).ToList();
                o.Add(new Read(name, description, dashes ?? [], true) { Elements = marks, Repeat = dashes == null && total > 0 ? Math.Round(total, 4) : null, Unknown = unknown });
            }
            else if (dashes == null) skipped?.Add(name);
            else o.Add(new Read(name, description, dashes, placed.Count > 0) { Unknown = unknown });
            name = null;
        }
        return o;
    }

    /// <summary>
    /// The elements Lapin keeps of those placed along a pattern <paramref name="total"/> mm long (positions in mm): texts and the
    /// marks of ltypeshp.shx; a ZIG or a BAT makes the type a run (a zigzag of a cycle per ZIG and the ZIG's height across; batting
    /// the pattern's length across). Null when none is kept; the shapes left out by name.
    /// </summary>
    static (List<LineElement>? Elements, List<string> Unknown) Elements(List<(double At, Raw E)> placed, double total, double unit)
    {
        var unknown = new List<string>();
        var o = new List<LineElement>();
        var zigs = placed.Where(p => p.E.Shape is { } s && s.Equals("ZIG", StringComparison.OrdinalIgnoreCase)).ToList();
        var bats = placed.Where(p => p.E.Shape is { } s && s.Equals("BAT", StringComparison.OrdinalIgnoreCase)).ToList();
        if (bats.Count > 0) o.Add(new LineElement("batting", Size: Math.Round(Math.Clamp(total, 0.5, LineElement.MaxSize), 3)));
        else if (zigs.Count > 0)
            o.Add(new LineElement("zigzag", Size: Math.Round(Math.Clamp(Math.Abs(zigs[0].E.Scale) * unit, 0.1, LineElement.MaxSize), 4), Length: Math.Round(Math.Clamp(total / zigs.Count, 0.1, LineElement.MaxLength), 3)));
        foreach (var (at, e) in placed)
        {
            if (e.Text != null)
            {
                if (e.Text.Trim().Length == 0) continue;
                o.Add(new LineElement("text", Math.Round(at, 4), Math.Round(Math.Clamp(Math.Abs(e.Scale) * unit, 0.1, LineElement.MaxSize), 4), null,
                    e.Text.Length > LineElement.MaxText ? e.Text[..LineElement.MaxText] : e.Text, Math.Round(e.X * unit, 4), Math.Round(e.Y * unit, 4), Math.Round(e.Rotation, 4), e.Rotate));
                continue;
            }
            if (!Shapes.TryGetValue(e.Shape!, out var kind)) { if (!unknown.Contains(e.Shape!)) unknown.Add(e.Shape!); continue; }
            if (kind is "zigzag" or "batting") continue;
            o.Add(new LineElement(kind, Math.Round(at, 4), Math.Round(Math.Clamp(Math.Abs(e.Scale) * unit, 0.1, LineElement.MaxSize), 4), null, null,
                Math.Round(e.X * unit, 4), Math.Round(e.Y * unit, 4), Math.Round(e.Rotation, 4), e.Rotate));
        }
        return (o.Count > 0 ? [.. o.Take(LineElement.MaxElements)] : null, unknown);
    }

    /// <summary>
    /// A .lin pattern (dash +, gap −, dot 0) as Lapin's dashes: dash, gap, dash, gap…, starting with a dash, alike neighbours joined,
    /// a dot a short dash; null when it has no dash or no gap (a continuous line is Lapin's own).
    /// </summary>
    public static double[]? Dashes(IReadOnlyList<double> values) => Pattern(values).Dashes;

    /// <summary>The dashes (<see cref="Dashes(IReadOnlyList{double})"/>) and how far along the file's pattern Lapin's starts (a leading gap moved to the end: its length; a trailing dash joined to the first: minus its length).</summary>
    static (double[]? Dashes, double Shift) Pattern(IReadOnlyList<double> values)
    {
        var runs = new List<(bool Dash, double Length)>();
        foreach (var v in values)
        {
            var (dash, length) = v >= 0 ? (true, Math.Max(v, Dot)) : (false, -v);
            if (length <= 0) continue;
            if (runs.Count > 0 && runs[^1].Dash == dash) runs[^1] = (dash, runs[^1].Length + length);
            else runs.Add((dash, length));
        }
        if (runs.Count < 2 || runs.All(r => r.Dash) || runs.All(r => !r.Dash)) return (null, 0);
        var shift = 0.0;
        // Start with a dash: a leading gap goes to the end (joined with a trailing one).
        if (!runs[0].Dash) { var g = runs[0]; shift = g.Length; runs.RemoveAt(0); if (!runs[^1].Dash) runs[^1] = (false, runs[^1].Length + g.Length); else runs.Add(g); }
        // End with a gap: a trailing dash joins the leading one.
        if (runs[^1].Dash) { shift = -runs[^1].Length; runs[0] = (true, runs[0].Length + runs[^1].Length); runs.RemoveAt(runs.Count - 1); }
        if (runs.Count < 2) return (null, 0);
        return ([.. runs.Select(r => Math.Round(Math.Min(r.Length, 99.9), 4))], shift);
    }

    /// <summary>Line types of dashes alone as a .lin file in mm (acadiso's unit): each its header and its pattern.</summary>
    public static string Write(IEnumerable<(string Name, string? Description, double[] Dashes)> types) =>
        Write(types.Select(t => new LineTypeDef(t.Name, t.Name, t.Dashes, t.Description)));

    static string N(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>
    /// Line types as a .lin file in mm (acadiso's unit). A complex one in AutoCAD's complex syntax: its texts as text elements in
    /// the STANDARD style; its marks and runs as the nearest shape of AutoCAD's own ltypeshp.shx (a zigzag or a wave: ZIG, batting:
    /// BAT, a box: BOX, a circle: CIRC1, a tick or a cross: TRACK1), which every AutoCAD has; a waterproofing band, which AutoCAD has
    /// no shape for, as dashes of its filled half (noted in a comment).
    /// </summary>
    public static string Write(IEnumerable<LineTypeDef> types)
    {
        var sb = new StringBuilder();
        sb.AppendLine(";; Line types written by Lapin (mm)");
        foreach (var l in types)
        {
            var run = l.Elements?.FirstOrDefault(e => e.IsRun());
            if (run?.Kind == "band") sb.AppendLine($";; {l.Name}: a waterproofing band in Lapin; AutoCAD has no band shape, written as dashes");
            if (run?.Kind == "wave") sb.AppendLine($";; {l.Name}: a wave in Lapin; written with AutoCAD's ZIG shape, its nearest");
            sb.Append('*').Append(l.Name).Append(',').AppendLine(l.Description ?? l.Name);
            sb.Append("A,").AppendLine(Body(l, run));
        }
        return sb.ToString();
    }

    static string Body(LineTypeDef l, LineElement? run)
    {
        if (run != null)
        {
            switch (run.Kind)
            {
                case "zigzag" or "wave":
                {
                    var q = run.CycleMm() / 2;
                    var s = N(run.Size);
                    return $".0001,-{N(q)},[ZIG,ltypeshp.shx,x=-{N(q)},s={s}],-{N(2 * q)},[ZIG,ltypeshp.shx,r=180,x={N(q)},s={s}],-{N(q)}";
                }
                case "batting":
                {
                    var q = run.Size / 4;
                    return $".0001,-{N(q)},[BAT,ltypeshp.shx,x=-{N(q)},s=-{N(q)}],-{N(2 * q)},[BAT,ltypeshp.shx,r=180,x={N(q)},s={N(q)}],-{N(q)}";
                }
                default:
                {
                    var h = run.CycleMm() / 2;
                    return $"{N(h)},-{N(h)}";
                }
            }
        }
        // The pattern as signed runs (dash +, gap −); a solid line with marks: one dash of the marks' repeat.
        var runs = l.Dashes.Length >= 2 ? l.Dashes.Select((d, i) => i % 2 == 0 ? d : -d).ToList() : [LinePatterns.RepeatMm(l)];
        var items = new List<string>();
        var marks = (l.Elements ?? []).Where(e => !e.IsRun()).OrderBy(e => e.At).ToList();
        var pos = 0.0;
        var k = 0;
        foreach (var r in runs)
        {
            var len = Math.Abs(r);
            var sign = Math.Sign(r) >= 0 ? 1 : -1;
            var done = 0.0;
            // Each mark that falls in this run: the run cut there, the mark between its two parts.
            while (k < marks.Count && marks[k].At < pos + len - 1e-9)
            {
                var cut = Math.Max(0, marks[k].At - pos - done);
                if (cut > 1e-9) { items.Add(N(sign * cut)); done += cut; }
                items.Add(Element(marks[k]));
                k++;
            }
            if (len - done > 1e-9 || done == 0) items.Add(N(sign * (len - done)));
            pos += len;
        }
        // A mark at the very end of the pattern (or past it) goes last.
        for (; k < marks.Count; k++) items.Add(Element(marks[k]));
        return string.Join(",", items);
    }

    static string Element(LineElement e)
    {
        var rot = e.Rotate switch { "absolute" => "A", "upright" => "U", _ => "R" };
        var tail = $"S={N(e.Size)},{rot}={N(e.Rotation)},X={N(e.X)},Y={N(e.Y)}";
        if (e.Kind == "text") return $"[\"{(e.Text ?? "").Replace("\"", "")}\",STANDARD,{tail}]";
        var shape = e.Kind switch { "box" => "BOX", "circle" => "CIRC1", _ => "TRACK1" };
        return $"[{shape},ltypeshp.shx,{tail}]";
    }
}
