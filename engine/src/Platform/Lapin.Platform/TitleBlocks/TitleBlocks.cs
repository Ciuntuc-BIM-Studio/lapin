using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Drawing;
using Lapin.Drawing.Export;
using Lapin.Drawing.Hatch;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Title blocks of the user's own (docs/plan-title-blocks.md, decision 340): <c>LapinTitleBlock</c> entities of the project, each
/// a <see cref="TitleBlockTemplate"/>, and the built-ins (<see cref="BuiltinTitleBlocks"/>). The project names its default
/// (<c>titleBlock</c> on the IfcProject), a sheet its own (<c>titleBlockId</c>); neither: Lapin standard, drawn as before.
/// Live text: <c>{project.*}</c>, <c>{sheet.*}</c>, <c>{system.*}</c> and <c>{param.*}</c> tokens in any text, an unknown one
/// printed as <c>&lt;key&gt;</c>.
/// </summary>
public static partial class TitleBlocks
{
    public const string Class = "LapinTitleBlock";
    /// <summary>The project's default, on the IfcProject; a sheet's own, on the sheet.</summary>
    public const string DefaultKey = "titleBlock", SheetKey = "titleBlockId";
    const double FramePen = 0.5;

    // A field's own date pattern after a colon (forum topic 662): {sheet.date:yyMMdd}, {sheet.date:dd-MMM-yyyy:upper}.
    [GeneratedRegex(@"\{\{?\s*([A-Za-z]\w*\.[A-Za-z0-9_.\-]+)(?:\s*:\s*([^{}]+?))?\s*\}\}?")]
    private static partial Regex Token();

    // ------------------------------------------------------------ which template, where

    /// <summary>The id of the title block a sheet uses: its own, else the project's default, else Lapin standard; one gone falls back the same way.</summary>
    public static string AssignedId(IModelView m, Entity sheet)
    {
        foreach (var id in new[] { sheet.Str(SheetKey), Spatial.Project(m)?.Str(DefaultKey) })
            if (id is { Length: > 0 } && (BuiltinTitleBlocks.Is(id) ? BuiltinTitleBlocks.NameOf(id) != null : m.Get(id) is { Class: Class })) return id;
        return BuiltinTitleBlocks.Standard;
    }

    /// <summary>The project's default title block's id (Lapin standard when it names none).</summary>
    public static string DefaultId(IModelView m) =>
        Spatial.Project(m)?.Str(DefaultKey) is { Length: > 0 } id && (BuiltinTitleBlocks.Is(id) ? BuiltinTitleBlocks.NameOf(id) != null : m.Get(id) is { Class: Class }) ? id : BuiltinTitleBlocks.Standard;

    /// <summary>A title block's template by id (a built-in's or the project's); null when there is none.</summary>
    public static TitleBlockTemplate? TemplateById(IModelView m, string id) =>
        BuiltinTitleBlocks.Is(id) ? BuiltinTitleBlocks.Template(id) : m.Get(id) is { Class: Class } e ? TitleBlockTemplate.From(e.Attrs["template"]) : null;

    /// <summary>The template a sheet draws; null for Lapin standard, which <see cref="Sheets.Compose"/> draws with its own code.</summary>
    public static TitleBlockTemplate? TemplateOf(IModelView m, Entity sheet)
    {
        var id = AssignedId(m, sheet);
        return id == BuiltinTitleBlocks.Standard ? null : TemplateById(m, id);
    }

    /// <summary>A title block's name: a built-in's, or the entity's.</summary>
    public static string NameOf(IModelView m, string id) => BuiltinTitleBlocks.NameOf(id) ?? m.Get(id)?.Name ?? id;

    /// <summary>Where the frame and the title block sit on a sheet's paper (mm, y down from the top-left).</summary>
    public sealed record SheetLayout(double W, double H, bool ShowFrame, (double X0, double Y0, double X1, double Y1) Frame, (double X0, double Y0, double X1, double Y1) Block)
    {
        /// <summary>
        /// Whether the block covers the whole frame (forum topic 582: an A3 block drawn for an A3 sheet): it is then the sheet's border, views
        /// go inside it, and nothing is placed off it or warned as over it.
        /// </summary>
        public bool Border => Block.X0 <= Frame.X0 + 0.5 && Block.Y0 <= Frame.Y0 + 0.5 && Block.X1 >= Frame.X1 - 0.5 && Block.Y1 >= Frame.Y1 - 0.5;

        /// <summary>The block's box as views keep off it: none for a border (<see cref="Border"/>).</summary>
        public (double X0, double Y0, double X1, double Y1) Taken => Border ? (Block.X1, Block.Y1, Block.X1, Block.Y1) : Block;
    }

    public static SheetLayout Layout(IModelView m, Entity sheet) => Layout(Sheets.PaperOf(sheet), TemplateOf(m, sheet));

