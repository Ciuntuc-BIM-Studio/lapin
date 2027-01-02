using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A solid's edges and corners moved with its faces following, SketchUp's way (docs/plan-studio-move-edges.md S2, decisions
/// 4427–4438; forum topic 601): <c>studio.moveSub</c>. A Studio solid with a history takes the move as a <c>moveSub</c> step at the
/// end of its steps (its sketch, depth and steps stay editable, the step redone on the body they make); a plain <c>body</c> solid has
/// its stored triangles rewritten. A line drawn across a face and moved off it is imprinted into the body and absorbed (the drafted
/// line removed in the same undo step); moved within the face's plane it only slides there. A move right after a move of the same
/// corners changes that step instead of adding one. Each move is one undo step and the solid keeps its id on every route.
/// Walls and the other native elements, SubD and thick solids, placed parts and references are refused with where to edit them.
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>The most faces round the picks a preview is given (<c>studio.subStar</c>), as the SubD cage's limit.</summary>
    public const int MaxStarFaces = 2000;

    /// <summary>How near a pick must be to a corner of the body to be taken for it (m).</summary>
    const double SubReach = 1e-3;

    static void RegisterMoveSub(IModuleRegistry r)
    {
        r.Command("moveSub", "Move edges and vertices", MoveSub);
        // {id, picks} → what the 3D view needs to preview a move without the engine: the corners picked and every face touching
        // them (in the model), the planes the inference offers, or why the solid cannot be moved.
        r.Query("subStar", (q, a) => SubStar(q, a));
    }

    /// <summary>Why an element's edges and corners are not moved here, or null when they are (decision 4433).</summary>
    public static string? MoveSubRefused(Entity e)
    {
        var op = e.Str("operation");
        if (op == null)
        {
            if (ExternalBodies.IsOwned(e)) return ExternalBodies.Refused;
            if (Pins.IsReference(e) || ReferenceLayers.IsReference(e))
                return $"„{e.Name}” is a reference from a file: it is never edited. Convert it to native first, or Make a Studio solid of it to edit its body freely.";
            return $"„{e.Name}” is {ClassWords(e.Class)}: change it with its grips, its profile or its properties; Make a Studio solid of it to edit its body freely.";
        }
        if (op == SubDOperation) return $"„{e.Name}” is a SubD solid: move its points, edges and faces in its cage (Tab: Edit SubD cage).";
        if (Thick.Is(op) || op == Thick.BoxSlab) return $"„{e.Name}” is a thick solid: change it with its own tools (its outline, thickness and height).";
        if (Parts.IsInstance(e)) return $"„{e.Name}” is a placed part: change its part in the Parts editor (a move on one copy would make it a body of its own, no longer drawn as one of the part's copies).";
        return null;
    }

    /// <summary>An IFC class in words with its article: IfcWall → "a wall", IfcCurtainWall → "a curtain wall".</summary>
    static string ClassWords(string cls)
    {
        var name = cls.StartsWith("Ifc", StringComparison.Ordinal) ? cls[3..] : cls;
        name = name.Replace("StandardCase", "");
        var words = System.Text.RegularExpressions.Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
        if (words.Length == 0) return "a native element";
        return ("aeiou".Contains(words[0]) ? "an " : "a ") + words;
    }

    /// <summary>
    /// A pick of the command: a corner, an edge by its ends, or a line drafted across a face; a corner with <c>Line</c> is a point
    /// of a line drafted on a face (a ridge's end), the lines meeting there imprinted and only that point moved (S4). A face is given by
    /// a point on it (<c>A</c>) and its outward normal (<c>B</c>): its boundary moves whole, as its edges picked together (the gizmo's
    /// arrows on a face, decision 5314).
    /// </summary>
    sealed record SubPickArg(string Kind, Vec3 A, Vec3 B, Entity? Line);

    static List<SubPickArg> SubPicks(IModelView m, JsonObject a)
    {
        var o = new List<SubPickArg>();
        foreach (var x in (a["picks"] as JsonArray ?? []).OfType<JsonObject>())
            switch ((string?)x["kind"])
            {
                case "vertex":
                    o.Add(new("vertex", Features.P(x["point"]) ?? throw new CommandException("A vertex pick needs its point."), default,
                        (string?)x["draftId"] is { } on ? Drafts.Require(m, on) : null));
                    break;
                case "edge":
                    if (Features.P(x["a"]) is not { } ea || Features.P(x["b"]) is not { } eb) throw new CommandException("An edge pick needs its two ends, a and b.");
                    o.Add(new("edge", ea, eb, null));
                    break;
                case "line":
                    o.Add(new("line", default, default, Drafts.Require(m, (string?)x["draftId"])));
                    break;
                case "face":
                    if (Features.P(x["point"]) is not { } fp || Features.P(x["normal"]) is not { } fn || fn.Length < 1e-9) throw new CommandException("A face pick needs a point on it and its normal.");
                    o.Add(new("face", fp, fn.Normalized(), null));
                    break;
                default: throw new CommandException($"„{(string?)x["kind"]}” is not a pick: vertex, edge, line or face.");
            }
        if (o.Count == 0) throw new CommandException("Pick an edge, a vertex or a line across a face to move.");
        return o;
    }

    /// <summary>The flat face of a body a face pick names: facing its normal, the point on it within its outline; -1 for none.</summary>
    internal static int FaceOfPick(Solid s, Vec3 point, Vec3 normal)
    {
        var best = -1;
        var bestCos = 0.999;
        for (var fi = 0; fi < s.Faces.Length; fi++)
        {
            var c = Vec3.Dot(s.Faces[fi].Normal.Normalized(), normal);
            if (c > bestCos && OnFaceOf(s, fi, point)) { best = fi; bestCos = c; }
        }
        return best;
    }

    /// <summary>A face's edges, its outline's and its holes', each once as a pair of corners.</summary>
    internal static List<(int A, int B)> FaceEdges(Solid s, int fi)
    {
        var o = new List<(int, int)>();
        foreach (var loop in s.Faces[fi].Holes.Prepend(s.Faces[fi].Outer))
            for (var k = 0; k < loop.Length; k++) o.Add((loop[k], loop[(k + 1) % loop.Length]));
        return o;
    }

    /// <summary>Why a face cannot be moved by its boundary, or null (a facet of a curved face is the chord rule's, decision 4432).</summary>
    static string? FaceRefused(SubAdjacency adj, int fi) =>
        adj.Curved(fi) ? "That face is a facet of a curved face, whose facets are the chord rule's: it is not moved alone; move the curved face's edges instead." : null;

    /// <summary>
    /// A line drafted on a face's plane, in the model: its points (an arc's and a circle's in chords by the one rule), the plane, and
    /// whether it is a closed loop (raised as a plateau, S4); refused for what is not a line.
    /// </summary>
    static (List<Vec3> Points, WorkPlane Plane, Shape Shape, bool Closed) LineInModel(IModelView m, Entity draft)
    {
        if (m.Get(draft.Str("viewId") ?? "") is not { } view || view.Str("kind") != RefPlanes.Kind)
            throw new CommandException("Only a line drawn on a face is moved as an edge of the solid.");
        var plane = RefPlanes.Of(view);
        var shape = Drafts.ShapeOf(draft) ?? throw new CommandException("Only a line drawn on a face is moved as an edge of the solid.");
        if (LinePoints(shape) is not var (pts, closed)) throw new CommandException("Only a line, a polyline, an arc or a closed loop drawn on a face is moved as an edge.");
        return (pts.Select(plane.World).ToList(), plane, shape, closed);
    }

    /// <summary>A drafted shape's points on its plane: an open run (a line, an open polyline, an arc) or a closed loop, without its start repeated; null for none.</summary>
    internal static (List<Vec2> Points, bool Closed)? LinePoints(Shape shape)
    {
        if (Drafts.LoopOf(shape) is { Count: >= 3 } loop) return ([.. loop], true);
        if (shape is Circle or Polyline { Closed: true } or Ellipse { Whole: true } or Spline { Closed: true }) return null;
        return Drafts.Flatten(shape) is [{ Count: >= 2 } run] ? (run, false) : null;
    }

    /// <summary>
    /// The open lines drafted on a plane that make a ridge's paths with a line point picked: every open line through one of the points,
    /// and those meeting them, on and on (so a ridge and its hips come together); each with its points in the model.
    /// </summary>
    static List<(Entity Line, List<Vec3> Points)> LinesThrough(IModelView m, Entity view, IReadOnlyList<Vec3> at)
    {
        var plane = RefPlanes.Of(view);
        var all = new List<(Entity, List<Vec3>)>();
        foreach (var d in Drafts.On(m, view.Id))
            if (d.Attrs["hatch"] == null && Drafts.ShapeOf(d) is { } sh && LinePoints(sh) is (var pts, false))
                all.Add((d, pts.Select(plane.World).ToList()));
        var points = at.ToList();
        var taken = new List<(Entity, List<Vec3>)>();
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var l in all)
            {
                // Met within the pick's reach (1 mm), as the imprint joins them: a hip drawn by hand to the ridge's end is taken with it.
                if (taken.Contains(l) || !l.Item2.Any(q => points.Any(p => (p - q).Length <= SubReach))) continue;
                taken.Add(l);
                points.AddRange(l.Item2);
                grew = true;
            }
        }
        return taken;
    }

    /// <summary>
    /// <c>studio.moveSub {id, picks: [{kind: "vertex", point} | {kind: "edge", a, b} | {kind: "line", draftId}], by: [dx, dy, dz],
    /// fold?: "auto" | "other", route?: "auto" | "step" | "body" | "sketch", dryRun?}</c>: the corners picked moved by <c>by</c>, the
    /// faces using them following (one undo step). <c>dryRun</c> checks the move and writes nothing.
    /// </summary>
    static JsonNode? MoveSub(ICommandContext ctx, JsonObject a)
    {
        // catalogue picks: a list of {kind: "vertex", point: [x, y, z], draftId?} (with draftId: a point of lines drawn on a face, a ridge's end) | {kind: "edge", a: [x, y, z], b: [x, y, z]} (a chord of a curved edge moves the whole curve) | {kind: "line", draftId} (a line or arc drawn across a face; a closed loop inside it rises as a plateau) | {kind: "face", point, normal} (a flat face: its outline and holes move whole, its neighbours following), in the model; several move together
        // catalogue by: [dx, dy, dz] (m), the move
        // catalogue fold: "auto" (default) or "other": the other diagonal for a face that cannot stay flat
        // catalogue route: "auto" (default: a step on a solid with a history, the stored body of a plain body solid), "step" or "body"; "sketch" comes later
        // catalogue dryRun: true checks the move and writes nothing
        // catalogue returns: {id, route: "step" | "body" | "slide", step?, merged?, folded, absorbed?: [draftId], slid?: [draftId], dryRun?}
        var m = ctx.Model;
        var e = m.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which solid: give its id.");
        if (MoveSubRefused(e) is { } refused)
            throw new CommandException(e.Str("operation") == null && (Pins.IsReference(e) || ReferenceLayers.IsReference(e)) ? Refusal.Reference : Refusal.WrongKind,
                e.Str("operation") == null && !(Pins.IsReference(e) || ReferenceLayers.IsReference(e)) && !ExternalBodies.IsOwned(e) ? Refusal.NotMovedHereMessage : refused, refused, [e.Id]);
        // A pinned solid's corners and edges are not moved (decision 5359: as its grips are hidden), its parameters still change.
        Pins.Refuse([e]);
        var by = Features.P(a["by"]) ?? throw new CommandException("How far: give by as [dx, dy, dz].");
        if (by.Length < 1e-9) throw new CommandException("Move by more than nothing.");
        var foldWord = (string?)a["fold"] ?? "auto";
        if (foldWord is not ("auto" or "other")) throw new CommandException($"„{foldWord}” is not a fold: auto or other.");
        var fold = foldWord == "other" ? SubMove.Fold.Other : SubMove.Fold.Auto;
        var route = (string?)a["route"] ?? "auto";
        if (route is not ("auto" or "step" or "body" or "sketch")) throw new CommandException($"„{route}” is not a route: auto, step, body or sketch.");
        if (route == "sketch") throw new CommandException("Moving an extrusion's side edge in its sketch comes in a later stage: leave the route out, and the move is a step of the solid.");
        var dry = Flag(a["dryRun"]);
        var picks = SubPicks(m, a);

        // Lines moved within their face's plane only slide there, as drafted lines (today's behaviour, kept).
        var lines = picks.Where(p => p.Kind == "line").Select(p => (Pick: p, In: LineInModel(m, p.Line!))).ToList();
        // A pinned line is neither slid nor absorbed (moved, then deleted) until it is unpinned (decision 449).
        Pins.Refuse(lines.Select(l => l.Pick.Line!));
        // A line picked lies on a face of the solid named (audit P11): its plane alone is shared by every face lying in it.
        if (lines.Count > 0)
        {
            var bodies = ctx.Query.Geometry(e.Id)?.Parts.Select(x => x.Solid).ToList() ?? [];
            foreach (var (p, (pts, plane, _, _)) in lines)
            {
                if (!bodies.Any(b => LiesOnFace(b, pts, plane.Normal.Normalized())))
                    throw new CommandException($"„{p.Line!.Name}” is not drawn on a face of „{e.Name}”: pick a line drawn on the solid moved.");
            }
        }
        var sliding = lines.Where(l => Math.Abs(Vec3.Dot(by, l.In.Plane.Normal.Normalized())) < 1e-6).ToList();
        if (sliding.Count > 0)
        {
            if (sliding.Count != picks.Count) throw new CommandException("A line slid within its face moves on its own: move it alone, or off the face to raise it as an edge.");
            if (!dry)
                foreach (var (p, (_, plane, shape, _)) in sliding)
                {
                    var d = new Vec2(Vec3.Dot(by, plane.Right), Vec3.Dot(by, plane.Up));
                    Drafts.Set(ctx, p.Line!, Geo.Translate(shape, d));
                }
            return new JsonObject { ["id"] = e.Id, ["route"] = "slide", ["slid"] = new JsonArray([.. sliding.Select(s => (JsonNode)s.Pick.Line!.Id)]), ["dryRun"] = dry ? true : null };
        }

        var op = e.Str("operation");
        var steps = Features0(e);
        var plain = op == "body" && steps.All(Features.Off);
        if (route == "body" && !plain)
            throw new CommandException(op == "body"
                ? $"„{e.Name}” has steps on its body: the move is a step after them (leave the route out)."
                : $"„{e.Name}” has a history (its sketch and steps): the move is a step of it; make it a plain body first to edit the body itself.");
        var bodyRoute = route == "body" || (route == "auto" && plain);
        // A body of several parts (a window's frame, sash and glass; an imported OBJ's groups) would be written back as one, in the
        // first part's name, colour and material (audit E11): refused, each part keeps its own.
        if (bodyRoute && ((e.Attrs[BodyKey] as JsonObject)?["parts"] as JsonArray)?.Count is > 1 and var n)
            throw new CommandException($"„{e.Name}” is made of {n} parts, each with its own name, colour and material: moving its corners would make them one. Move the parts' own corners in the element it was made from, or make a solid of one part.");

        // The model's points taken to where the move is done: the steps' frame (before the solid is placed), and for a body solid
        // its stored body's own frame (from the middle of its foot, turned by its rotation).
        var xf = Placed(e);
        var at = bodyRoute ? Features.P(e.Attrs["at"]) ?? Vec3.Zero : Vec3.Zero;
        var rot = bodyRoute ? -e.Num("rotation") * Math.PI / 180 : 0;
        Vec3 Dir(Vec3 v)
        {
            if (xf != null) v = new Vec3(Vec3.Dot(v, new Vec3(xf[0], xf[1], xf[2])), Vec3.Dot(v, new Vec3(xf[3], xf[4], xf[5])), Vec3.Dot(v, new Vec3(xf[6], xf[7], xf[8])));
            return rot == 0 ? v : new Vec3(v.X * Math.Cos(rot) - v.Y * Math.Sin(rot), v.X * Math.Sin(rot) + v.Y * Math.Cos(rot), v.Z);
        }
        Vec3 Pt(Vec3 p)
        {
            if (xf != null) p = Unplaced(xf, p);
            var d = p - at;
            return rot == 0 ? d : new Vec3(d.X * Math.Cos(rot) - d.Y * Math.Sin(rot), d.X * Math.Sin(rot) + d.Y * Math.Cos(rot), d.Z);
        }
        var move = Dir(by);

        Solid body;
        if (bodyRoute)
        {
            if (e.Attrs[BodyKey] is not JsonObject stored || BodyOf(stored) is not { } read) throw new CommandException($"„{e.Name}” has no body to move.");
            body = read;
        }
        else
        {
            var (made, why) = StepBody(e, m, ctx.Services);
            body = made ?? throw new CommandException(why ?? $"„{e.Name}” has no body to move.");
        }

        // The picks on the body as it is now: each corner exact, with the faces meeting there, refused inside a curved face; a chord of
        // a curved edge taken with the whole curve (S4).
        var adj = SubAdjacency.Of(body);
        var record = new JsonArray();
        var points = new List<Vec3>();
        var linePoints = new List<(Vec3 Model, Vec3 Here, Entity Line)>();
        // A face stands for its edges, outline and holes (decision 5314), each edge or curve taken once however many picks name it.
        var edgesTaken = new HashSet<(int, int)>();
        var inCurves = new HashSet<int>();
        void TakeEdge(int va, int vb, bool ofFace)
        {
            if (!edgesTaken.Add(va < vb ? (va, vb) : (vb, va))) return;
            if (adj.Seam(va, vb)) throw new CommandException("That edge lies inside a curved face, between two of its facets: it is not moved alone.");
            if (adj.CurveChain(va, vb) is var (chain, closed))
            {
                if (chain.All(inCurves.Contains)) return;
                inCurves.UnionWith(chain);
                points.AddRange(chain.Select(i => body.Vertices[i]));
                record.Add((JsonNode)new JsonObject
                {
                    ["kind"] = "curve", ["points"] = new JsonArray([.. chain.Select(i => (JsonNode)Features.J(body.Vertices[i]))]), ["closed"] = closed,
                    ["faces"] = Normals(adj.FlatBeside(chain, closed)),
                });
                return;
            }
            // A straight edge from a curve's end bends the curve when moved alone; a face's edge moves with its curve, whole.
            if (!ofFace && (adj.OnCurve(va) || adj.OnCurve(vb))) throw new CommandException("That edge runs from a curved edge's end: moved alone it would bend the curve; pick the curved edge itself.");
            points.Add(body.Vertices[va]);
            points.Add(body.Vertices[vb]);
            record.Add((JsonNode)new JsonObject
            {
                ["kind"] = "edge", ["a"] = Features.J(body.Vertices[va]), ["b"] = Features.J(body.Vertices[vb]),
                ["faces"] = Normals(adj.EdgeFaces(va, vb).Select(f => body.Faces[f].Normal.Normalized())),
            });
        }
        foreach (var p in picks.Where(p => p.Kind != "line"))
        {
            if (p.Kind == "face")
            {
                var fi = FaceOfPick(body, Pt(p.A), Dir(p.B).Normalized());
                if (fi < 0) throw new CommandException($"There is no flat face of „{e.Name}” at {Fmt(p.A)}.");
                if (FaceRefused(adj, fi) is { } why) throw new CommandException(why);
                foreach (var (va, vb) in FaceEdges(body, fi)) TakeEdge(va, vb, true);
            }
            else if (p.Kind == "vertex")
            {
                var v = adj.VertexAt(Pt(p.A), SubReach);
                if (v < 0 && p.Line != null) { linePoints.Add((p.A, Pt(p.A), p.Line)); continue; }
                if (v < 0) throw new CommandException($"There is no corner of „{e.Name}” at {Fmt(p.A)}.");
                if (adj.OnCurve(v)) throw new CommandException("That corner lies on a curved face, whose facets are the chord rule's: it is not moved alone.");
                points.Add(body.Vertices[v]);
                record.Add((JsonNode)new JsonObject { ["kind"] = "vertex", ["point"] = Features.J(body.Vertices[v]), ["faces"] = Normals(adj.Normals(v)) });
            }
            else
            {
                int va = adj.VertexAt(Pt(p.A), SubReach), vb = adj.VertexAt(Pt(p.B), SubReach);
                if (va < 0 || vb < 0 || va == vb || adj.EdgeFaces(va, vb).Count == 0) throw new CommandException($"There is no edge of „{e.Name}” from {Fmt(p.A)} to {Fmt(p.B)}.");
                TakeEdge(va, vb, false);
            }
        }
        var imprint = new JsonArray();
        var chains = new List<IReadOnlyList<Vec3>>();
        var loops = new List<IReadOnlyList<Vec3>>();
        // Points of the lines within the reach (1 mm) of a corner of the body, or of a point of a line already taken, are that one:
        // hips drawn by hand to the box's corners and the ridge's ends meet them exactly, in the move and in the step kept, which finds
        // a corner or a junction again only where the points are the same.
        var seen = new List<Vec3>();
        Vec3 Weld(Vec3 p)
        {
            if (adj.VertexAt(p, SubReach) is var v and >= 0) return body.Vertices[v];
            foreach (var q in seen) if ((q - p).Length <= SubReach) return q;
            seen.Add(p);
            return p;
        }
        foreach (var (_, (pts, plane, _, closed)) in lines)
        {
            var chain = pts.Select(Pt).Select(Weld).ToList();
            (closed ? loops : chains).Add(chain);
            if (!closed) points.AddRange(chain);
            var entry = new JsonObject { ["points"] = new JsonArray([.. chain.Select(q => (JsonNode)Features.J(q))]), ["normal"] = Features.J(Dir(plane.Normal).Normalized()) };
            if (closed) entry["closed"] = true;
            imprint.Add((JsonNode)entry);
        }
        // Points of lines drafted on a face (a ridge's ends): the lines meeting there imprinted, those points alone moved.
        var cut = new List<Entity>();
        foreach (var group in linePoints.GroupBy(x => x.Line.Str("viewId")))
        {
            var view = m.Get(group.Key ?? "") ?? throw new CommandException("The line picked lies on no view.");
            var plane = RefPlanes.Of(view);
            var through = LinesThrough(m, view, [.. group.Select(x => x.Model)]);
            if (through.Count == 0) throw new CommandException($"There is no corner of „{e.Name}” nor a point of a line drawn on it at {Fmt(group.First().Model)}.");
            foreach (var (line, pts) in through)
            {
                if (lines.Any(l => l.Pick.Line!.Id == line.Id)) continue;
                cut.Add(line);
                var chain = pts.Select(Pt).Select(Weld).ToList();
                chains.Add(chain);
                var moves = Enumerable.Range(0, chain.Count).Where(k => group.Any(x => (x.Here - chain[k]).Length <= SubReach)).ToList();
                imprint.Add((JsonNode)new JsonObject
                {
                    ["points"] = new JsonArray([.. chain.Select(q => (JsonNode)Features.J(q))]), ["normal"] = Features.J(Dir(plane.Normal).Normalized()),
                    ["move"] = new JsonArray([.. moves.Select(k => (JsonNode)k)]),
                });
            }
            foreach (var x in group)
                if (!through.Any(t => t.Points.Any(q => (q - x.Model).Length <= SubReach)))
                    throw new CommandException($"There is no corner of „{e.Name}” nor a point of a line drawn on it at {Fmt(x.Model)}.");
            points.AddRange(group.Select(x => Weld(x.Here)));
        }

        // The lines through a ridge's end picked are cut into the body and deleted too: refused when one of them is pinned.
        Pins.Refuse(cut);
        var absorbed = lines.Select(l => l.Pick.Line!.Id).Concat(cut.Select(c => c.Id)).ToList();
        if (bodyRoute)
        {
            var outcome = SubMove.Apply(body, points, move, fold, chains, SubReach, loops);
            if (outcome.Solid is not { } moved) throw MoveRefused(e, outcome.Refused);
            if (!dry)
            {
                var stored = (JsonObject)e.Attrs[BodyKey]!;
                var first = (stored["parts"] as JsonArray)?.OfType<JsonObject>().FirstOrDefault();
                var written = StoredBodies.Write([((string?)first?["name"] ?? e.Name, (string?)first?["color"] ?? "#b9b2a6", moved.Vertices, Measure.Triangles(moved).ToList())],
                    [(string?)first?["material"]]);
                var attrs = e.CloneAttrs();
                attrs[BodyKey] = written;
                ctx.Replace(e.With(attrs: attrs));
                // The body read back is the one moved, at the stored precision: kept, so a big body is not read from its triangles again.
                static double R(double x) => Math.Round(x, 4);
                _bodies.AddOrUpdate(written, new Solid([.. moved.Vertices.Select(v => new Vec3(R(v.X), R(v.Y), R(v.Z)))], moved.Faces, moved.Tag));
                foreach (var id in absorbed) ctx.Remove(id);
            }
            return MoveSubResult(e, "body", null, false, outcome.Folded, absorbed, dry);
        }

        // A move right after a move of the same corners changes that step (ten nudges, one step in the list).
        var last = steps.Count > 0 ? steps[^1] : null;
        var merge = chains.Count == 0 && loops.Count == 0 && last != null && (string?)last["op"] == "moveSub" && !Features.Off(last) && SameCorners(last, points);
        JsonObject step;
        Solid before;
        if (merge)
        {
            step = (JsonObject)last!.DeepClone();
            step["by"] = Features.J((Features.P(last["by"]) ?? Vec3.Zero) + move);
            if (a["fold"] != null) step["fold"] = foldWord;
            var (b0, why) = StepBody(e, m, ctx.Services, steps.Count - 1);
            before = b0 ?? throw new CommandException(why ?? "The solid could not be built.");
            // Moved back to where the step began (up, then down as much): no move is left, so the step goes rather than staying as
            // a "Move 0.00 m" that does nothing.
            if ((Features.P(step["by"]) ?? Vec3.Zero).Length < 1e-9)
            {
                if (!dry) { steps.RemoveAt(steps.Count - 1); WriteFeatures(ctx, e, steps); }
                return MoveSubResult(e, "step", null, true, 0, absorbed, dry);
            }
        }
        else
        {
            step = new JsonObject { ["op"] = "moveSub", ["picks"] = record, ["by"] = Features.J(move) };
            // Only faces picked: the step says so ("Move face"), its picks its faces' edges.
            if (picks.All(p => p.Kind == "face")) step["of"] = picks.Count == 1 ? "face" : "faces";
            if (imprint.Count > 0) step["imprint"] = imprint;
            if (fold == SubMove.Fold.Other) step["fold"] = "other";
            before = body;
        }
        var (done, problem) = SubSteps.Run(before, step);
        if (done?.Solid == null) throw MoveRefused(e, problem ?? done?.Refused);
        if (!dry)
        {
            if (merge) steps[^1] = step; else steps.Add(step);
            WriteFeatures(ctx, e, steps);
            foreach (var id in absorbed) ctx.Remove(id);
        }
        return MoveSubResult(e, "step", merge ? steps.Count - 1 : dry ? steps.Count : steps.Count - 1, merge, done!.Folded, absorbed, dry);
    }

    static JsonObject MoveSubResult(Entity e, string route, int? step, bool merged, int folded, List<string> absorbed, bool dry)
    {
        var o = new JsonObject { ["id"] = e.Id, ["route"] = route, ["folded"] = folded };
        if (step != null) o["step"] = step;
        if (merged) o["merged"] = true;
        if (absorbed.Count > 0) o["absorbed"] = new JsonArray([.. absorbed.Select(x => (JsonNode)x)]);
        if (dry) o["dryRun"] = true;
        return o;
    }

    /// <summary>Whether a move's corners are those the last sub-move left: its picks and lines, each moved by its distance.</summary>
    static bool SameCorners(JsonObject last, List<Vec3> now)
    {
        var by = Features.P(last["by"]) ?? Vec3.Zero;
        var were = SubSteps.KeptPoints(last).Select(p => p + by).ToList();
        static List<Vec3> Distinct(List<Vec3> l)
        {
            var o = new List<Vec3>();
            foreach (var p in l) if (!o.Any(q => (q - p).Length < 1e-6)) o.Add(p);
            return o;
        }
        var (x, y) = (Distinct(were), Distinct(now));
        return x.Count == y.Count && y.All(p => x.Any(q => (q - p).Length < 1e-6));
    }

    static JsonArray Normals(IEnumerable<Vec3> ns) => new([.. ns.Select(n => (JsonNode)Features.J(n))]);

    static string Fmt(Vec3 p) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"({p.X:0.###}, {p.Y:0.###}, {p.Z:0.###})");

    /// <summary>The kernel's reason as a sentence of its own.</summary>
    static string Sentence(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];

    /// <summary>
    /// A move <see cref="SubMove"/> refused (audit P16b): <see cref="Refusal.SelfIntersect"/> when the body would cross or fold over
    /// itself, else <see cref="Refusal.Geometry"/>; the reason as the user message when it holds no coordinates, a general one when it does.
    /// </summary>
    static CommandException MoveRefused(Entity e, string? why)
    {
        var text = Sentence(why ?? "the move could not be made.");
        var code = text.Contains("cross itself", StringComparison.Ordinal) || text.Contains("fold over itself", StringComparison.Ordinal)
            || text.Contains("inside out", StringComparison.Ordinal) ? Refusal.SelfIntersect : Refusal.Geometry;
        return new CommandException(code, text.Any(char.IsDigit) ? Refusal.MoveRefusedMessage : text, text, [e.Id]);
    }

    /// <summary>
    /// <c>studio.subStar {id, picks}</c>: the corners picked (in the model) and every face touching them, as their outlines, holes and
    /// normals, which of them lie on a curved surface, and the planes they lie in (what the inference offers to keep flat); refused
    /// past <see cref="MaxStarFaces"/> faces. <c>refused</c> says why the solid cannot be moved, when it cannot.
    /// </summary>
    static JsonNode? SubStar(IQueryContext q, JsonObject a)
    {
        // catalogue picks: a list of {kind: "vertex", point} | {kind: "edge", a, b} | {kind: "line", draftId} | {kind: "face", point, normal}, in the model
        // catalogue returns: {id, vertices: [[x, y, z]], faces: [{outline, holes, normal, curved, side}], planes: [{point, normal, side}], refused?}
        var m = q.Model;
        var e = m.Get((string?)a["id"] ?? "") ?? throw new CommandException("Which solid: give its id.");
        var solids = q.Geometry(e.Id)?.Parts.Select(x => x.Solid).ToList() ?? [];
        if (solids.Count == 0) throw new CommandException($"„{e.Name}” has no body.");
        var picks = SubPicks(m, a);
        var points = new List<Vec3>();
        foreach (var p in picks)
        {
            if (p.Kind == "line") points.AddRange(LineInModel(m, p.Line!).Points);
            else if (p.Kind == "face") continue;
            else { points.Add(p.A); if (p.Kind == "edge") points.Add(p.B); }
        }
        var near = points.Count > 0 ? points[0] : picks[0].A;
        // The solid the first pick lies on; its corners at the picks, the faces touching them (a line's: the face it lies on and
        // those its ends lie on the edges of).
        var solid = picks[0].Kind == "face"
            ? solids.FirstOrDefault(s => FaceOfPick(s, picks[0].A, picks[0].B) >= 0) ?? solids[0]
            : solids.OrderBy(s => s.Vertices.Length == 0 ? double.MaxValue : s.Vertices.Min(v => Vec3.DistanceSquared(v, near))).First();
        var adj = SubAdjacency.Of(solid);
        // A face stands for its boundary's corners (decision 5314); a facet of a curved face is refused in the kernel's words.
        foreach (var p in picks.Where(p => p.Kind == "face"))
        {
            var fi = FaceOfPick(solid, p.A, p.B);
            if (fi < 0) return new JsonObject { ["id"] = e.Id, ["vertices"] = new JsonArray(), ["faces"] = new JsonArray(), ["planes"] = new JsonArray(), ["refused"] = MoveSubRefused(e) ?? $"There is no flat face of „{e.Name}” at {Fmt(p.A)}." };
            if (FaceRefused(adj, fi) is { } why) return new JsonObject { ["id"] = e.Id, ["vertices"] = new JsonArray(), ["faces"] = new JsonArray(), ["planes"] = new JsonArray(), ["refused"] = MoveSubRefused(e) ?? why };
            foreach (var loop in solid.Faces[fi].Holes.Prepend(solid.Faces[fi].Outer))
                points.AddRange(loop.Select(i => solid.Vertices[i]).Where(q => !points.Any(x => (x - q).Length < 1e-9)));
        }
        // A chord of a curved edge stands for the whole curve (S4): its corners all move.
        foreach (var p in picks.Where(p => p.Kind == "edge"))
            if (adj.VertexAt(p.A, SubReach) is var va and >= 0 && adj.VertexAt(p.B, SubReach) is var vb and >= 0 && adj.CurveChain(va, vb) is var (chain, _))
                points.AddRange(chain.Select(i => solid.Vertices[i]).Where(q => !points.Any(x => (x - q).Length < 1e-9)));
        var corners = new HashSet<int>();
        var faces = new SortedSet<int>();
        foreach (var p in points)
        {
            var v = adj.VertexAt(p, SubReach);
            if (v >= 0) { corners.Add(v); faces.UnionWith(adj.FacesAt(v)); continue; }
            for (var fi = 0; fi < solid.Faces.Length; fi++)
                if (OnFaceOf(solid, fi, p)) faces.Add(fi);
        }
        if (faces.Count > MaxStarFaces) throw new CommandException($"The move touches {faces.Count} faces, more than {MaxStarFaces}: pick a corner fewer faces meet at.");
        static JsonArray Pts(IEnumerable<Vec3> l) => new([.. l.Select(x => (JsonNode)Features.J(x))]);
        var faceList = new JsonArray();
        var planes = new JsonArray();
        foreach (var fi in faces)
        {
            var f = solid.Faces[fi];
            var n = f.Normal.Normalized();
            faceList.Add((JsonNode)new JsonObject
            {
                ["outline"] = Pts(f.Outer.Select(i => solid.Vertices[i])),
                ["holes"] = new JsonArray([.. f.Holes.Select(h => (JsonNode)Pts(h.Select(i => solid.Vertices[i])))]),
                ["normal"] = Features.J(n), ["curved"] = adj.Curved(fi), ["side"] = SideOf(n),
            });
            if (!adj.Curved(fi)) planes.Add((JsonNode)new JsonObject { ["point"] = Features.J(solid.Vertices[f.Outer[0]]), ["normal"] = Features.J(n), ["side"] = SideOf(n) });
        }
        return new JsonObject
        {
            ["id"] = e.Id,
            ["vertices"] = Pts(points),
            ["faces"] = faceList,
            ["planes"] = planes,
            ["refused"] = MoveSubRefused(e) ?? (Pins.Is(e) ? Pins.Message(e) : null),
        };
    }

    /// <summary>Whether a point lies on a face's plane, within its outline (a line's end on its edge counts).</summary>
    /// <summary>Whether points lie in the plane of a face of the body facing along the normal (either way), within its corners' box.</summary>
    static bool LiesOnFace(Solid s, IReadOnlyList<Vec3> points, Vec3 normal)
    {
        foreach (var f in s.Faces)
        {
            var n = f.Normal.Normalized();
            if (Math.Abs(Vec3.Dot(n, normal)) < 0.999) continue;
            var o = s.Vertices[f.Outer[0]];
            if (points.Any(p => Math.Abs(Vec3.Dot(p - o, n)) > SubReach)) continue;
            var corners = f.Outer.Select(i => s.Vertices[i]).ToList();
            Vec3 lo = new(corners.Min(c => c.X), corners.Min(c => c.Y), corners.Min(c => c.Z)), hi = new(corners.Max(c => c.X), corners.Max(c => c.Y), corners.Max(c => c.Z));
            if (points.All(p => p.X >= lo.X - SubReach && p.X <= hi.X + SubReach && p.Y >= lo.Y - SubReach && p.Y <= hi.Y + SubReach && p.Z >= lo.Z - SubReach && p.Z <= hi.Z + SubReach))
                return true;
        }
        return false;
    }

    static bool OnFaceOf(Solid s, int fi, Vec3 p)
    {
        var f = s.Faces[fi];
        var n = f.Normal.Normalized();
        if (Math.Abs(Vec3.Dot(p - s.Vertices[f.Outer[0]], n)) > SubReach) return false;
        return BrepPick.Inside(new BrepFace([.. f.Outer.Select(i => s.Vertices[i])], [.. f.Holes.Select(h => (IReadOnlyList<Vec3>)[.. h.Select(i => s.Vertices[i])])], n), p);
    }
}

