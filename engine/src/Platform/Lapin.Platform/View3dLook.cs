using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// What a 3D view keeps of how it is lit and rendered (T3 step 4b of docs/plan-ui-settings-inventory.md, decisions 2630-2633):
/// <list type="bullet">
/// <item>its <b>sun</b> (<c>sun</c>: <c>on</c>, <c>date</c> yyyy-mm-dd, <c>hour</c> 0-23.75), as Revit and Archicad keep it per view;
/// a day or hour the view does not say is the project's default (<c>sunDefaults</c> on the project, Project settings → Project),
/// else today and 14:00, the sun off: what every view showed before, when the panel's state lived only in the session;</item>
/// <item>its <b>render preset</b> (<c>renderPreset</c>: the picture's size and file, depth of field, its own exposure and white
/// balance); what it does not say is the Render dialog's default. When a picture is done (samples or time) and denoising
/// depend on the computer's graphics card, so they stay on the computer (<c>lapin.render.settings</c>).</item>
/// </list>
/// The project's 3D view ({3D}, id "3d") keeps them in the project's <c>view3d</c>, a saved 3D view on itself. Only the screen and
/// the renders change: never an element, a drawing or an export. A project saved before has neither and opens as it did.
/// </summary>
public static class View3dLook
{
    /// <summary>The hour a view shows when neither it nor the project says one (the Sun panel's since stage 1).</summary>
    public const double DefaultHour = 14;

    public const string SunKey = "sun";
    public const string SunDefaultsKey = "sunDefaults";
    public const string RenderKey = "renderPreset";

    public static readonly string[] Resolutions = ["window", "1080p", "4k", "8k", "16k", "custom"];
    public static readonly string[] Formats = ["png8", "png16", "jpeg"];

    /// <summary>
    /// A view's sun: on or off, its day (null: the computer's today) and hour, each from the view, else the project's default,
    /// else off, today and 14:00.
    /// </summary>
    public static (bool On, string? Date, double Hour) SunOf(IModelView m, Entity view)
    {
        var own = view.Attrs[SunKey] as JsonObject;
        var defaults = Spatial.Project(m)?.Attrs[SunDefaultsKey] as JsonObject;
        var on = own?["on"] is JsonValue ov && ov.TryGetValue<bool>(out var b) && b;
        var date = DateOf(own?["date"]) ?? DateOf(defaults?["date"]);
        var hour = HourOf(own?["hour"]) ?? HourOf(defaults?["hour"]) ?? DefaultHour;
        return (on, date, hour);
    }

