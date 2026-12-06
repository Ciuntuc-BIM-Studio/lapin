using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Architecture;

/// <summary>
/// Opening closures (forum topic 393, decisions 1220 and 1281, docs/plan-opening-wraps.md stage 1): how a wall's layers finish at
/// a door's or window's jambs and head, each side (exterior, interior) a list of rules for its layers counted from that face
/// (1 = the outermost with a thickness), so one closure fits many wall types:
/// <list type="bullet">
/// <item><c>cut</c> (any layer not named): flush at the opening, as an IfcMaterialLayerSetUsage lays it.</item>
/// <item><c>return</c> {thickness}: the layer turns into the reveal and lines, to the frame's face, the ends of every layer between
/// it and the frame, which give way by its thickness; returns nest from the face inwards, so an outer return wraps an inner
/// layer's return or overlap end.</item>
/// <item><c>overlap</c> {distance}: the layer goes on past the opening's edge, over the frame's face (only a layer wholly outside
/// the frame's face).</item>
/// </list>
/// A value is a length (metres) or a formula (<c>= min(0.025, layer.thickness)</c>) of <c>layer.thickness</c>,
/// <c>wall.thickness</c>, <c>frame.depth</c> and <c>frame.offset</c>. A closure is a project resource (<see cref="Class"/>) or one of
/// Lapin's built-in ones (<see cref="BuiltIn"/>, indicative); a wall type gives its openings' default, a door or window its own,
/// each keeping its id (<see cref="IdKey"/>) and a copy (<see cref="Key"/>), which IFC carries in Lapin_Intent. The pieces are
/// parts of the door or window (roles <c>reveal:outside</c>, <c>reveal:inside</c>), so the wall's body, its layer set and the
/// opening's box do not change in IFC. Without a closure a door or window builds exactly as before (decision 127's finish).
/// </summary>
public static class OpeningClosures
{
    public const string Class = "LapinClosure";
    public const string Key = "closure", IdKey = "closureId";
    public const string Cut = "cut", Return = "return", Overlap = "overlap", Under = "under";
    /// <summary><see cref="Under"/> {thickness}: on a sill edge only, the layer laid under the sill (or the window board) on its side, its thickness thick (stage 2).</summary>
    public static readonly string[] Rules = [Cut, Return, Overlap, Under];
    /// <summary>A door's or window's edges (decision 1282): left and right in its own frame (they follow its hand), the head, the sill.</summary>
    public const string EdgesKey = "closureEdges";
    public static readonly string[] Edges = ["left", "right", "head", "sill"];

    /// <summary>A rule for the layer at <see cref="Layer"/> from its face: its kind and its value (a number, or a formula starting with =).</summary>
    public sealed record Rule(int Layer, string Kind, JsonNode? Value)
    {
        public JsonObject ToJson()
        {
            var o = new JsonObject { ["layer"] = Layer, ["rule"] = Kind };
            if (Kind != Cut && Value != null) o[ValueKey(Kind)] = Value.DeepClone();
            return o;
        }
    }

    /// <summary>
    /// A closure: its two sides' rules, and (stage 4, decision 1284) the installation joint round the frame (<see cref="Gap"/>:
    /// the hole grows by its width at the jambs, the head and a window's sill, the frame keeping its size; foam or tape) and the
    /// masonry rebate on the exterior (<see cref="Rebate"/>: the core in front of the frame stands its width into the opening,
    /// over its depth, shielding the frame).
    /// </summary>
    public sealed record Closure(string Name, IReadOnlyList<Rule> Exterior, IReadOnlyList<Rule> Interior, Joint? Gap = null, Step? Rebate = null)
    {
        public JsonObject ToJson()
        {
            var o = new JsonObject
            {
                ["name"] = Name,
                ["exterior"] = new JsonArray(Exterior.Select(r => (JsonNode)r.ToJson()).ToArray()),
                ["interior"] = new JsonArray(Interior.Select(r => (JsonNode)r.ToJson()).ToArray()),
            };
            if (Gap is { } g) { o["gap"] = new JsonObject { ["width"] = g.Width }; if (g.Material != null) ((JsonObject)o["gap"]!)["material"] = g.Material; }
            if (Rebate is { } r) o["rebate"] = new JsonObject { ["depth"] = r.Depth, ["width"] = r.Width };
            return o;
        }

