using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// What a group's label says and where it stands (decisions 221, 222): the text's parts in order, the mark's balloon, the text's
/// direction, the side of the bars it stands on and how far off them (paper mm), the leader (none, one, or one to each bar seen
/// as a dot) and, for a distribution, the dimension string it is marked with. A style is kept as a partial object wherever it
/// is set (the project's settings by kind, the type, the element) and resolved most-specific-wins.
/// </summary>
public sealed record LabelStyle(IReadOnlyList<string> Parts, bool Balloon, string Direction, string Side, double Offset, string Leader, string Line)
{
    public static readonly string[] Kinds = ["bars", "stirrups", "columnBars", "runs", "sets", "freeSets"];
    public static readonly string[] Tokens = ["count", "diameter", "step", "length", "mark", "steel", "layer"];
    public static readonly string[] Directions = ["horizontal", "along"];
    /// <summary>In the view's coordinates; <c>auto</c>: to the right of dots, above lines, under a distribution's string.</summary>
    public static readonly string[] Sides = ["auto", "above", "below", "left", "right"];
    /// <summary><c>each</c>: a line to every bar seen as a dot (one for one); to a group of lines, one as <c>one</c>.</summary>
    public static readonly string[] Leaders = ["none", "one", "each"];
    /// <summary><c>string</c>: a distribution marked as a dimension string without values; <c>none</c>: the text and balloon beside its bars.</summary>
    public static readonly string[] Lines = ["none", "string"];
    public const string Key = "label";

    /// <summary>The kind the style was made for: what an old <c>leader: true</c> means when it is applied.</summary>
    public string Kind { get; init; } = "bars";

    /// <summary>
    /// What marks a string's ends (decision 3483): Lapin's 2 mm tick (the default, drawn as before), an oblique slash, an open or a
    /// closed arrowhead, a dot, nothing, or a symbol of the user's (<c>symbol:&lt;id&gt;</c>, a <c>LapinSymbol</c>, decision 3484).
    /// </summary>
    public static readonly string[] EndSymbols = ["tick", "slash", "arrow", "closedArrow", "dot", "none"];
    public const string SymbolPrefix = "symbol:";
    public string StartSymbol { get; init; } = "tick";
    public string EndSymbol { get; init; } = "tick";
    /// <summary>The end symbols' size (paper mm; null: each one's own, a tick's 2) and pen (mm; null: the leader's), and colour (null: the label's).</summary>
    public double? SymbolSize { get; init; }
    public double? SymbolWeight { get; init; }
    public string? SymbolColor { get; init; }

    /// <summary>Whether the string's ends are Lapin's own ticks as they always were (drawn by the same code, so the drawing is the same).</summary>
    public bool PlainEnds => StartSymbol == "tick" && EndSymbol == "tick" && SymbolSize == null && SymbolWeight == null && SymbolColor == null;

    /// <summary>Whether a name is an end symbol: a built-in one, or a symbol of the user's.</summary>
    public static bool IsEndSymbol(string s) => EndSymbols.Contains(s) || (s.StartsWith(SymbolPrefix, StringComparison.Ordinal) && s.Length > SymbolPrefix.Length);

    /// <summary>A built-in end symbol's own size (paper mm) when the style gives none.</summary>
    public static double DefaultSize(string symbol) => symbol switch { "slash" => 3, "arrow" or "closedArrow" => 2.5, "dot" => 1.2, _ => RebarLabels.TickMm };

    public static LabelStyle Default(string kind) => kind switch
    {
        "stirrups" or "runs" => new LabelStyle(["count", "diameter", "step"], true, "along", "auto", 4, "one", "string") { Kind = kind },
        "columnBars" => new LabelStyle(["count", "diameter"], true, "horizontal", "auto", 4, "each", "none") { Kind = kind },
        // A rebar set's tag (decision 730, Revit's multi-rebar annotation): the distribution line on the bars, „12Ø12/150 B1”.
        "sets" => new LabelStyle(["count", "diameter", "step", "layer"], true, "along", "auto", 0, "one", "string") { Kind = kind },
        // A set of free bars (decision 3482): as a rebar set's, its string across the bars' middle, „4Ø16/120”.
        "freeSets" => new LabelStyle(["count", "diameter", "step"], true, "along", "auto", 0, "one", "string") { Kind = kind },
        _ => new LabelStyle(["count", "diameter", "length"], true, "horizontal", "auto", 4, "each", "none") { Kind = kind },
    };

    /// <summary>The style with a partial one's fields over it (an old boolean leader: yes is the kind's default, no is none).</summary>
    public LabelStyle Apply(JsonObject? o)
    {
        if (o == null) return this;
        var parts = o["parts"] is JsonArray pa ? pa.Select(x => (string?)x).OfType<string>().ToList() : null;
        var leader = o["leader"] is JsonValue lv && lv.TryGetValue<bool>(out var lb) ? (lb ? Default(Kind).Leader : "none")
            : (string?)o["leader"] is { } ls && Leaders.Contains(ls) ? ls : Leader;
        return this with
        {
            Parts = parts is { Count: > 0 } ? parts : Parts,
            Balloon = o["balloon"] is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : Balloon,
            Direction = (string?)o["direction"] ?? Direction, Side = (string?)o["side"] ?? Side, Offset = Json.Number(o["offset"]) ?? Offset,
            Leader = leader, Line = (string?)o["line"] is { } ln && Lines.Contains(ln) ? ln : Line,
            StartSymbol = (string?)o["startSymbol"] is { } ss && IsEndSymbol(ss) ? ss : StartSymbol,
            EndSymbol = (string?)o["endSymbol"] is { } es && IsEndSymbol(es) ? es : EndSymbol,
            SymbolSize = Json.Number(o["symbolSize"]) ?? SymbolSize, SymbolWeight = Json.Number(o["symbolWeight"]) ?? SymbolWeight,
            SymbolColor = (string?)o["symbolColor"] ?? SymbolColor,
        };
    }

