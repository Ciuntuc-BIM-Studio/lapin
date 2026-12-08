using System.Globalization;

namespace Lapin.Platform;

/// <summary>The map projections Lapin computes itself (no PROJ library, no grid files).</summary>
public enum ProjectionKind { LongLat, TransverseMercator, ObliqueStereographic, LambertConic, Mercator }

/// <summary>
/// A coordinate reference system as Lapin computes it: the projection and its parameters (angles in degrees, lengths in
/// metres), the ellipsoid, and the datum's shift to WGS 84 as PROJ's <c>+towgs84</c> gives it (3 or 7 values: the
/// translations in metres, the rotations in arc seconds in the position vector convention, the scale in ppm). Without a
/// shift the geographic coordinates are taken as WGS 84's (as PROJ does for GRS 80 systems such as RGF93 or ETRS89).
/// <see cref="UtmZone"/> when it is written as <c>+proj=utm</c>.
/// </summary>
public sealed record CrsDef(ProjectionKind Kind, Ellipsoid Ellipsoid, string? EllipsoidCode, double Lat0, double Lon0, double K0,
    double X0, double Y0, double Lat1, double Lat2, double[]? ToWgs84, int? UtmZone = null, bool South = false)
{
    /// <summary>The datum shift as Lapin's Helmert (the coordinate frame convention): PROJ's rotations with their signs turned.</summary>
    public Helmert? Shift => ToWgs84 is { } p ? new Helmert(p[0], p[1], p[2], -p[3], -p[4], -p[5], p[6]) : null;

    /// <summary>The definition as a PROJ string, written the same way each time (the system's id when it is a custom one).</summary>
    public string Proj => ProjString.Write(this);

    /// <summary>The projection's name in words (as IFC's MapProjection and the interface say it).</summary>
    public string ProjectionName => Kind switch
    {
        ProjectionKind.LongLat => "Geographic",
        ProjectionKind.TransverseMercator => "Transverse Mercator",
        ProjectionKind.ObliqueStereographic => "Oblique Stereographic",
        ProjectionKind.LambertConic => Math.Abs(Lat1 - Lat2) < 1e-12 ? "Lambert Conic Conformal (1SP)" : "Lambert Conic Conformal (2SP)",
        _ => "Mercator",
    };
}

/// <summary>
/// The part of PROJ's string syntax (https://proj.org/en/stable/usage/projections.html) Lapin can compute: the projections
/// <c>tmerc</c>, <c>utm</c>, <c>sterea</c>, <c>lcc</c>, <c>merc</c> and <c>longlat</c>; the ellipsoid by <c>+ellps</c> (the
/// names in <see cref="Ellipsoids"/>), by <c>+a</c> with <c>+b</c>, <c>+rf</c> or <c>+f</c>, or a sphere by <c>+R</c>;
/// <c>+datum=WGS84</c>; <c>+towgs84</c> with 3 or 7 values; metres, east-north axes and Greenwich only. Anything else
/// (grid shift files, other projections, units or meridians, <c>+init</c>) is refused with a sentence saying why.
/// </summary>
public static class ProjString
{
    /// <summary>The ellipsoids known by name (PROJ's <c>+ellps</c> names).</summary>
    public static readonly IReadOnlyDictionary<string, Ellipsoid> Ellipsoids = new Dictionary<string, Ellipsoid>(StringComparer.OrdinalIgnoreCase)
    {
        ["WGS84"] = Ellipsoid.Wgs84,
        ["GRS80"] = Ellipsoid.Grs80,
        ["krass"] = Ellipsoid.Krassowsky,
        ["intl"] = new("International 1924", 6378388, 297),
        ["bessel"] = new("Bessel 1841", 6377397.155, 299.1528128),
        ["airy"] = new("Airy 1830", 6377563.396, 299.3249646),
        ["clrk66"] = FromAxes("Clarke 1866", 6378206.4, 6356583.8),
        ["clrk80ign"] = FromAxes("Clarke 1880 (IGN)", 6378249.2, 6356515),
        ["WGS72"] = new("WGS 72", 6378135, 298.26),
    };

