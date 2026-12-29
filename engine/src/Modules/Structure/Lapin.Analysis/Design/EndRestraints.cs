using Lapin.Analysis.Solver;
using Lapin.Geometry;
using Lapin.Platform.Analysis;

namespace Lapin.Analysis.Design;

/// <summary>
/// What holds a column end against rotating, read from the analytical model for 5.8.3.2's k (GitHub #273). The convention is
/// PD 6687 2.10's and the JRC's and The Concrete Centre's worked examples': a cracked concrete beam or slab strip gives 2EI/L
/// (half its uncracked 4EI/L, 5.8.3.2(5)), 1.5EI/L with its far end free to rotate; a steel or timber beam 4EI/L or 3EI/L; a
/// cantilever nothing. A slab gives its strip only on a side where no beam frames in. A concrete wall in the plane of bending,
/// or a support holding the rotation, is rigid. The columns above and below add nothing: the examples take them as not
/// buckling together with this one (5.8.3.2(4)).
/// </summary>
sealed class EndRestraints
{
    /// <summary>How far above or below a node a slab's mid-plane, or another column's end, still meets it (m).</summary>
    const double Level = 0.3;
    /// <summary>How far short of the next column or wall a floor may stop and still span to it (m): half a support's width.</summary>
    const double Reach = 0.5;
    /// <summary>A beam within 45° of a direction frames in from that side; a support within 45° of it ends a slab's span that way.</summary>
    static readonly double Cos45 = Math.Sqrt(0.5) - 1e-9;

    readonly StructuralProblem _sp;
    readonly Dictionary<int, List<int>> _at = [];
    readonly HashSet<int> _columnNodes = [];
    readonly List<(AnalyticalShell Shell, bool Concrete)> _walls = [];
    readonly List<(AnalyticalShell Shell, double E, Vec2[][] Rings)> _slabs = [];

    public EndRestraints(StructuralProblem sp, Func<string?, StructuralMaterial?> materialOf)
    {
        _sp = sp;
        for (var i = 0; i < sp.Members.Count; i++)
        {
            var e = sp.Members[i];
            foreach (var n in new[] { e.I, e.J })
            {
                if (!_at.TryGetValue(n, out var list)) _at[n] = list = [];
                list.Add(i);
                if (Vertical(e)) _columnNodes.Add(n);
            }
        }
        foreach (var shell in sp.Model.Shells.Select(s => s.Source).Distinct())
        {
            var material = materialOf(shell.MaterialId);
            if (shell.Kind == "wall" && shell.Line is { Count: >= 2 }) _walls.Add((shell, material?.Kind == "concrete"));
            // Concrete floors only: a timber or steel deck's rotational stiffness is not a strip's.
            else if (shell.Kind == "slab" && shell.Outline is { Count: >= 3 } && material is { Kind: "concrete", E: { } e })
                _slabs.Add((shell, e.Value / 1000, [shell.Outline.ToArray(), .. shell.Holes.Select(h => h.ToArray())]));
        }
    }

    static bool Vertical(FrameElement e) => Math.Abs(e.Ex.Z) > Math.Sqrt(0.5);

    /// <summary>
    /// The rotational stiffness (kN·m/rad) that resists the end of a column at <paramref name="node"/> when the column deflects
    /// along <paramref name="d"/> (a unit plan vector), or rigid.
    /// </summary>
    public (double Stiffness, bool Rigid) At(int node, Vec2 d)
    {
        var p = _sp.Problem.Nodes[node];
        var (at, z, axis) = (p.Xy, p.Z, d.Perp);
        if (Held(node, axis) || _walls.Any(w => w.Concrete && On(w.Shell, at, z) is { } along && Math.Abs(Vec2.Dot(along, d)) >= Cos45)) return (0, true);
        var k = Springs(node, axis);
        var beams = new List<Vec2>();
        foreach (var i in _at.GetValueOrDefault(node) ?? [])
        {
            var e = _sp.Members[i];
            if (Vertical(e) || _sp.Axial.Contains(e.SourceId ?? "")) continue;
            var (stiffness, u) = Beam(i, node, d);
            k += stiffness;
            beams.Add(u);
        }
        foreach (var side in new[] { d, -d })
            if (!beams.Any(u => Vec2.Dot(u, side) >= Cos45)) k += Strip(at, z, side);
        return (k, false);
    }

