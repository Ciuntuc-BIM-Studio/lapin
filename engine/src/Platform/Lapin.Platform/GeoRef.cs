using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>An ellipsoid by its semi-major axis and inverse flattening.</summary>
public sealed record Ellipsoid(string Name, double A, double InvF)
{
    public double F => 1 / InvF;
    public double E2 => F * (2 - F);
    public double E => Math.Sqrt(E2);

    public static readonly Ellipsoid Wgs84 = new("WGS 84", 6378137, 298.257223563);
    public static readonly Ellipsoid Grs80 = new("GRS 1980", 6378137, 298.257222101);
    public static readonly Ellipsoid Krassowsky = new("Krassowsky 1940", 6378245, 298.3);

    /// <summary>Latitude and longitude (radians) and height to earth-centred cartesian coordinates.</summary>
    public (double X, double Y, double Z) ToCartesian(double lat, double lon, double h = 0)
    {
        var (s, c) = (Math.Sin(lat), Math.Cos(lat));
        var nu = A / Math.Sqrt(1 - E2 * s * s);
        return ((nu + h) * c * Math.Cos(lon), (nu + h) * c * Math.Sin(lon), (nu * (1 - E2) + h) * s);
    }

    /// <summary>Earth-centred cartesian coordinates to latitude, longitude (radians) and height.</summary>
    public (double Lat, double Lon, double H) FromCartesian(double x, double y, double z)
    {
        var p = Math.Sqrt(x * x + y * y);
        var lon = Math.Atan2(y, x);
        var lat = Math.Atan2(z, p * (1 - E2));
        double nu = A;
        for (var i = 0; i < 10; i++)
        {
            var s = Math.Sin(lat);
            nu = A / Math.Sqrt(1 - E2 * s * s);
            var next = Math.Atan2(z + E2 * nu * s, p);
            if (Math.Abs(next - lat) < 1e-14) { lat = next; break; }
            lat = next;
        }
        var h = p / Math.Cos(lat) - nu;
        return (lat, lon, h);
    }
}

/// <summary>
/// A seven-parameter Helmert transformation to WGS 84 in the coordinate frame
/// convention (EPSG method 1032): translations (m), rotations (arc seconds),
/// scale (ppm).
/// </summary>
public sealed record Helmert(double Tx, double Ty, double Tz, double Rx, double Ry, double Rz, double Ds)
{
    const double Sec = Math.PI / (180 * 3600);

    public (double X, double Y, double Z) Forward(double x, double y, double z)
    {
        var (rx, ry, rz, m) = (Rx * Sec, Ry * Sec, Rz * Sec, 1 + Ds * 1e-6);
        return (Tx + m * (x + rz * y - ry * z), Ty + m * (-rz * x + y + rx * z), Tz + m * (ry * x - rx * y + z));
    }

    /// <summary>From WGS 84 back: the forward one solved by a few fixed-point steps (the rotations are tiny).</summary>
    public (double X, double Y, double Z) Inverse(double x, double y, double z)
    {
        var (px, py, pz) = (x - Tx, y - Ty, z - Tz);
        var g = (X: px, Y: py, Z: pz);
        for (var i = 0; i < 4; i++)
        {
            var f = Forward(g.X, g.Y, g.Z);
            g = (g.X + (x - f.X), g.Y + (y - f.Y), g.Z + (z - f.Z));
        }
        return g;
    }
}

/// <summary>
/// A coordinate reference system Lapin reads and writes: one of its table (<see cref="GeoRef.Table"/>: geographic WGS 84,
/// Stereo 70, Lambert-93, the Greek Grid, Web Mercator; UTM on WGS 84 by its zone) or a custom one given by its PROJ string
/// (<see cref="Custom"/>: its <see cref="Id"/> is that string, its name the project's). <see cref="Proj"/>: its definition.
/// </summary>
public sealed record Crs(string Id, string Name, string Datum, string Projection, bool Geographic = false, string? Proj = null, bool Custom = false)
{
    public override string ToString() => $"{Id} {Name}";
}

/// <summary>A system of Lapin's table: its EPSG code, EPSG's name, its datum's and its projection's, and its PROJ definition (EPSG's parameters and the usual transformation to WGS 84).</summary>
public sealed record KnownCrs(int Code, string Name, string Datum, string Proj);

/// <summary>
/// Map projections and datum shifts, and the project's plan against its map:
/// the survey point ties a plan point to eastings and northings, the base
/// point's angle turns the plan to true north (as the IFC export's map conversion).
/// </summary>
public static class GeoRef
{
    public const string Wgs84 = "EPSG:4326", Stereo70 = "EPSG:3844", WebMercator = "EPSG:3857", Lambert93 = "EPSG:2154", GreekGrid = "EPSG:2100";