/// <summary>
/// A solid's corners and the faces round them, for picks: the corner nearest a point, the faces meeting at a corner or along an edge,
/// and whether a corner or an edge lies inside a curved face (decision 4432: its facets are the chord rule's, never moved alone),
/// known from the faces meeting under the crease angle (<see cref="Tessellator.CreaseDeg"/>) or, when the solid has one, from its
/// exact body. Kept per solid while the solid lives.
/// </summary>
internal sealed class SubAdjacency
{
    static readonly ConditionalWeakTable<Solid, SubAdjacency> _known = [];

    readonly Solid _s;
    readonly List<int>[] _faces;
    readonly Dictionary<(int, int), List<int>> _edges = [];
    readonly bool[] _curved;

    /// <summary>Faces lying on one curved surface of the exact body (indices of a surface per face; -1 for none or a plane).</summary>
    int[]? _surface;

    public static SubAdjacency Of(Solid s) => _known.GetValue(s, x => new SubAdjacency(x));

    SubAdjacency(Solid s)
    {
        _s = s;
        _faces = new List<int>[s.Vertices.Length];
        for (var i = 0; i < _faces.Length; i++) _faces[i] = [];
        for (var fi = 0; fi < s.Faces.Length; fi++)
            foreach (var loop in s.Faces[fi].Holes.Prepend(s.Faces[fi].Outer))
                for (var k = 0; k < loop.Length; k++)
                {
                    var (a, b) = (loop[k], loop[(k + 1) % loop.Length]);
                    if (!_faces[a].Contains(fi)) _faces[a].Add(fi);
                    var key = a < b ? (a, b) : (b, a);
                    if (!_edges.TryGetValue(key, out var l)) _edges[key] = l = [];
                    if (!l.Contains(fi)) l.Add(fi);
                }
        _curved = new bool[s.Faces.Length];
        foreach (var l in _edges.Values)
            if (l.Count == 2 && SmoothBetween(l[0], l[1])) _curved[l[0]] = _curved[l[1]] = true;
    }

