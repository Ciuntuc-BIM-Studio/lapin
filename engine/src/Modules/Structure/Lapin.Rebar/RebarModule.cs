using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drawing.Views;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// The project's rebar drawing settings (<c>rebarSettings</c>): colours by diameter, the text and balloon sizes (paper mm), the steel,
/// segment lengths written on the bars, the cover, the labels' styles by kind of group (partial, over <see cref="LabelStyle.Default"/>),
/// the stock length a bar is delivered in (12 m, or 6 m) and the lap a split bar overlaps by (null: 50Ø; decision 227), and how
/// marks are written: a pattern and a prefix by shape group (decision 729, <see cref="RebarMarks"/>).
/// </summary>
public sealed record RebarSettings(bool ColorByDiameter = true, double TextHeight = 2.5, double Balloon = 7.5, string Steel = RebarShapes.DefaultSteel, bool SegmentLengths = false, double Cover = 0.025,
    IReadOnlyDictionary<string, JsonObject>? Labels = null, double StockLength = 12, double? LapLength = null, string MarkPattern = RebarMarks.DefaultPattern,
    IReadOnlyDictionary<string, string>? MarkPrefixes = null)
{
    public IReadOnlyDictionary<string, string> MarkPrefixes { get; init; } = MarkPrefixes ?? new Dictionary<string, string>();

    public const string Key = "rebarSettings";
    public const double DefaultStock = 12;
    /// <summary>The lap a bar overlaps by when the project names none: 50Ø.</summary>
    public const double LapDiameters = 50;

    public IReadOnlyDictionary<string, JsonObject> Labels { get; init; } = Labels ?? new Dictionary<string, JsonObject>();

    /// <summary>Which bars a distribution, a rebar set and a free bar set show by default (decision 3480, <see cref="RebarDisplay.Kinds"/>): a display by kind.</summary>
    public IReadOnlyDictionary<string, JsonObject> Display { get; init; } = new Dictionary<string, JsonObject>();

    /// <summary>How the project writes the diameter, the step, the length and the schedule's headings (decision 864; kept in the project's <c>notations</c>, not here).</summary>
    public Notation Notation { get; init; } = RebarNotation.Default;

    /// <summary>The symbol the project's rule packs give a steel (docs/plan-national-packs.md P2: RB for SR24, DB for SD40); none: the notation's.</summary>
    public IReadOnlyDictionary<string, string> SteelSymbols { get; init; } = new Dictionary<string, string>();

    /// <summary>A steel's own symbol, when the rules give it one.</summary>
    public string? SymbolOf(string? steel) => steel != null && SteelSymbols.TryGetValue(steel, out var s) ? s : null;

    /// <summary>The lap in diameters the project names (decision 3407: 40 for 40Ø), used when it names no lap length; null: 50Ø.</summary>
    public double? LapFactor { get; init; }

    /// <summary>The lap (m) for a bar of this diameter: the project's length, else its diameters (40Ø), else 50Ø.</summary>
    public double LapOf(double diameter) => LapLength ?? (LapFactor ?? LapDiameters) * diameter;

    public static RebarSettings Of(IModelView m)
    {
        var notation = Notation.Of(m, RebarNotation.Domain);
        var symbols = ReinforcingSteels.All(m).Where(x => x.Value.Symbol != null).ToDictionary(x => x.Key, x => x.Value.Symbol!, StringComparer.OrdinalIgnoreCase);
        var o = Spatial.Project(m)?.Attrs[Key] as JsonObject;
        if (o == null) return new RebarSettings { Notation = notation, SteelSymbols = symbols };
        var labels = new Dictionary<string, JsonObject>();
        if (o["labels"] is JsonObject lo)
            foreach (var (k, v) in lo) if (v is JsonObject so && LabelStyle.Kinds.Contains(k)) labels[k] = so;
        var display = new Dictionary<string, JsonObject>();
        if (o["display"] is JsonObject dob)
            foreach (var (k, v) in dob) if (RebarDisplay.Kinds.Contains(k) && BarDisplay.From(v) is { } dv) display[k] = dv.ToJson();
        var prefixes = new Dictionary<string, string>();
        if (o["marks"]?["prefixes"] is JsonObject po)
            foreach (var (k, v) in po) if (RebarMarks.Groups.Contains(k) && ((string?)v)?.Trim() is { Length: > 0 } pv) prefixes[k] = pv;
        return new RebarSettings(
            !(o["colorByDiameter"] is JsonValue cv && cv.TryGetValue<bool>(out var cb) && !cb),
            Json.Number(o["textHeight"]) ?? 2.5, Json.Number(o["balloon"]) ?? 7.5, (string?)o["steel"] ?? RebarShapes.DefaultSteel,
            o["segmentLengths"] is JsonValue sv && sv.TryGetValue<bool>(out var sl) && sl, Json.Number(o["cover"]) ?? 0.025, labels,
            Json.Number(o["stockLength"]) is { } stock && stock > 0 ? stock : DefaultStock, Json.Number(o["lapLength"]) is { } lap && lap > 0 ? lap : null,
            ((string?)o["marks"]?["pattern"])?.Trim() is { Length: > 0 } pattern ? pattern : RebarMarks.DefaultPattern, prefixes)
        { Notation = notation, SteelSymbols = symbols, LapFactor = Json.Number(o["lapDiameters"]) is { } ld && ld > 0 ? ld : null, Display = display };
    }

    public JsonObject ToJson()
    {
        var o = Fields();
        // Kept only when the project sets one (decision 3480), so the settings of a project that never did are as they were.
        if (Display.Count > 0) o["display"] = new JsonObject(Display.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value.DeepClone())));
        return o;
    }

    JsonObject Fields() => new()
    {
        ["colorByDiameter"] = ColorByDiameter, ["textHeight"] = TextHeight, ["balloon"] = Balloon, ["steel"] = Steel, ["segmentLengths"] = SegmentLengths, ["cover"] = Cover,
        ["labels"] = new JsonObject(Labels.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value.DeepClone()))),
        ["stockLength"] = StockLength, ["lapLength"] = LapLength, ["lapDiameters"] = LapFactor,
        ["marks"] = new JsonObject { ["pattern"] = MarkPattern, ["prefixes"] = new JsonObject(MarkPrefixes.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value))) },
    };

    /// <summary>The settings as the interface reads them: each kind's label style resolved whole.</summary>
    public JsonObject Resolved()
    {
        var o = ToJson();
        o["labels"] = new JsonObject(LabelStyle.Kinds.Select(k => KeyValuePair.Create(k, (JsonNode?)LabelStyle.Resolve(k, this).ToJson())));
        o["display"] = new JsonObject(RebarDisplay.Kinds.Select(k => KeyValuePair.Create(k, (JsonNode?)(Display.TryGetValue(k, out var d) ? BarDisplay.From(d)! : RebarDisplay.Default(k)).ToJson())));
        return o;
    }
}

/// <summary>The bars (<c>LapinRebar</c>) and distributions (<c>LapinRebarRun</c>) drawn on views: reading them, naming them, their labels.</summary>
public static class Rebars
{
    public const string Class = "LapinRebar";
    public const string RunClass = "LapinRebarRun";
    public static readonly string[] Views = ["front", "top", "side", "section"];
    public static readonly string[] Shows = ["all", "ends", "one"];

    public static Vec2 P(JsonNode? n) => Args.PointOf(n);
    public static JsonArray J(Vec2 p) => new(Math.Round(p.X, 6), Math.Round(p.Y, 6));

    public static RebarSpec SpecOf(Entity e)
    {
        // A shape of the user's (docs/plan-user-extensibility.md §6.3): known from the definition the bar keeps.
        if (e.Attrs["shapeDef"] is JsonObject kept && e.Str("shape")?.StartsWith(RebarShapeData.Prefix, StringComparison.Ordinal) == true)
            try { RebarShapeData.Register(kept); } catch (CommandException) { }
        var shape = RebarShapes.IsShape(e.Str("shape")) ? e.Str("shape")! : "straight";
        var def = RebarShapes.Def(shape);
        var p = new Dictionary<string, double>();
        if (e.Attrs["params"] is JsonObject po)
            foreach (var (k, v) in po) if (Json.Number(v) is { } x) p[k] = x;
        foreach (var d in def.Params) p.TryAdd(d.Key, d.Default);
        var vertices = e.Attrs["vertices"] is JsonArray va && va.Count >= 2 ? va.Select(P).ToList() : null;
        var hooks = e.Attrs["hooks"] as JsonObject;
        return new RebarSpec(shape, p, vertices, e.NumOrNull("diameter") ?? def.DefaultDiameter, Hook.From(hooks?["start"]), Hook.From(hooks?["end"]),
            e.Num("rotation"), e.Bool("mirrorX"), e.Bool("mirrorY"), e.NumOrNull("bendRadius"));
    }

    public static Vec2 At(Entity e) => P(e.Attrs["at"]);
    public static int Mark(Entity e) => (int)Math.Max(1, Math.Round(e.Num("mark", 1)));
    /// <summary>
    /// A bar's partition (decision 483, as Revit's): a text that sorts bars into sets of their own (beam stirrups, wall bars, a
    /// storey…), each numbered apart, scheduled and filtered on its own; "" when none.
    /// </summary>
    public static string Partition(Entity? e) => e?.Str(PartitionKey)?.Trim() ?? "";
    public const string PartitionKey = "partition";
    /// <summary>On a beam or column type, the partition of the bars it lays: its stirrups', its column bars'.</summary>
    public const string StirrupsPartitionKey = "stirrupsPartition", ColumnBarsPartitionKey = "columnBarsPartition";
    /// <summary>The most bars a mark or a distribution's position stands for, and the most copies of an array along each
    /// direction and in all: a bar is drawn once per copy, so a mistyped count never asks for millions at every redraw.</summary>
    public const int MaxCount = 10_000, MaxArray = 1_000, MaxArrayCopies = 10_000;
    public static int Count(Entity e) => (int)Math.Clamp(Math.Round(e.Num("count", 1)), 1, MaxCount);
    /// <summary>Where the user put a bar's or a distribution's label (<c>label: {at, elbow, offset}</c>); null when nowhere.</summary>
    public static LabelPlace? LabelPlaceOf(Entity e) => e.Attrs[LabelStyle.Key] is JsonObject o && LabelPlace.From(o) is { IsEmpty: false } p ? p : null;

    /// <summary>A bar's array in its view: how many copies and the step along x and y (one copy: none).</summary>
    public static (int Nx, double Dx, int Ny, double Dy) Array(Entity e)
    {
        if (e.Attrs["array"] is not JsonObject o) return (1, 0, 1, 0);
        var nx = (int)Math.Clamp(Json.Number(o["nx"]) ?? 1, 1, MaxArray);
        var ny = (int)Math.Clamp(Json.Number(o["ny"]) ?? 1, 1, Math.Max(1, Math.Min(MaxArray, MaxArrayCopies / nx)));
        return (nx, Json.Number(o["dx"]) ?? 0, ny, Json.Number(o["dy"]) ?? 0);
    }

    /// <summary>How many bars a bar drawn stands for: its count, its array, across the drawing and along its spread line, as last worked out.</summary>
    public static int Pieces(Entity e, int? across = null, int? spread = null)
    {
        var (nx, _, ny, _) = Array(e);
        return (int)Math.Min(int.MaxValue, (long)Count(e) * nx * ny * (across ?? Rebar3D.Across.Of(e)?.Count ?? 1) * (spread ?? Rebar3D.SpreadLine.Of(e)?.Count ?? 1));
    }

