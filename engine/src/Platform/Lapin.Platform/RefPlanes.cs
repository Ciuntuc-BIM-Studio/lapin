using System.Text.Json.Nodes;
using Lapin.Drawing.Views;
using Lapin.Geometry;
using Lapin.Model;

namespace Lapin.Platform;

/// <summary>
/// A plane a view lies on and drafting draws on, in the model: its origin, its drawing axes
/// (<see cref="Right"/>, <see cref="Up"/>) and the side it faces (<see cref="Normal"/>, towards
/// the viewer; <c>Right × Up</c>). A point drawn at (x, y) stands at <see cref="World"/>.
/// </summary>
public sealed record WorkPlane(Vec3 Origin, Vec3 Right, Vec3 Up, Vec3 Normal)
{
    public Vec3 World(Vec2 p) => Origin + Right * p.X + Up * p.Y;

    /// <summary>The point's place on the plane, and its height off it (along the normal).</summary>
    public (Vec2 At, double Off) Local(Vec3 p) => (new Vec2(Vec3.Dot(p - Origin, Right), Vec3.Dot(p - Origin, Up)), Vec3.Dot(p - Origin, Normal));
}

/// <summary>
/// Reference planes (docs/plan-studio-thick.md): a view of kind <c>plane</c> on a plane anywhere in
/// the model, drawn on with Draft like a section, and what Studio's solids are sketched on. The plane is
/// its origin (<c>x</c>, <c>y</c>, <c>z</c>) and three angles, so it moves and turns from the properties
/// panel and what is sketched on it follows:
/// <list type="bullet">
/// <item><c>bearing</c>: the plan direction the plane faces (degrees from +X, counter-clockwise);</item>
/// <item><c>tilt</c>: how far its normal rises from level (0: a standing plane, 90: lying, facing up; −90 facing down);</item>
/// <item><c>spin</c>: its drawing's x axis turned about the normal from level (0: x runs level, along the plane).</item>
/// </list>
/// Its drawing is a section on the plane, looking against the normal, as deep as its <c>depth</c> (unlimited without).
/// </summary>
public static class RefPlanes
{
    public const string Kind = "plane";

    /// <summary>The fields that place the plane.</summary>
    public static readonly string[] Keys = ["x", "y", "z", "bearing", "tilt", "spin"];

    const double Deg = Math.PI / 180;

    /// <summary>The plane a reference plane view lies on.</summary>
    public static WorkPlane Of(Entity view)
    {
        var o = new Vec3(view.Num("x"), view.Num("y"), view.Num("z"));
        var (b, t, s) = (view.Num("bearing") * Deg, view.Num("tilt") * Deg, view.Num("spin") * Deg);
        var n = Clean(new Vec3(Math.Cos(t) * Math.Cos(b), Math.Cos(t) * Math.Sin(b), Math.Sin(t)));
        // Level along the plane (the bearing turned a quarter clockwise), whatever the tilt: no singular case.
        var x0 = Clean(new Vec3(-Math.Sin(b), Math.Cos(b), 0));
        var x = Clean(x0 * Math.Cos(s) + Vec3.Cross(n, x0) * Math.Sin(s));
        return new WorkPlane(o, x, Clean(Vec3.Cross(n, x)), n);
    }

    /// <summary>
    /// An axis without the sines' and cosines' rounding (cos 90° is 6e-17, not 0): a level or upright plane's axes exact,
    /// so what is drawn on a face lies on it and a solid made from it shares its planes exactly (decision 518).
    /// </summary>
    static Vec3 Clean(Vec3 v)
    {
        static double Z(double c) => Math.Abs(c) < 1e-14 ? 0 : c;
        return new Vec3(Z(v.X), Z(v.Y), Z(v.Z)).Normalized();
    }

