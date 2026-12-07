using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A curtain wall's top through the platform's contract (<see cref="IAttachable"/>, forum topic 332, docs/plan-curtain-wall-attach.md
/// C1, decision 1494): attached to roofs or bodies over it, its boundary is their underside (<see cref="CurtainWalls.ProfileOf(IModelView, Entity, IServices?)"/>),
/// both ways and with no gap, as a wall's. <c>element.attachTo {end: top, targets}</c> writes what <c>architecture.attachToRoof</c>
/// writes; detaching leaves it at its own height and its own drawn boundary. Top only, straight curtain walls only (C4 for curved ones).
/// </summary>
sealed class CurtainWallAttach : IAttachable
{
    public IReadOnlyList<string> Classes { get; } = [CurtainWalls.Class];

    public bool Handles(Entity e) => e.Class == CurtainWalls.Class;

    public IReadOnlyList<string> Ends(Entity e) => [Attachments.Top];

    public string? Refuse(IModelView m, Entity e, AttachSpec spec, IReadOnlyList<Entity> targets)
    {
        if (spec.End != Attachments.Top) return $"„{e.Name}”: a curtain wall's top follows a roof; its bottom stands on its base.";
        if (spec.Level != null) return $"„{e.Name}”: a curtain wall's top follows a roof or a body over it, not a level: give it a height.";
        if (PathCurve.Of(e).IsArc) return $"„{e.Name}”: a curved curtain wall keeps its own top; only a straight one follows a roof for now.";
        if (targets.Any(t => t.Class is IfcClass.Wall or CurtainWalls.Class)) return "A curtain wall rises to a roof or to a body over it, not to a wall.";
        if (Math.Abs(spec.Offset) > 1e-9) return $"„{e.Name}”: a curtain wall's top follows a body with no gap; leave the offset at 0.";
        if (spec.Mode != Attachments.Both) return $"„{e.Name}”: a curtain wall's top under a body both rises to it and is cut by it.";
        return null;
    }

    static JsonObject Attrs(Entity e, AttachSpec spec)
    {
        var attrs = e.CloneAttrs();
        attrs["roofTop"] = "attach";
        attrs["roofIds"] = new JsonArray([.. spec.Targets.Select(x => (JsonNode)x)]);
        attrs.Remove(WallTops.GoneKey);
        return attrs;
    }

    public void Attach(ICommandContext ctx, Entity e, AttachSpec spec) => ctx.Replace(e.With(attrs: Attrs(e, spec)));

    public void Detach(ICommandContext ctx, Entity e, string end)
    {
        var attrs = e.CloneAttrs();
        attrs["roofTop"] = "none";
        attrs.Remove("roofIds");
        attrs.Remove(WallTops.GoneKey);
        ctx.Replace(e.With(attrs: attrs));
    }

    public AttachState? StateOf(IModelView m, Entity e, string end)
    {
        if (end != Attachments.Top) return null;
        // Missing is none for a curtain wall: every one drawn before follows no roof.
        var mode = e.Str("roofTop") ?? "none";
        var named = mode == "attach" ? WallTops.Named(e) ?? [] : [];
        var extra = new JsonObject { ["roofTop"] = mode, ["everyRoof"] = mode == "attach" && named.Count == 0 };
        return new AttachState(end, named, null, 0, Attachments.Both, mode == "attach", extra);
    }

    public JsonObject Result(IModelView m, IServices services, Entity e, string end, AttachSpec? asIf)
    {
        var w = asIf == null ? e : e.With(attrs: Attrs(e, asIf));
        var c = PathCurve.Of(w);
        var z = Spatial.Base(m, w);
        var height = w.Num("height", Walls.DefaultHeight);
        var top = CurtainWalls.ProfileOf(m, w, services) ?? [(0, height), (c.Length, height)];
        var dir = c.Chord > 1e-9 ? (c.End - c.Start).Normalized() : new Vec2(1, 0);
        JsonNode At(double u, double v) { var p = c.Start + dir * u; return new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6), Math.Round(z + v, 6)); }
        var problems = new JsonArray();
        if (WallTops.Problem(m, w, services) is { } p) problems.Add((JsonNode)p);
        return new JsonObject
        {
            ["base"] = Math.Round(z, 6), ["height"] = Math.Round(height, 6), ["built"] = Math.Round(Math.Max(height, top.Max(q => q.V)), 6),
            ["profile"] = new JsonArray([.. top.Select(q => (JsonNode)new JsonArray(Math.Round(q.U, 6), Math.Round(q.V, 6)))]),
            ["top"] = new JsonArray([.. top.Select(q => At(q.U, q.V))]),
            ["problems"] = problems,
        };
    }
}
