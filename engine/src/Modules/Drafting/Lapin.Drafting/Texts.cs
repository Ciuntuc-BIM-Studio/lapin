using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>
/// Texts on a view (IfcAnnotation TEXT): at a point, in a text style, turned by an angle; with a leader (<c>leader</c>: its
/// arrow's point, then any bends, decision 620) a line from the arrow to the text's nearer side. On a sheet's paper its
/// <c>{…}</c> tokens are live, as a title block's (<c>{sheet.number}</c>, <c>{project.name}</c>); anywhere else it reads as typed.
/// <para>
/// Its lines are aligned (<c>align</c>, forum topic 148) left (as before), centred or right: without a width, on its point (the
/// point is their start, middle or end); with a width, in its box, which stays where it was drawn (from its point along the width).
/// </para>
/// </summary>
public static class Texts
{
    /// <summary>A text's alignments; none: left.</summary>
    public static readonly string[] Alignments = ["left", "center", "right"];

    /// <summary>Where the fields only a text has (its width, alignment, leader) apply: an annotation with a text.</summary>
    public static readonly IReadOnlyList<IReadOnlyDictionary<string, string[]>> OnTexts = [new Dictionary<string, string[]> { ["text"] = ["!"] }];

    /// <summary>A leader's field kind: taken off from the properties (null), never written there.</summary>
    public const string LeaderKind = "removeOnly";

    /// <summary>How far along its width a line's anchor is (0 left, ½ centre, 1 right), and the pen's anchor for it.</summary>
    public static (double Share, string Anchor) AlignOf(Entity t) => t.Str("align") switch
    {
        "center" => (0.5, "middle"),
        "right" => (1, "end"),
        _ => (0, "start"),
    };

    /// <summary>
    /// Where a text's point is on its box (GitHub issue 95): its nine points, row then column; none: as before, the first
    /// line's baseline at the alignment's side (or the box's left side with a width).
    /// </summary>
    public static readonly string[] Anchors = ["top-left", "top-center", "top-right", "middle-left", "middle-center", "middle-right", "bottom-left", "bottom-center", "bottom-right"];

    /// <summary>
    /// A text laid between two points as AutoCAD's TEXT does (in-app report #249): turned along them, its baseline from the first.
    /// <c>Align</c> (fit false): its height (paper mm) so that its widest line runs from one point to the other, its point the first.
    /// <c>Fit</c>: the height given (none: its style's), its line centred between the two; a line longer than the two are apart is
    /// made lower until it fits (Lapin's texts have no width factor to stretch them by, as AutoCAD's Fit does).
    /// </summary>
    public static (Vec2 At, double Angle, double Height, string? Align) Between(StyleBook book, string? textStyle, string body, double scale, Vec2 a, Vec2 b, bool fit, double? height)
    {
        var d = b - a;
        var length = Math.Sqrt(d.X * d.X + d.Y * d.Y);
        if (length < 1e-9) throw new CommandException("The two points are one: pick two points apart.");
        var p = new JsonObject();
        if (textStyle != null) p["textStyle"] = textStyle;
        if (height is { } given) p["o.height"] = given;
        var style = Standards.ResolveText(book, p);
        var mm = scale / 1000;
        var h = style.Height;
        // The widest line at the style's height, in metres on the view.
        var wide = body.Split('\n').Max(l => TextMeasure.Width(l.TrimEnd('\r'), h * mm, style.Font, style.Bold, style.Italic));
        if (wide <= 0) throw new CommandException("A text cannot be empty.");
        var angle = Math.Atan2(d.Y, d.X) * 180 / Math.PI;
        if (!fit) return (a, angle, Math.Round(h * length / wide, 3), null);
        if (wide > length) h = Math.Round(h * length / wide, 3);
        return (a + d * 0.5, angle, h, "center");
    }

    /// <summary>A text's own formatting, over its style's (GitHub issue 95): bold, italic, and the lines along its words.</summary>
    public static readonly string[] Decorations = ["underline", "overline", "strike"];

    /// <summary>The margin (paper mm) round a text's lines inside its frame or background when it has none of its own.</summary>
    public const double DefaultMargin = 1;

    /// <summary>A frame's pen (paper mm) when the text has none of its own.</summary>
    public const double DefaultFrameWeight = 0.25;

