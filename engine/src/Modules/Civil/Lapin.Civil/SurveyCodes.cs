using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// The survey codes of a project (issue #293, step 2): what a point surveyed under a code is. <c>ground</c>: it goes into the
/// surface; <c>feature</c>: it is drawn on the site with its height, out of the surface (a wall, a step); <c>ignore</c>: it is
/// left out (a control point far away). The table lives with the project (its IfcProject's <see cref="Key"/>), and goes to other
/// projects as a preset file. A code is matched whole, capitals and the spaces around it aside; one that ends in * is every code that begins so (<c>PF/*</c>:
/// control points, each under a name of its own), after the codes there are whole; "" is a point without a code.
/// </summary>
public static class SurveyCodes
{
    public const string Key = "surveyCodes", Ground = "ground", Feature = "feature", Ignore = "ignore";
    public static readonly string[] Uses = [Ground, Feature, Ignore];

    /// <summary>The preset file's mark, with its version.</summary>
    const string Mark = "lapinSurveyCodes";
    const int Version = 1;

    /// <summary>The largest preset file read (characters), and the most rows a table holds: a file is untrusted input, refused past them.</summary>
    public const int MaxPresetChars = 1_000_000, MaxRows = 10_000;

    /// <summary>A code as it is matched: without the spaces around it, whatever its capitals.</summary>
    public static readonly StringComparer Same = StringComparer.OrdinalIgnoreCase;

    /// <summary>The project's table, in its order; empty without one.</summary>
    public static IReadOnlyList<(string Code, string Use)> Of(IModelView m) =>
        [.. ((Spatial.Project(m)?.Attrs[Key] as JsonArray) ?? []).OfType<JsonObject>()
            .Select(o => (Code: Text(o["code"]), Use: Text(o["use"]))).Where(x => x.Code != null && Uses.Contains(x.Use)).Select(x => (x.Code!, x.Use!))];

    /// <summary>What a table says of a code: the row of that very code, else the longest beginning (a code ending in *) it has; null when neither.</summary>
    public static string? UseOf(IReadOnlyList<(string Code, string Use)> table, string code)
    {
        code = code.Trim();
        string? use = null;
        var longest = -1;
        foreach (var (c, u) in table)
        {
            if (Same.Equals(c, code)) return u;
            if (c.EndsWith('*') && c.Length - 1 > longest && code.StartsWith(c[..^1], StringComparison.OrdinalIgnoreCase)) (use, longest) = (u, c.Length - 1);
        }
        return use;
    }

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>A table given as [{code, use}]: each code once, trimmed; refused, never read around, when it is not one.</summary>
    public static List<(string Code, string Use)> Read(JsonNode? table)
    {
        if (table is not JsonArray rows) throw new CommandException("The survey codes are a list of {code, use}.");
        if (rows.Count > MaxRows) throw new CommandException("Too many survey codes: a table holds at most 10000.");
        var o = new List<(string, string)>();
        var seen = new HashSet<string>(Same);
        foreach (var row in rows)
        {
            if (row is not JsonObject r || Text(r["code"]) is not { } code || Text(r["use"]) is not { } use) throw new CommandException("The survey codes are a list of {code, use}.");
            code = code.Trim();
            if (!Uses.Contains(use)) throw new CommandException($"“{use}” is not a use of a survey code (ground, feature, ignore).");
            if (!seen.Add(code)) throw new CommandException($"The survey code “{code}” is there twice.");
            o.Add((code, use));
        }
        return o;
    }

    public static JsonArray Rows(IEnumerable<(string Code, string Use)> table) => new([.. table.Select(x => (JsonNode)new JsonObject { ["code"] = x.Code, ["use"] = x.Use })]);

    /// <summary>The preset file's text for a table.</summary>
    public static string Preset(IEnumerable<(string Code, string Use)> table) =>
        new JsonObject { [Mark] = Version, ["codes"] = Rows(table) }.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });

    /// <summary>The table a preset file holds.</summary>
    public static List<(string Code, string Use)> ReadPreset(string text)
    {
        if (text.Length > MaxPresetChars) throw new CommandException("The survey codes preset is too large (over 1 MB).");
        JsonNode? root;
        try { root = JsonNode.Parse(text.TrimStart('\uFEFF')); }
        catch (JsonException) { root = null; }
        if (root is not JsonObject o || Json.Number(o[Mark]) is not { } version) throw new CommandException("The file is not a survey codes preset of Lapin's.");
        if (version > Version) throw new CommandException("The survey codes preset was written by a newer Lapin.");
        return Read(o["codes"]);
    }

    /// <summary>The rows of <paramref name="over"/> put into <paramref name="table"/>: a code that is there takes the new use, the others are added at the end.</summary>
    public static List<(string Code, string Use)> Merge(IEnumerable<(string Code, string Use)> table, IEnumerable<(string Code, string Use)> over)
    {
        var o = table.ToList();
        foreach (var (code, use) in over)
        {
            var i = o.FindIndex(x => Same.Equals(x.Code, code));
            if (i >= 0) o[i] = (o[i].Code, use); else o.Add((code, use));
        }
        return o;
    }

    /// <summary>
    /// The uses given to a job's codes kept in a table: what it says already, by the code or by its beginning, adds no row. Asked of
    /// the table as it becomes, the beginnings first and the shorter ones before the longer: one whose use changes would otherwise
    /// change a code under it that was given another.
    /// </summary>
    public static List<(string Code, string Use)> Learn(IReadOnlyList<(string Code, string Use)> table, IEnumerable<(string Code, string Use)> uses)
    {
        var o = table.ToList();
        foreach (var x in uses.OrderBy(x => x.Code.EndsWith('*') ? x.Code.Length : int.MaxValue))
            if (UseOf(o, x.Code) != x.Use) o = Merge(o, [x]);
        return o;
    }

    /// <summary>Keeps a table with the project; an empty one takes it away.</summary>
    public static void Write(ICommandContext ctx, IReadOnlyList<(string Code, string Use)> table)
    {
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        if (table.Count > 0) attrs[Key] = Rows(table); else attrs.Remove(Key);
        ctx.Replace(project.With(attrs: attrs));
    }

    public static void Register(IModuleRegistry r)
    {
        // The project's table ([{code, use}]) and the text of its preset file.
        r.Query("surveyCodes", (q, _) =>
        {
            var table = Of(q.Model);
            return new JsonObject { ["codes"] = Rows(table), ["preset"] = Preset(table) };
        });

        // {codes: [{code, use}] | null} the whole table (null: none), or {preset: text} a preset file's; merge: into the table there is.
        r.Command("setSurveyCodes", "Survey codes", (ctx, a) =>
        {
            var given = Text(a["preset"]) is { } preset ? ReadPreset(preset)
                : a.ContainsKey("codes") ? a["codes"] is null ? [] : Read(a["codes"]) : throw new CommandException("Which survey codes?");
            var merge = a["merge"] is JsonValue mv && mv.TryGetValue<bool>(out var b) && b;
            var table = merge ? Merge(Of(ctx.Model), given) : given;
            if (table.Count > MaxRows) throw new CommandException("Too many survey codes: a table holds at most 10000.");
            Write(ctx, table);
            return new JsonObject { ["codes"] = table.Count };
        });
    }
}
