using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>A path element as joins see it now: its axis and its body across it (null: it cannot be joined as it is).</summary>
public delegate JoinWall? PathFrame(Entity entity, IModelView model);

/// <summary>The path elements of the product (walls, strip foundations), offered by the platform as a service.</summary>
public interface IPathElements
{
    bool IsPath(string ifcClass);
    JoinWall? FrameOf(Entity entity, IModelView model);
}

/// <summary>
/// Joins between path elements: elements along an axis (<c>start</c>,
/// <c>end</c>) that a module declares (a wall, a strip foundation). A join is
/// an IfcRelConnectsPathElements: the element that runs through relates (the
/// first of an in-line join), the other is related; its attributes say how
/// they connect (ATSTART, ATEND, ATPATH), its kind and its style (butt or
/// mitre). That is all that is stored: each element's cuts are worked out from
/// it, and from both elements as they are now, whenever its geometry is built,
/// so an edit to either keeps the corner clean. Only elements of the same class
/// join.
/// </summary>
public static class Joins
{
    public const string Class = IfcClass.RelConnectsPathElements;

    public static Vec2 Start(Entity e) => Args.PointOf(e.Attrs["start"]);
    public static Vec2 End(Entity e) => Args.PointOf(e.Attrs["end"]);

    public static IEnumerable<Relation> Of(IModelView m, string id) => m.RelationsOf(id, Class);

    public static Relation? Between(IModelView m, string a, string b) => Of(m, a).FirstOrDefault(r => r.Touches(b));

    public static string Other(Relation r, string id) => r.Relating == id ? r.Related[0] : r.Relating;

    public static JoinStyle StyleOf(Relation r) => (string?)r.Attrs?["style"] == "mitre" ? JoinStyle.Mitre : JoinStyle.Butt;

    /// <summary>On a join: the related element stops in the relating one, which it never cuts or shortens (a flat's inner wall in the building's wall, docs/plan-units.md).</summary>
    public const string StopsOn = "stopsOn";

    public static bool Stops(Relation r) => r.Attrs?[StopsOn] is JsonValue v && v.TryGetValue<bool>(out var on) && on;

    /// <summary>
    /// On a join: every layer of both elements ends where the join cuts the whole body, as a file's bodies are joined (an
    /// Archicad receive, decision 955): no layer turns the corner on its own line, none runs into the other's layers or
    /// interrupts them. The elements' bodies are then the file's, each its own whole section cut square at the joint. A join
    /// made again with the join tools is Lapin's own (the key goes).
    /// </summary>
    public const string AsBodiesKey = "asBodies";

    public static bool AsBodies(Relation r) => r.Attrs?[AsBodiesKey] is JsonValue v && v.TryGetValue<bool>(out var on) && on;

    /// <summary>
    /// On a path element: whether each of its ends joins automatically (<c>{start, end}</c>, the forum's topic #50, decision 546).
    /// Not stored, an end of an element drawn in Lapin joins, and one recognised from a file (its <c>imported</c> record) does
    /// not: the import reproduces the file. An end that does not join automatically keeps the joins it has, which the join
    /// tools still make and take off; <see cref="Auto"/> neither joins it nor brings another element's end to it.
    /// </summary>
    public const string AutoKey = "autoJoin";

    /// <summary>Whether the element's end (0 start, 1 end) joins automatically (<see cref="AutoKey"/>).</summary>
    public static bool AutoAt(Entity e, int end) =>
        e.Attrs[AutoKey] is JsonObject o && o[end == 0 ? "start" : "end"] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : e.Attrs["imported"] == null;

    /// <summary>Whether any end of the element joins automatically; one with neither joins nothing new (not even along its run).</summary>
    public static bool AutoAny(Entity e) => AutoAt(e, 0) || AutoAt(e, 1);

    /// <summary>The attributes with the ends' automatic joining set (null: as it is); both ends stored, so a copy keeps what was asked.</summary>
    public static void SetAuto(JsonObject attrs, Entity e, bool? start, bool? end)
    {
        attrs[AutoKey] = new JsonObject { ["start"] = start ?? AutoAt(e, 0), ["end"] = end ?? AutoAt(e, 1) };
    }

    /// <summary>
    /// How near an end must come to another element to be taken by a join (forum topic 366, point 2; decision 1076). On the project,
    /// a distance in metres: an end joins another element where its axis tip touches that element's body, or comes within the
    /// distance of it, along its own axis (walls join where they meet, as in Archicad: a wall run 10 cm past another's face stays
    /// there, the other stopping on it). A new project starts with <see cref="NewProjectCapture"/>; a project made before has none
    /// and keeps the rule it was drawn with, an end taken within twice the thicker element's thickness of where the axes cross
    /// (up to 0.70 m for a 35 cm wall). On a path element, <c>{start?, end?}</c>: its own distance at that end, over the project's.
    /// </summary>
    public const string CaptureKey = "joinCapture";

    /// <summary>A new project's capture distance, metres: an end drawn a click short of a face still joins it, one drawn past it by more stays there.</summary>
    public const double NewProjectCapture = 0.02;

    /// <summary>The longest capture distance taken, metres.</summary>
    public const double MaxCapture = 1.0;

    /// <summary>A new project starts with <see cref="NewProjectCapture"/>, written on it, so it keeps it whatever a later default.</summary>
    public sealed class NewProject : INewProject
    {
        public void Start(JsonObject projectAttrs) => projectAttrs[CaptureKey] = NewProjectCapture;
    }

    /// <summary>The project's capture distance; null: none set (a project made before, an end taken within twice the thicker's thickness).</summary>
    public static double? ProjectCapture(IModelView m) => Spatial.Project(m)?.Attrs[CaptureKey] is JsonValue v && v.TryGetValue<double>(out var d) && double.IsFinite(d) && d >= 0 ? d : null;

    /// <summary>The element's own capture distance at an end (0 start, 1 end); null: the project's.</summary>
    public static double? OwnCapture(Entity e, int end) =>
        e.Attrs[CaptureKey] is JsonObject o && o[end == 0 ? "start" : "end"] is JsonValue v && v.TryGetValue<double>(out var d) && double.IsFinite(d) && d >= 0 ? d : null;

    /// <summary>The capture distance an end joins by: its own, else the project's; null: by twice the thicker's thickness, as before.</summary>
    public static double? CaptureAt(IModelView m, Entity e, int end) => OwnCapture(e, end) ?? ProjectCapture(m);

    /// <summary>Both elements' ends' capture distances for a join between them (null when none has one: the rule of before).</summary>
    public static JoinCapture? CaptureOf(IModelView m, Entity a, Entity b)
    {
        var p = ProjectCapture(m);
        var c = new JoinCapture(OwnCapture(a, 0) ?? p, OwnCapture(a, 1) ?? p, OwnCapture(b, 0) ?? p, OwnCapture(b, 1) ?? p);
        return c.Any ? c : null;
    }

    /// <summary>Sets (a number) or clears (null) an element's own capture distance at each end given; what is not given stays.</summary>
    public static void SetCapture(JsonObject attrs, Entity e, JsonNode? start, JsonNode? end, bool startGiven, bool endGiven)
    {
        double? Read(JsonNode? n) => n == null ? null : Json.Number(n) is { } d && double.IsFinite(d) && d >= 0 && d <= MaxCapture ? d
            : throw new CommandException($"A capture distance is a length from 0 to {MaxCapture:0.##} m.");
        var s = startGiven ? Read(start) : OwnCapture(e, 0);
        var t = endGiven ? Read(end) : OwnCapture(e, 1);
        if (s == null && t == null) { attrs.Remove(CaptureKey); return; }
        var o = new JsonObject();
        if (s != null) o["start"] = s;
        if (t != null) o["end"] = t;
        attrs[CaptureKey] = o;
    }

