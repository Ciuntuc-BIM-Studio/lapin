using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// Sheet numbering by discipline and kind of drawing (in-app report #289): the project's scheme, kept on the project
/// (<c>sheetNumbering</c>: undone, saved, carried by a template and a <c>.lapinstandards</c> file with its options). A new sheet
/// whose number is not typed takes the next free number of its series: the pattern (<c>{discipline}-{number}</c> by default)
/// filled with the discipline's code (Architecture A, Structure S…), the kind's code, its number (the series' start plus a step
/// for each sheet: plans 101, 102…) and its place in the series (<c>{seq}</c>), formulas <c>{= …}</c> too. The tables are the
/// user's own; what Lapin ships is indicative. No scheme, or one turned off: the numbers Lapin gave before
/// (<see cref="Sheets.NextNumber"/>), nothing stored.
/// </summary>
public static partial class SheetNumbering
{
    public const string Key = "sheetNumbering";
    /// <summary>On a sheet: the kind of drawing it holds, a type's id (when chosen, or worked out from the view it was made with).</summary>
    public const string TypeKey = "drawingType";
    /// <summary>On a sheet: the number the scheme gave it; while its number is still that one, it was not typed and may follow the scheme.</summary>
    public const string AutoKey = "autoNumber";
    public const string General = "general";

    public sealed record Discipline(string Name, string Code);
    public sealed record DrawingType(string Id, string Name, string Code, long Series, long Step = 1);

    public sealed record Scheme(bool On, string Pattern, int Width, int SeqWidth, IReadOnlyList<Discipline> Disciplines, IReadOnlyList<DrawingType> Types)
    {
        public DrawingType? Type(string? id) => Types.FirstOrDefault(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase));

