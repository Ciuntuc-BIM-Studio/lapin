using Lapin.Booleans;
using Lapin.Geometry;
using Xunit;

namespace Lapin.Engine.Tests;

public class SculpturalGeometryTests
{
    static Solid Box(double w, double d, double h, double x0 = 0, double y0 = 0, double z0 = 0)
    {
        var ring = new[]
        {
            new Vec3(x0, y0, z0),
            new Vec3(x0 + w, y0, z0),
            new Vec3(x0 + w, y0 + d, z0),
            new Vec3(x0, y0 + d, z0),
        };
        return Prism.Extrude(ring, [], new Vec3(0, 0, h), "box")!;
    }

    // --- S2: Deform ---

    [Fact]
    public void Deform_bend_twist_taper_keep_solids_watertight_and_change_shape()
    {
        var bar = Box(0.04, 0.04, 0.4, -0.02, -0.02, 0);
        var origVol = Measure.Volume(bar);

        var bent = Deform.Bend(bar, Vec3.UnitZ, new Vec3(1, 0, 0), 90);
        var bentCheck = CncCheck.Analyze([bent]);
        Assert.True(bentCheck.Watertight);
        var bBounds = Measure.Bounds(bent)!.Value;
        Assert.True(bBounds.Max.X > 0.15, "90-degree bend should curve bar significantly along +X");

        var twisted = Deform.Twist(bar, Vec3.UnitZ, 180);
        Assert.True(CncCheck.Analyze([twisted]).Watertight);
        Assert.InRange(Measure.Volume(twisted), origVol * 0.92, origVol * 1.08);

        var tapered = Deform.Taper(bar, Vec3.UnitZ, 0.5, 0.5);
        Assert.True(CncCheck.Analyze([tapered]).Watertight);
        // Frustum volume of 1 -> 0.5 taper is (1 + 0.5 + 0.25)/3 = 7/12 ≈ 0.5833 of original
        Assert.InRange(Measure.Volume(tapered), origVol * 0.54, origVol * 0.63);
    }

    // --- S3: Braids ---

    [Theory]
    [InlineData("rope", 3)]
    [InlineData("flatBraid", 3)]
    [InlineData("weave", 4)]
    public void Braids_generate_watertight_strands_along_3d_curve(string pattern, int strands)
    {
        var path = new List<Vec3>
        {
            new(0, 0, 0),
            new(0.15, 0.04, 0.05),
            new(0.30, 0.0, 0.10),
        };
        var solids = Braids.Build(path, new BraidOptions(
            Pattern: pattern, Strands: strands, Pitch: 0.10, Amplitude: 0.012,
            Profile: "circle", ProfileWidth: 0.008, ProfileHeight: 0.008));

        Assert.Equal(strands, solids.Count);
        foreach (var s in solids)
        {
            Assert.True(Measure.Volume(s) > 1e-7);
            var check = CncCheck.Analyze([s]);
            Assert.True(check.Watertight, $"Strand of {pattern} should be watertight (open edges: {check.OpenEdgeCount})");
        }
    }

    // --- S4: Carve & Dogbones ---

    [Fact]
    public void Carve_vbit_and_ballnose_build_watertight_cutters_and_cut_host_block()
    {
        var block = Box(0.2, 0.1, 0.03);
        var path = new List<Vec3> { new(0.02, 0.05, 0.03), new(0.18, 0.05, 0.03) };
        var cutter = Carve.BuildCutterSolid(path, new CarveOptions(
            Cutter: "vBit", ToolDiameter: 0.016, VAngleDeg: 90,
            StartDepth: 0.001, MidDepth: 0.008, EndDepth: 0.001, RampFraction: 0.25));

        Assert.True(CncCheck.Analyze([cutter]).Watertight);
        var carved = new ManifoldBooleans().Difference(block, [cutter]);
        Assert.NotNull(carved);
        Assert.True(Measure.Volume(carved!) < Measure.Volume(block));
        Assert.True(CncCheck.Analyze([carved!]).Watertight);
    }

    [Fact]
    public void Carve_AddDogbones_inserts_relief_arcs_at_concave_corners()
    {
        // L-shaped CCW loop with one concave internal corner at (0.05, 0.05)
        var lShape = new List<Vec2>
        {
            new(0, 0), new(0.1, 0), new(0.1, 0.05),
            new(0.05, 0.05), new(0.05, 0.1), new(0, 0.1),
        };
        var relieved = Carve.AddDogbones(lShape, toolRadius: 0.003, style: "dogbone");
        Assert.True(relieved.Count > lShape.Count);
        // The relief is taken from the part (material inside the outline), so its area goes down a little.
        Assert.True(Math.Abs(Polygon2.SignedArea(relieved)) < Math.Abs(Polygon2.SignedArea(lShape)));
    }

    // --- S5: Relief & PNG 16-bit ---