    static Ellipsoid FromAxes(string name, double a, double b) => new(name, a, Math.Abs(a - b) < 1e-9 ? double.PositiveInfinity : a / (a - b));

    static readonly string[] Projections = ["tmerc", "utm", "sterea", "lcc", "merc", "longlat"];

    /// <summary>Keys taken and ignored: they change nothing Lapin computes.</summary>
    static readonly HashSet<string> Ignored = new(StringComparer.Ordinal) { "no_defs", "type", "wktext", "over" };

    /// <summary>Whether a text looks like a PROJ string (it starts with a <c>+</c> parameter).</summary>
    public static bool Looks(string? s) => s != null && s.TrimStart().StartsWith('+');

    /// <summary>A PROJ string read, or <see cref="ArgumentException"/> with a sentence saying what Lapin cannot compute.</summary>
    public static CrsDef Parse(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("The PROJ string is empty.");
        var p = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (!token.StartsWith('+') || token.Length < 2) throw new ArgumentException($"„{token}” is not a PROJ parameter: each one is written +name or +name=value.");
            var eq = token.IndexOf('=');
            var (key, value) = eq < 0 ? (token[1..], (string?)null) : (token[1..eq], token[(eq + 1)..]);
            if (p.ContainsKey(key)) throw new ArgumentException($"+{key} is given twice.");
            p[key] = value;
        }
        if (!p.TryGetValue("proj", out var proj) || proj == null) throw new ArgumentException("The PROJ string needs +proj (one of tmerc, utm, sterea, lcc, merc, longlat).");
        if (proj == "latlong" || proj == "lonlat" || proj == "latlon") proj = "longlat";
        if (!Projections.Contains(proj))
            throw new ArgumentException($"Lapin computes the projections tmerc, utm, sterea, lcc, merc and longlat; +proj={proj} is not one of them.");
        if (p.ContainsKey("init")) throw new ArgumentException("+init needs PROJ's database, which Lapin does not carry: write the system's parameters instead.");
        if (p.TryGetValue("nadgrids", out var grids) && grids != "@null")
            throw new ArgumentException($"+nadgrids={grids} needs PROJ's grid files, which Lapin does not carry: give the datum shift as +towgs84 (3 or 7 values).");
        foreach (var k in new[] { "geoidgrids", "geogrids", "pm", "lon_wrap", "axis", "units", "to_meter", "vunits" })
            if (p.TryGetValue(k, out var v) && !Allowed(k, v))
                throw new ArgumentException(k switch
                {
                    "units" or "to_meter" or "vunits" => $"Lapin works in metres: +{k}={v} is not computed.",
                    "axis" => $"Lapin takes eastings then northings (+axis=enu): +axis={v} is not computed.",
                    "pm" => $"Lapin counts longitudes from Greenwich: +pm={v} is not computed.",
                    _ => $"+{k} is not computed by Lapin.",
                });

