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

    public static IEnumerable<ViewMark> Marks(ViewContext c)
    {
        foreach (var t in c.Model.OfClass(IfcClass.Annotation).Where(x => x.PredefinedType == "TEXT" && x.Str("viewId") == c.View.Id))
        {
            var style = StyleOf(c, t);
            var at = Args.PointOf(t.Attrs["at"]);
            var body = PaperViews.Fill(c, t.Str("text") ?? "");
            var angle = t.Num("angle");
            var h = style.Height * c.Mm;
            // Wrapped and boxed by the lines' printed widths (TextMeasure, the PDF's own).
            double Width(string l) => TextMeasure.Width(l, h, style.Font, style.Bold, style.Italic);
            var maxW = t.NumOrNull("width") is { } mw && mw > 0 ? mw : (double?)null;
            var lines = TextWrap.Lines(body, Width, maxW);
            var (u, n) = (new Vec2(Math.Cos(angle * Math.PI / 180), Math.Sin(angle * Math.PI / 180)), new Vec2(-Math.Sin(angle * Math.PI / 180), Math.Cos(angle * Math.PI / 180)));
            var lineStep = h * TextMeasure.LinePitch;
            var background = t.Str("background") is { Length: > 0 } bg ? bg : null;
            var mk = new ViewMark(t.Id) { Masks = background != null };
            var w = maxW ?? Math.Max(Width("x"), lines.Max(Width));
            var color = style.Color ?? "#000000";
            var framed = t.Bool("frame");
            // The margin round the lines (paper mm): its own, else a millimetre when framed or filled, else none.
            var margin = (t.NumOrNull("margin") is { } mm && mm >= 0 ? mm : framed || background != null ? DefaultMargin : 0) * c.Mm;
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
            // Its box: the lines (their hanging letters too) and its margin; what a click hits, its frame, its background.
            var top = left + n * (h + margin);
            var bottom = left - n * (below + margin);
            Vec2[] box = [bottom - u * margin, bottom + u * (w + margin), top + u * (w + margin), top - u * margin];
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
                var off = c.Mm + margin;
                var attach = left + n * (h / 2) + (right ? u * (w + off) : u * -off);
                var run = new List<Vec2>(leader) { attach };
                for (var i = 0; i + 1 < run.Count; i++) mk.Line(run[i], run[i + 1], "LEADER", 0.18, color);
                var tip = run[0];
                var dir = run[1] - tip;
                if (dir.Length > 1e-12)
                {
                    var d = dir * (1 / dir.Length);
                    var side = new Vec2(-d.Y, d.X);
                    var (len, half) = (2.5 * c.Mm, 0.8 * c.Mm);
                    mk.Fills.Add(([new[] { tip, tip + d * len + side * half, tip + d * len - side * half }], color));
                }
                mk.Snaps.Add(tip);
            }
            yield return mk;
        }
    }

    /// <summary>A text's leader: its arrow's point first, then its bends (view coordinates); empty without one.</summary>
    public static List<Vec2> Leader(Entity t) =>
        t.Attrs["leader"] is JsonArray a ? [.. a.Select(Args.TryPoint).OfType<Vec2>()] : [];

    /// <summary>Split text on newlines and optionally word-wrap each paragraph to <paramref name="maxW"/> (metres): <see cref="TextWrap.Lines"/>.</summary>
    public static List<string> WrapLines(string body, double charW, double? maxW) => TextWrap.Lines(body, charW, maxW);
}