    [Fact]
    public void Relief_planar_and_cylinder_are_watertight_and_png16_roundtrips()
    {
        var grid = new double[24, 24];
        for (var y = 0; y < 24; y++)
            for (var x = 0; x < 24; x++)
            {
                var dx = (x - 11.5) / 11.5;
                var dy = (y - 11.5) / 11.5;
                grid[y, x] = Math.Max(0, 1.0 - Math.Sqrt(dx * dx + dy * dy));
            }

        var png16 = Relief.WritePng16(grid);
        var (decoded, w, h) = Relief.ReadPngHeightmap(png16);
        Assert.Equal(24, w);
        Assert.Equal(24, h);
        Assert.InRange(decoded[12, 12], grid[12, 12] - 0.001, grid[12, 12] + 0.001);

        var planar = Relief.FromHeightGrid(decoded, new ReliefOptions(
            Width: 0.2, Height: 0.2, BaseThickness: 0.01, MaxDepth: 0.015, SmoothPasses: 1, BorderFade: 0.02));
        var check = CncCheck.Analyze([planar]);
        Assert.True(check.Watertight);
        Assert.Empty(check.UndercutTriangleIndices);
        var bounds = Measure.Bounds(planar)!.Value;
        Assert.InRange(bounds.Max.Z, 0.015, 0.026);

        var cyl = Relief.FromHeightGrid(decoded, new ReliefOptions(
            Width: 0.2, Height: 0.2, BaseThickness: 0.01, MaxDepth: 0.008, Mode: "cylinder", CylinderRadius: 0.05));
        Assert.True(CncCheck.Analyze([cyl]).Watertight);
    }

    // --- S6: Flow ---

    [Fact]
    public void Flow_along_curve_wraps_ornament_and_keeps_watertight()
    {
        var tile = Box(0.02, 0.02, 0.1, -0.01, -0.01, 0);
        // Quarter-circle arc in XZ plane
        var arc = new List<Vec3>();
        for (var i = 0; i <= 16; i++)
        {
            var a = Math.PI * 0.5 * i / 16.0;
            arc.Add(new Vec3(0.3 * Math.Sin(a), 0, 0.3 * (1 - Math.Cos(a))));
        }

        var flowed = GeometryFlow.AlongCurve(tile, Vec3.Zero, new Vec3(0, 0, 0.1), arc, stretch: true, repeat: 2);
        Assert.Equal(2, flowed.Count);
        foreach (var s in flowed)
            Assert.True(CncCheck.Analyze([s]).Watertight);
    }

    // --- S7: CNC Tiling & Layer Slicing ---

    [Fact]
    public void CncSplit_tiles_with_pins_and_slices_2d_layers_to_dxf()
    {
        var big = Box(1.0, 0.4, 0.06);
        var booleans = new ManifoldBooleans();
        var tiles = CncSplit.Tile(
            big,
            new CncTileOptions(BedX: 0.6, BedY: 0.6, BedZ: 0.15, PinDiameter: 0.008, PinDepth: 0.015, PinsPerSeam: 2),
            (a, b) => booleans.Intersection(a, b),
            (a, tools) => booleans.Difference(a, tools));

        Assert.Equal(2, tiles.Count); // 1.0 m / 0.6 m => 2 tiles along X
        foreach (var t in tiles)
        {
            Assert.Equal(2, t.PinCentres.Count);
            Assert.True(CncCheck.Analyze([t.Solid]).Watertight);
        }

        var layers = CncSplit.SliceLayers(big, sheetThickness: 0.018);
        Assert.Equal(4, layers.Count);
        Assert.All(layers, l => Assert.NotEmpty(l.Loops));

        var dxf = CncSplit.WriteLayersDxf(layers);
        Assert.Contains("POLYLINE", dxf);
        Assert.DoesNotContain("LWPOLYLINE", dxf);
        Assert.Contains("LAYER_01_CUT", dxf);
        Assert.Contains("LAYER_01_PINS", dxf);
    }

    // --- S8: ImageTrace ---

    [Fact]
    public void ImageTrace_extracts_closed_contour_from_circle_image()
    {
        var img = new double[32, 32];
        for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var dx = x - 15.5;
                var dy = y - 15.5;
                img[y, x] = (dx * dx + dy * dy) <= 81 ? 1.0 : 0.0; // circle radius 9 px
            }

        var loops = ImageTrace.TraceContours(img, width: 0.2, height: 0.2, threshold: 0.5, simplifyTolerance: 0.002);
        Assert.Single(loops);
        Assert.True(loops[0].Length >= 8);
        // Area of r = 9/31 * 0.2 ≈ 0.058 m -> π r² ≈ 0.0106 m²
        var area = Math.Abs(Polygon2.SignedArea(loops[0]));
        Assert.InRange(area, 0.008, 0.014);
    }
}
