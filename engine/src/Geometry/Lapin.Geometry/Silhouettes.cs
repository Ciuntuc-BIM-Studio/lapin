namespace Lapin.Geometry;

/// <summary>
/// The soft edges of a solid, for the 3D view's silhouettes (in-app reports #245 and #254, decisions 1568 and 1773;
/// docs/plan-silhouette-lines.md, S1). A soft edge lies between two faces of the solid that turn by more than coplanar and
/// less than the crease (<see cref="Tessellator.CreaseDeg"/>): a seam between a curve's chords (one rule for curves:
/// <see cref="Chords"/>), a smooth member's fillet flat, a free-form body's facet edge. The tessellator draws none of them; the
/// interface draws one where one of its faces turns to the eye and the other away, which is the rule the drawings follow
/// (<see cref="HiddenLines.Draw"/>), so the outline lies on the seams, within the chords' tolerance of the true contour.
/// Found on the one body a part's pieces make (<see cref="HiddenLines.Welded"/>: a barrel roof's strips are one curve).
/// </summary>
public static class Silhouettes
{
    /// <summary>Faces of one plane (as the drawings' coplanar rule): no edge, soft or hard, between them.</summary>
    const double CoplanarCos = 0.99996;

    /// <summary>The most faces a solid may have for its soft edges to be sent (a bigger free-form body keeps its edges alone; plan §6.6).</summary>
    public const int MaxFaces = 20_000;

    /// <summary>
    /// The solid's soft edges as the render part carries them: 12 floats a segment, A, B, the normal of one face and of the
    /// other; null when it has none (or more faces than <see cref="MaxFaces"/>).
    /// </summary>
    public static float[]? Soft(Solid s, double creaseDeg = Tessellator.CreaseDeg)
    {
        if (s.Faces.Length < 4 || s.Faces.Length > MaxFaces) return null;
        var creaseCos = Math.Cos(creaseDeg * Math.PI / 180);
        var (whole, _) = HiddenLines.Welded(s);
        var topo = Topology.Build(whole);
        List<float>? o = null;
        foreach (var uses in topo.ByEdge.Values)
        {
            if (uses.Count != 2) continue;
            var h = topo.HalfEdges[uses[0]];
            int fa = h.Face, fb = topo.HalfEdges[uses[1]].Face;
            if (fa == fb || h.From == h.To) continue;
            Vec3 na = whole.Faces[fa].Normal, nb = whole.Faces[fb].Normal;
            var dot = Vec3.Dot(na, nb);
            if (dot > CoplanarCos || dot <= creaseCos) continue;
            Vec3 a = whole.Vertices[h.From], b = whole.Vertices[h.To];
            o ??= [];
            o.AddRange([(float)a.X, (float)a.Y, (float)a.Z, (float)b.X, (float)b.Y, (float)b.Z,
                (float)na.X, (float)na.Y, (float)na.Z, (float)nb.X, (float)nb.Y, (float)nb.Z]);
        }
        return o?.ToArray();
    }

    /// <summary>
    /// Whether the soft edge with face normals <paramref name="na"/> and <paramref name="nb"/> is an outline seen along
    /// <paramref name="look"/> (from the eye to the edge): one face turned to the eye, the other away or edge-on. The
    /// interface's shader tests the same (ui/src/viewport/silhouettes.ts).
    /// </summary>
    public static bool Outline(Vec3 na, Vec3 nb, Vec3 look) => (Vec3.Dot(na, look) < 0) != (Vec3.Dot(nb, look) < 0);
}
