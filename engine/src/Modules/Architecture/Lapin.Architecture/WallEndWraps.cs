using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A finish wrapped round a wall's free ends (in-app report #192, decision 862): a wall type's <c>wrapEnds</c> (its walls'
/// default) or a wall's own says which face's outer layer turns each free end: <see cref="First"/> (layer 1's, the R face of a
/// wall as drawn), <see cref="Last"/> (layer n's), <see cref="None"/>. At a free end that layer caps the end from its own face
/// to the other one, and every other layer stops its thickness short, so the end shows the finish instead of the core; the
/// wall's outline does not move (Revit's "Wrapping at ends", ArchiCAD's none). Lapin's own design intent, carried in
/// Lapin_Intent: the IFC layer set and usage are unchanged. Absent (every wall made before, every IFC import), nothing is
/// wrapped and each layer shows its own end, as an IfcMaterialLayerSetUsage lays it.
/// Since decision 1280 a <c>wrap</c> end shape (<see cref="WallEndShapes"/>), which builds it; this setting stays read under the
/// end shapes set on the wall or its type.
/// Not wrapped: an end a join takes; a curved wall; a wall whose layers end as its file says (<see cref="Walls.LayerEndsKey"/>);
/// an end where a layer has an extent of its own (<see cref="LayerExtents"/>: the user drew that end); an outer layer that is
/// the core, of its own height, or thicker than a quarter of the wall's length.
/// </summary>
public static class WallEndWraps
{
    public const string Key = "wrapEnds";
    public const string None = "none", First = "first", Last = "last";
    public static readonly string[] Values = [None, First, Last];

    /// <summary>A value given in a command: one of <see cref="Values"/>, or null to clear it (a wall then takes its type's).</summary>
    public static string? Parse(JsonNode? n)
    {
        if (n is null) return null;
        return n is JsonValue v && v.TryGetValue<string>(out var s) && Values.Contains(s) ? s
            : throw new CommandException("Wrap at free ends is none, first (layer 1's face) or last (the last layer's face).");
    }

    /// <summary>Sets (or, for null, clears) the attribute on a wall's or a type's attributes.</summary>
    public static void Set(JsonObject attrs, JsonNode? n)
    {
        if (Parse(n) is { } s) attrs[Key] = s;
        else attrs.Remove(Key);
    }

    /// <summary>The wall's own setting, else its type's, else <see cref="None"/>.</summary>
    public static string Of(IModelView m, Entity wall)
    {
        if (wall.Str(Key) is { } own && Values.Contains(own)) return own;
        if (Walls.TypeOf(m, wall.Id)?.Str(Key) is { } typed && Values.Contains(typed)) return typed;
        return None;
    }
}
