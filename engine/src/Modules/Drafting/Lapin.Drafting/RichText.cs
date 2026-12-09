using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Drafting;

/// <summary>A run of a text's words and its own formatting (forum topic 409): bold, italic, lines, sub- or superscript, colour, height (paper mm).</summary>
public sealed record RichRun(string T, bool B = false, bool I = false, bool U = false, bool O = false, bool S = false, bool Sub = false, bool Sup = false, string? Color = null, double? Height = null)
{
    /// <summary>Whether two runs are formatted alike, their words aside.</summary>
    public bool SameFormat(RichRun o) => B == o.B && I == o.I && U == o.U && O == o.O && S == o.S && Sub == o.Sub && Sup == o.Sup && Color == o.Color && Height == o.Height;
    public bool Plain => !B && !I && !U && !O && !S && !Sub && !Sup && Color == null && Height == null;
}

/// <summary>A paragraph of a text: its runs, its alignment (null: the text's), its list (bullet, number) and its level (an indent step each).</summary>
public sealed record RichPara(List<RichRun> Runs, string? Align = null, string? List = null, int Level = 0);

/// <summary>
/// A text's formatting (docs/plan-rich-text.md T2–T3, forum topic 409): <c>rich</c>, its paragraphs of runs, kept beside
/// <c>text</c>, which stays the plain words (paragraphs joined by newlines) for search, tokens, schedules and older builds. A
/// text whose <c>rich</c> no longer says its <c>text</c> (the words changed elsewhere, in the properties) is drawn plain.
/// </summary>
public static class RichText
{
    public const string Key = "rich";
    public static readonly string[] Lists = ["bullet", "number"];
    public const int MaxLevel = 8;
    static readonly Regex Hex = new("^#[0-9a-fA-F]{6}$", RegexOptions.Compiled);

    /// <summary>The paragraphs a command was given (an array of <c>{runs: [{t, b?, i?, u?, o?, s?, sub?, sup?, color?, height?}], align?, list?, level?}</c>), normalized; refused with why when malformed.</summary>
    public static List<RichPara> Parse(JsonNode? node)
    {
        if (node is not JsonArray paras || paras.Count == 0) throw new CommandException("A text's formatting is a list of its paragraphs.");
        var o = new List<RichPara>();
        foreach (var p in paras)
        {
            if (p is not JsonObject po || po["runs"] is not JsonArray runs) throw new CommandException("Each paragraph of a text has its runs.");
            var align = (string?)po["align"];
            if (align != null && !Texts.Alignments.Contains(align)) throw new CommandException($"A paragraph's alignment is one of {string.Join(", ", Texts.Alignments)}.");
            var list = (string?)po["list"];
            if (list != null && !Lists.Contains(list)) throw new CommandException("A list is of bullets or of numbers.");
            var level = Json.Number(po["level"]) is { } lv ? (int)Math.Clamp(Math.Round(lv), 0, MaxLevel) : 0;
            var rs = new List<RichRun>();
            foreach (var r in runs)
            {
                if (r is not JsonObject ro || ro["t"] is not JsonValue tv || !tv.TryGetValue<string>(out var t)) throw new CommandException("Each run of a text has its words (t).");
                bool F(string k) => ro[k] is JsonValue v && v.TryGetValue<bool>(out var b) && b;
                var color = (string?)ro["color"];
                if (color != null && !Hex.IsMatch(color)) throw new CommandException("A run's colour is #rrggbb.");
                double? height = Json.Number(ro["height"]) is { } h ? (h > 0 && h <= 500 ? Math.Round(h, 3) : throw new CommandException("A run's height is more than 0 and at most 500 mm on paper.")) : null;
                var sup = F("sup");
                rs.Add(new RichRun(t.Replace("\r", "").Replace("\n", " "), F("b"), F("i"), F("u"), F("o"), F("s"), F("sub") && !sup, sup, color?.ToLowerInvariant(), height));
            }
            o.Add(new RichPara(Merge(rs), align == "left" ? null : align, list, level));
        }
        return o;
    }

    /// <summary>Runs of the same formatting joined, empty ones dropped (an empty paragraph keeps one empty run).</summary>
    public static List<RichRun> Merge(IEnumerable<RichRun> runs)
    {
        var o = new List<RichRun>();
        foreach (var r in runs)
        {
            if (r.T.Length == 0) continue;
            if (o.Count > 0 && o[^1].SameFormat(r)) o[^1] = o[^1] with { T = o[^1].T + r.T };
            else o.Add(r);
        }
        if (o.Count == 0) o.Add(new RichRun(""));
        return o;
    }

