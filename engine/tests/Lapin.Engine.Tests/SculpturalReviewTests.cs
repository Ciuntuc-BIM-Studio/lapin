using System.Buffers.Binary;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Booleans;
using Lapin.Drafting;
using Lapin.Geometry;
using Lapin.Mesh;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Studio;
using Xunit;

namespace Lapin.Engine.Tests;

/// <summary>
/// The sculptural parts and CNC output (docs/plan-parts-sculptural.md) as the review of PR 270 asked: crossing weave strands kept
/// apart, one origin for the check and the files, a manifold edge check, relief only into the material, a V-bit within its
/// diameter, unstretched flow copies that must fit, pins only where there is material, no silent sheet cap, bounded PNG
/// reading, and the Studio commands that make, address and refuse sculptural bodies and steps.
/// </summary>
public class SculpturalReviewTests
{
    static Solid Box(double w, double d, double h, double x0 = 0, double y0 = 0, double z0 = 0) =>
        Prism.Extrude([new(x0, y0, z0), new(x0 + w, y0, z0), new(x0 + w, y0 + d, z0), new(x0, y0 + d, z0)], [], new Vec3(0, 0, h), "box")!;

    // ------------------------------------------------------------ geometry

    [Fact]
    public void A_flat_braided_cord_stays_closed_when_it_goes_through_the_booleans_again()
    {
        // A capital's cord (Hagia Sophia, stage 5): a two-strand rope of a flat section along a helix on a bell, its strands
        // united. Arrayed round the capital, or merely united once more, it came back open: the boolean library left
        // triangles whose corner lay a few nanometres off their long edge, too far for a needle (1e-9) and too thin to have
        // a plane, so each became a face of its own and was dropped. A needle is now judged at the faces' plane tolerance.
        double d = 0.95, cord = Math.Max(0.012, d * 0.022), r0 = d / 2 + 0.02, hb = 1.08, big = 1.3 / 2 * Math.Sqrt(2) * 0.98, lim = 0.65 - cord;
        var path = new List<Vec3>();
        for (var i = 0; i < 41; i++)
        {
            var t = i / 40.0; var z = 0.1 + t * (hb - 0.16); var a = 80 * t * Math.PI / 180; var rr = r0 + (big - r0) * z / hb;
            var p = new Vec3(rr * Math.Cos(a), rr * Math.Sin(a), z);
            if (Math.Abs(p.X) <= lim && Math.Abs(p.Y) <= lim) path.Add(p); else if (path.Count >= 4) break;
        }
        var booleans = new ManifoldBooleans();
        var strands = Braids.Build(path, new BraidOptions(Pattern: "rope", Strands: 2, Pitch: d * 0.1, Amplitude: cord * 0.5, Profile: "rect", ProfileWidth: cord, ProfileHeight: cord * 0.6));
        var merged = booleans.Union(strands)!;
        Assert.True(Topology.IsManifold(merged));
        var again = booleans.Union([merged])!;
        Assert.True(Topology.IsManifold(again), string.Join("; ", Topology.Validate(again).Select(x => x.Message)));
        var copies = Enumerable.Range(0, 4).Select(k => SolidBuilder.Transform(merged, q => new Vec3(
            q.X * Math.Cos(k * Math.PI / 2) - q.Y * Math.Sin(k * Math.PI / 2), q.X * Math.Sin(k * Math.PI / 2) + q.Y * Math.Cos(k * Math.PI / 2), q.Z))).ToList();
        var four = booleans.Union(copies)!;
        Assert.True(Topology.IsManifold(four), string.Join("; ", Topology.Validate(four).Select(x => x.Message)));
    }