    /// <summary>How many bars a bar drawn stands for, worked out from its host and its spread line now (GitHub #335, #341).</summary>
    public static int PiecesIn(IModelView m, IServices? services, Func<string, ElementGeometry?>? geometry, Entity e, RebarSettings st) =>
        Pieces(e, Rebar3D.AcrossCount(m, services, geometry, e, st), Rebar3D.SpreadOffsets(m, e, st).Count);

    /// <summary>
    /// The counts a fill across the drawing and a spread line come to, kept on the bar when a command changes it, so what cannot
    /// measure its host (an old reader, a view gone) still counts what was laid.
    /// </summary>
    public static void Settle(ICommandContext ctx, JsonObject attrs)
    {
        var e = new Entity("", Class, "", attrs);
        var st = RebarSettings.Of(ctx.Model);
        // A step by the cover (GitHub #335): the count worked out from the host, so the bar needs one to measure.
        if (Rebar3D.Across.Of(e) is { Mode: "fill" } && e.Str("host") == null)
            throw new CommandException("A step by the cover is measured in the bar's host: draw the bar in an element, or give the count.");
        if (Rebar3D.Across.Of(e) is { Mode: "fill" } && attrs["across"] is JsonObject ao)
            ao["count"] = Rebar3D.AcrossCount(ctx.Model, ctx.Services, id => ctx.Query.Geometry(id), e, st);
        if (Rebar3D.SpreadLine.Of(e) is { Mode: not "step" } && attrs[Rebar3D.SpreadLine.Key] is JsonObject so)
            so["count"] = Rebar3D.SpreadOffsets(ctx.Model, e, st).Count;
    }

    public static IEnumerable<Entity> On(IModelView m, string viewId, string cls) => m.OfClass(cls).Where(e => e.Str("viewId") == viewId);

    /// <summary>What a label says of a bar: "4Ø12 L=2450" (the project's notation, decision 864).</summary>
    public static string Label(Entity e, RebarSpec s, Notation? n = null) =>
        LabelStyle.Default("bars").Text(new LabelFacts(Pieces(e).ToString(CultureInfo.InvariantCulture), s.Diameter, null, RebarShapes.Length(s), "", ""), n);

    /// <summary>A run's path in its view, its positions, and what its label says ("11Ø8/100").</summary>
    public static (PathCurve Path, List<double> Positions, string Step, string Label) RunOf(Entity e, RebarSpec s, Notation? n = null)
    {
        var path = new PathCurve(P(e.Attrs["start"]), P(e.Attrs["end"]), e.Num("rise"));
        var zones = (e.Attrs["zones"] as JsonArray)?.Select(Runs.Zone.From).OfType<Runs.Zone>().ToList();
        var step = e.NumOrNull("step") ?? 0.15;
        var positions = Runs.Positions(path.Length, step, zones);
        var text = Runs.StepText(path.Length, step, zones);
        return (path, positions, text, LabelStyle.Default("runs").Text(new LabelFacts((positions.Count * Count(e)).ToString(CultureInfo.InvariantCulture), s.Diameter, text, null, "", ""), n));
    }

    /// <summary>
    /// The next free mark in a partition and with a prefix (decision 729): one over the highest the bars written with that prefix
    /// hold (the bars drawn, the sets, and those the types lay); marks start again in each partition and each prefix. With no
    /// prefix set anywhere, every bar shares one numbering, as before.
    /// </summary>
    public static int NextMark(IModelView m, string? partition = null, string prefix = "") =>
        1 + RebarMarks.Held(m, RebarSettings.Of(m), partition?.Trim() ?? "", prefix).DefaultIfEmpty(0).Max();

    /// <summary>The next free mark for a bar of this shape (its group's prefix, or the one it names).</summary>
    public static int NextMarkFor(IModelView m, string? partition, string? shape, string? ownPrefix = null)
    {
        var st = RebarSettings.Of(m);
        return NextMark(m, partition, ownPrefix?.Trim() ?? RebarMarks.PrefixOf(st, RebarMarks.GroupOf(shape)));
    }

    /// <summary>The partitions the model's bars are in, sorted ("" first when some bars have none).</summary>
    public static List<string> Partitions(IModelView m) =>
        [.. m.OfClass(Class).Concat(m.OfClass(RunClass)).Concat(m.OfClass(RebarSets.Class)).Concat(FreeBars.Of(m)).Select(Partition)
            .Concat(m.OfClass(IfcClass.BeamType).Concat(m.OfClass(IfcClass.ColumnType)).Where(t => StirrupSpec.Of(t) is { Enabled: true }).Select(t => t.Str(StirrupsPartitionKey)?.Trim() ?? ""))
            .Concat(m.OfClass(IfcClass.ColumnType).Where(t => ColumnBarsSpec.Of(t) is { Enabled: true }).Select(t => t.Str(ColumnBarsPartitionKey)?.Trim() ?? ""))
            .Concat(m.OfClass(IfcClass.PileType).Where(t => PileBarsSpec.Of(t) is { Enabled: true }).Select(t => t.Str(ColumnBarsPartitionKey)?.Trim() ?? ""))
            .Distinct().Order(StringComparer.OrdinalIgnoreCase)];
}

/// <summary>The bar bending schedule: the bars by mark, their count, length and mass, the totals by diameter.</summary>
public sealed class RebarSchedule : IScheduleSource
{
    public string Kind => "rebar";
    public string Label => "Bar bending schedule";
    public static readonly string[] Columns = ["Mark", "Ø (mm)", "Shape", "No.", "Length (m)", "Total (m)", "Mass (kg)", "Note"];

    static readonly string[] ColumnKeys = ["heading.mark", "heading.diameter", "heading.shape", "heading.count", "heading.length", "heading.total", "heading.mass", "heading.note"];

    /// <summary>The columns' headings as the project's notation writes them (decision 864; Lapin's: <see cref="Columns"/>).</summary>
    public static string[] ColumnsOf(Notation n) => [.. ColumnKeys.Select(k => n.Format(k, _ => null))];

    static string N(double v, int decimals = 2) => v.ToString(decimals == 2 ? "0.00" : "0.###", CultureInfo.InvariantCulture);

    /// <summary>
    /// Bars under one mark. <paramref name="Derived"/>: laid from a type's configuration (stirrups, column bars), whose mark is
    /// the type's while the lengths are each element's (a storey's height, hooks or starter bars): one row per shape and length,
    /// not a conflict.
    /// </summary>
    public sealed record Entry(int Mark, double Diameter, string Shape, int Count, double Length, bool Derived = false, string Partition = "")
    {
        /// <summary>The mark as written (decision 729: R12, U3); "" when only its number is known (written as the number).</summary>
        public string MarkText { get; init; } = "";
        /// <summary>The bars' own mass per metre (kg/m: a strand's by its area, decision 3405); null: the diameter's.</summary>
        public double? OwnMassPerMetre { get; init; }
        /// <summary>The mass per metre the schedule counts them at.</summary>
        public double MassPerMetre => OwnMassPerMetre ?? RebarShapes.MassPerMetre(Diameter);
        /// <summary>What the schedule writes and groups by.</summary>
        public string Written => MarkText.Length > 0 ? MarkText : Mark.ToString(CultureInfo.InvariantCulture);
        /// <summary>What the schedule's note says of these bars when nothing conflicts (a free bar's developed length, decision 928); "" none.</summary>
        public string Note { get; init; } = "";
        /// <summary>The mark's letters (its prefix and pattern without the number): what sorts R before U, then the number.</summary>
        public string Letters => new([.. Written.Where(c => !char.IsDigit(c))]);
    }

    /// <param name="geometry">The elements' bodies, which the sets are measured on (decision 730); without them the sets are left out.</param>
    public static List<Entry> Entries(IModelView m, Func<string, ElementGeometry?>? geometry = null) => [.. Owned(m, geometry).Select(x => x.Entry)];

    /// <summary>The entries, each with what it is read through: the bar or distribution drawn, the beam or column a type lays its bars in.</summary>
    public static List<(Entity Owner, Entry Entry)> Owned(IModelView m, Func<string, ElementGeometry?>? geometry = null)
    {
        var o = new List<(Entity, Entry)>();
        // A bar is its view's annotation: one whose view is gone is drawn nowhere and not counted.
        bool Drawn(Entity e) => !e.Bool("excludeSchedule") && Views.Find(m, e.Str("viewId") ?? "") != null;
        var st = RebarSettings.Of(m);
        foreach (var e in m.OfClass(Rebars.Class))
        {
            if (!Drawn(e)) continue;
            var s = Rebars.SpecOf(e);
            o.Add((e, new Entry(Rebars.Mark(e), s.Diameter, RebarShapes.Def(s.Shape).Label, Rebars.PiecesIn(m, null, geometry, e, st), RebarShapes.Length(s), Partition: Rebars.Partition(e)) { MarkText = RebarMarks.TextOf(st, e) }));
        }
        foreach (var e in m.OfClass(Rebars.RunClass))
        {
            if (!Drawn(e)) continue;
            var s = Rebars.SpecOf(e);
            var (_, positions, _, _) = Rebars.RunOf(e, s);
            o.Add((e, new Entry(Rebars.Mark(e), s.Diameter, RebarShapes.Def(s.Shape).Label, positions.Count * Rebars.Count(e), RebarShapes.Length(s), Partition: Rebars.Partition(e)) { MarkText = RebarMarks.TextOf(st, e) }));
        }
        // The free bars in the model (decision 928): their nominal length, the developed one and what fabrication cannot hold noted.
        foreach (var e in FreeBars.Of(m))
        {
            if (e.Bool("excludeSchedule")) continue;
            FreeBarShape shape;
            try { shape = FreeBars.ShapeOf(m, e); } catch (CommandException) { continue; }
            var (count, length, developed, _) = FreeBars.Totals(m, e, shape);
            o.Add((e, new Entry(Rebars.Mark(e), e.NumOrNull("diameter") ?? 0.012, FreeBars.LabelOf(shape.Code), count, length, Partition: Rebars.Partition(e))
                { MarkText = RebarMarks.TextOf(st, e), Note = FreeBars.NoteOf(shape, developed, RebarSettings.Of(m).Notation), OwnMassPerMetre = FreeBars.OwnMassPerMetre(e) }));
        }
        // The sets (decision 730): one entry per length their bars come in, under the set's mark.
        o.AddRange(RebarSets.Owned(m, st, geometry));
        o.AddRange(TypeStirrups.Owned(m));
        o.AddRange(ColumnBars.Owned(m));
        // The piles' cages (decision 1035).
        o.AddRange(PileBars.Owned(m));
        return o;
    }

    // ------------------------------------------------------------ as a field schedule (audit S1)

