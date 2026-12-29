using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A finish wrapped over a wall's free top (forum topic 426, decision 1831): a wall type's <c>wrapTop</c> (its walls' default) or a
/// wall's own says which face's outer layer caps the top: <see cref="WallEndWraps.First"/> (layer 1's, the R face as drawn),
/// <see cref="WallEndWraps.Last"/> (layer n's), <see cref="WallEndWraps.None"/>. On a free top (a parapet, a free-standing wall)
/// that layer runs on over the whole thickness, as thick as it is, and every other layer reaching the top stops that much under
/// it, so the top shows the finish instead of the core; the wall's height and outline do not move. It goes with the free ends'
/// <c>wrap</c> (<see cref="WallEndShapes"/>): the same layer caps the ends and the top. Lapin's own design intent (Lapin_Intent):
/// the IFC layer set is unchanged; nothing is set on an imported wall.
/// Not wrapped, and the Problems panel says why: a top under a roof or a body it is attached to, or cut by its own top planes; a
/// top a floor sits on or another wall stands on; a wall of one layer; an outer layer that is the core or of a height of its own;
/// a layer with an extent of its own at the top; a cap thicker than a quarter of the wall's height. A curved or leaning wall's
/// top is not wrapped yet.
/// Since GitHub #381 (decision 4993) the top is built by <see cref="WallEdgeShapes"/>, which reads this setting as a wrap of that
/// face where no <c>topShape</c> is set, built as before (the outer layer over the whole width; the Wraps marks and the layers'
/// priorities are read by a <c>topShape</c> only).
/// </summary>
public static class WallTopWrap
{
    public const string Key = "wrapTop";

    /// <summary>Sets (or, for null, clears) the attribute on a wall's or a type's attributes.</summary>
    public static void Set(JsonObject attrs, JsonNode? n)
    {
        // The top's shape (GitHub #381) gives way to it: the last one set is the one built.
        attrs.Remove(WallEdgeShapes.TopKey);
        if (n is null) { attrs.Remove(Key); return; }
        attrs[Key] = n is JsonValue v && v.TryGetValue<string>(out var s) && WallEndWraps.Values.Contains(s) ? s
            : throw new CommandException("Wrap at top is none, first (layer 1's face) or last (the last layer's face).");
    }

    /// <summary>The wall's own setting, else its type's, else none.</summary>
    public static string Of(IModelView m, Entity wall)
    {
        if (wall.Str(Key) is { } own && WallEndWraps.Values.Contains(own)) return own;
        if (Walls.TypeOf(m, wall.Id)?.Str(Key) is { } typed && WallEndWraps.Values.Contains(typed)) return typed;
        return WallEndWraps.None;
    }
}
