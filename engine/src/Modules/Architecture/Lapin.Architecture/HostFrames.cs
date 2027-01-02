using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// The architecture module's hosts for the one host relation (docs/plan-hosting.md §2, decision 1662): walls by their faces, slabs
/// and ceilings by their undersides and tops, rooms by their outlines and finished floors. Moved from MEP's hosted devices
/// (decisions 1500–1507), which read them here unchanged, so that furniture and Studio's parts use them without MEP.
/// </summary>
public static class HostFrames
{
    /// <summary>The wall face on the storey nearest a point, within <paramref name="reach"/> of it (a point inside a wall: the face of its nearer half).</summary>
    public static HostHit? WallFaceNear(IModelView m, string? storeyId, Vec2 p, double reach)
    {
        HostHit? best = null;
        foreach (var w in m.OfClass(IfcClass.Wall))
        {
            if (Spatial.StoreyOf(m, w.Id)?.Id != storeyId || Walls.Section(m, w).Count == 0) continue;
            var length = PathCurve.Of(w).Length;
            var along = Openings.AlongOf(w, p);
            if (along < -1e-6 || along > length + 1e-6) continue;
            var (side, distance) = Measure(m, w, along, p);
            if (distance > reach) continue;
            if (best is { } b && distance >= b.Distance) continue;
            best = new HostHit(w, side, along, distance);
        }
        return best;
    }

    /// <summary>Which side of a wall a point is on at <paramref name="along"/>, and how far it is from that face (0 inside the wall).</summary>
    public static (string Side, double Distance) Measure(IModelView m, Entity wall, double along, Vec2 p)
    {
        var f = Openings.FrameOf(m, wall, along);
        var off = Vec2.Dot(p - (f.Start + f.Dir * along), f.Left);
        var side = off >= f.Centre ? "left" : "right";
        var face = side == "left" ? f.YMax : f.YMin;
        var distance = side == "left" ? Math.Max(0, off - face) : Math.Max(0, face - off);
        return (side, distance);
    }

    /// <summary>The underside a device under a ceiling hangs from: a false ceiling's, or a slab's soffit (its lowest layer's bottom).</summary>
    public static double Underside(IModelView m, Entity host) => host.Class == Ceilings.Class
        ? Ceilings.Underside(m, host)
        : Slabs.Top(m, host) + (Slabs.Section(m, host) is { Count: > 0 } s ? s.Min(b => b.From) : 0);

    /// <summary>What is over a point of a storey: its false ceiling (the lowest), else the lowest slab whose soffit is more than a metre over the storey's level.</summary>
    public static Entity? CeilingOver(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        var ceiling = m.OfClass(Ceilings.Class)
            .Where(c => Spatial.StoreyOf(m, c.Id)?.Id == storeyId && Slabs.Contour(c) is { Count: >= 3 } k && Polygon2.Contains(k, p))
            .OrderBy(c => Ceilings.Underside(m, c)).FirstOrDefault();
        if (ceiling != null) return ceiling;
        return m.OfClass(IfcClass.Slab)
            .Where(x => x.Str("finishOf") == null && Slabs.Contour(x) is { Count: >= 3 } k && Polygon2.Contains(k, p) && Underside(m, x) > level + 1.0)
            .OrderBy(x => Underside(m, x)).FirstOrDefault();
    }

    /// <summary>The floor slab of a storey under a point (its top nearest the storey's level).</summary>
    public static Entity? FloorUnder(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        return m.OfClass(IfcClass.Slab)
            .Where(x => x.Str("finishOf") == null && Spatial.StoreyOf(m, x.Id)?.Id == storeyId && Slabs.Contour(x) is { Count: >= 3 } k && Polygon2.Contains(k, p))
            .OrderBy(x => Math.Abs(Slabs.Top(m, x) - level)).FirstOrDefault();
    }

    /// <summary>The room of a storey a point stands in (its stored outline holds it, not an island).</summary>
    public static Entity? RoomAt(IModelView m, string? storeyId, Vec2 p)
    {
        foreach (var room in m.OfClass(Rooms.Class))
            if (Spatial.StoreyOf(m, room.Id)?.Id == storeyId && Rooms.Stored(room) is { } o && o.Holds(p)) return room;
        return null;
    }

