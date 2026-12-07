using System.Text;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;
using Lapin.Rebar;
using Lapin.Structure;

namespace Lapin.Engine.Tests;

/// <summary>
/// Free-form bars in the model (decision 928, GitHub #169, docs/plan-rebar-free.md): an IfcReinforcingBar of the open rebar module
/// with an editable 3D centreline. The issue's example is the golden test: four Ø16 bars 120 mm apart on a shallow arch (a 4.50 m
/// chord, a 0.50 m rise, nine control points), then one point moved 0.15 m out of the arch's plane.
/// </summary>
public class FreeBarTests
{
    static Fixture F() => new(new ArchitectureModule(), new StructureModule(), new DraftingModule(), new RebarModule());

    sealed class Q(Fixture f) : IQueryContext
    {
        public IModelView Model => f.Model;
        public IServices Services => f.Session.Catalog;
        public ElementGeometry? Geometry(string entityId) => f.Session.Geometry(entityId);
    }

    const double Chord = 4.5, Rise = 0.5;
    static readonly double ArcRadius = (Chord * Chord / 4 + Rise * Rise) / (2 * Rise);
    static readonly double HalfAngle = Math.Asin(Chord / 2 / ArcRadius);
    const int Pieces = 8;
    static readonly double Step = 2 * HalfAngle / Pieces;

    /// <summary>The arch's nine points in the x–z plane at y = 0, its springings at z = 1 (above the storey's level).</summary>
    static List<Vec3> Arch()
    {
        var centreZ = 1 + Rise - ArcRadius;
        return [.. Enumerable.Range(0, Pieces + 1).Select(i => { var a = -HalfAngle + i * Step; return new Vec3(Chord / 2 + ArcRadius * Math.Sin(a), 0, centreZ + ArcRadius * Math.Cos(a)); })];
    }

    static JsonArray Js(IEnumerable<Vec3> pts) => new([.. pts.Select(p => (JsonNode)new JsonArray(p.X, p.Y, p.Z))]);

    static string AddArch(Fixture f) => (string)f.Run("rebar.addBar", new JsonObject
    {
        ["points"] = Js(Arch()), ["diameter"] = 0.016, ["count"] = 4, ["spacing"] = 0.12,
    })!["id"]!;

    static JsonObject Describe(Fixture f, string id) => (JsonObject)f.Session.Query("rebar.describeBar", new JsonObject { ["id"] = id })!;

    [Fact]
    public void The_issue_s_arch_four_bars_at_120_have_their_nominal_and_developed_lengths_by_hand()
    {
        var f = F();
        var id = AddArch(f);
        var e = f.Model.Get(id)!;
        Assert.Equal("IfcReinforcingBar", e.Class);
        Assert.True(FreeBars.Is(e));
        Assert.Equal(f.Storey, Spatial.StoreyOf(f.Model, id)!.Id);
        // By hand: eight chords 2R·sin(Δ/2); each of the seven bends at r = (4Ø + Ø)/2 = 40 mm takes 2r·tan(Δ/2) of straight and gives back r·Δ of arc.
        var r = 0.040;
        var nominal = Pieces * 2 * ArcRadius * Math.Sin(Step / 2);
        var developed = nominal - (Pieces - 1) * (2 * r * Math.Tan(Step / 2) - r * Step);
        var d = Describe(f, id);
        Assert.Equal(nominal, (double)d["nominalLength"]!, 4);
        Assert.Equal(developed, (double)d["developedLength"]!, 4);
        Assert.Equal(4, (int)d["count"]!);
        Assert.Equal("polyline", (string)d["shape"]!);
        Assert.True((bool)d["planar"]!);
        Assert.Equal(0.040, (double)d["bendRadius"]!, 9);
        Assert.Empty(d["issues"]!.AsArray());
        // The mass: four bars of the nominal length, Ø16 at 1.578 kg/m.
        Assert.Equal(4 * nominal * RebarShapes.MassPerMetre(0.016), (double)d["mass"]!, 2);
        // Four bodies, each a disk swept along the arch, 120 mm apart across its plane.
        var g = f.Session.Geometry(id)!;
        Assert.Equal(4, g.Parts.Count);
        var ys = g.Parts.Select(p => Measure.Bounds(p.Solid)!.Value).Select(b => (b.Min.Y + b.Max.Y) / 2).Order().ToList();
        Assert.Equal([0, 0.12, 0.24, 0.36], ys.Select(y => Math.Round(y, 6)));
        // Each body's volume is the disk's area along the developed length (within its chords).
        var volume = Measure.Volume(g.Parts[0].Solid);
        Assert.InRange(volume, 0.98 * Math.PI * 0.008 * 0.008 * developed, 1.001 * Math.PI * 0.008 * 0.008 * developed);
        // Its quantities: four bars, their length and weight.
        var q = f.Session.Quantities(id).Single(s => s.Name == "Qto_ReinforcingElementBaseQuantities");
        Assert.Equal(4, q.Quantities.Single(x => x.Name == "Count").Value);
        Assert.Equal(4 * nominal, q.Quantities.Single(x => x.Name == "Length").Value, 4);
    }

