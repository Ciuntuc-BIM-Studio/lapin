using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Schedules;

/// <summary>
/// A field schedule's column: a field (any token of <see cref="FieldCatalog"/>) or a formula, its heading, how its values add up,
/// its unit and decimals; or, in place of the decimals, a number format of its own (<c>0.##</c>: at most two, as some of Lapin's
/// tables write them; audit S1). <paramref name="Level"/>: its numbers are levels (model z), written as the drawings write them
/// (decision 867): <c>project</c> (the project's datum), <c>relative</c> (to ±0.00), <c>absolute</c> (altitudes) or <c>both</c>;
/// none, a number as before. <paramref name="Merge"/>: its repeated values merge (forum topic 121, <see cref="ScheduleMerge"/>).
/// <paramref name="SheetHidden"/>: kept in the schedule's table (the editor, CSV, the workbook, formulas and sorts) but not drawn on
/// sheets, nor so in their PDF and DXF (decision 4883).
/// </summary>
public sealed record FieldColumn(string? Field, string? Formula, string? Heading, string? Aggregate, string? Unit, int? Decimals, string? Format = null, string? Level = null, bool Merge = false,
    bool SheetHidden = false)
{
    /// <summary>The level formats a column takes.</summary>
    public static readonly string[] Levels = [LevelDatum.Project, .. LevelDatum.Modes];

    public static readonly string[] Aggregates = ["sum", "avg", "min", "max", "count", "countDistinct", "first", "list", "rows"];

    /// <summary>What the column reads on an element: its field, or its formula as <c>= …</c>.</summary>
    public string Token => Formula != null ? "=" + Formula : Field ?? "";

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Field != null) o["field"] = Field;
        if (Formula != null) o["formula"] = Formula;
        if (Heading != null) o["heading"] = Heading;
        if (Aggregate != null) o["aggregate"] = Aggregate;
        if (Unit != null) o["unit"] = Unit;
        if (Decimals != null) o["decimals"] = Decimals;
        if (Format != null) o["format"] = Format;
        if (Level != null) o["level"] = Level;
        if (Merge) o["merge"] = true;
        if (SheetHidden) o["sheetHidden"] = true;
        return o;
    }
}

/// <summary>A field a field schedule's rows are put in order by (<see cref="FieldScheduleOptions.Sort"/>), smallest first unless <paramref name="Desc"/>.</summary>
public sealed record FieldSort(string Field, bool Desc = false)
{
    public JsonNode ToJson() => Desc ? new JsonObject { ["field"] = Field, ["desc"] = true } : JsonValue.Create(Field)!;
}

