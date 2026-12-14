using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// Which bars of a distribution a view draws (docs/plan-rebar-symbolic.md, decision 3478): all of them, the ends (the first, the
/// middle and the last, as <c>show: "ends"</c> always drew), one (the middle one, or the one at <see cref="Index"/> from the start),
/// <see cref="Count"/> in the middle, or a list of indices. Kept as <c>display</c> on a distribution, a rebar set or a set of free
/// bars, on a view over the element (<c>rebarDisplay</c>), and by kind in the project's settings; an old <c>show</c> reads as its mode.
/// </summary>
public sealed record BarDisplay(string Mode, int? Index = null, int Count = 3, IReadOnlyList<int>? Indices = null)
{
    public static readonly string[] Modes = ["all", "ends", "one", "middle", "list"];
    public const int MaxIndices = 200;

    public static readonly BarDisplay All = new("all");

    /// <summary>A display from what is kept: an object, or a mode alone (an old <c>show</c>); null when it is neither.</summary>
    public static BarDisplay? From(JsonNode? n)
    {
        switch (n)
        {
            case JsonValue v when v.TryGetValue<string>(out var s) && Modes.Contains(s):
                return new BarDisplay(s);
            case JsonObject o when (string?)o["mode"] is { } mode && Modes.Contains(mode):
            {
                int? index = Json.Number(o["index"]) is { } i ? (int)Math.Round(i) : null;
                var count = Json.Number(o["count"]) is { } c ? (int)Math.Round(c) : 3;
                var list = o["indices"] is JsonArray a ? a.Select(x => Json.Number(x)).OfType<double>().Select(x => (int)Math.Round(x)).ToList() : null;
                return new BarDisplay(mode, index, Math.Max(1, count), list);
            }
            default: return null;
        }
    }

    public JsonObject ToJson()
    {
        var o = new JsonObject { ["mode"] = Mode };
        if (Mode == "one" && Index is { } i) o["index"] = i;
        if (Mode == "middle") o["count"] = Count;
        if (Mode == "list") o["indices"] = new JsonArray([.. (Indices ?? []).Select(x => (JsonNode)x)]);
        return o;
    }

    /// <summary>
    /// The indices drawn of <paramref name="n"/> bars, in order: <c>ends</c> the first, the middle (n / 2) and the last when there are
    /// more than three; <c>one</c> the one at its index (from 0, the last when past it), else the middle one; <c>middle</c> its count
    /// about the middle (from n / 2 − count / 2, kept within); <c>list</c> its indices within the distribution, else the middle one.
    /// </summary>
    public IReadOnlyList<int> Pick(int n)
    {
        if (n <= 0) return [];
        switch (Mode)
        {
            case "ends": return n > 3 ? [0, n / 2, n - 1] : Enumerable.Range(0, n).ToList();
            case "one": return [Index is { } i ? Math.Clamp(i, 0, n - 1) : n / 2];
            case "middle":
            {
                var c = Math.Clamp(Count, 1, n);
                var s = Math.Clamp(n / 2 - c / 2, 0, n - c);
                return Enumerable.Range(s, c).ToList();
            }
            case "list":
            {
                var kept = (Indices ?? []).Where(i => i >= 0 && i < n).Distinct().Order().ToList();
                return kept.Count > 0 ? kept : [n / 2];
            }
            default: return Enumerable.Range(0, n).ToList();
        }
    }

    /// <summary>
    /// A display from a command, checked: a mode alone ("one"), or {mode, index?, count?, indices?}; null takes it away (back to
    /// inheriting). Returns the object to keep, or null for none.
    /// </summary>
    public static JsonObject? Checked(JsonNode? n)
    {
        if (n == null) return null;
        if (n is JsonValue v && v.TryGetValue<string>(out var mode0)) n = new JsonObject { ["mode"] = mode0 };
        if (n is not JsonObject o) throw new CommandException("A display is a mode (all, ends, one, middle, list) or {mode, index, count, indices}.");
        var mode = (string?)o["mode"] ?? "";
        if (!Modes.Contains(mode)) throw new CommandException("A distribution shows all its bars, its ends, one, some in the middle (middle) or those listed (list).");
        if (o["index"] is { } ix && !(Json.Number(ix) is { } iv && iv >= 0)) throw new CommandException("Which bar is shown is counted from 0 at the start.");
        if (o["count"] is { } cx && !(Json.Number(cx) is { } cv && cv >= 1 && cv <= 1000)) throw new CommandException("Shown in the middle: 1 to 1000 bars.");
        if (o["indices"] is { } lx)
        {
            if (lx is not JsonArray la || la.Count > MaxIndices || la.Any(x => !(Json.Number(x) is { } xv && xv >= 0)))
                throw new CommandException($"The bars shown are a list of up to {MaxIndices} indices, from 0 at the start.");
        }
        var d = From(o)!;
        return d.ToJson();
    }
}

