using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A drafted polyline's sides hidden one by one (in-app report #226, decision 1124): <c>hiddenEdges</c>, the indices of the sides
/// not drawn (side i runs from vertex i to the next; a closed one's last back to the first). Its fill stays whole; the view,
/// sheets, PDF and DXF draw the sides left as runs of open polylines. A vertex put in or taken out keeps the hidden sides where
/// they were (<see cref="Remap"/>).
/// </summary>
public static class DraftEdges
{
    public const string Key = "hiddenEdges";

    /// <summary>The sides of <paramref name="e"/>'s polyline it hides, those within its sides; empty for any other shape.</summary>
    public static SortedSet<int> Hidden(Entity e, Shape? s) => s is Polyline p ? Read(e.Attrs[Key], p.SideCount) : [];

    /// <summary>The indices in <paramref name="n"/> below <paramref name="sides"/>.</summary>
    public static SortedSet<int> Read(JsonNode? n, int sides) =>
        n is JsonArray a ? new(a.Select(x => Json.Number(x)).OfType<double>().Where(x => x == Math.Floor(x) && x >= 0 && x < sides).Select(x => (int)x)) : [];

    /// <summary>Written into <paramref name="attrs"/>: the sorted indices, or the key taken off when there are none.</summary>
    public static void Write(JsonObject attrs, IEnumerable<int> hidden)
    {
        var list = hidden.Distinct().Order().ToList();
        if (list.Count == 0) attrs.Remove(Key);
        else attrs[Key] = new JsonArray([.. list.Select(i => (JsonNode)i)]);
    }

    /// <summary>
    /// The runs of sides drawn: open polylines of consecutive sides not hidden, each with its arc sides; the polyline itself when
    /// none is hidden, nothing when all are. A closed one's run goes on across its first vertex.
    /// </summary>
    public static List<Polyline> VisibleRuns(Polyline p, IReadOnlySet<int> hidden)
    {
        var m = p.SideCount;
        if (hidden.Count == 0) return [p];
        var runs = new List<Polyline>();
        if (hidden.Count >= m) return runs;
        // A closed one starts just after a hidden side, so no run is cut at its first vertex.
        var start = p.Closed ? (hidden.Min() + 1) % m : 0;
        var pts = new List<Vec2>();
        var bulges = new List<double>();
        void Flush()
        {
            if (pts.Count >= 2) { bulges.Add(0); runs.Add(new Polyline([.. pts], false, [.. bulges])); }
            pts.Clear();
            bulges.Clear();
        }
        for (var k = 0; k < m; k++)
        {
            var i = (start + k) % m;
            if (hidden.Contains(i)) { Flush(); continue; }
            if (pts.Count == 0) pts.Add(p.Pts[i]);
            bulges.Add(p.BulgeOf(i));
            pts.Add(p.Pts[(i + 1) % p.Pts.Count]);
        }
        Flush();
        return runs;
    }

    static bool Near(Vec2 a, Vec2 b) => (a - b).Length < 1e-9;

    /// <summary>
    /// The hidden sides of <paramref name="old"/> on <paramref name="next"/>, the same polyline reshaped: vertices moved (the same
    /// sides), one vertex put in (the side it splits hidden on both halves), one taken out (the side its two sides merge into
    /// hidden when both were), closed or opened (the closing side added shown, or gone). Null when the change is none of these:
    /// the hidden sides are then let go.
    /// </summary>
    public static SortedSet<int>? Remap(Polyline old, Polyline next, IReadOnlySet<int> hidden)
    {
        if (hidden.Count == 0) return [];
        int n = old.Pts.Count, m = next.Pts.Count;
        if (m == n)
            return old.Closed == next.Closed || Enumerable.Range(0, n).All(i => Near(old.Pts[i], next.Pts[i]))
                ? new(hidden.Where(i => i < next.SideCount)) : null;
        if (old.Closed != next.Closed) return null;
        var closed = old.Closed;
        if (m == n + 1)
        {
            // Put in at k: next = old[..k] + x + old[k..].
            var k = 0;
            while (k < n && Near(old.Pts[k], next.Pts[k])) k++;
            for (var j = k; j < n; j++) if (!Near(old.Pts[j], next.Pts[j + 1])) return null;
            var o = new SortedSet<int>();
            foreach (var j in hidden)
            {
                if (j < k - 1) o.Add(j);
                else if (j == k - 1) { o.Add(j); o.Add(j + 1); }
                else o.Add(j + 1);
            }
            // Before the first vertex of a closed one: the closing side (old n − 1, now n) split, its other half side 0.
            if (closed && k == 0 && hidden.Contains(n - 1)) o.Add(0);
            return new(o.Where(i => i < next.SideCount));
        }
        if (m == n - 1)
        {
            // Taken out at k: next = old without old[k].
            var k = 0;
            while (k < m && Near(old.Pts[k], next.Pts[k])) k++;
            for (var j = k; j < m; j++) if (!Near(old.Pts[j + 1], next.Pts[j])) return null;
            var o = new SortedSet<int>();
            if (!closed)
            {
                // Its two sides (k − 1 and k) one now (k − 1); an end vertex takes its one side with it.
                foreach (var j in hidden)
                {
                    if (k == 0) { if (j >= 1) o.Add(j - 1); }
                    else if (k == n - 1) { if (j < n - 2) o.Add(j); }
                    else if (j < k - 1) o.Add(j);
                    else if (j > k) o.Add(j - 1);
                }
                if (k > 0 && k < n - 1 && hidden.Contains(k - 1) && hidden.Contains(k)) o.Add(k - 1);
            }
            else
            {
                var before = (k - 1 + n) % n;
                foreach (var j in hidden)
                {
                    if (j == before || j == k) continue;
                    o.Add(j > k ? j - 1 : j);
                }
                // The merged side: k − 1, or the closing side (m − 1) when the first vertex went.
                if (hidden.Contains(before) && hidden.Contains(k)) o.Add(k == 0 ? m - 1 : k - 1);
            }
            return new(o.Where(i => i < next.SideCount));
        }
        return null;
    }

    /// <summary>
    /// <paramref name="attrs"/>' shape set to <paramref name="next"/> from <paramref name="old"/>, its hidden sides carried by
    /// <see cref="Remap"/> (let go when the change is not one it follows, or the shape is no longer a polyline).
    /// </summary>
    public static void Carry(JsonObject attrs, Shape? old, Shape next)
    {
        if (attrs[Key] == null) return;
        if (old is Polyline po && next is Polyline pn && Remap(po, pn, Read(attrs[Key], po.SideCount)) is { } kept) Write(attrs, kept);
        else attrs.Remove(Key);
    }
}