    static JoinWall Frame(IPathElements paths, IModelView m, Entity e) =>
        paths.FrameOf(e, m) ?? throw new CommandException($"„{e.Name}” cannot be joined as it is.");

    /// <summary>
    /// The join as it is now, from both elements (by their own frames, or by
    /// <paramref name="frameFor"/>: a strip footing joins as its stem does, with
    /// its own width); null when they no longer meet.
    /// </summary>
    public static WallJoin? Compute(IModelView m, Relation r, IPathElements paths, out string? problem, Func<Entity, JoinWall?>? frameFor = null)
    {
        problem = null;
        if (m.Get(r.Relating) is not { } a || r.Related.Count == 0 || m.Get(r.Related[0]) is not { } b || !paths.IsPath(a.Class) || a.Class != b.Class)
        {
            problem = "A join between elements that are not both there.";
            return null;
        }
        var fa = frameFor?.Invoke(a) ?? paths.FrameOf(a, m);
        var fb = frameFor?.Invoke(b) ?? paths.FrameOf(b, m);
        if (fa == null || fb == null) { problem = "A joined element has no body to join."; return null; }
        (fa, fb) = Tangents(a, b, r, fa, fb);
        var stops = Stops(r);
        try { return WallJoins.Compute(fa, fb, new JoinOptions(Priority: 'a', Style: StyleOf(r), Through: stops ? 'a' : null, Capture: CaptureOf(m, a, b), ThroughPast: stops ? BodyPast(m, a, paths, frameFor) : default)); }
        catch (CommandException ex) { problem = ex.Message; return null; }
    }

