using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Rebar;

/// <summary>
/// A bar drawn on a view made a bar of the model (decision 1425, plan-rebar-free S6, the user's answer Q4 of 30.11.2026:
/// <c>rebar.toModel</c> replaces it). Its nominal polygon (its hooks' tails as points, a half turn kept as a hook turned the
/// same way) is laid where Rebar 3D lays it (<see cref="Rebar3D.Bars"/>: on the view's plane, at its first depth); its copies
/// across its host or at its step, and its array, become the set (one model bar per row when it is laid two ways). It keeps its
/// mark, prefix, partition, Ø, steel, bend radius and host (which it then follows); the drawn bar and its copies shown in other
/// views go, in the same undo step. The schedule has the same rows.
/// </summary>
public static class FreeBarConvert
{
    public static JsonNode ToModel(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var e = m.Get((string?)a["id"] ?? "") is { Class: Rebars.Class } found ? found : throw new CommandException("Pick a bar drawn on a view.");
        if (Rebar3D.IsCopy(e) && m.Get(e.Str("original")!) is { } original) e = original;
        var s = Rebars.SpecOf(e);
        if (s.Shape is "stirrup" or "tie") throw new CommandException("Stirrups and ties stay drawn: in the model they are laid by the beam's or column's type.");
        var view = Views.Find(m, e.Str("viewId") ?? "");
        if (Rebar3D.FrameOf(m, ctx.Services, view) is not { } frame) throw new CommandException("The bar is drawn on a view that is not in space (an elevation or a 3D view): draw it in a section or a plan.");
        var st = RebarSettings.Of(m);
        var depths = Rebar3D.Depths(m, ctx.Query.Geometry, e, frame, st);
        var (nx, dx, ny, dy) = Rebars.Array(e);
        if (Rebars.Count(e) > 1 && depths.Count * nx * ny == 1)
            throw new CommandException($"„{e.Name}” stands for {Rebars.Count(e)} bars drawn once: lay it across its host (or give it an array) first, so each bar has its place.");
        var at = Rebars.At(e);
        var d0 = depths[0];
        Vec3 W(Vec2 p, double depth) => frame.Origin + frame.Right * p.X + frame.Up * p.Y + frame.Dir * depth;
        Vec3 V(Vec2 v) => frame.Right * v.X + frame.Up * v.Y;
        List<Vec3> points;
        var hooks = new JsonObject();
        if (s.Shape == "dot")
        {
            // Seen end on: its length along the view's direction, centred on the view's plane.
            var half = s["length"] / 2;
            points = [W(at, d0 - half), W(at, d0 + half)];
        }
        else
        {
            points = [.. RebarShapes.Nominal(s).Select(p => W(RebarShapes.Place(s, at, p), d0))];
            var (start, end) = RebarShapes.HooksOf(s);
            var arcs = RebarShapes.Segments(s).Select(x => RebarShapes.Place(s, at, x)).OfType<SegArc>().ToList();
            var placed = RebarShapes.Nominal(s).Select(p => RebarShapes.Place(s, at, p)).ToList();
            if (start is { Angle: >= RebarShapes.HalfTurn } h0 && arcs.Count > 0)
                hooks["start"] = new FreeHook(180, h0.Length, V((arcs[0].C - placed[0]).Normalized())).ToJson();
            if (end is { Angle: >= RebarShapes.HalfTurn } h1 && arcs.Count > 0)
                hooks["end"] = new FreeHook(180, h1.Length, V((arcs[^1].C - placed[^1]).Normalized())).ToJson();
        }
        // The rows: across its host (its depths) each array place a set; else along the array's x, each of its rows a set; else along its y.
        var sets = new List<(Vec3 Offset, int Count, double Spacing, Vec3 Direction)>();
        if (depths.Count > 1)
        {
            var step = (depths[^1] - depths[0]) / (depths.Count - 1);
            for (var ix = 0; ix < nx; ix++)
                for (var iy = 0; iy < ny; iy++)
                    sets.Add((frame.Right * (ix * dx) + frame.Up * (iy * dy), depths.Count, Math.Abs(step), frame.Dir * Math.Sign(step == 0 ? 1 : step)));
        }
        else if (nx > 1)
            for (var iy = 0; iy < ny; iy++) sets.Add((frame.Up * (iy * dy), nx, Math.Abs(dx), frame.Right * Math.Sign(dx == 0 ? 1 : dx)));
        else if (ny > 1) sets.Add((Vec3.Zero, ny, Math.Abs(dy), frame.Up * Math.Sign(dy == 0 ? 1 : dy)));
        else sets.Add((Vec3.Zero, 1, 0, Vec3.Zero));
        var ids = new JsonArray();
        foreach (var (offset, count, spacing, direction) in sets)
        {
            var args = new JsonObject
            {
                ["points"] = new JsonArray([.. points.Select(p => (JsonNode)FreeBars.J(p + offset))]),
                ["diameter"] = s.Diameter, ["mark"] = Rebars.Mark(e), ["name"] = e.Name,
            };
            if (e.Str("steel") is { } steel) args["steel"] = steel;
            var ownRadius = e.NumOrNull("bendRadius") ?? (s.Shape == "polyline" && s.Params.TryGetValue("bendRadius", out var pr) ? pr : (double?)null);
            if (ownRadius is { } br) args["bendRadius"] = br;
            if (hooks.Count > 0) args["hooks"] = hooks.DeepClone();
            if (e.Str(Rebars.PartitionKey) is { Length: > 0 } part) args[Rebars.PartitionKey] = part;
            // Its mark written as it was: its own prefix, else its shape group's (an L with hooks is a polyline in the model).
            if (RebarMarks.PrefixOf(st, e) is { Length: > 0 } prefix) args[RebarMarks.PrefixKey] = prefix;
            if (e.Bool("excludeSchedule")) args["excludeSchedule"] = true;
            if (e.Str("host") is { } host && m.Get(host) != null) args["host"] = host;
            if (count > 1) { args["count"] = count; args["spacing"] = spacing; args["direction"] = FreeBars.J(direction); }
            ids.Add((JsonNode)FreeBars.Add(ctx, args).Id);
        }
        // The drawn bar replaced, and its copies shown in other views with it.
        foreach (var copy in m.OfClass(Rebars.Class).Where(x => x.Str("original") == e.Id).Select(x => x.Id).ToList()) ctx.Remove(copy);
        ctx.Remove(e.Id);
        return new JsonObject { ["ids"] = ids };
    }
}
