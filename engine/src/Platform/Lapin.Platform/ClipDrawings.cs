using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Export;
using Lapin.Drawing.Hatch;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A clip's drawing (forum topic 619): the model elements of a copy as the view they were copied in draws them, carried in the clip
/// so a drafting view of any project takes them as a detail of ordinary drafting.
///
/// <para>Made when the copy names its view (<c>clip.copy</c>'s <c>viewId</c>) and that view is a 2D view of the model (a plan, a
/// section, an elevation, a detail): the engine draws that view with the copied elements isolated (<see cref="ViewHiding.Temporary"/>),
/// as it prints, its hatches kept as hatches (<see cref="DxfExports.HatchesScope"/>), and its pens are written as drafting items by
/// the same reading the DXF writer makes of them (<see cref="DxfWriter.Hatched"/>, <see cref="DxfWriter.Paths"/>,
/// <see cref="DxfWriter.Split"/>, <see cref="DxfWriter.Filled"/>): a hatch of the pattern laid, a polyline with its arc sides, an
/// arc, a circle or an ellipse along the exact curve, the rest lines (those meeting end to end one polyline), each with its pen
/// (colour, width on paper, line type) as its own look, on a drafting layer named after the drawing's layer (CUT, SEEN, HATCH…).
/// The copied tags and other annotations that name copied elements are drawn there too, as lines and texts; a dimension between
/// them keeps its points as drawn now (<c>dims</c>) and becomes a free dimension.</para>
///
/// <para>The drawing is <c>{view: {id, name, kind, scale}, base: [x, y], extent: [x0, y0, x1, y1], items: [item], dims: {ref: [[x, y]…]},
/// patterns?: PAT text}</c> in the view's coordinates (metres; a plan's are the model's x and y), its base its lowest corner;
/// an item is <c>{t: line|polyline|arc|circle|ellipse|hatch|text, …its shape, layer, color?, weight?, lineType?}</c>. The project's
/// own hatch patterns it uses come with it, so another project draws them the same.</para>
/// </summary>
public static class ClipDrawings
{
    /// <summary>More items than this and the drawing is left out of the clip (a whole floor copied: it pastes into plans as before).</summary>
    public const int MaxItems = 50_000;

    /// <summary>Whether a view draws the model in 2D so its drawing can be carried: not a drafting view, a sheet's paper or a 3D view.</summary>
    public static bool Draws(Entity view) => (view.Str("kind") ?? "plan") is not ("drafting" or "paper" or "3d");

    // ------------------------------------------------------------ copy

    /// <summary>
    /// The drawing of <paramref name="list"/> (the clip's entities) in <paramref name="view"/>; null when it draws nothing of them or
    /// more than <see cref="MaxItems"/> items. <paramref name="model"/> are the clip's model elements, <paramref name="followers"/>
    /// the annotations that name them (tags, dimensions), drawn with them.
    /// </summary>
    public static JsonObject? Capture(IQueryContext q, Entity view, IReadOnlyList<Entity> list, IReadOnlySet<string> followers)
    {
        var m = q.Model;
        var isolated = ViewHiding.Temporary(m, view, new JsonObject { ["temp"] = new JsonObject { ["isolate"] = new JsonArray([.. list.Select(e => (JsonNode)e.Id)]) } });
        Views.Rendered r;
        using (DxfExports.HatchesScope()) r = Views.Render(q, isolated, print: true, insets: false, withMarks: false);
        if (r.Problem != null) return null;
        var book = DraftingResources.Book(m);
        var own = DraftingResources.Patterns(m);
        var w = new Writer(r.Scale, book, own);
        foreach (var pen in r.Pens) w.Pen(pen);
        // The tags and other annotations of the copied elements, as they draw (a dimension keeps its points instead: a free one).
        var dims = new JsonObject();
        foreach (var mk in r.Marks.Where(mk => !mk.Pick && mk.Owner != null && followers.Contains(mk.Owner)))
        {
            if (m.Get(mk.Owner!) is { } n && IsDimension(n))
            {
                if (mk.Data?["points"] is JsonArray pts) dims[mk.Owner!] = pts.DeepClone();
                continue;
            }
            w.Mark(mk);
        }
        if (w.Items.Count == 0 || w.Items.Count > MaxItems) return null;
        var (lo, hi) = w.Extent();
        var o = new JsonObject
        {
            ["view"] = new JsonObject { ["id"] = view.Id, ["name"] = view.Name, ["kind"] = view.Str("kind") ?? "plan", ["scale"] = r.Scale },
            ["base"] = new JsonArray(R(lo.X), R(lo.Y)),
            ["extent"] = new JsonArray(R(lo.X), R(lo.Y), R(hi.X), R(hi.Y)),
            ["items"] = new JsonArray([.. w.Items]),
            ["dims"] = dims,
        };
        // The project's own patterns it uses (a built-in one every project has).
        var used = w.Patterns.Select(p => own.FirstOrDefault(x => x.Name.Equals(p, StringComparison.OrdinalIgnoreCase))).OfType<HatchPattern>().ToList();
        if (used.Count > 0) o["patterns"] = Pat.Serialize(used);
        return o;
    }

