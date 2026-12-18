using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture.Shell;

/// <summary>One storey of a shell as read: its footprint and where it comes from.</summary>
/// <param name="Storey">The project's storey (its level and height are the project's, never copied).</param>
/// <param name="Cut">The height the body is read at: the storey's level plus its plan's cut height.</param>
/// <param name="Base">What the source leaves at that height.</param>
/// <param name="Rings">The footprint: the base with the storey's edits (its own, or the storey below's).</param>
/// <param name="Own">Whether the storey has edits of its own; else it is "as below".</param>
/// <param name="From">The storey whose edits it takes when it has none of its own (null: none).</param>
public sealed record ShellStorey(Entity Storey, double Cut, List<FootRing> Base, List<FootRing> Rings, bool Own, string? From, JsonArray Edits,
    List<string> Problems, List<FootRing> Terraces, List<FootRing> Cantilevers)
{
    public bool Orthogonal => ShellFootprints.IsOrthogonal(Rings);
    /// <summary>The knives on this storey (the grid's axes first), stage 3.</summary>
    public List<ShellKnife> Knives { get; init; } = [];
    /// <summary>The footprint cut by the knives into cells, stage 3; empty when the footprint is not orthogonal.</summary>
    public List<ShellCell> Cells { get; init; } = [];
    /// <summary>The grid the cells were read on.</summary>
    public ShellKnives.Grid? Grid { get; init; }
    /// <summary>The cells the body does not leave their full height (stage 7: an attic): their clear heights and areas by band.</summary>
    public Dictionary<string, CellHeight> Heights { get; init; } = [];
    /// <summary>The body's upward faces over an attic storey (decision 3755), what its rooms' net areas are worked out under.</summary>
    public List<ClearHeights.Face> TopFaces { get; init; } = [];
}

/// <summary>A shell read: its storeys' footprints, the source's parameters, what is wrong.</summary>
public sealed record ShellRead(string? Id, string Name, JsonObject Spec, List<ShellStorey> Storeys, List<string> Problems, JsonArray Params,
    List<(string Name, double At)> AxesX, List<(string Name, double At)> AxesY)
{
    /// <summary>The roof the body's sloped faces propose (stage 7), or null.</summary>
    public JsonObject? Roof { get; init; }
    /// <summary>The source's solids in the project's frame, before they are cut (what the body in 3D draws, decision 3785).</summary>
    public List<Solid> Bodies { get; init; } = [];
}

/// <summary>
/// The shell (Anvelopă, docs/plan-shell-volume.md, decisions 3668–3669, stage 1): a building's body by storeys, kept in the project
/// only (a <c>LapinShell</c> resource, never written to IFC; what it builds is). Its attributes are its spec:
/// <list type="bullet">
/// <item><c>source</c>: a parametric part, <c>{def, values?, at?: [x, y], z?}</c> (a definition of Studio's part schema kept in the
/// shell) or <c>{partId, values?, at?, z?}</c> (a part of the project); its frame placed at <c>at</c> in plan and <c>z</c> in
/// height (the project's ±0.00 by default). A footprint drawn in plan is a part with one extrusion. A parameter named <c>Top</c>
/// is given the height from <c>z</c> to the top of the highest storey unless the shell's values set it, so a body drawn
/// "to the top" follows the storeys.</item>
/// <item><c>storeys</c>: <c>{storeyId: {edits: [...]}}</c>, the overrides. A storey without an entry is "as below": it takes the
/// edits of the storey under it. An edit is <c>{kind: "push", segment, dir, at, by}</c> (a side moved along its outward
/// normal, found again by its id, else by its facing and where it was) or <c>{kind: "outline", loops}</c> (the storey's own
/// footprint drawn).</item>
/// <item><c>rules</c>: what Build passes on to the space layout's build (wall types, slab).</item>
/// <item><c>built</c>: <c>{hash, layout}</c>, what it last built from, so applying it unchanged rebuilds nothing.</item>
/// </list>
/// The body is cut at each storey's level plus its plan's cut height, as a plan view reads it; the footprints are worked out on
/// every ask, never stored.
/// </summary>
public static class ShellModel
{
    public const string Class = "LapinShell";
    /// <summary>The parameter a source's body may name to reach the top of the highest storey.</summary>
    public const string TopParam = "Top";

    static readonly string[] SpecKeys = ["source", "storeys", "rules", "knives", "axes", "inputs", "assign", "programme", "needs", "edges", "style", "attic", "voids"];
    /// <summary>The keys a shell's spec holds (what <c>applyShell</c> writes and takes away).</summary>
    public static IReadOnlyList<string> Keys => SpecKeys;

    /// <summary>The spec part of a shell's attributes (source, storeys, rules), copied.</summary>
    public static JsonObject SpecOf(Entity e)
    {
        var o = new JsonObject();
        foreach (var k in SpecKeys) if (e.Attrs[k] is { } v) o[k] = v.DeepClone();
        return o;
    }

    /// <summary>A spec as a command gives it: its known keys only, its source checked (a definition as the Parts editor checks one).</summary>
    public static JsonObject Check(JsonNode? n, IModelView m)
    {
        if (n is not JsonObject given) throw new CommandException("A shell is {source, storeys?, rules?}.");
        var o = new JsonObject();
        o["source"] = CheckSource(given["source"], m);
        var storeys = new JsonObject();
        if (given["storeys"] is JsonObject gs)
            foreach (var (id, v) in gs)
            {
                if (m.Get(id) is not { Class: IfcClass.BuildingStorey }) continue; // a storey deleted since: its overrides go with it
                if (v is not JsonObject so || so["edits"] is not JsonArray edits) throw new CommandException("A storey's overrides are {edits: [...]}.");
                storeys[id] = new JsonObject { ["edits"] = new JsonArray([.. edits.Select(CheckEdit)]) };
            }
        o["storeys"] = storeys;
        if (given["rules"] is JsonObject rules) o["rules"] = rules.DeepClone();
        CheckKnives(given, o, m);
        return o;
    }