    /// <summary>
    /// How far an element's body goes on past each axis end (start, end) as the joins at that end leave it (an L's outer face runs
    /// on past the axis end by about the other wall's half thickness), metres; 0 at a free end. An element another stops in near
    /// its corner (forum topic 473) is met there by that body, not only along its axis between the ends. Joins where this element
    /// is itself the one stopping are left out (so the reckoning never goes round in a circle).
    /// </summary>
    public static (double Start, double End) BodyPast(IModelView m, Entity e, IPathElements paths, Func<Entity, JoinWall?>? frameFor = null)
    {
        var past = new double[2];
        foreach (var r in Of(m, e.Id))
        {
            var at = (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"];
            var i = at switch { "ATSTART" => 0, "ATEND" => 1, _ => -1 };
            if (i < 0 || Stops(r) || Compute(m, r, paths, out _, frameFor) is not { } join) continue;
            var side = r.Relating == e.Id ? join.A : join.B;
            if ((i == 0 ? side.Wall.StartCut : side.Wall.EndCut) is { } cut) past[i] = Math.Max(past[i], Math.Max(cut.Left, cut.Right));
        }
        return (past[0], past[1]);
    }

    /// <summary>
    /// Whether the element's end that a new join would take (<paramref name="c"/>) is already joined to another element than
    /// <paramref name="other"/>, at its tip, away from <paramref name="joint"/> (farther than <see cref="NodeTolerance"/>: not a node
    /// of three there). Taking it would pull that corner's end away from the corner (forum topic 473).
    /// </summary>
    static bool TakenElsewhere(IModelView m, Entity e, Connection c, string other, Vec2 joint)
    {
        if (c == Connection.AtPath) return false;
        var tip = c == Connection.AtStart ? Start(e) : End(e);
        if ((joint - tip).Length <= NodeTolerance) return false;
        var mine = Name(c);
        return Of(m, e.Id).Any(r => !r.Touches(other) && (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"] == mine);
    }

    /// <summary>
    /// <paramref name="ending"/> stopping in <paramref name="through"/>, which is left as it is (a T; <see cref="Stop"/>): the join
    /// worked out, or null when it does not end there (<paramref name="end"/>: the end it must stop by, 0 start, 1 end; null: either).
    /// The through element is met where its body is, past an axis end its corner takes on (<see cref="BodyPast"/>).
    /// </summary>
    static WallJoin? StopTrial(IModelView m, IPathElements paths, Entity through, Entity ending, int? end = null)
    {
        if (PathCurve.Of(through).IsArc || PathCurve.Of(ending).IsArc) return null;
        if (paths.FrameOf(through, m) is not { } ft || paths.FrameOf(ending, m) is not { } fe || JoinWall.Apart(ft, fe)) return null;
        WallJoin trial;
        try { trial = WallJoins.Compute(ft, fe, new JoinOptions(Through: 'a', Capture: CaptureOf(m, through, ending), ThroughPast: BodyPast(m, through, paths))); }
        catch (CommandException) { return null; }
        if (trial.Kind != JoinKind.T || trial.B.Connection == Connection.AtPath) return null;
        if (end != null && trial.B.Connection != (end == 0 ? Connection.AtStart : Connection.AtEnd)) return null;
        return trial;
    }

    /// <summary>Where each end of the element meets its joins: the joint, and the cut there (none: square at its own end).</summary>
    public static (Vec2 Point, EndCut Cut)?[] EndsOf(IModelView m, Entity e, IPathElements paths, List<string> problems, Func<Entity, JoinWall?>? frameFor = null)
    {
        var ends = new (Vec2, EndCut)?[2];
        foreach (var r in Of(m, e.Id))
        {
            var join = Compute(m, r, paths, out var problem, frameFor);
            if (join == null) { problems.Add(problem!); continue; }
            var side = r.Relating == e.Id ? join.A : join.B;
            var i = side.Connection switch { Connection.AtStart => 0, Connection.AtEnd => 1, _ => -1 };
            if (i < 0 || ends[i] != null) continue;
            ends[i] = i == 0 ? (side.Wall.Start, side.Wall.StartCut ?? EndCut.Square) : (side.Wall.End, side.Wall.EndCut ?? EndCut.Square);
        }
        // An end where three or more meet (a tester's report: a V's corner with a third wall going on from it): cut as a fan.
        for (var i = 0; i < 2; i++)
            if (NodeAt(m, e, i, paths, frameFor) is { } fan) ends[i] = fan;
        return ends;
    }

    /// <summary>Whether an element's end is a node of three or more (joined there to two others or more): its layers then follow the fan cut.</summary>
    public static bool IsNode(IModelView m, Entity e, int end)
    {
        var mine = end == 0 ? "ATSTART" : "ATEND";
        return Of(m, e.Id).Count(r => (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"] == mine) >= 2;
    }

    /// <summary>
    /// An element's end joined at one point to two others or more, each by its own end (a node of three walls or more):
    /// all of them taken round the point by the direction each leaves it, every face of this one is cut where it meets
    /// the face of its neighbour on that side, as a mitred corner is between two; null when the end is not such a node
    /// (one join, a T on a run, an arc among them).
    /// </summary>
    static (Vec2 Point, EndCut Cut)? NodeAt(IModelView m, Entity e, int end, IPathElements paths, Func<Entity, JoinWall?>? frameFor)
    {
        if (NodeOf(m, e, end) is not { } partners) return null;
        if ((frameFor?.Invoke(e) ?? paths.FrameOf(e, m)) is not { } me) return null;
        var at = end == 0 ? me.Start : me.End;
        var others = new List<(JoinWall, int)>();
        foreach (var (o, oe) in partners)
        {
            if ((frameFor?.Invoke(o) ?? paths.FrameOf(o, m)) is not { } f) return null;
            // The element running through the node: its two halves, each leaving the node one way.
            if (partners.Count(x => x.E.Id == o.Id) > 1) f = oe == 0 ? f with { Start = at } : f with { End = at };
            others.Add((f, oe));
        }
        return Fan(me, end, others);
    }

    /// <summary>
    /// The others joined at an element's end when it is a node of three or more, each by its end there (0 start, 1 end):
    /// ends joined at one point, or ends on one side of an element running through that point (the forum's topic 164: a
    /// T with two walls or more ending on it at one point), which is then in the list twice, once for each half of it
    /// (0: the half leaving the node towards its end, 1: towards its start). Null when the end is no such node (one join
    /// there, a plain T, ends on both sides of a run, an arc among them).
    /// </summary>
    public static IReadOnlyList<(Entity E, int End)>? NodeOf(IModelView m, Entity e, int end)
    {
        var mine = end == 0 ? "ATSTART" : "ATEND";
        var partners = new List<(Entity E, int End)>();
        Entity? through = null;
        foreach (var r in Of(m, e.Id))
        {
            if ((string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"] != mine) continue;
            var theirs = (string?)r.Attrs?[r.Relating == e.Id ? "relatedConnection" : "relatingConnection"];
            if (m.Get(Other(r, e.Id)) is not { } o) return null;
            if (theirs == "ATPATH")
            {
                if (through != null) return null;
                through = o;
                continue;
            }
            if (theirs is not ("ATSTART" or "ATEND")) return null;
            partners.Add((o, theirs == "ATSTART" ? 0 : 1));
        }
        if (PathCurve.Of(e).IsArc || partners.Any(x => PathCurve.Of(x.E).IsArc)) return null;
        if (through == null) return partners.Count < 2 ? null : partners;
        if (partners.Count == 0 || PathCurve.Of(through).IsArc || !OneSide(through, partners.Prepend((e, end)))) return null;
        partners.Add((through, 0));
        partners.Add((through, 1));
        return partners;
    }

    /// <summary>Whether ends meeting at a point on a straight element's run all lie on one side of it.</summary>
    static bool OneSide(Entity through, IEnumerable<(Entity E, int End)> ends)
    {
        var (ts, td) = (Start(through), (End(through) - Start(through)).Normalized());
        var sides = ends.Select(x => Math.Sign(Vec2.Cross(td, (x.End == 0 ? End(x.E) : Start(x.E)) - ts))).Distinct().ToList();
        return sides.Count == 1 && sides[0] != 0;
    }

    /// <summary>The ends joined at an element's end (each other's end there, none on a run); empty when it is free.</summary>
    static List<(Entity E, int End)> EndsJoinedAt(IModelView m, Entity e, int end, out bool onRun)
    {
        var mine = end == 0 ? "ATSTART" : "ATEND";
        var o = new List<(Entity E, int End)>();
        onRun = false;
        foreach (var r in Of(m, e.Id))
        {
            if ((string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"] != mine) continue;
            var theirs = (string?)r.Attrs?[r.Relating == e.Id ? "relatedConnection" : "relatingConnection"];
            if (theirs is "ATSTART" or "ATEND" && m.Get(Other(r, e.Id)) is { } x) o.Add((x, theirs == "ATSTART" ? 0 : 1));
            else onRun = true;
        }
        return o;
    }

    /// <summary>
    /// The cut of one end of <paramref name="me"/> at a node it shares with <paramref name="others"/> (each by an end): its
    /// face on each side runs to where it meets the facing face of its neighbour round the node on that side. Faces in
    /// line (a straight angle between the two) stop square; a face that would run on past the node more than twice the
    /// wall's thickness (walls all to one side, sharp) stops there.
    /// </summary>
    public static (Vec2 Point, EndCut Cut) Fan(JoinWall me, int myEnd, IReadOnlyList<(JoinWall Wall, int End)> others)
    {
        var all = others.Prepend((me, myEnd)).Select(x =>
        {
            var along = (x.Item1.End - x.Item1.Start).Normalized();
            var into = x.Item2 == 0 ? along : -along;
            return (Wall: x.Item1, End: x.Item2, At: x.Item2 == 0 ? x.Item1.Start : x.Item1.End, Along: along, Into: into, Angle: Math.Atan2(into.Y, into.X));
        }).ToList();
        var self = all[0];
        var sorted = all.OrderBy(x => x.Angle).ToList();
        var k = sorted.IndexOf(self);
        var n = sorted.Count;
        var (ccw, cw) = (sorted[(k + 1) % n], sorted[(k - 1 + n) % n]);
        // The side of a wall facing its counter-clockwise neighbour: the left of the way it leaves the node.
        double CcwSide(JoinWall w, int e) => e == 0 ? w.YMax : w.YMin;
        double CwSide(JoinWall w, int e) => e == 0 ? w.YMin : w.YMax;
        double Reach(double y, (JoinWall Wall, int End, Vec2 At, Vec2 Along, Vec2 Into, double Angle) other, double theirY)
        {
            var gap = Math.Abs(Vec2.Cross(self.Into, other.Into));
            if (gap < 1e-4) return 0;
            var a = self.At + self.Along.Perp * y;
            var b = other.At + other.Along.Perp * theirY;
            var sin = Vec2.Cross(self.Along, other.Along);
            var hit = a + self.Along * (Vec2.Cross(b - a, other.Along) / sin);
            var reach = Vec2.Dot(hit - a, -self.Into);
            // Nearly in line (leaving the opposite ways): faces of unequal offsets meet far off; past twice the thickness either way
            // the face stops square, as in line (in-app report #396).
            if (Vec2.Dot(self.Into, other.Into) < 0 && Math.Abs(reach) > 2 * me.Thickness) return 0;
            return Math.Min(reach, 2 * me.Thickness);
        }
        var toCcw = Reach(CcwSide(me, myEnd), ccw, CwSide(ccw.Wall, ccw.End));
        var toCw = Reach(CwSide(me, myEnd), cw, CcwSide(cw.Wall, cw.End));
        // EndCut: Left is the face at YMax.
        var cut = myEnd == 0 ? new EndCut(toCcw, toCw) : new EndCut(toCw, toCcw);
        return (self.At, cut);
    }

    /// <summary>The attributes an element's own end cuts are kept in: the angle of each free end from square, in degrees (docs/spec-ifc.md, Îmbinările).</summary>
    public const string StartAngle = "startAngle", EndAngle = "endAngle";

    /// <summary>The steepest an end may be cut, in degrees from square.</summary>
    public const double MaxEndAngle = 80;

    /// <summary>
    /// An element's own cut at an end no join takes: the end turned by the angle its attribute gives (degrees from square,
    /// positive taking the left face, +Y, on past the end and the right face short of it), the cut line through the end's
    /// point on the axis, so each layer takes its share of it. Null when the end is square, or the element an arc.
    /// </summary>
    public static (Vec2 Point, EndCut Cut)? OwnEnd(Entity e, JoinWall f, int end)
    {
        var deg = e.NumOrNull(end == 0 ? StartAngle : EndAngle) ?? 0;
        if (Math.Abs(deg) < 1e-6 || PathCurve.Of(e).IsArc) return null;
        var t = Math.Tan(Math.Clamp(deg, -MaxEndAngle, MaxEndAngle) * Math.PI / 180);
        return (end == 0 ? f.Start : f.End, new EndCut(f.YMax * t, f.YMin * t));
    }

    /// <summary>The ends <see cref="EndsOf"/> gives, those no join takes cut as the element's own angles say (<see cref="OwnEnd"/>).</summary>
    public static (Vec2 Point, EndCut Cut)?[] WithOwnEnds((Vec2 Point, EndCut Cut)?[] ends, Entity e, JoinWall? f)
    {
        if (f == null) return ends;
        var o = ends.ToArray();
        for (var i = 0; i < 2; i++) o[i] ??= OwnEnd(e, f, i);
        return o;
    }

    /// <summary>
    /// The frame an element joins by near a point: its own; an arc's, the
    /// tangent line through the arc's point nearest there, as long as the arc
    /// and starting as far back as the point is along it (so a joint at its
    /// start or end is that end).
    /// </summary>
    public static JoinWall Tangent(JoinWall f, Entity e, Vec2 near)
    {
        var c = PathCurve.Of(e);
        if (!c.IsArc) return f;
        var length = c.Length;
        var s = Math.Clamp(c.Project(near), 0, length);
        var (p, t) = (c.PointAt(s), c.TangentAt(s));
        return f with { Start = p - t * s, End = p + t * (length - s) };
    }

    /// <summary>
    /// Two elements' frames for joining each other: straight ones as they are;
    /// an arc by its tangent where they meet (the ends the join names, else the
    /// nearest end of one to the other's path).
    /// </summary>
    static (JoinWall A, JoinWall B) Tangents(Entity a, Entity b, Relation? r, JoinWall fa, JoinWall fb)
    {
        var (ca, cb) = (PathCurve.Of(a), PathCurve.Of(b));
        if (!ca.IsArc && !cb.IsArc) return (fa, fb);
        Vec2? pa = null, pb = null;
        if (r != null && r.Touches(a.Id) && r.Touches(b.Id))
        {
            var mine = (string?)r.Attrs?[r.Relating == a.Id ? "relatingConnection" : "relatedConnection"];
            var theirs = (string?)r.Attrs?[r.Relating == a.Id ? "relatedConnection" : "relatingConnection"];
            pa = mine switch { "ATSTART" => Start(a), "ATEND" => End(a), _ => null };
            pb = theirs switch { "ATSTART" => Start(b), "ATEND" => End(b), _ => null };
        }
        if (pa == null && pb == null)
        {
            var best = double.MaxValue;
            foreach (var p in new[] { Start(a), End(a) })
                if (cb.Distance(p) is var d && d < best) { best = d; (pa, pb) = (p, p); }
            foreach (var p in new[] { Start(b), End(b) })
                if (ca.Distance(p) is var d && d < best - 1e-9) { best = d; (pa, pb) = (p, p); }
        }
        pa ??= pb;
        pb ??= pa;
        return (Tangent(fa, a, pa!.Value), Tangent(fb, b, pb!.Value));
    }

    /// <summary>Two elements' frames for joining each other (null when either cannot be joined as it is).</summary>
    static (JoinWall A, JoinWall B)? Pair(IPathElements paths, IModelView m, Entity a, Entity b)
    {
        if (paths.FrameOf(a, m) is not { } fa || paths.FrameOf(b, m) is not { } fb) return null;
        return Tangents(a, b, Between(m, a.Id, b.Id), fa, fb);
    }

    static string Name(Connection c) => c switch { Connection.AtStart => "ATSTART", Connection.AtEnd => "ATEND", _ => "ATPATH" };

    /// <summary>
    /// Joins two elements: the join is worked out (refused with the reason when
    /// they do not meet), their joined axis ends brought to the crossing, and
    /// the relationship written, in place of any the pair already had. Without
    /// a priority, the element that ran through before still does; without a style, the pair keeps
    /// its own, and a new corner is mitred (decision 175; a T is butt whatever is asked).
    /// </summary>
    /// <param name="stop"><paramref name="b"/> stops in <paramref name="a"/>, which is left as it is (<see cref="StopsOn"/>); a join made so stays so.</param>
    /// <param name="extend">Ends short of the joint are carried on to it (<see cref="JoinOptions.Extend"/>; Join walls, forum topic 249), at most <see cref="EndReach.MaxCarry"/> (forum topic 516).</param>
    /// <param name="asBodies">Every layer ends where the join cuts the whole body (<see cref="AsBodiesKey"/>; a join found in a file).</param>
    public static WallJoin Join(IEdit edit, IPathElements paths, Entity a, Entity b, JoinStyle? style = null, char? priority = null, bool stop = false, bool extend = false, bool asBodies = false)
    {
        if (a.Id == b.Id) throw new CommandException("An element cannot be joined to itself.");
        if (a.Class != b.Class) throw new CommandException($"A {a.Class} joins only a {a.Class}.");
        // Two options of one set never meet (docs/plan-design-options.md): only one of them is ever built.
        if (!DesignOptions.Coexist(edit.Model, DesignOptions.OptionOf(edit, a), DesignOptions.OptionOf(edit, b)))
            throw new CommandException($"„{a.Name}” and „{b.Name}” are in two options of one set: they never meet.");
        var existing = Between(edit.Model, a.Id, b.Id);
        char? through = stop ? 'a' : existing != null && Stops(existing) ? existing.Relating == a.Id ? 'a' : 'b' : null;
        priority ??= existing == null ? null : existing.Relating == a.Id ? 'a' : 'b';
        // A curved element and a straight one: the arc runs through (on along its tangent), the straight one stops at its face.
        if (priority == null && PathCurve.Of(a).IsArc != PathCurve.Of(b).IsArc) priority = PathCurve.Of(a).IsArc ? 'a' : 'b';
        var (fa, fb) = Tangents(a, b, existing, Frame(paths, edit.Model, a), Frame(paths, edit.Model, b));
        var join = WallJoins.Compute(fa, fb, new JoinOptions(Priority: priority, Style: style ?? (existing != null ? StyleOf(existing) : JoinStyle.Mitre), Through: through,
            // Carried on along a straight axis only: an arc's frame is only a tangent.
            Extend: extend && !PathCurve.Of(a).IsArc && !PathCurve.Of(b).IsArc, Capture: CaptureOf(edit.Model, a, b),
            ThroughPast: through == null ? default : BodyPast(edit.Model, through == 'a' ? a : b, paths)));
        // A new corner or in-line join that would take an end already joined to a third element elsewhere (a wall drawn a few
        // centimetres from a corner, its body within the capture distance of the corner's end; forum topic 473): the other stops in
        // that element instead, which keeps its corner. Both ends taken, or no such T: as before.
        if (existing == null && through == null && join.Kind is JoinKind.L or JoinKind.Butt && !asBodies)
        {
            var takenA = TakenElsewhere(edit.Model, a, join.A.Connection, b.Id, join.Point);
            var takenB = TakenElsewhere(edit.Model, b, join.B.Connection, a.Id, join.Point);
            if (takenA != takenB && (takenA ? StopTrial(edit.Model, paths, a, b) : StopTrial(edit.Model, paths, b, a)) != null)
                return takenA ? Join(edit, paths, a, b, JoinStyle.Butt, stop: true, extend: extend) : Join(edit, paths, b, a, JoinStyle.Butt, stop: true, extend: extend);
        }
        // A crossing is worked out on straight axes: an arc's frame is only a tangent, which says nothing of where it crosses.
        if (join.Kind == JoinKind.X && (PathCurve.Of(a).IsArc || PathCurve.Of(b).IsArc))
            throw new CommandException("A curved element is not joined where it crosses another: split it there.");
        // Carried on to the joint (Join walls): at most EndReach.MaxCarry, as every tool that works out where an end goes (forum topic 516).
        if (extend)
            foreach (var (e, side) in new[] { (a, join.A), (b, join.B) })
                EndReach.Check((side.Wall.End - side.Wall.Start).Length - (End(e) - Start(e)).Length, e.Name);
        MoveAxis(edit, a, join.A);
        MoveAxis(edit, b, join.B);
        var (relating, related, relatingSide, relatedSide) = join.Relating == 'a' ? (a, b, join.A, join.B) : (b, a, join.B, join.A);
        var attrs = new JsonObject
        {
            ["relatingConnection"] = Name(relatingSide.Connection),
            ["relatedConnection"] = Name(relatedSide.Connection),
            ["kind"] = join.Kind.ToString(),
            // In line (an arc running on along its tangent) a join has no style of its own: it keeps the corner's it would be, the
            // one asked, else its own, else a new corner's (mitre), so a wall bent into a half circle and made straight again is
            // mitred as it was (GitHub #377), and an arc split and one part made straight meets the other as a fresh corner does,
            // not butted along a shallow angle (in-app report #393).
            ["style"] = (join.Kind == JoinKind.Butt ? style ?? (existing != null ? StyleOf(existing) : JoinStyle.Mitre) : join.Style) == JoinStyle.Mitre ? "mitre" : "butt",
        };
        if (through != null) attrs[StopsOn] = true;
        if (asBodies) attrs[AsBodiesKey] = true;
        if (existing != null) edit.ReplaceRelation(existing with { Relating = relating.Id, Related = [related.Id], Attrs = attrs });
        else edit.AddRelation(new Relation(edit.NewId(), Class, relating.Id, [related.Id], attrs));
        return join;
    }

    /// <summary>The element's axis brought to the join: a straight one both ends as the join has them; an arc only its joined end (its frame is a tangent).</summary>
    static void MoveAxis(IEdit edit, Entity e, JoinSide side)
    {
        var current = edit.Model.Get(e.Id)!;
        var (start, end) = (side.Wall.Start, side.Wall.End);
        if (PathCurve.Of(current).IsArc)
            (start, end) = side.Connection switch
            {
                Connection.AtStart => (start, End(current)),
                Connection.AtEnd => (Start(current), end),
                _ => (Start(current), End(current)),
            };
        if ((Start(current) - start).Length < 1e-12 && (End(current) - end).Length < 1e-12) return;
        var attrs = current.CloneAttrs();
        attrs["start"] = new JsonArray(start.X, start.Y);
        attrs["end"] = new JsonArray(end.X, end.Y);
        edit.Replace(current.With(attrs: attrs));
    }

    /// <summary>
    /// An end of a straight element, free, stopped in the nearest of <paramref name="walls"/> it ends on: a T that leaves that
    /// wall as it is, the end brought to its axis and cut at its face. The wall it stopped in, or null when none is near.
    /// </summary>
    public static Entity? Stop(IEdit edit, IPathElements paths, Entity e, int end, IEnumerable<Entity> walls)
    {
        var m = edit.Model;
        if (PathCurve.Of(e).IsArc || paths.FrameOf(e, m) is not { } fe) return null;
        var at = end == 0 ? Start(e) : End(e);
        var option = DesignOptions.Any(m) ? DesignOptions.OptionOf(edit, e) : null;
        foreach (var wall in walls.Where(w => w.Id != e.Id && w.Class == e.Class && !PathCurve.Of(w).IsArc && Between(m, w.Id, e.Id) == null
            && (option == null || DesignOptions.Coexist(m, option, DesignOptions.OptionOf(edit, w)))).OrderBy(w => DistanceTo(w, at)))
        {
            if (paths.FrameOf(wall, m) is not { } fw || JoinWall.Apart(fw, fe)) continue;
            if (StopTrial(m, paths, wall, e, end) == null) continue;
            Join(edit, paths, wall, e, JoinStyle.Butt, stop: true);
            return wall;
        }
        return null;
    }

    /// <summary>The ends of the element that a join already takes (start, end).</summary>
    public static bool[] JoinedEnds(IModelView m, Entity e)
    {
        var o = new bool[2];
        foreach (var r in Of(m, e.Id))
        {
            var connection = (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"];
            if (connection == "ATSTART") o[0] = true;
            if (connection == "ATEND") o[1] = true;
        }
        return o;
    }

    /// <summary>
    /// Joins an element where it meets the elements of its class on its
    /// storey, as drawing does: each free end to the nearest it ends on (a
    /// corner, an in-line element, or another's path), and the free ends of
    /// others that end on its path. A corner already joined is left as it is.
    /// </summary>
    /// <summary>How near ends must be to share a node of three or more.</summary>
    public const double NodeTolerance = 0.01;

    /// <param name="skip">Elements left out (what moved or was copied with it keeps its joins among them as they were, decision 531).</param>
    /// <param name="thickness">Each element's thickness as joins see it, kept across the calls of one command (null: worked out each call).</param>
    /// <remarks>
    /// An element whose main material stays out of joins (<see cref="Materials.Joins"/>, forum topic 59) neither joins nor is joined.
    /// Each end's <see cref="AutoKey"/> is kept (decision 546): an end that does not join automatically is not joined, nor is
    /// another's end brought to it; an element neither of whose ends does joins nothing, and nothing joins it along its run but
    /// an end stopping on it (it is left whole, as a T's through element is).
    /// </remarks>
    public static void Auto(IEdit edit, IPathElements paths, string id, JoinStyle style = JoinStyle.Mitre, IReadOnlySet<string>? skip = null,
        Dictionary<string, double>? thickness = null)
    {
        var m = edit.Model;
        // An element of a material that stays out of joins (forum topic 59) joins nothing automatically, nor is joined.
        if (m.Get(id) is not { } e || !paths.IsPath(e.Class) || !AutoAny(e) || !Materials.Joins(m, e)) return;
        var storey = Spatial.StoreyOf(m, id);
        // Only those near enough to meet are tried (a move of hundreds of walls tried each against the whole storey, decision 531):
        // two meet only within twice the thicker's thickness of each other's ends (WallJoins.Compute); the margin covers an end a join moves first.
        thickness ??= [];
        double Thick(Entity x) => thickness.TryGetValue(x.Id, out var t) ? t : thickness[x.Id] = paths.FrameOf(x, m)?.Thickness ?? double.PositiveInfinity;
        var straight = !PathCurve.Of(e).IsArc;
        var (s0, s1) = (Start(e), End(e));
        bool Near(Entity o) => !straight || PathCurve.Of(o).IsArc || SegmentsDistance(s0, s1, Start(o), End(o)) <= 6 * Math.Max(Thick(e), Thick(o)) + 0.05;
        // One above the other (a wall set on another by its base offset, on the same storey and axis): they do not meet.
        var own = paths.FrameOf(e, m);
        bool Level(Entity o) => own == null || paths.FrameOf(o, m) is not { } fo || !JoinWall.Apart(own, fo);
        // Two options of one set never meet (docs/plan-design-options.md); one made in this command is in the active option.
        var options = DesignOptions.Any(m);
        var option = options ? DesignOptions.OptionOf(edit, e) : null;
        bool Meets(Entity o) => !options || DesignOptions.Coexist(m, option, DesignOptions.OptionOf(edit, o));
        var others = Neighbours(m, e, storey, own)
            .Where(o => o.Class == e.Class && o.Id != id && skip?.Contains(o.Id) != true && o.Attrs["start"] is JsonArray && o.Attrs["end"] is JsonArray
                && Near(o) && Between(m, id, o.Id) == null && Materials.Joins(m, o) && Level(o) && Meets(o)).ToList();
        foreach (var end in new[] { 0, 1 })
        {
            e = m.Get(id)!;
            if (JoinedEnds(m, e)[end] || !AutoAt(e, end)) continue;
            var at = end == 0 ? Start(e) : End(e);
            var joinedHere = false;
            // The ends joined at this point so far, and the element whose run it ends on there (a T of two or more ends, topic 164).
            var endsHere = new List<(Entity E, int End)>();
            Entity? runHere = null;
            foreach (var other in others.OrderBy(o => DistanceTo(o, at)))
            {
                if (Between(m, id, other.Id) != null) continue;
                var current = m.Get(other.Id)!;
                if (Pair(paths, m, e, current) is not (var fe, var fo)) continue;
                WallJoin trial;
                try { trial = WallJoins.Compute(fe, fo, new JoinOptions(Style: style, Capture: CaptureOf(m, e, current))); }
                catch (CommandException) { continue; }
                if (trial.A.Connection != (end == 0 ? Connection.AtStart : Connection.AtEnd)) continue;
                // An end already joined there: a node of three or more when the two ends are at the same point (each cut as a
                // fan, NodeAt), else left alone.
                var theirs = trial.B.Connection == Connection.AtStart ? 0 : 1;
                var node = trial.B.Connection != Connection.AtPath && ((theirs == 0 ? Start(current) : End(current)) - at).Length <= NodeTolerance;
                // A run through the very point (the forum's topic 164): this end and the ends there make a T node on it, on one side of it.
                var onRun = trial.B.Connection == Connection.AtPath && (trial.Point - at).Length <= NodeTolerance;
                // Their end there does not join automatically (decision 546): it stays where it is.
                if (trial.B.Connection != Connection.AtPath && !AutoAt(current, theirs)) continue;
                // Their end joined already elsewhere (a corner a few centimetres off): it stays where it is, and this end stops in that
                // element when the crossing is on its run or in its corner's body (forum topic 473).
                if (trial.B.Connection != Connection.AtPath && JoinedEnds(m, current)[theirs] && !node)
                {
                    // Its axis running into the corner's very point (forum topic 587): a node there, not a stop in one of its walls.
                    if (!joinedHere && trial.Kind == JoinKind.L && IntoCorner(edit, paths, current, theirs, m.Get(id)!, end, style))
                    {
                        joinedHere = true;
                        break;
                    }
                    if (!joinedHere && trial.Kind is JoinKind.L or JoinKind.Butt && StopTrial(m, paths, current, m.Get(id)!, end) != null)
                    {
                        Join(edit, paths, current, m.Get(id)!, JoinStyle.Butt, stop: true);
                        joinedHere = true;
                        break;
                    }
                    continue;
                }
                if (joinedHere && !node && !(onRun && runHere == null)) continue;
                // A T node takes the ends on one side of the run only; the others stay as they are.
                if (node && runHere != null && !OneSide(runHere, endsHere.Append((current, theirs)).Prepend((m.Get(id)!, end)))) continue;
                if (joinedHere && onRun && !OneSide(current, endsHere.Prepend((m.Get(id)!, end)))) continue;
                Join(edit, paths, e, current, trial.Kind == JoinKind.L ? style : JoinStyle.Butt);
                joinedHere = true;
                if (node) endsHere.Add((current, theirs));
                if (onRun) runHere = current;
                // Only more ends at this very point (or a run through it) join it after the first.
                if (!node && !onRun) break;
            }
        }
        // Others whose free end lies on this element's path: a T, this one through.
        foreach (var other in others)
        {
            if (Between(m, id, other.Id) != null) continue;
            var current = m.Get(other.Id)!;
            e = m.Get(id)!;
            if (Pair(paths, m, e, current) is not (var fe, var fo)) continue;
            WallJoin trial;
            try { trial = WallJoins.Compute(fe, fo, new JoinOptions(Capture: CaptureOf(m, e, current))); }
            catch (CommandException) { continue; }
            if (trial.Kind is JoinKind.L or JoinKind.Butt && trial.B.Connection != Connection.AtPath && JoinedEnds(m, e)[trial.A.Connection == Connection.AtStart ? 0 : 1]
                && TakenElsewhere(m, e, trial.A.Connection, current.Id, trial.Point))
            {
                // A free end a few centimetres from this element's corner (forum topic 473): it stops in this element, the corner kept;
                // its axis running into the corner's very point (forum topic 587), a node there.
                var end = trial.B.Connection == Connection.AtStart ? 0 : 1;
                if (JoinedEnds(m, current)[end] || !AutoAt(current, end)) continue;
                if (trial.Kind == JoinKind.L && IntoCorner(edit, paths, e, trial.A.Connection == Connection.AtStart ? 0 : 1, current, end, style)) continue;
                if (StopTrial(m, paths, e, current, end) != null) Join(edit, paths, e, current, JoinStyle.Butt, stop: true);
                continue;
            }
            if (trial.Kind != JoinKind.T || trial.A.Connection != Connection.AtPath) continue;
            var theirEnd = trial.B.Connection == Connection.AtStart ? 0 : 1;
            if (!AutoAt(current, theirEnd)) continue;
            if (JoinedEnds(m, current)[theirEnd])
            {
                // An end joined to other ends at one point (a corner, a node) that this run passes through: a T node on it (the
                // forum's topic 164), when they all lie on one side of it and none is on a run already.
                var at = theirEnd == 0 ? Start(current) : End(current);
                var ends = EndsJoinedAt(m, current, theirEnd, out var onRun);
                if (onRun || ends.Count == 0 || (trial.Point - at).Length > NodeTolerance
                    || ends.Any(x => ((x.End == 0 ? Start(x.E) : End(x.E)) - at).Length > NodeTolerance) || !OneSide(e, ends.Prepend((current, theirEnd)))) continue;
            }
            Join(edit, paths, e, current);
        }
        // Others whose run this element's run crosses: an X, the one already there through (the thicker, when they differ).
        foreach (var other in others)
        {
            if (Between(m, id, other.Id) != null) continue;
            var current = m.Get(other.Id)!;
            e = m.Get(id)!;
            if (PathCurve.Of(e).IsArc || PathCurve.Of(current).IsArc || !AutoAny(current)) continue;
            if (Pair(paths, m, current, e) is not (var fo, var fe)) continue;
            WallJoin trial;
            try { trial = WallJoins.Compute(fo, fe, new JoinOptions(Capture: CaptureOf(m, current, e))); }
            catch (CommandException) { continue; }
            if (trial.Kind != JoinKind.X) continue;
            Join(edit, paths, current, e);
        }
    }

    /// <summary>
    /// A free end whose axis runs into the point of a corner already made (the corner's walls joined there end to end), within
    /// a quarter of its thickness of it: its tip is put on that point and it joins every wall there, a node of three or more cut
    /// as a fan (forum topic 587, decision 4121: a short wall drawn up from a V's outer corner stopped on one of the V's walls only,
    /// leaving a hole on the other side). One whose axis passes farther from the point still stops in the wall it reaches (forum
    /// topic 473). Whether it did.
    /// </summary>
    static bool IntoCorner(IEdit edit, IPathElements paths, Entity corner, int cornerEnd, Entity ending, int end, JoinStyle style)
    {
        var m = edit.Model;
        if (PathCurve.Of(corner).IsArc || PathCurve.Of(ending).IsArc || paths.FrameOf(ending, m) is not { } fe) return false;
        var point = cornerEnd == 0 ? Start(corner) : End(corner);
        var ends = EndsJoinedAt(m, corner, cornerEnd, out var onRun);
        if (onRun || ends.Count == 0 || ends.Any(x => ((x.End == 0 ? Start(x.E) : End(x.E)) - point).Length > NodeTolerance)) return false;
        var (tip, far) = end == 0 ? (Start(ending), End(ending)) : (End(ending), Start(ending));
        var d = tip - far;
        if (d.Length < 1e-9) return false;
        var off = Math.Abs(Vec2.Cross(d.Normalized(), point - far));
        if (off > Math.Max(NodeTolerance, fe.Thickness / 4) || (point - far).Length < 1e-3) return false;
        // Every wall at the corner must share its height (one above or below is never joined).
        var walls = ends.Select(x => x.E).Prepend(corner).Select(x => m.Get(x.Id)!).ToList();
        if (walls.Any(w => paths.FrameOf(w, m) is not { } fw || JoinWall.Apart(fw, fe) || !AutoAt(w, w.Id == corner.Id ? cornerEnd : ends.First(x => x.E.Id == w.Id).End))) return false;
        var attrs = m.Get(ending.Id)!.CloneAttrs();
        attrs[end == 0 ? "start" : "end"] = new JsonArray(point.X, point.Y);
        edit.Replace(m.Get(ending.Id)!.With(attrs: attrs));
        foreach (var w in walls)
        {
            var e = m.Get(ending.Id)!;
            if (Between(m, e.Id, w.Id) != null) continue;
            try { Join(edit, paths, e, m.Get(w.Id)!, style); }
            catch (CommandException) { }
        }
        return true;
    }

    /// <summary>
    /// The elements an element may meet, whatever their class: those on its storey, and, when its levels are known (a wall), those
    /// of the storeys whose elements may share its height (forum topic 590, decision 4120: a foundation wall going up past the
    /// ground floor meets the ground floor's walls). A storey is looked at when its band (its level to the next storey's) or the
    /// band of the storey above it reaches into the element's height, so an element going up one storey from below is found too;
    /// whether the two really share height is <see cref="JoinWall.Apart"/>'s to say. Only those few storeys are read, never the whole model.
    /// </summary>
    static IEnumerable<Entity> Neighbours(IModelView m, Entity e, Entity? storey, JoinWall? own)
    {
        if (storey == null) return m.OfClass(e.Class);
        var mine = m.RelatedOf(storey.Id, IfcClass.RelContainedInSpatialStructure);
        if (own is not { Bottom: { } bottom, Top: { } top }) return mine;
        var storeys = Spatial.Storeys(m).ToList();
        var near = new List<IEnumerable<Entity>> { mine };
        for (var i = 0; i < storeys.Count; i++)
        {
            if (storeys[i].Id == storey.Id) continue;
            // From its level up to the level of the storey two above (its own band and the next one's).
            var from = storeys[i].Num("elevation");
            var to = i + 2 < storeys.Count ? storeys[i + 2].Num("elevation") : double.PositiveInfinity;
            if (from < top - JoinWall.HeightOverlap && to > bottom + JoinWall.HeightOverlap)
                near.Add(m.RelatedOf(storeys[i].Id, IfcClass.RelContainedInSpatialStructure));
        }
        return near.Count == 1 ? mine : near.SelectMany(x => x);
    }

    /// <summary>How near two straight axes come (0 when they cross).</summary>
    static double SegmentsDistance(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double Side(Vec2 p, Vec2 q, Vec2 r) => Vec2.Cross(q - p, r - p);
        var (d1, d2, d3, d4) = (Side(c, d, a), Side(c, d, b), Side(a, b, c), Side(a, b, d));
        if ((d1 > 0) != (d2 > 0) && (d3 > 0) != (d4 > 0) && d1 != 0 && d2 != 0 && d3 != 0 && d4 != 0) return 0;
        return Math.Min(Math.Min(Polyline2.SegmentDistance(a, c, d), Polyline2.SegmentDistance(b, c, d)),
            Math.Min(Polyline2.SegmentDistance(c, a, b), Polyline2.SegmentDistance(d, a, b)));
    }

    static double DistanceTo(Entity e, Vec2 p)
    {
        if (PathCurve.Of(e) is { IsArc: true } c) return c.Distance(p);
        var a = Start(e);
        var d = End(e) - a;
        var t = Math.Clamp(Vec2.Dot(p - a, d) / Math.Max(Vec2.Dot(d, d), 1e-12), 0, 1);
        return (a + d * t - p).Length;
    }

    /// <summary>
    /// Gives an element new axis ends. With <paramref name="moveJoinedEnds"/>,
    /// a moved end that is a corner (or an in-line joint) brings the other
    /// element's joined end along; without, the other holds the corner and the
    /// moved end goes back to it; detached, the moved end goes alone and the
    /// join stays only while the two still meet. Every join of what moved is worked out again:
    /// one that no longer holds goes, and the moved free ends join what they
    /// now meet.
    /// </summary>
    /// <param name="auto">False (a grip dragged with Alt, decision 1076; a wall reversed): the moved ends go where they are put, nothing new is
    /// joined, and a join at a moved end that would take it elsewhere goes.</param>
    public static void MoveEnds(IEdit edit, IPathElements paths, Entity e, Vec2 start, Vec2 end, bool moveJoinedEnds = true, bool detach = false, bool auto = true)
    {
        if ((end - start).Length < 1e-3) throw new CommandException("An element needs two different points: it would have no length.");
        var m = edit.Model;
        var oldStart = Start(e);
        var oldEnd = End(e);
        var moved = new HashSet<string> { e.Id };
        foreach (var r in Of(m, e.Id).ToList())
        {
            var mineConn = (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"];
            var theirsConn = (string?)r.Attrs?[r.Relating == e.Id ? "relatedConnection" : "relatingConnection"];
            if (theirsConn is not ("ATSTART" or "ATEND")) continue;
            var (from, to) = mineConn switch { "ATSTART" => (oldStart, start), "ATEND" => (oldEnd, end), _ => (default(Vec2?), default(Vec2)) };
            if (from == null || (to - from.Value).Length < 1e-12) continue;
            if (m.Get(Other(r, e.Id)) is not { } other) continue;
            if (detach) continue;
            if (moveJoinedEnds)
            {
                // The other's far end, where its joined end would go: it would have no length.
                var far = theirsConn == "ATSTART" ? End(other) : Start(other);
                if ((to - far).Length < 1e-3) throw new CommandException("The joined element would have no length: its end would land on its other end.");
                var attrs = other.CloneAttrs();
                attrs[theirsConn == "ATSTART" ? "start" : "end"] = new JsonArray(to.X, to.Y);
                edit.Replace(other.With(attrs: attrs));
                moved.Add(other.Id);
            }
            else if (mineConn == "ATSTART") start = from.Value;
            else end = from.Value;
        }
        var current = m.Get(e.Id)!;
        var next = current.CloneAttrs();
        next["start"] = new JsonArray(start.X, start.Y);
        next["end"] = new JsonArray(end.X, end.Y);
        edit.Replace(current.With(attrs: next));
        if (!auto)
        {
            // Put where they are dropped: a join at a moved end that would bring it elsewhere goes.
            var movedEnd = new[] { (start - oldStart).Length > 1e-12, (end - oldEnd).Length > 1e-12 };
            foreach (var r in Of(m, e.Id).ToList())
            {
                var mine = (string?)r.Attrs?[r.Relating == e.Id ? "relatingConnection" : "relatedConnection"];
                var i = mine switch { "ATSTART" => 0, "ATEND" => 1, _ => -1 };
                if (i < 0 || !movedEnd[i]) continue;
                var join = Compute(m, r, paths, out _);
                var side = join == null ? null : r.Relating == e.Id ? join.A : join.B;
                var tip = side == null ? (Vec2?)null : i == 0 ? side.Wall.Start : side.Wall.End;
                var wanted = i == 0 ? start : end;
                if (tip == null || (tip.Value - wanted).Length > 1e-6) edit.RemoveRelation(r.Id);
            }
        }
        Refresh(edit, paths, moved);
        if (auto) foreach (var id in moved) Auto(edit, paths, id);
    }

    /// <summary>
    /// What an element's end would join if it were put at <paramref name="at"/> (the join target shown while an end is dragged,
    /// decision 1076): the nearest element it would be joined to automatically there, the kind of join and the joint; null when
    /// none (or the end does not join automatically). Nothing changes in the model.
    /// </summary>
    public static (Entity Other, JoinKind Kind, Vec2 Point)? Target(IModelView m, IPathElements paths, Entity e, int end, Vec2 at)
    {
        if (!paths.IsPath(e.Class) || !AutoAt(e, end) || !Materials.Joins(m, e)) return null;
        var attrs = e.CloneAttrs();
        attrs[end == 0 ? "start" : "end"] = new JsonArray(at.X, at.Y);
        var moved = e.With(attrs: attrs);
        if ((End(moved) - Start(moved)).Length < 1e-3) return null;
        var storey = Spatial.StoreyOf(m, e.Id);
        var others = Neighbours(m, moved, storey, paths.FrameOf(moved, m))
            .Where(o => o.Class == e.Class && o.Id != e.Id && o.Attrs["start"] is JsonArray && o.Attrs["end"] is JsonArray && Materials.Joins(m, o));
        // The element joined at this end now stays a candidate: dragged, its join is worked out again.
        foreach (var other in others.OrderBy(o => DistanceTo(o, at)).Take(24))
        {
            if (paths.FrameOf(moved, m) is not { } fe || paths.FrameOf(other, m) is not { } fo || JoinWall.Apart(fe, fo)) continue;
            (fe, fo) = Tangents(moved, other, null, fe, fo);
            WallJoin trial;
            try { trial = WallJoins.Compute(fe, fo, new JoinOptions(Capture: CaptureOf(m, moved, other))); }
            catch (CommandException) { continue; }
            if (trial.A.Connection != (end == 0 ? Connection.AtStart : Connection.AtEnd)) continue;
            var theirs = trial.B.Connection == Connection.AtStart ? 0 : 1;
            if (trial.B.Connection != Connection.AtPath && !AutoAt(other, theirs)) continue;
            return (other, trial.Kind, trial.Point);
        }
        return null;
    }

    /// <summary>
    /// Brings each join of the element's stored kind up to date with what it is now (an in-line join between an arc's two parts
    /// that became a corner when one was made straight, in-app report #393), leaving its ends, style and priority as they are.
    /// </summary>
    public static void RefreshKinds(IEdit edit, IPathElements paths, string id)
    {
        var m = edit.Model;
        foreach (var r in Of(m, id).ToList())
            if (Compute(m, r, paths, out _) is { } now && (string?)r.Attrs?["kind"] is { } kind && kind != now.Kind.ToString())
            {
                var attrs = (JsonObject)r.Attrs!.DeepClone();
                attrs["kind"] = now.Kind.ToString();
                edit.ReplaceRelation(r with { Attrs = attrs });
            }
    }

    /// <summary>Works out these elements' joins again: still meeting, they are rewritten (axes to the crossing); not, they go.</summary>
    /// <param name="only">The joins to work out again (all of them when null).</param>
    public static void Refresh(IEdit edit, IPathElements paths, IEnumerable<string> ids, Func<Relation, bool>? only = null)
    {
        var m = edit.Model;
        foreach (var r in ids.SelectMany(id => Of(m, id)).DistinctBy(r => r.Id).Where(r => only?.Invoke(r) != false).ToList())
        {
            if (m.GetRelation(r.Id) is not { } current) continue;
            // One above the other now (or since an older build joined them so): they no longer meet.
            if (Compute(m, current, paths, out _) == null || Stacked(m, paths, current)) { edit.RemoveRelation(current.Id); continue; }
            Join(edit, paths, m.Get(current.Relating)!, m.Get(current.Related[0])!, StyleOf(current), 'a');
        }
    }

    /// <summary>
    /// Removes the element's joins with those it now stands above or below (its height or base changed, or an older build joined
    /// them so: a user's House C4), and joins its ends then free to what they meet. Whether any went.
    /// </summary>
    /// <param name="levelsBefore">The element's frame before the edit: when its base or top moved, its free ends join what they now
    /// share height with (a wall's base lowered into a foundation wall's height, forum topic 590), whether or not a join went.</param>
    public static bool DropStacked(IEdit edit, IPathElements paths, string id, JoinWall? levelsBefore = null)
    {
        var m = edit.Model;
        var gone = Of(m, id).Where(r => Stacked(m, paths, r)).ToList();
        foreach (var r in gone) edit.RemoveRelation(r.Id);
        var moved = levelsBefore != null && m.Get(id) is { } e && paths.FrameOf(e, m) is { } now
            && (!Same(now.Bottom, levelsBefore.Bottom) || !Same(now.Top, levelsBefore.Top));
        if (gone.Count > 0 || moved) Auto(edit, paths, id);
        return gone.Count > 0;
        static bool Same(double? a, double? b) => a == null ? b == null : b != null && Math.Abs(a.Value - b.Value) < 1e-9;
    }

    /// <summary>Whether a join's two elements stand one above the other (<see cref="JoinWall.Apart"/>).</summary>
    static bool Stacked(IModelView m, IPathElements paths, Relation r) =>
        m.Get(r.Relating) is { } a && r.Related.Count > 0 && m.Get(r.Related[0]) is { } b
        && paths.FrameOf(a, m) is { } fa && paths.FrameOf(b, m) is { } fb && JoinWall.Apart(fa, fb);

    /// <summary>Restyles the corners (L) and in-line joins of the elements: mitre, butt, or the other through; a crossing (X) only takes the other through.</summary>
    public static int Restyle(IEdit edit, IPathElements paths, IEnumerable<string> ids, JoinStyle? style, bool swap)
    {
        var m = edit.Model;
        var count = 0;
        foreach (var r in ids.SelectMany(id => Of(m, id)).DistinctBy(r => r.Id).ToList())
        {
            var kind = (string?)r.Attrs?["kind"];
            if (kind == "T" || kind == "X" && !swap) continue;
            if (m.GetRelation(r.Id) is not { } current) continue;
            // A join that no longer meets (a type made thicker since) is left for Refresh, not restyled: Join would refuse the whole restyle.
            if (Compute(m, current, paths, out _) == null) continue;
            Join(edit, paths, m.Get(current.Relating)!, m.Get(current.Related[0])!, style ?? StyleOf(current), swap ? 'b' : 'a');
            count++;
        }
        return count;
    }
}
