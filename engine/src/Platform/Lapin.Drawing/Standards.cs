using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Lapin.Geometry;

namespace Lapin.Drawing;

/// <summary>
/// A text style: paper height (mm), font, bold, italic, a colour (none: the layer's), and how its leader notes' leaders end
/// (<see cref="LeaderEnd"/>, forum topic 560, decision 3870): one of <see cref="Standards.LeaderEnds"/>, a
/// filled arrow ("arrow", as every note was drawn before; also when none is said), an open arrow, a dot, a tick or nothing.
/// </summary>
public sealed record TextStyle(string Id, string Name, double Height, string Font, bool Bold, bool Italic, string? Color = null, string? LeaderEnd = null);

/// <summary>A dimension style: its text style, arrow and size, extension-line gap and overshoot, where the value sits and its gap, precision and unit (paper mm).
/// <para>
/// <see cref="OpeningHeight"/> (report #92, decision 338): a segment that spans a door, a window or a bare wall opening
/// writes the opening's height under the dimension line, as Romanian and European drawings do (the width over it):
/// "off", "number" (150), "h" (h=150), "hp" (h=150 and, under it, the sill p=90 when there is one) or "slash" (150/90).
/// Off when a style does not say (older projects); a new project's Standard style says "number".
/// "line" writes both on one line (h=150, p=90), and "custom" as <see cref="OpeningText"/> says (forum topic 229, decision 790):
/// a format of the style's own, <c>{h}</c> the height, <c>{p}</c> the sill, <c>|</c> a new row, <c>[…]</c> written only
/// when the sill is there (<see cref="Standards.OpeningFormat"/>); each preset is such a format, so its output is as before.
/// </para>
/// <para>
/// <see cref="Zeros"/> (forum #81): whether a value's trailing zeros are written (2.500, "keep") or dropped (2.5, and 3 for
/// 3.000, "suppress"), or as the project's standards say ("project", the default; <see cref="StyleBook.SuppressZeros"/>).
/// </para>
/// <para>
/// <see cref="AutoText"/> (forum #78): a value that does not fit between its witness lines is moved clear of its neighbours by
/// the engine (just outside its segment on the free side, else staggered above and below the line), with a leader once it
/// stands further than <see cref="TextLeader"/> paper mm from its place: "on", "off", or as the project's standards say
/// ("project", the default; <see cref="StyleBook.DimAutoText"/>; a null leader: <see cref="StyleBook.DimTextLeader"/>).
/// </para>
/// <para>
/// The extension lines and the dimension line, as AutoCAD's dimension styles (issue #66, forum #131): <see cref="ExtSuppress"/>
/// leaves out a string's first extension line, its last, or both ("first", "second", "both"; null: none, as before), which a
/// dimension's own <c>extSuppress</c> overrides; <see cref="ExtFixed"/> gives every extension line one length on paper (mm),
/// measured back from the dimension line towards what it measures, never nearer to it than <see cref="ExtGap"/> (null or 0:
/// from the gap, as before); <see cref="ExtWeight"/>, <see cref="ExtColor"/>, <see cref="ExtLineType"/> and
/// <see cref="DimLineWeight"/>, <see cref="DimLineColor"/>, <see cref="DimLineType"/> give the extension lines and the
/// dimension line (its arrows and ticks take its colour) their own pen (paper mm), colour and line type; null: as before (a
/// 0.13 mm pen, the style's colour, continuous).
/// </para>
/// <para>
/// Its values' colour (forum topic 173, decision 732): <see cref="TextColor"/>, the style's own text colour, else its text
/// style's colour, else the style's colour (<see cref="Standards.DimTextColor"/>); a dimension's own colour goes before all.
/// </para>
/// </summary>
public sealed record DimStyle(string Id, string Name, string TextStyle, string Arrow, double ArrowSize, double ExtGap, double ExtOver, string Placement, double TextGap, int Precision, string Unit, string? Color = null, string OpeningHeight = "off", string Zeros = "project",
    string AutoText = "project", double? TextLeader = null,
    string? ExtSuppress = null, double? ExtFixed = null, double? ExtWeight = null, string? ExtColor = null, string? ExtLineType = null,
    double? DimLineWeight = null, string? DimLineColor = null, string? DimLineType = null, string? TextColor = null, double? TickWeight = null, string? OpeningText = null,
    string ArrowFit = "inside", string? Millimetres = null, bool? CmBelowOne = null, string? DecimalSeparator = null, double? Rounding = null)
{
    /// <summary>Whether this (resolved) style writes metres with the millimetre raised (forum topic 625): asked for, and in metres.</summary>
    [JsonIgnore] public bool RaisesMillimetres => Millimetres == "superscript" && Unit == "m";
    /// <summary>The decimal mark its values are written with: a comma when asked (forum topic 625), else the point.</summary>
    [JsonIgnore] public string DecimalMark => DecimalSeparator == "comma" ? "," : ".";

    /// <summary>The pen a tick or a dot is drawn with (paper mm, audit 22.11.2026 §5.3): the style's own, else 0.25 mm as always.</summary>
    public const double DefaultTickWeight = 0.25;
    public double TickWeightOr() => TickWeight is > 0 and var w ? w : DefaultTickWeight;

    /// <summary>Whether the extension line at point <paramref name="index"/> of a string of <paramref name="count"/> points is left out: the first, the last, or both.</summary>
    public bool SuppressesExtension(int index, int count) => ExtSuppress switch
    {
        "both" => index == 0 || index == count - 1,
        "first" => index == 0,
        "second" => index == count - 1,
        _ => false,
    };

    /// <summary>
    /// An extension line from the measured point <paramref name="p"/> to its foot <paramref name="q"/> on the dimension line
    /// (<paramref name="dir"/>: from p towards q, unit; <paramref name="length"/>: from p to q), past it by the overshoot:
    /// from the gap, or <see cref="ExtFixed"/> back from the dimension line (never nearer p than the gap); null when the point
    /// stands within the gap of its line.
    /// </summary>
    public (Vec2 A, Vec2 B)? Extension(Vec2 p, Vec2 q, Vec2 dir, double length, double mm)
    {
        if (!(length > ExtGap * mm)) return null;
        var from = ExtFixed is > 0 and var f && length - f * mm > ExtGap * mm ? q - dir * (f * mm) : p + dir * (ExtGap * mm);
        return (from, q + dir * (ExtOver * mm));
    }

    /// <summary>The extension lines' pen (paper mm), the dimension line's: the style's own, else <paramref name="fallback"/>.</summary>
    public double ExtWeightOr(double fallback) => ExtWeight is > 0 and var w ? w : fallback;
    public double DimLineWeightOr(double fallback) => DimLineWeight is > 0 and var w ? w : fallback;

    /// <summary>Whether this (resolved) style drops its values' trailing zeros.</summary>
    [JsonIgnore] public bool SuppressesZeros => Zeros == "suppress";
    /// <summary>Whether this (resolved) style moves the values that do not fit clear of their neighbours.</summary>
    [JsonIgnore] public bool PlacesTexts => AutoText == "on";
}

/// <summary>An axis (grid line) type: its label's text style, bubble and which ends carry it, size (paper mm), line type, colour and the label new axes start from.</summary>
public sealed record AxisStyle(string Id, string Name, string TextStyle, string Bubble, string Ends, double Size, string LineType, string FirstLabel, string? Color = null);

