using System.Text;
using System.Text.Json.Nodes;
using Lapin.Ifc;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Coordinate reference systems (forum topic 427): EPSG:2100, GGRS87 / Greek Grid, against PROJ's numbers and the
/// verification point the topic gives; custom systems by a PROJ string (the subset Lapin computes, the rest refused with a
/// sentence), kept in the project with their name, written to IFC as IfcProjectedCRS and read back.
/// </summary>
public class CrsTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-crs").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    const string Greek = "+proj=tmerc +lat_0=0 +lon_0=24 +k=0.9996 +x_0=500000 +y_0=0 +ellps=GRS80 +towgs84=-199.87,74.79,246.62,0,0,0,0 +units=m +no_defs";

    // Forum topic 427: WGS 84 37.975500° N, 23.734800° E is E ≈ 476558.71, N ≈ 4202841.94 in EPSG:2100 through EPSG:1272.
    // PROJ 9.6 (pyproj 3.8) gives 476558.7087, 4202841.9419 for EPSG:4326 → EPSG:2100: the stated values rounded to the
    // centimetre, so the test holds Lapin to 1 cm of them, as Stereo 70's tests do (the shift itself is good to 1–2 m; the
    // tolerance checks the arithmetic, the projection and the shift's convention, not the datum's accuracy).
    [Fact]
    public void The_Greek_Grid_gives_the_topic_s_verification_point_and_comes_back()
    {
        var (e, n) = GeoRef.FromWgs84(GeoRef.GreekGrid, 23.7348, 37.9755);
        Assert.Equal(476558.71, e, 0.01);
        Assert.Equal(4202841.94, n, 0.01);
        Assert.Equal(476558.7087, e, 0.001);
        Assert.Equal(4202841.9419, n, 0.001);
        // Back to WGS 84 within 1e-7° (about 1 cm): a 2D transformation drops the height the datum shift gives (as PROJ's
        // does), so the way back stands a few tens of metres off the ellipsoid and lands some millimetres away.
        var (lon, lat) = GeoRef.ToWgs84("EPSG:2100", e, n);
        Assert.Equal(23.7348, lon, 1e-7);
        Assert.Equal(37.9755, lat, 1e-7);
        // Leo's PROJ string reads as the same system.
        var (ce, cn) = GeoRef.FromWgs84(Greek, 23.7348, 37.9755);
        Assert.Equal(e, ce, 1e-6);
        Assert.Equal(n, cn, 1e-6);
        // Without the datum shift the point is some 325 m off (PROJ: 476708.3840, 4203129.8681), as the topic says.
        var (ne, nn) = GeoRef.FromWgs84(Greek.Replace(" +towgs84=-199.87,74.79,246.62,0,0,0,0", ""), 23.7348, 37.9755);
        Assert.Equal(476708.3840, ne, 0.001);
        Assert.Equal(4203129.8681, nn, 0.001);
        Assert.InRange(Math.Sqrt((ne - e) * (ne - e) + (nn - n) * (nn - n)), 320, 330);
        var known = GeoRef.Get("2100")!;
        Assert.Equal("EPSG:2100", known.Id);
        Assert.Equal("GGRS87 / Greek Grid", known.Name);
        Assert.Equal("Transverse Mercator", known.Projection);
        Assert.Contains(GeoRef.GreekGrid, GeoRef.Offered);
    }

    // PROJ 9.6 (pyproj 3.8): EPSG:4326 → EPSG:2100, over Greece (Thessaloniki, Heraklion, Lesbos, Corfu, Patras).
    [Theory]
    [InlineData(22.9444, 40.6401, 410590.3142, 4499055.4033)]
    [InlineData(25.1442, 35.3387, 603831.1353, 3910916.1182)]
    [InlineData(26.55, 39.1, 720364.6050, 4330682.2869)]
    [InlineData(20.2, 39.6, 173551.5590, 4389978.1933)]
    [InlineData(21.7346, 38.2466, 301609.0290, 4235315.2896)]
    public void The_Greek_Grid_matches_PROJ_both_ways(double lon, double lat, double e, double n)
    {
        var (x, y) = GeoRef.FromWgs84(GeoRef.GreekGrid, lon, lat);
        Assert.Equal(e, x, 0.001);
        Assert.Equal(n, y, 0.001);
        var (lo, la) = GeoRef.ToWgs84(GeoRef.GreekGrid, e, n);
        Assert.Equal(lon, lo, 1e-7);
        Assert.Equal(lat, la, 1e-7);
    }

    // PROJ 9.6 (pyproj 3.8), each PROJ string from WGS 84: the projections Lapin computes on other ellipsoids and shifts.
    [Theory]
    // Stereo 70 as epsg.io writes it: PROJ's +towgs84 rotations are the position vector's, the built-in's numbers.
    [InlineData("+proj=sterea +lat_0=46 +lon_0=25 +k=0.99975 +x_0=500000 +y_0=500000 +ellps=krass +towgs84=2.329,-147.042,-92.08,-0.309,0.325,0.497,5.69 +units=m +no_defs", 26.1025, 44.4268, 587904.3249, 325824.3903)]
    // British National Grid: a transverse Mercator from latitude 49°, Airy, seven parameters.
    [InlineData("+proj=tmerc +lat_0=49 +lon_0=-2 +k=0.9996012717 +x_0=400000 +y_0=-100000 +ellps=airy +towgs84=446.448,-125.157,542.06,0.15,0.247,0.842,-20.489 +units=m +no_defs", -0.1276, 51.5072, 530043.1950, 180358.2086)]
    // NTF / Lambert zone II: one standard parallel with a scale, Clarke 1880 (IGN).
    [InlineData("+proj=lcc +lat_1=49.5 +lat_0=49.5 +lon_0=0 +k_0=0.999877341 +x_0=600000 +y_0=200000 +ellps=clrk80ign +towgs84=-168,-60,320,0,0,0,0 +units=m +no_defs", 2.2945, 48.8584, 768393.0620, 131225.4223)]
    // Amersfoort / RD New: an oblique stereographic on Bessel, seven parameters.
    [InlineData("+proj=sterea +lat_0=52.15616055555555 +lon_0=5.38763888888889 +k=0.9999079 +x_0=155000 +y_0=463000 +ellps=bessel +towgs84=565.417,50.3319,465.552,-0.398957,0.343988,-1.8774,4.0725 +units=m +no_defs", 4.8952, 52.3702, 121492.6198, 487038.2227)]
    // Mercator on the WGS 84 ellipsoid, and Web Mercator's sphere.
    [InlineData("+proj=merc +lon_0=0 +k=1 +x_0=0 +y_0=0 +ellps=WGS84 +datum=WGS84 +units=m +no_defs", 23.7348, 37.9755, 2642145.8501, 4549670.2086)]
    [InlineData("+proj=merc +a=6378137 +b=6378137 +lat_ts=0 +lon_0=0 +x_0=0 +y_0=0 +k=1 +units=m +nadgrids=@null +wktext +no_defs", 23.7348, 37.9755, 2642145.8501, 4575965.3625)]
    [InlineData("+proj=utm +zone=34 +ellps=GRS80 +towgs84=0,0,0,0,0,0,0 +units=m +no_defs", 21.23, 45.75, 517889.4685, 5066297.1077)]
    public void Custom_systems_match_PROJ_both_ways(string proj, double lon, double lat, double e, double n)
    {
        var c = GeoRef.Get(proj)!;
        Assert.True(c.Custom);
        var (x, y) = GeoRef.FromWgs84(c.Id, lon, lat);
        Assert.Equal(e, x, 0.01);
        Assert.Equal(n, y, 0.01);
        var (lo, la) = GeoRef.ToWgs84(c.Id, x, y);
        Assert.Equal(lon, lo, 1e-7);
        Assert.Equal(lat, la, 1e-7);
        // The id is the string as Lapin writes it: read again, the same system.
        Assert.Equal(c.Id, GeoRef.Get(c.Id)!.Id);
        Assert.True(GeoRef.Same(proj, c.Id));
    }

    [Theory]
    [InlineData("+proj=omerc +lat_0=4 +lonc=102.25 +alpha=323.025 +k=0.99984 +x_0=804671 +y_0=0 +ellps=GRS80 +units=m", "+proj=omerc is not one of them")]
    [InlineData("+proj=lcc +lat_1=46.8 +lon_0=2.337 +k_0=0.99987742 +x_0=600000 +y_0=2200000 +ellps=clrk80ign +nadgrids=ntf_r93.gsb +units=m", "grid files")]
    [InlineData("+proj=tmerc +lon_0=24 +ellps=GRS80 +units=us-ft", "metres")]
    [InlineData("+init=epsg:2100", "+proj")]
    [InlineData("+proj=tmerc +lon_0=24 +ellps=GRS80 +towgs84=1,2", "3 values")]
    [InlineData("+proj=tmerc +lon_0=24 +k=0.9996", "needs an ellipsoid")]
    [InlineData("+proj=tmerc +lon_0=24 +ellps=GRS80 +gamma=3", "does not compute +gamma")]
    [InlineData("+proj=tmerc +lon_0=24 +datum=NAD27", "+datum=NAD27")]
    [InlineData("+proj=tmerc +lon_0=abc +ellps=GRS80", "needs a number")]
    [InlineData("EPSG:27572", "Lapin does not know the coordinate system")]
    public void What_Lapin_cannot_compute_is_refused_with_a_sentence(string proj, string says)
    {
        var e = Assert.Throws<ArgumentException>(() => GeoRef.Resolve(proj));
        Assert.Contains(says, e.Message);
        Assert.Null(GeoRef.Get(proj));
    }

    [Fact]
    public void A_custom_system_is_kept_in_the_project_with_its_name_in_one_undo_step()
    {
        var f = new Fixture();
        f.Run("project.location", new JsonObject { ["crs"] = "  " + Greek.Replace(" ", "  ") + " ", ["crsName"] = "Greek Grid (survey)" });
        var crs = Location.Crs(f.Model)!;
        Assert.Equal(ProjString.Parse(Greek).Proj, crs);
        Assert.Equal("Greek Grid (survey)", Location.CrsName(f.Model));
        Assert.Equal("Greek Grid (survey)", Location.CrsLabel(f.Model));
        f.Session.Undo();
        Assert.Null(Location.Crs(f.Model));
        Assert.Null(Location.CrsName(f.Model));
        // The base point's latitude and longitude tie it to the map in that system.
        f.Run("project.location", new JsonObject { ["crs"] = Greek, ["crsName"] = "Greek Grid (survey)", ["base"] = new JsonObject { ["latitude"] = 37.9755, ["longitude"] = 23.7348 } });
        var sv = Location.Survey(f.Model)!;
        Assert.Equal(476558.71, sv.Easting!.Value, 0.01);
        Assert.Equal(4202841.94, sv.Northing!.Value, 0.01);
        // Bad strings are refused with the parser's sentence; a name needs a custom system; a known system drops the name.
        var bad = Assert.Throws<CommandException>(() => f.Run("project.location", new JsonObject { ["crs"] = "+proj=omerc +ellps=GRS80" }));
        Assert.Contains("omerc", bad.Message);
        f.Run("project.location", new JsonObject { ["crs"] = "2100" });
        Assert.Equal(GeoRef.GreekGrid, Location.Crs(f.Model));
        Assert.Null(Location.CrsName(f.Model));
        Assert.Equal("EPSG:2100", Location.CrsLabel(f.Model));
        Assert.Throws<CommandException>(() => f.Run("project.location", new JsonObject { ["crsName"] = "Mine" }));
        // The check the dialog asks: what Lapin computes of a string, a point in it, or why it cannot.
        var q = (JsonObject)f.Session.Query("geo.crs", new JsonObject { ["crs"] = Greek, ["lon"] = 23.7348, ["lat"] = 37.9755 })!;
        Assert.Equal("tmerc", (string?)q["kind"]);
        Assert.Equal("GRS80", (string?)q["ellipsoid"]);
        Assert.Equal(476558.71, (double)q["e"]!, 0.01);
        Assert.Equal(3, ((JsonArray)q["towgs84"]!).Count(v => Math.Abs((double)v!) > 0));
        var why = (JsonObject)f.Session.Query("geo.crs", new JsonObject { ["crs"] = "+proj=tmerc +ellps=GRS80 +nadgrids=x.gsb" })!;
        Assert.Contains("grid files", (string?)why["error"]);
    }

    (StepFile File, IReadOnlyList<string> Notes) Export(Fixture f, string name)
    {
        var path = Path.Combine(_dir, name);
        var notes = IfcExport.Write(f.Session, path, null).Notes;
        return (StepFile.Read(path), notes);
    }

    [Fact]
    public void The_IFC_export_names_the_Greek_Grid_and_a_custom_system_and_the_import_takes_the_custom_one_back()
    {
        var f = new Fixture();
        f.Run("project.location", new JsonObject { ["crs"] = "EPSG:2100", ["survey"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["easting"] = 476558.71, ["northing"] = 4202841.94, ["elevation"] = 70 } });
        var (file, _) = Export(f, "greek.ifc");
        var mc = Assert.Single(file.OfType("IFCMAPCONVERSION"));
        var crs = file.Get(mc[1])!;
        Assert.Equal("EPSG:2100", IfcModel.Str(crs[0]));
        Assert.Equal("GGRS87 / Greek Grid", IfcModel.Str(crs[1]));
        Assert.Equal("Greek Geodetic Reference System 1987", IfcModel.Str(crs[2]));
        Assert.Equal("Transverse Mercator", IfcModel.Str(crs[4]));
        Assert.Equal(476558.71, IfcModel.Num(mc[2]), 1e-6);
        Assert.Equal(4202841.94, IfcModel.Num(mc[3]), 1e-6);

        f.Run("project.location", new JsonObject { ["crs"] = Greek, ["crsName"] = "My Greek grid" });
        var (custom, _) = Export(f, "custom.ifc");
        var cc = custom.Get(Assert.Single(custom.OfType("IFCMAPCONVERSION"))[1])!;
        Assert.Equal("My Greek grid", IfcModel.Str(cc[0]));
        Assert.Equal(ProjString.Parse(Greek).Proj, IfcModel.Str(cc[1]));
        Assert.Equal("Transverse Mercator", IfcModel.Str(cc[4]));

        // Another program's file naming the custom system and describing it by its PROJ string: taken with its name.
        var text = File.ReadAllText(Path.Combine(_dir, "custom.ifc"));
        var g = new Fixture();
        var result = IfcImport.Run(g.Session, Encoding.UTF8.GetBytes(StripIntent(text)), "custom.ifc", null, out _);
        Assert.Equal(ProjString.Parse(Greek).Proj, Location.Crs(g.Model));
        Assert.Equal("My Greek grid", Location.CrsName(g.Model));
        Assert.Contains(result.Notes, x => x.Contains("in My Greek grid"));
    }

    /// <summary>The file without Lapin's own intent on the project (so the import reads the map conversion as another program's).</summary>
    static string StripIntent(string text) => text.Replace("Lapin_Intent", "Other_Intent");
}