        /// <summary>A discipline's code: the table's, else the name's first letter (upper case), else the first discipline's.</summary>
        public string CodeOf(string? discipline)
        {
            var name = string.IsNullOrWhiteSpace(discipline) ? Views.Disciplines[0] : discipline.Trim();
            if (Disciplines.FirstOrDefault(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase)) is { } d) return d.Code;
            return name[..1].ToUpper(CultureInfo.InvariantCulture);
        }

        public JsonObject ToJson() => new()
        {
            ["on"] = On, ["pattern"] = Pattern, ["width"] = Width, ["seqWidth"] = SeqWidth,
            ["disciplines"] = new JsonArray(Disciplines.Select(d => (JsonNode)new JsonObject { ["name"] = d.Name, ["code"] = d.Code }).ToArray()),
            ["types"] = new JsonArray(Types.Select(t => (JsonNode)new JsonObject
            {
                ["id"] = t.Id, ["name"] = t.Name, ["code"] = t.Code, ["series"] = t.Series, ["step"] = t.Step,
            }).ToArray()),
        };
    }

    /// <summary>
    /// Lapin's tables, indicative and turned off: the disciplines' usual letters, the series after the convention of the report
    /// (BricsCAD's: plans 100, elevations 300, sections 400, details 600), the rest after the US National CAD Standard's places.
    /// </summary>
    public static readonly Scheme Default = new(false, "{discipline}-{number}", 3, 2,
    [
        new("Architecture", "A"), new("Structure", "S"), new("MEP", "M"), new("Mechanical", "M"), new("Electrical", "E"),
        new("Plumbing", "P"), new("Civil", "C"), new("Landscape", "L"), new("Interiors", "I"), new("Fire protection", "F"), new("General", "G"),
    ],
    [
        new(General, "General", "G", 0), new("plan", "Plan", "P", 100), new("elevation", "Elevation", "E", 300), new("section", "Section", "S", 400),
        new("detail", "Detail", "D", 600), new("schedule", "Schedule", "T", 700), new("3d", "3D view", "3D", 900),
    ]);

    /// <summary>The project's scheme; none stored, or one a file spoiled: the default (off).</summary>
    public static Scheme Of(IModelView m)
    {
        if (Spatial.Project(m)?.Attrs[Key] is not JsonObject o) return Default;
        try { return Read(o, Default); }
        catch (CommandException) { return Default; }
    }

    static readonly string[] Counters = ["number", "seq"];

    /// <summary>A scheme read over <paramref name="basis"/>: each part given checked, the others the basis's. Throws on what cannot be.</summary>
    public static Scheme Read(JsonObject o, Scheme basis)
    {
        var on = o["on"] is JsonValue ov && ov.TryGetValue<bool>(out var b) ? b : basis.On;
        var pattern = o.ContainsKey("pattern") ? ((string?)o["pattern"])?.Trim() ?? "" : basis.Pattern;
        if (pattern.Length == 0) throw new CommandException("Sheet numbering: the pattern is empty.");
        if (pattern.Length > 120) throw new CommandException("Sheet numbering: the pattern is 120 characters at most.");
        if (!Notation.TokensOf(pattern).Any(t => Counters.Contains(t)))
            throw new CommandException("Sheet numbering: the pattern needs {number} or {seq}, so that each sheet gets its own number.");
        int Whole(string key, int old, int min, int max) => !o.ContainsKey(key) ? old
            : Json.Number(o[key]) is { } v && v == Math.Floor(v) && v >= min && v <= max ? (int)v
            : throw new CommandException($"Sheet numbering: the {key} is a whole number from {min} to {max}.");
        var width = Whole("width", basis.Width, 1, 8);
        var seqWidth = Whole("seqWidth", basis.SeqWidth, 1, 8);

        var disciplines = basis.Disciplines;
        if (o["disciplines"] is JsonArray da)
        {
            var list = new List<Discipline>();
            foreach (var x in da)
            {
                var name = ((string?)x?["name"])?.Trim() ?? "";
                if (name.Length == 0) throw new CommandException("Sheet numbering: a discipline has no name.");
                if (list.Any(d => string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"Sheet numbering: the discipline „{name}” is listed twice.");
                list.Add(new(name, ((string?)x?["code"])?.Trim() ?? ""));
            }
            disciplines = list;
        }
        else if (o.ContainsKey("disciplines")) throw new CommandException("Sheet numbering: the disciplines are a list.");

        var types = basis.Types;
        if (o["types"] is JsonArray ta)
        {
            var list = new List<DrawingType>();
            foreach (var x in ta)
            {
                var name = ((string?)x?["name"])?.Trim() ?? "";
                if (name.Length == 0) throw new CommandException("Sheet numbering: a kind of drawing has no name.");
                var id = ((string?)x?["id"])?.Trim() is { Length: > 0 } given ? given : IdOf(name);
                if (list.Any(t => string.Equals(t.Id, id, StringComparison.OrdinalIgnoreCase))) throw new CommandException($"Sheet numbering: the kind „{name}” is listed twice.");
                long Count(string key, long fallback, long min) => x?[key] is null ? fallback
                    : Json.Number(x[key]) is { } v && v == Math.Floor(v) && v >= min && v <= 100_000_000 ? (long)v
                    : throw new CommandException($"Sheet numbering: the {key} of „{name}” is a whole number from {min} up.");
                list.Add(new(id, name, ((string?)x?["code"])?.Trim() ?? "", Count("series", 0, 0), Count("step", 1, 1)));
            }
            if (!list.Any(t => t.Id == General)) list.Insert(0, Default.Type(General)!);
            types = list;
        }
        else if (o.ContainsKey("types")) throw new CommandException("Sheet numbering: the kinds of drawing are a list.");
        return new(on, pattern, width, seqWidth, disciplines, types);
    }

    /// <summary>A kind's id made from its name: lower case, words joined by hyphens (Fire strategy → fire-strategy).</summary>
    public static string IdOf(string name) => NonWord().Replace(name.Trim().ToLowerInvariant(), "-").Trim('-') is { Length: > 0 } id ? id : "type";

    [GeneratedRegex(@"[^\p{L}\p{N}]+")]
    private static partial Regex NonWord();

    /// <summary>The number of the <paramref name="k"/>th sheet (from 1) of a series: the pattern filled, its formulas worked out.</summary>
    public static string Expand(Scheme s, string disciplineCode, DrawingType type, long k)
    {
        var number = (type.Series + k * type.Step).ToString(CultureInfo.InvariantCulture).PadLeft(s.Width, '0');
        var seq = k.ToString(CultureInfo.InvariantCulture).PadLeft(s.SeqWidth, '0');
        return Notation.Fill(s.Pattern, t => t switch
        {
            "discipline" => disciplineCode,
            "type" => type.Code,
            "typeName" => type.Name,
            "number" => number,
            "seq" => seq,
            _ => null,
        }).Trim();
    }

    /// <summary>The numbers the sheets have, but those of <paramref name="except"/> (case aside).</summary>
    public static HashSet<string> Taken(IModelView m, IReadOnlySet<string>? except = null) =>
        m.OfClass(Sheets.Class).Where(s => except?.Contains(s.Id) != true).Select(s => s.Str("number")).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>The first number of the series none of <paramref name="taken"/> has.</summary>
    public static string NextFree(Scheme s, string? discipline, DrawingType type, IReadOnlySet<string> taken)
    {
        var code = s.CodeOf(discipline);
        for (long k = 1; k < 1_000_000; k++)
            if (Expand(s, code, type, k) is var n && n.Length > 0 && !taken.Contains(n)) return n;
        throw new CommandException("Sheet numbering: no free number is left in the series.");
    }

    /// <summary>
    /// The number a new sheet takes, of a discipline and kind (none: the general one): with the scheme on, the next free one of its
    /// series; off, the next after the last sheet's, as before.
    /// </summary>
    public static string Next(IModelView m, string? discipline, string? typeId)
    {
        var s = Of(m);
        if (!s.On) return Sheets.NextNumber(m);
        return NextFree(s, discipline, TypeOrThrow(s, typeId), Taken(m));
    }

    static DrawingType TypeOrThrow(Scheme s, string? typeId) =>
        typeId is null or "" ? s.Type(General) ?? s.Types[0] : s.Type(typeId) ?? throw new CommandException($"There is no kind of drawing „{typeId}” in Sheet numbering.");

    /// <summary>The kind of drawing a view on a sheet is: a plan, an elevation, a section, a detail (a callout's, a drafting view), a 3D view, a schedule (another content), else none.</summary>
    public static string? TypeOfView(IModelView m, string viewId)
    {
        if (PaperViews.SheetIdOf(viewId) != null) return null;
        if (Views.Find(m, viewId) is { } v)
        {
            if (v.Str(Callouts.Key) != null) return "detail";
            return v.Str("kind") switch
            {
                "plan" => "plan", "section" => "section", "elevation" => "elevation", "drafting" => "detail", "3d" => "3d", _ => null,
            };
        }
        return m.Get(viewId) != null ? "schedule" : null;
    }

    /// <summary>A sheet's kind: its own, else its first view's, else the general one.</summary>
    public static string TypeOf(IModelView m, Entity sheet, Scheme s)
    {
        if (sheet.Str(TypeKey) is { } own && s.Type(own) != null) return s.Type(own)!.Id;
        foreach (var vp in Sheets.Viewports(sheet))
            if (TypeOfView(m, vp.ViewId) is { } t && s.Type(t) != null) return s.Type(t)!.Id;
        return s.Type(General)?.Id ?? s.Types[0].Id;
    }

    /// <summary>
    /// A new sheet's number and kind (<c>sheet.create</c>, <c>sheet.duplicate</c>, a module's sheet): the number typed kept as it
    /// is; none typed, the scheme's (marked as made, <see cref="AutoKey"/>), its kind chosen or worked out from <paramref name="viewId"/>.
    /// </summary>
    public static void Number(IModelView m, JsonObject attrs, string? typed, string? discipline, string? typeId, string? viewId)
    {
        var s = Of(m);
        if (typeId is { Length: > 0 }) attrs[TypeKey] = s.On ? TypeOrThrow(s, typeId).Id : typeId;
        else if (s.On && viewId is { Length: > 0 } && TypeOfView(m, viewId) is { } vt && s.Type(vt) != null) attrs[TypeKey] = vt;
        attrs.Remove(AutoKey);
        if (typed is { Length: > 0 }) { attrs["number"] = typed; return; }
        var number = Next(m, discipline, (string?)attrs[TypeKey]);
        attrs["number"] = number;
        if (s.On) attrs[AutoKey] = number;
    }

    /// <summary>Whether the sheet's number is the one the scheme gave it (not typed since).</summary>
    public static bool IsAuto(Entity sheet) => sheet.Str(AutoKey) is { } auto && auto == sheet.Str("number");

    /// <summary>
    /// The first view put on a sheet whose number the scheme made and whose kind was not chosen (<c>sheet.addViewport</c>): the
    /// sheet goes into that view's series, in the same step. A typed number stays.
    /// </summary>
    public static void FollowFirstView(ICommandContext ctx, string sheetId, string viewId)
    {
        var s = Of(ctx.Model);
        if (!s.On || ctx.Model.Get(sheetId) is not { } sheet || !IsAuto(sheet) || sheet.Str(TypeKey) != null) return;
        if (Sheets.Viewports(sheet).Count != 1 || TypeOfView(ctx.Model, viewId) is not { } t || s.Type(t) is not { } type) return;
        var number = NextFree(s, sheet.Str("discipline"), type, Taken(ctx.Model, new HashSet<string> { sheet.Id }));
        if (number == sheet.Str("number")) return;
        var attrs = sheet.CloneAttrs();
        attrs["number"] = number;
        attrs[AutoKey] = number;
        ctx.Replace(sheet.With(attrs: attrs));
    }

    public sealed record Renumbered(Entity Sheet, string? From, string To);

    static readonly StringComparer Natural = StringComparer.Create(CultureInfo.InvariantCulture, CompareOptions.NumericOrdering | CompareOptions.IgnoreCase);

    /// <summary>
    /// What renumbering the sheets of <paramref name="ids"/> (none: every sheet) gives: each the next free number of its discipline
    /// and kind, in the order of their numbers now, the others' numbers kept taken. Throws when the scheme is off.
    /// </summary>
    public static List<Renumbered> Plan(IModelView m, IReadOnlyCollection<string>? ids)
    {
        var s = Of(m);
        if (!s.On) throw new CommandException("Turn sheet numbering on first (Drafting standards → Sheet numbering).");
        var chosen = (ids is { Count: > 0 } ? ids.Select(id => m.Get(id) is { Class: Sheets.Class } e ? e : throw new CommandException("There is no such sheet."))
            : m.OfClass(Sheets.Class)).DistinctBy(e => e.Id).ToList();
        var taken = Taken(m, chosen.Select(e => e.Id).ToHashSet());
        var rows = new List<Renumbered>();
        foreach (var sheet in chosen.OrderBy(e => e.Str("number") ?? "", Natural))
        {
            var number = NextFree(s, sheet.Str("discipline"), s.Type(TypeOf(m, sheet, s))!, taken);
            taken.Add(number);
            rows.Add(new(sheet, sheet.Str("number"), number));
        }
        // Back in the sheets' order, as the browser lists them.
        var order = m.OfClass(Sheets.Class).Select((e, i) => (e.Id, i)).ToDictionary(x => x.Id, x => x.i);
        return rows.OrderBy(r => order[r.Sheet.Id]).ToList();
    }

    static List<string>? Ids(JsonObject a) => a["ids"] is JsonArray ids ? ids.Select(x => (string?)x).OfType<string>().ToList() : null;

    public static void Register(IModuleRegistry r)
    {
        // The scheme as it applies, Lapin's tables, and with {discipline?} the next number of each kind for that discipline.
        r.Query("sheetNumbering.get", (q, a) =>
        {
            var s = Of(q.Model);
            var o = new JsonObject { ["scheme"] = s.ToJson(), ["defaults"] = (Default with { On = true }).ToJson(), ["stored"] = Spatial.Project(q.Model)?.Attrs[Key] != null };
            if (s.On)
            {
                var taken = Taken(q.Model);
                var discipline = (string?)a["discipline"];
                o["next"] = new JsonObject(s.Types.Select(t => KeyValuePair.Create(t.Id, (JsonNode?)NextFree(s, discipline, t, taken))));
            }
            return o;
        });

        // The scheme set, one undo step: {scheme: {...}} over the one there is, checked; {scheme: null} back to Lapin's (off).
        r.Command("sheetNumbering.set", "Sheet numbering", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            if (a["scheme"] is JsonObject given) attrs[Key] = Read(given, Of(ctx.Model)).ToJson();
            else if (a.ContainsKey("scheme")) attrs.Remove(Key);
            else throw new CommandException("Which sheet numbering?");
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });

        // Renumbering the sheets, previewed: {ids?} → {rows: [{id, name, from, to}]}.
        r.Query("sheets.renumberPreview", (q, a) => new JsonObject
        {
            ["rows"] = new JsonArray(Plan(q.Model, Ids(a)).Select(x => (JsonNode)new JsonObject
            {
                ["id"] = x.Sheet.Id, ["name"] = x.Sheet.Name, ["from"] = x.From, ["to"] = x.To,
            }).ToArray()),
        });

        // The sheets renumbered by the scheme, one undo step; their ids stay.
        r.Command("sheets.renumber", "Renumber sheets", (ctx, a) =>
        {
            var changed = 0;
            foreach (var x in Plan(ctx.Model, Ids(a)))
            {
                if (x.From == x.To && IsAuto(x.Sheet)) continue;
                var attrs = x.Sheet.CloneAttrs();
                attrs["number"] = x.To;
                attrs[AutoKey] = x.To;
                ctx.Replace(x.Sheet.With(attrs: attrs));
                if (x.From != x.To) changed++;
            }
            return new JsonObject { ["changed"] = changed };
        });
    }
}
