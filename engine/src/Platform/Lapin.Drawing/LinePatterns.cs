using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drawing.Hatch;
using Lapin.Drawing.Views;
using Lapin.Geometry;

namespace Lapin.Drawing;

/// <summary>
/// One element of a complex line type (forum topic 372, decision 1110; docs/plan-complex-line-types.md), all sizes in its type's
/// millimetres: of paper, or of the model when the type is sized on the model (<see cref="LineTypeDef.Sizing"/>, decision 2371).
/// <para>
/// Marks, laid once per repeat of the pattern at <see cref="At"/> along it (then <see cref="X"/> along and <see cref="Y"/> to the
/// left of the line): <c>text</c> (<see cref="Text"/>, <see cref="Size"/> its height, written in the project's drafting font),
/// <c>circle</c> (<see cref="Size"/> across), <c>cross</c>, <c>tick</c> (a stroke across the line) and <c>box</c>
/// (<see cref="Length"/> along, <see cref="Size"/> across); <see cref="Fill"/> fills a circle or a box. <see cref="Rotation"/>
/// turns a mark (degrees), <see cref="Rotate"/> says from what: <c>relative</c> to the line (AutoCAD's R=), <c>upright</c>
/// (U=: turned over when it would read upside down) or <c>absolute</c> (A=: from the paper's x axis). A text is always kept
/// readable, as every text a drawing writes (<see cref="Turning"/>), unless it is absolute.
/// </para>
/// <para>
/// Runs, which take the line's place along its whole length, <see cref="Size"/> across and <see cref="Length"/> a cycle
/// (stretched so a whole number of cycles fills the line, so it ends cleanly): <c>zigzag</c>, <c>wave</c>, <c>batting</c>
/// (insulation: the batt's loops between two faces <see cref="Size"/> apart, as the BATT hatch draws them, <see cref="BattHatch"/>)
/// and <c>band</c> (waterproofing: two edges <see cref="Size"/> apart, its cycles half filled, half empty).
/// </para>
/// </summary>
public sealed record LineElement(string Kind, double At = 0, double Size = 2.5, double? Length = null, string? Text = null,
    double X = 0, double Y = 0, double Rotation = 0, string Rotate = "relative", bool Fill = false)
{
    public static readonly string[] Marks = ["text", "circle", "cross", "tick", "box"];
    public static readonly string[] Runs = ["zigzag", "wave", "batting", "band"];
    public static readonly string[] Kinds = [.. Marks, .. Runs];
    public static readonly string[] Rotations = ["relative", "upright", "absolute"];
    public const int MaxElements = 12, MaxText = 32;
    /// <summary>Sanity limits, wide enough for a type sized on the model (millimetres of the model: a batt 200 mm thick, a cycle of a metre).</summary>
    public const double MaxSize = 1000, MaxLength = 5000, MaxOffset = 1000;

    public bool IsRun() => Runs.Contains(Kind);

    /// <summary>A run's cycle (paper mm): its own length, else one in proportion to its width.</summary>
    public double CycleMm() => Length is { } l && l > 0 ? l : Kind switch { "band" => Size * 2, "wave" => Size * 2, _ => Size * 1.6 };

    public JsonObject ToJson()
    {
        static JsonNode N(double v) => Math.Round(v, 4);
        var o = new JsonObject { ["kind"] = Kind };
        if (Kind == "text") o["text"] = Text ?? "";
        if (!IsRun()) o["at"] = N(At);
        o["size"] = N(Size);
        if (Length is { } l) o["length"] = N(l);
        if (X != 0) o["x"] = N(X);
        if (Y != 0) o["y"] = N(Y);
        if (Rotation != 0) o["rotation"] = N(Rotation);
        if (Rotate != "relative") o["rotate"] = Rotate;
        if (Fill) o["fill"] = true;
        return o;
    }

    /// <summary>An element as a file or a command gives it, held to its limits; null when it is not one.</summary>
    public static LineElement? Read(JsonNode? n)
    {
        if (n is not JsonObject o || (string?)(o["kind"] as JsonValue) is not { } kind || !Kinds.Contains(kind)) return null;
        double Num(string key, double fallback, double lo, double hi) => Lapin.Model.Json.Number(o[key]) is { } v && double.IsFinite(v) ? Math.Clamp(v, lo, hi) : fallback;
        var text = o["text"] is JsonValue tv && tv.TryGetValue<string>(out var ts) ? ts : null;
        if (kind == "text" && (text = text?.Trim()) is not { Length: > 0 }) return null;
        if (text is { Length: > MaxText }) text = text[..MaxText];
        var size = Num("size", 2.5, 0.1, MaxSize);
        double? length = Lapin.Model.Json.Number(o["length"]) is { } lv && double.IsFinite(lv) && lv > 0 ? Math.Clamp(lv, 0.1, MaxLength) : null;
        var rotate = (string?)(o["rotate"] as JsonValue) is { } r && Rotations.Contains(r) ? r : "relative";
        return new LineElement(kind, Num("at", 0, 0, MaxLength), size, length, kind == "text" ? text : null,
            Num("x", 0, -MaxOffset, MaxOffset), Num("y", 0, -MaxOffset, MaxOffset), Num("rotation", 0, -360, 360), rotate,
            o["fill"] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f && kind is "circle" or "box");
    }
}