        /// <summary>A closure read back; null when it is not one.</summary>
        public static Closure? From(JsonNode? n, string? name = null)
        {
            if (n is not JsonObject o) return null;
            List<Rule> Side(string k) => (o[k] as JsonArray)?.OfType<JsonObject>().Select(RuleOf).OfType<Rule>().ToList() ?? [];
            return new Closure(name ?? (string?)o["name"] ?? "Closure", Side("exterior"), Side("interior"), JointOf(o["gap"]), StepOf(o["rebate"]));
        }
    }

    /// <summary>The installation joint: its width all round the frame, and its material by name (empty: PU foam).</summary>
    public sealed record Joint(double Width, string? Material = null);

    /// <summary>The masonry rebate: how deep (from the core's exterior face) and how wide (into the opening) the core steps in.</summary>
    public sealed record Step(double Depth, double Width);

    static Joint? JointOf(JsonNode? n) => n is JsonObject o && Json.Number(o["width"]) is { } w && w > 1e-6 && w <= 0.1 ? new Joint(w, (string?)o["material"]) : null;
    static Step? StepOf(JsonNode? n) => n is JsonObject o && Json.Number(o["depth"]) is { } d && Json.Number(o["width"]) is { } w && d > 1e-6 && w > 1e-6 && d <= 0.5 && w <= 0.3 ? new Step(d, w) : null;

    static Rule? RuleOf(JsonObject o)
    {
        if (Json.Number(o["layer"]) is not { } l || l < 1 || (string?)o["rule"] is not { } kind || !Rules.Contains(kind)) return null;
        return new Rule((int)l, kind, kind == Cut ? null : o[ValueKey(kind)]?.DeepClone());
    }

    static string ValueKey(string kind) => kind == Overlap ? "distance" : "thickness";

    static Rule R(int layer, string kind, JsonNode value) => new(layer, kind, value);

    /// <summary>Lapin's own closures, indicative: today's finish first (the reveal's default, decision 127), then the ETICS ones.</summary>
    public static readonly IReadOnlyList<(string Id, Closure Closure)> BuiltIn =
    [
        ("lapin:wall-finish", new Closure("Wall finish (Lapin)", [R(1, Return, "= min(0.025, layer.thickness)")], [R(1, Return, "= min(0.025, layer.thickness)")])),
        ("lapin:etics-overlap", new Closure("ETICS, insulation over the frame", [R(1, Return, "= layer.thickness"), R(2, Overlap, 0.03)], [R(1, Return, "= min(0.025, layer.thickness)")])),
        ("lapin:etics-return", new Closure("ETICS, insulation return", [R(1, Return, "= layer.thickness"), R(2, Return, 0.03)], [R(1, Return, "= min(0.025, layer.thickness)")])),
        ("lapin:fair-faced", new Closure("Fair-faced outside, plaster inside", [], [R(1, Return, "= min(0.025, layer.thickness)")])),
    ];

    /// <summary>A closure by its id: the project's, else a built-in one.</summary>
    public static Closure? Find(IModelView m, string? id)
    {
        if (id == null) return null;
        if (m.Get(id) is { Class: Class } e) return Closure.From(e.Attrs[Key], e.Name);
        return BuiltIn.FirstOrDefault(b => b.Id == id).Closure;
    }

    /// <summary>An owner's closure (a door's or window's, a wall type's): the one it names, else the copy it keeps; null when none.</summary>
    public static Closure? OwnOf(IModelView m, Entity? owner) =>
        owner == null ? null : Find(m, owner.Str(IdKey)) ?? Closure.From(owner.Attrs[Key]);

    /// <summary>
    /// The closure a door or window in a wall takes: its own, else (when its type's reveal is the wall's: mode <c>wall</c>) its wall
    /// type's; null: the reveal as its type says (decision 127).
    /// </summary>
    public static Closure? Of(IModelView m, Entity? fill, Entity wall, JoineryReveal reveal)
    {
        if (OwnOf(m, fill) is { } own) return own;
        if (reveal.Mode != "wall") return null;
        return OwnOf(m, Walls.TypeOf(m, wall.Id));
    }

