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
        --Software Version 8.3.1.20260818
        User Defined: UTM WGS 84 UTM zone 32N
        WGS84/32 CM 9.0N
        --Localization File: None
        --Geoid Separation File: None
        --Entered Rover HR: 2.0000 m,Vertical
        LS,HR2.0769
        BP,base_1,LA43.484091013913,LN11.154539214720,EL236.1433,AG0.0,PA0.0,ATAPC,SRROVER,--
        GPS,PN1,LA43.484086766150,LN11.154536091711,EL233.006828,--spot height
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
}