    bool Held(int node, Vec2 axis) =>
        _sp.Problem.Held[node] is { } h && (Math.Abs(axis.X) <= 1e-3 || h[3]) && (Math.Abs(axis.Y) <= 1e-3 || h[4]);

    double Springs(int node, Vec2 axis) => _sp.Problem.Links.Where(l => l.Ground && l.Nodes[0] == node)
        .Sum(l => axis.X * axis.X * l.K[3 * 6 + 3] + axis.Y * axis.Y * l.K[4 * 6 + 4] + axis.X * axis.Y * (l.K[3 * 6 + 4] + l.K[4 * 6 + 3]));

    /// <summary>What beam piece <paramref name="first"/> gives the node, and the plan direction it leaves it in.</summary>
    (double Stiffness, Vec2 Direction) Beam(int first, int node, Vec2 d)
    {
        var e = _sp.Members[first];
        var far = e.I == node ? e.J : e.I;
        var u = (_sp.Problem.Nodes[far] - _sp.Problem.Nodes[node]).Xy.Normalized();
        // The beam bends about the plan axis across it; only that rotation's share along the column's reaches it (cos² of the angle).
        var axis = u.Perp;
        (double I, int Release) About(FrameElement piece)
        {
            var (onZ, onY) = (Vec2.Dot(axis, piece.Ez.Xy), Vec2.Dot(axis, piece.Ey.Xy));
            return (piece.I33 * onZ * onZ + piece.I22 * onY * onY, Math.Abs(onZ) >= Math.Abs(onY) ? 5 : 4);
        }
        bool Released(FrameElement piece, int at) => (piece.I == at ? piece.ReleaseI : piece.ReleaseJ)[About(piece).Release];
        if (Released(e, node)) return (0, u);
        // A beam cut where others cross it, or drawn in pieces, runs on to the column, wall or support that carries it.
        var (last, length) = (first, e.L);
        var pieces = new List<FrameElement> { e };
        while (!Carried(far) && Next(last, far, u) is { } next)
        {
            var piece = _sp.Members[next];
            // A hinge on the way leaves the node no stiffness to count on.
            if (Released(pieces[^1], far) || Released(piece, far)) return (0, u);
            (last, far) = (next, piece.I == far ? piece.J : piece.I);
            length += piece.L;
            pieces.Add(piece);
        }
        var carried = Carried(far);
        if (!carried && _at[far].Count == 1) return (0, u);
        var fixedFar = carried && !Released(pieces[^1], far);
        // The least stiff piece over the whole span, so a change of section or material along it never overstates the restraint.
        var ei = pieces.Min(piece => (piece.Material == "concrete" ? (fixedFar ? 2.0 : 1.5) : fixedFar ? 4.0 : 3.0) * piece.E * About(piece).I);
        var cos = Vec2.Dot(u, d);
        return (ei / length * cos * cos, u);
    }

    int? Next(int piece, int node, Vec2 u) => _at[node].Where(j => j != piece && !Vertical(_sp.Members[j]) && !_sp.Axial.Contains(_sp.Members[j].SourceId ?? ""))
        .Where(j => Vec2.Dot((_sp.Problem.Nodes[_sp.Members[j].I == node ? _sp.Members[j].J : _sp.Members[j].I] - _sp.Problem.Nodes[node]).Xy.Normalized(), u) > 0.999)
        .Select(j => (int?)j).FirstOrDefault();

    bool Carried(int node)
    {
        var p = _sp.Problem.Nodes[node];
        return _columnNodes.Contains(node) || _sp.Problem.Held[node] is { } h && h[2] || _walls.Any(w => On(w.Shell, p.Xy, p.Z) != null);
    }