    /// <summary>How far under the baseline a box goes for the letters that hang below it (g, p, y), in the text's heights.</summary>
    public const double Descent = 0.25;

    /// <summary>A text's anchor as shares of its box's width (0 left … 1 right) and height (0 bottom … 1 top); null: none.</summary>
    public static (double X, double Y)? AnchorOf(Entity t) => t.Str("anchor") is { } a && Array.IndexOf(Anchors, a) is var i && i >= 0
        ? ((i % 3) * 0.5, 1 - (i / 3) * 0.5)
        : null;

    /// <summary>The style a text is written in: its style with its own height (<c>textHeight</c>), bold and italic over it.</summary>
    public static TextStyle StyleOf(ViewContext c, Entity t)
    {
        var style = Standards.ResolveText(c.Book, Dimensions.ParamsOf(t));
        if (t.Attrs["bold"] is JsonValue b && b.TryGetValue<bool>(out var bold)) style = style with { Bold = bold };
        if (t.Attrs["italic"] is JsonValue i && i.TryGetValue<bool>(out var italic)) style = style with { Italic = italic };
        return style;
    }

    /// <summary>
    /// A text laid out on its view (forum topic 409): its style, its height on the view (<see cref="H"/>, m), its lines as wrapped,
    /// the first line's baseline start (<see cref="Left"/>), its directions along and up (<see cref="U"/>, <see cref="N"/>), the
    /// lines' width (<see cref="W"/>), its own width if any, the margin, the step between lines, how far it reaches under the
    /// first baseline, and where each line sits across the width (<see cref="Share"/>, the pen's <see cref="Anchor"/>).
    /// </summary>
    public sealed record Layout(TextStyle Style, double H, List<string> Lines, Vec2 Left, Vec2 U, Vec2 N, double W, double? MaxW, double Margin, double LineStep, double Below, double Share, string Anchor)
    {
        /// <summary>The box round the lines and their margin: bottom left, bottom right, top right, top left.</summary>
        public Vec2[] Box()
        {
            var top = Left + N * (H + Margin);
            var bottom = Left - N * (Below + Margin);
            return [bottom - U * Margin, bottom + U * (W + Margin), top + U * (W + Margin), top - U * Margin];
        }
    }

