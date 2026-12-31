using System.Globalization;
using System.Text.RegularExpressions;
using Lapin.Platform;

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
        /// <summary>The position its raw <c>GPS</c> record gives (degrees), when the file holds one beside the grid coordinates.</summary>
        public (double Lon, double Lat)? Gps { get; init; }

        /// <summary>The larger of the two plan standard deviations (m), when the file gave them.</summary>
        public double? SigmaH => SigmaN is { } n && SigmaE is { } e ? Math.Max(n, e) : SigmaN ?? SigmaE;

        /// <summary>Whether some of its readings were not fixed (a float solution), when the file said.</summary>
        public bool Float => Fixed is { } f && Readings is { } r && f < r;
    }

    /// <summary>
    /// A job: its points in file order (each name once), the system its grid is in when the header names a known one (null: not said,
    /// or moved by a localization), whether a geoid model gave the heights (false: ellipsoidal) and the job's name.
    /// </summary>
    public sealed record Job(string? Name, IReadOnlyList<Point> Points, string? Crs, bool Localized, bool? Geoid, string Unit)
    {
        /// <summary>The system as the header writes it, when it names one Lapin does not place by itself (another datum, a national
        /// grid, two systems in one file); null when it names none, or a known one.</summary>
        public string? SystemName { get; init; }

        /// <summary>Total-station shots (angles and distances) whose point has no stored coordinates: not computed, so not read.</summary>
        public int Unreduced { get; init; }

        /// <summary>The system the job can be placed on the map in: the one its grid is in, else the UTM zone (WGS 84) of its raw
        /// GPS positions when every point has one (a localized job); null when it can only be in local coordinates.</summary>
        public string? MapCrs => Crs ?? (Points.Count > 0 && Points.All(p => p.Gps != null)
            ? $"EPSG:{GeoRef.UtmCode(Points[0].Gps!.Value.Lon, Points[0].Gps!.Value.Lat)}" : null);
    }

    static readonly Regex Record = new(@"^(?:--)?(GS|SP),", RegexOptions.CultureInvariant);
    static readonly Regex Zone = new(@"UTM\s*zone\s*(\d{1,2})\s*([NS])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    // A line naming the system: the controller's own label, or a datum or grid by name. How the points were measured says nothing
    // about it: a GNSS job may be local, a total-station one may hang on control points of a national system.
    static readonly Regex Labelled = new(@"^(?:--)?\s*(?:User Defined|Coordinate System|Projection|Datum)\s*:\s*(.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex OtherDatum = new(@"\b(RDN\s*2008|ETR[SF]\s*\d*|ITRF\s*\d*|IGS\s*\d+|ED\s*50|NAD\s*\d+|Monte\s*Mario|Roma\s*(?:19)?40|Gauss|Boaga|Cassini|Bessel|Hayford|Pulkovo|Stereo)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex RdnName = new(@"\bRDN[\s_-]*2008\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex EtrsName = new(@"\bETRS[\s_-]*(?:19)?89\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Shot = new(@"^(SS|TR|FD|FR),", RegexOptions.CultureInvariant);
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
        bool localized = false, wgs84 = false, saysLocal = false;
        var systems = new List<string>();
        var shots = new HashSet<string>(StringComparer.Ordinal);
        var gps = new Dictionary<string, (double Lon, double Lat)>(StringComparer.Ordinal);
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
            // The system's lines: LandStar writes them bare ("User Defined: UTM WGS 84 UTM zone 32N"), others as comments, and again
            // at each session: a session in another system makes the file's system unsure, so none is taken for it.
            if ((points.Count == 0 || line.StartsWith("--", StringComparison.Ordinal) || Labelled.IsMatch(line)) && !Record.IsMatch(line) && !line.StartsWith("GPS,", StringComparison.Ordinal))
            {
                var label = Labelled.Match(line);
                var says = label.Success ? label.Groups[1].Value.Trim() : line.TrimStart('-').Trim();
                var zoned = Zone.Match(line);
                // One that says its coordinates are local is no system, and makes one named by another session unsure.
                var local = label.Success && says.StartsWith("Local", StringComparison.OrdinalIgnoreCase);
                saysLocal |= local;
                if (!local && ((label.Success && says.Length > 0 && !None(line))
                    || zoned.Success || (points.Count == 0 && line.StartsWith("--", StringComparison.Ordinal) && !line.Contains("File:", StringComparison.OrdinalIgnoreCase) && OtherDatum.IsMatch(line))
                    // After the first point a comment is a note, unless it is a datum's name and nothing else: a session in another one.
                    || (line.StartsWith("--", StringComparison.Ordinal) && (Only(EtrsName, says) || Only(RdnName, says)))))
                    if (!systems.Contains(says, StringComparer.OrdinalIgnoreCase)) systems.Add(says);
                if (points.Count == 0)
                {
                    if (zoned.Success && crs == null) crs = $"{zoned.Groups[1].Value}{char.ToUpperInvariant(zoned.Groups[2].Value[0])}";
                    if (line.Contains("WGS 84", StringComparison.OrdinalIgnoreCase) || line.Contains("WGS84", StringComparison.OrdinalIgnoreCase)) wgs84 = true;
                }
            }
            if (line.StartsWith("GPS,", StringComparison.Ordinal) && Field(line.Split("--")[0], "PN") is { Length: > 0 } gp
                && Dms(line, "LA") is { } la && Dms(line, "LN") is { } ln && Math.Abs(la) <= 90 && Math.Abs(ln) <= 180) gps[gp] = (ln, la);
            if (Shot.IsMatch(line) && Field(line.Split("--")[0], "FP") is { Length: > 0 } fp) shots.Add(fp);
            if (line.StartsWith("--", StringComparison.Ordinal) && !Record.IsMatch(line))
            {
                if (line.StartsWith("--Localization File:", StringComparison.OrdinalIgnoreCase)) localized |= !None(line);
                // Grid coordinates scaled to the ground about a point are no longer the system's own.
                if (line.StartsWith("--Scale Point", StringComparison.OrdinalIgnoreCase)) localized |= !line.Contains("not used", StringComparison.OrdinalIgnoreCase);
                if (line.StartsWith("--Geoid Separation File:", StringComparison.OrdinalIgnoreCase)) geoid = !None(line);
                if (last != null && Stat.Match(line) is { Success: true } s && double.TryParse(s.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var sd))
                {
                    var p = points[last];
                    sd *= toMetres;
                    points[last] = s.Groups[1].Value switch { "Nor" => p with { SigmaN = sd }, "Eas" => p with { SigmaE = sd }, _ => p with { SigmaZ = sd } };
                }
                // Counts too long to read (a damaged file) are left unsaid rather than stopping the job.
                if (last != null && FixedRe.Match(line) is { Success: true } fx
                    && int.TryParse(fx.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var fixedN)
                    && int.TryParse(fx.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var readings))
                    points[last] = points[last] with { Fixed = fixedN, Readings = readings };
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
                // Its own raw position: the GPS record before it. One stored again without a new one keeps the old only when it has
                // not moved, never an earlier shot's position with a later one's height.
                var now = new Point(pn, e * toMetres, n * toMetres, el * toMetres, code, null, null, null, null, null);
                if (gps.Remove(pn, out var own)) now = now with { Gps = own };
                else if (points.TryGetValue(pn, out var was) && Math.Abs(was.E - now.E) < 0.001 && Math.Abs(was.N - now.N) < 0.001) now = now with { Gps = was.Gps };
                points[pn] = now;
                last = pn;
                continue;
            }
            // Any other record (GPS, G0–G3, LS, BP…) closes nothing: the statistics after a GS still belong to it.
        }
        // A UTM zone on WGS 84, the grid not moved by a localization: a system Lapin knows (EPSG:326zz north, 327zz south).
        // Every line that names a system must agree: another datum's zone ("GDA2020 / UTM zone 55S") is not WGS 84's.
        string? system = null;
        static string? ZoneOf(string t) => Zone.Match(t) is { Success: true } m ? $"{int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)}{char.ToUpperInvariant(m.Groups[2].Value[0])}" : null;
        // What is left of a line without its zone, "UTM" and "WGS 84" is another name ("GDA2020"): not WGS 84's, whatever it is.
        static bool OnlyWgs84(string t) => !Regex.Replace(Zone.Replace(t, " "), @"WGS[\s_-]*(?:19)?84|UTM|User Defined|Coordinate System|Projection|Datum", " ", RegexOptions.IgnoreCase).Any(char.IsLetterOrDigit);
        var oneSystem = !saysLocal && systems.All(OnlyWgs84) && systems.Select(ZoneOf).OfType<string>().Distinct().Count() <= 1;
        if (crs is { } zn && wgs84 && oneSystem && !localized && int.TryParse(zn[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var zone) && zone is >= 1 and <= 60)
            system = $"EPSG:{(zn[^1] == 'N' ? 32600 : 32700) + zone}";
        // The same zone on ETRS89, every line that names a system saying so: EPSG:25828–25838, over Europe; or on RDN2008, Italy's:
        // EPSG:7791–7793. One line on each is two systems, so none.
        if (system == null && crs is { } ez && ez[^1] == 'N' && !localized && !saysLocal && systems.Count > 0 && (systems.All(t => Only(EtrsName, t)) || systems.All(t => Only(RdnName, t)))
            && systems.Select(ZoneOf).OfType<string>().Distinct().Count() == 1 && int.TryParse(ez[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var euro))
            system = systems.All(t => RdnName.IsMatch(t)) ? euro is >= 32 and <= 34 ? $"EPSG:{7759 + euro}" : null : GeoRef.EtrsUtm(25800 + euro) ? $"EPSG:{25800 + euro}" : null;
        var all = order.Select(k => points[k]).ToList();
        // The file's own proof: a grid that is not where its raw GPS positions fall in the system it names is a local one, whatever
        // the header says (a base set on local coordinates). Datums differ by a metre or two at most; the middle difference counts.
        if (system != null)
        {
            var off = all.Where(p => p.Gps != null).Select(p =>
            {
                var (x, y) = GeoRef.FromWgs84(system, p.Gps!.Value.Lon, p.Gps.Value.Lat);
                return Math.Sqrt((x - p.E) * (x - p.E) + (y - p.N) * (y - p.N));
            }).Order().ToList();
            if (off.Count > 0 && off[off.Count / 2] > 5) { system = null; localized = true; }
        }
        return new Job(name, all, system, localized, geoid, unit)
        {
            SystemName = system == null && systems.Count > 0 ? string.Join("; ", systems) : null,
            Unreduced = shots.Count(n => !points.ContainsKey(n)),
        };
    }

    /// <summary>Whether a text names a datum and nothing but its zone: a system said, not a word in a note.</summary>
    static bool Only(Regex datum, string t) => datum.IsMatch(t) && !Regex.Replace(datum.Replace(Zone.Replace(t, " "), " "), @"UTM|User Defined|Coordinate System|Projection|Datum", " ", RegexOptions.IgnoreCase).Any(char.IsLetterOrDigit);

    /// <summary>An angle written <c>DD.MMSSsss</c> (45.0900000 is 45° 09′ 00″), in degrees.</summary>
    static double? Dms(string line, string prefix)
    {
        if (Field(line.Split("--")[0], prefix) is not { Length: > 0 } t || !decimal.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return null;
        var a = Math.Abs(v);
        var d = Math.Floor(a);
        var m = Math.Floor((a - d) * 100);
        var sec = ((a - d) * 100 - m) * 100;
        return m >= 60 || sec >= 60 ? null : (double)(Math.Sign(v) * (d + m / 60 + sec / 3600));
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