    public static JsonArray ToJson(IEnumerable<RichPara> paras) => new([.. paras.Select(p =>
    {
        var po = new JsonObject { ["runs"] = new JsonArray([.. p.Runs.Select(r =>
        {
            var ro = new JsonObject { ["t"] = r.T };
            if (r.B) ro["b"] = true;
            if (r.I) ro["i"] = true;
            if (r.U) ro["u"] = true;
            if (r.O) ro["o"] = true;
            if (r.S) ro["s"] = true;
            if (r.Sub) ro["sub"] = true;
            if (r.Sup) ro["sup"] = true;
            if (r.Color != null) ro["color"] = r.Color;
            if (r.Height is { } h) ro["height"] = h;
            return (JsonNode)ro;
        })]) };
        if (p.Align != null) po["align"] = p.Align;
        if (p.List != null) po["list"] = p.List;
        if (p.Level > 0) po["level"] = p.Level;
        return (JsonNode)po;
    })]);

    /// <summary>The plain words: each paragraph's runs, paragraphs on their own lines.</summary>
    public static string Plain(IEnumerable<RichPara> paras) => string.Join("\n", paras.Select(p => string.Concat(p.Runs.Select(r => r.T))));

    /// <summary>Whether the paragraphs carry nothing but words (then the text keeps no <c>rich</c>).</summary>
    public static bool IsPlain(IEnumerable<RichPara> paras) => paras.All(p => p.Align == null && p.List == null && p.Level == 0 && p.Runs.All(r => r.Plain));

    /// <summary>A text's formatting when it has one that says its words; null: drawn plain, as before.</summary>
    public static List<RichPara>? Of(Entity t)
    {
        if (t.Attrs[Key] is not JsonArray) return null;
        try
        {
            var paras = Parse(t.Attrs[Key]);
            return Plain(paras) == (t.Str("text") ?? "") ? paras : null;
        }
        catch (CommandException) { return null; }
    }

    /// <summary>
    /// A command's words and formatting written on a text's attributes: with <c>rich</c> (not plain), it and its plain words;
    /// else the words alone, and any formatting it had taken off. Returns the plain words.
    /// </summary>
    public static string Write(JsonObject attrs, string? text, JsonNode? rich)
    {
        if (rich is JsonArray)
        {
            var paras = Parse(rich);
            // Empty lines at the end are no part of the text.
            while (paras.Count > 1 && Plain([paras[^1]]).Trim().Length == 0 && paras[^1].List == null) paras.RemoveAt(paras.Count - 1);
            var plain = Plain(paras);
            if (plain.Trim().Length == 0) throw new CommandException("A text cannot be empty.");
            attrs["text"] = plain;
            if (IsPlain(paras)) attrs.Remove(Key); else attrs[Key] = ToJson(paras);
            return plain;
        }
        var body = text?.Trim();
        if (string.IsNullOrEmpty(body)) throw new CommandException("A text cannot be empty.");
        // The words alone: the formatting stays only when it still says them.
        var kept = attrs[Key] is JsonArray && Of(new Entity("", IfcClass.Annotation, "", new JsonObject { ["text"] = body, [Key] = attrs[Key]!.DeepClone() }, "TEXT")) != null;
        attrs["text"] = body;
        if (!kept) attrs.Remove(Key);
        return body;
    }

    /// <summary>The paragraphs as DXF's MTEXT writes them (its runs' heights as shares of the text's), each list item's marker given.</summary>
    public static List<MTextPara> ForMText(IReadOnlyList<RichPara> paras, IReadOnlyList<string?> markers, double baseHeight, string baseColor) =>
        [.. paras.Select((p, k) => new MTextPara([.. p.Runs.Select(r => new MTextRun(r.T, r.B, r.I, r.U, r.O, r.S, r.Sub, r.Sup,
            r.Color is { } c && !string.Equals(c, baseColor, StringComparison.OrdinalIgnoreCase) ? c : null, r.Height is { } h && baseHeight > 0 ? h / baseHeight : 1))],
            p.Align ?? "left", p.List, p.Level, markers[k]))];

    /// <summary>Each paragraph's list marker: bullets • (–, a level in), numbers 1. (a., a level in), counted along a list; null: none.</summary>
    public static List<string?> Markers(IReadOnlyList<RichPara> paras)
    {
        var counts = new int[MaxLevel + 2];
        var o = new List<string?>();
        foreach (var p in paras)
        {
            if (p.List == null) { Array.Clear(counts); o.Add(null); continue; }
            var lv = Math.Clamp(p.Level, 0, MaxLevel);
            for (var k = lv + 1; k < counts.Length; k++) counts[k] = 0;
            if (p.List == "bullet") { counts[lv] = 0; o.Add(lv % 2 == 0 ? "•" : "–"); continue; }
            var n = ++counts[lv];
            o.Add(lv % 2 == 0 ? n.ToString(CultureInfo.InvariantCulture) + "." : Letters(n) + ".");
        }
        return o;
    }

    static string Letters(int n)
    {
        var s = "";
        for (; n > 0; n = (n - 1) / 26) s = (char)('a' + (n - 1) % 26) + s;
        return s;
    }
}