    /// <summary>The fields of a plane through <paramref name="origin"/> facing <paramref name="normal"/>, its x along <paramref name="right"/> when given (else level).</summary>
    public static JsonObject Attrs(Vec3 origin, Vec3 normal, Vec3? right = null)
    {
        if (normal.Length < 1e-12) throw new CommandException("A plane needs a direction it faces.");
        var n = normal.Normalized();
        var t = Math.Asin(Math.Clamp(n.Z, -1, 1));
        var b = Math.Sqrt(n.X * n.X + n.Y * n.Y) > 1e-9 ? Math.Atan2(n.Y, n.X) : -Math.PI / 2;
        var x0 = new Vec3(-Math.Sin(b), Math.Cos(b), 0);
        var s = 0.0;
        if (right is { } r)
        {
            var rr = r - n * Vec3.Dot(r, n);
            if (rr.Length > 1e-9) { rr = rr.Normalized(); s = Math.Atan2(Vec3.Dot(Vec3.Cross(x0, rr), n), Vec3.Dot(x0, rr)); }
        }
        static double R(double v) => Math.Round(v, 9);
        return new JsonObject
        {
            ["x"] = R(origin.X), ["y"] = R(origin.Y), ["z"] = R(origin.Z),
            ["bearing"] = R(b / Deg), ["tilt"] = R(t / Deg), ["spin"] = R(s / Deg),
        };
    }

    /// <summary>The plane through three points: the first its origin, x towards the second, facing the side the three turn counter-clockwise seen from (up, for three points on a level).</summary>
    public static JsonObject Through(Vec3 a, Vec3 b, Vec3 c)
    {
        var n = Vec3.Cross(b - a, c - a);
        if (n.Length < 1e-9 || (b - a).Length < 1e-9) throw new CommandException("Three points on a line (or two the same) make no plane.");
        return Attrs(a, n, b - a);
    }

    /// <summary>The plane on a face: through the point picked, facing out of it, x level along it (or along +X on a level face).</summary>
    public static JsonObject OnFace(Vec3 point, Vec3 normal) => Attrs(point, normal);

    /// <summary>A plane parallel to another, <paramref name="offset"/> metres towards its viewer (away when negative), x along its x.</summary>
    public static JsonObject Offset(WorkPlane p, double offset) => Attrs(p.Origin + p.Normal * offset, p.Normal, p.Right);

    /// <summary>The field a reference plane made for a face keeps: the element it was drawn on (Studio's draw on face, the 3D view's auto work plane).</summary>
    public const string OnFaceKey = "onFace";

    /// <summary>How far apart two planes may lie, along their normal, and still be the same plane (0.1 mm: a pick's rounding on a big model).</summary>
    public const double SameTolerance = 1e-4;

    /// <summary>
    /// The reference plane lying in the plane through <paramref name="at"/> facing <paramref name="normal"/>, if one was made
    /// (by a shape drawn on a face, Sketch on face, Pick a face, the auto work plane or CPLANE; docs/plan-unified-modelling.md
    /// §4.2, decision 3801): picking the same face again finds it, so no plane is made twice. Its x axis may differ: the plane is
    /// the same, what is drawn on it stays where it is.
    /// </summary>
    /// <remarks>
    /// Hosted planes (decision 3802): with <paramref name="element"/> given (a face of it picked), a plane hosted by another element
    /// is never the one found (two walls in line share their faces' plane, yet each face's plane follows its own wall), and one
    /// hosted by that element comes before a free one. A plane Dissociate made (<see cref="PlaneHosts.FreeKey"/>) is never found.
    /// </remarks>
    public static Entity? Find(IModelView m, Vec3 at, Vec3 normal, double tolerance = 1e-5, string? element = null)
    {
        if (normal.Length < 1e-12) return null;
        var n = normal.Normalized();
        Entity? free = null;
        foreach (var v in m.OfClass(Views.Class))
        {
            if (v.Str("kind") != Kind || v.Bool(PlaneHosts.FreeKey)) continue;
            var pl = Of(v);
            if (!(Vec3.Dot(pl.Normal, n) > 1 - 1e-7 && Math.Abs(Vec3.Dot(at - pl.Origin, pl.Normal)) < tolerance)) continue;
            var host = PlaneHosts.HostOf(v);
            if (element == null) return v;
            if (host == element) return v;
            if (host == null) free ??= v;
        }
        return free;
    }

    /// <summary>
    /// The reference plane on an element's face: the one already lying there (<see cref="Find"/>), else a new one through the
    /// point, facing out of the face, named after the element and the face's side, marked as the face's (<see cref="OnFaceKey"/>).
    /// </summary>
    public static Entity OnFacePlane(ICommandContext ctx, Entity? element, Vec3 at, Vec3 normal, string? name = null, double tolerance = 1e-5)
    {
        if (Find(ctx.Model, at, normal, tolerance, element?.Id) is { } found) return found;
        var attrs = new JsonObject { ["kind"] = Kind, ["scale"] = 50 };
        if (element != null)
        {
            attrs[OnFaceKey] = element.Id;
            // Hosted by the face it is made on (decision 3802): it follows the element.
            if (PlaneHosts.HostFor(ctx.Model, ctx.Services, element, at, normal) is { } host) attrs[PlaneHosts.HostKey] = host;
        }
        foreach (var (k, val) in OnFace(at, normal)) attrs[k] = val?.DeepClone();
        var view = new Entity(ctx.NewId(), Views.Class, name ?? (element != null ? $"{element.Name}, {SideOf(normal)}" : NextName(ctx.Model)), attrs);
        ctx.Add(view);
        return view;
    }