    /// <summary>Reads, checks and normalises a closure given in a command ({name, exterior: [{layer, rule, thickness | distance}], interior}).</summary>
    public static Closure Parse(JsonObject a)
    {
        var name = ((string?)a["name"])?.Trim();
        if (string.IsNullOrEmpty(name)) throw new CommandException("A closure needs a name.");
        List<Rule> Side(string side)
        {
            var o = new List<Rule>();
            foreach (var n in a[side] as JsonArray ?? [])
            {
                if (n is not JsonObject r) throw new CommandException("A closure's rule is {layer, rule, thickness | distance}.");
                if (Json.Number(r["layer"]) is not { } l || l < 1 || l > 20 || l != Math.Floor(l)) throw new CommandException("A rule names a layer by its place from the face: 1, 2, 3…");
                var kind = (string?)r["rule"] ?? Cut;
                if (!Rules.Contains(kind)) throw new CommandException($"A rule is cut, return or overlap, not „{kind}”.");
                if (o.Any(x => x.Layer == (int)l)) throw new CommandException($"Layer {(int)l} has two rules on the {side}.");
                JsonNode? value = null;
                if (kind != Cut)
                {
                    var key = ValueKey(kind);
                    value = r[key];
                    if (value is JsonValue v && v.TryGetValue<string>(out var s))
                    {
                        var f = Formula(s) ?? throw new CommandException($"Layer {(int)l}'s {key} is a length or a formula (= …).");
                        if (Expr.TryEval(f, Sample) is { Error: { } err }) throw new CommandException($"Layer {(int)l}'s {key}: {err}");
                        value = "= " + f;
                    }
                    else if (Json.Number(value) is not { } d || !(d > 0) || d > 0.5) throw new CommandException($"Layer {(int)l}'s {key} is a length over 0 and up to 500 mm.");
                }
                o.Add(new Rule((int)l, kind, value?.DeepClone()));
            }
            return [.. o.OrderBy(x => x.Layer)];
        }
        if (a["gap"] is JsonObject gap && JointOf(gap) is null) throw new CommandException("The installation joint's width is over 0 and up to 100 mm.");
        if (a["rebate"] is JsonObject reb && StepOf(reb) is null) throw new CommandException("The rebate's depth (up to 500 mm) and width (up to 300 mm) are over 0.");
        return new Closure(name, Side("exterior"), Side("interior"), JointOf(a["gap"]), StepOf(a["rebate"]));
    }

    static double? Sample(string name) => name switch { "layer.thickness" => 0.1, "wall.thickness" => 0.3, "frame.depth" => 0.07, "frame.offset" => 0, _ => null };

    /// <summary>A formula's text without its leading = (or {= …}); null when it is not one.</summary>
    static string? Formula(string s)
    {
        var t = s.Trim();
        if (t.StartsWith("{=", StringComparison.Ordinal) && t.EndsWith('}')) return t[2..^1].Trim();
        if (t.StartsWith('=')) return t[1..].Trim();
        return null;
    }

    /// <summary>A rule's value for a layer: its number, or its formula worked out; null when it gives no length.</summary>
    public static double? ValueOf(JsonNode? v, Func<string, double?> names)
    {
        if (v is JsonValue jv && jv.TryGetValue<string>(out var s))
            return Formula(s) is { } f && Expr.TryEval(f, names) is { Value: { } d } && double.IsFinite(d) ? d : null;
        return Json.Number(v);
    }

    // ------------------------------------------------------------------ the pieces of one side

    /// <summary>A layer on one side of the frame: its place from the face, its depth from the frame's face (D0 inner, D1 outer; negative behind it), its material, whether it is the core.</summary>
    public readonly record struct SideLayer(int Place, double D0, double D1, string? Material, bool Core, double Thickness);

    /// <summary>
    /// A piece lining the opening: over the depth D0…D1 (from the frame's face), U0…U1 across the reveal (0 the opening's edge,
    /// positive into the opening), of the layer at <see cref="Place"/>.
    /// </summary>
    public sealed record Piece(int Place, string? Material, double D0, double D1, double U0, double U1, int Zone = 0);

    /// <summary>One side as built: its pieces, where each layer's wall body ends (negative: cut back), what could not be built.</summary>
    public sealed record Side(IReadOnlyList<Piece> Pieces, IReadOnlyList<(double D0, double D1, double End)> Ends, IReadOnlyList<string> Problems);