    /// <summary>Whether a drafted annotation is a dimension (a string of points, held on elements by its refs).</summary>
    public static bool IsDimension(Entity n) => IsDimension(n.Attrs, n.PredefinedType);

    /// <summary>The same, by its attributes and predefined type (a clip's item).</summary>
    public static bool IsDimension(JsonObject attrs, string? predefined) => attrs["pts"] is JsonArray && (predefined == "DIMENSION" || attrs["refs"] is JsonArray);

    static double R(double v) => Math.Round(v, 6);
    static JsonArray P(Vec2 p) => new(R(p.X), R(p.Y));

    /// <summary>A drawing's pens and marks written as drafting items.</summary>
    sealed class Writer(double scale, StyleBook book, IReadOnlyList<HatchPattern> own)
    {
        public readonly List<JsonNode> Items = [];
        public readonly HashSet<string> Patterns = new(StringComparer.OrdinalIgnoreCase);
        double x0 = double.PositiveInfinity, y0 = double.PositiveInfinity, x1 = double.NegativeInfinity, y1 = double.NegativeInfinity;

        void See(Vec2 p) { x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); }

        public (Vec2 Lo, Vec2 Hi) Extent() => double.IsInfinity(x0) ? (default, default) : (new Vec2(x0, y0), new Vec2(x1, y1));

        JsonObject Item(string t, string layer, string? color, double width, double[]? dash)
        {
            var o = new JsonObject { ["t"] = t, ["layer"] = layer };
            if (color != null) o["color"] = color;
            if (width > 0) o["weight"] = Math.Round(width, 3);
            if (LineTypeOf(dash, book) is { } lt) o["lineType"] = lt;
            Items.Add(o);
            return o;
        }

        public void Pen(Pen pen)
        {
            if (pen.Images.Count > 0 && pen.Segments.Count == 0 && pen.Loops.Count == 0) return;
            if (pen.Fill != null && pen.Loops.Count > 0)
            {
                // A solid fill (a cut's, a solid hatch's): its hatches' loops, the loops none holds as one more.
                var (solids, loops) = DxfWriter.Filled(pen.Loops, pen.Hatches);
                foreach (var h in solids) Solid(pen, h.Loops);
                if (loops.Count > 0) Solid(pen, loops);
            }
            if (pen.Stroke != null && pen.Segments.Count > 0)
            {
                var (hatches, unhatched) = DxfWriter.Hatched(pen.Segments, pen.Hatches);
                foreach (var h in hatches)
                    if (!Hatch(pen, h)) unhatched.AddRange(h.Strokes);
                var (paths, rest) = DxfWriter.Paths(unhatched, pen.Paths);
                foreach (var path in paths)
                {
                    var o = Item("polyline", pen.Layer, pen.Stroke, pen.Width, pen.Dash);
                    o["pts"] = new JsonArray([.. path.Pts.Select(p => { See(p); return (JsonNode)P(p); })]);
                    o["closed"] = path.Closed;
                    if (path.Bulges.Any(b => Math.Abs(b) > 1e-12)) o["bulges"] = new JsonArray([.. path.Bulges.Select(b => (JsonNode)Math.Round(b, 9))]);
                }
                var (runs, lines) = DxfWriter.Split(rest, pen.Curves);
                foreach (var (k, from, to) in runs) Curve(pen.Layer, pen.Stroke, pen.Width, pen.Dash, k, from, to);
                Lines(pen.Layer, pen.Stroke, pen.Width, pen.Dash, lines);
            }
            foreach (var t in pen.Texts) Text(pen.Layer == "TEXT" ? "TEXT" : pen.Layer, pen.Stroke, t);
        }