/// <summary>
/// A field schedule's options (<c>fields</c> on the schedule): its filter, the fields its rows are grouped by (none: a row per
/// element), its columns, its totals line and count column. What the shipped templates need to give the fixed schedules' tables
/// (audit S1, decision 615): <paramref name="Source"/>, the parts it lists instead of elements (<see cref="IPartSource"/>);
/// <paramref name="GroupColumns"/>, whether the grouping fields are shown first (false: only the columns, a group's value in a
/// column with <c>first</c>); <paramref name="Sort"/>, the fields the rows are put in order by (none: by their cells, left to
/// right), equal ones in the model's order; <paramref name="Subtotals"/>, a totals line per value of these fields after the
/// rows (or, with <paramref name="SubtotalsUnder"/>, each one under the rows of its value: a footer for each group, forum topic 121;
/// with several fields, a footer at each level, the first field's around the second's: decision 4881); <paramref name="GroupHeadings"/>, a heading
/// row over the rows of each value of the subtotal fields, at each level (decision 4881); <paramref name="Sheets"/>, only the elements
/// the views on these sheets show (their ids or numbers, or <see cref="ThisSheet"/>: the sheets the schedule is placed on; decision
/// 4885, <see cref="SheetShows"/>); <paramref name="TotalsAlways"/>, the totals line under a single row too (<c>"totals": "always"</c>);
/// <paramref name="MergeGroups"/>, the grouping fields' columns merge their repeated values (forum topic 121).
/// </summary>
public sealed record FieldScheduleOptions(ElementFilter? Filter, IReadOnlyList<string> GroupBy, IReadOnlyList<FieldColumn> Columns, bool Totals = true, bool Count = true,
    string? Source = null, bool GroupColumns = true, IReadOnlyList<FieldSort>? Sort = null, IReadOnlyList<string>? Subtotals = null, bool TotalsAlways = false, bool MergeGroups = false,
    bool Links = false, bool SubtotalsUnder = false, bool GroupHeadings = false, IReadOnlyList<string>? Sheets = null)
{
    /// <summary>In <see cref="Sheets"/>: each sheet the schedule itself is placed on.</summary>
    public const string ThisSheet = "this";
    public const int MaxSheets = 64;

    public IReadOnlyList<string> SheetsBy => Sheets ?? [];

    /// <summary>The field a linked element's row names its link by (its name); empty on the project's own rows.</summary>
    public const string LinkField = "link";

    public const string Key = "fields";
    public const int MaxColumns = 64, MaxGroups = 8;

    public IReadOnlyList<FieldSort> SortBy => Sort ?? [];
    public IReadOnlyList<string> SubtotalsBy => Subtotals ?? [];

    /// <summary>Without columns: its kind, type and name.</summary>
    public static readonly FieldColumn[] DefaultColumns = [new("class", null, "Kind", null, null, null), new("type", null, "Type", null, null, null), new("name", null, "Name", null, null, null)];

    public static FieldScheduleOptions Of(Entity? schedule) => Read(schedule?.Attrs[Key]);

    static int? Int(JsonNode? n) => Json.Number(n) is { } v ? (int)Math.Clamp(Math.Round(v), 0, 9) : null;
    static string? Text(JsonNode? n) => n is JsonValue jv && jv.TryGetValue<string>(out var t) && t.Trim() is { Length: > 0 } s ? s : null;
    static bool Flag(JsonNode? n, bool fallback) => n is JsonValue v && v.TryGetValue<bool>(out var b) ? b : fallback;

    /// <summary>Its formula's body, without the equals sign or the braces it may be written with.</summary>
    static string? FormulaBody(string? f) => f == null ? null : ElementFields.FormulaOf(f) ?? (f.Trim() is { Length: > 0 } t ? t : null);

    static FieldColumn? Column(JsonNode? n)
    {
        if (n is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0)
            return ElementFields.FormulaOf(s) is { } fs ? new(null, fs, null, null, null, null) : new(s.Trim(), null, null, null, null, null);
        if (n is not JsonObject o) return null;
        var formula = FormulaBody(Text(o["formula"]));
        var field = formula == null ? Text(o["field"]) : null;
        if (field != null && ElementFields.FormulaOf(field) is { } ff) (formula, field) = (ff, null);
        if (field == null && formula == null) return null;
        var aggregate = Text(o["aggregate"]) is { } ag ? FieldColumn.Aggregates.FirstOrDefault(x => string.Equals(x, ag, StringComparison.OrdinalIgnoreCase)) : null;
        return new(field, formula, Text(o["heading"]), aggregate, Text(o["unit"]), Int(o["decimals"]), Text(o["format"]) is { } fmt && IsFormat(fmt) ? fmt : null,
            Text(o["level"]) is { } lv && FieldColumn.Levels.Contains(lv) ? lv : null, Flag(o["merge"], false), Flag(o["sheetHidden"], false));
    }

    /// <summary>Whether a column's format is a plain number format: zeros, hashes, one point, a thousands comma (nothing else is taken).</summary>
    public static bool IsFormat(string f) => f.Length <= 24 && f.All(c => c is '0' or '#' or '.' or ',') && f.Count(c => c == '.') <= 1 && f.Contains('0');

    static FieldSort? SortOf(JsonNode? n) =>
        Text(n) is { } s ? new FieldSort(s)
        : n is JsonObject o && Text(o["field"]) is { } f ? new FieldSort(f, Flag(o["desc"], false)) : null;

    static List<string> SheetList(JsonNode? n) => (n as JsonArray ?? []).Select(x => Text(x)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxSheets).ToList();

    static List<string> Fields(JsonNode? n) => (n as JsonArray ?? []).Select(x => Text(x)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxGroups).ToList();

    /// <summary>The options as stored (what does not read left out).</summary>
    public static FieldScheduleOptions Read(JsonNode? n)
    {
        if (n is not JsonObject o) return new(null, [], DefaultColumns);
        var groups = Fields(o["groupBy"]);
        var columns = (o["columns"] as JsonArray ?? []).Select(Column).OfType<FieldColumn>().Take(MaxColumns).ToList();
        var sort = (o["sort"] as JsonArray ?? []).Select(SortOf).OfType<FieldSort>().Take(MaxGroups).ToList();
        var subtotals = Fields(o["subtotals"]);
        var always = Text(o["totals"]) is { } t && t.Equals("always", StringComparison.OrdinalIgnoreCase);
        return new(ElementFilter.Read(o["filter"]), groups, columns.Count > 0 ? columns : DefaultColumns, always || Flag(o["totals"], true), Flag(o["count"], true),
            Text(o["source"]), Flag(o["groupColumns"], true), sort.Count > 0 ? sort : null, subtotals.Count > 0 ? subtotals : null, always, Flag(o["mergeGroups"], false), Flag(o["links"], false), Flag(o["subtotalsUnder"], false),
            Flag(o["groupHeadings"], false), SheetList(o["sheets"]) is { Count: > 0 } sh ? sh : null);
    }

    /// <summary>The options as a command gives them, checked: each column a field or a formula that reads, an aggregate Lapin knows.</summary>
    public static FieldScheduleOptions Check(JsonNode? n)
    {
        if (n is null) return new(null, [], DefaultColumns);
        if (n is not JsonObject o) throw new CommandException("A field schedule's options are an object: {filter, groupBy, columns, totals}.");
        ElementFilter.Check(o["filter"]);
        if (o["groupBy"] is not null and not JsonArray) throw new CommandException("groupBy is a list of fields.");
        if ((o["groupBy"] as JsonArray)?.Count > MaxGroups) throw new CommandException($"A schedule groups by at most {MaxGroups} fields.");
        foreach (var key in new[] { "sort", "subtotals" })
        {
            if (o[key] is not null and not JsonArray) throw new CommandException($"{key} is a list of fields.");
            if ((o[key] as JsonArray)?.Count > MaxGroups) throw new CommandException($"A schedule takes at most {MaxGroups} fields in {key}.");
        }
        if (o["totals"] is JsonValue tv && !tv.TryGetValue<bool>(out _) && !string.Equals(Text(tv), "always", StringComparison.OrdinalIgnoreCase))
            throw new CommandException("totals is true, false or \"always\".");
        if (o["sheets"] is not null and not JsonArray) throw new CommandException("sheets is a list of sheets, by their ids or numbers, or \"this\" (the sheets the schedule is placed on).");
        if ((o["sheets"] as JsonArray)?.Count > MaxSheets) throw new CommandException($"A schedule takes at most {MaxSheets} sheets.");
        if (o["source"] is not null && Text(o["source"]) == null) throw new CommandException("source names the parts a schedule lists (timber, plants…).");
        if (o["links"] is not null and not JsonValue || o["links"] is JsonValue lk && !lk.TryGetValue<bool>(out _)) throw new CommandException("links is true or false: whether the schedule lists the elements of links held apart.");
        var columns = o["columns"] as JsonArray ?? [];
        if (o["columns"] is not null and not JsonArray) throw new CommandException("columns is a list: [{field | formula, heading, aggregate, unit, decimals}].");
        if (columns.Count > MaxColumns) throw new CommandException($"A schedule has at most {MaxColumns} columns.");
        foreach (var c in columns)
        {
            if (Column(c) is not { } col) throw new CommandException("A column reads a field or a formula: {field} or {formula}.");
            if (c is JsonObject co && Text(co["aggregate"]) is { } ag && !FieldColumn.Aggregates.Contains(ag, StringComparer.OrdinalIgnoreCase))
                throw new CommandException($"„{ag}”: a column adds up by {string.Join(", ", FieldColumn.Aggregates)}.");
            if (col.Formula != null) GroupSums.Check(col.Formula);
            if (col.Formula != null && !ParamFormulas.IsTemplate(col.Formula)) ParamFormulas.Check(GroupSums.Probe(col.Formula));
            if (c is JsonObject cf && Text(cf["format"]) is { } fmt && !IsFormat(fmt)) throw new CommandException($"„{fmt}”: a column's format is written with 0, # and a point (0.00, 0.##).");
            if (c is JsonObject cl && Text(cl["level"]) is { } lv && !FieldColumn.Levels.Contains(lv)) throw new CommandException($"„{lv}”: a level column is written as the project's (project), relative, absolute or both.");
        }
        foreach (var x in o["groupBy"] as JsonArray ?? []) if (ElementFields.FormulaOf(Text(x) ?? "") is { } gf) ParamFormulas.Check(gf);
        return Read(o);
    }

    /// <summary>Checked against the product: the parts it lists are ones a module of it gives.</summary>
    public FieldScheduleOptions CheckSource(IServices services) =>
        Source == null || services.All<IPartSource>().Any(p => p.Source == Source) ? this
            : throw new CommandException($"This edition has no parts „{Source}” to list (they come with the module that makes them).");

    public JsonObject ToJson()
    {
        var o = new JsonObject();
        if (Source != null) o["source"] = Source;
        if (Filter is { IsEmpty: false } f) o["filter"] = f.ToJson();
        if (GroupBy.Count > 0) o["groupBy"] = new JsonArray([.. GroupBy.Select(x => (JsonNode)x)]);
        o["columns"] = new JsonArray([.. Columns.Select(c => (JsonNode)c.ToJson())]);
        if (!GroupColumns) o["groupColumns"] = false;
        if (Links) o["links"] = true;
        if (SortBy.Count > 0) o["sort"] = new JsonArray([.. SortBy.Select(x => x.ToJson())]);
        if (SubtotalsBy.Count > 0) o["subtotals"] = new JsonArray([.. SubtotalsBy.Select(x => (JsonNode)x)]);
        if (TotalsAlways) o["totals"] = "always";
        else if (!Totals) o["totals"] = false;
        if (SubtotalsUnder && SubtotalsBy.Count > 0) o["subtotalsUnder"] = true;
        if (GroupHeadings && SubtotalsBy.Count > 0) o["groupHeadings"] = true;
        if (SheetsBy.Count > 0) o["sheets"] = new JsonArray([.. SheetsBy.Select(x => (JsonNode)x)]);
        if (!Count) o["count"] = false;
        if (MergeGroups && GroupBy.Count > 0) o["mergeGroups"] = true;
        return o;
    }
}