/// <summary>
/// A tag type: a text template whose {fields} read the element's parameters,
/// and the IFC classes it tags (none: any). Its shape: a box at a point with a
/// leader to the element ("box"), or a door's or window's marker in plan
/// ("opening"): a line across the wall through the opening's middle, reaching
/// <see cref="Reach"/> paper mm past both faces, the <see cref="Template"/>
/// at its exterior end and the <see cref="Inner"/> one at its interior end.
/// A template's "|" starts a new line; sizes ({width}, {height}, {sill}) are
/// written in <see cref="Unit"/>. A marker's texts run across its line (along
/// the wall, "across") or along it ("along"), <see cref="TextOrientation"/>,
/// always upright (decision 292).
/// A build-up tag ("buildup", docs/plan-buildup-tags.md) writes the element's layers: its <see cref="Header"/>, the
/// <see cref="Template"/> once per layer (its [optional parts] dropped when a field in them is empty), its
/// <see cref="Footer"/>; the layers exterior to interior (a wall) or top to bottom (a floor, a roof) as the element
/// stands, or the other way (<see cref="Order"/> "in-out"); layers of no thickness shown unless <see cref="ZeroLayers"/>
/// is false; one leader to the element, or one per layer into its own (<see cref="Leaders"/>); each line after a
/// <see cref="Bullet"/>, wrapped at <see cref="Width"/> paper mm. Each is null on other shapes (and then its default).
/// A tag's leader (decision 331), as ArchiCAD's labels: <see cref="LeaderShape"/> "straight" (from its box's side, bent
/// at a free elbow) or "elbow" (the default: an oblique segment to a knee, then a shoulder along the text, no box); the
/// shoulder underlines the text's first row, each, the last or none (<see cref="Underline"/>), reaching
/// <see cref="Extension"/> paper mm further out from the text towards the knee.
/// A box or a room's stamp may be drawn by a symbol of the user's instead (decision 552, <see cref="Symbol"/>: a symbol's id):
/// its lines as drawn, its texts' {fields} read from the tagged element as the template's are, at the tag's point. A door's or
/// window's marker (issue #72) draws the symbol at its line's exterior end instead of its outer text, its texts reading the
/// door or window ({mark}, {width}, {height}, {sill} as the marker writes them, any field, formulas); without one it is as before.
/// A tag's text is built as a mark is (decision 737): a <see cref="Prefix"/> and a <see cref="Suffix"/> round its template (<see cref="Written"/>).
/// </summary>
public sealed record TagType(string Id, string Name, string Template, IReadOnlyList<string> Classes,
    string Shape = "box", string Inner = "", string Unit = "cm", double Reach = 6, string TextStyle = Standards.Standard, string TextOrientation = "across",
    string? Header = null, string? Footer = null, string? Order = null, bool? ZeroLayers = null, string? Leaders = null, string? Bullet = null, double? Width = null,
    string? LeaderShape = null, string? Underline = null, double? Extension = null, string? Symbol = null, string? Prefix = null, string? Suffix = null,
    string? Layout = null, string? Above = null, string? Below = null, string? Centre = null, double? LineLength = null, double? LineOffset = null,
    double? LineInside = null, double? BubbleSize = null, double? CentreOffset = null, double? InnerOffset = null,
    double? LineSpacing = null, int? AreaDecimals = null, string? DecimalSeparator = null, IReadOnlyList<TagLine?>? Lines = null, bool? LineLayers = null)
{
    public bool Equals(TagType? o) => o is not null && Id == o.Id && Name == o.Name && Template == o.Template && Classes.SequenceEqual(o.Classes)
        && Shape == o.Shape && Inner == o.Inner && Unit == o.Unit && Reach == o.Reach && TextStyle == o.TextStyle && TextOrientation == o.TextOrientation
        && Header == o.Header && Footer == o.Footer && Order == o.Order && ZeroLayers == o.ZeroLayers && Leaders == o.Leaders && Bullet == o.Bullet && Width == o.Width
        && LeaderShape == o.LeaderShape && Underline == o.Underline && Extension == o.Extension && Symbol == o.Symbol && Prefix == o.Prefix && Suffix == o.Suffix
        && Layout == o.Layout && Above == o.Above && Below == o.Below && Centre == o.Centre && LineLength == o.LineLength && LineOffset == o.LineOffset
        && LineInside == o.LineInside && BubbleSize == o.BubbleSize && CentreOffset == o.CentreOffset && InnerOffset == o.InnerOffset
        && LineSpacing == o.LineSpacing && AreaDecimals == o.AreaDecimals && DecimalSeparator == o.DecimalSeparator && LineLayers == o.LineLayers
        && (Lines ?? []).SequenceEqual(o.Lines ?? []);
    public override int GetHashCode() => HashCode.Combine(Id, Name, Template, Shape, Inner, Header, Footer, Order);

    /// <summary>
    /// What the tag writes (decision 737, tags built as marks are): its <see cref="Prefix"/>, its template, its <see cref="Suffix"/>;
    /// the prefix opens the first line, the suffix closes the last. A build-up tag's template is its line per layer: as it is.
    /// </summary>
    [JsonIgnore] public string Written => Shape == "buildup" ? Template : (Prefix ?? "") + Template + (Suffix ?? "");

    /// <summary>A build-up tag's layers the other way: interior to exterior, bottom to top.</summary>
    [JsonIgnore] public bool Reversed => Order == "in-out";
    /// <summary>Whether a build-up tag writes the layers of no thickness (a membrane, paint; decision 291).</summary>
    [JsonIgnore] public bool ShowsZeroLayers => ZeroLayers != false;
    /// <summary>Whether a build-up tag draws a leader per layer, each into its own layer.</summary>
    [JsonIgnore] public bool LeaderPerLayer => Leaders == "per-layer";
    /// <summary>What a build-up tag's lines start with: a bullet, a dash, a number, nothing.</summary>
    [JsonIgnore] public string BulletOrDefault => Bullet ?? "bullet";
    /// <summary>The paper width (mm) a build-up tag's lines wrap at.</summary>
    [JsonIgnore] public double WidthOrDefault => Width is > 0 ? Width.Value : Standards.BuildupWidth;
    /// <summary>How the type's leaders run: an elbow under the text unless it says straight.</summary>
    [JsonIgnore] public string LeaderShapeOrDefault => LeaderShape ?? "elbow";
    /// <summary>What an elbow leader's shoulder underlines: the first row unless the type says each, the last or none.</summary>
    [JsonIgnore] public string UnderlineOrDefault => Underline ?? "first";
    /// <summary>How much further (paper mm) an elbow leader's shoulder reaches out from the text towards its knee.</summary>
    [JsonIgnore] public double ExtensionOrDefault => Extension is > 0 ? Extension.Value : 0;

    /// <summary>A marker drawn as a line out of the opening's middle to a bubble (forum topic 205, <see cref="Layout"/> "bubble").</summary>
    [JsonIgnore] public bool Bubbled => Shape == "opening" && Layout == "bubble";
    /// <summary>A bubble marker's line from its origin to the bubble, model metres (60 cm by default).</summary>
    [JsonIgnore] public double LineLengthOrDefault => LineLength is > 0 ? LineLength.Value : Standards.BubbleLine;
    /// <summary>A bubble marker's bubble across, model metres (30 cm by default; 0: no circle, the mark alone).</summary>
    [JsonIgnore] public double BubbleSizeOrDefault => BubbleSize is >= 0 ? BubbleSize.Value : Standards.BubbleSize;

    /// <summary>A room stamp's distance from one line to the next, in its text's heights (report #215: 1.5 by default, as stamps were drawn).</summary>
    [JsonIgnore] public double LineSpacingOrDefault => LineSpacing is > 0 ? LineSpacing.Value : Standards.DefaultLineSpacing;
    /// <summary>The decimal mark a room stamp writes its measures with (report #215): a comma when the type says so, else a point.</summary>
    [JsonIgnore] public string DecimalMark => DecimalSeparator == "comma" ? "," : ".";

    /// <summary>
    /// The template's lines a view at 1:<paramref name="scale"/> shows (report #215), each with its options: those whose
    /// <see cref="TagLine.From"/>–<see cref="TagLine.To"/> range holds the scale; a line without options always shows.
    /// </summary>
    public IReadOnlyList<(string Line, int Index, TagLine? Options)> LinesAt(double scale)
    {
        var lines = Standards.TemplateLines(Template);
        var o = new List<(string, int, TagLine?)>();
        for (var i = 0; i < lines.Count; i++)
        {
            var opt = Lines is { } l && i < l.Count ? l[i] : null;
            if (opt == null || opt.Shows(scale)) o.Add((lines[i], i, opt));
        }
        return o;
    }
}

/// <summary>
/// A room stamp's line options (report #215), by the line's place in its type's template: the scales it shows at (1:<see cref="From"/>
/// to 1:<see cref="To"/>, each end open when null: a line To 100 shows at 1:50 and 1:100, not at 1:200), and the layer its text goes
/// to in DXF (null: TEXT, or the line's own layer when its type puts each line on one, <see cref="TagType.LineLayers"/>).
/// </summary>
public sealed record TagLine(int? From = null, int? To = null, string? Layer = null)
{
    /// <summary>Whether a view at 1:<paramref name="scale"/> shows the line.</summary>
    public bool Shows(double scale) => (From is not { } f || scale >= f - 1e-9) && (To is not { } t || scale <= t + 1e-9);
}

/// <summary>
/// A tag rule (issue #72, forum topic 114): per class, a condition (a formula over the element's fields, as <c>{= …}</c> reads
/// them: <c>width &gt; 1.2</c>, <c>FireRating != ""</c>, <c>IsExternal</c>) and the tag type it gives when the condition holds.
/// The rules of a class are tried in their order and the first that holds wins, over the type a tag was made with; a tag whose
/// type was chosen in its properties keeps that one. No rule, or none that holds: the tag's own type, as before.
/// </summary>
public sealed record TagRule(string Id, string Class, string When, string TagType);

/// <summary>
/// A table style of the user's own (docs/plan-drafting-tables.md §6, stage 3): a drafting table saved in the drafting standards,
/// by its id and name: its <see cref="Table"/> is a table's JSON (its style, its columns' and rows' sizes, the header rows and the
/// cells' own styles; with <see cref="Cells"/> its texts too, a template a new table copies whole). Kept as given, read by the
/// drafting tables (<c>DraftingTables.ApplyStyle</c>); carried by <c>.lapinstandards</c> files with the rest.
/// </summary>
public sealed record TableStyleDef(string Id, string Name, System.Text.Json.Nodes.JsonObject Table, bool Cells = false);

/// <summary>Layers gathered under a group that shows and locks them together.</summary>
public sealed record LayerGroup(string Id, string Name, bool Visible, bool Locked);

/// <summary>
/// A line type of the project's own (docs/plan-user-extensibility.md §3.6): its name (what a layer, an axis style or an object
/// style names), its dashes on paper (mm: dash, gap, dash, gap…; a dot is a dash of 0.1 mm) and what it is. Read from an
/// AutoCAD <c>.lin</c> file or made in Lapin; Lapin's own (continuous, dashed, hidden, center, dotted, dashdot) stay.
/// <para>
/// A complex line type (forum topic 372, decision 1110) has <see cref="Elements"/> too: texts and marks along it, or a run that
/// takes the line's place (zigzag, wave, batting, waterproofing band), laid by <see cref="LinePatterns"/>; its dashes may then be
/// none (a solid line, or none at all under a run) and <see cref="Repeat"/> gives the marks' spacing (paper mm) when it has none.
/// </para>
/// <para>
/// <see cref="Sizing"/> (forum topic 372, decision 2371): null (paper, the default) when its dashes and elements are paper
/// millimetres, the same size printed at any scale as ISO 128 lines are; <see cref="Model"/> when they are millimetres of the
/// model, so they grow and shrink with the view's scale (a batting as wide as the insulation it shows, as AutoCAD's line types
/// in model space and Lapin's BATT hatch).
/// </para>
/// </summary>
public sealed record LineTypeDef(string Id, string Name, double[] Dashes, string? Description = null)
{
    public const string Model = "model";
    public IReadOnlyList<LineElement>? Elements { get; init; }
    public double? Repeat { get; init; }
    public string? Sizing { get; init; }

    public bool HasElements() => Elements is { Count: > 0 };
}

/// <summary>
/// A drafting layer as the standards show it: one of the project's <c>draftLayers</c> (forum #168, decision 714: one list, keyed by
/// its name, so <see cref="Id"/> is its name), its colour, pen (paper mm) and line type, shown or locked by itself or its group.
/// </summary>
public sealed record DraftLayer(string Id, string Name, string Color, bool Visible, bool Locked, string? Group = null, double? LineWeight = null, string? LineType = null);

