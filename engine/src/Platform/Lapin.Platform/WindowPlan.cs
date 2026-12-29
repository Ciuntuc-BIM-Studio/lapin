using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// How plans draw windows by their scale, for the whole project (<c>joinerySymbols.windowPlan</c> on the project; Akani, forum chat
/// 18.12.2026): <see cref="Auto"/> (the default) the symbol of the view's level of development at 1:50 and larger, and at most the
/// simple one (LOD 200's: the frame cut, one glass line) at smaller scales, where the sashes' and the glazing unit's lines would run
/// together on paper; <see cref="Level"/> the view's level of development alone, at every scale (as plans drew them before).
/// </summary>
public static class WindowPlan
{
    public const string Auto = "auto", Level = "level";
    public static readonly string[] Modes = [Auto, Level];

    /// <summary>The smallest scale (1 : n) a window is drawn in detail at under <see cref="Auto"/>.</summary>
    public const double DetailedTo = 50;

    public static string Of(IModelView m) =>
        (Spatial.Project(m)?.Attrs["joinerySymbols"] as JsonObject)?["windowPlan"] is JsonValue v && v.TryGetValue<string>(out var w) && Modes.Contains(w) ? w : Auto;
}