    /// <summary>The finished floor at a point of a storey: the room's level there and its floor finish; else the storey's level.</summary>
    public static double FinishedFloor(IModelView m, string? storeyId, Vec2 p)
    {
        var level = storeyId != null && m.Get(storeyId) is { } s ? s.Num("elevation") : 0;
        foreach (var room in m.OfClass(Rooms.Class))
        {
            if (Spatial.StoreyOf(m, room.Id)?.Id != storeyId || Rooms.Stored(room) is not { } o || !o.Holds(p)) continue;
            return Spatial.Base(m, room) + (RoomFinishes.FinishedOf(m, room, o)?.FloorThickness ?? 0);
        }
        return level;
    }

    /// <summary>A room's frame: X along its outline's longest edge, the origin its box's lowest corner in that frame.</summary>
    public static RoomFrame? Frame(IModelView m, Entity room)
    {
        if (Rooms.Stored(room) is not { } o || o.Outer.Count < 3) return null;
        var pts = o.Outer;
        var (best, x) = (0.0, new Vec2(1, 0));
        for (var i = 0; i < pts.Count; i++)
        {
            var d = pts[(i + 1) % pts.Count] - pts[i];
            if (d.Length > best + 1e-9) (best, x) = (d.Length, d.Normalized());
        }
        // Along +x or +y rather than back: a square room keeps the plan's axes.
        if (Math.Abs(x.X) >= Math.Abs(x.Y) ? x.X < 0 : x.Y < 0) x = new Vec2(-x.X, -x.Y);
        var y = x.Perp;
        var (u0, u1) = (pts.Min(p => Vec2.Dot(p, x)), pts.Max(p => Vec2.Dot(p, x)));
        var (v0, v1) = (pts.Min(p => Vec2.Dot(p, y)), pts.Max(p => Vec2.Dot(p, y)));
        var storey = Spatial.StoreyOf(m, room.Id)?.Id;
        var inside = pts.Aggregate(new Vec2(0, 0), (a, b) => a + b) * (1.0 / pts.Count);
        return new RoomFrame(room, pts, x * u0 + y * v0, x, y, u1 - u0, v1 - v0, FinishedFloor(m, storey, o.Holds(inside) ? inside : pts[0]));
    }

    /// <summary>
    /// A straight wall's clear spans along its axis, on the face given (docs/plan-hosting.md H1): the stretches between the faces of the
    /// walls meeting it there (<see cref="OpeningReferences"/>' walls, a T-junction splitting the span) and its own ends on that face.
    /// </summary>
    public static IReadOnlyList<(double From, double To)> ClearSpans(IModelView m, IServices s, Entity wall, string face = "left")
    {
        var refs = OpeningReferences.Of(new Reads(m, s), new System.Text.Json.Nodes.JsonObject { ["wallId"] = wall.Id });
        var length = (double?)refs["length"] ?? PathCurve.Of(wall).Length;
        var side = face == "right" ? "right" : "left";
        var ends = refs["ends"]?[side] as System.Text.Json.Nodes.JsonArray;
        var (e0, e1) = ends is { Count: 2 } ? ((double)ends[0]!, (double)ends[1]!) : (0.0, length);
        var cuts = new List<(double A, double B)>();
        foreach (var w in refs["walls"] as System.Text.Json.Nodes.JsonArray ?? [])
            if (w?[side]?["faces"] is System.Text.Json.Nodes.JsonArray { Count: 2 } fs)
            {
                var (a, b) = ((double)fs[0]!, (double)fs[1]!);
                cuts.Add((Math.Min(a, b), Math.Max(a, b)));
            }
        var spans = new List<(double, double)>();
        var at = e0;
        foreach (var (a, b) in cuts.OrderBy(c => c.A))
        {
            if (b <= at + 1e-6) continue;
            if (a > at + 1e-6 && a < e1 - 1e-6) spans.Add((at, Math.Min(a, e1)));
            at = Math.Max(at, b);
        }
        if (e1 > at + 1e-6) spans.Add((at, e1));
        return spans;
    }

