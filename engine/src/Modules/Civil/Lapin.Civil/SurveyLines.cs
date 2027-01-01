using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Civil;

/// <summary>
/// The names of a project's surveyed lines (issue #293): what goes into the surface of the lines <see cref="LineCodes"/> reads
/// under each. <c>both</c>: the foot and the top are breaklines (a retaining wall, steps); <c>foot</c>: the foot is, the top stands
/// in the air and is only drawn (a boundary wall); <c>points</c>: no line, its points drawn one by one; <c>ignore</c>: left out.
/// With the names, the two letters that tell the top from the foot. Kept with the project beside its codes, and in their preset.
/// </summary>
public sealed record SurveyLines(string Top, string Foot, List<(string Name, string Use)> Names)
{
    public const string Key = "surveyLines", Both = "both", FootOnly = "foot", Points = "points", Ignore = "ignore";
    public static readonly string[] Uses = [Both, FootOnly, Points, Ignore];
    const string Form = "The survey lines are {top, foot, names: [{name, use}]}.";

    /// <summary>The project's; null when it has none, or what it holds does not read.</summary>
    public static SurveyLines? Of(IModelView m)
    {
        if (Spatial.Project(m)?.Attrs[Key] is not JsonObject o) return null;
        try { return Read(o); }
        catch (CommandException) { return null; }
    }

    public string? UseOf(string name) => Names.FindIndex(x => SurveyCodes.Same.Equals(x.Name, name)) is >= 0 and var i ? Names[i].Use : null;

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s.Trim() : null;

    /// <summary>The letters {top, foot}: one to three letters each, not the same.</summary>
    public static (string Top, string Foot) Letters(JsonNode? n)
    {
        static bool Ok(string s) => s.Length is >= 1 and <= 3 && s.All(char.IsLetter);
        if (n is not JsonObject o || Text(o["top"]) is not { } top || Text(o["foot"]) is not { } foot) throw new CommandException(Form);
        if (!Ok(top) || !Ok(foot) || SurveyCodes.Same.Equals(top, foot)) throw new CommandException("The top and the foot take one to three letters each, not the same ones.");
        return (top, foot);
    }

    /// <summary>Uses given as {name: use}.</summary>
    public static List<(string Name, string Use)> ReadUses(JsonNode? n) => n is JsonObject o
        ? Rows(o.Select(x => (Name: (string?)x.Key.Trim(), Use: Text(x.Value))))
        : throw new CommandException(Form);

    public static SurveyLines Read(JsonNode? n)
    {
        var (top, foot) = Letters(n);
        if (n!["names"] is not JsonArray rows) throw new CommandException(Form);
        return new SurveyLines(top, foot, Rows(rows.Select(r => r is JsonObject o ? (Text(o["name"]), Text(o["use"])) : (null, null))));
    }

    static List<(string Name, string Use)> Rows(IEnumerable<(string? Name, string? Use)> rows)
    {
        var o = new List<(string, string)>();
        var seen = new HashSet<string>(SurveyCodes.Same);
        foreach (var (name, use) in rows)
        {
            if (name is not { Length: > 0 } || use == null) throw new CommandException(Form);
            if (!Uses.Contains(use)) throw new CommandException($"“{use}” is not a use of a survey line (both, foot, points, ignore).");
            if (!seen.Add(name)) throw new CommandException($"The survey line “{name}” is there twice.");
            o.Add((name, use));
            if (o.Count > SurveyCodes.MaxRows) throw new CommandException("Too many survey codes: a table holds at most 10000.");
        }
        return o;
    }

    public JsonObject Json() => new()
    {
        ["top"] = Top, ["foot"] = Foot,
        ["names"] = new JsonArray([.. Names.Select(x => (JsonNode)new JsonObject { ["name"] = x.Name, ["use"] = x.Use })]),
    };

    /// <summary>These names and letters put into a table: a name that is there takes the new use, the others are added at the end.</summary>
    public SurveyLines Into(SurveyLines? table) => table == null ? this : this with { Names = SurveyCodes.Merge(table.Names, Names) };

    /// <summary>Keeps the lines with the project; null takes them away.</summary>
    public static void Write(ICommandContext ctx, SurveyLines? lines)
    {
        // Never more than are read back: a larger table would be lost whole.
        if (lines?.Names.Count > SurveyCodes.MaxRows) throw new CommandException("Too many survey codes: a table holds at most 10000.");
        var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
        var attrs = project.CloneAttrs();
        if (lines != null) attrs[Key] = lines.Json(); else attrs.Remove(Key);
        ctx.Replace(project.With(attrs: attrs));
    }
}