/// <summary>
/// A schedule of the user's own (docs/plan-user-extensibility.md, „Extrase și câmpuri configurabile”): the elements a filter
/// takes — native ones and those of IFC, Fragments and BIM Open Schema files alike —, one row each or a row per value of the
/// fields it groups by, and columns of any field (<see cref="FieldCatalog"/>: attributes, quantities, parameters, the property
/// sets a file gave, scopes, the office's aliases) or formula, each added up as it says (sum, average, min, max, count, distinct
/// count, first, the list of its values), with a totals line. A schedule like any: on sheets, CSV, XLSX, charts, columns and rows
/// of its own, cells typed over, sorted by a column. Its options are the schedule's <c>fields</c> (<see cref="FieldScheduleOptions"/>).
/// </summary>
public sealed class FieldSchedule : IScheduleSource
{
    public const string KindId = "fields";
    public string Kind => KindId;
    public const string Title = "Field schedule";
    public string Label => Title;

    public ScheduleGrid Grid(IQueryContext q) => Table(q, null);
    public ScheduleGrid Grid(IQueryContext q, Entity schedule) => Table(q, schedule);

    static readonly StringComparer Natural = NaturalOrder.IgnoreCase;

    /// <summary>A unit a column may show its numbers in, by its factor from SI; another unit is only written in its heading.</summary>
    static readonly Dictionary<string, double> Units = new(StringComparer.Ordinal)
    {
        ["m"] = 1, ["cm"] = 100, ["mm"] = 1000, ["km"] = 0.001, ["m²"] = 1, ["m2"] = 1, ["cm²"] = 1e4, ["mm²"] = 1e6, ["ha"] = 1e-4,
        ["m³"] = 1, ["m3"] = 1, ["dm³"] = 1000, ["l"] = 1000, ["L"] = 1000, ["cm³"] = 1e6, ["kg"] = 1, ["t"] = 0.001,
        // Imperial (in-app report #229, decision 1131): feet, inches, square and cubic feet and yards, acres, US gallons, pounds.
        ["ft"] = 1 / 0.3048, ["in"] = 1 / 0.0254, ["yd"] = 1 / 0.9144, ["ft²"] = Lapin.Drawing.ProjectQuantities.SquareFeet, ["ft2"] = Lapin.Drawing.ProjectQuantities.SquareFeet, ["sq ft"] = Lapin.Drawing.ProjectQuantities.SquareFeet,
        ["in²"] = 1 / (0.0254 * 0.0254), ["yd²"] = 1 / (0.9144 * 0.9144), ["ac"] = 1 / 4046.8564224,
        ["ft³"] = Lapin.Drawing.ProjectQuantities.CubicFeet, ["ft3"] = Lapin.Drawing.ProjectQuantities.CubicFeet, ["cu ft"] = Lapin.Drawing.ProjectQuantities.CubicFeet, ["yd³"] = Lapin.Drawing.ProjectQuantities.CubicYards, ["yd3"] = Lapin.Drawing.ProjectQuantities.CubicYards,
        ["cu yd"] = Lapin.Drawing.ProjectQuantities.CubicYards, ["in³"] = 1 / Math.Pow(0.0254, 3), ["gal"] = 1 / 0.003785411784, ["lb"] = 1 / 0.45359237,
    };