    /// <summary>
    /// The bars as parts (<c>rebar</c>): each bar or distribution drawn on a view (read through itself: an annotation, not an
    /// element), each type's stirrups and column bars (through their beam or column), with its mark, diameter (mm), shape,
    /// count, length, total length and mass, its partition, and what tells a type's bars of one mark apart (shape, Ø, length).
    /// </summary>
    sealed class Parts : IPartSource
    {
        public string Source => "rebar";
        public string Label => "Reinforcing bars";
        public IReadOnlyList<(string Key, string Label)> Fields =>
        [
            ("rebarMark", "Mark"), ("rebarMarkNumber", "Mark number"), ("rebarMarkLetters", "Mark prefix"), ("rebarDiameter", "Ø (mm)"), ("rebarShape", "Shape"), ("rebarCount", "No."), ("rebarLength", "Length (m)"),
            ("rebarTotal", "Total length (m)"), ("rebarMass", "Mass (kg)"), ("rebarPartition", "Partition"), ("rebarVariant", "A type's bars of one mark: shape, Ø, length"),
        ];

        public IEnumerable<ElementPart> PartsOf(IQueryContext q, Entity element) => [];

        public IEnumerable<(Entity Owner, ElementPart Part)> LooseParts(IQueryContext q)
        {
            var keys = new Dictionary<string, int>();
            foreach (var (owner, x) in Owned(q.Model, q.Geometry))
            {
                var n = keys[owner.Id] = keys.GetValueOrDefault(owner.Id) + 1;
                var variant = x.Derived ? FormattableString.Invariant($"{x.Shape}|{Math.Round(x.Diameter * 1000, 1)}|{Math.Round(x.Length, 3)}") : "";
                yield return (owner, ElementPart.Of((n - 1).ToString(CultureInfo.InvariantCulture), ("rebarMark", x.Written), ("rebarMarkNumber", (double)x.Mark), ("rebarMarkLetters", x.Letters), ("rebarDiameter", Math.Round(x.Diameter * 1000, 3)),
                    ("rebarShape", x.Shape), ("rebarCount", (double)x.Count), ("rebarLength", x.Length), ("rebarTotal", x.Count * x.Length),
                    ("rebarMass", x.Count * x.Length * x.MassPerMetre), ("rebarPartition", x.Partition), ("rebarVariant", variant)));
            }
        }
    }

    /// <summary>
    /// The bars by mark as a field schedule, offered beside the bar bending schedule (whose button stays): the same rows, a
    /// totals line per diameter and one for all. What it cannot give as the fixed one does (decision 638): the per-diameter
    /// totals' „Total” stands in the Mark column, not the Shape's, and they and the last line add up the bars' numbers and
    /// lengths too; no note on a mark whose bars differ; no partition column of its own (marks of each partition stay apart).
    /// </summary>
    public const string TemplateFields = """
        {
          "source": "rebar", "groupBy": ["rebarPartition", "rebarMark", "rebarVariant"], "groupColumns": false, "count": false, "totals": "always",
          "sort": ["rebarPartition", "rebarMarkLetters", "rebarMarkNumber", "rebarLength"],
          "subtotals": ["rebarDiameter"],
          "columns": [
            { "field": "rebarMark", "heading": "Mark", "aggregate": "first" },
            { "field": "rebarDiameter", "heading": "Ø (mm)", "aggregate": "first", "format": "0.###" },
            { "field": "rebarShape", "heading": "Shape", "aggregate": "first" },
            { "field": "rebarCount", "heading": "No.", "aggregate": "sum", "decimals": 0 },
            { "field": "rebarLength", "heading": "Length (m)", "aggregate": "first", "decimals": 2 },
            { "field": "rebarTotal", "heading": "Total (m)", "aggregate": "sum", "decimals": 2 },
            { "field": "rebarMass", "heading": "Mass (kg)", "aggregate": "sum", "decimals": 2 }
          ]
        }
        """;

    /// <summary>The bars as parts and the bars by mark as a template.</summary>
    public static void RegisterTemplate(IModuleRegistry r)
    {
        r.Service<IPartSource>(new Parts());
        r.Service(ShippedScheduleTemplate.Of("rebarMarks", "Bars by mark", null, TemplateFields));
    }

    /// <summary>
    /// The schedule's rows by mark (the count summed; a mark whose bars differ in diameter or length is noted) and the totals by diameter.
    /// <paramref name="byPartition"/>: a first column with each bar's partition, its marks apart from the others' (a mark is a partition's own),
    /// and each partition's mass after its rows.
    /// </summary>
    public static List<IReadOnlyList<string>> Rows(IEnumerable<Entry> entries, out double totalMass, bool byPartition = false, Notation? notation = null)
    {
        var n = notation ?? RebarNotation.Default;
        var totalWord = n.Format("schedule.total", _ => null);
        var differs = n.Format("schedule.differs", _ => null);
        var rows = new List<IReadOnlyList<string>>();
        var byDia = new SortedDictionary<int, (double Length, double Mass)>();
        totalMass = 0;
        static string? Variant(Entry x) => x.Derived ? FormattableString.Invariant($"{x.Shape}|{Math.Round(x.Diameter * 1000, 1)}|{Math.Round(x.Length, 3)}") : null;
        IReadOnlyList<string> Row(string partition, params string[] cells) => byPartition ? [partition, .. cells] : cells;
        var list = entries.ToList();
        var parts = byPartition ? list.Select(x => x.Partition).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList() : [""];
        foreach (var part in parts)
        {
            var partMass = 0.0;
            var mine = byPartition ? list.Where(x => x.Partition == part) : list;
        foreach (var g in mine.GroupBy(x => (x.Written, Variant: Variant(x))).OrderBy(g => g.First().Letters, StringComparer.Ordinal).ThenBy(g => g.First().Mark).ThenBy(g => g.First().Length))
        {
            var first = g.First();
            var count = g.Sum(x => x.Count);
            var conflict = g.Any(x => Math.Abs(x.Diameter - first.Diameter) > 1e-9 || Math.Abs(x.Length - first.Length) > 0.0005 || Math.Abs(x.MassPerMetre - first.MassPerMetre) > 1e-9);
            var total = g.Sum(x => x.Count * x.Length);
            var mass = g.Sum(x => x.Count * x.Length * x.MassPerMetre);
            rows.Add(Row(part, g.Key.Written, N(first.Diameter * 1000, 3), first.Shape, count.ToString(CultureInfo.InvariantCulture), N(first.Length), N(total), N(mass), conflict ? differs : first.Note));
            var d = (int)Math.Round(first.Diameter * 1000);
            byDia[d] = byDia.TryGetValue(d, out var acc) ? (acc.Length + total, acc.Mass + mass) : (total, mass);
            totalMass += mass;
            partMass += mass;
        }
            if (byPartition && parts.Count > 1) rows.Add(Row(part, "", "", totalWord, "", "", "", N(partMass), ""));
        }
        foreach (var (d, (length, mass)) in byDia) rows.Add(Row("", "", d.ToString(CultureInfo.InvariantCulture), totalWord, "", "", N(length), N(mass), ""));
        if (rows.Count > 0) rows.Add(Row("", totalWord, "", "", "", "", "", N(totalMass), ""));
        return rows;
    }

    /// <summary>The partitions a schedule lists (its <c>partitions</c>; none: all of them).</summary>
    public static HashSet<string>? PartitionsOf(Entity? schedule) =>
        schedule?.Attrs["partitions"] is JsonArray a && a.Count > 0 ? a.Select(x => ((string?)x)?.Trim() ?? "").ToHashSet() : null;

    public ScheduleGrid Grid(IQueryContext q) => Table(q, null);

    public ScheduleGrid Grid(IQueryContext q, Entity schedule) => Table(q, schedule);

    /// <summary>The table a schedule asks for: the partitions it lists (all when none chosen); a partition column once any bar has one.</summary>
    static ScheduleGrid Table(IQueryContext q, Entity? schedule)
    {
        var entries = Entries(q.Model, q.Geometry);
        var byPartition = entries.Any(x => x.Partition.Length > 0);
        if (PartitionsOf(schedule) is { } only) entries = [.. entries.Where(x => only.Contains(x.Partition))];
        var n = RebarSettings.Of(q.Model).Notation;
        var columns = ColumnsOf(n);
        return new(n.Format("schedule.title", _ => null), byPartition ? [n.Format("heading.partition", _ => null), .. columns] : columns, Rows(entries, out _, byPartition, n));
    }
}

/// <summary>
/// Rebar 2D (docs/plan-rebar.md, decision 209): bars drawn on any view as parametric shapes bent at the Eurocode radius,
/// their marks and labels, distributions along a path with zones, and the bar bending schedule. A bar is an annotation of
/// its view (its coordinates the view's, metres); it is not a body. The 3D bars configured on the structural types are the
/// premium module's.
/// </summary>
public sealed class RebarModule : ILapinModule, IViewAnnotations, IElementPlacement, IDeletion
{
    public string Id => "rebar";
    public string Name => "Rebar 2D";

