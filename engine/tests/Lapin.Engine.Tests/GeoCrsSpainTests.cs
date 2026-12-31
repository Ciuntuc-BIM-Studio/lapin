using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Explicit coordinate systems at georeferenced imports (forum topic 645): ETRS89 / UTM for Spain (EPSG:25829–25831), the
/// project's own system kept for a file that names none, a file whose coordinates land far from the project refused unless
/// confirmed, the check the interface asks before importing, and Esri ASCII grids as terrain.
/// </summary>
public class GeoCrsSpainTests
{
    static Fixture F() => new(new ArchitectureModule(), new CivilModule());

    static string Dxf(params string[] entities) => "0\nSECTION\n2\nENTITIES\n" + string.Concat(entities) + "0\nENDSEC\n0\nEOF\n";
    static string Point(double x, double y, double z) => $"0\nPOINT\n8\nPCT\n10\n{x}\n20\n{y}\n30\n{z}\n";

    /// <summary>A project in ETRS89 / UTM 30N tied at Madrid: the survey point at the plan's origin on E 440 000, N 4 474 000.</summary>
    static Fixture Madrid()
    {
        var f = F();
        f.Run("project.location", new JsonObject
        {
            ["crs"] = "EPSG:25830",
            ["survey"] = new JsonObject { ["x"] = 0, ["y"] = 0, ["easting"] = 440000, ["northing"] = 4474000, ["elevation"] = 650 },
        });
        return f;
    }

    [Fact]
    public void ETRS89_UTM_zones_for_Spain_are_known_offered_and_agree_with_WGS84_UTM_to_the_millimetre()
    {
        foreach (var (code, zone) in new[] { (25829, 29), (25830, 30), (25831, 31) })
        {
            var crs = GeoRef.Get($"EPSG:{code}")!;
            Assert.Equal($"ETRS89 / UTM zone {zone}N", crs.Name);
            Assert.Equal("ETRS89", crs.Datum);
            Assert.Contains($"EPSG:{code}", GeoRef.Offered);
            // ETRS89 is WGS 84 to well under a metre (EPSG:1149, a null shift): the same place, the WGS 84 zone's numbers.
            var (lon, lat) = (-6.0 + (zone - 30) * 6 + 0.3, 40.4);
            var (e, n) = GeoRef.FromWgs84($"EPSG:{code}", lon, lat);
            var (ew, nw) = GeoRef.FromWgs84($"EPSG:{32600 + zone}", lon, lat);
            Assert.Equal(ew, e, 3);
            Assert.Equal(nw, n, 3);
            var (lon2, lat2) = GeoRef.ToWgs84($"EPSG:{code}", e, n);
            Assert.Equal(lon, lon2, 9);
            Assert.Equal(lat, lat2, 9);
        }
        // Madrid (Puerta del Sol) in 25830: about E 440 300, N 4 474 250.
        var (me, mn) = GeoRef.FromWgs84("EPSG:25830", -3.7038, 40.4168);
        Assert.InRange(me, 440000, 440600);
        Assert.InRange(mn, 4474000, 4474500);
        Assert.Null(GeoRef.Get("EPSG:25827"));
        Assert.Equal("ETRS89 / UTM zone 30N", GeoRef.Resolve("25830").Name);
    }

    [Fact]
    public void A_place_suggests_its_usual_system_and_an_ETRS89_project_exports_its_zone()
    {
        Assert.Equal("EPSG:25830", GeoRef.PlaceCrs(-3.70, 40.42));   // Madrid
        Assert.Equal("EPSG:25829", GeoRef.PlaceCrs(-8.54, 42.88));   // Santiago de Compostela
        Assert.Equal("EPSG:25831", GeoRef.PlaceCrs(2.17, 41.39));    // Barcelona
        Assert.Equal(GeoRef.Stereo70, GeoRef.PlaceCrs(26.10, 44.43)); // Bucharest, as projects there were always tied
        Assert.Equal("EPSG:32618", GeoRef.PlaceCrs(-74.0, 40.7));    // New York: WGS 84 UTM
        var f = Madrid();
        var tie = GeoRef.Tie(f.Model)!;
        Assert.Equal("30N", tie.Zone);
        Assert.Equal("EPSG:25830", tie.Known!.Id);
    }