    /// <summary>The frame and block of a paper with a template (null: Lapin standard's, 10 mm in, 180 × 50 in the bottom-right corner).</summary>
    public static SheetLayout Layout((double W, double H) paper, TitleBlockTemplate? t)
    {
        var (W, H) = paper;
        if (t == null)
        {
            var (bw, bh) = Sheets.TitleBlock;
            const double M = Sheets.Margin;
            return new(W, H, true, (M, M, W - M, H - M), (W - M - bw, H - M - bh, W - M, H - M));
        }
        var f = t.Frame;
        var frame = (X0: f.Left, Y0: f.Top, X1: W - f.Right, Y1: H - f.Bottom);
        var right = t.Anchor is "bottomRight" or "topRight";
        var bottom = t.Anchor is "bottomRight" or "bottomLeft";
        // Kept on the paper (forum topic 582): a block larger than the frame (an A3 block, 420 × 297, on an A3 sheet) moves in from
        // the frame's corner only as far as the paper's edge needs; one as large as the paper lies on it. One that fits stays put.
        var x0 = OnPaper(right ? frame.X1 - t.W : frame.X0, t.W, W, right);
        var y0 = OnPaper(bottom ? frame.Y1 - t.H : frame.Y0, t.H, H, bottom);
        return new(W, H, f.Show, frame, (x0, y0, x0 + t.W, y0 + t.H));
    }

    /// <summary>A text box's margin round its rows when its item gives none, its border's pen, and its descent under the last baseline (a drafted text's).</summary>
    const double TextBoxMargin = 1, TextBoxPen = 0.25, TextBoxDescent = 0.25;

    /// <summary>A block's side <paramref name="at"/> moved onto a paper <paramref name="paper"/> across; a block wider than the paper keeps its anchored edge on it.</summary>
    static double OnPaper(double at, double size, double paper, bool far) =>
        size > paper ? (far ? paper - size : 0) : Math.Clamp(at, 0, paper - size);

    // ------------------------------------------------------------ live text

    /// <summary>The tokens a text holds, in order (<c>project.name</c>).</summary>
    public static List<string> Tokens(string text) => [.. Token().Matches(text).Select(m => m.Groups[1].Value)];

    /// <summary>
    /// A text with its tokens replaced by their values (one with none: empty); an unknown token as <c>&lt;key&gt;</c>, listed in <paramref name="unknown"/>.
    /// A date field may write its own pattern after a colon (forum topic 662): <c>{sheet.date:yyMMdd}</c>, <c>{sheet.date:dd-MMM-yyyy:upper}</c>,
    /// <c>{sheet.date:upper}</c> (<see cref="DrawingDates.Suffix"/>); a pattern that does not read, or one given to a field that writes no
    /// date, prints as <c>&lt;key:pattern&gt;</c> and is listed like an unknown token.
    /// </summary>
    public static string Fill(string text, Func<string, (bool Known, string? Value)> resolve, List<string>? unknown = null) =>
        Token().Replace(text, m =>
        {
            var key = m.Groups[1].Value;
            if (m.Groups[2].Success)
            {
                var suffix = m.Groups[2].Value.Trim();
                var (pattern, upper, error) = DrawingDates.Suffix(suffix);
                if (error == null)
                {
                    var ((ok, text), dated) = DrawingDates.Scope(pattern, upper, () => resolve(key));
                    if (ok && dated) return text ?? "";
                }
                unknown?.Add($"{key}:{suffix}");
                return $"<{key}:{suffix}>";
            }
            var (known, value) = resolve(key);
            if (known) return value ?? "";
            unknown?.Add(key);
            return $"<{key}>";
        });

    // ------------------------------------------------------------ revisions written from their date (forum topic 662)

    /// <summary>
    /// A revision as it prints: its <c>{revision.date}</c> fields (<c>{revision.date:yyMMdd}</c> → 261230) written from
    /// <paramref name="date"/>, the revision's date; any other text as typed, an unknown field as <c>&lt;key&gt;</c>.
    /// </summary>
    public static string RevisionText(IModelView m, string revision, DateOnly date, List<string>? unknown = null)
    {
        if (!revision.Contains('{')) return revision;
        var book = DraftingResources.Book(m);
        return Fill(revision, key => key == "revision.date" ? (true, DrawingDates.Format(book, date)) : (false, null), unknown);
    }