    /// <summary>The style of a group of <paramref name="kind"/>: the defaults, the project's, the type's, then the element's.</summary>
    public static LabelStyle Resolve(string kind, RebarSettings st, JsonObject? type = null, JsonObject? element = null) =>
        Default(kind).Apply(st.Labels.GetValueOrDefault(kind)).Apply(type).Apply(element);

    public JsonObject ToJson() => new()
    {
        ["parts"] = new JsonArray(Parts.Select(p => (JsonNode)p).ToArray()), ["balloon"] = Balloon, ["direction"] = Direction, ["side"] = Side, ["offset"] = Offset, ["leader"] = Leader, ["line"] = Line,
        ["startSymbol"] = StartSymbol, ["endSymbol"] = EndSymbol, ["symbolSize"] = SymbolSize, ["symbolWeight"] = SymbolWeight, ["symbolColor"] = SymbolColor,
    };

    /// <summary>The direction's angle (degrees, the view's x axis at 0) when it is one; null for horizontal and along.</summary>
    public static double? AngleOf(string direction) =>
        direction.StartsWith("angle:", StringComparison.Ordinal) && double.TryParse(direction.AsSpan(6), NumberStyles.Float, CultureInfo.InvariantCulture, out var a) ? a : null;

    /// <summary>
    /// A partial style with a command's patch merged in, checked (a field set to null goes back to inheriting); null when nothing is left.
    /// The parts come as a list or as one string of tokens ("count diameter length"); a boolean leader (the old way) is none when no, inherited when yes.
    /// </summary>
    public static JsonObject? Patch(JsonObject? now, JsonNode? patch)
    {
        if (patch == null) return null;
        if (patch is not JsonObject po) throw new CommandException("A label style is an object: parts, balloon, direction, side, offset, leader, line, startSymbol, endSymbol, symbolSize, symbolWeight, symbolColor.");
        var o = now?.DeepClone() as JsonObject ?? new JsonObject();
        foreach (var (k, v) in po)
        {
            if (v == null) { o.Remove(k); continue; }
            switch (k)
            {
                case "parts":
                {
                    var tokens = v is JsonArray a ? a.Select(x => (string?)x).OfType<string>().ToList() : ((string?)v ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
                    foreach (var t in tokens)
                        if (!Tokens.Contains(t) && !t.StartsWith("text:", StringComparison.Ordinal))
                            throw new CommandException($"„{t}” is not a part of a label ({string.Join(", ", Tokens)}, text:…).");
                    if (tokens.Count == 0) o.Remove(k); else o[k] = new JsonArray(tokens.Select(t => (JsonNode)t).ToArray());
                    break;
                }
                case "balloon":
                    o[k] = v is JsonValue bv && bv.TryGetValue<bool>(out var b) ? b : throw new CommandException("balloon is yes or no.");
                    break;
                case "leader":
                {
                    if (v is JsonValue lv && lv.TryGetValue<bool>(out var lb)) { if (lb) o.Remove(k); else o[k] = "none"; break; }
                    var l = (string?)v ?? "";
                    if (!Leaders.Contains(l)) throw new CommandException("The leader is none, one, or one to each bar (each).");
                    o[k] = l;
                    break;
                }
                case "line":
                {
                    var l = (string?)v ?? "";
                    if (!Lines.Contains(l)) throw new CommandException("A distribution is marked with a dimension string (string) or without a line (none).");
                    o[k] = l;
                    break;
                }
                case "direction":
                {
                    var d = (string?)v ?? "";
                    if (!Directions.Contains(d) && AngleOf(d) == null) throw new CommandException("The text runs horizontal, along the bars, or at an angle (angle:30).");
                    o[k] = d;
                    break;
                }
                case "side":
                {
                    var s = (string?)v ?? "";
                    if (!Sides.Contains(s)) throw new CommandException("The label stands above, below, left or right of the bars, or where it fits (auto).");
                    o[k] = s;
                    break;
                }
                case "offset":
                {
                    var off = Json.Number(v) ?? throw new CommandException("The offset is in mm on paper.");
                    if (!(off >= 0 && off <= 100)) throw new CommandException("The offset is between 0 and 100 mm.");
                    o[k] = off;
                    break;
                }
                case "startSymbol" or "endSymbol":
                {
                    var sym = (string?)v ?? "";
                    if (!IsEndSymbol(sym)) throw new CommandException("A string's end is a tick, slash, arrow, closedArrow, dot, none, or symbol:<id> (a symbol of the project).");
                    o[k] = sym;
                    break;
                }
                case "symbolSize":
                {
                    var size = Json.Number(v) ?? throw new CommandException("The end symbols' size is in mm on paper.");
                    if (!(size >= 0.5 && size <= 20)) throw new CommandException("The end symbols are 0.5 to 20 mm.");
                    o[k] = size;
                    break;
                }
                case "symbolWeight":
                {
                    var w = Json.Number(v) ?? throw new CommandException("The end symbols' pen is in mm.");
                    if (!(w >= 0.05 && w <= 2)) throw new CommandException("The end symbols' pen is 0.05 to 2 mm.");
                    o[k] = w;
                    break;
                }
                case "symbolColor":
                {
                    var col = ((string?)v ?? "").Trim();
                    if (!System.Text.RegularExpressions.Regex.IsMatch(col, "^#[0-9a-fA-F]{6}$")) throw new CommandException("A colour is #rrggbb.");
                    o[k] = col.ToLowerInvariant();
                    break;
                }
                default: throw new CommandException($"„{k}” is not a field of a label style.");
            }
        }
        return o.Count > 0 ? o : null;
    }

    /// <summary>Never a balloon without a mark: an empty circle says nothing.</summary>
    public bool ShowsBalloon(int mark) => Balloon && mark > 0;

    /// <summary>What a group's label says of it, part by part: "41Ø8/150", "3Ø16 L=6000"; each part as the project's notation writes it (decision 864; null: Lapin's own).</summary>
    public string Text(LabelFacts f, Notation? n = null)
    {
        n ??= RebarNotation.Default;
        var sb = new System.Text.StringBuilder();
        string? last = null;
        foreach (var part in Parts)
        {
            string? s = part switch
            {
                "count" => f.Count.Length > 0 ? n.Format("count", k => k == "count" ? f.Count : null) : null,
                // A steel with its own symbol (RB, DB) writes it in the notation's diameter template instead of the notation's symbol;
                // the template reads the bar's steel too ({steel}, or a formula choosing the symbol by grade).
                "diameter" => f.Symbol == null && ReferenceEquals(n, RebarNotation.Default) ? RebarShapes.Dia(f.Diameter)
                    : n.Format("diameter", k => k == "d" ? Lapin.Model.Numbers.Mm(f.Diameter) : k == "symbol" ? f.Symbol : k == "steel" ? f.Steel : null),
                "step" => f.Step != null ? n.Format("step", k => k == "step" ? f.Step : null) : null,
                "length" => f.Length is { } len ? n.Format("length", k => k == "length" ? RebarShapes.Mm(len) : null) : null,
                "mark" => f.Mark.Length > 0 ? f.Mark : null,
                "layer" => f.Layer,
                "steel" => f.Steel.Length > 0 ? n.Format("steel", k => k == "steel" ? f.Steel : null) : null,
                _ => part.StartsWith("text:", StringComparison.Ordinal) ? part[5..] : null,
            };
            if (string.IsNullOrEmpty(s)) continue;
            // The diameter sits on the count (3Ø16) and the step on the diameter (Ø8/150); the rest a word apart.
            var glued = sb.Length == 0 || part == "step" || (part == "diameter" && last == "count");
            if (!glued) sb.Append(' ');
            sb.Append(s);
            last = part;
        }
        // A template may start with a space („ Ø 10”): none before the first part (Lapin's own notation has none, and its text stays as it was).
        return n.IsDefault ? sb.ToString() : sb.ToString().Trim();
    }
}

/// <summary>What a label can say of a group: how many ("41", "2×41"), the diameter, the step text, the length of one, the mark, the steel.</summary>
/// <remarks>The mark as written (decision 729: its prefix and pattern), "" for none; the layer of a set (B1, T2…), null for any other group.</remarks>
/// <remarks><paramref name="Symbol"/>: the steel's own symbol when the rules give it one (docs/plan-national-packs.md P2), null for the notation's.</remarks>
public sealed record LabelFacts(string Count, double Diameter, string? Step, double? Length, string Mark, string Steel, string? Layer = null, string? Symbol = null);

/// <summary>
/// Where the user put a label, each part null when left to the engine: its point (the balloon's, or the text's without one),
/// the leader's elbow, and a distribution's string offset (paper mm, signed, from the bars' edge on the string's side). Kept as
/// <c>{at, elbow, offset}</c> on a bar's or a distribution's <c>label</c>, and on the view for generated labels; an old <c>[x, y]</c> is the point alone.
/// </summary>
/// <remarks>
/// Kept where the place is, so per view (GitHub #334, #337; decisions 4750, 4751): the text's own <see cref="Direction"/> in this view
/// (over the style's), and on a string, the text slid along it (<see cref="Slide"/>, paper mm from its middle) or put beside it
/// (<see cref="Text"/>, a point of the view, joined to the string by a leader with a shoulder under the text).
/// </remarks>
public sealed record LabelPlace(Vec2? At, Vec2? Elbow, double? Offset)
{
    public static readonly LabelPlace None = new(null, null, null);
    /// <summary>How the text runs in this view: horizontal, along, or angle:&lt;degrees&gt;; null: the style's.</summary>
    public string? Direction { get; init; }
    /// <summary>A string's text slid along the string, paper mm from its middle (signed, as the text reads); null: centred.</summary>
    public double? Slide { get; init; }
    /// <summary>A string's text put beside it: where it starts; null: on the string.</summary>
    public Vec2? Text { get; init; }
    public bool IsEmpty => At == null && Elbow == null && Offset == null && Direction == null && Slide == null && Text == null;

