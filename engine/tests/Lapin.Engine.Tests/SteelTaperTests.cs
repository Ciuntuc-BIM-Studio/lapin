using System.Text.Json.Nodes;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Platform.Analysis;
using Lapin.Steel;
using Lapin.Structure;
using Lapin.Studio;

namespace Lapin.Engine.Tests;

/// <summary>Tapered members (decision 968, forum topic 341): a depth that runs evenly along a member, its body, quantities, IFC, a hall's tapered frames.</summary>
public class SteelTaperTests
{
    static Fixture F() => new(new StructureModule(), new SteelModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params double[] v) => new([.. v.Select(x => (JsonNode)x)]);

    static string Member(Fixture f, string profile, double x1, double y1, double z1, double x2, double y2, double z2)
    {
        var type = (string)f.Run("steel.createType", new JsonObject { ["section"] = profile })!["id"]!;
        return (string)f.Run("steel.addMember", new JsonObject { ["storeyId"] = f.Storey, ["typeId"] = type, ["x1"] = x1, ["y1"] = y1, ["z1"] = z1, ["x2"] = x2, ["y2"] = y2, ["z2"] = z2 })!["id"]!;
    }

    static void Taper(Fixture f, string id, double? start, double? end, string? align = null)
    {
        var a = new JsonObject { ["ids"] = new JsonArray(id) };
        if (start != null) a["startDepth"] = start;
        if (end != null) a["endDepth"] = end;
        if (align != null) a["align"] = align;
        f.Run("steel.setTaper", a);
    }

    static Solid Body(Fixture f, string id) => f.Session.Geometry(id)!.Parts.First(p => p.Key == "body").Solid;
    static IEnumerable<Vec3> Near(Fixture f, string id, double x) => Body(f, id).Vertices.Where(p => Math.Abs(p.X - x) < 1e-6);
    static double MeshVolume(MeshBuilder mesh) => mesh.T.Sum(t => Vec3.Dot(mesh.V[t.A], Vec3.Cross(mesh.V[t.B], mesh.V[t.C]))) / 6;

    [Fact]
    public void A_member_tapers_from_one_depth_to_another_its_top_straight()
    {
        var f = F();
        // An IPE 400 6 m long, centred 3 m up: 600 mm deep at its start, 300 at its end, its top flange where the IPE's is.
        var m = Member(f, "IPE 400", 0, 0, 3, 6, 0, 3);
        Taper(f, m, 0.6, 0.3);
        Assert.Null(f.Session.Geometry(m)!.Diagnostics);
        Assert.Equal(3.2, Near(f, m, 0).Max(p => p.Z), 9);
        Assert.Equal(3.2, Near(f, m, 6).Max(p => p.Z), 9);
        Assert.Equal(2.6, Near(f, m, 0).Min(p => p.Z), 9);
        Assert.Equal(2.9, Near(f, m, 6).Min(p => p.Z), 9);
        // The flanges keep their thickness: 13.5 mm under the top at both ends.
        Assert.Contains(Near(f, m, 6), p => Math.Abs(p.Z - (2.9 + 0.0135)) < 1e-9);

        // An I's area runs evenly with its depth: the volume is the mean section's times the length.
        var ipe = Section.Catalogue["IPE 400"];
        var (a0, a1) = (Lapin.Structure.Taper.At(ipe, 0.6).SharpArea, Lapin.Structure.Taper.At(ipe, 0.3).SharpArea);
        Assert.Equal(6 * (a0 + a1) / 2, Measure.Volume(Body(f, m)), 9);
        var q = f.Session.Quantities(m).Single(s => s.Name == "Qto_MemberBaseQuantities").Quantities;
        var mid = Lapin.Structure.Taper.At(ipe, 0.45);
        Assert.Equal(mid.Area, q.Single(x => x.Name == "CrossSectionArea").Value, 9);
        Assert.Equal(6 * (a0 + a1) / 2 * mid.RealRatio, q.Single(x => x.Name == "NetVolume").Value, 9);
    }

