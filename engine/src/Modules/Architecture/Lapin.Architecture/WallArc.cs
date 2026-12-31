using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A curved wall's radius and angle (GitHub #387), beside its arc rise: the radius measured at the reference line the wall keeps
/// (else at its axis), the angle the arc turns through (the same on every concentric line). Both derived on every ask from the
/// stored axis (its ends and the <c>arc</c> rise), never stored. Typed, each keeps the arc's centre: a radius moves both ends
/// radially, the angle kept; an angle turns one end along the circle, the radius kept. Each is one command (one undo step); the
/// wall keeps its id, its joins worked out again.
/// </summary>
public static class WallArc
{
    /// <summary>The line a curved wall is measured on: its kept reference line, else its axis.</summary>
    public static PathCurve Measured(IModelView m, Entity wall) => WallReference.Offset(PathCurve.Of(wall), WallReference.Before(m, wall) ?? 0);

    /// <summary>
    /// Which end an angle typed moves (GitHub #387), as a curved wall's length typed in its temporary dimensions does (forum
    /// topic 399): its end, unless only its start is free; a joined end that moves lets go of the walls joined there.
    /// </summary>
    public static bool StartMoves(IModelView m, string id)
    {
        var (start, end) = JoinedEnds(m, id);
        return !start && end;
    }

    static (bool Start, bool End) JoinedEnds(IModelView m, string id)
    {
        var (s, e) = (false, false);
        foreach (var r in Joins.Of(m, id))
            switch ((string?)r.Attrs?[r.Relating == id ? "relatingConnection" : "relatedConnection"])
            {
                case "ATSTART": s = true; break;
                case "ATEND": e = true; break;
            }
        return (s, e);
    }

    /// <summary>
    /// The walls' radius at their reference line (else their axis) made <paramref name="radius"/>, the centre and the angle kept:
    /// both ends move radially, the joined neighbours' ends with them. Every face must stay on its side of the centre.
    /// </summary>
    public static void SetRadius(ICommandContext ctx, IPathElements paths, IEnumerable<string> ids, double radius)
    {
        if (!double.IsFinite(radius) || radius < 1e-3) throw new CommandException("A curved wall's radius must be positive.");
        var list = ids.Distinct().ToList();
        if (list.Count == 0) throw new CommandException("Which wall?");
        foreach (var id in list)
        {
            var wall = Spatial.Require(ctx.Model, id, IfcClass.Wall);
            var axis = PathCurve.Of(wall);
            if (!axis.IsArc) throw new CommandException("A straight wall has no radius: give it an arc rise first.");
            var y = WallReference.Before(ctx.Model, wall) ?? 0;
            var line = WallReference.Offset(axis, y);
            var k = radius / line.Radius;
            if (Math.Abs(k - 1) < 1e-12) continue;
            var c = line.Centre;
            var scaled = new PathCurve(c + (line.Start - c) * k, c + (line.End - c) * k, line.Rise * k);
            PathCurve next;
            try { next = WallReference.Offset(scaled, -y); }
            catch (CommandException) { throw new CommandException("The radius is too small for the wall: its faces would pass the arc's centre."); }
            var sign = Math.Sign(next.Rise);
            foreach (var b in Walls.Section(ctx.Model, wall))
                if (Math.Min(next.Radius + sign * b.From, next.Radius + sign * b.To) < 1e-3)
                    throw new CommandException("The radius is too small for the wall: its faces would pass the arc's centre.");
            Apply(ctx, paths, wall, next, false);
        }
    }

    /// <summary>
    /// The walls' arc made to turn through <paramref name="degrees"/>, the centre and the radius kept: the end moves along the
    /// circle, or the start when only it is free (<see cref="StartMoves"/>); a joined end that moves lets go of its joins.
    /// </summary>
    public static void SetAngle(ICommandContext ctx, IPathElements paths, IEnumerable<string> ids, double degrees)
    {
        if (!double.IsFinite(degrees) || degrees < 0.01 || degrees > 359.99) throw new CommandException("A curved wall's angle must be above 0° and under 360°.");
        var list = ids.Distinct().ToList();
        if (list.Count == 0) throw new CommandException("Which wall?");
        var sweep = degrees * Math.PI / 180;
        foreach (var id in list)
        {
            var wall = Spatial.Require(ctx.Model, id, IfcClass.Wall);
            var axis = PathCurve.Of(wall);
            if (!axis.IsArc) throw new CommandException("A straight wall has no angle: give it an arc rise first.");
            if (Math.Abs(axis.Sweep - sweep) < 1e-9) continue;
            var (c, r, sign) = (axis.Centre, axis.Radius, Math.Sign(axis.Rise));
            // Along the arc from its start the angle turns clockwise when it bulges left (a positive rise), anticlockwise otherwise.
            var sense = axis.Rise > 0 ? -1 : 1;
            double AngleOf(Vec2 p) => Math.Atan2(p.Y - c.Y, p.X - c.X);
            Vec2 At(double a) => new(c.X + Math.Cos(a) * r, c.Y + Math.Sin(a) * r);
            var startMoves = StartMoves(ctx.Model, id);
            var (start, end) = startMoves
                ? (At(AngleOf(axis.End) - sense * sweep), axis.End)
                : (axis.Start, At(AngleOf(axis.Start) + sense * sweep));
            var next = new PathCurve(start, end, sign * r * (1 - Math.Cos(sweep / 2)));
            Apply(ctx, paths, wall, next, true);
        }
    }

    static Vec2 Round(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));

    /// <summary>The wall given its new axis in one go: its rise, its ends (its joined neighbours' with them, or let go), its joins' kinds, its openings.</summary>
    static void Apply(ICommandContext ctx, IPathElements paths, Entity wall, PathCurve next, bool detach)
    {
        var id = wall.Id;
        var axis = PathCurve.Of(wall);
        var (start, end) = (Round(next.Start), Round(next.End));
        var rise = Math.Round(PathCurve.CheckRise(next.Rise, (end - start).Length), 9);
        var places = Openings.PlacesOnRecognised(ctx.Model, Joins.Of(ctx.Model, id).Select(j => Joins.Other(j, id)).Prepend(id));
        var attrs = wall.CloneAttrs();
        if (rise != 0) attrs[PathCurve.Key] = rise; else attrs.Remove(PathCurve.Key);
        ctx.Replace(wall.With(attrs: attrs));
        if ((start - axis.Start).Length > 1e-12 || (end - axis.End).Length > 1e-12) Joins.MoveEnds(ctx, paths, ctx.Model.Get(id)!, start, end, true, detach);
        Joins.RefreshKinds(ctx, paths, id);
        var now = ctx.Model.Get(id)!;
        foreach (var o in Openings.PlacedOn(ctx.Model, id)) Openings.CheckFits(ctx.Model, now, o.Along, o.Sill, o.Width, o.Height, o.Opening.Id);
        Openings.KeepPlaces(ctx, places);
    }

    /// <summary>What the interface is told of a curved wall: <c>arcRadius</c> (at its reference line, else its axis) and <c>arcAngle</c> (degrees). Derived, never stored.</summary>
    public sealed class Props : INodeProps
    {
        public void Add(Entity e, IModelView m, JsonObject props)
        {
            if (e.Class != IfcClass.Wall || !PathCurve.Of(e).IsArc) return;
            PathCurve line;
            try { line = Measured(m, e); }
            catch (CommandException) { return; }
            if (!line.IsArc) return;
            props["arcRadius"] = Math.Round(line.Radius, 9);
            props["arcAngle"] = Math.Round(line.Sweep * 180 / Math.PI, 9);
        }
    }
}