    public static LabelPlace? From(JsonNode? n) => n switch
    {
        JsonArray a => new LabelPlace(Rebars.P(a), null, null),
        JsonObject o => new LabelPlace(o["at"] is JsonArray at ? Rebars.P(at) : null, o["elbow"] is JsonArray el ? Rebars.P(el) : null, Json.Number(o["offset"]))
        {
            Direction = (string?)o["direction"] is { } d && (LabelStyle.Directions.Contains(d) || LabelStyle.AngleOf(d) != null) ? d : null,
            Slide = Json.Number(o["slide"]),
            Text = o["text"] is JsonArray tx ? Rebars.P(tx) : null,
        },
        _ => null,
    };

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (At is { } at) o["at"] = Rebars.J(at);
        if (Elbow is { } elbow) o["elbow"] = Rebars.J(elbow);
        if (Offset is { } off) o["offset"] = off;
        if (Direction is { } d) o["direction"] = d;
        if (Slide is { } sl) o["slide"] = sl;
        if (Text is { } tx) o["text"] = Rebars.J(tx);
        return o;
    }

    /// <summary>A command's fields written over what is kept (an old array first made an object): a point or a number sets, null takes away.</summary>
    public static void Write(JsonObject into, JsonObject a)
    {
        foreach (var k in new[] { "at", "elbow", "text" })
            if (a.ContainsKey(k)) { if (a[k] is JsonArray) into[k] = Rebars.J(Args.Point(a[k], k == "at" ? "the label's point" : k == "elbow" ? "the leader's elbow" : "the text's point")); else into.Remove(k); }
        if (a.ContainsKey("offset"))
        {
            if (Json.Number(a["offset"]) is { } off)
            {
                if (!(off >= -100 && off <= 100)) throw new CommandException("The string stands within 100 mm of the bars.");
                into["offset"] = Math.Round(off, 2);
            }
            else into.Remove("offset");
        }
        if (a.ContainsKey("slide"))
        {
            if (Json.Number(a["slide"]) is { } sl)
            {
                if (!(sl >= -1000 && sl <= 1000)) throw new CommandException("The text slides at most 1000 mm along its string.");
                into["slide"] = Math.Round(sl, 2);
            }
            else into.Remove("slide");
        }
        if (a.ContainsKey("direction"))
        {
            if ((string?)a["direction"] is { } d)
            {
                if (LabelStyle.AngleOf(d) is { } deg)
                {
                    if (!double.IsFinite(deg)) throw new CommandException("The text runs horizontal, along the bars, or at an angle (angle:30).");
                    // Kept as it reads, between -90° and 90°.
                    var r = ((deg % 180) + 180) % 180;
                    if (r > 90 + 1e-9) r -= 180;
                    d = "angle:" + Math.Round(r, 2).ToString(CultureInfo.InvariantCulture);
                }
                else if (!LabelStyle.Directions.Contains(d)) throw new CommandException("The text runs horizontal, along the bars, or at an angle (angle:30).");
                into["direction"] = d;
            }
            else into.Remove("direction");
        }
    }
}