        /// <summary>An annotation as it draws: its fills, lines (by look, end to end as polylines) and texts.</summary>
        public void Mark(ViewMark mk)
        {
            foreach (var (loops, color) in mk.Fills)
            {
                var o = Item("hatch", "DRAFT-FILL", color, 0, null);
                o["pattern"] = "SOLID";
                o["loops"] = Loops(loops);
            }
            foreach (var g in mk.Lines.Where(l => l.Layer != "PICK").GroupBy(l => (l.Layer, l.Width, l.Color, Dash: l.Dash == null ? "" : string.Join(" ", l.Dash))))
            {
                var first = g.First();
                Lines(g.Key.Layer, g.Key.Color, g.Key.Width, first.Dash, [.. g.Select(l => (l.A, l.B))]);
            }
            foreach (var (t, color) in mk.Texts) Text("TEXT", color, t);
        }

        void Solid(Pen pen, IReadOnlyList<IReadOnlyList<Vec2>> loops)
        {
            if (loops.Where(l => l.Count >= 3).ToList() is not { Count: > 0 } kept) return;
            var o = Item("hatch", pen.Layer, pen.Fill, 0, null);
            o["pattern"] = "SOLID";
            o["loops"] = Loops(kept);
        }

        JsonArray Loops(IEnumerable<IReadOnlyList<Vec2>> loops) =>
            new([.. loops.Where(l => l.Count >= 3).Select(l => (JsonNode)new JsonArray([.. l.Select(p => { See(p); return (JsonNode)P(p); })]))]);

        /// <summary>A pattern's hatch as a drafted hatch of that pattern, its size as laid (on paper at the view's scale, or real); false when it cannot be one.</summary>
        bool Hatch(Pen pen, PenHatch h)
        {
            var loops = h.Boundary.Select(Ring).Where(l => l.Count >= 3).ToList();
            if (loops.Count == 0 || h.Lines.Count == 0) return false;
            var pattern = HatchLibrary.Find(h.Pattern, own);
            var o = Item("hatch", pen.Layer, pen.Stroke, pen.Width, null);
            o["pattern"] = pattern?.Name ?? h.Pattern;
            o["angle"] = Math.Round(h.Angle, 6);
            // HatchScale.Factor backwards: drawing metres per pattern unit → the hatch's own scale in its units.
            var model = pattern != null && HatchScale.UnitsOf(pattern) == HatchUnits.Model;
            o["units"] = model ? "model" : "paper";
            o["scale"] = Math.Round(model ? h.Scale / 0.001 : h.Scale * 1000 / Math.Max(scale, 1e-9), 9);
            // Where it was laid from: its first family's line less that family's own offset (PenHatch.Laid forwards).
            if (pattern is { Families.Count: > 0 } && h.Lines.Count == pattern.Families.Count)
            {
                var f = pattern.Families[0];
                var rot = h.Angle * Math.PI / 180;
                var (fx, fy) = (f.Origin.X * h.Scale, f.Origin.Y * h.Scale);
                o["origin"] = P(h.Lines[0].Base - new Vec2(fx * Math.Cos(rot) - fy * Math.Sin(rot), fx * Math.Sin(rot) + fy * Math.Cos(rot)));
            }
            o["loops"] = Loops(loops);
            if (pattern != null) Patterns.Add(pattern.Name);
            return true;
        }

