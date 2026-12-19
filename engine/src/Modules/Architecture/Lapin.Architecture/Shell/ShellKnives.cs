using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>
/// A knife as read on a storey (docs/plan-shell-volume.md §2.3, decision 3670; stage 3): a vertical plane through the body, drawn
/// in plan as a line across <see cref="Dir"/> (<c>'x'</c>: a line at x = <see cref="At"/>, running along y; <c>'y'</c>: at
/// y = At, along x), from <see cref="From"/> to <see cref="To"/> along it (infinite: as far as the footprint).
/// </summary>
/// <param name="Kind"><c>axis</c> (on a grid axis), <c>offset</c> (an axis and a distance), <c>value</c> (a value the notebook gives,
/// from an axis or from 0), <c>free</c> (on the 10 cm module; Adjust may move it).</param>
/// <param name="Ref">The position as the space layout's text writes it: <c>B</c>, <c>B+1.2</c>, <c>B+hall_w</c>, <c>5.4</c>.</param>
/// <param name="Label">The reference as the plan shows it: <c>B + 1.20</c>.</param>
/// <param name="Auto">A grid axis: it cuts every storey by itself (the structure, drawn once).</param>
/// <param name="Every">On every storey (else on the storeys it lists).</param>
public sealed record ShellKnife(string Id, char Dir, double At, double From, double To, string Kind, string? Axis, double Offset, string? Value,
    string Ref, string Label, bool Auto, bool Every, string? FromKnife, string? ToKnife)
{
    /// <summary>A diagonal knife's two points (<see cref="Dir"/> <c>'d'</c>, stage 6): its line runs through them; From and To are along it from A.</summary>
    public Vec2 A { get; init; }
    public Vec2 B { get; init; }
    /// <summary>
    /// What it is placed from (decision 3848, <see cref="ShellRefs"/>): <c>ax.B</c>, another knife's id, <c>face:N</c> or
    /// <c>side:l0s2</c>; null when free (or a value from 0).
    /// </summary>
    public string? Parent { get; init; }
    /// <summary>Where its offset is measured from on this storey (the parent's line; for a value knife the axis plus the value).</summary>
    public double? ParentAt { get; init; }
    /// <summary>Its reference made by the padlock (decision 3848): Adjust holds it.</summary>
    public bool Locked { get; init; }
}

/// <summary>
/// A cell of a storey (§2.4, decision 3671): a piece of the footprint between knives, as rectangles (x1, y1, x2, y2), with its
/// area, a point inside it, and the programme entry it is assigned to (null: unassigned). Its id names the knives (or the
/// footprint's sides) on its west and south at its south-west corner, <c>B.1</c>: it stays while knives move without crossing.
/// </summary>
public sealed record ShellCell(string Id, List<(double X1, double Y1, double X2, double Y2)> Rects, double Area, Vec2 Seed, string? Space)
{
    /// <summary>A cut cell's outline and holes (stage 6: a storey with a leaning side or a diagonal knife); null for the grid's rectangles.</summary>
    public List<List<Vec2>>? Rings { get; init; }
    public bool Contains(Vec2 p) => Rings is { } rs
        ? Polygon2.Inside(rs.Select(r => r.ToArray()).ToList(), p)
        : Rects.Any(r => p.X >= r.X1 - 1e-9 && p.X <= r.X2 + 1e-9 && p.Y >= r.Y1 - 1e-9 && p.Y <= r.Y2 + 1e-9);
}