    [Fact]
    public void Weave_strands_of_opposite_hands_do_not_run_into_each_other()
    {
        var path = new List<Vec3> { Vec3.Zero, new(0, 0, 0.36) };
        var strands = Braids.Build(path, new BraidOptions(Pattern: "weave", Strands: 4, Pitch: 0.12, Amplitude: 0.02, ProfileWidth: 0.006, ProfileHeight: 0.006));
        Assert.Equal(4, strands.Count);
        var booleans = new ManifoldBooleans();
        // Strand 0 (one hand) against strands 1 and 3 (the other): they cross, one over the other, and never share material.
        foreach (var other in new[] { 1, 3 })
        {
            var common = booleans.Intersection(strands[0], strands[other]);
            Assert.True(common == null || Measure.Volume(common) < 1e-10, $"strand 0 and strand {other} overlap");
        }
        // An odd count is made even, so every crossing has an over and an under.
        Assert.Equal(6, Braids.Build(path, new BraidOptions(Pattern: "weave", Strands: 5)).Count);
    }

    [Fact]
    public void Braid_profile_follows_the_one_chord_rule()
    {
        Assert.Equal(Chords.Circle(0.006), Braids.ProfileRing(new BraidOptions(ProfileWidth: 0.012)).Count);
        Assert.Equal(Chords.Circle(0.2), Braids.ProfileRing(new BraidOptions(ProfileWidth: 0.4)).Count);
    }

    [Fact]
    public void Cnc_origin_is_the_one_the_files_put_at_zero_and_thin_walls_say_when_unchecked()
    {
        var box = Box(0.1, 0.05, 0.02, 0.3, 0.4, 0.1);
        var res = CncCheck.Analyze([box], new CncCheckOptions(StockMarginMm: 5));
        Assert.Equal(new Vec3(0.3, 0.4, 0.1), res.OriginPoint);
        Assert.Equal(new Vec3(-0.3, -0.4, -0.1), CncCheck.OriginShift([box], "corner"));
        Assert.True(res.ThinWallChecked);
        // The STL's lowest corner is the origin: (0, 0, 0) in millimetres.
        var stl = StlWriter.FromSolids([box]);
        var minX = double.MaxValue; var minY = double.MaxValue; var minZ = double.MaxValue;
        var n = BinaryPrimitives.ReadUInt32LittleEndian(stl.AsSpan(80, 4));
        for (var t = 0; t < n; t++)
            for (var v = 0; v < 3; v++)
            {
                var o = 84 + t * 50 + 12 + v * 12;
                minX = Math.Min(minX, BinaryPrimitives.ReadSingleLittleEndian(stl.AsSpan(o, 4)));
                minY = Math.Min(minY, BinaryPrimitives.ReadSingleLittleEndian(stl.AsSpan(o + 4, 4)));
                minZ = Math.Min(minZ, BinaryPrimitives.ReadSingleLittleEndian(stl.AsSpan(o + 8, 4)));
            }
        Assert.Equal(0, minX, 3); Assert.Equal(0, minY, 3); Assert.Equal(0, minZ, 3);
    }

    [Fact]
    public void Taper_scale_x_and_y_go_along_x_and_y()
    {
        var bar = Box(0.1, 0.1, 0.4, -0.05, -0.05, 0);
        var t = Deform.Taper(bar, Vec3.UnitZ, 0.5, 1.0);
        var top = t.Vertices.Where(p => p.Z > 0.399).ToList();
        Assert.Equal(0.05, top.Max(p => p.X) - top.Min(p => p.X), 4);
        Assert.Equal(0.1, top.Max(p => p.Y) - top.Min(p => p.Y), 4);
    }

    [Fact]
    public void Dogbones_take_material_from_an_outline_and_open_a_cutout_and_never_cross()
    {
        var l = new List<Vec2> { new(0, 0), new(0.1, 0), new(0.1, 0.05), new(0.05, 0.05), new(0.05, 0.1), new(0, 0.1) };
        var relieved = Carve.AddDogbones(l, 0.003);
        Assert.True(relieved.Count > l.Count);
        Assert.True(Polygon2.SignedArea(relieved) < Polygon2.SignedArea(l), "the relief is taken from the part");
        Assert.True(Carve.Simple(relieved));
        Assert.True(Polygon2.SignedArea(relieved) > 0, "the outline keeps its orientation");

        var tbone = Carve.AddDogbones(l, 0.003, "tbone");
        Assert.True(Carve.Simple(tbone));
        Assert.True(Polygon2.SignedArea(tbone) < Polygon2.SignedArea(l));

        // A square cutout (material outside it): all four corners relieved, the opening larger.
        var hole = new List<Vec2> { new(0.02, 0.02), new(0.04, 0.02), new(0.04, 0.04), new(0.02, 0.04) };
        var opened = Carve.AddDogbones(hole, 0.002, materialInside: false);
        Assert.True(Carve.Simple(opened));
        Assert.True(Math.Abs(Polygon2.SignedArea(opened)) > Math.Abs(Polygon2.SignedArea(hole)));
    }