    /// <summary>
    /// The pieces of one side: <paramref name="layers"/> from the face inwards (those wholly behind the frame's face are left as
    /// they are), the rules worked from the frame outwards, so a layer's return lines what is inside it as built.
    /// </summary>
    public static Side Build(IReadOnlyList<SideLayer> layers, IReadOnlyList<Rule> rules, Func<SideLayer, Func<string, double?>> names, string side)
    {
        var problems = new List<string>();
        var zones = layers.Where(l => l.D1 > 1e-9 && l.D1 - Math.Max(0, l.D0) > 1e-9).OrderBy(l => l.Place).ToList();
        foreach (var r in rules.Where(r => r.Kind is Return or Overlap && !layers.Any(l => l.Place == r.Layer)))
            problems.Add($"The {side} closure names layer {r.Layer}; the wall has {layers.Count} on that side.");
        foreach (var r in rules.Where(r => r.Kind is Return or Overlap && layers.Any(l => l.Place == r.Layer) && !zones.Any(z => z.Place == r.Layer)))
            problems.Add(r.Kind == Overlap
                ? $"The {side} closure's layer {r.Layer} reaches behind the frame's face: it cannot go over the frame and stays flush."
                : $"The {side} closure's layer {r.Layer} lies behind the frame's face: it has nothing to line and stays flush.");
        // Per zone: where the wall's layer ends (End), where the reveal's surface is (Surface), the pieces lining it.
        var end = zones.Select(_ => 0.0).ToArray();
        var surface = zones.Select(_ => 0.0).ToArray();
        var pieces = zones.Select(_ => new List<Piece>()).ToArray();
        for (var i = zones.Count - 1; i >= 0; i--)
        {
            var z = zones[i];
            if (rules.FirstOrDefault(r => r.Layer == z.Place) is not { Kind: Return or Overlap } rule) continue;
            if (z.Core) { problems.Add($"The {side} closure's layer {z.Place} is the core: it stays flush (the core never wraps)."); continue; }
            var value = ValueOf(rule.Value, names(z));
            if (value is not { } v || !(v > 1e-6)) { problems.Add($"The {side} closure's layer {z.Place} has no {(rule.Kind == Overlap ? "distance" : "thickness")}: it stays flush."); continue; }
            var (d0, d1) = (Math.Max(0, z.D0), z.D1);
            if (rule.Kind == Overlap)
            {
                if (z.D0 < -1e-9) { problems.Add($"The {side} closure's layer {z.Place} reaches behind the frame's face: it cannot go over the frame and stays flush."); continue; }
                pieces[i].Add(new Piece(z.Place, z.Material, d0, d1, 0, v, i));
                surface[i] = v;
                continue;
            }
            // A return: what is inside it gives way by its thickness and it lines it, to the frame's face.
            for (var j = i + 1; j < zones.Count; j++)
            {
                end[j] -= v;
                for (var k = 0; k < pieces[j].Count; k++) pieces[j][k] = pieces[j][k] with { U0 = pieces[j][k].U0 - v, U1 = pieces[j][k].U1 - v };
                pieces[j].Add(new Piece(z.Place, z.Material, Math.Max(0, zones[j].D0), zones[j].D1, surface[j] - v, surface[j], j));
            }
            // Its own band turns at the surface just inside it (the opening's edge when nothing is): on past the edge to it, or cut back.
            var e = i + 1 < zones.Count ? surface[i + 1] : 0;
            pieces[i].Add(new Piece(z.Place, z.Material, d0, d1, Math.Min(e - v, 0), e, i));
            end[i] = Math.Min(e - v, 0);
            surface[i] = e;
        }
        var ends = zones.Select((z, i) => (Math.Max(0, z.D0), z.D1, end[i])).ToList();
        return new Side([.. pieces.SelectMany(p => p)], ends, problems);
    }

    // ------------------------------------------------------------------ the four edges of one side (decision 1282)

    /// <summary>
    /// One layer's lining in one zone round the opening: over the depth D0…D1, at each edge (left, right, head, sill) from U0 to U1
    /// into the opening; at an edge where it has no piece both are that edge's cut line, so it runs on into the corner.
    /// </summary>
    public sealed record Ring(int Place, string? Material, double D0, double D1, double[] U0, double[] U1);

    /// <summary>A side round all its edges: the rings, each zone's cut lines per edge, the layers laid under the sill, what could not be built.</summary>
    public sealed record Round(IReadOnlyList<Ring> Rings, IReadOnlyList<(double D0, double D1, double[] End)> Cuts, IReadOnlyList<(string? Material, double Thickness)> Under,
        bool Bottom, IReadOnlyList<string> Problems);