    /// <summary>
    /// The national grids and other systems Lapin knows by their EPSG code, each by its PROJ definition: no EPSG database
    /// ships with Lapin, so a code is known when it is here. Extendable: a grid is one row (its parameters and its usual
    /// shift to WGS 84 as epsg.io gives them, and a test against PROJ's numbers); <see cref="Offered"/> lists it in Location.
    /// UTM zones on WGS 84 (EPSG:32601–32660, 32701–32760) and on ETRS89 (EPSG:25828–25838, Europe's: Spain's 25829–25831,
    /// forum topic 645) are known by their code without a row, and so are Italy's on RDN2008 (EPSG:7791–7793, issue #293).
    /// </summary>
    public static readonly IReadOnlyList<KnownCrs> Table =
    [
        new(4326, "WGS 84", "WGS 84", "+proj=longlat +datum=WGS84 +no_defs"),
        // Pulkovo 1942(58) to WGS 84 for Romania (EPSG:15993, about 3 m).
        new(3844, "Pulkovo 1942(58) / Stereo 70", "Pulkovo 1942(58)",
            "+proj=sterea +lat_0=46 +lon_0=25 +k=0.99975 +x_0=500000 +y_0=500000 +ellps=krass +towgs84=2.329,-147.042,-92.08,-0.309,0.325,0.497,5.69 +units=m +no_defs"),
        // RGF93 is GRS 80 and WGS 84 to the centimetre: PROJ takes the longitude and latitude as they are.
        new(2154, "RGF93 v1 / Lambert-93", "RGF93 v1", "+proj=lcc +lat_0=46.5 +lon_0=3 +lat_1=49 +lat_2=44 +x_0=700000 +y_0=6600000 +ellps=GRS80 +units=m +no_defs"),
        // Greece's (forum topic 427): GGRS87 to WGS 84 by EPSG:1272, three translations, about 1–2 m.
        new(2100, "GGRS87 / Greek Grid", "Greek Geodetic Reference System 1987",
            "+proj=tmerc +lat_0=0 +lon_0=24 +k=0.9996 +x_0=500000 +y_0=0 +ellps=GRS80 +towgs84=-199.87,74.79,246.62,0,0,0,0 +units=m +no_defs"),
        new(3857, "WGS 84 / Pseudo-Mercator", "WGS 84", "+proj=merc +a=6378137 +b=6378137 +lat_ts=0 +lon_0=0 +x_0=0 +y_0=0 +k=1 +units=m +nadgrids=@null +wktext +no_defs"),
    ];

    /// <summary>The systems offered for a project.</summary>
    public static readonly string[] Offered = [Stereo70, Lambert93, GreekGrid, "EPSG:25830", "EPSG:25829", "EPSG:25831", "EPSG:32634", "EPSG:32635", "EPSG:32632", "EPSG:32633", "EPSG:7791", "EPSG:7792", Wgs84, WebMercator];

    /// <summary>Whether a code is an ETRS89 / UTM zone (EPSG:25828–25838: zones 28N to 38N over Europe).</summary>
    public static bool EtrsUtm(int code) => code is >= 25828 and <= 25838;

    /// <summary>
    /// The zone of an RDN2008 / UTM code, Italy's network (issue #293): 32 to 34 for EPSG:7791–7793, and for EPSG:6707–6709, the same
    /// grids with their axes listed northing first (Lapin reads each number by what it is, so they are one); null for another.
    /// </summary>
    public static int? RdnZone(int code) => code is >= 7791 and <= 7793 ? code - 7759 : code is >= 6707 and <= 6709 ? code - 6675 : null;

    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (Crs Crs, CrsDef Def)?> cache = new();

    /// <summary>
    /// The systems Lapin knows by id ("EPSG:3844", "3844" or "epsg:32635"), or a custom one by its PROJ string (its id the
    /// string as Lapin writes it, <see cref="ProjString.Write"/>); null when it is neither (<see cref="Resolve"/> says why).
    /// </summary>
    public static Crs? Get(string? id) => Lookup(id)?.Crs;

    /// <summary>A system's definition, or null when Lapin does not know it.</summary>
    public static CrsDef? Def(string? id) => Lookup(id)?.Def;

    /// <summary>A system by its id or PROJ string, or <see cref="ArgumentException"/> saying why Lapin cannot compute it.</summary>
    public static Crs Resolve(string id)
    {
        if (ProjString.Looks(id)) { var d = ProjString.Parse(id); return Custom(d); }
        return Get(id) ?? throw new ArgumentException($"Lapin does not know the coordinate system {id}: {string.Join(", ", Offered)}, or a custom one by its PROJ string.");
    }