/// <summary>Where a distribution's display comes from, and which copies of a free bar set a view draws.</summary>
public static class RebarDisplay
{
    public const string Key = "display";
    /// <summary>On a view: <c>{"&lt;element id&gt;": display}</c>, over the element's own.</summary>
    public const string ViewKey = "rebarDisplay";
    /// <summary>The kinds the project's settings keep a display for.</summary>
    public static readonly string[] Kinds = ["runs", "sets", "freeSets"];

    /// <summary>What a kind shows when nothing says otherwise: a distribution all its bars, a rebar set its middle one (as before), a free set all (as before).</summary>
    public static BarDisplay Default(string kind) => kind == "sets" ? new BarDisplay("one") : BarDisplay.All;

    /// <summary>The display of <paramref name="e"/> in <paramref name="view"/>: the view's for it, the element's (<c>display</c>, else an old <c>show</c>), the project's by kind, the default.</summary>
    public static BarDisplay Of(Entity e, string kind, RebarSettings st, Entity? view = null) =>
        (view?.Attrs[ViewKey] is JsonObject vo ? BarDisplay.From(vo[e.Id]) : null)
        ?? BarDisplay.From(e.Attrs[Key]) ?? BarDisplay.From(e.Attrs["show"])
        ?? (st.Display.TryGetValue(kind, out var p) ? BarDisplay.From(p) : null) ?? Default(kind);

    /// <summary>
    /// A command's <c>display</c> (or old <c>show</c>) written on an element's attributes: a display replaces any <c>show</c>, null
    /// takes both away; a <c>show</c> is kept as before (<paramref name="showDefault"/> not written).
    /// </summary>
    public static void Write(JsonObject attrs, JsonObject a, string showDefault, string what)
    {
        if (a.ContainsKey("show"))
        {
            var sh = (string?)a["show"] ?? showDefault;
            if (!Rebars.Shows.Contains(sh)) throw new CommandException($"{what} shows all its bars, its ends, or one.");
            if (sh == showDefault) attrs.Remove("show"); else attrs["show"] = sh;
            attrs.Remove(Key);
        }
        if (a.ContainsKey(Key))
        {
            if (BarDisplay.Checked(a[Key]) is { } d) attrs[Key] = d; else attrs.Remove(Key);
            attrs.Remove("show");
        }
    }

    // ─── Free bar sets ─────────────────────────────────────────────────────

    /// <summary>The kind a free bar's display and label are of: a set's when it has copies, else a bar's.</summary>
    public static string FreeKind(Entity e) => FreeBars.Count(e) > 1 ? "freeSets" : "bars";

    /// <summary>
    /// Whether a view sees a set face on, as a symbolic display asks: the way the set is laid (its first copy to its last) is seen
    /// (half its length at least), and so is the bar (its polygon's projection three tenths of its length at least). Seen any other
    /// way (the bars cut into dots, or lying behind one another looking along the set), every bar is drawn.
    /// </summary>
    public static bool FaceOn(IReadOnlyList<Vec3> nominal, IReadOnlyList<BarCopy> copies, Vec3 right, Vec3 up)
    {
        if (copies.Count < 2) return false;
        double Seen(Vec3 v) => Math.Sqrt(Vec3.Dot(v, right) * Vec3.Dot(v, right) + Vec3.Dot(v, up) * Vec3.Dot(v, up));
        var spread = copies[^1].By - copies[0].By;
        if (spread.Length < 1e-9 || Seen(spread) < 0.5 * spread.Length) return false;
        double total = 0, seen = 0;
        for (var i = 0; i + 1 < nominal.Count; i++)
        {
            var s = nominal[i + 1] - nominal[i];
            total += s.Length;
            seen += Seen(s);
        }
        return total > 1e-9 && seen >= 0.3 * total;
    }

    /// <summary>The copies of a free bar set a view with these axes draws, or null for all of them (not symbolic, or not face on).</summary>
    public static IReadOnlyList<int>? ShownCopies(FreeBarShape shape, IReadOnlyList<BarCopy> copies, BarDisplay d, Vec3 right, Vec3 up)
    {
        if (copies.Count < 2 || d.Mode == "all") return null;
        if (!FaceOn(shape.Nominal, copies, right, up)) return null;
        var picked = d.Pick(copies.Count);
        return picked.Count == copies.Count ? null : picked;
    }

    /// <summary>The axes a drawing view looks with (its right and up), or null for a view that is not a plan, a section or an elevation.</summary>
    public static (Vec3 Right, Vec3 Up)? Axes(IQueryContext q, Entity view)
    {
        switch (view.Str("kind") ?? "plan")
        {
            case "plan": return (new Vec3(1, 0, 0), new Vec3(0, 1, 0));
            case "elevation":
            {
                if (Views.Look(view) is not { } look) return null;
                var d = look.Normalized();
                return (new Vec3(d.Y, -d.X, 0), Vec3.UnitZ);
            }
            case "section":
                return Views.Spec(q.Model, view, [], q.Services).Spec?.Frame is { } f ? (f.Right, f.Up) : null;
            default: return null;
        }
    }

