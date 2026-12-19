using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Shapes let go of their plane or hosted on another (Dissociate, Re-host; decision 3802): their sketch's constraints go with
/// them onto the other view's carrier.
/// </summary>
public static partial class SketchConstraints
{
    /// <summary>The kinds that read nothing of the view's axes: kept when the shapes are turned or shifted in the new plane.</summary>
    static readonly HashSet<string> FrameFree = ["coincident", "pointOn", "parallel", "perpendicular", "tangent", "equal", "symmetric", "distance", "radius", "diameter", "midpoint"];

    /// <summary>
    /// The constraints among <paramref name="shapes"/> moved from view <paramref name="from"/>'s carrier to <paramref name="to"/>'s.
    /// One tying a moved shape to one that stays is dropped; so is one in the old plane's axes (horizontal, vertical, fix, a
    /// distance along x or y, an angle from the x axis) unless the shapes keep their x, y (<paramref name="rigid"/>). Said in the result.
    /// </summary>
    internal static void MoveTo(ICommandContext ctx, string from, string to, IReadOnlySet<string> shapes, bool rigid)
    {
        var list = ListOf(CarrierOf(ctx.Model, from));
        if (list.Count == 0) return;
        List<JsonObject> stay = [], go = [];
        foreach (var c in list)
        {
            var refs = Refs(c).ToList();
            var mine = refs.Count(r => shapes.Contains(r.Shape));
            if (mine == 0) { stay.Add(c); continue; }
            if (mine < refs.Count) { Report(ctx).Dropped.Add(Dropped(c, "its other shapes stay on the plane")); continue; }
            var kind = (string?)c["kind"] ?? "";
            // An equal spacing along a direction reads the old plane's axes; end to end it does not.
            if (!rigid && (!FrameFree.Contains(kind) || c["dir"] != null) && !(kind == "angle" && refs.Count == 2))
            {
                Report(ctx).Dropped.Add(Dropped(c, "it is measured in the old plane's axes"));
                continue;
            }
            var moved = (JsonObject)c.DeepClone();
            // Where a dimension is drawn is in the old plane's x, y: the interface's place in the new one.
            if (!rigid) moved.Remove("place");
            go.Add(moved);
        }
        if (stay.Count == list.Count) return;
        Write(ctx, from, stay);
        if (go.Count == 0) return;
        var there = ListOf(CarrierOf(ctx.Model, to));
        there.AddRange(go);
        Write(ctx, to, there);
    }
}
