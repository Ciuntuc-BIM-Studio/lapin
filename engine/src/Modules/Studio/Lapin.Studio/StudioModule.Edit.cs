using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Drafting.Cad;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

public sealed partial class StudioModule
{
    static void RegisterEdits(IModuleRegistry r)
    {
        // The face of an element under a pick in 3D, as its body is built now: what Studio's face tools light up and work on.
        r.Query("studio.faceAt", (q, a) =>
            Pick(q, a) is var (_, solids, p, n) && BrepPick.Face(solids, p, n) is { } f ? FaceJson(q.Model, f, p) : null);

        r.Command("pushPull", "Push/pull", PushPull);
        r.Command("extrudeNew", "Extrude a new solid", ExtrudeNew);
        r.Query("regionAt", (q, a) => RegionAt(q.Model, a));
        // Several regions at once (docs/plan-sketch-regions-parts.md, stage R1).
        r.Command("extrudeRegions", "Extrude regions", ExtrudeRegions);
        r.Query("regionsIn", RegionsIn);
        r.Command("setPush", "Push/pull distance", SetPush);
        r.Command("addFeature", "Add a step", AddFeature);
        r.Command("updateFeature", "Change a step", UpdateFeature);
        r.Command("removeFeature", "Remove a step", (ctx, a) =>
        {
            var (e, list, i) = Step(ctx.Model, a);
            list.RemoveAt(i);
            WriteFeatures(ctx, e, list);
            return null;
        });
        r.Command("moveFeature", "Move a step", (ctx, a) =>
        {
            var (e, list, i) = Step(ctx.Model, a);
            var to = (int)(Json.Number(a["to"]) ?? i);
            if (to < 0 || to >= list.Count) throw new CommandException("There is no place there in the list.");
            var f = list[i];
            list.RemoveAt(i);
            list.Insert(to, f);
            WriteFeatures(ctx, e, list);
            return null;
        });
        r.Command("split", "Split", Split);

        // What an extrusion runs up to: {id, upTo: {id, point, normal}} (a face of another element), or none (its depth again).
        r.Command("setUpTo", "Extrude up to", (ctx, a) =>
        {
            var e = Solid(ctx.Model, (string?)a["id"]);
            if (e.Str("operation") != "extrude") throw new CommandException("Only an extrusion runs up to a face.");
            var attrs = e.CloneAttrs();
            if (a["upTo"] is JsonObject upTo) attrs["upTo"] = UpTo(ctx, upTo); else attrs.Remove("upTo");
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });

        // Where a primitive, a body or a SubD solid stands: {id, at: [x, y, z]} (the middle of its base), {rotation} (°).
        r.Command("place", "Place", (ctx, a) =>
        {
            var e = Solid(ctx.Model, (string?)a["id"]);
            if (e.Str("operation") is not ("primitive" or "body" or SubDOperation)) throw new CommandException("A solid drawn from a sketch moves with its sketch.");
            var attrs = e.CloneAttrs();
            if (Features.P(a["at"]) is { } at) attrs["at"] = Features.J(at);
            else if (a["at"] is JsonArray { Count: 2 } xy && Features.P(e.Attrs["at"]) is { } was) attrs["at"] = Features.J(new Vec3(Json.Number(xy[0]) ?? was.X, Json.Number(xy[1]) ?? was.Y, was.Z));
            if (Json.Number(a["rotation"]) is { } rot) attrs["rotation"] = rot;
            ctx.Replace(e.With(attrs: attrs));
            return null;
        });
        r.Command("fromElement", "Make a Studio solid", FromElement);
    }

    /// <summary>A face as the 3D view lights it: its outline, or the region of it round the pick when sketched lines split it.</summary>
    static JsonNode FaceJson(IModelView m, BrepFace f, Vec3 p)
    {
        var o = f.ToJson().AsObject();
        if (RegionOnFace(m, f, p) is { } region)
        {
            static JsonArray Pts(IEnumerable<Vec3> l) => new(l.Select(q => (JsonNode)new JsonArray(q.X, q.Y, q.Z)).ToArray());
            o["outline"] = Pts(region.Outline);
            o["holes"] = new JsonArray(region.Holes.Select(h => (JsonNode)Pts(h)).ToArray());
            o["region"] = true;
        }
        return o;
    }

    /// <summary>An element's built body and a pick on it: {id, point, normal}.</summary>
    static (Entity E, List<Solid> Solids, Vec3 Point, Vec3 Normal)? Pick(IQueryContext q, JsonObject a)
    {
        if (q.Model.Get((string?)a["id"] ?? "") is not { } e || Features.P(a["point"]) is not { } p || Features.P(a["normal"]) is not { } n || n.Length < 1e-9) return null;
        var solids = q.Geometry(e.Id)?.Parts.Select(x => x.Solid).ToList() ?? [];
        return solids.Count == 0 ? null : (e, solids, p, n.Normalized());
    }

    static (Entity E, List<Solid> Solids, Vec3 Point, Vec3 Normal) RequirePick(ICommandContext ctx, JsonObject a, string what) =>
        Pick(ctx.Query, a) ?? throw new CommandException($"Pick {what} on an element in 3D.");

    // ------------------------------------------------------------ push/pull

