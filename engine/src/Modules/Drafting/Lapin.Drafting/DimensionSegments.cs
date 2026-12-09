using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Drafting;

/// <summary>
/// How one segment of a dimension string is drawn (forum topic 415, Leo9idas; decision 1780): left out of the drawing
/// (<see cref="Hide"/>: its value, its piece of the dimension line, its ticks and the extension lines no other segment needs;
/// the string stays one object, its points still held on what they measure), its dimension line cut off on one half or both
/// while its value stays (<see cref="Line"/>: AutoCAD's dimension line suppression), and its arrows forced inside or outside
/// its extension lines (<see cref="Arrows"/>; null: as the style's <see cref="DimStyle.ArrowFit"/> says).
/// </summary>
public sealed record SegLook(bool Hide = false, string? Line = null, string? Arrows = null)
{
    /// <summary>Which halves of the segment's dimension line are left out.</summary>
    public static readonly string[] LineChoices = ["first", "second", "both"];
    /// <summary>Where the segment's arrows stand.</summary>
    public static readonly string[] ArrowChoices = ["inside", "outside"];

    public bool IsPlain => !Hide && Line == null && Arrows == null;

    /// <summary>Whether the half of the dimension line at the segment's first point (<paramref name="first"/>) or its second is left out.</summary>
    public bool HidesHalf(bool first) => Hide || Line == "both" || Line == (first ? "first" : "second");

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Hide) o["hide"] = true;
        if (Line != null) o["line"] = Line;
        if (Arrows != null) o["arrows"] = Arrows;
        return o;
    }

    public static SegLook? From(JsonNode? n)
    {
        if (n is not JsonObject o) return null;
        var look = new SegLook(
            o["hide"] is JsonValue h && h.TryGetValue<bool>(out var hide) && hide,
            (string?)o["line"] is { } l && LineChoices.Contains(l) ? l : null,
            (string?)o["arrows"] is { } a && ArrowChoices.Contains(a) ? a : null);
        return look.IsPlain ? null : look;
    }
}

/// <summary>
/// A string's segments drawn each its own way (<c>segs</c>, one entry per segment as <c>texts</c> and <c>textAt</c> are), the
/// text written over a value with the measure in it (<c>&lt;&gt;</c> or <c>{value}</c>), and what the user set on a
/// generated string's segments carried to the string made again (<see cref="Carry"/>): a segment is known by what its two
/// points hold on, so a string regenerated keeps a hidden segment hidden, its text and its moved value, while both its
/// references are still there.
/// </summary>
public static class DimensionSegments
{
    public const string Attr = "segs";

    /// <summary>The tokens a segment's text stands for its measure by: AutoCAD's and Lapin's live text.</summary>
    public static readonly string[] ValueTokens = ["<>", "{value}"];

    /// <summary>Each segment's look (null: drawn as the style says).</summary>
    public static List<SegLook?> Of(JsonObject attrs, int segments)
    {
        var a = attrs[Attr] as JsonArray;
        return Enumerable.Range(0, segments).Select(i => a != null && i < a.Count ? SegLook.From(a[i]) : null).ToList();
    }

    /// <summary>The segments' looks written into <paramref name="attrs"/> (none set: the attribute goes).</summary>
    public static void Write(JsonObject attrs, IReadOnlyList<SegLook?> looks)
    {
        if (looks.Any(l => l is { IsPlain: false })) attrs[Attr] = new JsonArray(looks.Select(l => l is { IsPlain: false } x ? (JsonNode)x.ToJson() : null).ToArray());
        else attrs.Remove(Attr);
    }

    /// <summary>Whether a segment's text has the measure in it (a prefix or a suffix to it) rather than replacing it.</summary>
    public static bool HasValue(string? text) => text != null && ValueTokens.Any(text.Contains);

    /// <summary>What a segment writes: its text with the measure put in for its token, the text alone, or the measure.</summary>
    public static string Shown(string? text, string measured)
    {
        if (text == null) return measured;
        foreach (var t in ValueTokens) text = text.Replace(t, measured);
        return text;
    }

    /// <summary>
    /// Whether a segment's arrows stand outside its extension lines: as the segment says, else (the style's arrow fit
    /// "auto") when its value or its two arrows do not fit between them (a value <paramref name="valueWidth"/> wide, arrows
    /// <paramref name="arrow"/> long, plan metres).
    /// </summary>
    public static bool ArrowsOutside(SegLook? look, string arrowFit, double length, double arrow, double valueWidth, double mm) =>
        look?.Arrows switch
        {
            "outside" => true,
            "inside" => false,
            _ => arrowFit == "auto" && (!DimensionTextPlacement.Fits(valueWidth, length, mm) || length < 2 * arrow + 2 * DimensionTextPlacement.Pad * mm),
        };