/// <summary>
/// Complex line types laid along a line (forum topic 372, decision 1110): the one implementation every drawing uses (plans,
/// sections, drafting views, sheets, PDF, SVG, DXF and the screen, which all draw the engine's pens), so a line prints as it
/// shows. A line type with elements (<see cref="LineTypeDef.Elements"/>) is laid here as plain geometry: its dashes as solid
/// strokes (so a text sits in its gap whatever the renderer), its runs and marks as strokes, fills and texts. A line type of
/// dashes alone is not laid here: its dashes go on to the renderers as before.
/// <para>
/// Lines follow their path continuously: a run's points are taken along the path (s) and across it (y), each mapped through
/// the path's mitred frame, so a zigzag, a wave, a batt or a band turns a polyline's corners and bends round an arc's chords
/// (the one rule for curves, <see cref="Chords"/>), and ends on whole cycles at the line's two ends.
/// </para>
/// </summary>
public static class LinePatterns
{
    /// <summary>What a laid line draws, in the line's own units: strokes (polylines), filled loops and texts.</summary>
    public sealed class Laid
    {
        public List<List<Vec2>> Strokes { get; } = [];
        public List<IReadOnlyList<Vec2>> Fills { get; } = [];
        public List<PenText> Texts { get; } = [];
    }

    /// <summary>The repeat a pattern of marks without dashes takes (paper mm) when it gives none.</summary>
    public const double DefaultRepeat = 20;
    /// <summary>The most repeats or cycles laid along one line; past it the line is drawn plain (a pattern of a hundredth of a millimetre across a site).</summary>
    public const int MaxRepeats = 20_000;

    /// <summary>
    /// Lapin's own complex line types, beside its dashed ones (forum topic 372): insulation batting, a zigzag and waterproofing.
    /// A project's line type of the same name is drawn in their place (its own is the narrower).
    /// </summary>
    public static readonly IReadOnlyList<LineTypeDef> Builtin =
    [
        new("batting", "batting", [], "Batting: insulation, loops between its faces") { Elements = [new LineElement("batting", Size: 10)] },
        new("zigzag", "zigzag", [], "Zigzag: a break line, a flexible duct") { Elements = [new LineElement("zigzag", Size: 2.5, Length: 4)] },
        new("waterproofing", "waterproofing", [], "Waterproofing: a band of filled and empty strokes") { Elements = [new LineElement("band", Size: 1.5, Length: 6)] },
    ];

    public static bool IsBuiltin(string? name) => name != null && Builtin.Any(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The complex line type of a name: the project's own of that name when it has elements, else Lapin's; null when the name is one of dashes alone.</summary>
    public static LineTypeDef? Find(string? name, IReadOnlyList<LineTypeDef>? own)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (own?.FirstOrDefault(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)) is { } mine) return mine.HasElements() ? mine : null;
        return Builtin.FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>The pattern's repeat (paper mm): its dashes' length, else its own repeat, else <see cref="DefaultRepeat"/>.</summary>
    public static double RepeatMm(LineTypeDef def) =>
        def.Dashes.Length >= 2 && def.Dashes.Sum() is var sum && sum > 0 ? sum : def.Repeat is { } r && r > 0 ? r : DefaultRepeat;