    /// <summary>
    /// A field's heading: its name, capitalised, the set it is in left out (<c>Pset_Firma.CodLucrare</c>: CodLucrare); a scope's
    /// kept (<c>storey.name</c>); <c>class</c> is the Kind.
    /// </summary>
    public static string FieldHeading(string field)
    {
        var f = field.Trim();
        if (f.Equals("class", StringComparison.OrdinalIgnoreCase)) return "Kind";
        if (f.Contains('{') || f.StartsWith('=')) return f;
        var dot = f.IndexOf('.');
        if (dot > 0 && !ParamScopes.IsScope(f[..dot])) f = f[(f.LastIndexOf('.') + 1)..];
        return f.Length > 0 ? char.ToUpperInvariant(f[0]) + f[1..] : f;
    }

    static string HeadingOf(FieldColumn c)
    {
        var h = c.Heading ?? (c.Formula != null ? "= " + c.Formula : FieldHeading(c.Field!));
        return c.Unit != null && !h.Contains('(') ? $"{h} ({c.Unit})" : h;
    }

    sealed class Bucket
    {
        public readonly List<string> Ids = [];
        public string[] Cells = [];
        public List<FieldValue>[] Values = [];
        public FieldValue[] Sort = [];
    }

    /// <summary>
    /// What the schedule's rows are read from: each element the filter takes, or, listing parts (<see cref="FieldScheduleOptions.Source"/>),
    /// each part of theirs, read through its element (<see cref="ElementFields.Own"/>), keyed by the element's id and the part's.
    /// </summary>
    public static List<(string Id, ElementFields Fields)> Items(IQueryContext q, FieldScheduleOptions o, string units, Entity? schedule = null)
    {
        var elements = ElementFilter.Elements(q, o.Filter, units);
        // Only what the views on its sheets show (decision 4885), resolved as their drawings show it.
        if (o.SheetsBy.Count > 0)
        {
            var shown = SheetShows.Of(q, o.SheetsBy, schedule);
            elements.RemoveAll(e => !shown.Contains(e.Id));
        }
        // Of each design option set, the option the schedule shows (its primary on Automatic, or every option: docs/plan-design-options.md, O4).
        if (DesignOptions.Any(q.Model)) elements.RemoveAll(e => !DesignOptions.ListedIn(q.Model, schedule, e));
        if (o.Source == null) return [.. elements.Select(e => (e.Id, new ElementFields(q, e, units))), .. o.Links ? LinkedItems(q, o, units) : []];
        var sources = q.Services.All<IPartSource>().Where(p => p.Source == o.Source).ToList();
        var items = new List<(string, ElementFields)>();
        foreach (var e in elements)
            foreach (var source in sources)
                foreach (var part in source.PartsOf(q, e))
                    items.Add((e.Id + "#" + part.Key, new ElementFields(q, e, units) { Own = part.Fields }));
        // Parts of entities a schedule does not list (bars drawn on views), when the filter takes their owner.
        var ctx = o.Filter != null ? new ElementFilter.Context(q, units: units) : null;
        foreach (var source in sources)
            foreach (var (owner, part) in source.LooseParts(q))
                if ((o.Filter == null || o.Filter.Matches(ctx!, owner, new ElementFields(q, owner, units))) && (!DesignOptions.Any(q.Model) || DesignOptions.ListedIn(q.Model, schedule, owner)))
                    items.Add((owner.Id + "#" + part.Key, new ElementFields(q, owner, units) { Own = part.Fields }));
        return items;
    }

    /// <summary>
    /// The elements of the project's links held apart that the filter takes (docs/plan-federation-chunks.md, S2b), read-only rows
    /// read from each link's source, keyed by (linkId, GlobalId) as <c>linkId#GlobalId</c>, their link's name in
    /// <see cref="FieldScheduleOptions.LinkField"/>; a source placed by many links listed once per link. Only when the schedule asks
    /// (<see cref="FieldScheduleOptions.Links"/>).
    /// </summary>
    static IEnumerable<(string Id, ElementFields Fields)> LinkedItems(IQueryContext q, FieldScheduleOptions o, string units)
    {
        foreach (var link in Lapin.Platform.Links.All(q.Model).Where(LinkedModels.IsSeparate))
        {
            if (LinkedModels.Of(link, q.ProjectPath) is not { } s || LinkedModels.SeedOf(link) is not { } seed) continue;
            var sq = s.Session.Reader;
            var ids = LinkedModels.IdsOf(s, seed);
            var own = new Dictionary<string, FieldValue>(StringComparer.OrdinalIgnoreCase) { [FieldScheduleOptions.LinkField] = FieldValue.OfText(link.Name) };
            List<Entity> taken;
            lock (s) taken = ElementFilter.Elements(sq, o.Filter, units);
            foreach (var e in taken)
                if (ids.Gids.TryGetValue(e.Id, out var gid)) yield return (LinkedModels.KeyOf(link.Id, gid), new ElementFields(sq, e, units) { Own = own });
        }
    }