    /// <summary>The knives (stage 3) and what goes with them: <c>axes</c> (false: the grid's axes do not cut), <c>inputs</c> (the notebook's values), checked.</summary>
    static void CheckKnives(JsonObject given, JsonObject o, IModelView m)
    {
        if (given["knives"] is JsonArray knives && knives.Count > 0)
        {
            var list = new JsonArray();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var k in knives)
            {
                var c = ShellKnives.Check(k);
                if (!ids.Add((string)c["id"]!)) throw new CommandException($"Two knives are called {(string)c["id"]!}.");
                if (c["storeys"] is JsonArray st)
                {
                    var kept = st.Where(x => m.Get((string?)x ?? "") is { Class: IfcClass.BuildingStorey }).Select(x => (JsonNode)(string)x!).ToArray();
                    if (kept.Length == 0) continue; // its storeys deleted since: it goes with them
                    c["storeys"] = new JsonArray(kept);
                }
                list.Add((JsonNode)c);
            }
            // A reference that closes a loop is refused, naming it (decision 3848).
            foreach (var k in list.OfType<JsonObject>())
                if (ShellRefs.Loop(list, (string)k["id"]!) is { } loop)
                    throw new CommandException($"{ShellRefs.LoopText(loop)}: a line cannot follow what follows it.");
            if (list.Count > 0) o["knives"] = list;
        }
        if (given["axes"] is JsonValue av && av.TryGetValue<bool>(out var axes) && !axes) o["axes"] = false;
        if (given["inputs"] is JsonObject inputs)
        {
            var io = new JsonObject();
            foreach (var (k, v) in inputs) if (Json.Number(v) is { } d && double.IsFinite(d)) io[k] = d;
            if (io.Count > 0) o["inputs"] = io;
        }
        ShellRooms.Check(given, o, m);
        // The attic's limits (stage 7): the user's, over Lapin's indicative 1.80 and 2.20 m.
        if (given["attic"] is JsonObject attic)
        {
            var ao = new JsonObject();
            foreach (var k in new[] { "low", "high" }) if (Json.Number(attic[k]) is { } v && v > 0 && v < 10) ao[k] = Math.Round(v, 3);
            if (ao["low"] is { } lo && ao["high"] is { } hi && (double)lo > (double)hi) throw new CommandException("The attic's lower limit is under its higher one.");
            // The share of each band a room's net area counts (decision 3755): Lapin's indicative low 0, reduced 1, the user's own over them.
            if (attic["count"] is JsonObject count)
            {
                var co = new JsonObject();
                foreach (var k in new[] { "low", "reduced" })
                    if (Json.Number(count[k]) is { } v) co[k] = v >= 0 && v <= 1 ? Math.Round(v, 4) : throw new CommandException($"The share of the {k} band a room counts is between 0 and 1, not {v}.");
                if (co.Count > 0) ao["count"] = co;
            }
            if (ao.Count > 0) o["attic"] = ao;
        }
        // Double heights (stage 7): {storeyId: [cellId]}, cells of a storey left open to the room below (a void in its floor).
        if (given["voids"] is JsonObject voids)
        {
            var vo = new JsonObject();
            foreach (var (sid, cells) in voids)
                if (m.Get(sid) is { Class: IfcClass.BuildingStorey } && cells is JsonArray ca && ca.Count > 0)
                    vo[sid] = new JsonArray([.. ca.Select(x => (string?)x).Where(x => x is { Length: > 0 }).Distinct().Select(x => (JsonNode)x!)]);
            if (vo.Count > 0) o["voids"] = vo;
        }
    }

    static JsonObject CheckSource(JsonNode? n, IModelView m)
    {
        if (n is not JsonObject s) throw new CommandException("A shell's source is a part: {def} or {partId}.");
        var o = new JsonObject();
        if ((string?)s["partId"] is { Length: > 0 } partId)
        {
            if (m.Get(partId) is not { } part || part.Attrs["def"] is not JsonObject) throw new CommandException("The shell's source is no part of the project.");
            o["partId"] = partId;
        }
        else if (s["def"] is JsonObject def)
            o["def"] = PartBodySource.Current is { } parts ? parts.Check(def) : CheckPlainDef(def);
        else throw new CommandException("A shell's source is a part: {def} or {partId}.");
        if (s["values"] is JsonObject values)
        {
            var vo = new JsonObject();
            foreach (var (k, v) in values)
                if (v is JsonValue jv && (jv.TryGetValue<double>(out _) || jv.TryGetValue<bool>(out _) || jv.TryGetValue<string>(out _))) vo[k] = v.DeepClone();
            if (vo.Count > 0) o["values"] = vo;
        }
        if (s["at"] is JsonArray { Count: 2 } at && Json.Number(at[0]) is { } ax && Json.Number(at[1]) is { } ay) o["at"] = new JsonArray(ax, ay);
        if (Json.Number(s["z"]) is { } z) o["z"] = z;
        return o;
    }

    static JsonNode CheckEdit(JsonNode? n)
    {
        if (n is not JsonObject e) throw new CommandException("An edit is {kind: push | outline, …}.");
        switch ((string?)e["kind"])
        {
            case "push":
                if (Json.Number(e["by"]) is not { } by || !double.IsFinite(by)) throw new CommandException("A push says how far: by, in metres.");
                if ((string?)e["dir"] is not ("N" or "S" or "E" or "W")) throw new CommandException("A push names the way its side faced: N, S, E or W.");
                var pe = new JsonObject
                {
                    ["kind"] = "push", ["segment"] = (string?)e["segment"] ?? "", ["dir"] = (string)e["dir"]!,
                    ["at"] = e["at"] is JsonArray { Count: 2 } at ? new JsonArray(Json.Number(at[0]) ?? 0, Json.Number(at[1]) ?? 0) : new JsonArray(0, 0),
                    ["by"] = Math.Round(by, 6),
                };
                // Part of the side only (decision 3751): from, to along it.
                if (Json.Number(e["from"]) is { } pf && Json.Number(e["to"]) is { } pt && double.IsFinite(pf) && double.IsFinite(pt)) { pe["from"] = Math.Round(Math.Min(pf, pt), 6); pe["to"] = Math.Round(Math.Max(pf, pt), 6); }
                return pe;
            case "outline":
                var loops = Loops(e["loops"]);
                if (loops.Count == 0 || ShellFootprints.FromLoops(loops).Count == 0) throw new CommandException("An outline has a ring of three corners at least, with an area.");
                return new JsonObject { ["kind"] = "outline", ["loops"] = LoopsJson(loops) };
            default:
                throw new CommandException("An edit is a push or an outline.");
        }
    }

    /// <summary>A definition read without Studio: bodies of corners on the plan (xy), their depth and offset numbers or formulas of the parameters' defaults.</summary>
    static JsonObject CheckPlainDef(JsonObject def)
    {
        if (def["bodies"] is not JsonArray { Count: > 0 } bodies || bodies.Any(b => b is not JsonObject bo || bo["points"] is not JsonArray { Count: >= 3 }))
            throw new CommandException("Without Studio, a shell's body is drawn by its corners.");
        return (JsonObject)def.DeepClone();
    }

    public static List<IReadOnlyList<Vec2>> Loops(JsonNode? n) =>
        n is JsonArray arr
            ? [.. arr.OfType<JsonArray>().Select(l => (IReadOnlyList<Vec2>)l.Select(Args.PointOf).ToList()).Where(l => l.Count >= 3)]
            : [];

    public static JsonArray LoopsJson(IEnumerable<IReadOnlyList<Vec2>> loops) =>
        new([.. loops.Select(l => (JsonNode)new JsonArray([.. l.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]))]);

    // ─── The source ──────────────────────────────────────────────────────

    /// <summary>A plain definition for a footprint drawn in plan: its corners, pushed up to the top of the highest storey (<see cref="TopParam"/>).</summary>
    public static JsonObject DefFromOutline(IReadOnlyList<IReadOnlyList<Vec2>> loops, double top)
    {
        var outer = loops[0];
        var body = new JsonObject
        {
            ["name"] = "Body", ["plane"] = "xy",
            ["points"] = new JsonArray([.. outer.Select(p => (JsonNode)new JsonArray(Math.Round(p.X, 6), Math.Round(p.Y, 6)))]),
            ["depth"] = TopParam,
        };
        return new JsonObject
        {
            ["params"] = new JsonArray(TopJson(top)),
            ["bodies"] = new JsonArray(body),
        };
    }

    /// <summary>A rectangle W × D from the source's origin, to the top of the highest storey: the shell a new one starts from.</summary>
    public static JsonObject DefRectangle(double w, double d, double top) => new()
    {
        ["params"] = new JsonArray(
            new JsonObject { ["key"] = "W", ["label"] = "Width", ["kind"] = "length", ["default"] = Math.Round(w, 6) },
            new JsonObject { ["key"] = "D", ["label"] = "Depth", ["kind"] = "length", ["default"] = Math.Round(d, 6) },
            TopJson(top)),
        ["bodies"] = new JsonArray(new JsonObject
        {
            ["name"] = "Body", ["plane"] = "xy",
            ["points"] = new JsonArray(new JsonArray(0, 0), new JsonArray("W", 0), new JsonArray("W", "D"), new JsonArray(0, "D")),
            ["depth"] = TopParam,
        }),
    };

    static JsonObject TopJson(double top) => new()
    {
        ["key"] = TopParam, ["label"] = "Height to the top storey", ["kind"] = "length", ["default"] = Math.Round(Math.Max(top, 0.1), 6),
        ["description"] = "Given by the project: from the shell's base to the top of the highest storey.",
    };

    /// <summary>The top of the highest storey above <paramref name="z"/>, from z (m); 3 m when the project has no storey above it.</summary>
    public static double TopOf(IModelView m, double z)
    {
        var tops = Spatial.Storeys(m).Select(s => s.Num("elevation") + s.Num("height", 3)).Where(t => t > z + 1e-6).ToList();
        return tops.Count > 0 ? tops.Max() - z : 3;
    }

    static (JsonObject Def, JsonObject? Values) DefOf(JsonObject source, IModelView m)
    {
        if ((string?)source["partId"] is { Length: > 0 } partId)
            return (m.Get(partId)?.Attrs["def"] as JsonObject ?? throw new CommandException("The shell's source part is gone."), source["values"] as JsonObject);
        return (source["def"] as JsonObject ?? throw new CommandException("The shell has no source."), source["values"] as JsonObject);
    }

    /// <summary>The values the source is built with: the shell's own over the part's defaults, <see cref="TopParam"/> given by the project unless set.</summary>
    static JsonObject ValuesFor(JsonObject def, JsonObject? own, IModelView m, double z)
    {
        var o = own?.DeepClone() as JsonObject ?? new JsonObject();
        var hasTop = (def["params"] as JsonArray ?? []).OfType<JsonObject>().Any(p => (string?)p["key"] == TopParam && p["formula"] == null);
        if (hasTop && !o.ContainsKey(TopParam)) o[TopParam] = Math.Round(TopOf(m, z), 6);
        return o;
    }

    /// <summary>The source's bodies in the project's frame, and its parameters with the values they take.</summary>
    public static (List<Solid> Bodies, JsonArray Params) Source(JsonObject spec, IModelView m, IServices? services)
    {
        var source = spec["source"] as JsonObject ?? throw new CommandException("The shell has no source.");
        var (def, own) = DefOf(source, m);
        var z = Json.Number(source["z"]) ?? 0;
        var at = source["at"] is JsonArray { Count: 2 } a ? new Vec2(Json.Number(a[0]) ?? 0, Json.Number(a[1]) ?? 0) : default;
        var values = ValuesFor(def, own, m, z);
        IReadOnlyList<Solid> local;
        IReadOnlyDictionary<string, double> resolved;
        if (PartBodySource.Current is { } parts)
        {
            resolved = parts.ValuesOf(def, values);
            local = [.. parts.BodiesOf(def, values, services).Select(b => b.Solid)];
        }
        else (local, resolved) = PlainBodies(def, values);
        var shift = new Vec3(at.X, at.Y, z);
        var ps = new JsonArray();
        foreach (var p in (def["params"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var key = (string?)p["key"];
            if (key == null) continue;
            ps.Add((JsonNode)new JsonObject
            {
                ["key"] = key, ["label"] = (string?)p["label"] ?? key, ["kind"] = (string?)p["kind"] ?? "length",
                ["value"] = resolved.TryGetValue(key, out var v) ? Math.Round(v, 6) : null,
                ["default"] = p["default"]?.DeepClone(), ["derived"] = p["formula"] != null,
                ["project"] = key == TopParam && own?.ContainsKey(TopParam) != true,
                ["own"] = own?.ContainsKey(key) == true,
            });
        }
        return ([.. local.Select(s => SolidBuilder.Translate(s, shift))], ps);
    }

    /// <summary>Bodies of corners on the plan read without Studio (numbers, or the parameters' names and simple formulas of them).</summary>
    static (IReadOnlyList<Solid>, IReadOnlyDictionary<string, double>) PlainBodies(JsonObject def, JsonObject values)
    {
        var v = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var p in (def["params"] as JsonArray ?? []).OfType<JsonObject>())
            if ((string?)p["key"] is { } k && Json.Number(p["default"]) is { } d) v[k] = d;
        foreach (var (k, n) in values) if (Json.Number(n) is { } d) v[k] = d;
        double Eval(JsonNode? n)
        {
            if (Json.Number(n) is { } d) return d;
            var (x, error) = Expr.TryEval(n?.ToString() ?? "0", k => v.TryGetValue(k, out var y) ? y : null);
            return x ?? throw new CommandException($"The shell's body: {error}");
        }
        var o = new List<Solid>();
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((string?)b["plane"] is { } plane && plane != "xy") throw new CommandException("Without Studio, a shell's body is drawn on the plan.");
            var pts = (b["points"] as JsonArray ?? []).OfType<JsonArray>().Select(q => new Vec2(Eval(q[0]), Eval(q[1]))).ToList();
            var dz = b["offset"] is JsonArray { Count: 3 } off ? Eval(off[2]) : 0;
            if (Prism.ExtrudeFootprint(pts, dz, Eval(b["depth"])) is { } s) o.Add(s);
        }
        return (o, v);
    }

    // ─── Reading ─────────────────────────────────────────────────────────

    /// <summary>The plan cut a storey is read at, over its level: its floor plan's, else a plan's default.</summary>
    public static double CutHeight(IModelView m, Entity storey) => StoreyPlans.Of(m, storey.Id)?.NumOrNull("cutHeight") ?? Views.DefaultCut;

    /// <summary>The project's grid axes along x (vertical lines, at their x) and along y (horizontal lines, at their y), by name.</summary>
    public static (List<(string Name, double At)> X, List<(string Name, double At)> Y) Axes(IModelView m)
    {
        var xs = new List<(string, double)>();
        var ys = new List<(string, double)>();
        foreach (var g in m.OfClass(IfcClass.Grid))
            foreach (var a in (g.Attrs["axes"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var (p, q) = (Args.PointOf(a["a"]), Args.PointOf(a["b"]));
                var tag = (string?)a["tag"] ?? "?";
                if (Math.Abs(p.X - q.X) < 1e-6) xs.Add((tag, Math.Round(p.X, 6)));
                else if (Math.Abs(p.Y - q.Y) < 1e-6) ys.Add((tag, Math.Round(p.Y, 6)));
            }
        return ([.. xs.OrderBy(x => x.Item2)], [.. ys.OrderBy(x => x.Item2)]);
    }

    /// <summary>A shell read from the project (its own spec) or a spec not yet applied (edit mode's draft).</summary>
    public static ShellRead Read(IModelView m, IServices? services, Entity? shell, JsonObject? spec = null)
    {
        spec ??= shell != null ? SpecOf(shell) : throw new CommandException("Which shell?");
        var problems = new List<string>();
        List<Solid> bodies = [];
        var ps = new JsonArray();
        try { (bodies, ps) = Source(spec, m, services); }
        catch (CommandException ex) { problems.Add(ex.Message); }
        var own = spec["storeys"] as JsonObject ?? new JsonObject();
        var storeys = new List<ShellStorey>();
        ShellStorey? below = null;
        // (bodies: the source's solids, read above; the sloped tops are read from them after the cells.)
        foreach (var st in Spatial.Storeys(m))
        {
            var cut = st.Num("elevation") + CutHeight(m, st);
            var baseRings = bodies.Count > 0 ? ShellFootprints.Cut(bodies, cut) : [];
            var entry = own[st.Id] as JsonObject;
            var edits = entry?["edits"] as JsonArray;
            var hasOutline = edits?.OfType<JsonObject>().Any(e => (string?)e["kind"] == "outline") == true;
            if (baseRings.Count == 0 && !hasOutline) continue;
            var (mine, from) = edits != null ? (edits, (string?)null) : below != null ? (below.Edits, below.Own ? below.Storey.Id : below.From) : (new JsonArray(), null);
            var sp = new List<string>();
            var rings = ApplyEdits(baseRings, mine, sp, st.Name);
            if (rings.Count == 0) continue;
            var terraces = below != null ? ShellFootprints.Subtract(below.Rings, rings) : [];
            var cantilevers = below != null ? ShellFootprints.Subtract(rings, below.Rings) : [];
            var s = new ShellStorey(st, cut, baseRings, rings, edits != null, edits != null ? null : from, (JsonArray)mine.DeepClone(), sp, terraces, cantilevers);
            storeys.Add(s);
            below = s;
        }
        if (bodies.Count > 0 && storeys.Count == 0 && problems.Count == 0) problems.Add("The shell's body reaches no storey's plan cut: the project's storeys are above or below it.");
        var (ax, ay) = Axes(m);
        // The knives on each storey and the cells they cut (stage 3).
        var assign = spec["assign"] as JsonObject;
        for (var i = 0; i < storeys.Count; i++)
        {
            var s = storeys[i];
            var knives = ShellKnives.On(spec, s.Storey.Id, s.Rings, ax, ay, s.Problems, s.Storey.Name);
            // A leaning side or a diagonal knife: the cells are cut polygons (stage 6), built by the shell itself.
            if (!s.Orthogonal || knives.Any(k => k.Dir == 'd'))
            {
                storeys[i] = s with { Knives = knives, Cells = ShellPolygons.Cells(s.Rings, knives, assign?[s.Storey.Id] as JsonObject, ax, ay) };
                continue;
            }
            var (cells, grid) = ShellKnives.Cells(s.Rings, knives, assign?[s.Storey.Id] as JsonObject, ax, ay);
            storeys[i] = s with { Knives = knives, Cells = cells, Grid = grid };
        }
        // Sloped tops (stage 7): each cell's clear height under the body; the roof its sloped faces propose.
        var limits = ShellTops.Limits(spec);
        var faces = bodies.Count > 0 ? ClearHeights.FacesOf(bodies) : [];
        for (var i = 0; i < storeys.Count && bodies.Count > 0; i++)
        {
            var s = storeys[i];
            var level = s.Storey.Num("elevation");
            if (!ShellTops.MayCut(bodies, level, s.Storey.Num("height", 3))) continue;
            var heights = new Dictionary<string, CellHeight>(StringComparer.Ordinal);
            foreach (var c in s.Cells)
                if (ShellTops.Of(faces, c, level, s.Storey.Num("height", 3), limits) is { } h) heights[c.Id] = h;
            if (heights.Count > 0) storeys[i] = s with { Heights = heights, TopFaces = faces };
        }
        var roof = bodies.Count > 0 && storeys.Count > 0 ? ShellTops.Roof(bodies, storeys[^1].Storey.Num("elevation")) : null;
        return new ShellRead(shell?.Id, shell?.Name ?? "Shell", spec, storeys, problems, ps, ax, ay) { Roof = roof, Bodies = bodies };
    }

    /// <summary>The edits replayed on a storey's base, in order; an edit that no longer applies is said and left out.</summary>
    static List<FootRing> ApplyEdits(List<FootRing> rings, JsonArray edits, List<string> problems, string storey)
    {
        foreach (var e in edits.OfType<JsonObject>())
        {
            try
            {
                if ((string?)e["kind"] == "outline") { rings = ShellFootprints.FromLoops(Loops(e["loops"])); continue; }
                if ((string?)e["kind"] != "push") continue;
                var by = Json.Number(e["by"]) ?? 0;
                if (Find(rings, (string?)e["segment"], (string?)e["dir"], e["at"] is JsonArray { Count: 2 } at ? new Vec2(Json.Number(at[0]) ?? 0, Json.Number(at[1]) ?? 0) : null) is not { } side)
                {
                    problems.Add($"On {storey}: a push of the side facing {(string?)e["dir"]} finds no such side any more, so it is left out.");
                    continue;
                }
                rings = Json.Number(e["from"]) is { } f && Json.Number(e["to"]) is { } t
                    ? ShellFootprints.PushPart(rings, side.Ring, side.Side, by, f, t)
                    : ShellFootprints.Push(rings, side.Ring, side.Side, by);
            }
            catch (CommandException ex) { problems.Add($"On {storey}: {ex.Message} The edit is left out."); }
        }
        return rings;
    }

    /// <summary>A segment's id: its ring and side, <c>l0s2</c>.</summary>
    public static string SegmentId(int ring, int side) => $"l{ring}s{side}";

    static (int Ring, int Side)? ParseSegment(string? id)
    {
        if (id is null || id.Length < 4 || id[0] != 'l') return null;
        var s = id.IndexOf('s');
        return s > 1 && int.TryParse(id[1..s], NumberStyles.None, CultureInfo.InvariantCulture, out var r) && int.TryParse(id[(s + 1)..], NumberStyles.None, CultureInfo.InvariantCulture, out var k) ? (r, k) : null;
    }

    /// <summary>
    /// A side found again: by its id when it still faces the same way, else the side facing that way nearest to where it was (a
    /// parameter changed may renumber the sides); null when no side faces that way.
    /// </summary>
    public static (int Ring, int Side)? Find(IReadOnlyList<FootRing> rings, string? segment, string? dir, Vec2? at)
    {
        string? FacingOf(int r, int k) => ShellFootprints.Facing(ShellFootprints.Outward(rings[r].Points[k], rings[r].Points[(k + 1) % rings[r].Points.Count]));
        if (ParseSegment(segment) is { } id && id.Ring < rings.Count && id.Side < rings[id.Ring].Points.Count && FacingOf(id.Ring, id.Side) == dir) return id;
        if (at is not { } p) return null;
        (int, int)? best = null;
        var bestD = double.MaxValue;
        for (var r = 0; r < rings.Count; r++)
            for (var k = 0; k < rings[r].Points.Count; k++)
            {
                if (FacingOf(r, k) != dir) continue;
                var d = Polyline2.SegmentDistance(p, rings[r].Points[k], rings[r].Points[(k + 1) % rings[r].Points.Count]);
                if (d < bestD) { bestD = d; best = (r, k); }
            }
        return best;
    }

    // ─── Edits (pure: a spec in, a spec out) ─────────────────────────────

    /// <summary>
    /// An edit made to a spec, with the shell as read before it (<paramref name="read"/>): nothing in the model changes, so edit mode
    /// works on a draft and the command <c>architecture.editShell</c> on the shell itself. Ops:
    /// <list type="bullet">
    /// <item><c>{op: "push", storeyId, segment, by, above?, from?, to?}</c>: a side moved along its outward normal on that storey (a setback when
    /// negative), or only the part of it between from and to (a step); <c>above</c> (Shift) on every storey above it too, else the storey above keeps what it had;</item>
    /// <item><c>{op: "outline", storeyId, loops, above?}</c>: the storey's own footprint drawn;</item>
    /// <item><c>{op: "reset", storeyId}</c>: back to "as below";</item>
    /// <item><c>{op: "values", values}</c>: the source's parameters (null takes one's own value away);</item>
    /// <item><c>{op: "source", def? | partId?, at?, z?}</c>: the source replaced or moved;</item>
    /// <item><c>{op: "rules", rules}</c>: what Build passes on.</item>
    /// </list>
    /// </summary>
    public static JsonObject Apply(JsonObject spec, JsonObject op, ShellRead read, IModelView m)
    {
        var o = (JsonObject)spec.DeepClone();
        var storeys = o["storeys"] as JsonObject ?? (JsonObject)(o["storeys"] = new JsonObject());
        ShellStorey Storey() => read.Storeys.FirstOrDefault(s => s.Storey.Id == (string?)op["storeyId"])
            ?? throw new CommandException("The shell has no footprint on that storey.");
        List<ShellStorey> Above(ShellStorey s) => [.. read.Storeys.SkipWhile(x => x != s).Skip(1)];
        var above = op["above"] is JsonValue av && av.TryGetValue<bool>(out var ab) && ab;

        void Set(ShellStorey s, JsonNode edit, bool replace)
        {
            var up = Above(s);
            // The storey above, when it was as below: kept as it was (its edits written as its own), unless the edit goes up too.
            if (!above && up.FirstOrDefault() is { Own: false } next) storeys[next.Storey.Id] = new JsonObject { ["edits"] = s.Edits.DeepClone() };
            storeys[s.Storey.Id] = new JsonObject { ["edits"] = replace ? new JsonArray(edit.DeepClone()) : new JsonArray([.. s.Edits.Select(x => x!.DeepClone()), edit.DeepClone()]) };
            if (!above) return;
            foreach (var x in up.Where(x => x.Own))
                storeys[x.Storey.Id] = new JsonObject { ["edits"] = replace ? new JsonArray(edit.DeepClone()) : new JsonArray([.. x.Edits.Select(y => y!.DeepClone()), edit.DeepClone()]) };
        }

        switch ((string?)op["op"])
        {
            case "push":
            {
                var s = Storey();
                var by = Json.Number(op["by"]) is { } b && double.IsFinite(b) ? b : throw new CommandException("How far? by, in metres (negative pushes the side in).");
                if (Math.Abs(by) < 1e-6) return o;
                var side = (string?)op["segment"] is { } seg && Find(s.Rings, seg, FacingOfId(s.Rings, seg), null) is { } f ? f : throw new CommandException("There is no such side on that storey.");
                var (p, q) = (s.Rings[side.Ring].Points[side.Side], s.Rings[side.Ring].Points[(side.Side + 1) % s.Rings[side.Ring].Points.Count]);
                var dir = ShellFootprints.Facing(ShellFootprints.Outward(p, q)) ?? throw new CommandException("Only an orthogonal footprint's sides are pushed or pulled in this stage.");
                // Part of the side (decision 3751): from, to along it (x for a side facing N or S, y for E or W); the whole side otherwise.
                var part = Json.Number(op["from"]) is { } pf && Json.Number(op["to"]) is { } pt ? (Math.Min(pf, pt), Math.Max(pf, pt)) : ((double, double)?)null;
                // Throws, saying why, when it cannot be pushed that far.
                if (part is { } pp) ShellFootprints.PushPart(s.Rings, side.Ring, side.Side, by, pp.Item1, pp.Item2);
                else ShellFootprints.Push(s.Rings, side.Ring, side.Side, by);
                var mid = (p + q) * 0.5;
                var edit = new JsonObject
                {
                    ["kind"] = "push", ["segment"] = SegmentId(side.Ring, side.Side), ["dir"] = dir,
                    ["at"] = new JsonArray(Math.Round(mid.X, 6), Math.Round(mid.Y, 6)), ["by"] = Math.Round(by, 6),
                };
                if (part is { } pq) { edit["from"] = Math.Round(pq.Item1, 6); edit["to"] = Math.Round(pq.Item2, 6); }
                Set(s, edit, replace: false);
                return o;
            }
            case "outline":
            {
                var s = Storey();
                Set(s, CheckEdit(new JsonObject { ["kind"] = "outline", ["loops"] = op["loops"]?.DeepClone() }), replace: true);
                return o;
            }
            case "reset":
            {
                var s = Storey();
                storeys.Remove(s.Storey.Id);
                return o;
            }
            case "values":
            {
                var source = o["source"] as JsonObject ?? throw new CommandException("The shell has no source.");
                var values = source["values"] as JsonObject ?? (JsonObject)(source["values"] = new JsonObject());
                foreach (var (k, v) in op["values"] as JsonObject ?? throw new CommandException("Which values? {values: {W: 12}}."))
                {
                    if (v == null) values.Remove(k);
                    else if (Json.Number(v) is { } d) values[k] = d;
                    else values[k] = v.DeepClone();
                }
                if (values.Count == 0) source.Remove("values");
                return Check(o, m);
            }
            case "source":
            {
                var source = (o["source"] as JsonObject)?.DeepClone() as JsonObject ?? new JsonObject();
                if (op["def"] is JsonObject def) { source["def"] = def.DeepClone(); source.Remove("partId"); }
                if ((string?)op["partId"] is { Length: > 0 } pid) { source["partId"] = pid; source.Remove("def"); }
                if (op["at"] is JsonArray at) source["at"] = at.DeepClone();
                if (op["z"] is JsonNode z) source["z"] = z.DeepClone();
                o["source"] = source;
                return Check(o, m);
            }
            case "rules":
                if (op["rules"] is JsonObject rules) o["rules"] = rules.DeepClone(); else o.Remove("rules");
                return o;
            case "knife":
            {
                var knives = o["knives"] as JsonArray ?? (JsonArray)(o["knives"] = new JsonArray());
                var k = new JsonObject { ["id"] = (string?)op["id"] is { Length: > 0 } given ? given : ShellKnives.NextId(knives), ["dir"] = (string?)op["dir"] };
                foreach (var key in new[] { "axis", "offset", "value", "at", "from", "to", "a", "b", "exact", "ref", "lock" }) if (op[key] is { } v) k[key] = v.DeepClone();
                var every = op["every"] is JsonValue ev && ev.TryGetValue<bool>(out var eb) && eb;
                k["storeys"] = op["storeys"] is JsonArray st ? st.DeepClone()
                    : every ? "all"
                    : (string?)op["storeyId"] is { Length: > 0 } sid ? new JsonArray(sid)
                    : throw new CommandException("On which storey? storeyId, or every: true.");
                if (knives.OfType<JsonObject>().Any(x => (string?)x["id"] == (string?)k["id"])) throw new CommandException($"There is a knife {(string?)k["id"]} already.");
                knives.Add((JsonNode)ShellKnives.Check(k));
                return Check(o, m);
            }
            case "moveKnife":
            {
                var k = KnifeSpec(o, op);
                var dir = ((string?)k["dir"] ?? "x")[0];
                var axes = dir == 'x' ? read.AxesX : read.AxesY;
                var to = Json.Number(op["to"]);
                if ((string?)op["bind"] is { Length: > 0 } bind)
                {
                    if (axes.All(a => a.Name != bind)) throw new CommandException($"There is no axis {bind} across {dir}.");
                    k["axis"] = bind;
                    foreach (var key in new[] { "offset", "value", "at", "ref", "lock" }) k.Remove(key);
                }
                else if (to is not { } t || !double.IsFinite(t)) throw new CommandException("Where to? to, in metres.");
                else if (op["detach"] is JsonValue dv && dv.TryGetValue<bool>(out var detach) && detach)
                {
                    foreach (var key in new[] { "axis", "offset", "value", "ref", "lock" }) k.Remove(key);
                    k["at"] = ShellKnives.Snap(t, k["exact"] != null);
                }
                else if ((string?)k["ref"] is { Length: > 0 })
                {
                    // Following another knife or a side (decision 3848): dragged, its offset from it changes (the parent stays).
                    var here = Here(read, op, (string)k["id"]!) ?? throw new CommandException($"The knife {(string?)k["id"]} is not placed on any storey.");
                    var off = Math.Round(t - here.ParentAt!.Value, 4);
                    if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
                }
                else if (k["value"] != null)
                    throw new CommandException($"The knife {(string?)k["id"]} is where the notebook's value {(string?)k["value"]} puts it: change the value, or drag with Alt to detach it.");
                else if ((string?)k["axis"] is { } axis && axes.Any(a => a.Name == axis))
                {
                    var at = axes.First(a => a.Name == axis).At;
                    var off = Math.Round(t - at, 2);
                    if (Math.Abs(off) < 1e-9) k.Remove("offset"); else k["offset"] = off;
                }
                else { k.Remove("axis"); k.Remove("offset"); k["at"] = ShellKnives.Snap(t, k["exact"] != null); }
                return Check(o, m);
            }
            case "setKnife":
            {
                var k = KnifeSpec(o, op);
                // Given an axis and no offset, a knife stays where it is: its offset from the axis is where it was.
                if ((string?)op["axis"] is { Length: > 0 } newAxis && newAxis != (string?)k["axis"] && !op.ContainsKey("offset") && k["value"] == null
                    && read.Storeys.SelectMany(s => s.Knives).FirstOrDefault(x => x.Id == (string?)k["id"]) is { } was
                    && (was.Dir == 'x' ? read.AxesX : read.AxesY).FirstOrDefault(a => a.Name == newAxis) is { Name: not null } ax2)
                    op = new JsonObject(op.Select(kv => KeyValuePair.Create(kv.Key, kv.Value?.DeepClone()))) { ["offset"] = Math.Round(was.At - ax2.At, 4) };
                // A reference to a knife or a side given without an offset: it stays where it is, its offset from that parent (decision 3848).
                if ((string?)op["ref"] is { Length: > 0 } newRef && newRef != (string?)k["ref"] && !op.ContainsKey("offset")
                    && Here(read, op, (string?)k["id"] ?? "") is { } was2 && ParentAt(read, op, was2, newRef) is { } pAt)
                    op = new JsonObject(op.Select(kv => KeyValuePair.Create(kv.Key, kv.Value?.DeepClone()))) { ["offset"] = Math.Round(was2.At - pAt, 4) };
                foreach (var key in new[] { "axis", "offset", "value", "at", "storeys", "from", "to", "a", "b", "exact", "ref", "lock" })
                    if (op.ContainsKey(key)) { if (op[key] is null) k.Remove(key); else k[key] = op[key]!.DeepClone(); }
                // One reference at a time: a ref given drops the axis, value and place; an axis, value or place given drops the ref.
                if (op["ref"] is JsonValue) foreach (var key in new[] { "axis", "value", "at" }) k.Remove(key);
                else if (op["axis"] is JsonValue || op["value"] is JsonValue || op["at"] is JsonValue) k.Remove("ref");
                if (op["every"] is JsonValue ev && ev.TryGetValue<bool>(out var every))
                    k["storeys"] = every ? "all" : (string?)op["storeyId"] is { Length: > 0 } sid ? new JsonArray(sid) : k["storeys"]?.DeepClone();
                if (k["axis"] == null && k["value"] == null && k["at"] == null && k["ref"] == null)
                {
                    // Detached from its axis or value: it stays where it was, free.
                    var here = read.Storeys.SelectMany(s => s.Knives).FirstOrDefault(x => x.Id == (string?)k["id"]);
                    k["at"] = here?.At ?? 0;
                    k.Remove("offset");
                }
                return Check(o, m);
            }
            case "deleteKnife":
            {
                var id = (string?)op["id"];
                if (id?.StartsWith("ax.", StringComparison.Ordinal) == true) throw new CommandException("A grid axis cuts every storey by itself: move or delete the axis, or turn the axes off (axes: false).");
                var knives = o["knives"] as JsonArray ?? [];
                var k = knives.OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id) ?? throw new CommandException("There is no such knife.");
                knives.Remove(k);
                // The knives that followed it keep their place, measured from what it followed (decision 3848).
                ShellRefs.Reparent(knives, k);
                foreach (var x in knives.OfType<JsonObject>())
                {
                    if ((string?)x["from"] == id) x.Remove("from");
                    if ((string?)x["to"] == id) x.Remove("to");
                }
                if (knives.Count == 0) o.Remove("knives");
                return Check(o, m);
            }
            case "dropStorey":
                return ShellAddStorey.Drop(o, (string?)op["storeyId"] ?? throw new CommandException("Which storey? storeyId."));
            case "lock":
            case "unlock":
            case "setDim":
                return ShellDims.Apply(o, op, read, m);
            case "axes":
                if (op["on"] is JsonValue on && on.TryGetValue<bool>(out var axesOn) && !axesOn) o["axes"] = false; else o.Remove("axes");
                return o;
            case "inputs":
            {
                var inputs = o["inputs"] as JsonObject ?? (JsonObject)(o["inputs"] = new JsonObject());
                foreach (var (k, v) in op["inputs"] as JsonObject ?? throw new CommandException("Which values? {inputs: {hall_w: 1.2}}."))
                {
                    if (v == null) inputs.Remove(k);
                    else if (Json.Number(v) is { } d && double.IsFinite(d)) inputs[k] = d;
                    else throw new CommandException($"The value {k} is a number (metres).");
                }
                if (inputs.Count == 0) o.Remove("inputs");
                return o;
            }
            default:
                if (ShellRooms.Apply(o, op, read) is { } rooms) return Check(rooms, m);
                throw new CommandException("An edit is push, outline, reset, values, source, rules, knife, moveKnife, setKnife, deleteKnife, lock, unlock, setDim, axes, inputs, room, deleteRoom, assign, needs or edge.");
        }
    }

    static JsonObject KnifeSpec(JsonObject spec, JsonObject op)
    {
        var id = (string?)op["id"];
        if (id?.StartsWith("ax.", StringComparison.Ordinal) == true) throw new CommandException("A grid axis is a knife of its own: move the axis itself.");
        return (spec["knives"] as JsonArray ?? []).OfType<JsonObject>().FirstOrDefault(x => (string?)x["id"] == id) ?? throw new CommandException("There is no such knife.");
    }

    /// <summary>A knife as read on the op's storey (<c>storeyId</c>), else on the lowest storey it is on; null when on none.</summary>
    internal static ShellKnife? Here(ShellRead read, JsonObject op, string id) =>
        read.Storeys.FirstOrDefault(s => s.Storey.Id == (string?)op["storeyId"])?.Knives.FirstOrDefault(k => k.Id == id)
        ?? read.Storeys.SelectMany(s => s.Knives).FirstOrDefault(k => k.Id == id);

    /// <summary>Where a parent (<c>ax.B</c>, a knife, a side) lies across a knife's direction on the storey the knife is read on.</summary>
    internal static double? ParentAt(ShellRead read, JsonObject op, ShellKnife here, string parent)
    {
        var s = read.Storeys.FirstOrDefault(x => x.Storey.Id == (string?)op["storeyId"] && x.Knives.Any(k => k.Id == here.Id))
            ?? read.Storeys.FirstOrDefault(x => x.Knives.Any(k => k.Id == here.Id));
        if (s == null) return null;
        if (ShellRefs.IsSide(parent)) return ShellRefs.SideAt(s.Rings, parent, here.Dir)?.At;
        if (parent.StartsWith("ax.", StringComparison.Ordinal))
            return (here.Dir == 'x' ? read.AxesX : read.AxesY).FirstOrDefault(a => a.Name == parent[3..]) is { Name: not null } ax ? ax.At : null;
        return s.Knives.FirstOrDefault(k => k.Id == parent && k.Dir == here.Dir)?.At
            ?? read.Storeys.SelectMany(x => x.Knives).FirstOrDefault(k => k.Id == parent && k.Dir == here.Dir)?.At;
    }

    static string? FacingOfId(IReadOnlyList<FootRing> rings, string seg) =>
        ParseSegment(seg) is { } id && id.Ring < rings.Count && id.Side < rings[id.Ring].Points.Count
            ? ShellFootprints.Facing(ShellFootprints.Outward(rings[id.Ring].Points[id.Side], rings[id.Ring].Points[(id.Side + 1) % rings[id.Ring].Points.Count]))
            : null;
}
