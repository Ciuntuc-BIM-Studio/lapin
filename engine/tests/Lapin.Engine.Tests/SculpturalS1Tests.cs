using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Lapin.Geometry;
using Lapin.Mesh;
using Xunit;

namespace Lapin.Engine.Tests;

public class SculpturalS1Tests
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

    [Fact]
    public void StlWriter_writes_valid_binary_stl_in_millimetres()
    {
        var box = Box(0.2, 0.1, 0.05, x0: 1.0, y0: 2.0, z0: 0.5);
        var stl = StlWriter.FromSolids([box], origin: "corner");

        // 12 triangles for a box: 84 + 12 * 50 = 684 bytes
        Assert.Equal(84 + 12 * 50, stl.Length);
        var triCount = BinaryPrimitives.ReadUInt32LittleEndian(stl.AsSpan(80, 4));
        Assert.Equal(12u, triCount);
        Assert.False(Encoding.ASCII.GetString(stl, 0, 6).Equals("solid ", StringComparison.OrdinalIgnoreCase));

        // Verify vertices lie in [0..200, 0..100, 0..50] mm after corner shift
        float minX = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        for (var i = 0; i < 12; i++)
        {
            var off = 84 + i * 50 + 12; // skip normal
            for (var k = 0; k < 3; k++)
            {
                var x = BinaryPrimitives.ReadSingleLittleEndian(stl.AsSpan(off, 4));
                var z = BinaryPrimitives.ReadSingleLittleEndian(stl.AsSpan(off + 8, 4));
                minX = MathF.Min(minX, x);
                maxX = MathF.Max(maxX, x);
                maxZ = MathF.Max(maxZ, z);
                off += 12;
            }
        }
        Assert.InRange(minX, -0.01f, 0.01f);
        Assert.InRange(maxX, 199.9f, 200.1f);
        Assert.InRange(maxZ, 49.9f, 50.1f);
    }

    [Fact]
    public void ThreeMfWriter_produces_valid_opc_package_with_millimetre_model()
    {
        var box = Box(0.1, 0.1, 0.02);
        var bytes = ThreeMfWriter.FromSolids([("Panel", box)], origin: "centre", title: "Carved Panel");

        using var ms = new MemoryStream(bytes);
        using var zip = new ZipArchive(ms, ZipArchiveMode.Read);
        Assert.NotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.NotNull(zip.GetEntry("_rels/.rels"));
        var modelEntry = zip.GetEntry("3D/3dmodel.model");
        Assert.NotNull(modelEntry);

        using var sr = new StreamReader(modelEntry!.Open());
        var xml = sr.ReadToEnd();
        Assert.Contains("unit=\"millimeter\"", xml);
        Assert.Contains("name=\"Panel\"", xml);
        Assert.Contains("<triangle ", xml);
    }

    [Fact]
    public void CncCheck_plain_box_is_watertight_with_zero_undercuts()
    {
        var box = Box(0.2, 0.1, 0.05);
        var res = CncCheck.Analyze([box], new CncCheckOptions(ToolDiameterMm: 6, DraftAngleDeg: 0.5, MinWallMm: 2, StockMarginMm: 0));

        Assert.True(res.Watertight);
        Assert.Equal(0, res.OpenEdgeCount);
        Assert.Empty(res.UndercutTriangleIndices);
        Assert.Empty(res.TightCorners);
        Assert.InRange(res.PartVolumeMm3, 999_000, 1_001_000);
        Assert.InRange(res.WastePercent, 0, 0.5);
        Assert.Equal(0, res.ThinFaceCount);
    }

    [Fact]
    public void CncCheck_detects_overhang_undercut_and_thin_wall()
    {
        // Raised block above z=0 (its bottom face at z=0.05 is an overhang / undercut for 3-axis -Z milling)
        var baseBox = Box(0.05, 0.05, 0.05, 0, 0, 0);
        var overhang = Box(0.2, 0.05, 0.001, 0, 0, 0.05); // 1 mm thick (< 2 mm MinWallMm) and lifted off z=0
        var res = CncCheck.Analyze([baseBox, overhang], new CncCheckOptions(ToolDiameterMm: 6, DraftAngleDeg: 0.5, MinWallMm: 2, StockMarginMm: 5));

        Assert.True(res.Watertight);
        Assert.NotEmpty(res.UndercutTriangleIndices);
        Assert.True(res.ThinFaceCount > 0);
        Assert.True(res.WastePercent > 50);
    }
}