    /// <summary>A text's layout on a view of <paramref name="mm"/> metres a paper millimetre, its body as drawn (tokens filled).</summary>
    public static Layout LayOut(TextStyle style, double mm, Entity t, string body)
    {
        var at = Args.PointOf(t.Attrs["at"]);
        var angle = t.Num("angle");
        var h = style.Height * mm;
        // Wrapped and boxed by the lines' printed widths (TextMeasure, the PDF's own).
        double Width(string l) => TextMeasure.Width(l, h, style.Font, style.Bold, style.Italic);
        var maxW = t.NumOrNull("width") is { } mw && mw > 0 ? mw : (double?)null;
        var lines = TextWrap.Lines(body, Width, maxW);
        var (u, n) = (new Vec2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180)), new Vec2(-Math.Sin(angle * Math.PI / 180), Math.Cos(angle * Math.PI / 180)));
        var lineStep = h * TextMeasure.LinePitch;
        var background = t.Str("background") is { Length: > 0 };
        var w = maxW ?? Math.Max(Width("x"), lines.Max(Width));
        var framed = t.Bool("frame");
        // The margin round the lines (paper mm): its own, else a millimetre when framed or filled, else none.
        var margin = (t.NumOrNull("margin") is { } m0 && m0 >= 0 ? m0 : framed || background ? DefaultMargin : 0) * mm;
        // How far the lines reach under the first one's baseline: the others, and the last one's hanging letters.
        var below = (lines.Count - 1) * lineStep + Descent * h;
        var (share, anchor) = AlignOf(t);
        Vec2 left;
        if (AnchorOf(t) is { } an)
        {
            // Its point is that point of its box (lines and margin): the lines' left side and the first baseline found from it;
            // the lines justified as their alignment says, else as the anchor's column.
            if (t.Str("align") == null) (share, anchor) = an.X switch { 0.5 => (0.5, "middle"), 1.0 => (1.0, "end"), _ => (0.0, "start") };
            var (bw, bh) = (w + 2 * margin, h + below + 2 * margin);
            var corner = at - u * (an.X * bw) - n * (an.Y * bh);
            left = corner + u * margin + n * (margin + below);
        }
        else
            // Its box's left side: its point, or (no width of its own) moved back so that the point is the lines' middle or end.
            left = maxW != null ? at : at - u * (share * w);
        return new Layout(style, h, lines, left, u, n, w, maxW, margin, lineStep, below, share, anchor);
    }

    /// <summary>
    /// What a text's mark tells the interface (forum topic 409): where its lines' box is, to edit it in place over the drawing
    /// and to drag its sides. <c>x, y</c>: the lines' top left (view m); <c>w</c>: their width; <c>h</c>: a line's height (cap
    /// height, m); <c>pitch</c>: baseline to baseline; <c>lines</c>; <c>angle</c>; <c>width</c>: its own (null: none); its font,
    /// weight, slant and colour; its alignment; <c>left</c>, <c>right</c>: the middles of its box's sides (its grips).
    /// </summary>
    public static JsonObject BoxData(Layout l, double angle, string color)
    {
        static JsonArray P(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));
        var topLeft = l.Left + l.N * l.H;
        var mid = l.Left + l.N * ((l.H - l.Below) / 2);
        return new JsonObject
        {
            ["x"] = Math.Round(topLeft.X, 6), ["y"] = Math.Round(topLeft.Y, 6), ["w"] = Math.Round(l.W, 6), ["h"] = Math.Round(l.H, 6),
            ["pitch"] = Math.Round(l.LineStep, 6), ["lines"] = l.Lines.Count, ["angle"] = Math.Round(angle, 6),
            ["width"] = l.MaxW is { } mw ? Math.Round(mw, 6) : null,
            ["height"] = l.Style.Height, ["font"] = l.Style.Font, ["bold"] = l.Style.Bold, ["italic"] = l.Style.Italic, ["color"] = color,
            ["align"] = l.Anchor switch { "middle" => "center", "end" => "right", _ => "left" },
            ["left"] = P(mid - l.U * l.Margin), ["right"] = P(mid + l.U * (l.W + l.Margin)),
        };
    }

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        foreach (var t in c.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TEXT" && x.Str("viewId") == c.View.Id))
        {
            var style = StyleOf(c, t);
            var at = Args.PointOf(t.Attrs["at"]);
            var body = PaperViews.Fill(c, t.Str("text") ?? "");
            var angle = t.Num("angle");
            var l = LayOut(style, c.Mm, t, body);
            var (h, lines, u, n, w, maxW, margin, lineStep, left) = (l.H, l.Lines, l.U, l.N, l.W, l.MaxW, l.Margin, l.LineStep, l.Left);
            var (share, anchor) = (l.Share, l.Anchor);
            double Width(string s) => TextMeasure.Width(s, h, style.Font, style.Bold, style.Italic);
            var background = t.Str("background") is { Length: > 0 } bg ? bg : null;
            var mk = new ViewMark(t.Id) { Masks = background != null };
            var color = style.Color ?? "#000000";
            var framed = t.Bool("frame");
            // The paragraph DXF writes as one MTEXT, from the first line (decision 1310).
            var paragraph = new MText(lines, maxW is { } bw0 && h > 0 ? bw0 / h : 0, style.Bold, style.Italic);
            var decor = Decorations.Where(t.Bool).ToArray();
            var pen = Math.Max(0.13, style.Height * 0.07);
            for (var k = 0; k < lines.Count; k++)
            {
                var baseAt = left - n * (k * lineStep);
                var line = new PenText(baseAt + u * (share * w), lines[k], style.Height, angle, anchor, "bottom", style.Bold, style.Font, style.Italic)
                    { Paragraph = k == 0 ? paragraph : null, PartOf = k == 0 ? null : paragraph };
                // Its lines along the words (underline, overline, strikethrough), drawn as the text's own lines so PDF, DXF and the screen show them alike.
                if (decor.Length > 0 && lines[k].Length > 0)
                {
                    var lw = Width(lines[k]);
                    var from = baseAt + u * (share * (w - lw));
                    foreach (var d in decor)
                    {
                        var up = d switch { "underline" => -0.15 * h, "overline" => 1.2 * h, _ => 0.5 * h };
                        mk.Line(from + n * up, from + u * lw + n * up, "TEXT", pen, color);
                    }
                }
                mk.Text(line, color);
            }
            Finish(t, mk, l, at, angle, color, background, framed, c.Mm);
            yield return mk;
        }
    }

    /// <summary>A text's box (what a click hits, its frame, its background), its snap, its leader and what it tells the interface.</summary>
    static void Finish(Entity t, ViewMark mk, Layout l, Vec2 at, double angle, string color, string? background, bool framed, double mmPerPaper)
    {
        var (h, u, n, w, margin, left) = (l.H, l.U, l.N, l.W, l.Margin, l.Left);
        // Its box: the lines (their hanging letters too) and its margin; what a click hits, its frame, its background.
        var box = l.Box();
        if (background != null)
        {
            // Under its own lines, over the model's: it masks what is drawn behind the text (issue 95).
            mk.Fills.Add(([box], background));
            mk.Hit = ([box], true);
        }
        if (framed)
        {
            var weight = t.NumOrNull("frameWeight") is { } fw && fw > 0 ? fw : DefaultFrameWeight;
            mk.Polyline(box, true, "TEXT-FRAME", weight, t.Str("frameColor") is { Length: > 0 } fc ? fc : color);
        }
        for (var i = 0; i < 4; i++) mk.Lines.Add((box[i], box[(i + 1) % 4], "PICK", 0, "none", null));
        mk.Snaps.Add(at);
        if (Leader(t) is { Count: > 0 } leader)
        {
            // To the side the leader comes from, at the first line's middle, a millimetre off the text (or off its frame).
            var last = leader[^1];
            var right = Vec2.Dot(last - left, u) > w / 2;
            var off = mmPerPaper + margin;
            var attach = left + n * (h / 2) + (right ? u * (w + off) : u * -off);
            var run = new List<Vec2>(leader) { attach };
            for (var i = 0; i + 1 < run.Count; i++) mk.Line(run[i], run[i + 1], "LEADER", 0.18, color);
            var tip = run[0];
            var dir = run[1] - tip;
            if (dir.Length > 1e-12)
            {
                var d = dir * (1 / dir.Length);
                var side = new Vec2(-d.Y, d.X);
                var (len, half) = (2.5 * mmPerPaper, 0.8 * mmPerPaper);
                mk.Fills.Add(([new[] { tip, tip + d * len + side * half, tip + d * len - side * half }], color));
            }
            mk.Snaps.Add(tip);
        }
        mk.Data = new JsonObject { ["textBox"] = BoxData(l, angle, color) };
    }

    /// <summary>The style a text is written in, from the project's standards (a command's, with no view drawn).</summary>
    public static TextStyle StyleOf(StyleBook book, Entity t)
    {
        var style = Standards.ResolveText(book, Dimensions.ParamsOf(t));
        if (t.Attrs["bold"] is JsonValue b && b.TryGetValue<bool>(out var bold)) style = style with { Bold = bold };
        if (t.Attrs["italic"] is JsonValue i && i.TryGetValue<bool>(out var italic)) style = style with { Italic = italic };
        return style;
    }

    /// <summary>A text and its view's metres a paper millimetre; the layout as a command reads it (its tokens filled on a sheet's paper).</summary>
    static (Entity View, Layout Layout) Laid(IQueryContext q, Entity t)
    {
        var view = Views.Find(q.Model, t.Str("viewId") ?? "") ?? throw new CommandException("The text has lost its view.");
        var mm = (view.NumOrNull("scale") ?? 100) / 1000;
        var body = t.Str("text") ?? "";
        if (PaperViews.Is(view) && body.Contains('{') && PaperViews.Tokens(q, view) is { } resolve) body = TitleBlocks.Fill(body, resolve);
        return (view, LayOut(StyleOf(DraftingResources.Book(q.Model), t), mm, t, body));
    }

    /// <summary>The narrowest a text's box is dragged to: its height (a letter or two).</summary>
    public static double MinWidth(Layout l) => l.H;

    /// <summary>
    /// A text's box side dragged to <paramref name="to"/> (forum topic 409): its width from there to the other side, which stays
    /// where it is, its point moved so the box keeps its place by its anchor; a text without a width takes one. Its attributes
    /// changed; the text itself unchanged.
    /// </summary>
    public static JsonObject Resized(Layout l, Entity t, string side, Vec2 to)
    {
        var along = Vec2.Dot(to - l.Left, l.U);
        double from, width;
        if (side == "left") { from = Math.Min(along + l.Margin, l.W - MinWidth(l)); width = l.W - from; }
        else if (side == "right") { from = 0; width = Math.Max(MinWidth(l), along - l.Margin); }
        else throw new CommandException("Which side of the box: left or right?");
        var at = Args.PointOf(t.Attrs["at"]);
        // The lines' left side moved by `from`; with an anchor, its point moved as the anchor's share of the width's change too.
        var moved = AnchorOf(t) is { } an ? at + l.U * (from + an.X * (width - l.W)) : l.Left + l.U * from;
        var attrs = t.CloneAttrs();
        attrs["at"] = new JsonArray(Math.Round(moved.X, 9), Math.Round(moved.Y, 9));
        attrs["width"] = Math.Round(width, 9);
        return attrs;
    }

    /// <summary>The name a text goes by in the browser: its first 24 characters.</summary>
    public static string NameOf(string body) => body.Length > 24 ? body[..24] + "…" : body;

    public static void Register(IModuleRegistry r)
    {
        // A text's box side dragged on the drawing (forum topic 409): {id, side: left|right, to: [x, y]} → null, one undo step.
        r.Command("setTextWidth", "Text width", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "TEXT" } x ? x : throw new CommandException("Not a text.");
            var (_, l) = Laid(ctx.Query, t);
            ctx.Replace(t.With(attrs: Resized(l, t, (string?)a["side"] ?? "", Args.PointOf(a["to"]))));
            return null;
        });

        // A text edited in place (forum topic 409): {id, text, side?, to?} → null, one undo step: its words, and its box's side
        // dragged while it was edited.
        r.Command("editText", "Edit text", (ctx, a) =>
        {
            var t = ctx.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Annotation, PredefinedType: "TEXT" } x ? x : throw new CommandException("Not a text.");
            var body = ((string?)a["text"])?.Trim();
            if (string.IsNullOrEmpty(body)) throw new CommandException("A text cannot be empty.");
            var attrs = t.CloneAttrs();
            attrs["text"] = body;
            var edited = t.With(name: NameOf(body), attrs: attrs);
            if ((string?)a["side"] is { } side)
            {
                var (_, l) = Laid(ctx.Query, edited);
                edited = edited.With(attrs: Resized(l, edited, side, Args.PointOf(a["to"])));
            }
            ctx.Replace(edited);
            return null;
        });

        // What a new text is written in on a view (forum topic 409: the editor opens at the text's size before it exists):
        // {viewId, textStyle?, textHeight?} → {mm: view m a paper mm, height (paper mm), font, bold, italic, color}.
        r.Query("drafting.textDefaults", (q, a) =>
        {
            var view = Views.Find(q.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("There is no such view.");
            var p = new JsonObject();
            if ((string?)a["textStyle"] is { } ts) p["textStyle"] = ts;
            if (Json.Number(a["textHeight"]) is { } th && th > 0) p["o.height"] = th;
            var style = Standards.ResolveText(DraftingResources.Book(q.Model), p);
            return new JsonObject
            {
                ["mm"] = (view.NumOrNull("scale") ?? 100) / 1000, ["height"] = style.Height, ["font"] = style.Font, ["bold"] = style.Bold,
                ["italic"] = style.Italic, ["color"] = style.Color ?? "#000000",
            };
        });
    }

    /// <summary>A text's leader: its arrow's point first, then its bends (view coordinates); empty without one.</summary>
    public static List<Vec2> Leader(Entity t) =>
        t.Attrs["leader"] is JsonArray a ? [.. a.Select(Args.TryPoint).OfType<Vec2>()] : [];

    /// <summary>Split text on newlines and optionally word-wrap each paragraph to <paramref name="maxW"/> (metres): <see cref="TextWrap.Lines"/>.</summary>
    public static List<string> WrapLines(string body, double charW, double? maxW) => TextWrap.Lines(body, charW, maxW);
}