    /// <summary>A new reference plane's name: Plane 1, Plane 2… by how many there are.</summary>
    public static string NextName(IModelView m) => $"Plane {m.OfClass(Views.Class).Count(v => v.Str("kind") == Kind) + 1}";

    /// <summary>Which face a normal is, in words: the top, the underside, or the compass way it faces (sloping when it leans).</summary>
    public static string SideOf(Vec3 n)
    {
        n = n.Length > 1e-12 ? n.Normalized() : n;
        if (n.Z > 0.999) return "top face";
        if (n.Z < -0.999) return "underside";
        var deg = (Math.Atan2(n.Y, n.X) * 180 / Math.PI + 360) % 360;
        string[] ways = ["east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east"];
        var way = ways[(int)Math.Round(deg / 45) % 8];
        return Math.Abs(n.Z) > 0.02 ? $"{way} slope" : $"{way} face";
    }

    /// <summary>
    /// The reference planes nothing uses (Purge unused planes, decision 3801): no shape drawn on one, no element locked to it, no
    /// sheet showing it, nothing whose fields name it. Read from the whole model once, on request: every field of every entity
    /// and relation that names a plane keeps it.
    /// </summary>
    public static List<Entity> Unused(IModelView m)
    {
        var planes = m.OfClass(Views.Class).Where(v => v.Str("kind") == Kind).ToList();
        if (planes.Count == 0) return planes;
        var ids = planes.Select(v => v.Id).ToHashSet();
        var used = new HashSet<string>();
        void Walk(JsonNode? n, string self)
        {
            switch (n)
            {
                case JsonObject o: foreach (var (_, v) in o) Walk(v, self); break;
                case JsonArray a: foreach (var v in a) Walk(v, self); break;
                case JsonValue v when v.TryGetValue<string>(out var s) && s != self && ids.Contains(s): used.Add(s); break;
            }
        }
        foreach (var e in m.AnyOrder) Walk(e.Attrs, e.Id);
        foreach (var r in m.Relations)
        {
            if (ids.Contains(r.Relating)) used.Add(r.Relating);
            foreach (var id in r.Related) if (ids.Contains(id)) used.Add(id);
            if (r.Attrs != null) Walk(r.Attrs, r.Id);
        }
        // A plane hosted on a face is the face's work plane (decision 3802): kept until let go.
        return planes.Where(v => !used.Contains(v.Id) && v.Attrs[PlaneHosts.HostKey] == null).ToList();
    }

    /// <summary>The plane's drawing: a section on it (a hair towards the viewer, so a face lying on the plane is seen, not cut), looking against its normal.</summary>
    public static ViewSpec Spec(Entity view, bool hidden)
    {
        var p = Of(view);
        var frame = new ViewFrame(p.Origin + p.Normal * 1e-4, p.Right, p.Up, -p.Normal);
        return new ViewSpec("section", frame, true, view.NumOrNull("depth") ?? ViewRanges.Unlimited, Hidden: hidden);
    }

    /// <summary>A plane moved by <paramref name="by"/> and turned about the vertical through <paramref name="about"/> by <paramref name="turnDeg"/>: its fields after.</summary>
    public static JsonObject Moved(Entity view, Vec3 by, double turnDeg = 0, Vec3? about = null)
    {
        var p = Of(view);
        var o = p.Origin + by;
        if (Math.Abs(turnDeg) < 1e-12) return Attrs(o, p.Normal, p.Right);
        var (c, s) = (Math.Cos(turnDeg * Deg), Math.Sin(turnDeg * Deg));
        Vec3 Rot(Vec3 v) => new(v.X * c - v.Y * s, v.X * s + v.Y * c, v.Z);
        var at = about ?? o;
        return Attrs(at + Rot(o - at), Rot(p.Normal), Rot(p.Right));
    }
}
