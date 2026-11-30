using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Engine.Tests;

/// <summary>
/// Issue #164: a ring beam crossing a wall top at half its depth is split at its own axis node and at the wall's node 0.125 m
/// below it, the latter reached by a rigid arm, so the piece between them has its two own ends at one point. Divided by its
/// zero length, its NaN stiffness read as a mechanism. Such a piece is a rigid link; a zero-length bar given to the solver is
/// refused as such, never said to be a mechanism.
/// </summary>
public class ZeroLengthPieceTests
{
    // Steel, an IPE 300's values (kPa, m², m⁴), as FrameSolverTests.
    const double E = 210e6, G = 80.77e6, A = 53.8e-4, I33 = 8356e-8, I22 = 604e-8, J = 20.1e-8;
    const double L = 6, P = 20, Arm = 0.125;
    static readonly bool[] Pin = [true, true, true, true, false, false];
    static readonly bool[] Roller = [false, true, true, false, false, false];
    static readonly Vec3 Down = new(0, 0, -1);
    static readonly Vec3 Up = new(0, 0, Arm);

    static FrameElement Bar(string id, int i, int j, Vec3 offI = default, Vec3 offJ = default) => new()
    {
        Id = id, Name = id, I = i, J = j, OffI = offI, OffJ = offJ, Local2 = Vec3.UnitZ, E = E, G = G, A = A, I22 = I22, I33 = I33, Jt = J,
    };

    /// <summary>The beam from 0 to L, its axis node in the middle and the wall top's node 0.125 m below it; the force P down on the axis node.</summary>
    static FrameProblem Beam(out int axis, out int wallTop)
    {
        var p = new FrameProblem();
        p.AddNode(new Vec3(0, 0, 0), "N1", Pin);
        axis = p.AddNode(new Vec3(L / 2, 0, 0), "N330");
        wallTop = p.AddNode(new Vec3(L / 2, 0, -Arm), "N79");
        p.AddNode(new Vec3(L, 0, 0), "N2", Roller);
        p.Elements.Add(Bar("ring#3", 0, axis));
        p.Elements.Add(Bar("ring#5", wallTop, 3, offI: Up));
        var c = new CaseLoads("P");
        c.AddNodal(axis, Down * P);
        p.Cases.Add(c);
        return p;
    }

    [Fact]
    public void The_piece_between_the_axis_node_and_the_wall_top_node_as_a_rigid_link_carries_the_beam_as_one()
    {
        var p = Beam(out var axis, out var wallTop);
        var section = new SectionProps(A, I22, I33, 0, 0, 0, 0, J, default, "test", null, null, 0);
        p.Links.Add(new Link([axis, wallTop], StructuralProblem.RigidLink(Vec3.Zero, Up, E, G, section), $"{StructuralProblem.LinkPrefix}ring#4"));
        var s = FrameSolver.Solve(p);
        Assert.True(s.Ok, s.Mechanism is { } m ? $"mechanism at {p.NodeIds[m.Node]} {FrameSolver.DofName(m.Dof)}" : s.Refused);
        var r = s.Cases[0];
        Assert.True(r.Balance < 1e-9, $"off balance by {r.Balance}");
        // The simply supported beam's PL³/48EI, the link 1 mm of the section: stiff beside the 6 m beam.
        var expected = -P * L * L * L / (48 * E * I33);
        Assert.True(Math.Abs(r.U[axis * 6 + 2] / expected - 1) < 1e-3, $"{r.U[axis * 6 + 2]} for {expected}");
        // The wall top's node goes down with the axis node and turns with it: a link as stiff as 1 mm of the section, so under the
        // midspan moment PL/4 the two turn apart by no more than PL/4 · 1 mm / EI (1.7 µrad here, the beam's ends 2.6 mrad).
        Assert.True(Math.Abs(r.U[wallTop * 6 + 2] / r.U[axis * 6 + 2] - 1) < 1e-5, $"{r.U[wallTop * 6 + 2]} for {r.U[axis * 6 + 2]}");
        Assert.True(Math.Abs(r.U[wallTop * 6 + 4] - r.U[axis * 6 + 4]) <= 1.01 * (P * L / 4) * 1e-3 / (E * I33), $"{r.U[wallTop * 6 + 4]} for {r.U[axis * 6 + 4]}");
    }

    [Fact]
    public void A_zero_length_bar_is_refused_as_such_not_said_to_be_a_mechanism()
    {
        var p = Beam(out var axis, out var wallTop);
        p.Elements.Add(Bar("ring#4", axis, wallTop, offJ: Up));
        var s = FrameSolver.Solve(p);
        Assert.False(s.Ok);
        Assert.Null(s.Mechanism);
        Assert.Contains("ring#4", s.Refused);
        Assert.Contains("two ends at one point", s.Refused);
    }

    [Fact]
    public void The_rigid_link_moves_both_ends_together_and_strains_nothing_under_a_rigid_motion()
    {
        var section = new SectionProps(A, I22, I33, 0, 0, 0, 0, J, default, "test", null, null, 0);
        var k = StructuralProblem.RigidLink(Vec3.Zero, Up, E, G, section);
        // A turning θ about y at both nodes, the node below the arm moved by θ × arm − θ × 0 relative: u_j = u_i − θ × (0, 0, 0.125)·…
        // here: node i at the arm's end, node j 0.125 below: u_j + θ × Up = u_i.
        var theta = new Vec3(0, 1e-3, 0);
        var ui = new Vec3(1e-3, 2e-3, -3e-3);
        var uj = ui - Vec3.Cross(theta, Up);
        double[] u = [ui.X, ui.Y, ui.Z, theta.X, theta.Y, theta.Z, uj.X, uj.Y, uj.Z, theta.X, theta.Y, theta.Z];
        for (var r = 0; r < 12; r++)
        {
            var f = 0.0;
            for (var c = 0; c < 12; c++) f += k[r * 12 + c] * u[c];
            Assert.True(Math.Abs(f) < 1e-6, $"row {r}: {f}");
        }
        // Symmetric.
        for (var r = 0; r < 12; r++) for (var c = 0; c < 12; c++) Assert.Equal(k[r * 12 + c], k[c * 12 + r], 6);
    }
}