    public void Register(IModuleRegistry r)
    {
        r.Class(new(Rebars.Class, "Bar", [
            new("mark", "Mark", "number", Min: 1), new("count", "Count", "number", Min: 1), new("diameter", "Diameter", "length", Min: 0.004, Max: 0.05),
            new("steel", "Steel", "choice", Choices: RebarShapes.Steels), new("view", "Seen", "choice", Choices: Rebars.Views),
            new("rotation", "Rotation (°)", "angle"), new("excludeSchedule", "Not in the schedule", "bool"), new("layer", "Layer", "text"),
            new("lapOffset", "Drawn beside its lap", "length"), new(Rebars.PartitionKey, "Partition", "text"),
        ], "#0f766e", Kind: "annotation"));
        r.Class(new(Rebars.RunClass, "Bar distribution", [
            new("mark", "Mark", "number", Min: 1), new("count", "Bars at each position", "number", Min: 1), new("diameter", "Diameter", "length", Min: 0.004, Max: 0.05),
            new("step", "Step", "length", Min: 0.01), new("size", "Drawn length", "length", Min: 0.01),
            new("steel", "Steel", "choice", Choices: RebarShapes.Steels), new("excludeSchedule", "Not in the schedule", "bool"), new(Rebars.PartitionKey, "Partition", "text"),
        ], "#1d4ed8", Kind: "annotation"));

        r.Catalog("shapes", new JsonObject
        {
            ["shapes"] = new JsonArray(RebarShapes.Catalogue.Select(s => (JsonNode)new JsonObject
            {
                ["code"] = s.Code, ["label"] = s.Label, ["layer"] = s.Layer, ["diameter"] = s.DefaultDiameter, ["freeVertices"] = s.FreeVertices, ["hooks"] = s.BornHooks != null,
                ["params"] = new JsonArray(s.Params.Select(p => (JsonNode)new JsonObject { ["key"] = p.Key, ["label"] = p.Label, ["default"] = p.Default, ["min"] = p.Min }).ToArray()),
            }).ToArray()),
            ["diameters"] = new JsonArray(RebarShapes.Diameters.Select(d => (JsonNode)d).ToArray()),
            ["steels"] = new JsonArray(RebarShapes.Steels.Select(s => (JsonNode)s).ToArray()),
            ["views"] = new JsonArray(Rebars.Views.Select(s => (JsonNode)s).ToArray()),
            ["settings"] = new RebarSettings().Resolved(),
            ["labelTokens"] = new JsonArray(LabelStyle.Tokens.Select(s => (JsonNode)s).ToArray()),
        });

        r.Service<IViewAnnotations>(this);
        // How the project writes diameters, steps, lengths and the schedule's headings (decision 864).
        RebarNotation.Register(r);
        // Rebar sets in slabs, footings and walls, with their multi-rebar tag (decision 730).
        RebarSets.Register(r);
        r.Service<IDeletionFollowers>(new RebarSetHosts());
        // The reinforcement's rules in the project's rule pack (docs/plan-user-extensibility.md §5.4).
        RebarRuleSection.Register(r);
        // Bars along an element's edges as the view cuts it ({viewId, at | hostId, edges?: [side…] (none: all round), cover?, diameter?, steel?, hooks?, count?}), docs/plan-user-extensibility.md §6.2.
        r.Command("alongOutline", "Bar along edges", (ctx, a) =>
        {
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("A bar is drawn on a view.");
            var at = Args.TryPoint(a["at"]);
            var found = RebarLinework.Outline(ctx, view, (string?)a["hostId"], at) ?? throw new CommandException("The view does not cut an element there: draw the bar in a section through it.");
            var d = Json.Number(a["diameter"]) ?? 0.012;
            var cover = Json.Number(a["cover"]) ?? 0.03;
            if (!(cover >= 0 && cover <= 0.5)) throw new CommandException("The cover is 0 to 500 mm.");
            var edges = a["edges"] is JsonArray ea ? ea.Select(x => (int)(Json.Number(x) ?? -1)).ToList() : null;
            var args = RebarLinework.AlongOutline(found.Loop, edges, cover + d / 2);
            args["viewId"] = view.Id;
            args["diameter"] = d;
            foreach (var k in new[] { "steel", "hooks", "count", "mark" }) if (a[k] != null) args[k] = a[k]!.DeepClone();
            var entry = (ctx.Services as ModuleCatalog)?.Command("rebar.add") ?? throw new CommandException("No bars here.");
            return entry.Handler(ctx, args);
        });
        // Bar shapes of the user's, and the bending schedule by the standard and BVBS (docs/plan-user-extensibility.md §6.3–6.4).
        RebarShapeData.Register(r);
        RebarBvbs.Register(r);
        // Drafted lines and polylines made bars (docs/plan-user-extensibility.md §6.1).
        r.Service<LineworkConverter>(RebarLinework.Bars);
        r.Service<IElementPlacement>(this);
        r.Service<IDeletion>(this);
        r.Service<IDeletionFollowers>(new RebarHosts());
        r.Service<ISplitFollower>(new RebarParts());
        r.Service<IScheduleSource>(new RebarSchedule());
        RebarSchedule.RegisterTemplate(r);
        // Free-form bars in the model, IfcReinforcingBar with an editable 3D centreline (decision 928, GitHub #169).
        FreeBars.Register(r);
        // A symbolic display leaves the set's other copies out of plans, sections and elevations (decision 3480).
        r.Service<IViewPartFilter>(new RebarDisplay.PartFilter());

        // A bar on a view: {viewId, shape, at: [x, y], params?: {key: m}, vertices?, diameter?, mark?, count?, rotation?, mirrorX?, mirrorY?, hooks?: {start?: {angle, length, flip}, end?}, view?, steel?, layer?, array?, excludeSchedule?}.
        r.Command("add", "Bar", (ctx, a) =>
        {
            a = UserShape(ctx.Model, a);
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("A bar is drawn on a view.");
            var shape = (string?)a["shape"] ?? "straight";
            var def = RebarShapes.Def(shape);
            var attrs = new JsonObject { ["viewId"] = view.Id, ["shape"] = shape, ["at"] = Rebars.J(Args.Point(a["at"], "the bar's point")), ["diameter"] = def.DefaultDiameter, ["mark"] = Rebars.NextMarkFor(ctx.Model, PartitionArg(a), shape, (string?)a[RebarMarks.PrefixKey]), ["count"] = 1 };
            if (def.FreeVertices && a["vertices"] == null) attrs["vertices"] = new JsonArray(def.Vertices(new Dictionary<string, double>()).Select(p => (JsonNode)Rebars.J(p)).ToArray());
            // The project's rules complete it: its steel, its hooks' tails, its bend radius (docs/plan-user-extensibility.md §6.5).
            a = (JsonObject)a.DeepClone();
            RebarRuleSection.Complete(ctx.Model, a, Json.Number(a["diameter"]) ?? def.DefaultDiameter, shape);
            Write(attrs, a, ctx.Model, run: false);
            // Drawn inside an element's cut (a beam in its longitudinal section): the bar lies in that element, one across its width unless told more.
            if (a["host"] == null && Rebar3D.HostAt(ctx, view, Rebars.At(new Entity("", Rebars.Class, "", attrs))) is { } host)
            {
                attrs["host"] = host;
                if (attrs["across"] == null) attrs["across"] = new Rebar3D.Across(1, "cover", 0.05).ToJson();
            }
            KeepShape(attrs, a);
            Rebars.Settle(ctx, attrs);
            var e = new Entity(ctx.NewId(), Rebars.Class, $"{def.Label} {Rebars.Mark(new Entity("", Rebars.Class, "", attrs))}", attrs);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id };
        });
        r.Command("update", "Bar", (ctx, a) =>
        {
            a = UserShape(ctx.Model, a);
            var e = Require(ctx.Model, (string?)a["id"], Rebars.Class);
            var attrs = e.CloneAttrs();
            Write(attrs, a, ctx.Model, run: false);
            if (a.ContainsKey("cover")) RebarAnchors.KeepOnCoverChange(ctx.Model, e, attrs, a, RebarSettings.Of(ctx.Model));
            Rebars.Settle(ctx, attrs);
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
        // A grip dragged: {id, key, point: [x, y]} (the view's coordinates); the parameter it drives follows, or the polyline's vertex.
        // The label's grips go through update/updateRun ({label: {at, elbow, offset}}), a generated label's through placeLabel.
        r.Command("grip", "Bar grip", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"], Rebars.Class);
            var s = Rebars.SpecOf(e);
            var at = Rebars.At(e);
            var key = (string?)a["key"] ?? "";
            var p = Args.Point(a["point"], "the grip's point");
            var attrs = e.CloneAttrs();
            if (key == "at") attrs["at"] = Rebars.J(p);
            else if (RebarAnchors.IsAnchor(key))
            {
                // An anchor (decision 226): the formwork's face dragged onto the cut; the bar lands the cover inside it.
                var (cover, _) = RebarAnchors.CoverOf(ctx.Model, e, RebarSettings.Of(ctx.Model));
                var (nextAt, next) = RebarAnchors.Drag(s, at, cover, key, p);
                attrs["at"] = Rebars.J(nextAt);
                attrs["params"] = new JsonObject(next.Params.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));
            }
            else
            {
                var next = RebarShapes.Apply(s, key, RebarShapes.Local(s, at, p));
                if (next.Vertices != null && RebarShapes.Def(s.Shape).FreeVertices) attrs["vertices"] = new JsonArray(next.Vertices.Select(q => (JsonNode)Rebars.J(q)).ToArray());
                else attrs["params"] = new JsonObject(next.Params.Select(kv => KeyValuePair.Create(kv.Key, (JsonNode?)kv.Value)));
            }
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
        // The same bar seen another way ({id, view, at}): a copy in that view, left out of the schedule, remembering its original.
        r.Command("duplicateAs", "Bar in another view", (ctx, a) =>
        {
            var e = Require(ctx.Model, (string?)a["id"], Rebars.Class);
            var view = (string?)a["view"] ?? "section";
            if (!Rebars.Views.Contains(view)) throw new CommandException($"A bar is seen from the front, the top, the side or in section, not „{view}”.");
            var attrs = e.CloneAttrs();
            attrs["view"] = view;
            attrs["at"] = Rebars.J(Args.Point(a["at"], "where the copy goes"));
            attrs["excludeSchedule"] = true;
            attrs["original"] = e.Id;
            attrs.Remove("label");
            attrs.Remove("array");
            if ((string?)a["viewId"] is { Length: > 0 } vid) attrs["viewId"] = (Views.Find(ctx.Model, vid) ?? throw new CommandException("There is no such view.")).Id;
            var copy = new Entity(ctx.NewId(), Rebars.Class, e.Name, attrs);
            ctx.Add(copy);
            return new JsonObject { ["id"] = copy.Id };
        });
        // Bars distributed along a path: {viewId, start, end, rise?, shape?, params?, diameter?, step?, zones?: [{length, step}], count?, mark?, size?, side?, show?, display?, offset?, hooks?}.
        r.Command("addRun", "Bar distribution", (ctx, a) =>
        {
            a = UserShape(ctx.Model, a);
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("A distribution is drawn on a view.");
            var shape = (string?)a["shape"] ?? "stirrup";
            var def = RebarShapes.Def(shape);
            var start = Args.Point(a["start"], "the path's start");
            var end = Args.Point(a["end"], "the path's end");
            if ((end - start).Length < 1e-6) throw new CommandException("A distribution needs two different points.");
            var attrs = new JsonObject { ["viewId"] = view.Id, ["shape"] = shape, ["start"] = Rebars.J(start), ["end"] = Rebars.J(end), ["diameter"] = def.DefaultDiameter, ["mark"] = Rebars.NextMarkFor(ctx.Model, PartitionArg(a), shape, (string?)a[RebarMarks.PrefixKey]), ["count"] = 1, ["step"] = 0.15 };
            a = (JsonObject)a.DeepClone();
            RebarRuleSection.Complete(ctx.Model, a, Json.Number(a["diameter"]) ?? def.DefaultDiameter, shape);
            Write(attrs, a, ctx.Model, run: true);
            KeepShape(attrs, a);
            var e = new Entity(ctx.NewId(), Rebars.RunClass, $"{def.Label}s {Rebars.Mark(new Entity("", Rebars.RunClass, "", attrs))}", attrs);
            ctx.Add(e);
            return new JsonObject { ["id"] = e.Id };
        });
        r.Command("updateRun", "Bar distribution", (ctx, a) =>
        {
            a = UserShape(ctx.Model, a);
            var e = Require(ctx.Model, (string?)a["id"], Rebars.RunClass);
            var attrs = e.CloneAttrs();
            Write(attrs, a, ctx.Model, run: true);
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
        // The project's rebar drawing settings: {colorByDiameter?, textHeight?, balloon?, steel?, segmentLengths?, cover?, labels?: {bars?, stirrups?, columnBars?, runs?: a style patch | null},
        // stockLength?: m (1..24), lapLength?: m | null (null: by diameters), lapDiameters?: 10..200 | null (null: 50; decision 3407), marks?: {pattern?: live text with {n}, prefixes?: {straight|L|U|stirrup|tie|polyline|other: text | null}}}.
        r.Command("setSettings", "Rebar settings", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var now = RebarSettings.Of(ctx.Model);
            bool B(string k, bool d) => a[k] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : d;
            double Nn(string k, double d, double lo, double hi) { var v = Json.Number(a[k]) ?? d; if (!(v >= lo && v <= hi)) throw new CommandException($"{k} is between {lo} and {hi}."); return v; }
            var steel = (string?)a["steel"] ?? now.Steel;
            var labels = new Dictionary<string, JsonObject>(now.Labels);
            if (a["labels"] is JsonObject lo)
                foreach (var (k, v) in lo)
                {
                    if (!LabelStyle.Kinds.Contains(k)) throw new CommandException($"Labels are styled for bars, stirrups, columnBars, runs and sets, not „{k}”.");
                    if (LabelStyle.Patch(labels.GetValueOrDefault(k), v) is { } patched) labels[k] = patched; else labels.Remove(k);
                }
            // Which bars each kind of distribution shows by default (decision 3480): {runs?, sets?, freeSets?: a display | null}.
            var display = new Dictionary<string, JsonObject>(now.Display);
            if (a["display"] is JsonObject dpo)
                foreach (var (k, v) in dpo)
                {
                    if (!RebarDisplay.Kinds.Contains(k)) throw new CommandException($"Displays are set for runs, sets and freeSets, not „{k}”.");
                    if (BarDisplay.Checked(v) is { } dv) display[k] = dv; else display.Remove(k);
                }
            var lap = now.LapLength;
            if (a.ContainsKey("lapLength"))
            {
                lap = Json.Number(a["lapLength"]);
                if (lap is { } l && l <= 0) lap = null;
                if (lap is { } l2 && l2 > 5) throw new CommandException("The lap length is 5 m at most.");
            }
            // The lap in diameters (decision 3407: 40Ø), used where no lap length is named.
            var factor = now.LapFactor;
            if (a.ContainsKey("lapDiameters"))
            {
                factor = Json.Number(a["lapDiameters"]);
                if (factor is { } fv && !(fv >= 10 && fv <= 200)) throw new CommandException("A lap is 10 to 200 diameters.");
            }
            // How marks are written (decision 729): {pattern?, prefixes?: {group: text | null}}.
            var marks = RebarMarks.Patch(now, a["marks"]);
            var next = new RebarSettings(B("colorByDiameter", now.ColorByDiameter), Nn("textHeight", now.TextHeight, 1, 10), Nn("balloon", now.Balloon, 3, 20), steel.Trim().Length > 0 ? steel.Trim() : now.Steel, B("segmentLengths", now.SegmentLengths), Nn("cover", now.Cover, 0, 0.2), labels,
                Nn("stockLength", now.StockLength, 1, 24), lap, marks.Pattern, marks.Prefixes) { LapFactor = factor, Display = display };
            var attrs = project.CloneAttrs();
            attrs[RebarSettings.Key] = next.ToJson();
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });
        // A generated group's label (a type's stirrups, a column's bars, a bar seen in another view) put where the user dragged it, on the view:
        // {viewId, owner, key, at?: [x, y] | null, elbow?: [x, y] | null, offset?: mm | null} (a bar's or a distribution's own label goes through update/updateRun).
        r.Command("placeLabel", "Place label", (ctx, a) => { RebarLabels.Place(ctx, a); return null; });
        // Which bars a distribution, a rebar set or a free bar set shows (decision 3480): {id, viewId?, display: a mode or {mode, index?, count?, indices?} | null};
        // with a view, on that view alone (its rebarDisplay), else on the element.
        r.Command("display", "Shown bars", (ctx, a) =>
        {
            var (e, _) = Displayed(ctx.Model, a);
            var view = (string?)a["viewId"] is { Length: > 0 } vid ? Views.Find(ctx.Model, vid) ?? throw new CommandException("There is no such view.") : null;
            RebarDisplay.Set(ctx, e, view, a["display"]);
            return null;
        });
        // The bar of a distribution nearest to a point clicked in a view made the one shown (decision 3480): {id, viewId, at: [x, y], add?: the
        // bar put in (or taken out of) the list shown, thisView?: on the view alone}. Returns {index, display}.
        r.Command("showBar", "Shown bar", (ctx, a) =>
        {
            var (e, kind) = Displayed(ctx.Model, a);
            var view = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("Pick the bar in a view.");
            var at = Args.Point(a["at"], "the point picked");
            var chains = DisplayedChains(ctx.Query, view, e);
            if (chains.Count == 0) throw new CommandException("The view does not show this distribution.");
            var k = RebarDisplay.Nearest(chains, at);
            var st = RebarSettings.Of(ctx.Model);
            var add = a["add"] is JsonValue av && av.TryGetValue<bool>(out var ab) && ab;
            var onView = a["thisView"] is JsonValue tv && tv.TryGetValue<bool>(out var tb) && tb;
            var next = RebarDisplay.Chosen(RebarDisplay.Of(e, kind, st, view), chains.Count, k, add).ToJson();
            RebarDisplay.Set(ctx, e, onView ? view : null, next);
            return new JsonObject { ["index"] = k, ["display"] = next.DeepClone() };
        });
        // The marks numbered again from 1 in each partition and prefix, in their order ({partition?}: that one alone), decision 729;
        // the types' stirrups and column bars keep theirs. Returns {changed}.
        r.Command("renumber", "Renumber marks", (ctx, a) => new JsonObject { ["changed"] = RebarMarks.Renumber(ctx, a.ContainsKey(Rebars.PartitionKey) ? (string?)a[Rebars.PartitionKey] ?? "" : null) });

        // A section across an element where it was clicked, inset beside the click in the same view (docs/plan-rebar.md):
        // {viewId (the host), id (the element), point: [x, y] (host coordinates), at?: [x, y] (where the inset goes), flip?, margin?, inset?: false (the section alone)}.
        r.Command("sectionHere", "Section here", (ctx, a) =>
        {
            var host = Views.Find(ctx.Model, (string?)a["viewId"] ?? "") ?? throw new CommandException("The section is inset in a view.");
            var e = ctx.Model.Get((string?)a["id"] ?? "") ?? throw new CommandException("Pick the element to cut across.");
            var p = Args.Point(a["point"], "where to cut");
            // The click back in the model: a plan's point is the model's; a section's or elevation's goes through its frame.
            Vec2 xy = p;
            double? z = null;
            if (host.Str("kind") is not ("plan" or null))
            {
                var spec = Views.Generate(ctx.Query, host).Spec ?? throw new CommandException("The view cannot be drawn, so the click cannot be placed.");
                var world = spec.Frame.Origin + spec.Frame.Right * p.X + spec.Frame.Up * p.Y;
                xy = new Vec2(world.X, world.Y);
                z = world.Z;
            }
            double? station = null;
            if (e.Attrs["start"] is JsonArray && e.Attrs["end"] is JsonArray) station = PathCurve.Of(e).Project(xy);
            else if (z is { } zz) station = zz - Spatial.Elevation(ctx.Model, e) - e.Num("baseOffset");
            var flip = a["flip"] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f;
            var across = AcrossSections.Create(ctx, e.Id, station, Json.Number(a["margin"]), flip, host.Str("discipline"));
            if (a["inset"] is JsonValue iv && iv.TryGetValue<bool>(out var withInset) && !withInset) return new JsonObject { ["viewId"] = across.Id };
            // The inset to the right of the click, a window's width away, unless told where.
            var hostScale = host.NumOrNull("scale") ?? 100;
            var margin = Json.Number(a["margin"]) ?? AcrossSections.DefaultMargin;
            var at = a["at"] != null ? Args.Point(a["at"], "where the inset goes") : p + new Vec2(2 * margin + 0.5 + hostScale / 1000 * 15, 0);
            var inset = Insets.Create(ctx, host.Id, across.Id, at);
            return new JsonObject { ["viewId"] = across.Id, ["insetId"] = inset.Id };
        });

        // A longitudinal bar cut in two with a lap (decision 227), the lap zone the engineer's: {id, from, to: m along the bar from its start (the second piece starts at from,
        // the first ends at to)}; or {id, station | point: [x, y] (the view's; the nearest point of the bar), point2?: [x, y] the lap's other end, lap?: m (else the settings'
        // lap length, 50Ø when none; with a station alone the lap ends there, with side: "after" it starts there; with point2 too, point2 only says the side)}.
        // The bar becomes the first piece, a new bar the second → {first, second, lap, from, to}.
        r.Command("split", "Split bar", (ctx, a) => RebarSplit.Split(ctx, Require(ctx.Model, (string?)a["id"], Rebars.Class), a));

        // A beam's or a column's type gets its stirrups (decision 215): {id, enabled, diameter, cover, mode, step, zones, mark}.
        r.Command("setTypeStirrups", "Stirrups on type", (ctx, a) => { TypeStirrups.Set(ctx, a); return null; });
        // A column type's longitudinal bars (decision 218): {id, enabled, perFace, diameter, lap, mark}.
        r.Command("setColumnBars", "Column bars", (ctx, a) => { ColumnBars.Set(ctx, a); return null; });
        // A pile type's cage (decision 1035): its bars, spiral or hoops, and their anchorage into the footing.
        r.Command("setPileBars", "Pile bars", (ctx, a) => { PileBars.Set(ctx, a); return null; });
        r.Query("pileBars", (q, a) => q.Model.Get((string?)a["id"] ?? "") is { Class: IfcClass.Pile } p ? PileBars.Info(q.Model, p) : null);

        // What a bar or a distribution is: its length, developed length, mass, label, positions.
        // The partitions the model's bars are in, for the schedule's and the tool's lists.
        r.Query("partitions", (q, _) => new JsonArray(Rebars.Partitions(q.Model).Select(p => (JsonNode)p).ToArray()));
        r.Query("describe", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") is { } x && x.Class is Rebars.Class or Rebars.RunClass ? x : throw new CommandException("Not a bar.");
            var s = Rebars.SpecOf(e);
            var length = RebarShapes.Length(s);
            var o = new JsonObject
            {
                ["length"] = Math.Round(length, 4), ["trueLength"] = Math.Round(RebarShapes.TrueLength(s), 4), ["massPerMetre"] = Math.Round(RebarShapes.MassPerMetre(s.Diameter), 4),
                ["bendRadius"] = RebarShapes.RadiusOf(s), ["mandrel"] = RebarShapes.MandrelOf(s),
            };
            var (start, end) = RebarShapes.HooksOf(s);
            if (start != null) o["hookStart"] = start.ToJson();
            if (end != null) o["hookEnd"] = end.ToJson();
            if (e.Class == Rebars.Class)
            {
                var pieces = Rebars.PiecesIn(q.Model, q.Services, q.Geometry, e, RebarSettings.Of(q.Model));
                o["pieces"] = pieces;
                o["mass"] = Math.Round(length * RebarShapes.MassPerMetre(s.Diameter) * pieces, 3);
                o["label"] = LabelStyle.Default("bars").Text(new LabelFacts(pieces.ToString(CultureInfo.InvariantCulture), s.Diameter, null, length, "", ""), RebarSettings.Of(q.Model).Notation);
                // Across the drawing and along a spread line, as worked out now (GitHub #335, #341): how many, and the step they come to.
                if (Rebar3D.Across.Of(e) is { } acr)
                {
                    var n = Rebar3D.AcrossCount(q.Model, q.Services, q.Geometry, e, RebarSettings.Of(q.Model));
                    o["across"] = new JsonObject { ["count"] = n, ["mode"] = acr.Mode };
                }
                if (Rebar3D.SpreadLine.Of(e) is { } line)
                {
                    var offs = Rebar3D.SpreadOffsets(q.Model, e, RebarSettings.Of(q.Model));
                    o["spread"] = new JsonObject { ["count"] = offs.Count, ["mode"] = line.Mode, ["length"] = Math.Round(line.Length, 4),
                        ["step"] = offs.Count > 1 ? Math.Round((offs[^1] - offs[0]).Length / (offs.Count - 1), 4) : null };
                }
                var at = Rebars.At(e);
                o["grips"] = new JsonArray(RebarShapes.Grips(s).Select(g => (JsonNode)new JsonObject { ["key"] = g.Key, ["at"] = Rebars.J(RebarShapes.Place(s, at, g.At)) }).ToArray());
                // The cover its anchors stand off by, where it comes from (own, host, settings), and the anchors themselves (decision 226).
                var (cover, source) = RebarAnchors.CoverOf(q.Model, e, RebarSettings.Of(q.Model));
                o["cover"] = Math.Round(cover, 6);
                o["coverSource"] = source;
                o["anchors"] = AnchorsJson(s, at, cover);
                // Whether it can be cut in two with a lap, the stock length it is measured against and the lap it would get (decision 227).
                var st = RebarSettings.Of(q.Model);
                o["splittable"] = RebarSplit.IsLongitudinal(s.Shape);
                o["stockLength"] = st.StockLength;
                o["lap"] = Math.Round(st.LapOf(s.Diameter), 4);
                if (RebarSplit.IsLongitudinal(s.Shape) && length > st.StockLength + 1e-6) o["overStock"] = true;
            }
            else
            {
                var (path, positions, step, label) = Rebars.RunOf(e, s, RebarSettings.Of(q.Model).Notation);
                o["positions"] = positions.Count;
                o["pathLength"] = Math.Round(path.Length, 4);
                o["step"] = step;
                o["label"] = label;
                o["mass"] = Math.Round(length * RebarShapes.MassPerMetre(s.Diameter) * positions.Count * Rebars.Count(e), 3);
            }
            return o;
        });
        // What a cut would give (the split's arguments: {id, from, to} or {id, station | point, point2?, lap?, side?}): the two pieces' lengths, the lap and its stations
        // {first, second, lap, from, to, length}, or {error}; the interface shows them while the user types.
        r.Query("splitPreview", (q, a) =>
        {
            var e = q.Model.Get((string?)a["id"] ?? "") is { } x && x.Class == Rebars.Class ? x : throw new CommandException("Not a bar.");
            return RebarSplit.Preview(RebarSettings.Of(q.Model), e, a);
        });
        r.Query("settings", (q, _) => RebarSettings.Of(q.Model).Resolved());
        RebarBodies.Register(r);
    }

    static Entity Require(IModelView m, string? id, string cls) => m.Get(id ?? "") is { } e && e.Class == cls ? e : throw new CommandException(cls == Rebars.Class ? "Not a bar." : "Not a bar distribution.");

    /// <summary>The bar's anchors as the interface reads them: <c>[{key, at}]</c>.</summary>
    static JsonArray AnchorsJson(RebarSpec s, Vec2 at, double cover) =>
        new(RebarAnchors.Anchors(s, at, cover).Select(a => (JsonNode)new JsonObject { ["key"] = a.Key, ["at"] = Rebars.J(a.At) }).ToArray());

    /// <summary>The attributes a command may set on a bar or a distribution, checked.</summary>
    /// <summary>The partition a command gives (trimmed; "" none).</summary>
    static string PartitionArg(JsonObject a) => ((string?)a[Rebars.PartitionKey])?.Trim() ?? "";

    /// <summary>A bar asked of a shape of the project's ({shapeId}): its definition known, the bar's shape its code.</summary>
    static JsonObject UserShape(IModelView m, JsonObject a)
    {
        if ((string?)a["shapeId"] is not { Length: > 0 } id) return a;
        var def = RebarShapeData.DefOf(m, id) ?? throw new CommandException("There is no such bar shape.");
        var o = (JsonObject)a.DeepClone();
        o["shape"] = RebarShapeData.Register(def);
        o["shapeDef"] = RebarShapeData.Check(def);
        return o;
    }

    /// <summary>A bar of a shape of the project's keeps its definition and the shape it came from.</summary>
    static void KeepShape(JsonObject attrs, JsonObject a)
    {
        if (a["shapeDef"] is JsonObject def) { attrs["shapeDef"] = def.DeepClone(); attrs["shapeId"] = (string?)a["shapeId"]; }
    }

    /// <summary>A bar's own mark prefix (<c>markPrefix</c>): 8 characters at most; empty takes it away (its group's prefix then).</summary>
    internal static void WritePrefix(JsonObject attrs, JsonObject a)
    {
        var p = ((string?)a[RebarMarks.PrefixKey])?.Trim() ?? "";
        if (p.Length > 8) throw new CommandException("A mark's prefix is 8 characters at most.");
        if (p.Length > 0) attrs[RebarMarks.PrefixKey] = p; else attrs.Remove(RebarMarks.PrefixKey);
    }

    static void Write(JsonObject attrs, JsonObject a, IModelView m, bool run)
    {
        if (a.ContainsKey(Rebars.PartitionKey)) { if (PartitionArg(a) is { Length: > 0 } pa) attrs[Rebars.PartitionKey] = pa; else attrs.Remove(Rebars.PartitionKey); }
        // Its own mark prefix (decision 729), over its shape group's; null or "" takes it away.
        if (a.ContainsKey(RebarMarks.PrefixKey)) WritePrefix(attrs, a);
        if ((string?)a["shape"] is { } shape)
        {
            RebarShapes.Def(shape);
            attrs["shape"] = shape;
            // Back to one of Lapin's shapes: the user's definition goes with the one it was.
            if (!shape.StartsWith(RebarShapeData.Prefix, StringComparison.Ordinal)) { attrs.Remove("shapeDef"); attrs.Remove("shapeId"); }
            else KeepShape(attrs, a);
        }
        var def = RebarShapes.Def((string?)attrs["shape"] ?? "straight");
        if (a["params"] is JsonObject po)
        {
            var p = attrs["params"] as JsonObject ?? new JsonObject();
            foreach (var (k, v) in po)
            {
                var d = def.Params.FirstOrDefault(x => x.Key == k) ?? throw new CommandException($"„{k}” is not a parameter of a {def.Label.ToLowerInvariant()} ({string.Join(", ", def.Params.Select(x => x.Key))}).");
                var val = Json.Number(v) ?? throw new CommandException($"{k} is a length.");
                if (!(val >= d.Min - 1e-9)) throw new CommandException($"{d.Label} is {Math.Round(d.Min * 1000)} mm at least.");
                p[k] = Math.Round(val, 6);
            }
            attrs["params"] = p;
        }
        if (a["vertices"] is JsonArray va)
        {
            if (!def.FreeVertices) throw new CommandException("Only a polyline bar has its own vertices.");
            var pts = va.Select(n => Args.Point(n, "a vertex")).ToList();
            if (pts.Count < 2) throw new CommandException("A polyline bar has two vertices at least.");
            attrs["vertices"] = new JsonArray(pts.Select(p => (JsonNode)Rebars.J(p)).ToArray());
        }
        if (a.ContainsKey("diameter"))
        {
            var d = Json.Number(a["diameter"]) ?? throw new CommandException("The diameter is a length.");
            if (!(d >= 0.004 && d <= 0.05)) throw new CommandException("A bar is between 4 and 50 mm thick.");
            attrs["diameter"] = Math.Round(d, 6);
        }
        foreach (var k in new[] { "mark", "count" })
            if (a.ContainsKey(k))
            {
                var n = Json.Number(a[k]) ?? throw new CommandException($"{k} is a number.");
                if (!(n >= 1)) throw new CommandException($"{k} is 1 at least.");
                if (k == "count" && n > Rebars.MaxCount) throw new CommandException($"A mark stands for {Rebars.MaxCount} bars at most.");
                attrs[k] = Math.Round(n);
            }
        if (a.ContainsKey("steel")) { if ((string?)a["steel"] is { Length: > 0 } st) attrs["steel"] = st; else attrs.Remove("steel"); }
        if (a.ContainsKey("layer")) { if ((string?)a["layer"] is { Length: > 0 } la) attrs["layer"] = la; else attrs.Remove("layer"); }
        if (a.ContainsKey("excludeSchedule")) { if (a["excludeSchedule"] is JsonValue ev && ev.TryGetValue<bool>(out var ex) && ex) attrs["excludeSchedule"] = true; else attrs.Remove("excludeSchedule"); }
        if (a.ContainsKey("hooks"))
        {
            if (a["hooks"] is JsonObject ho)
            {
                var hooks = new JsonObject();
                foreach (var end in new[] { "start", "end" })
                    if (ho[end] is JsonObject h)
                    {
                        var angle = Json.Number(h["angle"]) ?? 90;
                        if (angle is not (>= 10 and <= 180)) throw new CommandException("A hook turns between 10° and 180°.");
                        var length = Json.Number(h["length"]) ?? RebarRuleSection.HookLength(m, Json.Number(attrs["diameter"]) ?? def.DefaultDiameter, angle);
                        hooks[end] = new Hook(angle, Math.Max(0, length), h["flip"] is JsonValue fv && fv.TryGetValue<bool>(out var f) && f).ToJson();
                    }
                    else if (ho.ContainsKey(end) && ho[end] == null) hooks[end] = new JsonObject { ["angle"] = 0 }; // none, over the shape's own
                if (hooks.Count > 0) attrs["hooks"] = hooks; else attrs.Remove("hooks");
            }
            else attrs.Remove("hooks");
        }
        // The label: where it was put ({at, elbow, offset}: each set or, null, taken away) and its own style ({style: a patch, null to inherit}); null takes all away.
        if (a.ContainsKey("label"))
        {
            if (a["label"] is JsonObject lo)
            {
                if (attrs["label"] is not JsonObject label) attrs["label"] = label = new JsonObject();
                LabelPlace.Write(label, lo);
                if (lo.ContainsKey("style")) { if (LabelStyle.Patch(label["style"] as JsonObject, lo["style"]) is { } st) label["style"] = st; else label.Remove("style"); }
                if (label.Count == 0) attrs.Remove("label");
            }
            else attrs.Remove("label");
        }
        if (!run)
        {
            if (a.ContainsKey("at")) attrs["at"] = Rebars.J(Args.Point(a["at"], "the bar's point"));
            if (a.ContainsKey("rotation")) attrs["rotation"] = Json.Number(a["rotation"]) ?? 0;
            foreach (var k in new[] { "mirrorX", "mirrorY" })
                if (a.ContainsKey(k)) { if (a[k] is JsonValue mv && mv.TryGetValue<bool>(out var mb) && mb) attrs[k] = true; else attrs.Remove(k); }
            if (a.ContainsKey("view"))
            {
                var v = (string?)a["view"] ?? "front";
                if (!Rebars.Views.Contains(v)) throw new CommandException($"A bar is seen from the front, the top, the side or in section, not „{v}”.");
                if (v == "front") attrs.Remove("view"); else attrs["view"] = v;
            }
            if (a.ContainsKey("array"))
            {
                if (a["array"] is JsonObject ao)
                {
                    var (nx, ny) = (Math.Max(1, Math.Round(Json.Number(ao["nx"]) ?? 1)), Math.Max(1, Math.Round(Json.Number(ao["ny"]) ?? 1)));
                    if (nx > Rebars.MaxArray || ny > Rebars.MaxArray || nx * ny > Rebars.MaxArrayCopies) throw new CommandException($"An array has {Rebars.MaxArray} copies at most along each direction and {Rebars.MaxArrayCopies} in all.");
                    if (nx * ny > 1) attrs["array"] = new JsonObject { ["nx"] = nx, ["dx"] = Json.Number(ao["dx"]) ?? 0, ["ny"] = ny, ["dy"] = Json.Number(ao["dy"]) ?? 0 };
                    else attrs.Remove("array");
                }
                else attrs.Remove("array");
            }
            if (a.ContainsKey("bendRadius")) { if (Json.Number(a["bendRadius"]) is { } br && br >= 0) attrs["bendRadius"] = br; else attrs.Remove("bendRadius"); }
            // The bar's own cover (decision 226): null takes it away, the host's or the settings' standing in again.
            if (a.ContainsKey("cover"))
            {
                if (a["cover"] == null) attrs.Remove("cover");
                else
                {
                    var cv = Json.Number(a["cover"]) ?? throw new CommandException("The cover is a length.");
                    if (!(cv >= 0 && cv <= 0.2)) throw new CommandException("The cover is between 0 and 200 mm.");
                    attrs["cover"] = Math.Round(cv, 6);
                }
            }
            // The second piece of a split bar is drawn beside its lap, this far (m, signed) across the bar; its place in space stays.
            if (a.ContainsKey("lapOffset")) { if (Json.Number(a["lapOffset"]) is { } lo && Math.Abs(lo) > 1e-9) attrs["lapOffset"] = Math.Round(lo, 6); else attrs.Remove("lapOffset"); }
            if (a.ContainsKey("host")) { if ((string?)a["host"] is { Length: > 0 } h) attrs["host"] = h; else attrs.Remove("host"); }
            if (a.ContainsKey("across"))
            {
                if (a["across"] is JsonObject ao)
                {
                    var n = (int)Math.Round(Json.Number(ao["count"]) ?? 1);
                    if (!(n >= 1 && n <= Rebar3D.Across.MaxCount)) throw new CommandException($"A bar is laid 1 to {Rebar3D.Across.MaxCount} times across the drawing.");
                    var mode = (string?)ao["mode"] ?? "cover";
                    if (!Rebar3D.Across.Modes.Contains(mode)) throw new CommandException("Bars across the drawing are laid by the cover, at a step, or at a step by the cover (fill).");
                    var step = Json.Number(ao["step"]) ?? 0.05;
                    if (!(step >= 0.005)) throw new CommandException("The step across is 5 mm at least.");
                    // Off the drawing's plane (decision 3407, signed, m): the bars laid at a step centred there, or the cover's spread moved by it.
                    var offset = Json.Number(ao["offset"]) ?? 0;
                    if (!(Math.Abs(offset) <= 5)) throw new CommandException("The offset across is at most 5 m either way.");
                    attrs["across"] = new Rebar3D.Across(n, mode, step, offset).ToJson();
                }
                else attrs.Remove("across");
            }
            // Spread along a line in the drawing's plane (GitHub #341): {start, end, mode (cover, step, fill), count?, step?}; null takes it away.
            if (a.ContainsKey("spread"))
            {
                if (a["spread"] is JsonObject so)
                {
                    var now = Rebar3D.SpreadLine.Of(new Entity("", Rebars.Class, "", attrs));
                    var start = so["start"] is JsonArray ? Args.Point(so["start"], "the spread line's start") : now?.Start ?? throw new CommandException("A spread line needs its start and end.");
                    var end = so["end"] is JsonArray ? Args.Point(so["end"], "the spread line's end") : now?.End ?? throw new CommandException("A spread line needs its start and end.");
                    if ((end - start).Length < 0.01) throw new CommandException("A spread line is 10 mm long at least.");
                    var mode = (string?)so["mode"] ?? now?.Mode ?? "cover";
                    if (!Rebar3D.SpreadLine.Modes.Contains(mode)) throw new CommandException("Bars along a line are laid by the covers, at a step, or at a step by the covers (fill).");
                    var n = (int)Math.Round(Json.Number(so["count"]) ?? now?.Count ?? 2);
                    if (!(n >= 1 && n <= Rebar3D.SpreadLine.MaxCount)) throw new CommandException($"A bar is laid 1 to {Rebar3D.SpreadLine.MaxCount} times along a line.");
                    var step = Json.Number(so["step"]) ?? now?.Step ?? 0.15;
                    if (!(step >= 0.005)) throw new CommandException("The step along the line is 5 mm at least.");
                    attrs[Rebar3D.SpreadLine.Key] = new Rebar3D.SpreadLine(start, end, n, mode, step).ToJson();
                }
                else attrs.Remove(Rebar3D.SpreadLine.Key);
            }
        }
        else
        {
            if (a.ContainsKey("start")) attrs["start"] = Rebars.J(Args.Point(a["start"], "the path's start"));
            if (a.ContainsKey("end")) attrs["end"] = Rebars.J(Args.Point(a["end"], "the path's end"));
            if ((Rebars.P(attrs["end"]) - Rebars.P(attrs["start"])).Length < 1e-6) throw new CommandException("A distribution needs two different points.");
            if (a.ContainsKey("rise")) { if (Json.Number(a["rise"]) is { } rise && Math.Abs(rise) > 1e-9) attrs["rise"] = rise; else attrs.Remove("rise"); }
            if (a.ContainsKey("step"))
            {
                var st = Json.Number(a["step"]) ?? throw new CommandException("The step is a length.");
                if (!(st >= Runs.MinStep)) throw new CommandException("The step is 10 mm at least.");
                attrs["step"] = Math.Round(st, 6);
            }
            if (a.ContainsKey("zones"))
            {
                if (a["zones"] is JsonArray za && za.OfType<JsonObject>().Any(z => Json.Number(z["step"]) is { } zs && zs < Runs.MinStep - 1e-9))
                    throw new CommandException("A zone's step is 10 mm at least.");
                var zones = (a["zones"] as JsonArray)?.Select(Runs.Zone.From).OfType<Runs.Zone>().ToList() ?? [];
                if (zones.Count > 0) attrs["zones"] = new JsonArray(zones.Select(z => (JsonNode)z.ToJson()).ToArray()); else attrs.Remove("zones");
            }
            foreach (var k in new[] { "size", "side" })
                if (a.ContainsKey(k)) { if (Json.Number(a[k]) is { } v && (k != "size" || v > 0)) attrs[k] = Math.Round(v, 6); else attrs.Remove(k); }
            RebarDisplay.Write(attrs, a, "all", "A distribution");
        }
    }

    /// <summary>The distribution a display command names, and its kind: a distribution, a rebar set or a set of free bars.</summary>
    static (Entity E, string Kind) Displayed(IModelView m, JsonObject a)
    {
        var e = m.Get((string?)a["id"] ?? "") ?? throw new CommandException("There is no such distribution.");
        if (e.Class == Rebars.RunClass) return (e, "runs");
        if (e.Class == RebarSets.Class) return (e, "sets");
        if (FreeBars.Is(e) && FreeBars.Count(e) > 1) return (e, "freeSets");
        throw new CommandException("Only a distribution, a rebar set or a set of free bars shows some of its bars.");
    }

    /// <summary>Each bar of a distribution as <paramref name="view"/> sees it (its points in the view), in the distribution's order; empty when the view does not show it.</summary>
    static List<IReadOnlyList<Vec2>> DisplayedChains(IQueryContext q, Entity view, Entity e)
    {
        var m = q.Model;
        if (e.Class == Rebars.RunClass)
        {
            if (e.Str("viewId") != view.Id) return [];
            var (path, positions, _, _) = Rebars.RunOf(e, Rebars.SpecOf(e));
            return [.. positions.Select(p => (IReadOnlyList<Vec2>)[path.PointAt(p)])];
        }
        if (Views.Render(q, view, withMarks: false).Frame is not { } frame) return [];
        if (e.Class == RebarSets.Class)
        {
            if (RebarSets.Lay(m, q.Geometry, e, RebarSettings.Of(m)) is not { } laid) return [];
            return [.. laid.Pieces.GroupBy(p => p.Position).OrderBy(g => g.Key).Select(g => (IReadOnlyList<Vec2>)[.. g.SelectMany(p => new[] { frame.Map(p.A), frame.Map(p.B) })])];
        }
        var shape = FreeBars.ShapeOf(m, e);
        var chain = FreeBars.Chain(shape.Centreline);
        return [.. FreeBars.Copies(e, shape).Select(o => (IReadOnlyList<Vec2>)[.. chain.Select(p => frame.Map(o.Apply(p)))])];
    }

    // ─── Drawing ───────────────────────────────────────────────────────────

    public IEnumerable<ViewMark> Marks(ViewContext c)
    {
        var st = RebarSettings.Of(c.Model);
        var hidden = (c.View.Attrs["hiddenLayers"] as JsonArray)?.Select(x => (string?)x).OfType<string>().ToHashSet() ?? [];
        // The view's Visibility / Graphics (decision 728): the Rebar category hidden takes every bar, the types' stirrups and
        // column bars too (their marks are their beams' and columns'); a subcategory its own (longitudinal bars, stirrups, sets).
        var vis = RebarVisibility.Of(c.Model, c.View);
        if (vis.All) return [];
        // Every group's bars first, its label asked for; the labels drawn together at the end, so they stack in the marks' order.
        var marks = new List<ViewMark>();
        var labels = new List<LabelRequest>();
        foreach (var e in Rebars.On(c.Model, c.View.Id, Rebars.Class))
            if (!vis.Hides(e) && BarMark(c, st, e, hidden, labels) is { } mk) marks.Add(mk);
        foreach (var e in Rebars.On(c.Model, c.View.Id, Rebars.RunClass))
            if (!vis.Hides(e) && RunMark(c, st, e, hidden, labels) is { } mk) marks.Add(mk);
        // The stirrups the beams' and columns' types are configured with, projected as the view lies to each axis.
        if (!vis.Stirrups) marks.AddRange(TypeStirrups.Marks(c, st, labels));
        // Bars drawn on other views, where they stand in space: dots where they run into this view, lines along.
        marks.AddRange(Rebar3D.Marks(c, st, labels, vis.Hides));
        if (!vis.Longitudinal) marks.AddRange(ColumnBars.Marks(c, st, labels));
        // The piles' cages (decision 1035): their bars and spirals by the same subcategories.
        marks.AddRange(PileBars.Marks(c, st, vis));
        // The rebar sets (decision 730), wherever their hosts are seen.
        if (!vis.Sets) marks.AddRange(RebarSets.Marks(c, st, labels, vis.Hides));
        RebarLabels.Draw(c, st, labels);
        return marks;
    }

    static double Width(RebarSpec s, ViewContext c) => Math.Max(0.25, s.Diameter * 1000 / c.Scale);
    static string Color(RebarSettings st, RebarSpec s) => st.ColorByDiameter ? RebarShapes.ColorOf(s.Diameter) : "#000000";

    static ViewMark? BarMark(ViewContext c, RebarSettings st, Entity e, HashSet<string> hidden, List<LabelRequest> labels)
    {
        var s = Rebars.SpecOf(e);
        var layer = e.Str("layer") ?? RebarShapes.Def(s.Shape).Layer;
        if (hidden.Contains(layer)) return null;
        var at = Rebars.At(e);
        var mk = new ViewMark(e.Id);
        var color = Color(st, s);
        var width = Width(s, c);
        var view = s.Shape == "dot" ? "section" : e.Str("view") ?? "front";
        var (nx, dx, ny, dy) = Rebars.Array(e);
        var chain = RebarShapes.Chain(RebarShapes.Segments(s).Select(x => RebarShapes.Place(s, at, x)).ToList());
        var ext = RebarShapes.Extent(s);
        var nominal = RebarShapes.Nominal(s).Select(p => RebarShapes.Place(s, at, p)).ToList();
        // The second piece of a split bar is drawn beside its lap (one diameter and half a millimetre of paper across the bar) so the lap reads;
        // where it stands in space (its snaps, grips, its copies across) does not move.
        var lapOffset = new Vec2(0, 0);
        if (e.NumOrNull("lapOffset") is { } lo && Math.Abs(lo) > 1e-9 && nominal.Count >= 2)
            lapOffset = (nominal[1] - nominal[0]).Normalized().Perp * (lo + Math.Sign(lo) * 0.5 * c.Mm);
        // Spread along a line in the drawing's plane (GitHub #341): every copy drawn where it stands, as an array's.
        var spread = Rebar3D.SpreadOffsets(c.Model, e, st);
        foreach (var shift in spread)
        for (var ix = 0; ix < nx; ix++)
            for (var iy = 0; iy < ny; iy++)
            {
                var off = new Vec2(ix * dx, iy * dy) + lapOffset + shift;
                switch (view)
                {
                    case "top":
                        mk.Line(RebarShapes.Place(s, at, new Vec2(ext.Min.X, 0)) + off, RebarShapes.Place(s, at, new Vec2(ext.Max.X, 0)) + off, layer, width, color);
                        break;
                    case "side":
                        mk.Line(RebarShapes.Place(s, at, new Vec2(0, ext.Min.Y)) + off, RebarShapes.Place(s, at, new Vec2(0, ext.Max.Y)) + off, layer, width, color);
                        break;
                    case "section":
                    {
                        var circle = ViewMark.Circle(at + off, Math.Max(s.Diameter / 2, 0.6 * c.Mm), 24);
                        mk.Fills.Add(([circle], color));
                        mk.Polyline(circle, true, layer, 0.18, color);
                        break;
                    }
                    default:
                        if (chain.Count >= 2) mk.Polyline(chain.Select(p => p + off).ToList(), false, layer, width, color);
                        break;
                }
            }
        mk.Snaps.AddRange(nominal.Count > 0 ? nominal : [at]);
        // Segment lengths written along the bar (mm), when the project asks.
        if (st.SegmentLengths && view == "front")
            for (var i = 0; i + 1 < nominal.Count; i++)
            {
                var (p, q) = (nominal[i], nominal[i + 1]);
                var u = (q - p).Normalized();
                var angle = Math.Atan2(u.Y, u.X) * 180 / Math.PI;
                var n = u.Perp;
                if (angle > 90 || angle <= -90) { angle += 180; n = -n; }
                mk.Text(new PenText((p + q) * 0.5 + n * (1.5 * c.Mm), RebarShapes.Mm((q - p).Length), st.TextHeight * 0.8, angle, "middle", "bottom"), color);
            }
        // The mark's balloon with its leader, and what the bar is: drawn with the view's other labels, beside what was drawn here.
        var drawn = mk.Lines.Where(l => l.Layer == layer).Select(l => (l.A, l.B)).ToList();
        var style = LabelStyle.Resolve("bars", st, element: RebarLabels.StyleOf(e));
        var text = style.Text(RebarLabels.FactsOf(e, s, st, Rebars.PiecesIn(c.Model, c.Services, c.Geometry, e, st).ToString(CultureInfo.InvariantCulture)), st.Notation);
        labels.Add(new LabelRequest(mk, e.Id, "label", style, text, Rebars.Mark(e), color, drawn, view == "section" ? [at] : [], view == "section" ? null : RebarLabels.AlongOf(drawn), Rebars.LabelPlaceOf(e)) { Own = true, MarkText = RebarMarks.TextOf(st, e) });
        // What the interface drags: the shape's grips where they stand now, its point and its label.
        var grips = new JsonArray(RebarShapes.Grips(s).Select(g => (JsonNode)new JsonObject { ["key"] = g.Key, ["at"] = Rebars.J(RebarShapes.Place(s, at, g.At)) }).ToArray());
        mk.Data = new JsonObject { ["grips"] = grips, ["at"] = Rebars.J(at) };
        // The spread line's ends, dragged onto a host's edge (GitHub #341).
        if (Rebar3D.SpreadLine.Of(e) is { } line) mk.Data["spread"] = new JsonObject { ["start"] = Rebars.J(line.Start), ["end"] = Rebars.J(line.End), ["copies"] = spread.Count };
        // Seen from the front, the anchors standing the cover outside the bar (decision 226): dragged onto the formwork's face.
        if (view == "front") mk.Data["anchors"] = AnchorsJson(s, at, RebarAnchors.CoverOf(c.Model, e, st).Cover);
        return mk;
    }

    /// <summary>The point of the drawn chain nearest to <paramref name="p"/> (on its segments, not only at its vertices); <paramref name="fallback"/> for an empty chain.</summary>
    internal static Vec2 Nearest(IReadOnlyList<Vec2> chain, Vec2 p, Vec2 fallback)
    {
        if (chain.Count == 0) return fallback;
        var best = chain[0];
        var bestD = (best - p).Length;
        for (var i = 0; i + 1 < chain.Count; i++)
        {
            var (a, b) = (chain[i], chain[i + 1]);
            var ab = b - a;
            var l2 = Vec2.Dot(ab, ab);
            var t = l2 < 1e-18 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / l2, 0, 1);
            var q = a + ab * t;
            var d = (q - p).Length;
            if (d < bestD) { bestD = d; best = q; }
        }
        return best;
    }