    /// <summary>The surfaces of an exact body faces lie on: from then on a seam between two faces on one curved surface is inside it.</summary>
    public SubAdjacency WithExact(ExactBody? exact, double tolerance)
    {
        if (exact == null || _surface != null) return this;
        var curvedSurfaces = exact.Faces.Select(f => f.Surface).Where(x => x is not PlaneSurface).ToList();
        _surface = new int[_s.Faces.Length];
        for (var fi = 0; fi < _s.Faces.Length; fi++)
        {
            var f = _s.Faces[fi];
            var c = f.Outer.Aggregate(Vec3.Zero, (acc, i) => acc + _s.Vertices[i]) * (1.0 / f.Outer.Length);
            var n = f.Normal.Normalized();
            _surface[fi] = curvedSurfaces.FindIndex(x => x.Distance(c) <= tolerance && Math.Abs(Vec3.Dot(x.NormalAt(c), n)) > 0.9);
        }
        foreach (var l in _edges.Values)
            if (l.Count == 2 && _surface[l[0]] >= 0 && _surface[l[0]] == _surface[l[1]]) _curved[l[0]] = _curved[l[1]] = true;
        return this;
    }

    bool SmoothBetween(int f1, int f2)
    {
        var cos = Math.Clamp(Vec3.Dot(_s.Faces[f1].Normal.Normalized(), _s.Faces[f2].Normal.Normalized()), -1, 1);
        var deg = Math.Acos(cos) * 180 / Math.PI;
        return deg > 1e-4 && deg < Tessellator.CreaseDeg;
    }

