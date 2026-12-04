using System.Text.Json.Nodes;
using Lapin.Architecture.Roofs;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Where the wall plates go (decision 1099, forum topic 367): past a gable's ends (by a length, or to the verge), out from or
/// in from the wall line, and a top bevelled to the pitch the rafters lie flat on. Left alone, the plates are as they were.
/// </summary>
public class RoofPlateTests
{
    static JsonArray House10x6 => new(new JsonArray(0, 0), new JsonArray(10, 0), new JsonArray(10, 6), new JsonArray(0, 6));

    static string AddRoof(Fixture f, string style, JsonObject? attrs = null)
    {
        var id = (string)f.Run("architecture.addRoof", new JsonObject { ["storeyId"] = f.Storey, ["points"] = House10x6, ["style"] = style })!["id"]!;
        if (attrs != null) Update(f, id, attrs);
        return id;
    }

    static void Update(Fixture f, string id, JsonObject attrs) => f.Run("architecture.updateRoof", new JsonObject { ["id"] = id, ["attrs"] = attrs });

    static (Roof.Resolved R, List<RoofParts.Member> Members) Framing(Fixture f, string roof)
    {
        var r = Roof.Resolve(f.Model.Get(roof)!, f.Model)!;
        return (r, RoofParts.Framing(r, Roof.Solve(r).Shape!));
    }

    static List<RoofParts.Member> Plates(List<RoofParts.Member> ms) => ms.Where(m => m.Role == "plate").OrderBy(m => m.A.Y).ThenBy(m => m.A.X).ToList();

    static JsonObject Gable => new() { ["structure"] = "rafters", ["rafterSection"] = "45x195 mm", ["rafterSpacing"] = 0.6, ["gableOverhang"] = 0.4, ["overhang"] = 0.5 };

    [Fact]
    public void Left_alone_the_plates_run_corner_to_corner_on_the_wall_line_as_before()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_falu_red", Gable);
        var (r, m0) = Framing(f, roof);
        var plates = Plates(m0);
        // The golden: two plates, the eaves' walls from corner to corner, centred on the wall line, on the storey's top.
        Assert.Equal(2, plates.Count);
        var z = r.PlateZ + Roof.WallPlate.D / 2;
        Assert.Equal((new Vec3(0, 0, z), new Vec3(10, 0, z)), (plates[0].A, plates[0].B));
        Assert.Equal((new Vec3(10, 6, z), new Vec3(0, 6, z)), (plates[1].A, plates[1].B));
        Assert.All(plates, p => Assert.False(p.Bevelled));
        // The fields said with their defaults change nothing at all.
        Update(f, roof, new JsonObject { ["plateOffset"] = 0, ["plateExtend"] = 0, ["plateToVerge"] = false, ["plateTop"] = "horizontal" });
        var (r1, m1) = Framing(f, roof);
        Assert.Equal(r.BaseZ, r1.BaseZ);
        Assert.Equal(m0.Select(m => (m.Role, m.A, m.B, m.Width, m.Depth, m.Profile?.Count)), m1.Select(m => (m.Role, m.A, m.B, m.Width, m.Depth, m.Profile?.Count)));
        Assert.Equal(m0.SelectMany(m => m.Profile ?? []), m1.SelectMany(m => m.Profile ?? []));