    static ViewMark? RunMark(ViewContext c, RebarSettings st, Entity e, HashSet<string> hidden, List<LabelRequest> labels)
    {
        var s = Rebars.SpecOf(e);
        var layer = e.Str("layer") ?? RebarShapes.Def(s.Shape).Layer;
        if (hidden.Contains(layer)) return null;
        var (path, positions, stepText, _) = Rebars.RunOf(e, s);
        if (path.Length < 1e-6) return null;
        var mk = new ViewMark(e.Id);
        var color = Color(st, s);
        var width = Width(s, c);
        var ext = RebarShapes.Extent(s);
        // Each bar seen across the path: a stirrup in a beam's section is a line as tall as it is (b), in plan as wide (a).
        var size = e.NumOrNull("size") ?? (s.Shape == "stirrup" ? s["b"] : Math.Max(ext.Max.Y - ext.Min.Y, ext.Max.X - ext.Min.X));
        var side = e.Num("side");
        // The bars it shows (decision 3480): the view's display for it, its own, the project's, all.
        List<double> drawn = [.. RebarDisplay.Of(e, "runs", st, c.View).Pick(positions.Count).Select(i => positions[i])];
        foreach (var st0 in drawn)
        {
            var (p, n) = (path.PointAt(st0), path.TangentAt(st0).Perp);
            mk.Line(p + n * (side - size / 2), p + n * (side + size / 2), layer, width, color);
        }
        // Fewer drawn than there are: the path dashed through them says the rest.
        if (drawn.Count < positions.Count) mk.Polyline(path.Line(0, path.Length, side), false, layer, 0.25, color, [3, 1.5]);
        // The label, drawn with the view's other labels: as a dimension string along the path outside the bars (every position a tick), or beside them.
        var style = LabelStyle.Resolve("runs", st, element: RebarLabels.StyleOf(e));
        var text = style.Text(RebarLabels.FactsOf(e, s, st, (positions.Count * Rebars.Count(e)).ToString(CultureInfo.InvariantCulture), stepText), st.Notation);
        var bars = mk.Lines.Where(l => l.Layer == layer).Select(l => (l.A, l.B)).ToList();
        labels.Add(new LabelRequest(mk, e.Id, "label", style, text, Rebars.Mark(e), color, bars, [], path.TangentAt(path.Length / 2).Normalized(), Rebars.LabelPlaceOf(e))
        { Own = true, MarkText = RebarMarks.TextOf(st, e), String = new LabelString(path, positions, side - size / 2, side + size / 2) });
        mk.Snaps.AddRange(positions.Select(p0 => path.PointAt(p0)));
        mk.Data = new JsonObject { ["positions"] = positions.Count };
        return mk;
    }

