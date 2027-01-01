using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// A wall's reference line (its location line). The axis stays on the middle of the core (Lapin's layer rule, so IFC's Axis,
/// the layer set usage and every join keep working as they did); the reference line is a line parallel to it (concentric on a
/// curved wall), derived on every ask from the wall's layers:
/// <list type="bullet">
/// <item>the line a wall is drawn on (testers' request, decision 237): the core's centre, the core's exterior or interior face,
/// the wall's exterior or interior finish face, a layer's face, or a signed offset from the core's centre; the exterior is the
/// side of the first layer (the wall's right as drawn). The axis is set off from the line by as much, and where the line goes on
/// from a wall drawn before on the same faces, the two axes are made to meet where those faces meet;</item>
/// <item>kept with the wall when asked (forum topic 159, GitHub #63, decision 685; <see cref="Key"/>): then it is what the wall
/// is snapped and moved by, and the wall grows round it when its build-up changes (a thickness, a type) and turns round it when
/// flipped. Absent, the reference is the core's centre and the wall behaves as it always did.</item>
/// </list>
/// </summary>
public static class WallReference
{
    /// <summary>The attribute a wall keeps its reference line in: {kind, offset?, layer?}.</summary>
    public const string Key = "referenceLine";

    /// <summary>The kinds of reference line; "layer" takes a face index counted from the exterior (0 the exterior face), "offset" a distance left of the core's centre.</summary>
    public static readonly string[] Kinds = ["coreCentre", "coreExterior", "coreInterior", "exteriorFace", "interiorFace", "layer", "offset"];

    /// <summary>The names the Wall tool sent before (decision 237), still taken.</summary>
    public static readonly string[] Lines = ["core", "coreExterior", "coreInterior", "exterior", "interior"];

    /// <summary>A reference line: its kind, the offset left of the core's centre (kind "offset", metres) and the layer face (kind "layer", 0 = the exterior face).</summary>
    public readonly record struct Line(string Kind, double Offset = 0, int Layer = 0)
    {
        public bool IsCoreCentre => Kind == "coreCentre" || (Kind == "offset" && Math.Abs(Offset) < 1e-12);

        public JsonObject ToJson()
        {
            var o = new JsonObject { ["kind"] = Kind };
            if (Kind == "offset") o["offset"] = Math.Round(Offset, 9);
            if (Kind == "layer") o["layer"] = Layer;
            return o;
        }
    }

    static readonly Line CoreCentre = new("coreCentre");

    /// <summary>A reference line as asked: a name (the old ones too), or {kind, offset?, layer?}.</summary>
    public static Line Parse(JsonNode? n)
    {
        if (n is JsonObject o)
        {
            var kind = Canonical((string?)o["kind"]);
            if (kind == "offset")
            {
                var off = Json.Number(o["offset"]) ?? throw new CommandException("Give the reference line's offset from the core's centre.");
                if (!double.IsFinite(off) || Math.Abs(off) > 100) throw new CommandException("A reference line's offset is a distance under 100 m.");
                return new Line(kind, off);
            }
            if (kind == "layer")
            {
                var layer = Json.Number(o["layer"]) ?? throw new CommandException("Give the layer face the reference line is on.");
                if (layer < 0 || layer != Math.Floor(layer)) throw new CommandException("A layer face is counted 0, 1, 2… from the exterior.");
                return new Line(kind, Layer: (int)layer);
            }
            return new Line(kind);
        }
        return new Line(Canonical((string?)n));
    }

    static string Canonical(string? name) => name switch
    {
        null or "" or "core" or "coreCentre" => "coreCentre",
        "exterior" or "exteriorFace" => "exteriorFace",
        "interior" or "interiorFace" => "interiorFace",
        "coreExterior" or "coreInterior" or "layer" or "offset" => name,
        _ => throw new CommandException("A wall's reference line is its core's centre or faces, its exterior or interior face, a layer's face, or an offset."),
    };

    /// <summary>The reference line the wall keeps; null: none (the core's centre).</summary>
    public static Line? Stored(Entity wall) => wall.Attrs[Key] is JsonObject o ? TryParse(o) : null;