/// <summary>A distribution's string: its path as seen, where its bars cross it (distances along), and how far across the bars reach (to the left of the path, as <see cref="PathCurve"/> has y).</summary>
public sealed record LabelString(PathCurve Path, IReadOnlyList<double> Stations, double Lo, double Hi);

/// <summary>
/// A group's label asked for while its bars are drawn, and drawn once the view's groups are all known, so the labels left
/// where the engine puts them stack in the marks' order and never share a point. Its place is the user's when they moved it
/// (<see cref="Placed"/>): a bar's or a distribution's on the entity, a generated group's on the view (<c>rebarLabels</c>).
/// </summary>
public sealed record LabelRequest(ViewMark Mark, string Owner, string Key, LabelStyle Style, string Text, int MarkNo, string Color,
    IReadOnlyList<(Vec2 A, Vec2 B)> Segments, IReadOnlyList<Vec2> Dots, Vec2? Along, LabelPlace? Placed)
{
    /// <summary>A bar's or a distribution's own label is told to the interface as <c>data.label</c> (its grip drives the entity); a generated one in <c>data.labels</c>.</summary>
    public bool Own { get; init; }
    /// <summary>The side taken for <c>auto</c> when the group knows better than the rule.</summary>
    public string? AutoSide { get; init; }
    /// <summary>A distribution's string, drawn when the style asks for it (<see cref="LabelStyle.Line"/>).</summary>
    public LabelString? String { get; init; }
    /// <summary>The mark as the balloon writes it (decision 729: R12, U3); null: the number alone.</summary>
    public string? MarkText { get; init; }
    /// <summary>The balloon's text.</summary>
    public string Balloon => MarkText is { Length: > 0 } t ? t : MarkNo.ToString(CultureInfo.InvariantCulture);
}

public static class RebarLabels
{
    public const string ViewKey = "rebarLabels";
    /// <summary>The leader's pen, and the string's.</summary>
    public const double LeaderWidth = 0.25;
    /// <summary>A string's tick: 2 mm on paper across the line, as a dimension's.</summary>
    public const double TickMm = 2;

    /// <summary>Where the user put a generated group's label on this view, if they did.</summary>
    public static LabelPlace? PlacedOn(Entity view, string owner, string key) =>
        view.Attrs[ViewKey] is JsonObject o ? LabelPlace.From(o[$"{owner}:{key}"]) : null;

    /// <summary>The facts a bar or a distribution drawn by hand gives its label.</summary>
    public static LabelFacts FactsOf(Entity e, RebarSpec s, RebarSettings st, string count, string? step = null) =>
        new(count, s.Diameter, step, RebarShapes.Length(s), RebarMarks.TextOf(st, e), e.Str("steel") ?? st.Steel, Symbol: st.SymbolOf(e.Str("steel") ?? st.Steel));

