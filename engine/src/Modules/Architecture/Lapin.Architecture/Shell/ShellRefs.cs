using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>
/// References between a shell's lines (docs/plan-shell-engine.md §2.3, decision 3827, built as docs/plan-shell-simple.md item 4,
/// decision 3848): a knife across x or y placed from a <b>parent</b> by a signed <c>offset</c> (toward +x / +y). The parent is a grid
/// axis (the knife's <c>axis</c>, as before), another knife (<c>ref: "k1"</c>) or a side of the body (<c>ref: "face:N"</c>, the
/// storey's own outermost side facing north; or <c>ref: "side:l0s2"</c>, one side by its id). Axes and sides are roots; knives
/// form a directed graph, evaluated in closed form on each storey (no solver), and a reference that would close a loop is refused
/// naming it. A side's reference is read on each storey from that storey's own footprint, so a knife 0.90 from the north face
/// stays 0.90 from it where an upper storey steps back. <c>lock: true</c> marks a reference the user's padlock made: Adjust holds
/// it. Positions a reference derives are exact (not put on the 10 cm module).
/// <para>The knives' older fields (<c>axis</c>, <c>offset</c>, <c>value</c>, <c>at</c>) are this graph already (an axis parent, or
/// none): a project saved before reads, lays out and builds exactly as it did, with nothing rewritten (decision 3878).</para>
/// </summary>
public static class ShellRefs
{
    static readonly Regex SideRx = new(@"^side:l\d+s\d+$");
    static readonly Regex FaceRx = new(@"^face:[NSEW]$");

    /// <summary>Whether a reference names a side of the body (<c>face:N</c> or <c>side:l0s2</c>).</summary>
    public static bool IsSide(string r) => r.StartsWith("side:", StringComparison.Ordinal) || r.StartsWith("face:", StringComparison.Ordinal);

    /// <summary>A <c>ref</c> as given checked: a side, a facing, or a knife's id (an axis is the knife's <c>axis</c>, not a ref).</summary>
    public static string Check(string r)
    {
        if (SideRx.IsMatch(r) || FaceRx.IsMatch(r)) return r;
        if (r.StartsWith("ax.", StringComparison.Ordinal)) throw new CommandException("A knife on an axis names it as its axis (axis: \"B\"), not as a ref.");
        if (Regex.IsMatch(r, @"^[A-Za-z][A-Za-z0-9_]*$")) return r;
        throw new CommandException($"„{r}” is no reference: another knife's id (k1), a body side (side:l0s2) or a face (face:N, S, E or W).");
    }

    /// <summary>A knife's parent in the graph: <c>ax.B</c>, a knife's id, <c>face:N</c> / <c>side:l0s2</c>, or null (free, or a value from 0).</summary>
    public static string? ParentOf(JsonObject k) =>
        (string?)k["ref"] is { Length: > 0 } r ? r : (string?)k["axis"] is { Length: > 0 } a ? ShellKnives.AxisId(a) : null;

