using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Lapin.Geometry;

namespace Lapin.Architecture.Shell;

/// <summary>
/// The shell's source solid before it is cut (decision 3785; docs/plan-shell-volume.md §2.2): the bodies the shell's part builds,
/// by the same code that builds the part (<see cref="ShellModel.Source"/>, its curves by <c>Chords</c>), as triangles with their
/// edges for the 3D view of edit mode. <c>readShell</c> carries only its <see cref="Key"/>, a hash of the solids' geometry, so the
/// window asks for the mesh (<c>architecture.shellBody</c>) only when the source has changed: a value set, the part's sketch
/// edited in the Parts editor, the project's Top moved.
/// </summary>
public static class ShellBody
{
    /// <summary>A short hash of the solids' vertices and faces (null when there are none): the same body, the same key.</summary>
    public static string? Key(IReadOnlyList<Solid> bodies)
    {
        if (bodies.Count == 0) return null;
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var b = new byte[8];
        void Long(long v) { BitConverter.TryWriteBytes(b, v); h.AppendData(b); }
        foreach (var s in bodies)
        {
            Long(s.Vertices.Length);
            // Rounded to a tenth of a millimetre: the same body read twice gives the same key.
            foreach (var v in s.Vertices) { Long((long)Math.Round(v.X * 1e4)); Long((long)Math.Round(v.Y * 1e4)); Long((long)Math.Round(v.Z * 1e4)); }
            Long(s.Faces.Length);
            foreach (var f in s.Faces)
            {
                Long(f.Outer.Length);
                foreach (var i in f.Outer) Long(i);
                foreach (var hole in f.Holes) { Long(-hole.Length); foreach (var i in hole) Long(i); }
            }
        }
        return Convert.ToHexString(h.GetHashAndReset())[..16].ToLowerInvariant();
    }

    /// <summary>
    /// The body as the window draws it: <c>{ok, key, volume, bodies: [{positions, indices, edges, volume}]}</c>, positions and
    /// edges in metres in the project's frame (edges <c>[x1, y1, z1, x2, y2, z2, …]</c>, the folds and open edges only).
    /// </summary>
    public static JsonObject Json(IReadOnlyList<Solid> bodies)
    {
        var list = new JsonArray();
        var total = 0.0;
        foreach (var s in bodies)
        {
            var mesh = Tessellator.Tessellate(s);
            var vol = Measure.Volume(s);
            total += vol;
            list.Add((JsonNode)new JsonObject
            {
                ["positions"] = Floats(mesh.Positions),
                ["indices"] = new JsonArray([.. mesh.Indices.Select(i => (JsonNode)i)]),
                ["edges"] = Floats(mesh.Edges),
                ["volume"] = Math.Round(vol, 6),
            });
        }
        return new JsonObject { ["ok"] = bodies.Count > 0, ["key"] = Key(bodies), ["volume"] = Math.Round(total, 6), ["bodies"] = list };
    }

    static JsonArray Floats(float[] xs) => new([.. xs.Select(x => (JsonNode)Math.Round((double)x, 5))]);
}
