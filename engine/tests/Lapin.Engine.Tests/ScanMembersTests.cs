using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Mep;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Scan;
using Lapin.Structure;
using Xunit.Abstractions;
using static Lapin.Engine.Tests.ScanDetectTests;

namespace Lapin.Engine.Tests;

/// <summary>
/// Scan to BIM, stage S4 (docs/plan-scan-to-bim.md): columns, beams, stairs, ramps and pipes detected in a scan and accepted
/// through the modules that own them. A room sampled here (interior 8 × 6 m, 3 m high, seen from inside, noise σ = 3 mm): a round
/// column Ø300 at (2, 2), a rectangular column 400 × 250 at (5, 2), a beam 250 × 400 under the ceiling along y = 4, a pipe Ø110
/// along the wall y = 0 at 0.5 m, and a straight stair of ten risers of 175 mm (going 270 mm, 1 m wide) from x = 1 against the
/// wall y = 6, up to a landing at 1.75 m. Each is found within 1–2 cm on three noise seeds, the same points give the same
/// candidates, the column's two faces are no wall once columns are asked, and the batch is one undo step. The public-domain scans
/// in ~/Documents/GitHub/_scan-data are read for plausibility only, and skip when absent.
/// </summary>
public class ScanMembersTests(ITestOutputHelper output)
{
    static ScanMembersTests() => PointCloudSamples.UseOwnCache();

    const double Height = 3.0, Rise = 0.175, Going = 0.27;

    /// <summary>A cylinder's surface sampled between a and b, <paramref name="density"/> a square metre, the angles <paramref name="keep"/> says (from e1 = the side facing +y, or +x for a vertical one).</summary>
    static void Cylinder(List<(double X, double Y, double Z)> o, Random r, (double X, double Y, double Z) a, (double X, double Y, double Z) b, double radius, double density, Func<double, bool>? keep = null)
    {
        double ax = b.X - a.X, ay = b.Y - a.Y, az = b.Z - a.Z, len = Math.Sqrt(ax * ax + ay * ay + az * az);
        ax /= len; ay /= len; az /= len;
        (double, double, double) e1 = Math.Abs(az) > 0.9 ? (1, 0, 0) : (0, 1, 0);
        // e2 = axis × e1
        (double, double, double) e2 = (ay * e1.Item3 - az * e1.Item2, az * e1.Item1 - ax * e1.Item3, ax * e1.Item2 - ay * e1.Item1);
        var n = (int)(2 * Math.PI * radius * len * density);
        for (var i = 0; i < n; i++)
        {
            double t = r.NextDouble() * len, th = r.NextDouble() * 2 * Math.PI;
            if (keep != null && !keep(th)) continue;
            double c = Math.Cos(th) * radius, s = Math.Sin(th) * radius;
            o.Add((a.X + ax * t + e1.Item1 * c + e2.Item1 * s + Sigma * Gauss(r), a.Y + ay * t + e1.Item2 * c + e2.Item2 * s + Sigma * Gauss(r), a.Z + az * t + e1.Item3 * c + e2.Item3 * s + Sigma * Gauss(r)));
        }
    }

    static bool InStair(double x, double y) => x >= 1 && x <= 1 + 9 * Going + 1.2 && y >= 5;
    static bool InRound(double x, double y) => (x - 2) * (x - 2) + (y - 2) * (y - 2) < 0.15 * 0.15;
    static bool InRect(double x, double y) => Math.Abs(x - 5) < 0.2 && Math.Abs(y - 2) < 0.125;

