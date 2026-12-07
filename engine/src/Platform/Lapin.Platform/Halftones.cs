using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// The project's halftone and sketch colours (forum topic 392, decisions 1217–1218), Revit's Halftone/Underlay setting: how light
/// what a view draws halftone is (a halftone link, a category or filter's halftone, the other storeys, the rest of the model round a
/// view's subject, a sketch board's background), and the colour a sketch board draws its own lines in. Kept on the project as
/// <c>viewDefaults.halftone</c> (0 darkest – 100 lightest; 50, the default, is the grey Lapin always drew, <see cref="Links.Halftone"/>,
/// and the 35 % a halftone element has in 3D) and <c>viewDefaults.sketchColor</c> (#rrggbb; magenta by default). Drawings, sheets,
/// PDFs and the 3D view take them alike; Manage → Object styles sets them.
/// </summary>
public static class Halftones
{
    public const double DefaultBrightness = 50;
    public const string DefaultSketchColor = "#e6007e";

    // The greys the brightness runs through: darkest, the default, lightest.
    static readonly (int R, int G, int B) Dark = (0x4b, 0x55, 0x63), Mid = (0x9c, 0xa3, 0xaf), Light = (0xe5, 0xe7, 0xeb);

    static JsonObject? Defaults(IModelView m) => Spatial.Project(m)?.Attrs["viewDefaults"] as JsonObject;

    /// <summary>The project's halftone brightness, 0–100 (50 when it has none).</summary>
    public static double BrightnessOf(IModelView m) => Json.Number(Defaults(m)?["halftone"]) is { } b ? Math.Clamp(b, 0, 100) : DefaultBrightness;

    /// <summary>The grey a halftone draws in at a brightness: #4b5563 at 0, #9ca3af at 50, #e5e7eb at 100.</summary>
    public static string ColorAt(double brightness)
    {
        var b = Math.Clamp(brightness, 0, 100);
        if (Math.Abs(b - DefaultBrightness) < 1e-9) return Links.Halftone;
        var (from, to, t) = b < 50 ? (Dark, Mid, b / 50) : (Mid, Light, (b - 50) / 50);
        int Mix(int x, int y) => (int)Math.Round(x + (y - x) * t);
        return string.Create(CultureInfo.InvariantCulture, $"#{Mix(from.R, to.R):x2}{Mix(from.G, to.G):x2}{Mix(from.B, to.B):x2}");
    }

    /// <summary>How opaque a halftone element draws in 3D at a brightness: 0.6 at 0, 0.35 at 50, 0.12 at 100.</summary>
    public static double OpacityAt(double brightness)
    {
        var b = Math.Clamp(brightness, 0, 100);
        return Math.Round(b <= 50 ? 0.6 - 0.25 * b / 50 : 0.35 - 0.23 * (b - 50) / 50, 4);
    }

    /// <summary>The project's halftone grey.</summary>
    public static string ColorOf(IModelView m) => ColorAt(BrightnessOf(m));

    /// <summary>How opaque the project's halftone elements draw in 3D.</summary>
    public static double OpacityOf(IModelView m) => OpacityAt(BrightnessOf(m));

    /// <summary>The colour a sketch board's own lines draw in (the project's, else magenta).</summary>
    public static string SketchColorOf(IModelView m) => (string?)Defaults(m)?["sketchColor"] is { Length: 7 } c && c[0] == '#' ? c.ToLowerInvariant() : DefaultSketchColor;

    /// <summary>The view attribute marking a sketch board (a wall's profile): its own lines in the sketch colour.</summary>
    public const string SketchKey = "sketch";

    /// <summary>Whether a view is a sketch board whose lines take the sketch colour.</summary>
    public static bool IsSketch(Entity view) => view.Attrs[SketchKey] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// Puts a sketch board's view in sketch mode (forum topic 392, decisions 1217 and 1561): what it edits is its subject, the rest
    /// of the model drawn halftone round it (still seen and snapped to), its own lines in the project's sketch colour. One rule for
    /// every board: a wall's profile, an outline's sketch (floors, ceilings, openings, rooms, platforms, hardscapes), a stair's
    /// sketch and a part's own sketch. A board that edits nothing placed (a new stair, a part opened from its type) passes its own
    /// view's id, so the whole model is halftone.
    /// </summary>
    public static void MarkSketchBoard(JsonObject viewAttrs, params string[] subject)
    {
        viewAttrs[ElementViews.SubjectKey] = new JsonArray([.. subject.Select(x => (JsonNode)x)]);
        viewAttrs[ElementViews.ContextKey] = "faded";
        viewAttrs[SketchKey] = true;
    }

    /// <summary>Checks and writes the settings into a project's <c>viewDefaults</c>: {halftone?: 0–100 | null, sketchColor?: #rrggbb | null}; null resets.</summary>
    public static void Write(JsonObject defaults, JsonObject a)
    {
        if (a.ContainsKey("halftone"))
        {
            if (a["halftone"] is null) defaults.Remove("halftone");
            else
            {
                var b = Json.Number(a["halftone"]) ?? throw new CommandException("The halftone is a number from 0 (darkest) to 100 (lightest).");
                if (!(b >= 0 && b <= 100)) throw new CommandException("The halftone is a number from 0 (darkest) to 100 (lightest).");
                if (Math.Abs(b - DefaultBrightness) < 1e-9) defaults.Remove("halftone"); else defaults["halftone"] = Math.Round(b);
            }
        }
        if (a.ContainsKey("sketchColor"))
        {
            var c = (string?)a["sketchColor"];
            if (c is null) defaults.Remove("sketchColor");
            else if (c.Length != 7 || c[0] != '#' || !int.TryParse(c.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                throw new CommandException("The sketch colour is #rrggbb.");
            else if (string.Equals(c, DefaultSketchColor, StringComparison.OrdinalIgnoreCase)) defaults.Remove("sketchColor");
            else defaults["sketchColor"] = c.ToLowerInvariant();
        }
    }
}
