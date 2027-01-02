using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Civil;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>A GNSS job in RW5 (issue #293): its stored points, codes, precision, system and heights; and the terrain made from it.</summary>
public class Rw5Tests
{
    static Fixture F() => new(new ArchitectureModule(), new CivilModule());

    /// <summary>
    /// A job as CHC LandStar writes it (its grid record behind "--", beside the raw GPS one, and the averaging statistics after it),
    /// with made-up points: four spot heights, a wall shot, a poor shot and a point stored twice. UTM zone 32N on WGS 84, no geoid.
    /// </summary>
    const string LandStar = """
        JB,NMsample job,DT10-14-2026,TM14:12:53
        MO,AD0,UN1.0,SF1.00000000,EC0,EO0.0,AU0
        --Software Version 8.3.1
        User Defined: UTM WGS 84 UTM zone 32N
        WGS84/32 CM 9.0N
        --Localization File: None
        --Geoid Separation File: None
        --Entered Rover HR: 2.0000 m,Vertical
        LS,HR2.0769
        BP,base_1,LA45.090000000000,LN10.160000000000,EL103.1000,AG0.0,PA0.0,ATAPC,SRROVER,--
        GPS,PN1,LA45.084701435422,LN10.161931865712,EL102.076900,--spot height
        --GS,PN1,N 5000000.0000,E 600000.0000,EL100.0000,--spot height
        G0,2026/10/14 14:17:07,(Average) - Base ID read at rover: base_1
        --Valid Readings: 25 of 25
        --Fixed Readings: 25 of 25
        --Nor Avg: 5000000.0000 SD: 0.0146
        --Eas Avg: 600000.0000 SD: 0.0104
        --Elv Avg: 100.0000 SD: 0.0010
        --GS,PN2,N 5000000.0000,E 600030.0000,EL101.0000,--spot height
        --Fixed Readings: 25 of 25
        --Elv Avg: 101.0000 SD: 0.0040
        --GS,PN3,N 5000030.0000,E 600000.0000,EL102.0000,--spot height
        --GS,PN4,N 5000030.0000,E 600030.0000,EL103.0000,--spot height
        --GS,PN5,N 5000015.0000,E 600015.0000,EL95.0000,--wall
        --GS,PN6,N 5000010.0000,E 600010.0000,EL110.0000,--spot height
        --Fixed Readings: 20 of 25
        --Elv Avg: 110.0000 SD: 0.2810
        --GS,PN4,N 5000030.0000,E 600030.0000,EL103.5000,--spot height
        """;

    [Fact]
    public void A_LandStar_job_reads_its_points_codes_precision_system_and_heights()
    {
        Assert.True(Rw5.Is(LandStar));
        var job = Rw5.Read(LandStar);
        Assert.Equal("sample job", job.Name);
        Assert.Equal("EPSG:32632", job.Crs);
        Assert.False(job.Localized);
        Assert.False(job.Geoid);           // no geoid file: the heights are ellipsoidal
        Assert.Equal("m", job.Unit);
        // Six points, each once, in file order; PN4 stored again keeps its last record.
        Assert.Equal(["1", "2", "3", "4", "5", "6"], job.Points.Select(p => p.Name));
        Assert.Equal(103.5, job.Points[3].Z);
        var p1 = job.Points[0];
        Assert.Equal((600000.0, 5000000.0, 100.0), (p1.E, p1.N, p1.Z));
        Assert.Equal("spot height", p1.Code);
        Assert.Equal(0.0146, p1.SigmaH);
        Assert.Equal(0.0010, p1.SigmaZ);
        Assert.False(p1.Float);
        Assert.Equal("wall", job.Points[4].Code);
        Assert.Null(job.Points[4].SigmaZ);  // not averaged: no statistics, nothing guessed
        Assert.Equal(0.281, job.Points[5].SigmaZ);
        Assert.True(job.Points[5].Float);   // 20 of 25 readings fixed
    }

    [Fact]
    public void Plain_Carlson_records_in_feet_a_localized_grid_and_a_geoid_are_read_as_said()
    {
        var text = """
            JB,NMfeet,DT01-01-2026
            MO,AD0,UN0,SF1.00000000
            --Localization File: site.loc
            --Geoid Separation File: geoid.bin
            SP,PN100,N 1000.000,E 2000.000,EL50.000,--CP
            GS,PN101,N 1010.000,E 2000.000,EL51.000,--TOE
            """;
        var job = Rw5.Read(text);
        Assert.True(job.Localized);
        Assert.True(job.Geoid);
        Assert.Null(job.Crs);              // a localized grid is no published system
        Assert.Equal("ft", job.Unit);
        Assert.Equal(2000 * 0.3048, job.Points[0].E, 9);
        Assert.Equal(51 * 0.3048, job.Points[1].Z, 9);
        Assert.Equal(["CP", "TOE"], job.Points.Select(p => p.Code));
        Assert.False(Rw5.Is("x y z\n1 2 3\n"));
    }

    [Fact]
    public void A_job_makes_a_terrain_in_its_own_UTM_zone_from_the_codes_and_shots_chosen()
    {
        var f = F();
        var codes = (JsonObject)f.Session.Query("civil.rw5Codes", new JsonObject { ["text"] = LandStar })!;
        Assert.Equal("EPSG:32632", (string)codes["crs"]!);
        Assert.True((bool)codes["ellipsoidal"]!);
        var list = ((JsonArray)codes["codes"]!).Select(c => ((string)c!["code"]!, (int)c["points"]!)).ToList();
        Assert.Equal([("spot height", 5), ("wall", 1)], list);

        // The ground only, and no shot worse than 10 cm in height: PN5 (wall) and PN6 (σz 0.281 m) stay out.
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height"), ["maxSigmaZ"] = 0.10 })!;
        Assert.Equal(4, (int)r["points"]!);
        Assert.Equal(1, (int)r["leftByCode"]!);
        Assert.Equal(["6"], ((JsonArray)r["leftBySigma"]!).Select(x => (string)x!));
        Assert.True((bool)r["ellipsoidal"]!);
        // The project now stands on the job's zone (UTM 32N, not the zone a guess from the numbers would give), its survey point on the first point.
        Assert.Equal("EPSG:32632", Location.Crs(f.Model));
        Assert.Equal("EPSG:32632", (string)r["crs"]!);
        Assert.Equal("sample job", f.Model.Get((string)r["id"]!)!.Name);
        var pts = Terrains.Points(f.Model.Get((string)r["id"]!)!);
        Assert.Contains(pts, p => Math.Abs(p.X) < 1e-9 && Math.Abs(p.Y) < 1e-9 && Math.Abs(p.Z - 100) < 1e-9);
        // The coordinates are the file's: a plan point maps back to its easting and northing.
        var (e, n) = GeoRef.ToMap(f.Model, new Vec2(30, 30));
        Assert.Equal(600030, e, 6);
        Assert.Equal(5000030, n, 6);

        // All codes, no precision limit: every point goes in.
        var g = F();
        var all = (JsonObject)g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar })!;
        Assert.Equal(6, (int)all["points"]!);
        Assert.Equal(0, (int)all["leftByCode"]!);

        // Too few left, or not an RW5 file: refused, nothing made.
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("wall") }));
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = "1 2 3\n4 5 6\n7 8 9\n" }));
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["maxSigmaZ"] = 0 }));
        // Arguments that do not read are refused, never taken as "all" or "no limit".
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["maxSigmaZ"] = "abc" }));
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray(1, 2) }));
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = "spot height" }));
    }

    [Fact]
    public void A_job_with_a_byte_order_mark_Windows_line_ends_numbers_without_a_space_and_a_point_stored_twice_on_the_same_spot_reads_and_builds()
    {
        var text = "\uFEFFJB,NMwin\r\nMO,AD0,UN1\r\n--UTM WGS 84 UTM zone 33N\r\n"
            + "GS,PN1,N4500000.000,E400000.000,EL10.000,--GR\r\n"
            + "GS,PN2,N4500010.000,E400000.000,EL11.000,--GR\r\n"
            + "GS,PN3,N4500000.000,E400010.000,EL12.000,--GR\r\n"
            + "GS,PN4,N4500000.000,E400010.000,EL12.000,--GR\r\n"   // the same spot again, under another name
            + "GS,PN5,N4500010.000,E400010.000,EL13.000,--GR\r\n"
            + "GS,PN6,N bad,E400010.000,EL13.000,--GR\r\n";         // a number that does not read: skipped
        var job = Rw5.Read(text);
        Assert.Equal("win", job.Name);
        Assert.Equal("EPSG:32633", job.Crs);
        Assert.Equal(["1", "2", "3", "4", "5"], job.Points.Select(p => p.Name));
        Assert.Equal("GR", job.Points[0].Code);
        Assert.Equal(4500010, job.Points[1].N);
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text })!;
        Assert.Equal(5, (int)r["points"]!);
        Assert.Equal("EPSG:32633", Location.Crs(f.Model));
    }
    [Fact]
    public void A_localized_job_with_map_sized_coordinates_is_never_guessed_its_numbers_are_kept_and_the_system_said_unknown()
    {
        // Review of #325: a localized grid names no published system. Its numbers look like UTM 32N, which a guess would read as
        // EPSG:32635; the import must not guess, must keep the numbers, and must say the system is unknown.
        var text = """
            JB,NMlocalized
            MO,AD0,UN1
            --UTM WGS 84 UTM zone 32N
            --Localization File: site.loc
            GS,PN1,N 5000000.000,E 600000.000,EL100.000,--GR
            GS,PN2,N 5000000.000,E 600030.000,EL101.000,--GR
            GS,PN3,N 5000030.000,E 600000.000,EL102.000,--GR
            GS,PN4,N 5000030.000,E 600030.000,EL103.000,--GR
            """;
        Assert.Null(Rw5.Read(text).Crs);
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text })!;
        Assert.True((bool)r["unknownSystem"]!);
        Assert.True((bool)r["localized"]!);
        Assert.Null(Location.Crs(f.Model));          // no system set on the project
        Assert.False(r.ContainsKey("crs"));
        // The numbers are the file's: the survey point on the first, the others where the file puts them.
        var (e, n) = GeoRef.ToMap(f.Model, new Vec2(30, 30));
        Assert.Equal(600030, e, 6);
        Assert.Equal(5000030, n, 6);
        // A system asked for that Lapin does not know is refused, not guessed around.
        Assert.Throws<CommandException>(() => F().Run("civil.importRw5", new JsonObject { ["text"] = text, ["crs"] = "EPSG:999999" }));
        // A system asked for that Lapin knows is used.
        var g = F();
        g.Run("civil.importRw5", new JsonObject { ["text"] = text, ["crs"] = "EPSG:32632" });
        Assert.Equal("EPSG:32632", Location.Crs(g.Model));
    }

    [Fact]
    public void Replacing_points_is_refused_on_a_terrain_that_keeps_its_files_triangles_and_takes_the_patchs_edge_on_any_other()
    {
        // A 3 × 3 LandXML terrain (step 20) with its triangles; the job covers its corner (0, 0).
        var f = F();
        var pts = string.Join("", from i in Enumerable.Range(0, 3) from j in Enumerable.Range(0, 3) select $"<P id=\"{i * 3 + j + 1}\">{j * 20} {i * 20} {i * 2 + j}</P>");
        var faces = string.Join("", from i in Enumerable.Range(0, 2) from j in Enumerable.Range(0, 2) let a = i * 3 + j + 1
                                    select $"<F>{a} {a + 3} {a + 4}</F><F>{a} {a + 4} {a + 1}</F>");
        var xml = $"<LandXML xmlns=\"http://www.landxml.org/schema/LandXML-1.2\"><Surfaces><Surface name=\"Ground\"><Definition surfType=\"TIN\"><Pnts>{pts}</Pnts><Faces>{faces}</Faces></Definition></Surface></Surfaces></LandXML>";
        var id = (string)f.Run("civil.importLandXml", new JsonObject { ["text"] = xml })!["ids"]![0]!;
        var before = f.Model.Get(id)!.Attrs.ToJsonString();
        static string Square(double x0, double y0, double x1, double y1) => FormattableString.Invariant(
            $"JB,NMpatch\nMO,AD0,UN1\nGS,PN1,N {y0},E {x0},EL50,--GR\nGS,PN2,N {y0},E {x1},EL50,--GR\nGS,PN3,N {y1},E {x1},EL50,--GR\nGS,PN4,N {y1},E {x0},EL50,--GR");
        Assert.Throws<CommandException>(() => f.Run("civil.importRw5", new JsonObject { ["text"] = Square(-5, -5, 5, 5), ["terrainId"] = id, ["replaceInside"] = true }));
        // Added beside it, with nothing to replace, they would have no surface under them: refused too.
        Assert.Throws<CommandException>(() => f.Run("civil.importRw5", new JsonObject { ["text"] = Square(60, 60, 70, 70), ["terrainId"] = id }));
        Assert.Equal(before, f.Model.Get(id)!.Attrs.ToJsonString());
        // A terrain of points alone: the old points on every corner of the patch go too, one point a place, with the new height.
        var made = (string)f.Run("civil.importRw5", new JsonObject { ["text"] = Square(0, 0, 10, 10) })!["id"]!;
        f.Run("civil.importRw5", new JsonObject { ["text"] = Square(0, 0, 10, 10).Replace("EL50", "EL60"), ["terrainId"] = made, ["replaceInside"] = true });
        var now = Terrains.Points(f.Model.Get(made)!);
        Assert.Equal(4, now.Count);
        Assert.All(now, p => Assert.Equal(60, p.Z));
        // A surveyed point on the patch's edge, where no new one stands, stays.
        var edge = (string)f.Run("civil.importRw5", new JsonObject { ["text"] = Square(10, 0, 20, 5) })!["id"]!;
        f.Run("civil.importRw5", new JsonObject { ["text"] = Square(0, 0, 10, 10).Replace("EL50", "EL60"), ["terrainId"] = edge, ["replaceInside"] = true });
        var seam = Terrains.Points(f.Model.Get(edge)!);
        Assert.Contains(seam, p => p.X == 10 && p.Y == 5 && p.Z == 50);
        Assert.Equal(60, Assert.Single(seam, p => p.X == 10 && p.Y == 0).Z);
    }

    [Fact]
    public void The_points_without_a_code_can_be_chosen_alone()
    {
        var text = """
            JB,NMmixed
            MO,AD0,UN1
            GS,PN1,N 0.000,E 0.000,EL1.000
            GS,PN2,N 0.000,E 10.000,EL1.000
            GS,PN3,N 10.000,E 0.000,EL1.000
            GS,PN4,N 5.000,E 5.000,EL9.000,--wall
            """;
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["codes"] = new JsonArray("") })!;
        Assert.Equal(3, (int)r["points"]!);
        Assert.Equal(1, (int)r["leftByCode"]!);
    }

    static string Job(params string[] header) => string.Join("\n", ["JB,NMx", "MO,AD0,UN1", .. header,
        "GS,PN1,N 4850000.000,E 680000.000,EL1.000,--GR", "GS,PN2,N 4850000.000,E 680030.000,EL2.000,--GR", "GS,PN3,N 4850030.000,E 680000.000,EL3.000,--GR"]);

    [Theory]
    // WGS 84 / UTM: known. The same zone on another datum, a national grid: named, never taken for WGS 84.
    [InlineData("User Defined: UTM WGS 84 UTM zone 32N", "WGS84/32 CM 9.0N", "EPSG:32632", null, false)]
    [InlineData("User Defined: Monte Mario Italy 1", "--Localization File: None", null, "Monte Mario Italy 1", false)]
    [InlineData("User Defined: GDA2020 UTM zone 55S", "WGS84/55 CM 147.0E", null, "GDA2020 UTM zone 55S", false)]
    [InlineData("--UTM WGS 84 UTM zone 32N", "--Software Version 8", "EPSG:32632", null, false)]
    [InlineData("Projection: UTM zone 33N", "Datum: WGS 84", "EPSG:32633", null, false)]
    // The ETRS89 zones Lapin knows (forum topic 645), said as such; another realization, or one outside Europe, is not one of them.
    [InlineData("User Defined: ETRS89 / UTM zone 32N", "--Localization File: None", "EPSG:25832", null, false)]
    [InlineData("User Defined: ETRS89 / UTM zone 32N", "--Localization File: site.loc", null, "ETRS89 / UTM zone 32N", true)]
    [InlineData("User Defined: ETRF2000 UTM zone 32N", "--Localization File: None", null, "ETRF2000 UTM zone 32N", false)]
    [InlineData("User Defined: ETRS89 / UTM zone 55N", "--Localization File: None", null, "ETRS89 / UTM zone 55N", false)]
    // Italy's network, RDN2008: its three zones; one of them with another datum's beside it is two systems.
    [InlineData("User Defined: RDN2008 UTM zone 32N", "WGS84/32 CM 9.0N", "EPSG:7791", null, false)]
    [InlineData("User Defined: RDN2008 / UTM zone 33N", "--Localization File: None", "EPSG:7792", null, false)]
    [InlineData("User Defined: RDN2008 / UTM zone 31N", "--Localization File: None", null, "RDN2008 / UTM zone 31N", false)]
    [InlineData("User Defined: RDN2008 / UTM zone 32N", "Projection: ETRS89 / UTM zone 32N", null, "RDN2008 / UTM zone 32N; ETRS89 / UTM zone 32N", false)]
    // No system named, whatever the instrument: none said.
    [InlineData("User Defined: Local", "--Software Version 8", null, null, false)]
    [InlineData("User Defined: None", "--Scale Point not used", null, null, false)]
    [InlineData("--Software Version 8", "--Geoid Separation File: None", null, null, false)]
    // Moved by a localization, or scaled to the ground: no longer the system's own coordinates.
    [InlineData("User Defined: UTM WGS 84 UTM zone 32N", "--Localization File: site.loc", null, "UTM WGS 84 UTM zone 32N", true)]
    [InlineData("User Defined: UTM WGS 84 UTM zone 32N", "--Scale Point: 1", null, "UTM WGS 84 UTM zone 32N", true)]
    public void The_system_is_what_the_file_says_not_what_the_instrument_suggests(string a, string b, string? crs, string? named, bool localized)
    {
        var job = Rw5.Read(Job(a, b));
        Assert.Equal((crs, named, localized), (job.Crs, job.SystemName, job.Localized));
    }

    [Fact]
    public void Sessions_in_two_systems_give_none()
    {
        // A comment that is another datum's name, after the points too; a note that only mentions one is a note.
        var rdn = Job("User Defined: RDN2008 / UTM zone 32N");
        Assert.Null(Rw5.Read(rdn + "\n--ETRS89\n").Crs);
        Assert.Equal("EPSG:7791", Rw5.Read(rdn + "\n--checked on the ETRS89 pillar\n").Crs);
        var job = Rw5.Read(Job("User Defined: UTM WGS 84 UTM zone 32N") + "\nUser Defined: UTM WGS 84 UTM zone 33N\n");
        Assert.Null(job.Crs);
        Assert.Contains("33N", job.SystemName);
        // As a comment, or a session that says it is local: unsure as well.
        Assert.Null(Rw5.Read(Job("User Defined: UTM WGS 84 UTM zone 32N") + "\n--UTM WGS 84 UTM zone 33N\n").Crs);
        Assert.Null(Rw5.Read(Job("User Defined: UTM WGS 84 UTM zone 32N") + "\nUser Defined: Local\n").Crs);
        // The same system written again at each session stays that system.
        Assert.Equal("EPSG:32632", Rw5.Read(Job("User Defined: UTM WGS 84 UTM zone 32N") + "\nUser Defined: UTM WGS 84 UTM zone 32N\n").Crs);
    }

    [Fact]
    public void An_unnamed_job_read_in_a_georeferenced_project_says_so_and_shots_not_computed_are_counted()
    {
        var f = F();
        var known = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = Job("User Defined: UTM WGS 84 UTM zone 32N") })!;
        Assert.False(known.ContainsKey("unknownSystem"));
        Assert.False(known.ContainsKey("asProject"));
        // PN2 has its coordinates; 10 and 11 are angles and distances only (11 shot twice).
        var ts = Job() + "\nSS,OP1,FP2,AR10.0000,ZE90.0000,SD30.000,--GR\nSS,OP1,FP10,AR10.0000,ZE90.0000,SD30.000,--GR\nSS,OP1,FP11,AR20.0000,ZE90.0000,SD30.000,--GR\nSS,OP1,FP11,AR20.0000,ZE90.0000,SD30.000,--GR";
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = ts })!;
        Assert.True((bool)r["unknownSystem"]!);
        Assert.True((bool)r["asProject"]!);
        Assert.Equal(2, (int)r["unreduced"]!);
        // In a project with no place on the map there is no project system to read it in.
        Assert.False(((JsonObject)F().Run("civil.importRw5", new JsonObject { ["text"] = ts })!).ContainsKey("asProject"));
    }

    /// <summary>An angle as the format writes it (DD.MMSSsss).</summary>
    static string Dms(double v)
    {
        var d = Math.Floor(v); var m = Math.Floor((v - d) * 60); var sec = ((v - d) * 60 - m) * 60;
        return (d + m / 100 + sec / 10000).ToString("F13", System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>A GNSS job with its raw positions: made-up points near (600000, 5000000) in UTM 32N, the grid moved by (dx, dy).</summary>
    static string Gnss(double dx, double dy, bool lastHasGps = true)
    {
        var lines = new List<string> { "JB,NMg", "MO,AD0,UN1", "User Defined: UTM WGS 84 UTM zone 32N", "--Localization File: None" };
        (double E, double N)[] at = [(600000, 5000000), (600030, 5000000), (600000, 5000030)];
        for (var i = 0; i < at.Length; i++)
        {
            var (lon, lat) = GeoRef.ToWgs84("EPSG:32632", at[i].E, at[i].N);
            if (i < 2 || lastHasGps) lines.Add($"GPS,PN{i + 1},LA{Dms(lat)},LN{Dms(lon)},EL150.0,--GR");
            lines.Add(FormattableString.Invariant($"--GS,PN{i + 1},N {at[i].N + dy:F4},E {at[i].E + dx:F4},EL{100 + i}.0000,--GR"));
        }
        return string.Join("\n", lines);
    }

    [Fact]
    public void A_georeferenced_job_can_be_taken_in_local_coordinates_its_numbers_kept()
    {
        var text = Gnss(0, 0);
        Assert.Equal("EPSG:32632", (string?)((JsonObject)F().Session.Query("civil.rw5Codes", new JsonObject { ["text"] = text })!)["mapCrs"]);
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "local" })!;
        Assert.Equal("local", (string?)r["placement"]);
        Assert.False(r.ContainsKey("unknownSystem"));
        // The project had no place on the map: its survey point was set, and that is said (once: the next one finds it there).
        Assert.True((bool)r["surveyPointSet"]!);
        Assert.False(((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "local" })!).ContainsKey("surveyPointSet"));
        Assert.Null(Location.Crs(f.Model));
        var (e, n) = GeoRef.ToMap(f.Model, new Vec2(30, 0));
        Assert.Equal((600030.0, 5000000.0), (Math.Round(e, 6), Math.Round(n, 6)));
        // The same job on the map next, in the project it anchored: the project gets the system, the points stay where they were.
        var again = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map" })!;
        Assert.Equal("EPSG:32632", (string?)again["crs"]);
        Assert.Equal("EPSG:32632", Location.Crs(f.Model));
        var (p0, p1) = (Terrains.Points(f.Model.Get((string)r["id"]!)!), Terrains.Points(f.Model.Get((string)again["id"]!)!));
        Assert.All(p0.Zip(p1), z => Assert.True((z.First - z.Second).Length < 1e-6));
        // A project on a grid of its own, far from there: not given that system.
        var own = F();
        own.Run("civil.importRw5", new JsonObject { ["text"] = Gnss(300000 - 600000, 300000 - 5000000), ["placement"] = "local" });
        Assert.Throws<CommandException>(() => own.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map" }));
        Assert.Null(Location.Crs(own.Model));
        // Not said: as the job is, georeferenced.
        var g = F();
        Assert.Equal("map", (string?)((JsonObject)g.Run("civil.importRw5", new JsonObject { ["text"] = text })!)["placement"]);
        Assert.Equal("EPSG:32632", Location.Crs(g.Model));
        Assert.Throws<CommandException>(() => F().Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "moon" }));
    }

    [Fact]
    public void A_base_on_local_coordinates_is_found_from_the_raw_positions_and_can_be_georeferenced_from_them()
    {
        // The header says UTM 32N, the grid is the base's own (1000, 1000): local, whatever the header says.
        var text = Gnss(1000 - 600000, 1000 - 5000000);
        var job = Rw5.Read(text);
        Assert.Null(job.Crs);
        Assert.True(job.Localized);
        Assert.Equal("EPSG:32632", job.MapCrs);
        // By itself: local, the file's numbers.
        var f = F();
        Assert.Equal("local", (string?)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text })!)["placement"]);
        Assert.Null(Location.Crs(f.Model));
        // Asked for on the map: from the GPS positions, the heights the file's grid ones (not the raw 150).
        var g = F();
        var r = (JsonObject)g.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map" })!;
        Assert.True((bool)r["fromGps"]!);
        Assert.Equal("EPSG:32632", Location.Crs(g.Model));
        var first = Terrains.Points(g.Model.Get((string)r["id"]!)!)[1];
        var (e, n) = GeoRef.ToMap(g.Model, first.Xy);
        Assert.Equal(600030, e, 3);
        Assert.Equal(5000000, n, 3);
        Assert.Equal(101, first.Z, 6);
        // A point stored again elsewhere without a new raw position has none: the old shot's is not its own.
        Assert.NotNull(Rw5.Read(text + "\n--GS,PN3,N 1030.0000,E 1000.0000,EL102.5000,--GR").Points[2].Gps);
        Assert.Null(Rw5.Read(text + "\n--GS,PN3,N 1040.0000,E 1000.0000,EL102.5000,--GR").Points[2].Gps);
        Assert.Null(Rw5.Read(text + "\n--GS,PN3,N 1040.0000,E 1000.0000,EL102.5000,--GR").MapCrs);
        // A point without a position (a total-station one among them): only local, and said when asked for otherwise.
        var mixed = Gnss(1000 - 600000, 1000 - 5000000, lastHasGps: false);
        Assert.Null(Rw5.Read(mixed).MapCrs);
        Assert.Throws<CommandException>(() => F().Run("civil.importRw5", new JsonObject { ["text"] = mixed, ["placement"] = "map" }));
    }

    static JsonObject Check(Fixture f, string text, string? placement = null)
    {
        var a = new JsonObject { ["kind"] = "rw5", ["text"] = text };
        if (placement != null) a["placement"] = placement;
        return (JsonObject)f.Session.Query("civil.geoCheck", a)!;
    }

    [Fact]
    public void A_job_far_from_the_project_is_refused_until_confirmed_as_the_other_imports_are()
    {
        // A project in UTM 32N; the same grid 200 km east, with no raw positions to contradict it.
        var here = Job("User Defined: UTM WGS 84 UTM zone 32N");
        var there = here.Replace("E 680", "E 880");
        var f = F();
        Assert.Equal("ok", (string?)Check(f, here)["status"]);
        f.Run("civil.importRw5", new JsonObject { ["text"] = here });
        Assert.Equal("ok", (string?)Check(f, here)["status"]);
        var far = Check(f, there);
        Assert.Equal("inconsistent", (string?)far["status"]);
        Assert.Equal(200, (double)far["distanceKm"]!, 0);
        var n = f.Model.OfClass(IfcClass.GeographicElement).Count();
        Assert.Throws<CommandException>(() => f.Run("civil.importRw5", new JsonObject { ["text"] = there }));
        Assert.Equal(n, f.Model.OfClass(IfcClass.GeographicElement).Count());
        // Confirmed: placed where its coordinates say.
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = there, ["confirm"] = true })!;
        var (e, _) = GeoRef.ToMap(f.Model, Terrains.Points(f.Model.Get((string)r["id"]!)!)[0].Xy);
        Assert.InRange(e, 879999.999, 880030.001);
    }

    [Fact]
    public void A_job_placed_from_its_raw_positions_is_checked_by_those_never_by_its_local_numbers()
    {
        var text = Gnss(1000 - 600000, 1000 - 5000000);
        // In a project beside it: fits, and the check changes nothing of what the import does.
        var f = F();
        f.Run("civil.importRw5", new JsonObject { ["text"] = Gnss(0, 0) });
        Assert.Equal("ok", (string?)Check(f, text, "map")["status"]);
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map" })!;
        Assert.True((bool)r["fromGps"]!);
        // In a project elsewhere: far, and confirmed it is still placed from its positions.
        var g = F();
        g.Run("civil.importRw5", new JsonObject { ["text"] = Job("User Defined: UTM WGS 84 UTM zone 32N") });
        Assert.Equal("inconsistent", (string?)Check(g, text, "map")["status"]);
        Assert.Throws<CommandException>(() => g.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map" }));
        r = (JsonObject)g.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map", ["confirm"] = true })!;
        Assert.True((bool)r["fromGps"]!);
        var (e, n) = GeoRef.ToMap(g.Model, Terrains.Points(g.Model.Get((string)r["id"]!)!)[0].Xy);
        Assert.Equal((600000.0, 5000000.0), (Math.Round(e, 2), Math.Round(n, 2)));
    }

    [Fact]
    public void A_job_with_no_system_is_asked_about_only_in_a_project_on_the_map_and_never_guessed()
    {
        var none = Job();
        // A project with no place on the map: local, no question, no system suggested.
        Assert.Equal("local", (string?)Check(F(), none)["status"]);
        var f = F();
        f.Run("civil.importRw5", new JsonObject { ["text"] = Job("User Defined: UTM WGS 84 UTM zone 32N") });
        var c = Check(f, none);
        Assert.Equal(("unknown", "EPSG:32632"), ((string?)c["status"], (string?)c["from"]));
        // Said to be local: nothing more to ask, near; far it would land elsewhere in the project's own coordinates.
        Assert.Equal("ok", (string?)Check(f, none, "local")["status"]);
        var far = none.Replace("E 680", "E 880");
        Assert.Equal("inconsistent", (string?)Check(f, far, "local")["status"]);
        Assert.Throws<CommandException>(() => f.Run("civil.importRw5", new JsonObject { ["text"] = far, ["placement"] = "local" }));
        f.Run("civil.importRw5", new JsonObject { ["text"] = far, ["placement"] = "local", ["confirm"] = true });
        // A project tied by a local job, with no system: nothing is guessed for it.
        var own = F();
        own.Run("civil.importRw5", new JsonObject { ["text"] = none });
        c = Check(own, none);
        Assert.Equal(("ok", null), ((string?)c["status"], (string?)c["from"]));
    }

    [Fact]
    public void A_damaged_job_is_refused_plainly_or_read_without_its_unreadable_parts()
    {
        var f = F();
        // Data that is not base64, and text that is no job: a plain refusal, never a crash.
        Assert.Throws<CommandException>(() => f.Session.Query("civil.rw5Codes", new JsonObject { ["data"] = "not base64 at all!" }));
        Assert.Throws<CommandException>(() => f.Session.Query("civil.rw5Codes", new JsonObject { ["text"] = "hello\nworld" }));
        // A fixed-readings count too long to read, a record with no numbers, a cut line: the good points are still read.
        var job = Rw5.Read(string.Join("\n",
            "JB,NMbroken,DT01-01-2026", "MO,AD0,UN1,SF1.00000000,EC0,EO0.0,AU0",
            "GS,PN1,N 5000000.0000,E 600000.0000,EL100.0000,--ground",
            "--Fixed Readings: 99999999999999999999 of 99999999999999999999",
            "GS,PN2,N abc,E 600010.0000,EL100.0000,--ground",
            "GS,PN3,N 5000010.0000,E 600010.0000,EL101.0000,--ground",
            "GS,PN4,N 5000020.00"));
        Assert.Equal(["1", "3"], job.Points.Select(p => p.Name));
        Assert.Null(job.Points[0].Fixed);
    }

    static JsonArray Table(params (string Code, string Use)[] rows) => SurveyCodes.Rows(rows);
    static List<Entity> Features(Fixture f) => f.Model.OfClass(SiteFeatures.Class).ToList();

    [Fact]
    public void The_projects_survey_codes_say_what_goes_into_the_surface_what_is_drawn_and_what_is_left_out()
    {
        var f = F();
        // Capitals and spaces aside; a wall's shot is a feature, drawn with its height and out of the surface.
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("SPOT Height ", "ground"), ("Wall", "feature")) });
        var codes = (JsonArray)((JsonObject)f.Session.Query("civil.rw5Codes", new JsonObject { ["text"] = LandStar })!)["codes"]!;
        Assert.Equal([("spot height", "ground"), ("wall", "feature")], codes.Select(c => ((string)c!["code"]!, (string?)c["use"]!)));
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["maxSigmaZ"] = 0.1 })!;
        Assert.Equal(4, (int)r["points"]!);
        Assert.Equal(0, (int)r["leftByCode"]!);
        Assert.False(r.ContainsKey("unlistedCodes"));
        var wall = Assert.Single(Features(f));
        Assert.Equal((string)((JsonArray)r["features"]!)[0]!, wall.Id);
        Assert.Equal(("5", "point", "wall"), (wall.Name, SiteFeatures.Kind(wall), (string?)wall.Attrs["properties"]!["Survey"]!["Code"]));
        Assert.Equal(95, (double)wall.Attrs["properties"]!["Survey"]!["Elevation"]!);
        var at = Assert.Single(SiteFeatures.Points(wall));
        var (e, n) = GeoRef.ToMap(f.Model, at.Xy);
        Assert.Equal((600015.0, 5000015.0, 95.0), (Math.Round(e, 4), Math.Round(n, 4), at.Z));
        Assert.DoesNotContain(Terrains.Points(f.Model.Get((string)r["id"]!)!), p => p.Z == 95);
        // One undo step takes the terrain and the features away together.
        f.Session.Undo();
        Assert.Empty(Features(f));
        Assert.Empty(f.Model.OfClass(IfcClass.GeographicElement));
        // Left out: counted, not drawn. A code the table does not have goes into the surface, and that is said.
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("wall", "ignore")) });
        r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar })!;
        Assert.Equal((5, 1), ((int)r["points"]!, (int)r["leftByCode"]!));
        Assert.Equal(["spot height"], ((JsonArray)r["unlistedCodes"]!).Select(x => (string)x!));
        Assert.Empty(Features(f));
    }

    [Fact]
    public void An_imports_own_uses_win_over_the_table_and_are_kept_when_asked()
    {
        var f = F();
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("wall", "ground"), ("tree", "ignore")) });
        JsonObject Args(bool remember) => new() { ["text"] = LandStar, ["uses"] = new JsonObject { ["spot height"] = "ground", ["wall"] = "feature" }, ["remember"] = remember };
        f.Run("civil.importRw5", Args(false));
        Assert.Single(Features(f));
        Assert.Equal([("wall", "ground"), ("tree", "ignore")], SurveyCodes.Of(f.Model));
        f.Run("civil.importRw5", Args(true));
        Assert.Equal([("wall", "feature"), ("tree", "ignore"), ("spot height", "ground")], SurveyCodes.Of(f.Model));
        // The codes to take, as before, leave the table aside.
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height") })!;
        Assert.Equal(1, (int)r["leftByCode"]!);
        Assert.False(r.ContainsKey("features"));
        // Refused: both at once, a use that is not one, a list.
        foreach (var bad in new JsonObject[]
        {
            new() { ["codes"] = new JsonArray("wall"), ["uses"] = new JsonObject { ["wall"] = "ground" } },
            new() { ["uses"] = new JsonObject { ["wall"] = "maybe" } },
            new() { ["uses"] = new JsonArray("wall") },
        })
        {
            bad["text"] = LandStar;
            Assert.Throws<CommandException>(() => f.Run("civil.importRw5", bad));
        }
    }

    [Fact]
    public void Features_far_from_a_job_placed_by_its_positions_land_where_those_say()
    {
        // The base's own grid (1000, 1000), on the map from the raw positions: the feature too, never by its local numbers.
        var text = Gnss(1000 - 600000, 1000 - 5000000) + "\n" + Shot("9", 600050, 5000040, "WALL");
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["placement"] = "map", ["uses"] = new JsonObject { ["WALL"] = "feature" } })!;
        Assert.True((bool)r["fromGps"]!);
        var (e, n) = GeoRef.ToMap(f.Model, SiteFeatures.Points(Assert.Single(Features(f)))[0].Xy);
        Assert.Equal((600050.0, 5000040.0), (Math.Round(e, 2), Math.Round(n, 2)));

        static string Shot(string name, double e, double n, string code)
        {
            var (lon, lat) = GeoRef.ToWgs84("EPSG:32632", e, n);
            return $"GPS,PN{name},LA{Dms(lat)},LN{Dms(lon)},EL150.0,--{code}\n" + FormattableString.Invariant($"--GS,PN{name},N {n + 1000 - 5000000:F4},E {e + 1000 - 600000:F4},EL107.0000,--{code}");
        }
    }

    [Fact]
    public void Survey_codes_go_to_another_project_as_a_preset_and_a_wrong_table_is_refused()
    {
        var f = F();
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("quota", "ground"), ("però “muro”", "feature"), ("", "ignore")) });
        var preset = (string)((JsonObject)f.Session.Query("civil.surveyCodes", new JsonObject())!)["preset"]!;
        Assert.Contains("però “muro”", preset);   // readable, not escaped
        var g = F();
        g.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("QUOTA", "ignore"), ("albero", "ground")) });
        g.Run("civil.setSurveyCodes", new JsonObject { ["preset"] = "\uFEFF" + preset, ["merge"] = true });
        Assert.Equal([("QUOTA", "ground"), ("albero", "ground"), ("però “muro”", "feature"), ("", "ignore")], SurveyCodes.Of(g.Model));
        g.Run("civil.setSurveyCodes", new JsonObject { ["preset"] = preset });
        Assert.Equal(SurveyCodes.Of(f.Model), SurveyCodes.Of(g.Model));
        // None again; undo brings them back.
        g.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = null });
        Assert.Empty(SurveyCodes.Of(g.Model));
        g.Session.Undo();
        Assert.Equal(3, SurveyCodes.Of(g.Model).Count);
        foreach (var bad in new JsonObject[]
        {
            new(), new() { ["codes"] = "wall" }, new() { ["codes"] = Table(("a", "ground"), ("A ", "ignore")) }, new() { ["codes"] = Table(("a", "hidden")) },
            new() { ["preset"] = "{}" }, new() { ["preset"] = "not json" }, new() { ["preset"] = "{\"lapinSurveyCodes\":2,\"codes\":[]}" },
            // A file is untrusted: too large, or a table past the limit, is refused before it is read.
            new() { ["preset"] = "{\"lapinSurveyCodes\":1,\"codes\":[]}" + new string(' ', SurveyCodes.MaxPresetChars) },
            new() { ["codes"] = new JsonArray([.. Enumerable.Range(0, SurveyCodes.MaxRows + 1).Select(i => (JsonNode)new JsonObject { ["code"] = $"c{i}", ["use"] = "ground" })]) },
        })
            Assert.Throws<CommandException>(() => g.Run("civil.setSurveyCodes", bad));
        Assert.Equal(3, SurveyCodes.Of(g.Model).Count);
    }

    [Fact]
    public void A_code_that_ends_in_a_star_is_every_code_that_begins_so()
    {
        // Control points each have a name of their own (here invented): one row says it for all, on this job and the next.
        (string, string)[] table = [("PF/*", "ignore"), ("PF/7*", "feature"), ("pf/70", "ground"), ("wall", "feature")];
        Assert.Equal(["ignore", "feature", "ground", "feature", null, null],
            new[] { "pf/01/A", "PF/71", " PF/70 ", "WALL", "PF", "wall top" }.Select(c => SurveyCodes.UseOf(table, c)));
        Assert.Equal("ground", SurveyCodes.UseOf([("*", "ground")], ""));
        var f = F();
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("PF/*", "ignore")) });
        var text = LandStar + "\n--GS,PN7,N 5000900.0000,E 600900.0000,EL130.0000,--PF/01/A\n--GS,PN8,N 5000900.0000,E 599100.0000,EL131.0000,--PF/02/A";
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = text })!;
        Assert.Equal((6, 2), ((int)r["points"]!, (int)r["leftByCode"]!));
        // Kept after an import: what the row says already adds none of its own.
        f.Run("civil.importRw5", new JsonObject { ["text"] = text, ["remember"] = true, ["uses"] = new JsonObject { ["PF/01/A"] = "ignore", ["PF/02/A"] = "ignore", ["wall"] = "feature", ["spot height"] = "ground" } });
        Assert.Equal([("PF/*", "ignore"), ("wall", "feature"), ("spot height", "ground")], SurveyCodes.Of(f.Model));
        // A beginning whose use changes with it: the codes under it keep what they were given, whatever the order.
        (string, string)[] given = [("PF/01", "ignore"), ("PF/*", "ground"), ("PF/02", "ground")];
        Assert.Equal([("PF/*", "ground"), ("PF/01", "ignore")], SurveyCodes.Learn([("PF/*", "ignore")], given));
        Assert.Equal([("PF/*", "ground"), ("PF/01", "ignore")], SurveyCodes.Learn([("PF/*", "ignore")], [.. given.Reverse()]));
    }

    /// <summary>
    /// A job with lines (made up): four corners of ground at 100 m, a retaining wall across it (foot 101, top 103, 0.4 m behind) and
    /// a boundary wall beside it (foot 100.5, top 102.5), the two shot mixed with a tree.
    /// </summary>
    static readonly string Lined = LineJob(
        ("1", 0, 0, 100, "spot height"), ("2", 40, 0, 100, "spot height"), ("3", 0, 40, 100, "spot height"), ("4", 40, 40, 100, "spot height"),
        ("10", 5, 10, 101, "wall1 F"), ("11", 15, 10, 101, "wall1 F"), ("12", 20, 5, 100, "tree"), ("13", 25, 10, 101, "wall1 F"),
        ("14", 25, 10.4, 103, "wall1 T"), ("15", 15, 10.4, 103, "wall1 T"), ("16", 5, 10.4, 103, "wall1 T"),
        ("20", 5, 30, 100.5, "fence1 F"), ("21", 25, 30, 100.5, "fence1 F"), ("22", 5, 30.2, 102.5, "fence1 T"), ("23", 25, 30.2, 102.5, "fence1 T"));

    static string LineJob(params (string Name, double E, double N, double Z, string Code)[] shots) =>
        "JB,NMlines,DT10-14-2026,TM14:12:53\nMO,AD0,UN1.0,SF1.00000000,EC0,EO0.0,AU0\n" + string.Join("\n", shots.Select(s =>
            FormattableString.Invariant($"--GS,PN{s.Name},N {5000 + s.N:0.0000},E {1000 + s.E:0.0000},EL{s.Z:0.0000},--{s.Code}")));

    static readonly JsonObject WallAndFence = new() { ["wall"] = "both", ["fence"] = "foot" };

    static JsonObject ImportLines(Fixture f, string text, JsonObject? more = null)
    {
        var a = more ?? new JsonObject();
        a["text"] = text;
        a["lineUses"] ??= WallAndFence.DeepClone();
        return (JsonObject)f.Run("civil.importRw5", a)!;
    }

    static string[] Held(JsonObject r) => [.. (r["heldLines"] as JsonArray ?? []).Select(x => (string)x!)];

    static double Ground(Fixture f, JsonObject r, double x, double y)
    {
        var t = f.Model.Get((string)r["id"]!)!;
        var o = Terrains.Points(t)[0];
        return Terrains.Base(t).ElevationAt(o.X + x, o.Y + y)!.Value + t.Num("datum");
    }

    [Fact]
    public void A_retaining_walls_foot_and_top_hold_the_surface_and_of_a_boundary_wall_the_foot_alone()
    {
        var f = F();
        var r = ImportLines(f, Lined);
        Assert.Equal((3, 4), ((int)r["breaklines"]!, ((JsonArray)r["lines"]!).Count));
        Assert.Empty(Held(r));
        // Four corners, the tree and the three lines' points: none of the fence's top.
        Assert.Equal(13, (int)r["points"]!);
        Assert.Equal(101, Ground(f, r, 10, 10), 3);
        Assert.Equal(103, Ground(f, r, 10, 10.4), 3);
        Assert.Equal(100.5, Ground(f, r, 15, 30), 3);
        Assert.True(Ground(f, r, 15, 30.2) < 101);
        // Every line is drawn too, named by its code, with the points it was shot by.
        var top = Assert.Single(f.Model.OfClass(SiteFeatures.Class), e => e.Name == "wall1 T");
        Assert.Equal(("line", "14, 15, 16"), (SiteFeatures.Kind(top), (string)top.Attrs["properties"]!["Survey"]!["Points"]!));
        Assert.All(SiteFeatures.Points(top), p => Assert.Equal(103, p.Z));
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(SiteFeatures.Class));
    }

    [Fact]
    public void A_name_nobody_has_said_anything_of_makes_no_line()
    {
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = Lined })!;
        Assert.False(r.ContainsKey("lines"));
        Assert.Equal(15, (int)r["points"]!);
        // Points: drawn one by one; ignore: left out.
        var g = F();
        r = ImportLines(g, Lined, new JsonObject { ["lineUses"] = new JsonObject { ["WALL"] = "points", ["fence"] = "ignore" } });
        Assert.Equal((5, 6, 4), ((int)r["points"]!, ((JsonArray)r["features"]!).Count, (int)r["leftByCode"]!));
    }

    [Fact]
    public void A_line_in_doubt_is_drawn_out_of_the_surface_until_it_is_corrected_or_vouched_for()
    {
        // Point 21 typed as the wall's foot, not the fence's: one point is left there, and the wall's foot runs into its top.
        var text = Lined.Replace("EL100.5000,--fence1 F\n--GS,PN22", "EL100.5000,--wall1 F\n--GS,PN22");
        Assert.NotEqual(Lined, text);
        var f = F();
        var q = (JsonObject)f.Session.Query("civil.rw5Lines", new JsonObject { ["text"] = text, ["lineUses"] = WallAndFence.DeepClone() })!;
        var doubts = ((JsonArray)q["doubts"]!).Select(d => ((string)d!["kind"]!, (string)d["line"]!, (string)d["point"]!)).ToList();
        Assert.Contains(("single", "fence1 F", "20"), doubts);
        Assert.Equal(["wall1 T"], ((JsonArray)q["held"]!).Select(x => (string)x!));
        // Its code corrected for the project: all is well, and the point's line says what was typed in the field.
        var fix = new JsonObject { ["21"] = "fence1 F" };
        q = (JsonObject)f.Session.Query("civil.rw5Lines", new JsonObject { ["text"] = text, ["lineUses"] = WallAndFence.DeepClone(), ["recode"] = fix.DeepClone() })!;
        Assert.Empty((JsonArray)q["doubts"]!);
        var r = ImportLines(f, text, new JsonObject { ["recode"] = fix });
        Assert.Equal(3, (int)r["breaklines"]!);
        var foot = Assert.Single(f.Model.OfClass(SiteFeatures.Class), e => e.Name == "fence1 F");
        Assert.Equal("21: wall1 F", (string)foot.Attrs["properties"]!["Survey"]!["FieldCode"]!);
        // A foot above its top holds both back; vouched for, both go in.
        text = Lined.Replace("E 1015.0000,EL101.0000", "E 1015.0000,EL104.0000");
        var g = F();
        Assert.Equal(["wall1 F", "wall1 T"], Held(ImportLines(g, text)));
        Assert.Empty(Held(ImportLines(F(), text, new JsonObject { ["trust"] = new JsonArray("WALL1 f", "wall1 T") })));
    }

    [Fact]
    public void Lines_that_cross_at_two_heights_never_hold_the_surface_and_of_a_wall_shot_upright_the_foot_does()
    {
        // The top shot over the foot, to and fro across it.
        var upright = Lined.Replace("N 5010.4000,E 1015", "N 5009.9000,E 1015");
        var r = ImportLines(F(), upright);
        Assert.Equal((2, "wall1 T"), ((int)r["breaklines"]!, string.Join(",", Held(r))));
        // Said before the import, by the point, and not as something to vouch for.
        static List<(string, string, string?)> Said(string text) => [.. ((JsonArray)((JsonObject)F().Session.Query("civil.rw5Lines", new JsonObject { ["text"] = text, ["lineUses"] = WallAndFence.DeepClone() })!)["doubts"]!)
            .Select(d => ((string)d!["kind"]!, (string)d["line"]!, (string?)d["other"]))];
        Assert.Equal([("clash", "wall1 T", "wall1 F")], Said(upright));
        // A foot that comes back onto itself 5 m up; its label in other capitals is the same line to vouch for.
        var back = LineJob(("1", 0, 0, 0, "g"), ("2", 40, 0, 0, "g"), ("3", 0, 40, 0, "g"), ("5", 10, 10, 0, "FENCE1 F"), ("6", 20, 10, 0, "FENCE1 F"), ("7", 20, 15, 0, "FENCE1 F"), ("8", 15, 10, 5, "FENCE1 F"));
        Assert.Equal([("clash", "FENCE1 F", "FENCE1 F")], Said(back));
        Assert.Equal(["FENCE1 F"], Held(ImportLines(F(), back, new JsonObject { ["trust"] = new JsonArray("fence1 f") })));
        // A line in doubt for something else bars the one it crosses at another height all the same.
        var kerb = LineJob(("1", 0, 0, 0, "g"), ("2", 200, 0, 0, "g"), ("3", 0, 40, 0, "g"), ("5", 10, 10, 0, "fence1 F"), ("6", 20, 10, 0, "fence1 F"),
            ("7", 15, 9, 5, "fence2 F"), ("8", 15, 11, 5, "fence2 F"), ("9", 16, 11, 5, "fence2 F"), ("10", 116, 11, 5, "fence2 F"));
        Assert.Contains(("long", "fence2 F", null), Said(kerb));
        Assert.Equal(["fence1 F", "fence2 F"], Held(ImportLines(F(), kerb)));
        // The same place at two heights.
        r = ImportLines(F(), Lined.Replace("N 5010.4000", "N 5010.0000"));
        Assert.Equal(["wall1 T"], Held(r));
        // Another wall across it, even vouched for; nor one across a breakline the terrain has.
        var across = LineJob(("1", 0, 0, 100, "g"), ("2", 40, 0, 100, "g"), ("3", 0, 40, 100, "g"), ("30", 10, 0, 100, "wall2 F"), ("31", 10, 20, 100, "wall2 F"));
        r = ImportLines(F(), Lined + across[across.IndexOf("\n--GS,PN30")..], new JsonObject { ["trust"] = new JsonArray("wall2 F", "wall1 F", "wall1 T") });
        Assert.Equal(["wall1 F", "wall1 T", "wall2 F"], Held(r).Order());
        var f = F();
        var first = ImportLines(f, Lined);
        r = ImportLines(f, across, new JsonObject { ["terrainId"] = (string)first["id"]!, ["trust"] = new JsonArray("wall2 F") });
        Assert.Equal(["wall2 F"], Held(r));
        Assert.Equal(3, Terrains.Breaklines(f.Model.Get((string)first["id"]!)!).Count);
        // Its points are out of the surface with it: the three of the ground alone were added.
        Assert.Equal((3, 13 + 3), ((int)r["points"]!, Terrains.Points(f.Model.Get((string)first["id"]!)!).Count));
        // Across the wall's foot at its own height, and said to be right: both hold the surface, with a point where they cross.
        var level = LineJob(("30", 20, 7, 101, "kerb1 F"), ("31", 20, 10.2, 101, "kerb1 F"));
        r = ImportLines(F(), Lined + level[level.IndexOf("\n--GS,PN30")..], new JsonObject { ["lineUses"] = new JsonObject { ["wall"] = "both", ["fence"] = "foot", ["kerb"] = "foot" }, ["trust"] = new JsonArray("kerb1 F", "wall1 F", "wall1 T") });
        Assert.Equal((4, 0), ((int)r["breaklines"]!, Held(r).Length));
    }

    [Fact]
    public void The_lines_are_kept_with_the_project_and_go_with_the_preset()
    {
        var f = F();
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = Table(("tree", "ignore")) });
        var it = Lined.Replace(" F\n", " P\n");
        ImportLines(f, it, new JsonObject { ["letters"] = new JsonObject { ["top"] = "T", ["foot"] = "P" }, ["remember"] = true });
        var kept = SurveyLines.Of(f.Model)!;
        Assert.Equal(("T", "P"), (kept.Top, kept.Foot));
        Assert.Equal([("wall", "both"), ("fence", "foot")], kept.Names);
        Assert.Equal([("tree", "ignore")], SurveyCodes.Of(f.Model));
        // The next job finds them.
        Assert.Equal(3, (int)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = it })!)["breaklines"]!);
        // A slip corrected away is not learned as a name of its own.
        var h = F();
        h.Run("civil.setSurveyCodes", new JsonObject { ["lines"] = new SurveyLines("T", "F", [("wall", "both"), ("fence", "foot")]).Json() });
        ImportLines(h, Lined.Replace("--fence1 F\n--GS,PN21", "--fense1 F\n--GS,PN21"), new JsonObject { ["lineUses"] = new JsonObject { ["fense"] = "foot" }, ["recode"] = new JsonObject { ["20"] = "fence1 F" }, ["remember"] = true });
        Assert.Equal(["wall", "fence"], SurveyLines.Of(h.Model)!.Names.Select(x => x.Name));
        // Changing the codes leaves the lines, and the reverse; a preset carries both, an older one no lines.
        f.Run("civil.setSurveyCodes", new JsonObject { ["codes"] = null });
        var preset = (string)((JsonObject)f.Session.Query("civil.surveyCodes", new JsonObject())!)["preset"]!;
        var g = F();
        g.Run("civil.setSurveyCodes", new JsonObject { ["lines"] = new SurveyLines("T", "F", [("WALL", "foot"), ("steps", "both")]).Json() });
        g.Run("civil.setSurveyCodes", new JsonObject { ["preset"] = preset, ["merge"] = true });
        Assert.Equal([("WALL", "both"), ("steps", "both"), ("fence", "foot")], SurveyLines.Of(g.Model)!.Names);
        g.Run("civil.setSurveyCodes", new JsonObject { ["preset"] = "{\"lapinSurveyCodes\":1,\"codes\":[]}", ["merge"] = true });
        Assert.Equal("P", SurveyLines.Of(g.Model)!.Foot);
        g.Run("civil.setSurveyCodes", new JsonObject { ["lines"] = null });
        Assert.Null(SurveyLines.Of(g.Model));
        // A name one slip from a known one is not kept, unless it is vouched for.
        ImportLines(f, it.Replace("fence1", "fense1"), new JsonObject { ["lineUses"] = new JsonObject { ["wall"] = "both", ["fense"] = "foot" }, ["remember"] = true });
        Assert.Equal(["wall", "fence"], SurveyLines.Of(f.Model)!.Names.Select(x => x.Name));
        // Its top is only drawn and nobody is asked about it: the foot vouched for is enough.
        ImportLines(f, it.Replace("fence1", "fense1"), new JsonObject { ["lineUses"] = new JsonObject { ["wall"] = "both", ["fense"] = "foot" }, ["trust"] = new JsonArray("fense1 P"), ["remember"] = true });
        Assert.Equal(["wall", "fence", "fense"], SurveyLines.Of(f.Model)!.Names.Select(x => x.Name));
        foreach (var bad in new JsonObject[]
        {
            new() { ["top"] = "T", ["foot"] = "t", ["names"] = new JsonArray() }, new() { ["top"] = "T", ["foot"] = "1", ["names"] = new JsonArray() },
            new() { ["top"] = "T", ["foot"] = "F" }, new() { ["top"] = "T", ["foot"] = "F", ["names"] = new JsonArray(new JsonObject { ["name"] = "a", ["use"] = "x" }) },
        })
            Assert.Throws<CommandException>(() => f.Run("civil.setSurveyCodes", new JsonObject { ["lines"] = bad }));
    }

    [Fact]
    public void A_code_almost_a_lines_is_said_and_a_bare_name_is_not()
    {
        var text = Lined.Replace("--tree", "--wall1T") + "\n--GS,PN40,N 5001.0000,E 1001.0000,EL100.0000,--wall";
        var q = (JsonObject)F().Session.Query("civil.rw5Lines", new JsonObject { ["text"] = text, ["lineUses"] = WallAndFence.DeepClone() })!;
        var d = Assert.Single((JsonArray)q["doubts"]!)!;
        Assert.Equal(("form", "12", "wall1T", "wall1 T"), ((string)d["kind"]!, (string)d["point"]!, (string)d["code"]!, (string)d["other"]!));
        Assert.Equal([("wall", 2, 6), ("fence", 2, 4)], ((JsonArray)q["names"]!).Select(n => ((string)n!["name"]!, (int)n["lines"]!, (int)n["points"]!)));
    }

    static JsonObject Table(Fixture f, string id) => (JsonObject)f.Session.Query("civil.surveyPoints", new JsonObject { ["id"] = id })!;
    static List<(string Name, bool On)> OnOff(Fixture f, string id) => [.. Table(f, id)["points"]!.AsArray().Select(x => ((string)x!["name"]!, (bool)x["on"]!))];

    [Fact]
    public void An_undulation_typed_is_taken_off_every_height_and_nothing_else_moves()
    {
        var (f, g) = (F(), F());
        var a = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["uses"] = new JsonObject { ["spot height"] = "ground", ["wall"] = "feature" } })!;
        var b = (JsonObject)g.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["uses"] = new JsonObject { ["spot height"] = "ground", ["wall"] = "feature" }, ["undulation"] = 45.4 })!;
        Assert.True((bool)a["ellipsoidal"]!);
        Assert.Null(b["ellipsoidal"]);
        Assert.Equal(45.4, (double)b["undulation"]!);
        var (p, q) = (Terrains.Points(f.Model.Get((string)a["id"]!)!), Terrains.Points(g.Model.Get((string)b["id"]!)!));
        Assert.Equal(p.Count, q.Count);
        for (var i = 0; i < p.Count; i++)
        {
            Assert.Equal(p[i].Z - 45.4, q[i].Z, 6);
            Assert.Equal((p[i].X, p[i].Y), (q[i].X, q[i].Y));
        }
        // The wall's shot, drawn beside the surface, too.
        double Wall(Fixture x, JsonObject r) => (double)x.Model.Get((string)r["features"]![0]!)!.Attrs["properties"]!["Survey"]!["Elevation"]!;
        Assert.Equal(Wall(f, a) - 45.4, Wall(g, b), 4);
        Assert.Equal(45.4, (double)Table(g, (string)b["id"]!)["undulation"]!);
        foreach (var bad in new JsonNode[] { 200, "much" })
            Assert.Throws<CommandException>(() => F().Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["undulation"] = bad }));
        // Heights a geoid model gave already: nothing is taken off twice.
        Assert.Throws<CommandException>(() => F().Run("civil.importRw5", new JsonObject { ["text"] = LandStar.Replace("Geoid Separation File: None", "Geoid Separation File: some.gsf"), ["undulation"] = 45.4 }));
    }

    [Fact]
    public void The_points_of_a_survey_are_turned_off_and_on_again_as_surveyed()
    {
        var f = F();
        var r = (JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height"), ["maxSigmaZ"] = 0.10 })!;
        var id = (string)r["id"]!;
        // What the limit left out is in the table, off; the wall, of no code taken, is not.
        Assert.Equal([("1", true), ("2", true), ("3", true), ("4", true), ("6", false)], OnOff(f, id));
        var row = Table(f, id)["points"]![4]!;
        Assert.Equal((600010.0, 5000010.0, 110.0, 0.281, true), ((double)row["e"]!, (double)row["n"]!, (double)row["z"]!, (double)row["sigmaZ"]!, (bool)row["float"]!));
        var flat = Terrains.Of(f.Model.Get(id)!).ElevationAt(10, 10);
        // On: the surface is rebuilt with it; off again: as it was. One undo step each.
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["on"] = new JsonArray(4) });
        Assert.Equal(5, Terrains.Points(f.Model.Get(id)!).Count);
        Assert.All(OnOff(f, id), x => Assert.True(x.On));
        f.Session.Undo();
        Assert.Equal(4, Terrains.Points(f.Model.Get(id)!).Count);
        f.Session.Redo();
        var s = (JsonObject)f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["maxSigmaZ"] = 0.05 })!;
        Assert.Equal((1, 0), ((int)s["off"]!, (int)s["held"]!));
        Assert.Equal(flat, Terrains.Of(f.Model.Get(id)!).ElevationAt(10, 10));
        // A height edited since is said; off and on again it is the surveyed one.
        f.Run("civil.moveTerrainPoint", new JsonObject { ["id"] = id, ["index"] = 1, ["dz"] = 2 });
        Assert.Equal(103.0, (double)Table(f, id)["points"]![1]!["edited"]!);
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(1) });
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["on"] = new JsonArray(1) });
        Assert.Null(Table(f, id)["points"]![1]!["edited"]);
        Assert.Contains(Terrains.Points(f.Model.Get(id)!), p => Math.Abs(p.Z - 101) < 1e-9);
        // Three points are left at least, and one that is not there is refused.
        Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(0, 1) }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(9) }));
        Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(1), ["on"] = new JsonArray(1) }));
    }

    [Fact]
    public void The_table_goes_with_the_terrain_moved_split_and_merged()
    {
        var f = F();
        var id = (string)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height"), ["maxSigmaZ"] = 0.10 })!)["id"]!;
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["by"] = new JsonArray(7, -3) });
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "rotate", ["center"] = new JsonArray(0, 0), ["angle"] = 30 });
        Assert.Equal([true, true, true, true, false], OnOff(f, id).Select(x => x.On));
        f.Session.Undo();
        f.Session.Undo();
        var halves = ((JsonObject)f.Run("civil.splitTerrain", new JsonObject { ["id"] = id, ["x1"] = 15, ["y1"] = -10, ["x2"] = 15, ["y2"] = 50 })!)["ids"]!.AsArray().Select(x => (string)x!).ToList();
        // Each half keeps every point of the survey (its surface is built from them up to the cut), and so the table; merged, each once.
        Assert.Equal([5, 5], halves.Select(h => OnOff(f, h).Count));
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(halves[0], halves[1]) });
        Assert.Equal(["1", "2", "3", "4", "6"], OnOff(f, halves[0]).Select(x => x.Name).Order());
        // New points in the place of the surveyed ones: the table was of those.
        f.Run("civil.updateTerrain", new JsonObject { ["id"] = halves[0], ["text"] = "0 0 1\n9 0 1\n0 9 2" });
        Assert.Empty(OnOff(f, halves[0]));
    }

    [Fact]
    public void A_point_on_a_line_that_holds_the_surface_is_not_turned_off()
    {
        var job = LandStar.Replace("EL95.0000,--wall", "EL95.0000,--wall1 F") + "\n--GS,PN7,N 5000015.0000,E 600025.0000,EL95.5000,--wall1 F\n--GS,PN8,N 5000016.0000,E 600015.0000,EL97.0000,--wall1 T\n--GS,PN9,N 5000016.0000,E 600025.0000,EL97.5000,--wall1 T\n";
        var f = F();
        var id = (string)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = job, ["lineUses"] = new JsonObject { ["wall"] = "both" } })!)["id"]!;
        var rows = Table(f, id)["points"]!.AsArray();
        var on = rows.First(x => (string)x!["name"]! == "7")!;
        Assert.Equal("wall1 F", (string)on["line"]!);
        var e = Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray((int)on["index"]!) }));
        Assert.Contains("wall1 F", e.Message);
    }

    /// <summary>The sample with a wall of three shots a side, the middle one of each side poor in height.</summary>
    static string WallJob() => LandStar.Replace("EL95.0000,--wall", "EL95.0000,--wall1 F") + "\n" + string.Concat(new[]
    {
        "--GS,PN7,N 5000015.0000,E 600020.0000,EL95.2000,--wall1 F\n--Elv Avg: 95.2000 SD: 0.4000\n", "--GS,PN8,N 5000015.0000,E 600025.0000,EL95.5000,--wall1 F\n",
        "--GS,PN9,N 5000016.0000,E 600015.0000,EL97.0000,--wall1 T\n", "--GS,PN10,N 5000016.0000,E 600020.0000,EL97.2000,--wall1 T\n--Elv Avg: 97.2000 SD: 0.4000\n", "--GS,PN11,N 5000016.0000,E 600025.0000,EL97.5000,--wall1 T\n",
    });

    static JsonNode? RowOf(Fixture f, string id, string name) => Table(f, id)["points"]!.AsArray().FirstOrDefault(x => (string)x!["name"]! == name);

    [Fact]
    public void A_poor_shot_of_a_line_stays_with_its_line_and_a_top_only_drawn_is_no_ground()
    {
        // A boundary wall: its foot holds the surface, its top is drawn. The foot's poor shot is in the table with its line, the top's is not.
        var f = F();
        var id = (string)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = WallJob(), ["lineUses"] = new JsonObject { ["wall"] = "foot" }, ["maxSigmaZ"] = 0.3 })!)["id"]!;
        var foot = RowOf(f, id, "7")!;
        Assert.Equal((false, "wall1 F"), ((bool)foot["on"]!, (string)foot["line"]!));
        Assert.Null(RowOf(f, id, "10"));
        Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["on"] = new JsonArray((int)foot["index"]!) }));
        // Off already, it is not one a limit leaves in.
        Assert.Equal(0, (int)((JsonObject)f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["maxSigmaZ"] = 0.35 })!)["held"]!);
        // Its breakline removed, the line holds nothing: its points are turned off and on as any other.
        f.Run("civil.setBreakline", new JsonObject { ["id"] = id, ["remove"] = 0 });
        var end = RowOf(f, id, "8")!;
        Assert.Null(end["line"]);
        var was = (bool)end["on"]!;
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, [was ? "off" : "on"] = new JsonArray((int)end["index"]!) });
        Assert.NotEqual(was, (bool)RowOf(f, id, "8")!["on"]!);
    }

    [Fact]
    public void Two_shots_at_one_place_raised_together_keep_a_point_each()
    {
        var f = F();
        var id = (string)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height") })!)["id"]!;
        // The surface keeps one point a place: the second shot is put there by hand, as an older file may have it.
        var t = f.Model.Get(id)!;
        var rows = SurveyPoints.Of(t);
        var (a, b) = (rows[0], rows[0] with { Name = "1b", At = rows[0].At with { Z = rows[0].At.Z + 0.01 } });
        List<(string, bool, double?)> With(params double[] z)
        {
            var attrs = t.CloneAttrs();
            attrs["points"] = Terrains.PointsJson([.. z.Select(h => a.At with { Z = h }), .. rows.Skip(1).Select(r => r.At)]);
            SurveyPoints.Write(attrs, [a, b, .. rows.Skip(1)]);
            return [.. ((JsonArray)SurveyPoints.ToJson(f.Model, t.With(attrs: attrs))["points"]!).Take(2).Select(x => ((string)x!["name"]!, (bool)x["on"]!, (double?)x["edited"]))];
        }
        Assert.Equal([("1", true, null), ("1b", true, null)], With(100, 100.01));
        Assert.Equal([("1", true, 101.0), ("1b", true, 101.01)], With(101, 101.01));
        Assert.Equal([("1", true, null), ("1b", true, 102.0)], With(100, 102));
        Assert.Equal([("1", false, null), ("1b", true, 101.0)], With(101));
        Assert.Equal([("1", false, null), ("1b", false, null)], With());
        // Two copies of one shot, both gone when it is turned off.
        var twice = t.CloneAttrs();
        twice["points"] = Terrains.PointsJson([a.At, a.At, .. rows.Skip(1).Select(r => r.At)]);
        f.Session.History.Execute("Copies", e => e.Replace(f.Model.Get(id)!.With(attrs: twice)));
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(0) });
        Assert.False((bool)RowOf(f, id, "1")!["on"]!);
        Assert.Equal(4, Terrains.Points(f.Model.Get(id)!).Count);
        // Two shots 1.8 mm apart, raised: each takes the point within its own millimetre, or none.
        var near = t.CloneAttrs();
        near["points"] = Terrains.PointsJson([a.At with { X = a.At.X + 0.0009, Z = 102 }, a.At with { X = a.At.X - 0.0008, Z = 103 }, .. rows.Skip(1).Select(r => r.At)]);
        SurveyPoints.Write(near, [a, b with { At = b.At with { X = b.At.X + 0.0018 } }, .. rows.Skip(1)]);
        var said = ((JsonArray)SurveyPoints.ToJson(f.Model, t.With(attrs: near))["points"]!).Take(2).Select(x => (double?)x!["edited"]).ToList();
        Assert.NotEqual(103.0, said[1]);
    }

    [Fact]
    public void A_point_on_a_line_in_one_of_two_terrains_merged_is_on_it_in_the_merged_one()
    {
        var f = F();
        string Import(JsonObject more)
        {
            more["text"] = WallJob();
            return (string)((JsonObject)f.Run("civil.importRw5", more)!)["id"]!;
        }
        var plain = Import(new JsonObject { ["codes"] = new JsonArray("spot height", "wall1 F") });
        var lined = Import(new JsonObject { ["lineUses"] = new JsonObject { ["wall"] = "foot" } });
        Assert.Null(RowOf(f, plain, "8")!["line"]);
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(plain, lined) });
        Assert.Equal("wall1 F", (string)RowOf(f, plain, "8")!["line"]!);
        Assert.Single(Table(f, plain)["points"]!.AsArray(), x => (string)x!["name"]! == "8");
    }

    [Fact]
    public void A_shot_keeps_who_it_is_when_the_one_beside_it_goes_and_a_breakline_holds_what_stands_on_it()
    {
        var f = F();
        var id = (string)((JsonObject)f.Run("civil.importRw5", new JsonObject { ["text"] = LandStar, ["codes"] = new JsonArray("spot height") })!)["id"]!;
        var rows = SurveyPoints.Of(f.Model.Get(id)!);
        void Put(Vec3[] at, SurveyPoints.Row[] of) => f.Session.History.Execute("by hand", e =>
        {
            var attrs = f.Model.Get(id)!.CloneAttrs();
            attrs["points"] = Terrains.PointsJson([.. at, .. rows.Skip(1).Select(r => r.At)]);
            SurveyPoints.Write(attrs, [.. of, .. rows.Skip(1)]);
            e.Replace(f.Model.Get(id)!.With(attrs: attrs));
        });
        bool[] First() => [.. Table(f, id)["points"]!.AsArray().Take(2).Select(x => (bool)x!["on"]!)];
        var a = rows[0];
        var b = a with { Name = "1b", At = a.At with { Z = a.At.Z + 0.01 } };
        // Two at one place, both raised by 1 m; the second turned off, the first is still the one on.
        Put([a.At with { Z = 101 }, a.At with { Z = 101.01 }], [a, b]);
        f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(1) });
        Assert.Equal([true, false], First());
        // The one left given another height, the one that is off still is; lowered onto the height the other was shot at, too.
        foreach (var z in new[] { 105.0, 100.01, 101.0 })
        {
            f.Run("civil.setTerrainPoints", new JsonObject { ["id"] = id, ["indices"] = new JsonArray(0), ["z"] = z - f.Model.Get(id)!.Num("datum") });
            Assert.Equal([true, false], First());
        }
        f.Run("civil.moveTerrainPoint", new JsonObject { ["id"] = id, ["index"] = 0, ["dz"] = 3 });
        Assert.Equal([true, false], First());
        // Two beside each other, each with its own point at one height: neither stands in the other's way.
        Put([a.At with { X = a.At.X - 0.0009, Z = 101 }, a.At with { X = a.At.X + 0.0018, Z = 101 }], [a, b with { At = b.At with { X = b.At.X + 0.0009 } }]);
        Assert.Equal([true, true], First());
        // A breakline drawn since through a point: the surface keeps its corner, so the point cannot be turned off.
        Put([a.At], [a]);
        f.Run("civil.setBreakline", new JsonObject { ["id"] = id, ["points"] = new JsonArray(new JsonArray(a.At.X, a.At.Y, 100), new JsonArray(rows[1].At.X, rows[1].At.Y, 101)) });
        Assert.Equal("1", (string)RowOf(f, id, "1")!["line"]!);
        Assert.Throws<CommandException>(() => f.Run("civil.setSurveyPoints", new JsonObject { ["id"] = id, ["off"] = new JsonArray(0) }));
    }

    [Fact]
    public void An_undulation_is_said_only_when_it_is_every_points()
    {
        JsonObject Job() => new() { ["text"] = LandStar, ["codes"] = new JsonArray("spot height"), ["undulation"] = 45.4 };
        var f = F();
        // One of its own says it; the same job brought onto a terrain whose points never had it taken off does not.
        var own = (string)((JsonObject)f.Run("civil.importRw5", Job())!)["id"]!;
        Assert.Equal(45.4, (double)Table(f, own)["undulation"]!);
        var old = (string)((JsonObject)f.Run("civil.addTerrain", new JsonObject { ["text"] = "100 100 54\n130 100 55\n100 130 56" })!)["id"]!;
        var onto = Job();
        onto["terrainId"] = old;
        f.Run("civil.importRw5", onto);
        Assert.Equal(5, Table(f, old)["points"]!.AsArray().Count);
        Assert.Null(Table(f, old)["undulation"]);
        // Nor does one merged with it.
        f.Run("civil.mergeTerrains", new JsonObject { ["ids"] = new JsonArray(own, old) });
        Assert.Null(Table(f, own)["undulation"]);
        // The same job twice, or a second with the same one: still every point's. Heights from elsewhere brought onto it: no more.
        var g = F();
        own = (string)((JsonObject)g.Run("civil.importRw5", Job())!)["id"]!;
        var again = Job();
        again["terrainId"] = own;
        g.Run("civil.importRw5", again);
        Assert.Equal(45.4, (double)Table(g, own)["undulation"]!);
        g.Run("civil.importDem", new JsonObject { ["terrainId"] = own, ["width"] = 2, ["height"] = 2, ["heights"] = new JsonArray(50, 51, 52, 53), ["corners"] = new JsonArray(new JsonArray(200, 200), new JsonArray(210, 200), new JsonArray(210, 210), new JsonArray(200, 210)), ["confirm"] = true });
        Assert.Null(Table(g, own)["undulation"]);
    }
}