    static string? DateOf(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && IsDate(s) ? s : null;
    static double? HourOf(JsonNode? n) => Json.Number(n) is { } h && h >= 0 && h < 24 ? h : null;
    static bool IsDate(string s) => DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>A date and an hour given (null: taken off, the default again), checked, into <paramref name="into"/>.</summary>
    static void DayAndHour(JsonObject a, JsonObject into)
    {
        if (a.ContainsKey("date"))
        {
            if (a["date"] is null) into.Remove("date");
            else into["date"] = (string?)(a["date"] as JsonValue) is { } d && IsDate(d) ? d : throw new CommandException("The sun's day is a date, yyyy-mm-dd.");
        }
        if (a.ContainsKey("hour"))
        {
            if (a["hour"] is null) into.Remove("hour");
            // A quarter of an hour, the Sun panel's step; 23:45 the last.
            else into["hour"] = Json.Number(a["hour"]) is { } h && h >= 0 && h < 24 ? Math.Min(23.75, Math.Round(h * 4) / 4) : throw new CommandException("The sun's hour is from 0 to 23.75.");
        }
    }

    static (Entity View, Action<JsonObject> Write) Target3d(ICommandContext ctx, string? id)
    {
        if (id == GraphicsSets.View3d)
        {
            if (Spatial.Project(ctx.Model) is null) throw new CommandException("The model has no project.");
            return GraphicsSets.Target(ctx, id);
        }
        if (ctx.Model.Get(id ?? "") is not { Class: Views.Class } v || v.Str("kind") != "3d") throw new CommandException("Not a 3D view.");
        return GraphicsSets.Target(ctx, v.Id);
    }

    public static void Register(IModuleRegistry r)
    {
        // A 3D view's sun ({3D}'s, id "3d", or a saved one's): {id, on?, date? (yyyy-mm-dd; null: the project's default),
        // hour? (0-23.75; null: the project's default)}. What is left out stays as it is. One undo step.
        r.Command("view.setSun", "Sun and shadows", (ctx, a) =>
        {
            var (view, write) = Target3d(ctx, (string?)a["id"]);
            var attrs = view.CloneAttrs();
            var sun = attrs[SunKey] as JsonObject is { } had ? (JsonObject)had.DeepClone() : [];
            if (a.ContainsKey("on"))
                sun["on"] = a["on"] is JsonValue jv && jv.TryGetValue<bool>(out var on) ? on : throw new CommandException("Say on: true or false.");
            DayAndHour(a, sun);
            if (sun.Count == 0) attrs.Remove(SunKey); else attrs[SunKey] = sun;
            write(attrs);
            return null;
        });

        // The day and hour a 3D view shows when it says none (Project settings → Project → Sun): {date?, hour?}, null for today and
        // 14:00 again. The place is the project's location (Manage → Location). One undo step.
        r.Command("project.setSunDefaults", "Sun defaults", (ctx, a) =>
        {
            var project = Spatial.Project(ctx.Model) ?? throw new CommandException("The model has no project.");
            var pa = project.CloneAttrs();
            var d = pa[SunDefaultsKey] as JsonObject is { } had ? (JsonObject)had.DeepClone() : [];
            DayAndHour(a, d);
            if (d.Count == 0) pa.Remove(SunDefaultsKey); else pa[SunDefaultsKey] = d;
            ctx.Replace(project.With(attrs: pa));
            return null;
        });

        // A 3D view's render preset: {id, resolution?, width?, height?, format?, dof?, fStop?, focus?, ev?, wb?}. What is left out
        // stays as it is; null takes a field off (its default: the window's size, PNG 8 bit, no depth of field, the view's exposure
        // and white balance). One undo step.
        r.Command("view.setRenderPreset", "Render preset", (ctx, a) =>
        {
            var (view, write) = Target3d(ctx, (string?)a["id"]);
            var attrs = view.CloneAttrs();
            var p = attrs[RenderKey] as JsonObject is { } had ? (JsonObject)had.DeepClone() : [];
            foreach (var key in a.Select(x => x.Key))
                if (key != "id" && !PresetKeys.Contains(key)) throw new CommandException($"A render preset has no „{key}”.");
            Field(a, p, "resolution", a["resolution"], v => Choice(v, Resolutions, "size"));
            Field(a, p, "format", a["format"], v => Choice(v, Formats, "file"));
            Field(a, p, "width", a["width"], v => Side(Json.Number(v)));
            Field(a, p, "height", a["height"], v => Side(Json.Number(v)));
            Field(a, p, "dof", a["dof"], v => v is JsonValue b && b.TryGetValue<bool>(out var on) ? on : throw new CommandException("Say dof: true or false."));
            Field(a, p, "fStop", a["fStop"], v => Json.Number(v) is { } f && f >= 0.5 && f <= 64 ? f : throw new CommandException("The aperture is from f/0.5 to f/64."));
            Field(a, p, "focus", a["focus"], v => Json.Number(v) is { } d && d >= 0.05 && d <= 10000 ? d : throw new CommandException("The focus distance is from 0.05 to 10000 m."));
            Field(a, p, "ev", a["ev"], v => Json.Number(v) is { } e && e >= -6 && e <= 6 ? e : throw new CommandException("The exposure is from -6 to +6 EV."));
            Field(a, p, "wb", a["wb"], v => v is JsonValue w && w.TryGetValue<string>(out var s) && s is "view" or "auto" ? (JsonNode)s
                : Json.Number(v) is { } k && k >= 1000 && k <= 12000 ? Math.Round(k) : throw new CommandException("The white balance is view, auto or 1000 to 12000 K."));
            // The defaults leave no field: the view reads as one that never chose.
            if (p["wb"] is JsonValue wv && wv.TryGetValue<string>(out var ws) && ws == "view") p.Remove("wb");
            if (p.Count == 0) attrs.Remove(RenderKey); else attrs[RenderKey] = p;
            write(attrs);
            return null;
        });
    }

    static readonly string[] PresetKeys = ["resolution", "format", "width", "height", "dof", "fStop", "focus", "ev", "wb"];

    /// <summary>A preset's field given (null: taken off, its default again), checked by <paramref name="read"/>; left out: as it was.</summary>
    static void Field(JsonObject a, JsonObject p, string key, JsonNode? value, Func<JsonNode, JsonNode> read)
    {
        if (!a.ContainsKey(key)) return;
        if (value is null) p.Remove(key); else p[key] = read(value);
    }

    static JsonNode Side(double? n) => n is { } x && x >= 16 && x <= 16384 ? Math.Round(x) : throw new CommandException("A picture's side is from 16 to 16384 px.");

    static string Choice(JsonNode value, string[] values, string what) =>
        value is JsonValue v && v.TryGetValue<string>(out var s) && values.Contains(s) ? s : throw new CommandException($"The {what} is one of {string.Join(", ", values)}.");
}
