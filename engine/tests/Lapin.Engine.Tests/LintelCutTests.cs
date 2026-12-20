using System.Globalization;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// A wall of one layer is all core, so a lintel through its core is as thick as the wall. Cut out of the core with its faces on
/// the wall's own faces (equal but for the last bits of their coordinates), it left a sliver of face there turned inwards; where
/// the roof over a gable wall opened the window's hole at its top (the lintel's end a few centimetres over the slope: a real
/// house's west gable under its half-hip), the wall's face was traced through the sliver and a triangle of wall stood over the window.
/// The core is now cut by the lintel a millimetre wider across the wall (<c>Walls.LintelCutPad</c>); the lintel is drawn as it is.
/// The solids are that wall's, as the engine had them: its core, its two windows' cutters and their two lintels.
/// </summary>
public class LintelCutTests
{
    static readonly Lapin.Booleans.ManifoldBooleans Mb = new();

    const string Core = "0.33999999999999997,7.16,2.63;0.34,0.33999999999999986,2.63;0,-1.977003291057367E-18,2.63;-8.326672684688674E-17,7.5,2.63;-8.326672684688674E-17,7.5,7.13;0,-1.977003291057367E-18,7.13;0.34,0.33999999999999986,7.13;0.33999999999999997,7.16,7.13";
    static readonly string[] Windows =
    [
        "0.39,5.6,3.53;0.39,4.35,3.53;-0.05000000000000007,4.35,3.53;-0.05000000000000007,5.6,3.53;-0.05000000000000007,5.6,4.779999999999999;-0.05000000000000007,4.35,4.779999999999999;0.39,4.35,4.779999999999999;0.39,5.6,4.779999999999999",
        "0.39,3.1500000000000004,3.53;0.39,1.9000000000000004,3.53;-0.050000000000000044,1.9000000000000004,3.53;-0.050000000000000044,3.1500000000000004,3.53;-0.050000000000000044,3.1500000000000004,4.779999999999999;-0.050000000000000044,1.9000000000000004,4.779999999999999;0.39,1.9000000000000004,4.779999999999999;0.39,3.1500000000000004,4.779999999999999",
    ];
    static readonly string[] Lintels =
    [
        "0.33999999999999997,5.85,4.779999999999999;0.33999999999999997,4.1,4.779999999999999;-5.551115123125783E-17,4.1,4.779999999999999;-5.551115123125783E-17,5.85,4.779999999999999;-5.551115123125783E-17,5.85,5.029999999999999;-5.551115123125783E-17,4.1,5.029999999999999;0.33999999999999997,4.1,5.029999999999999;0.33999999999999997,5.85,5.029999999999999",
        "0.33999999999999997,3.4000000000000004,4.779999999999999;0.33999999999999997,1.6500000000000004,4.779999999999999;-2.7755575615628914E-17,1.6500000000000004,4.779999999999999;-2.7755575615628914E-17,3.4000000000000004,4.779999999999999;-2.7755575615628914E-17,3.4000000000000004,5.029999999999999;-2.7755575615628914E-17,1.6500000000000004,5.029999999999999;0.33999999999999997,1.6500000000000004,5.029999999999999;0.33999999999999997,3.4000000000000004,5.029999999999999",
    ];

    /// <summary>A prism of eight corners as the engine writes them: the bottom ring, then the top ring the other way round.</summary>
    static Solid Prism8(string text, double pad = 0)
    {
        var v = text.Split(';').Select(p => p.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture)).ToArray())
            .Select(c => new Vec3(c[0], c[1], c[2])).ToArray();
        // A lintel widened across the wall (x here): its corners on the wall's two faces moved out by the pad.
        if (pad > 0) v = [.. v.Select(p => p with { X = p.X < 0.17 ? p.X - pad : p.X + pad })];
        int[][] faces = [[0, 1, 2, 3], [4, 5, 6, 7], [3, 2, 5, 4], [2, 1, 6, 5], [1, 0, 7, 6], [0, 3, 4, 7]];
        return SolidBuilder.Make(v, faces.Select(f => new FaceInput(f)));
    }

    /// <summary>The faces on the wall's outer face (x ≈ 0).</summary>
    static List<Face> Outer(Solid s) =>
        [.. s.Faces.Where(f => Math.Abs(f.Normal.X) > 0.99 && f.Outer.All(i => Math.Abs(s.Vertices[i].X) < 1e-6))];

    [Fact]
    public void A_one_layer_wall_cut_by_its_lintels_a_millimetre_wider_keeps_its_outer_face_one_face_looking_out()
    {
        var cut = Mb.Difference(Prism8(Core), [.. Windows.Select(w => Prism8(w)), .. Lintels.Select(l => Prism8(l, 1e-3))])!;
        var outer = Outer(cut);
        Assert.All(outer, f => Assert.True(f.Normal.X < 0, "a face on the wall's outer face looks out of the wall"));
        var face = Assert.Single(outer);
        // Its two holes: each window with its lintel over it.
        Assert.Equal(2, face.Holes.Length);
    }
}