    [Fact]
    public void A_taper_keeps_its_bottom_or_its_axis_straight_when_asked()
    {
        var f = F();
        var m = Member(f, "IPE 400", 0, 0, 3, 6, 0, 3);
        Taper(f, m, null, 0.3, "center");
        Assert.Equal(3.2, Near(f, m, 0).Max(p => p.Z), 9);
        Assert.Equal(3.15, Near(f, m, 6).Max(p => p.Z), 9);
        Assert.Equal(2.85, Near(f, m, 6).Min(p => p.Z), 9);
        Taper(f, m, null, 0.3, "bottom");
        Assert.Equal(2.8, Near(f, m, 6).Min(p => p.Z), 9);
        Assert.Equal(3.1, Near(f, m, 6).Max(p => p.Z), 9);
    }

    [Fact]
    public void A_taper_is_refused_where_it_cannot_be_and_taken_off_by_giving_no_depth()
    {
        var f = F();
        var m = Member(f, "IPE 400", 0, 0, 3, 6, 0, 3);
        // Shallower than its two flanges and 10 mm.
        Assert.Throws<CommandException>(() => Taper(f, m, null, 0.03));
        var tube = Member(f, "CHS 114.3×5", 0, 2, 3, 6, 2, 3);
        Assert.Throws<CommandException>(() => Taper(f, tube, 0.2, null));
        Taper(f, m, 0.5, null);
        Assert.NotNull(f.Model.Get(m)!.Attrs[Lapin.Structure.Taper.Key]);
        f.Run("steel.setTaper", new JsonObject { ["ids"] = new JsonArray(m) });
        Assert.Null(f.Model.Get(m)!.Attrs[Lapin.Structure.Taper.Key]);
        // The section's own depth at both ends is no taper.
        Taper(f, m, 0.4, 0.4);
        Assert.Null(f.Model.Get(m)!.Attrs[Lapin.Structure.Taper.Key]);
    }

    [Fact]
    public void A_tapered_member_cut_at_its_ends_keeps_a_closed_body_on_its_planes()
    {
        var f = F();
        var m = Member(f, "IPE 400", 0, 0, 3, 6, 0, 3);
        Taper(f, m, 0.7, 0.3);
        f.Run("steel.setEnds", new JsonObject { ["ids"] = new JsonArray(m), ["end"] = new JsonObject { ["cut"] = "plane", ["elevAngle"] = 20 }, ["start"] = new JsonObject { ["extension"] = 0.1 } });
        var body = Body(f, m);
        Assert.Null(f.Session.Geometry(m)!.Diagnostics);
        // Carried on past the start: 700 + 400 × 0.1 / 6 deep there.
        Assert.Equal(3.2 - (0.7 + 0.4 * 0.1 / 6), body.Vertices.Where(p => Math.Abs(p.X + 0.1) < 1e-6).Min(p => p.Z), 9);
        Assert.True(Measure.Volume(body) > 0);
    }