    /// <summary>The corner nearest a point within <paramref name="reach"/>, or -1: one pass over the corners.</summary>
    public int VertexAt(Vec3 p, double reach)
    {
        var best = -1;
        var bestD = reach * reach;
        for (var i = 0; i < _s.Vertices.Length; i++)
        {
            var d = Vec3.DistanceSquared(_s.Vertices[i], p);
            if (d <= bestD && _faces[i].Count > 0) { bestD = d; best = i; }
        }
        return best;
    }

    public IReadOnlyList<int> FacesAt(int v) => _faces[v];

    /// <summary>The outward normals of the faces meeting at a corner, one for each way they face.</summary>
    public List<Vec3> Normals(int v)
    {
        var o = new List<Vec3>();
        foreach (var fi in _faces[v])
        {
            var n = _s.Faces[fi].Normal.Normalized();
            if (!o.Any(x => Vec3.Dot(x, n) > 1 - 1e-9)) o.Add(n);
        }
        return o;
    }

    public IReadOnlyList<int> EdgeFaces(int a, int b) => _edges.TryGetValue(a < b ? (a, b) : (b, a), out var l) ? l : [];

    /// <summary>Whether a face lies on a curved surface (a seam of it meets a neighbour on the same surface).</summary>
    public bool Curved(int fi) => _curved[fi];

