using System.Text.Json.Nodes;
using Lapin.Drawing;
using Lapin.Drawing.Hatch;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What new elements take when nothing else is said, set where the choice is made ("★ Use for new" beside a type or style list,
/// audit 24.12.2026 P13; forum topics 607 and 598): kept on the project as <c>toolDefaults</c>, an object of
/// <list type="bullet">
/// <item><c>type:&lt;IfcClass&gt;</c>: the id of the type a typed tool starts with (a wall type, a door type…);</item>
/// <item><c>dimStyle</c>, <c>textStyle</c>: a dimension or text style of the project's drafting standards;</item>
/// <item><c>hatch</c>: a hatch pattern's name; <c>lineType</c>: a line type's name, for new drafted lines;</item>
/// <item><c>sheetPaper</c> (A0…A4, …) and <c>sheetOrientation</c> (landscape, portrait): a new sheet's paper;</item>
/// <item><c>wallExterior</c>: <c>left</c> when the Wall tool starts with the walls' exterior on the left as drawn.</item>
/// </list>
/// Saved with the project as any attribute is; a project without it opens as before, every tool with its built-in default. A
/// default whose type or style was since removed is ignored (the built-in one again). Elements made already never change:
/// a default applies when an element is made without saying its own.
/// </summary>
public static class ToolDefaults
{
    public const string Key = "toolDefaults";
    public const string TypePrefix = "type:";

    /// <summary>The keys besides <c>type:&lt;IfcClass&gt;</c>.</summary>
    public static readonly string[] Keys = ["dimStyle", "textStyle", "hatch", "lineType", "sheetPaper", "sheetOrientation", "wallExterior"];

    /// <summary>The project's defaults as stored (an empty object when none).</summary>
    public static JsonObject All(IModelView m) => Spatial.Project(m)?.Attrs[Key] is JsonObject o ? (JsonObject)o.DeepClone() : [];

    /// <summary>The value kept for <paramref name="key"/>, or null.</summary>
    public static string? Get(IModelView m, string key) =>
        Spatial.Project(m)?.Attrs[Key] is JsonObject o && o[key] is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 ? s : null;

    /// <summary>The project's default type of a class, when it still is one.</summary>
    public static Entity? TypeOf(IModelView m, string typeClass) =>
        Get(m, TypePrefix + typeClass) is { } id && m.Get(id) is { } t && t.Class == typeClass ? t : null;

    /// <summary>The default dimension or text style (<paramref name="key"/> dimStyle or textStyle), when the standards still have it.</summary>
    public static string? Style(IModelView m, string key)
    {
        if (Get(m, key) is not { } id) return null;
        var book = DraftingResources.Book(m);
        return key switch
        {
            "dimStyle" => book.DimStyles.Any(s => s.Id == id) ? id : null,
            "textStyle" => book.TextStyles.Any(s => s.Id == id) ? id : null,
            _ => null,
        };
    }

    /// <summary>The default hatch pattern, when it is one.</summary>
    public static string? Hatch(IModelView m) =>
        Get(m, "hatch") is { } p && HatchLibrary.Find(p, DraftingResources.Patterns(m)) != null ? p : null;

    /// <summary>A value checked for its key: what is kept (null takes the key off), else a refusal.</summary>
    static string? Checked(IModelView m, string key, string? value)
    {
        if (value is null || value.Length == 0) return null;
        if (key.StartsWith(TypePrefix, StringComparison.Ordinal))
        {
            var cls = key[TypePrefix.Length..];
            return m.Get(value) is { } t && t.Class == cls ? value : throw new CommandException($"There is no such {cls}.");
        }
        var book = DraftingResources.Book(m);
        return key switch
        {
            "dimStyle" => book.DimStyles.Any(s => s.Id == value) ? value : throw new CommandException("There is no such dimension style."),
            "textStyle" => book.TextStyles.Any(s => s.Id == value) ? value : throw new CommandException("There is no such text style."),
            "hatch" => HatchLibrary.Find(value.Trim().ToUpperInvariant(), DraftingResources.Patterns(m)) != null ? value.Trim().ToUpperInvariant()
                : throw new CommandException($"There is no hatch pattern „{value}”."),
            "lineType" => Standards.LineTypeNames(book).FirstOrDefault(n => string.Equals(n, value.Trim(), StringComparison.OrdinalIgnoreCase))
                ?? throw new CommandException($"„{value}” is not a line type (Manage → Drafting standards → Line types)."),
            "sheetPaper" => Sheets.Papers.ContainsKey(value) ? value : throw new CommandException($"A new sheet's paper is one of {string.Join(", ", Sheets.Papers.Keys)}."),
            "sheetOrientation" => value is "landscape" or "portrait" ? value : throw new CommandException("A sheet is landscape or portrait."),
            "wallExterior" => value is "left" ? value : value is "right" ? null : throw new CommandException("A wall's exterior is on the right or the left as drawn."),
            _ => throw new CommandException($"„{key}” is not a default a tool keeps."),
        };
    }

    public static void Register(IModuleRegistry r)
    {
        // A tool's default for new elements ("★ Use for new", audit P13): {key, value} (null or "" takes it off: the built-in
        // default again); or {values: {key: value…}} for several at once (a sheet's paper and orientation). One undo step.
        r.Command("project.setToolDefault", "Use for new", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var pairs = a["values"] is JsonObject many ? many.Select(kv => (kv.Key, (string?)kv.Value)).ToList()
                : [((string?)a["key"] ?? throw new CommandException("Which default?"), a["value"] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null)];
            var attrs = project.CloneAttrs();
            var d = attrs[Key] as JsonObject is { } had ? (JsonObject)had.DeepClone() : [];
            foreach (var (key, value) in pairs)
            {
                if (!key.StartsWith(TypePrefix, StringComparison.Ordinal) && !Keys.Contains(key)) throw new CommandException($"„{key}” is not a default a tool keeps.");
                if (Checked(ctx.Model, key, value) is { } kept) d[key] = kept; else d.Remove(key);
            }
            if (d.Count == 0) attrs.Remove(Key); else attrs[Key] = d;
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });
        r.Query("project.toolDefaults", (q, _) => All(q.Model));
    }
}