    /// <summary>
    /// The loop a knife's reference closes, as the knives met along it (<c>[k3, k5, k3]</c>), or null. Only knives follow knives:
    /// axes and sides are roots.
    /// </summary>
    public static List<string>? Loop(JsonArray knives, string id)
    {
        var byId = knives.OfType<JsonObject>().Where(k => (string?)k["id"] != null).GroupBy(k => (string)k["id"]!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var path = new List<string> { id };
        var cur = byId.TryGetValue(id, out var k0) ? (string?)k0["ref"] : null;
        while (cur != null && !IsSide(cur) && byId.TryGetValue(cur, out var k))
        {
            path.Add(cur);
            if (cur == id) return path;
            if (path.Count > byId.Count + 1) return null; // a loop further up, not through this knife: said when its own knife is checked
            cur = (string?)k["ref"];
        }
        return null;
    }

    /// <summary>A loop said: <c>k3 → k5 → k3</c>.</summary>
    public static string LoopText(IEnumerable<string> loop) => string.Join(" → ", loop);

    /// <summary>The knives that follow a knife, directly or through others (its descendants), in no particular order.</summary>
    public static HashSet<string> Descendants(JsonArray knives, string id)
    {
        var o = new HashSet<string>(StringComparer.Ordinal);
        var todo = new Stack<string>([id]);
        while (todo.Count > 0)
        {
            var p = todo.Pop();
            foreach (var k in knives.OfType<JsonObject>())
                if ((string?)k["ref"] == p && (string?)k["id"] is { } c && o.Add(c)) todo.Push(c);
        }
        return o;
    }

    /// <summary>
    /// Where a side reference lies on a storey's footprint, across a knife's <paramref name="dir"/>: an x knife (a line at an x)
    /// follows a side facing east or west, a y knife one facing north or south. <c>face:N</c> is the storey's outermost side facing
    /// north (the highest y); <c>side:l0s2</c> that side when it still runs that way. Null when the storey has none.
    /// </summary>
    public static (double At, string Side)? SideAt(IReadOnlyList<FootRing> rings, string r, char dir)
    {
        if (dir is not ('x' or 'y')) return null;
        if (r.StartsWith("face:", StringComparison.Ordinal))
        {
            var face = r[5..];
            if ((dir == 'x') != (face is "E" or "W")) return null;
            (double At, string Side)? best = null;
            for (var ri = 0; ri < rings.Count; ri++)
            {
                var p = rings[ri].Points;
                for (var k = 0; k < p.Count; k++)
                {
                    var (a, b) = (p[k], p[(k + 1) % p.Count]);
                    if (ShellFootprints.Facing(ShellFootprints.Outward(a, b)) != face) continue;
                    var at = dir == 'x' ? a.X : a.Y;
                    var outer = face is "N" or "E" ? best is not { } bb || at > bb.At + 1e-9 : best is not { } bs || at < bs.At - 1e-9;
                    if (outer) best = (at, ShellModel.SegmentId(ri, k));
                }
            }
            return best;
        }
        if (!r.StartsWith("side:l", StringComparison.Ordinal)) return null;
        var id = r[5..];
        var s = id.IndexOf('s');
        if (s < 2 || !int.TryParse(id[1..s], NumberStyles.None, CultureInfo.InvariantCulture, out var ring) || !int.TryParse(id[(s + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var side)) return null;
        if (ring >= rings.Count || side >= rings[ring].Points.Count) return null;
        var (u, v) = (rings[ring].Points[side], rings[ring].Points[(side + 1) % rings[ring].Points.Count]);
        if (dir == 'x' && Math.Abs(u.X - v.X) < 1e-6) return (u.X, id);
        if (dir == 'y' && Math.Abs(u.Y - v.Y) < 1e-6) return (u.Y, id);
        return null;
    }

    /// <summary>
    /// The reference a side of a storey is kept as: <c>face:N</c> when it is the storey's outermost side facing that way (so each
    /// storey follows its own), else <c>side:l0s2</c>.
    /// </summary>
    public static string SideRef(IReadOnlyList<FootRing> rings, string segment, char dir)
    {
        var sideRef = "side:" + segment;
        if (SideAt(rings, sideRef, dir) is not { } here) return sideRef;
        foreach (var face in dir == 'x' ? new[] { "E", "W" } : ["N", "S"])
            if (SideAt(rings, "face:" + face, dir) is { } f && f.Side == segment && Math.Abs(f.At - here.At) < 1e-9) return "face:" + face;
        return sideRef;
    }

    /// <summary>How a reference reads in the plan and the panel: <c>k1</c>, <c>N face</c>, <c>side l0s2</c>.</summary>
    public static string Name(string r) => r.StartsWith("face:", StringComparison.Ordinal) ? $"{r[5..]} face" : r.StartsWith("side:", StringComparison.Ordinal) ? $"side {r[5..]}" : r.StartsWith("ax.", StringComparison.Ordinal) ? r[3..] : r;

    /// <summary>
    /// A knife deleted: the knives that followed it keep their place, now measured from what it followed (its parent's parent:
    /// <c>k5</c> was 1.50 from <c>k3</c>, <c>k3</c> was <c>B + 1.20</c>, so <c>k5</c> becomes <c>B + 2.70</c>), or free where it was
    /// when it followed nothing (docs/plan-shell-engine.md §2.3).
    /// </summary>
    public static void Reparent(JsonArray knives, JsonObject gone)
    {
        var id = (string?)gone["id"];
        foreach (var c in knives.OfType<JsonObject>().Where(x => (string?)x["ref"] == id).ToList())
        {
            var off = Json.Number(c["offset"]) ?? 0;
            var parentOff = Json.Number(gone["offset"]) ?? 0;
            c.Remove("ref");
            if ((string?)gone["ref"] is { Length: > 0 } gr)
            {
                c["ref"] = gr;
                Offset(c, parentOff + off);
            }
            else if ((string?)gone["axis"] is { Length: > 0 } || (string?)gone["value"] is { Length: > 0 })
            {
                if ((string?)gone["axis"] is { Length: > 0 } ax) c["axis"] = ax;
                if ((string?)gone["value"] is { Length: > 0 } val) c["value"] = val;
                Offset(c, parentOff + off);
            }
            else
            {
                // It followed a free knife: it stays where it is, free (exact when it is off the module).
                var at = Math.Round((Json.Number(gone["at"]) ?? 0) + off, 6);
                c.Remove("offset");
                c.Remove("lock");
                c["at"] = at;
                if (Math.Abs(ShellKnives.Snap(at, false) - at) > 1e-6) c["exact"] = true;
            }
        }
    }

    static void Offset(JsonObject k, double off)
    {
        off = Math.Round(off, 6);
        if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
    }

    /// <summary>A length as a reference's label writes it: <c>1.50</c>.</summary>
    public static string M(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
}
