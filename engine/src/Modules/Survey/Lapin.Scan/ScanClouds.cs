using System.Runtime.CompilerServices;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;
using Lapin.PointClouds;

namespace Lapin.Scan;

/// <summary>
/// The scan's points near an element, from the linked clouds' octrees (docs/plan-scan-to-bim.md, S0): the box round the
/// element grown by the search radius, taken back into each cloud's file through its link's placement (unit, calibration,
/// map, turn, offset), every node whose cube meets it read at full density, each point placed in the project and kept when it
/// is in the box and in the link's crop. Work is capped: past <see cref="MaxRead"/> points in the nodes reached, one point
/// in k is read, evenly, and a note says so. Apart from the module, so that nothing of Lapin.PointClouds is touched in a project
/// without clouds (the browser's engine downloads that assembly the first time it is needed).
/// </summary>
static class ScanClouds
{
    /// <summary>The most points read from the nodes reached, all clouds together.</summary>
    public const long MaxRead = 4_000_000;

    public sealed class Gathered
    {
        /// <summary>x y z a point, relative to the surface's origin.</summary>
        public float[] Xyz = [];
        public int Count;
        public readonly List<string> Links = [];
        public readonly List<string> Notes = [];
    }

    /// <summary>The points of <paramref name="links"/> (ready ones) in the box <paramref name="min"/>–<paramref name="max"/> (the project's), relative to <paramref name="origin"/>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static Gathered Gather(IQueryContext q, IReadOnlyList<Entity> links, Vec3 origin, Vec3 min, Vec3 max)
    {
        var o = new Gathered();
        var reach = new List<(Entity Link, PointStore Store, double[] T, List<PointStore.Node> Nodes)>();
        long total = 0;
        foreach (var link in links)
        {
            var status = PointCloudLinks.Status(link, q.Deliveries);
            var state = (string?)status["state"];
            if (state != "ready" || PointCloudLinks.StoreOf(link) is not { } store)
            {
                o.Notes.Add(state == "indexing"
                    ? $"{link.Name} is still being indexed ({Math.Round(100 * (Json.Number(status["done"]) ?? 0))} %): measured without it."
                    : $"{link.Name} cannot be read: {(string?)status["error"] ?? state}.");
                continue;
            }
            var t = PointCloudLinks.TransformOf(q.Model, link);
            double[] inv;
            try { inv = PointCloudLinks.Invert(t); }
            catch (CommandException) { continue; }
            // The box in the file: round the project box's corners taken back through the placement.
            var fb = PointCloudLinks.BoxOf(inv, min.X, min.Y, min.Z, max.X, max.Y, max.Z);
            if (PointCloudLinks.CropOf(link)?.Box() is { } cb)
            {
                // Outside its crop altogether: nothing of it counts here.
                if (cb[0] > max.X || cb[3] < min.X || cb[1] > max.Y || cb[4] < min.Y || cb[2] > max.Z || cb[5] < min.Z) { o.Links.Add(link.Id); continue; }
            }
            var nodes = new List<PointStore.Node>();
            foreach (var n in store.Nodes)
            {
                if (n.Count == 0) continue;
                var (x, y, z, e) = store.CubeOf(n.Name);
                if (x > fb[3] || x + e < fb[0] || y > fb[4] || y + e < fb[1] || z > fb[5] || z + e < fb[2]) continue;
                nodes.Add(n);
                total += n.Count;
            }
            o.Links.Add(link.Id);
            reach.Add((link, store, t, nodes));
        }
        var step = total > MaxRead ? (int)Math.Ceiling((double)total / MaxRead) : 1;
        if (step > 1) o.Notes.Add($"{total:N0} scanned points lie round the element: one in {step} was read.");
        var xyz = new List<float>();
        long seen = 0;
        foreach (var (link, store, t, nodes) in reach)
        {
            var crop = PointCloudLinks.CropOf(link);
            foreach (var n in nodes)
            {
                PointStore.NodePoints p;
                try { p = store.Read(n.Name); }
                catch (Exception e) when (e is IOException or PointCloudException) { o.Notes.Add($"{link.Name}: a tile could not be read ({e.Message})."); continue; }
                for (var i = 0; i < p.Count; i++, seen++)
                {
                    if (step > 1 && seen % step != 0) continue;
                    var (x, y, z) = PointCloudLinks.Apply(t, p.X(i), p.Y(i), p.Z(i));
                    if (x < min.X || x > max.X || y < min.Y || y > max.Y || z < min.Z || z > max.Z) continue;
                    if (crop != null && !crop.Inside(x, y, z)) continue;
                    xyz.Add((float)(x - origin.X)); xyz.Add((float)(y - origin.Y)); xyz.Add((float)(z - origin.Z));
                }
            }
        }
        o.Xyz = [.. xyz];
        o.Count = o.Xyz.Length / 3;
        return o;
    }
}
