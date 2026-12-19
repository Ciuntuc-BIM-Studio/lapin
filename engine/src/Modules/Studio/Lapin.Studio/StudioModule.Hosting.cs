using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Hosted or free (docs/plan-unified-modelling.md §4.3, stage U4, decision 3802; forum topic 548, benlungu's hybrid): Rhino's
/// "move freely" beside Revit's planes that carry what is on them.
/// <list type="bullet">
/// <item><c>studio.dissociate {ids}</c> (DISSOCIATE, Let go): drafted shapes and Studio solids drawn on a reference plane go onto
/// a free plane of their own at the same place in the world (a reference plane marked <c>free</c>, unlisted, one per plane let go
/// together), so moving the old plane, or the element it is hosted on, leaves them; nothing moves in the world, the ids stay. A
/// solid takes its whole sketch (outline, holes, path, axis); a shape of a solid's sketch takes the solid's. A plane selected
/// loses its host; an element linked to an axis or a plane is unlinked (<c>element.lockTo</c>'s let go).</item>
/// <item><c>studio.rehost {ids, planeId | face: {id, point, normal}, project?}</c> (REHOST, Host on…): what is selected goes onto
/// the plane (a face given: the face's plane, found or made, hosted by the face) when it lies on it within 1 mm and turns from it
/// within 0.1°, its x, y taken again in the plane's frame; further off, refused with the distance, or with <c>project</c> moved
/// onto it along the plane's normal (a solid with its sketch). A plane turned from the sketch is refused: Project moves, it never
/// turns a sketch. A plane selected with a face is hosted on that face (<c>view.hostPlane</c>).</item>
/// </list>
/// Each one undo step. The sketch's constraints among the shapes moved go with them; one tying a moved shape to one that stays is
/// dropped and said, and so is one measured in the old plane's axes when the shapes are turned or shifted in the new one.
/// </summary>
public sealed partial class StudioModule
{
    static void RegisterHosting(IModuleRegistry r)
    {
        r.Command("dissociate", "Let go", Dissociate);
        r.Command("rehost", "Host on", Rehost);
    }

    static bool IsDraft(Entity e) => e is { Class: IfcClass.Annotation, PredefinedType: Drafts.Predefined };

    /// <summary>What a selection lets go or hosts: drafted shapes by the view they lie on, planes, linked elements, and what is none of these.</summary>
    sealed record Gathered(Dictionary<string, HashSet<string>> ByView, List<Entity> Planes, List<string> Linked, List<string> Other);

    static Gathered Gather(IModelView m, IReadOnlyList<string> ids)
    {
        var byView = new Dictionary<string, HashSet<string>>();
        List<Entity> planes = [];
        List<string> linked = [], other = [];
        List<(Entity Solid, HashSet<string> Sketch)>? solids = null;
        void Add(Entity d)
        {
            if (d.Str("viewId") is not { } v) return;
            (byView.TryGetValue(v, out var s) ? s : byView[v] = []).Add(d.Id);
        }
        void AddSketch(Entity solid) { foreach (var id in StudioPlacement.SketchIds(m, solid)) if (m.Get(id) is { } d && IsDraft(d)) Add(d); }
        foreach (var id in ids.Distinct())
        {
            if (m.Get(id) is not { } e) continue;
            if (PlaneHosts.IsPlane(e)) planes.Add(e);
            else if (Classes.Contains(e.Class) && StudioPlacement.FromSketch(e)) AddSketch(e);
            else if (IsDraft(e))
            {
                Add(e);
                // A shape of a solid's sketch takes the solid's whole sketch: its holes are found on the plane it lies on.
                solids ??= Classes.SelectMany(m.OfClass).Where(StudioPlacement.FromSketch).Select(s => (s, StudioPlacement.SketchIds(m, s).ToHashSet())).ToList();
                foreach (var (s, sketch) in solids) if (sketch.Contains(e.Id)) AddSketch(s);
            }
            else if (e.Attrs[Pins.LockedToKey] != null) linked.Add(e.Id);
            else other.Add(e.Id);
        }
        return new(byView, planes, linked, other);
    }

    static string NameOf(IModelView m, string id) => m.Get(id)?.Name ?? id;

    /// <summary>The plane the shapes on a view lie on in the world: a reference plane's, a plan's level, a section's, an elevation's.</summary>
    static WorkPlane? PlaneOfView(ICommandContext ctx, Entity view) => PlaneHosts.IsPlane(view) ? RefPlanes.Of(view) : Views.PlaneOf(ctx.Model, ctx.Services, view);

    static JsonNode? Dissociate(ICommandContext ctx, JsonObject a)
    {
        // catalogue returns: {planes: [id], moved, freed: [id], unlinked, paths: [id]}
        var m = ctx.Model;
        // A sweep along edges of other elements lets go of them: its path a 3D path of its own (decision 3803).
        var paths = new JsonArray();
        foreach (var id in Args.Ids(a).Distinct())
            if (m.Get(id) is { } s && Classes.Contains(s.Class) && LetGoOfEdges(ctx, s)) paths.Add((JsonNode)(string)ctx.Model.Get(id)!.Attrs["guide"]!);
        var g = Gather(m, Args.Ids(a));
        var made = new JsonArray();
        var moved = 0;
        List<string> refused = [];
        foreach (var (viewId, drafts) in g.ByView)
        {
            var view = Views.Find(m, viewId);
            if (!PlaneHosts.IsPlane(view))
            {
                // A plan's, a section's or an elevation's drawing is the view's own: there is no plane to let go of.
                refused.Add(NameOf(m, drafts.First()));
                continue;
            }
            // Already on a free plane of its own, alone there: nothing to let go.
            if (view!.Bool(PlaneHosts.FreeKey) && Drafts.On(m, viewId).All(d => drafts.Contains(d.Id))) continue;
            var attrs = new JsonObject { ["kind"] = RefPlanes.Kind, ["scale"] = view.Num("scale", 50), [PlaneHosts.FreeKey] = true };
            foreach (var k in RefPlanes.Keys) attrs[k] = view.Attrs[k]?.DeepClone() ?? 0;
            if (view.NumOrNull("depth") is { } depth) attrs["depth"] = depth;
            var free = new Entity(ctx.NewId(), Views.Class, $"{view.Name}, let go", attrs);
            ctx.Add(free);
            foreach (var id in drafts) OntoView(ctx, m.Get(id)!, free.Id, null);
            SketchConstraints.MoveTo(ctx, viewId, free.Id, drafts, rigid: true);
            made.Add((JsonNode)free.Id);
            moved += drafts.Count;
        }
        var freed = new JsonArray();
        foreach (var plane in g.Planes)
            if (m.Get(plane.Id) is { } now && now.Attrs[PlaneHosts.HostKey] != null) { PlaneHosts.Host(ctx, now, null, false); freed.Add((JsonNode)plane.Id); }
        var unlinked = g.Linked.Count > 0 ? Pins.LockTo(ctx, g.Linked, null) : 0;
        if (made.Count == 0 && freed.Count == 0 && unlinked == 0 && paths.Count == 0)
        {
            if (refused.Count > 0) throw new CommandException($"„{refused[0]}” is drawn on a plan, a section or an elevation: it is that view's drawing, with no plane to let go of.");
            throw new CommandException("Nothing selected is hosted: select shapes or solids drawn on a reference plane, a hosted plane, or an element linked to an axis or a plane.");
        }
        var o = new JsonObject { ["planes"] = made, ["moved"] = moved, ["freed"] = freed, ["unlinked"] = unlinked };
        if (paths.Count > 0) o["paths"] = paths;
        return o;
    }

    /// <summary>A drafted shape put on another view, its shape given (null: as it is), its id and everything else kept.</summary>
    static void OntoView(ICommandContext ctx, Entity d, string viewId, Shape? shape)
    {
        var attrs = d.CloneAttrs();
        attrs["viewId"] = viewId;
        if (shape != null) attrs["shape"] = shape.ToJson();
        ctx.Replace(d.With(attrs: attrs));
    }

    static JsonNode? Rehost(ICommandContext ctx, JsonObject a)
    {
        // catalogue returns: {planeId, moved, hosted: [id]}
        var m = ctx.Model;
        var project = Flag(a["project"]);
        var g = Gather(m, Args.Ids(a));
        if (g.ByView.Count == 0 && g.Planes.Count == 0) throw new CommandException("Select shapes, solids or planes to host.");
        Entity target;
        var hosted = new JsonArray();
        if ((string?)a["planeId"] is { } pid)
        {
            target = m.Get(pid) is { } t && PlaneHosts.IsPlane(t) ? t : throw new CommandException("There is no such reference plane.");
            if (g.Planes.Count > 0) throw new CommandException("A plane is hosted by an element's face: pick a face for it.");
        }
        else if (a["face"] is JsonObject face)
        {
            var el = m.Get((string?)face["id"] ?? "") ?? throw new CommandException("Pick the face to host on.");
            if (Features.P(face["point"]) is not { } at0 || Features.P(face["normal"]) is not { } n0 || n0.Length < 1e-12) throw new CommandException("Pick the face: a point [x, y, z] and its normal.");
            foreach (var plane in g.Planes)
            {
                PlaneHosts.Host(ctx, m.Get(plane.Id)!, face, project);
                hosted.Add((JsonNode)plane.Id);
            }
            if (g.ByView.Count == 0) return new JsonObject { ["planeId"] = null, ["moved"] = 0, ["hosted"] = hosted };
            var (at, n) = Views.OnNamedFace(m, ctx.Services, el.Id, at0, n0.Normalized());
            target = RefPlanes.OnFacePlane(ctx, el, at, n);
            // The face's plane found lying there, not hosted yet: hosted by the face now, as a face's plane is (§10 answer 4).
            if (target.Attrs[PlaneHosts.HostKey] == null) target = PlaneHosts.Host(ctx, target, face, project: true);
        }
        else throw new CommandException("Host on which plane: planeId, or a face {id, point, normal}.");
        var tp = RefPlanes.Of(target);
        var moved = 0;
        foreach (var (viewId, drafts) in g.ByView)
        {
            if (viewId == target.Id) continue;
            var view = Views.Find(m, viewId) ?? throw new CommandException("A shape's view is gone.");
            var sp = PlaneOfView(ctx, view) ?? throw new CommandException($"„{view.Name}” lies on no plane.");
            var first = NameOf(m, drafts.First());
            var turn = Math.Acos(Math.Clamp(Vec3.Dot(sp.Normal, tp.Normal), -1, 1)) * 180 / Math.PI;
            if (turn > PlaneHosts.AngleTolerance)
                throw new CommandException(string.Create(CultureInfo.InvariantCulture,
                    $"„{first}” is turned {turn:0.#}° from „{target.Name}”: a sketch is hosted on a plane it lies on (Project moves it along the plane's normal, it never turns it)."));
            var shapes = drafts.Select(id => (Draft: m.Get(id)!, Shape: Drafts.ShapeOf(m.Get(id)!))).ToList();
            var off = 0.0;
            foreach (var (_, s) in shapes)
                if (s != null)
                    foreach (var line in Geo.Polylines(s))
                        foreach (var p in line) off = Math.Max(off, Math.Abs(tp.Local(sp.World(p)).Off));
            if (off > PlaneHosts.OnTolerance && !project)
                throw new CommandException($"„{first}” lies {PlaneHosts.Metres(off)} off „{target.Name}”: Project puts it on it.");
            // The view's x, y taken into the plane's: a shift and a turn in it (the two face the same way within 0.1°).
            var o = tp.Local(sp.World(new Vec2(0, 0))).At;
            var xr = tp.Local(sp.World(new Vec2(1, 0))).At - o;
            var angle = Math.Atan2(xr.Y, xr.X);
            var (c, sn) = (Math.Cos(angle), Math.Sin(angle));
            var t = new Placement2D(p => o + new Vec2(p.X * c - p.Y * sn, p.X * sn + p.Y * c), angle, false);
            var rigid = o.Length < 1e-9 && Math.Abs(angle) < 1e-9;
            foreach (var (d, s) in shapes) OntoView(ctx, d, target.Id, s == null ? null : AnnotationPlacement.Map(s, t));
            SketchConstraints.MoveTo(ctx, viewId, target.Id, drafts, rigid);
            moved += drafts.Count;
            // A plane Dissociate made, left with nothing on it, goes: it was only theirs.
            if (view.Bool(PlaneHosts.FreeKey) && !Drafts.On(m, viewId).Any() && RefPlanes.Unused(m).Any(v => v.Id == viewId)) ctx.Remove(viewId);
        }
        return new JsonObject { ["planeId"] = target.Id, ["moved"] = moved, ["hosted"] = hosted };
    }
}