/// <summary>
/// The knives and cells of a shell (stage 3): knives kept in the spec with their references, read on each storey; the grid's axes
/// cut every storey by themselves; the footprint cut into cells. Pure: no model changes.
/// <para>A knife in the spec: <c>{id, dir: "x" | "y", axis?, offset?, value?, at?, storeys: "all" | [storeyId…], from?, to?}</c>:
/// an <c>axis</c> alone sits on it; with an <c>offset</c> (m) beside it; a <c>value</c> (a name the notebook gives, in the spec's
/// <c>inputs</c>) from the axis, or from 0 without one; else free at <c>at</c> on the 10 cm module. <c>from</c> and <c>to</c>
/// name the knives it stops at (a T: a partition that stops at the corridor), else it runs as far as the footprint.</para>
/// </summary>
public static class ShellKnives
{
    /// <summary>The id of the knife a grid axis is: <c>ax.B</c>.</summary>
    public static string AxisId(string axis) => "ax." + axis;
    /// <summary>A free knife's module (m).</summary>
    public const double Module = 0.1;
    static readonly Regex IdRx = new(@"^[A-Za-z][A-Za-z0-9_]*$");
    static readonly Regex ValueRx = new(@"^[\p{L}_][\p{L}\p{N}_]*$");

    static double R6(double v) => Math.Round(v, 6);

    /// <summary>A free position: on the 10 cm module, or to the millimetre for an exact knife.</summary>
    public static double Snap(double v, bool exact) => exact ? Math.Round(v, 3) : Math.Round(Math.Round(v / Module) * Module, 4);

    /// <summary>A knife of the spec checked: its known keys only.</summary>
    public static JsonObject Check(JsonNode? n)
    {
        if (n is not JsonObject k) throw new CommandException("A knife is {id, dir, axis?, offset?, value?, at?, storeys, from?, to?}.");
        var id = (string?)k["id"] ?? throw new CommandException("A knife has an id.");
        if (!IdRx.IsMatch(id) || id.StartsWith("ax.", StringComparison.Ordinal)) throw new CommandException($"„{id}” is not a knife's id: a letter, then letters or digits.");
        var dir = (string?)k["dir"];
        if (dir is not ("x" or "y" or "d")) throw new CommandException("A knife is a line across x (dir: x, a line at an x), across y, or a diagonal (dir: d, from a to b).");
        var o = new JsonObject { ["id"] = id, ["dir"] = dir };
        // Exact (decision 3770): a free knife kept where it was put, to the millimetre, not on the 10 cm module.
        var exact = k["exact"] is JsonValue ev && ev.TryGetValue<bool>(out var eb) && eb;
        if (exact) o["exact"] = true;
        if (dir == "d")
        {
            // A diagonal knife: two points on the 10 cm module, free (stage 6).
            JsonArray Pt(JsonNode? n) => n is JsonArray { Count: 2 } a && Json.Number(a[0]) is { } x && Json.Number(a[1]) is { } y
                ? new JsonArray(Snap(x, exact), Snap(y, exact))
                : throw new CommandException("A diagonal knife runs through two points: a: [x, y], b: [x, y].");
            var (pa, pb) = (Pt(k["a"]), Pt(k["b"]));
            if (Math.Abs((double)pa[0]! - (double)pb[0]!) < 1e-9 && Math.Abs((double)pa[1]! - (double)pb[1]!) < 1e-9) throw new CommandException("A diagonal knife's two points are apart.");
            o["a"] = pa; o["b"] = pb;
            if (k["storeys"] is JsonArray st0) o["storeys"] = new JsonArray([.. st0.Select(x => (string?)x).Where(x => x is { Length: > 0 }).Distinct().Select(x => (JsonNode)x!)]);
            else o["storeys"] = "all";
            if ((string?)k["from"] is { Length: > 0 } f0) o["from"] = f0;
            if ((string?)k["to"] is { Length: > 0 } t0) o["to"] = t0;
            return o;
        }
        // A reference to another knife or a side of the body (decision 3848): it wins over an axis, a value or a free place.
        var rf = (string?)k["ref"] is { Length: > 0 } r0 ? ShellRefs.Check(r0) : null;
        if (rf == id) throw new CommandException($"{id} → {id}: a knife cannot follow itself.");
        if (rf != null) o["ref"] = rf;
        if (rf == null && (string?)k["axis"] is { Length: > 0 } axis) o["axis"] = axis;
        if (Json.Number(k["offset"]) is { } off && Math.Abs(off) > 1e-9) o["offset"] = Math.Round(off, 4);
        if (rf == null && (string?)k["value"] is { Length: > 0 } value)
        {
            if (!ValueRx.IsMatch(value)) throw new CommandException($"„{value}” is not a value's name: letters, digits and _.");
            o["value"] = value;
        }
        if (k["lock"] is JsonValue lv && lv.TryGetValue<bool>(out var lb) && lb && (rf != null || o["axis"] != null)) o["lock"] = true;
        if (rf == null && o["axis"] == null && o["value"] == null)
            o["at"] = Snap(Json.Number(k["at"]) ?? throw new CommandException("A free knife says where it is: at, in metres."), exact);
        if (k["storeys"] is JsonArray st) o["storeys"] = new JsonArray([.. st.Select(x => (string?)x).Where(x => x is { Length: > 0 }).Distinct().Select(x => (JsonNode)x!)]);
        else o["storeys"] = "all";
        if ((string?)k["from"] is { Length: > 0 } from) o["from"] = from;
        if ((string?)k["to"] is { Length: > 0 } to) o["to"] = to;
        return o;
    }