    static readonly IComparer<FieldValue> ValueOrder = Comparer<FieldValue>.Create((a, b) =>
    {
        if (a.Exists != b.Exists) return a.Exists ? -1 : 1;
        return a.Number is { } na && b.Number is { } nb && (a.Text == null || FieldValue.StrictNumber(a.Text) != null) && (b.Text == null || FieldValue.StrictNumber(b.Text) != null)
            ? na.CompareTo(nb) : Natural.Compare(a.Shown, b.Shown);
    });

    static ScheduleGrid Table(IQueryContext q, Entity? schedule)
    {
        var o = FieldScheduleOptions.Of(schedule);
        var units = DraftingResources.Book(q.Model).Units;
        var items = Items(q, o, units, schedule);
        var columns = o.Columns;
        var grouped = o.GroupBy.Count > 0;
        var buckets = new Dictionary<string, Bucket>(StringComparer.Ordinal);
        // A bucket per value of the subtotal fields at each level (the first field's values, then the first two's…: decision 4881);
        // the last level is every field's, the lines a schedule made before S2 shows.
        var levels = o.SubtotalsBy.Select(_ => new Dictionary<string, Bucket>(StringComparer.Ordinal)).ToList();
        var subtotals = levels.Count > 0 ? levels[^1] : new Dictionary<string, Bucket>(StringComparer.Ordinal);
        var subOfRow = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var all = Enumerable.Range(0, columns.Count).Select(_ => new List<FieldValue>()).ToArray();
        Bucket NewBucket(string[] cells) => new() { Cells = cells, Values = [.. Enumerable.Range(0, columns.Count).Select(_ => new List<FieldValue>())] };
        // Group sums in the formulas (decision 4882): worked out before the rows, each formula then reads them as numbers.
        var sums = GroupSums.Of(items, o);
        for (var n = 0; n < items.Count; n++)
        {
            var (id, f) = items[n];
            var groupCells = o.GroupBy.Select(g => f.Value(g) is { Exists: true } v ? v.Shown : "—").ToArray();
            var key = grouped ? string.Join("\u001f", groupCells) : id;
            if (!buckets.TryGetValue(key, out var b))
            {
                buckets[key] = b = NewBucket(groupCells);
                b.Sort = [.. o.SortBy.Select(x => f.Value(x.Field))];
            }
            var subs = new List<Bucket>(levels.Count);
            if (o.SubtotalsBy.Count > 0)
            {
                var subCells = o.SubtotalsBy.Select(g => f.Value(g) is { Exists: true } v ? v.Shown : "").ToArray();
                for (var l = 0; l < levels.Count; l++)
                {
                    var subKey = string.Join("\u001f", subCells.Take(l + 1));
                    if (!levels[l].TryGetValue(subKey, out var sub)) levels[l][subKey] = sub = NewBucket(subCells[..(l + 1)]);
                    sub.Ids.Add(id);
                    subs.Add(sub);
                }
                subOfRow.TryAdd(grouped ? string.Join("|", groupCells) : id, subCells);
            }
            b.Ids.Add(id);
            for (var i = 0; i < columns.Count; i++)
            {
                var v = f.Value(sums?.Token(i, n) ?? columns[i].Token);
                b.Values[i].Add(v);
                foreach (var sub in subs) sub.Values[i].Add(v);
                all[i].Add(v);
            }
        }
        // A column is of numbers when every value it has is one; its aggregate by default: numbers summed, texts listed.
        var numeric = all.Select(vs => vs.Any(v => v.Exists) && vs.Where(v => v.Exists).All(v => v.IsNumber)).ToArray();
        // A level column is never added up: its values listed, none in the totals line.
        string AggregateOf(int i) => columns[i].Aggregate ?? (numeric[i] && columns[i].Level == null ? "sum" : "list");
        // Levels as the drawings write them (decision 867): the project's datum, or the mode the column says.
        var book = DraftingResources.Book(q.Model);
        var datum = columns.Any(c => c.Level != null) ? LevelDatum.Of(q.Model) : null;

        string Number(int i, double v, bool whole = false)
        {
            var c = columns[i];
            if (!whole && c.Level != null && datum != null)
            {
                var ld = datum.As(c.Level);
                return c.Decimals is { } dd ? ld.TextWith(v, x => LevelDatum.Number(x, dd, false)) : ld.Text(v, book);
            }
            if (!whole && c.Unit != null && Units.TryGetValue(c.Unit, out var factor)) v *= factor;
            if (whole) return Math.Round(v).ToString("0", CultureInfo.InvariantCulture);
            // Decimals as Lapin's tables write them ("0.00": a half rounded as the number reads to 15 digits, not as it is stored).
            if (c.Format != null) return v.ToString(c.Format, CultureInfo.InvariantCulture);
            return c.Decimals is { } d ? v.ToString(d == 0 ? "0" : "0." + new string('0', d), CultureInfo.InvariantCulture) : Expr.Format(v, null);
        }

        // Its number when it is shown as one: a number, or a text the column reads as one (its unit, decimals, format or level);
        // a text that only looks like one („001”, „1.10”) keeps its text (decision 4910).
        double? AsNumber(int i, FieldValue v) =>
            v.Number is { } n && (v.IsNumber || columns[i].Unit != null || columns[i].Decimals != null || columns[i].Format != null || columns[i].Level != null) ? n : null;

        string Cell(int i, List<FieldValue> vs, bool total)
        {
            var present = vs.Where(v => v.Exists).ToList();
            var numbers = present.Where(v => v.Number != null).Select(v => v.Number!.Value).ToList();
            switch (AggregateOf(i))
            {
                case "rows": return vs.Count.ToString(CultureInfo.InvariantCulture);
                case "count": return present.Count.ToString(CultureInfo.InvariantCulture);
                case "countDistinct": return present.Select(v => v.Shown).Distinct(StringComparer.OrdinalIgnoreCase).Count().ToString(CultureInfo.InvariantCulture);
                case "sum": return numbers.Count == 0 ? "" : Number(i, numbers.Sum());
                case "avg": return numbers.Count == 0 ? "" : Number(i, numbers.Average());
                case "min": return numbers.Count > 0 && numbers.Count == present.Count ? Number(i, numbers.Min()) : present.Select(v => v.Shown).Order(Natural).FirstOrDefault() ?? "";
                case "max": return numbers.Count > 0 && numbers.Count == present.Count ? Number(i, numbers.Max()) : present.Select(v => v.Shown).Order(Natural).LastOrDefault() ?? "";
            }
            if (total) return "";
            if (AggregateOf(i) == "first" || present.Count <= 1)
                return present.FirstOrDefault() is { Exists: true } first ? AsNumber(i, first) is { } n ? Number(i, n) : first.Shown : "";
            // In order as the rows are (numbers as numbers, text in natural order: 1, 2, 10, not 1, 10, 2), each once.
            return string.Join(", ", present.Order(ValueOrder).Select(v => AsNumber(i, v) is { } n ? Number(i, n) : v.Shown).Distinct(StringComparer.OrdinalIgnoreCase));
        }

        var shownGroups = o.GroupColumns ? o.GroupBy.Count : 0;
        var count = grouped && o.Count;
        var rows = new List<(string Key, List<string> Cells, FieldValue[] Sort)>();
        foreach (var (key, b) in buckets)
        {
            var cells = new List<string>(o.GroupColumns ? b.Cells : []);
            if (count) cells.Add(b.Ids.Count.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < columns.Count; i++)
                cells.Add(grouped ? Cell(i, b.Values[i], false) : Single(i, b.Values[i][0]));
            rows.Add((grouped ? string.Join("|", b.Cells) : key, cells, b.Sort));
        }

        string Single(int i, FieldValue v) => !v.Exists ? "" : AsNumber(i, v) is { } n ? Number(i, n) : v.Shown;

        // Rows in the order of their cells, left to right (a group's "—" after the rest), as a person sorts them.
        int Compare((string Key, List<string> Cells, FieldValue[] Sort) x, (string Key, List<string> Cells, FieldValue[] Sort) y)
        {
            for (var i = 0; i < Math.Min(x.Cells.Count, y.Cells.Count); i++)
            {
                var (a, b) = (x.Cells[i], y.Cells[i]);
                if (i < shownGroups && (a == "—") != (b == "—")) return a == "—" ? 1 : -1;
                var c = FieldValue.StrictNumber(a) is { } na && FieldValue.StrictNumber(b) is { } nb ? na.CompareTo(nb) : Natural.Compare(a, b);
                if (c != 0) return c;
            }
            return 0;
        }
        // Or by the fields the schedule names, equal ones in the model's order.
        int BySort((string Key, List<string> Cells, FieldValue[] Sort) x, (string Key, List<string> Cells, FieldValue[] Sort) y)
        {
            for (var k = 0; k < o.SortBy.Count; k++)
            {
                var (a, b) = (x.Sort[k], y.Sort[k]);
                var c = ValueOrder.Compare(a, b);
                if (c != 0) return o.SortBy[k].Desc && a.Exists && b.Exists ? -c : c;
            }
            return 0;
        }
        if (o.SortBy.Count > 0) rows = [.. rows.Order(Comparer<(string, List<string>, FieldValue[])>.Create((x, y) => BySort(x, y)))];
        else rows.Sort(Compare);

        var headings = new List<string>(o.GroupColumns ? [.. o.GroupBy.Select(g => HeadingOf(new FieldColumn(g, null, null, null, null, null)))] : []);
        if (count) headings.Add("Count");
        headings.AddRange(columns.Select(HeadingOf));
        // Headings name the columns (typed cells, charts): one named twice is numbered.
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < headings.Count; i++)
        {
            var n = seen[headings[i]] = seen.GetValueOrDefault(headings[i]) + 1;
            if (n > 1) headings[i] = $"{headings[i]} {n}";
        }