    static Crs Custom(CrsDef d) => new(d.Proj, $"Custom ({d.ProjectionName})", $"Custom ({d.Ellipsoid.Name}{(d.ToWgs84 != null ? ", +towgs84" : "")})", d.ProjectionName, d.Kind == ProjectionKind.LongLat, d.Proj, true);

    static (Crs Crs, CrsDef Def)? Lookup(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return cache.GetOrAdd(id, static id =>
        {
            if (ProjString.Looks(id))
            {
                try { var d = ProjString.Parse(id); return (Custom(d), d); }
                catch (ArgumentException) { return null; }
            }
            var code = Code(id);
            if (Table.FirstOrDefault(k => k.Code == code) is { } row)
            {
                var d = ProjString.Parse(row.Proj);
                return (new Crs($"EPSG:{code}", row.Name, row.Datum, d.ProjectionName, d.Kind == ProjectionKind.LongLat, d.Proj), d);
            }
            if (code is >= 32601 and <= 32660 or >= 32701 and <= 32760)
            {
                var (zone, south) = code > 32700 ? (code - 32700, true) : (code - 32600, false);
                var d = ProjString.Parse($"+proj=utm +zone={zone}{(south ? " +south" : "")} +datum=WGS84 +units=m +no_defs");
                return (new Crs($"EPSG:{code}", $"WGS 84 / UTM zone {zone}{(south ? "S" : "N")}", "WGS 84", "Transverse Mercator", false, d.Proj), d);
            }
            // ETRS89 / UTM (forum topic 645: Spain's cadastre and surveys are in 25829–25831): GRS 80, and ETRS89 is WGS 84 to
            // within the metre PROJ's usual transformation (EPSG:1149, a null shift) takes, as epsg.io's +towgs84=0,0,0 says.
            if (EtrsUtm(code))
            {
                var zone = code - 25800;
                var d = ProjString.Parse($"+proj=utm +zone={zone} +ellps=GRS80 +towgs84=0,0,0,0,0,0,0 +units=m +no_defs");
                return (new Crs($"EPSG:{code}", $"ETRS89 / UTM zone {zone}N", "ETRS89", "Transverse Mercator", false, d.Proj), d);
            }
            // RDN2008 / UTM: ETRS89 as Italy realizes it (ETRF2000 at 2008.0), taken as WGS 84 as ETRS89 is (PROJ's null shift).
            if (RdnZone(code) is { } rdn)
            {
                var d = ProjString.Parse($"+proj=utm +zone={rdn} +ellps=GRS80 +towgs84=0,0,0,0,0,0,0 +units=m +no_defs");
                return (new Crs($"EPSG:{code}", $"RDN2008 / UTM zone {rdn}N{(code < 7000 ? " (N-E)" : "")}", "RDN2008", "Transverse Mercator", false, d.Proj), d);
            }
            return null;
        });
    }