    /// <summary>Whether an edge lies inside a curved face: between two facets of one surface.</summary>
    public bool Seam(int a, int b)
    {
        var l = EdgeFaces(a, b);
        if (l.Count != 2) return false;
        if (_surface != null && _surface[l[0]] >= 0 && _surface[l[0]] == _surface[l[1]]) return true;
        return SmoothBetween(l[0], l[1]);
    }

    /// <summary>The corners an edge joins to a corner, each once.</summary>
    public List<int> Neighbours(int v)
    {
        var o = new List<int>();
        foreach (var fi in _faces[v])
            foreach (var loop in _s.Faces[fi].Holes.Prepend(_s.Faces[fi].Outer))
                for (var k = 0; k < loop.Length; k++)
                {
                    if (loop[k] != v) continue;
                    foreach (var w in new[] { loop[(k + 1) % loop.Length], loop[(k - 1 + loop.Length) % loop.Length] })
                        if (w != v && !o.Contains(w)) o.Add(w);
                }
        return o;
    }

    /// <summary>
    /// The curved edge a chord belongs to (decision 4432: a curve is moved whole, its pieces staying the chord rule's): the run of edges
    /// that are no seam, both their ends on a curved face, walked both ways from the chord, keeping to a face beside the edge before
    /// where the run branches; null when the chord is not of a curve (an end off every curved face, or a seam itself).
    /// </summary>
    public (List<int> Chain, bool Closed)? CurveChain(int a, int b)
    {
        bool Piece(int x, int y) => EdgeFaces(x, y).Count > 0 && !Seam(x, y) && OnCurve(x) && OnCurve(y);
        if (!Piece(a, b)) return null;
        int Next(int prev, int at)
        {
            var was = EdgeFaces(prev, at);
            var ways = Neighbours(at).Where(w => w != prev && Piece(at, w)).ToList();
            var along = ways.Where(w => EdgeFaces(at, w).Any(was.Contains)).ToList();
            return along.Count == 1 ? along[0] : ways.Count == 1 ? ways[0] : -1;
        }
        var chain = new List<int> { a, b };
        for (int prev = a, at = b; ;)
        {
            var w = Next(prev, at);
            if (w == a) return (chain, true);
            if (w < 0 || chain.Contains(w)) break;
            chain.Add(w);
            (prev, at) = (at, w);
        }
        for (int prev = b, at = a; ;)
        {
            var w = Next(prev, at);
            if (w < 0 || chain.Contains(w)) break;
            chain.Insert(0, w);
            (prev, at) = (at, w);
        }
        return (chain, false);
    }