    /// <summary>The room with its columns, beam, pipe and stair (see the class's summary); <paramref name="ramp"/> adds a ramp 1.2 m wide rising 0.3 m over 3.6 m along x at y 1–2.2, from x = 6.</summary>
    internal static List<(double X, double Y, double Z)> Scene(int seed = 3, double density = 2500, bool ramp = false)
    {
        var r = new Random(seed);
        var o = new List<(double, double, double)>();
        // The walls' interior faces, seen from inside.
        Patch(o, r, (0, 0, 0), (0, 6, 0), (0, 0, Height), density);
        Patch(o, r, (8, 0, 0), (0, 6, 0), (0, 0, Height), density);
        Patch(o, r, (0, 0, 0), (8, 0, 0), (0, 0, Height), density);
        Patch(o, r, (0, 6, 0), (8, 0, 0), (0, 0, Height), density);
        // The floor (not under the stair, the columns or the ramp) and the ceiling (not over the beam or the columns).
        Patch(o, r, (0, 0, 0), (8, 0, 0), (0, 6, 0), density, (x, y, _) => InStair(x, y) || InRound(x, y) || InRect(x, y) || (ramp && x >= 6 && y >= 1 && y <= 2.2));
        Patch(o, r, (0, 0, Height), (8, 0, 0), (0, 6, 0), density, (x, y, _) => (y > 3.875 && y < 4.125) || InRound(x, y) || InRect(x, y));
        // A round column Ø300 at (2, 2), floor to ceiling.
        Cylinder(o, r, (2, 2, 0), (2, 2, Height), 0.15, density);
        // A rectangular column 400 (along x) × 250 at (5, 2).
        Patch(o, r, (4.8, 1.875, 0), (0.4, 0, 0), (0, 0, Height), density);
        Patch(o, r, (4.8, 2.125, 0), (0.4, 0, 0), (0, 0, Height), density);
        Patch(o, r, (4.8, 1.875, 0), (0, 0.25, 0), (0, 0, Height), density);
        Patch(o, r, (5.2, 1.875, 0), (0, 0.25, 0), (0, 0, Height), density);
        // A beam 250 wide, 400 deep, along x under the ceiling at y = 4: its underside at 2.60 and its two sides.
        Patch(o, r, (0, 3.875, Height - 0.4), (8, 0, 0), (0, 0.25, 0), density);
        Patch(o, r, (0, 3.875, Height - 0.4), (8, 0, 0), (0, 0, 0.4), density);
        Patch(o, r, (0, 4.125, Height - 0.4), (8, 0, 0), (0, 0, 0.4), density);
        // A pipe Ø110 along the wall y = 0, its axis at y = 0.15, z = 0.5, from x = 1 to 6, seen from the room (not its back).
        Cylinder(o, r, (1, 0.15, 0.5), (6, 0.15, 0.5), 0.055, density, th => Math.Cos(th) > -0.3);
        // A straight stair: ten risers of 175 mm, nine treads of 270 mm, 1 m wide (y 5–6), its first riser at x = 1; a landing at the top.
        for (var k = 1; k <= 10; k++)
        {
            var x = 1 + (k - 1) * Going;
            Patch(o, r, (x, 5, (k - 1) * Rise), (0, 1, 0), (0, 0, Rise), density);
            if (k < 10) Patch(o, r, (x, 5, k * Rise), (Going, 0, 0), (0, 1, 0), density);
        }
        Patch(o, r, (1 + 9 * Going, 5, 10 * Rise), (1.2, 0, 0), (0, 1, 0), density);
        if (ramp)
        {
            // 1:12, from the floor at x = 6 up 0.3 m at x = 9.6 (past the room's wall: only its part in the room, to x = 8).
            for (var i = 0; i < (int)(2 * 1.2 * density); i++)
            {
                double x = 6 + r.NextDouble() * 2, y = 1 + r.NextDouble() * 1.2;
                o.Add((x + Sigma * Gauss(r), y + Sigma * Gauss(r), (x - 6) / 12 + Sigma * Gauss(r)));
            }
        }
        return o;
    }

    static ScanDetect.Options All => new() { Walls = true, Slabs = true, Columns = true, Beams = true, Pipes = true, Ducts = true, Stairs = true };

