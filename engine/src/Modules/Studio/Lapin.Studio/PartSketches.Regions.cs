using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A body drawn from regions of its sketch (docs/plan-sketch-regions-parts.md §1, stage R2): <c>regions: [{at: [u, v], ids: [shape
/// ids]}…]</c>, each a point inside a region of the sketch's lines and the shapes bounding it when it was picked. Built, each region
/// is found again: the one round its point when the same shapes bound it, else the one those shapes bound (a dimension changed moved
/// the lines past the point), the nearest when several do; the regions are then merged (<see cref="SketchRegions.Merge"/>): touching
/// ones one outline, an island left out a hole. A region no longer found is lost: the body is not built and the part says so in its
/// Problems, never a silent change.
/// </summary>
public static partial class PartSketches
{
    /// <summary>Whether a body is drawn from regions of its sketch.</summary>
    internal static bool FromRegions(JsonObject body) => body["regions"] is JsonArray { Count: > 0 };

    /// <summary>A sketch's shapes as segments, each with the shape it lies on.</summary>
    internal static List<(Vec2 A, Vec2 B, string Id)> RegionSegments(IReadOnlyList<(string Id, Shape Shape)> shapes)
    {
        var o = new List<(Vec2, Vec2, string)>();
        foreach (var (id, s) in shapes)
            foreach (var run in Drafts.Flatten(s))
                for (var i = 0; i + 1 < run.Count; i++) o.Add((run[i], run[i + 1], id));
        return o;
    }

    /// <summary>
    /// The shapes a region's outline runs along, each with the side of it the region lies on (<c>p3:L</c>, <c>p3:R</c>, as the shape
    /// runs): two halves of a rectangle split by a line are bounded by the same shapes, on either side of the line.
    /// </summary>
    internal static SortedSet<string> Bounding(IReadOnlyList<Vec2> ring, IReadOnlyList<(Vec2 A, Vec2 B, string Id)> segs)
    {
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        var ccw = Polygon2.SignedArea(ring) >= 0;
        for (var i = 0; i < ring.Count; i++)
        {
            var (p, q) = (ring[i], ring[(i + 1) % ring.Count]);
            var mid = (p + q) * 0.5;
            var d = q - p;
            if (d.Length < 1e-12) continue;
            // Inside lies left of a counter-clockwise ring's edges.
            var inward = (ccw ? new Vec2(-d.Y, d.X) : new Vec2(d.Y, -d.X)) * (1 / d.Length);
            foreach (var (a, b, id) in segs)
            {
                if (Geo.NearestOnSegment(mid, a, b).Dist >= 1e-6) continue;
                var e = b - a;
                ids.Add($"{id}:{(e.X * inward.Y - e.Y * inward.X > 0 ? "L" : "R")}");
                break;
            }
        }
        return ids;
    }

    /// <summary>The region round a point of a sketch, and the shapes bounding it; null when no closed region holds it.</summary>
    internal static (List<Vec2> Outer, List<List<Vec2>> Holes, SortedSet<string> Ids)? RegionOf(IReadOnlyList<(string Id, Shape Shape)> shapes, Vec2 at)
    {
        var segs = RegionSegments(shapes);
        if (segs.Count == 0 || StudioModule.RegionIn([.. segs.Select(s => (s.A, s.B))], at) is not var (outer, holes)) return null;
        return (outer, holes, Bounding(outer, segs));
    }

    /// <summary>
    /// The profiles of a body drawn from regions: each region found again (by its point, or by the shapes round it), merged. Throws
    /// naming the region lost.
    /// </summary>
    internal static List<(List<Vec2> Outer, List<List<Vec2>> Holes)> RegionOutlines(IReadOnlyList<(string Id, Shape Shape)> shapes, JsonObject body, string what)
    {
        var segs = RegionSegments(shapes);
        var plain = segs.Select(s => (s.A, s.B)).ToList();
        List<List<Vec2>>? all = null;
        var picked = new List<SketchRegions.Picked>();
        var k = 0;
        foreach (var r in (body["regions"] as JsonArray ?? []).OfType<JsonObject>())
        {
            k++;
            if (r["at"] is not JsonArray { Count: 2 } at || Json.Number(at[0]) is not { } u || Json.Number(at[1]) is not { } v)
                throw new CommandException($"{what}: its region {k} has no point.");
            var ids = new SortedSet<string>((r["ids"] as JsonArray ?? []).Select(x => (string?)x).OfType<string>(), StringComparer.Ordinal);
            var p = new Vec2(u, v);
            var here = plain.Count > 0 ? StudioModule.RegionIn(plain, p) : null;
            if (here is var (o, h) && (ids.Count == 0 || Bounding(o, segs).SetEquals(ids))) { picked.Add(new(o, [.. h])); continue; }
            // The point fell out of its region (a line moved past it): the region the same shapes bound, the nearest.
            all ??= plain.Count > 0 ? SketchRegions.Regions(plain) : [];
            var same = ids.Count == 0 ? null : all.Where(x => Bounding(x, segs).SetEquals(ids))
                .OrderBy(x => (Polygon2.InteriorPoint(x) - p).Length).FirstOrDefault();
            if (same == null || StudioModule.RegionIn(plain, Polygon2.InteriorPoint(same)) is not var (so, sh))
                throw new CommandException($"{what}: region {k} is lost, the sketch changed so it no longer exists: pick its regions again.");
            picked.Add(new(so, [.. sh]));
        }
        var profiles = SketchRegions.Merge(picked);
        if (profiles.Count == 0) throw new CommandException($"{what}: its regions make no outline.");
        return [.. profiles.Select(x => (x.Outer, x.Holes))];
    }

    /// <summary>A body's regions as kept: each point and the shapes bounding its region on the sketch.</summary>
    internal static JsonArray RegionsJson(IEnumerable<(Vec2 At, SortedSet<string> Ids)> picks) =>
        new([.. picks.Select(x => (JsonNode)new JsonObject
        {
            ["at"] = new JsonArray(Math.Round(x.At.X, 9), Math.Round(x.At.Y, 9)),
            ["ids"] = new JsonArray([.. x.Ids.Select(i => (JsonNode)i)]),
        })]);
}