    static string R(double v) => Math.Round(v * 1000).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>The angle of a direction, the two ways along one line the same, in whole degrees (0–179).</summary>
    static string Way(Vec2 d) => d.Length < 1e-12 ? "0" : (((int)Math.Round(Math.Atan2(d.Y, d.X) * 180 / Math.PI) % 180 + 180) % 180).ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>
    /// What a point holds on, as a key that a string made again from the same model gives again: the element and the face's
    /// line in its frame (to the millimetre), the opening and which jamb, the grid and its axis, the wall's centre line, the
    /// drafted shape's point.
    /// </summary>
    public static string RefKey(DimEndRef r) => r.Kind switch
    {
        "grid" => $"g:{r.Element}:{r.Tag}",
        "axis" => Math.Abs(r.Off) > 1e-9 ? $"a:{r.Element}:{R(r.Off)}" : $"a:{r.Element}",
        "local" => $"p:{r.Element}:{R(r.Local?.X ?? 0)},{R(r.Local?.Y ?? 0)}",
        "vertex" => $"v:{r.Element}#{(int)r.S}",
        "opening" => $"o:{r.Element}:{(r.LocalDir == null ? "c" : (r.Local?.X ?? 0) < 0 ? "l" : "r")}",
        _ when r.Local is { } l && r.LocalDir is { } ld && ld.Length > 1e-12 => $"e:{r.Element}:{Way(ld)}:{R(Vec2.Dot(l, ld.Normalized().Perp))}",
        _ => $"e:{r.Element}:{Way(r.Dir)}:{R(Vec2.Dot(r.Offset, r.Dir.Length > 1e-12 ? r.Dir.Normalized().Perp : new Vec2(0, 1)))}",
    };

    /// <summary>A segment's key: what its two points hold on, either way round; null when either point is free.</summary>
    public static string? Key(DimEndRef? a, DimEndRef? b)
    {
        if (a == null || b == null) return null;
        var (ka, kb) = (RefKey(a), RefKey(b));
        return string.CompareOrdinal(ka, kb) <= 0 ? $"{ka}|{kb}" : $"{kb}|{ka}";
    }

    /// <summary>What the user set on one segment: its text, its value moved by hand, its look.</summary>
    public sealed record Kept(string? Text, Vec2? Offset, SegLook? Look);

    /// <summary>What the user set on the segments of <paramref name="strings"/>, by each segment's key (the first string's when two say it).</summary>
    public static Dictionary<string, Kept> Collect(IEnumerable<Entity> strings)
    {
        var o = new Dictionary<string, Kept>();
        foreach (var d in strings)
        {
            var st = Dimensions.Stations(d);
            var n = st.Count - 1;
            if (n < 1) continue;
            var (texts, offsets, looks) = (Dimensions.TextsOf(d.Attrs, n), Dimensions.OffsetsOf(d.Attrs, n), Of(d.Attrs, n));
            for (var i = 0; i < n; i++)
            {
                if (texts[i] == null && offsets[i] == null && looks[i] == null) continue;
                if (Key(st[i].Ref, st[i + 1].Ref) is { } k) o.TryAdd(k, new Kept(texts[i], offsets[i], looks[i]));
            }
        }
        return o;
    }

    /// <summary>
    /// A string made again (its points written into <paramref name="attrs"/>) given what the user had set on its segments
    /// in the strings it replaces (<see cref="Collect"/>): each segment whose two points hold on the same as before.
    /// </summary>
    public static void Carry(IReadOnlyDictionary<string, Kept> kept, JsonObject attrs)
    {
        if (kept.Count == 0) return;
        var st = Dimensions.Stations(attrs);
        var n = st.Count - 1;
        if (n < 1) return;
        var (texts, offsets, looks) = (Dimensions.TextsOf(attrs, n), Dimensions.OffsetsOf(attrs, n), Of(attrs, n));
        var any = false;
        for (var i = 0; i < n; i++)
        {
            if (Key(st[i].Ref, st[i + 1].Ref) is not { } k || !kept.TryGetValue(k, out var was)) continue;
            texts[i] ??= was.Text;
            offsets[i] ??= was.Offset;
            looks[i] ??= was.Look;
            any = true;
        }
        if (!any) return;
        // A string keeps one segment drawn at least.
        if (looks.All(l => l?.Hide == true)) looks[0] = Plain(looks[0]! with { Hide = false });
        Dimensions.Write(attrs, st, texts);
        Dimensions.WriteOffsets(attrs, offsets);
        Write(attrs, looks);
    }

    /// <summary>The looks list with one entry put in or taken out as the string's segments are (in step with <c>texts</c>).</summary>
    public static void Insert(List<SegLook?> looks, int point, int stations)
    {
        if (point == 0) looks.Insert(0, null);
        else if (point == stations - 1) looks.Add(null);
        else
        {
            // The segment split in two: each half drawn as the whole was, but for its halves of line, now each a segment's own.
            var was = looks[point - 1];
            looks.RemoveAt(point - 1);
            var half = was is { } w ? Plain(w with { Line = null }) : null;
            looks.InsertRange(point - 1, [half, half]);
        }
    }

    /// <summary>The looks list with point <paramref name="point"/> taken out of a string of <paramref name="segments"/> segments: the two segments either side of it become one, drawn plainly.</summary>
    public static void Remove(List<SegLook?> looks, int point, int segments)
    {
        if (point == 0) looks.RemoveAt(0);
        else if (point == segments) looks.RemoveAt(segments - 1);
        else { looks.RemoveAt(point); looks[point - 1] = null; }
    }

    static SegLook? Plain(SegLook l) => l.IsPlain ? null : l;
}
