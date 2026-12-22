using Lapin.Analysis.Solver;
using Lapin.Geometry;

namespace Lapin.Engine.Tests;

/// <summary>
/// The buckling solver with a compressed bar whose two ends are held in every freedom, while a bar elsewhere stays free: no
/// free equation carries geometric stiffness, so there is no buckling mode. The solver says so instead of indexing an empty
/// candidate list.
/// </summary>
public class BucklingGuardTests
{
    const double E = 210e6, G = 80.77e6, A = 53.8e-4, I33 = 8356e-8, I22 = 604e-8, J = 20.1e-8;
    static readonly bool[] Fixed = [true, true, true, true, true, true];

    static FrameElement Bar(int i, int j) => new()
    {
        Id = $"b{i}-{j}", I = i, J = j, Local2 = new Vec3(1, 0, 0), E = E, G = G, A = A, I22 = I22, I33 = I33, Jt = J,
        ReleaseI = new bool[6], ReleaseJ = new bool[6],
    };

    static int[] Bar(FrameProblem p, double x, bool[]? bottom, bool[]? top)
    {
        var a = p.AddNode(new Vec3(x, 0, 0), $"n{x}-0", bottom);
        var b = p.AddNode(new Vec3(x, 0, 3), $"n{x}-1", top);
        p.Elements.Add(Bar(a, b));
        return [a, b];
    }

    [Fact]
    public void A_compressed_bar_fixed_at_both_ends_next_to_a_free_cantilever_gives_no_buckling_and_no_exception()
    {
        var p = new FrameProblem();
        Bar(p, 0, Fixed, Fixed);
        Bar(p, 2, Fixed, null);
        var (sys, fail) = FrameSystem.Build(p);
        Assert.NotNull(sys);
        Assert.Null(fail);
        // Bar 0 is compressed; the cantilever's bar is not.
        var b = Buckling.Solve(sys!, [-10.0, 0.0]);
        Assert.True(b.Ok, b.Message);
        Assert.Empty(b.Alpha);
        Assert.True(b.Compressed);
        Assert.Equal("No buckling mode: the compressed bars are held by what is round them.", b.Message);
    }
}