    /// <summary>
    /// One side's linings round the opening, each edge by its own rules (<paramref name="edges"/>: left, right, head, sill; a null sill
    /// leaves the bottom open, as a door's and as every window before stage 2). <paramref name="sillOn"/>: a sill (or window board) on
    /// this side, which takes the bottom's place: the sill's <see cref="Under"/> rules lay a layer under it instead.
    /// </summary>
    public static Round Assemble(IReadOnlyList<SideLayer> layers, IReadOnlyList<Rule>?[] edges, Func<SideLayer, Func<string, double?>> names, string side, bool sillOn)
    {
        var problems = new List<string>();
        var bottom = edges[3] != null && !sillOn;
        var built = edges.Select((rules, e) => e == 3 && !bottom ? null : Build(layers, rules ?? [], names, side)).ToArray();
        foreach (var b in built) if (b != null) foreach (var p in b.Problems) if (!problems.Contains(p)) problems.Add(p);
        var zones = built[0]!.Ends;
        var ends = Enumerable.Range(0, zones.Count).Select(z => Enumerable.Range(0, 4).Select(e => built[e] is { } b ? b.Ends[z].End : 0).ToArray()).ToList();
        var rings = new List<Ring>();
        foreach (var key in built.Where(b => b != null).SelectMany(b => b!.Pieces).Select(p => (p.Zone, p.Place)).Distinct().OrderBy(k => k.Place).ThenBy(k => k.Zone))
        {
            var (u0, u1) = (new double[4], new double[4]);
            Piece? any = null;
            for (var e = 0; e < 4; e++)
            {
                var piece = built[e]?.Pieces.FirstOrDefault(p => p.Zone == key.Zone && p.Place == key.Place);
                any ??= piece;
                (u0[e], u1[e]) = piece != null ? (piece.U0, piece.U1) : (ends[key.Zone][e], ends[key.Zone][e]);
            }
            rings.Add(new Ring(key.Place, any!.Material, any.D0, any.D1, u0, u1));
        }
        var under = new List<(string?, double)>();
        foreach (var r in edges[3]?.Where(r => r.Kind == Under) ?? [])
        {
            if (!sillOn) { problems.Add($"The sill's {side} rule lays layer {r.Layer} under a sill, but there is none on that side."); continue; }
            if (under.Count > 0) { problems.Add($"The sill's {side} side lays one layer under the sill; layer {r.Layer} is left out."); continue; }
            if (layers.FirstOrDefault(l => l.Place == r.Layer) is not { Thickness: > 0 } l) { problems.Add($"The sill's {side} rule names layer {r.Layer}; the wall has {layers.Count} on that side."); continue; }
            if (ValueOf(r.Value, names(l)) is { } t && t > 1e-6) under.Add((l.Material, t));
        }
        return new Round(rings, [.. zones.Select((z, i) => (z.D0, z.D1, ends[i]))], under, bottom, problems);
    }

    /// <summary>A door's or window's own closure on each edge (left, right, head, sill): the one it names, else its copy; null where it has none.</summary>
    public static Closure?[] EdgesOf(IModelView m, Entity? fill)
    {
        var o = new Closure?[4];
        if (fill?.Attrs[EdgesKey] is not JsonObject edges) return o;
        for (var e = 0; e < 4; e++)
            if (edges[Edges[e]] is JsonObject x) o[e] = Find(m, (string?)x[IdKey]) ?? Closure.From(x[Key]);
        return o;
    }

    // ------------------------------------------------------------------ commands

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Opening closure", [], "#b79f7a", Kind: "resource"));
        r.Catalog("closureCatalogue", new JsonArray(BuiltIn.Select(b => (JsonNode)new JsonObject { ["id"] = b.Id, ["closure"] = b.Closure.ToJson() }).ToArray()));

        // The dialog's preview (decision 1283): {closure: {exterior, interior}, wallTypeId?, from? (exterior | core | centre), sills?}
        // → the plan and the vertical section of a window built with it, or {problem}.
        r.Query("closurePreview", (q, a) =>
        {
            var draft = a["closure"] as JsonObject ?? [];
            var named = (JsonObject)draft.DeepClone();
            if (string.IsNullOrWhiteSpace((string?)named["name"])) named["name"] = "Preview";
            OpeningClosures.Closure c;
            try { c = Parse(named); }
            catch (CommandException e) { return new JsonObject { ["problem"] = e.Message }; }
            return ClosurePreview.Of(c, q.Model, q.Services, (string?)a["wallTypeId"], (string?)a["from"] ?? "core", a["sills"] is not JsonValue v || !v.TryGetValue<bool>(out var sills) || sills);
        });