        // A hip roof: four plates meeting at the corners.
        var hip = AddRoof(f, "traditional_campie", new JsonObject { ["structure"] = "rafters" });
        var hp = Plates(Framing(f, hip).Members);
        Assert.Equal(4, hp.Count);
        Assert.Equal(32, hp.Sum(p => p.Length), 9);
    }

    [Fact]
    public void A_plate_runs_past_a_gable_s_ends_by_a_length_or_to_the_verge_and_a_hip_corner_is_not_lengthened()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_falu_red", Gable);
        Update(f, roof, new JsonObject { ["plateExtend"] = 0.3 });
        var plates = Plates(Framing(f, roof).Members);
        Assert.All(plates, p => Assert.Equal(10.6, p.Length, 9));
        Assert.Equal(-0.3, plates[0].A.X, 9);
        Assert.Equal(10.3, plates[0].B.X, 9);

        // To the verge: the gable overhang's edge, 0.4 m out; the extension adds to it (less, it stops short).
        Update(f, roof, new JsonObject { ["plateExtend"] = 0, ["plateToVerge"] = true });
        Assert.All(Plates(Framing(f, roof).Members), p => Assert.Equal(10.8, p.Length, 9));
        Update(f, roof, new JsonObject { ["plateExtend"] = -0.02 });
        Assert.All(Plates(Framing(f, roof).Members), p => Assert.Equal(10.76, p.Length, 9));

        // One undo step each.
        f.Session.Undo();
        Assert.All(Plates(Framing(f, roof).Members), p => Assert.Equal(10.8, p.Length, 9));

        // A hip roof's plates share every corner: nothing to run past.
        var hip = AddRoof(f, "traditional_campie", new JsonObject { ["structure"] = "rafters", ["plateExtend"] = 0.5, ["plateToVerge"] = true });
        Assert.Equal(32, Plates(Framing(f, hip).Members).Sum(p => p.Length), 9);

        // The cutting list and the quantities follow.
        var row = Assert.Single(RoofTimberSchedule.Rows(f.Model), x => x.Role == "Wall plate" && Math.Abs(x.Length - 10.8) < 1e-6);
        Assert.Equal(2, row.Count);
    }

    [Fact]
    public void A_plate_moves_out_from_or_in_from_the_wall_line_and_the_rafters_seat_over_it()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_falu_red", Gable);
        var (r0, m0) = Framing(f, roof);
        Update(f, roof, new JsonObject { ["plateOffset"] = 0.03 });
        var (r, ms) = Framing(f, roof);
        var plates = Plates(ms);
        Assert.Equal(-0.03, plates[0].A.Y, 9);
        Assert.Equal(6.03, plates[1].A.Y, 9);
        Assert.All(plates, p => Assert.Equal(10, p.Length, 9));
        // The roof does not move: the planes, the ridge, the plates' height stay.
        Assert.Equal(r0.BaseZ, r.BaseZ, 12);
        Assert.Equal(m0.Where(m => m.Role == "ridge").Select(m => m.A), ms.Where(m => m.Role == "ridge").Select(m => m.A));
        // The bird's mouth reaches the plate's outer face, now 0.10 m out: nothing of a rafter under the plate's top over it.
        bool OverPlate(Vec3 v) => v.Y is > -0.099 and < 0 || v.Y is > 6 and < 6.099;
        var rafters = ms.Where(m => m.Role == "rafter").ToList();
        Assert.All(rafters.SelectMany(m => m.Body("rafter")!.Vertices).Where(OverPlate), v => Assert.True(v.Z >= r.BaseZ - 1e-9, $"{v}"));

        // Inward: a level-topped plate goes in at most half its width, so the rafters still reach it.
        Update(f, roof, new JsonObject { ["plateOffset"] = -0.2 });
        var inner = Plates(Framing(f, roof).Members);
        Assert.Equal(0.07, inner[0].A.Y, 9);

        // A hip roof's plates moved out meet at their corners, mitred: each 2 × 0.05 longer.
        var hip = AddRoof(f, "traditional_campie", new JsonObject { ["structure"] = "rafters", ["plateOffset"] = 0.05 });
        var hp = Plates(Framing(f, hip).Members);
        Assert.Equal(32 + 8 * 0.05, hp.Sum(p => p.Length), 9);
        Assert.Contains(hp, p => (p.A.Xy - new Vec2(-0.05, -0.05)).Length < 1e-9 || (p.B.Xy - new Vec2(-0.05, -0.05)).Length < 1e-9);
    }

    [Fact]
    public void A_bevelled_plate_has_its_top_in_the_rafters_plane_and_they_lie_on_it_without_a_bird_s_mouth()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_falu_red", Gable);
        var (r0, m0) = Framing(f, roof);
        var ridge0 = m0.Where(m => m.Role == "ridge").Max(m => m.A.Z);
        Update(f, roof, new JsonObject { ["plateTop"] = "bevelled" });
        var (r, ms) = Framing(f, roof);
        var plates = Plates(ms);
        Assert.Equal(2, plates.Count);
        var tan = Math.Tan(38 * Math.PI / 180);
        var (w, d) = Roof.WallPlate;
        // The plate on the y = 0 wall: its top falls outward (-y) at the pitch, through the planes' height on the wall line.
        var p0 = plates[0];
        Assert.True(p0.Bevelled);
        Assert.Equal(tan, p0.TopFall, 9);
        Assert.Equal(d, p0.Depth, 9);
        var sec = p0.SectionAt(p0.A);
        Assert.Equal(r.PlateZ, sec[0].Z, 9);
        Assert.Equal(r.PlateZ, sec[1].Z, 9);
        Assert.Equal(r.BaseZ + w / 2 * tan, sec[2].Z, 9);     // inner top edge (y = +0.07)
        Assert.Equal(r.BaseZ - w / 2 * tan, sec[3].Z, 9);     // outer top edge (y = -0.07)
        Assert.Equal(0.07, sec[2].Y, 9);
        // A valid body: a prism of six faces, its volume length × width × depth on the centre line.
        var body = p0.Body("plate")!;
        Assert.Equal(6, body.Faces.Length);
        Assert.Equal(p0.Volume, Measure.SignedVolume(body), 9);
        // The rafters lie flat on it: no seat cut (plumb ends, four corners), their underside through the plate's top edges.
        var rafters = ms.Where(m => m.Role == "rafter").ToList();
        Assert.All(rafters, m => Assert.Equal(4, m.Profile!.Count));
        var south = rafters.Where(m => m.Profile!.Min(q => q.Y) < 0).ToList();
        Assert.NotEmpty(south);
        foreach (var m in south)
        {
            // The underside runs from the tail's foot to the top's foot: z(y) = BaseZ + y·tan.
            var (foot, head) = (m.Profile![0], m.Profile[1]);
            double Under(double y) => foot.Z + (head.Z - foot.Z) * (y - foot.Y) / (head.Y - foot.Y);
            Assert.Equal(sec[2].Z, Under(0.07), 9);
            Assert.Equal(sec[3].Z, Under(-0.07), 9);
        }
        // The roof stays: the ridge, the planes' height over the plates.
        Assert.Equal(r0.BaseZ, r.BaseZ, 12);
        Assert.Equal(ridge0, ms.Where(m => m.Role == "ridge").Max(m => m.A.Z), 12);
        // Out from the wall line too: the top still in the plane, the plate shallower on its centre line.
        Update(f, roof, new JsonObject { ["plateOffset"] = 0.03 });
        var shifted = Plates(Framing(f, roof).Members)[0];
        Assert.Equal(d - 0.03 * tan, shifted.Depth, 9);
        Assert.Equal(r.BaseZ - (0.03 + w / 2) * tan, shifted.SectionAt(shifted.A)[3].Z, 9);

        // The parts, the cutting list and IFC take it: a member PLATE whose body is the bevelled prism.
        Assert.Contains(f.Session.Geometry(roof)!.Parts, x => x.Key == "timber:plate:1");
        var path = Path.Combine(Path.GetTempPath(), $"bevel-plate-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var file = StepFile.Read(path);
            Assert.Equal(2, file.OfType("IFCMEMBER").Count(x => x[8] is StepEnum { Value: "PLATE" }));
        }
        finally { File.Delete(path); }

        // Under trusses the plate stays level (their bottom chords lie on it).
        var g = new Fixture();
        var truss = AddRoof(g, "se_truss", new JsonObject { ["plateTop"] = "bevelled" });
        Assert.All(Plates(Framing(g, truss).Members), p => Assert.False(p.Bevelled));
    }

    [Fact]
    public void A_truss_s_bottom_chord_runs_to_the_moved_plate_s_outer_face()
    {
        var f = new Fixture();
        var roof = AddRoof(f, "se_truss");
        var chord0 = Framing(f, roof).Members.First(m => m.Role == "bottomChord").Length;
        Update(f, roof, new JsonObject { ["plateOffset"] = 0.04 });
        var chord = Framing(f, roof).Members.First(m => m.Role == "bottomChord").Length;
        Assert.Equal(chord0 + 0.08, chord, 9);
    }

    [Fact]
    public void The_plate_s_place_is_a_field_of_the_framing_kept_by_styles_and_types()
    {
        var f = new Fixture();
        var cls = f.Session.Reader.Describe(IfcClass.Roof)!;
        var keys = cls.Fields.Select(x => x.Key).ToList();
        foreach (var k in new[] { "plateOffset", "plateExtend", "plateToVerge", "plateTop" })
        {
            Assert.Contains(k, keys);
            Assert.Contains(k, ProjectRoofStyles.Fields);
            Assert.Contains(k, RoofTypes.Fields);
        }
        Assert.True(keys.IndexOf("plateOffset") > keys.IndexOf("plateFlat"));
        var a = AddRoof(f, "se_falu_red", new JsonObject { ["structure"] = "rafters", ["plateOffset"] = 0.02, ["plateExtend"] = 0.25, ["plateToVerge"] = true, ["plateTop"] = "bevelled" });
        var sid = (string)f.Run("architecture.saveRoofStyle", new JsonObject { ["id"] = a, ["name"] = "Bevelled plates" })!["styleId"]!;
        var b = AddRoof(f, "traditional_campie");
        f.Run("architecture.roofStyle", new JsonObject { ["id"] = b, ["style"] = sid });
        var e = f.Model.Get(b)!;
        Assert.Equal((0.02, 0.25, true, "bevelled"), (e.Num("plateOffset"), e.Num("plateExtend"), e.Bool("plateToVerge"), e.Str("plateTop")));
    }
}
