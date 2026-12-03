using System.Text.Json.Nodes;
using Lapin.Model;

namespace Lapin.Archicad;

/// <summary>
/// A door's or window's GDL parameters (docs/plan-bim-bridge.md AC1, decision 973), read through Tapir's <c>GetGDLParametersOfElements</c>,
/// in Lapin's words where the body cannot say them: how it opens and which hand, whether it has a handle. The names are Graphisoft's
/// standard library's (Archicad 29: "Window", "Door"; recorded in <c>fixtures/gdl-joinery</c>), read by meaning, so a library part that
/// names them otherwise simply says nothing and the body's reading stands.
/// </summary>
public static class ArchicadGdl
{
    /// <summary>
    /// The parameters asked for (Tapir answers only these): the opening type and hand, the handle, and the sizes kept as properties; with
    /// them every name the built-in name map gives a door's or window's field (<c>Rules/archicad-name-map.json</c>, the rule pack library
    /// parts are read through, AC4), but A and B, which the details say.
    /// </summary>
    public static readonly string[] Names =
    [
        .. new[]
        {
            "gs_optype_01", "gs_leaf_optype", "ac_OpeningSide", "gs_window_handle", "gs_handle_type",
            "gs_frame_width", "gs_frame_thk", "gs_sash_width", "gs_sash_thk", "gs_leaf_thk", "gs_glass_thk", "gs_fw_side", "gs_fw_lower", "gs_fw_upper",
            "gs_rebate_width", "gs_trim_inside", "gs_trim_outside", "gs_sill_outside", "gs_board_inside",
        }.Concat(Gsm.GdlNameMap.Load().AllNames("joinery").Where(n => n is not ("A" or "B"))).Distinct(StringComparer.OrdinalIgnoreCase),
    ];

    /// <summary>The parameters of an element's answer as name → value.</summary>
    public static JsonObject Of(JsonNode? answer)
    {
        var o = new JsonObject();
        foreach (var p in (answer?["parameters"] as JsonArray ?? []).OfType<JsonObject>())
            if ((string?)p["name"] is { Length: > 0 } n && p["value"] is { } v) o[n] = v.DeepClone();
        return o;
    }

    /// <summary>
    /// Its hand in Lapin's terms (IFC's: seen looking the way it opens), from Archicad's opening side: "L" is Lapin's right and "R" its
    /// left (measured on Archicad 29's Door through its plan swing, 02.12.2026: a door opening towards the wall's right with its
    /// hinge at the wall's start says L, the same door reflected R, the same opening the other way L); null when not said.
    /// </summary>
    public static string? Hand(JsonObject gdl) => Text(gdl["ac_OpeningSide"]) switch { "L" => "right", "R" => "left", _ => null };

    /// <summary>
    /// How it opens in the configurator's operations: a window's first sash (<c>gs_optype_01</c>, Archicad 29's list: Fixed Glass, Fixed
    /// Sash, Side Hung, Bottom Hung, Top Hung, Tilt-Turn, Reversible Horizontal, Reversible, Double Sash, Sliding, Double Sliding,
    /// Single Hung, Double Hung, "… Mirrored" the other hand through its opening side), a door's leaf (<c>gs_leaf_optype</c>: Side Hung, Double Acting), with its
    /// hand; null when not said, or when Lapin has no operation for it (a fixed sash, two sashes in one: the body's reading stands).
    /// </summary>
    public static string? Operation(JsonObject gdl, bool door)
    {
        var text = (Text(gdl[door ? "gs_leaf_optype" : "gs_optype_01"]) ?? "").Trim().ToLowerInvariant();
        if (text.Length == 0) return null;
        // "… Mirrored" is already in the opening side (measured: Side Hung Mirrored says R), so the hand is that side's alone.
        var hand = Hand(gdl) ?? "right";
        if (door)
            return text switch
            {
                _ when text.Contains("double") => $"double-acting-{hand}",
                _ when text.Contains("slid") => $"door-sliding-{hand}",
                _ when text.Contains("fold") => $"folding-{hand}",
                _ when text.Contains("side") || text.Contains("hinged") => $"swing-{hand}",
                _ => null,
            };
        return text switch
        {
            "fixed glass" => "fixed",
            _ when text.StartsWith("fixed", StringComparison.Ordinal) || text.StartsWith("double sash", StringComparison.Ordinal) || text.StartsWith("double sliding", StringComparison.Ordinal) => null,
            _ when text.Contains("tilt") && text.Contains("turn") => $"tilt-turn-{hand}",
            _ when text.Contains("side") => $"side-{hand}",
            _ when text.Contains("top") => "top-hung",
            _ when text.Contains("bottom") => "bottom-hung",
            _ when text.StartsWith("reversible horizontal", StringComparison.Ordinal) => "pivot-horizontal",
            _ when text.StartsWith("reversible", StringComparison.Ordinal) => "pivot-vertical",
            _ when text.Contains("hung") => "sliding-vertical",
            _ when text.Contains("slid") => $"sliding-{hand}",
            _ => null,
        };
    }

    /// <summary>Whether it opens towards the wall's left (Archicad's <c>oSide</c> true); else towards its right (measured as for <see cref="Hand"/>).</summary>
    public static bool OpensLeft(JsonObject details) => details["oSide"] is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>Whether it has a handle: a window's <c>gs_window_handle</c>, a door's <c>gs_handle_type</c> other than None; null when not said.</summary>
    public static bool? Handle(JsonObject gdl, bool door)
    {
        if (door) return Text(gdl["gs_handle_type"]) is { } t ? !string.Equals(t.Trim(), "None", StringComparison.OrdinalIgnoreCase) : null;
        return gdl["gs_window_handle"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;
    }

    /// <summary>A parameter's text; null when it holds none (a library part of another maker may hold a number where Graphisoft's holds a text).</summary>
    static string? Text(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}
