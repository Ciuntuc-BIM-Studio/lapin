namespace Lapin.Geometry;

/// <summary>
/// A solid swept straight up (or down) to a level: every point of it carried vertically to that level, as Archicad's subtraction
/// with upward or downward extrusion takes its operator (GitHub #130, decision 1371). The sweep is the solid with, under each of
/// its faces that looks down (over each that looks up, swept down), the prism from that face to the level: any vertical line
/// through the solid enters it through a downward face, so those prisms and the solid cover the whole sweep.
/// </summary>
public static class SolidSweep
{
    /// <summary>
    /// <paramref name="s"/> swept up to <paramref name="level"/> when the level is over it, down when under it (at least a metre past
    /// its own top or bottom); null when the union fails or nothing faces that way.
    /// </summary>
    public static Solid? Vertical(Solid s, double level, ISolidBooleans booleans)
    {
        if (s.Vertices.Length == 0) return null;
        var top = s.Vertices.Max(v => v.Z);
        var bottom = s.Vertices.Min(v => v.Z);
        var up = level > (top + bottom) / 2;
        level = up ? Math.Max(level, top + 1) : Math.Min(level, bottom - 1);
        var prisms = new List<Solid> { s };
        foreach (var f in s.Faces)
        {
            // The faces the sweep leaves from: looking down when it goes up, up when it goes down; walls add nothing.
            if (up ? f.Normal.Z > -1e-6 : f.Normal.Z < 1e-6) continue;
            if (Prism(s, f, level) is { } p) prisms.Add(p);
        }
        if (prisms.Count == 1) return null;
        return booleans.Union(prisms, s.Tag);
    }

    /// <summary>The prism from face <paramref name="f"/> of <paramref name="s"/> straight to <paramref name="level"/>.</summary>
    static Solid? Prism(Solid s, Face f, double level)
    {
        var loops = new List<int[]> { f.Outer };
        loops.AddRange(f.Holes);
        var verts = new List<Vec3>();
        var near = new List<int[]>();
        var far = new List<int[]>();
        foreach (var loop in loops)
        {
            var a = new int[loop.Length];
            var b = new int[loop.Length];
            for (var i = 0; i < loop.Length; i++)
            {
                var p = s.Vertices[loop[i]];
                a[i] = verts.Count; verts.Add(p);
                b[i] = verts.Count; verts.Add(new Vec3(p.X, p.Y, level));
            }
            near.Add(a);
            far.Add(b);
        }
        var faces = new List<FaceInput>
        {
            // The face itself, looking the way it looked; its copy at the level, looking up or down, away from it.
            new(near[0], [.. near.Skip(1)], f.Normal),
            new(far[0], [.. far.Skip(1)], new Vec3(0, 0, f.Normal.Z > 0 ? -1 : 1)),
        };
        for (var k = 0; k < loops.Count; k++)
        {
            var loop = loops[k];
            for (var i = 0; i < loop.Length; i++)
            {
                var j = (i + 1) % loop.Length;
                var e = s.Vertices[loop[j]] - s.Vertices[loop[i]];
                // Out of the face's material: to the right of its edge seen along its normal (a hole's edges run the other way).
                var outward = Vec3.Cross(e, f.Normal);
                var horizontal = new Vec3(outward.X, outward.Y, 0);
                if (horizontal.Length < 1e-12) continue;
                faces.Add(new FaceInput([near[k][i], near[k][j], far[k][j], far[k][i]], null, horizontal));
            }
        }
        var prism = SolidBuilder.Make(verts, faces, s.Tag);
        return prism.Faces.Length >= 4 ? prism : null;
    }
}