        /// <summary>A boundary's ring of points: its arc sides in chords by the one rule.</summary>
        static List<Vec2> Ring(PenPath p)
        {
            var pts = new List<Vec2>();
            for (var i = 0; i < p.Pts.Count; i++)
            {
                var a = p.Pts[i];
                pts.Add(a);
                if (!p.Closed && i == p.Pts.Count - 1) break;
                var b = p.Pts[(i + 1) % p.Pts.Count];
                var bulge = i < p.Bulges.Count ? p.Bulges[i] : 0;
                if (Math.Abs(bulge) < 1e-12 || (b - a).Length < 1e-12) continue;
                var sweep = 4 * Math.Atan(bulge);
                var d = b - a;
                var c = (a + b) * 0.5 + new Vec2(-d.Y, d.X).Normalized() * (d.Length / 2 / Math.Tan(sweep / 2));
                var r = (a - c).Length;
                var arc = sweep > 0
                    ? Chords.Arc(c, r, Math.Atan2(a.Y - c.Y, a.X - c.X), sweep)
                    : Enumerable.Reverse(Chords.Arc(c, r, Math.Atan2(b.Y - c.Y, b.X - c.X), -sweep)).ToList();
                // Its inner points (its ends are the polyline's vertices).
                for (var k = 1; k + 1 < arc.Count; k++) pts.Add(arc[k]);
            }
            if (pts.Count > 1 && (pts[^1] - pts[0]).Length < 1e-9) pts.RemoveAt(pts.Count - 1);
            return pts;
        }

        void Curve(string layer, string? color, double width, double[]? dash, PenCurve k, double from, double to)
        {
            if (DxfWriter.Principal(k, from, to) is not { } c) return;
            JsonObject o;
            if (c.Circle && c.Whole) { o = Item("circle", layer, color, width, dash); o["c"] = P(c.C); o["r"] = R(c.Major.Length); }
            else if (c.Circle)
            {
                var a0 = Math.Atan2(c.Major.Y, c.Major.X);
                o = Item("arc", layer, color, width, dash);
                o["c"] = P(c.C); o["r"] = R(c.Major.Length); o["start"] = Math.Round(a0 + c.S0, 12); o["end"] = Math.Round(a0 + c.S1, 12);
            }
            else
            {
                o = Item("ellipse", layer, color, width, dash);
                o["c"] = P(c.C); o["m"] = P(c.Major); o["ratio"] = Math.Round(c.Ratio, 12);
                o["start"] = c.Whole ? 0 : Math.Round(c.S0, 12); o["end"] = c.Whole ? 0 : Math.Round(c.S1, 12);
            }
            var rr = Math.Max(c.Major.Length, 1e-9);
            See(c.C - new Vec2(rr, rr)); See(c.C + new Vec2(rr, rr));
        }

        /// <summary>
        /// Lines of one look: those meeting end to end one polyline (a cut's outline a closed one), the others lines. A run goes on
        /// through a point where two of them meet, never through one where more do.
        /// </summary>
        void Lines(string layer, string? color, double width, double[]? dash, IReadOnlyList<(Vec2 A, Vec2 B)> lines)
        {
            static (long, long) K(Vec2 p) => ((long)Math.Round(p.X * 1e6), (long)Math.Round(p.Y * 1e6));
            var segs = lines.Where(l => (l.B - l.A).Length > 1e-9).ToList();
            var at = new Dictionary<(long, long), List<int>>();
            for (var i = 0; i < segs.Count; i++)
                foreach (var k in new[] { K(segs[i].A), K(segs[i].B) })
                {
                    if (!at.TryGetValue(k, out var l)) at[k] = l = [];
                    l.Add(i);
                }
            var used = new bool[segs.Count];
            // The next segment on from a point: the one other there, when just two meet at it.
            int Next(Vec2 p) => at[K(p)] is { Count: 2 } two && two.FirstOrDefault(j => !used[j], -1) is var j && j >= 0 ? j : -1;
            void Run(int i)
            {
                used[i] = true;
                var chain = new List<Vec2> { segs[i].A, segs[i].B };
                for (var j = Next(chain[^1]); j >= 0; j = Next(chain[^1]))
                {
                    used[j] = true;
                    chain.Add(K(segs[j].A) == K(chain[^1]) ? segs[j].B : segs[j].A);
                }
                for (var j = Next(chain[0]); j >= 0; j = Next(chain[0]))
                {
                    used[j] = true;
                    chain.Insert(0, K(segs[j].A) == K(chain[0]) ? segs[j].B : segs[j].A);
                }
                var closed = chain.Count > 3 && K(chain[0]) == K(chain[^1]);
                if (closed) chain.RemoveAt(chain.Count - 1);
                JsonObject o;
                if (chain.Count == 2) { o = Item("line", layer, color, width, dash); o["a"] = P(chain[0]); o["b"] = P(chain[1]); }
                else { o = Item("polyline", layer, color, width, dash); o["pts"] = new JsonArray([.. chain.Select(p => (JsonNode)P(p))]); o["closed"] = closed; }
                foreach (var p in chain) See(p);
            }
            // Open runs from their ends first, then the closed ones.
            for (var i = 0; i < segs.Count; i++) if (!used[i] && (at[K(segs[i].A)].Count != 2 || at[K(segs[i].B)].Count != 2)) Run(i);
            for (var i = 0; i < segs.Count; i++) if (!used[i]) Run(i);
        }