    [Fact]
    public void V_bit_never_cuts_wider_than_its_diameter()
    {
        var o = new CarveOptions(Cutter: "vBit", ToolDiameter: 0.006, VAngleDeg: 90);
        foreach (var depth in new[] { 0.001, 0.002, 0.01 })
        {
            var p = Carve.CutterProfile(o, depth);
            Assert.Equal(5, p.Count);
            Assert.True(p.Max(q => Math.Abs(q.X)) <= 0.003 + 1e-12);
            Assert.Equal(-depth, p.Min(q => q.Y), 9);
        }
        // A path along the surface normal still has a section (the frame falls back).
        var cutter = Carve.BuildCutterSolid([Vec3.Zero, new Vec3(0, 0, 0.05)], o);
        Assert.True(CncCheck.Analyze([cutter]).Watertight);
    }

    [Fact]
    public void Flow_refuses_what_it_cannot_honour()
    {
        var tile = Box(0.02, 0.02, 0.1, -0.01, -0.01, 0);
        List<Vec3> guide = [Vec3.Zero, new(0.25, 0, 0)];
        Assert.Throws<InvalidOperationException>(() => GeometryFlow.AlongCurve(tile, Vec3.Zero, Vec3.Zero, guide));
        Assert.Throws<InvalidOperationException>(() => GeometryFlow.AlongCurve(tile, Vec3.Zero, new Vec3(0, 0, 0.1), [Vec3.Zero, Vec3.Zero]));
        // Three unstretched 0.1 m copies do not fit a 0.25 m guide; two do.
        Assert.Throws<InvalidOperationException>(() => GeometryFlow.AlongCurve(tile, Vec3.Zero, new Vec3(0, 0, 0.1), guide, stretch: false, repeat: 3));
        Assert.Equal(2, GeometryFlow.AlongCurve(tile, Vec3.Zero, new Vec3(0, 0, 0.1), guide, stretch: false, repeat: 2).Count);
        Assert.Throws<InvalidOperationException>(() => GeometryFlow.AlongSurface(tile, Vec3.Zero, new Vec3(0.1, 0, 0), new Vec3(0, 0.1, 0),
            (u, v) => (new Vec3(u, v, 0), Vec3.UnitZ), heightScale: 0));
    }

    [Fact]
    public void Tile_pins_only_where_both_sides_have_material()
    {
        var booleans = new ManifoldBooleans();
        // A 200 mm square frame round a 160 mm opening, split down the middle: the seam's pins would fall in the opening.
        var frame = booleans.Difference(Box(0.2, 0.2, 0.05), [Box(0.16, 0.16, 0.07, 0.02, 0.02, -0.01)])!;
        var tiles = CncSplit.Tile(frame, new CncTileOptions(BedX: 0.11, BedY: 0.6, BedZ: 0.15, PinDiameter: 0.008, PinDepth: 0.015, PinsPerSeam: 2),
            (a, b) => booleans.Intersection(a, b), (a, t) => booleans.Difference(a, t));
        Assert.Equal(2, tiles.Count);
        Assert.All(tiles, t => Assert.Empty(t.PinCentres));
        Assert.All(tiles, t => Assert.True(CncCheck.Analyze([t.Solid]).Watertight));
    }