    // ─── Deletion ──────────────────────────────────────────────────────────

    /// <summary>A view deleted (or a storey, with its plan) takes the bars drawn on it: they are its annotations, drawn nowhere else.</summary>
    public bool Delete(ICommandContext ctx, string id)
    {
        if (ctx.Model.Get(id) is not { Class: Views.Class or IfcClass.BuildingStorey } gone) return false;
        var views = gone.Class == IfcClass.BuildingStorey ? new[] { "plan:" + id } : [id];
        foreach (var bar in ctx.Model.OfClass(Rebars.Class).Concat(ctx.Model.OfClass(Rebars.RunClass)).Where(b => views.Contains(b.Str("viewId"))).ToList())
            ctx.Remove(bar.Id);
        return false;
    }

    // ─── Placement ─────────────────────────────────────────────────────────

    public bool Handles(Entity e) => e.Class is Rebars.Class or Rebars.RunClass;

    public void Transform(ICommandContext ctx, Entity e, Placement2D t, IReadOnlySet<string> moving) => ctx.Replace(e.With(attrs: Carried(e, t)));

    public string? Copy(ICommandContext ctx, Entity e, Placement2D t)
    {
        var attrs = Carried(e, t);
        var copy = new Entity(ctx.NewId(), e.Class, e.Name, attrs);
        ctx.Add(copy);
        return copy.Id;
    }

