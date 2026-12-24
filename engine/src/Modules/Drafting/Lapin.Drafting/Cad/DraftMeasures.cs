using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting.Cad;

/// <summary>
/// A drafted polyline's measures written on the drawing (forum topic 490, decisions 3170–3173): its whole length (an open one's
/// <c>L = …</c>, a closed one's perimeter <c>P = …</c>), a closed one's area (<c>A = … m²</c>) and each side's length, as the
/// inspector's rows list them, each switched on by its own box there. Off by default: nothing is written until asked.
/// <para>
/// Kept as <c>measures</c>: <c>{length?: true, area?: true, sides?: [i…], dimStyle?, lengthText?, areaText?}</c>. Live: worked
/// out from the outline on every draw, never stored, so they follow every grip, vertex and side typed. Written in the drafting
/// standards' dimension style (its own <c>dimStyle</c> when given): its text style, unit, precision and zeros for lengths, its
/// text gap and placement for the sides; areas to the project's area step and unit. The view, sheets, the PDF and DXF write them
/// alike, as the engine draws them.
/// </para>
/// <para>
/// Placed as a dimension's value is: a side's along the side, at its middle, reading up (ISO 129-1), a gap off it, outside a
/// closed outline; a closed one's area and perimeter one over the other inside it (at its centre, or across its widest span
/// there when the centre falls outside); an open one's length halfway along it, on the side away from the sides' values.
/// </para>
/// <para>
/// <c>lengthText</c> and <c>areaText</c> are the user's own words around the value (<c>{value}</c>; without it the value
/// follows the words): the local notation stays theirs, the defaults <see cref="LengthOpen"/>, <see cref="LengthClosed"/> and
/// <see cref="AreaDefault"/>.
/// </para>
/// </summary>
public static class DraftMeasures
{
    public const string Key = "measures";
    public const string LengthOpen = "L = {value}";
    public const string LengthClosed = "P = {value}";
    public const string AreaDefault = "A = {value}";
    public const string Token = "{value}";

    /// <summary>What a polyline writes of itself.</summary>
    public sealed record Shown(bool Length, bool Area, SortedSet<int> Sides, string? DimStyle, string? LengthText, string? AreaText)
    {
        public bool Any => Length || Area || Sides.Count > 0;
    }

    /// <summary>What <paramref name="e"/> writes of its polyline <paramref name="p"/>; null when nothing.</summary>
    public static Shown? Of(Entity e, Polyline p) => Read(e.Attrs[Key], p);

    /// <summary>Read from <paramref name="n"/> for <paramref name="p"/> (sides within its sides; the area only when closed).</summary>
    public static Shown? Read(JsonNode? n, Polyline p)
    {
        if (n is not JsonObject o) return null;
        var s = new Shown(True(o["length"]), p.Closed && True(o["area"]), DraftEdges.Read(o["sides"], p.SideCount), Text(o["dimStyle"]), Text(o["lengthText"]), Text(o["areaText"]));
        return s.Any ? s : null;
    }