    [Fact]
    public void Slicing_puts_pins_in_material_writes_r12_and_never_cuts_the_stack_short()
    {
        var booleans = new ManifoldBooleans();
        var frame = booleans.Difference(Box(0.2, 0.2, 0.036), [Box(0.16, 0.16, 0.06, 0.02, 0.02, -0.01)])!;
        var layers = CncSplit.SliceLayers(frame, 0.018, pinDiameter: 0.006);
        Assert.Equal(2, layers.Count);
        foreach (var layer in layers)
            foreach (var pin in layer.PinPoints)
                Assert.True(CncSplit.InMaterial(layer.Loops, pin, 0.003), $"pin {pin} is not in the sheet's material");
        var dxf = CncSplit.WriteLayersDxf(layers);
        Assert.DoesNotContain("LWPOLYLINE", dxf);
        Assert.Contains("POLYLINE", dxf);
        Assert.Contains("SEQEND", dxf);

        // 300 mm at 0.1 mm is 3000 sheets: refused, not cut to the first ones.
        var tall = Box(0.05, 0.05, 0.3);
        var ex = Assert.Throws<InvalidOperationException>(() => CncSplit.SliceLayers(tall, 0.0001 + 1e-6));
        Assert.Contains("sheets", ex.Message);
        Assert.Equal(300, CncSplit.SliceLayers(tall, 0.001).Count);
    }

    [Fact]
    public void Png_reading_refuses_interlaced_truncated_and_oversized_files()
    {
        var grid = new double[8, 8];
        for (var y = 0; y < 8; y++) for (var x = 0; x < 8; x++) grid[y, x] = (x + y) / 14.0;
        var png = Relief.WritePng16(grid);
        Assert.Equal(8, Relief.ReadPngHeightmap(png).Width);

        var interlaced = (byte[])png.Clone();
        interlaced[28] = 1;
        Assert.Contains("Interlaced", Assert.Throws<InvalidOperationException>(() => Relief.ReadPngHeightmap(interlaced)).Message);

        var truncated = (byte[])png.Clone();
        BinaryPrimitives.WriteInt32BigEndian(truncated.AsSpan(20, 4), 16);
        Assert.Contains("ends early", Assert.Throws<InvalidOperationException>(() => Relief.ReadPngHeightmap(truncated)).Message);

        var huge = (byte[])png.Clone();
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(16, 4), 100_000);
        BinaryPrimitives.WriteInt32BigEndian(huge.AsSpan(20, 4), 100_000);
        Assert.Contains("megapixels", Assert.Throws<InvalidOperationException>(() => Relief.ReadPngHeightmap(huge)).Message);