    /// <summary>The partial style kept on a bar or a distribution (<c>label.style</c>).</summary>
    public static JsonObject? StyleOf(Entity e) => e.Attrs[LabelStyle.Key] is JsonObject o ? o["style"] as JsonObject : null;

    /// <summary>
    /// The labels drawn, the marks' order first (a label without a mark last), each where the user put it, else beside its bars on the
    /// style's side and shifted a row (the text's height and 2 mm) past any label already standing there: under one another for
    /// groups of dots (a cross-section), away from the bars for lines. A distribution with a string is marked along it instead.
    /// </summary>
    public static void Draw(ViewContext c, RebarSettings st, IReadOnlyList<LabelRequest> requests)
    {
        var taken = requests.Where(r => r.Placed?.At != null).Select(r => r.Placed!.At!.Value).ToList();
        var order = requests.Select((r, i) => (r, i)).OrderBy(x => x.r.MarkNo > 0 ? 0 : 1).ThenBy(x => new string((x.r.MarkText ?? "").Where(ch => !char.IsDigit(ch)).ToArray()), StringComparer.Ordinal).ThenBy(x => x.r.MarkNo).ThenBy(x => x.i).Select(x => x.r);
        foreach (var r in order)
        {
            var data = r.String != null && r.Style.Line == "string" ? DrawString(c, st, r, r.String) : DrawBeside(c, st, r, taken);
            if (data == null) continue;
            var mk = r.Mark;
            mk.Data ??= new JsonObject();
            if (r.Own) mk.Data["label"] = data;
            else
            {
                if (mk.Data["labels"] is not JsonArray labels) mk.Data["labels"] = labels = new JsonArray();
                data["owner"] = r.Owner;
                data["key"] = r.Key;
                labels.Add((JsonNode)data);
            }
        }
    }