        void Text(string layer, string? color, PenText t)
        {
            if (t.Text.Trim().Length == 0) return;
            // A drafted text stands on its baseline: one drawn about its middle comes down half its height.
            var rad = t.Angle * Math.PI / 180;
            var at = t.Baseline == "middle" ? t.At - new Vec2(-Math.Sin(rad), Math.Cos(rad)) * (t.Height * scale / 1000 / 2) : t.At;
            var o = Item("text", layer, color, 0, null);
            o["at"] = P(at);
            o["text"] = t.Text;
            o["height"] = Math.Round(t.Height, 3);
            o["angle"] = Math.Round(t.Angle, 6);
            o["align"] = t.Anchor switch { "middle" => "center", "end" => "right", _ => "left" };
            See(at);
        }
    }

    /// <summary>The line type a pen's dashes are: Lapin's of those dashes, the project's own, else the nearest of Lapin's by their count; null: continuous.</summary>
    public static string? LineTypeOf(double[]? dash, StyleBook book)
    {
        if (dash is not { Length: > 0 }) return null;
        static bool Equal(double[] a, double[] b) => a.Length == b.Length && a.Zip(b).All(x => Math.Abs(x.First - x.Second) < 1e-6);
        foreach (var name in new[] { "dashed", "hidden", "center", "dotted", "dashdot", "dashdotdot" })
            if (Equal(Dashes.Of(name), dash)) return name;
        foreach (var own in book.LineTypes ?? [])
            if (Equal(own.Dashes, dash)) return own.Name;
        return dash.Length switch { 2 => dash[0] < 0.6 ? "dotted" : "dashed", 4 => "dashdot", >= 6 => "dashdotdot", _ => "dashed" };
    }

    // ------------------------------------------------------------ paste

    /// <summary>The drawing's lowest corner, where the placing step's base point is.</summary>
    public static Vec2 Base(JsonObject drawing) => Args.TryPoint(drawing["base"]) ?? default;

    /// <summary>The name a pasted drawing's group takes: the view it was drawn in.</summary>
    public static string GroupName(JsonObject drawing) => $"Drawing from {(string?)drawing["view"]?["name"] ?? "a view"}";

    /// <summary>
    /// The drawing pasted onto the drafting view (or the sheet's paper) <paramref name="viewId"/>, moved by <paramref name="by"/> and
    /// scaled by <paramref name="k"/> about its base (onto paper 1/its view's scale, so it prints the size it printed: its pens, texts
    /// and hatches laid on paper keep their size, those laid at real size go with it), as drafting made by the drafting module
    /// (<see cref="IDraftingImport"/>); the patterns it brings added to the project's. The ids made.
    /// </summary>
    public static List<string> Paste(ICommandContext ctx, IDraftingImport imp, JsonObject drawing, string viewId, Vec2 by, double k = 1)
    {
        var m = ctx.Model;
        BringPatterns(ctx, (string?)drawing["patterns"]);
        var own = DraftingResources.Patterns(m);
        var layers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string Layer(string name) => layers.TryGetValue(name, out var l) ? l : layers[name] = imp.Layer(ctx, name);
        var b0 = Base(drawing);
        Vec2 Map(Vec2 p) => b0 + by + (p - b0) * k;
        Vec2 Pt(JsonNode? n) => Map(Args.TryPoint(n) ?? default);
        List<Vec2> Pts(JsonNode? n) => [.. (n as JsonArray ?? []).Select(Pt)];
        var made = new List<string>();
        foreach (var it in (drawing["items"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var layer = Layer((string?)it["layer"] is { Length: > 0 } ln ? ln : "0");
            var style = new DraftStyle((string?)it["color"], Json.Number(it["weight"]), (string?)it["lineType"]);
            var id = ctx.NewId();
            Entity? e = (string?)it["t"] switch
            {
                "line" => imp.Curve(ctx, id, viewId, DraftCurve.Line(Pt(it["a"]), Pt(it["b"])), layer, style),
                "polyline" => imp.Curve(ctx, id, viewId, new DraftCurve("polyline", Pts(it["pts"]), it["closed"] is JsonValue cv && cv.TryGetValue<bool>(out var c) && c,
                    Bulges: it["bulges"] is JsonArray bl ? [.. bl.Select(b => Json.Number(b) ?? 0)] : null), layer, style),
                "circle" => imp.Curve(ctx, id, viewId, DraftCurve.Circle(Pt(it["c"]), (Json.Number(it["r"]) ?? 0) * k), layer, style),
                "arc" => imp.Curve(ctx, id, viewId, DraftCurve.Arc(Pt(it["c"]), (Json.Number(it["r"]) ?? 0) * k, Json.Number(it["start"]) ?? 0, Json.Number(it["end"]) ?? 0), layer, style),
                "ellipse" when Args.TryPoint(it["m"]) is { } major => imp.Curve(ctx, id, viewId, new DraftCurve("ellipse", [], Centre: Pt(it["c"]), Radius: major.Length * k,
                    Start: Json.Number(it["start"]) ?? 0, End: Json.Number(it["end"]) ?? 0, Ratio: Json.Number(it["ratio"]) ?? 1, Angle: Math.Atan2(major.Y, major.X)), layer, style),
                "hatch" => Hatch(ctx, imp, id, viewId, it, layer, style, own, Map, k),
                "text" => imp.Text(ctx, id, viewId, Pt(it["at"]), (string?)it["text"] ?? "", Json.Number(it["height"]) ?? 2.5, Json.Number(it["angle"]) ?? 0, (string?)it["align"] ?? "left", layer, style),
                _ => null,
            };
            if (e != null) made.Add(e.Id);
        }
        return made;
    }

    static Entity? Hatch(ICommandContext ctx, IDraftingImport imp, string id, string viewId, JsonObject it, string layer, DraftStyle style, IReadOnlyList<HatchPattern> own, Func<Vec2, Vec2> map, double k)
    {
        var loops = (it["loops"] as JsonArray ?? []).OfType<JsonArray>().Select(l => (IReadOnlyList<Vec2>)[.. l.Select(p => map(Args.TryPoint(p) ?? default))]).ToList();
        var name = (string?)it["pattern"] ?? "SOLID";
        var pattern = HatchLibrary.Find(name, own) is { } found ? found.Name : imp.Pattern(ctx.Model, name);
        if (imp.Hatch(ctx, id, viewId, loops, pattern, Json.Number(it["angle"]) ?? 0, layer, style with { Weight = style.Weight, LineType = null }) is not { } e) return null;
        if (e.Attrs["hatch"] is not JsonObject) return e;
        // Its size as it was laid, and where from.
        var attrs = e.CloneAttrs();
        var h = (JsonObject)attrs["hatch"]!;
        // Laid at real size, it goes with the drawing's scale; laid on paper, it keeps its size there.
        var model = (string?)it["units"] == "model";
        if (Json.Number(it["scale"]) is { } sc && sc > 0) h["scale"] = model ? Math.Round(sc * Math.Abs(k), 9) : sc;
        if ((string?)it["units"] is "paper" or "model") h["units"] = (string)it["units"]!;
        if (Args.TryPoint(it["origin"]) is { } o) { var mo = map(o); h["origin"] = new JsonArray(R(mo.X), R(mo.Y)); }
        var replaced = e.With(attrs: attrs);
        ctx.Replace(replaced);
        return replaced;
    }

    /// <summary>The patterns a drawing brings (PAT text) added to the project's own where it has none of that name.</summary>
    static void BringPatterns(ICommandContext ctx, string? text)
    {
        if (text is not { Length: > 0 } || Spatial.Project(ctx.Model) is not { } project) return;
        var mine = DraftingResources.Patterns(ctx.Model).ToList();
        var brought = Pat.Parse(text).Patterns.Where(p => HatchLibrary.Find(p.Name, mine) == null).ToList();
        if (brought.Count == 0) return;
        var attrs = project.CloneAttrs();
        attrs["hatchPatterns"] = Pat.Serialize([.. mine, .. brought]);
        ctx.Replace(project.With(attrs: attrs));
    }
}