    static Line? TryParse(JsonObject o)
    {
        try { var r = Parse(o); return r.IsCoreCentre ? null : r; }
        catch (CommandException) { return null; }
    }

    static Vec2 P(JsonNode? n) => Args.PointOf(n);
    static JsonArray J(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));

    /// <summary>Whether a wall's end ("start" or "end") is joined to nothing yet: a joined end belongs to its corner and is not moved.</summary>
    static bool FreeEnd(IModelView m, string id, string key) =>
        !Joins.Of(m, id).Any(r => (string?)r.Attrs?[r.Relating == id ? "relatingConnection" : "relatedConnection"] == (key == "start" ? "ATSTART" : "ATEND"));

    /// <summary>How far left of the axis the reference line lies (the axis then goes that far right of the line drawn).</summary>
    public static double LeftOf(IReadOnlyList<Walls.Band> bands, string reference) => LeftOf(bands, Parse(reference));

    /// <summary>How far left of the axis the reference line lies: the one rule every use of it goes by.</summary>
    public static double LeftOf(IReadOnlyList<Walls.Band> bands, Line reference)
    {
        if (reference.Kind == "offset") return reference.Offset;
        if (bands.Count == 0 || reference.Kind == "coreCentre") return 0;
        var core = bands.Any(b => b.Core) ? bands.First(b => b.Core) : bands.MaxBy(b => b.To - b.From)!;
        // The exterior: the first layer's side (the right, unless the wall is flipped).
        var exteriorRight = bands[0].From <= bands[^1].From;
        var (lo, hi) = (bands.Min(b => b.From), bands.Max(b => b.To));
        return reference.Kind switch
        {
            "coreExterior" => exteriorRight ? core.From : core.To,
            "coreInterior" => exteriorRight ? core.To : core.From,
            "exteriorFace" => exteriorRight ? lo : hi,
            "interiorFace" => exteriorRight ? hi : lo,
            // Face i: layer i's exterior side; the last one, the last layer's interior side.
            "layer" when reference.Layer < bands.Count => exteriorRight ? bands[reference.Layer].From : bands[reference.Layer].To,
            "layer" when reference.Layer == bands.Count => exteriorRight ? bands[^1].To : bands[^1].From,
            "layer" => throw new CommandException($"The wall has {bands.Count + 1} layer faces (0 to {bands.Count}, from the exterior)."),
            _ => throw new CommandException("A wall's reference line is its core's centre or faces, its exterior or interior face, a layer's face, or an offset."),
        };
    }

    /// <summary>A path set off <paramref name="y"/> to its left: a parallel line, or a concentric arc.</summary>
    public static PathCurve Offset(PathCurve c, double y)
    {
        if (Math.Abs(y) < 1e-12) return c;
        if (!c.IsArc)
        {
            var n = (c.End - c.Start).Normalized().Perp * y;
            return new PathCurve(c.Start + n, c.End + n, 0);
        }
        // The arc bulges left when its rise is positive, its centre on the right: left goes away from the centre.
        if (c.Radius + Math.Sign(c.Rise) * y < 1e-3) throw new CommandException("The line is past the arc's centre: the wall would turn inside out.");
        var (s, e, m) = (c.At(0, y), c.At(c.Length, y), c.At(c.Length / 2, y));
        return new PathCurve(s, e, PathCurve.RiseThrough(s, e, m));
    }

    /// <summary>The wall's reference line, derived from its axis and layers; null when it keeps none (its axis is the line).</summary>
    public static PathCurve? LineOf(IModelView m, Entity wall) =>
        Stored(wall) is { } r ? Offset(PathCurve.Of(wall), SafeLeft(Walls.Section(m, wall), r)) : null;

    /// <summary>A kept layer face the build-up has lost (fewer layers now) falls back on the nearest face it has.</summary>
    static double SafeLeft(IReadOnlyList<Walls.Band> bands, Line r) =>
        r.Kind == "layer" && r.Layer > bands.Count ? LeftOf(bands, r with { Layer = bands.Count }) : LeftOf(bands, r);

    /// <summary>Where the wall's kept reference line is now (left of its axis), before its build-up changes; null when it keeps none.</summary>
    public static double? Before(IModelView m, Entity wall) => Stored(wall) is { } r ? SafeLeft(Walls.Section(m, wall), r) : null;

    /// <summary>
    /// <see cref="Before"/> for every wall of the type that keeps a reference line, read before the type's layer set is rewritten:
    /// the set is shared, so once it is rewritten each wall's section is already the new one (GitHub #377).
    /// </summary>
    public static Dictionary<string, double?> BeforeOfType(IModelView m, string typeId) =>
        m.RelatedOf(typeId, IfcClass.RelDefinesByType).Where(w => w.Class == IfcClass.Wall && Stored(w) != null)
            .ToDictionary(w => w.Id, w => Before(m, w));

    /// <summary>
    /// After the wall's build-up changed (a type, a thickness, a flip): its axis set off so the kept reference line is where it was,
    /// <paramref name="before"/> left of the old axis. Its joined neighbours' ends go with it (<see cref="Joins.MoveEnds"/>).
    /// </summary>
    public static void Keep(IEdit edit, string wallId, double? before)
    {
        if (before is not { } y0 || edit.Model.Get(wallId) is not { } wall || Stored(wall) is not { } r) return;
        var shift = y0 - SafeLeft(Walls.Section(edit.Model, wall), r);
        if (Math.Abs(shift) < 1e-9) return;
        var moved = Offset(PathCurve.Of(wall), shift);
        var attrs = wall.CloneAttrs();
        if (moved.IsArc) attrs[PathCurve.Key] = Math.Round(moved.Rise, 9);
        var paths = (edit as ICommandContext)?.Services.Get<IPathElements>();
        if (paths == null)
        {
            attrs["start"] = J(moved.Start);
            attrs["end"] = J(moved.End);
            edit.Replace(wall.With(attrs: attrs));
            return;
        }
        // The joined neighbours keep their own lines (GitHub #378): each end goes where the moved axis meets the neighbour's, so
        // the neighbour's end only slides along it; a curved wall keeps its centre, its arc running on to there.
        var (ns, ne) = (Meet(edit.Model, paths, wall, 0, moved), Meet(edit.Model, paths, wall, 1, moved));
        if (moved.IsArc && ((ns - moved.Start).Length > 1e-12 || (ne - moved.End).Length > 1e-12)) attrs[PathCurve.Key] = Math.Round(Concentric(moved, ns, ne), 9);
        edit.Replace(wall.With(attrs: attrs));
        Joins.MoveEnds(edit, paths, edit.Model.Get(wallId)!, Round(ns), Round(ne));
    }

    /// <summary>
    /// Where a wall's end goes once its axis is <paramref name="moved"/> (set off, concentric): where the moved axis meets the axis of
    /// the one straight wall joined end to end there, the nearest such point to the end set off square (or radially); that end
    /// itself when there is no such wall or the two hardly cross.
    /// </summary>
    static Vec2 Meet(IModelView m, IPathElements paths, Entity wall, int end, PathCurve moved)
    {
        var at = end == 0 ? moved.Start : moved.End;
        var mine = end == 0 ? "ATSTART" : "ATEND";
        var others = Joins.Of(m, wall.Id).Where(r => (string?)r.Attrs?[r.Relating == wall.Id ? "relatingConnection" : "relatedConnection"] == mine
            && (string?)r.Attrs?[r.Relating == wall.Id ? "relatedConnection" : "relatingConnection"] is "ATSTART" or "ATEND").ToList();
        if (others.Count != 1 || m.Get(Joins.Other(others[0], wall.Id)) is not { } other || !paths.IsPath(other.Class) || PathCurve.Of(other).IsArc) return at;
        var (oa, ob) = (Joins.Start(other), Joins.End(other));
        if ((ob - oa).Length < 1e-9) return at;
        var od = (ob - oa).Normalized();
        Vec2? best = null;
        if (!moved.IsArc)
        {
            var d = (moved.End - moved.Start).Normalized();
            var cross = Vec2.Cross(d, od);
            if (Math.Abs(cross) < 0.05) return at;
            best = moved.Start + d * (Vec2.Cross(oa - moved.Start, od) / cross);
        }
        else
        {
            // The neighbour's line crossing the moved axis's circle: the crossing nearest the end set off radially.
            var (c, r) = (moved.Centre, moved.Radius);
            var f = oa - c;
            var b = Vec2.Dot(f, od);
            var disc = b * b - (Vec2.Dot(f, f) - r * r);
            if (disc < 0) return at;
            var q = Math.Sqrt(disc);
            var (p1, p2) = (oa + od * (-b - q), oa + od * (-b + q));
            best = (p1 - at).Length <= (p2 - at).Length ? p1 : p2;
        }
        var shift = (at - (end == 0 ? Joins.Start(wall) : Joins.End(wall))).Length;
        return (best.Value - at).Length <= 4 * shift + 0.05 ? best.Value : at;
    }

    /// <summary>The rise of the arc on <paramref name="c"/>'s circle from <paramref name="s"/> to <paramref name="e"/>, turning the way <paramref name="c"/> does.</summary>
    static double Concentric(PathCurve c, Vec2 s, Vec2 e)
    {
        var centre = c.Centre;
        var sigma = c.Rise > 0 ? -1.0 : 1.0;
        var (ts, te) = (Math.Atan2(s.Y - centre.Y, s.X - centre.X), Math.Atan2(e.Y - centre.Y, e.X - centre.X));
        var delta = (te - ts) * sigma;
        delta = ((delta % (2 * Math.PI)) + 2 * Math.PI) % (2 * Math.PI);
        var mid = ts + sigma * delta / 2;
        var r = ((s - centre).Length + (e - centre).Length) / 2;
        return PathCurve.RiseThrough(s, e, centre + new Vec2(Math.Cos(mid), Math.Sin(mid)) * r);
    }

    static Vec2 Round(Vec2 p) => new(Math.Round(p.X, 9), Math.Round(p.Y, 9));

    /// <summary>The walls keep <paramref name="line"/> as their reference (the core's centre: none); the walls themselves do not move.</summary>
    public static void Set(IEdit edit, IEnumerable<string> ids, Line line)
    {
        var any = false;
        foreach (var id in ids.Distinct())
        {
            any = true;
            var wall = Spatial.Require(edit.Model, id, IfcClass.Wall);
            // Checked against the wall's own layers: a layer face it has.
            LeftOf(Walls.Section(edit.Model, wall), line);
            var attrs = wall.CloneAttrs();
            if (line.IsCoreCentre) { if (attrs.Remove(Key)) edit.Replace(wall.With(attrs: attrs)); continue; }
            attrs[Key] = line.ToJson();
            edit.Replace(wall.With(attrs: attrs));
        }
        if (!any) throw new CommandException("Which wall?");
    }

    /// <summary>A wall just made, its axis set off from the line it was drawn on; a straight one's ends met with a wall drawn before on the same faces.</summary>
    public static Entity Apply(ICommandContext ctx, Entity wall, string reference) => Apply(ctx, wall, Parse(reference), false);

    /// <summary>
    /// A wall just made on <paramref name="reference"/>: its axis set off from the line drawn (a curved wall's concentric with it);
    /// a straight one's ends met with a wall drawn before on the same faces. <paramref name="remember"/>: the wall keeps the line.
    /// </summary>
    public static Entity Apply(ICommandContext ctx, Entity wall, Line reference, bool remember)
    {
        if (remember && !reference.IsCoreCentre)
        {
            var kept = wall.CloneAttrs();
            kept[Key] = reference.ToJson();
            ctx.Replace(wall = wall.With(attrs: kept));
        }
        var y = LeftOf(Walls.Section(ctx.Model, wall), reference);
        if (Math.Abs(y) < 1e-9) return wall;
        if (PathCurve.Of(wall) is { IsArc: true } arc)
        {
            var axis = Offset(arc, -y);
            var arcAttrs = wall.CloneAttrs();
            arcAttrs["start"] = J(axis.Start);
            arcAttrs["end"] = J(axis.End);
            arcAttrs[PathCurve.Key] = Math.Round(axis.Rise, 9);
            var curved = wall.With(attrs: arcAttrs);
            ctx.Replace(curved);
            return curved;
        }
        var (a, b) = (P(wall.Attrs["start"]), P(wall.Attrs["end"]));
        var d = (b - a).Normalized();
        var shift = new Vec2(-d.Y, d.X) * -y;
        var (na, nb) = (a + shift, b + shift);
        var reach = 2.5 * Math.Abs(y) + 0.01;
        var storey = Spatial.StoreyOf(ctx.Model, wall.Id)?.Id;
        // Each end of the line drawn meets at most one wall's free end: the nearest crossing within reach. Both ends are worked
        // out on the line as set off, before either moves, so the second end's crossing is not measured on a line already
        // shortened by the first (a room closed on its faces came out with its last wall askew by up to 2 cm).
        var (sa, sb) = (na, nb);
        var candidates = ctx.Model.OfClass(IfcClass.Wall).Where(w => w.Id != wall.Id && Spatial.StoreyOf(ctx.Model, w.Id)?.Id == storey && w.Attrs[PathCurve.Key] == null).ToList();
        var taken = new HashSet<(string, string)>();
        foreach (var (mine, atStart) in new[] { (sa, true), (sb, false) })
        {
            (Entity Wall, string Key, Vec2 X, double D)? best = null;
            foreach (var other in candidates)
            {
                var (oa, ob) = (P(other.Attrs["start"]), P(other.Attrs["end"]));
                var od = ob - oa;
                if (od.Length < 1e-9 || Math.Abs(Vec2.Cross(d, od.Normalized())) < 0.05) continue;
                // The two axes' lines crossing: where the faces drawn meet, set off alike.
                var t = Vec2.Cross(oa - sa, od) / Vec2.Cross(sb - sa, od);
                var x = sa + (sb - sa) * t;
                foreach (var (theirs, key) in new[] { (oa, "start"), (ob, "end") })
                {
                    if (taken.Contains((other.Id, key)) || !FreeEnd(ctx.Model, other.Id, key)) continue;
                    if ((mine - x).Length < reach && (theirs - x).Length < reach && (mine - theirs).Length < 2 * reach)
                    {
                        var dist = (mine - theirs).Length;
                        if (best == null || dist < best.Value.D) best = (other, key, x, dist);
                    }
                }
            }
            if (best is not { } hit) continue;
            taken.Add((hit.Wall.Id, hit.Key));
            if (atStart) na = hit.X; else nb = hit.X;
            var current = ctx.Model.Get(hit.Wall.Id)!;
            var oattrs = current.CloneAttrs();
            oattrs[hit.Key] = J(hit.X);
            ctx.Replace(current.With(attrs: oattrs));
        }
        if ((nb - na).Length < 1e-3) throw new CommandException("The wall is too short once set off from its line.");
        var attrs = wall.CloneAttrs();
        attrs["start"] = J(na);
        attrs["end"] = J(nb);
        var next = wall.With(attrs: attrs);
        ctx.Replace(next);
        return next;
    }

    /// <summary>A wall's length along its kept reference line (<see cref="LengthAlong"/>): that, its axis's (Length), its line's kind, and whether it is an arc.</summary>
    public readonly record struct Along(double Length, double Axis, string Kind, bool Arc);

    /// <summary>
    /// How long the wall is along the reference line it keeps (GitHub #207, as a location line is measured): the line between the
    /// wall's ends as its joins leave them, so at a mitred corner up to where its face meets the neighbour's, at a butt or a T
    /// where its body stops, at a free end cut at an angle where the cut crosses it; a curved wall's reference arc (concentric with
    /// its axis, so longer outside it, shorter inside). A straight wall's parallel lines between square ends are all as long as its
    /// axis. Derived on every ask; null when the wall keeps no reference line (its axis is the line, and Length says it).
    /// Its Length (the axis's) and its quantities keep their meaning.
    /// </summary>
    public static Along? LengthAlong(IModelView m, IPathElements? paths, Entity wall)
    {
        if (Stored(wall) is not { } r) return null;
        var bands = Walls.Section(m, wall);
        var y = SafeLeft(bands, r);
        var c = PathCurve.Of(wall);
        if (c.IsArc)
        {
            try { return new Along(Offset(c, y).Length, c.Length, r.Kind, true); }
            catch (CommandException) { return null; }
        }
        var (s, e) = JoinedEnds(m, paths, wall, bands, y);
        return new Along((e - s).Length, c.Length, r.Kind, false);
    }

    /// <summary>
    /// A straight wall's reference line <paramref name="y"/> left of its axis, between its ends as its joins leave them (at a mitred
    /// corner where its face meets the neighbour's, at a butt or a T where its body stops, at a free end cut at an angle where the
    /// cut crosses it): what <see cref="LengthAlong"/> measures and what a rise typed in Properties bends (GitHub #233).
    /// </summary>
    static (Vec2 Start, Vec2 End) JoinedEnds(IModelView m, IPathElements? paths, Entity wall, IReadOnlyList<Walls.Band> bands, double y)
    {
        var joined = paths != null ? Joins.EndsOf(m, wall, paths, []) : new (Vec2 Point, EndCut Cut)?[2];
        var ends = Joins.WithOwnEnds(joined, wall, Walls.Frame(wall, m));
        var (s, e) = (ends[0]?.Point ?? Walls.Start(wall), ends[1]?.Point ?? Walls.End(wall));
        var (yMin, yMax) = bands.Count == 0 ? (0d, 0d) : (bands.Min(b => b.From), bands.Max(b => b.To));
        // A join's cut runs straight across the wall, from its right face (Right) to its left (Left): where it crosses the line.
        double At(EndCut cut) => yMax - yMin < 1e-12 ? cut.Right : cut.Right + (cut.Left - cut.Right) * (y - yMin) / (yMax - yMin);
        var dir = (e - s).Length > 1e-12 ? (e - s).Normalized() : (Walls.End(wall) - Walls.Start(wall)).Normalized();
        var left = dir.Perp;
        return (s - dir * At(ends[0]?.Cut ?? EndCut.Square) + left * y, e + dir * At(ends[1]?.Cut ?? EndCut.Square) + left * y);
    }

    /// <summary>
    /// A straight wall's end moved along its axis until its reference line is <paramref name="length"/> long as its joins leave it
    /// (<see cref="LengthAlong"/>; GitHub #207). Its joined neighbours' ends go with it, as when its Length is typed, so a corner's
    /// angle, and the reach of its cut past the end, may change as it moves: the end is found by a few secant steps, all in the
    /// one command (one undo step). Its openings must still fit.
    /// </summary>
    public static void SetLength(ICommandContext ctx, IPathElements paths, string id, double length)
    {
        var wall = Spatial.Require(ctx.Model, id, IfcClass.Wall);
        if (!(length >= 1e-3) || !double.IsFinite(length)) throw new CommandException("A wall's length must be positive.");
        if (PathCurve.Of(wall).IsArc) throw new CommandException("A curved wall's length along its reference line is changed by its grips.");
        if (LengthAlong(ctx.Model, paths, wall) is not { } first) throw new CommandException("The wall keeps no reference line: its Length is its axis's.");
        var start = Walls.Start(wall);
        var dir = (Walls.End(wall) - start).Normalized();
        double Measure() => LengthAlong(ctx.Model, paths, ctx.Model.Get(id)!)!.Value.Length - length;
        void Put(double axis)
        {
            if (!(axis >= 1e-3)) throw new CommandException("The wall would have no length.");
            Joins.MoveEnds(ctx, paths, ctx.Model.Get(id)!, start, Round(start + dir * axis), true, false, true);
        }
        var (a0, f0) = (first.Axis, first.Length - length);
        if (Math.Abs(f0) < 1e-9) return;
        var a1 = a0 - f0;
        Put(a1);
        var f1 = Measure();
        for (var i = 0; i < 12 && Math.Abs(f1) > 1e-9; i++)
        {
            var slope = Math.Abs(a1 - a0) > 1e-12 ? (f1 - f0) / (a1 - a0) : 1;
            if (Math.Abs(slope) < 1e-6) slope = 1;
            (a0, f0) = (a1, f1);
            a1 -= f1 / slope;
            Put(a1);
            f1 = Measure();
        }
        if (Math.Abs(f1) > 1e-6) throw new CommandException("The wall's reference line cannot be made that long with its joins as they are.");
        var after = ctx.Model.Get(id)!;
        foreach (var o in Openings.PlacedOn(ctx.Model, id)) Openings.CheckFits(ctx.Model, after, o.Along, o.Sill, o.Width, o.Height, o.Opening.Id);
    }

    /// <summary>
    /// The walls' arc rise as Properties types it (GitHub #233): a wall that keeps a reference line rises off that line's own chord,
    /// its ends staying where they are, and its axis (concentric, what the wall stores in <see cref="PathCurve.Key"/> as before) follows,
    /// its joined neighbours' ends with it; so a rise of 3 on a 6 m reference line is a half circle of radius 3 centred on the line.
    /// A wall without one rises off its axis, its ends kept, as <c>element.update</c> did. All in one command (one undo step).
    /// </summary>
    public static void SetRise(ICommandContext ctx, IPathElements paths, IEnumerable<string> ids, double rise)
    {
        var list = ids.Distinct().ToList();
        if (list.Count == 0) throw new CommandException("Which wall?");
        foreach (var id in list)
        {
            var wall = Spatial.Require(ctx.Model, id, IfcClass.Wall);
            var axis = PathCurve.Of(wall);
            PathCurve next;
            // Straight again (GitHub #377): the wall goes back exactly where it was before it rose; a straight wall stays as it is.
            if (Stored(wall) is { } kept && Math.Abs(rise) < 1e-6)
            {
                if (axis.IsArc) Straighten(ctx, paths, wall, kept);
                Joins.RefreshKinds(ctx, paths, id);
                continue;
            }
            if (Stored(wall) is { } r)
            {
                var bands = Walls.Section(ctx.Model, wall);
                var y = SafeLeft(bands, r);
                // A straight wall bends its reference line between its ends as its joins leave them, the Length Properties shows (GitHub
                // #233 follow-up: joined at both ends, a 2 m line given a rise of 1 rose off its axis's ends, 2.11 m apart, radius 1.06);
                // its axis, concentric, then runs between those ends' radii. A curved one keeps its reference arc's ends.
                var line = axis.IsArc ? Offset(axis, y) : JoinedEnds(ctx.Model, paths, wall, bands, y) is var (js, je) ? new PathCurve(js, je, 0) : default;
                next = Offset(new PathCurve(line.Start, line.End, PathCurve.CheckRise(rise, line.Chord)), -y);
            }
            else next = axis with { Rise = PathCurve.CheckRise(rise, axis.Chord) };
            var newRise = Math.Abs(next.Rise) < 1e-6 ? 0 : Math.Round(next.Rise, 9);
            var (start, end) = (Round(next.Start), Round(next.End));
            var attrs = wall.CloneAttrs();
            if (newRise != 0) attrs[PathCurve.Key] = newRise; else attrs.Remove(PathCurve.Key);
            var moved = (start - axis.Start).Length > 1e-12 || (end - axis.End).Length > 1e-12;
            var places = Openings.PlacesOnRecognised(ctx.Model, Joins.Of(ctx.Model, id).Select(j => Joins.Other(j, id)).Prepend(id));
            ctx.Replace(wall.With(attrs: attrs));
            if (moved) Joins.MoveEnds(ctx, paths, ctx.Model.Get(id)!, start, end);
            // Its ends kept, its joins are not made again: an in-line join that is a corner now says so (in-app report #393).
            Joins.RefreshKinds(ctx, paths, id);
            var now = ctx.Model.Get(id)!;
            foreach (var o in Openings.PlacedOn(ctx.Model, id)) Openings.CheckFits(ctx.Model, now, o.Along, o.Sill, o.Width, o.Height, o.Opening.Id);
            Openings.KeepPlaces(ctx, places);
        }
    }

    /// <summary>
    /// A curved wall that keeps a reference line made straight again (GitHub #377): the line runs straight between its reference
    /// arc's ends, which a rise typed in Properties never moves, and the axis is put on the line's parallel so that, as its joins
    /// leave it, the line still runs between those very ends (the inverse of <see cref="SetRise"/>, which bends the line between
    /// its joined ends). Its joined neighbours' ends go with it, so a rise set and set back to 0 leaves every wall and every join as
    /// it was. The joins' cuts depend on where the ends are: found by a few steps along the axis, in the one command.
    /// </summary>
    static void Straighten(ICommandContext ctx, IPathElements paths, Entity wall, Line r)
    {
        var id = wall.Id;
        var y = SafeLeft(Walls.Section(ctx.Model, wall), r);
        var refArc = Offset(PathCurve.Of(wall), y);
        var (js, je) = (refArc.Start, refArc.End);
        if ((je - js).Length < 1e-3) throw new CommandException("The wall would have no length.");
        var d = (je - js).Normalized();
        var origin = js - d.Perp * y;
        // From the curved axis's ends brought square onto the straight one: where its neighbours' ends are, so the steps find the
        // place nearest them (a corner's joins could also be met with the neighbours turned).
        var (t0, t1) = (Vec2.Dot(Walls.Start(wall) - origin, d), Vec2.Dot(Walls.End(wall) - origin, d));
        var places = Openings.PlacesOnRecognised(ctx.Model, Joins.Of(ctx.Model, id).Select(j => Joins.Other(j, id)).Prepend(id));
        var attrs = wall.CloneAttrs();
        attrs.Remove(PathCurve.Key);
        ctx.Replace(wall.With(attrs: attrs));
        for (var i = 0; i < 40; i++)
        {
            var (s, e) = (Round(origin + d * t0), Round(origin + d * t1));
            var now = ctx.Model.Get(id)!;
            if ((s - Walls.Start(now)).Length > 1e-12 || (e - Walls.End(now)).Length > 1e-12) Joins.MoveEnds(ctx, paths, now, s, e);
            now = ctx.Model.Get(id)!;
            var (ls, le) = JoinedEnds(ctx.Model, paths, now, Walls.Section(ctx.Model, now), y);
            var (c0, c1) = (Vec2.Dot(js - ls, d), Vec2.Dot(je - le, d));
            if (Math.Abs(c0) < 1e-10 && Math.Abs(c1) < 1e-10) break;
            (t0, t1) = (t0 + c0, t1 + c1);
        }
        var after = ctx.Model.Get(id)!;
        foreach (var o in Openings.PlacedOn(ctx.Model, id)) Openings.CheckFits(ctx.Model, after, o.Along, o.Sill, o.Width, o.Height, o.Opening.Id);
        Openings.KeepPlaces(ctx, places);
    }

    /// <summary>
    /// What the interface is told of a wall that keeps a reference line: the line itself (start, end, arc: its rise) and how far
    /// left of the axis it lies, so its snaps, grips and dimensions use it. Derived, never stored.
    /// </summary>
    public sealed class Props : INodeProps
    {
        public void Add(Entity e, IModelView m, JsonObject props)
        {
            if (e.Class != IfcClass.Wall || Stored(e) is not { } r) return;
            var left = SafeLeft(Walls.Section(m, e), r);
            var line = Offset(PathCurve.Of(e), left);
            var o = new JsonObject { ["start"] = new JsonArray(Math.Round(line.Start.X, 9), Math.Round(line.Start.Y, 9)), ["end"] = new JsonArray(Math.Round(line.End.X, 9), Math.Round(line.End.Y, 9)), ["left"] = Math.Round(left, 9) };
            if (line.IsArc) o["arc"] = Math.Round(line.Rise, 9);
            props["referenceAxis"] = o;
        }
    }
}
