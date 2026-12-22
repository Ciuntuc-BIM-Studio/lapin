using System.Globalization;
using System.Text.RegularExpressions;

namespace Lapin.Civil;

/// <summary>
/// A GNSS controller's raw file in the Carlson RW5 format (issue #293): the plain text that Carlson SurvCE/SurvPC, CHC LandStar and
/// others write for a job. Read for its stored grid coordinates, one point a record:
/// <c>GS,PN12,N 5000000.0000,E 600000.0000,EL100.0000,--spot height</c> (LandStar writes the same record behind <c>--</c>, as a
/// comment, beside the raw GPS one); <c>SP</c> records (a point stored or keyed in) the same way. The text after the last
/// <c>--</c> is the point's description: its code. A point stored again keeps its last record.
/// The statistics a controller writes after a point it averaged (<c>--Nor Avg: … SD: …</c>, <c>--Fixed Readings: 25 of 25</c>) are
/// read when there: a point's precision, to leave a poor shot out of the surface.
/// The header says the system (<c>UTM zone 32N</c> on WGS 84: EPSG:32632), whether a localization moved the grid, whether a geoid
/// gave the heights (none: they are ellipsoidal) and the unit (<c>MO,…,UN1</c>: metres; UN0 feet, UN2 US survey feet).
/// The format's public description: Carlson Software, "RW5 file format" (SurvCE/SurvPC reference manual, appendix).
/// </summary>
public static class Rw5
{
    /// <summary>A stored point: its name, grid easting, northing and elevation (m), its code and, when averaged, its precision.</summary>
    public sealed record Point(string Name, double E, double N, double Z, string Code, double? SigmaN, double? SigmaE, double? SigmaZ, int? Fixed, int? Readings)
    {
        /// <summary>The larger of the two plan standard deviations (m), when the file gave them.</summary>
        public double? SigmaH => SigmaN is { } n && SigmaE is { } e ? Math.Max(n, e) : SigmaN ?? SigmaE;

        /// <summary>Whether some of its readings were not fixed (a float solution), when the file said.</summary>
        public bool Float => Fixed is { } f && Readings is { } r && f < r;
    }

    /// <summary>
    /// A job: its points in file order (each name once), the system its grid is in when the header names a known one (null: not said,
    /// or moved by a localization), whether a geoid model gave the heights (false: ellipsoidal) and the job's name.
    /// </summary>
    public sealed record Job(string? Name, IReadOnlyList<Point> Points, string? Crs, bool Localized, bool? Geoid, string Unit);