/// <summary>
/// The project's drafting standards (the old Lapin's): text and dimension
/// styles, axis types and the default one, tag types, layers and layer
/// groups. Sizes are paper millimetres; a view turns them into model units
/// with its scale. Each list always has its Standard entry (layer "0").
/// An annotation names its styles in its params and may override any field
/// of them in <c>o.&lt;field&gt;</c>.
/// <see cref="SectionMarkSize"/>, <see cref="SectionMarkText"/>, <see cref="ElevationMarkSize"/> and
/// <see cref="ElevationMarkText"/> (decisions 455, 460): the section markers' and the elevation markers' symbol size and
/// text height (paper mm; null: <see cref="Standards.DefaultMarkSize"/> and the Standard text's height), which a marker's
/// own <c>markSize</c> and <c>markTextSize</c> override. Standards saved with one <c>markSize</c> and <c>markText</c>
/// (decision 455) give them to both kinds.
/// <see cref="AreaRounding"/> (report #76, decision 471): the step the areas of spaces are shown to (0.1, 0.5 or 1 m², ft² in
/// an imperial project; null: as measured), presentation only (<see cref="Lapin.Drawing.AreaRounding"/>).
/// <see cref="Scales"/> (forum #30, decision 492): the project's standard scales, the ones a view's scale picker offers
/// (null: <see cref="Standards.DefaultViewScales"/>); <see cref="PlanScale"/>, <see cref="SectionScale"/> and
/// <see cref="ElevationScale"/>: the scale a new view of that kind takes when none is asked for (null: 1:100).
/// <see cref="SuppressZeros"/> (forum #81): dimensions drop their trailing zeros (2.5, not 2.500; 3, not 3.000) unless their
/// style says to keep them; off by default, as drawings were written before.
/// <see cref="LevelDecimals"/> and <see cref="LevelZeros"/> (follow-up to forum #81): how levels are written wherever a drawing
/// prints one (level marks on sections and elevations, spot levels, level dimensions, base and survey points, terrain levels):
/// their decimals (0–4, metres; 2 by default) and their trailing zeros ("project": as <see cref="SuppressZeros"/>, "keep", "suppress").
/// <see cref="DimAutoText"/> and <see cref="DimTextLeader"/> (forum #78): dimension values that do not fit between their witness
/// lines are moved clear of their neighbours, with a leader once moved further than that many paper mm, unless a dimension style
/// says otherwise; on by default (values that fit are drawn exactly as before).
/// <see cref="TagRules"/> (issue #72): the conditional tag rules, in their order (null: none, every tag its own type).
/// <see cref="TableStyles"/> (issue #71, stage 3): the drafting tables' styles of the user's own (null: none; the built-in
/// presets are not listed here).
/// </summary>
public sealed record StyleBook(
    IReadOnlyList<TextStyle> TextStyles, IReadOnlyList<DimStyle> DimStyles, IReadOnlyList<AxisStyle> AxisStyles,
    string DefaultAxisStyle, IReadOnlyList<TagType> TagTypes, IReadOnlyList<DraftLayer> Layers, IReadOnlyList<LayerGroup> LayerGroups,
    string LineCap = "round", string Units = "mm", double? SectionMarkSize = null, double? SectionMarkText = null, double? ElevationMarkSize = null, double? ElevationMarkText = null,
    double? AreaRounding = null, IReadOnlyList<double>? Scales = null, double? PlanScale = null, double? SectionScale = null, double? ElevationScale = null,
    IReadOnlyList<LineTypeDef>? LineTypes = null, bool SuppressZeros = false, int LevelDecimals = Standards.DefaultLevelDecimals, string LevelZeros = "project",
    bool DimAutoText = true, double DimTextLeader = Standards.DefaultTextLeader, IReadOnlyList<TagRule>? TagRules = null,
    IReadOnlyList<TableStyleDef>? TableStyles = null)
{
    public static StyleBook Default => Standards.Read(null);

    /// <summary>How detail callouts' boundaries and inset views' frames are drawn by default (issue #73; null: as Lapin draws them).</summary>
    public FrameLine? CalloutLine { get; init; }
    /// <inheritdoc cref="CalloutLine"/>
    public FrameLine? InsetFrame { get; init; }
    /// <summary>How title blocks, sheets, symbols and documents write a date (<see cref="DrawingDates"/>): one of <see cref="DrawingDates.Formats"/> or a pattern of the user's (dd-MMM-yyyy, forum topic 662); null: dd.MM.yyyy (documents: by their language).</summary>
    public string? DateFormat { get; init; }
    /// <summary>Dates written in capitals (30-DEC-2026, forum topic 662); false: as the pattern writes them.</summary>
    public bool DateUpper { get; init; }
    /// <summary>
    /// The smallest scale floors' slope marks (fall arrows, spot levels, drains' levels) are drawn at, as its denominator (50: at
    /// 1:50 and larger, none at 1:100); null: <see cref="Standards.DefaultFloorSlopeMarks"/> (docs/plan-floor-slopes.md Q8).
    /// </summary>
    public int? FloorSlopeMarks { get; init; }
    /// <summary>
    /// How roofs' pitches are written on drawings and in their tags (decision 3867): one of <see cref="Lapin.Drawing.SlopeNotation.Choices"/>
    /// (percent, ratio 1:n, in12 n:12, deg-percent); null: degrees, as roof plans always wrote them.
    /// </summary>
    public string? SlopeNotation { get; init; }
    /// <summary>
    /// The unit roofs' pitches are typed in (forum topic 646): <c>percent</c>, else null (degrees, as before). The model keeps
    /// degrees; the interface converts what is typed (<see cref="Lapin.Drawing.SlopeNotation.PercentToDegrees"/>).
    /// </summary>
    public string? SlopeInput { get; init; }
    /// <summary>
    /// The language the words the engine writes on drawings by itself are in (a channel's IL, a low point; <see cref="Lapin.Drawing.DrawingLanguage"/>);
    /// null: English, as drawings were written before.
    /// </summary>
    public string? DrawingLang { get; init; }
    /// <summary>
    /// How a material's key is written from its number (forum topic 255: <c>F{n}</c> writes F1, F2; <c>{n:00}</c> 01, 02), unless
    /// the material has a code of its own (<c>Lapin.Platform.MaterialKeys</c>); null: <c>{n}</c>, the number alone.
    /// </summary>
    public string? MaterialKeyFormat { get; init; }
    /// <summary>
    /// Whether a door's clear height (<c>{clearHeight}</c> in tags, the field schedules and formulas read) takes its threshold off
    /// (forum topic 204): a local convention; the Czech rule writes the void less the frame only (2050, frame 50 → 2000). Null:
    /// yes, as Lapin wrote it before; only false is stored.
    /// </summary>
    public bool? ClearHeightLessThreshold { get; init; }
    /// <summary>
    /// The mark a spot level (a level dimension) is drawn with by default (forum topic 364, decision 1123), by what it stands on:
    /// on a finish (<see cref="SpotMarkFinish"/>) or on the structure (<see cref="SpotMarkStructure"/>; the Polish practice: an
    /// open triangle on finished surfaces, a filled one on structures). Each is <c>open</c>, <c>filled</c>, <c>half</c> or a
    /// symbol's id (Lapin's or the user's, its <c>{point.elevation}</c> the level). Null: an open triangle, as before.
    /// </summary>
    public string? SpotMarkFinish { get; init; }
    /// <inheritdoc cref="SpotMarkFinish"/>
    public string? SpotMarkStructure { get; init; }
    /// <summary>
    /// The unit areas are shown in (in-app report #229, decision 1131): <c>m2</c> or <c>ft2</c>; null: from <see cref="Units"/>
    /// (ft² with feet or inches, else m²), as before. Presentation only (<see cref="ProjectQuantities"/>).
    /// </summary>
    public string? AreaUnit { get; init; }
    /// <summary>The unit volumes are shown in: <c>m3</c>, <c>ft3</c> or <c>yd3</c>; null: from <see cref="Units"/> (ft³ or m³).</summary>
    public string? VolumeUnit { get; init; }
    /// <summary>
    /// How a section is marked in plans by default (forum topic 565): its heads at <c>both</c> ends, the <c>start</c>, the <c>end</c>
    /// or <c>none</c> (<see cref="SectionHeads"/>), its cut line drawn <c>whole</c>, as short <c>ends</c> only or <c>none</c>
    /// (<see cref="SectionLine"/>), and how long those ends are on paper (<see cref="SectionLineEnds"/>, mm). A section's own
    /// setting goes before, and a view's over both. Null: both heads, the whole line and 10 mm, as Lapin always drew them.
    /// </summary>
    public string? SectionHeads { get; init; }
    /// <inheritdoc cref="SectionHeads"/>
    public string? SectionLine { get; init; }
    /// <inheritdoc cref="SectionHeads"/>
    public double? SectionLineEnds { get; init; }

    /// <summary>Whether floors' slope marks are drawn at a view's scale (its denominator).</summary>
    public bool ShowsFloorSlopeMarks(double scale) => scale <= (FloorSlopeMarks ?? Standards.DefaultFloorSlopeMarks) + 1e-9;
}

public static class Standards
{
    public const string Standard = "standard";
    public static readonly TextStyle DefaultText = new(Standard, "Standard", 2.5, "sans", false, false);
    /// <summary>The Standard dimension style: in the project's units, with the unit's usual decimals (precision −1).</summary>
    public static readonly DimStyle DefaultDim = new(Standard, "Standard", Standard, "tick", 1.5, 1, 1.5, "above", 0.8, -1, "project");
    public static readonly AxisStyle DefaultAxis = new(Standard, "Standard", Standard, "circle", "both", 10, "dashdot", "1");
    public static readonly DraftLayer Layer0 = new("0", "0", "#18181b", true, false);

    /// <summary>A section's or elevation's marker symbol (paper mm): an elevation's circle across, a section's arrow 0.7 of it.</summary>
    public const double DefaultMarkSize = 10;
    /// <summary>What a marker's symbol size and text height may be (paper mm).</summary>
    public const double MinMarkSize = 1, MaxMarkSize = 50, MinMarkText = 0.5, MaxMarkText = 20;
    /// <summary>A section's heads (forum topic 565): at both ends, the start, the end or none.</summary>
    public static readonly string[] SectionHeadChoices = ["both", "start", "end", "none"];
    /// <summary>A section's cut line (forum topic 565): drawn whole, as short segments at its ends only, or not at all.</summary>
    public static readonly string[] SectionLineChoices = ["whole", "ends", "none"];
    /// <summary>The short segments of a section's cut line drawn at its ends only (paper mm): GB/T 50001's 6–10 mm.</summary>
    public const double DefaultSectionLineEnds = 10, MinSectionLineEnds = 1, MaxSectionLineEnds = 50;

    /// <summary>The scales a view's picker offers when the project names none of its own (decision 492).</summary>
    public static readonly double[] DefaultViewScales = [1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000, 2000];
    /// <summary>What a view's scale may be (1:1 to 1:10000, as a view's Scale field).</summary>
    public const double MinViewScale = 1, MaxViewScale = 10000;

    /// <summary>A scale within its range, or null.</summary>
    public static double? ViewScale(JsonNode? v) => Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d >= MinViewScale && d <= MaxViewScale ? d : null;

    /// <summary>A list of scales read tolerantly: those within range, sorted, each once; null when none is left.</summary>
    public static IReadOnlyList<double>? ViewScales(JsonNode? v) =>
        v is JsonArray a && a.Select(ViewScale).OfType<double>().Distinct().Order().ToList() is { Count: > 0 } list ? list : null;

    /// <summary>The scales the project offers: its own, else the usual ones; an imperial project's usual ones are the architectural and engineering scales (decision 1131).</summary>
    public static IReadOnlyList<double> ScalesOf(StyleBook b) => b.Scales ?? (IsImperial(b.Units) ? ScaleNotation.ImperialDefaults : DefaultViewScales);

    /// <summary>The scale a new view of a kind takes when none is asked for (plan, section, elevation; else null).</summary>
    public static double? DefaultScaleOf(StyleBook b, string kind) => kind switch
    {
        "plan" => b.PlanScale, "section" => b.SectionScale, "elevation" => b.ElevationScale, _ => null,
    };

    /// <summary>A marker size or text height within its range, or null.</summary>
    public static double? MarkValue(JsonNode? v, double min, double max) => Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d >= min && d <= max ? d : null;

    /// <summary>Lapin's own fonts a text style offers (all print in Lapin Sans); a style may also name an installed font (decision 1601).</summary>
    public static readonly string[] Fonts = ["sans", "serif", "mono"];
    /// <summary>The longest font name a style keeps.</summary>
    public const int MaxFontName = 64;

