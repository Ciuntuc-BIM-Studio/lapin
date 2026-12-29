using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Select and save as part, and back (docs/plan-unified-modelling.md §4.6, stage U7, decision 3805): Rhino's Block and ExplodeBlock.
/// <para><b><c>studio.partFromSelection</c></b> <c>{ids, name?, ifcClass?, origin?: [x, y] | [x, y, z], rotation? (°), keep?, depth?}</c>:
/// what is selected in place becomes a part, placed once where it stood. Each Studio solid becomes a body: an extrusion or a
/// revolution its sketch copied into a sketch of the part (on the part's level or upright plane its own lies on) with the same
/// numbers, its constraints when the sketch only moves, its steps as the part's steps on that body; a box or a cylinder a sketch
/// of its own; the live booleans among the solids as Cut, Join and Intersect of the body they work on. A solid whose recipe a part
/// cannot redo the same (a mesh, a sweep, a loft, a solid on a sloping plane, one that would not come out of the same volume
/// within 1 mm³) is kept as a fixed body of its triangles (<see cref="PartMesh"/>). A closed draft with the role Hole cuts through
/// the bodies; any other closed draft is a body pushed by <c>depth</c> (0.5 m). Native elements become the part's members
/// (<see cref="PartMembers"/>, their ids kept), a door or a window with its wall. The origin is the point given, else the
/// selection's lowest corner at its storey's level; the part's x runs at <c>rotation</c>. The selection is replaced by the placed
/// part, which takes the first solid's GlobalId (the same object to the user), unless <c>keep</c>. One undo step. Refused, naming the
/// element, when something cannot be in a part: a placed part, an element on another storey, a boolean with something not
/// selected, an open draft.</para>
/// <para><b><c>studio.explodePart</c></b> <c>{ids | id}</c>: a placed part given back as plain Studio solids, each body an extrusion or a
/// revolution drafted on a reference plane where the part puts its sketch (else a solid of its triangles), its Cut, Join and
/// Intersect as live booleans, the part's steps on the solids they were done on; its members plain elements again; the part type
/// stays in the project. The first solid takes the placed part's GlobalId. One undo step.</para>
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>How near the volume of a body made from a solid's recipe must come to the solid's own to be kept as the recipe.</summary>
    const double SameVolume = 1e-9;

    static void RegisterSavePart(IModuleRegistry r)
    {
        r.Command("partFromSelection", "Save as part", PartFromSelection);
        r.Command("explodePart", "Explode part", ExplodePart);
        // What the Save as part dialog shows before the command: the name, class and origin it would take, what each chosen thing
        // becomes, or why it is refused ({refused}).
        r.Query("savePartInfo", (q, a) =>
        {
            try { return SaveInfo(Choose(q.Model, a), q.Model, q.Services, q.Geometry, a); }
            catch (CommandException ex) { return new JsonObject { ["refused"] = ex.Message }; }
        });
    }

    // ------------------------------------------------------------ what was chosen

    /// <summary>The selection sorted: the solids (each target before its tools), the free closed drafts, the elements, the storey.</summary>
    sealed record Chosen(Entity Storey, List<Entity> Solids, List<Entity> Profiles, List<Entity> Holes, List<Entity> Members, HashSet<string> Consumed, List<Relation> Booleans);

    /// <summary>The drafted shapes a Studio solid is made from: its profile's outline and holes, its path, rail, axis, end profile, loft profiles.</summary>
    static HashSet<string> SketchOf(IModelView m, Entity s, HashSet<string> profiles)
    {
        var o = new HashSet<string>();
        foreach (var key in new[] { "profile", "guide", "endProfile", "rail" }) if (s.Str(key) is { } id) o.Add(id);
        foreach (var id in (s.Attrs["profiles"] as JsonArray)?.Select(x => (string?)x).OfType<string>() ?? []) o.Add(id);
        if (m.Get(s.Str("profile") ?? "") is { } profile)
        {
            if (Sketches.OutlineOf(m, profile) is { } outline) o.UnionWith(outline.Ids);
            o.UnionWith(Sketches.HoleOutlines(m, profile, profiles).SelectMany(h => h.Ids));
        }
        return o;
    }

    static Chosen Choose(IModelView m, JsonObject a)
    {
        var ids = Args.Ids(a).Distinct().ToList();
        if (ids.Count == 0) throw new CommandException("Select what the part is made of: Studio solids, closed outlines (Profile or Hole) and elements.");
        var picked = ids.ToHashSet();
        var solids = new List<Entity>();
        var drafts = new List<Entity>();
        var others = new List<Entity>();
        foreach (var id in ids)
        {
            var e = m.Get(id) ?? throw new CommandException("Something chosen is gone.");
            if (Parts.IsInstance(e)) throw new CommandException($"„{e.Name}” is a placed part: parts do not hold parts yet (Explode part gives its solids back).");
            if (IsDraft(e)) drafts.Add(e);
            else if (e.Str("operation") != null && Classes.Contains(e.Class)) solids.Add(e);
            else others.Add(e);
        }
        var profiles = ProfileIds(m);
        var consumed = new HashSet<string>();
        foreach (var s in solids) consumed.UnionWith(SketchOf(m, s, profiles));
        // Drafts: those a chosen solid is made from come with it; one of a solid not chosen is refused; open ones too.
        var free = new List<Entity>();
        var holes = new List<Entity>();
        var taken = new HashSet<string>();
        Dictionary<string, Entity>? sketchOwners = null;
        foreach (var d in drafts)
        {
            if (consumed.Contains(d.Id) || taken.Contains(d.Id)) continue;
            sketchOwners ??= Classes.SelectMany(m.OfClass).Where(x => x.Str("operation") != null).SelectMany(x => SketchOf(m, x, profiles).Select(id => (id, x))).GroupBy(p => p.id).ToDictionary(g => g.Key, g => g.First().x);
            if (sketchOwners.TryGetValue(d.Id, out var owner)) throw new CommandException($"„{d.Name}” is the sketch of „{owner.Name}”: select the solid, which brings its sketch.");
            if (d.Str("role") == "draft") continue;
            if (Sketches.OutlineOf(m, d) is not { } outline) throw new CommandException($"„{d.Name}” is not closed: a part is made of solids, closed outlines (Profile or Hole) and elements.");
            taken.UnionWith(outline.Ids);
            (d.Str("role") == "hole" ? holes : free).Add(d);
        }
        // Elements: members; a door or a window comes with its wall when the wall is chosen.
        var members = new List<Entity>();
        foreach (var e in others)
        {
            // Annotations of views (dimensions, texts, tags) are no part of a body: a selection of everything leaves them where they are.
            if (e.Class == IfcClass.Annotation || e.Str("viewId") != null) continue;
            if (Spatial.HostOf(m, e) is { } host && picked.Contains(host.Id)) continue;
            if (e.Class == IfcClass.OpeningElement && m.RelatingOf(e.Id, IfcClass.RelVoidsElement) is { } wall && picked.Contains(wall.Id)) continue;
            if (PartMembers.Refusal(m, e) is { } why) throw new CommandException(why);
            members.Add(e);
        }
        // One storey.
        var standing = solids.Concat(members).ToList();
        var storey = standing.Select(x => Spatial.StoreyOf(m, x.Id)).FirstOrDefault(x => x != null)
            ?? drafts.Select(d => Views.Find(m, d.Str("viewId") ?? "")).Select(v => v?.Str("storeyId")).OfType<string>().Select(m.Get).FirstOrDefault(x => x != null)
            ?? Spatial.Storeys(m).FirstOrDefault() ?? throw new CommandException("The project has no storey.");
        foreach (var x in standing)
            if (Spatial.StoreyOf(m, x.Id)?.Id != storey.Id) throw new CommandException($"„{x.Name}” is on another storey than „{standing[0].Name}”: a part stands on one storey.");
        // The live booleans: each with everything it combines chosen.
        var solidIds = solids.Select(s => s.Id).ToHashSet();
        var booleans = new List<Relation>();
        foreach (var r in Rels(m))
        {
            var parties = r.Related.Prepend(r.Relating).ToList();
            var inside = parties.Where(solidIds.Contains).ToList();
            if (inside.Count == 0) continue;
            if (inside.Count != parties.Count)
            {
                var (one, other) = (m.Get(inside[0])!, m.Get(parties.First(p => !solidIds.Contains(p))));
                throw new CommandException($"„{one.Name}” and „{other?.Name ?? "an element"}” are combined by a boolean: select both, or remove the operation first.");
            }
            booleans.Add(r);
        }
        // Each target before its tools (a solid cut by another comes first), in the order chosen otherwise.
        var ordered = new List<Entity>();
        var seen = new HashSet<string>();
        void Visit(Entity s, HashSet<string> path)
        {
            if (seen.Contains(s.Id)) return;
            if (!path.Add(s.Id)) throw new CommandException($"„{s.Name}” is combined with itself through its booleans.");
            foreach (var r in booleans.Where(r => r.Related.Contains(s.Id))) Visit(m.Get(r.Relating)!, path);
            path.Remove(s.Id);
            if (seen.Add(s.Id)) ordered.Add(s);
        }
        foreach (var s in solids) Visit(s, []);
        if (ordered.Count == 0 && free.Count == 0 && members.Count == 0)
            throw new CommandException(holes.Count > 0 ? "A hole cuts the solids saved with it: select them too." : "Select what the part is made of: Studio solids, closed outlines (Profile or Hole) and elements.");
        if (ordered.Count == 0 && free.Count == 0 && holes.Count > 0) throw new CommandException("A hole cuts the solids saved with it: select them too.");
        return new Chosen(storey, ordered, free, holes, members, consumed, booleans);
    }

    /// <summary>The class a part takes: the one asked, else the first solid's (as it goes to IFC), else a proxy.</summary>
    static string ClassFor(Chosen c, JsonObject a) =>
        ((string?)a["ifcClass"])?.Trim() is { Length: > 3 } given && given.StartsWith("Ifc", StringComparison.Ordinal) ? given
        : c.Solids.FirstOrDefault() is { } s ? s.Str("exportAs") ?? s.Class : IfcClass.BuildingElementProxy;

    static string NameFor(JsonObject a) => ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : "Part";

    /// <summary>The world points of what was chosen: the solids' bodies, the elements', the drafts' outlines.</summary>
    static IEnumerable<Vec3> PointsOf(Chosen c, IModelView m, IServices? services, Func<string, ElementGeometry?> geometry)
    {
        foreach (var s in c.Solids)
            foreach (var p in Build(s, m, services, raw: true)?.Parts ?? []) foreach (var v in p.Solid.Vertices) yield return v;
        foreach (var e in c.Members)
            foreach (var p in geometry(e.Id)?.Parts ?? []) foreach (var v in p.Solid.Vertices) yield return v;
        foreach (var d in c.Profiles.Concat(c.Holes))
            if (PlaneOfSketch(m, services, d).Plane is { } pl && Sketches.OutlineOf(m, d) is { } o)
                foreach (var q in o.Loop) yield return pl.World(q);
    }

    /// <summary>Where the part's origin goes: the point given (its storey's level when two numbers), else the lowest corner of what was chosen at its storey's level.</summary>
    static Vec3 OriginFor(Chosen c, IModelView m, IServices? services, Func<string, ElementGeometry?> geometry, JsonObject a)
    {
        var level = c.Storey.Num("elevation");
        if (a["origin"] is JsonArray o && o.Count >= 2)
            return new Vec3(Json.Number(o[0]) ?? 0, Json.Number(o[1]) ?? 0, o.Count > 2 ? Json.Number(o[2]) ?? level : level);
        var pts = PointsOf(c, m, services, geometry).ToList();
        return pts.Count == 0 ? new Vec3(0, 0, level) : new Vec3(Math.Round(pts.Min(p => p.X), 9), Math.Round(pts.Min(p => p.Y), 9), level);
    }

    static JsonObject SaveInfo(Chosen c, IModelView m, IServices? services, Func<string, ElementGeometry?> geometry, JsonObject a)
    {
        var origin = OriginFor(c, m, services, geometry, a);
        var items = new JsonArray();
        foreach (var s in c.Solids) items.Add((JsonNode)new JsonObject { ["id"] = s.Id, ["name"] = s.Name, ["as"] = IsVoid(s) || c.Booleans.Any(r => r.Related.Contains(s.Id) && TypeOf(r) == "Subtract") ? "cut" : "body" });
        foreach (var d in c.Profiles) items.Add((JsonNode)new JsonObject { ["id"] = d.Id, ["name"] = d.Name, ["as"] = "body" });
        foreach (var d in c.Holes) items.Add((JsonNode)new JsonObject { ["id"] = d.Id, ["name"] = d.Name, ["as"] = "cut" });
        foreach (var e in c.Members) items.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["as"] = "member" });
        return new JsonObject
        {
            ["name"] = NameFor(a), ["ifcClass"] = ClassFor(c, a), ["storeyId"] = c.Storey.Id,
            ["origin"] = new JsonArray(origin.X, origin.Y, origin.Z), ["items"] = items,
        };
    }

    // ------------------------------------------------------------ frames

    /// <summary>A point of a solid's recipe where its placement (<see cref="Placed"/>) puts it.</summary>
    static Vec3 XfPoint(double[] m, Vec3 p) => new(m[0] * p.X + m[3] * p.Y + m[6] * p.Z + m[9], m[1] * p.X + m[4] * p.Y + m[7] * p.Z + m[10], m[2] * p.X + m[5] * p.Y + m[8] * p.Z + m[11]);
    static Vec3 XfDir(double[] m, Vec3 d) => new(m[0] * d.X + m[3] * d.Y + m[6] * d.Z, m[1] * d.X + m[4] * d.Y + m[7] * d.Z, m[2] * d.X + m[5] * d.Y + m[8] * d.Z);

    /// <summary>The part's frame: a point of the world in the part's own coordinates, and a direction.</summary>
    sealed record PartFrame(Vec3 Origin, double Rotation)
    {
        double C => Math.Cos(Rotation * Math.PI / 180);
        double S => Math.Sin(Rotation * Math.PI / 180);
        public Vec3 Dir(Vec3 d) => new(d.X * C + d.Y * S, -d.X * S + d.Y * C, d.Z);
        public Vec3 Point(Vec3 p) => Dir(p - Origin);
    }

    /// <summary>
    /// A plane of the world (its origin, x, y and normal in the part's coordinates) as a plane of the part: level (xy) or upright
    /// along x (xz) or y (yz), with its offset along the part's normal, how a point on it is (u, v) there, and whether a depth along the
    /// world plane's normal runs along the part plane's (1) or against it (−1). Null on a sloping plane, or one upright across the part's axes.
    /// </summary>
    static (string Plane, Vec3 Offset, Func<Vec3, Vec2> Uv, int Sign)? OnPartPlane(Vec3 origin, Vec3 normal)
    {
        const double square = 1 - 1e-9;
        if (Math.Abs(normal.Z) > square) return ("xy", new Vec3(0, 0, origin.Z), p => new Vec2(p.X, p.Y), normal.Z > 0 ? 1 : -1);
        if (Math.Abs(normal.Y) > square) return ("xz", new Vec3(0, origin.Y, 0), p => new Vec2(p.X, p.Z), normal.Y > 0 ? 1 : -1);
        if (Math.Abs(normal.X) > square) return ("yz", new Vec3(origin.X, 0, 0), p => new Vec2(p.Y, p.Z), normal.X > 0 ? 1 : -1);
        return null;
    }

    /// <summary>The map between two 2D frames lying in one plane, from where it takes three points; null when it is no rigid move.</summary>
    static Placement2D? Rigid(Func<Vec2, Vec2> f)
    {
        var p0 = f(new Vec2(0, 0));
        var (px, py) = (f(new Vec2(1, 0)) - p0, f(new Vec2(0, 1)) - p0);
        if (Math.Abs(px.Length - 1) > 1e-7 || Math.Abs(py.Length - 1) > 1e-7 || Math.Abs(Vec2.Dot(px, py)) > 1e-7) return null;
        var mirrored = px.X * py.Y - px.Y * py.X < 0;
        Vec2 Point(Vec2 p) => p0 + px * p.X + py * p.Y;
        var turn = Math.Atan2(px.Y, px.X);
        return new Placement2D(Point, mirrored ? 0 : turn, mirrored, mirrored ? turn / 2 : 0);
    }

    static JsonNode N(double v) => JsonValue.Create(Math.Round(v, 9))!;
    static JsonArray V3(Vec3 v) => new(N(v.X), N(v.Y), N(v.Z));

    // ------------------------------------------------------------ a solid's recipe as a body

    /// <summary>A body made from a solid's recipe: its sketch, its body (without name and mode) and its steps.</summary>
    sealed record Recipe(JsonObject Sketch, JsonObject Body, List<JsonObject> Steps, List<string> Notes);

    /// <summary>A step of a solid moved into the part's frame: its points and directions (numbers given; formulas are a part's own).</summary>
    static JsonObject StepTo(JsonObject f, Func<Vec3, Vec3> point, Func<Vec3, Vec3> dir)
    {
        var o = (JsonObject)f.DeepClone();
        o.Remove("anchors");
        foreach (var key in new[] { "point", "a", "b", "centre" })
            if (Features.P(o[key]) is { } p) o[key] = V3(point(p));
        foreach (var key in new[] { "normal", "axis", "step", "rowStep", "levelStep", "by" })
            if (Features.P(o[key]) is { } d) o[key] = V3(dir(d));
        if (o["edges"] is JsonArray edges)
            o["edges"] = new JsonArray([.. edges.OfType<JsonArray>().Select(pair => (JsonNode)new JsonArray([.. pair.Select(q => Features.P(q) is { } p ? (JsonNode)V3(point(p)) : q?.DeepClone())]))]);
        return o;
    }

    /// <summary>
    /// The shapes of a drafted sketch as a part's sketch (ids <c>p1</c>, <c>p2</c>…), its constraints among them when the sketch only
    /// moves (turned or mirrored, those measured along its axes would no longer hold), and the ids of the drafts each became.
    /// </summary>
    static (JsonArray Shapes, JsonArray Constraints, Dictionary<string, string> Ids, bool Dropped) CopySketch(IModelView m, string? viewId, IEnumerable<(string Id, Shape Shape)> drafts, Placement2D map)
    {
        var shapes = new JsonArray();
        var ids = new Dictionary<string, string>();
        foreach (var (id, shape) in drafts)
        {
            if (ids.ContainsKey(id)) continue;
            var sid = $"p{ids.Count + 1}";
            ids[id] = sid;
            var o = new JsonObject { ["id"] = sid };
            foreach (var (k, v) in AnnotationPlacement.Map(shape, map).ToJson()) o[k] = v?.DeepClone();
            shapes.Add((JsonNode)o);
        }
        var constraints = new JsonArray();
        var dropped = false;
        var moved = map.Point(new Vec2(0, 0));
        var onlyMoved = !map.Mirrored && Math.Abs(map.Turn) < 1e-12;
        foreach (var c in viewId != null ? SketchConstraints.ListOf(SketchConstraints.CarrierOf(m, viewId)) : [])
        {
            var refs = (c["refs"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            if (refs.Count == 0 || !refs.Any(r => ids.ContainsKey((string?)r["shape"] ?? ""))) continue;
            var kind = (string?)c["kind"];
            // Measured from the view's origin or pinned where it was: never kept (the part's origin is elsewhere).
            var fromOrigin = kind is "fix" || kind is "distanceX" or "distanceY" && refs.Count == 1 && (string?)refs[0]["part"] is not ("whole" or null);
            if (!refs.All(r => ids.ContainsKey((string?)r["shape"] ?? "")) || !onlyMoved && kind is "horizontal" or "vertical" or "distanceX" or "distanceY" or "angle" || fromOrigin && moved.Length > 1e-12 || fromOrigin && !onlyMoved)
            {
                dropped = true;
                continue;
            }
            var o = new JsonObject { ["kind"] = kind, ["refs"] = new JsonArray([.. refs.Select(r => (JsonNode)new JsonObject { ["shape"] = ids[(string)r["shape"]!], ["part"] = (string?)r["part"] })]) };
            if (c["value"] is { } value) o["value"] = value.DeepClone();
            if (c["driving"] is { } driving) o["driving"] = driving.DeepClone();
            if (kind == "equal" && c["dir"] is { } eqDir) o["dir"] = eqDir.DeepClone();
            constraints.Add((JsonNode)o);
        }
        return (shapes, constraints, ids, dropped);
    }

    /// <summary>
    /// A Studio solid's recipe as a body of the part (an extrusion or a revolution of a drafted sketch, a box or a cylinder), or null
    /// when a part cannot redo it the same way (another operation, an extrusion up to a face, a sketch on a sloping plane).
    /// </summary>
    static Recipe? RecipeOf(IModelView m, IServices? services, Entity s, PartFrame frame, string sketchId, string name)
    {
        var xf = Placed(s);
        Vec3 Point(Vec3 p) => frame.Point(xf != null ? XfPoint(xf, p) : p);
        Vec3 Dir(Vec3 d) => frame.Dir(xf != null ? XfDir(xf, d) : d);
        var op = s.Str("operation");
        SketchPlane plane;
        IEnumerable<(string Id, Shape Shape)> drafts;
        string? viewId = null, outlineId, axisId = null;
        var depth = 0.0;
        Vec2? twistCentre = null;
        var notes = new List<string>();
        switch (op)
        {
            case "extrude" or "revolve" when s.Attrs["upTo"] == null:
            {
                if (m.Get(s.Str("profile") ?? "") is not { } profile || Sketches.OutlineOf(m, profile) is not { } outline) return null;
                if (PlaneOfSketch(m, services, profile).Plane is not { } pl) return null;
                var shift = pl.Normal * s.Num("offset");
                plane = pl with { Origin = pl.Origin + shift };
                viewId = profile.Str("viewId");
                var holes = Sketches.HoleOutlines(m, profile, ProfileIds(m));
                var used = outline.Ids.Concat(holes.SelectMany(h => h.Ids)).ToList();
                if (op == "revolve")
                {
                    if (m.Get(s.Str("guide") ?? "") is not { } axis || Drafts.ShapeOf(axis) is not Line) return null;
                    axisId = axis.Id;
                    used.Add(axis.Id);
                }
                drafts = used.Select(id => m.Get(id)).OfType<Entity>().Select(d => (d.Id, Drafts.ShapeOf(d)!)).Where(x => x.Item2 != null).ToList();
                outlineId = outline.Ids[0];
                depth = s.NumOrNull("depth") ?? 1;
                twistCentre = ExtrusionChangeOf(s.Attrs).Centre(outline.Loop);
                break;
            }
            case "primitive" when s.Str("shape") is "box" or "cylinder":
            {
                // A box an extruded rectangle, a cylinder an extruded circle, from the middle of its base.
                var at = Features.P(s.Attrs["at"]) ?? Vec3.Zero;
                var t = s.Num("rotation") * Math.PI / 180;
                plane = new SketchPlane(at, new Vec3(Math.Cos(t), Math.Sin(t), 0), new Vec3(-Math.Sin(t), Math.Cos(t), 0), Vec3.UnitZ, null);
                var (w, l, r) = (s.Num("width"), s.Num("length"), s.Num("radius"));
                Shape shape = s.Str("shape") == "box"
                    ? new Polyline([new Vec2(-w / 2, -l / 2), new Vec2(w / 2, -l / 2), new Vec2(w / 2, l / 2), new Vec2(-w / 2, l / 2)], true)
                    : new Circle(new Vec2(0, 0), r);
                drafts = [("shape", shape)];
                outlineId = "shape";
                depth = s.Num("height");
                break;
            }
            default: return null;
        }
        var (origin, right, up, normal) = (Point(plane.Origin), Dir(plane.Right), Dir(plane.Up), Dir(plane.Normal));
        if (OnPartPlane(origin, normal) is not { } on) return null;
        if (Rigid(p => on.Uv(Point(plane.World(p)))) is not { } map) return null;
        var (shapes, constraints, ids, dropped) = CopySketch(m, viewId, drafts, map);
        if (dropped) notes.Add($"{name}: the constraints measured along its sketch's axes or from its origin were left out.");
        var sketch = new JsonObject { ["id"] = sketchId, ["name"] = name, ["plane"] = on.Plane, ["offset"] = V3(on.Offset), ["shapes"] = shapes, ["constraints"] = constraints };
        var body = new JsonObject { ["sketch"] = sketchId, ["shape"] = ids[outlineId], ["holes"] = PartBodies.AutoHoles };
        if (op == "revolve")
        {
            body["op"] = "revolve";
            body["axis"] = ids[axisId!];
            // The same turn in the world whichever way the sketch's axes run: its axis line is the same.
            body["angle"] = N(s.NumOrNull("angle") ?? 360);
        }
        else
        {
            body["depth"] = N(on.Sign * depth);
            if (Flag(s.Attrs["symmetric"])) body["symmetric"] = true;
            if (Math.Abs(s.Num("taper")) > 1e-9) body["taper"] = N(s.Num("taper"));
            // Twisted or grown (decision 4349): about the same point, given always (the part's outline's box is another once turned), the
            // turn the other way round when the part's sketch is the solid's mirrored.
            var change = ExtrusionChangeOf(s.Attrs);
            if (twistCentre is { } tc && (Math.Abs(change.Twist) > 1e-12 || Math.Abs(change.ScaleEnd - 1) > 1e-12))
            {
                if (Math.Abs(change.Twist) > 1e-12) body["twist"] = N(map.Mirrored ? -change.Twist : change.Twist);
                if (Math.Abs(change.ScaleEnd - 1) > 1e-12) body["scaleEnd"] = N(change.ScaleEnd);
                var at = map.Point(tc);
                body["twistAbout"] = new JsonArray(N(at.X), N(at.Y));
                if (change.Steps > 0) body["twistSteps"] = change.Steps;
            }
        }
        var steps = ((s.Attrs["features"] as JsonArray)?.OfType<JsonObject>() ?? []).Select(f => StepTo(f, Point, Dir)).ToList();
        return new Recipe(sketch, body, steps, notes);
    }

    /// <summary>The volume of a part definition's own bodies built with its defaults; null when it does not build.</summary>
    static double? VolumeOf(JsonObject def)
    {
        try
        {
            var done = Parts.Check(def);
            var made = PartBodies.Build(done, Parts.Values(done, null));
            if (made.Problems.Count > 0) return null;
            return made.Items.Where(i => !i.IsCutter && !i.IsDriving).Sum(i => Measure.Volume(i.Solid));
        }
        catch (CommandException) { return null; }
    }

    // ------------------------------------------------------------ Save as part

    static JsonNode? PartFromSelection(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        PartBodies.Use(ctx.Services);
        var c = Choose(m, a);
        var keep = Flag(a["keep"]);
        var origin = OriginFor(c, m, ctx.Services, id => ctx.Query.Geometry(id), a);
        var rotation = Json.Number(a["rotation"]) ?? 0;
        var frame = new PartFrame(origin, rotation);
        var sketches = new JsonArray();
        var bodies = new JsonArray();
        var steps = new JsonArray();
        var notes = new List<string>();
        var fixedBodies = new JsonArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string Unique(string n)
        {
            var stem = string.IsNullOrWhiteSpace(n) ? "Body" : n.Trim();
            var o = stem;
            for (var i = 2; !names.Add(o); i++) o = $"{stem} ({i})";
            return o;
        }
        var nameOf = new Dictionary<string, string>();
        var k = 0;
        foreach (var s in c.Solids)
        {
            var name = Unique(s.Name);
            nameOf[s.Id] = name;
            var raw = Build(s, m, ctx.Services, raw: true)?.Parts ?? [];
            if (raw.Count == 0) throw new CommandException($"„{s.Name}” builds no body: mend it first (its problems are under Properties).");
            var material = MaterialOf(s, m);
            var recipe = RecipeOf(m, ctx.Services, s, frame, $"s{++k}", name);
            if (recipe != null)
            {
                // Kept as its recipe only when the part makes the same body of it, within 1 mm³.
                var one = (JsonObject)recipe.Body.DeepClone();
                one["name"] = name;
                var test = new JsonObject { ["params"] = new JsonArray(), ["sketches"] = new JsonArray(recipe.Sketch.DeepClone()), ["bodies"] = new JsonArray(one) };
                if (recipe.Steps.Count > 0) test["features"] = new JsonArray([.. recipe.Steps.Select(f => { var x = (JsonObject)f.DeepClone(); x["on"] = name; return (JsonNode)x; })]);
                var want = raw.Sum(p => Measure.Volume(p.Solid));
                if (VolumeOf(test) is not { } got || Math.Abs(got - want) > SameVolume + SameVolume * want)
                {
                    // Its constraints may be what keeps it from solving the same: once more without them.
                    recipe.Sketch["constraints"] = new JsonArray();
                    ((JsonObject)test["sketches"]![0]!)["constraints"] = new JsonArray();
                    recipe = VolumeOf(test) is { } again && Math.Abs(again - want) <= SameVolume + SameVolume * want ? recipe : null;
                }
            }
            // The live booleans it is a tool of: a Cut, Join or Intersect of each target (its targets come before it).
            var modes = c.Booleans.Where(r => r.Related.Contains(s.Id))
                .Select(r => (Mode: TypeOf(r) switch { "Union" => "join", "Intersection" => PartBodies.Intersect, _ => "cut" }, Of: (string?)nameOf[r.Relating])).ToList();
            if (modes.Count == 0) modes.Add((IsVoid(s) ? "cut" : "new", null));
            List<JsonObject> made;
            if (recipe != null)
            {
                sketches.Add((JsonNode)recipe.Sketch);
                made = [recipe.Body];
                notes.AddRange(recipe.Notes);
                foreach (var f in recipe.Steps) { f["on"] = name; steps.Add((JsonNode)f); }
            }
            else
            {
                // A fixed body of its triangles, as built now (its steps done), in the part's frame.
                made = [.. raw.Select(p => new JsonObject { ["op"] = PartMesh.Op, [PartMesh.Key] = PartMesh.Write(SolidBuilder.Transform(p.Solid, frame.Point), name) })];
                fixedBodies.Add((JsonNode)name);
            }
            var first = true;
            foreach (var (mode, of) in modes)
                foreach (var piece in made)
                {
                    var b = (JsonObject)piece.DeepClone();
                    var body = new JsonObject { ["name"] = first ? name : Unique(name) };
                    foreach (var (key, val) in b) body[key] = val?.DeepClone();
                    // A second piece of one solid joins its first.
                    var (pm, po) = first ? (mode, of) : piece != made[0] ? ("join", name) : (mode, of);
                    if (pm != "new") body["mode"] = pm;
                    if (po != null) body["of"] = po;
                    if (material != null) body["material"] = material;
                    bodies.Add((JsonNode)body);
                    first = false;
                }
        }
        // Free closed drafts: a Profile a body pushed by the depth asked, a Hole a cut through everything before it.
        var depth = Json.Number(a["depth"]) ?? 0.5;
        if (Math.Abs(depth) < 1e-6) throw new CommandException("A drafted profile needs a depth to be pushed by.");
        var local = PointsOf(c with { Profiles = [], Holes = [] }, m, ctx.Services, _ => null).Select(frame.Point).ToList();
        foreach (var d in c.Profiles.Concat(c.Holes))
        {
            var hole = c.Holes.Contains(d);
            var name = Unique(d.Name);
            var pl = PlaneOfSketch(m, ctx.Services, d).Plane ?? throw new CommandException($"„{d.Name}” lies on no plane.");
            var outline = Sketches.OutlineOf(m, d)!;
            var (o3, n3) = (frame.Point(pl.Origin), frame.Dir(pl.Normal));
            if (OnPartPlane(o3, n3) is not { } on || Rigid(p => on.Uv(frame.Point(pl.World(p)))) is not { } map)
                throw new CommandException($"„{d.Name}” lies on a sloping plane: a part's sketches lie level, or upright along its x or y. Turn the part to match, or make the outline a solid first.");
            var used = outline.Ids.Concat(hole ? [] : Sketches.HoleOutlines(m, d, ProfileIds(m)).SelectMany(h => h.Ids)).Distinct().ToList();
            var (shapes, constraints, ids, _) = CopySketch(m, d.Str("viewId"), used.Select(id => m.Get(id)).OfType<Entity>().Select(x => (x.Id, Drafts.ShapeOf(x)!)).Where(x => x.Item2 != null), map);
            var offset = on.Offset;
            var body = new JsonObject { ["name"] = name, ["sketch"] = $"s{++k}", ["shape"] = ids[outline.Ids[0]], ["holes"] = PartBodies.AutoHoles };
            if (hole)
            {
                // Through all the bodies before it along its plane's normal, a hair past each side.
                var axis = on.Plane switch { "xy" => 2, "xz" => 1, _ => 0 };
                double Along(Vec3 p) => axis == 2 ? p.Z : axis == 1 ? p.Y : p.X;
                var span = local.Concat(c.Profiles.SelectMany(x => PlaneOfSketch(m, ctx.Services, x).Plane is { } xp && Sketches.OutlineOf(m, x) is { } xo
                    ? xo.Loop.SelectMany(q => new[] { frame.Point(xp.World(q)), frame.Point(xp.World(q) + xp.Normal * depth) }) : [])).Select(Along).ToList();
                if (span.Count == 0) throw new CommandException("A hole cuts the solids saved with it: select them too.");
                var (lo, hi) = (span.Min() - 0.01, span.Max() + 0.01);
                offset = axis == 2 ? offset with { Z = lo } : axis == 1 ? offset with { Y = lo } : offset with { X = lo };
                body["depth"] = N(hi - lo);
                body["mode"] = "cut";
            }
            else body["depth"] = N(on.Sign * depth);
            sketches.Add((JsonNode)new JsonObject { ["id"] = (string)body["sketch"]!, ["name"] = name, ["plane"] = on.Plane, ["offset"] = V3(offset), ["shapes"] = shapes, ["constraints"] = constraints });
            bodies.Add((JsonNode)body);
        }
        var ifcClass = ClassFor(c, a);
        var def = new JsonObject { ["ifcClass"] = ifcClass, ["params"] = new JsonArray() };
        if (sketches.Count > 0) def["sketches"] = sketches;
        def["bodies"] = bodies;
        if (steps.Count > 0) def["features"] = steps;
        // A part of members only gets them from its placed part (PartMembers.Add), which checks it then.
        if (bodies.Count > 0) def = Parts.Check(def);
        var type = new Entity(ctx.NewId(), Parts.TypeClass, NameFor(a), new JsonObject { ["def"] = def });
        ctx.Add(type);

        // The selection replaced: the solids and their sketches, the drafts made bodies. The elements become members as they are.
        var firstSolid = c.Solids.FirstOrDefault();
        if (!keep)
        {
            var drafts = c.Consumed.Concat(c.Profiles.Concat(c.Holes).SelectMany(d => Sketches.OutlineOf(m, d)?.Ids ?? [d.Id])).ToHashSet();
            foreach (var s in c.Solids) ctx.Remove(s.Id);
            var stillUsed = Classes.SelectMany(m.OfClass).Where(x => x.Str("operation") != null).SelectMany(x => SketchOf(m, x, ProfileIds(m))).ToHashSet();
            foreach (var id in drafts) if (!stillUsed.Contains(id) && m.Get(id) is { } d && IsDraft(d)) ctx.Remove(id);
        }
        var attrs = new JsonObject { ["operation"] = Parts.Operation, ["at"] = new JsonArray(N(origin.X), N(origin.Y)), ["rotation"] = N(rotation) };
        if (ifcClass != Parts.InstanceClass) attrs["exportAs"] = ifcClass;
        var z = origin.Z - c.Storey.Num("elevation");
        if (Math.Abs(z) > 1e-12) attrs["z"] = N(z);
        var placedId = !keep && firstSolid != null ? firstSolid.Id : ctx.NewId();
        ctx.Add(new Entity(placedId, Parts.InstanceClass, type.Name, attrs));
        Spatial.Contain(ctx, c.Storey.Id, placedId);
        ctx.Relate(IfcClass.RelDefinesByType, type.Id, placedId);
        if (c.Members.Count > 0)
            PartMembers.Add(ctx, new JsonObject { ["partId"] = placedId, ["ids"] = new JsonArray([.. c.Members.Select(e => (JsonNode)e.Id)]) });
        var r = new JsonObject
        {
            ["id"] = placedId, ["typeId"] = type.Id,
            ["bodies"] = new JsonArray([.. bodies.OfType<JsonObject>().Select(b => (JsonNode)(string)b["name"]!)]),
            ["members"] = new JsonArray([.. c.Members.Select(e => (JsonNode)e.Id)]),
        };
        if (fixedBodies.Count > 0) r["fixed"] = fixedBodies;
        if (notes.Count > 0) r["notes"] = new JsonArray([.. notes.Select(x => (JsonNode)x)]);
        return r;
    }

    // ------------------------------------------------------------ Explode part

    static JsonNode? ExplodePart(ICommandContext ctx, JsonObject a)
    {
        var ids = Args.Ids(a).ToList();
        if ((string?)a["id"] is { Length: > 0 } one) ids.Insert(0, one);
        if (ids.Count == 0) throw new CommandException("Select a placed part to explode.");
        PartBodies.Use(ctx.Services);
        var solids = new JsonArray();
        var members = new JsonArray();
        var fixedBodies = new JsonArray();
        var notes = new JsonArray();
        foreach (var id in ids.Distinct())
        {
            var e = ctx.Model.Get(id) is { } x && Parts.IsInstance(x) ? x : throw new CommandException($"„{ctx.Model.Get(id)?.Name ?? id}” is not a placed part.");
            var r = Explode(ctx, e);
            foreach (var key in new[] { "ids", "members", "fixed", "notes" })
                foreach (var v in r[key] as JsonArray ?? []) (key switch { "ids" => solids, "members" => members, "fixed" => fixedBodies, _ => notes }).Add(v?.DeepClone());
        }
        var o = new JsonObject { ["ids"] = solids, ["members"] = members };
        if (fixedBodies.Count > 0) o["fixed"] = fixedBodies;
        if (notes.Count > 0) o["notes"] = notes;
        return o;
    }

    /// <summary>A Studio solid of a body's triangles (world coordinates), kept from the middle of its foot.</summary>
    static string BodySolid(ICommandContext ctx, string id, string cls, string? exportAs, string name, Solid world, string storeyId)
    {
        var at = Measure.Bounds(world) is { } bb ? new Vec3((bb.Min.X + bb.Max.X) / 2, (bb.Min.Y + bb.Max.Y) / 2, bb.Min.Z) : Vec3.Zero;
        var body = StoredBodies.Write([(name, "#b9b2a6", (IReadOnlyList<Vec3>)world.Vertices.Select(v => v - at).ToList(), (IReadOnlyList<(int, int, int)>)Measure.Triangles(world).ToList())]);
        var attrs = new JsonObject { ["operation"] = "body", [BodyKey] = body, ["at"] = Features.J(at), ["rotation"] = 0 };
        if (exportAs != null) attrs["exportAs"] = exportAs;
        ctx.Add(new Entity(id, cls, name, attrs));
        Spatial.Contain(ctx, storeyId, id);
        return id;
    }

    static JsonObject Explode(ICommandContext ctx, Entity e)
    {
        var m = ctx.Model;
        var type = Parts.TypeOf(m, e) ?? throw new CommandException($"„{e.Name}”'s part is gone.");
        var def = Parts.DefOf(type) ?? throw new CommandException($"„{type.Name}” has no part definition.");
        var values = Parts.ValuesIn(m, def, e);
        var storey = Spatial.StoreyOf(m, e.Id) ?? throw new CommandException($"„{e.Name}” stands on no storey.");
        var (place, dir, mirror) = Parts.Placing(e, m);
        var (cls, exportAs) = ClassOf((string?)def["ifcClass"]);
        if (e.Str("exportAs") is { } ownClass) (cls, exportAs) = ClassOf(ownClass);
        var full = PartBodies.Build(def, values);
        var own = e.Attrs["features"] as JsonArray;
        // Its members let go first, then the placed part goes: the first solid takes its GlobalId.
        var members = PartMembers.Detach(ctx, e);
        ctx.Remove(e.Id);
        var freeId = e.Id;
        string NextId() { var x = freeId ?? ctx.NewId(); freeId = null; return x; }
        var made = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var hosts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>();
        var planes = new Dictionary<string, (string ViewId, Dictionary<string, string> Drafts)>();
        var fixedBodies = new JsonArray();
        var notes = new JsonArray();
        var all = new List<string>();
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var name = Parts.BodyName(b, ++i);
            if (b["when"] is { } when && Parts.Eval(when, values, $"{name}'s condition") == 0) continue;
            var mode = (string?)b["mode"] ?? "new";
            if (mode is PartBodies.Cutter or PartBodies.Driving)
            {
                notes.Add((JsonNode)$"{name}: a {(mode == PartBodies.Cutter ? "cutter" : "driving")} body is the part's own, left out.");
                continue;
            }
            // The body alone, as its own definition builds it (its pieces before any join, cut or step).
            var alone = (JsonObject)def.DeepClone();
            var plain = (JsonObject)b.DeepClone();
            foreach (var key in new[] { "mode", "of", "when" }) plain.Remove(key);
            alone["bodies"] = new JsonArray(plain);
            alone.Remove("features");
            alone.Remove("members");
            var pieces = PartBodies.Build(alone, values).Items.Select(it => it.Solid).ToList();
            if (pieces.Count == 0) continue;
            var ids = new List<string>();
            var op = (string?)b["op"] ?? "extrude";
            var parametric = b["sketch"] != null && op is "extrude" or "revolve" && pieces.Count == 1 && !mirror
                && !new[] { "stretch", "side", "levels", "twist", "scaleEnd", "twistAbout", "rotate", "scale", "steps", "axisAt", "axisDir" }.Any(k => b[k] != null) && b["axis"] is not JsonObject;
            if (parametric)
            {
                try
                {
                    var (_, planeName, off, sketch) = PartBodies.Source(def, b, values, name);
                    var (u, v, n) = Parts.Frame(planeName);
                    var (o3, r3, up3) = (place(off), dir(u), dir(v));
                    var n3 = Vec3.Cross(r3, up3).Normalized();
                    var key = $"{(string?)sketch!["id"]}|{off.X:R}|{off.Y:R}|{off.Z:R}";
                    if (!planes.TryGetValue(key, out var pl))
                    {
                        var attrs = new JsonObject { ["kind"] = RefPlanes.Kind, ["scale"] = 50 };
                        foreach (var (k2, val) in RefPlanes.Attrs(o3, n3, r3)) attrs[k2] = val?.DeepClone();
                        var view = new Entity(ctx.NewId(), Views.Class, $"{type.Name}, {(string?)sketch["name"] ?? name}", attrs);
                        ctx.Add(view);
                        var drafts = new Dictionary<string, string>();
                        foreach (var (sid, shape) in PartSketches.Solved(sketch, values)) drafts[sid] = Drafts.Add(ctx, view.Id, null, shape).Id;
                        pl = (view.Id, drafts);
                        planes[key] = pl;
                    }
                    var loop = PartSketches.LoopOf(PartSketches.Loops(PartSketches.Solved(sketch, values)), (string?)b["shape"]) ?? throw new CommandException("no outline");
                    var args = new JsonObject { ["profileId"] = pl.Drafts[loop.Ids[0]], ["storeyId"] = storey.Id, ["class"] = exportAs ?? cls, ["name"] = name };
                    if (op == "revolve")
                    {
                        var axis = (string?)b["axis"] ?? "v";
                        if (!pl.Drafts.TryGetValue(axis, out var axisDraft))
                        {
                            axisDraft = Drafts.Add(ctx, pl.ViewId, null, new Line(new Vec2(0, 0), axis == "u" ? new Vec2(1, 0) : new Vec2(0, 1)), "axis").Id;
                            pl.Drafts[axis] = axisDraft;
                        }
                        args["axisId"] = axisDraft;
                        args["angle"] = b["angle"] == null ? 360 : Parts.Eval(b["angle"], values, $"{name}'s angle");
                    }
                    else
                    {
                        var sign = Vec3.Dot(dir(n), n3) >= 0 ? 1 : -1;
                        args["depth"] = sign * Parts.Eval(b["depth"], values, $"{name}'s depth");
                        if (Flag(b["symmetric"])) args["symmetric"] = true;
                        if (b["taper"] != null) args["taper"] = Parts.Eval(b["taper"], values, $"{name}'s taper");
                    }
                    var id = (string)((JsonObject)Create(ctx, args, op)!)["id"]!;
                    // The placed part's GlobalId on the first solid (the same object to the user).
                    if (freeId != null)
                    {
                        var made1 = m.Get(id)!;
                        ctx.Remove(id);
                        id = NextId();
                        ctx.Add(new Entity(id, made1.Class, made1.Name, made1.CloneAttrs(), made1.PredefinedType));
                        Spatial.Contain(ctx, storey.Id, id);
                    }
                    ids.Add(id);
                }
                catch (CommandException) { parametric = false; ids.Clear(); }
            }
            if (!parametric)
            {
                var k = 0;
                foreach (var piece in pieces)
                    ids.Add(BodySolid(ctx, NextId(), cls, exportAs, k++ == 0 ? name : $"{name} ({k})", SolidBuilder.Transform(piece, place), storey.Id));
                fixedBodies.Add((JsonNode)name);
            }
            var material = (string?)b["material"];
            foreach (var id in ids)
            {
                var x = m.Get(id)!;
                var xa = x.CloneAttrs();
                if (material != null) xa["material"] = material;
                if (mode == "cut") xa["void"] = true;
                ctx.Replace(x.With(attrs: xa));
            }
            // Its mode as live booleans on the solids it works on.
            var of = (string?)b["of"];
            List<string> Targets(string? target) => target != null
                ? made.GetValueOrDefault(hosts.GetValueOrDefault(target, target)) ?? []
                : mode == "cut" ? [.. order.SelectMany(t => made[t])] : order.Count > 0 ? made[order[^1]] : [];
            var interference = mode switch { "cut" => "Subtract", "join" => "Union", PartBodies.Intersect => "Intersection", _ => null };
            if (interference != null && Targets(of) is { Count: > 0 } targets)
            {
                foreach (var t in targets)
                    ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, t, ids, new JsonObject { ["interferenceType"] = interference, ["name"] = $"Lapin {interference.ToLowerInvariant()}" }));
                if (mode != "cut") hosts[name] = hosts.GetValueOrDefault(of ?? order[^1], of ?? order[^1]);
            }
            made[name] = ids;
            if (mode != "cut") order.Add(name);
            all.AddRange(ids);
        }
        // The part's steps on the solids of the body they were done on (every solid when on none), then the placed part's own on all.
        var k3 = 0;
        foreach (var f in (def["features"] as JsonArray ?? []).OfType<JsonObject>())
        {
            k3++;
            if (Features.Off(f) || f["when"] is { } fw && Parts.Eval(fw, values, $"Step {k3}'s condition") == 0) continue;
            var step = StepTo(PartBodies.Evaluated(f, values, full, $"Step {k3}"), place, dir);
            step.Remove("on");
            var on = (string?)f["on"];
            AddStep(ctx, on != null ? made.GetValueOrDefault(hosts.GetValueOrDefault(on, on)) ?? [] : [.. order.SelectMany(t => made[t])], step);
        }
        foreach (var f in own?.OfType<JsonObject>() ?? []) AddStep(ctx, [.. order.SelectMany(t => made[t])], (JsonObject)f.DeepClone());
        var o = new JsonObject { ["ids"] = new JsonArray([.. all.Select(x => (JsonNode)x)]), ["members"] = new JsonArray([.. members.Select(x => (JsonNode)x)]) };
        if (fixedBodies.Count > 0) o["fixed"] = fixedBodies;
        if (notes.Count > 0) o["notes"] = notes;
        return o;
    }

    static void AddStep(ICommandContext ctx, IEnumerable<string> ids, JsonObject step)
    {
        foreach (var id in ids)
        {
            var x = ctx.Model.Get(id)!;
            var xa = x.CloneAttrs();
            var fs = xa["features"] as JsonArray ?? [];
            fs.Add(step.DeepClone());
            xa["features"] = fs;
            ctx.Replace(x.With(attrs: xa));
        }
    }
}