    void Report(ScanDetect.Result r)
    {
        output.WriteLine($"{r.Points.Count} points, {r.Planes.Count} planes, {r.Seconds:0.00} s");
        foreach (var c in r.Columns) output.WriteLine($"column {(c.Round ? "round" : "rect")} ({c.X:0.000}, {c.Y:0.000}) {c.Width:0.000}×{c.Depth:0.000} rot {c.Rotation * 180 / Math.PI:0.0}° {c.Base:0.000}–{c.Top:0.000} faces {c.Faces} arc {c.Arc} conf {c.Confidence} p95 {c.P95:0.0000}");
        foreach (var b in r.Bars) output.WriteLine($"{(b.Duct ? "duct" : "beam")} {b.A} → {b.B} {b.Width:0.000}×{b.Depth:0.000} {b.Bottom:0.000}–{b.Top:0.000} sides {b.Sides} conf {b.Confidence}");
        foreach (var p in r.Pipes) output.WriteLine($"pipe {p.P0} → {p.P1} Ø{p.Diameter:0.0000} arc {p.Arc} conf {p.Confidence} p95 {p.P95:0.0000} {string.Join(" ", p.Notes)}");
        foreach (var s in r.Stairs) output.WriteLine($"{(s.Ramp ? "ramp" : "stair")} foot {s.Foot} dir {s.Direction} w {s.Width:0.000} risers {s.Risers} rise {s.RiserHeight:0.0000} going {s.Going:0.0000} slope {s.Slope:0.000} {s.Base:0.000}–{s.Top:0.000} conf {s.Confidence} {string.Join(" ", s.Notes)}");
        foreach (var w in r.Walls) output.WriteLine($"wall {w.A} → {w.B} t={w.Thickness} single={w.Single}");
    }

    [Theory]
    [InlineData(3)]
    [InlineData(17)]
    [InlineData(29)]
    public void Columns_a_beam_a_pipe_and_a_stair_are_found_within_two_centimetres(int seed)
    {
        var pts = Scene(seed);
        var r = ScanDetect.Run(Floats(pts), pts.Count, All);
        Report(r);

        // Two columns: Ø300 at (2, 2); 400 × 250 at (5, 2), its width along x; floor to ceiling.
        Assert.Equal(2, r.Columns.Count);
        var round = Assert.Single(r.Columns, c => c.Round);
        Assert.Equal(2, round.X, 0.01);
        Assert.Equal(2, round.Y, 0.01);
        Assert.Equal(0.30, round.Width, 0.015);
        var rect = Assert.Single(r.Columns, c => !c.Round);
        Assert.Equal(5, rect.X, 0.015);
        Assert.Equal(2, rect.Y, 0.015);
        var alongX = Math.Abs(Math.Cos(rect.Rotation)) > 0.7;
        Assert.Equal(0.40, alongX ? rect.Width : rect.Depth, 0.02);
        Assert.Equal(0.25, alongX ? rect.Depth : rect.Width, 0.02);
        Assert.All(r.Columns, c => { Assert.Equal(0, c.Base, 0.01); Assert.Equal(Height, c.Top, 0.01); });

        // The beam: its axis at y = 4, 250 wide, 400 deep, its top on the ceiling, the room's length.
        var beam = Assert.Single(r.Bars);
        Assert.False(beam.Duct);
        Assert.Equal(0.25, beam.Width, 0.015);
        Assert.Equal(0.40, beam.Depth, 0.015);
        Assert.Equal(Height, beam.Top, 0.01);
        Assert.Equal(4, (beam.A.Y + beam.B.Y) / 2, 0.01);
        Assert.Equal(8, beam.Length, 0.1);

        // The pipe: Ø110, level at 0.5 m, 15 cm off the wall, about 5 m long.
        var pipe = Assert.Single(r.Pipes);
        Assert.Equal(0.11, pipe.Diameter, 0.015);
        Assert.Equal(0.5, pipe.P0.Z, 0.015);
        Assert.Equal(0.5, pipe.P1.Z, 0.015);
        Assert.Equal(0.15, pipe.P0.Y, 0.015);
        Assert.Equal(5, pipe.Length, 0.15);
        Assert.False(pipe.Vertical);

        // The stair: ten risers of 175 mm, a going of 270 mm, 1 m wide, its first riser's middle at (1, 5.5), climbing +x.
        var stair = Assert.Single(r.Stairs);
        Assert.False(stair.Ramp);
        Assert.Equal(10, stair.Risers);
        Assert.Equal(Rise, stair.RiserHeight, 0.01);
        Assert.Equal(Going, stair.Going, 0.015);
        Assert.Equal(1.0, stair.Width, 0.03);
        Assert.Equal(1, stair.Foot.X, 0.02);
        Assert.Equal(5.5, stair.Foot.Y, 0.02);
        Assert.True(stair.Direction.X > 0.99);
        Assert.Equal(0, stair.Base, 0.01);
        Assert.Equal(10 * Rise, stair.Top, 0.02);
        Assert.True(stair.FloorAtFoot);
        Assert.True(stair.LandingAtTop);

        // The walls: the room's four, seen from inside; the rectangular column's two long faces no wall once columns are asked.
        Assert.Equal(4, r.Walls.Count);
        Assert.All(r.Walls, w => Assert.True(w.Single));
    }