    /// <summary>
    /// A text style's font as kept: one of Lapin's own, or the name of an installed font (trimmed, at most <see cref="MaxFontName"/>
    /// characters, no control characters; decision 1601); anything else the fallback.
    /// </summary>
    public static string FontOf(JsonNode? v, string fallback) =>
        v is JsonValue j && j.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 and <= MaxFontName } t && !t.Any(char.IsControl) ? t : fallback;
    public static readonly string[] Arrows = ["tick", "arrow", "dot", "none"];
    /// <summary>
    /// How a leader note's leader ends (forum topic 560, decision 3870): a filled arrow (the default, as before),
    /// an open arrow, a dot, a tick, or nothing; drawn as a dimension draws its terminators (<c>DimArrow</c>).
    /// </summary>
    public static readonly string[] LeaderEnds = ["arrow", "open", "dot", "tick", "none"];
    /// <summary>A leader end as kept: one of <see cref="LeaderEnds"/>, else none (the filled arrow).</summary>
    public static string? LeaderEndOf(JsonNode? v) => v is JsonValue j && j.TryGetValue<string>(out var s) && LeaderEnds.Contains(s) ? s : null;
    public static readonly string[] Placements = ["above", "centered", "below"];
    /// <summary>How a dimension writes an opening's height under its line (decision 338): not at all, 150, h=150, h=150 with p=90 under it, 150/90.</summary>
    public static readonly string[] OpeningHeights = ["off", "number", "h", "hp", "slash", "line", "custom"];
    /// <summary>The longest opening text a dimension style keeps (forum topic 229).</summary>
    public const int MaxOpeningText = 120;

    /// <summary>
    /// The format an opening's height is written in under a dimension line (forum topic 229, decision 790): each preset's own
    /// (150; h=150; h=150 over p=90; 150/90; h=150, p=90 on one line), or the style's <paramref name="text"/> for "custom"
    /// (empty: the stacked one's); null when it is off. <c>{h}</c> the height, <c>{p}</c> the sill, <c>|</c> a new row,
    /// <c>[…]</c> written only when every value in it is there (a door has no sill).
    /// </summary>
    public static string? OpeningFormat(string choice, string? text) => choice switch
    {
        "number" => "{h}",
        "h" => "h={h}",
        "hp" => "h={h}|p={p}",
        "slash" => "{h}[/{p}]",
        "line" => "h={h}[, p={p}]",
        "custom" => string.IsNullOrWhiteSpace(text) ? "h={h}|p={p}" : text,
        _ => null,
    };

    /// <summary>An opening text as a style keeps it: trimmed, at most <see cref="MaxOpeningText"/> characters; null when empty.</summary>
    public static string? OpeningTextOf(JsonNode? v) => v is JsonValue j && j.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 } t ? (t.Length > MaxOpeningText ? t[..MaxOpeningText] : t) : null;
    /// <summary>A dimension style's trailing zeros (forum #81): as the project, kept, or dropped.</summary>
    public static readonly string[] ZeroChoices = ["project", "keep", "suppress"];
    /// <summary>A dimension style's automatic text placement (forum #78): as the project, on, off.</summary>
    public static readonly string[] AutoTextChoices = ["project", "on", "off"];
    /// <summary>Which extension lines a dimension style or a dimension leaves out (issue #66): none, a string's first, its last, both.</summary>
    public static readonly string[] ExtSuppressChoices = ["none", "first", "second", "both"];
    /// <summary>
    /// Where a segment's arrows stand (forum topic 415, decision 1782): always between its extension lines ("inside", as
    /// before), or outside them, pointing in, when its value or the two arrows do not fit between them ("auto").
    /// </summary>
    public static readonly string[] ArrowFits = ["inside", "auto"];
    /// <summary>The most a dimension style's pens (paper mm) and its fixed extension line length may be.</summary>
    public const double MaxDimPen = 5, MaxExtFixed = 100;
    /// <summary>An extension-line suppression as stored: first, second, both; null (none) for anything else.</summary>
    public static string? ExtSuppressOf(JsonNode? v) => v is JsonValue j && j.TryGetValue<string>(out var s) && s is "first" or "second" or "both" ? s : null;
    static double? Within(JsonNode? v, double max) => Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d > 0 && d <= max ? d : null;
    /// <summary>How far (paper mm) a value placed automatically may stand from its place before it takes a leader, by default; the most it may be set to.</summary>
    public const double DefaultTextLeader = 5, MaxTextLeader = 100;
    /// <summary>A leader distance (paper mm, 0 to <see cref="MaxTextLeader"/>), or null.</summary>
    public static double? TextLeaderOf(JsonNode? v) => Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d >= 0 && d <= MaxTextLeader ? d : null;
    /// <summary>What a new project's Standard dimension style writes under a segment across an opening.</summary>
    public const string NewProjectOpeningHeight = "number";
    /// <summary>A dimension's unit: metric, or feet and inches / inches (fractions of an inch).</summary>
    /// <summary>A dimension style's units: "project" is the project's, whatever they are.</summary>
    public static readonly string[] Units = ["project", "mm", "cm", "dm", "m", "ft-in", "in"];
    /// <summary>The unit the interface shows and takes lengths in (the project's).</summary>
    public static readonly string[] ProjectUnits = ["mm", "cm", "m", "ft-in", "in"];
    /// <summary>How a drawing's lines end and meet on screen and on paper: round, or square (projecting caps, mitred corners).</summary>
    public static readonly string[] LineCaps = ["round", "square"];
    public static readonly string[] Bubbles = ["circle", "square"];
    public static readonly string[] AxisEnds = ["both", "start", "end", "none"];
    public static readonly string[] LineTypes = ["continuous", "dashed", "dotted", "dashdot", "dashdotdot"];

    /// <summary>The fields an annotation may override, by kind (an axis overrides its line colour as lineColor).</summary>
    public static readonly string[] TextOverrides = ["height", "font", "bold", "italic", "color", "leaderEnd"];
    // The extension lines' and the dimension line's pens of issue #66, and the ticks' (audit 22.11.2026), may be overridden too.
    public static readonly string[] DimOverrides = ["arrow", "arrowSize", "placement", "textGap", "precision", "unit", "color", "openingHeight", "zeros", "autoText", "textLeader", "extSuppress", "extFixed",
        "extWeight", "extColor", "extLineType", "dimLineWeight", "dimLineColor", "dimLineType", "tickWeight", "openingText", "arrowFit",
        "millimetres", "cmBelowOne", "decimalSeparator", "rounding"];
    public static readonly string[] AxisOverrides = ["bubble", "ends", "size", "lineType"];

    static string Str(JsonNode? v, string fallback) => v is JsonValue j && j.TryGetValue<string>(out var s) && s.Length > 0 ? s : fallback;
    static double Num(JsonNode? v, double fallback) => Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d >= 0 ? d : fallback;
    static bool True(JsonNode? v) => v is JsonValue j && j.TryGetValue<bool>(out var b) && b;
    static string OneOf(JsonNode? v, string[] values, string fallback) => v is JsonValue j && j.TryGetValue<string>(out var s) && values.Contains(s) ? s : fallback;
    static string? Color(JsonNode? v) => Lapin.Geometry.HexColor.Read(v, null);
    static double Positive(JsonNode? v, double fallback) => Num(v, fallback) is var n && n > 0 ? n : fallback;

    static TextStyle ReadText(JsonObject v)
    {
        var d = DefaultText;
        return new(Str(v["id"], d.Id), Str(v["name"], d.Name), Positive(v["height"], d.Height), FontOf(v["font"], d.Font), True(v["bold"]), True(v["italic"]), Color(v["color"]), LeaderEndOf(v["leaderEnd"]));
    }

    static DimStyle ReadDim(JsonObject v) => ReadDim(v, LineTypes);

    static DimStyle ReadDim(JsonObject v, string[] lineTypes)
    {
        var d = DefaultDim;
        string? LineType(JsonNode? x) => OneOf(x, lineTypes, "") is { Length: > 0 } lt ? lt : null;
        return new(Str(v["id"], d.Id), Str(v["name"], d.Name), Str(v["textStyle"], d.TextStyle), OneOf(v["arrow"], Arrows, d.Arrow), Num(v["arrowSize"], d.ArrowSize),
            Num(v["extGap"], d.ExtGap), Num(v["extOver"], d.ExtOver), OneOf(v["placement"], Placements, d.Placement), Num(v["textGap"], d.TextGap),
            v["precision"] is JsonValue pv && Lapin.Model.Json.Number(pv) is { } pn && double.IsFinite(pn) ? Math.Max(-1, (int)Math.Round(pn)) : d.Precision, OneOf(v["unit"], Units, d.Unit), Color(v["color"]), OneOf(v["openingHeight"], OpeningHeights, d.OpeningHeight),
            OneOf(v["zeros"], ZeroChoices, d.Zeros), OneOf(v["autoText"], AutoTextChoices, d.AutoText), TextLeaderOf(v["textLeader"]),
            ExtSuppressOf(v["extSuppress"]), Within(v["extFixed"], MaxExtFixed), Within(v["extWeight"], MaxDimPen), Color(v["extColor"]), LineType(v["extLineType"]),
            Within(v["dimLineWeight"], MaxDimPen), Color(v["dimLineColor"]), LineType(v["dimLineType"]), Color(v["textColor"]), Within(v["tickWeight"], MaxDimPen), OpeningTextOf(v["openingText"]),
            OneOf(v["arrowFit"], ArrowFits, d.ArrowFit),
            OneOf(v["millimetres"], MillimetreChoices, "") is "superscript" ? "superscript" : null, True(v["cmBelowOne"]) ? true : null,
            OneOf(v["decimalSeparator"], DecimalSeparators, "") is "comma" ? "comma" : null, RoundingOf(v["rounding"]));
    }

    /// <summary>The most a dimension style's rounding step may be, in its unit (forum topic 633).</summary>
    public const double MaxRounding = 1000;

    /// <summary>A dimension style's rounding step (its unit; inches in feet and inches), or null (none: as measured).</summary>
    public static double? RoundingOf(JsonNode? v) =>
        Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && d > 1e-9 && d <= MaxRounding ? Math.Round(d, 6) : null;

    /// <summary>How a dimension style writes the millimetres of a length in metres (forum topic 625): as the other digits, or raised.</summary>
    public static readonly string[] MillimetreChoices = ["normal", "superscript"];

    static AxisStyle ReadAxis(JsonObject v) => ReadAxis(v, LineTypes);

    static AxisStyle ReadAxis(JsonObject v, string[] lineTypes)
    {
        var d = DefaultAxis;
        var first = v["firstLabel"] is JsonValue j && j.TryGetValue<string>(out var fl) && fl.Trim().Length > 0 ? fl.Trim() : d.FirstLabel;
        return new(Str(v["id"], d.Id), Str(v["name"], d.Name), Str(v["textStyle"], d.TextStyle), OneOf(v["bubble"], Bubbles, d.Bubble), OneOf(v["ends"], AxisEnds, d.Ends),
            Positive(v["size"], d.Size), OneOf(v["lineType"], lineTypes, d.LineType), first, Color(v["color"]));
    }

    static TagType? ReadTag(JsonObject v)
    {
        if (v["id"] is not JsonValue idv || !idv.TryGetValue<string>(out var id) || id.Length == 0) return null;
        if (v["template"] is not JsonValue tv || !tv.TryGetValue<string>(out var template)) return null;
        var classes = v["classes"] is JsonArray arr
            ? arr.Select(c => c is JsonValue cv && cv.TryGetValue<string>(out var s) ? s.Trim() : "").Where(s => s.Length > 0).ToList()
            : v["classes"] is JsonValue cs && cs.TryGetValue<string>(out var text)
                ? text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
                : [];
        string? Text(string key) => v[key] is JsonValue x && x.TryGetValue<string>(out var t) && t.Length > 0 ? t : null;
        string? Choice(string key, string[] values) => v[key] is JsonValue x && x.TryGetValue<string>(out var t) && values.Contains(t) ? t : null;
        // A build-up's order, as a wall or as a floor says it: top to bottom is exterior to interior.
        var order = Choice("order", [.. BuildupOrders, "top-down", "bottom-up"]) switch { "top-down" => "out-in", "bottom-up" => "in-out", var o => o };
        return new TagType(id, Str(v["name"], "Tag"), template, classes,
            OneOf(v["shape"], TagShapes, "box"), v["inner"] is JsonValue iv && iv.TryGetValue<string>(out var inner) ? inner : "",
            OneOf(v["unit"], TagUnits, "cm"), Positive(v["reach"], 6), Str(v["textStyle"], Standard), OneOf(v["textOrientation"], TagOrientations, "across"),
            Text("header"), Text("footer"), order, v["zeroLayers"] is JsonValue zv && zv.TryGetValue<bool>(out var zero) ? zero : null,
            Choice("leaders", BuildupLeaders), Choice("bullet", BuildupBullets),
            Lapin.Model.Json.Number(v["width"]) is { } w && double.IsFinite(w) && w > 0 ? Math.Clamp(w, 10, 1000) : null,
            Choice("leaderShape", LeaderShapes), Choice("underline", Underlines),
            Lapin.Model.Json.Number(v["extension"]) is { } ext && double.IsFinite(ext) && ext >= 0 ? Math.Min(ext, 100) : null,
            Text("symbol"), Text("prefix"), Text("suffix"),
            Choice("layout", MarkerLayouts) is "bubble" ? "bubble" : null, Text("above"), Text("below"), Text("centre"),
            Metres(v["lineLength"], 0.01, MaxMarkerReach), Metres(v["lineOffset"], -MaxMarkerReach, MaxMarkerReach), Metres(v["lineInside"], -MaxMarkerReach, MaxMarkerReach),
            Metres(v["bubbleSize"], 0, MaxMarkerReach), Metres(v["centreOffset"], -MaxMarkerReach, MaxMarkerReach), Metres(v["innerOffset"], -MaxMarkerReach, MaxMarkerReach),
            Lapin.Model.Json.Number(v["lineSpacing"]) is { } ls && double.IsFinite(ls) && ls > 0 ? Math.Round(Math.Clamp(ls, MinLineSpacing, MaxLineSpacing), 3) : null,
            Lapin.Model.Json.Number(v["areaDecimals"]) is { } ad && double.IsFinite(ad) ? (int)Math.Clamp(Math.Round(ad), 0, 3) : null,
            Choice("decimalSeparator", DecimalSeparators) is "comma" ? "comma" : null,
            ReadTagLines(v["lines"]), v["lineLayers"] is JsonValue llv && llv.TryGetValue<bool>(out var ll) && ll ? true : null);
    }

    /// <summary>A room stamp's line options as a file gives them: one per template line, null (or nothing set) for a line as it always was.</summary>
    static IReadOnlyList<TagLine?>? ReadTagLines(JsonNode? v)
    {
        if (v is not JsonArray arr || arr.Count == 0) return null;
        int? Scale(JsonNode? n) => Lapin.Model.Json.Number(n) is { } x && double.IsFinite(x) && x >= 1 ? (int)Math.Min(Math.Round(x), MaxViewScale) : null;
        var list = arr.Select(x =>
        {
            if (x is not JsonObject o) return null;
            var layer = o["layer"] is JsonValue lv && lv.TryGetValue<string>(out var l) && l.Trim().Length > 0 ? l.Trim() : null;
            var line = new TagLine(Scale(o["from"]), Scale(o["to"]), layer);
            return line == new TagLine() ? null : line;
        }).ToList();
        return list.Any(x => x != null) ? list : null;
    }

    /// <summary>
    /// A template's lines ("|" parts them) as written, before their fields are filled: a bar inside a field (a formula's format,
    /// <c>{= area | 0.0}</c>) is not a line's end. Blank lines kept, so a line's place matches its options'.
    /// </summary>
    public static IReadOnlyList<string> TemplateLines(string template)
    {
        var o = new List<string>();
        var (depth, start) = (0, 0);
        for (var i = 0; i < template.Length; i++)
        {
            var ch = template[i];
            if (ch == '{') depth++;
            else if (ch == '}' && depth > 0) depth--;
            else if (ch == '|' && depth == 0) { o.Add(template[start..i]); start = i + 1; }
        }
        o.Add(template[start..]);
        return o;
    }

    /// <summary>A room stamp's line spacing bounds (text heights) and its default, as stamps were drawn before report #215.</summary>
    public const double MinLineSpacing = 0.8, MaxLineSpacing = 4, DefaultLineSpacing = 1.5;
    /// <summary>The decimal marks a room stamp may write its measures with: a point (the default) or a comma.</summary>
    public static readonly string[] DecimalSeparators = ["point", "comma"];

    /// <summary>A bubble marker's length (model metres) within its bounds, to the tenth of a millimetre; null when not a number.</summary>
    static double? Metres(JsonNode? v, double min, double max) =>
        Lapin.Model.Json.Number(v) is { } n && double.IsFinite(n) ? Math.Round(Math.Clamp(n, min, max), 4) : null;

    /// <summary>A tag rule as a file or a command gives it: a class, a condition and a tag type, each not empty; null when it is not one.</summary>
    static TagRule? ReadTagRule(JsonObject v)
    {
        string Text(string key) => v[key] is JsonValue x && x.TryGetValue<string>(out var t) ? t.Trim() : "";
        var (cls, when, type) = (Text("class"), Text("when"), Text("tagType"));
        if (cls.Length == 0 || when.Length is 0 or > 2000 || type.Length == 0) return null;
        var id = Text("id") is { Length: > 0 } given ? given : $"rule-{cls}-{type}";
        return new TagRule(id, cls, when, type);
    }

    /// <summary>A tag's leader (decision 331): straight from its box, or an elbow whose shoulder runs along the text.</summary>
    public static readonly string[] LeaderShapes = ["straight", "elbow"];
    /// <summary>What an elbow leader's shoulder underlines: the text's first row, each row, the last, or none (it stops at the text's side).</summary>
    public static readonly string[] Underlines = ["first", "each", "last", "none"];

    /// <summary>A tag's shape: a box with a leader, a door's or window's marker across its wall in plan, or a room's stamp.</summary>
    public static readonly string[] TagShapes = ["box", "opening", "room", "buildup"];
    /// <summary>A build-up tag's order: exterior to interior (a wall; top to bottom on a floor or a roof), or the other way.</summary>
    public static readonly string[] BuildupOrders = ["out-in", "in-out"];
    /// <summary>A build-up tag's leaders: one to the element, or one per layer.</summary>
    public static readonly string[] BuildupLeaders = ["one", "per-layer"];
    /// <summary>What a build-up tag's lines start with: a bullet (•), a dash (–), their number, nothing.</summary>
    public static readonly string[] BuildupBullets = ["bullet", "dash", "number", "none"];
    /// <summary>The paper width (mm) a build-up tag's lines wrap at by default.</summary>
    public const double BuildupWidth = 80;

    /// <summary>
    /// The build-up tag a project starts with (docs/plan-buildup-tags.md), after the tester's: EXTERIOR, a line per layer
    /// (the material's description, its λ when it has one, the layer's thickness in mm), INTERIOR.
    /// </summary>
    public static readonly TagType DefaultBuildupTag = new("buildup", "Build-up (exterior → interior)", "{description}[, λ = {λ} W/mK]: {thickness} mm",
        ["IfcWall", "IfcSlab", "IfcRoof", "IfcCovering", "LapinRoomFinish"], "buildup", Unit: "mm", Header: "EXTERIOR", Footer: "INTERIOR",
        Order: "out-in", ZeroLayers: true, Leaders: "one", Bullet: "bullet", Width: BuildupWidth);
    /// <summary>
    /// A roof's tag (decision 3867): its pitch in the project's slope notation, its area on the slope and its type or
    /// build-up, a line each; its fields the architecture module's (RoofFields), the template the user's to edit. Declared before
    /// the presets and the defaults that list it.
    /// </summary>
    public static readonly TagType DefaultRoofTag = new("roof", "Roof (pitch, area, build-up)", "{roofPitch}|A = {roofArea}|{roofBuildup}", ["IfcRoof"]);
    /// <summary>
    /// How a door's or window's marker is laid (forum topic 205): "line", across the wall past both faces with its texts at the
    /// ends (as every marker was), or "bubble", a line out of the opening's middle to a bubble holding the mark, texts over and
    /// under the line, at its origin and at its interior end.
    /// </summary>
    public static readonly string[] MarkerLayouts = ["line", "bubble"];
    /// <summary>A bubble marker's line and bubble by default (model metres): the Polish drawings' 60 cm and 30 cm.</summary>
    public const double BubbleLine = 0.6, BubbleSize = 0.3;
    /// <summary>How far a bubble marker's lengths and offsets reach at most (model metres).</summary>
    public const double MaxMarkerReach = 10;

    /// <summary>
    /// Ready-made door and window markers after national conventions (forum topic 205), a project adds from Drafting standards →
    /// Tags (standards.addTagPreset) and changes as its own; never in a new project's list, so a project starts as before (the roof tag
    /// alone is in both: a project that saved its tag types before it existed adds it here).
    /// <list type="bullet">
    /// <item>Polish door: a line from the frame's middle 60 cm out to a 30 cm bubble with the mark, the clear width over the line
    /// and the clear height under it, the fire rating (when the door has one) at the frame's middle;</item>
    /// <item>Polish window: the same line, run inside to 10 cm past the wall's interior face, the wall opening's width over and
    /// height under it, the sill over the finished floor at the line's interior end;</item>
    /// <item>Czech door: the classic marker, its mark outside and the clear size in mm inside (800/1970).</item>
    /// </list>
    /// </summary>
    public static readonly IReadOnlyList<TagType> TagTypePresets =
    [
        new("door-pl", "Door marker (Polish: bubble, clear opening)", "{mark}", ["IfcDoor"], "opening", "", "cm", TextOrientation: "across",
            Layout: "bubble", Above: "{clearWidth}", Below: "{clearHeight}", Centre: "{FireRating}", LineLength: BubbleLine, LineOffset: 0, BubbleSize: BubbleSize, CentreOffset: 0),
        new("window-pl", "Window marker (Polish: bubble, wall opening, sill)", "{mark}", ["IfcWindow"], "opening", "{sillFinished}", "cm", TextOrientation: "across",
            Layout: "bubble", Above: "{openingWidth}", Below: "{openingHeight}", LineLength: BubbleLine, LineOffset: 0, LineInside: 0.1, BubbleSize: BubbleSize, InnerOffset: 0),
        new("door-cz", "Door marker (Czech: clear opening 800/1970)", "{mark}", ["IfcDoor"], "opening", "{clearWidth}/{clearHeight}", "mm"),
        // A project whose tag types were saved before the roof tag existed adds it from here (decision 3867).
        DefaultRoofTag,
    ];

    /// <summary>How a marker's texts lie to its line: across it (along the wall), or along it.</summary>
    public static readonly string[] TagOrientations = ["across", "along"];
    /// <summary>The unit a tag writes sizes in.</summary>
    public static readonly string[] TagUnits = ["mm", "cm", "dm", "m", "ft-in", "in", "project"];

    /// <summary>A room's stamp in plan (shape "room"): its name, number and net area, one line each; what a project without a room tag type uses.</summary>
    public static readonly TagType DefaultRoomTag = new("room", "Room stamp", "{name}|{number}|{area}", ["IfcSpace"], "room");

    /// <summary>A stair's tag: its risers and riser, its tread, its width, a line each (the plan's stair label, report #218).</summary>
    public static readonly TagType DefaultStairTag = new("stair", "Stair", "Risers {stairRisers} × {stairRiserHeight}|Tread {stairTread}|Width {stairWidth}", ["IfcStair"]);

    /// <summary>
    /// The tag types a project starts with: a door's and a window's marker,
    /// the mark at the exterior end, width/height (and a window's sill
    /// height) at the interior end, in centimetres; a room's stamp; boxes for
    /// the fire and acoustic ratings and the thermal transmittance; a stair's tag.
    /// </summary>
    public static readonly IReadOnlyList<TagType> DefaultTagTypes =
    [
        new("door", "Door marker", "{mark}", ["IfcDoor"], "opening", "{width}/{height}"),
        new("window", "Window marker", "{mark}", ["IfcWindow"], "opening", "{width}/{height}|sill {sill}"),
        DefaultRoomTag,
        // Boxes any element can take (report #64): a parameter read by its name, the user's own ("Fire rating") or a standard set's.
        new("fire", "Fire rating", "{FireRating}", []),
        new("acoustic", "Acoustic rating", "{AcousticRating}", []),
        new("thermal", "Thermal transmittance", "U = {ThermalTransmittance}", []),
        DefaultBuildupTag,
        // A stair's tag (in-app report #218): by default what the plan's stair label always wrote, its fields the stair's own numbers
        // (the architecture module's StairFields); edited, the plan's label follows it.
        DefaultStairTag,
        // A roof's tag (decision 3867): new roof tags take it; tags placed before keep what they wrote (their type is stored).
        DefaultRoofTag,
    ];

    /// <summary>
    /// A tag's type: the one it names, else the first that tags its element's class (a build-up tag only when named: a
    /// wall tagged by its mark stays so); null when none does.
    /// </summary>
    public static TagType? TagTypeOf(StyleBook b, string? id, string? ifcClass = null) =>
        (id != null ? b.TagTypes.FirstOrDefault(t => t.Id == id) : null)
        ?? (ifcClass != null && id == null ? b.TagTypes.FirstOrDefault(t => t.Classes.Contains(ifcClass) && t.Shape != "buildup") : null);

    static DraftLayer ReadLayer(JsonObject v) => ReadLayer(v, LineTypes);

    /// <summary>A drafting layer as a file or a command gives it, tolerantly, its line type one of <paramref name="lineTypes"/> (else none: continuous).</summary>
    public static DraftLayer ReadLayer(JsonObject v, string[] lineTypes) => new(
        Str(v["id"], "0"), Str(v["name"], Str(v["id"], "0")), Color(v["color"]) ?? Layer0.Color, v["visible"] is not JsonValue vv || !vv.TryGetValue<bool>(out var vis) || vis,
        True(v["locked"]), v["group"] is JsonValue g && g.TryGetValue<string>(out var gs) && gs.Length > 0 ? gs : null,
        Num(v["lineWeight"], -1) is var w && w > 0 ? w : null, OneOf(v["lineType"], lineTypes, "") is { Length: > 0 } lt ? lt : null);

    /// <summary>A line type of the project's: a name, dashes on paper (mm, two at least, each above 0 and under 100); null when it is not one.</summary>
    public static LineTypeDef? ReadLineType(JsonObject v)
    {
        var name = v["name"] is JsonValue nv && nv.TryGetValue<string>(out var n) ? n.Trim() : "";
        if (name.Length is 0 or > 64 || LineTypes.Contains(name, StringComparer.OrdinalIgnoreCase) || LineStyles.Patterns.Contains(name, StringComparer.OrdinalIgnoreCase)) return null;
        var elements = ReadLineElements(v["elements"]);
        if (v["dashes"] is not JsonArray da) { if (elements == null) return null; da = []; }
        var dashes = da.Select(x => Lapin.Model.Json.Number(x) ?? double.NaN).ToArray();
        // A complex line type may have no dashes (solid, or none under a run); one of dashes alone has two at least.
        var sizing = SizingOf(v["sizing"]);
        var most = MaxDash(sizing);
        if (!(elements != null && dashes.Length == 0) && (dashes.Length < 2 || dashes.Length > 24 || dashes.Any(x => !(x > 0 && x < most)))) return null;
        var repeat = Lapin.Model.Json.Number(v["repeat"]) is { } rp && double.IsFinite(rp) && rp > 0 ? Math.Clamp(rp, 0.5, LineElement.MaxLength) : (double?)null;
        return new(name, name, [.. dashes.Select(x => Math.Round(x, 4))], v["description"] is JsonValue dv && dv.TryGetValue<string>(out var ds) && ds.Trim().Length > 0 ? ds.Trim() : null)
            { Elements = elements, Repeat = elements != null ? repeat : null, Sizing = sizing };
    }

    /// <summary>A complex line type's elements as given (each read tolerantly, an unreadable one dropped, twelve at most); null when none is left.</summary>
    public static IReadOnlyList<LineElement>? ReadLineElements(JsonNode? n) =>
        n is JsonArray a && a.Select(LineElement.Read).OfType<LineElement>().Take(LineElement.MaxElements).ToList() is { Count: > 0 } list ? list : null;

    /// <summary>The longest dash or gap a line type takes (exclusive): 100 mm on paper, 10 m on the model.</summary>
    public static double MaxDash(string? sizing) => sizing == LineTypeDef.Model ? 10_000 : 100;

    /// <summary>A line type's sizing as given: <see cref="LineTypeDef.Model"/>, else null (paper).</summary>
    public static string? SizingOf(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s == LineTypeDef.Model ? LineTypeDef.Model : null;

    /// <summary>A line type as the project keeps it: {id, name, dashes, description?, elements?, repeat?, sizing?}.</summary>
    public static JsonObject LineTypeJson(LineTypeDef l)
    {
        var o = new JsonObject { ["id"] = l.Name, ["name"] = l.Name, ["dashes"] = new JsonArray(l.Dashes.Select(d => (JsonNode)d).ToArray()) };
        if (l.Description != null) o["description"] = l.Description;
        if (l.HasElements()) o["elements"] = new JsonArray([.. l.Elements!.Select(e => (JsonNode)e.ToJson())]);
        if (l.HasElements() && l.Repeat is { } r) o["repeat"] = r;
        if (l.Sizing == LineTypeDef.Model) o["sizing"] = LineTypeDef.Model;
        return o;
    }

    /// <summary>Every line type name a layer, an axis or an object style may name: Lapin's and the project's.</summary>
    public static string[] LineTypeNames(StyleBook? b) => [.. LineTypes, .. LineStyles.Patterns.Where(p => !LineTypes.Contains(p)), .. LinePatterns.Builtin.Select(l => l.Name).Where(n => !(b?.LineTypes ?? []).Any(l => string.Equals(l.Name, n, StringComparison.OrdinalIgnoreCase))), .. (b?.LineTypes ?? []).Select(l => l.Name)];

    /// <summary>A line type's dashes on paper (mm): the project's of that name, else Lapin's; continuous or unknown: none.</summary>
    public static double[] DashOf(StyleBook? b, string? lineType) => Dashes.Of(lineType, b?.LineTypes);

    static List<T> WithStandard<T>(List<T> list, T standard, Func<T, string> id, string key = Standard) =>
        list.Any(s => id(s) == key) ? list : [standard, .. list];

    /// <summary>The standards from a project's JSON, tolerantly: a malformed field falls back to the Standard style's, an unreadable entry is dropped, the Standard entries are always there.</summary>
    public static StyleBook Read(JsonNode? raw) => FrameLines.With(ReadBook(raw), raw as JsonObject) with
    {
        DateFormat = DrawingDates.Of(raw?["dateFormat"]),
        DateUpper = DrawingDates.UpperOf(raw?["dateUpper"]),
        FloorSlopeMarks = FloorSlopeMarksOf(raw?["floorSlopeMarks"]),
        SlopeNotation = Lapin.Drawing.SlopeNotation.Of((string?)(raw?["slopeNotation"] as JsonValue)),
        SlopeInput = Lapin.Drawing.SlopeNotation.InputOf((string?)(raw?["slopeInput"] as JsonValue)),
        DrawingLang = DrawingLanguage.Known((string?)(raw?["drawingLang"] as JsonValue)),
        ClearHeightLessThreshold = ClearHeightLessThresholdOf(raw?["clearHeightLessThreshold"]),
        MaterialKeyFormat = raw?["materialKeyFormat"] is JsonValue kf && kf.TryGetValue<string>(out var kfs) && kfs.Trim() is { Length: > 0 and <= 24 } kft && kft.Contains("{n", StringComparison.Ordinal) ? kft : null,
        SpotMarkFinish = SpotMarkOf(raw?["spotMarkFinish"]),
        SpotMarkStructure = SpotMarkOf(raw?["spotMarkStructure"]),
        AreaUnit = OneOfOrNull(raw?["areaUnit"], ProjectQuantities.AreaUnits),
        VolumeUnit = OneOfOrNull(raw?["volumeUnit"], ProjectQuantities.VolumeUnits),
        SectionHeads = OneOfOrNull(raw?["sectionHeads"], SectionHeadChoices),
        SectionLine = OneOfOrNull(raw?["sectionLine"], SectionLineChoices),
        SectionLineEnds = MarkValue(raw?["sectionLineEnds"], MinSectionLineEnds, MaxSectionLineEnds),
    };

    /// <summary>A string that is one of <paramref name="choices"/>, else null.</summary>
    public static string? OneOfOrNull(JsonNode? n, string[] choices) => n is JsonValue v && v.TryGetValue<string>(out var s) && choices.Contains(s) ? s : null;

    /// <summary>A scale as the project writes it (<see cref="ScaleNotation.Text"/>): 1:50; 1/4" = 1'-0" in an imperial project.</summary>
    public static string ScaleText(StyleBook b, double scale) => ScaleNotation.Text(scale, b.Units);

    /// <summary>A spot level's drawn marks of Lapin's own (decision 1123): an open triangle (the default), a filled one, one half black.</summary>
    public static readonly string[] SpotMarkStyles = ["open", "filled", "half"];

    /// <summary>A spot level's mark as stored: one of <see cref="SpotMarkStyles"/> or a symbol's id (checked against the model where it is drawn); null: none given.</summary>
    public static string? SpotMarkOf(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim() is { Length: > 0 and <= 200 } t ? t : null;

    /// <summary>The clear-height option as stored: false when it says the threshold stays in, else null (the default, the threshold off).</summary>
    public static bool? ClearHeightLessThresholdOf(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && !b ? false : null;

    /// <summary>Floors' slope marks drawn at 1:50 and larger unless the standards say otherwise.</summary>
    public const int DefaultFloorSlopeMarks = 50;

    /// <summary>A scale's denominator floors' slope marks may be drawn down to (1 to 100000), or null.</summary>
    public static int? FloorSlopeMarksOf(JsonNode? n) =>
        n is JsonValue v && v.GetValueKind() == JsonValueKind.Number && double.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
        && double.IsFinite(d) && d >= 1 && d <= 100000 ? (int)Math.Round(d) : null;

    static StyleBook ReadBook(JsonNode? raw)
    {
        var o = raw as JsonObject ?? [];
        IEnumerable<JsonObject> List(string key) => o[key] is JsonArray a ? a.OfType<JsonObject>() : [];
        // The project's own line types first: its layers and axes may name them.
        var own = List("lineTypes").Select(ReadLineType).OfType<LineTypeDef>().GroupBy(l => l.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.Last()).ToList();
        string[] names = [.. LineTypes, .. LineStyles.Patterns.Where(p => !LineTypes.Contains(p)), .. LinePatterns.Builtin.Select(l => l.Name), .. own.Select(l => l.Name)];
        var axes = WithStandard(List("axisStyles").Select(v => ReadAxis(v, names)).ToList(), DefaultAxis, a => a.Id);
        var def = o["defaultAxisStyle"] is JsonValue dv && dv.TryGetValue<string>(out var ds) && axes.Any(a => a.Id == ds) ? ds : Standard;
        return new StyleBook(
            WithStandard(List("textStyles").Select(ReadText).ToList(), DefaultText, t => t.Id),
            WithStandard(List("dimStyles").Select(v => ReadDim(v, names)).ToList(), DefaultDim, d => d.Id),
            axes, def,
            o["tagTypes"] is JsonArray ? List("tagTypes").Select(ReadTag).OfType<TagType>().ToList() : [.. DefaultTagTypes],
            WithStandard(List("layers").Select(v => ReadLayer(v, names)).ToList(), Layer0, l => l.Id, "0"),
            List("layerGroups").Where(g => g["id"] is JsonValue).Select(g => new LayerGroup(Str(g["id"], ""), Str(g["name"], "Group"), g["visible"] is not JsonValue gv || !gv.TryGetValue<bool>(out var b) || b, True(g["locked"]))).Where(g => g.Id.Length > 0).ToList(),
            OneOf(o["lineCap"], LineCaps, "round"), OneOf(o["units"], ProjectUnits, "mm"),
            MarkValue(o["sectionMarkSize"] ?? o["markSize"], MinMarkSize, MaxMarkSize), MarkValue(o["sectionMarkText"] ?? o["markText"], MinMarkText, MaxMarkText),
            MarkValue(o["elevationMarkSize"] ?? o["markSize"], MinMarkSize, MaxMarkSize), MarkValue(o["elevationMarkText"] ?? o["markText"], MinMarkText, MaxMarkText),
            Lapin.Drawing.AreaRounding.Read(Lapin.Model.Json.Number(o["areaRounding"])),
            ViewScales(o["scales"]), ViewScale(o["planScale"]), ViewScale(o["sectionScale"]), ViewScale(o["elevationScale"]),
            own.Count > 0 ? own : null, True(o["suppressZeros"]),
            LevelDecimalsOf(o["levelDecimals"]) ?? DefaultLevelDecimals, OneOf(o["levelZeros"], ZeroChoices, "project"),
            o["dimAutoText"] is not JsonValue av || !av.TryGetValue<bool>(out var autoText) || autoText, TextLeaderOf(o["dimTextLeader"]) ?? DefaultTextLeader,
            List("tagRules").Select(ReadTagRule).OfType<TagRule>().DistinctBy(r => r.Id).ToList() is { Count: > 0 } rules ? rules : null,
            List("tableStyles").Select(ReadTableStyle).OfType<TableStyleDef>().DistinctBy(t => t.Id).ToList() is { Count: > 0 } tables ? tables : null);
    }

    /// <summary>The longest table style's JSON kept (characters): a table of the drafting module's bounds.</summary>
    public const int MaxTableStyle = 2_000_000;

    /// <summary>A table style as a file or a command gives it: an id, a name and a table (its rows and columns); null when it is not one.</summary>
    static TableStyleDef? ReadTableStyle(JsonObject v)
    {
        string Text(string key) => v[key] is JsonValue x && x.TryGetValue<string>(out var t) ? t.Trim() : "";
        if (v["table"] is not JsonObject table || table["rows"] is not JsonArray { Count: > 0 } || table["cols"] is not JsonArray { Count: > 0 }) return null;
        var name = Text("name");
        if (name.Length is 0 or > 80 || table.ToJsonString().Length > MaxTableStyle) return null;
        var id = Text("id") is { Length: > 0 } given ? given : "table-" + name;
        return new TableStyleDef(id, name, (JsonObject)table.DeepClone(), True(v["cells"]));
    }

    public static JsonObject ToJson(StyleBook b) => (JsonObject)JsonSerializer.SerializeToNode(b, DrawingJson.Default.StyleBook)!;

    // ------------------------------------------------------------ resolving

    // A style by its id, else by its name as typed (forum topic 148: a name typed in a text's properties found nothing), else the standard one.
    public static TextStyle TextOf(StyleBook b, string? id) => b.TextStyles.FirstOrDefault(s => s.Id == id) ?? b.TextStyles.FirstOrDefault(s => Named(s.Name, id)) ?? b.TextStyles.FirstOrDefault(s => s.Id == Standard) ?? DefaultText;
    public static DimStyle DimOf(StyleBook b, string? id) => b.DimStyles.FirstOrDefault(s => s.Id == id) ?? b.DimStyles.FirstOrDefault(s => Named(s.Name, id)) ?? b.DimStyles.FirstOrDefault(s => s.Id == Standard) ?? DefaultDim;
    static bool Named(string name, string? typed) => typed is { Length: > 0 } t && string.Equals(name.Trim(), t.Trim(), StringComparison.OrdinalIgnoreCase);
    public static AxisStyle AxisOf(StyleBook b, string? id) => b.AxisStyles.FirstOrDefault(s => s.Id == id) ?? b.AxisStyles.FirstOrDefault(s => s.Id == Standard) ?? DefaultAxis;

    /// <summary>A record with the overrides in <paramref name="p"/> (<c>o.field</c>) applied, each only when its type fits.</summary>
    static T Overridden<T>(T style, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> info, JsonObject p, string[] fields) where T : class
    {
        var o = (JsonObject)JsonSerializer.SerializeToNode(style, info)!;
        foreach (var f in fields)
        {
            if (p["o." + f] is not JsonValue v) continue;
            var cur = o[f] as JsonValue;
            var fits = cur == null
                || (cur.GetValueKind() == JsonValueKind.Number && v.GetValueKind() == JsonValueKind.Number)
                || (cur.GetValueKind() is JsonValueKind.True or JsonValueKind.False && v.GetValueKind() is JsonValueKind.True or JsonValueKind.False)
                || v.GetValueKind() == JsonValueKind.String;
            if (fits) o[f] = v.DeepClone();
        }
        return o.Deserialize(info)!;
    }

    /// <summary>The text style an annotation is drawn with: its own (or its axis or dimension style's), then its overrides.</summary>
    public static TextStyle ResolveText(StyleBook b, JsonObject p)
    {
        var baseStyle = p["textStyle"] is JsonValue t ? TextOf(b, (string?)t)
            : p["axisStyle"] is JsonValue a ? TextOf(b, AxisOf(b, (string?)a).TextStyle)
            : TextOf(b, DimOf(b, (string?)p["dimStyle"]).TextStyle);
        return Overridden(baseStyle, DrawingJson.Default.TextStyle, p, TextOverrides);
    }

    /// <summary>A dimension's style with its overrides, "project" units and trailing zeros made the project's.</summary>
    public static DimStyle ResolveDim(StyleBook b, JsonObject p)
    {
        var s = Overridden(DimOf(b, (string?)p["dimStyle"]), DrawingJson.Default.DimStyle, p, DimOverrides);
        if (s.Unit == "project") s = s with { Unit = b.Units };
        if (s.Zeros is not ("keep" or "suppress")) s = s with { Zeros = b.SuppressZeros ? "suppress" : "keep" };
        if (s.AutoText is not ("on" or "off")) s = s with { AutoText = b.DimAutoText ? "on" : "off" };
        if (s.TextLeader is not { } leader || !(leader >= 0)) s = s with { TextLeader = b.DimTextLeader };
        // A dimension's own suppression (issue #66) over its style's, "none" too; a fixed length of 0 or below: from the gap.
        if (s.ExtSuppress is not ("first" or "second" or "both")) s = s with { ExtSuppress = null };
        if (s.ExtFixed is not > 0) s = s with { ExtFixed = null };
        if (s.ArrowFit is not "auto") s = s with { ArrowFit = "inside" };
        // German-style values (forum topic 625): a dimension's own "normal", "point" or false clears its style's choice.
        if (s.Millimetres is not "superscript") s = s with { Millimetres = null };
        if (s.CmBelowOne is not true) s = s with { CmBelowOne = null };
        if (s.DecimalSeparator is not "comma") s = s with { DecimalSeparator = null };
        // A dimension's own 0 clears its style's rounding (forum topic 633).
        if (s.Rounding is not > 0) s = s with { Rounding = null };
        return s;
    }

    /// <summary>
    /// The colour a dimension's values are written in (forum topic 173, decision 732), with <paramref name="dim"/> and
    /// <paramref name="text"/> resolved from <paramref name="p"/>: the dimension's own colour when it has one (o.color), else its
    /// style's text colour, else its text style's colour, else its style's colour; null: black.
    /// </summary>
    public static string? DimTextColor(JsonObject p, DimStyle dim, TextStyle text) =>
        p["o.color"] is JsonValue ? dim.Color : dim.TextColor ?? text.Color ?? dim.Color;

    public static AxisStyle ResolveAxis(StyleBook b, JsonObject p)
    {
        var s = Overridden(AxisOf(b, (string?)p["axisStyle"]), DrawingJson.Default.AxisStyle, p, AxisOverrides);
        return p["o.lineColor"] is JsonValue c && c.TryGetValue<string>(out var color) ? s with { Color = color } : s;
    }

    /// <summary>The decimals a unit is usually written with: none in millimetres, one in centimetres and decimetres, two in metres; 1/16" in imperial.</summary>
    public static int UsualPrecision(string unit) => unit switch { "mm" => 0, "cm" or "dm" => 1, _ => 2 };

    /// <summary>
    /// A length (metres) in a dimension style's unit and precision (below 0: the unit's usual); with
    /// <paramref name="suppressZeros"/> (forum #81) its trailing zeros dropped, and the point with them (2.500 → 2.5, 3.000 → 3).
    /// Feet and inches carry fractions, which have no trailing zeros.
    /// </summary>
    public static string FormatDimension(double metres, string unit, int precision, bool suppressZeros = false)
    {
        if (precision < 0) precision = UsualPrecision(unit);
        if (unit is "ft-in" or "in") return FormatImperial(metres, unit == "ft-in", precision);
        var factor = unit switch { "mm" => 1000, "cm" => 100, "dm" => 10, _ => 1 };
        var text = FormatFixed(metres * factor, precision);
        return suppressZeros ? TrimZeros(text) : text;
    }

    /// <summary>
    /// A length (metres) as a resolved dimension style writes it: with its millimetre raised when it asks (forum topic 625,
    /// <see cref="FormatRaised"/>), else in its unit, decimals and trailing zeros (<see cref="FormatDimension(double, string, int, bool)"/>),
    /// its decimal point a comma when it asks (metric units only: feet and inches have none).
    /// </summary>
    public static string FormatDimension(double metres, DimStyle style)
    {
        metres = Rounded(metres, style);
        if (style.RaisesMillimetres) return FormatRaised(metres, style.CmBelowOne == true, style.DecimalMark);
        var text = FormatDimension(metres, style.Unit, style.Precision, style.SuppressesZeros);
        return style.DecimalSeparator == "comma" && !IsImperial(style.Unit) ? text.Replace('.', ',') : text;
    }

    /// <summary>
    /// A length (metres) rounded to its style's step (forum topic 633, as Revit's rounding increment): to the nearest
    /// <see cref="DimStyle.Rounding"/> of the style's unit (inches in feet and inches; 5 in millimetres: 1234 → 1235, 1232 → 1230),
    /// a half up; what is written only, the measure itself untouched. No step: as measured.
    /// </summary>
    public static double Rounded(double metres, DimStyle style)
    {
        if (style.Rounding is not > 0 || style.Unit == "project") return metres;
        var unit = style.Unit switch { "mm" => 0.001, "cm" => 0.01, "dm" => 0.1, "ft-in" or "in" => 0.0254, _ => 1 };
        var step = style.Rounding.Value * unit;
        var n = RoundHalfUp(Math.Abs(metres) / step);
        return Math.Sign(metres) * n * step;
    }

    /// <summary>
    /// A length (metres) in metres with two decimals and its millimetre raised, as German drawings write it (forum topic 625):
    /// rounded once to whole millimetres (a half up), then split, so the digits before the raised one are never rounded on their
    /// own (2.135 → 2,13⁵, 2.1357 → 2,13⁶, 2.1996 → 2,20); no raised digit when the millimetre is 0 (2.250 → 2,25, 1.000 → 1,00).
    /// With <paramref name="cmBelowOne"/> a length under a metre (once rounded) in whole centimetres with its raised millimetre
    /// (0.885 → 88⁵, 0.250 → 25, 0.005 → 0⁵). Negative values keep their minus (−2.135 → -2,13⁵). The raised digit is a Unicode
    /// superscript (⁵), which drawings write as a raised digit (<see cref="RaisedDigits"/>).
    /// </summary>
    public static string FormatRaised(double metres, bool cmBelowOne, string mark = ".")
    {
        var mm = (long)RoundHalfUp(Math.Abs(metres) * 1000);
        var sign = metres < 0 && mm > 0 ? "-" : "";
        var head = cmBelowOne && mm < 1000
            ? (mm / 10).ToString(CultureInfo.InvariantCulture)
            : (mm / 1000).ToString(CultureInfo.InvariantCulture) + mark + (mm % 1000 / 10).ToString("00", CultureInfo.InvariantCulture);
        return sign + head + (mm % 10 is var d and > 0 ? RaisedDigits.Of((int)d) : "");
    }

    /// <summary>
    /// The nearest whole number to <paramref name="x"/>, a half rounded away from zero (2.5 → 3, −2.5 → −3), after its
    /// floating-point noise is dropped: <paramref name="x"/> is first snapped to a ten-thousandth, so 28.499999999999996
    /// (0.285 m in hundredths of a metre) and 28.50000001 both round to 29 (issue #180, decision 996). Never −0.
    /// </summary>
    public static double RoundHalfUp(double x)
    {
        if (!double.IsFinite(x)) return x;
        var a = Math.Abs(x);
        if (a < 1e11) a = Math.Round(a * 1e4) / 1e4;
        var n = Math.Floor(a + 0.5);
        return n == 0 ? 0 : Math.CopySign(n, x);
    }

    /// <summary><paramref name="value"/> to <paramref name="decimals"/> (0–6), a half up on the shown digit, its noise below it dropped first (<see cref="RoundHalfUp(double)"/>).</summary>
    public static double RoundHalfUp(double value, int decimals)
    {
        var scale = Math.Pow(10, Math.Clamp(decimals, 0, 6));
        return RoundHalfUp(value * scale) / scale;
    }

    /// <summary>
    /// A number written with <paramref name="decimals"/> (0–6) as every dimension, level, angle and slope is (issue #180,
    /// decision 996): rounded half up on the written digit (<see cref="RoundHalfUp(double, int)"/>), never "-0.00". Equal
    /// lengths write alike whichever way and wherever they were measured.
    /// </summary>
    public static string FormatFixed(double value, int decimals)
    {
        decimals = Math.Clamp(decimals, 0, 6);
        return RoundHalfUp(value, decimals).ToString("F" + decimals, CultureInfo.InvariantCulture);
    }

    /// <summary>A number's trailing zeros after its point dropped, and the point when nothing is left after it (2.500 → 2.5, 3.000 → 3, 120 stays); "-0" is "0".</summary>
    public static string TrimZeros(string text)
    {
        if (!text.Contains('.')) return text;
        var t = text.TrimEnd('0').TrimEnd('.');
        return t is "-0" or "-" or "" ? "0" : t;
    }

    /// <summary>
    /// Feet and inches (12'-3 1/2") or inches (147 1/2"), the inch in fractions
    /// to the nearest 1/4, 1/8, 1/16… (precision 0, 1, 2…; 2 is the usual 1/16).
    /// </summary>
    public static string FormatImperial(double metres, bool feet, int precision)
    {
        var denominator = 1 << Math.Clamp(precision + 2, 0, 6);
        var totalInches = Math.Abs(metres) / 0.0254;
        var sixteenths = (long)RoundHalfUp(totalInches * denominator);
        var whole = sixteenths / denominator;
        var num = sixteenths % denominator;
        var den = denominator;
        while (num > 0 && num % 2 == 0) { num /= 2; den /= 2; }
        var sign = metres < 0 ? "-" : "";
        // Inches with their fraction: 3 1/2", 1/32", 0".
        string Inches(long inch) => inch == 0 && num > 0 ? $"{num}/{den}\"" : num > 0 ? $"{inch} {num}/{den}\"" : $"{inch}\"";
        if (!feet) return sign + Inches(whole);
        var ft = whole / 12;
        return ft > 0 ? $"{sign}{ft}'-{Inches(whole % 12)}" : sign + Inches(whole);
    }

    /// <summary>The decimals a level is written with unless the project says otherwise (+3.00), and the most it may ask for.</summary>
    public const int DefaultLevelDecimals = 2, MaxLevelDecimals = 4;

    /// <summary>A level's decimals as stored or asked: a whole number 0–4; null when it is not one.</summary>
    public static int? LevelDecimalsOf(JsonNode? v) =>
        Lapin.Model.Json.Number(v) is { } d && double.IsFinite(d) && Math.Abs(d - Math.Round(d)) < 1e-9 && d >= 0 && d <= MaxLevelDecimals ? (int)Math.Round(d) : null;

    /// <summary>Whether the project's levels drop their trailing zeros: their own choice, else the project's dimensions'.</summary>
    public static bool SuppressesLevelZeros(StyleBook b) => b.LevelZeros switch { "keep" => false, "suppress" => true, _ => b.SuppressZeros };

    /// <summary>A level as drawings write it: ±0.00, +3.06, −3.98 (metres, two decimals, a true minus).</summary>
    public static string FormatLevel(double z) => FormatLevel(z, DefaultLevelDecimals, false);

    /// <summary>
    /// A level in metres with <paramref name="decimals"/> (0–4) and, with <paramref name="suppressZeros"/>, its trailing zeros
    /// dropped (+3.150 → +3.15, +3.000 → +3, ±0.000 → ±0); signed with a true minus (−0.15). One that rounds to nothing is
    /// ±0.00, or +0.00 with <paramref name="plusAtZero"/> (as the level marks across sections and elevations have written it).
    /// </summary>
    public static string FormatLevel(double z, int decimals, bool suppressZeros, bool plusAtZero = false)
    {
        decimals = Math.Clamp(decimals, 0, MaxLevelDecimals);
        var text = FormatFixed(Math.Abs(z), decimals);
        if (suppressZeros) text = TrimZeros(text);
        var zero = text.All(ch => ch is '0' or '.');
        return (zero ? (plusAtZero ? "+" : "±") : z > 0 ? "+" : "\u2212") + text;
    }

    /// <summary>A level as the project's standards write it: in an imperial project in feet and inches or inches; else in metres with the project's level decimals and trailing zeros.</summary>
    public static string FormatLevel(double z, StyleBook b, bool plusAtZero = false) =>
        IsImperial(b.Units) ? FormatLevel(z, b.Units) : FormatLevel(z, b.LevelDecimals, SuppressesLevelZeros(b), plusAtZero);

    /// <summary>Whether a unit is feet and inches or inches.</summary>
    public static bool IsImperial(string unit) => unit is "ft-in" or "in";

    /// <summary>
    /// A level in the project's units (report #68): metric projects write levels in metres as drawings do (±0.00, +3.06);
    /// imperial ones in feet and inches or inches, to 1/16" (±0", +9'-10 1/8", −1'-3 3/4").
    /// </summary>
    public static string FormatLevel(double z, string units)
    {
        if (!IsImperial(units)) return FormatLevel(z);
        var text = FormatImperial(Math.Abs(z), units == "ft-in", 2);
        return text is "0\"" ? "±0\"" : (z > 0 ? "+" : "\u2212") + text;
    }

    /// <summary>Text reads left to right, and bottom to top when it runs vertically: a screen angle (°, y down) folded into [−90°, 90°).</summary>
    public static double ReadableDeg(double deg)
    {
        var d = ((deg % 360) + 540) % 360 - 180;
        if (d >= 90 - 1e-6) d -= 180;
        else if (d < -90 - 1e-6) d += 180;
        return d + 0.0;
    }

    /// <summary>
    /// Text in a drawing (y up, angles anticlockwise, as <c>PenText</c> holds them) reads left to right, and bottom to top
    /// when it runs vertically, from the right of the drawing (ISO 129-1): an angle folded into (−90°, 90°], a vertical one
    /// (within 1e-6°) +90° whichever way its line was drawn (decision 1565).
    /// </summary>
    public static double ReadableUpDeg(double deg) => -ReadableDeg(-deg) + 0.0;

    /// <summary>A line type's dashes on paper (mm); continuous: none.</summary>
    public static double[] DashOf(string? lineType) => Dashes.Of(lineType);

    /// <summary>Whether a layer shows: its own switch, its group's, then the view's and the sheet viewport's.</summary>
    public static bool LayerShows(DraftLayer layer, IEnumerable<LayerGroup> groups, IEnumerable<string>? viewHides = null, IEnumerable<string>? viewportHides = null)
    {
        if (!layer.Visible) return false;
        if (layer.Group != null && groups.FirstOrDefault(g => g.Id == layer.Group) is { Visible: false }) return false;
        if (viewHides?.Contains(layer.Id) == true) return false;
        return viewportHides?.Contains(layer.Id) != true;
    }
}

/// <summary>The drafting standards' JSON contracts, generated at build time (web names, nulls left out), so a trimmed engine writes them as the desktop does.</summary>
[System.Text.Json.Serialization.JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[System.Text.Json.Serialization.JsonSerializable(typeof(StyleBook))]
[System.Text.Json.Serialization.JsonSerializable(typeof(TextStyle))]
[System.Text.Json.Serialization.JsonSerializable(typeof(DimStyle))]
[System.Text.Json.Serialization.JsonSerializable(typeof(AxisStyle))]
[System.Text.Json.Serialization.JsonSerializable(typeof(DraftLayer))]
[System.Text.Json.Serialization.JsonSerializable(typeof(TagType))]
public partial class DrawingJson : System.Text.Json.Serialization.JsonSerializerContext;