        var grid = rows.Select(r => (IReadOnlyList<string>)r.Cells).ToList();
        var keys = rows.Select(r => (string?)r.Key).ToList();

        // A totals line per value of the subtotal fields (a section and grade of timber), after the rows: those fields' values in
        // their columns, the rest added up as the totals line adds them, „Total” in the first column that is none of them.
        // A field of the line's level or one around it shows its value; a deeper one's column is added up as the others.
        int SubIndex(string? field) => field == null ? -1 : o.SubtotalsBy.ToList().FindIndex(x => string.Equals(x, field, StringComparison.OrdinalIgnoreCase));
        static int ByCells(Bucket x, Bucket y)
        {
            for (var i = 0; i < x.Cells.Length; i++) { var c = ValueOrder.Compare(FieldValue.OfText(x.Cells[i]), FieldValue.OfText(y.Cells[i])); if (c != 0) return c; }
            return 0;
        }
        string[] SubLine(Bucket sub)
        {
            bool IsSubtotal(string? field) => SubIndex(field) is var k && k >= 0 && k < sub.Cells.Length;
            string SubValue(string field) => sub.Cells[SubIndex(field)];
            var line = new List<(string Text, bool Value)>(o.GroupColumns ? o.GroupBy.Select(g => IsSubtotal(g) ? (SubValue(g), true) : ("", false)) : []);
            if (count) line.Add((sub.Ids.Count.ToString(CultureInfo.InvariantCulture), false));
            for (var i = 0; i < columns.Count; i++) line.Add(IsSubtotal(columns[i].Field) ? (SubValue(columns[i].Field!), true) : (Cell(i, sub.Values[i], true), false));
            var label = line.FindIndex(x => !x.Value);
            if (label >= 0) line[label] = ("Total", false);
            return [.. line.Select(x => x.Text)];
        }
        var nest = rows.Count > 0 && o.SubtotalsBy.Count > 0 && (o.SubtotalsUnder || o.GroupHeadings);
        if (nest)
        {
            // The rows of a value of the subtotal fields together (in the order the rows are in), level by level: the first field's
            // values around the second's (decision 4881); a heading over each group's rows when asked, its totals line right after them.
            var under = new List<IReadOnlyList<string>>();
            var underKeys = new List<string?>();
            var cellsOf = Enumerable.Range(0, rows.Count).Select(r => subOfRow.GetValueOrDefault(rows[r].Key) ?? [.. o.SubtotalsBy.Select(_ => "")]).ToArray();
            void Emit(int level, string[] prefix, List<int> taken)
            {
                if (level == levels.Count) { foreach (var r in taken) { under.Add(grid[r]); underKeys.Add(keys[r]); } return; }
                foreach (var sub in levels[level].Values.Where(b => b.Cells.Take(level).SequenceEqual(prefix, StringComparer.Ordinal)).OrderBy(x => x, Comparer<Bucket>.Create(ByCells)))
                {
                    var value = sub.Cells[level];
                    var mine = taken.Where(r => string.Equals(cellsOf[r][level], value, StringComparison.Ordinal)).ToList();
                    if (mine.Count == 0) continue;
                    if (o.GroupHeadings)
                    {
                        var heading = Enumerable.Repeat("", headings.Count).ToList();
                        heading[0] = value.Length > 0 ? value : "—";
                        under.Add(heading); underKeys.Add(ScheduleGrid.HeadingKey + string.Join("\u001f", sub.Cells));
                    }
                    Emit(level + 1, sub.Cells, mine);
                    if (o.SubtotalsUnder) { under.Add(SubLine(sub)); underKeys.Add(null); }
                }
            }
            Emit(0, [], [.. Enumerable.Range(0, rows.Count)]);
            grid = under; keys = underKeys;
        }
        if (rows.Count > 0 && !(nest && o.SubtotalsUnder))
            foreach (var sub in subtotals.Values.OrderBy(x => x, Comparer<Bucket>.Create(ByCells)))
            {
                grid.Add(SubLine(sub));
                keys.Add(null);
            }