    /// <summary>
    /// The date of a sheet's current revision: the issue being made (<c>revisionAt</c>, as a sheet issued is drawn), else its last
    /// issue's, else the sheet's own date, else today.
    /// </summary>
    public static DateOnly RevisionDate(IModelView m, Entity? sheet)
    {
        var tb = sheet?.Attrs["titleBlock"] as JsonObject;
        static DateOnly? At(string? at) => DateTime.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out var d) ? DateOnly.FromDateTime(d) : null;
        if (At((string?)tb?["revisionAt"]) is { } issuing) return issuing;
        if (sheet != null && Cde.CdeIssues.LastOf(m, sheet.Id) is { } last && At(last.Issue.At) is { } issued) return issued;
        if (DrawingDates.Read(DraftingResources.Book(m), (string?)tb?["date"]) is { } own) return own;
        return DateOnly.FromDateTime(DateTime.Now);
    }

    /// <summary>A sheet's current revision as it prints (written from its date when it holds <c>{revision.date}</c>); null when it has none.</summary>
    public static string? CurrentRevision(IModelView m, Entity sheet) =>
        Cde.CdeCheckContext.Field(sheet, "revision") is { } r ? DrawingDates.Plain(() => RevisionText(m, r, RevisionDate(m, sheet))) : null;

    /// <summary>
    /// What a sheet's tokens say: the project's (its name, information and own parameters), the sheet's (number, name, scales of
    /// its views, paper, title block fields with the project's information behind them, x of y), the system's and the
    /// project's parameters (decision 119). <paramref name="sheet"/> null: a sample sheet's (the designer with no sheet).
    /// </summary>
    public static Func<string, (bool Known, string? Value)> Resolver(IQueryContext q, Entity? sheet, IReadOnlyList<Sheets.Placement>? placements = null)
    {
        var m = q.Model;
        List<Entity>? order = null;
        string? scales = null;
        return key =>
        {
            var dot = key.IndexOf('.');
            var (source, k) = (key[..dot], key[(dot + 1)..]);
            switch (source)
            {
                case "project":
                    if (k == "name") return (true, Sheets.ProjectName(q));
                    if (Documents.ProjectInfo.Fields.Any(f => f.Key == k)) return (true, Documents.ProjectInfo.Get(m, k));
                    return Documents.ProjectInfo.Customs(m).FirstOrDefault(c => c.Key.Equals(k, StringComparison.OrdinalIgnoreCase)) is { } c ? (true, c.Printed) : (false, null);
                case "param":
                    return Spatial.Project(m)?.Attrs["params"] is JsonArray ps && ps.OfType<JsonObject>().FirstOrDefault(p => string.Equals((string?)p["name"], k, StringComparison.OrdinalIgnoreCase) && Params.SetOf(p) == null) is { } param
                        ? (true, ParamText(param)) : (false, null);
                case "system":
                    return k switch
                    {
                        "printDate" => (true, DrawingDates.Format(DraftingResources.Book(m), DateTime.Now)),
                        "printTime" => (true, DateTime.Now.ToString("HH:mm", CultureInfo.InvariantCulture)),
                        "file" => (true, q.Title is { Length: > 0 } t ? t + ".lapin" : ""),
                        "app" => (true, "Lapin"),
                        _ => (false, null),
                    };
                case "sheet":
                    return SheetValue(k);
                // The sheet's current revision's date (forum topic 662): {revision.date}, {revision.date:yyMMdd}.
                case "revision":
                    return k == "date" ? (true, DrawingDates.Format(DraftingResources.Book(m), RevisionDate(m, sheet))) : (false, null);
                default: return (false, null);
            }
        };

        (bool, string?) SheetValue(string k)
        {
            var tb = sheet?.Attrs["titleBlock"] as JsonObject;
            string? Own(string f) => (string?)tb?[f] is { Length: > 0 } v ? v : null;
            switch (k)
            {
                case "number": return (true, sheet?.Str("number") ?? "A-101");
                case "name": case "title": return (true, sheet?.Name ?? "Sheet");
                case "project": return (true, Own("project") ?? Sheets.ProjectName(q));
                case "client": return (true, Own("client") ?? Documents.ProjectInfo.Get(m, "client"));
                case "scale":
                    if (sheet == null) return (true, Standards.ScaleText(DraftingResources.Book(m), 100));
                    scales ??= string.Join(", ", (placements ?? Sheets.Place(q, sheet)).Where(p => !p.Content).Select(p => p.Drawing.Scale).Distinct().OrderBy(x => x).Select(s => Standards.ScaleText(DraftingResources.Book(m), s)));
                    return (true, scales);
                case "paper": return (true, sheet?.Str("paper") ?? "A1");
                case "size": { var (w, h) = sheet != null ? Sheets.PaperOf(sheet) : (841, 594); return (true, $"{w:0} × {h:0} mm"); }
                case "orientation": return (true, sheet?.Str("orientation") ?? "landscape");
                case "date": return (true, Own("date") is { } typed ? DrawingDates.Typed(DraftingResources.Book(m), typed) : DrawingDates.Format(DraftingResources.Book(m), DateTime.Now));
                case "drawnBy": return (true, Own("drawnBy") ?? Documents.ProjectInfo.Get(m, "author"));
                case "checkedBy": return (true, Own("checkedBy") ?? Documents.ProjectInfo.Get(m, "checkedBy"));
                case "approvedBy": return (true, Own("approvedBy") ?? Documents.ProjectInfo.Get(m, "approvedBy"));
                case "phase": return (true, Own("phase") ?? Documents.ProjectInfo.Get(m, "phase"));
                case "revision": return (true, sheet != null ? CurrentRevision(m, sheet) : null);
                case "status": return (true, Own(k));
                case "discipline": return (true, sheet?.Str("discipline") ?? Views.Disciplines[0]);
                case "index": case "count":
                {
                    order ??= [.. m.OfClass(Sheets.Class).OrderBy(s => s.Str("number") ?? "", NaturalOrder.IgnoreCase)];
                    if (k == "count") return (true, Math.Max(order.Count, 1).ToString(CultureInfo.InvariantCulture));
                    var i = sheet == null ? 0 : order.FindIndex(s => s.Id == sheet.Id);
                    return (true, (Math.Max(i, 0) + 1).ToString(CultureInfo.InvariantCulture));
                }
                default:
                    // Any other field is the sheet's own (typed in its properties, forum 90: a Finnish block's "muutos" or
                    // "piirustuslaji"): its value, else the project information's field or parameter of the same key, else empty.
                    if (!SheetKeyRx().IsMatch(k)) return (false, null);
                    return (true, Own(k) ?? ProjectBehind(m, k));
            }
        }
    }

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9_]*$")]
    private static partial Regex SheetKeyRx();

    /// <summary>The project information's field or parameter a sheet field of the same key falls back to; null when none says.</summary>
    static string? ProjectBehind(IModelView m, string k) =>
        Documents.ProjectInfo.Fields.FirstOrDefault(f => f.Key.Equals(k, StringComparison.OrdinalIgnoreCase)) is { Key: { } fk }
            ? Documents.ProjectInfo.Get(m, fk)
            : Documents.ProjectInfo.Customs(m).FirstOrDefault(c => c.Key.Equals(k, StringComparison.OrdinalIgnoreCase))?.Printed;

    /// <summary>The sheet fields worked out from the sheet itself, never typed: its number, name, scales, paper, discipline, x of y.</summary>
    static readonly HashSet<string> DerivedSheetFields = ["number", "name", "title", "scale", "paper", "size", "orientation", "discipline", "index", "count"];

    /// <summary>The fields a sheet types for its title block, in this order before the template's own (forum 90).</summary>
    public static readonly (string Key, string Label)[] TypedSheetFields =
    [
        ("project", "Project"), ("client", "Client"), ("drawnBy", "Drawn by"), ("checkedBy", "Checked by"), ("approvedBy", "Approved by"),
        ("date", "Date"), ("phase", "Phase"), ("revision", "Revision"), ("status", "Status"),
    ];

    /// <summary>
    /// What a sheet's properties offer to type for its title block (forum 90): the usual fields, then every other <c>{sheet.*}</c>
    /// field its template uses and any the sheet already set, each with its own value and what prints when it is left empty
    /// (the project information's, today's date, the project's name).
    /// </summary>
    public static List<(string Key, string Label, string? Own, string? Otherwise)> SheetFields(IQueryContext q, Entity sheet)
    {
        var m = q.Model;
        var tb = sheet.Attrs["titleBlock"] as JsonObject;
        var keys = TypedSheetFields.ToList();
        void More(string k)
        {
            if (DerivedSheetFields.Contains(k) || !SheetKeyRx().IsMatch(k) || keys.Any(x => x.Key.Equals(k, StringComparison.OrdinalIgnoreCase))) return;
            var label = Documents.ProjectInfo.Fields.FirstOrDefault(f => f.Key.Equals(k, StringComparison.OrdinalIgnoreCase)).Label
                ?? Documents.ProjectInfo.Customs(m).FirstOrDefault(c => c.Key.Equals(k, StringComparison.OrdinalIgnoreCase))?.Label ?? k;
            keys.Add((k, label));
        }
        if (TemplateOf(m, sheet) is { } t)
            foreach (var item in t.Items.OfType<JsonObject>().Where(i => (string?)i["type"] == "text"))
                foreach (var token in Tokens(item["text"]?.ToString() ?? "").Where(x => x.StartsWith("sheet.", StringComparison.Ordinal)))
                    More(token["sheet.".Length..]);
        foreach (var (k, _) in tb ?? []) More(k);
        // What each prints when the sheet leaves it empty: the same field resolved on the sheet without its own values.
        var bare = sheet.CloneAttrs();
        bare.Remove("titleBlock");
        var otherwise = Resolver(q, sheet.With(attrs: bare), []);
        return [.. keys.Select(x => (x.Key, x.Label, Cde.CdeCheckContext.Field(sheet, x.Key), otherwise("sheet." + x.Key).Value is { Length: > 0 } v ? v : null))];
    }

    static string? ParamText(JsonObject p) => p["value"] is not { } v ? null
        : Json.Number(v) is { } n && (string?)p["kind"] is "number" or "length" or "area" or "angle" ? n.ToString("0.###", CultureInfo.InvariantCulture)
        : v is JsonValue b && b.TryGetValue<bool>(out var yes) ? (yes ? "yes" : "no")
        : v.ToString();

    /// <summary>The tokens offered to insert, by source, with their values on <paramref name="sheet"/> (or a sample sheet).</summary>
    public static List<(string Key, string Label, string Group, string? Value)> FieldList(IQueryContext q, Entity? sheet)
    {
        var resolve = Resolver(q, sheet);
        var o = new List<(string Key, string Label, string Group, string? Value)>();
        void Add(string key, string label, string group) => o.Add((key, label, group, resolve(key).Value));
        Add("project.name", "Project name", "project");
        foreach (var (key, label, _) in Documents.ProjectInfo.Grouped) Add("project." + key, label, "project");
        foreach (var c in Documents.ProjectInfo.Customs(q.Model)) Add("project." + c.Key, c.Label, "project");
        foreach (var p in Spatial.Project(q.Model)?.Attrs["params"] as JsonArray ?? [])
            if (p is JsonObject po && (string?)po["name"] is { Length: > 0 } name && Params.SetOf(po) == null) Add("param." + name, name, "project");
        (string Key, string Label)[] sheetFields =
        [
            ("number", "Sheet number"), ("name", "Sheet name"), ("scale", "Scale"), ("paper", "Paper"), ("size", "Paper size"), ("orientation", "Orientation"),
            ("revision", "Revision"), ("status", "Status"), ("date", "Date"), ("drawnBy", "Drawn by"), ("checkedBy", "Checked by"), ("approvedBy", "Approved by"),
            ("phase", "Phase"), ("client", "Client"), ("project", "Project (the sheet's, else the project's name)"), ("discipline", "Discipline"),
            ("index", "Sheet x (of y)"), ("count", "Sheets in all (y)"),
        ];
        foreach (var (key, label) in sheetFields) Add("sheet." + key, label, "sheet");
        Add("revision.date", "Revision's date", "sheet");
        foreach (var (key, label) in new[] { ("printDate", "Date of print"), ("printTime", "Time of print"), ("file", "File name"), ("app", "Program") }) Add("system." + key, label, "system");
        return o;
    }

    // ------------------------------------------------------------ drawing

    /// <summary>
    /// A template drawn on a sheet's paper into <paramref name="pens"/>: the frame (when shown), then the block's items in its box
    /// with their live text filled, each pen marked as the block's (DXF writes it as a block with attributes); the revision
    /// table where an item puts it, else above the block (as Lapin standard has it) unless the template says none.
    /// </summary>
    public static void Draw(IQueryContext q, Entity sheet, TitleBlockTemplate t, SheetLayout l, IReadOnlyList<Sheets.Placement> placements, Sheets.Issuing? issuing, List<Pen> pens, List<string>? unknown = null)
    {
        if (l.ShowFrame)
        {
            var frame = new Pen("FRAME", "#000000", FramePen, null, null);
            var (fx0, fy0, fx1, fy1) = l.Frame;
            frame.Segments.AddRange([(new(fx0, fy0), new(fx1, fy0)), (new(fx1, fy0), new(fx1, fy1)), (new(fx1, fy1), new(fx0, fy1)), (new(fx0, fy1), new(fx0, fy0))]);
            pens.Add(frame);
        }
        var block = "TB_" + Regex.Replace(TitleBlockName(q.Model, sheet), @"[^\p{L}\p{N}_\-]+", "_");
        var resolve = Resolver(q, sheet, placements);
        var revisions = Sheets.RevisionRows(q.Model, sheet, issuing);
        var own = DrawItems(q.Model, t, l.Block.X0, l.Block.Y1, resolve, revisions, unknown);
        foreach (var p in own) p.Block = block;
        pens.AddRange(own);
        if (t.Revisions == "above" && !t.Items.OfType<JsonObject>().Any(i => (string?)i["type"] == "revisions"))
        {
            var frame = new Pen("FRAME", "#000000", FramePen, null, null);
            var rules = new Pen("TITLE", "#000000", 0.25, null, null);
            var text = new Pen("TEXT", "#000000", 0, null, null);
            Sheets.RevisionTable(revisions, frame, rules, text, l.Block.X0, l.Block.Y0, l.Block.X1 - l.Block.X0, Standards.TextOf(DraftingResources.Book(q.Model), Standards.Standard).Font);
            pens.AddRange([frame, rules, text]);
        }
    }

    static string TitleBlockName(IModelView m, Entity sheet) => NameOf(m, AssignedId(m, sheet));

    /// <summary>
    /// A template's items as pens on paper (mm, y down): the block's bottom-left corner at (<paramref name="x0"/>, <paramref name="y1"/>),
    /// its items' y up from there; texts filled by <paramref name="resolve"/>, a live one tagged by its first token.
    /// </summary>
    public static List<Pen> DrawItems(IModelView m, TitleBlockTemplate t, double x0, double y1, Func<string, (bool Known, string? Value)> resolve,
        IReadOnlyList<(string Revision, string Date, string Status, string Name)> revisions, List<string>? unknown = null)
    {
        Vec2 P(double x, double y) => new(x0 + x, y1 - y);
        Vec2 Pt(JsonNode? n) => n is JsonArray a && a.Count >= 2 ? P(Json.Number(a[0]) ?? 0, Json.Number(a[1]) ?? 0) : P(0, 0);
        var book = DraftingResources.Book(m);
        var patterns = DraftingResources.Patterns(m);
        var fills = new List<Pen>();
        var lines = new Dictionary<string, Pen>();
        var texts = new Dictionary<string, Pen>();
        var images = new Pen("IMAGE", null, 0, null, null);
        // Texts' backgrounds over the lines (a mask hides what is under it), then their borders, then the texts.
        var masks = new List<Pen>();
        var boxes = new List<Pen>();
        Pen LinePen(double w, string? color, double[]? dash)
        {
            var c = color ?? "#000000";
            var key = $"{w}:{c}:{(dash == null ? "" : string.Join(" ", dash))}";
            if (!lines.TryGetValue(key, out var pen)) lines[key] = pen = new Pen(w >= FramePen ? "FRAME" : "TITLE", c, w, null, dash);
            return pen;
        }
        Pen TextPen(string? color)
        {
            var c = color ?? "#000000";
            if (!texts.TryGetValue(c, out var pen)) texts[c] = pen = new Pen("TEXT", c, 0, null, null);
            return pen;
        }
        static double[]? Dash(JsonNode? n) => n is JsonArray a && a.Count >= 2 ? [.. a.Select(x => Math.Max(0.05, Json.Number(x) ?? 1))] : null;
        void Outline(JsonObject item, List<Vec2> loop, bool closed)
        {
            // The fill or the hatch under the outline.
            if (closed && (string?)item["fill"] is { Length: > 0 } fill)
            {
                var pen = new Pen("TITLE-FILL", null, 0, fill, null);
                pen.Loops.Add(loop);
                fills.Add(pen);
            }
            if (closed && item["hatch"] is JsonObject h && HatchLibrary.Find((string?)h["pattern"] ?? "LINES45", patterns) is { } pattern)
            {
                var color = (string?)h["color"] ?? "#000000";
                if (pattern.Solid) { var pen = new Pen("TITLE-FILL", null, 0, color, null); pen.Loops.Add(loop); fills.Add(pen); }
                else
                {
                    var (segs, _) = HatchFill.Segments([loop], pattern, new HatchOptions(Json.Number(h["scale"]) ?? 1, Json.Number(h["angle"]) ?? 0, null, 20_000));
                    var pen = LinePen(Json.Number(h["w"]) ?? 0.13, color, null);
                    foreach (var s in segs) pen.Segments.Add((s.A, s.B));
                }
            }
            var w = Json.Number(item["stroke"]) ?? Json.Number(item["w"]) ?? 0.25;
            if (w <= 0) return;
            var lp = LinePen(w, (string?)item["color"], Dash(item["dash"]));
            for (var i = 0; i + 1 < loop.Count; i++) lp.Segments.Add((loop[i], loop[i + 1]));
            if (closed && loop.Count > 2) lp.Segments.Add((loop[^1], loop[0]));
        }
        // A text's box (in-app report #358), as a drafted text draws its own: its rows' widths (or the width it wraps at) and its margin
        // across, its first row's cap height over its first baseline and its last row's descent under its last, with the margin round
        // them; its background a fill under the text, its border a pen round it (its own weight and colour, else 0.25 mm in the text's).
        void TextBox(JsonObject item, string[] rows, double h, string font, bool bold, bool italic, double? wrap, string anchor, string baseline, int first, string? color)
        {
            var framed = item["frame"] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f;
            var fill = (string?)item["background"] is { Length: > 0 } bg ? bg : null;
            if (!framed && fill == null) return;
            var margin = Json.Number(item["margin"]) is >= 0 and var mg ? mg : TextBoxMargin;
            var w = wrap ?? Math.Max(TextMeasure.Width("x", h, font, bold, italic), TextMeasure.Widest(rows, h, font, bold, italic));
            var share = anchor switch { "middle" => 0.5, "end" => 1.0, _ => 0.0 };
            var at = Pt(item["at"]);
            // Paper y down: the first row's baseline over the point by the rows above it, a middle baseline half a height under it.
            var step = h * TextMeasure.LinePitch;
            var top = (baseline == "middle" ? h / 2 : 0) - first * step;
            double x0 = -share * w - margin, x1 = (1 - share) * w + margin;
            double y0 = top - h - margin, y1 = top + (rows.Length - 1) * step + TextBoxDescent * h + margin;
            var r = (Json.Number(item["angle"]) ?? 0) * Math.PI / 180;
            var (c, sn) = (Math.Cos(r), Math.Sin(r));
            // Turned with the text (counter-clockwise on paper, y down).
            Vec2 Q(double x, double y) => new(at.X + x * c + y * sn, at.Y - x * sn + y * c);
            List<Vec2> loop = [Q(x0, y1), Q(x1, y1), Q(x1, y0), Q(x0, y0)];
            if (fill != null) { var mask = new Pen("TITLE-FILL", null, 0, fill, null); mask.Loops.Add(loop); masks.Add(mask); }
            if (framed)
            {
                var pen = new Pen("TITLE", (string?)item["frameColor"] is { Length: > 0 } fc ? fc : color ?? "#000000", Json.Number(item["frameWeight"]) is > 0 and var fw ? fw : TextBoxPen, null, null);
                for (var i = 0; i < 4; i++) pen.Segments.Add((loop[i], loop[(i + 1) % 4]));
                boxes.Add(pen);
            }
        }
        foreach (var item in t.Items.OfType<JsonObject>())
        {
            switch ((string?)item["type"])
            {
                case "line":
                {
                    var w = Json.Number(item["w"]) ?? 0.25;
                    if (w > 0) LinePen(w, (string?)item["color"], Dash(item["dash"])).Segments.Add((Pt(item["a"]), Pt(item["b"])));
                    break;
                }
                case "rect":
                {
                    double x = Json.Number(item["x"]) ?? 0, y = Json.Number(item["y"]) ?? 0, w = Json.Number(item["w"]) ?? 0, h = Json.Number(item["h"]) ?? 0;
                    Outline(item, [P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h)], true);
                    break;
                }
                case "polyline":
                {
                    var pts = (item["pts"] as JsonArray ?? []).Select(Pt).ToList();
                    if (pts.Count < 2) break;
                    var closed = item["closed"] is JsonValue c && c.TryGetValue<bool>(out var cl) && cl;
                    // Arc sides (decision 998, stage 4): in chords on paper by the one rule (a paper mm as a symbol's on a sheet), and
                    // to DXF as the polyline with its bulges and as arcs (the page's y down turns them round, PenPath.Map).
                    if (ItemArcs.Of(item, pts.Count) is { } bulges)
                    {
                        var own = (item["pts"] as JsonArray ?? []).Select(n => n is JsonArray a && a.Count >= 2 ? new Vec2(Json.Number(a[0]) ?? 0, Json.Number(a[1]) ?? 0) : default).ToList();
                        var chords = ItemArcs.Chorded(own, bulges, closed, 0.001);
                        Outline(item, [.. chords.Select(q => P(q.X, q.Y))], closed);
                        var w = Json.Number(item["stroke"]) ?? Json.Number(item["w"]) ?? 0.25;
                        if (w > 0)
                        {
                            var pen = LinePen(w, (string?)item["color"], Dash(item["dash"]));
                            Vec2 F(Vec2 q) => P(q.X, q.Y);
                            if (ItemArcs.Path(own, bulges, closed, chords).Map(F) is { } path) pen.Paths.Add(path);
                            pen.Curves.AddRange(ItemArcs.Curves(own, bulges, closed).Select(k => k.Map(F)));
                        }
                    }
                    else Outline(item, pts, closed);
                    break;
                }
                case "text":
                {
                    var raw = item["text"]?.ToString() ?? "";
                    var tokens = Tokens(raw);
                    var value = Fill(raw, resolve, unknown);
                    var style = (string?)item["style"] is { Length: > 0 } sid ? Standards.TextOf(book, sid) : null;
                    // No style and no height of its own: the project's Standard text style's (2.5 mm unless the project changed it).
                    var height = Json.Number(item["h"]) ?? style?.Height ?? Standards.TextOf(book, Standards.Standard).Height;
                    var bold = item["bold"] is JsonValue b ? b.TryGetValue<bool>(out var bb) && bb : style?.Bold ?? false;
                    var italic = item["italic"] is JsonValue it ? it.TryGetValue<bool>(out var ii) && ii : style?.Italic ?? false;
                    // No style: the Standard text style's font (forum topic 209), as its height.
                    var font = (string?)item["font"] ?? style?.Font ?? Standards.TextOf(book, Standards.Standard).Font;
                    // Each line of a text one under the other.
                    var rows = value.Split('\n');
                    // Wrapped at its box's width (decision 3450, forum topic 499): broken between words by the rows' printed widths, as a
                    // drafting table's cell; more rows than its maxLines, or a word wider than the box, shrink it until it wraps into them.
                    var wrapped = Json.Number(item["wrap"]) is > 0 && value.Length > 0;
                    if (wrapped)
                    {
                        var box = Json.Number(item["wrap"])!.Value;
                        var most = Json.Number(item["maxLines"]) is >= 1 and var ml ? Math.Max((int)ml, rows.Length) : int.MaxValue;
                        List<string> Wrap(double h) => TextWrap.Lines(value, s => TextMeasure.Width(s, h, font, bold, italic), box);
                        bool Fits(List<string> l, double h) => l.Count <= most && TextMeasure.Widest(l, h, font, bold, italic) <= box + 1e-9;
                        var broken = Wrap(height);
                        if (!Fits(broken, height))
                        {
                            // The tallest that fits (rows and widths only grow with the height).
                            double lo = 0, hi = height;
                            for (var i = 0; i < 48; i++) { var mid = (lo + hi) / 2; if (Fits(Wrap(mid), mid)) lo = mid; else hi = mid; }
                            height = lo;
                            broken = Wrap(height);
                        }
                        rows = [.. broken];
                    }
                    // Shrunk to its width when it would run over it (a long project name in its cell).
                    // Its widest row decides, in the row's own font (the rows are drawn one under the other).
                    if (Json.Number(item["fit"]) is > 0 and var fit && value.Length > 0)
                    {
                        var width = wrapped ? TextMeasure.Widest(rows, height, font, bold, italic) : TextMeasure.Widest(value, height, font, bold, italic);
                        if (width > fit) height *= fit / width;
                    }
                    var anchor = (string?)item["align"] is "middle" or "end" ? (string)item["align"]! : "start";
                    var baseline = (string?)item["valign"] == "middle" ? "middle" : "bottom";
                    var pen = TextPen((string?)item["color"] ?? style?.Color);
                    // Growing up, the rows above the point: its last row at it (a title over its cell's bottom), else its first.
                    var first = item["grow"] is JsonValue gv && gv.TryGetValue<string>(out var grow) && grow == "up" ? rows.Length - 1 : 0;
                    TextBox(item, rows, height, font, bold, italic, wrapped ? Json.Number(item["wrap"]) : null, anchor, baseline, first, (string?)item["color"] ?? style?.Color);
                    for (var r = 0; r < rows.Length; r++)
                    {
                        var at = Pt(item["at"]) + new Vec2(0, (r - first) * height * TextMeasure.LinePitch);
                        pen.Texts.Add(new PenText(at, rows[r], height, Json.Number(item["angle"]) ?? 0, anchor, baseline, bold, font, italic)
                        {
                            Tag = tokens.Count > 0 ? ((string?)item["tag"] is { Length: > 0 } tag ? tag : tokens[0].Replace('.', '_')) + (rows.Length > 1 ? $"_{r + 1}" : "") : null,
                        });
                    }
                    break;
                }
                case "image":
                {
                    if ((string?)item["imageId"] is not { Length: > 0 } id || m.Get(id) is not { Class: Images.Class }) break;
                    double x = Json.Number(item["x"]) ?? 0, y = Json.Number(item["y"]) ?? 0, w = Json.Number(item["w"]) ?? 0, h = Json.Number(item["h"]) ?? 0;
                    images.Images.Add(new PenImage(id, [P(x, y + h), P(x + w, y + h), P(x + w, y), P(x, y)]));
                    break;
                }
                case "revisions":
                {
                    double x = Json.Number(item["x"]) ?? 0, y = Json.Number(item["y"]) ?? 0, w = Json.Number(item["w"]) ?? 0, h = Json.Number(item["h"]) ?? 0;
                    var rowH = Math.Max(2.5, Json.Number(item["rowH"]) ?? 5);
                    var size = Math.Min(2.5, rowH * 0.5);
                    var rules = LinePen(Json.Number(item["stroke"]) ?? 0.25, (string?)item["color"], null);
                    var text = TextPen((string?)item["color"]);
                    var labels = item["labels"] as JsonObject;
                    string Label(string k, string d) => (string?)labels?[k] is { } s ? s : d;
                    double[] cols = [0, w * 0.12, w * 0.32, w * 0.47];
                    var count = Math.Max(0, (int)Math.Floor(h / rowH) - 1);
                    var shown = revisions.TakeLast(count).ToList();
                    // The header on top, the issues under it oldest first, the last ones that fit.
                    var top = y + h;
                    rules.Segments.AddRange([(P(x, top), P(x + w, top)), (P(x, y), P(x + w, y)), (P(x, y), P(x, top)), (P(x + w, y), P(x + w, top))]);
                    for (var i = 1; i <= count; i++) rules.Segments.Add((P(x, top - i * rowH), P(x + w, top - i * rowH)));
                    foreach (var c in cols.Skip(1)) rules.Segments.Add((P(x + c, y), P(x + c, top)));
                    void Row(double baseY, string[] cells, bool head)
                    {
                        for (var c = 0; c < cells.Length; c++) text.Texts.Add(new PenText(P(x + cols[c] + 1.2, baseY), cells[c], head ? Math.Min(1.8, size) : size, Anchor: "start", Bold: !head && c == 0, Font: Standards.TextOf(book, Standards.Standard).Font));
                    }
                    Row(top - rowH + rowH * 0.3, [Label("revision", "REV"), Label("date", "DATE"), Label("status", "STATUS"), Label("description", "DESCRIPTION")], true);
                    for (var i = 0; i < shown.Count; i++)
                        Row(top - (i + 2) * rowH + rowH * 0.3, [shown[i].Revision, shown[i].Date, shown[i].Status, shown[i].Name], false);
                    break;
                }
            }
        }
        var o = new List<Pen>();
        if (images.Images.Count > 0) o.Add(images);
        o.AddRange(fills);
        o.AddRange(lines.Values);
        o.AddRange(masks);
        o.AddRange(boxes);
        o.AddRange(texts.Values);
        return o;
    }

    /// <summary>The tokens a sheet's title block cannot fill (a key no source has), each once.</summary>
    public static List<string> Unknown(IQueryContext q, Entity sheet)
    {
        if (TemplateOf(q.Model, sheet) is not { } t) return [];
        var resolve = Resolver(q, sheet, []);
        var unknown = new List<string>();
        foreach (var item in t.Items.OfType<JsonObject>().Where(i => (string?)i["type"] == "text"))
            Fill(item["text"]?.ToString() ?? "", key => key == "sheet.scale" ? (true, "") : resolve(key), unknown);
        return [.. unknown.Distinct()];
    }

    /// <summary>A block alone as the designer and the list show it: its box (mm) and its pens, y down from its top-left.</summary>
    public static (double W, double H, List<Pen> Pens) Preview(IQueryContext q, TitleBlockTemplate t, Entity? sheet)
    {
        var resolve = Resolver(q, sheet);
        var revisions = sheet != null ? Sheets.RevisionRows(q.Model, sheet, null) : [("P01", DrawingDates.Format(DraftingResources.Book(q.Model), DateTime.Now), "S2", "For information")];
        return (t.W, t.H, DrawItems(q.Model, t, 0, t.H, resolve, revisions));
    }
}
