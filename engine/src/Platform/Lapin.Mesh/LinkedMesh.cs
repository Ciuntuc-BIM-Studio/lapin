using Lapin.Geometry;
using Lapin.Platform;

namespace Lapin.Mesh;

/// <summary>
/// A separate link's 3D as a scene of its own, for a presenter that shows a federated model (Lapin Render, decision 4907;
/// docs/plan-federation-chunks.md): the source's elements exported from its internal origin, then placed as the link stands
/// (<see cref="LinkedModels.Placement"/>: mirrored, turned, moved, raised) and moved to the host export's origin, so they sit
/// on the host's model whatever origin the host is exported from. Its elements keep their GlobalIds behind the link's id
/// (<see cref="LinkedModels.KeyOf"/>: the same source linked twice gives two sets of ids), its storeys are named after the
/// link, and its root after the link (USD's root prim, so a scene layered over the host's names nothing twice). Nothing is
/// stored: the source's own build is read, its arrays copied before they are moved.
/// </summary>
public static class LinkedMesh
{
    /// <summary>The scene placed: a new scene, the source's arrays left as they were.</summary>
    public static MeshScene Place(MeshScene scene, LinkedModels.Placement at, (double X, double Y, double Z) hostOrigin, (double X, double Y, double Z) hostRoot, string linkId, string linkName)
    {
        var m = at.Matrix();
        var (ox, oy, oz) = hostOrigin;
        var flip = at.Mirrored;
        float[] Points(float[] p, bool points)
        {
            var o = new float[p.Length];
            for (var i = 0; i + 2 < p.Length; i += 3)
            {
                double x = p[i], y = p[i + 1], z = p[i + 2];
                var nx = m[0] * x + m[3] * y + m[6] * z;
                var ny = m[1] * x + m[4] * y + m[7] * z;
                var nz = m[2] * x + m[5] * y + m[8] * z;
                if (points) { nx += m[9] - ox; ny += m[10] - oy; nz += m[11] - oz; }
                o[i] = (float)nx; o[i + 1] = (float)ny; o[i + 2] = (float)nz;
            }
            return o;
        }
        Vec3 Point(Vec3 p) { var q = at.Map(p); return new Vec3(q.X - ox, q.Y - oy, q.Z - oz); }
        Vec3 Dir(Vec3 d) => new(m[0] * d.X + m[3] * d.Y + m[6] * d.Z, m[1] * d.X + m[4] * d.Y + m[7] * d.Z, m[2] * d.X + m[5] * d.Y + m[8] * d.Z);
        // A mirror turns the triangles inside out: their order reversed so their faces still look out.
        int[] Indices(int[] ix)
        {
            if (!flip) return ix;
            var o = (int[])ix.Clone();
            for (var i = 0; i + 2 < o.Length; i += 3) (o[i + 1], o[i + 2]) = (o[i + 2], o[i + 1]);
            return o;
        }
        MeshElement Element(MeshElement e) => e with
        {
            GlobalId = LinkedModels.KeyOf(linkId, e.GlobalId),
            Parts = [.. e.Parts.Select(p => p with { Positions = Points(p.Positions, true), Normals = Points(p.Normals, false), Indices = Indices(p.Indices) })],
            Edges = Points(e.Edges, true),
            Children = e.Children?.Select(Element).ToList(),
            Plants = e.Plants?.Select(pl =>
            {
                var q = Point(new Vec3(pl.X, pl.Y, pl.Z));
                return pl with { X = q.X, Y = q.Y, Z = q.Z, Turn = (flip ? Math.PI - pl.Turn : pl.Turn) + at.Degrees * Math.PI / 180 };
            }).ToList(),
        };
        var groups = scene.Groups.Select(g => g with
        {
            GlobalId = LinkedModels.KeyOf(linkId, g.GlobalId), Name = $"{linkName} · {g.Name}", Elevation = g.Elevation + at.Z,
            Elements = [.. g.Elements.Select(Element)],
        }).ToList();
        return scene with
        {
            Project = "Link " + linkName, Groups = groups, RootOffset = hostRoot, Origin = hostOrigin,
            Clouds = [.. scene.Clouds.Select(c => c with { Positions = Points(c.Positions, true) })],
            Lights = [.. scene.Lights.Select(l => l with { ElementId = l.ElementId.Length == 0 ? "" : LinkedModels.KeyOf(linkId, l.ElementId), Position = Point(l.Position), Aim = Dir(l.Aim), Across = Dir(l.Across) })],
            // The source's saved views are its own: the host's cameras are the ones a presenter starts from.
            Cameras = [],
        };
    }
}