    /// <summary>The text (and balloon) beside the bars, as decision 221 draws them; what the interface is told of the label, or null for a group with nothing drawn.</summary>
    static JsonObject? DrawBeside(ViewContext c, RebarSettings st, LabelRequest r, List<Vec2> taken)
    {
        var row = (st.TextHeight + 2) * c.Mm;
        var r0 = st.Balloon / 2 * c.Mm;
        var balloon = r.Style.ShowsBalloon(r.MarkNo);
        var place = r.Placed ?? LabelPlace.None;
        var pts = r.Segments.SelectMany(s => new[] { s.A, s.B }).Concat(r.Dots).ToList();
        if (pts.Count == 0) return null;
        var (lo, hi) = (new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y)), new Vec2(pts.Max(p => p.X), pts.Max(p => p.Y)));
        var side = r.Style.Side == "auto" ? r.AutoSide ?? (r.Along == null ? "right" : "above") : r.Style.Side;
        var (u, angle, horizontal) = Reading(r);
        Vec2 at;
        if (place.At is { } placed) at = placed;
        else
        {
            var off = r.Style.Offset * c.Mm + (balloon ? r0 : 0);
            at = side switch
            {
                "below" => new Vec2((lo.X + hi.X) / 2, lo.Y - off),
                "left" => new Vec2(lo.X - off, (lo.Y + hi.Y) / 2),
                "right" => new Vec2(hi.X + off, (lo.Y + hi.Y) / 2),
                _ => new Vec2((lo.X + hi.X) / 2, hi.Y + off),
            };
            // A balloon-led label along the bars is centred as a whole over the middle.
            if (!horizontal && balloon) at -= u * ((r.Text.Length * st.TextHeight * 0.3 + 0.5) * c.Mm);
            var shift = r.Along == null ? new Vec2(0, -1) : side switch { "below" => new Vec2(0, -1), "left" => new Vec2(-1, 0), "right" => new Vec2(1, 0), _ => new Vec2(0, 1) };
            for (var guard = 0; guard < 64; guard++)
            {
                var near = taken.Where(q => (q - at).Length < row * 0.99).ToList();
                if (near.Count == 0) break;
                at = near.OrderBy(q => Vec2.Dot(q - at, shift)).Last() + shift * row;
            }
        }
        taken.Add(at);
        var mk = r.Mark;
        var data = new JsonObject { ["at"] = Rebars.J(at) };
        if (balloon)
        {
            Balloon(mk, st, at, r0, r.Balloon, r.Color);
            Leader(mk, c, r, at, r0, place.Elbow, Targets(r, place.Elbow ?? at), data);
            // The text to the right of the balloon (to its left when the label stands left of the bars), or after it along the direction.
            var left = horizontal && side == "left";
            var textAt = at + (left ? -u : u) * (r0 + 1.0 * c.Mm);
            mk.Text(new PenText(textAt, r.Text, st.TextHeight, angle, left ? "end" : "start", "middle"), r.Color);
        }
        else
        {
            var anchor = !horizontal ? "middle" : side switch { "left" => "end", "right" => "start", _ => "middle" };
            mk.Text(new PenText(at, r.Text, st.TextHeight, angle, anchor, "middle"), r.Color);
        }
        mk.Snaps.Add(at);
        Turn(c, st, r, data, at, u, angle, balloon ? r0 + 1.0 * c.Mm : 0);
        return data;
    }

    /// <summary>
    /// What the interface is told to turn a label in this view (GitHub #334, decision 4750): the text's angle as it reads, the bars'
    /// direction as seen (to snap to along), and a handle past the text's end, turned about <paramref name="at"/>.
    /// </summary>
    static void Turn(ViewContext c, RebarSettings st, LabelRequest r, JsonObject data, Vec2 at, Vec2 u, double angle, double lead)
    {
        var reach = lead + (r.Text.Length * st.TextHeight * 0.6 + 2) * c.Mm;
        data["angle"] = Math.Round(angle, 4);
        if (r.Along is { } along)
        {
            var a = along;
            if (a.X < -1e-9 || (Math.Abs(a.X) < 1e-9 && a.Y < 0)) a = -a;
            data["along"] = Math.Round(Math.Atan2(a.Y, a.X) * 180 / Math.PI, 4);
        }
        data["turn"] = Rebars.J(at + u * reach);
        data["pivot"] = Rebars.J(at);
        if (r.Placed?.Direction is { } d) data["direction"] = d;
    }

    /// <summary>
    /// A distribution marked as a dimension string (decision 222): a line parallel to its path at the offset outside the bars, a tick
    /// where each bar crosses it and at both ends, no values; the text above the line along it; the balloon touching the line's start
    /// end, or where the user put it, joined to the line by the leader. The string's middle is told for its grip (dragged across the bars, it changes the offset).
    /// </summary>
    static JsonObject DrawString(ViewContext c, RebarSettings st, LabelRequest r, LabelString sp)
    {
        var mk = r.Mark;
        var r0 = st.Balloon / 2 * c.Mm;
        var balloon = r.Style.ShowsBalloon(r.MarkNo);
        var place = r.Placed ?? LabelPlace.None;
        var length = sp.Path.Length;
        var mid = length / 2;
        var tangent = sp.Path.TangentAt(mid);
        var perp = tangent.Perp;
        // The side the string stands on, named as seen; left to itself, under a path running across the view, right of one running up it.
        var side = r.Style.Side == "auto" ? r.AutoSide ?? (Math.Abs(tangent.X) >= Math.Abs(tangent.Y) ? "below" : "right") : r.Style.Side;
        var outward = side switch { "above" => new Vec2(0, 1), "below" => new Vec2(0, -1), "left" => new Vec2(-1, 0), _ => new Vec2(1, 0) };
        var up = Vec2.Dot(outward, perp) >= 0 ? 1 : -1;
        var offset = place.Offset ?? r.Style.Offset;
        var y = up > 0 ? sp.Hi + offset * c.Mm : sp.Lo - offset * c.Mm;
        var line = sp.Path.Line(0, length, y);
        mk.Polyline(line, false, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
        var ticks = new List<double>();
        // Its ends Lapin's own ticks: drawn with the bars' ticks, as they always were; else the bars' ticks, then each end's symbol (decision 3483).
        var plain = r.Style.PlainEnds;
        foreach (var s in (plain ? sp.Stations.Concat([0, length]) : sp.Stations.Where(s => s > 1e-6 && s < length - 1e-6)).OrderBy(s => s))
            if (ticks.Count == 0 || s - ticks[^1] > 1e-6) ticks.Add(s);
        foreach (var s in ticks)
        {
            var (p, n) = (sp.Path.At(s, y), sp.Path.TangentAt(s).Perp);
            mk.Line(p - n * (TickMm / 2 * c.Mm), p + n * (TickMm / 2 * c.Mm), RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
        }
        if (!plain)
        {
            EndMark(c, mk, r, r.Style.StartSymbol, sp.Path.At(0, y), -sp.Path.TangentAt(0), sp.Path.TangentAt(0));
            EndMark(c, mk, r, r.Style.EndSymbol, sp.Path.At(length, y), sp.Path.TangentAt(length), sp.Path.TangentAt(length));
        }
        // The text above the line as it reads (left to right), a millimetre off it, centred on its middle, or slid along the string
        // (GitHub #337, decision 4751: the string drawn on under it when it runs past an end), or put beside it.
        var u = tangent;
        if (u.X < -1e-9 || (Math.Abs(u.X) < 1e-9 && u.Y < 0)) u = -u;
        var angle = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
        var lineMid = sp.Path.At(mid, y);
        var halfText = r.Text.Length * st.TextHeight * 0.3 * c.Mm;
        var slide = place.Slide ?? 0;
        var textAt = lineMid + u * (slide * c.Mm) + u.Perp * (1.0 * c.Mm);
        var data = new JsonObject();
        PenText text;
        if (place.Text is { } free)
        {
            // Beside the string: the text from its point, as it reads in this view (horizontal unless turned), on a shoulder, the
            // leader from the string's nearest point to the shoulder's nearer end.
            var (fu, fangle, _) = Reading(r, place.Direction ?? "horizontal");
            var shoulderEnd = free + fu * (2 * halfText);
            mk.Line(free, shoulderEnd, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
            var onLine = RebarModule.Nearest(line, free, line[0]);
            var near = (onLine - free).Length <= (onLine - shoulderEnd).Length ? free : shoulderEnd;
            if ((near - onLine).Length > 1e-9) mk.Line(onLine, near, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
            text = new PenText(free + fu.Perp * (1.0 * c.Mm), r.Text, st.TextHeight, fangle, "start", "bottom");
            data["text"] = Rebars.J(free);
            Turn(c, st, r, data, free, fu, fangle, 0);
        }
        else
        {
            text = new PenText(textAt, r.Text, st.TextHeight, angle, "middle", "bottom");
            if (Math.Abs(slide) > 1e-9)
            {
                var sign = Math.Sign(slide);
                var reach = lineMid + u * (slide * c.Mm + sign * halfText);
                var end = Vec2.Dot(line[^1] - lineMid, u) * sign >= Vec2.Dot(line[0] - lineMid, u) * sign ? line[^1] : line[0];
                if (Vec2.Dot(reach - end, u) * sign > 1e-9) mk.Line(end, reach, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
            }
            data["text"] = Rebars.J(textAt);
        }
        Vec2 at;
        if (balloon)
        {
            at = place.At ?? sp.Path.At(0, y) - sp.Path.TangentAt(0) * r0;
            Balloon(mk, st, at, r0, r.Balloon, r.Color);
            var target = RebarModule.Nearest(line, place.Elbow ?? at, line[0]);
            Leader(mk, c, r, at, r0, place.Elbow, [target], data);
            mk.Text(text, r.Color);
        }
        else if (place.Text != null)
        {
            at = place.Text.Value;
            mk.Text(text, r.Color);
        }
        else
        {
            at = place.At ?? textAt;
            mk.Text(place.At != null ? text with { At = at } : text, r.Color);
        }
        data["at"] = Rebars.J(at);
        data["string"] = new JsonObject { ["mid"] = Rebars.J(lineMid), ["dir"] = Rebars.J(perp * up), ["offset"] = Math.Round(offset, 2), ["mm"] = c.Mm, ["along"] = Rebars.J(u), ["slide"] = Math.Round(slide, 2) };
        mk.Snaps.Add(at);
        mk.Snaps.AddRange(line);
        return data;
    }

    /// <summary>
    /// One end of a string marked by its symbol (decision 3483) at <paramref name="p"/>, <paramref name="outward"/> the way the string
    /// leaves it (a unit vector in the view): a tick across the line, a slash at 45°, an arrowhead with its point on the end (open: two
    /// strokes; closed: filled), a filled dot, nothing; a symbol of the user's laid with its +y outward (decision 3484). Sized, weighted
    /// and coloured by the style. A tick and a slash lie by the string's own direction (<paramref name="tangent"/>), the same way at both
    /// ends, as the ticks always were drawn.
    /// </summary>
    static void EndMark(ViewContext c, ViewMark mk, LabelRequest r, string symbol, Vec2 p, Vec2 outward, Vec2 tangent)
    {
        if (symbol == "none") return;
        var st = r.Style;
        var size = (st.SymbolSize ?? LabelStyle.DefaultSize(symbol)) * c.Mm;
        var pen = st.SymbolWeight ?? LeaderWidth;
        var color = st.SymbolColor ?? r.Color;
        var o = outward.Length > 1e-12 ? outward.Normalized() : new Vec2(1, 0);
        var t = tangent.Length > 1e-12 ? tangent.Normalized() : o;
        var n = o.Perp;
        var layer = RebarShapes.AnnotationLayer;
        switch (symbol)
        {
            case "tick":
                mk.Line(p - t.Perp * (size / 2), p + t.Perp * (size / 2), layer, pen, color);
                break;
            case "slash":
            {
                var d = (t.Perp + t).Normalized() * (size / 2);
                mk.Line(p - d, p + d, layer, pen, color);
                break;
            }
            case "arrow" or "closedArrow":
            {
                var back = p - o * size;
                var (a, b) = (back + n * (size / 3), back - n * (size / 3));
                if (symbol == "arrow") { mk.Line(a, p, layer, pen, color); mk.Line(b, p, layer, pen, color); }
                else
                {
                    Vec2[] tri = [p, a, b];
                    mk.Fills.Add(([tri], color));
                    mk.Polyline(tri, true, layer, pen, color);
                }
                break;
            }
            case "dot":
            {
                var circle = ViewMark.Circle(p, size / 2, 24);
                mk.Fills.Add(([circle], color));
                mk.Polyline(circle, true, layer, pen, color);
                break;
            }
            default:
                if (symbol.StartsWith(LabelStyle.SymbolPrefix, StringComparison.Ordinal))
                {
                    var id = symbol[LabelStyle.SymbolPrefix.Length..];
                    // A symbol gone (deleted, or of another project) falls back to the tick, so the end is never left unmarked.
                    if (Symbols.DefOf(c.Model, id) == null) { EndMark(c, mk, r, "tick", p, outward, tangent); return; }
                    var tokens = (Func<string, (bool Known, string? Value)>)(k => k switch
                    {
                        "rebar.mark" => (true, r.Balloon),
                        "rebar.text" => (true, r.Text),
                        _ => (false, null),
                    });
                    SymbolSlots.Draw(c, mk, id, p, o, false, (st.SymbolSize ?? RebarLabels.TickMm) / RebarLabels.TickMm, layer, color, tokens);
                }
                break;
        }
    }

    /// <summary>The text's direction as seen: along the bars when they have one, else horizontal; readable left to right.</summary>
    /// <remarks>The direction is the view's own when the user turned the label there (GitHub #334), else the style's.</remarks>
    static (Vec2 U, double Angle, bool Horizontal) Reading(LabelRequest r, string? direction = null)
    {
        direction ??= r.Placed?.Direction ?? r.Style.Direction;
        var u = LabelStyle.AngleOf(direction) is { } deg ? new Vec2(Math.Cos(deg * Math.PI / 180), Math.Sin(deg * Math.PI / 180))
            : direction == "along" && r.Along is { } along ? along : new Vec2(1, 0);
        if (u.X < -1e-9 || (Math.Abs(u.X) < 1e-9 && u.Y < 0)) u = -u;
        var angle = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
        return (u, angle, Math.Abs(angle) < 1e-9);
    }

    static void Balloon(ViewMark mk, RebarSettings st, Vec2 at, double r0, string mark, string color)
    {
        mk.Polyline(ViewMark.Circle(at, r0, 32), true, RebarShapes.AnnotationLayer, 0.35, color);
        // A longer mark (R12, U105) written smaller, so it stays inside the balloon (a character is about 0.6 of the height wide).
        var height = mark.Length <= 2 ? st.TextHeight : Math.Min(st.TextHeight, 0.85 * st.Balloon / (0.6 * mark.Length));
        mk.Text(new PenText(at, mark, height, 0, "middle", "middle", true), color);
    }

    /// <summary>
    /// The leader from the balloon's edge, through the elbow when there is one, to the targets; none when the style has none or the
    /// balloon already touches. The interface is told the elbow, or, without one, the leader's middle, where a drag makes the elbow.
    /// </summary>
    static void Leader(ViewMark mk, ViewContext c, LabelRequest r, Vec2 at, double r0, Vec2? elbow, IReadOnlyList<Vec2> targets, JsonObject data)
    {
        if (r.Style.Leader == "none" || targets.Count == 0) return;
        var gap = r0 + 0.5 * c.Mm;
        if (elbow is { } e)
        {
            if ((e - at).Length > gap) mk.Line(at + (e - at).Normalized() * r0, e, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
            foreach (var t in targets) if ((t - e).Length > 1e-9) mk.Line(e, t, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
            data["elbow"] = Rebars.J(e);
            return;
        }
        foreach (var t in targets)
            if ((t - at).Length > gap) mk.Line(at + (t - at).Normalized() * r0, t, RebarShapes.AnnotationLayer, LeaderWidth, r.Color);
        var centre = new Vec2(targets.Average(t => t.X), targets.Average(t => t.Y));
        if ((centre - at).Length > gap) data["leader"] = Rebars.J((at + (centre - at).Normalized() * r0 + centre) * 0.5);
    }

    /// <summary>
    /// Where a group's leaders end, from <paramref name="from"/> (the elbow, or the balloon): with <c>each</c>, every dot of the
    /// group (one for one; over 16, the two ends and the middle one in their order across the view); else the nearest point of the group.
    /// </summary>
    static List<Vec2> Targets(LabelRequest r, Vec2 from)
    {
        if (r.Style.Leader == "each" && r.Dots.Count > 0)
        {
            var dots = r.Dots.OrderBy(d => d.X).ThenBy(d => d.Y).ToList();
            return dots.Count <= 16 ? dots : [dots[0], dots[dots.Count / 2], dots[^1]];
        }
        return [Nearest(r.Segments, r.Dots, from)];
    }

    /// <summary>The point of the group nearest to <paramref name="p"/>: on its segments or at its dots.</summary>
    static Vec2 Nearest(IReadOnlyList<(Vec2 A, Vec2 B)> segments, IReadOnlyList<Vec2> dots, Vec2 p)
    {
        var best = dots.Count > 0 ? dots[0] : segments[0].A;
        var bestD = (best - p).Length;
        foreach (var d in dots) if ((d - p).Length < bestD) { bestD = (d - p).Length; best = d; }
        foreach (var (a, b) in segments)
        {
            var q = RebarModule.Nearest([a, b], p, a);
            if ((q - p).Length < bestD) { bestD = (q - p).Length; best = q; }
        }
        return best;
    }

    /// <summary>The side name a direction as seen points to: its dominant axis.</summary>
    public static string SideOf(Vec2 outward) => Math.Abs(outward.X) > Math.Abs(outward.Y) ? (outward.X > 0 ? "right" : "left") : (outward.Y > 0 ? "above" : "below");

    /// <summary>The direction most of a group's lines run in as seen (its longest line's); null for dots alone.</summary>
    public static Vec2? AlongOf(IReadOnlyList<(Vec2 A, Vec2 B)> segments)
    {
        if (segments.Count == 0) return null;
        var (a, b) = segments.MaxBy(s => (s.B - s.A).Length);
        return (b - a).Length < 1e-9 ? null : (b - a).Normalized();
    }

    /// <summary>
    /// A generated label's place on the view set from a command: {viewId, owner, key, at?, elbow?, offset?}, each given field set
    /// ([x, y], a number) or taken away (null: back where the engine puts it); the label forgotten when nothing is left.
    /// </summary>
    public static void Place(ICommandContext ctx, JsonObject a)
    {
        var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("A label is placed on a view.");
        var owner = (string?)a["owner"];
        var key = (string?)a["key"];
        if (string.IsNullOrEmpty(owner) || string.IsNullOrEmpty(key)) throw new CommandException("Say whose label it is (owner) and which (key).");
        var attrs = view.CloneAttrs();
        if (attrs[ViewKey] is not JsonObject labels) attrs[ViewKey] = labels = new JsonObject();
        var k = $"{owner}:{key}";
        var place = LabelPlace.From(labels[k])?.ToJson() ?? new JsonObject();
        LabelPlace.Write(place, a);
        if (place.Count > 0) labels[k] = place; else labels.Remove(k);
        if (labels.Count == 0) attrs.Remove(ViewKey);
        ctx.Replace(view.With(attrs: attrs));
    }
}
