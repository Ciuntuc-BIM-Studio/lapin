using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a file's coordinates are read in, and whether that needs the user's word (forum topic 645): <c>local</c> (small
/// numbers with no system: kept as they are), <c>ok</c> (the file or the caller names a system Lapin knows, and its
/// coordinates land near the project), <c>unknown</c> (map-sized numbers in no named system: read in <see cref="From"/>, the
/// project's own system when it has one, else what the numbers or the project's place suggest), <c>inconsistent</c> (read so,
/// they land farther than <see cref="GeoChecks.FarKm"/> from the project's survey point: a wrong zone or system).
/// </summary>
public sealed record GeoCheck(string Status, string? FileCrs, string? From, string? Project, bool Tied, double? DistanceKm)
{
    public JsonObject ToJson() => new()
    {
        ["status"] = Status, ["fileCrs"] = FileCrs, ["from"] = From, ["fromName"] = GeoRef.Get(From)?.Name, ["project"] = Project,
        ["projectName"] = GeoRef.Get(Project)?.Name, ["tied"] = Tied, ["distanceKm"] = DistanceKm is { } d ? Math.Round(d, 1) : null,
    };

    /// <summary>Whether an import must be confirmed (<c>confirm: true</c>) before it places the file: its system unknown or not fitting.</summary>
    public bool NeedsConfirm => Status is "unknown" or "inconsistent";
}

/// <summary>
/// The check every georeferenced import makes before it places a file (forum topic 645): the Site tab's survey, GIS,
/// orthophoto and terrain imports (Lapin.Civil's GeoImport) and the drafting DXF import by the map's coordinates.
/// </summary>
public static class GeoChecks
{
    /// <summary>How far (km) from the project's survey point a file's coordinates may land before they are taken for a wrong system.</summary>
    public const double FarKm = 50;

    /// <summary>
    /// Where a file's coordinates (<paramref name="sample"/>) are read from, as <see cref="GeoCheck"/> says: the system named
    /// (<paramref name="crs"/>, the caller's or the file's) when Lapin knows it; else the project's own system (kept: forum topic
    /// 645), else the system the numbers look like (<see cref="GeoRef.Guess"/>; a UTM-looking guess, whose zone the numbers
    /// cannot tell, gives way to the zone of the project's place when it has one). Nothing is changed.
    /// </summary>
    public static GeoCheck Assess(IModelView m, string? crs, IReadOnlyList<(double X, double Y)> sample)
    {
        var project = Location.Crs(m);
        var tied = GeoRef.Georeferenced(m);
        var file = GeoRef.Get(crs)?.Id;
        if (sample.Count == 0 || (file == null && !GeoRef.LooksLikeMap(sample))) return new("local", file, null, project, tied, null);
        var (cx, cy) = (sample.Average(p => p.X), sample.Average(p => p.Y));
        // Read in `from`, how far the file's middle lands from the survey point (km); null when the project is not tied or it cannot be computed.
        double? Km(string? from)
        {
            if (!tied || from == null || Location.Survey(m) is not { } sv) return null;
            try
            {
                var to = project ?? from;
                var (e, n) = GeoRef.Get(from) != null && GeoRef.Get(to) != null ? GeoRef.Convert(from, to, cx, cy) : (cx, cy);
                return (GeoRef.ToPlan(m, e, n) - sv.At).Length / 1000;
            }
            catch (ArgumentException) { return null; }
        }
        if (file != null)
        {
            var km = Km(file);
            return new(km > FarKm ? "inconsistent" : "ok", file, file, project, tied, km);
        }
        var guess = GeoRef.Guess(sample);
        // A UTM zone guessed from the numbers alone is a guess of the zone too: the project's place says which (Spain's 30, not 35).
        if (guess is { } g && g.StartsWith("EPSG:326", StringComparison.Ordinal) && GeoRef.BasePlace(m) is { } place) guess = GeoRef.PlaceCrs(place.Lon, place.Lat);
        var candidates = new[] { project, guess }.Where(c => c != null && GeoRef.Get(c) != null).Distinct().ToList();
        if (tied)
        {
            foreach (var c in candidates)
                if (Km(c) is { } d && d <= FarKm) return new("unknown", null, c, project, tied, d);
            var first = candidates.FirstOrDefault() ?? project;
            return new("inconsistent", null, first, project, tied, Km(first));
        }
        return new("unknown", null, candidates.FirstOrDefault(), project, tied, null);
    }

    /// <summary>Whether a command's arguments confirm coordinates whose system is unknown or does not fit the project.</summary>
    public static bool Confirmed(JsonObject a) => a["confirm"] is JsonValue v && v.TryGetValue<bool>(out var c) && c;

    /// <summary>The refusal of an import whose coordinates need the user's word (<see cref="GeoCheck.NeedsConfirm"/>), saying why.</summary>
    public static CommandException Refusal(GeoCheck check) => check.Status == "inconsistent"
        ? new CommandException(check.DistanceKm is { } km
            ? $"Read in {GeoRef.Get(check.From)?.Name ?? check.From ?? "the project's system"}, the file's coordinates land {km:0} km from the project's survey point: name the file's coordinate system (crs), or confirm them (confirm: true)."
            : "The file's coordinates do not fit the project's coordinate system: name the file's system (crs), or confirm them (confirm: true).")
        : new CommandException($"The file names no coordinate system: confirm the one its coordinates are in ({GeoRef.Get(check.From)?.Name ?? check.From ?? "crs"}) with crs and confirm: true.");

    /// <summary>
    /// The similarity (a turn, a scale and a shift) nearest to converting <paramref name="from"/>'s coordinates to
    /// <paramref name="to"/>'s over a box (least squares on a 5 × 5 grid of its points), as x' = A x + B y + Tx, y' = C x + D y + Ty,
    /// and the largest distance (m) it is off at those points. A drawing of lines, arcs and circles is carried whole only by a
    /// similarity (circles stay circles); between conformal systems (UTM zones, Stereo 70, Lambert-93) that is what the
    /// conversion is locally, exact to millimetres over a site's few kilometres.
    /// </summary>
    public static ((double A, double B, double C, double D, double Tx, double Ty) Map, double Residual) LocalSimilarity(string from, string to, (double X, double Y) min, (double X, double Y) max)
    {
        var src = new List<(double X, double Y)>();
        var dst = new List<(double X, double Y)>();
        for (var i = 0; i < 5; i++)
            for (var j = 0; j < 5; j++)
            {
                var p = (min.X + (max.X - min.X) * i / 4, min.Y + (max.Y - min.Y) * j / 4);
                src.Add(p);
                dst.Add(GeoRef.Convert(from, to, p.Item1, p.Item2));
            }
        // Centred, so the sums stay exact at map coordinates' size.
        var (sx, sy) = (src.Average(p => p.X), src.Average(p => p.Y));
        var (dx, dy) = (dst.Average(p => p.X), dst.Average(p => p.Y));
        double spread = 0, along = 0, across = 0;
        for (var k = 0; k < src.Count; k++)
        {
            var (x, y) = (src[k].X - sx, src[k].Y - sy);
            var (u, v) = (dst[k].X - dx, dst[k].Y - dy);
            spread += x * x + y * y; along += u * x + v * y; across += v * x - u * y;
        }
        // u = s x − r y, v = r x + s y; a box of one point keeps the scale and turn of its centre (none: identity).
        var (s, r) = spread > 0 ? (along / spread, across / spread) : (1.0, 0.0);
        var map = (A: s, B: -r, C: r, D: s, Tx: dx - s * sx + r * sy, Ty: dy - r * sx - s * sy);
        var residual = 0.0;
        for (var k = 0; k < src.Count; k++)
        {
            var (x, y) = src[k];
            var (qx, qy) = (map.A * x + map.B * y + map.Tx, map.C * x + map.D * y + map.Ty);
            residual = Math.Max(residual, Math.Sqrt((qx - dst[k].X) * (qx - dst[k].X) + (qy - dst[k].Y) * (qy - dst[k].Y)));
        }
        return (map, residual);
    }
}
