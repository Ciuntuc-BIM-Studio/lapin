using System.Globalization;
using System.Text.RegularExpressions;

namespace Lapin.Civil;

/// <summary>
/// An Esri ASCII grid (.asc, forum topic 645): the plain-text elevation raster Spain's IGN (MDT05, MDT25), national mapping
/// agencies and GIS programs export, read after its published description (Esri, "Esri ASCII raster format"), no library.
/// A header of keywords, any case, one a line: <c>ncols</c>, <c>nrows</c>, <c>xllcorner</c> or <c>xllcenter</c>,
/// <c>yllcorner</c> or <c>yllcenter</c>, <c>cellsize</c> (or GDAL's <c>dx</c> and <c>dy</c> for cells that are not square),
/// optionally <c>NODATA_value</c>; then <c>nrows</c> rows of <c>ncols</c> heights from the north row down, separated by
/// spaces or line breaks (a decimal point; a comma read as one when the file uses no comma between values). Its system is
/// not in the file: a <c>.prj</c> beside it (<see cref="CrsOfPrj"/>), the caller's, or the project's (<see cref="GeoImport.Assess"/>).
/// </summary>
public static class AscGrid
{
    /// <summary>Whether a text starts as an Esri ASCII grid (its first keyword ncols or nrows).</summary>
    public static bool Looks(string text) => Regex.IsMatch(text.TrimStart(), @"^(ncols|nrows)\s", RegexOptions.IgnoreCase);

    /// <summary>The grid as an <see cref="ElevationGrid"/>, nodata as NaN; <see cref="FormatException"/> saying what is wrong.</summary>
    public static ElevationGrid Read(string text, string? crs = null)
    {
        var header = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var pos = 0;
        // The header: keyword and value pairs, a line each, until a line starts with a number.
        while (pos < text.Length)
        {
            var end = text.IndexOf('\n', pos);
            if (end < 0) end = text.Length;
            var line = text[pos..end].Trim();
            if (line.Length == 0) { pos = end + 1; continue; }
            if (!char.IsLetter(line[0])) break;
            var parts = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !TryNumber(parts[1], out var v)) throw new FormatException($"The grid's header line \"{line}\" has no number.");
            header[parts[0]] = v;
            pos = end + 1;
        }
        double Need(params string[] keys)
        {
            foreach (var k in keys) if (header.TryGetValue(k, out var v)) return v;
            throw new FormatException($"The grid's header has no {keys[0]}.");
        }
        var cols = (int)Need("ncols");
        var rows = (int)Need("nrows");
        if (cols < 2 || rows < 2) throw new FormatException("An elevation grid needs at least 2 × 2 cells.");
        if ((long)cols * rows > 25_000_000) throw new FormatException($"The grid has {cols} × {rows} cells: at most 25 million are read (resample it first).");
        var dx = header.TryGetValue("cellsize", out var cs) ? cs : Need("dx", "cellsize");
        var dy = header.TryGetValue("cellsize", out var cs2) ? cs2 : Need("dy", "cellsize");
        if (dx <= 0 || dy <= 0) throw new FormatException("The grid's cell size must be positive.");
        // The lower-left corner of the lower-left cell, or that cell's centre.
        var centreX = header.ContainsKey("xllcenter");
        var centreY = header.ContainsKey("yllcenter");
        var xll = Need("xllcorner", "xllcenter");
        var yll = Need("yllcorner", "yllcenter");
        double? nodata = header.TryGetValue("nodata_value", out var nd) ? nd : null;
        var heights = new double[cols * rows];
        var body = text.AsSpan(pos);
        var i = 0;
        // The values: whitespace separated; a comma read as a decimal mark only when the file has no point.
        var comma = !body.Contains('.') && body.Contains(',');
        foreach (var token in Tokens(text, pos))
        {
            if (i >= heights.Length) break;
            var t = comma ? token.Replace(',', '.') : token;
            if (!TryNumber(t, out var h)) throw new FormatException($"The grid's value \"{token}\" (cell {i + 1}) is not a number.");
            heights[i++] = !double.IsFinite(h) || (nodata is { } n && Math.Abs(h - n) <= 1e-6 * Math.Max(1, Math.Abs(n))) ? double.NaN : h;
        }
        if (i < heights.Length) throw new FormatException($"The grid holds {i} values, not ncols × nrows = {heights.Length}.");
        // Pixel centre (col, row) → map: row 0 is the north row; the north-west cell's centre.
        var x0 = xll + (centreX ? 0 : dx / 2);
        var yTop = yll + (centreY ? 0 : dy / 2) + (rows - 1) * dy;
        return new ElevationGrid(cols, rows, heights, [dx, 0, 0, -dy, x0, yTop], crs);
    }

    static IEnumerable<string> Tokens(string text, int from)
    {
        var start = -1;
        for (var k = from; k <= text.Length; k++)
        {
            var white = k == text.Length || char.IsWhiteSpace(text[k]);
            if (!white && start < 0) start = k;
            else if (white && start >= 0) { yield return text[start..k]; start = -1; }
        }
    }

    static bool TryNumber(string s, out double v) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);

    /// <summary>
    /// The system a <c>.prj</c> (the WKT GIS programs write beside a grid or a shapefile) names, when Lapin knows it: its EPSG
    /// authority (the last AUTHORITY or ID of the text, the projected system's), else the ESRI names of a UTM zone on ETRS89,
    /// RDN2008 or WGS 84 (ETRS_1989_UTM_Zone_30N, RDN2008_UTM_Zone_32N); null otherwise.
    /// </summary>
    public static string? CrsOfPrj(string? wkt)
    {
        if (string.IsNullOrWhiteSpace(wkt)) return null;
        var ids = Regex.Matches(wkt, @"(?:AUTHORITY|ID)\[\s*""EPSG""\s*,\s*""?(\d{4,5})""?\s*\]", RegexOptions.IgnoreCase);
        // The outer system's code closes the text (WKT1) or opens it right after its name (WKT2 puts it last too).
        if (ids.Count > 0 && Lapin.Platform.GeoRef.Get($"EPSG:{ids[^1].Groups[1].Value}") is { } known) return known.Id;
        var utm = Regex.Match(wkt, @"(ETRS[_ ]?(?:19)?89|RDN[_ ]?2008|WGS[_ ]?(?:19)?84)[_ /]+UTM[_ ]zone[_ ](\d{1,2})([NS])", RegexOptions.IgnoreCase);
        if (utm.Success && int.TryParse(utm.Groups[2].Value, out var zone))
        {
            var south = utm.Groups[3].Value.Equals("S", StringComparison.OrdinalIgnoreCase);
            if (utm.Groups[1].Value.StartsWith("RDN", StringComparison.OrdinalIgnoreCase)) return south || zone is < 32 or > 34 ? null : $"EPSG:{7759 + zone}";
            var code = utm.Groups[1].Value.StartsWith("ETRS", StringComparison.OrdinalIgnoreCase) && !south ? 25800 + zone : (south ? 32700 : 32600) + zone;
            return Lapin.Platform.GeoRef.Get($"EPSG:{code}")?.Id;
        }
        return null;
    }
}