        if (o.Totals && (rows.Count > 1 || o.TotalsAlways && rows.Count > 0))
        {
            var total = new List<string>(Enumerable.Repeat("", shownGroups));
            if (count) total.Add(items.Count.ToString(CultureInfo.InvariantCulture));
            for (var i = 0; i < columns.Count; i++) total.Add(Cell(i, all[i], true));
            total[0] = "Total";
            grid.Add(total);
            keys.Add(null);
        }
        // The columns whose repeated values merge (forum topic 121): the grouping fields' when asked, then each column that says so.
        var merge = new List<int>();
        if (o.MergeGroups) merge.AddRange(Enumerable.Range(0, shownGroups));
        var first = shownGroups + (count ? 1 : 0);
        merge.AddRange(columns.Select((c, i) => (c, i)).Where(x => x.c.Merge).Select(x => first + x.i));
        // The columns hidden on sheets only (decision 4883).
        var hidden = columns.Select((c, i) => (c, i)).Where(x => x.c.SheetHidden).Select(x => first + x.i).ToList();
        return new ScheduleGrid(schedule?.Name ?? Title, headings, grid, keys) { Merge = merge.Count > 0 ? merge : null, SheetHidden = hidden.Count > 0 ? hidden : null };
    }

    // ------------------------------------------------------------ templates (.lapinschedule)

    public const string FileFormat = "lapin-schedule";

    /// <summary>
    /// A field schedule as a template (<c>.lapinschedule</c>, the computer's library): its name, its options with the filter's
    /// types, storeys, materials, groups and phases by their names (another project finds its own by them), its columns of its
    /// own and its charts.
    /// </summary>
    public static JsonObject Template(IModelView m, Entity s)
    {
        var options = FieldScheduleOptions.Of(s);
        if (options.Filter is { } f)
        {
            string NameOf(string id) => m.Get(id) is { } x ? ReferenceTypes.Name(x) ?? x.Name : id;
            var phases = ((Spatial.Project(m)?.Attrs["phases"] as JsonObject)?["phases"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            string PhaseName(string id) => phases.FirstOrDefault(p => (string?)p["id"] == id) is { } p ? (string?)p["name"] ?? id : id;
            options = options with
            {
                Filter = f with
                {
                    Types = [.. f.Types.Select(NameOf)], Storeys = [.. f.Storeys.Select(NameOf)], Materials = [.. f.Materials.Select(NameOf)],
                    Groups = [.. f.Groups.Select(NameOf)], Phases = [.. f.Phases.Select(PhaseName)],
                },
            };
        }
        // Its sheets by their numbers (decision 4885), „this” as it is.
        if (options.SheetsBy.Count > 0)
            options = options with { Sheets = [.. options.SheetsBy.Select(x => x != FieldScheduleOptions.ThisSheet && m.Get(x) is { Class: Lapin.Platform.Sheets.Class } sh ? sh.Str("number") is { Length: > 0 } nr ? nr : sh.Name : x)] };
        var o = new JsonObject { ["name"] = s.Name, [FieldScheduleOptions.Key] = options.ToJson() };
        if (s.Attrs["customColumns"] is JsonArray cc && cc.Count > 0) o["customColumns"] = cc.DeepClone();
        if (s.Attrs["charts"] is JsonArray ch && ch.Count > 0) o["charts"] = ch.DeepClone();
        return LibraryFile.Write(Spec, o, LibraryFile.SourceOf(m));
    }

    public static LibraryFile.Spec Spec => LibraryFile.Of(FileFormat);

    /// <summary>A template's text or object read and checked; refused when it is not one.</summary>
    public static JsonObject ReadTemplate(JsonNode? given)
    {
        var n = given;
        if (given is JsonValue v && v.TryGetValue<string>(out var text))
            try { n = JsonNode.Parse(text); } catch (JsonException) { throw new CommandException("That is not a schedule file (.lapinschedule)."); }
        if (n is not JsonObject given0 || (string?)given0["format"] != FileFormat) throw new CommandException("That is not a schedule file (.lapinschedule).");
        var o = LibraryFile.Read(given0, Spec).Root;
        FieldScheduleOptions.Check(o[FieldScheduleOptions.Key]);
        return o;
    }

    public static string TemplateText(JsonObject template) => template.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
}

/// <summary>
/// The group sums a field schedule's formula may name (docs/plan-schedules-2.md S3, decision 4882): <c>@total(field)</c>, the
/// field's sum over every row the schedule lists; <c>@group(field)</c>, its sum over the row's group: the value of every subtotal
/// field it has (the innermost footer's group), else its grouping's (<see cref="FieldScheduleOptions.GroupBy"/>), else the whole
/// schedule. Worked out on every ask, after the rows are read and before the formulas are (two passes), never stored; each
/// name is then read by the formula as a number. A value that is not a number adds nothing.
/// </summary>
public sealed class GroupSums
{
    /// <summary>Any name after an at sign (checked in an expression), and the sums' names with their field.</summary>
    static readonly Regex Any = new(@"@([A-Za-z_]\w*)(\s*\(\s*([^()]*?)\s*\))?", RegexOptions.CultureInvariant);
    static readonly Regex Name = new(@"@(total|group)\s*\(\s*([^()]*?)\s*\)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    /// <summary>Whether a formula names a group sum.</summary>
    public static bool Names(string formula) => formula.Contains('@') && Name.IsMatch(formula);

    /// <summary>Its names checked: each is <c>@total(field)</c> or <c>@group(field)</c>.</summary>
    public static void Check(string formula)
    {
        if (!formula.Contains('@')) return;
        // A text with fields in braces may hold an at sign of its own (an address): only the sums' names are its.
        var template = ParamFormulas.IsTemplate(formula);
        foreach (Match m in Any.Matches(formula))
        {
            var kind = m.Groups[1].Value;
            var sum = kind.Equals("total", StringComparison.OrdinalIgnoreCase) || kind.Equals("group", StringComparison.OrdinalIgnoreCase);
            if (!sum && template) continue;
            if (!sum)
                throw new CommandException($"„@{kind}”: a formula names the schedule's sum of a field as @total(field) and its group's as @group(field).");
            if (!m.Groups[2].Success || m.Groups[3].Value.Length == 0)
                throw new CommandException($"„@{kind}” names a field in brackets: @total(Area), @group(Area).");
        }
    }

    /// <summary>The formula with each name as a number, to check that it reads.</summary>
    public static string Probe(string formula) => Names(formula) ? Name.Replace(formula, "1") : formula;

    readonly IReadOnlyList<FieldColumn> _columns;
    readonly bool[] _named;
    readonly Dictionary<string, double> _total;
    readonly Dictionary<string, Dictionary<string, double>> _group;
    readonly string[] _groupOf;

    GroupSums(IReadOnlyList<FieldColumn> columns, bool[] named, Dictionary<string, double> total, Dictionary<string, Dictionary<string, double>> group, string[] groupOf) =>
        (_columns, _named, _total, _group, _groupOf) = (columns, named, total, group, groupOf);

    /// <summary>The sums the schedule's formulas name, over <paramref name="items"/>; null when none names one (every schedule made before).</summary>
    public static GroupSums? Of(IReadOnlyList<(string Id, ElementFields Fields)> items, FieldScheduleOptions o)
    {
        var named = o.Columns.Select(c => c.Formula != null && Names(c.Formula)).ToArray();
        if (!named.Any(x => x)) return null;
        var fields = o.Columns.Where((c, i) => named[i]).SelectMany(c => Name.Matches(c.Formula!).Select(m => m.Groups[2].Value)).Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var by = o.SubtotalsBy.Count > 0 ? o.SubtotalsBy : o.GroupBy;
        var total = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var group = new Dictionary<string, Dictionary<string, double>>(StringComparer.Ordinal);
        var groupOf = new string[items.Count];
        for (var n = 0; n < items.Count; n++)
        {
            var f = items[n].Fields;
            var key = groupOf[n] = string.Join("\u001f", by.Select(g => f.Value(g) is { Exists: true } v ? v.Shown : ""));
            if (!group.TryGetValue(key, out var mine)) group[key] = mine = new(StringComparer.OrdinalIgnoreCase);
            foreach (var x in fields)
            {
                var v = f.Value(x).Number ?? 0;
                total[x] = total.GetValueOrDefault(x) + v;
                mine[x] = mine.GetValueOrDefault(x) + v;
            }
        }
        return new GroupSums(o.Columns, named, total, group, groupOf);
    }

    static string Literal(double v) => "(" + v.ToString("0.###############", CultureInfo.InvariantCulture) + ")";

    /// <summary>What column <paramref name="i"/> reads on item <paramref name="n"/>: its formula with the sums as numbers; null, the column's own token.</summary>
    public string? Token(int i, int n)
    {
        if (!_named[i]) return null;
        var c = _columns[i];
        var group = _group[_groupOf[n]];
        return "=" + Name.Replace(c.Formula!, m => Literal(m.Groups[1].Value.Equals("total", StringComparison.OrdinalIgnoreCase)
            ? _total.GetValueOrDefault(m.Groups[2].Value) : group.GetValueOrDefault(m.Groups[2].Value)));
    }
}
