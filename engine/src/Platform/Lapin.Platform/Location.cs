using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The project's location (as in Revit): the base point, the project's own
/// origin with its elevation and the angle to true north; and the survey
/// point, where the site's coordinates (easting, northing, elevation) are
/// known. Both show in plans, with the internal origin, when the project asks
/// (<c>show</c>); the 3D view draws them too. The user coordinate system
/// (<c>ucs</c>) the 2D views draft in is kept here as well.
/// </summary>
public static class Location
{
    /// <summary>A point of the project: in the plan, its elevation; the survey point's map coordinates; the base point's angle to true north and, when the project's place is known, its latitude and longitude (WGS 84, degrees).</summary>
    public sealed record Point(Vec2 At, double Elevation, double? Easting = null, double? Northing = null, double? NorthAngle = null, double? Latitude = null, double? Longitude = null);

    static JsonObject Of(IModelView m) => Spatial.Project(m)?.Attrs["location"] as JsonObject ?? [];

    public static Point Base(IModelView m)
    {
        var b = Of(m)["base"] as JsonObject;
        var (lat, lon) = (Json.Number(b?["latitude"]), Json.Number(b?["longitude"]));
        var place = lat is { } la && lon is { } lo && double.IsFinite(la) && double.IsFinite(lo);
        return new Point(new Vec2(Json.Number(b?["x"]) ?? 0, Json.Number(b?["y"]) ?? 0), Json.Number(b?["elevation"]) ?? 0, NorthAngle: Json.Number(b?["northAngle"]) ?? 0,
            Latitude: place ? lat : null, Longitude: place ? lon : null);
    }

    /// <summary>
    /// The survey point, which ties the plan to the map: the one the user set (Manage → Location) or, without one, the base
    /// point standing on the map coordinates of its latitude and longitude in the project's coordinate system (a projected
    /// one Lapin knows), at its elevation; null when the project is not tied to the map (issue 27).
    /// </summary>
    public static Point? Survey(IModelView m) => SetSurvey(m) ?? FromPlace(m);

    /// <summary>The survey point the user set, or null (<see cref="Survey"/> also ties a project by the base point's latitude and longitude).</summary>
    public static Point? SetSurvey(IModelView m) => Of(m)["survey"] is JsonObject s
        ? new Point(new Vec2(Json.Number(s["x"]) ?? 0, Json.Number(s["y"]) ?? 0), Json.Number(s["elevation"]) ?? 0, Json.Number(s["easting"]) ?? 0, Json.Number(s["northing"]) ?? 0)
        : null;

    /// <summary>The base point on the map from its latitude and longitude, when the project's system is a projected one Lapin knows.</summary>
    static Point? FromPlace(IModelView m)
    {
        var b = Base(m);
        if (b.Latitude is not { } lat || b.Longitude is not { } lon || Crs(m) is not { } crs || GeoRef.Get(crs) is not { Geographic: false }) return null;
        var (e, n) = GeoRef.FromWgs84(crs, lon, lat);
        return double.IsFinite(e) && double.IsFinite(n) ? new Point(b.At, b.Elevation, e, n) : null;
    }

    /// <summary>The project's coordinate system ("EPSG:3844"…; a custom one by its PROJ string), or null.</summary>
    public static string? Crs(IModelView m) => (string?)Of(m)["crs"] is { Length: > 0 } c ? c : (string?)Spatial.Project(m)?.Attrs["crs"] is { Length: > 0 } old ? old : null;

    /// <summary>The name the project gives its custom coordinate system ("GGRS87 / Greek Grid (survey)"), or null.</summary>
    public static string? CrsName(IModelView m) => (string?)Of(m)["crsName"] is { Length: > 0 } n ? n : null;

    /// <summary>The project's coordinate system as people read it: its EPSG id, or a custom one's name; null when it has none.</summary>
    public static string? CrsLabel(IModelView m) => Crs(m) is not { } c ? null : GeoRef.Get(c) is { Custom: true } custom ? CrsName(m) ?? custom.Name : GeoRef.Get(c)?.Id ?? c;