    /// <summary>
    /// A line type laid along <paramref name="path"/> (a polyline in the drawing's units; a closed one repeats its first point at
    /// its end), <paramref name="k"/> drawing units a paper millimetre; <paramref name="font"/> the drafting texts' font.
    /// <paramref name="scale"/>: the view's scale (its denominator), which a type sized on the model (<see cref="LineTypeDef.Sizing"/>
    /// "model": its sizes are millimetres of the model, as AutoCAD's line types in model space and the BATT hatch) needs to turn
    /// them into the drawing's units; a type sized on paper (the default) keeps its sizes on paper whatever the scale.
    /// </summary>
    public static Laid Lay(IReadOnlyList<Vec2> path, LineTypeDef def, double k, string font = "sans", double scale = 0)
    {
        var o = new Laid();
        if (!(k > 0)) return o;
        // Drawing units a millimetre of the type's: on paper, or on the model at the view's scale.
        var u = OnModel(def) && scale > 0 ? k / scale : k;
        var runs = (def.Elements ?? []).Where(e => e.IsRun()).ToList();
        var marks = (def.Elements ?? []).Where(e => !e.IsRun()).ToList();
        var frame = PathFrame.Of(path, runs.Count == 0 ? 0 : runs.Max(r => Math.Abs(r.Y) + r.Size / 2) * u);
        if (frame == null) return o;
        var T = frame.Total;
        var repeat = RepeatMm(def) * u;

        // The line itself: a run takes its place; else its dashes as strokes, else the whole path.
        if (runs.Count == 0)
        {
            if (def.Dashes.Length >= 2 && T / repeat < MaxRepeats) Dashed(frame, def.Dashes, u, o);
            else o.Strokes.Add(frame.Stroke([(0, 0), (T, 0)]));
        }
        foreach (var run in runs) Run(frame, run, u, o);
        if (marks.Count > 0 && T / repeat < MaxRepeats)
            foreach (var m in marks) Marks(frame, m, repeat, u, u / k, font, o);
        return o;
    }

    /// <summary>Whether a line type's sizes are millimetres of the model (else of paper).</summary>
    public static bool OnModel(LineTypeDef def) => def.Sizing == LineTypeDef.Model;

    static void Dashed(PathFrame f, double[] dashes, double k, Laid o)
    {
        var s = 0.0;
        for (var i = 0; s < f.Total; i++)
        {
            var len = dashes[i % dashes.Length] * k;
            if (i % 2 == 0) o.Strokes.Add(f.Stroke([(s, 0), (Math.Min(f.Total, s + len), 0)]));
            s += len;
            if (!(len > 0)) break;
        }
    }

    /// <summary>How many whole cycles of <paramref name="cycle"/> fill <paramref name="total"/>, and the cycle stretched to fit them.</summary>
    static (int N, double Cycle) Fit(double total, double cycle)
    {
        var n = Math.Max(1, (int)Math.Round(total / Math.Max(cycle, 1e-12)));
        n = Math.Min(n, MaxRepeats);
        return (n, total / n);
    }