    [Fact]
    public void A_tapered_member_exports_as_a_tapered_extrusion_and_reads_back_the_same()
    {
        var f = F();
        var m = Member(f, "IPE 400", 0, 0, 3, 6, 0, 3);
        Taper(f, m, 0.6, 0.3);
        var path = Path.Combine(Path.GetTempPath(), $"taper-{Guid.NewGuid():N}.ifc");
        try
        {
            IfcExport.Write(f.Session, path);
            var step = StepFile.Read(path);
            var solid = Assert.Single(step.OfType("IFCEXTRUDEDAREASOLIDTAPERED"));
            Assert.Empty(step.OfType("IFCEXTRUDEDAREASOLID"));
            // Both ends an I of its own depth, the far one moved down by half the change, so the tops stay level.
            var depths = step.OfType("IFCISHAPEPROFILEDEF").Select(p => Convert.ToDouble(p[4])).Order().ToList();
            Assert.Equal([0.3, 0.6], depths);
            var end = step.Get(solid[4])!;
            Assert.NotNull(end[2]);
            // Taper kept as Lapin's intent, the body read back as Lapin built it.
            Assert.Contains("'taper'", File.ReadAllText(path));
            var model = new IfcModel(step);
            var product = model.Products.Single(p => p.Class.Equals("IfcMember", StringComparison.OrdinalIgnoreCase));
            var (body, _) = model.Shape(product.Id, f.Session.Catalog.Get<ISolidBooleans>()!);
            Assert.Equal(Measure.Volume(Body(f, m)), MeshVolume(body.Single().Mesh), 7);
            Assert.Equal(3.2, body.Single().Mesh.V.Max(p => p.Z), 6);
            Assert.Equal(2.6, body.Single().Mesh.V.Min(p => p.Z), 6);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void A_hall_tapers_its_columns_and_rafters_with_their_outer_and_top_flanges_straight()
    {
        var f = F();
        // IPE 400 columns 250 mm deep at their base, IPE 360 rafters 250 mm deep at the apex; with its connections.
        var hall = (string)f.Run("steel.addHall", new JsonObject
        {
            ["storeyId"] = f.Storey,
            ["attrs"] = new JsonObject { ["secondary"] = false, ["columnBaseDepth"] = 0.25, ["rafterApexDepth"] = 0.25 },
        })!["id"]!;
        var m = Halls.Members(f.Model, hall);
        var (colA, colB, raf) = (m["f1:col:a"], m["f1:col:b"], m["f1:raf:a"]);
        foreach (var e in new[] { colA, colB, raf }) Assert.Null(f.Session.Geometry(e.Id)!.Diagnostics);
        var s = HallSpec.Default;
        Vec3[] Pts(Entity e) => [.. f.Session.Geometry(e.Id)!.Parts.First(p => p.Key == "body").Solid.Vertices];
        // Column A: its outer face plumb at x = -0.2; its inner face 0.25 - 0.2 = 0.05 at the base of its axis, 0.2 at its top
        // (s.Top(0) up), so where its body stops over its base plate, as deep as the taper is there.
        var a = Pts(colA);
        Assert.Equal(-0.2, a.Min(p => p.X), 9);
        var a0 = a.Min(p => p.Z);
        Assert.Equal(-0.2 + 0.25 + 0.15 * a0 / s.Top(0), a.Where(p => Math.Abs(p.Z - a0) < 1e-9).Max(p => p.X), 9);
        // Column B mirrors it about the span.
        var b = Pts(colB);
        Assert.Equal(s.Span + 0.2, b.Max(p => p.X), 9);
        Assert.Equal(s.Span + 0.2 - (0.25 + 0.15 * a0 / s.Top(0)), b.Where(p => Math.Abs(p.Z - a0) < 1e-9).Min(p => p.X), 9);
        // The rafter: at the apex, 250 mm from its top down, square to it.
        var r = f.Model.Get(raf.Id)!;
        Assert.Equal(0.25, Lapin.Structure.Taper.Of(r)!.EndDepth);
        Assert.Equal("top", Lapin.Structure.Taper.Of(r)!.Align);

        // The analytical model takes each tapered bar at its depth halfway along, and says so.
        var am = AnalyticalModel.Build(f.Model, f.Session.Reader.Services, new AnalyticalOptions());
        var col = am.Frames.Single(x => x.Source.SourceId == colA.Id).Source;
        Assert.Equal(0.325, col.Depth, 9);
        Assert.Contains("tapered", col.Note);
        Assert.Equal((0.36 + 0.25) / 2, am.Frames.Single(x => x.Source.SourceId == raf.Id).Source.Depth, 9);

        // Built again without the taper: of their sections all along.
        f.Run("steel.updateHall", new JsonObject { ["id"] = hall, ["attrs"] = new JsonObject { ["columnBaseDepth"] = 0, ["rafterApexDepth"] = 0 } });
        Assert.Null(f.Model.Get(colA.Id)!.Attrs[Lapin.Structure.Taper.Key]);
        Assert.Null(f.Model.Get(raf.Id)!.Attrs[Lapin.Structure.Taper.Key]);
        Assert.Throws<CommandException>(() => f.Run("steel.updateHall", new JsonObject { ["id"] = hall, ["attrs"] = new JsonObject { ["columnBaseDepth"] = 0.02 } }));
    }
}