    /// <summary>What Lapin computes of a system: its id and name, its projection, ellipsoid and parameters, its shift to WGS 84 and its PROJ string.</summary>
    public static JsonObject Describe(Lapin.Platform.Crs c)
    {
        var d = GeoRef.Def(c.Id)!;
        return new JsonObject
        {
            ["id"] = c.Id, ["name"] = c.Name, ["custom"] = c.Custom, ["datum"] = c.Datum, ["projection"] = c.Projection, ["proj"] = d.Proj,
            ["kind"] = d.Kind switch { ProjectionKind.LongLat => "longlat", ProjectionKind.TransverseMercator => d.UtmZone != null ? "utm" : "tmerc", ProjectionKind.ObliqueStereographic => "sterea", ProjectionKind.LambertConic => "lcc", _ => "merc" },
            ["ellipsoid"] = d.EllipsoidCode, ["a"] = d.Ellipsoid.A, ["rf"] = double.IsFinite(d.Ellipsoid.InvF) ? d.Ellipsoid.InvF : 0,
            ["lat0"] = d.Lat0, ["lon0"] = d.Lon0, ["k"] = d.K0, ["x0"] = d.X0, ["y0"] = d.Y0, ["lat1"] = d.Lat1, ["lat2"] = d.Lat2,
            ["zone"] = d.UtmZone, ["south"] = d.South,
            ["towgs84"] = d.ToWgs84 is { } t ? new JsonArray(t.Select(v => (JsonNode)v).ToArray()) : null,
        };
    }

