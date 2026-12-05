using Lapin.Geometry;
using Lapin.Ifc;

namespace Lapin.Engine.Tests;

public partial class IfcRecognitionTests
{
    /// <summary>A section across a wall (y, z) extruded <paramref name="length"/> along x, less the boxes given, as triangles.</summary>
    static MeshBuilder SectionBody(ISolidBooleans booleans, Vec2[] section, double length, params (double X0, double Y0, double Z0, double X1, double Y1, double Z1)[] cuts)
    {
        var body = SolidBuilder.Transform(Prism.ExtrudeFootprint(section, 0, length, "w")!, q => new Vec3(q.Z, q.X, q.Y));
        if (cuts.Length > 0) body = booleans.Difference(body, [.. cuts.Select(c => Prism.ExtrudeFootprint([new(c.X0, c.Y0), new(c.X1, c.Y0), new(c.X1, c.Y1), new(c.X0, c.Y1)], c.Z0, c.Z1 - c.Z0, "c")!)], "w")!;
        return MeshBuilder.FromSolid(body);
    }

    /// <summary>
    /// Decision 1181: the gate compares the two bodies' shapes, not only their volumes, boxes and base outlines. A tapered wall read
    /// with its taper on the wrong face, and a wall whose recess at the top is read a metre along from the file's, have the file's
    /// volume, box and base outline (what the gate measured before passes them) and fail now, by how far apart the bodies are; the
    /// same body passes, and one moved half a millimetre across passes. Georeferenced coordinates
    /// (far from the origin) are measured alike.
    /// </summary>
    [Fact]
    public void The_gate_compares_the_bodies_shapes()
    {
        var booleans = Full().Session.Catalog.Get<ISolidBooleans>()!;
        var o = FidelityOptions.Default;
        FidelityCheck Check(MeshBuilder file, MeshBuilder native, ISolidBooleans? shape) =>
            RecognitionFidelity.Check("w", "IfcWall", "IfcWall", null, [file], [native], o, shape: shape);
        var tapered = SectionBody(booleans, [new(0, 0), new(0.698, 0), new(0.457, 4.597), new(0, 4.597)], 4);
        var mirrored = SectionBody(booleans, [new(0, 0), new(0.698, 0), new(0.698, 4.597), new(0.241, 4.597)], 4);
        Assert.True(Check(tapered, mirrored, null).Pass);
        var wrongFace = Check(tapered, mirrored, booleans);
        Assert.False(wrongFace.Pass);
        // As far apart as the taper is wide at the top (241 mm), give or take where the corners are measured.
        Assert.InRange(wrongFace.ShapeMm!.Value, 150, 242);
        Assert.Contains("another shape", wrongFace.Cause);

        var recess = SectionBody(booleans, [new(0, 0), new(0.3, 0), new(0.3, 3), new(0, 3)], 4, (1.0, -0.1, 2.8, 1.2, 0.4, 3.1));
        var moved = SectionBody(booleans, [new(0, 0), new(0.3, 0), new(0.3, 3), new(0, 3)], 4, (2.0, -0.1, 2.8, 2.2, 0.4, 3.1));
        Assert.True(Check(recess, moved, null).Pass);
        var misplaced = Check(recess, moved, booleans);
        Assert.False(misplaced.Pass);
        Assert.True(misplaced.ShapeMm > 99, misplaced.Reason);

        var same = Check(tapered, tapered, booleans);
        Assert.True(same.Pass);
        Assert.True(same.ShapeMm < 1e-3);
        var halfMm = SectionBody(booleans, [new(0.0005, 0), new(0.6985, 0), new(0.4575, 4.597), new(0.0005, 4.597)], 4);
        var close = Check(tapered, halfMm, booleans);
        Assert.True(close.Pass, close.Reason);
        Assert.True(close.ShapeMm <= 0.5 + 1e-6);

        // A sheet the booleans leave where two faces coincide to within rounding (0.01 mm thick in snowdon) is no shape, however far it
        // reaches; a fin 1.5 mm thick is.
        var block = SectionBody(booleans, [new(0, 0), new(0.3, 0), new(0.3, 3.25), new(0.2, 3.25), new(0.2, 3), new(0, 3)], 4);
        var sheet = SectionBody(booleans, [new(0, 0), new(0.3, 0), new(0.3, 3.25), new(0.19999, 3.25), new(0.19999, 3), new(0, 3)], 4);
        Assert.True(Check(block, sheet, booleans).Pass);
        var fin = SectionBody(booleans, [new(0, 0), new(0.3, 0), new(0.3, 3.25), new(0.1985, 3.25), new(0.1985, 3), new(0, 3)], 4);
        Assert.True(Check(block, fin, null).Pass);
        Assert.False(Check(block, fin, booleans).Pass);

        // Far from the origin, as a georeferenced model is: the same verdicts.
        MeshBuilder Far(MeshBuilder m) { var b = new MeshBuilder(); b.V.AddRange(m.V.Select(p => p + new Vec3(500000, 4800000, 120))); b.T.AddRange(m.T); return b; }
        Assert.False(Check(Far(tapered), Far(mirrored), booleans).Pass);
        Assert.True(Check(Far(tapered), Far(halfMm), booleans).Pass);
    }
}