    static bool True(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;
    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s : null;

    /// <summary>
    /// <paramref name="patch"/> merged into <paramref name="attrs"/>' measures for <paramref name="p"/>: <c>length</c>, <c>area</c>
    /// (true, or false/null off), <c>sides</c> (the indices shown; [] or null none), <c>dimStyle</c>, <c>lengthText</c>,
    /// <c>areaText</c> (null or empty: the standard's); a patch of null takes them all off. The key goes when nothing is left on.
    /// </summary>
    public static void Merge(JsonObject attrs, Polyline? p, JsonNode? patch)
    {
        if (patch is null) { attrs.Remove(Key); return; }
        if (patch is not JsonObject po) throw new CommandException("Measures are {length, area, sides, dimStyle, lengthText, areaText}.");
        if (p == null) throw new CommandException("Only a polyline's or a rectangle's measures are written on the drawing.");
        var cur = attrs[Key] is JsonObject had ? (JsonObject)had.DeepClone() : new JsonObject();
        foreach (var k in new[] { "length", "area" })
        {
            if (!po.ContainsKey(k)) continue;
            if (po[k] is null || (po[k] is JsonValue v && v.TryGetValue<bool>(out var b) && !b)) cur.Remove(k);
            else if (True(po[k]))
            {
                if (k == "area" && !p.Closed) throw new CommandException("Only a closed polyline has an area to write.");
                cur[k] = true;
            }
            else throw new CommandException($"„{k}” is true or false.");
        }
        if (po.ContainsKey("sides"))
        {
            if (po["sides"] is JsonArray sa && sa.Count > 0)
            {
                if (sa.Any(x => Json.Number(x) is not { } v || v != Math.Floor(v) || v < 0 || v >= p.SideCount))
                    throw new CommandException($"A side is a number from 0 to {p.SideCount - 1}.");
                var list = DraftEdges.Read(sa, p.SideCount);
                cur["sides"] = new JsonArray([.. list.Select(i => (JsonNode)i)]);
            }
            else cur.Remove("sides");
        }
        foreach (var k in new[] { "dimStyle", "lengthText", "areaText" })
        {
            if (!po.ContainsKey(k)) continue;
            if (Text(po[k]) is { } t) cur[k] = t.Length > 200 ? throw new CommandException("Keep the words under 200 characters.") : t;
            else if (po[k] is null || (po[k] is JsonValue sv && sv.TryGetValue<string>(out _))) cur.Remove(k);
            else throw new CommandException($"„{k}” is a text.");
        }
        if (Read(cur, p) is null) attrs.Remove(Key);
        else attrs[Key] = cur;
    }

    /// <summary>
    /// <paramref name="attrs"/>' measures carried from <paramref name="old"/> to <paramref name="next"/> (the same polyline reshaped):
    /// the sides shown kept where they were as a hidden side is (<see cref="DraftEdges.Remap"/>), the area off when it opens;
    /// all off when it is no longer a polyline.
    /// </summary>
    public static void Carry(JsonObject attrs, Shape? old, Shape next)
    {
        if (attrs[Key] is not JsonObject o) return;
        if (next is not Polyline pn) { attrs.Remove(Key); return; }
        var cur = (JsonObject)o.DeepClone();
        if (old is Polyline po && o["sides"] is JsonArray)
        {
            var kept = DraftEdges.Remap(po, pn, DraftEdges.Read(o["sides"], po.SideCount)) ?? [];
            if (kept.Count > 0) cur["sides"] = new JsonArray([.. kept.Select(i => (JsonNode)i)]);
            else cur.Remove("sides");
        }
        if (!pn.Closed) cur.Remove("area");
        if (Read(cur, pn) is null) attrs.Remove(Key);
        else attrs[Key] = cur;
    }

    /// <summary>The words around a value: the user's (<c>{value}</c> replaced, or the value after them), else the default.</summary>
    public static string Words(string? own, string fallback, string value)
    {
        var f = own ?? fallback;
        return f.Contains(Token) ? f.Replace(Token, value) : $"{f.TrimEnd()} {value}".TrimStart();
    }

    /// <summary>A side's length, its arc's when it bends.</summary>
    public static double SideLength(Polyline p, int i) { var (a, b) = p.Side(i); return Bulge.Length(a, b, p.BulgeOf(i)); }

    /// <summary>Side i's middle: its chord's, or its arc's.</summary>
    static Vec2 SideMid(Polyline p, int i)
    {
        var (a, b) = p.Side(i);
        var bulge = p.BulgeOf(i);
        if (Math.Abs(bulge) <= Bulge.Straight || (b - a).Length < 1e-15) return (a + b) * 0.5;
        var (c, r, from, sweep) = Bulge.Arc(a, b, bulge);
        var t = from + sweep / 2;
        return c + new Vec2(Math.Cos(t), Math.Sin(t)) * r;
    }

    /// <summary>
    /// The texts <paramref name="e"/>'s polyline <paramref name="p"/> writes of itself on <paramref name="mk"/>, in
    /// <paramref name="color"/> unless its dimension style colours its values (a halftone's, <paramref name="toned"/>, always in
    /// its colour); none when it shows nothing.
    /// </summary>
    public static void Write(ViewContext c, ViewMark mk, Entity e, Polyline p, string color, bool toned = false)
    {
        if (Of(e, p) is not { } s || p.Pts.Count < 2) return;
        var param = new JsonObject();
        if (s.DimStyle != null) param["dimStyle"] = s.DimStyle;
        var style = Standards.ResolveDim(c.Book, param);
        var text = Standards.ResolveText(c.Book, param);
        var ink = toned ? color : style.TextColor ?? text.Color ?? color;
        var mm = c.Mm;
        // On its polyline's layer in DXF, so the layer turned off there takes them with it.
        var layer = e.Str("layer") ?? "0";
        var gap = style.TextGap * mm;
        string Len(double v) => Standards.FormatDimension(v, style);
        // Raised millimetres (forum topic 625) as smaller digits lifted.
        void Put(PenText t, string colour) { foreach (var piece in style.RaisesMillimetres ? RaisedDigits.Pieces(t, mm) : [t]) mk.Text(piece, colour); }
        PenText T(Vec2 at, string words, double angle, string baseline) => new(at, words, text.Height, angle, "middle", baseline, text.Bold, text.Font, text.Italic) { Layer = layer };
        // A value a gap off a line, on its up side (sign +1) or under it (−1), standing on its baseline as a dimension's does.
        var h = text.Height * mm;
        Vec2 Off(Vec2 mid, Vec2 up, double sign) => sign > 0 ? mid + up * gap : mid - up * (gap + h);
        var flat = p.Flat();
        var rings = p.Closed ? new[] { flat.Pts.ToArray() } : null;
        // Which way is up for each side's value: readable, and out of a closed outline.
        var away = new Dictionary<int, double>();
        foreach (var i in s.Sides)
        {
            var (a, b) = p.Side(i);
            if ((b - a).Length < 1e-9) continue;
            var deg = Standards.ReadableUpDeg(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI);
            var up = new Vec2(-Math.Sin(deg * Math.PI / 180), Math.Cos(deg * Math.PI / 180));
            var mid = SideMid(p, i);
            var sign = rings != null && Polygon2.Inside(rings, mid + up * Math.Max(gap, 1e-6)) ? -1.0 : 1.0;
            if (style.Placement == "below" && rings == null) sign = -1;
            away[i] = sign;
            var words = Len(SideLength(p, i));
            mk.Text(style.Placement == "centered" ? T(mid, words, deg, "middle") : T(Off(mid, up, sign), words, deg, "bottom"), ink);
        }
        if (p.Closed)
        {
            var lines = new List<string>();
            if (s.Area && Geo.Area(p) is { } area) lines.Add(Words(s.AreaText, AreaDefault, AreaRounding.Text(area, c.Book.AreaRounding, ProjectQuantities.AreaUnit(c.Book))));
            if (s.Length) lines.Add(Words(s.LengthText, LengthClosed, Len(Geo.Length(p))));
            if (lines.Count == 0) return;
            var at = InsidePoint(flat.Pts);
            if (lines.Count == 1) Put(T(at, lines[0], 0, "middle"), ink);
            else
            {
                Put(T(at + new Vec2(0, gap / 2), lines[0], 0, "bottom"), ink);
                Put(T(at - new Vec2(0, gap / 2 + h), lines[1], 0, "bottom"), ink);
            }
        }
        else if (s.Length)
        {
            // Halfway along it, on its side there away from the side's own value.
            var total = Geo.Length(p);
            var (i, at) = Along(p, total / 2);
            var (a, b) = p.Side(i);
            var deg = Standards.ReadableUpDeg(Math.Atan2(b.Y - a.Y, b.X - a.X) * 180 / Math.PI);
            var up = new Vec2(-Math.Sin(deg * Math.PI / 180), Math.Cos(deg * Math.PI / 180));
            var sign = away.TryGetValue(i, out var taken) ? -taken : -1.0;
            Put(T(Off(at, up, sign), Words(s.LengthText, LengthOpen, Len(total)), deg, "bottom"), ink);
        }
    }

    /// <summary>The side the point <paramref name="d"/> along <paramref name="p"/> is on, and the point (on its chord for an arc side).</summary>
    static (int Side, Vec2 At) Along(Polyline p, double d)
    {
        for (var i = 0; i < p.SideCount; i++)
        {
            var l = SideLength(p, i);
            if (d <= l + 1e-12 || i == p.SideCount - 1)
            {
                var (a, b) = p.Side(i);
                if (Math.Abs(p.BulgeOf(i)) > Bulge.Straight && (b - a).Length > 1e-15)
                {
                    var (c, r, from, sweep) = Bulge.Arc(a, b, p.BulgeOf(i));
                    var t = from + sweep * Math.Clamp(l > 0 ? d / l : 0, 0, 1);
                    return (i, c + new Vec2(Math.Cos(t), Math.Sin(t)) * r);
                }
                return (i, l > 0 ? a + (b - a) * Math.Clamp(d / l, 0, 1) : a);
            }
            d -= l;
        }
        return (0, p.Pts[0]);
    }

    /// <summary>
    /// A point inside a ring for its values: the middle of its widest span across, on its centre's horizontal or on one of seven
    /// across its height; of the widest, the one halfway up them (a rectangle's centre; the middle of an L's wide leg, not its corner).
    /// </summary>
    public static Vec2 InsidePoint(IReadOnlyList<Vec2> ring)
    {
        var centre = Polygon2.Centroid(ring);
        var (lo, hi) = (ring.Min(q => q.Y), ring.Max(q => q.Y));
        var spans = new List<(double Width, Vec2 At)>();
        foreach (var y in Enumerable.Range(1, 7).Select(k => lo + (hi - lo) * k / 8).Prepend(centre.Y))
        {
            var xs = new List<double>();
            for (int i = 0, j = ring.Count - 1; i < ring.Count; j = i++)
            {
                var (a, b) = (ring[j], ring[i]);
                if ((a.Y > y) != (b.Y > y)) xs.Add(a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y));
            }
            xs.Sort();
            for (var k = 0; k + 1 < xs.Count; k += 2) spans.Add((xs[k + 1] - xs[k], new Vec2((xs[k] + xs[k + 1]) / 2, y)));
        }
        if (spans.Count == 0) return centre;
        var widest = spans.Max(x => x.Width);
        // Of the widest, the one in the middle of their heights, so the values stand clear of the edges over and under them.
        var tied = spans.Where(x => x.Width >= widest * 0.99).ToList();
        var middle = (tied.Min(x => x.At.Y) + tied.Max(x => x.At.Y)) / 2;
        return tied.MinBy(x => (Math.Round(Math.Abs(x.At.Y - middle), 9), Math.Abs(x.At.X - centre.X))).At;
    }
}