    /// <summary>
    /// Ties the project to the map when it is not yet (an import in real
    /// coordinates): the survey point at the plan's origin, standing on the
    /// map coordinates given, the system set when the project has none.
    /// </summary>
    public static void Georeference(ICommandContext ctx, string? crs, double easting, double northing)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        var loc = (attrs["location"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        if (loc["survey"] is not JsonObject) loc["survey"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["easting"] = easting, ["northing"] = northing, ["elevation"] = 0 };
        if ((string?)loc["crs"] is not { Length: > 0 } && GeoRef.Get(crs) is { } known) loc["crs"] = known.Id;
        attrs["location"] = loc;
        ctx.Replace(project.With(attrs: attrs));
    }

    /// <summary>
    /// Whether the project's true north has been said: by its tie to the map, or by an angle given (0 too: north up the drawing).
    /// Until then the first north arrow placed says it.
    /// </summary>
    public static bool NorthKnown(IModelView m) => Survey(m) != null || Json.Number((Of(m)["base"] as JsonObject)?["northAngle"]) != null;

    /// <summary>The project's angle to true north (degrees, anticlockwise from the plan's +Y), its plans shown north up following it.</summary>
    public static void SetNorth(ICommandContext ctx, double angle)
    {
        if (!double.IsFinite(angle)) throw new CommandException("The angle to true north is a number of degrees.");
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var was = Base(ctx.Model).NorthAngle ?? 0;
        var attrs = project.CloneAttrs();
        var loc = (attrs["location"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        var b = (loc["base"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
        b["northAngle"] = Math.Round(Turning.Normalize(angle), 9);
        loc["base"] = b;
        attrs["location"] = loc;
        ctx.Replace(project.With(attrs: attrs));
        Views.FollowNorth(ctx, was);
    }

    public static bool Shown(IModelView m) => Of(m)["show"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    public static void Register(IModuleRegistry r)
    {
        // The base point and the survey point ({x, y, elevation, northAngle} and {x, y, easting, northing, elevation}; null: none), whether plans show them, the coordinate system.
        r.Command("project.location", "Project location", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            var loc = (attrs["location"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
            foreach (var k in new[] { "base", "survey" })
                if (a.ContainsKey(k))
                {
                    if (a[k] is JsonObject o)
                    {
                        var cur = loc[k] as JsonObject ?? new JsonObject();
                        foreach (var (f, v) in o)
                        {
                            // The base point's latitude and longitude (WGS 84, degrees): null clears them.
                            if (k == "base" && f is "latitude" or "longitude")
                            {
                                if (v == null) { cur.Remove(f); continue; }
                                if (Json.Number(v) is not { } d || !double.IsFinite(d) || Math.Abs(d) > (f == "latitude" ? 90 : 180))
                                    throw new CommandException(f == "latitude" ? "A latitude is between -90° and 90°." : "A longitude is between -180° and 180°.");
                                cur[f] = d;
                            }
                            else if (Json.Number(v) is { } n) cur[f] = n;
                        }
                        loc[k] = cur.DeepClone();
                    }
                    else loc.Remove(k);
                }
            if (a["show"] is JsonValue sv && sv.TryGetValue<bool>(out var show)) loc["show"] = show;
            // The user coordinate system the 2D views draft in ({x, y, angle}: its origin in the plan and its X axis's angle, degrees; null: the plan's own).
            if (a.ContainsKey("ucs"))
            {
                if (a["ucs"] is JsonObject u)
                {
                    var x = Json.Number(u["x"]) ?? 0; var y = Json.Number(u["y"]) ?? 0; var ang = Json.Number(u["angle"]) ?? 0;
                    if (!double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(ang)) throw new CommandException("The UCS needs finite numbers.");
                    ang = Math.IEEERemainder(ang, 360);
                    if (Math.Abs(x) < 1e-12 && Math.Abs(y) < 1e-12 && Math.Abs(ang) < 1e-9) loc.Remove("ucs");
                    else loc["ucs"] = new JsonObject { ["x"] = x, ["y"] = y, ["angle"] = ang };
                }
                else loc.Remove("ucs");
            }
            // The coordinate system eastings and northings are in ("EPSG:3844"…, or a custom one by its PROJ string; null or
            // empty: none), and a custom one's name (crsName; kept only with a custom system).
            if (a.ContainsKey("crs"))
            {
                if ((string?)a["crs"] is { Length: > 0 } crs)
                {
                    Lapin.Platform.Crs known;
                    try { known = GeoRef.Resolve(crs); }
                    catch (ArgumentException e) { throw new CommandException(e.Message); }
                    loc["crs"] = known.Id;
                    if (!known.Custom) loc.Remove("crsName");
                }
                else { loc.Remove("crs"); loc.Remove("crsName"); }
            }
            if (a.ContainsKey("crsName"))
            {
                if ((string?)a["crsName"] is { } name && name.Trim() is { Length: > 0 } trimmed)
                {
                    if (GeoRef.Get((string?)loc["crs"]) is not { Custom: true }) throw new CommandException("Only a custom coordinate system takes a name of its own.");
                    loc["crsName"] = trimmed.Length > 120 ? trimmed[..120] : trimmed;
                }
                else loc.Remove("crsName");
            }
            attrs["location"] = loc;
            var north = Base(ctx.Model).NorthAngle ?? 0;
            ctx.Replace(project.With(attrs: attrs));
            Views.FollowNorth(ctx, north);
            return null;
        });

        // The location as kept, and the tie the base point's latitude and longitude make without a survey point (<c>tie</c>: the survey point the plans and the exports use).
        r.Query("project.location", (q, _) =>
        {
            var o = (JsonObject)Of(q.Model).DeepClone();
            if (SetSurvey(q.Model) == null && Survey(q.Model) is { } t)
                o["tie"] = new JsonObject { ["x"] = t.At.X, ["y"] = t.At.Y, ["easting"] = t.Easting, ["northing"] = t.Northing, ["elevation"] = t.Elevation };
            return o;
        });
        // A plan point in map coordinates and in longitude and latitude, or map coordinates in the plan ({x, y} or {e, n}).
        // catalogue description: A plan point in map coordinates and in longitude and latitude ({x, y}), or map coordinates in the plan ({e, n}). Nothing changes.
        r.Query("project.geo", (q, a) =>
        {
            var m = q.Model;
            var p = Json.Number(a["e"]) is { } e && Json.Number(a["n"]) is { } n ? GeoRef.ToPlan(m, e, n) : new Vec2(Json.Number(a["x"]) ?? 0, Json.Number(a["y"]) ?? 0);
            var (me, mn) = GeoRef.ToMap(m, p);
            var o = new JsonObject { ["x"] = p.X, ["y"] = p.Y, ["e"] = me, ["n"] = mn, ["crs"] = Crs(m), ["georeferenced"] = GeoRef.Georeferenced(m) };
            if (GeoRef.LonLat(m, p) is { } ll) { o["lon"] = ll.Lon; o["lat"] = ll.Lat; }
            return o;
        });
        // A coordinate system checked ({crs}: an id or a PROJ string): what Lapin computes of it, or {error} saying why it cannot;
        // with {lon, lat} (WGS 84, degrees) also that point's eastings and northings in it, for checking against a known point.
        r.Query("geo.crs", (q, a) =>
        {
            var id = (string?)a["crs"] ?? "";
            try
            {
                var c = GeoRef.Resolve(id);
                var o = Describe(c);
                if (Json.Number(a["lon"]) is { } lon && Json.Number(a["lat"]) is { } lat && double.IsFinite(lon) && double.IsFinite(lat))
                {
                    var (e, n) = GeoRef.FromWgs84(c.Id, lon, lat);
                    o["e"] = e; o["n"] = n;
                }
                return o;
            }
            catch (ArgumentException e) { return new JsonObject { ["error"] = e.Message }; }
        });
        r.Catalog("crs", new JsonArray(GeoRef.Offered.Select(id => (JsonNode)new JsonObject { ["id"] = id, ["name"] = GeoRef.Get(id)!.Name }).ToArray()));
    }

    /// <summary>The user coordinate system the 2D views draft in (its origin in the plan, its X axis's angle in degrees), or null: the plan's own.</summary>
    public static (Vec2 Origin, double Angle)? Ucs(IModelView m) => Of(m)["ucs"] is JsonObject u
        ? (new Vec2(Json.Number(u["x"]) ?? 0, Json.Number(u["y"]) ?? 0), Json.Number(u["angle"]) ?? 0)
        : null;

    /// <summary>
    /// In plans, as Revit's: the internal origin (the plan's 0,0: its X and Y axes), the base point (a circle with a
    /// cross, its elevation, its map coordinates when the project is tied to the map, and an arrow to true north when
    /// the project is turned from it) and the survey point (a triangle, its coordinates).
    /// </summary>
    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        if (c.Kind != "plan" || !Shown(c.Model)) yield break;
        var text = Standards.ResolveText(c.Book, []);
        var r = 3 * c.Mm;
        const string color = "#2e6db4";
        static string F(double? v) => (v ?? 0).ToString("0.000", System.Globalization.CultureInfo.InvariantCulture);
        // The internal origin: never moves; the X axis in red, the Y axis in green, as the 3D view's.
        var om = new ViewMark(null);
        var o = new Vec2(0, 0);
        var ax = r * 3;
        om.Line(o, new Vec2(ax, 0), "LOCATION", Pens.Default.Seen, "#c0392b");
        om.Polyline([new Vec2(ax, 0), new Vec2(ax - r * 0.7, r * 0.35), new Vec2(ax - r * 0.7, -r * 0.35)], true, "LOCATION", Pens.Default.Seen, "#c0392b");
        om.Line(o, new Vec2(0, ax), "LOCATION", Pens.Default.Seen, "#27ae60");
        om.Polyline([new Vec2(0, ax), new Vec2(r * 0.35, ax - r * 0.7), new Vec2(-r * 0.35, ax - r * 0.7)], true, "LOCATION", Pens.Default.Seen, "#27ae60");
        om.Text(new PenText(new Vec2(r * 0.4, -r * 0.4), "Internal origin", text.Height * 0.7, 0, "start", "top"), color);
        om.Snaps.Add(o);
        yield return om;

        var b = Base(c.Model);
        var mk = new ViewMark(null);
        mk.Polyline(ViewMark.Circle(b.At, r, 24), true, "LOCATION", Pens.Default.Seen, color);
        mk.Line(b.At - new Vec2(r * 1.4, 0), b.At + new Vec2(r * 1.4, 0), "LOCATION", Pens.Default.Hatch, color);
        mk.Line(b.At - new Vec2(0, r * 1.4), b.At + new Vec2(0, r * 1.4), "LOCATION", Pens.Default.Hatch, color);
        mk.Text(new PenText(b.At + new Vec2(r * 1.6, r * 0.4), $"Base point {LevelDatum.Plain(b.Elevation, c.Book)}", text.Height * 0.8, 0, "start", "bottom"), color);
        var line = 1;
        if (Survey(c.Model) != null)
        {
            var (e, n) = GeoRef.ToMap(c.Model, b.At);
            mk.Text(new PenText(b.At + new Vec2(r * 1.6, r * 0.4 - text.Height * 1.1 * line++), $"E {F(e)} N {F(n)}", text.Height * 0.7, 0, "start", "bottom"), color);
        }
        // True north, when the project is turned from it: an arrow from the base point (the map's north in the plan).
        var th = b.NorthAngle ?? 0;
        if (Math.Abs(th) > 1e-9)
        {
            var rad = th * Math.PI / 180;
            var north = new Vec2(-Math.Sin(rad), Math.Cos(rad));
            var side = new Vec2(north.Y, -north.X);
            var tip = b.At + north * (r * 4);
            mk.Line(b.At + north * r, tip, "LOCATION", Pens.Default.Seen, color);
            mk.Polyline([tip, tip - north * (r * 0.8) + side * (r * 0.35), tip - north * (r * 0.8) - side * (r * 0.35)], true, "LOCATION", Pens.Default.Seen, color);
            mk.Text(new PenText(tip + north * (r * 0.3), "N", text.Height * 0.8, 0, "middle", "bottom"), color);
            mk.Text(new PenText(b.At + new Vec2(r * 1.6, r * 0.4 - text.Height * 1.1 * line), $"True north {th.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}°", text.Height * 0.7, 0, "start", "bottom"), color);
        }
        mk.Snaps.Add(b.At);
        yield return mk;
        if (Survey(c.Model) is not { } s) yield break;
        var sk = new ViewMark(null);
        sk.Polyline([s.At + new Vec2(0, r * 1.2), s.At + new Vec2(-r, -r * 0.6), s.At + new Vec2(r, -r * 0.6)], true, "LOCATION", Pens.Default.Seen, color);
        sk.Text(new PenText(s.At + new Vec2(r * 1.6, r * 0.4), $"Survey point E {F(s.Easting)} N {F(s.Northing)} {LevelDatum.Plain(s.Elevation, c.Book)}", text.Height * 0.8, 0, "start", "bottom"), color);
        sk.Snaps.Add(s.At);
        yield return sk;
    }
}
