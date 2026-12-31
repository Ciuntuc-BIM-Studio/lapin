using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// Parts that follow a master sketch (docs/plan-sketch-regions-parts.md §3, stage R3): <c>studio.partsFromRegions</c> makes parts
/// from regions picked on a plan's lines (one part of them all, a part each, a part per group, or bodies added to a part), each
/// part's sketch a copy of the master's lines kept linked (<c>master: {viewId, origin, ids, publish}</c>): after every command that
/// changed the master's lines or its constraints (<see cref="MasterFollow"/>), every linked part's sketch is written again from
/// them, in the same undo step, the parts' and placed parts' GlobalIds kept; its bodies find their regions again (stage R2's
/// regions: a point and the lines round it), a region lost a Problem of the part. The master's dimensions published become the
/// parts' parameters, their defaults read from the master. <c>studio.unlinkPartMaster</c> lets a part go (its sketch its own),
/// <c>studio.repickPartRegions</c> picks a body's regions again on its master.
/// </summary>
public static partial class PartSketches
{
    const string MasterKey = "master";

    /// <summary>The draft classes a part's sketch takes from its master.</summary>
    static bool MasterTakes(Shape s) => s is Line or Polyline or Spline or Circle or Arc || s is Ellipse { Whole: true };

    /// <summary>
    /// A master's lines as a part's sketch's shapes, moved by <paramref name="origin"/> (the part's own origin on the master): each
    /// draft keeps the shape id it was given (<paramref name="ids"/>, draft id → shape id), a new draft takes the next <c>m</c>N.
    /// </summary>
    static JsonArray MasterShapes(IModelView m, string viewId, Vec2 origin, JsonObject ids)
    {
        var o = new JsonArray();
        var used = ids.Select(kv => (string?)kv.Value).OfType<string>().ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var d in Drafts.On(m, viewId))
        {
            if (d.Attrs["heights"] != null || d.Attrs["hatch"] != null || Drafts.ShapeOf(d) is not { } sh || !MasterTakes(sh)) continue;
            var id = (string?)ids[d.Id] ?? Next(used, "m");
            if (ids[d.Id] == null) { ids[d.Id] = id; used.Add(id); }
            seen.Add(d.Id);
            o.Add((JsonNode)ShapeJson(id, Geo.Translate(sh, origin * -1)));
        }
        foreach (var gone in ids.Select(kv => kv.Key).Where(k => !seen.Contains(k)).ToList()) ids.Remove(gone);
        return o;
    }

    /// <summary>A master view's constraints by id (its <see cref="SketchConstraints.Class"/> carrier's).</summary>
    static Dictionary<string, JsonObject> MasterConstraints(IModelView m, string viewId) =>
        (m.OfClass(SketchConstraints.Class).FirstOrDefault(e => e.Str("viewId") == viewId)?.Attrs["constraints"] as JsonArray ?? [])
            .OfType<JsonObject>().Where(c => (string?)c["id"] != null).ToDictionary(c => (string)c["id"]!, StringComparer.Ordinal);

    /// <summary>A published dimension's value on the master now; null when it is gone or has no value.</summary>
    static double? Published(Dictionary<string, JsonObject> cs, string? constraint) =>
        constraint != null && cs.TryGetValue(constraint, out var c) ? Json.Number(c["value"]) : null;

    /// <summary>
    /// <c>{picks: [{viewId, point}…], depth, how?: one | each | groups | into, groups?: [[pick index…]…], partId? (into), name?,
    /// ifcClass?, publish?: [{constraint, name}…], place?: bool}</c>: parts from regions of a plan's lines, linked to them. <c>each</c>
    /// (the default) a part for each outline the regions merge into, <c>groups</c> a part per group of picks, <c>one</c> one part
    /// with a body each, <c>into</c> bodies added to a part. Each new part is placed where its regions are (unless <c>place</c> is
    /// false). One undo step. Returns <c>{parts: [{id, instance?, bodies}]}</c>.
    /// </summary>
    public static JsonNode? PartsFromRegions(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var picks = (a["picks"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (picks.Count == 0) throw new CommandException("Pick a region first: click inside a closed outline.");
        if (picks.Select(p => (string?)p["viewId"]).Distinct().ToList() is not [{ Length: > 0 } viewId])
            throw new CommandException("The regions are picked on one sketch: a plan's lines.");
        var view = Views.Find(m, viewId) ?? throw new CommandException("There is no such view.");
        if ((view.Str("kind") ?? "plan") != "plan" || view.Attrs[Key] != null)
            throw new CommandException("Parts follow the lines of a plan for now: pick the regions on a plan or on the level.");
        var sp = Sketches.PlaneOf(m, view) ?? throw new CommandException("The view has no plane.");
        var at = StudioModule.RegionPoints(m, viewId, picks);
        var how = ((string?)a["how"])?.Trim().ToLowerInvariant() is { Length: > 0 } hw ? hw : "each";
        if (how is not ("one" or "each" or "groups" or "into")) throw new CommandException($"„{how}” is not One, Each, Groups or Into.");
        var depth = a["depth"]?.DeepClone() ?? throw new CommandException("How deep: give the parts' depth (a number or a formula of the published names).");

        // The regions on the master now, in its coordinates.
        var master = new List<(string Id, Shape Shape)>();
        foreach (var d in Drafts.On(m, viewId))
            if (d.Attrs["heights"] == null && d.Attrs["hatch"] == null && Drafts.ShapeOf(d) is { } sh && MasterTakes(sh)) master.Add((d.Id, sh));
        var found = at.Select((p, i) => RegionOf(master, p) ?? throw new CommandException(at.Count == 1 ? "There is no closed region there." : $"Region {i + 1} is no longer a closed region: pick it again.")).ToList();

        // Which picks go together.
        var groups = new List<List<int>>();
        if (how == "groups")
        {
            foreach (var g in (a["groups"] as JsonArray ?? []).OfType<JsonArray>())
            {
                var list = g.Select(x => Json.Number(x) is { } n ? (int)n : -1).ToList();
                if (list.Count == 0) continue;
                if (list.Any(i => i < 0 || i >= at.Count)) throw new CommandException("A group names the picks by their order, from 0.");
                groups.Add(list);
            }
            var grouped = groups.SelectMany(g => g).ToHashSet();
            if (groups.Count == 0) throw new CommandException("Groups: gather the picks in groups first (G starts a new one).");
            foreach (var i in Enumerable.Range(0, at.Count).Where(i => !grouped.Contains(i))) groups.Add([i]);
        }
        else
        {
            var profiles = SketchRegions.Merge([.. found.Select(x => new SketchRegions.Picked(x.Outer, [.. x.Holes.Select(h => (IReadOnlyList<Vec2>)h)]))]);
            foreach (var pr in profiles)
            {
                var inside = Enumerable.Range(0, found.Count).Where(i => Polygon2.Contains(pr.Outer, Polygon2.InteriorPoint(found[i].Outer))).ToList();
                if (inside.Count > 0) groups.Add(inside);
            }
        }

        // The published dimensions: the parts' parameters, read from the master.
        var cs = MasterConstraints(m, viewId);
        var publish = new JsonArray();
        var pars = new JsonArray();
        // "all": every driving dimension with a value, D1, D2… in the master's order.
        var asked = a["publish"] is JsonValue pa && pa.TryGetValue<string>(out var pw) && pw == "all"
            ? [.. cs.Values.Where(c => SketchConstraints.ValueKinds.Contains((string?)c["kind"]) && (c["driving"] is not JsonValue dv || !dv.TryGetValue<bool>(out var dr) || dr) && Json.Number(c["value"]) != null)
                .Select((c, i) => new JsonObject { ["constraint"] = (string?)c["id"], ["name"] = $"D{i + 1}" })]
            : (a["publish"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        foreach (var pb in asked)
        {
            var cid = (string?)pb["constraint"];
            var key = ((string?)pb["name"])?.Trim() ?? "";
            if (Published(cs, cid) is not { } v) throw new CommandException($"„{cid}” is not a dimension of the master with a value.");
            if (key.Length == 0 || !char.IsLetter(key[0]) || !key.All(c => char.IsLetterOrDigit(c) || c == '_')) throw new CommandException($"„{key}” is not a parameter's name: letters, digits and _.");
            publish.Add((JsonNode)new JsonObject { ["constraint"] = cid, ["key"] = key });
            pars.Add((JsonNode)new JsonObject { ["key"] = key, ["kind"] = ValueIsAngle(cs[cid!]) ? "angle" : "length", ["default"] = v, ["published"] = true });
        }

        var baseName = ((string?)a["name"])?.Trim() is { Length: > 0 } nm ? nm : null;
        var made = new JsonArray();
        JsonObject Sketch(Vec2 origin, string id)
        {
            var ids = new JsonObject();
            var link = new JsonObject { ["viewId"] = viewId, ["origin"] = new JsonArray(origin.X, origin.Y), ["ids"] = ids };
            if (publish.Count > 0) link["publish"] = publish.DeepClone();
            return new JsonObject { ["id"] = id, ["name"] = "Master", ["plane"] = "xy", ["shapes"] = MasterShapes(m, viewId, origin, ids), [MasterKey] = link };
        }
        JsonArray Regions(IEnumerable<int> g, Vec2 origin, JsonObject sketch)
        {
            var shapes = ShapesOf(sketch);
            return RegionsJson(g.Select(i => at[i] - origin).Select(p => (p, RegionOf(shapes, p)?.Ids ?? new SortedSet<string>(StringComparer.Ordinal))));
        }
        JsonObject Body(string name, JsonArray regions, string sketchId)
        {
            var b = new JsonObject { ["name"] = name, ["sketch"] = sketchId, ["regions"] = regions, ["depth"] = depth.DeepClone() };
            return b;
        }

        if (how == "into")
        {
            var (type, def) = PartOf(m, (string?)a["partId"]);
            var instance = m.Get((string?)a["partId"] ?? "") is { } ie && Parts.IsInstance(ie) ? ie : null;
            var sketches = def["sketches"] as JsonArray ?? (JsonArray)(def["sketches"] = new JsonArray());
            var sk = sketches.OfType<JsonObject>().FirstOrDefault(s => (string?)s[MasterKey]?["viewId"] == viewId);
            if (sk == null)
            {
                // Its origin on the master: where the part stands (turned, it cannot follow a plan's lines yet).
                if (instance == null) throw new CommandException("Into a part: select a placed part, so its origin on the plan is known.");
                if (Math.Abs(Json.Number(instance.Attrs["rotation"]) ?? 0) > 1e-9 || instance.Attrs["mirror"] != null)
                    throw new CommandException($"„{instance.Name}” is turned or mirrored: a part follows a plan's lines placed square for now.");
                var pos = instance.Attrs["at"] as JsonArray;
                var origin = new Vec2(Json.Number(pos?[0]) ?? 0, Json.Number(pos?[1]) ?? 0);
                var used = sketches.OfType<JsonObject>().Select(s => (string?)s["id"]).OfType<string>().ToList();
                sk = Sketch(origin, Next(used, "s"));
                sketches.Add((JsonNode)sk);
            }
            var link = (JsonObject)sk[MasterKey]!;
            var o = new Vec2(Json.Number(link["origin"]?[0]) ?? 0, Json.Number(link["origin"]?[1]) ?? 0);
            var names = Bodies(def).Select(b => b.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var list = def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray());
            var added = new JsonArray();
            foreach (var g in groups)
            {
                var name = baseName is { } bn && !names.Contains(bn) ? bn : null;
                for (var k = names.Count + 1; name == null; k++) if (!names.Contains($"Body {k}")) name = $"Body {k}";
                names.Add(name);
                list.Add((JsonNode)Body(name, Regions(g, o, sk), (string)sk["id"]!));
                added.Add((JsonNode)name);
            }
            Commit(ctx, type, def);
            made.Add((JsonNode)new JsonObject { ["id"] = type.Id, ["bodies"] = added });
            return new JsonObject { ["parts"] = made };
        }

        // New parts: one of them all, or one per group.
        var parts = how == "one" ? [groups.SelectMany(g => g).ToList()] : groups;
        var taken = m.OfClass(Parts.TypeClass).Select(e => e.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var place = a["place"] is not JsonValue pv || !pv.TryGetValue<bool>(out var pl) || pl;
        var k2 = 0;
        foreach (var part in parts)
        {
            k2++;
            // The part's origin: the lower left corner of its regions.
            var pts = part.SelectMany(i => found[i].Outer).ToList();
            var origin = new Vec2(pts.Min(p => p.X), pts.Min(p => p.Y));
            var sk = Sketch(origin, "master");
            var bodies = new JsonArray();
            if (how == "one")
                foreach (var g in groups) bodies.Add((JsonNode)Body($"Body {bodies.Count + 1}", Regions(g, origin, sk), "master"));
            else bodies.Add((JsonNode)Body("Body", Regions(part, origin, sk), "master"));
            var def = new JsonObject { ["sketches"] = new JsonArray(sk), ["bodies"] = bodies };
            if (pars.Count > 0) def["params"] = pars.DeepClone();
            if ((string?)a["ifcClass"] is { Length: > 3 } cls) def["ifcClass"] = cls;
            PartBodies.Use(ctx.Services);
            var checkedDef = Parts.Check(def);
            var name = baseName ?? "Part from regions";
            if (parts.Count > 1) name = $"{name} {k2}";
            var free = name;
            for (var n = 2; taken.Contains(free); n++) free = $"{name} ({n})";
            taken.Add(free);
            var type = new Entity(ctx.NewId(), Parts.TypeClass, free, new JsonObject { ["def"] = checkedDef });
            ctx.Add(type);
            var o = new JsonObject { ["id"] = type.Id, ["bodies"] = new JsonArray([.. bodies.OfType<JsonObject>().Select(b => (JsonNode)(string)b["name"]!)]) };
            if (place)
                o["instance"] = (string?)Parts.Place(ctx, new JsonObject { ["typeId"] = type.Id, ["storeyId"] = sp.StoreyId, ["at"] = new JsonArray(origin.X, origin.Y) }, type)!["id"];
            made.Add((JsonNode)o);
        }
        return new JsonObject { ["parts"] = made };
    }

    static bool ValueIsAngle(JsonObject c) => (string?)c["kind"] == "angle";

    /// <summary>
    /// A part's sketches linked to <paramref name="viewIds"/> written again from their masters, and their published parameters'
    /// defaults; true when the definition changed.
    /// </summary>
    static bool Refresh(IModelView m, JsonObject def, IReadOnlySet<string> viewIds)
    {
        var changed = false;
        foreach (var sk in SketchesOf(def).OfType<JsonObject>())
        {
            if (sk[MasterKey] is not JsonObject link || (string?)link["viewId"] is not { } vid || !viewIds.Contains(vid)) continue;
            var ids = link["ids"] as JsonObject ?? (JsonObject)(link["ids"] = new JsonObject());
            var before = ids.ToJsonString();
            var o = new Vec2(Json.Number(link["origin"]?[0]) ?? 0, Json.Number(link["origin"]?[1]) ?? 0);
            var shapes = MasterShapes(m, vid, o, ids);
            if (!JsonNode.DeepEquals(shapes, sk["shapes"]) || before != ids.ToJsonString()) { sk["shapes"] = shapes; changed = true; }
            if (link["publish"] is JsonArray pub && pub.Count > 0)
            {
                var cs = MasterConstraints(m, vid);
                foreach (var p in pub.OfType<JsonObject>())
                {
                    if (Published(cs, (string?)p["constraint"]) is not { } v) continue;
                    var par = PartParams.ParamsOf(def).FirstOrDefault(x => string.Equals((string?)x["key"], (string?)p["key"], StringComparison.OrdinalIgnoreCase));
                    if (par != null && Json.Number(par["default"]) is var cur && (cur == null || Math.Abs(cur.Value - v) > 1e-12)) { par["default"] = v; changed = true; }
                }
            }
        }
        return changed;
    }

    /// <summary>Whether a part has a sketch linked to a master.</summary>
    internal static bool Linked(JsonObject def) => SketchesOf(def).OfType<JsonObject>().Any(s => s[MasterKey] is JsonObject);

    /// <summary>After every command: the parts linked to a master whose lines or constraints it changed, written again from it.</summary>
    internal sealed class MasterFollow : ICommandFollowUp
    {
        public JsonNode? After(ICommandContext ctx, IEdit edit, string command, JsonObject args, JsonNode? result)
        {
            var changes = edit.EntityChanges;
            if (changes.Count == 0) return result;
            var views = new HashSet<string>(StringComparer.Ordinal);
            foreach (var c in changes)
                foreach (var e in new[] { c.Before, c.After })
                    if (e != null && (e.Class == IfcClass.Annotation || e.Class == SketchConstraints.Class) && e.Str("viewId") is { } v) views.Add(v);
            if (views.Count == 0) return result;
            var m = ctx.Model;
            List<string>? refreshed = null;
            foreach (var type in m.OfClass(Parts.TypeClass).ToList())
            {
                if (Parts.DefOf(type) is not { } d || !Linked(d)) continue;
                var def = (JsonObject)d.DeepClone();
                if (!Refresh(m, def, views)) continue;
                Commit(ctx, type, def);
                (refreshed ??= []).Add(type.Name);
            }
            if (refreshed == null) return result;
            var told = new JsonArray([.. refreshed.Select(x => (JsonNode)x)]);
            if (result is JsonObject r) { r["partsFollowed"] = told; return r; }
            return result == null ? new JsonObject { ["partsFollowed"] = told } : result;
        }
    }

    /// <summary><c>{partId}</c>: a part let go of its master, its sketch its own from now on (as Make part from sketch leaves one).</summary>
    public static JsonNode? UnlinkMaster(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartOf(ctx.Model, (string?)a["partId"]);
        var n = 0;
        foreach (var sk in SketchesOf(def).OfType<JsonObject>()) if (sk.Remove(MasterKey)) n++;
        if (n == 0) throw new CommandException($"„{type.Name}” follows no master sketch.");
        foreach (var p in PartParams.ParamsOf(def)) p.Remove("published");
        Commit(ctx, type, def);
        return new JsonObject { ["id"] = type.Id, ["unlinked"] = n };
    }

    /// <summary><c>{partId, body?, picks}</c>: a body's regions picked again on its master (the first body whose region is lost, or the one named).</summary>
    public static JsonNode? RepickRegions(ICommandContext ctx, JsonObject a)
    {
        var m = ctx.Model;
        var (type, def) = PartOf(m, (string?)a["partId"]);
        var values = Parts.Values(def, null);
        var bodies = Bodies(def).Where(b => FromRegions(b.Body)).ToList();
        if (bodies.Count == 0) throw new CommandException($"„{type.Name}” has no body drawn from regions.");
        (string Name, JsonObject Body) target;
        if ((string?)a["body"] is { Length: > 0 } bn)
            target = bodies.FirstOrDefault(b => string.Equals(b.Name, bn, StringComparison.OrdinalIgnoreCase)) is { Body: not null } t ? t : throw new CommandException($"„{type.Name}” has no body „{bn}” drawn from regions.");
        else
        {
            bool Lost((string Name, JsonObject Body) b)
            {
                var sk = Find(def, (string?)b.Body["sketch"]);
                if (sk == null) return true;
                try { RegionOutlines(Solved(sk, values), b.Body, b.Name); return false; }
                catch (CommandException) { return true; }
            }
            target = bodies.FirstOrDefault(Lost) is { Body: not null } l ? l : bodies[0];
        }
        var sketch = Find(def, (string?)target.Body["sketch"]) ?? throw new CommandException($"„{target.Name}”'s sketch is gone.");
        var picks = (a["picks"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (picks.Count == 0) throw new CommandException("Pick the body's regions again: click inside them.");
        List<Vec2> local;
        if (sketch[MasterKey] is JsonObject link)
        {
            var vid = (string)link["viewId"]!;
            if (picks.Any(p => (string?)p["viewId"] != vid)) throw new CommandException("Pick the regions on the part's master sketch.");
            var o = new Vec2(Json.Number(link["origin"]?[0]) ?? 0, Json.Number(link["origin"]?[1]) ?? 0);
            local = [.. StudioModule.RegionPoints(m, vid, picks).Select(p => p - o)];
        }
        else local = [.. picks.Select((p, i) => p["at"] is JsonArray { Count: 2 } uv && Json.Number(uv[0]) is { } u && Json.Number(uv[1]) is { } v ? new Vec2(u, v) : throw new CommandException($"Region {i + 1}: give its point on the sketch [u, v]."))];
        var shapes = Solved(sketch, values);
        var regions = RegionsJson(local.Select((p, i) => (p, RegionOf(shapes, p)?.Ids ?? throw new CommandException(local.Count == 1 ? "There is no closed region there." : $"Region {i + 1} is no longer a closed region: pick it again."))));
        target.Body["regions"] = regions;
        Commit(ctx, type, def);
        return new JsonObject { ["id"] = type.Id, ["body"] = target.Name, ["regions"] = regions.Count };
    }
}