    /// <summary>
    /// A face pushed or pulled by a distance (<c>{id, point, normal, distance}</c>; positive: out, adding): an
    /// extrusion's end changes its depth, its side moves the sketch's edge under it; any other Studio solid takes
    /// it as a step; another element gets a solid on the face (pulled: a solid of its own, in the face's material)
    /// or a cut into it (pushed: a void it is less, as live as any boolean).
    /// </summary>
    static JsonNode? PushPull(ICommandContext ctx, JsonObject a)
    {
        var d = Json.Number(a["distance"]) ?? throw new CommandException("How far: type a distance (negative pushes in).");
        if (Math.Abs(d) < 1e-6) throw new CommandException("Push or pull by more than nothing.");
        var (e, solids, p, n) = RequirePick(ctx, a, "a face");
        // A pinned Studio solid's faces are not pushed or pulled (decision 5359), as its grips are hidden; another element pinned
        // still takes a solid or a cut of its own on its face, which leaves the element where it is.
        if (e.Str("operation") != null) Pins.Refuse([e]);
        var face = BrepPick.Face(solids, p, n) ?? throw new CommandException("There is no flat face there.");
        // A pocket's floor or side (a shape drawn on the face and cut in): the cut is pushed or pulled, seen from inside.
        if (CutFaceAt(ctx, e, p, n) is var (cut, inside)) { Pins.Refuse([cut]); return PushStudio(ctx, cut, inside, p, -d); }
        // A face split by lines sketched on it (decision 375): the region round the pick, as a shape drawn on the face.
        if (RegionOnFace(ctx.Model, face, p) is { } region)
        {
            // Round the face's own holes (an opening), not sketched: a prism of the region with its holes, as any face pushed.
            if (region.FaceHoles) return PushRegionPrism(ctx, e, face, region, d);
            var args = new JsonObject { ["id"] = e.Id, ["point"] = a["point"]?.DeepClone(), ["normal"] = a["normal"]?.DeepClone(), ["distance"] = d,
                ["outline"] = new JsonArray(region.Outline.Select(q => (JsonNode)Features.J(q)).ToArray()) };
            var r = OnFace(ctx, args)!.AsObject();
            r["region"] = true;
            // Its outline tied to the plane's constrained sketch where its corners stand on it.
            SketchConstraints.TieRegion(ctx, (string?)r["planeId"], (string?)r["sketchId"]);
            return r;
        }
        if (e.Str("operation") != null) return PushStudio(ctx, e, face, p, d);
        // Another element: a solid on its face, or a cut into it.
        var storey = Spatial.StoreyOf(ctx.Model, e.Id) ?? throw new CommandException($"„{e.Name}” is not an element.");
        var part = ctx.Query.Geometry(e.Id)?.Parts.FirstOrDefault(x => BrepPick.Face([x.Solid], p, n) != null);
        var attrs = new JsonObject
        {
            ["operation"] = "prism", ["depth"] = d, ["normal"] = Features.J(face.Normal), ["host"] = e.Id,
            ["outline"] = new JsonArray(face.Outer.Select(q => (JsonNode)Features.J(q)).ToArray()),
            ["holes"] = new JsonArray(face.Holes.Select(h => (JsonNode)new JsonArray(h.Select(q => (JsonNode)Features.J(q)).ToArray())).ToArray()),
        };
        if (part?.Material is { } mat) attrs["material"] = mat;
        if (d < 0) attrs["void"] = true;
        var name = d > 0 ? $"Pulled from {e.Name}" : $"Pushed into {e.Name}";
        var prism = new Entity(ctx.NewId(), IfcClass.BuildingElementProxy, name, attrs);
        ctx.Add(prism);
        Spatial.Contain(ctx, storey.Id, prism.Id);
        if (d < 0) ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, e.Id, [prism.Id], new JsonObject { ["interferenceType"] = "Subtract", ["name"] = "Lapin push" }));
        return new JsonObject { ["how"] = d > 0 ? "solid" : "cut", ["id"] = prism.Id };
    }

    /// <summary>A Studio solid's face pushed or pulled: an extrusion's end or side parametrically, a pushed face's depth, else a step.</summary>
    static JsonNode PushStudio(ICommandContext ctx, Entity e, BrepFace face, Vec3 p, double d)
    {
        var op = e.Str("operation")!;
        // A prism or an extrusion turned, moved or mirrored by its steps (the 3D view's gizmo, Rotate 3D: a region tilted 30°
        // about X or Y, forum topic 597): the face is taken back to where the sketch made it, so its own numbers change and the
        // turn stays a step after them. A turn among other steps (a fillet before it): a step of its own, at the face picked.
        var (moved, back) = op is "prism" or "extrude" ? RigidSteps(e) : (false, null);
        var own = back is { } b ? b(face) : face;
        if (!moved || back != null)
        {
            // A prism (an extruded region, a pushed or pulled face): its ends change its depth, a side moves its outline's
            // edge under it, as the preview shows (forum topic 597: a side face pulled used to make the prism taller).
            var how = op == "prism" ? PrismPush(ctx, e, own, d) : op == "extrude" ? Parametric(ctx, e, own, d) : null;
            if (how != null)
            {
                // The steps were all moves, turns or mirrors, none on the face: they stay as they were.
                if (back != null && ctx.Model.Get(e.Id) is { } now && e.Attrs["features"] is JsonArray steps)
                {
                    var attrs = now.CloneAttrs();
                    attrs["features"] = steps.DeepClone();
                    ctx.Replace(now.With(attrs: attrs));
                }
                return new JsonObject { ["how"] = how, ["id"] = e.Id };
            }
        }
        var list = Features0(e);
        var on = p - face.Normal * Vec3.Dot(p - face.Outer[0], face.Normal);
        var normal = face.Normal;
        // A solid placed off its sketch (moved or turned after it was drawn on a plane): its steps are done before the
        // placing, so the face's point and normal are taken back into the sketch's own coordinates.
        if (Placed(e) is { } xf)
        {
            on = Unplaced(xf, on);
            normal = new Vec3(Vec3.Dot(normal, new Vec3(xf[0], xf[1], xf[2])), Vec3.Dot(normal, new Vec3(xf[3], xf[4], xf[5])), Vec3.Dot(normal, new Vec3(xf[6], xf[7], xf[8]))).Normalized();
        }
        list.Add(new JsonObject { ["op"] = "pushPull", ["point"] = Features.J(on), ["normal"] = Features.J(normal), ["distance"] = d });
        WriteFeatures(ctx, e, list);
        return new JsonObject { ["how"] = "step", ["id"] = e.Id };
    }

    /// <summary>
    /// Whether a solid's steps (those on) move, turn or reshape it whole (a move, a rotation, a mirror, a scale, a deform, a
    /// flow), and, when every step on is a move, a rotation or a mirror, the map taking a face of the body as it stands back
    /// to where its sketch made it (the steps undone in reverse: a move back, a turn back, a mirror again).
    /// </summary>
    internal static (bool Moved, Func<BrepFace, BrepFace>? Back) RigidSteps(Entity e)
    {
        var steps = (e.Attrs["features"] as JsonArray)?.OfType<JsonObject>().Where(f => !Features.Off(f)).ToList() ?? [];
        var moved = steps.Any(f => (string?)f["op"] is "move" or "rotate" or "mirror" or "scale" or "deform" or "flow");
        if (!moved || steps.Any(f => (string?)f["op"] is not ("move" or "rotate" or "mirror"))) return (moved, null);
        var undo = new List<(Func<Vec3, Vec3> Point, Func<Vec3, Vec3> Dir)>();
        foreach (var f in Enumerable.Reverse(steps))
            switch ((string?)f["op"])
            {
                case "move":
                {
                    var by = Features.P(f["by"]) ?? Vec3.Zero;
                    undo.Add((q => q - by, v => v));
                    break;
                }
                case "rotate":
                {
                    var c = Features.P(f["centre"]) ?? Vec3.Zero;
                    var ax = Features.P(f["axis"]) is { } a && a.Length > 1e-9 ? a.Normalized() : Vec3.UnitZ;
                    var t = -(Json.Number(f["angle"]) ?? 0) * Math.PI / 180;
                    undo.Add((q => Features.Turn(q, c, ax, t), v => Features.Turn(v, Vec3.Zero, ax, t)));
                    break;
                }
                default:
                {
                    if (Features.P(f["point"]) is not { } at || Features.P(f["normal"]) is not { } n0 || n0.Length < 1e-9) break;
                    var n = n0.Normalized();
                    undo.Add((q => q - n * (2 * Vec3.Dot(q - at, n)), v => v - n * (2 * Vec3.Dot(v, n))));
                    break;
                }
            }
        Vec3 P(Vec3 q) { foreach (var u in undo) q = u.Point(q); return q; }
        Vec3 D(Vec3 v) { foreach (var u in undo) v = u.Dir(v); return v.Normalized(); }
        return (true, face => new BrepFace([.. face.Outer.Select(P)], [.. face.Holes.Select(h => (IReadOnlyList<Vec3>)[.. h.Select(P)])], D(face.Normal)));
    }

    /// <summary>
    /// A prism's face pushed or pulled by its own numbers: its far end changes its depth; its base (a solid of its own only)
    /// moves its outline and changes its depth, the far end staying; a side moves the edge of its outline (or of a hole) under
    /// it, the two edges either side sliding along. The steps after it that worked on that face move with it. Null when the
    /// face is none of these (a face a step made): it is then a step.
    /// </summary>
    static string? PrismPush(ICommandContext ctx, Entity e, BrepFace face, double d)
    {
        if (PointList(e.Attrs["outline"]) is not { Count: >= 3 } ring || Features.P(e.Attrs["normal"]) is not { } n0 || n0.Length < 1e-9) return null;
        var u = n0.Normalized();
        var depth = e.Num("depth");
        var own = Standalone(e);
        var (lo, hi) = (Math.Min(0, depth), Math.Max(0, depth));
        var along = Vec3.Dot(face.Outer[0] - ring[0], u);
        var dn = Vec3.Dot(face.Normal, u);
        // A pulled face's prism starts a hair inside its element (Base's nudge): its ends are found within that.
        const double tol = 1e-3;
        if (Math.Abs(dn) > 0.999)
        {
            var far = depth > 0 ? dn > 0 && Math.Abs(along - hi) < tol : dn < 0 && Math.Abs(along - lo) < tol;
            if (far)
            {
                var nd = depth + Math.Sign(depth) * d;
                // A solid of its own keeps its side; a pulled face pushed back past its element's face becomes a cut (SetDepth).
                if (own && (Math.Sign(nd) != Math.Sign(depth) || Math.Abs(nd) < 1e-6)) throw new CommandException("That would push the solid's end through its other end.");
                if (own) { ReplacePrism(ctx, e, ring, e.Attrs["holes"], nd, face, d); return "depth"; }
                SetDepth(ctx, e, nd);
                if (e.Attrs["features"] is JsonArray { Count: > 0 } fs0 && ctx.Model.Get(e.Id) is { } now)
                {
                    var attrs = now.CloneAttrs();
                    attrs["features"] = MoveOnPlane(fs0, face, d);
                    ctx.Replace(now.With(attrs: attrs));
                }
                return "depth";
            }
            var at = Math.Abs(along) < tol && (depth > 0 ? dn < 0 : dn > 0);
            if (!at || !own) return null;
            // The base of a solid of its own: the outline moves out along the face's normal, the far end stays.
            var by = face.Normal * d;
            var nd2 = depth + Math.Sign(depth) * d;
            if (Math.Sign(nd2) != Math.Sign(depth) || Math.Abs(nd2) < 1e-6) throw new CommandException("That would push the solid's end through its other end.");
            var holes0 = (e.Attrs["holes"] as JsonArray)?.OfType<JsonArray>()
                .Select(h => (JsonNode)new JsonArray(h.Select(Features.P).OfType<Vec3>().Select(q => (JsonNode)Features.J(q + by)).ToArray())).ToArray() ?? [];
            ReplacePrism(ctx, e, ring.Select(q => q + by).ToList(), new JsonArray(holes0), nd2, face, d);
            return "depth";
        }
        if (Math.Abs(dn) > 1e-3) return null;
        // A side: the loop (the outline, or a hole) with an edge lying on the face's plane, inside the face.
        var right = Math.Abs(u.Z) < 0.9 ? Vec3.Cross(u, new Vec3(0, 0, 1)).Normalized() : Vec3.Cross(u, new Vec3(1, 0, 0)).Normalized();
        var up = Vec3.Cross(u, right);
        Vec2 To2(Vec3 q) => new(Vec3.Dot(q - ring[0], right), Vec3.Dot(q - ring[0], up));
        Vec3 To3(Vec2 q, double h) => ring[0] + right * q.X + up * q.Y + u * h;
        var fn2 = new Vec2(Vec3.Dot(face.Normal, right), Vec3.Dot(face.Normal, up)).Normalized();
        var pts2 = face.Outer.Select(To2).ToList();
        var loops = new List<List<Vec3>> { ring };
        var holeLoops = (e.Attrs["holes"] as JsonArray)?.Select(PointList).OfType<List<Vec3>>().ToList() ?? [];
        loops.AddRange(holeLoops);
        for (var li = 0; li < loops.Count; li++)
        {
            var loop = loops[li];
            var hs = loop.Select(q => Vec3.Dot(q - ring[0], u)).ToList();
            var l2 = loop.Select(To2).ToList();
            var k = l2.Count;
            for (var i = 0; i < k; i++)
            {
                var (a2, b2) = (l2[i], l2[(i + 1) % k]);
                var dir = b2 - a2;
                if (dir.Length < 1e-9) continue;
                var ud = dir * (1 / dir.Length);
                var across = new Vec2(-ud.Y, ud.X);
                if (Math.Abs(Vec2.Dot(across, fn2)) < 0.999) continue;
                if (pts2.Any(q => Math.Abs(Vec2.Dot(q - a2, across)) > tol)) continue;
                var along2 = pts2.Select(q => Vec2.Dot(q - a2, ud)).ToList();
                if (along2.Min() < -tol || along2.Max() > dir.Length + tol) continue;
                var moved = MoveEdge(l2, i, fn2 * d);
                var moved3 = moved.Select((q, j) => To3(q, hs[j])).ToList();
                var outline = li == 0 ? moved3 : ring;
                var holes = new JsonArray(holeLoops.Select((h, hi2) => (JsonNode)new JsonArray((li == hi2 + 1 ? moved3 : h).Select(q => (JsonNode)Features.J(q)).ToArray())).ToArray());
                ReplacePrism(ctx, e, outline, holes, depth, face, d);
                return "outline";
            }
        }
        return null;
    }

    static void ReplacePrism(ICommandContext ctx, Entity e, List<Vec3> outline, JsonNode? holes, double depth, BrepFace face, double d)
    {
        var attrs = e.CloneAttrs();
        attrs["outline"] = new JsonArray(outline.Select(q => (JsonNode)Features.J(q)).ToArray());
        attrs["holes"] = holes?.DeepClone() ?? new JsonArray();
        attrs["depth"] = depth;
        if (e.Attrs["features"] is JsonArray { Count: > 0 } fs) attrs["features"] = MoveOnPlane(fs, face, d);
        ctx.Replace(e.With(attrs: attrs));
    }

    /// <summary>A face region with holes not sketched (the face's own), pushed or pulled as a prism of its own (decision 377).</summary>
    static JsonNode PushRegionPrism(ICommandContext ctx, Entity e, BrepFace face, FaceRegion region, double d)
    {
        var storey = Spatial.StoreyOf(ctx.Model, e.Id) ?? throw new CommandException($"„{e.Name}” is not an element.");
        var attrs = new JsonObject
        {
            ["operation"] = "prism", ["depth"] = d, ["normal"] = Features.J(face.Normal), ["host"] = e.Id,
            ["outline"] = new JsonArray(region.Outline.Select(q => (JsonNode)Features.J(q)).ToArray()),
            ["holes"] = new JsonArray(region.Holes.Select(h => (JsonNode)new JsonArray(h.Select(q => (JsonNode)Features.J(q)).ToArray())).ToArray()),
        };
        if (d < 0) attrs["void"] = true;
        var prism = new Entity(ctx.NewId(), IfcClass.BuildingElementProxy, d > 0 ? $"Pulled from {e.Name}" : $"Pushed into {e.Name}", attrs);
        ctx.Add(prism);
        Spatial.Contain(ctx, storey.Id, prism.Id);
        if (d < 0) ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, e.Id, [prism.Id], new JsonObject { ["interferenceType"] = "Subtract", ["name"] = "Lapin push" }));
        return new JsonObject { ["how"] = d > 0 ? "solid" : "cut", ["id"] = prism.Id, ["region"] = true };
    }

    /// <summary>A pushed or pulled face's distance changed (<c>{id, distance}</c>): pulled out it is a solid of its own, pushed in a cut into its element.</summary>
    static JsonNode? SetPush(ICommandContext ctx, JsonObject a)
    {
        var e = Solid(ctx.Model, (string?)a["id"]);
        if (e.Str("operation") != "prism") throw new CommandException("That is not a pushed or pulled face.");
        var d = Json.Number(a["distance"]) ?? throw new CommandException("Give the distance (negative pushes in).");
        if (Math.Abs(d) < 1e-6) throw new CommandException("Push or pull by more than nothing.");
        SetDepth(ctx, e, d);
        return null;
    }

    static void SetDepth(ICommandContext ctx, Entity e, double d)
    {
        if (Math.Abs(d) < 1e-6) throw new CommandException("That would leave nothing: remove it instead.");
        var attrs = e.CloneAttrs();
        attrs["depth"] = d;
        // A solid of its own (Ctrl + Push/Pull, DME; decision 3220) goes either way and stays a solid: it cuts nothing.
        if (Standalone(e)) { attrs.Remove("void"); ctx.Replace(e.With(attrs: attrs)); return; }
        var host = e.Str("host");
        var cutting = ctx.Model.Relations.Where(x => x.Class == IfcClass.RelInterferesElements && x.Related.Contains(e.Id)).ToList();
        if (d < 0)
        {
            attrs["void"] = true;
            if (cutting.Count == 0 && host != null && ctx.Model.Get(host) != null)
                ctx.AddRelation(new Relation(ctx.NewId(), IfcClass.RelInterferesElements, host, [e.Id], new JsonObject { ["interferenceType"] = "Subtract", ["name"] = "Lapin push" }));
        }
        else
        {
            attrs.Remove("void");
            foreach (var x in cutting.Where(x => (string?)x.Attrs?["name"] == "Lapin push")) ctx.RemoveRelation(x.Id);
        }
        ctx.Replace(e.With(attrs: attrs));
    }

    /// <summary>
    /// A push/pull an extrusion takes into its own numbers: an end face changes its depth (and where it starts),
    /// a side face moves the edge of the sketch's polyline under it (or of a hole's). The steps after it that worked
    /// on that face move with it. Null when the face is neither (a face a step made).
    /// </summary>
    static string? Parametric(ICommandContext ctx, Entity e, BrepFace face, double d)
    {
        if (e.Attrs["upTo"] != null || Placed(e) != null) return null;
        var profile = ctx.Model.Get(e.Str("profile") ?? "");
        var plane = profile == null ? null : PlaneOfSketch(ctx.Model, ctx.Services, profile).Plane;
        if (profile == null || plane == null) return null;
        var n = plane.Normal;
        var depth = e.NumOrNull("depth") ?? 1;
        var start = e.Num("offset") + (Flag(e.Attrs["symmetric"]) ? -depth / 2 : 0);
        var (lo, hi) = (Math.Min(start, start + depth), Math.Max(start, start + depth));
        var along = Vec3.Dot(face.Outer[0] - plane.Origin, n);
        var dn = Vec3.Dot(face.Normal, n);
        if (Math.Abs(dn) > 0.999)
        {
            if (dn > 0 ? Math.Abs(along - hi) > 1e-4 : Math.Abs(along - lo) > 1e-4) return null;
            var (nlo, nhi) = dn > 0 ? (lo, hi + d) : (lo - d, hi);
            if (nhi - nlo < 1e-6) throw new CommandException("That would push the solid's end through its other end.");
            var attrs = e.CloneAttrs();
            attrs["depth"] = Math.Sign(depth) * (nhi - nlo);
            attrs["offset"] = depth > 0 ? nlo : nhi;
            attrs.Remove("symmetric");
            attrs["features"] = MoveOnPlane(e.Attrs["features"] as JsonArray, face, d);
            ctx.Replace(e.With(attrs: attrs));
            return "depth";
        }
        if (Math.Abs(dn) > 1e-3 || ExtrusionChangeOf(e.Attrs).Changes) return null;
        // A side: which polyline's edge lies under it (the outline's, or a hole's).
        var fn2 = new Vec2(Vec3.Dot(face.Normal, plane.Right), Vec3.Dot(face.Normal, plane.Up)).Normalized();
        var pts2 = face.Outer.Select(q => new Vec2(Vec3.Dot(q - plane.Origin, plane.Right), Vec3.Dot(q - plane.Origin, plane.Up))).ToList();
        var holes = Sketches.HoleOutlines(ctx.Model, profile, ProfileIds(ctx.Model)).Where(h => h.Ids.Count == 1).Select(h => h.Ids[0]);
        foreach (var id in holes.Prepend(profile.Id))
        {
            if (ctx.Model.Get(id) is not { } draft || Drafts.ShapeOf(draft) is not Polyline { Closed: true } pl) continue;
            var k = pl.Pts.Count;
            for (var i = 0; i < k; i++)
            {
                var (a2, b2) = (pl.Pts[i], pl.Pts[(i + 1) % k]);
                var dir = b2 - a2;
                if (dir.Length < 1e-9) continue;
                var u = dir * (1 / dir.Length);
                var across = new Vec2(-u.Y, u.X);
                if (Math.Abs(Vec2.Dot(across, fn2)) < 0.999) continue;
                if (pts2.Any(q => Math.Abs(Vec2.Dot(q - a2, across)) > 1e-4)) continue;
                var along2 = pts2.Select(q => Vec2.Dot(q - a2, u)).ToList();
                if (along2.Min() < -1e-4 || along2.Max() > dir.Length + 1e-4) continue;
                Drafts.Require(ctx.Model, draft.Id);
                var moved = MoveEdge(pl.Pts, i, fn2 * d);
                Drafts.Set(ctx, draft, new Polyline(moved, true, pl.Bulges));
                if (e.Attrs["features"] is JsonArray fs && fs.Count > 0)
                {
                    var attrs = e.CloneAttrs();
                    attrs["features"] = MoveOnPlane(fs, face, d);
                    ctx.Replace(e.With(attrs: attrs));
                }
                return "sketch";
            }
        }
        return null;
    }

    /// <summary>A polygon with edge i moved by <paramref name="by"/>: its two ends slide along their other edges (or move straight, where those run the same way).</summary>
    static List<Vec2> MoveEdge(IReadOnlyList<Vec2> pts, int i, Vec2 by)
    {
        var k = pts.Count;
        var o = pts.ToList();
        var (a, b) = (pts[i] + by, pts[(i + 1) % k] + by);
        Vec2 Meet(Vec2 p, Vec2 q, Vec2 r, Vec2 s, Vec2 fallback)
        {
            var (d1, d2) = (q - p, s - r);
            var den = Vec2.Cross(d1, d2);
            if (Math.Abs(den) < 1e-12) return fallback;
            return p + d1 * (Vec2.Cross(r - p, d2) / den);
        }
        o[i] = Meet(pts[(i - 1 + k) % k], pts[i], a, b, a);
        o[(i + 1) % k] = Meet(pts[(i + 1) % k], pts[(i + 2) % k], a, b, b);
        return o;
    }

    /// <summary>The steps' points lying on a face's plane moved with it, so they find their face or edge again.</summary>
    static JsonArray? MoveOnPlane(JsonArray? features, BrepFace face, double d)
    {
        if (features == null) return null;
        var o = (JsonArray)features.DeepClone();
        foreach (var f in o.OfType<JsonObject>())
        {
            foreach (var key in new[] { "point", "a", "b" })
                if (Features.P(f[key]) is { } q && Math.Abs(Vec3.Dot(q - face.Outer[0], face.Normal)) < 1e-4) f[key] = Features.J(q + face.Normal * d);
            if (f["edges"] is JsonArray edges)
                foreach (var pair in edges.OfType<JsonArray>())
                    for (var j = 0; j < pair.Count; j++)
                        if (Features.P(pair[j]) is { } q && Math.Abs(Vec3.Dot(q - face.Outer[0], face.Normal)) < 1e-4) pair[j] = Features.J(q + face.Normal * d);
        }
        return o;
    }

    // ------------------------------------------------------------ steps

    static List<JsonObject> Features0(Entity e) => (e.Attrs["features"] as JsonArray)?.OfType<JsonObject>().Select(f => (JsonObject)f.DeepClone()).ToList() ?? [];

    static void WriteFeatures(ICommandContext ctx, Entity e, List<JsonObject> list)
    {
        var attrs = e.CloneAttrs();
        if (list.Count == 0) attrs.Remove("features");
        else attrs["features"] = new JsonArray(list.Select(f => (JsonNode)f.DeepClone()).ToArray());
        ctx.Replace(e.With(attrs: attrs));
    }

    static (Entity E, List<JsonObject> List, int Index) Step(IModelView m, JsonObject a)
    {
        var e = Solid(m, (string?)a["id"]);
        var list = Features0(e);
        var i = (int)(Json.Number(a["index"]) ?? -1);
        if (i < 0 || i >= list.Count) throw new CommandException("There is no such step.");
        return (e, list, i);
    }

    /// <summary>
    /// A step added to Studio solids: <c>{id or ids, feature: {op, …}}</c>. A chamfer or fillet takes its edge
    /// picked (<c>point</c>, <c>normal</c>: the edge nearest the pick on that face; <c>face: true</c>: every edge round
    /// that face) or given (<c>a</c>, <c>b</c>); a slice or a mirror its plane picked on a face, a reference plane or
    /// section (<c>viewId</c>), or given (<c>point</c>, <c>normal</c>); a rotation its axis an edge picked, or given.
    /// </summary>
    static JsonNode? AddFeature(ICommandContext ctx, JsonObject a)
    {
        if (a["feature"] is not JsonObject given) throw new CommandException("Which step: {op, …}.");
        var ids = a["ids"] is JsonArray ? Args.Ids(a) : [(string?)a["id"] ?? ""];
        var op = (string?)given["op"] ?? "";
        if (!Features.Ops.Contains(op)) throw new CommandException($"„{op}” is not a step ({string.Join(", ", Features.Ops)}).");
        var added = 0;
        foreach (var id in ids)
        {
            var e = Solid(ctx.Model, id);
            // A pinned solid is not moved, turned or mirrored by a step (decision 449); its shape still changes.
            if (op is "move" or "rotate" or "mirror" or "scale") Pins.Refuse([e]);
            var f = Resolve(ctx, e, (JsonObject)given.DeepClone());
            var list = Features0(e);
            list.Add(f);
            WriteFeatures(ctx, e, list);
            added++;
        }
        return new JsonObject { ["added"] = added };
    }

    /// <summary>A step's centre and axis, given in the model, taken into the coordinates a placed solid's steps are done in.</summary>
    static void Unplace(JsonObject f, double[] m)
    {
        Vec3 x = new(m[0], m[1], m[2]), y = new(m[3], m[4], m[5]), z = new(m[6], m[7], m[8]), o = new(m[9], m[10], m[11]);
        // The placing is a move, a turn and a mirror: its inverse is its transpose.
        Vec3 Back(Vec3 v) => new(Vec3.Dot(v, x), Vec3.Dot(v, y), Vec3.Dot(v, z));
        if (Features.P(f["centre"]) is { } c) f["centre"] = Features.J(Back(c - o));
        if (Features.P(f["axis"]) is { } a) f["axis"] = Features.J(Back(a));
        if (Vec3.Dot(Vec3.Cross(x, y), z) < 0 && (string?)f["op"] == "rotate" && Json.Number(f["angle"]) is { } ang) f["angle"] = -ang;
    }

    /// <summary>A step's picks turned into what it keeps (an edge's ends, a plane), its numbers checked.</summary>
    internal static JsonObject Resolve(ICommandContext ctx, Entity e, JsonObject f)
    {
        var op = (string?)f["op"];
        List<Solid> Body() => ctx.Query.Geometry(e.Id)?.Parts.Select(x => x.Solid).ToList() ?? [];
        double Positive(string key, string what) => Json.Number(f[key]) is { } v && v > 1e-6 ? v : throw new CommandException($"A {what} needs {key switch { "radius" => "a radius", "thickness" => "a thickness", _ => "a distance" }} more than 0.");
        // A turn or a scale given in the model (`world`: the 3D view's gizmo) on a solid placed off its sketch (drawn on a section,
        // an elevation or a reference plane, then moved or turned in plan): its steps are done before the placing, in the
        // sketch's own coordinates, so the centre and the axis are taken back there (a mirrored placing turns the other way).
        if (op is "rotate" or "scale" && f["world"] is JsonValue wv && wv.TryGetValue<bool>(out var inWorld))
        {
            f.Remove("world");
            if (inWorld && Placed(e) is { } xf) Unplace(f, xf);
        }
        switch (op)
        {
            case "scale":
                if (!(Json.Number(f["factor"]) is { } k && k > 1e-6)) throw new CommandException("A scale needs a factor more than 0.");
                break;
            case "chamfer" or "fillet":
            {
                Positive(op == "chamfer" ? "distance" : "radius", op);
                if (Features.P(f["a"]) != null && Features.P(f["b"]) != null) break;
                if (Features.P(f["point"]) is not { } p || Features.P(f["normal"]) is not { } n) throw new CommandException("Pick the edge, or the face whose edges all go.");
                var body = Body();
                if (Flag(f["face"]))
                {
                    var face = BrepPick.Face(body, p, n) ?? throw new CommandException("There is no flat face there.");
                    f["edges"] = new JsonArray(face.Segments().Select(s => (JsonNode)new JsonArray(Features.J(s.A), Features.J(s.B))).ToArray());
                }
                else
                {
                    var edge = BrepPick.EdgeAt(body, p, n) ?? throw new CommandException("There is no edge there.");
                    if (edge.Second == null) throw new CommandException("That edge has a face on one side only.");
                    f["a"] = Features.J(edge.A);
                    f["b"] = Features.J(edge.B);
                }
                f.Remove("point"); f.Remove("normal"); f.Remove("face");
                break;
            }
            case "shell":
                Positive("thickness", "shell");
                if ((string?)f["open"] is { } open && open is not ("none" or "start" or "end" or "both")) throw new CommandException("A shell is open at its start, its end, both or none.");
                break;
            case "slice" or "mirror":
            {
                if ((string?)f["viewId"] is { } vid)
                {
                    var view = Views.Find(ctx.Model, vid) ?? throw new CommandException("That view is gone.");
                    var plane = Sketches.PlaneOf(ctx.Model, view, ctx.Services) ?? throw new CommandException("Slice by a reference plane, a section, an elevation or a plan.");
                    f["point"] = Features.J(plane.Origin);
                    f["normal"] = Features.J(plane.Normal);
                    f.Remove("viewId");
                }
                else if ((string?)f["lineId"] is { } lid)
                {
                    // A drafted line and the view it lies on: the plane through the line, square to the view.
                    var line = Drafts.Require(ctx.Model, lid, editable: false);
                    if (Drafts.ShapeOf(line) is not Line l) throw new CommandException("Slice by a line.");
                    var view = Views.Find(ctx.Model, line.Str("viewId") ?? "") ?? throw new CommandException("The line's view is gone.");
                    var plane = Sketches.PlaneOf(ctx.Model, view, ctx.Services, Sketches.MidX(l)) ?? throw new CommandException("The line is drawn on a view without a plane.");
                    var (p0, p1) = (plane.World(l.A), plane.World(l.B));
                    var nrm = Vec3.Cross(p1 - p0, plane.Normal);
                    if (nrm.Length < 1e-9) throw new CommandException("The line has no length.");
                    f["point"] = Features.J(p0);
                    f["normal"] = Features.J(nrm.Normalized());
                    f.Remove("lineId");
                }
                else if (Features.P(f["point"]) is { } p && Features.P(f["normal"]) is { } n && (string?)f["onId"] is { } on && ctx.Model.Get(on) != null)
                {
                    // A face picked on any element: its plane.
                    var body = ctx.Query.Geometry(on)?.Parts.Select(x => x.Solid).ToList() ?? [];
                    var face = BrepPick.Face(body, p, n) ?? throw new CommandException("There is no flat face there.");
                    f["point"] = Features.J(face.Outer[0]);
                    f["normal"] = Features.J(face.Normal);
                    f.Remove("onId");
                }
                if (Features.P(f["point"]) == null || Features.P(f["normal"]) is not { } nn || nn.Length < 1e-9) throw new CommandException("Give the plane: a face picked, a work plane or a section, or a drafted line.");
                if (op == "slice" && (string?)f["keep"] is { } keep && keep is not ("back" or "front")) throw new CommandException("A slice keeps the side behind its plane (back) or in front (front).");
                break;
            }
            case "rotate":
            {
                if (Features.P(f["point"]) is { } p && Features.P(f["normal"]) is { } n)
                {
                    var edge = BrepPick.EdgeAt(Body(), p, n) ?? throw new CommandException("There is no edge there to turn about.");
                    f["centre"] = Features.J(edge.A);
                    f["axis"] = Features.J(edge.Dir);
                    f.Remove("point"); f.Remove("normal");
                }
                if (Json.Number(f["angle"]) is null) throw new CommandException("A rotation needs its angle.");
                break;
            }
            case "array":
            {
                var count = Json.Number(f["count"]) ?? 0;
                if (!(count >= 2 && count <= 500)) throw new CommandException("An array has 2 to 500 copies.");
                f["count"] = Math.Round(count);
                if ((string?)f["kind"] == "polar")
                {
                    if (Features.P(f["centre"]) == null)
                    {
                        // Round the upright through the middle of its base, unless a centre is given.
                        var b = Body().Select(Measure.Bounds).OfType<(Vec3 Min, Vec3 Max)>().ToList();
                        f["centre"] = Features.J(b.Count == 0 ? Vec3.Zero : new Vec3(b.Min(x => x.Min.X), b.Min(x => x.Min.Y), b.Min(x => x.Min.Z)));
                    }
                    f["angle"] = Json.Number(f["angle"]) ?? 360;
                }
                else if (Features.P(f["step"]) == null) throw new CommandException("A row of copies needs the step between them [dx, dy, dz].");
                break;
            }
            case "move":
                if (Features.P(f["by"]) == null) throw new CommandException("A move needs how far [dx, dy, dz].");
                break;
            case "pushPull":
                if (Features.P(f["point"]) == null || Features.P(f["normal"]) == null || Json.Number(f["distance"]) == null) throw new CommandException("A push/pull needs its face and distance.");
                break;
        }
        return f;
    }

    /// <summary>A step changed: <c>{id, index, set: {…}}</c> (its numbers, its name, off to switch it off).</summary>
    static JsonNode? UpdateFeature(ICommandContext ctx, JsonObject a)
    {
        var (e, list, i) = Step(ctx.Model, a);
        if (a["set"] is not JsonObject set) throw new CommandException("What changes: {set: {…}}.");
        var f = list[i];
        foreach (var (k, v) in set)
        {
            if (k is "op") throw new CommandException("A step keeps its kind: remove it and add another.");
            if (v == null) f.Remove(k); else f[k] = v.DeepClone();
        }
        if ((string?)f["op"] is "chamfer" or "fillet" or "shell" or "array" && !Features.Off(f))
            f = Resolve(ctx, e, f);
        list[i] = f;
        WriteFeatures(ctx, e, list);
        return null;
    }

    // ------------------------------------------------------------ split

    /// <summary>
    /// A solid split in two by a plane (<c>{id, point, normal}</c>, a face picked with <c>onId</c>, a reference plane or
    /// section <c>viewId</c>, a drafted <c>lineId</c>): it keeps what is behind the plane, a second solid what is in
    /// front. Both keep the same sketch (change it and both follow) and every step before.
    /// </summary>
    static JsonNode? Split(ICommandContext ctx, JsonObject a)
    {
        var e = Solid(ctx.Model, (string?)a["id"]);
        var plane = new JsonObject { ["op"] = "slice" };
        foreach (var k in new[] { "point", "normal", "viewId", "lineId", "onId" }) if (a[k] != null) plane[k] = a[k]!.DeepClone();
        var back = Resolve(ctx, e, (JsonObject)plane.DeepClone());
        back["keep"] = "back";
        var front = (JsonObject)back.DeepClone();
        front["keep"] = "front";
        var mine = Features0(e);
        mine.Add(back);
        WriteFeatures(ctx, e, mine);
        var attrs = e.CloneAttrs();
        var theirs = Features0(e);
        theirs.Add(front);
        attrs["features"] = new JsonArray(theirs.Select(f => (JsonNode)f.DeepClone()).ToArray());
        var copy = new Entity(ctx.NewId(), e.Class, $"{e.Name} (2)", attrs, e.PredefinedType);
        ctx.Add(copy);
        if (Spatial.StoreyOf(ctx.Model, e.Id) is { } st) Spatial.Contain(ctx, st.Id, copy.Id);
        if (ctx.Model.RelatingOf(e.Id, IfcClass.RelDefinesByType) is { } type) ctx.Relate(IfcClass.RelDefinesByType, type.Id, copy.Id);
        return new JsonObject { ["ids"] = new JsonArray(e.Id, copy.Id) };
    }

    // ------------------------------------------------------------ elements made into Studio solids

    /// <summary>
    /// Elements made into Studio solids (<c>{ids, keep?}</c>): their bodies as they are built now, triangles kept in
    /// the solid's own coordinates from the middle of its base, so steps and booleans work on them; the element goes
    /// (unless kept), the solid takes its name, storey, material and IFC class.
    /// </summary>
    static JsonNode? FromElement(ICommandContext ctx, JsonObject a)
    {
        var keep = Flag(a["keep"]);
        var made = new JsonArray();
        foreach (var id in Args.Ids(a))
        {
            var e = ctx.Model.Get(id) ?? throw Refusal.Gone(id);
            var op = e.Str("operation");
            // A Studio solid with a history made a plain body (Make plain body, docs/plan-studio-move-edges.md §4.1).
            if (op != null && op != "body") { made.Add((JsonNode)MakePlain(ctx, e, keep)); continue; }
            // A program's body is changed by the program; a solid made beside it (keep) is the user's own.
            if (!keep && ExternalBodies.IsOwned(e)) throw new CommandException(ExternalBodies.Refused);
            var parts = ctx.Query.Geometry(e.Id)?.Parts ?? [];
            if (parts.Count == 0) throw new CommandException($"„{e.Name}” has no body to make a solid of.");
            if (Spatial.StoreyOf(ctx.Model, e.Id) == null) throw new CommandException($"„{e.Name}” is not an element.");
            made.Add((JsonNode)MakeSolid(ctx, e, Joined(e, parts, ctx.Services.Get<ISolidBooleans>()), keep));
        }
        return new JsonObject { ["ids"] = made };
    }

    /// <summary>
    /// Make plain body (docs/plan-studio-move-edges.md §4.1, S3): a Studio solid with a history (an extrusion, a sweep, a loft, a
    /// primitive, a prism, a SubD…) baked into a <c>body</c> solid of its body as built now, its steps done: what it was built from
    /// (its sketch, depth, sizes, steps, placement) dropped, its id (its GlobalId), name, class, material, layer, type, property sets
    /// and relationships kept; the sketch it was drawn from removed when no other solid is made from it. Refused for what keeps its
    /// own tools (a thick solid, a placed part), one that only cuts, and one other solids still cut, unite or intersect (Apply
    /// operation first). One undo step for all of them.
    /// </summary>
    static string MakePlain(ICommandContext ctx, Entity e, bool keep)
    {
        var op = e.Str("operation")!;
        if (Thick.Is(op) || op == Thick.BoxSlab) throw new CommandException($"„{e.Name}” is a thick solid: it keeps its own tools (its outline, thickness and height).");
        if (Parts.IsInstance(e)) throw new CommandException($"„{e.Name}” is a placed part: change its part in the Parts editor, or explode it first.");
        if (IsVoid(e)) throw new CommandException($"„{e.Name}” only cuts: there is no body of it to keep.");
        if (Rels(ctx.Model).Any(x => x.Relating == e.Id))
            throw new CommandException($"„{e.Name}” has operations working on it: apply them first (Apply operation), or remove them.");
        var built = ctx.Query.Geometry(e.Id);
        var parts = built?.Parts ?? [];
        if (parts.Count == 0 || parts.All(p => p.Solid.Faces.Length == 0))
            throw new CommandException($"„{e.Name}” has no body to keep{(built?.Diagnostics is { Count: > 0 } d ? $": {d[0]}" : ".")}");
        var sketch = !keep && StudioPlacement.FromSketch(e) ? StudioPlacement.SketchIds(ctx.Model, e).ToList() : [];
        // Where it is a tool of another (it cuts, unites or is intersected with something), it stays one.
        var asTool = keep ? [] : Rels(ctx.Model).Where(x => x.Relating != e.Id && x.Related.Contains(e.Id)).ToList();
        foreach (var x in asTool) ctx.RemoveRelation(x.Id);
        var id = MakeSolid(ctx, e.With(attrs: Unbuilt(e)), Joined(e, parts, ctx.Services.Get<ISolidBooleans>()), keep);
        foreach (var x in asTool) if (ctx.Model.Get(x.Relating) != null) ctx.AddRelation(x with { Id = ctx.NewId() });
        // The sketch it was made from, when no other solid is made from it: it would show again on its view.
        var used = Classes.SelectMany(ctx.Model.OfClass).Where(StudioPlacement.FromSketch).SelectMany(x => StudioPlacement.SketchIds(ctx.Model, x)).ToHashSet();
        foreach (var d in sketch.Distinct()) if (!used.Contains(d) && ctx.Model.Get(d) is { Class: IfcClass.Annotation }) ctx.Remove(d);
        return id;
    }

    /// <summary>
    /// An element's parts as one closed body, for the Studio solid made of them (the Trei Ierarhi example's finding 4, decision
    /// 4205). Parts and pieces that touch (a roof's slopes along their ridges and hips, its covering on its rafters, a gutter's
    /// channel and its end caps, a wall's layers) are one soup of triangles once the solid's corners are welded: faces back to
    /// back inside it and edges shared by four faces, which no boolean takes, so a cutter left the solid whole. United as they
    /// are, touching bodies only kiss in manifold: its result keeps them apart by nothing, and welded again (as the stored body
    /// is read) its edges are shared by four faces once more, why a plain union of the parts, tried before, was not closed. So
    /// each closed shell of the parts is first sunk a hair (<see cref="Flush.Sunk"/>, 0.1 mm) into the shells it lies on, or
    /// they into it, so the union merges them; where two still only kiss (faces only partly on each other), the union read back
    /// has the pair of faces back to back between them, which are taken out (<see cref="Membranes"/>). The body is kept when it
    /// reads back (as it will be stored and read) closed and of the parts' volume within 0.5 %: one part, named after the element, in the colour and material of
    /// its largest part. Parts that are one closed body already, or that give no such body (no booleans, an open mesh), are
    /// kept as they were; a cutter then says it cannot cut them.
    /// </summary>
    internal static IReadOnlyList<GeometryPart> Joined(Entity e, IReadOnlyList<GeometryPart> parts, ISolidBooleans? booleans)
    {
        if (booleans == null || parts.Count == 0 || ReadBack(parts.Select(p => p.Solid)) is not { } asIs || Measure.OpenEdges(asIs) == 0) return parts;
        // Its closed shells: a part's pieces where it has them, else its solid's connected shells (a part combined of bodies).
        var shells = parts.SelectMany(p => p.Pieces is { Count: > 0 } ps ? ps.Select(x => x.Solid) : [p.Solid]).SelectMany(Shells).ToList();
        if (shells.Count == 0 || shells.Any(s => Measure.OpenEdges(s) > 0)) return parts;
        Solid? one;
        try { one = booleans.Union(Sunk(shells), "studio"); }
        catch (InvalidOperationException) { return parts; }
        if (one == null || ReadBack([one]) is not { } read) return parts;
        var volume = parts.Sum(p => Measure.Volume(p.Solid));
        // The union as manifold gave it, else read back less its membranes: the first that the stored body reads back closed.
        bool Good(Solid x) => ReadBack([x]) is { } r && Measure.OpenEdges(r) == 0 && Math.Abs(Measure.Volume(r) - volume) <= 0.005 * volume;
        var body = Good(one) ? one : Membranes(read) is var less && !ReferenceEquals(less, read) && Good(less) ? less : null;
        if (body == null) return parts;
        var main = parts.MaxBy(p => Measure.Volume(p.Solid))!;
        return [main with { Name = e.Name, Solid = body }];
    }

    /// <summary>
    /// A welded solid less its membranes: pairs of faces on the same corners facing opposite ways, back to back where two bodies
    /// a union kept apart by nothing touch. The solid itself when it has none.
    /// </summary>
    static Solid Membranes(Solid s)
    {
        static string Key(Face f) => string.Join(",", f.Holes.Prepend(f.Outer).SelectMany(l => l).Order()) + "/" + f.Holes.Length;
        var drop = new bool[s.Faces.Length];
        foreach (var g in Enumerable.Range(0, s.Faces.Length).GroupBy(i => Key(s.Faces[i])).Where(g => g.Count() > 1))
        {
            var ids = g.ToList();
            for (var x = 0; x < ids.Count; x++)
                for (var y = x + 1; y < ids.Count; y++)
                    if (!drop[ids[x]] && !drop[ids[y]] && Vec3.Dot(s.Faces[ids[x]].Normal.Normalized(), s.Faces[ids[y]].Normal.Normalized()) < -1 + 1e-6)
                        drop[ids[x]] = drop[ids[y]] = true;
        }
        return drop.Any(d => d) ? new Solid(s.Vertices, [.. s.Faces.Where((_, i) => !drop[i])], s.Tag) : s;
    }

    /// <summary>Each shell sunk into those it lies on (the smaller face into the larger: this one's into the other's, else the other's into this).</summary>
    static List<Solid> Sunk(IReadOnlyList<Solid> shells)
    {
        var boxes = shells.Select(s => Measure.Bounds(s)!.Value).ToList();
        static bool Touch((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b, double eps = 1e-6) =>
            a.Min.X <= b.Max.X + eps && a.Max.X >= b.Min.X - eps && a.Min.Y <= b.Max.Y + eps && a.Max.Y >= b.Min.Y - eps && a.Min.Z <= b.Max.Z + eps && a.Max.Z >= b.Min.Z - eps;
        var sunk = new List<Solid>(shells);
        for (var i = 1; i < shells.Count; i++)
            for (var j = 0; j < i; j++)
            {
                if (!Touch(boxes[i], boxes[j])) continue;
                var into = Flush.Sunk(sunk[i], shells[j]);
                if (!ReferenceEquals(into, sunk[i])) sunk[i] = into;
                else sunk[j] = Flush.Sunk(sunk[j], shells[i]);
            }
        return sunk;
    }

    /// <summary>A solid's shells: its faces in groups that share corners, each a solid of its own (one, the solid itself).</summary>
    static IEnumerable<Solid> Shells(Solid s)
    {
        if (s.Faces.Length == 0) yield break;
        var root = Enumerable.Range(0, s.Vertices.Length).ToArray();
        int Find(int x) { while (root[x] != x) x = root[x] = root[root[x]]; return x; }
        foreach (var f in s.Faces)
        {
            var first = f.Outer[0];
            foreach (var l in f.Holes.Prepend(f.Outer)) foreach (var v in l) root[Find(v)] = Find(first);
        }
        var groups = s.Faces.GroupBy(f => Find(f.Outer[0])).ToList();
        if (groups.Count == 1) { yield return s; yield break; }
        foreach (var g in groups)
        {
            var map = new Dictionary<int, int>();
            var verts = new List<Vec3>();
            int[] Map(int[] loop) => [.. loop.Select(v => map.TryGetValue(v, out var k) ? k : map[v] = Add(v))];
            int Add(int v) { verts.Add(s.Vertices[v]); return verts.Count - 1; }
            var faces = g.Select(f => f with { Outer = Map(f.Outer), Holes = [.. f.Holes.Select(Map)] }).ToList();
            yield return new Solid([.. verts], [.. faces], s.Tag);
        }
    }

    /// <summary>Solids as a body solid reads them back from its stored triangles (<see cref="BodyOf"/>): one mesh, its corners welded.</summary>
    static Solid? ReadBack(IEnumerable<Solid> solids)
    {
        var verts = new List<Vec3>();
        var tris = new List<(int, int, int)>();
        foreach (var s in solids)
        {
            var off = verts.Count;
            verts.AddRange(s.Vertices);
            tris.AddRange(Measure.Triangles(s).Select(t => (t.A + off, t.B + off, t.C + off)));
        }
        try { return SolidFromMesh.Build(verts, tris, "studio"); } catch (InvalidOperationException) { return null; }
    }

    /// <summary>The attributes a body solid does not take from the element it is made of: its own body (and a reference's uncut body and its file's openings: the solid is its cut body), the plan a file drew for it.</summary>
    static readonly string[] NotCarried = [StoredBodies.Key, StoredBodies.BodyOf, StoredBodies.XfKey, .. StoredBodies.ExportOnly, "plan2d", "operation", "features", "at", "rotation"];

    /// <summary>
    /// An element made a Studio solid of its body (<paramref name="parts"/>, world coordinates): its triangles kept in the solid's
    /// own frame, at the middle of its foot. Replacing it (<paramref name="keep"/> false), the solid keeps its id, name, class (one
    /// Studio takes, or a proxy exported as it), predefined type, what a file said of it (its attributes, sets, material) and every
    /// relationship it was in: its storey, its group, its type, the assembly it is a part of.
    /// </summary>
    internal static string MakeSolid(IEdit edit, Entity e, IReadOnlyList<GeometryPart> parts, bool keep)
    {
        var all = parts.SelectMany(p => p.Solid.Vertices).ToList();
        var at = new Vec3((all.Min(p => p.X) + all.Max(p => p.X)) / 2, (all.Min(p => p.Y) + all.Max(p => p.Y)) / 2, all.Min(p => p.Z));
        var body = StoredBodies.Write(parts.Select(p => (p.Name, p.Color, (IReadOnlyList<Vec3>)p.Solid.Vertices.Select(v => v - at).ToList(), (IReadOnlyList<(int, int, int)>)Measure.Triangles(p.Solid).ToList())));
        var cls = Classes.Contains(e.Class) ? e.Class : IfcClass.BuildingElementProxy;
        var attrs = keep ? new JsonObject() : e.CloneAttrs();
        foreach (var k in NotCarried) attrs.Remove(k);
        attrs["operation"] = "body"; attrs[BodyKey] = body; attrs["at"] = Features.J(at); attrs["rotation"] = 0;
        var exportAs = e.Str("exportAs") ?? (cls == e.Class ? null : e.Class);
        if (exportAs != null && exportAs != cls) attrs["exportAs"] = exportAs;
        if (attrs["material"] == null && parts.FirstOrDefault(p => p.Material != null)?.Material is { } mat) attrs["material"] = mat;
        var storey = Spatial.StoreyOf(edit.Model, e.Id);
        // What it is related by (its storey, group, type, assembly), to be related by again; what it relates, again with it.
        var by = edit.Model.Relations.Where(x => x.Related.Contains(e.Id) && x.Class != IfcClass.RelInterferesElements).Select(x => (x.Class, x.Relating)).ToList();
        var relating = edit.Model.Relations.Where(x => x.Relating == e.Id && x.Class is not (IfcClass.RelInterferesElements or IfcClass.RelVoidsElement or IfcClass.RelFillsElement)).ToList();
        var id = keep ? edit.NewId() : NewIdFor(edit, e);
        if (!keep) edit.Remove(e.Id);
        edit.Add(new Entity(id, cls, e.Name, attrs, e.PredefinedType));
        if (keep) { if (storey != null) Spatial.Contain(edit, storey.Id, id); return id; }
        foreach (var (c, r) in by) if (edit.Model.Get(r) != null) edit.RelateAll(c, r, [id]);
        foreach (var x in relating) if (x.Related.All(r2 => edit.Model.Get(r2) != null)) edit.AddRelation(x with { Id = edit.NewId(), Relating = id });
        if (storey != null && Spatial.StoreyOf(edit.Model, id) == null) Spatial.Contain(edit, storey.Id, id);
        return id;
    }

    /// <summary>The element's own id for the solid that takes its place (its GlobalId kept), when nothing else needs it.</summary>
    static string NewIdFor(IEdit edit, Entity e) => e.Id;
}