    static readonly Regex Record = new(@"^(?:--)?(GS|SP),", RegexOptions.CultureInvariant);
    static readonly Regex Zone = new(@"UTM\s*zone\s*(\d{1,2})\s*([NS])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Stat = new(@"^--(Nor|Eas|Elv) Avg:\s*[-\d.]+\s+SD:\s*([\d.]+)", RegexOptions.CultureInvariant);
    static readonly Regex FixedRe = new(@"^--Fixed Readings:\s*(\d+)\s+of\s+(\d+)", RegexOptions.CultureInvariant);

    /// <summary>Whether a text reads as RW5: a job (JB) or mode (MO) record, then at least one stored point.</summary>
    public static bool Is(string text) =>
        text.TrimStart('\uFEFF').Split('\n').Take(40).Any(l => l.TrimStart().StartsWith("JB,", StringComparison.Ordinal) || l.TrimStart().StartsWith("MO,", StringComparison.Ordinal))
        && text.Split('\n').Any(l => Record.IsMatch(l.Trim()));

    /// <summary>Reads a job. Points in feet are given in metres. A record whose numbers do not read is skipped.</summary>
    public static Job Read(string text)
    {
        string? name = null, crs = null, unit = "m";
        var toMetres = 1.0;
        bool localized = false, wgs84 = false;
        bool? geoid = null;
        var order = new List<string>();
        var points = new Dictionary<string, Point>(StringComparer.Ordinal);
        string? last = null;
        // A byte-order mark before the first record, and Windows line ends, are not part of the records.
        foreach (var raw in text.TrimStart('\uFEFF').Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            if (line.StartsWith("JB,", StringComparison.Ordinal))
            {
                name = Field(line, "NM") is { Length: > 0 } nm ? nm : name;
                continue;
            }
            if (line.StartsWith("MO,", StringComparison.Ordinal))
            {
                // UN0: international feet; UN1: metres; UN2: US survey feet.
                (toMetres, unit) = Field(line, "UN")?.Split('.')[0] switch { "0" => (0.3048, "ft"), "2" => (1200.0 / 3937.0, "US ft"), _ => (1.0, "m") };
                continue;
            }
            // The system's lines: LandStar writes them bare ("User Defined: UTM WGS 84 UTM zone 32N"), others as comments.
            if (!Record.IsMatch(line) && points.Count == 0)
            {
                if (Zone.Match(line) is { Success: true } z && crs == null) crs = $"{z.Groups[1].Value}{char.ToUpperInvariant(z.Groups[2].Value[0])}";
                if (line.Contains("WGS 84", StringComparison.OrdinalIgnoreCase) || line.Contains("WGS84", StringComparison.OrdinalIgnoreCase)) wgs84 = true;
            }
            if (line.StartsWith("--", StringComparison.Ordinal) && !Record.IsMatch(line))
            {
                if (line.StartsWith("--Localization File:", StringComparison.OrdinalIgnoreCase)) localized |= !None(line);
                if (line.StartsWith("--Geoid Separation File:", StringComparison.OrdinalIgnoreCase)) geoid = !None(line);
                if (last != null && Stat.Match(line) is { Success: true } s && double.TryParse(s.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var sd))
                {
                    var p = points[last];
                    sd *= toMetres;
                    points[last] = s.Groups[1].Value switch { "Nor" => p with { SigmaN = sd }, "Eas" => p with { SigmaE = sd }, _ => p with { SigmaZ = sd } };
                }
                if (last != null && FixedRe.Match(line) is { Success: true } fx)
                    points[last] = points[last] with { Fixed = int.Parse(fx.Groups[1].Value, CultureInfo.InvariantCulture), Readings = int.Parse(fx.Groups[2].Value, CultureInfo.InvariantCulture) };
                continue;
            }
            if (Record.IsMatch(line))
            {
                var body = line.StartsWith("--", StringComparison.Ordinal) ? line[2..] : line;
                // The description: after the record's own "--" (the line's leading one gone).
                var cut = body.IndexOf("--", StringComparison.Ordinal);
                var code = cut >= 0 ? body[(cut + 2)..].Trim() : "";
                var fields = cut >= 0 ? body[..cut] : body;
                var pn = Field(fields, "PN");
                if (pn is not { Length: > 0 } || Num(fields, "N") is not { } n || Num(fields, "E") is not { } e || Num(fields, "EL") is not { } el) { last = null; continue; }
                if (!points.ContainsKey(pn)) order.Add(pn);
                points[pn] = new Point(pn, e * toMetres, n * toMetres, el * toMetres, code, null, null, null, null, null);
                last = pn;
                continue;
            }
            // Any other record (GPS, G0–G3, LS, BP…) closes nothing: the statistics after a GS still belong to it.
        }
        // A UTM zone on WGS 84, the grid not moved by a localization: a system Lapin knows (EPSG:326zz north, 327zz south).
        string? system = null;
        if (crs is { } zn && wgs84 && !localized && int.TryParse(zn[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var zone) && zone is >= 1 and <= 60)
            system = $"EPSG:{(zn[^1] == 'N' ? 32600 : 32700) + zone}";
        return new Job(name, [.. order.Select(k => points[k])], system, localized, geoid, unit);
    }

    static bool None(string line)
    {
        var v = line[(line.IndexOf(':') + 1)..].Trim();
        return v.Length == 0 || v.Equals("None", StringComparison.OrdinalIgnoreCase) || v.Equals("Nessuno", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A record's field by its two-letter prefix (<c>PN12</c> → "12"), trimmed; null when absent.</summary>
    static string? Field(string line, string prefix)
    {
        foreach (var f in line.Split(','))
        {
            var t = f.Trim();
            if (t.StartsWith(prefix, StringComparison.Ordinal)) return t[prefix.Length..].Trim();
        }
        return null;
    }

    /// <summary>
    /// A record's number by its prefix, the prefix followed by the number alone (<c>N 5000000.0000</c> or <c>N5000000.0000</c>), so
    /// that <c>E</c> never reads <c>EL100.00</c>; null when absent or not a finite number.
    /// </summary>
    static double? Num(string line, string prefix)
    {
        foreach (var f in line.Split(','))
        {
            var t = f.Trim();
            if (!t.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (double.TryParse(t[prefix.Length..].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d)) return d;
        }
        return null;
    }
}
