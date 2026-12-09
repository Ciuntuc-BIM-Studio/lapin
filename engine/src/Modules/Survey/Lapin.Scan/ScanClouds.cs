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
        /// <summary>r g b a point (0–255), when asked for (<see cref="Gather"/> with colours); a point of a cloud without colours is grey.</summary>
        public byte[]? Rgb;
        /// <summary>Whether every cloud read has colours of its own.</summary>
        public bool Coloured;
        public readonly List<string> Links = [];
        public readonly List<string> Notes = [];
    }

    /// <summary>The points of <paramref name="links"/> (ready ones) in the box <paramref name="min"/>–<paramref name="max"/> (the project's), relative to <paramref name="origin"/>.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static Gathered Gather(IQueryContext q, IReadOnlyList<Entity> links, Vec3 origin, Vec3 min, Vec3 max, bool colours = false)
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
        var rgb = colours ? new List<byte>() : null;
        o.Coloured = colours && reach.Count > 0 && reach.All(x => x.Store.HasColor);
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
                    if (rgb == null) continue;
                    if (store.HasColor) { rgb.Add(p.R(i)); rgb.Add(p.G(i)); rgb.Add(p.B(i)); }
                    else { rgb.Add(160); rgb.Add(160); rgb.Add(160); }
                }
            }
        }
        o.Xyz = [.. xyz];
        o.Count = o.Xyz.Length / 3;
        if (rgb != null) o.Rgb = [.. rgb];
        return o;
    }
    /// <summary>The most points read for a detection's zone, all clouds together.</summary>
    public const long MaxZoneRead = 40_000_000;

    /// <summary>
    /// The points of <paramref name="links"/> in a zone (the project's box <paramref name="min"/>–<paramref name="max"/>), for
    /// detection at <paramref name="density"/> (m): the octree read down to the level whose sampling is finer than a quarter of
    /// it (a node's points sample its cube on 128³ cells, its descendants hold the rest), so a scan far denser than the voxel is
    /// not read whole; each point placed in the project, kept when in the box and the link's crop, relative to <paramref name="origin"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static Gathered GatherZone(IQueryContext q, IReadOnlyList<Entity> links, Vec3 origin, Vec3 min, Vec3 max, double density, CancellationToken cancel = default)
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
                    ? $"{link.Name} is still being indexed ({Math.Round(100 * (Json.Number(status["done"]) ?? 0))} %): detected without it."
                    : $"{link.Name} cannot be read: {(string?)status["error"] ?? state}.");
                continue;
            }
            var t = PointCloudLinks.TransformOf(q.Model, link);
            double[] inv;
            try { inv = PointCloudLinks.Invert(t); }
            catch (CommandException) { continue; }
            // Metres a unit of the file: the placement's scale (its first column's length).
            var unit = Math.Sqrt(t[0] * t[0] + t[1] * t[1] + t[2] * t[2]);
            var fb = PointCloudLinks.BoxOf(inv, min.X, min.Y, min.Z, max.X, max.Y, max.Z);
            var nodes = new List<PointStore.Node>();
            foreach (var n in store.Nodes)
            {
                if (n.Count == 0) continue;
                var (x, y, z, e) = store.CubeOf(n.Name);
                if (x > fb[3] || x + e < fb[0] || y > fb[4] || y + e < fb[1] || z > fb[5] || z + e < fb[2]) continue;
                // Its parent's sampling already finer than a quarter of the voxel: what it adds is thinned away.
                if (n.Name.Length > 1 && 2 * e * unit / PointStore.Resolution < density / 4) continue;
                nodes.Add(n);
                total += n.Count;
            }
            o.Links.Add(link.Id);
            reach.Add((link, store, t, nodes));
        }
        var step = total > MaxZoneRead ? (int)Math.Ceiling((double)total / MaxZoneRead) : 1;
        if (step > 1) o.Notes.Add($"{total:N0} scanned points lie in the zone at that density: one in {step} was read. Detect a smaller zone for every point.");
        // Thinned as read: the first point of each voxel kept (as ScanPoints.Thin), so a dense zone never fills the memory.
        var xyz = new List<float>();
        var voxels = new HashSet<long>();
        var perVoxel = 1 / density;
        long seen = 0;
        foreach (var (link, store, t, nodes) in reach)
        {
            var crop = PointCloudLinks.CropOf(link);
            foreach (var n in nodes)
            {
                cancel.ThrowIfCancellationRequested();
                PointStore.NodePoints p;
                try { p = store.Read(n.Name); }
                catch (Exception e) when (e is IOException or PointCloudException) { o.Notes.Add($"{link.Name}: a tile could not be read ({e.Message})."); continue; }
                for (var i = 0; i < p.Count; i++, seen++)
                {
                    if (step > 1 && seen % step != 0) continue;
                    var (x, y, z) = PointCloudLinks.Apply(t, p.X(i), p.Y(i), p.Z(i));
                    if (x < min.X || x > max.X || y < min.Y || y > max.Y || z < min.Z || z > max.Z) continue;
                    if (crop != null && !crop.Inside(x, y, z)) continue;
                    float fx = (float)(x - origin.X), fy = (float)(y - origin.Y), fz = (float)(z - origin.Z);
                    if (!voxels.Add(ScanPoints.Key((long)Math.Floor(fx * perVoxel), (long)Math.Floor(fy * perVoxel), (long)Math.Floor(fz * perVoxel)))) continue;
                    xyz.Add((float)(x - origin.X)); xyz.Add((float)(y - origin.Y)); xyz.Add((float)(z - origin.Z));
                }
            }
        }
        o.Xyz = [.. xyz];
        o.Count = o.Xyz.Length / 3;
        return o;
    }
}