        double Num(string key, double fallback)
        {
            if (!p.TryGetValue(key, out var s)) return fallback;
            if (s == null || !double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) || !double.IsFinite(d))
                throw new ArgumentException($"+{key} needs a number, not „{s}”.");
            return d;
        }

        // The ellipsoid and the datum.
        Ellipsoid? el = null; string? code = null; double[]? towgs = null;
        if (p.TryGetValue("datum", out var datum))
        {
            if (!string.Equals(datum, "WGS84", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"+datum={datum} needs PROJ's database: give its ellipsoid (+ellps) and its shift to WGS 84 (+towgs84) instead.");
            (el, code) = (Ellipsoid.Wgs84, "WGS84");
        }
        if (p.TryGetValue("ellps", out var ellps))
        {
            if (ellps == null || !Ellipsoids.TryGetValue(ellps, out var named))
                throw new ArgumentException($"+ellps={ellps} is not one Lapin knows ({string.Join(", ", Ellipsoids.Keys)}): give +a with +rf, +f or +b.");
            (el, code) = (named, Ellipsoids.Keys.First(k => string.Equals(k, ellps, StringComparison.OrdinalIgnoreCase)));
        }
        if (p.ContainsKey("R")) { var r = Num("R", 0); (el, code) = (new Ellipsoid("Sphere", r, double.PositiveInfinity), null); }
        if (p.ContainsKey("a"))
        {
            var a = Num("a", 0);
            if (p.ContainsKey("rf")) el = new Ellipsoid("Custom", a, Num("rf", 0));
            else if (p.ContainsKey("f")) { var f = Num("f", 0); el = new Ellipsoid("Custom", a, f == 0 ? double.PositiveInfinity : 1 / f); }
            else if (p.ContainsKey("b")) el = FromAxes("Custom", a, Num("b", 0));
            else throw new ArgumentException("+a needs +rf, +f or +b (or +R for a sphere).");
            code = null;
        }
        if (el == null) throw new ArgumentException("The PROJ string needs an ellipsoid: +ellps, +a with +rf, or +datum=WGS84.");
        if (el.A < 6.0e6 || el.A > 6.5e6 || !(el.InvF > 250)) throw new ArgumentException("The ellipsoid is not the Earth's (+a about 6 378 000 m, +rf about 298).");
        if (p.TryGetValue("towgs84", out var tw))
        {
            var parts = (tw ?? "").Split(',');
            if (parts.Length is not (3 or 7)) throw new ArgumentException("+towgs84 takes 3 values (dx, dy, dz in metres) or 7 (and rx, ry, rz in arc seconds, ds in ppm).");
            var vals = parts.Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && double.IsFinite(d) ? d
                : throw new ArgumentException($"+towgs84 needs numbers, not „{s}”.")).ToList();
            while (vals.Count < 7) vals.Add(0);
            towgs = [.. vals];
        }
        else if (code == "WGS84" && p.ContainsKey("datum")) towgs = null;

        foreach (var k in p.Keys)
            if (!Known(k)) throw new ArgumentException($"Lapin does not compute +{k}: the parameters it takes are +proj, +lat_0, +lon_0, +lat_1, +lat_2, +lat_ts, +k, +k_0, +x_0, +y_0, +zone, +south, +ellps, +a, +b, +rf, +f, +R, +datum=WGS84 and +towgs84.");

        var lat0 = Num("lat_0", 0); var lon0 = Num("lon_0", 0);
        var k0 = p.ContainsKey("k") ? Num("k", 1) : Num("k_0", 1);
        var (x0, y0) = (Num("x_0", 0), Num("y_0", 0));
        if (Math.Abs(lat0) > 90 || Math.Abs(lon0) > 180) throw new ArgumentException("+lat_0 is between -90 and 90, +lon_0 between -180 and 180.");
        if (!(k0 > 0)) throw new ArgumentException("The scale factor (+k) is more than 0.");
        switch (proj)
        {
            case "longlat":
                return new CrsDef(ProjectionKind.LongLat, el, code, 0, 0, 1, 0, 0, 0, 0, towgs);
            case "utm":
            {
                var zone = (int)Num("zone", 0);
                if (zone is < 1 or > 60) throw new ArgumentException("+proj=utm needs +zone between 1 and 60.");
                var south = p.ContainsKey("south");
                return new CrsDef(ProjectionKind.TransverseMercator, el, code, 0, zone * 6 - 183, 0.9996, 500000, south ? 10000000 : 0, 0, 0, towgs, zone, south);
            }
            case "tmerc":
                return new CrsDef(ProjectionKind.TransverseMercator, el, code, lat0, lon0, k0, x0, y0, 0, 0, towgs);
            case "sterea":
                return new CrsDef(ProjectionKind.ObliqueStereographic, el, code, lat0, lon0, k0, x0, y0, 0, 0, towgs);
            case "lcc":
            {
                if (!p.ContainsKey("lat_1")) throw new ArgumentException("+proj=lcc needs +lat_1 (and +lat_2 for two standard parallels).");
                var lat1 = Num("lat_1", 0); var lat2 = p.ContainsKey("lat_2") ? Num("lat_2", lat1) : lat1;
                if (Math.Abs(lat1 + lat2) < 1e-10) throw new ArgumentException("+lat_1 and +lat_2 cannot be on either side of the equator at the same distance.");
                return new CrsDef(ProjectionKind.LambertConic, el, code, p.ContainsKey("lat_0") ? lat0 : lat1, lon0, k0, x0, y0, lat1, lat2, towgs);
            }
            default: // merc: the scale on the equator, or the latitude of true scale
            {
                var k = k0;
                if (p.ContainsKey("lat_ts"))
                {
                    var ts = Num("lat_ts", 0) * Math.PI / 180;
                    var s = Math.Sin(ts);
                    k = Math.Cos(ts) / Math.Sqrt(1 - el.E2 * s * s);
                }
                return new CrsDef(ProjectionKind.Mercator, el, code, 0, lon0, k, x0, y0, 0, 0, towgs);
            }
        }

        static bool Allowed(string k, string? v) => k switch
        {
            "pm" => v is "greenwich" or "0",
            "axis" => v == "enu",
            "units" => v == "m",
            "to_meter" => v is "1" or "1.0",
            _ => false,
        };
        static bool Known(string k) => k is "proj" or "lat_0" or "lon_0" or "lat_1" or "lat_2" or "lat_ts" or "k" or "k_0" or "x_0" or "y_0" or "zone" or "south"
            or "ellps" or "a" or "b" or "rf" or "f" or "R" or "datum" or "towgs84" or "nadgrids" or "pm" or "axis" or "units" or "to_meter" || Ignored.Contains(k);
    }

    static string N(double v) => v.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>A definition as a PROJ string, in one order and one number format (so the same system always has the same id).</summary>
    public static string Write(CrsDef d)
    {
        var parts = new List<string>();
        switch (d.Kind)
        {
            case ProjectionKind.LongLat: parts.Add("+proj=longlat"); break;
            case ProjectionKind.TransverseMercator when d.UtmZone is { } z: parts.Add($"+proj=utm +zone={z}"); if (d.South) parts.Add("+south"); break;
            case ProjectionKind.TransverseMercator: parts.Add($"+proj=tmerc +lat_0={N(d.Lat0)} +lon_0={N(d.Lon0)} +k={N(d.K0)} +x_0={N(d.X0)} +y_0={N(d.Y0)}"); break;
            case ProjectionKind.ObliqueStereographic: parts.Add($"+proj=sterea +lat_0={N(d.Lat0)} +lon_0={N(d.Lon0)} +k={N(d.K0)} +x_0={N(d.X0)} +y_0={N(d.Y0)}"); break;
            case ProjectionKind.LambertConic: parts.Add($"+proj=lcc +lat_0={N(d.Lat0)} +lon_0={N(d.Lon0)} +lat_1={N(d.Lat1)} +lat_2={N(d.Lat2)} +k_0={N(d.K0)} +x_0={N(d.X0)} +y_0={N(d.Y0)}"); break;
            default: parts.Add($"+proj=merc +lon_0={N(d.Lon0)} +k={N(d.K0)} +x_0={N(d.X0)} +y_0={N(d.Y0)}"); break;
        }
        if (d.EllipsoidCode != null) parts.Add($"+ellps={d.EllipsoidCode}");
        else if (double.IsPositiveInfinity(d.Ellipsoid.InvF)) parts.Add($"+R={N(d.Ellipsoid.A)}");
        else parts.Add($"+a={N(d.Ellipsoid.A)} +rf={N(d.Ellipsoid.InvF)}");
        if (d.ToWgs84 is { } t) parts.Add("+towgs84=" + string.Join(",", t.Select(N)));
        parts.Add("+units=m +no_defs");
        return string.Join(" ", parts);
    }
}