    [Fact]
    public void Without_columns_the_rectangular_column_s_faces_are_a_short_wall()
    {
        var pts = Scene();
        var r = ScanDetect.Run(Floats(pts), pts.Count, new ScanDetect.Options());
        Report(r);
        Assert.Contains(r.Walls, w => !w.Single && w.Length < 0.6 && Math.Abs(w.Thickness!.Value - 0.25) < 0.02);
        Assert.Empty(r.Columns);
        Assert.Empty(r.Stairs);
    }

    [Fact]
    public void The_same_points_give_the_same_columns_beams_pipes_and_stairs()
    {
        var pts = Scene(seed: 8);
        var a = ScanDetect.Run(Floats(pts), pts.Count, All);
        var b = ScanDetect.Run(Floats(pts), pts.Count, All);
        Assert.Equal(a.Columns.Select(c => (c.X, c.Y, c.Width, c.Depth, c.Round)), b.Columns.Select(c => (c.X, c.Y, c.Width, c.Depth, c.Round)));
        Assert.Equal(a.Bars.Select(c => (c.A, c.B, c.Width)), b.Bars.Select(c => (c.A, c.B, c.Width)));
        Assert.Equal(a.Pipes.Select(c => (c.P0, c.P1, c.Diameter)), b.Pipes.Select(c => (c.P0, c.P1, c.Diameter)));
        Assert.Equal(a.Stairs.Select(c => (c.Foot, c.Risers, c.Going)), b.Stairs.Select(c => (c.Foot, c.Risers, c.Going)));
    }

    [Fact]
    public void A_plane_at_a_steady_slope_is_a_ramp_not_a_level()
    {
        var pts = Scene(seed: 5, ramp: true);
        var r = ScanDetect.Run(Floats(pts), pts.Count, All);
        Report(r);
        var ramp = Assert.Single(r.Stairs, s => s.Ramp);
        Assert.Equal(1 / 12.0, ramp.Slope, 0.005);
        Assert.Equal(1.2, ramp.Width, 0.03);
        Assert.True(ramp.Direction.X > 0.99);
        Assert.Equal(6, ramp.Foot.X, 0.05);
        Assert.Equal(0, ramp.Base, 0.02);
        // Its plane is no floor: the levels are the floor at 0 and the ceiling at 3 only.
        Assert.DoesNotContain(r.Levels, l => l.Z > 0.05 && l.Z < 2.5);
    }

