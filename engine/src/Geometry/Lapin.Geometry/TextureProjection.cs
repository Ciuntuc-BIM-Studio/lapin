namespace Lapin.Geometry;

/// <summary>How a texture is laid on a body (GitHub #265, decision 3935): box (today's), flat, cylinder or sphere.</summary>
public enum UvProjection { Box, Flat, Cylinder, Sphere }

/// <summary>
/// A texture's mapping on one part (GitHub #265, #266, decision 3935): its <see cref="Projection"/>, its turn (degrees,
/// counter-clockwise on the faces) and where it starts.
/// <list type="bullet">
/// <item><see cref="Origin"/>: the point where the texture's (0, 0) lies, in model coordinates; null: the model's origin for box and
/// flat (today's), and for a cylinder or a sphere the angle 0 (+X) and the height 0.</item>
/// <item><see cref="Along"/>: the horizontal direction a flat projection runs along (a wall's axis); null: across the direction most of
/// the part's area faces.</item>
/// <item><see cref="Centre"/>: a cylinder's axis (vertical, through it) or a sphere's centre; null: the middle of the part's bounds (a
/// cylinder's at its plan middle).</item>
/// </list>
/// </summary>
public sealed record UvMapping(UvProjection Projection, double Rotation = 0, Vec3? Origin = null, Vec3? Along = null, Vec3? Centre = null)
{
    /// <summary>Today's mapping (the box, turned by the material's rotation, from the model's origin).</summary>
    public bool IsBox => Projection == UvProjection.Box && Origin == null;
}

/// <summary>A mesh with its texture coordinates (metres, before a texture's size divides them): the same vertices, and for a cylinder or a sphere those of the triangles across the seam again.</summary>
public sealed record UvMesh(float[] Positions, float[] Normals, int[] Indices, float[] Uv);

/// <summary>
/// The one place a texture's coordinates are worked out (GitHub #265, decision 3935), for the 3D view (sent with a part whose mapping is
/// not today's box) and for every mesh export (GLB, USDZ, DAE, FBX, OBJ). Coordinates are metres on the faces; a texture of w × h metres
/// divides them. v grows upwards.
/// <list type="bullet">
/// <item>Box: the face's dominant axis drops out (on a roof or floor u = x, v = y; on a face along X u = x, v = z; along Y u = y, v = z), as before.</item>
/// <item>Flat: one plane for the whole part: on a part that mostly faces up (a slab) u = x, v = y; otherwise u along the face
/// (<see cref="UvMapping.Along"/>, else across the direction most of its area faces) and v = z; its ends and top stretch.</item>
/// <item>Cylinder: about a vertical axis: u is the angle round it times the vertex's distance from it (so true metres on each face of a
/// curved wall), v = z; faces turned up or down within 45° are laid flat (u = x, v = y).</item>
/// <item>Sphere: u the angle round the centre times the distance, v the latitude times the distance.</item>
/// </list>
/// Then the origin is taken off (for a cylinder and a sphere the origin's angle and height) and the coordinates are turned.
/// </summary>
public static class TextureProjection
{
    /// <summary>Box coordinates as the exports always laid them (<see cref="Map"/> with today's box).</summary>
    public static float[] Box(float[] positions, float[] normals, double rotation = 0) =>
        Map(positions, normals, [], new UvMapping(UvProjection.Box, rotation)).Uv;

    /// <summary>The mesh's texture coordinates by <paramref name="map"/>; a cylinder's or sphere's seam splits the vertices it crosses.</summary>
    public static UvMesh Map(float[] positions, float[] normals, int[] indices, UvMapping map)
    {
        var n = positions.Length / 3;
        var uv = new double[n * 2];
        var o = map.Origin ?? Vec3.Zero;
        switch (map.Projection)
        {
            case UvProjection.Flat:
                Flat(positions, indices, map, o, uv);
                break;
            case UvProjection.Cylinder:
            case UvProjection.Sphere:
                var (m, raw) = Round(positions, normals, indices, map);
                return Turned(m, map.Rotation, raw);
            default:
                for (var i = 0; i < n; i++)
                {
                    double x = positions[i * 3] - o.X, y = positions[i * 3 + 1] - o.Y, z = positions[i * 3 + 2] - o.Z;
                    double ax = Math.Abs(normals.Length > i * 3 + 2 ? normals[i * 3] : 0), ay = Math.Abs(normals.Length > i * 3 + 2 ? normals[i * 3 + 1] : 0), az = Math.Abs(normals.Length > i * 3 + 2 ? normals[i * 3 + 2] : 1);
                    (uv[i * 2], uv[i * 2 + 1]) = az >= ax && az >= ay ? (x, y) : ax >= ay ? (y, z) : (x, z);
                }
                break;
        }
        return Turned(new UvMesh(positions, normals, indices, []), map.Rotation, uv);
    }