    [Fact]
    public void A_point_moved_out_of_the_plane_makes_a_free_bar_whose_bends_keep_the_mandrel()
    {
        var f = F();
        var id = AddArch(f);
        var pts = Arch();
        pts[4] += new Vec3(0, 0.15, 0);
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, ["points"] = Js(pts) });
        var d = Describe(f, id);
        Assert.Equal("free", (string)d["shape"]!);
        Assert.False((bool)d["planar"]!);
        Assert.Equal("BF3D only", (string)d["bvbs"]!);
        // No bend under the mandrel's 40 mm: the radius stands where it was asked.
        Assert.Empty(d["issues"]!.AsArray());
        var shape = FreeBars.ShapeOf(f.Model, f.Model.Get(id)!);
        Assert.All(shape.Centreline.OfType<Arc3>(), a => Assert.True(a.R >= 0.040 - 1e-9));
        // The arcs are tangent to the straights on both sides.
        for (var i = 0; i + 1 < shape.Centreline.Count; i++)
            Assert.True((shape.Centreline[i].End - shape.Centreline[i + 1].Start).Length < 1e-9);
        // The set keeps the direction it was laid along: the copies still 120 mm apart in y.
        var g = f.Session.Geometry(id)!;
        var firstPoint = (FreeBars.V(f.Model.Get(id)!.Attrs["direction"]))!.Value;
        Assert.Equal(1, firstPoint.Y, 9);
        Assert.Equal(4, g.Parts.Count);
        // Its id stays (a GlobalId kept through the edit); one undo step puts the point back.
        f.Session.Undo();
        Assert.Equal("polyline", (string)Describe(f, id)["shape"]!);
    }

    [Fact]
    public void A_straight_too_short_for_its_two_bends_is_listed_and_the_bar_still_made()
    {
        var f = F();
        // Two square bends of a Ø16 need 40 mm of straight each; 30 mm between them gives each 15 mm, a radius of 15 mm.
        var id = (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(1, 0, 1), new JsonArray(1, 0.03, 1), new JsonArray(2, 0.03, 1)), ["diameter"] = 0.016,
        })!["id"]!;
        var issues = Describe(f, id)["issues"]!.AsArray();
        Assert.Equal([1, 2], issues.Select(x => (int)x!["point"]!));
        Assert.All(issues, x => Assert.Equal("tight", (string)x!["code"]!));
        Assert.Contains("room for a radius of 15 mm", (string)issues[0]!["message"]!);
        // A radius of its own under the mandrel's: listed too.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, ["bendRadius"] = 0.01 });
        Assert.Contains(Describe(f, id)["issues"]!.AsArray(), x => (string)x!["code"]! == "mandrel");
    }

    [Fact]
    public void Coincident_points_are_refused_and_a_bar_is_one_undo_step()
    {
        var f = F();
        Assert.ThrowsAny<Exception>(() => f.Run("rebar.addBar", new JsonObject { ["points"] = new JsonArray(new JsonArray(0, 0, 0), new JsonArray(0, 0, 0)) }));
        Assert.ThrowsAny<Exception>(() => f.Run("rebar.addBar", new JsonObject { ["points"] = new JsonArray(new JsonArray(0, 0, 0)) }));
        Assert.Empty(FreeBars.Of(f.Model));
        var id = AddArch(f);
        Assert.Single(FreeBars.Of(f.Model));
        f.Session.Undo();
        Assert.Null(f.Model.Get(id));
    }

    [Fact]
    public void Hooks_bend_into_the_bar_and_count_as_the_2D_bars_count_them()
    {
        var f = F();
        // An L of 1 m and 0.5 m with a 90° hook of 0.2 m at its end: the hook turns back towards the first leg.
        var id = (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(1, 0, 1), new JsonArray(1, 0, 1.5)), ["diameter"] = 0.012,
            ["hooks"] = new JsonObject { ["end"] = new JsonObject { ["angle"] = 90, ["length"] = 0.2 } },
        })!["id"]!;
        var shape = FreeBars.ShapeOf(f.Model, f.Model.Get(id)!);
        Assert.Equal(new Vec3(0.8, 0, 1.5), shape.Nominal[^1]);
        Assert.Equal(1.7, shape.NominalLength, 9);
        Assert.Equal("polyline", shape.Code);
        // A 180° hook on a straight bar: π·r and its tail on the nominal length, as RebarShapes.Length counts it; its tail turned down.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, ["points"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(2, 0, 1)), ["hooks"] = new JsonObject { ["end"] = new JsonObject { ["angle"] = 180, ["length"] = 0.1 } } });
        shape = FreeBars.ShapeOf(f.Model, f.Model.Get(id)!);
        var r = RebarShapes.BendRadius(0.012);
        Assert.Equal(2 + Math.PI * r + 0.1, shape.NominalLength, 9);
        Assert.Equal(2 + Math.PI * r + 0.1, shape.DevelopedLength, 9);
        Assert.Equal(new Vec3(1.9, 0, 1 - 2 * r), shape.Centreline[^1].End);
        // The same as a 2D bar for BVBS: a straight bar with its half-turn hook, the same length.
        var flat = FreeBars.Flat(f.Model.Get(id)!, shape)!;
        Assert.Equal(RebarShapes.Length(flat), shape.NominalLength, 9);
        Assert.Equal(RebarShapes.TrueLength(flat), shape.DevelopedLength, 9);
    }

    [Fact]
    public void A_bar_is_scheduled_by_its_mark_with_its_developed_length_noted_and_BVBS_writes_the_planar_ones()
    {
        var f = F();
        var arch = AddArch(f);
        var entries = RebarSchedule.Entries(f.Model);
        var entry = Assert.Single(entries);
        Assert.Equal(4, entry.Count);
        Assert.Equal(Rebars.Mark(f.Model.Get(arch)!), entry.Mark);
        Assert.StartsWith("developed ", entry.Note);
        var rows = RebarSchedule.Rows(entries, out var mass);
        Assert.Contains("developed", rows[0][7]);
        Assert.Equal((double)Describe(f, arch)["mass"]!, mass, 2);
        // Planar: one BF2D record of four bars.
        var bvbs = (JsonObject)f.Session.Query("rebar.exportBvbs", new JsonObject())!;
        Assert.Equal(1, (int)bvbs["records"]!);
        Assert.Contains("@n4@", (string)bvbs["text"]!);
        Assert.Null(bvbs["leftOut3d"]);
        // Bent out of its plane: left out of the file and said so, still in the bending schedule as free.
        var pts = Arch();
        pts[4] += new Vec3(0, 0.15, 0);
        f.Run("rebar.updateBar", new JsonObject { ["id"] = arch, ["points"] = Js(pts) });
        Assert.ThrowsAny<Exception>(() => f.Session.Query("rebar.exportBvbs", new JsonObject()));
        var bending = (JsonObject)f.Session.Query("rebar.bendingSchedule", new JsonObject())!;
        Assert.Contains(bending["rows"]!.AsArray(), row => (string)row![2]! == "free" && (int)row[row.AsArray().Count - 4]! == 4);
        Assert.Contains("3D, not in BF2D", RebarSchedule.Entries(f.Model).Single().Note);
    }

    [Fact]
    public void A_bar_saved_and_reopened_is_the_same_bar()
    {
        var f = F();
        var id = AddArch(f);
        var before = Describe(f, id).ToJsonString();
        using var ms = new MemoryStream();
        ProjectPackage.Write(f.Session, ms);
        ms.Position = 0;
        var content = Lapin.Package.LapinPackage.Read(ms);
        var g = F();
        g.Session.Load(content.Entities, content.Relations, null, content.Classes);
        Assert.True(JsonNode.DeepEquals(f.Model.Get(id)!.Attrs, g.Model.Get(id)!.Attrs));
        Assert.Equal(before, Describe(g, id).ToJsonString());
        Assert.Equal(4, g.Session.Geometry(id)!.Parts.Count);
    }

    [Fact]
    public void IFC_writes_a_swept_disk_per_bar_on_an_indexed_polycurve_and_reads_the_bar_back()
    {
        var f = F();
        var id = AddArch(f);
        var pts = Arch();
        pts[4] += new Vec3(0, 0.15, 0);
        f.Run("rebar.updateBar", new JsonObject { ["id"] = id, ["points"] = Js(pts) });
        using var ms = new MemoryStream();
        IfcExport.Write(f.Session, ms, "bars.ifc");
        var text = Encoding.UTF8.GetString(ms.ToArray());
        Assert.Contains("IFCREINFORCINGBAR('" + id + "'", text);
        Assert.Equal(4, CountOf(text, "IFCSWEPTDISKSOLID("));
        Assert.Equal(4, CountOf(text, "IFCINDEXEDPOLYCURVE("));
        Assert.Contains("IFCARCINDEX((", text);
        Assert.Contains("IFCLINEINDEX((", text);
        Assert.Contains("'AdvancedSweptSolid'", text);
        Assert.Contains("'Curve3D'", text);
        Assert.Equal(1, CountOf(text, "IFCREINFORCINGBARTYPE("));
        Assert.Contains(".MAIN.", text);
        Assert.Contains("IFCMATERIAL('B500C'", text);
        Assert.Contains("'Lapin_Rebar'", text);
        Assert.Contains("'Qto_ReinforcingElementBaseQuantities'", text);
        // Each swept disk of the bar's radius (8 mm).
        Assert.Contains("IFCSWEPTDISKSOLID(#", text);
        Assert.Matches(@"IFCSWEPTDISKSOLID\(#\d+,0\.008,\$,\$,\$\)", text);
        // Read back: the same bar, under its GlobalId, with its points, Ø, count and lengths.
        var g = F();
        IfcImport.Run(g.Session, ms.ToArray(), "bars.ifc", new IfcImportOptions(), out _);
        var back = g.Model.Get(id);
        Assert.NotNull(back);
        Assert.True(FreeBars.Is(back!));
        Assert.True(JsonNode.DeepEquals(f.Model.Get(id)!.Attrs["points"], back!.Attrs["points"]));
        Assert.Equal(0.016, back.Num("diameter"), 9);
        Assert.Equal(Describe(f, id).ToJsonString(), Describe(g, id).ToJsonString());
    }

    [Fact]
    public void A_section_across_the_arch_cuts_its_four_bars_from_LOD_300()
    {
        var f = F();
        var id = AddArch(f);
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(2.25, -1), ["end"] = new JsonArray(2.25, 1), ["depth"] = 0.5, ["scale"] = 20 })!["id"]!;
        int Cuts()
        {
            var (d, _, problem) = Views.Generate(new Q(f), Views.Find(f.Model, view)!);
            Assert.True(d != null, problem);
            return d!.Cuts.Count(c => c.Element == id);
        }
        f.Run("view.setStyle", new JsonObject { ["id"] = view, ["detail"] = 200 });
        Assert.Equal(0, Cuts());
        f.Run("view.setStyle", new JsonObject { ["id"] = view, ["detail"] = 300 });
        Assert.Equal(4, Cuts());
    }

    [Fact]
    public void A_set_along_a_path_stands_at_its_spacing_along_it_and_a_move_carries_it()
    {
        var f = F();
        var id = (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(0, 0, 2)), ["diameter"] = 0.012, ["count"] = 3, ["spacing"] = 0.5,
            ["path"] = new JsonArray(new JsonArray(0, 0, 1), new JsonArray(0.6, 0, 1), new JsonArray(0.6, 0.6, 1)),
        })!["id"]!;
        var offsets = FreeBars.Offsets(f.Model.Get(id)!, FreeBars.ShapeOf(f.Model, f.Model.Get(id)!));
        Assert.Equal([new Vec3(0, 0, 0), new Vec3(0.5, 0, 0), new Vec3(0.6, 0.4, 0)], offsets.Select(o => new Vec3(Math.Round(o.X, 9), Math.Round(o.Y, 9), Math.Round(o.Z, 9))));
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(id), ["op"] = "move", ["by"] = new JsonArray(1, 2) });
        Assert.Equal(new Vec3(1, 2, 1), FreeBars.SpecOf(f.Model.Get(id)!).Points[0]);
        Assert.Equal(new Vec3(1, 2, 1), FreeBars.V(f.Model.Get(id)!.Attrs["path"]![0]));
    }

    [Fact]
    public void A_bar_follows_a_polyline_drafted_in_a_section_its_points_put_in_the_section_s_plane()
    {
        var f = F();
        // A section along x at y = 0, looking north: its drawing's x runs along the model's x, its y is height.
        var view = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(8, 0) })!["id"]!;
        var line = (string)f.Run("drafting.draw", new JsonObject { ["viewId"] = view, ["shapes"] = new JsonArray(new JsonObject
        {
            ["type"] = "polyline", ["pts"] = new JsonArray(new JsonArray(1, 1), new JsonArray(3, 1), new JsonArray(3, 2)), ["closed"] = false,
        }) })!["ids"]![0]!;
        var id = (string)f.Run("rebar.addBar", new JsonObject { ["fromCurve"] = line, ["diameter"] = 0.012 })!["id"]!;
        var pts = FreeBars.SpecOf(f.Model.Get(id)!).Points;
        Assert.Equal(3, pts.Count);
        Assert.All(pts, p => Assert.Equal(0, p.Y, 6));
        Assert.Equal(2, (pts[1] - pts[0]).Length, 6);
        Assert.Equal(1, (pts[2] - pts[1]).Length, 6);
        Assert.Equal(1, pts[2].Z - pts[1].Z, 6);
        Assert.Equal("L", (string)Describe(f, id)["shape"]!);
        // No link kept: the line deleted, the bar stays.
        f.Run("element.delete", new JsonObject { ["ids"] = new JsonArray(line) });
        Assert.NotNull(f.Model.Get(id));
    }

    /// <summary>A beam along x from 0 to 6 and a bottom bar laid in it at 40 mm from its bottom and 35 mm in from its ends (decision 1424).</summary>
    static (Fixture F, string Beam, string Bar, HostBox Box) Hosted()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var box = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(beam)!)!;
        var y = (box.Min.Y + box.Max.Y) / 2;
        var bar = (string)f.Run("rebar.addBar", new JsonObject
        {
            ["points"] = new JsonArray(new JsonArray(box.Min.X + 0.035, y, box.Min.Z + 0.04), new JsonArray(box.Max.X - 0.035, y, box.Min.Z + 0.04)), ["diameter"] = 0.016, ["host"] = beam,
        })!["id"]!;
        return (f, beam, bar, box);
    }

    [Fact]
    public void A_bar_follows_its_host_when_it_moves_grows_and_deepens_keeping_its_cover()
    {
        var (f, beam, bar, box) = Hosted();
        Vec3 P(int i) => FreeBars.SpecOf(f.Model.Get(bar)!).Points[i];
        Assert.NotNull(f.Model.Get(bar)!.Attrs[FreeBarHosts.FrameKey]);
        // Moved 1 m along x and 2 m along y: the bar with it, one undo step.
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam), ["op"] = "move", ["by"] = new JsonArray(1, 2) });
        Assert.Equal(box.Min.X + 1.035, P(0).X, 6);
        Assert.Equal((box.Min.Y + box.Max.Y) / 2 + 2, P(0).Y, 6);
        f.Session.Undo();
        Assert.Equal(box.Min.X + 0.035, P(0).X, 6);
        // Longer by 2 m at its end: the far end follows, the near end stays.
        f.Run("structure.updatePath", new JsonObject { ["id"] = beam, ["x2"] = 8, ["y2"] = 0 });
        var grown = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(beam)!)!;
        Assert.Equal(grown.Max.X - 0.035, P(1).X, 6);
        Assert.Equal(box.Min.X + 0.035, P(0).X, 6);
        // Deeper by its type: a bottom bar keeps its 40 mm from the bottom.
        var type = f.Model.RelatingOf(beam, IfcClass.RelDefinesByType)!;
        f.Run("structure.updateType", new JsonObject { ["id"] = type.Id, ["section"] = new JsonObject { ["kind"] = "rectangle", ["width"] = 0.3, ["depth"] = 0.8 } });
        var deep = HostBox.Of(f.Model, f.Session.Catalog, f.Model.Get(beam)!)!;
        Assert.Equal(deep.Min.Z + 0.04, P(0).Z, 6);
        Assert.Empty(Describe(f, bar)["issues"]!.AsArray());
    }

    [Fact]
    public void A_bar_moved_with_its_host_moves_once_and_one_too_near_a_face_is_listed()
    {
        var (f, beam, bar, box) = Hosted();
        f.Run("element.transform", new JsonObject { ["ids"] = new JsonArray(beam, bar), ["op"] = "move", ["by"] = new JsonArray(1, 0) });
        Assert.Equal(box.Min.X + 1.035, FreeBars.SpecOf(f.Model.Get(bar)!).Points[0].X, 6);
        // 35 mm from each end to its axis, Ø16: 27 mm of cover there; asking 35 lists both points.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["cover"] = 0.035 });
        var issues = Describe(f, bar)["issues"]!.AsArray();
        Assert.Equal(["cover", "cover"], issues.Select(x => (string)x!["code"]!));
        Assert.Contains("27 mm of cover", (string)issues[0]!["message"]!);
        // Hosted by itself: the beam its first point lies in; out of every element, none.
        var b = FreeBars.SpecOf(f.Model.Get(bar)!).Points;
        var auto = (string)f.Run("rebar.addBar", new JsonObject { ["points"] = new JsonArray(FreeBars.J(b[0]), FreeBars.J(b[1])), ["host"] = "auto" })!["id"]!;
        Assert.Equal(beam, f.Model.Get(auto)!.Str("host"));
        var loose = (string)f.Run("rebar.addBar", new JsonObject { ["points"] = new JsonArray(new JsonArray(0, 5, 5), new JsonArray(1, 5, 5)), ["host"] = "auto" })!["id"]!;
        Assert.Null(f.Model.Get(loose)!.Str("host"));
        // Told not to follow: no box kept, no check.
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["followHost"] = false });
        Assert.Null(f.Model.Get(bar)!.Attrs[FreeBarHosts.FrameKey]);
        Assert.Empty(Describe(f, bar)["issues"]!.AsArray());
    }

    [Fact]
    public void A_drawn_bar_made_a_model_bar_replaces_it_with_the_same_schedule_and_one_undo_step()
    {
        var f = F();
        var beam = (string)f.Run("structure.addBeam", new JsonObject { ["storeyId"] = f.Storey, ["x1"] = 0, ["y1"] = 0, ["x2"] = 6, ["y2"] = 0 })!["id"]!;
        var top = Beams.Top(f.Model, f.Model.Get(beam)!);
        var along = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["start"] = new JsonArray(0, 0), ["end"] = new JsonArray(6, 0), ["scale"] = 50 })!["id"]!;
        // As Rebar3DTests draws it: 5 m with 90° hooks, three across the beam by the cover; the end hook a half turn here.
        var drawn = (string)f.Run("rebar.add", new JsonObject { ["viewId"] = along, ["shape"] = "straight", ["at"] = new JsonArray(0.5, top - 0.36), ["params"] = new JsonObject { ["length"] = 5 }, ["diameter"] = 0.016,
            ["hooks"] = new JsonObject { ["start"] = new JsonObject { ["angle"] = 90, ["length"] = 0.2 }, ["end"] = new JsonObject { ["angle"] = 180, ["length"] = 0.1 } }, ["across"] = new JsonObject { ["count"] = 3, ["mode"] = "cover" } })!["id"]!;
        var copy = (string)f.Run("rebar.duplicateAs", new JsonObject { ["id"] = drawn, ["view"] = "section", ["at"] = new JsonArray(7, 1) })!["id"]!;
        var before = RebarSchedule.Entries(f.Model).Single();
        var ids = f.Run("rebar.toModel", new JsonObject { ["id"] = drawn })!["ids"]!.AsArray().Select(x => (string)x!).ToList();
        Assert.Null(f.Model.Get(drawn));
        Assert.Null(f.Model.Get(copy));
        var bar = f.Model.Get(Assert.Single(ids))!;
        Assert.Equal(beam, bar.Str("host"));
        var after = RebarSchedule.Entries(f.Model).Single();
        Assert.Equal((before.Written, before.Count, before.Diameter), (after.Written, after.Count, after.Diameter));
        Assert.Equal(before.Length, after.Length, 6);
        // Laid where Rebar 3D laid it: its three copies are the drawn bar's, as the bodies drew them.
        var spec = FreeBars.SpecOf(bar);
        Assert.Equal(top - 0.36, spec.Points[1].Z, 6);
        Assert.Equal(0.5, spec.Points[1].X, 6);
        Assert.Equal(180, spec.End!.Angle);
        // One undo step: the drawn bar and its copy back, the model bar gone.
        f.Session.Undo();
        Assert.NotNull(f.Model.Get(drawn));
        Assert.NotNull(f.Model.Get(copy));
        Assert.Empty(FreeBars.Of(f.Model));
        // A stirrup stays drawn.
        var stirrup = (string)f.Run("rebar.add", new JsonObject { ["viewId"] = along, ["shape"] = "stirrup", ["at"] = new JsonArray(1, 1) })!["id"]!;
        Assert.ThrowsAny<Exception>(() => f.Run("rebar.toModel", new JsonObject { ["id"] = stirrup }));
    }

    [Fact]
    public void A_cross_section_labels_the_model_bars_it_cuts_from_LOD_300()
    {
        var (f, beam, bar, box) = Hosted();
        f.Run("rebar.updateBar", new JsonObject { ["id"] = bar, ["count"] = 3, ["spacing"] = 0.08, ["direction"] = new JsonArray(0, 1, 0) });
        var across = (string)f.Run("view.create", new JsonObject { ["kind"] = "section", ["across"] = beam, ["station"] = 3 })!["id"]!;
        List<string?> Texts()
        {
            var d = (JsonObject)f.Session.Query("view.drawing", new JsonObject { ["id"] = across })!;
            return [.. ((JsonArray)d["pens"]!).SelectMany(p => (p!["texts"] as JsonArray)?.Select(t => (string?)t!["text"]) ?? [])];
        }
        f.Run("view.setStyle", new JsonObject { ["id"] = across, ["detail"] = 300 });
        var length = Math.Round((box.Max.X - box.Min.X - 0.07) * 1000);
        Assert.Contains(FormattableString.Invariant($"3Ø16 L={length}"), Texts());
        f.Run("view.setStyle", new JsonObject { ["id"] = across, ["detail"] = 200 });
        Assert.DoesNotContain(FormattableString.Invariant($"3Ø16 L={length}"), Texts());
    }

    static int CountOf(string text, string what)
    {
        var n = 0;
        for (var i = text.IndexOf(what, StringComparison.Ordinal); i >= 0; i = text.IndexOf(what, i + 1, StringComparison.Ordinal)) n++;
        return n;
    }
}
