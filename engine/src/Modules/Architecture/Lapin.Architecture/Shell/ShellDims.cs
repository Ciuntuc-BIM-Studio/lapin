using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>
/// Temporary dimensions on a shell's lines (docs/plan-shell-simple.md item 4, decision 3848; the knife engine's S2,
/// docs/plan-shell-engine.md §2.8): a knife across x or y, or a side of the body, measured across to the nearest parallel line
/// on each side that runs beside it (a grid axis, another knife, a side of the storey's footprint), the knife's own reference
/// always among them. The reference is the nearest, chosen for the user: never picked among kinds. A value typed moves the line
/// there exactly (<c>setDim</c>: a knife's offset from its own reference, a free knife's place, a side pushed); the padlock
/// (<c>lock</c>) makes the dimension the knife's reference, kept for good (an axis, another knife, the façade), and <c>unlock</c>
/// takes it away, the knife staying where it is. The interface measures the same way with <c>viewport/lineDims.ts</c>; this is
/// the engine's answer for scripts (<c>Shell.dims()</c>) and the ops' checks.
/// </summary>
public static class ShellDims
{
    /// <summary>A line a dimension may measure to: its id (<c>ax.B</c>, a knife's id, <c>side:l0s2</c>), kind, where it lies across, how far it runs along.</summary>
    public sealed record Line(string Id, string Kind, double At, double Lo, double Hi);

    /// <summary>One temporary dimension: to what, on which side (−1 toward −x / −y, +1 toward +), the value, whether it is the line's own reference, kept by the padlock.</summary>
    public sealed record Dim(string To, string Kind, string Name, int Side, double At, double Value, bool Parent, bool Locked);

