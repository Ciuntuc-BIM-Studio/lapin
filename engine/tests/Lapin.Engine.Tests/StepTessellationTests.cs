using Lapin.Geometry;
using Lapin.Ifc;
using Xunit.Abstractions;

namespace Lapin.Engine.Tests;

/// <summary>
/// A STEP file's round faces are meshed by the chord rule every curve in Lapin follows (<see cref="Chords"/>) and close with their
/// neighbours: each edge sampled once for both its faces, each curved face triangulated on its own surface from those points, never
/// a point added on its loops. SolidCraft's designs with lofts, sweeps, patterns, mirrors, chamfers and rounded cushions
/// (Fixtures/step/README.md) each close a solid and come within the rule's own share of SolidCraft's evaluated volume: the chord
/// rule's polygons are inscribed (corners on the curve), so a convex round part comes in smaller, by what a
/// <see cref="Chords.MaxStep"/> polygon misses of its circle (1.14 %) for a small part round one way, about twice that for one round
/// both ways (a torus, a sphere), and a concave round face (a rounded hollow) makes its part larger by as much. A flat-ish dome is
/// cut by the rule's sag rather than its turn, and a small body's sag is a hundredth of its smallest side (<see cref="Chords.ForBody"/>):
/// SolidCraft's leaves, ellipsoids 8 mm thick, came in 5.8 % smaller under a flat 1 mm and now within 2 %. Under a rule 8 times finer
/// and 100 times tighter every sample here comes within 0.35 % (measured), so what is missing is the rule's, not the meshing's. No part
/// is refused for its volume (decision 5143).
/// </summary>
public class StepTessellationTests(ITestOutputHelper output)
{
    static byte[] Data(string file) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "step", file));

    static double SignedVolume(MeshBuilder m) => m.T.Sum(t => Vec3.Dot(m.V[t.A], Vec3.Cross(m.V[t.B], m.V[t.C]))) / 6;

    /// <summary>What an inscribed polygon of <see cref="Chords.MaxStep"/> sides misses of its circle's area.</summary>
    static readonly double Inscribed = 1 - Math.Sin(Chords.MaxStep) / Chords.MaxStep;

    /// <summary>
    /// Every body of the file closes (no edge met by other than two triangles once welded) and its volume is within the chord
    /// rule's share of SolidCraft's own (its .eval.json, mm³, in the file's order): at most <paramref name="under"/> inscribed shares
    /// and 0.2 % under, at most <paramref name="over"/> shares and 0.2 % over. Before, loft_rings, ring_rib_circular_pattern,
    /// mirror_lid, chamfer_holder_lip and 9 of tumblers' bodies did not close (258, 2159, 117, 423+31 open edges); the chamfered holder
    /// came in at +6.2 % (its B-spline face drawn over its whole surface, not as trimmed). Measured now, the small bodies laid for their
    /// size (<see cref="Chords.ForBody"/>): loft −0.28 % (−1.14 % under a flat 1 mm), torus −0.75 %, pins −1.14 % (round parts are at
    /// the 15° step either way), ring −2.85 % (2.5 mm ribs and fillets round both ways), lid −0.64 %, holder +1.48 % (a concave R60
    /// face; +2.13 % before) and +0.05 % (−0.79 %).
    /// </summary>
    [Theory]
    [InlineData("loft_rings.step", 1.0, 0.0, new[] { 17969.90997853362 })]
    [InlineData("closed_sweep_torus_cut.step", 2.0, 0.0, new[] { 25835.565111483065 })]
    [InlineData("chebyshev_linkage.step", 1.0, 0.0, new[] { 3456.0, 603.1857894892403, 603.1857894892402, 360.0, 197.92033717615698, 197.92033717615718, 1500.0000000000011, 78.53981633974485, 78.53981633974497, 50.265482457436896, 900.0, 197.92033717615712, 197.920337176157 })]
    [InlineData("ring_rib_circular_pattern.step", 2.5, 0.0, new[] { 1581.4202317583686 })]
    [InlineData("mirror_lid.step", 2.0, 0.0, new[] { 3608.6980343025957 })]
    [InlineData("chamfer_holder_lip.step", 1.0, 2.0, new[] { 24836.46965238906, 32.839550202052955 })]
    public void Round_parts_close_and_keep_their_volume(string file, double under, double over, double[] mm3)
    {
        var solids = StepBreps.ReadSolids(Data(file)).Solids;
        Assert.Equal(mm3.Length, solids.Count);
        for (var i = 0; i < solids.Count; i++) Check(file, solids[i], mm3[i], 1 - under * Inscribed - 0.002, 1 + over * Inscribed + 0.002);
    }

    /// <summary>
    /// SolidCraft's room with a sofa of rounded cushions (their corners B-spline patches closing to a point), plants and blinds: all
    /// 69 bodies close, each within the rule's share (cushions −0.28 to −0.49 %, stems, pots and cords −1.14 %); the leaves, thin
    /// ellipsoids, within 2 %: their flat sides laid for their 8 mm (a sag of 0.08 mm), where a flat 1 mm lost 5.8 %. Before, the
    /// cushions' corners were grids over their whole patch, sampled apart from the edges beside them, and 9 bodies did not close.
    /// </summary>
    [Fact]
    public void A_room_of_rounded_cushions_closes()
    {
        var solids = StepBreps.ReadSolids(Data("tumblers.step")).Solids;
        Assert.Equal(Tumblers.Length, solids.Count);
        for (var i = 0; i < solids.Count; i++)
        {
            var s = solids[i];
            if (s.Name.StartsWith("Plant leaf", StringComparison.Ordinal)) Check("tumblers.step", s, Tumblers[i], 0.98, 1.002);
            else Check("tumblers.step", s, Tumblers[i], 1 - 2 * Inscribed - 0.002, 1.002);
        }
    }

    /// <summary>
    /// A body whose smallest side is 100 mm or more is laid by the 1 mm rule exactly as before the rule was scaled to a body's size
    /// (decision 5283): the room's cushions (rounded B-spline corners), sofa and pot come out with the same triangles and volume as
    /// they did (measured bit for bit on the same machine, all 14 such bodies of the file; pinned here by count and volume).
    /// </summary>
    [Fact]
    public void A_body_of_100_mm_or_more_is_laid_as_before()
    {
        var solids = StepBreps.ReadSolids(Data("tumblers.step")).Solids;
        foreach (var (index, triangles, mm3) in new[]
        {
            (11, 108, 135161284.04921576), (14, 2764, 34010593.57134206), (15, 2764, 29311963.854448687),
            (20, 2764, 11669894.976609537), (21, 2764, 9965114.066421708), (23, 188, 831175.6225454933),
        })
        {
            var m = solids[index].Mesh;
            Assert.Equal(triangles, m.T.Count);
            Assert.Equal(1, SignedVolume(m) * 1e9 / mm3, 9);
        }
    }

    void Check(string file, StepSolid s, double mm3, double low, double high)
    {
        var m = s.Mesh;
        var (closed, why) = MeshOrientation.Outward(m.V, m.T);
        var volume = SignedVolume(m) * 1e9;
        output.WriteLine($"{file} {s.Name}: {volume:0.###} mm³ / {mm3:0.###} ({(volume / mm3 - 1) * 100:+0.000;-0.000} %), {m.T.Count} triangles{(why != null ? ", " + why : "")}");
        Assert.True(closed != null, $"{file} {s.Name}: {why}");
        Assert.InRange(volume / mm3, low, high);
    }

    /// <summary>tumblers.eval.json's volumes (mm³), in the file's order.</summary>
    static readonly double[] Tumblers =
    [
        619200000.0, 331200000.0, 262200000.0, 29309116.12219882, 1291118.2572420337, 1291118.2572420337,
        1291118.2572420337, 1291118.2572420337, 150115.50716464443, 149319.89882512292, 157076252.0545984, 135238346.77032256,
        34813858.07575852, 34813858.07575852, 34104613.958665274, 29419079.190103333, 34104613.958665274, 29419079.19010333,
        34104613.958665274, 29419079.190103333, 11723886.381134894, 10014237.081164988, 16867796.35693925, 840746.7427683846,
        126694.14853396924, 3940.5156450838267, 23892.859328101724, 5234.547661309935, 23892.85932810168, 6533.101304713648,
        23892.859328101527, 7336.22426727076, 23892.859328101742, 4195.268820156649, 23892.85932810176, 5469.665285993661,
        23892.859328101753, 6171.875453307677, 23892.859328101567, 7476.148970152764, 23892.859328101717, 4485.201176720873,
        23892.8593281017, 5032.680428389435, 23892.85932810171, 6337.559746098617, 23892.85932810158, 7642.614248161127,
        23892.859328101687, 530400.0, 530400.0, 530400.0, 530400.0, 530400.0,
        530400.0, 530400.0, 530400.0, 530400.0, 530400.0, 530400.0,
        530400.0, 530400.0, 530400.0, 894600.0, 894600.0, 1071000.0,
        1071000.0, 4877.3225946982275, 4877.322594698206,
    ];
}
