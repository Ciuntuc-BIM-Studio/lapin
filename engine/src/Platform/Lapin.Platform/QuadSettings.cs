using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The Quad's command sets kept in the project (in-app report #296, decision 4181): the interface's Quad editor settings
/// (<c>{ version: 1, classes: { "IfcWall": { levels: { id: 0–3 }, added: [{ command, tab, level }] } } }</c>), kept on the project
/// (<c>quadSettings</c>) so they apply to everyone who opens it. None kept (the default, and every project saved before) means each
/// person's own sets on their computer, as before, so no upgrade is needed. It changes only what the Quad offers, never an element;
/// one undo step per change. Only what is well formed is kept, as the interface reads it (ui/src/shell/quadSets.ts parseSettings).
/// </summary>
public static class QuadSettings
{
    public const string Key = "quadSettings";
    public const int MaxClasses = 500;
    public const int MaxEntries = 500;
    public const int MaxText = 200;

    /// <summary>The project's sets, or null when it keeps none.</summary>
    public static JsonObject? Of(IModelView m) => Spatial.Project(m)?.Attrs[Key] as JsonObject;

    static bool Level(JsonNode? n, int min, out int level)
    {
        level = -1;
        return n is JsonValue v && v.TryGetValue<double>(out var d) && d == Math.Floor(d) && d >= min && d <= 3 && (level = (int)d) >= min;
    }

    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && s.Length > 0 && s.Length <= MaxText ? s : null;

    /// <summary>The sets cleaned: classes with their levels (0 hides, 1–3) and added commands (edit or selection, 1–3); the rest dropped.</summary>
    public static JsonObject Clean(JsonObject raw)
    {
        var classes = new JsonObject();
        if (raw["classes"] is JsonObject src)
            foreach (var (type, v) in src)
            {
                if (classes.Count >= MaxClasses) throw new CommandException($"The Quad's sets hold at most {MaxClasses} classes.");
                if (type.Length == 0 || type.Length > MaxText || v is not JsonObject c) continue;
                var cls = new JsonObject();
                if (c["levels"] is JsonObject lv)
                {
                    var levels = new JsonObject();
                    foreach (var (id, n) in lv)
                        if (id.Length > 0 && id.Length <= MaxText && Level(n, 0, out var l)) levels[id] = l;
                    if (levels.Count > MaxEntries) throw new CommandException($"A class's Quad set holds at most {MaxEntries} commands.");
                    if (levels.Count > 0) cls["levels"] = levels;
                }
                if (c["added"] is JsonArray ad)
                {
                    var added = new JsonArray();
                    var seen = new HashSet<string>();
                    foreach (var a in ad)
                    {
                        if (a is not JsonObject o || Text(o["command"]) is not { } cmd || (string?)(o["tab"] as JsonValue) is not ("edit" or "selection") || !Level(o["level"], 1, out var l)) continue;
                        if (!seen.Add(cmd)) continue;
                        added.Add((JsonNode)new JsonObject { ["command"] = cmd, ["tab"] = (string?)o["tab"], ["level"] = l });
                    }
                    if (added.Count > MaxEntries) throw new CommandException($"A class's Quad set holds at most {MaxEntries} commands.");
                    if (added.Count > 0) cls["added"] = added;
                }
                if (cls.Count > 0) classes[type] = cls;
            }
        return new JsonObject { ["version"] = 1, ["classes"] = classes };
    }

    public static void Register(IModuleRegistry r)
    {
        // The whole sets as the Quad editor left them; null takes them out of the project (each person's own apply again).
        r.Command("project.setQuadSettings", "Quad sets", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            if (!a.ContainsKey("settings")) throw new CommandException("Which sets? The Quad editor's settings, or null to keep none in the project.");
            var attrs = project.CloneAttrs();
            if (a["settings"] is null) attrs.Remove(Key);
            else attrs[Key] = Clean(a["settings"] as JsonObject ?? throw new CommandException("The Quad's sets are an object: { version: 1, classes: { … } }."));
            ctx.Replace(project.With(attrs: attrs));
            return null;
        });
    }
}