    static void Run(PathFrame f, LineElement e, double k, Laid o)
    {
        var T = f.Total;
        var a = e.Size * k / 2;
        var y0 = e.Y * k;
        var (n, c) = Fit(T, e.CycleMm() * k);
        switch (e.Kind)
        {
            case "zigzag":
            {
                // From the line, up to one side, across to the other, back to the line: a whole cycle each.
                var pts = new List<(double, double)>(4 * n + 1) { (0, y0) };
                for (var j = 0; j < n; j++)
                {
                    var s = j * c;
                    pts.Add((s + c / 4, y0 + a)); pts.Add((s + 3 * c / 4, y0 - a)); pts.Add((s + c, y0));
                }
                o.Strokes.Add(f.Stroke(pts));
                break;
            }
            case "wave":
            {
                // A sine over each cycle, cut by the one rule for curves at its crests' curvature.
                var w = 2 * Math.PI / c;
                var crest = a > 0 ? 1 / (a * w * w) : 1;
                var per = Math.Clamp(Chords.Count(crest, 2 * Math.PI, 12), 12, 64);
                var pts = new List<(double, double)>(n * per + 1);
                for (var i = 0; i <= n * per; i++) { var s = T * i / (n * per); pts.Add((s, y0 + a * Math.Sin(w * s))); }
                o.Strokes.Add(f.Stroke(pts));
                break;
            }
            case "batting":
                // The BATT hatch's loops, between faces a apart either side of the line, whole loops from end to end; more of
                // them than MaxRepeats (a line thousands of km long, in-app report #316) and the line is drawn plain.
                if (a > 0 && BattHatch.Fit(T, a).Count > MaxRepeats) { o.Strokes.Add(f.Stroke([(0, y0), (T, y0)])); break; }
                foreach (var stroke in BattHatch.Strokes(0, T, a))
                    o.Strokes.Add(f.Stroke([.. stroke.Select(p => (p.X, y0 + p.Y))]));
                break;
            case "band":
            {
                o.Strokes.Add(f.Stroke([(0, y0 + a), (T, y0 + a)]));
                o.Strokes.Add(f.Stroke([(0, y0 - a), (T, y0 - a)]));
                if (!f.Closed)
                {
                    o.Strokes.Add(f.Stroke([(0, y0 - a), (0, y0 + a)]));
                    o.Strokes.Add(f.Stroke([(T, y0 - a), (T, y0 + a)]));
                }
                // Each cycle's first half filled.
                for (var j = 0; j < n; j++)
                {
                    var (s0, s1) = (j * c, j * c + c / 2);
                    var loop = f.Stroke([(s0, y0 + a), (s1, y0 + a)]);
                    var under = f.Stroke([(s0, y0 - a), (s1, y0 - a)]);
                    under.Reverse();
                    loop.AddRange(under);
                    o.Fills.Add(loop);
                }
                break;
            }
        }
    }

