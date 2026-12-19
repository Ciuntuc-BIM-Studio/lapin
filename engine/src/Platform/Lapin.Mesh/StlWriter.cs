using System.Buffers.Binary;
using System.Text;
using Lapin.Geometry;

namespace Lapin.Mesh;

/// <summary>
/// Binary STL writer (millimetres, Z-up, as CNC/CAM and 3D-printing tools expect).
/// Written directly after the public binary STL specification: 80-byte header, uint32 triangle count,
/// then 50 bytes per triangle (normal float3, v0 float3, v1 float3, v2 float3, uint16 attribute = 0).
/// </summary>
public static class StlWriter
{
    const float MetresToMm = 1000f;

    /// <summary>Export a <see cref="MeshScene"/> as a single binary STL file (millimetres, Z-up).</summary>
    public static byte[] Write(MeshScene scene)
    {
        var tris = new List<(float Ax, float Ay, float Az, float Bx, float By, float Bz, float Cx, float Cy, float Cz)>();
        foreach (var g in scene.Groups)
            foreach (var e in g.Elements.SelectMany(x => x.Flatten()))
                foreach (var p in e.Parts)
                {
                    var pos = p.Positions;
                    var idx = p.Indices;
                    for (var t = 0; t + 2 < idx.Length; t += 3)
                    {
                        var ia = idx[t] * 3;
                        var ib = idx[t + 1] * 3;
                        var ic = idx[t + 2] * 3;
                        if (ia + 2 >= pos.Length || ib + 2 >= pos.Length || ic + 2 >= pos.Length) continue;
                        tris.Add((
                            pos[ia] * MetresToMm, pos[ia + 1] * MetresToMm, pos[ia + 2] * MetresToMm,
                            pos[ib] * MetresToMm, pos[ib + 1] * MetresToMm, pos[ib + 2] * MetresToMm,
                            pos[ic] * MetresToMm, pos[ic + 1] * MetresToMm, pos[ic + 2] * MetresToMm));
                    }
                }
        return Encode($"Lapin binary STL (mm, Z-up): {scene.Project}", tris);
    }

    /// <summary>
    /// Export one or more solids (in metres) as binary STL in millimetres, Z-up.
    /// <paramref name="origin"/>: <c>"corner"</c> places the bounding box min at (0,0,0); <c>"centre"</c> centres X/Y at 0 and puts min Z at 0; <c>"keep"</c> leaves coordinates as given.
    /// </summary>
    public static byte[] FromSolids(IEnumerable<Solid> solids, string origin = "corner", string header = "Lapin CNC binary STL (mm, Z-up)")
    {
        var list = solids as IReadOnlyList<Solid> ?? solids.ToList();
        var shift = Vec3.Zero;
        if (origin is "corner" or "centre" && Measure.Bounds(list) is { } bounds)
        {
            shift = origin == "centre"
                ? new Vec3(-0.5 * (bounds.Min.X + bounds.Max.X), -0.5 * (bounds.Min.Y + bounds.Max.Y), -bounds.Min.Z)
                : new Vec3(-bounds.Min.X, -bounds.Min.Y, -bounds.Min.Z);
        }

        var tris = new List<(float Ax, float Ay, float Az, float Bx, float By, float Bz, float Cx, float Cy, float Cz)>();
        foreach (var s in list)
            foreach (var (ia, ib, ic) in Measure.Triangles(s))
            {
                var a = s.Vertices[ia] + shift;
                var b = s.Vertices[ib] + shift;
                var c = s.Vertices[ic] + shift;
                tris.Add((
                    (float)(a.X * 1000.0), (float)(a.Y * 1000.0), (float)(a.Z * 1000.0),
                    (float)(b.X * 1000.0), (float)(b.Y * 1000.0), (float)(b.Z * 1000.0),
                    (float)(c.X * 1000.0), (float)(c.Y * 1000.0), (float)(c.Z * 1000.0)));
            }
        return Encode(header, tris);
    }

    static byte[] Encode(string header, List<(float Ax, float Ay, float Az, float Bx, float By, float Bz, float Cx, float Cy, float Cz)> tris)
    {
        var bytes = new byte[84 + tris.Count * 50];
        var hdr = Encoding.ASCII.GetBytes(header);
        // Binary STL readers reject files starting with "solid ", so ensure it never begins with that prefix.
        Array.Copy(hdr, 0, bytes, 0, Math.Min(80, hdr.Length));
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(80, 4), (uint)tris.Count);

        var off = 84;
        foreach (var t in tris)
        {
            float ux = t.Bx - t.Ax, uy = t.By - t.Ay, uz = t.Bz - t.Az;
            float vx = t.Cx - t.Ax, vy = t.Cy - t.Ay, vz = t.Cz - t.Az;
            float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
            var len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len > 1e-12f) { nx /= len; ny /= len; nz /= len; } else { nx = ny = nz = 0f; }

            WriteVec3(bytes, ref off, nx, ny, nz);
            WriteVec3(bytes, ref off, t.Ax, t.Ay, t.Az);
            WriteVec3(bytes, ref off, t.Bx, t.By, t.Bz);
            WriteVec3(bytes, ref off, t.Cx, t.Cy, t.Cz);
            BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(off, 2), 0);
            off += 2;
        }
        return bytes;
    }

    static void WriteVec3(byte[] buf, ref int off, float x, float y, float z)
    {
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off, 4), x); off += 4;
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off, 4), y); off += 4;
        BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off, 4), z); off += 4;
    }
}