    /// <summary>The bar's attributes carried by a plan transformation: its point, turn and mirror (a mirror flips its y and reflects its turn), a run's ends and rise, the label's point and elbow.</summary>
    static JsonObject Carried(Entity e, Placement2D t)
    {
        var attrs = e.CloneAttrs();
        if (e.Class == Rebars.Class)
        {
            attrs["at"] = Rebars.J(t.Point(Rebars.At(e)));
            var rot = e.Num("rotation");
            if (t.Mirrored)
            {
                attrs["rotation"] = Math.Round(2 * t.Axis * 180 / Math.PI - rot, 6);
                if (e.Bool("mirrorY")) attrs.Remove("mirrorY"); else attrs["mirrorY"] = true;
            }
            else attrs["rotation"] = Math.Round(rot + t.Turn * 180 / Math.PI, 6);
            if (Rebar3D.SpreadLine.Of(e) is { } line && attrs[Rebar3D.SpreadLine.Key] is JsonObject so)
            {
                so["start"] = Rebars.J(t.Point(line.Start));
                so["end"] = Rebars.J(t.Point(line.End));
            }
        }
        else
        {
            attrs["start"] = Rebars.J(t.Point(Rebars.P(e.Attrs["start"])));
            attrs["end"] = Rebars.J(t.Point(Rebars.P(e.Attrs["end"])));
            if (t.Mirrored && e.NumOrNull("rise") is { } rise) attrs["rise"] = -rise;
        }
        if (Rebars.LabelPlaceOf(e) is { } place && attrs[LabelStyle.Key] is JsonObject lo)
        {
            if (place.At is { } at) lo["at"] = Rebars.J(t.Point(at));
            if (place.Elbow is { } elbow) lo["elbow"] = Rebars.J(t.Point(elbow));
            if (place.Text is { } text) lo["text"] = Rebars.J(t.Point(text));
        }
        return attrs;
    }
}