    /// <summary>A query context over a model and its services, for what reads through one.</summary>
    sealed class Reads(IModelView m, IServices s) : IQueryContext
    {
        public IModelView Model => m;
        public IServices Services => s;
        public ElementGeometry? Geometry(string entityId) => null;
    }
}

/// <summary>The architecture module's answer to <see cref="IHostFrames"/>.</summary>
sealed class ArchitectureHostFrames : IHostFrames
{
    public bool IsFaceHost(Entity e) => e.Class is IfcClass.Wall or IfcClass.Slab or Ceilings.Class;
    public bool IsRoom(Entity e) => e.Class == Rooms.Class;

    public HostHit? FaceNear(IModelView m, string? storeyId, Vec2 p, double reach) => HostFrames.WallFaceNear(m, storeyId, p, reach);

    public HostHit? FaceOf(IModelView m, Entity host, Vec2 p)
    {
        if (host.Class != IfcClass.Wall || Walls.Section(m, host).Count == 0) return null;
        var along = Openings.AlongOf(host, p);
        var (side, distance) = HostFrames.Measure(m, host, Math.Clamp(along, 0, PathCurve.Of(host).Length), p);
        return new HostHit(host, side, along, distance);
    }

    public HostFace? Face(IModelView m, Entity host, string face, double along)
    {
        if (host.Class != IfcClass.Wall || Walls.Section(m, host).Count == 0) return null;
        var length = PathCurve.Of(host).Length;
        var s = Math.Clamp(along, 0, length);
        var f = Openings.FrameOf(m, host, s);
        var on = f.Start + f.Dir * s;
        var (y, n) = face switch { "left" => (f.YMax, f.Left), "right" => (f.YMin, -f.Left), _ => (f.Centre, f.Left) };
        return new HostFace(host, face, s, length, on + f.Left * y, f.Dir, n, f.Base);
    }

    public double? Underside(IModelView m, Entity host) => host.Class is IfcClass.Slab or Ceilings.Class ? HostFrames.Underside(m, host) : null;
    public double? Top(IModelView m, Entity host) => host.Class == IfcClass.Slab ? Slabs.Top(m, host) : null;
    public bool Holds(IModelView m, Entity host, Vec2 p) => Slabs.Contour(host) is { Count: >= 3 } k && Polygon2.Contains(k, p);
    public Entity? CeilingOver(IModelView m, string? storeyId, Vec2 p) => HostFrames.CeilingOver(m, storeyId, p);
    public Entity? FloorUnder(IModelView m, string? storeyId, Vec2 p) => HostFrames.FloorUnder(m, storeyId, p);
    public double FinishedFloor(IModelView m, string? storeyId, Vec2 p) => HostFrames.FinishedFloor(m, storeyId, p);
    public Entity? RoomAt(IModelView m, string? storeyId, Vec2 p) => HostFrames.RoomAt(m, storeyId, p);
    public RoomFrame? Room(IModelView m, Entity room) => room.Class == Rooms.Class ? HostFrames.Frame(m, room) : null;

    public (Entity Host, double Along, double Width, double Sill, double Height)? InsideOf(IModelView m, Entity e)
    {
        if (e.Class != IfcClass.OpeningElement && e.Class is not (IfcClass.Door or IfcClass.Window)) return null;
        var opening = e.Class == IfcClass.OpeningElement ? e : Openings.OpeningOf(m, e.Id);
        if (opening == null || Openings.WallOf(m, opening.Id) is not { Class: IfcClass.Wall } wall) return null;
        var p = Openings.Place(m, opening);
        return (wall, p.Along, p.Width, p.OwnSill, p.Height);
    }

    public void MoveInside(ICommandContext ctx, Entity e, double? along, double? sill) => Openings.Move(ctx, e, along, sill);

    public IReadOnlyList<(double From, double To)> ClearSpans(IModelView m, IServices s, Entity wall, string face) =>
        wall.Class == IfcClass.Wall && !PathCurve.Of(wall).IsArc ? HostFrames.ClearSpans(m, s, wall, face) : [(0, PathCurve.Of(wall).Length)];
}