    [Fact]
    public void A_survey_with_no_system_is_read_in_the_projects_own_not_in_a_zone_its_numbers_suggest()
    {
        // The numbers look like UTM; the guess alone would say zone 35 (Romania's): the project's 25830 is kept.
        var f = Madrid();
        var dxf = Dxf(Point(440100, 4474050, 651.2), Point(440130, 4474050, 651.8), Point(440110, 4474090, 652.4));
        var check = (JsonObject)f.Session.Query("civil.geoCheck", new JsonObject { ["kind"] = "dxfPoints", ["text"] = dxf })!;
        Assert.Equal("unknown", (string)check["status"]!);
        Assert.Equal("EPSG:25830", (string)check["from"]!);
        Assert.True((double)check["distanceKm"]! < 1);
        var r = (JsonObject)f.Run("civil.importDxfPoints", new JsonObject { ["text"] = dxf })!;
        Assert.Equal("EPSG:25830", (string)r["crs"]!);
        var pts = Terrains.Points(f.Model.Get((string)r["id"]!)!);
        Assert.Contains(pts, p => Math.Abs(p.X - 100) < 1e-6 && Math.Abs(p.Y - 50) < 1e-6);
        Assert.Equal("EPSG:25830", Location.Crs(f.Model));
    }

    [Fact]
    public void A_file_in_the_wrong_zone_is_refused_until_confirmed_and_one_in_a_neighbouring_zone_is_converted()
    {
        var f = Madrid();
        // Zone 30 numbers declared as zone 29: read so they land hundreds of kilometres away.
        var dxf = Dxf(Point(440100, 4474050, 651.2), Point(440130, 4474050, 651.8), Point(440110, 4474090, 652.4));
        var check = (JsonObject)f.Session.Query("civil.geoCheck", new JsonObject { ["kind"] = "dxfPoints", ["text"] = dxf, ["crs"] = "EPSG:25829" })!;
        Assert.Equal("inconsistent", (string)check["status"]!);
        Assert.True((double)check["distanceKm"]! > 100);
        var refused = Assert.Throws<CommandException>(() => f.Run("civil.importDxfPoints", new JsonObject { ["text"] = dxf, ["crs"] = "EPSG:25829" }));
        Assert.Contains("confirm", refused.Message);
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.GeographicElement), Terrains.IsTerrain);
        // Confirmed, it goes where the user said.
        f.Run("civil.importDxfPoints", new JsonObject { ["text"] = dxf, ["crs"] = "EPSG:25829", ["confirm"] = true });
        Assert.Single(f.Model.OfClass(IfcClass.GeographicElement), Terrains.IsTerrain);

        // The same place in zone 29's numbers, named so, is converted into the project's zone 30 and lands where it is.
        var g = Madrid();
        var (e30, n30) = (440100.0, 4474050.0);
        var (e29, n29) = GeoRef.Convert("EPSG:25830", "EPSG:25829", e30, n30);
        var near = Dxf(Point(e29, n29, 651), Point(e29 + 30, n29, 652), Point(e29, n29 + 30, 653));
        Assert.Equal("ok", (string)((JsonObject)g.Session.Query("civil.geoCheck", new JsonObject { ["kind"] = "dxfPoints", ["text"] = near, ["crs"] = "EPSG:25829" })!)["status"]!);
        var r = (JsonObject)g.Run("civil.importDxfPoints", new JsonObject { ["text"] = near, ["crs"] = "EPSG:25829" })!;
        var first = Terrains.Points(g.Model.Get((string)r["id"]!)!).MinBy(p => p.X * p.X + p.Y * p.Y)!;
        Assert.Equal(100, first.X, 2);
        Assert.Equal(50, first.Y, 2);
    }

    [Fact]
    public void A_project_with_no_system_takes_the_zone_of_its_place_for_UTM_numbers()
    {
        var f = F();
        // The base point's latitude and longitude in Seville, no system yet.
        f.Run("project.location", new JsonObject { ["base"] = new JsonObject { ["latitude"] = 37.389, ["longitude"] = -5.984 } });
        var (e, n) = GeoRef.FromWgs84("EPSG:25830", -5.984, 37.389);
        var dxf = Dxf(Point(e, n, 10), Point(e + 30, n, 11), Point(e, n + 30, 12));
        var check = (JsonObject)f.Session.Query("civil.geoCheck", new JsonObject { ["kind"] = "dxfPoints", ["text"] = dxf })!;
        Assert.Equal("unknown", (string)check["status"]!);
        Assert.Equal("EPSG:25830", (string)check["from"]!);
        Assert.False((bool)check["tied"]!);
    }

    const string Asc = """
        ncols        4
        nrows        3
        xllcorner    440000.0
        yllcorner    4474000.0
        cellsize     5.0
        NODATA_value -9999
        651.0 651.5 652.0 652.5
        650.5 651.0 -9999 652.0
        650.0 650.5 651.0 651.5
        """;

    [Fact]
    public void An_Esri_ASCII_grid_reads_its_cells_from_the_north_row_down_with_nodata_and_its_prj()
    {
        var g = AscGrid.Read(Asc);
        Assert.Equal(4, g.Width);
        Assert.Equal(3, g.Height);
        Assert.Equal(651.0, g.At(0, 0));
        Assert.True(double.IsNaN(g.At(2, 1)));
        Assert.Equal(651.5, g.At(3, 2));
        // The north-west cell's centre: half a cell in from the lower-left corner, two rows up.
        var (x, y) = g.MapAt(0, 0);
        Assert.Equal(440002.5, x, 9);
        Assert.Equal(4474012.5, y, 9);
        var (x2, y2) = g.MapAt(3, 2);
        Assert.Equal(440017.5, x2, 9);
        Assert.Equal(4474002.5, y2, 9);
        // xllcenter: the lower-left cell's centre itself.
        var centred = AscGrid.Read(Asc.Replace("xllcorner", "xllcenter").Replace("yllcorner", "yllcenter"));
        Assert.Equal(440000, centred.MapAt(0, 2).X, 9);
        Assert.Equal(4474000, centred.MapAt(0, 2).Y, 9);
        Assert.Throws<FormatException>(() => AscGrid.Read(Asc.Replace("651.5 652.0 652.5\n", "651.5\n")));
        Assert.True(AscGrid.Looks(Asc));
        Assert.Equal("EPSG:25830", AscGrid.CrsOfPrj("""PROJCS["ETRS_1989_UTM_Zone_30N",GEOGCS["GCS_ETRS_1989",DATUM["D_ETRS_1989",SPHEROID["GRS_1980",6378137.0,298.257222101]]],PROJECTION["Transverse_Mercator"]]"""));
        Assert.Equal("EPSG:25831", AscGrid.CrsOfPrj("""PROJCRS["ETRS89 / UTM zone 31N",BASEGEOGCRS["ETRS89"],ID["EPSG",25831]]"""));
        Assert.Null(AscGrid.CrsOfPrj("""PROJCS["Local grid"]"""));
    }

    [Fact]
    public void An_Esri_ASCII_grid_makes_a_terrain_in_the_projects_system_with_its_heights()
    {
        var f = Madrid();
        var check = (JsonObject)f.Session.Query("civil.geoCheck", new JsonObject { ["kind"] = "dem", ["asc"] = Asc })!;
        Assert.Equal("unknown", (string)check["status"]!);
        Assert.Equal("EPSG:25830", (string)check["from"]!);
        var r = (JsonObject)f.Run("civil.importDem", new JsonObject { ["asc"] = Asc, ["prj"] = """PROJCS["ETRS_1989_UTM_Zone_30N"]""", ["maxError"] = 0.01 })!;
        Assert.Equal(4, (int)r["gridWidth"]!);
        var t = f.Model.Get((string)r["id"]!)!;
        var pts = Terrains.Points(t);
        Assert.True(pts.Count >= 3);
        // The grid's south-west cell centre at plan (2.5, 2.5), 650 m high; the survey's 650 m is the datum it keeps.
        Assert.Contains(pts, p => Math.Abs(p.X - 2.5) < 1e-6 && Math.Abs(p.Y - 2.5) < 1e-6);
        Assert.Throws<CommandException>(() => f.Run("civil.importDem", new JsonObject { ["asc"] = "ncols 2\nnrows 2\n" }));
    }
}