    /// <summary>The direction of the wall's line where the point is on it, at its height; null elsewhere.</summary>
    static Vec2? On(AnalyticalShell wall, Vec2 at, double z)
    {
        if (z < wall.Z0 - 0.1 || z > wall.Z1 + 0.1) return null;
        var line = wall.Line!;
        for (var i = 0; i + 1 < line.Count; i++)
            if (Polyline2.SegmentDistance(at, line[i], line[i + 1]) <= wall.Thickness / 2 + 0.2) return (line[i + 1] - line[i]).Normalized();
        return null;
    }

    /// <summary>
    /// The slab strip that frames in on <paramref name="side"/>: it spans to the next column or wall that way and is as wide as
    /// half the way to the next ones across it, or the way to the slab's edge where nearer. With none that way, or the floor
    /// ending or opening before it, the side is a cantilever edge and gives nothing.
    /// </summary>
    double Strip(Vec2 at, double z, Vec2 side)
    {
        if (SlabAt(at + side * 0.1, z) is not { } slab || Support(at, z, side) is not { } span || Edge(at, z, side) < span - Reach) return 0;
        var across = side.Perp;
        double Half(Vec2 q) => Math.Min(Edge(at, z, q), Support(at, z, q) / 2 ?? double.PositiveInfinity);
        var b = Half(across) + Half(-across);
        var t = slab.Shell.Thickness;
        return 2 * slab.E * (b * t * t * t / 12) / span;
    }

    static bool Meets(AnalyticalShell slab, Vec2 p, double z) => Math.Abs(slab.Z + Vec2.Dot(slab.Gradient, p) - z) <= Level;

    (AnalyticalShell Shell, double E, Vec2[][] Rings)? SlabAt(Vec2 p, double z)
    {
        foreach (var s in _slabs)
            if (Meets(s.Shell, p, z) && Polygon2.Contains(s.Rings[0], p, 0.01) && !Polygon2.Inside(s.Rings[1..], p)) return s;
        return null;
    }

    /// <summary>How far the floor runs from <paramref name="at"/> along q before its edge or an opening.</summary>
    double Edge(Vec2 at, double z, Vec2 q)
    {
        var cuts = new List<double>();
        foreach (var s in _slabs)
            foreach (var ring in s.Rings)
                for (var i = 0; i < ring.Length; i++)
                    if (Ray(at, q, ring[i], ring[(i + 1) % ring.Length]) is { } t && t > 1e-3) cuts.Add(t);
        cuts.Sort();
        var reached = 0.0;
        foreach (var t in cuts)
        {
            if (t - reached > 1e-3 && SlabAt(at + q * ((reached + t) / 2), z) == null) break;
            reached = t;
        }
        return reached;
    }

    /// <summary>The distance along q to the next column (within 45° of it) or wall that carries the floor at this level.</summary>
    double? Support(Vec2 at, double z, Vec2 q)
    {
        double? nearest = null;
        foreach (var node in _columnNodes)
        {
            var p = _sp.Problem.Nodes[node];
            var v = p.Xy - at;
            var along = Vec2.Dot(v, q);
            if (Math.Abs(p.Z - z) <= Level && along > 0.3 && Math.Abs(Vec2.Cross(v, q)) <= along + 1e-6 && !(along >= nearest)) nearest = along;
        }
        foreach (var (wall, _) in _walls)
        {
            if (z < wall.Z0 - 0.1 || z > wall.Z1 + 0.1) continue;
            for (var i = 0; i + 1 < wall.Line!.Count; i++)
                if (Ray(at, q, wall.Line[i], wall.Line[i + 1]) is { } t && t > 0.3 && !(t >= nearest)) nearest = t;
        }
        return nearest;
    }

    /// <summary>How far along the ray from p the segment a–b crosses it; null when it does not.</summary>
    static double? Ray(Vec2 p, Vec2 q, Vec2 a, Vec2 b)
    {
        var e = b - a;
        var den = Vec2.Cross(q, e);
        if (Math.Abs(den) < 1e-12) return null;
        var w = a - p;
        var (t, u) = (Vec2.Cross(w, e) / den, Vec2.Cross(w, q) / den);
        return t >= 0 && u >= -1e-9 && u <= 1 + 1e-9 ? t : null;
    }
}