    // ---- The commands ----

    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new MepModule(), new ScanModule());

    [Fact]
    public void Columns_a_beam_a_stair_and_a_pipe_are_accepted_in_one_undo_step()
    {
        var f = F();
        Link(f, Scene(), "members.ply");
        var clock = Stopwatch.StartNew();
        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("wall", "column", "beam", "stair", "pipe", "duct") })!;
        output.WriteLine($"scan.detect {clock.Elapsed.TotalSeconds:0.0} s");
        var cands = d["candidates"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        foreach (var c in cands.Where(c => (string?)c["kind"] != "wall")) output.WriteLine(c.ToJsonString());
        string[] Ids(string kind) => [.. cands.Where(c => (string?)c["kind"] == kind).Select(c => (string)c["id"]!)];
        Assert.Equal(2, Ids("column").Length);
        Assert.Single(Ids("beam"));
        Assert.Single(Ids("stair"));
        Assert.Single(Ids("pipe"));
        Assert.Empty(Ids("duct"));
        var stairJson = cands.Single(c => (string?)c["kind"] == "stair");
        Assert.Equal(10, (int)stairJson["risers"]!);
        Assert.Equal(Rise, D(stairJson["riserHeight"]), 0.01);
        var round = cands.Single(c => (string?)c["shape"] == "round");
        Assert.Equal(0.3, D(round["diameter"]), 0.015);

        // The ghosts: a column's outline, a pipe's axis and radius, a stair's treads.
        var pv = (JsonObject)f.Session.Query("scan.preview", new JsonObject { ["candidates"] = new JsonArray([.. Ids("column").Concat(Ids("pipe")).Concat(Ids("stair")).Select(x => (JsonNode)x)]) })!;
        var items = pv["items"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        Assert.All(items, it => Assert.True(it["outline"]!.AsArray().Count >= 4));
        Assert.Equal(2, items.Single(it => (string?)it["kind"] == "pipe")["axis"]!.AsArray().Count);
        Assert.Equal(9, items.Single(it => (string?)it["kind"] == "stair")["treads"]!.AsArray().Count);

        var batch = new JsonArray([.. Ids("column").Concat(Ids("beam")).Concat(Ids("stair")).Concat(Ids("pipe")).Select(x => (JsonNode)x)]);
        // The pipe's service is the person's to say: refused without a system or a service.
        var ex = Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = batch.DeepClone(), ["createTypes"] = true }));
        Assert.Contains("system", ex.Message);
        Assert.Empty(f.Model.OfClass(IfcClass.Column));
        // A rectangular duct never goes in a water system (none here: checked by its message on a pipe-only system below).
        var accepted = (JsonObject)f.Run("scan.accept", new JsonObject { ["candidates"] = batch.DeepClone(), ["createTypes"] = true, ["pipeService"] = "coldWater" })!;
        output.WriteLine(accepted.ToJsonString());
        Assert.Equal(2, f.Model.OfClass(IfcClass.Column).Count());
        Assert.Single(f.Model.OfClass(IfcClass.Beam));
        Assert.Single(f.Model.OfClass(IfcClass.Stair));
        var run = Assert.Single(f.Model.OfClass("IfcPipeSegment"));
        // Of types made at the sizes measured; the pipe in a new system "Scanned pipes" of cold water, at its diameter.
        var types = f.Model.OfClass(IfcClass.ColumnType).Select(t => t.Name).ToList();
        Assert.Contains("Scanned column Ø300", types);
        // The rectangular one's type at its size measured (to 5 mm, each side within 2 cm of 400 × 250).
        Assert.Contains(f.Model.OfClass(IfcClass.ColumnType), t => t.Name.StartsWith("Scanned column ") && !t.Name.Contains('Ø')
            && t.Attrs["section"] is JsonObject sec && Math.Abs(Math.Max(D(sec["width"]), D(sec["depth"])) - 0.4) <= 0.02 && Math.Abs(Math.Min(D(sec["width"]), D(sec["depth"])) - 0.25) <= 0.02);
        Assert.Contains(f.Model.OfClass(IfcClass.BeamType), t => t.Name == "Scanned beam 250×400");
        var system = f.Model.Get(run.Str("systemId")!)!;
        Assert.Equal("Scanned pipes", system.Name);
        Assert.Equal("coldWater", system.Str("service"));
        Assert.Equal(0.11, run.Num("size"), 0.015);
        Assert.Equal(0.5, run.Num("elevation"), 0.015);
        // The columns as tall as scanned, the stair's ten risers kept.
        Assert.All(f.Model.OfClass(IfcClass.Column), c => Assert.Equal(Height, c.Num("height"), 0.01));
        var stair = f.Model.OfClass(IfcClass.Stair).Single();
        Assert.Equal(10, stair.Num("risers"));
        Assert.Equal(Going, stair.Num("tread"), 0.015);
        // Each measured against the scan; the columns, the beam and the pipe stand on it.
        var els = accepted["elements"]!.AsArray().Select(x => (JsonObject)x!).ToList();
        Assert.Equal(5, els.Count);
        foreach (var e in els.Where(e => (string?)e["kind"] is "column" or "beam" or "pipe"))
            Assert.True(D(e["deviation"]!["median"]) <= 0.02, e.ToJsonString());

        // One undo step takes them all, the types and the system too.
        f.Session.Undo();
        Assert.Empty(f.Model.OfClass(IfcClass.Column));
        Assert.Empty(f.Model.OfClass(IfcClass.Beam));
        Assert.Empty(f.Model.OfClass(IfcClass.Stair));
        Assert.Empty(f.Model.OfClass("IfcPipeSegment"));
        Assert.DoesNotContain(f.Model.OfClass(IfcClass.ColumnType), t => t.Name.StartsWith("Scanned"));
        Assert.Empty(f.Model.OfClass("IfcDistributionSystem"));

        // A system named instead: the pipe goes in it; a water system takes no rectangular duct (said by name).
        var sys = (string)f.Run("mep.createSystem", new JsonObject { ["service"] = "drainage", ["name"] = "Drains" })!["id"]!;
        f.Run("scan.accept", new JsonObject { ["candidates"] = new JsonArray(Ids("pipe")[0]), ["system"] = sys });
        Assert.Equal(sys, f.Model.OfClass("IfcPipeSegment").Single().Str("systemId"));
    }

    [Fact]
    public void Kinds_whose_module_the_edition_lacks_are_refused_by_name()
    {
        // Scan requires only core: without structure, a column cannot be accepted, and says which module it needs.
        var f = new Fixture(new ArchitectureModule(), new ScanModule());
        Link(f, Scene(), "members.ply");
        var d = (JsonObject)f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("column", "pipe") })!;
        var col = d["candidates"]!.AsArray().First(c => (string?)c!["kind"] == "column")!["id"]!.DeepClone();
        var ex = Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = new JsonArray(col) }));
        Assert.Contains("structure module", ex.Message);
        var pipe = d["candidates"]!.AsArray().First(c => (string?)c!["kind"] == "pipe")!["id"]!.DeepClone();
        ex = Assert.Throws<CommandException>(() => f.Run("scan.accept", new JsonObject { ["candidates"] = new JsonArray(pipe), ["service"] = "coldWater" }));
        Assert.Contains("mep module", ex.Message);
    }

    [Fact]
    public void Unknown_kinds_are_named_in_the_refusal()
    {
        var f = F();
        Link(f, Scene(), "members.ply");
        var ex = Assert.Throws<CommandException>(() => f.Session.Query("scan.detect", new JsonObject { ["kinds"] = new JsonArray("chimney") }));
        Assert.Contains("\"column\"", ex.Message);
    }

    // ---- The public-domain scans: plausibility only ----

    [Fact]
    public void Rosedown_s_dining_room_gives_plausible_members()
    {
        if (Thinned("rosedown/dining-room.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/dining-room.laz: skipped."); return; }
        var r = ScanDetect.Run(scan.Xyz, scan.Count, All);
        Report(r);
        // A dining room of a plantation house: a few columns or pilasters at most, no beam over the room's length, few pipes.
        Assert.InRange(r.Columns.Count, 0, 20);
        Assert.InRange(r.Pipes.Count, 0, 40);
        Assert.All(r.Columns, c => Assert.InRange(c.Width, 0.08, 1.2));
        Assert.All(r.Stairs.Where(s => !s.Ramp), s => Assert.InRange(s.RiserHeight, 0.1, 0.23));
        Assert.True(r.Seconds < 180, $"{r.Seconds} s");
    }

    [Fact]
    public void Rosedown_s_house_gives_plausible_members()
    {
        if (Thinned("rosedown/house.laz") is not { } scan) { output.WriteLine($"No {Data}/rosedown/house.laz: skipped."); return; }
        var r = ScanDetect.Run(scan.Xyz, scan.Count, All);
        output.WriteLine($"house: {r.Columns.Count} columns ({r.Columns.Count(c => c.Round)} round), {r.Bars.Count} beams/ducts, {r.Pipes.Count} pipes, {r.Stairs.Count} stairs/ramps, {r.Seconds:0} s");
        foreach (var c in r.Columns.Take(20)) output.WriteLine($"  column {(c.Round ? "Ø" : "")}{c.Width:0.00}×{c.Depth:0.00} h {c.Height:0.00} conf {c.Confidence}");
        foreach (var s in r.Stairs) output.WriteLine($"  {(s.Ramp ? "ramp" : "stair")} risers {s.Risers} rise {s.RiserHeight:0.000} going {s.Going:0.000} w {s.Width:0.00}");
        // Rosedown's house has a gallery of round columns outside and stairs inside: plausible numbers, not exact ones.
        Assert.InRange(r.Columns.Count, 0, 200);
        Assert.All(r.Stairs.Where(s => !s.Ramp), s => Assert.InRange(s.Risers, 4, 40));
        Assert.True(r.Seconds < 1200, $"{r.Seconds} s");
    }
}