    /// <summary>The lines across <paramref name="dir"/> on a storey other than <paramref name="self"/>: its knives, then its footprint's sides, then the grid's axes.</summary>
    static List<Line> Lines(ShellStorey s, ShellRead read, char dir, string self)
    {
        var o = new List<Line>();
        var pts = s.Rings.SelectMany(r => r.Points).ToList();
        var (lo, hi) = dir == 'x' ? (pts.Min(p => p.Y), pts.Max(p => p.Y)) : (pts.Min(p => p.X), pts.Max(p => p.X));
        foreach (var k in s.Knives.Where(k => !k.Auto && k.Dir == dir && k.Id != self))
            o.Add(new Line(k.Id, "knife", k.At, Math.Max(k.From, lo), Math.Min(k.To, hi)));
        for (var ri = 0; ri < s.Rings.Count; ri++)
        {
            var p = s.Rings[ri].Points;
            for (var i = 0; i < p.Count; i++)
            {
                var (a, b) = (p[i], p[(i + 1) % p.Count]);
                var id = "side:" + ShellModel.SegmentId(ri, i);
                if (id == self) continue;
                if (dir == 'x' && Math.Abs(a.X - b.X) < 1e-6) o.Add(new Line(id, "side", a.X, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y)));
                if (dir == 'y' && Math.Abs(a.Y - b.Y) < 1e-6) o.Add(new Line(id, "side", a.Y, Math.Min(a.X, b.X), Math.Max(a.X, b.X)));
            }
        }
        foreach (var (name, at) in dir == 'x' ? read.AxesX : read.AxesY)
            o.Add(new Line(ShellKnives.AxisId(name), "axis", at, double.NegativeInfinity, double.PositiveInfinity));
        return o;
    }

    /// <summary>
    /// The temporary dimensions of a knife (<paramref name="knife"/>) or a side (<paramref name="side"/>, <c>l0s2</c>) on a storey:
    /// to the nearest parallel line on each side that runs beside it; a knife's own reference replaces the nearest on its side when
    /// it is another (so the padlock that holds it is always shown).
    /// </summary>
    public static List<Dim> Of(ShellRead read, string storeyId, string? knife, string? side)
    {
        var s = read.Storeys.FirstOrDefault(x => x.Storey.Id == storeyId) ?? throw new CommandException("The shell has no footprint on that storey.");
        char dir;
        double c, lo, hi;
        string self;
        ShellKnife? k = null;
        if (knife != null)
        {
            k = s.Knives.FirstOrDefault(x => x.Id == knife) ?? throw new CommandException($"The knife {knife} is not on that storey.");
            if (k.Dir == 'd') return [];
            var pts = s.Rings.SelectMany(r => r.Points).ToList();
            var (blo, bhi) = k.Dir == 'x' ? (pts.Min(p => p.Y), pts.Max(p => p.Y)) : (pts.Min(p => p.X), pts.Max(p => p.X));
            (dir, c, lo, hi, self) = (k.Dir, k.At, Math.Max(k.From, blo), Math.Min(k.To, bhi), k.Id);
        }
        else
        {
            var seg = Segment(s, side ?? throw new CommandException("Which line? knife, or side."));
            (dir, c, lo, hi, self) = (seg.Dir, seg.At, seg.Lo, seg.Hi, "side:" + side);
        }
        var lines = Lines(s, read, dir, self).Where(l => Math.Abs(l.At - c) >= 1e-3).ToList();
        var o = new List<Dim>();
        foreach (var sign in new[] { -1, 1 })
        {
            Line? best = null;
            foreach (var l in lines.Where(l => Math.Sign(l.At - c) == sign && Math.Min(hi, l.Hi) - Math.Max(lo, l.Lo) > 1e-3))
                if (best == null || Math.Abs(l.At - c) < Math.Abs(best.At - c) - 1e-9) best = l;
            // The knife's own reference is always shown, on its side, in place of the nearest there.
            var parent = k?.Parent is { } p ? ParentLine(s, read, k, p, lines) : null;
            if (parent != null && Math.Sign(parent.At - c) == sign) best = parent;
            if (best == null) continue;
            var isParent = parent != null && best == parent;
            o.Add(new Dim(best.Id, best.Kind, ShellRefs.Name(best.Id), sign, Math.Round(best.At, 6), Math.Round(Math.Abs(c - best.At), 6), isParent,
                isParent && k != null && (k.Locked || k.Kind == "ref")));
        }
        return o;
    }

    /// <summary>A knife's parent as one of the lines (a <c>face:N</c> reference is the side it is on this storey).</summary>
    static Line? ParentLine(ShellStorey s, ShellRead read, ShellKnife k, string parent, List<Line> lines)
    {
        if (ShellRefs.IsSide(parent))
            return ShellRefs.SideAt(s.Rings, parent, k.Dir) is { } side ? lines.FirstOrDefault(l => l.Id == "side:" + side.Side) : null;
        return lines.FirstOrDefault(l => l.Id == parent)
            ?? (read.Storeys.SelectMany(x => x.Knives).FirstOrDefault(x => x.Id == parent && x.Dir == k.Dir) is { } other
                ? new Line(other.Id, "knife", k.ParentAt ?? other.At, double.NegativeInfinity, double.PositiveInfinity) : null);
    }

    static (char Dir, double At, double Lo, double Hi, int Ring, int Side) Segment(ShellStorey s, string side)
    {
        for (var ri = 0; ri < s.Rings.Count; ri++)
        {
            var p = s.Rings[ri].Points;
            for (var i = 0; i < p.Count; i++)
            {
                if (ShellModel.SegmentId(ri, i) != side) continue;
                var (a, b) = (p[i], p[(i + 1) % p.Count]);
                if (Math.Abs(a.X - b.X) < 1e-6) return ('x', a.X, Math.Min(a.Y, b.Y), Math.Max(a.Y, b.Y), ri, i);
                if (Math.Abs(a.Y - b.Y) < 1e-6) return ('y', a.Y, Math.Min(a.X, b.X), Math.Max(a.X, b.X), ri, i);
                throw new CommandException("Only a side running across x or y has temporary dimensions in this stage.");
            }
        }
        throw new CommandException("There is no such side on that storey.");
    }

    /// <summary>Where a line named by a dimension lies across <paramref name="dir"/> on a storey: an axis, a knife, a side, a face.</summary>
    static double TargetAt(ShellStorey s, ShellRead read, char dir, string to)
    {
        if (to.StartsWith("ax.", StringComparison.Ordinal))
            return (dir == 'x' ? read.AxesX : read.AxesY).FirstOrDefault(a => a.Name == to[3..]) is { Name: not null } ax ? ax.At : throw new CommandException($"There is no axis {to[3..]} across {dir}.");
        if (ShellRefs.IsSide(to))
            return ShellRefs.SideAt(s.Rings, to, dir)?.At ?? throw new CommandException($"{ShellRefs.Name(to)} does not run the same way on {s.Storey.Name}.");
        return s.Knives.FirstOrDefault(k => k.Id == to && k.Dir == dir)?.At ?? throw new CommandException($"The knife {to} does not run the same way on {s.Storey.Name}.");
    }

    /// <summary>The storey an op names (<c>storeyId</c>), else the lowest the knife is on.</summary>
    static ShellStorey StoreyOf(ShellRead read, JsonObject op, string? knife) =>
        read.Storeys.FirstOrDefault(s => s.Storey.Id == (string?)op["storeyId"] && (knife == null || s.Knives.Any(k => k.Id == knife)))
        ?? (knife != null ? read.Storeys.FirstOrDefault(s => s.Knives.Any(k => k.Id == knife)) : null)
        ?? throw new CommandException(knife != null ? $"The knife {knife} is not placed on any storey." : "The shell has no footprint on that storey.");

    /// <summary>
    /// The ops on a dimension (decision 3848), on a copy of the spec:
    /// <list type="bullet">
    /// <item><c>{op: "setDim", id | side, to, value, storeyId?}</c>: the knife (or the side) moved so that it is <c>value</c> m from
    /// <c>to</c>, on the side of it where it is: exact, never put on the module; a knife with a reference keeps it, its offset
    /// changed; a free knife is put there (exact when off the module); a side is pushed;</item>
    /// <item><c>{op: "lock", id, to, storeyId?}</c>: the dimension to <c>to</c> made the knife's reference, at the distance it is,
    /// kept by the padlock (Adjust holds it); a side is kept as <c>face:N</c> when it is the storey's outermost that way, so each
    /// storey follows its own; a loop is refused, naming it;</item>
    /// <item><c>{op: "unlock", id, storeyId?}</c>: the padlock opened: a knife on an axis keeps its axis and offset (Adjust may move
    /// it again); one following another knife or a side is set free where it stands.</item>
    /// </list>
    /// </summary>
    public static JsonObject Apply(JsonObject o, JsonObject op, ShellRead read, IModelView m)
    {
        var kind = (string?)op["op"];
        if (kind == "setDim" && (string?)op["side"] is { Length: > 0 } sideId)
        {
            var s = StoreyOf(read, op, null);
            var seg = Segment(s, sideId);
            var value = Value(op);
            var t = TargetAt(s, read, seg.Dir, To(op));
            var sign = seg.At - t >= 0 ? 1 : -1;
            var p = s.Rings[seg.Ring].Points;
            var outward = ShellFootprints.Outward(p[seg.Side], p[(seg.Side + 1) % p.Count]);
            var by = (t + sign * value - seg.At) * (seg.Dir == 'x' ? outward.X : outward.Y);
            if (Math.Abs(by) < 1e-9) return o;
            return ShellModel.Apply(o, new JsonObject { ["op"] = "push", ["storeyId"] = s.Storey.Id, ["segment"] = sideId, ["by"] = Math.Round(by, 6) }, read, m);
        }
        var id = (string?)op["id"] ?? throw new CommandException("Which knife? id.");
        if (id.StartsWith("ax.", StringComparison.Ordinal)) throw new CommandException("A grid axis is placed by the grid: move the axis itself.");
        var k = (o["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id) ?? throw new CommandException("There is no such knife.");
        var st = StoreyOf(read, op, id);
        var here = st.Knives.First(x => x.Id == id);
        if (here.Dir == 'd') throw new CommandException("A diagonal knife is placed by its two points in this stage: temporary dimensions are for knives across x or y.");
        switch (kind)
        {
            case "setDim":
            {
                var value = Value(op);
                var t = TargetAt(st, read, here.Dir, To(op));
                var sign = here.At - t >= 0 ? 1 : -1;
                var to = t + sign * value;
                if (here.ParentAt is { } from)
                {
                    // Kept on its reference (an axis, a value, a knife, a side): its offset from it changes, exactly.
                    var off = Math.Round(to - from, 6);
                    if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
                }
                else
                {
                    var at = Math.Round(to, 6);
                    k["at"] = at;
                    if (Math.Abs(ShellKnives.Snap(at, false) - at) > 1e-6) k["exact"] = true;
                }
                return ShellModel.Check(o, m);
            }
            case "lock":
            {
                var to = To(op);
                var t = TargetAt(st, read, here.Dir, to);
                var off = Math.Round(here.At - t, 6);
                foreach (var key in new[] { "axis", "value", "at", "ref", "offset", "exact" }) k.Remove(key);
                if (to.StartsWith("ax.", StringComparison.Ordinal)) k["axis"] = to[3..];
                else if (ShellRefs.IsSide(to)) k["ref"] = to.StartsWith("side:", StringComparison.Ordinal) ? ShellRefs.SideRef(st.Rings, to[5..], here.Dir) : to;
                else
                {
                    if (to == id) throw new CommandException($"{id} → {id}: a knife cannot follow itself.");
                    var desc = ShellRefs.Descendants((JsonArray)o["knives"]!, id);
                    if (desc.Contains(to))
                    {
                        // Name the loop: the knife, the chain down to the one asked for, back to the knife.
                        var chain = new List<string> { to };
                        var byId = ((JsonArray)o["knives"]!).OfType<JsonObject>().ToDictionary(x => (string)x["id"]!, StringComparer.Ordinal);
                        for (var cur = to; byId.TryGetValue(cur, out var ck) && (string?)ck["ref"] is { } up && up != id && chain.Count <= byId.Count; cur = up) chain.Add(up);
                        chain.Reverse();
                        throw new CommandException($"{ShellRefs.LoopText([id, .. chain, id])}: a line cannot follow what follows it.");
                    }
                    k["ref"] = to;
                }
                if (Math.Abs(off) > 1e-9) k["offset"] = off;
                k["lock"] = true;
                return ShellModel.Check(o, m);
            }
            case "unlock":
            {
                k.Remove("lock");
                if (k["ref"] != null)
                {
                    foreach (var key in new[] { "ref", "offset" }) k.Remove(key);
                    var at = Math.Round(here.At, 6);
                    k["at"] = at;
                    if (Math.Abs(ShellKnives.Snap(at, false) - at) > 1e-6) k["exact"] = true;
                }
                return ShellModel.Check(o, m);
            }
        }
        throw new CommandException("A dimension's edit is setDim, lock or unlock.");
    }

    static string To(JsonObject op) => (string?)op["to"] is { Length: > 0 } to ? to : throw new CommandException("To what? to: an axis (ax.B), a knife (k1), a side (side:l0s2) or a face (face:N).");

    static double Value(JsonObject op) => Json.Number(op["value"]) is { } v && double.IsFinite(v) && v >= 0 ? v : throw new CommandException("Type a distance of zero or more, in metres.");

    /// <summary>The dimensions as data, for scripts and the interface's tests.</summary>
    public static JsonArray ToJson(List<Dim> dims) => new([.. dims.Select(d => (JsonNode)new JsonObject
    {
        ["to"] = d.To, ["kind"] = d.Kind, ["name"] = d.Name, ["side"] = d.Side, ["at"] = d.At, ["value"] = d.Value, ["parent"] = d.Parent, ["locked"] = d.Locked,
    })]);
}