        Assert.Throws<InvalidOperationException>(() => Relief.FromHeightGrid(new double[4, 2], new ReliefOptions(Mode: "cylinder")));
    }

    [Fact]
    public void Tracing_thousands_of_islands_stays_fast()
    {
        const int n = 160;
        var img = new double[n, n];
        for (var y = 1; y < n; y += 2) for (var x = 1; x < n; x += 2) img[y, x] = 1;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var loops = ImageTrace.TraceContours(img, 0.16, 0.16, 0.5, 0);
        Assert.Equal((n / 2) * (n / 2), loops.Count);
        Assert.True(sw.Elapsed.TotalSeconds < 20, $"tracing took {sw.Elapsed.TotalSeconds:0.0} s");
    }

    // ------------------------------------------------------------ Studio

    static Fixture F() => new(new ArchitectureModule(), new DraftingModule(), new StudioModule());
    static JsonArray J(params JsonNode?[] v) => new(v);

    static string Plate(Fixture f) => (string)f.Run("studio.createPart", new JsonObject
    {
        ["name"] = "Plate",
        ["def"] = new JsonObject { ["params"] = new JsonArray(), ["bodies"] = J(new JsonObject { ["name"] = "Plate", ["plane"] = "xy", ["points"] = J(J(0, 0), J(0.3, 0), J(0.3, 0.3), J(0, 0.3)), ["depth"] = 0.04 }) },
    })!["id"]!;

    static JsonObject Def(Fixture f, string part) => f.Model.Get(part)!.Attrs["def"]!.AsObject();

    [Fact]
    public void Braid_carve_and_relief_commands_add_bodies_without_an_outline()
    {
        var f = F();
        var part = Plate(f);
        f.Run("studio.addPartBraid", new JsonObject { ["partId"] = part, ["name"] = "Rope", ["points3d"] = J(J(0, 0, 0.05), J(0.3, 0, 0.05)), ["mergeStrands"] = false });
        f.Run("studio.addPartCarve", new JsonObject { ["partId"] = part, ["of"] = "Plate", ["points3d"] = J(J(0.05, 0.15, 0.04), J(0.25, 0.15, 0.04)) });
        f.Run("studio.addPartRelief", new JsonObject { ["partId"] = part, ["name"] = "Rosette" });
        var bodies = Def(f, part)["bodies"]!.AsArray();
        Assert.Contains(bodies, b => (string?)b!["op"] == "braid");
        Assert.Contains(bodies, b => (string?)b!["op"] == "carve");
        Assert.Contains(bodies, b => (string?)b!["op"] == "relief");
        Assert.Throws<CommandException>(() => f.Run("studio.addPartBraid", new JsonObject { ["partId"] = part, ["pattern"] = "knot" }));
    }

    [Fact]
    public void A_step_on_a_braid_reaches_every_unmerged_strand_and_deform_reads_its_body()
    {
        var f = F();
        var part = Plate(f);
        f.Run("studio.addPartBraid", new JsonObject { ["partId"] = part, ["name"] = "Rope", ["strands"] = 3, ["points3d"] = J(J(0, 0, 0.1), J(0, 0, 0.4)), ["mergeStrands"] = false });
        f.Run("studio.addPartDeform", new JsonObject { ["partId"] = part, ["body"] = "Rope", ["kind"] = "twist", ["angle"] = 90 });
        var step = Def(f, part)["features"]!.AsArray().Last()!.AsObject();
        Assert.Equal("Rope", (string?)step["on"]);
        Assert.Null(step["body"]);
        Assert.Equal("Twist 90°", Features.Label(step));
        Assert.Equal("Bend 45°", Features.Label(new JsonObject { ["op"] = "deform", ["kind"] = "BEND" }));
        // A body the part does not have is refused.
        Assert.Throws<CommandException>(() => f.Run("studio.addPartDeform", new JsonObject { ["partId"] = part, ["body"] = "Nothing", ["kind"] = "bend" }));
    }

    [Fact]
    public void A_flow_step_that_would_do_nothing_is_refused()
    {
        var f = F();
        var part = Plate(f);
        Assert.Throws<CommandException>(() => f.Run("studio.addPartFlow", new JsonObject
        {
            ["partId"] = part, ["baseStart"] = J(0, 0, 0), ["baseEnd"] = J(0, 0, 0), ["targetPoints"] = J(J(0, 0, 0), J(1, 0, 0)),
        }));
        Assert.Throws<CommandException>(() => f.Run("studio.addPartFlow", new JsonObject
        {
            ["partId"] = part, ["baseStart"] = J(0, 0, 0), ["baseEnd"] = J(0.3, 0, 0), ["targetPoints"] = J(J(0, 0, 0), J(0, 0, 0)),
        }));
        Assert.Null(Def(f, part)["features"]);
    }

    [Fact]
    public void Traced_contours_are_sketch_polylines()
    {
        var f = F();
        var part = Plate(f);
        var img = new double[32, 32];
        for (var y = 0; y < 32; y++) for (var x = 0; x < 32; x++) img[y, x] = (x - 15.5) * (x - 15.5) + (y - 15.5) * (y - 15.5) <= 81 ? 1 : 0;
        var b64 = Convert.ToBase64String(Relief.WritePng16(img));
        var r = f.Run("studio.traceImageToSketch", new JsonObject { ["partId"] = part, ["imageBase64"] = b64, ["width"] = 0.2, ["height"] = 0.2 })!;
        Assert.Equal(1, (int)r["contourCount"]!);
        var sketch = Def(f, part)["sketches"]!.AsArray().Single(s => (string?)s!["id"] == (string?)r["sketchId"])!;
        var shape = sketch["shapes"]!.AsArray().Single()!;
        Assert.Equal("polyline", (string?)shape["type"]);
        Assert.True(shape["pts"]!.AsArray().Count >= 8);
        Assert.True((bool)shape["closed"]!);
    }
}