    static UvMesh Turned(UvMesh m, double rotation, double[] src)
    {
        var (c, s) = (Math.Cos(rotation * Math.PI / 180), Math.Sin(rotation * Math.PI / 180));
        var o = new float[src.Length];
        for (var i = 0; i + 1 < src.Length; i += 2)
        {
            var (u, v) = rotation == 0 ? (src[i], src[i + 1]) : (src[i] * c + src[i + 1] * s, -src[i] * s + src[i + 1] * c);
            o[i] = (float)u;
            o[i + 1] = (float)v;
        }
        return m with { Uv = o };
    }

    static void Flat(float[] p, int[] indices, UvMapping map, Vec3 o, double[] uv)
    {
        var n = p.Length / 3;
        Vec3 h;
        if (map.Along is { } along && Math.Abs(along.X) + Math.Abs(along.Y) > 1e-9)
            h = Unit(new Vec3(along.X, along.Y, 0));
        else
        {
            var d = Facing(p, indices);
            if (Math.Abs(d.Z) >= Math.Sqrt(0.5))
            {
                for (var i = 0; i < n; i++) { uv[i * 2] = p[i * 3] - o.X; uv[i * 2 + 1] = p[i * 3 + 1] - o.Y; }
                return;
            }
            h = Unit(new Vec3(-d.Y, d.X, 0));
            // The same way whichever face is seen: along +X, else along +Y (as a box lays a face along X or Y).
            if (h.X < -1e-9 || Math.Abs(h.X) <= 1e-9 && h.Y < 0) h = new Vec3(-h.X, -h.Y, 0);
        }
        for (var i = 0; i < n; i++)
        {
            double x = p[i * 3] - o.X, y = p[i * 3 + 1] - o.Y, z = p[i * 3 + 2] - o.Z;
            uv[i * 2] = x * h.X + y * h.Y;
            uv[i * 2 + 1] = z;
        }
    }

    /// <summary>The direction most of a mesh's area faces (either way: its largest component positive), from its triangles; up when it has none.</summary>
    public static Vec3 Facing(float[] p, int[] indices)
    {
        var area = new Dictionary<(int, int, int), (double A, Vec3 N)>();
        for (var t = 0; t + 2 < indices.Length; t += 3)
        {
            Vec3 V(int i) => new(p[i * 3], p[i * 3 + 1], p[i * 3 + 2]);
            var (a, b, c) = (V(indices[t]), V(indices[t + 1]), V(indices[t + 2]));
            var (e1, e2) = (b - a, c - a);
            var cr = new Vec3(e1.Y * e2.Z - e1.Z * e2.Y, e1.Z * e2.X - e1.X * e2.Z, e1.X * e2.Y - e1.Y * e2.X);
            var len = Math.Sqrt(cr.X * cr.X + cr.Y * cr.Y + cr.Z * cr.Z);
            if (len < 1e-12) continue;
            var u = cr * (1 / len);
            // Either way is one direction: the largest component positive.
            var big = Math.Abs(u.X) >= Math.Abs(u.Y) && Math.Abs(u.X) >= Math.Abs(u.Z) ? u.X : Math.Abs(u.Y) >= Math.Abs(u.Z) ? u.Y : u.Z;
            if (big < 0) u = u * -1;
            var key = ((int)Math.Round(u.X * 100), (int)Math.Round(u.Y * 100), (int)Math.Round(u.Z * 100));
            area[key] = area.TryGetValue(key, out var k) ? (k.A + len / 2, k.N) : (len / 2, u);
        }
        return area.Count == 0 ? Vec3.UnitZ : area.Values.MaxBy(x => x.A).N;
    }