    /// <summary>A position as the text writes it: a number always with its point (so a number is never read as an axis named 1).</summary>
    public static string Num(double v)
    {
        var s = SpaceLayout.LayoutText.Num(Math.Abs(v));
        if (!s.Contains('.')) s += ".0";
        return v < -1e-9 ? "0.0-" + s : s;
    }

    /// <summary>Whether an axis's name is one the layout's text can write (letters, digits, _ and ').</summary>
    public static bool Writable(string name) => Regex.IsMatch(name, @"^[\p{L}\p{N}_']+$");

    /// <summary>
    /// The knives on a storey: the grid's axes that cross the footprint (unless the spec's <c>axes</c> is false), then the spec's
    /// knives on that storey, each with its position worked out from its reference. A knife whose reference cannot be read (an axis
    /// gone, a value the notebook has not given) is said and left out.
    /// </summary>
    public static List<ShellKnife> On(JsonObject spec, string storeyId, IReadOnlyList<FootRing> rings,
        List<(string Name, double At)> axesX, List<(string Name, double At)> axesY, List<string> problems, string storeyName)
    {
        var o = new List<ShellKnife>();
        if (rings.Count == 0) return o;
        var pts = rings.SelectMany(r => r.Points).ToList();
        var (minX, maxX, minY, maxY) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        var axesOn = spec["axes"] is not JsonValue av || !av.TryGetValue<bool>(out var ab) || ab;
        if (axesOn)
        {
            foreach (var (name, at) in axesX)
                if (at > minX + 1e-6 && at < maxX - 1e-6)
                    o.Add(new ShellKnife(AxisId(name), 'x', at, double.NegativeInfinity, double.PositiveInfinity, "axis", name, 0, null, name, name, true, true, null, null));
            foreach (var (name, at) in axesY)
                if (at > minY + 1e-6 && at < maxY - 1e-6)
                    o.Add(new ShellKnife(AxisId(name), 'y', at, double.NegativeInfinity, double.PositiveInfinity, "axis", name, 0, null, name, name, true, true, null, null));
        }
        var inputs = spec["inputs"] as JsonObject;
        var specs = (spec["knives"] as JsonArray ?? []).OfType<JsonObject>().Where(k => (string?)k["id"] != null).GroupBy(k => (string)k["id"]!)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        // A knife across x or y placed from its reference (decision 3848: an axis, a value, another knife, a side of this storey's
        // footprint), in closed form; a knife it follows is placed first, wherever its own storeys are. Null, said, when it cannot be.
        ShellKnife? Place(JsonObject k, int depth, List<string>? said)
        {
            var id = (string)k["id"]!;
            var dir = ((string?)k["dir"] ?? "x")[0];
            if (dir == 'd') return null;
            var axes = dir == 'x' ? axesX : axesY;
            var offset = Json.Number(k["offset"]) ?? 0;
            var locked = k["lock"] is JsonValue lv && lv.TryGetValue<bool>(out var lb) && lb;
            if ((string?)k["ref"] is { Length: > 0 } rf0)
            {
                // Another knife (placed first, the graph walked in closed form) or a side of this storey.
                double pAt;
                string pName;
                if (ShellRefs.IsSide(rf0))
                {
                    if (ShellRefs.SideAt(rings, rf0, dir) is not { } side) { said?.Add($"On {storeyName}: the knife {id} follows {ShellRefs.Name(rf0)}, which this storey has no side for; it is left out."); return null; }
                    pAt = side.At;
                    pName = ShellRefs.Name(rf0);
                }
                else
                {
                    if (!specs.TryGetValue(rf0, out var pk)) { said?.Add($"On {storeyName}: the knife {id} follows {rf0}, which is gone; it is left out."); return null; }
                    if (((string?)pk["dir"] ?? "x")[0] != dir) { said?.Add($"On {storeyName}: the knife {id} follows {rf0}, which does not run the same way; it is left out."); return null; }
                    if (depth > specs.Count || Place(pk, depth + 1, null) is not { } parent) { said?.Add($"On {storeyName}: the knife {id} follows {rf0}, which cannot be placed here; it is left out."); return null; }
                    pAt = parent.At;
                    pName = rf0;
                }
                var at1 = pAt + offset;
                var lab = Math.Abs(offset) < 1e-9 ? pName : $"{pName} {(offset > 0 ? "+" : "−")} {ShellRefs.M(Math.Abs(offset))}";
                return new ShellKnife(id, dir, R6(at1), double.NegativeInfinity, double.PositiveInfinity, "ref", null, offset, null, Num(R6(at1)), lab, false, true, null, null)
                    { Parent = rf0, ParentAt = R6(pAt), Locked = locked };
            }
            var axis = (string?)k["axis"];
            double? axisAt = null;
            if (axis != null)
            {
                var found = axes.FirstOrDefault(a => a.Name == axis);
                if (found.Name == null) { said?.Add($"On {storeyName}: the knife {id} is on the axis {axis}, which the grid no longer has; it is left out."); return null; }
                axisAt = found.At;
            }
            var value = (string?)k["value"];
            double at;
            string kind, rf, label;
            double? from = axisAt;
            var axisText = axis != null && Writable(axis) ? axis : axisAt is { } aa ? Num(aa) : null;
            if (value != null)
            {
                if (Json.Number(inputs?[value]) is not { } v) { said?.Add($"On {storeyName}: the knife {id} is at {(axis != null ? axis + " + " : "")}{value}, which the notebook has not given yet (Run all)."); return null; }
                at = (axisAt ?? 0) + v + offset;
                from = (axisAt ?? 0) + v;
                kind = "value";
                rf = (axisText != null ? axisText + "+" : "") + value + (Math.Abs(offset) > 1e-9 ? (offset > 0 ? "+" : "-") + Num(Math.Abs(offset)) : "");
                label = (axis != null ? axis + " + " : "") + value;
            }
            else if (axisAt is { } a0)
            {
                at = a0 + offset;
                kind = Math.Abs(offset) > 1e-9 ? "offset" : "axis";
                rf = kind == "axis" ? axisText! : axisText + (offset > 0 ? "+" : "-") + Num(Math.Abs(offset));
                label = kind == "axis" ? axis! : $"{axis} {(offset > 0 ? "+" : "−")} {Math.Abs(offset).ToString("0.00", CultureInfo.InvariantCulture)}";
            }
            else
            {
                at = Json.Number(k["at"]) ?? 0;
                kind = "free";
                rf = Num(at);
                label = at.ToString("0.00", CultureInfo.InvariantCulture);
            }
            return new ShellKnife(id, dir, R6(at), double.NegativeInfinity, double.PositiveInfinity, kind, axis, offset, value, rf, label, false, true, null, null)
                { Parent = axis != null ? AxisId(axis) : null, ParentAt = from is { } fa ? R6(fa) : null, Locked = locked };
        }
        var mine = new List<(ShellKnife K, string? From, string? To)>();
        foreach (var k in (spec["knives"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var every = k["storeys"] is not JsonArray;
            if (!every && !(k["storeys"] as JsonArray ?? []).Any(x => (string?)x == storeyId)) continue;
            var id = (string)k["id"]!;
            var dir = ((string?)k["dir"] ?? "x")[0];
            if (dir == 'd')
            {
                var (pa, pb) = (Args.PointOf(k["a"]), Args.PointOf(k["b"]));
                var lab = $"{pa.X.ToString("0.00", CultureInfo.InvariantCulture)},{pa.Y.ToString("0.00", CultureInfo.InvariantCulture)} → {pb.X.ToString("0.00", CultureInfo.InvariantCulture)},{pb.Y.ToString("0.00", CultureInfo.InvariantCulture)}";
                mine.Add((new ShellKnife(id, 'd', 0, double.NegativeInfinity, double.PositiveInfinity, "free", null, 0, null, "", lab, false, every, null, null) { A = pa, B = pb }, (string?)k["from"], (string?)k["to"]));
                continue;
            }
            if (Place(k, 0, problems) is not { } pl) continue;
            mine.Add((pl with { Every = every }, (string?)k["from"], (string?)k["to"]));
        }
        // The T-extents: as far as the knives named, when they are on this storey and run across this one.
        foreach (var (k, from, to) in mine)
        {
            // Where the knife named crosses this one, along this one (NaN: it does not, or it is parallel).
            double Bound(string? other)
            {
                if (other == null || o.Concat(mine.Select(m => m.K)).FirstOrDefault(x => x.Id == other) is not { } x) return double.NaN;
                var (l, m) = (ShellPolygons.Lines([k])[0], ShellPolygons.Lines([x])[0]);
                var den = Vec2.Cross(l.D, m.D);
                return Math.Abs(den) < 1e-9 ? double.NaN : Vec2.Cross(m.P - l.P, m.D) / den;
            }
            var (a, b) = (Bound(from), Bound(to));
            var (lo, hi) = (double.IsNaN(a) ? double.NegativeInfinity : a, double.IsNaN(b) ? double.PositiveInfinity : b);
            if (!double.IsNaN(a) && !double.IsNaN(b) && a > b) (lo, hi) = (b, a);
            if (from != null && double.IsNaN(a)) problems.Add($"On {storeyName}: the knife {k.Id} stops at {from}, which does not cross it here; it runs to the footprint.");
            if (to != null && double.IsNaN(b)) problems.Add($"On {storeyName}: the knife {k.Id} stops at {to}, which does not cross it here; it runs to the footprint.");
            if (hi - lo < 1e-6) { problems.Add($"On {storeyName}: the knife {k.Id} stops where it starts; it is left out."); continue; }
            var lim = k.Dir == 'x' ? (minX, maxX) : (minY, maxY);
            if (k.Dir != 'd' && (k.At <= lim.Item1 + 1e-6 || k.At >= lim.Item2 - 1e-6)) { problems.Add($"On {storeyName}: the knife {k.Id} ({k.Label}) is outside the footprint."); }
            o.Add(k with { From = lo, To = hi, FromKnife = double.IsNaN(a) ? null : from, ToKnife = double.IsNaN(b) ? null : to });
        }
        return o;
    }

    // ─── Cells ───────────────────────────────────────────────────────────

    /// <summary>A storey's grid: the footprint's corners and the knives' lines, which squares are inside, and which cell each is in.</summary>
    public sealed class Grid
    {
        public required double[] Xs, Ys;
        /// <summary>The cell of each square (i, j), −1 outside the footprint.</summary>
        public required int[,] Cell;
        public int Nx => Xs.Length - 1;
        public int Ny => Ys.Length - 1;
    }

    /// <summary>
    /// A storey's footprint cut by its knives into cells (orthogonal footprints): the grid of the corners' and knives' lines, its
    /// squares inside the footprint joined where no knife runs between them. <paramref name="assign"/>: cell id → programme id.
    /// </summary>
    public static (List<ShellCell> Cells, Grid Grid) Cells(IReadOnlyList<FootRing> rings, IReadOnlyList<ShellKnife> knives, JsonObject? assign,
        IReadOnlyList<(string Name, double At)>? axesX = null, IReadOnlyList<(string Name, double At)>? axesY = null)
    {
        if (rings.Count == 0) return ([], new Grid { Xs = [], Ys = [], Cell = new int[0, 0] });
        var pts = rings.SelectMany(r => r.Points).ToList();
        var (minX, maxX, minY, maxY) = (pts.Min(p => p.X), pts.Max(p => p.X), pts.Min(p => p.Y), pts.Max(p => p.Y));
        static double[] Lines(IEnumerable<double> v)
        {
            var sorted = v.Select(R6).OrderBy(x => x).ToList();
            var o = new List<double>();
            foreach (var x in sorted) if (o.Count == 0 || x - o[^1] > 1e-6) o.Add(x);
            return [.. o];
        }
        var xs = Lines(pts.Select(p => p.X).Concat(knives.Where(k => k.Dir == 'x' && k.At > minX && k.At < maxX).Select(k => k.At)));
        var ys = Lines(pts.Select(p => p.Y).Concat(knives.Where(k => k.Dir == 'y' && k.At > minY && k.At < maxY).Select(k => k.At)));
        var loops = rings.Select(r => r.Points.ToArray()).ToList();
        int nx = xs.Length - 1, ny = ys.Length - 1;
        var parent = new int[Math.Max(0, nx * ny)];
        var inside = new bool[nx, ny];
        for (var i = 0; i < nx; i++)
            for (var j = 0; j < ny; j++)
            {
                inside[i, j] = Polygon2.Inside(loops, new Vec2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2));
                parent[i * ny + j] = i * ny + j;
            }
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) parent[Math.Max(a, b)] = Math.Min(a, b); }
        // A knife across x at xs[i] between ys[j] and ys[j+1]; across y at ys[j] between xs[i] and xs[i+1].
        ShellKnife? KnifeX(int i, int j) => knives.Where(k => k.Dir == 'x' && Math.Abs(k.At - xs[i]) < 1e-6 && k.From <= ys[j] + 1e-6 && k.To >= ys[j + 1] - 1e-6).OrderBy(Rank).FirstOrDefault();
        ShellKnife? KnifeY(int i, int j) => knives.Where(k => k.Dir == 'y' && Math.Abs(k.At - ys[j]) < 1e-6 && k.From <= xs[i] + 1e-6 && k.To >= xs[i + 1] - 1e-6).OrderBy(Rank).FirstOrDefault();
        for (var i = 0; i < nx; i++)
            for (var j = 0; j < ny; j++)
            {
                if (!inside[i, j]) continue;
                if (i + 1 < nx && inside[i + 1, j] && KnifeX(i + 1, j) == null) Union(i * ny + j, (i + 1) * ny + j);
                if (j + 1 < ny && inside[i, j + 1] && KnifeY(i, j + 1) == null) Union(i * ny + j, i * ny + j + 1);
            }
        // Each cell from its south-west square (the lowest row, then the westmost): named by what bounds that square west and south.
        var roots = new Dictionary<int, List<(int I, int J)>>();
        for (var j = 0; j < ny; j++)
            for (var i = 0; i < nx; i++)
                if (inside[i, j]) (roots.TryGetValue(Find(i * ny + j), out var l) ? l : roots[Find(i * ny + j)] = []).Add((i, j));
        string Side(bool vertical, double c, double a, double b)
        {
            // A side on a grid axis is named by the axis (the façade on A), else by the footprint's side.
            if ((vertical ? axesX : axesY)?.FirstOrDefault(x => Math.Abs(x.At - c) < 1e-6) is { Name: { } axis }) return AxisId(axis);
            for (var ri = 0; ri < rings.Count; ri++)
            {
                var p = rings[ri].Points;
                for (var k = 0; k < p.Count; k++)
                {
                    var (u, v) = (p[k], p[(k + 1) % p.Count]);
                    if (vertical && Math.Abs(u.X - c) < 1e-6 && Math.Abs(v.X - c) < 1e-6 && Math.Min(u.Y, v.Y) <= a + 1e-6 && Math.Max(u.Y, v.Y) >= b - 1e-6) return ShellModel.SegmentId(ri, k);
                    if (!vertical && Math.Abs(u.Y - c) < 1e-6 && Math.Abs(v.Y - c) < 1e-6 && Math.Min(u.X, v.X) <= a + 1e-6 && Math.Max(u.X, v.X) >= b - 1e-6) return ShellModel.SegmentId(ri, k);
                }
            }
            return "?";
        }
        string Short(string id) => id.StartsWith("ax.", StringComparison.Ordinal) ? id[3..] : id;
        var cells = new List<ShellCell>();
        var cellOf = new int[nx, ny];
        for (var i = 0; i < nx; i++) for (var j = 0; j < ny; j++) cellOf[i, j] = -1;
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (_, squares) in roots.OrderBy(kv => kv.Value[0].J).ThenBy(kv => kv.Value[0].I))
        {
            var (i0, j0) = squares[0];
            var west = KnifeX(i0, j0)?.Id ?? Side(true, xs[i0], ys[j0], ys[j0 + 1]);
            var south = KnifeY(i0, j0)?.Id ?? Side(false, ys[j0], xs[i0], xs[i0 + 1]);
            var id = Short(west) + "." + Short(south);
            for (var n = 2; !taken.Add(id); n++) id = $"{Short(west)}.{Short(south)}~{n}";
            foreach (var (i, j) in squares) cellOf[i, j] = cells.Count;
            // Rectangles: each row's runs, joined with the run above when it spans the same columns.
            var rects = new List<(int I0, int I1, int J0, int J1)>();
            foreach (var row in squares.GroupBy(s => s.J).OrderBy(g => g.Key))
            {
                var cols = row.Select(s => s.I).OrderBy(x => x).ToList();
                var start = cols[0];
                for (var c = 1; c <= cols.Count; c++)
                {
                    if (c < cols.Count && cols[c] == cols[c - 1] + 1) continue;
                    var (a, b) = (start, cols[c - 1] + 1);
                    var k = rects.FindIndex(r => r.I0 == a && r.I1 == b && r.J1 == row.Key);
                    if (k >= 0) rects[k] = rects[k] with { J1 = row.Key + 1 };
                    else rects.Add((a, b, row.Key, row.Key + 1));
                    if (c < cols.Count) start = cols[c];
                }
            }
            var rs = rects.Select(r => (xs[r.I0], ys[r.J0], xs[r.I1], ys[r.J1])).ToList();
            var area = rs.Sum(r => (r.Item3 - r.Item1) * (r.Item4 - r.Item2));
            var big = rs.OrderByDescending(r => (r.Item3 - r.Item1) * (r.Item4 - r.Item2)).First();
            cells.Add(new ShellCell(id, rs, R6(area), new Vec2((big.Item1 + big.Item3) / 2, (big.Item2 + big.Item4) / 2), null));
        }
        if (assign != null)
            for (var c = 0; c < cells.Count; c++)
                if ((string?)assign[cells[c].Id] is { Length: > 0 } sp) cells[c] = cells[c] with { Space = sp };
        return (cells, new Grid { Xs = xs, Ys = ys, Cell = cellOf });
    }

    /// <summary>Which knife names a line when several lie on it: an axis, then a knife with a reference, then a free one; then by id.</summary>
    static string Rank(ShellKnife k) => (k.Auto ? "0" : k.Kind switch { "axis" => "1", "offset" => "2", "value" => "3", _ => "4" }) + k.Id;

    /// <summary>The cell at a point on a storey, or null.</summary>
    public static ShellCell? CellAt(IEnumerable<ShellCell> cells, Vec2 p) => cells.FirstOrDefault(c => c.Contains(p));

    /// <summary>The next free knife id: k1, k2…</summary>
    public static string NextId(JsonArray knives)
    {
        var taken = knives.OfType<JsonObject>().Select(k => (string?)k["id"]).ToHashSet();
        for (var i = 1; ; i++) if (!taken.Contains($"k{i}")) return $"k{i}";
    }
}
