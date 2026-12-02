using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The sky and the landscape round the realistic 3D view and its renders (docs/plan-render.md, the sky and landscape after
/// S7): the clouds (clear, scattered, cloudy, overcast, or the user's own picture of a sky), the landscape on the horizon
/// (none, one Lapin draws by code, or the user's own picture) and its haze. Kept on the project as attributes of its own
/// (<c>skyClouds</c>, <c>skyCloudSeed</c>, <c>skyImage</c>, <c>landscape</c>, <c>landscapeSeed</c>, <c>landscapeImage</c>,
/// <c>landscapeHaze</c>, <c>landscapeTurn</c>) so a colleague opens the same picture; a project without them keeps the clear
/// sky and no landscape it always had. Only the screen and the renders change: never an element, a drawing or an export.
/// The pictures are the project's images (<see cref="Images"/>), let go when nothing uses them any more. One undo step.
/// </summary>
public static class SkyScene
{
    public static readonly string[] Clouds = ["clear", "scattered", "cloudy", "overcast", "image"];
    public static readonly string[] Landscapes = ["none", "hills", "forest", "mountains", "image"];

    /// <summary>The attributes that name a picture (counted by <see cref="Images.DropIfUnused"/>).</summary>
    public static readonly string[] ImageKeys = ["skyImage", "landscapeImage"];

    public static void Register(IModuleRegistry r)
    {
        // Any of the settings; what is not given stays as it is. A choice of "image" needs its picture, given now or before.
        r.Command("project.setSky", "Sky and landscape", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var attrs = project.CloneAttrs();
            var before = ImageKeys.Select(k => attrs[k] is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).ToArray();
            if (a.ContainsKey("clouds")) Choice(attrs, "skyClouds", (string?)a["clouds"], Clouds, "clear", "clouds");
            if (a.ContainsKey("landscape")) Choice(attrs, "landscape", (string?)a["landscape"], Landscapes, "none", "landscape");
            if (a.ContainsKey("skyImage")) Picture(ctx, attrs, "skyImage", (string?)a["skyImage"]);
            if (a.ContainsKey("landscapeImage")) Picture(ctx, attrs, "landscapeImage", (string?)a["landscapeImage"]);
            if (a.ContainsKey("cloudSeed")) Number(attrs, "skyCloudSeed", a["cloudSeed"] is null ? null : Json.Number(a["cloudSeed"]), "cloudSeed", 0, 9999, null, round: true);
            if (a.ContainsKey("landscapeSeed")) Number(attrs, "landscapeSeed", a["landscapeSeed"] is null ? null : Json.Number(a["landscapeSeed"]), "landscapeSeed", 0, 9999, null, round: true);
            if (a.ContainsKey("haze")) Number(attrs, "landscapeHaze", a["haze"] is null ? null : Json.Number(a["haze"]), "haze", 0, 1, 0.5);
            if (a.ContainsKey("turn")) Number(attrs, "landscapeTurn", a["turn"] is null ? null : Json.Number(a["turn"]), "turn", 0, 360, 0);
            if ((string?)attrs["skyClouds"] == "image" && attrs["skyImage"] is null) throw new CommandException("A sky of your own needs its picture.");
            if ((string?)attrs["landscape"] == "image" && attrs["landscapeImage"] is null) throw new CommandException("A landscape of your own needs its picture.");
            ctx.Replace(project.With(attrs: attrs));
            // A picture replaced or taken off goes when nothing else uses it.
            for (var i = 0; i < ImageKeys.Length; i++)
                if (before[i] is { } had && !ImageKeys.Any(k => (string?)attrs[k] == had)) Images.DropIfUnused(ctx, had, project.Id);
            return null;
        });
    }

    static void Choice(JsonObject attrs, string key, string? given, string[] values, string fallback, string arg)
    {
        var v = given ?? fallback;
        if (!values.Contains(v)) throw new CommandException($"The {arg} is one of {string.Join(", ", values)}.");
        // The default is no attribute: the project reads as one that never had any.
        if (v == fallback) attrs.Remove(key); else attrs[key] = v;
    }

    static void Picture(ICommandContext ctx, JsonObject attrs, string key, string? id)
    {
        if (id is not { Length: > 0 }) { attrs.Remove(key); return; }
        if (ctx.Model.Get(id) is not { Class: Images.Class }) throw new CommandException("There is no such image in the project.");
        attrs[key] = id;
    }

    /// <summary>A number set (null: taken off), kept within its range; its default leaves no attribute.</summary>
    static void Number(JsonObject attrs, string key, double? given, string arg, double min, double max, double? fallback, bool round = false)
    {
        if (given is not { } v) { attrs.Remove(key); return; }
        if (!double.IsFinite(v) || v < min || v > max) throw new CommandException($"The {arg} is between {min} and {max}.");
        if (round) v = Math.Round(v);
        if (fallback is { } d && Math.Abs(v - d) < 1e-9) attrs.Remove(key); else attrs[key] = v;
    }
}