    static (UvMesh Mesh, double[] Uv) Round(float[] p, float[] nrm, int[] indices, UvMapping map)
    {
        var n = p.Length / 3;
        var sphere = map.Projection == UvProjection.Sphere;
        var c = map.Centre ?? Middle(p, sphere);
        // The origin's angle (and a sphere's latitude, a cylinder's height) is where the texture starts.
        double a0 = 0, l0 = 0, z0 = 0;
        if (map.Origin is { } o)
        {
            var d = o - c;
            a0 = Math.Atan2(d.Y, d.X);
            l0 = Math.Atan2(d.Z, Math.Sqrt(d.X * d.X + d.Y * d.Y));
            z0 = o.Z;
        }
        var flatO = map.Origin ?? Vec3.Zero;
        var theta = new double[n];
        var r = new double[n];
        var side = new bool[n];
        var uv = new List<double>(n * 2 + 16);
        for (var i = 0; i < n; i++)
        {
            double x = p[i * 3], y = p[i * 3 + 1], z = p[i * 3 + 2];
            double dx = x - c.X, dy = y - c.Y, dz = z - c.Z;
            var nz = nrm.Length > i * 3 + 2 ? nrm[i * 3 + 2] : 0;
            if (!sphere && Math.Abs(nz) >= Math.Sqrt(0.5))
            {
                // A cylinder's cap: laid flat, from the origin (or the model's).
                uv.Add(x - flatO.X); uv.Add(y - flatO.Y);
                continue;
            }
            side[i] = true;
            var a = Math.Atan2(dy, dx) - a0;
            a -= 2 * Math.PI * Math.Floor((a + Math.PI) / (2 * Math.PI));
            theta[i] = a;
            var flat = Math.Sqrt(dx * dx + dy * dy);
            var rr = sphere ? Math.Sqrt(flat * flat + dz * dz) : flat;
            r[i] = rr;
            uv.Add(a * rr);
            uv.Add(sphere ? (Math.Atan2(dz, flat) - l0) * rr : z - z0);
        }
        // A triangle across the seam (its side corners more than half a turn apart): its corners below the seam taken again, a turn on.
        var pos = new List<float>(p);
        var nor = new List<float>(nrm);
        var ix = (int[])indices.Clone();
        var again = new Dictionary<int, int>();
        for (var t = 0; t + 2 < ix.Length; t += 3)
        {
            double lo = double.MaxValue, hi = double.MinValue;
            for (var k = 0; k < 3; k++) if (side[ix[t + k]]) { lo = Math.Min(lo, theta[ix[t + k]]); hi = Math.Max(hi, theta[ix[t + k]]); }
            if (hi - lo <= Math.PI) continue;
            for (var k = 0; k < 3; k++)
            {
                var v = ix[t + k];
                if (!side[v] || theta[v] >= 0) continue;
                if (!again.TryGetValue(v, out var w))
                {
                    w = pos.Count / 3;
                    pos.AddRange([p[v * 3], p[v * 3 + 1], p[v * 3 + 2]]);
                    if (nrm.Length >= (v + 1) * 3) nor.AddRange([nrm[v * 3], nrm[v * 3 + 1], nrm[v * 3 + 2]]);
                    uv.Add((theta[v] + 2 * Math.PI) * r[v]);
                    uv.Add(uv[v * 2 + 1]);
                    again[v] = w;
                }
                ix[t + k] = w;
            }
        }
        var mesh = again.Count == 0 ? new UvMesh(p, nrm, indices, []) : new UvMesh([.. pos], [.. nor], ix, []);
        return (mesh, [.. uv]);
    }

    /// <summary>The middle of a mesh's bounds (a cylinder's at height 0: its axis is vertical).</summary>
    static Vec3 Middle(float[] p, bool sphere)
    {
        if (p.Length < 3) return Vec3.Zero;
        double[] lo = [p[0], p[1], p[2]], hi = [p[0], p[1], p[2]];
        for (var i = 3; i + 2 < p.Length; i += 3)
            for (var k = 0; k < 3; k++) { lo[k] = Math.Min(lo[k], p[i + k]); hi[k] = Math.Max(hi[k], p[i + k]); }
        return new Vec3((lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, sphere ? (lo[2] + hi[2]) / 2 : 0);
    }

    static Vec3 Unit(Vec3 v) { var l = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z); return l < 1e-12 ? new Vec3(1, 0, 0) : v * (1 / l); }
}