        // {id?, name, exterior, interior}: a closure made, or one changed (what uses it follows); {id} back.
        r.Command("saveClosure", "Save opening closure", (ctx, a) =>
        {
            var c = Parse(a);
            if ((string?)a["id"] is { Length: > 0 } id)
            {
                if (BuiltIn.Any(b => b.Id == id)) throw new CommandException("Lapin's closures stay as they are: save a copy under a name of your own.");
                var e = Spatial.Require(ctx.Model, id, Class);
                var attrs = e.CloneAttrs();
                attrs[Key] = c.ToJson();
                ctx.Replace(e.With(name: c.Name, attrs: attrs));
                Propagate(ctx, id, c);
                return new JsonObject { ["id"] = id };
            }
            var made = new Entity(ctx.NewId(), Class, c.Name, new JsonObject { [Key] = c.ToJson() });
            ctx.Add(made);
            return new JsonObject { ["id"] = made.Id };
        });

        // {id}: the closure gone; what used it keeps its copy.
        r.Command("deleteClosure", "Delete opening closure", (ctx, a) =>
        {
            var e = Spatial.Require(ctx.Model, (string?)a["id"], Class);
            foreach (var user in ctx.Model.Entities.Where(x => x.Str(IdKey) == e.Id || x.Attrs[EdgesKey] is JsonObject o && o.Any(kv => (string?)kv.Value?[IdKey] == e.Id)).ToList())
            {
                var attrs = user.CloneAttrs();
                if ((string?)attrs[IdKey] == e.Id) attrs.Remove(IdKey);
                if (attrs[EdgesKey] is JsonObject edges) foreach (var (_, v) in edges) if (v is JsonObject x && (string?)x[IdKey] == e.Id) x.Remove(IdKey);
                ctx.Replace(user.With(attrs: attrs));
            }
            ctx.Remove(e.Id);
            return null;
        });

        // {ids: wall types, doors or windows, closureId: a closure's id | null}: theirs (null: none of their own: the wall type's, or the reveal).
        r.Command("setClosure", "Opening closure", (ctx, a) =>
        {
            var cid = (string?)a["closureId"];
            var c = cid == null ? null : Find(ctx.Model, cid) ?? throw new CommandException("No such closure.");
            // edge (decision 1282): left, right, head or sill of doors and windows; "all" or none: the element's (or the wall type's) own.
            var edge = (string?)a["edge"] is { } ed && ed != "all" ? ed : null;
            if (edge != null && !Edges.Contains(edge)) throw new CommandException("The edge is left, right, head, sill or all.");
            var changed = 0;
            foreach (var id in a["ids"] is JsonArray ids ? ids.Select(x => (string?)x).OfType<string>() : (string?)a["id"] is { } one ? [one] : [])
            {
                if (ctx.Model.Get(id) is not { Class: IfcClass.Door or IfcClass.Window or IfcClass.WallType } e) continue;
                var attrs = e.CloneAttrs();
                if (edge != null)
                {
                    if (e.Class == IfcClass.WallType) continue;
                    var edges = attrs[EdgesKey] as JsonObject is { } had ? (JsonObject)had.DeepClone() : new JsonObject();
                    if (c == null) edges.Remove(edge); else edges[edge] = new JsonObject { [IdKey] = cid, [Key] = c.ToJson() };
                    if (edges.Count > 0) attrs[EdgesKey] = edges; else attrs.Remove(EdgesKey);
                }
                else if (c == null) { attrs.Remove(Key); attrs.Remove(IdKey); }
                else { attrs[Key] = c.ToJson(); attrs[IdKey] = cid; }
                ctx.Replace(e.With(attrs: attrs));
                changed++;
            }
            if (changed == 0) throw new CommandException("Select doors, windows or a wall type.");
            return null;
        });
    }

    /// <summary>A closure changed: whatever uses it takes the new copy (its geometry follows the closure itself already).</summary>
    static void Propagate(ICommandContext ctx, string id, Closure c)
    {
        foreach (var e in ctx.Model.Entities.Where(x => x.Attrs[EdgesKey] is JsonObject o && o.Any(kv => (string?)kv.Value?[IdKey] == id)).ToList())
        {
            var attrs = e.CloneAttrs();
            foreach (var (_, v) in (JsonObject)attrs[EdgesKey]!) if (v is JsonObject x && (string?)x[IdKey] == id) x[Key] = c.ToJson();
            ctx.Replace(e.With(attrs: attrs));
        }
        foreach (var e in ctx.Model.Entities.Where(x => x.Str(IdKey) == id).ToList())
        {
            var attrs = e.CloneAttrs();
            attrs[Key] = c.ToJson();
            ctx.Replace(e.With(attrs: attrs));
        }
    }

    internal static string Mm(double d) => (d * 1000).ToString("0.#", CultureInfo.InvariantCulture) + " mm";
}