    /// <summary>
    /// What a view's drawing keeps of each set's copies, worked out once per model revision, view and set: a set of 4,000 copies
    /// asks it 4,000 times while its parts are gathered.
    /// </summary>
    sealed class Memo
    {
        long _revision = long.MinValue;
        RebarSettings? _settings;
        readonly Dictionary<string, (Vec3 Right, Vec3 Up)?> _axes = [];
        readonly Dictionary<(string View, string Element), HashSet<int>?> _shown = [];

        public HashSet<int>? Shown(IQueryContext q, Entity view, Entity e)
        {
            lock (this)
            {
                var m = q.Model;
                if (m.Revision != _revision) { _revision = m.Revision; _settings = null; _axes.Clear(); _shown.Clear(); }
                if (_shown.TryGetValue((view.Id, e.Id), out var known)) return known;
                HashSet<int>? result = null;
                if (FreeBars.Count(e) > 1)
                {
                    _settings ??= RebarSettings.Of(m);
                    var d = Of(e, "freeSets", _settings, view);
                    if (d.Mode != "all")
                    {
                        if (!_axes.TryGetValue(view.Id, out var axes)) _axes[view.Id] = axes = Axes(q, view);
                        if (axes is var (right, up))
                        {
                            try
                            {
                                var shape = FreeBars.ShapeOf(m, e);
                                if (ShownCopies(shape, FreeBars.Copies(e, shape), d, right, up) is { } picked) result = [.. picked];
                            }
                            catch (CommandException) { }
                        }
                    }
                }
                _shown[(view.Id, e.Id)] = result;
                return result;
            }
        }
    }

    static readonly ConditionalWeakTable<IModelView, Memo> Memos = new();

    /// <summary>The copies of a free bar set a view draws (null: all), as its drawing's parts are kept.</summary>
    public static HashSet<int>? ShownIn(IQueryContext q, Entity view, Entity e) => Memos.GetValue(q.Model, _ => new Memo()).Shown(q, view, e);

    /// <summary>
    /// The copies a symbolic display leaves out of a plan, a section or an elevation (decision 3478): never drawn, so the hidden-line
    /// pass never sees them; a 3D view, the quantities, the schedule and the exports keep every bar.
    /// </summary>
    public sealed class PartFilter : IViewPartFilter
    {
        public bool Hides(IQueryContext q, Entity view, Entity element, string? partKey)
        {
            if (element.Class != FreeBars.Class || partKey == null || !partKey.StartsWith("bar:", StringComparison.Ordinal)) return false;
            if ((view.Str("kind") ?? "plan") is not ("plan" or "section" or "elevation")) return false;
            if (!FreeBars.Is(element) || ShownIn(q, view, element) is not { } shown) return false;
            return int.TryParse(partKey.AsSpan(4), NumberStyles.Integer, CultureInfo.InvariantCulture, out var k) && !shown.Contains(k);
        }
    }

    // ─── Picking the shown bar ─────────────────────────────────────────────

    /// <summary>The index of the chain (of points in the view) nearest to <paramref name="at"/>.</summary>
    public static int Nearest(IReadOnlyList<IReadOnlyList<Vec2>> chains, Vec2 at)
    {
        var best = -1;
        var bestD = double.PositiveInfinity;
        for (var k = 0; k < chains.Count; k++)
        {
            var c = chains[k];
            if (c.Count == 0) continue;
            var q = c.Count == 1 ? c[0] : RebarModule.Nearest(c, at, c[0]);
            var d = (q - at).Length;
            if (d < bestD - 1e-12) { bestD = d; best = k; }
        }
        return best;
    }

    /// <summary>
    /// A display with the bar at <paramref name="index"/> chosen: the one shown; with <paramref name="add"/>, put in (or taken out of)
    /// the list of those shown, which starts from what is shown now.
    /// </summary>
    public static BarDisplay Chosen(BarDisplay now, int n, int index, bool add)
    {
        if (!add) return new BarDisplay("one", index);
        var list = now.Pick(n).ToList();
        if (list.Contains(index)) { if (list.Count > 1) list.Remove(index); }
        else list.Add(index);
        return new BarDisplay("list", Indices: [.. list.Order()]);
    }

    /// <summary>
    /// The display set from a command: {id, viewId?, display} — on the view for that element when a view is named, else on the
    /// element; null takes it away (back to inheriting).
    /// </summary>
    public static void Set(ICommandContext ctx, Entity e, Entity? view, JsonNode? display)
    {
        var d = BarDisplay.Checked(display);
        if (view != null)
        {
            var attrs = view.CloneAttrs();
            if (attrs[ViewKey] is not JsonObject map) attrs[ViewKey] = map = new JsonObject();
            if (d != null) map[e.Id] = d; else map.Remove(e.Id);
            if (map.Count == 0) attrs.Remove(ViewKey);
            ctx.Replace(view.With(attrs: attrs));
            return;
        }
        var ea = e.CloneAttrs();
        if (d != null) ea[Key] = d; else ea.Remove(Key);
        ea.Remove("show");
        ctx.Replace(e.With(attrs: ea));
    }
}