    /// <summary>The outward normals of the flat faces beside a curved edge (a cylinder's top beside its rim), one for each way they face.</summary>
    public List<Vec3> FlatBeside(List<int> chain, bool closed)
    {
        var o = new List<Vec3>();
        for (var k = 0; k + (closed ? 0 : 1) < chain.Count; k++)
            foreach (var fi in EdgeFaces(chain[k], chain[(k + 1) % chain.Count]))
            {
                if (_curved[fi]) continue;
                var n = _s.Faces[fi].Normal.Normalized();
                if (!o.Any(x => Vec3.Dot(x, n) > 1 - 1e-9)) o.Add(n);
            }
        return o;
    }

    /// <summary>Whether a corner lies on a curved face: a seam of one runs from it.</summary>
    public bool OnCurve(int v)
    {
        foreach (var fi in _faces[v])
            foreach (var loop in _s.Faces[fi].Holes.Prepend(_s.Faces[fi].Outer))
                for (var k = 0; k < loop.Length; k++)
                    if (loop[k] == v && (Seam(v, loop[(k + 1) % loop.Length]) || Seam(v, loop[(k - 1 + loop.Length) % loop.Length]))) return true;
        return false;
    }
}

/// <summary>
/// The <c>moveSub</c> step (docs/plan-studio-move-edges.md §4.2, §4.5): <c>{op: "moveSub", picks: [{kind: "vertex", point, faces} |
/// {kind: "edge", a, b, faces}], imprint?: [{points, normal}], by, fold?}</c>. On every rebuild each pick is found again on the body
/// as built now, as a sweep's <c>pathRef</c> is: a corner where faces facing the kept ways meet, nearest the point kept; an edge along
/// the same direction between faces facing the same ways; a line by the face facing its normal, its points projected onto it along
/// that normal (its ends carried to the face's edge when the face grew or shrank). Then the line is imprinted, the corners moved
/// (<see cref="SubMove.Apply"/>), the faces folded where they cannot stay flat. A pick not found is a Problem naming it, and the
/// step is passed over: never applied to a corner of a guess.
/// </summary>
internal static class SubSteps
{
    public static string Label(JsonObject f)
    {
        var by = Features.P(f["by"]) ?? Vec3.Zero;
        var d = by.Length;
        var arrow = d > 1e-12 && by.Z / d > 0.999 ? " ↑" : d > 1e-12 && by.Z / d < -0.999 ? " ↓" : "";
        var picks = (f["picks"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        var imprint = (f["imprint"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        // How many of each: corners (a ridge's ends among them), edges, curved edges, lines.
        var vertices = picks.Count(p => (string?)p["kind"] is "vertex" or null)
            + imprint.Where(l => l["move"] is JsonArray).SelectMany(l => MovedOf(l)).Distinct(new Near()).Count();
        var edges = picks.Count(p => (string?)p["kind"] == "edge");
        var curves = picks.Count(p => (string?)p["kind"] == "curve");
        var lines = imprint.Count(l => l["move"] is not JsonArray);
        var kinds = new[] { vertices, edges, curves, lines }.Count(n => n > 0);
        var total = vertices + edges + curves + lines;
        var what = (string?)f["of"] is "face" ? "face" : (string?)f["of"] is "faces" ? "faces"
            : kinds > 1 ? $"{total} picks"
            : vertices > 0 ? vertices == 1 ? "vertex" : $"{vertices} vertices"
            : edges > 0 ? edges == 1 ? "edge" : $"{edges} edges"
            : curves > 0 ? curves == 1 ? "curved edge" : $"{curves} curved edges"
            : lines == 1 ? "line" : $"{lines} lines";
        return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Move {what} {d:0.00} m{arrow}");
    }

    sealed class Near : IEqualityComparer<Vec3>
    {
        public bool Equals(Vec3 a, Vec3 b) => (a - b).Length < 1e-6;
        public int GetHashCode(Vec3 p) => 0;
    }

    /// <summary>The points of a line kept that the step moves: those <c>move</c> names (a ridge's ends), else every one.</summary>
    static List<Vec3> MovedOf(JsonObject line)
    {
        var pts = (line["points"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>().ToList();
        if (line["move"] is not JsonArray move) return pts;
        return [.. move.Select(k => Json.Number(k) is { } x && x >= 0 && x < pts.Count ? (Vec3?)pts[(int)x] : null).OfType<Vec3>()];
    }

    /// <summary>The points a step keeps of what it moves: its corners, its edges' ends, its curves' points, its lines' points moved.</summary>
    public static List<Vec3> KeptPoints(JsonObject f)
    {
        var o = new List<Vec3>();
        foreach (var p in (f["picks"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            foreach (var key in new[] { "point", "a", "b" })
                if (Features.P(p[key]) is { } q) o.Add(q);
            o.AddRange((p["points"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>());
        }
        foreach (var l in (f["imprint"] as JsonArray)?.OfType<JsonObject>() ?? [])
            o.AddRange(MovedOf(l));
        return o;
    }

    public static (Solid? Solid, string? Problem) Apply(Solid cur, JsonObject f)
    {
        var (o, why) = Run(cur, f);
        return o?.Solid != null ? (o.Solid, null) : (null, why ?? o?.Refused ?? "the move could not be made.");
    }

    /// <summary>The step on a body: its picks found again, then the move; null and why when a pick is not found.</summary>
    public static (SubMove.Outcome? Outcome, string? Problem) Run(Solid cur, JsonObject f)
    {
        var by = Features.P(f["by"]) ?? Vec3.Zero;
        var fold = (string?)f["fold"] == "other" ? SubMove.Fold.Other : SubMove.Fold.Auto;
        var adj = SubAdjacency.Of(cur);
        var points = new List<Vec3>();
        foreach (var p in (f["picks"] as JsonArray)?.OfType<JsonObject>() ?? [])
        {
            var faces = (p["faces"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>().Select(n => n.Normalized()).ToList();
            if ((string?)p["kind"] == "curve")
            {
                var keptCurve = (p["points"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>().ToList();
                if (Curve(cur, adj, keptCurve, Flag(p["closed"]), faces) is not { } curve)
                    return (null, $"its curved edge from {Fmt(keptCurve.FirstOrDefault())} is not found: a face beside it turned or is gone.");
                points.AddRange(curve);
            }
            else if ((string?)p["kind"] == "edge")
            {
                if (Features.P(p["a"]) is not { } a || Features.P(p["b"]) is not { } b) return (null, "its edge is not given.");
                if (StudioModule.FindAgain([cur], a, b, faces) is not { } edge) return (null, $"its edge from {Fmt(a)} to {Fmt(b)} is not found: a face beside it turned or is gone.");
                points.Add(edge.A);
                points.Add(edge.B);
            }
            else
            {
                if (Features.P(p["point"]) is not { } at) return (null, "its corner is not given.");
                if (Corner(cur, adj, at, faces) is not { } v) return (null, $"its corner at {Fmt(at)} is not found: a face meeting there turned or is gone.");
                points.Add(cur.Vertices[v]);
            }
        }
        var kept = (f["imprint"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        var chains = new List<IReadOnlyList<Vec3>>();
        var loops = new List<IReadOnlyList<Vec3>>();
        for (var li = 0; li < kept.Count; li++)
        {
            var l = kept[li];
            var pts = (l["points"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>().ToList();
            if (pts.Count < 2 || Features.P(l["normal"]) is not { } n0 || n0.Length < 1e-9) return (null, "its line is not given.");
            var closed = Flag(l["closed"]);
            // An end where another line of the step meets it (a hip at the ridge) stays where it is; others are carried to the face's edge.
            var others = kept.Where((_, k) => k != li).SelectMany(x => (x["points"] as JsonArray ?? []).Select(Features.P).OfType<Vec3>()).ToList();
            bool Junction(Vec3 p) => others.Any(q => (q - p).Length < 1e-6);
            if (OnFace(cur, pts, n0.Normalized(), closed ? (false, false) : (!Junction(pts[0]), !Junction(pts[^1]))) is not { } chain)
                return (null, $"the face its line from {Fmt(pts[0])} to {Fmt(pts[^1])} lay on is not found: it turned or is gone.");
            if (closed) { loops.Add(chain); continue; }
            chains.Add(chain);
            if (l["move"] is JsonArray move)
            {
                foreach (var k in move.Select(Json.Number).OfType<double>())
                    if (k >= 0 && k < chain.Count) points.Add(chain[(int)k]);
            }
            else points.AddRange(chain);
        }
        if (points.Count == 0 && loops.Count == 0) return (null, "nothing is picked to move.");
        return (SubMove.Apply(cur, points, by, fold, chains, 1e-6, loops), null);
    }

    static bool Flag(JsonNode? n) => n is JsonValue v && v.TryGetValue<bool>(out var b) && b;

    /// <summary>
    /// A curved edge kept found again: its corners on the faces facing the ways kept (the flat faces beside it), the one nearest its
    /// first point taken with its neighbour nearest the second, the curve walked from them; null when none is there or it is not the
    /// same kind of curve (closed or open) nor near where it was.
    /// </summary>
    static List<Vec3>? Curve(Solid s, SubAdjacency adj, List<Vec3> pts, bool closed, List<Vec3> faces)
    {
        if (pts.Count < 2) return null;
        int? start = null;
        var bestD = double.MaxValue;
        for (var i = 0; i < s.Vertices.Length; i++)
        {
            var d = Vec3.DistanceSquared(s.Vertices[i], pts[0]);
            if (d >= bestD || !adj.OnCurve(i)) continue;
            var got = adj.FacesAt(i);
            if (got.Count == 0 || !faces.All(n => got.Any(fi => Vec3.Dot(s.Faces[fi].Normal.Normalized(), n) > 0.9999))) continue;
            bestD = d;
            start = i;
        }
        if (start is not { } a) return null;
        var next = adj.Neighbours(a).Where(w => adj.CurveChain(a, w) != null).OrderBy(w => Vec3.DistanceSquared(s.Vertices[w], pts[1])).Cast<int?>().FirstOrDefault();
        if (next is not { } b || adj.CurveChain(a, b) is not var (chain, isClosed) || isClosed != closed) return null;
        // Near where it was: its middle within half its size of the middle kept.
        Vec3 Mid(IEnumerable<Vec3> l) { var arr = l.ToList(); return arr.Aggregate(Vec3.Zero, (x, y) => x + y) * (1.0 / arr.Count); }
        var size = Math.Sqrt(pts.Max(p => pts.Max(q => Vec3.DistanceSquared(p, q))));
        var found = chain.Select(i => s.Vertices[i]).ToList();
        return (Mid(found) - Mid(pts)).Length <= 0.5 * size + 1e-6 ? found : null;
    }

    /// <summary>The corner where faces facing the ways kept meet (each within about 0.8°), nearest the point kept; null when none.</summary>
    static int? Corner(Solid s, SubAdjacency adj, Vec3 at, List<Vec3> faces)
    {
        int? best = null;
        var bestD = double.MaxValue;
        for (var i = 0; i < s.Vertices.Length; i++)
        {
            var d = Vec3.DistanceSquared(s.Vertices[i], at);
            if (d >= bestD) continue;
            var got = adj.FacesAt(i);
            if (got.Count == 0) continue;
            if (!faces.All(n => got.Any(fi => Vec3.Dot(s.Faces[fi].Normal.Normalized(), n) > 0.9999))) continue;
            bestD = d;
            best = i;
        }
        return best;
    }

    /// <summary>
    /// A line kept found again on the body: the face facing its normal whose plane lies nearest its middle and whose outline holds it,
    /// the line's points projected onto that plane along the normal; an end that no longer meets the face's edge is carried along the
    /// line's own direction to it.
    /// </summary>
    static List<Vec3>? OnFace(Solid s, List<Vec3> pts, Vec3 n, (bool First, bool Last) toEdge)
    {
        var mid = (pts[0] + pts[^1]) * 0.5;
        if (pts.Count > 2) mid = pts[pts.Count / 2];
        BrepFace? best = null;
        var score = double.MaxValue;
        foreach (var f in BrepPick.Faces(s))
        {
            if (Vec3.Dot(f.Normal, n) < 0.9999) continue;
            var off = Math.Abs(Vec3.Dot(mid - f.Outer[0], f.Normal));
            if (off >= score) continue;
            var on = mid - f.Normal * Vec3.Dot(mid - f.Outer[0], f.Normal);
            if (!BrepPick.Inside(f, on)) continue;
            score = off;
            best = f;
        }
        if (best == null) return null;
        var o = best.Outer[0];
        var fn = best.Normal;
        var chain = pts.Select(p => p - fn * Vec3.Dot(p - o, fn)).ToList();
        if (toEdge.First) chain[0] = ToEdge(best, chain[0], chain[1]);
        if (toEdge.Last) chain[^1] = ToEdge(best, chain[^1], chain[^2]);
        return chain;
    }

    /// <summary>An end of a line on a face carried to the face's outline along the line (from <paramref name="inner"/> through it), unless it is on it already.</summary>
    static Vec3 ToEdge(BrepFace f, Vec3 end, Vec3 inner)
    {
        var segs = Enumerable.Range(0, f.Outer.Count).Select(i => (A: f.Outer[i], B: f.Outer[(i + 1) % f.Outer.Count])).ToList();
        if (segs.Any(x => BrepPick.SegDistance(x.A, x.B, end) <= 1e-6)) return end;
        var dir = end - inner;
        if (dir.Length < 1e-12) return end;
        dir = dir.Normalized();
        var (u, v) = VecMath.PlaneBasis(f.Normal);
        Vec2 L(Vec3 p) => VecMath.Project(p, u, v);
        var (p0, d2) = (L(inner), new Vec2(Vec3.Dot(dir, u), Vec3.Dot(dir, v)));
        var bestT = double.MaxValue;
        foreach (var (a, b) in segs)
        {
            var (a2, b2) = (L(a), L(b));
            var e = b2 - a2;
            var den = Vec2.Cross(d2, e);
            if (Math.Abs(den) < 1e-12) continue;
            var t = Vec2.Cross(a2 - p0, e) / den;
            var s = Vec2.Cross(a2 - p0, d2) / den;
            if (t > 1e-9 && s >= -1e-9 && s <= 1 + 1e-9 && t < bestT) bestT = t;
        }
        return bestT < double.MaxValue ? inner + dir * bestT : end;
    }

    static string Fmt(Vec3 p) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"({p.X:0.###}, {p.Y:0.###}, {p.Z:0.###})");
}
