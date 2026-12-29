using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Purlins on top of the rafters (forum topic 481): <c>purlinPosition: over</c> lays level purlins across the rafters' tops, square
/// to the slope, at a spacing up each slope from an offset at the eave, with one under the ridge; under any framing system (rafters,
/// couples, trusses). The covering rests on them. Under, the default, leaves the roof as it was.
/// </summary>
public sealed class RoofPurlinsOverTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-purlins-over").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static JsonArray Rect(double x, double y) => new(new JsonArray(0, 0), new JsonArray(x, 0), new JsonArray(x, y), new JsonArray(0, y));

    static string AddRoof(Fixture f, string style, JsonObject? attrs = null, double x = 10, double y = 6)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(x, y), ["style"] = style })!["id"]!;
        if (attrs != null) f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });
        return id;
    }

    static (Roof.Resolved R, RoofShape S, List<RoofParts.Member> Members) Framing(Fixture f, string roof)
    {
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var s = Roof.Solve(r).Shape!;
        return (r, s, RoofParts.Framing(r, s));
    }

    /// <summary>A gable 30°, eaves 0.5 m out, verges 0.3 m, rafters 8×16 at 0.8 m on purlins 14×16.</summary>
    static JsonObject Gable30(JsonObject? more = null)
    {
        var o = new JsonObject { ["structure"] = "rafters", ["pitch"] = 30, ["overhang"] = 0.5, ["gableOverhang"] = 0.3, ["rafterSection"] = "8x16" };
        foreach (var (k, v) in more ?? []) o[k] = v?.DeepClone();
        return o;
    }

    /// <summary>The plane a purlin over the rafters lies on: the one its section stands square to.</summary>
    static RoofPlane PlaneOf(RoofShape s, RoofParts.Member m) => s.Planes.MaxBy(p =>
    {
        var n = VecMath.NewellNormal(p.Points).Normalized();
        return Math.Abs(Vec3.Dot(n, m.Up.Normalized()));
    })!;

    [Fact]
    public void Over_lays_level_purlins_across_the_rafters_tops_at_the_spacing_up_each_slope()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "over" }));
        var (r, s, members) = Framing(f, roof);
        Assert.True(r.PurlinsOver);
        var purlins = members.Where(m => m.Role == "purlin").ToList();
        // Up the 3.5 m / cos 30° = 4.041 m slope from 0.1 m, every metre: 0.1 (raised over the tails), 1.1, 2.1, 3.1, and one under the ridge.
        Assert.Equal(10, purlins.Count);
        var rd = 0.16;
        var (pw, pd) = Roof.Purlin;
        var slope = 3.5 / Math.Cos(Math.PI / 6);
        foreach (var side in purlins.GroupBy(m => Math.Sign(m.Up.Y)))
        {
            var ups = new List<double>();
            foreach (var m in side)
            {
                Assert.Equal((pw, pd), (m.Width, m.Depth));
                Assert.Equal(m.A.Z, m.B.Z, 9);                                  // level
                Assert.Equal(10.6, m.Length, 6);                                // from verge to verge
                var plane = PlaneOf(s, m);
                var n = VecMath.NewellNormal(plane.Points).Normalized();
                if (n.Z < 0) n = -n;
                Assert.Equal(1, Math.Abs(Vec3.Dot(n, m.Up.Normalized())), 9);  // its section square to the slope
                // Its centre a rafter's depth and half its own over the rafters' underside: its underside on their tops.
                Assert.Equal(rd + pd / 2, Vec3.Dot(m.A - plane.Points[0], n), 9);
                var under = m.A - n * (rd + pd / 2);
                ups.Add((under.Z - plane.Points.Min(q => q.Z)) / Math.Sin(Math.PI / 6));
            }
            // The lowest goes up from 0.1 m until its body, on the rafters' tops, stays inside the eave line (forum topic 627).
            var least = pw / 2 + (rd + pd) * Math.Tan(Math.PI / 6);
            Assert.Equal([least, 1.1, 2.1, 3.1, slope - pw / 2], ups.Order().ToList(), new Tol(1e-6));
        }
        // No purlins under the rafters any more; the ridge beam stays; the covering lies on the purlins.
        Assert.Single(members, m => m.Role == "ridge");
        Assert.Equal(rd + pd, r.StructureDepth, 9);
        // Each a part of its own, its body as long as it and its section.
        var parts = f.Session.Geometry(roof)!.Parts.Where(p => p.Key!.StartsWith("timber:purlin:")).ToList();
        Assert.Equal(10, parts.Count);
        Assert.All(parts, p => Assert.Equal(10.6 * pw * pd, Measure.Volume(p.Solid), 6));
    }

    [Fact]
    public void Under_is_the_default_and_leaves_the_roof_as_it_was()
    {
        var f = new Fixture();
        var plain = AddRoof(f, "ro_saxon", Gable30());
        var under = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "under", ["purlinSpacing"] = 0.5, ["purlinOffset"] = 0.3 }));
        var (r0, _, m0) = Framing(f, plain);
        var (r1, _, m1) = Framing(f, under);
        Assert.False(r0.PurlinsOver);
        Assert.Equal(r0.StructureDepth, r1.StructureDepth);
        Assert.Equal(0.16 + Roof.Battens, r0.StructureDepth, 9);
        Assert.Equal(m0.Select(m => (m.Role, m.A, m.B, m.Width, m.Depth)), m1.Select(m => (m.Role, m.A, m.B, m.Width, m.Depth)));
        // The purlins under the rafters: one per slope, its top under them.
        Assert.Equal(2, m0.Count(m => m.Role == "purlin"));
        Assert.All(m0.Where(m => m.Role == "purlin"), m => Assert.Equal(default, m.Up));
        var g0 = f.Session.Geometry(plain)!.Parts;
        var g1 = f.Session.Geometry(under)!.Parts;
        Assert.Equal(g0.Select(p => (p.Key, Math.Round(Measure.Volume(p.Solid), 9))), g1.Select(p => (p.Key, Math.Round(Measure.Volume(p.Solid), 9))));
    }

    [Fact]
    public void Over_takes_its_spacing_and_offset_and_goes_on_trusses_and_couples_too()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_truss", new JsonObject { ["purlinPosition"] = "over", ["purlinSpacing"] = 0.6, ["purlinOffset"] = 0.25, ["purlinSection"] = "45x70 mm" });
        var (r, s, members) = Framing(f, roof);
        Assert.Contains(members, m => m.Truss >= 0);
        var purlins = members.Where(m => m.Role == "purlin").ToList();
        Assert.NotEmpty(purlins);
        var planes = s.Planes.Count;
        var lowest = purlins.GroupBy(m => Math.Sign(m.Up.Y)).Select(g => g.Min(m =>
        {
            var plane = PlaneOf(s, m);
            var n = VecMath.NewellNormal(plane.Points).Normalized();
            if (n.Z < 0) n = -n;
            var under = m.A - n * (r.Rafter.D + m.Depth / 2);
            return (under.Z - plane.Points.Min(q => q.Z)) / Math.Sin(plane.Pitch * Math.PI / 180);
        })).ToList();
        Assert.Equal(planes, lowest.Count);
        Assert.All(lowest, u => Assert.Equal(0.25, u, 6));
        Assert.All(purlins, m => Assert.Equal((0.045, 0.07), (m.Width, m.Depth)));
        // Rows 0.6 apart up each slope.
        foreach (var side in purlins.GroupBy(m => Math.Sign(m.Up.Y)))
        {
            var zs = side.Select(m => m.A.Z).Distinct().Order().ToList();
            var gaps = zs.Zip(zs.Skip(1), (a, b) => b - a).ToList();
            var pitch = s.Planes[0].Pitch * Math.PI / 180;
            Assert.All(gaps.Take(gaps.Count - 1), g => Assert.Equal(0.6 * Math.Sin(pitch), g, 6));
        }
        Assert.Equal(r.Rafter.D + 0.07, r.StructureDepth, 9);

        var couples = AddRoof(f, "nordic_collar", new JsonObject { ["purlinPosition"] = "over" });
        Assert.Contains(Framing(f, couples).Members, m => m.Role == "purlin");
    }

    [Fact]
    public void Over_a_hip_end_the_purlins_shorten_up_the_slope()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "traditional_campie", new JsonObject { ["structure"] = "rafters", ["purlinPosition"] = "over" });
        var (_, s, members) = Framing(f, roof);
        var purlins = members.Where(m => m.Role == "purlin").ToList();
        // On a hip end (its eave along y): the higher the row, the shorter.
        var end = purlins.Where(m => Math.Abs(m.Up.X) > 0.1 && m.Up.X > 0).OrderBy(m => m.A.Z).ToList();
        Assert.True(end.Count >= 2);
        for (var i = 1; i < end.Count; i++) Assert.True(end[i].Length < end[i - 1].Length);
        Assert.All(purlins, m => Assert.True(m.Length > 0.05));
    }

    [Fact]
    public void Over_purlins_go_out_as_IfcMember_PURLIN_counted_in_the_quantities_with_stable_ids()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "over" }));
        var (_, _, members) = Framing(f, roof);
        var purlins = members.Where(m => m.Role == "purlin").ToList();
        var length = f.Session.Quantities(roof).SelectMany(q => q.Quantities).Where(q => q.Name == "PurlinLength").Sum(q => q.Value);
        Assert.Equal(purlins.Sum(m => m.Length), length, 6);
        Assert.Contains(RoofTimberSchedule.Rows(f.Model), x => x.Role == "Purlin" && x.Section == "140x160 mm");

        var a = Path.Combine(_dir, "a.ifc");
        IfcExport.Write(f.Session, a);
        var file = StepFile.Read(a);
        Assert.Equal(purlins.Count, file.OfType("IFCMEMBER").Count(e => e[8] is StepEnum { Value: "PURLIN" }));
        // Changed and undone: the same file, its purlins' GlobalIds as they were.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["purlinSpacing"] = 0.7 } });
        Assert.NotEqual(purlins.Count, Framing(f, roof).Members.Count(m => m.Role == "purlin"));
        f.Session.Undo();
        var b = Path.Combine(_dir, "b.ifc");
        IfcExport.Write(f.Session, b);
        static IEnumerable<string> Lines(string p) => File.ReadAllLines(p).Where(l => !l.StartsWith("FILE_NAME", StringComparison.Ordinal));
        Assert.Equal(Lines(a), Lines(b));
    }

    [Fact]
    public void The_configurators_section_shows_the_purlins_over_the_rafters()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "over" }));
        var p = (JsonObject)f.Session.Query("architecture.roofPreview", new JsonObject { ["id"] = roof })!;
        var items = ((JsonArray)p["section"]!["items"]!).OfType<JsonObject>().Where(i => (string?)i["role"] == "purlin").ToList();
        Assert.Equal(10, items.Count);
        // Each cut square to its slope: not an upright box (its corners' heights differ by more than its depth).
        Assert.All(items, i =>
        {
            var zs = ((JsonArray)i["pts"]!).Where((_, k) => k % 2 == 1).Select(v => (double)v!).ToList();
            Assert.True(zs.Max() - zs.Min() > Roof.Purlin.D + 0.01);
        });
    }

    [Fact]
    public void Over_purlins_grow_with_the_roof_not_with_its_square()
    {
        var f = new Fixture();
        var small = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "over", ["purlinSpacing"] = 0.3, ["rafterSpacing"] = 0.6 }), 30, 12);
        var large = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["purlinPosition"] = "over", ["purlinSpacing"] = 0.3, ["rafterSpacing"] = 0.6 }), 120, 12);
        Framing(f, small); Framing(f, large);
        static double Time(Action a) { var best = double.MaxValue; for (var i = 0; i < 5; i++) { var w = Stopwatch.StartNew(); a(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); } return best; }
        var ts = Time(() => Framing(f, small));
        var tl = Time(() => Framing(f, large));
        var (ns, nl) = (Framing(f, small).Members.Count, Framing(f, large).Members.Count);
        Assert.InRange(nl / (double)ns, 2.5, 5);
        // Four times the roof: about four times the time (sixteen if every member looked at every other); a margin for a busy machine.
        Assert.True(tl < Math.Max(5, ts) * 10, $"{ts:0.0} ms → {tl:0.0} ms");
    }

    sealed class Tol(double eps) : IEqualityComparer<double>
    {
        public bool Equals(double a, double b) => Math.Abs(a - b) <= eps;
        public int GetHashCode(double v) => 0;
    }
}
