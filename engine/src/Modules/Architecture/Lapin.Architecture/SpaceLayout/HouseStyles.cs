using System.Text.Json.Nodes;

namespace Lapin.Architecture.SpaceLayout;

/// <summary>
/// The built-in <c>Traditional</c> and <c>Brick</c> layout styles (docs/plan-shell-simple.md item 7, decision 3849), offered beside
/// <see cref="ModernStyle"/> as cards in the shell's Look step. Each states only what makes it what it is: its shell walls (a type
/// with its layers), its roof and its frames' colour (<c>frame</c>); everything else is Lapin's defaults, as a style without that
/// key builds today. Plain rules, as a project's style is: saved (a field changed on its card, or Edit styles…) it becomes the
/// project's own copy of the same name. Thicknesses, pitches and colours are indicative.
/// </summary>
public static class HouseStyles
{
    public const string TraditionalName = "Traditional", BrickName = "Brick";

    /// <summary>White frames, a light lime render, a gable roof of 40° with eaves 0.60 out.</summary>
    public const string TraditionalFrame = "#f4f1ea";

    /// <summary>Dark brown frames in facing brick, a hipped roof of 35° with eaves 0.50 out.</summary>
    public const string BrickFrame = "#4a3728";

    public static JsonObject Traditional() => new()
    {
        ["types"] = new JsonObject
        {
            ["shell"] = new JsonObject
            {
                ["name"] = "Rendered clay block 435",
                ["layers"] = new JsonArray(
                    Layer("Lime render", 0.02), Layer("Mineral wool insulation", 0.10), Layer("Clay masonry block", 0.30, core: true), Layer("Interior plaster", 0.015)),
            },
        },
        ["roof"] = new JsonObject { ["kind"] = "gable", ["pitch"] = 40, ["overhang"] = 0.6 },
        ["frame"] = TraditionalFrame,
    };

    public static JsonObject Brick() => new()
    {
        ["types"] = new JsonObject
        {
            ["shell"] = new JsonObject
            {
                ["name"] = "Facing brick wall 460",
                ["layers"] = new JsonArray(
                    Layer("Facing brick", 0.115), Layer("Mineral wool insulation", 0.08), Layer("Clay masonry block", 0.25, core: true), Layer("Interior plaster", 0.015)),
            },
        },
        ["roof"] = new JsonObject { ["kind"] = "hipped", ["pitch"] = 35, ["overhang"] = 0.5 },
        ["frame"] = BrickFrame,
    };

    static JsonObject Layer(string material, double thickness, bool core = false) => new() { ["material"] = material, ["thickness"] = thickness, ["core"] = core };
}