    static int Code(string id)
    {
        var s = id.Trim();
        var i = s.LastIndexOfAny([':', '/']);
        if (i >= 0) s = s[(i + 1)..];
        return int.TryParse(s, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    static CrsDef Need(string crs) => Def(crs) ?? throw new ArgumentException(ProjString.Looks(crs) ? Why(crs) : $"Lapin does not know the coordinate system {crs}.");

    static string Why(string proj) { try { ProjString.Parse(proj); return "Lapin cannot compute this system."; } catch (ArgumentException e) { return e.Message; } }

    /// <summary>A system's coordinates (easting, northing; or longitude, latitude in degrees) to WGS 84 longitude and latitude (degrees).</summary>
    public static (double Lon, double Lat) ToWgs84(string crs, double x, double y) => ToWgs84(Need(crs), x, y);

    /// <summary>WGS 84 longitude and latitude (degrees) to a system's coordinates.</summary>
    public static (double X, double Y) FromWgs84(string crs, double lon, double lat) => FromWgs84(Need(crs), lon, lat);

    /// <summary>A definition's coordinates to WGS 84 longitude and latitude (degrees): the projection inverted on its ellipsoid, then the datum shift through earth-centred coordinates.</summary>
    public static (double Lon, double Lat) ToWgs84(CrsDef d, double x, double y)
    {
        var (lat, lon) = Inverse(d, x, y);
        if (d.Shift is not { } shift) return (Deg(lon), Deg(lat));
        var c = d.Ellipsoid.ToCartesian(lat, lon);
        var w = shift.Forward(c.X, c.Y, c.Z);
        var g = Ellipsoid.Wgs84.FromCartesian(w.X, w.Y, w.Z);
        return (Deg(g.Lon), Deg(g.Lat));
    }

    /// <summary>WGS 84 longitude and latitude (degrees) to a definition's coordinates.</summary>
    public static (double X, double Y) FromWgs84(CrsDef d, double lon, double lat)
    {
        var (la, lo) = (Rad(lat), Rad(lon));
        if (d.Shift is { } shift)
        {
            var w = Ellipsoid.Wgs84.ToCartesian(la, lo);
            var c = shift.Inverse(w.X, w.Y, w.Z);
            var g = d.Ellipsoid.FromCartesian(c.X, c.Y, c.Z);
            (la, lo) = (g.Lat, g.Lon);
        }
        return Forward(d, la, lo);
    }

    /// <summary>Coordinates from one system to another (through WGS 84; the same system: unchanged).</summary>
    public static (double X, double Y) Convert(string from, string to, double x, double y)
    {
        if (Same(from, to)) return (x, y);
        var (lon, lat) = ToWgs84(from, x, y);
        return FromWgs84(to, lon, lat);
    }

    /// <summary>Whether two ids name the same system ("3844" and "EPSG:3844"; two PROJ strings that read the same).</summary>
    public static bool Same(string? a, string? b) => a == b || (Get(a)?.Id is { } x && x == Get(b)?.Id);

    static double Rad(double d) => d * Math.PI / 180;
    static double Deg(double r) => r * 180 / Math.PI;

    /// <summary>A definition's coordinates to latitude and longitude (radians) on its own ellipsoid.</summary>
    static (double Lat, double Lon) Inverse(CrsDef d, double x, double y) => d.Kind switch
    {
        ProjectionKind.LongLat => (Rad(y), Rad(x)),
        ProjectionKind.TransverseMercator => TmInverse(d.Ellipsoid, Rad(d.Lon0), d.K0, d.X0, d.Y0 - TmOffset(d), x, y),
        ProjectionKind.ObliqueStereographic => StereoInverse(d, x, y),
        ProjectionKind.LambertConic => LccInverse(d, x, y),
        _ => MercInverse(d, x, y),
    };

    /// <summary>Latitude and longitude (radians) on a definition's ellipsoid to its coordinates.</summary>
    static (double X, double Y) Forward(CrsDef d, double lat, double lon) => d.Kind switch
    {
        ProjectionKind.LongLat => (Deg(lon), Deg(lat)),
        ProjectionKind.TransverseMercator => TmForward(d.Ellipsoid, Rad(d.Lon0), d.K0, d.X0, d.Y0 - TmOffset(d), lat, lon),
        ProjectionKind.ObliqueStereographic => StereoForward(d, lat, lon),
        ProjectionKind.LambertConic => LccForward(d, lat, lon),
        _ => MercForward(d, lat, lon),
    };

    /// <summary>The meridian's length (scaled) to the latitude of origin, which a transverse Mercator with one other than the equator counts its northings from.</summary>
    static double TmOffset(CrsDef d) => Math.Abs(d.Lat0) < 1e-15 ? 0 : TmForward(d.Ellipsoid, 0, d.K0, 0, 0, Rad(d.Lat0), 0).Y;

    // ─── Oblique stereographic (EPSG 9809, PROJ's sterea): a conformal sphere (Gauss), then a stereographic projection of it ───

    sealed record Gauss(double C, double K, double RatExp, double E, double Chi0, double R);

    static Gauss GaussOf(double e, double phi0)
    {
        var es = e * e;
        var (sphi, cphi2) = (Math.Sin(phi0), Math.Pow(Math.Cos(phi0), 2));
        var r = Math.Sqrt(1 - es) / (1 - es * sphi * sphi);
        var c = Math.Sqrt(1 + es * cphi2 * cphi2 / (1 - es));
        var chi = Math.Asin(sphi / c);
        var ratexp = 0.5 * c * e;
        var k = Math.Tan(0.5 * chi + Math.PI / 4) / (Math.Pow(Math.Tan(0.5 * phi0 + Math.PI / 4), c) * Srat(e * sphi, ratexp));
        return new Gauss(c, k, ratexp, e, chi, r);
    }

    static double Srat(double esinp, double exp) => Math.Pow((1 - esinp) / (1 + esinp), exp);

    static (double X, double Y) StereoForward(CrsDef d, double lat, double lon)
    {
        var G = GaussOf(d.Ellipsoid.E, Rad(d.Lat0));
        var a = d.Ellipsoid.A;
        var phi = 2 * Math.Atan(G.K * Math.Pow(Math.Tan(0.5 * lat + Math.PI / 4), G.C) * Srat(G.E * Math.Sin(lat), G.RatExp)) - Math.PI / 2;
        var lam = G.C * (lon - Rad(d.Lon0));
        var (sinc, cosc, cosl) = (Math.Sin(phi), Math.Cos(phi), Math.Cos(lam));
        var (sinc0, cosc0) = (Math.Sin(G.Chi0), Math.Cos(G.Chi0));
        var k = d.K0 * 2 * G.R / (1 + sinc0 * sinc + cosc0 * cosc * cosl);
        return (d.X0 + a * k * cosc * Math.Sin(lam), d.Y0 + a * k * (cosc0 * sinc - sinc0 * cosc * cosl));
    }

    static (double Lat, double Lon) StereoInverse(CrsDef d, double e, double n)
    {
        var G = GaussOf(d.Ellipsoid.E, Rad(d.Lat0));
        var a = d.Ellipsoid.A;
        var x = (e - d.X0) / a / d.K0;
        var y = (n - d.Y0) / a / d.K0;
        var (sinc0, cosc0) = (Math.Sin(G.Chi0), Math.Cos(G.Chi0));
        var rho = Math.Sqrt(x * x + y * y);
        double phi, lam;
        if (rho > 1e-15)
        {
            var c = 2 * Math.Atan2(rho, 2 * G.R);
            var (sinc, cosc) = (Math.Sin(c), Math.Cos(c));
            phi = Math.Asin(cosc * sinc0 + y * sinc * cosc0 / rho);
            lam = Math.Atan2(x * sinc, rho * cosc0 * cosc - y * sinc0 * sinc);
        }
        else (phi, lam) = (G.Chi0, 0);
        // Back from the conformal sphere.
        var num = Math.Pow(Math.Tan(0.5 * phi + Math.PI / 4) / G.K, 1 / G.C);
        var lat = phi;
        for (var i = 0; i < 20; i++)
        {
            var next = 2 * Math.Atan(num * Srat(G.E * Math.Sin(lat), -0.5 * G.E)) - Math.PI / 2;
            if (Math.Abs(next - lat) < 1e-14) { lat = next; break; }
            lat = next;
        }
        return (lat, lam / G.C + Rad(d.Lon0));
    }

    // ─── Lambert conformal conic, one or two standard parallels (EPSG 9801, 9802; Snyder, Map Projections 15-1 to 15-11) ───

    static double LccM(double e, double phi) { var s = Math.Sin(phi); return Math.Cos(phi) / Math.Sqrt(1 - e * e * s * s); }
    static double LccT(double e, double phi) { var s = e * Math.Sin(phi); return Math.Tan(Math.PI / 4 - phi / 2) / Math.Pow((1 - s) / (1 + s), e / 2); }

    static (double N, double F, double Rho0) LccConstants(CrsDef p)
    {
        var e = p.Ellipsoid.E;
        var (m1, m2) = (LccM(e, Rad(p.Lat1)), LccM(e, Rad(p.Lat2)));
        var (t1, t2, t0) = (LccT(e, Rad(p.Lat1)), LccT(e, Rad(p.Lat2)), LccT(e, Rad(p.Lat0)));
        var n = Math.Abs(p.Lat1 - p.Lat2) < 1e-12 ? Math.Sin(Rad(p.Lat1)) : (Math.Log(m1) - Math.Log(m2)) / (Math.Log(t1) - Math.Log(t2));
        var f = m1 / (n * Math.Pow(t1, n));
        return (n, f, p.Ellipsoid.A * f * p.K0 * Math.Pow(t0, n));
    }

    static (double X, double Y) LccForward(CrsDef p, double lat, double lon)
    {
        var (n, f, rho0) = LccConstants(p);
        var rho = p.Ellipsoid.A * f * p.K0 * Math.Pow(LccT(p.Ellipsoid.E, lat), n);
        var theta = n * (lon - Rad(p.Lon0));
        return (p.X0 + rho * Math.Sin(theta), p.Y0 + rho0 - rho * Math.Cos(theta));
    }

    static (double Lat, double Lon) LccInverse(CrsDef p, double x, double y)
    {
        var (n, f, rho0) = LccConstants(p);
        var (dx, dy) = (x - p.X0, rho0 - (y - p.Y0));
        var rho = Math.Sign(n) * Math.Sqrt(dx * dx + dy * dy);
        var theta = Math.Atan2(Math.Sign(n) * dx, Math.Sign(n) * dy);
        var t = Math.Pow(rho / (p.Ellipsoid.A * f * p.K0), 1 / n);
        var e = p.Ellipsoid.E;
        var lat = Math.PI / 2 - 2 * Math.Atan(t);
        for (var i = 0; i < 12; i++)
        {
            var s = e * Math.Sin(lat);
            lat = Math.PI / 2 - 2 * Math.Atan(t * Math.Pow((1 - s) / (1 + s), e / 2));
        }
        return (lat, theta / n + Rad(p.Lon0));
    }

    // ─── Mercator (EPSG 9804; on a sphere, Web Mercator's) ───

    static (double X, double Y) MercForward(CrsDef d, double lat, double lon)
    {
        var (a, e) = (d.Ellipsoid.A, d.Ellipsoid.E);
        var s = e * Math.Sin(lat);
        return (d.X0 + a * d.K0 * (lon - Rad(d.Lon0)), d.Y0 + a * d.K0 * Math.Log(Math.Tan(Math.PI / 4 + lat / 2) * Math.Pow((1 - s) / (1 + s), e / 2)));
    }

    static (double Lat, double Lon) MercInverse(CrsDef d, double x, double y)
    {
        var (a, e) = (d.Ellipsoid.A, d.Ellipsoid.E);
        var t = Math.Exp(-(y - d.Y0) / (a * d.K0));
        var lat = Math.PI / 2 - 2 * Math.Atan(t);
        for (var i = 0; i < 15; i++)
        {
            var s = e * Math.Sin(lat);
            lat = Math.PI / 2 - 2 * Math.Atan(t * Math.Pow((1 - s) / (1 + s), e / 2));
        }
        return (lat, (x - d.X0) / (a * d.K0) + Rad(d.Lon0));
    }

    // ─── Transverse Mercator (Krüger's series to n⁶, as Karney gives them) ───

    static (double[] Alpha, double[] Beta, double A) TmSeries(Ellipsoid el)
    {
        var n = el.F / (2 - el.F);
        var (n2, n3, n4, n5, n6) = (n * n, n * n * n, Math.Pow(n, 4), Math.Pow(n, 5), Math.Pow(n, 6));
        var alpha = new[]
        {
            n / 2 - 2 * n2 / 3 + 5 * n3 / 16 + 41 * n4 / 180 - 127 * n5 / 288 + 7891 * n6 / 37800,
            13 * n2 / 48 - 3 * n3 / 5 + 557 * n4 / 1440 + 281 * n5 / 630 - 1983433 * n6 / 1935360,
            61 * n3 / 240 - 103 * n4 / 140 + 15061 * n5 / 26880 + 167603 * n6 / 181440,
            49561 * n4 / 161280 - 179 * n5 / 168 + 6601661 * n6 / 7257600,
            34729 * n5 / 80640 - 3418889 * n6 / 1995840,
            212378941 * n6 / 319334400,
        };
        var beta = new[]
        {
            n / 2 - 2 * n2 / 3 + 37 * n3 / 96 - n4 / 360 - 81 * n5 / 512 + 96199 * n6 / 604800,
            n2 / 48 + n3 / 15 - 437 * n4 / 1440 + 46 * n5 / 105 - 1118711 * n6 / 3870720,
            17 * n3 / 480 - 37 * n4 / 840 - 209 * n5 / 4480 + 5569 * n6 / 90720,
            4397 * n4 / 161280 - 11 * n5 / 504 - 830251 * n6 / 7257600,
            4583 * n5 / 161280 - 108847 * n6 / 3991680,
            20648693 * n6 / 638668800,
        };
        var a = el.A / (1 + n) * (1 + n2 / 4 + n4 / 64 + n6 / 256);
        return (alpha, beta, a);
    }

    static (double X, double Y) TmForward(Ellipsoid el, double lon0, double k0, double fe, double fn, double lat, double lon)
    {
        var (alpha, _, a) = TmSeries(el);
        var e = el.E;
        var l = lon - lon0;
        var t = Math.Sinh(Math.Atanh(Math.Sin(lat)) - e * Math.Atanh(e * Math.Sin(lat)));
        var xi0 = Math.Atan2(t, Math.Cos(l));
        var eta0 = Math.Atanh(Math.Sin(l) / Math.Sqrt(1 + t * t));
        var (xi, eta) = (xi0, eta0);
        for (var j = 1; j <= 6; j++)
        {
            xi += alpha[j - 1] * Math.Sin(2 * j * xi0) * Math.Cosh(2 * j * eta0);
            eta += alpha[j - 1] * Math.Cos(2 * j * xi0) * Math.Sinh(2 * j * eta0);
        }
        return (fe + k0 * a * eta, fn + k0 * a * xi);
    }

    static (double Lat, double Lon) TmInverse(Ellipsoid el, double lon0, double k0, double fe, double fn, double x, double y)
    {
        var (_, beta, a) = TmSeries(el);
        var e = el.E;
        var xi = (y - fn) / (k0 * a);
        var eta = (x - fe) / (k0 * a);
        var (xi1, eta1) = (xi, eta);
        for (var j = 1; j <= 6; j++)
        {
            xi1 -= beta[j - 1] * Math.Sin(2 * j * xi) * Math.Cosh(2 * j * eta);
            eta1 -= beta[j - 1] * Math.Cos(2 * j * xi) * Math.Sinh(2 * j * eta);
        }
        var taup = Math.Sin(xi1) / Math.Sqrt(Math.Pow(Math.Sinh(eta1), 2) + Math.Pow(Math.Cos(xi1), 2));
        var lam = Math.Atan2(Math.Sinh(eta1), Math.Cos(xi1));
        var tau = taup;
        for (var i = 0; i < 10; i++)
        {
            var sigma = Math.Sinh(e * Math.Atanh(e * tau / Math.Sqrt(1 + tau * tau)));
            var taui = tau * Math.Sqrt(1 + sigma * sigma) - sigma * Math.Sqrt(1 + tau * tau);
            var d = (taup - taui) / Math.Sqrt(1 + taui * taui) * (1 + (1 - el.E2) * tau * tau) / ((1 - el.E2) * Math.Sqrt(1 + tau * tau));
            tau += d;
            if (Math.Abs(d) < 1e-15) break;
        }
        return (Math.Atan(tau), lam + lon0);
    }

    // ─── The project's plan and its map ───

    /// <summary>The project's coordinate system (its location's <c>crs</c>), or null when it has none.</summary>
    public static string? ProjectCrs(IModelView m) => Location.Crs(m);

    /// <summary>Whether the project is tied to map coordinates (it has a survey point).</summary>
    public static bool Georeferenced(IModelView m) => Location.Survey(m) != null;

    /// <summary>Coordinates this far from zero (m) are map coordinates, not a local survey.</summary>
    public const double MapLike = 20000;

    /// <summary>Whether points look like map coordinates (eastings and northings, not a local survey).</summary>
    public static bool LooksLikeMap(IEnumerable<(double X, double Y)> pts) => pts.Any(p => Math.Abs(p.X) >= MapLike || Math.Abs(p.Y) >= MapLike);

    /// <summary>The system map coordinates look like: Stereo 70's range over Romania, else UTM's, else longitude and latitude.</summary>
    public static string? Guess(IReadOnlyList<(double X, double Y)> pts)
    {
        var (x, y) = (pts.Average(p => p.X), pts.Average(p => p.Y));
        if (Math.Abs(x) <= 180 && Math.Abs(y) <= 90) return Wgs84;
        if (x is > 100000 and < 900000 && y is > 150000 and < 800000) return Stereo70;
        // UTM: zone 35 covers most of Romania (zone 34 is named in the file or the project). Farther north (a Nordic
        // survey, northings over 6 000 000) the zone cannot be told from the numbers: the project is tied without a
        // system, and Manage → Location names it (zones 32 and 33 are offered).
        if (x is > 160000 and < 840000 && y is > 4000000 and < 6000000) return "EPSG:32635";
        // Lambert-93 over metropolitan France (eastings 100 km to 1 300 km, northings 6 000 km to 7 200 km).
        if (x is > 100000 and < 1300000 && y is > 6000000 and < 7200000) return Lambert93;
        return null;
    }

    /// <summary>A plan point in the project's map coordinates (eastings, northings) through the survey point and the angle to true north.</summary>
    public static (double E, double N) ToMap(IModelView m, Vec2 p)
    {
        var sv = Location.Survey(m) ?? new Location.Point(default, 0, 0, 0);
        var (c, sn) = Turn(m);
        var d = p - sv.At;
        return ((sv.Easting ?? 0) + c * d.X - sn * d.Y, (sv.Northing ?? 0) + sn * d.X + c * d.Y);
    }

    /// <summary>Map coordinates (eastings, northings) in the project's plan.</summary>
    public static Vec2 ToPlan(IModelView m, double e, double n)
    {
        var sv = Location.Survey(m) ?? new Location.Point(default, 0, 0, 0);
        var (c, sn) = Turn(m);
        var (de, dn) = (e - (sv.Easting ?? 0), n - (sv.Northing ?? 0));
        return sv.At + new Vec2(c * de + sn * dn, -sn * de + c * dn);
    }

    /// <summary>The project's X axis in map coordinates (cos, sin), from the base point's angle to true north.</summary>
    static (double C, double S) Turn(IModelView m)
    {
        var th = (Location.Base(m).NorthAngle ?? 0) * Math.PI / 180;
        return (Math.Cos(th), -Math.Sin(th));
    }

    /// <summary>
    /// The project's tie to the map as the exports write it (IFC's IfcMapConversion and IfcProjectedCRS, Fragments' CRS):
    /// the map coordinates of the plan's origin, its height and the plan's X axis on the map. From the survey point
    /// (<see cref="Location.Survey"/>: the one set, or the base point's latitude and longitude in the project's system);
    /// a project with a latitude and longitude and no projected system takes the WGS 84 UTM zone of its place
    /// (<see cref="MapTie.Utm"/>). Null when nothing ties the project to the map.
    /// </summary>
    public static MapTie? Tie(IModelView m)
    {
        var b = Location.Base(m);
        var crs = Location.Crs(m);
        var sv = Location.Survey(m);
        var utm = false;
        if (sv == null && b is { Latitude: { } lat, Longitude: { } lon })
        {
            crs = $"EPSG:{UtmCode(lon, lat)}";
            var (e, n) = FromWgs84(crs, lon, lat);
            sv = new Location.Point(b.At, b.Elevation, e, n);
            utm = true;
        }
        if (sv == null) return null;
        var (c, sn) = Turn(m);
        // map(p) = (E0, N0) + (c·x − sn·y, sn·x + c·y): the plan's origin on the map.
        var e0 = (sv.Easting ?? 0) - (c * sv.At.X - sn * sv.At.Y);
        var n0 = (sv.Northing ?? 0) - (sn * sv.At.X + c * sv.At.Y);
        var known = Get(crs);
        var code = crs != null && known is not { Custom: true } ? Code(crs) : 0;
        string? zone = code is >= 32601 and <= 32660 ? $"{code - 32600}N" : code is >= 32701 and <= 32760 ? $"{code - 32700}S" : EtrsUtm(code) ? $"{code - 25800}N" : RdnZone(code) is { } rdn ? $"{rdn}N" : null;
        // A custom system goes by the name the project gives it (its PROJ string is its description).
        if (known is { Custom: true }) known = known with { Name = Location.CrsName(m) ?? known.Name };
        return new MapTie(known is { Custom: true } ? known.Name : known?.Id ?? crs ?? "Site grid", known, zone, e0, n0, b.Elevation, c, sn, Location.SetSurvey(m) == null, utm);
    }

    /// <summary>
    /// The projected system a place's data would usually come in, for a project that has none yet (forum topic 645): Stereo 70
    /// over Romania (as Lapin always tied a project there), else ETRS89 / UTM over Europe's zones 28–38 (a Spanish cadastre's
    /// 25830), else the WGS 84 UTM zone.
    /// </summary>
    public static string PlaceCrs(double lon, double lat)
    {
        if (lon is >= 20 and <= 30 && lat is >= 43.5 and <= 48.5) return Stereo70;
        var utm = UtmCode(lon, lat);
        var zone = utm % 100;
        return lat is >= 27 and <= 72 && zone is >= 28 and <= 38 ? $"EPSG:{25800 + zone}" : $"EPSG:{utm}";
    }

    /// <summary>The EPSG code of the WGS 84 UTM zone a place is in (Norway's and Svalbard's exceptions left out).</summary>
    public static int UtmCode(double lon, double lat)
    {
        var zone = Math.Clamp((int)Math.Floor((lon + 180) / 6) + 1, 1, 60);
        return (lat < 0 ? 32700 : 32600) + zone;
    }

    /// <summary>The base point's latitude and longitude (degrees): as the project gives them, else from its system and survey point; null when unknown.</summary>
    public static (double Lat, double Lon)? BasePlace(IModelView m)
    {
        var b = Location.Base(m);
        if (b is { Latitude: { } lat, Longitude: { } lon }) return (lat, lon);
        return LonLat(m, b.At) is { } ll ? (ll.Lat, ll.Lon) : null;
    }

    /// <summary>A plan point's longitude and latitude (degrees), when the project has a system and a survey point.</summary>
    public static (double Lon, double Lat)? LonLat(IModelView m, Vec2 p)
    {
        if (ProjectCrs(m) is not { } crs || !Georeferenced(m) || Get(crs) == null) return null;
        var (e, n) = ToMap(m, p);
        return ToWgs84(crs, e, n);
    }
}

/// <summary>
/// The project's tie to the map as an export writes it: the system's name ("EPSG:3844"; "Site grid" when it has none) and
/// what Lapin knows of it, its UTM zone ("35N"), the plan origin's eastings, northings and height, the plan's X axis on the
/// map (cos, sin); <paramref name="Derived"/> when it comes from the base point's latitude and longitude, not a survey point
/// set; <paramref name="Utm"/> when the system is the place's UTM zone, the project having no projected one.
/// </summary>
public sealed record MapTie(string Name, Crs? Known, string? Zone, double Eastings, double Northings, double Height, double XAxisAbscissa, double XAxisOrdinate, bool Derived, bool Utm);