    static void Marks(PathFrame f, LineElement e, double repeat, double k, double paper, string font, Laid o)
    {
        var T = f.Total;
        var eps = 1e-9 * Math.Max(1, T);
        for (var r = 0; r < MaxRepeats; r++)
        {
            var s = r * repeat + e.At * k;
            if (s > T + eps) break;
            var (at, tangent) = f.At(Math.Min(s, T));
            var normal = tangent.Perp;
            var lineDeg = Math.Atan2(tangent.Y, tangent.X) * 180 / Math.PI;
            var deg = e.Rotate == "absolute" ? e.Rotation : lineDeg + e.Rotation;
            if (e.Rotate == "upright" && !Turning.Readable(deg)) deg += 180;
            var origin = at + tangent * (e.X * k) + normal * (e.Y * k);
            var rad = deg * Math.PI / 180;
            var u = new Vec2(Math.Cos(rad), Math.Sin(rad));
            var v = u.Perp;
            var half = e.Size * k / 2;
            switch (e.Kind)
            {
                case "text":
                {
                    // As AutoCAD lays a text: its start and baseline at the point; turned over on its own footprint when it would read upside down.
                    var t = new PenText(origin, e.Text ?? "", e.Size * paper, Turning.Normalize(deg), "start", "bottom", Font: font);
                    if (e.Rotate != "absolute" && !Turning.Readable(deg))
                        t = t with { At = origin + v * (e.Size * k), Angle = Turning.Normalize(deg + 180), Anchor = "end" };
                    o.Texts.Add(t);
                    break;
                }
                case "circle":
                {
                    var ring = Chords.Ring(origin, half);
                    if (e.Fill) o.Fills.Add(ring);
                    o.Strokes.Add([.. ring, ring[0]]);
                    break;
                }
                case "cross":
                {
                    var (d1, d2) = ((u + v) * (half / Math.Sqrt(2)), (u - v) * (half / Math.Sqrt(2)));
                    o.Strokes.Add([origin - d1, origin + d1]);
                    o.Strokes.Add([origin - d2, origin + d2]);
                    break;
                }
                case "tick":
                    o.Strokes.Add([origin - v * half, origin + v * half]);
                    break;
                case "box":
                {
                    var along = (e.Length ?? e.Size) * k / 2;
                    List<Vec2> box = [origin - u * along - v * half, origin + u * along - v * half, origin + u * along + v * half, origin - u * along + v * half];
                    if (e.Fill) o.Fills.Add(box);
                    o.Strokes.Add([.. box, box[0]]);
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Segments drawn in one pen (an element's plan lines, in no order) chained into polylines through their shared ends
    /// (within <paramref name="tol"/>), so a pattern runs on round a wall's corner instead of starting again on each segment.
    /// </summary>
    public static List<List<Vec2>> Chain(IReadOnlyList<(Vec2 A, Vec2 B)> segments, double tol = 1e-6)
    {
        (long, long) Key(Vec2 p) => ((long)Math.Round(p.X / tol), (long)Math.Round(p.Y / tol));
        var at = new Dictionary<(long, long), List<int>>();
        for (var i = 0; i < segments.Count; i++)
        {
            foreach (var p in new[] { segments[i].A, segments[i].B })
            {
                if (!at.TryGetValue(Key(p), out var list)) at[Key(p)] = list = [];
                list.Add(i);
            }
        }
        var used = new bool[segments.Count];
        var o = new List<List<Vec2>>();
        int? Next(Vec2 end) => at.TryGetValue(Key(end), out var list) ? list.FirstOrDefault(j => !used[j], -1) is var j && j >= 0 ? j : null : null;
        for (var i = 0; i < segments.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            var chain = new LinkedList<Vec2>([segments[i].A, segments[i].B]);
            // On from its end, then back from its start.
            while (Next(chain.Last!.Value) is { } j) { used[j] = true; chain.AddLast(Key(segments[j].A) == Key(chain.Last.Value) ? segments[j].B : segments[j].A); }
            while (Next(chain.First!.Value) is { } j) { used[j] = true; chain.AddFirst(Key(segments[j].A) == Key(chain.First.Value) ? segments[j].B : segments[j].A); }
            o.Add([.. chain]);
        }
        return o;
    }

    /// <summary>
    /// A pen drawn with a complex line type laid: its segments chained into lines and each line laid (<see cref="Lay"/>), the
    /// pen's segments then the laid strokes, its texts the laid ones; what is filled goes to <paramref name="fills"/> (a pen of
    /// the line's colour). <paramref name="k"/>: drawing units a paper millimetre.
    /// </summary>
    public static void LayPen(Pen pen, LineTypeDef def, double k, Func<Pen> fills, string font = "sans", double scale = 0)
    {
        var lines = Chain(pen.Segments, Math.Max(1e-9, k * 1e-4));
        pen.Segments.Clear();
        Pen? fill = null;
        foreach (var line in lines)
        {
            var laid = Lay(line, def, k, font, scale);
            foreach (var s in laid.Strokes) for (var i = 0; i + 1 < s.Count; i++) pen.Segments.Add((s[i], s[i + 1]));
            pen.Texts.AddRange(laid.Texts);
            if (laid.Fills.Count > 0) (fill ??= fills()).Loops.AddRange(laid.Fills);
        }
    }

    /// <summary>
    /// A line type laid along a straight line of <paramref name="length"/> paper mm (or along <paramref name="path"/>, paper mm) for
    /// a preview: {segments, fills, texts}, y up; one sized on the model as at 1:<paramref name="scale"/>.
    /// </summary>
    public static JsonObject Preview(LineTypeDef def, double length, IReadOnlyList<Vec2>? path = null, string font = "sans", double scale = 100)
    {
        var laid = Lay(path ?? [new Vec2(0, 0), new Vec2(length, 0)], def, 1, font, scale);
        static JsonNode R(double v) => Math.Round(v, 3);
        return new JsonObject
        {
            ["strokes"] = new JsonArray([.. laid.Strokes.Select(s => (JsonNode)new JsonArray([.. s.SelectMany(p => new[] { R(p.X), R(p.Y) })]))]),
            ["fills"] = new JsonArray([.. laid.Fills.Select(s => (JsonNode)new JsonArray([.. s.SelectMany(p => new[] { R(p.X), R(p.Y) })]))]),
            ["texts"] = new JsonArray([.. laid.Texts.Select(t => (JsonNode)t.ToJson())]),
        };
    }

    /// <summary>
    /// A path as a frame to lay a pattern in: its length (s), and each point s along it and y to its left. Along a side the frame
    /// is square to it (the side's own normal); at each corner it turns in a short stretch either side of the vertex, its normal
    /// blended from the side's to the corner's mitred one (the bisector, lengthened so an offset line meets its neighbour at the
    /// corner), so an offset of a straight piece is exactly the mitred offset line and a run turns corners without breaking.
    /// The stretch is as long as the mitre moves the pattern's widest point along the side (<c>width</c>·tan of half the turn),
    /// so on the inside of a corner the pattern fans about the corner and on the outside it opens out, never folding back; it is
    /// held to half of each side (an arc's short chords). Before forum topic 372's third post the blend ran over the whole of
    /// each side, which sheared a run's loops and a band's stripes more and more towards each corner.
    /// </summary>
    sealed class PathFrame
    {
        readonly List<Vec2> _p;
        readonly double[] _s;
        // The frame's knots: between two of them the point and the normal both go linearly with s.
        readonly double[] _ks;
        readonly Vec2[] _kp, _km;
        public double Total { get; }
        public bool Closed { get; }

        PathFrame(List<Vec2> p, bool closed, double width)
        {
            _p = p;
            Closed = closed;
            _s = new double[p.Count];
            for (var i = 1; i < p.Count; i++) _s[i] = _s[i - 1] + (p[i] - p[i - 1]).Length;
            Total = _s[^1];
            var m = new Vec2[p.Count];
            var turn = new double[p.Count];
            Vec2 D(int seg) => (p[seg + 1] - p[seg]).Normalized();
            Vec2 N(int seg) => D(seg).Perp;
            for (var i = 0; i < p.Count; i++)
            {
                var (before, after) = (i > 0 ? i - 1 : closed ? p.Count - 2 : -1, i < p.Count - 1 ? i : closed ? 0 : -1);
                if (before < 0) { m[i] = N(after); continue; }
                if (after < 0) { m[i] = N(before); continue; }
                var (n1, n2) = (N(before), N(after));
                var bis = (n1 + n2).Normalized();
                var cos = Vec2.Dot(bis, n1);
                // A corner sharper than about 150° keeps a mitre four times the offset, no more.
                m[i] = (n1 + n2).Length < 1e-9 ? n1 : bis * (1 / Math.Max(0.25, cos));
                // How far along each side the mitre moves a point one unit across (tan of half the turn).
                turn[i] = Math.Max(Math.Abs(Vec2.Dot(m[i] - n1, D(before))), Math.Abs(Vec2.Dot(m[i] - n2, D(after))));
            }
            // Each corner's stretch, held to half of each side it touches.
            var half = new double[p.Count];
            for (var i = 0; i < p.Count; i++)
            {
                if (!(turn[i] > 0) || !(width > 0)) continue;
                var lb = i > 0 ? _s[i] - _s[i - 1] : closed ? Total - _s[^2] : 0;
                var la = i < p.Count - 1 ? _s[i + 1] - _s[i] : closed ? _s[1] : 0;
                half[i] = Math.Min(width * turn[i], Math.Min(lb, la) / 2);
            }
            if (closed) { var h = Math.Max(half[0], half[^1]); half[0] = half[^1] = h; }
            var ks = new List<double>(); var kp = new List<Vec2>(); var km = new List<Vec2>();
            void Knot(double s, Vec2 at, Vec2 normal)
            {
                if (ks.Count > 0 && s - ks[^1] < 1e-12 && (at - kp[^1]).Length < 1e-12 && (normal - km[^1]).Length < 1e-12) return;
                ks.Add(s); kp.Add(at); km.Add(normal);
            }
            for (var j = 0; j + 1 < p.Count; j++)
            {
                var (d, n, len) = (D(j), N(j), _s[j + 1] - _s[j]);
                Knot(_s[j], p[j], m[j]);
                if (half[j] > 1e-12) Knot(_s[j] + half[j], p[j] + d * half[j], n);
                if (half[j + 1] > 1e-12) Knot(_s[j + 1] - half[j + 1], p[j + 1] - d * half[j + 1], n);
                Knot(_s[j + 1], p[j + 1], m[j + 1]);
            }
            (_ks, _kp, _km) = ([.. ks], [.. kp], [.. km]);
        }

        /// <summary>A path's frame; <paramref name="width"/> the farthest the pattern goes from it (drawing units), which sets how long each corner's turn is.</summary>
        public static PathFrame? Of(IReadOnlyList<Vec2> path, double width = 0)
        {
            var p = new List<Vec2>(path.Count);
            foreach (var q in path) if (p.Count == 0 || (q - p[^1]).Length > 1e-12) p.Add(q);
            if (p.Count < 2) return null;
            var closed = p.Count > 3 && (p[0] - p[^1]).Length < 1e-9;
            if (closed) p[^1] = p[0];
            return new PathFrame(p, closed, width);
        }

        int Segment(double s)
        {
            var i = Array.BinarySearch(_s, s);
            if (i < 0) i = ~i - 1;
            return Math.Clamp(i, 0, _p.Count - 2);
        }

        int Knot(double s)
        {
            var i = Array.BinarySearch(_ks, s);
            if (i < 0) i = ~i - 1;
            return Math.Clamp(i, 0, _ks.Length - 2);
        }

        /// <summary>The point <paramref name="s"/> along and <paramref name="y"/> to the left.</summary>
        public Vec2 Map(double s, double y)
        {
            var j = Knot(s);
            var len = _ks[j + 1] - _ks[j];
            var u = len > 0 ? Math.Clamp((s - _ks[j]) / len, 0, 1) : 0;
            var p = _kp[j] + (_kp[j + 1] - _kp[j]) * u;
            if (y == 0) return p;
            var m = _km[j] + (_km[j + 1] - _km[j]) * u;
            return p + m * y;
        }

        /// <summary>The point <paramref name="s"/> along the path and the path's direction there.</summary>
        public (Vec2 At, Vec2 Tangent) At(double s)
        {
            var j = Segment(s);
            return (Map(s, 0), (_p[j + 1] - _p[j]).Normalized());
        }

        /// <summary>
        /// A stroke given along the path (s, y) as a polyline in the drawing: broken at each of the path's corners it passes
        /// (so it turns with the path) and, off the path, at each knot of the frame, a piece across a corner's turn cut finer
        /// (the frame is not straight there).
        /// </summary>
        public List<Vec2> Stroke(IReadOnlyList<(double S, double Y)> pts)
        {
            var o = new List<Vec2>(pts.Count + 4);
            if (pts.Count == 0) return o;
            o.Add(Map(pts[0].S, pts[0].Y));
            for (var i = 1; i < pts.Count; i++)
            {
                var (a, b) = (pts[i - 1], pts[i]);
                if (a.Y != 0 || b.Y != 0)
                {
                    var (lo, hi) = a.S < b.S ? (a.S, b.S) : (b.S, a.S);
                    var breaks = new List<double>();
                    for (var v = 1; v < _ks.Length - 1; v++) if (_ks[v] > lo + 1e-12 && _ks[v] < hi - 1e-12) breaks.Add(_ks[v]);
                    // A piece over a stretch whose two ends' normals differ bends there: a few points more.
                    if (a.Y != b.Y)
                    {
                        var (ja, jb) = (Knot(lo), Knot(hi));
                        for (var j = ja; j <= jb; j++)
                        {
                            if ((_km[j] - _km[j + 1]).Length < 1e-9) continue;
                            var (s0, s1) = (Math.Max(lo, _ks[j]), Math.Min(hi, _ks[j + 1]));
                            if (!(s1 > s0)) continue;
                            for (var q = 1; q < 4; q++) breaks.Add(s0 + (s1 - s0) * q / 4);
                        }
                    }
                    breaks.Sort();
                    if (a.S > b.S) breaks.Reverse();
                    foreach (var s in breaks)
                    {
                        var t = Math.Abs(b.S - a.S) > 0 ? (s - a.S) / (b.S - a.S) : 0;
                        o.Add(Map(s, a.Y + (b.Y - a.Y) * t));
                    }
                }
                else
                    for (var v = 1; v < _s.Length - 1; v++)
                    {
                        var vs = a.S < b.S ? _s[v] : _s[_s.Length - 1 - v];
                        if ((vs - a.S) * (vs - b.S) < 0) o.Add(_p[a.S < b.S ? v : _s.Length - 1 - v]);
                    }
                o.Add(Map(b.S, b.Y));
            }
            return o;
        }
    }

    internal static string F(double v) => v.ToString("0.####", CultureInfo.InvariantCulture);
}
