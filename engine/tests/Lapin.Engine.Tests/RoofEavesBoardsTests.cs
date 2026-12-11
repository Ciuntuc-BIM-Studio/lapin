using System.Diagnostics;
using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Fascias, soffits and bargeboards (forum topic 482): off by default (the roof as it was); asked for, a fascia along every eave
/// (its outer face where the rafters ended, the rafters stopping its thickness short, mitred at a hip corner), soffits under the
/// overhangs (level or sloped under the eaves, sloped under the rakes) and bargeboards along the verges, each a part of the roof.
/// </summary>
public sealed class RoofEavesBoardsTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("lapin-eaves-boards").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    static JsonArray Rect(double x, double y) => new(new JsonArray(0, 0), new JsonArray(x, 0), new JsonArray(x, y), new JsonArray(0, y));

    static string AddRoof(Fixture f, string style, JsonObject? attrs = null, double x = 10, double y = 6)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = Rect(x, y), ["style"] = style })!["id"]!;
        if (attrs != null) f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });
        return id;
    }

    /// <summary>A gable 30°, eaves 0.5 m out, verges 0.3 m, rafters 8×16.</summary>
    static JsonObject Gable30(JsonObject? more = null)
    {
        var o = new JsonObject { ["structure"] = "rafters", ["pitch"] = 30, ["overhang"] = 0.5, ["gableOverhang"] = 0.3, ["rafterSection"] = "8x16" };
        foreach (var (k, v) in more ?? []) o[k] = v?.DeepClone();
        return o;
    }

    static (Roof.Resolved R, RoofShape S, List<RoofParts.Member> Members, List<RoofParts.Board> Boards) Build(Fixture f, string roof)
    {
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        var s = Roof.Solve(r).Shape!;
        return (r, s, RoofParts.Framing(r, s), RoofParts.EavesBoards(r, s));
    }

    static List<GeometryPart> Parts(Fixture f, string roof, string prefix) => f.Session.Geometry(roof)!.Parts.Where(p => p.Key!.StartsWith(prefix + ":")).ToList();

    static readonly double Tan30 = Math.Tan(Math.PI / 6), Cos30 = Math.Cos(Math.PI / 6);

    [Fact]
    public void Off_by_default_the_roof_is_as_it_was()
    {
        var f = new Fixture();
        var plain = AddRoof(f, "ro_saxon", Gable30());
        var off = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["fascia"] = false, ["bargeboards"] = false, ["soffit"] = "none", ["fasciaThickness"] = 0.04, ["fasciaHeight"] = 0.3, ["soffitThickness"] = 0.03 }));
        var (_, _, m0, b0) = Build(f, plain);
        var (_, _, m1, b1) = Build(f, off);
        Assert.Empty(b0);
        Assert.Empty(b1);
        Assert.Equal(m0.Select(m => (m.Role, m.A, m.B)), m1.Select(m => (m.Role, m.A, m.B)));
        var g0 = f.Session.Geometry(plain)!.Parts;
        var g1 = f.Session.Geometry(off)!.Parts;
        Assert.Equal(g0.Select(p => (p.Key, Math.Round(Measure.Volume(p.Solid), 9))), g1.Select(p => (p.Key, Math.Round(Measure.Volume(p.Solid), 9))));
        Assert.DoesNotContain(g0, p => p.Key!.StartsWith("fascia:") || p.Key.StartsWith("soffit:") || p.Key.StartsWith("barge:"));
        Assert.DoesNotContain(f.Session.Quantities(plain), q => q.Name == "Lapin_RoofEavesQuantities");
    }

    [Fact]
    public void A_fascia_runs_along_each_eave_its_outer_face_where_the_rafters_ended_and_they_stop_short_of_it()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["fascia"] = true }));
        var (r, _, members, boards) = Build(f, roof);
        var fascias = boards.Where(b => b.Role == "fascia").ToList();
        Assert.Equal(2, fascias.Count);
        var eaveZ = r.BaseZ - 0.5 * Tan30;
        Assert.All(fascias, b =>
        {
            Assert.Equal(10.6, b.Length, 6);
            var ys = b.Footprint.Select(q => q.Y).ToList();
            Assert.Equal(0.025, ys.Max() - ys.Min(), 6);
            // Its outer face on the eave line, 0.5 m out of the wall.
            Assert.True(Math.Abs(ys.Min() + 0.5) < 1e-6 || Math.Abs(ys.Max() - 6.5) < 1e-6);
            // Its top at the rafters' top over the eave line, 200 mm high.
            var q = b.Footprint[0];
            Assert.Equal(eaveZ + 0.16 / Cos30, b.Top(q), 6);
            Assert.Equal(0.20, b.Top(q) - b.Bottom(q), 6);
            Assert.Equal(10.6 * 0.025 * 0.2, Measure.Volume(b.Body!), 6);
        });
        // The rafters of the slope over y = 0 stop 25 mm in from its eave line, their plumb tails against the fascia.
        var low = members.Where(m => m.Role == "rafter" && m.Profile!.All(p => p.Y < 3.01)).ToList();
        Assert.NotEmpty(low);
        Assert.All(low, m => Assert.Equal(-0.475, m.Profile!.Min(p => p.Y), 6));
        // Each a part of its own, an IfcMember named a fascia board, measured in the quantities.
        var parts = Parts(f, roof, "fascia");
        Assert.Equal(["fascia:1", "fascia:2"], parts.Select(p => p.Key));
        Assert.All(parts, p => Assert.Equal(new PartIfcClass("IfcMember", "USERDEFINED", "Fascia board"), p.Ifc));
        Assert.Equal("Fascia board 25x200 mm", parts[0].Name);
        var q2 = f.Session.Quantities(roof).Single(q => q.Name == "Lapin_RoofEavesQuantities");
        Assert.Equal(21.2, q2.Quantities.Single(q => q.Name == "FasciaLength").Value, 6);
    }

    [Fact]
    public void Round_a_hip_roof_the_fascias_meet_in_mitres_and_the_hip_rafters_stop_inside_them()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "traditional_campie", new JsonObject { ["structure"] = "rafters", ["fascia"] = true, ["fasciaThickness"] = 0.03, ["fasciaHeight"] = 0.25 });
        var (_, s, members, boards) = Build(f, roof);
        var fascias = boards.Where(b => b.Role == "fascia").ToList();
        Assert.Equal(4, fascias.Count);
        // Mitred at both ends: the inner face shorter by a thickness at each end, its volume the trapezoid's.
        Assert.All(fascias, b => Assert.Equal((b.Length - 0.03) * 0.03 * 0.25, Measure.Volume(b.Body!), 6));
        // The hips end inside the fascias, not at the corners.
        var corners = s.Lines.Where(l => l.Kind == LineKind.Eave).SelectMany(l => new[] { l.A.Xy, l.B.Xy }).ToList();
        var hips = members.Where(m => m.Role == "hip").ToList();
        Assert.Equal(4, hips.Count);
        Assert.All(hips, h =>
        {
            var low = h.A.Z < h.B.Z ? h.A : h.B;
            var near = corners.Min(c => (c - low.Xy).Length);
            Assert.Equal(0.03 * Math.Sqrt(2), near, 3);
        });
    }

    [Fact]
    public void A_level_soffit_closes_the_eaves_and_sloped_ones_the_rakes()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["fascia"] = true, ["soffit"] = "horizontal" }));
        var (r, _, _, boards) = Build(f, roof);
        var soffits = boards.Where(b => b.Role == "soffit").ToList();
        // Two under the eaves, four under the rakes (two slopes, two gables).
        Assert.Equal(6, soffits.Count);
        var eaves = soffits.Where(b => Math.Abs(b.Top(b.Footprint[0]) - b.Top(b.Footprint[2])) < 1e-9 && (b.Footprint.All(q => q.Y < 1e-9) || b.Footprint.All(q => q.Y > 6 - 1e-9))).ToList();
        Assert.Equal(2, eaves.Count);
        // From the wall to the fascia's inner face, verge to verge, at the rafters' lowest underside there, 20 mm thick.
        var zTop = r.BaseZ - (0.5 - 0.025) * Tan30;
        Assert.All(eaves, b =>
        {
            Assert.Equal(0.475 * 10.6, b.Area, 6);
            Assert.Equal(zTop, b.Top(b.Footprint[0]), 6);
            Assert.Equal(0.02, b.Top(b.Footprint[0]) - b.Bottom(b.Footprint[0]), 9);
            Assert.Equal(0.475 * 10.6 * 0.02, Measure.Volume(b.Body!), 6);
        });
        // A rake's: from the gable wall to the verge (0.3 m), up its slope from the eave wall to the ridge (3 m), on the slope.
        var rakes = soffits.Except(eaves).ToList();
        Assert.All(rakes, b => Assert.Equal(0.3 * 3 / Cos30, b.Area, 6));
        Assert.Equal(2 * 0.475 * 10.6 + 4 * 0.3 * 3 / Cos30, f.Session.Quantities(roof).Single(q => q.Name == "Lapin_RoofEavesQuantities").Quantities.Single(q => q.Name == "SoffitArea").Value, 6);
        Assert.All(Parts(f, roof, "soffit"), p => Assert.Equal("IfcCovering", p.Ifc!.Class));

        // Sloped: under the rafters, parallel to the slope.
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["soffit"] = "sloped" } });
        var sloped = Build(f, roof).Boards.Where(b => b.Role == "soffit").ToList();
        Assert.Equal(6, sloped.Count);
        var eave = sloped.First(b => b.Footprint.All(q => q.Y <= 0 + 1e-9));
        var (wall, edge) = (new Vec2(5, 0), new Vec2(5, -0.475));
        Assert.Equal(r.BaseZ, eave.Top(wall), 6);
        Assert.Equal(r.BaseZ - 0.475 * Tan30, eave.Top(edge), 6);
        Assert.Equal(0.475 * 10.6 / Cos30, eave.Area, 6);
    }

    [Fact]
    public void Bargeboards_run_up_the_verges_outside_them_and_meet_plumb_on_the_ridge()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["bargeboards"] = true, ["fasciaMaterial"] = "Timber" }));
        var (r, s, _, boards) = Build(f, roof);
        var barges = boards.Where(b => b.Role == "barge").ToList();
        Assert.Equal(4, barges.Count);
        var slope = 3.5 / Cos30;
        Assert.All(barges, b =>
        {
            Assert.Equal(slope, b.Length, 6);
            // Outside the verge (x = −0.3 or 10.3), 25 mm thick.
            var xs = b.Footprint.Select(q => q.X).ToList();
            Assert.True(Math.Abs(xs.Max() + 0.3) < 1e-6 || Math.Abs(xs.Min() - 10.3) < 1e-6);
            Assert.Equal(0.025, xs.Max() - xs.Min(), 6);
            Assert.Equal(slope * 0.025 * 0.2, Measure.Volume(b.Body!), 6);
        });
        var ridge = s.Lines.Single(l => l.Kind == LineKind.Ridge);
        Assert.Equal(ridge.A.Z + 0.16 / Cos30, barges.Max(b => b.Body!.Vertices.Max(v => v.Z)), 6);
        Assert.DoesNotContain(boards, b => b.Role is "fascia" or "soffit");
        Assert.Equal(4 * slope, f.Session.Quantities(roof).Single(q => q.Name == "Lapin_RoofEavesQuantities").Quantities.Single(q => q.Name == "BargeboardLength").Value, 6);
    }

    [Fact]
    public void The_boards_go_out_to_IFC_with_ids_that_stay_through_an_edit_undone()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["fascia"] = true, ["bargeboards"] = true, ["soffit"] = "sloped" }));
        var a = Path.Combine(_dir, "a.ifc");
        IfcExport.Write(f.Session, a);
        var file = StepFile.Read(a);
        Assert.Equal(2, file.OfType("IFCMEMBER").Count(e => e[4] is "Fascia board"));
        Assert.Equal(4, file.OfType("IFCMEMBER").Count(e => e[4] is "Bargeboard"));
        Assert.Equal(6, file.OfType("IFCCOVERING").Count(e => e[8] is StepEnum { Value: "CEILING" }));
        f.Run("architecture.updateRoof", new JsonObject { ["id"] = roof, ["attrs"] = new JsonObject { ["fasciaHeight"] = 0.3 } });
        f.Session.Undo();
        var b = Path.Combine(_dir, "b.ifc");
        IfcExport.Write(f.Session, b);
        static IEnumerable<string> Lines(string p) => File.ReadAllLines(p).Where(l => !l.StartsWith("FILE_NAME", StringComparison.Ordinal));
        Assert.Equal(Lines(a), Lines(b));
    }

    [Fact]
    public void The_configurators_section_shows_the_fascias_and_soffits_and_no_frameless_roof_takes_them()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["fascia"] = true, ["soffit"] = "horizontal" }));
        var p = (JsonObject)f.Session.Query("architecture.roofPreview", new JsonObject { ["id"] = roof })!;
        var roles = ((JsonArray)p["section"]!["items"]!).OfType<JsonObject>().Select(i => (string?)i["role"]).ToList();
        Assert.Equal(2, roles.Count(x => x == "fascia"));
        Assert.Equal(2, roles.Count(x => x == "soffit"));

        var deck = AddRoof(f, "ro_saxon", Gable30(new JsonObject { ["structure"] = "none", ["fascia"] = true, ["soffit"] = "sloped", ["bargeboards"] = true }));
        Assert.Empty(Build(f, deck).Boards);
    }

    [Fact]
    public void The_boards_grow_with_the_roof_not_with_its_square()
    {
        var f = new Fixture();
        var more = new JsonObject { ["fascia"] = true, ["soffit"] = "horizontal", ["bargeboards"] = true, ["rafterSpacing"] = 0.6 };
        var small = AddRoof(f, "ro_saxon", Gable30(more), 30, 12);
        var large = AddRoof(f, "ro_saxon", Gable30(more), 120, 12);
        Build(f, small); Build(f, large);
        static double Time(Action a) { var best = double.MaxValue; for (var i = 0; i < 5; i++) { var w = Stopwatch.StartNew(); a(); best = Math.Min(best, w.Elapsed.TotalMilliseconds); } return best; }
        var ts = Time(() => Build(f, small));
        var tl = Time(() => Build(f, large));
        Assert.True(tl < Math.Max(5, ts) * 10, $"{ts:0.0} ms → {tl:0.0} ms");
        Assert.Equal(Build(f, small).Boards.Count, Build(f, large).Boards.Count);
    }
}
