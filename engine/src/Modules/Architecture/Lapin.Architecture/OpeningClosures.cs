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
    public const string Cut = "cut", Return = "return", Overlap = "overlap";
    public static readonly string[] Rules = [Cut, Return, Overlap];

    /// <summary>A rule for the layer at <see cref="Layer"/> from its face: its kind and its value (a number, or a formula starting with =).</summary>
    public sealed record Rule(int Layer, string Kind, JsonNode? Value)
    {
        public JsonObject ToJson()
        {
            var o = new JsonObject { ["layer"] = Layer, ["rule"] = Kind };
            if (Kind != Cut && Value != null) o[Kind == Overlap ? "distance" : "thickness"] = Value.DeepClone();
            return o;
        }
    }

    public sealed record Closure(string Name, IReadOnlyList<Rule> Exterior, IReadOnlyList<Rule> Interior)
    {
        public JsonObject ToJson() => new()
        {
            ["name"] = Name,
            ["exterior"] = new JsonArray(Exterior.Select(r => (JsonNode)r.ToJson()).ToArray()),
            ["interior"] = new JsonArray(Interior.Select(r => (JsonNode)r.ToJson()).ToArray()),
        };

        /// <summary>A closure read back; null when it is not one.</summary>
        public static Closure? From(JsonNode? n, string? name = null)
        {
            if (n is not JsonObject o) return null;
            List<Rule> Side(string k) => (o[k] as JsonArray)?.OfType<JsonObject>().Select(RuleOf).OfType<Rule>().ToList() ?? [];
            return new Closure(name ?? (string?)o["name"] ?? "Closure", Side("exterior"), Side("interior"));
        }
    }

    static Rule? RuleOf(JsonObject o)
    {
        if (Json.Number(o["layer"]) is not { } l || l < 1 || (string?)o["rule"] is not { } kind || !Rules.Contains(kind)) return null;
        return new Rule((int)l, kind, kind == Cut ? null : o[kind == Overlap ? "distance" : "thickness"]?.DeepClone());
    }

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
                    var key = kind == Overlap ? "distance" : "thickness";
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
        return new Closure(name, Side("exterior"), Side("interior"));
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
    public sealed record Piece(int Place, string? Material, double D0, double D1, double U0, double U1);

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
        foreach (var r in rules.Where(r => r.Kind != Cut && !layers.Any(l => l.Place == r.Layer)))
            problems.Add($"The {side} closure names layer {r.Layer}; the wall has {layers.Count} on that side.");
        foreach (var r in rules.Where(r => r.Kind != Cut && layers.Any(l => l.Place == r.Layer) && !zones.Any(z => z.Place == r.Layer)))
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
            if (rules.FirstOrDefault(r => r.Layer == z.Place) is not { Kind: not Cut } rule) continue;
            if (z.Core) { problems.Add($"The {side} closure's layer {z.Place} is the core: it stays flush (the core never wraps)."); continue; }
            var value = ValueOf(rule.Value, names(z));
            if (value is not { } v || !(v > 1e-6)) { problems.Add($"The {side} closure's layer {z.Place} has no {(rule.Kind == Overlap ? "distance" : "thickness")}: it stays flush."); continue; }
            var (d0, d1) = (Math.Max(0, z.D0), z.D1);
            if (rule.Kind == Overlap)
            {
                if (z.D0 < -1e-9) { problems.Add($"The {side} closure's layer {z.Place} reaches behind the frame's face: it cannot go over the frame and stays flush."); continue; }
                pieces[i].Add(new Piece(z.Place, z.Material, d0, d1, 0, v));
                surface[i] = v;
                continue;
            }
            // A return: what is inside it gives way by its thickness and it lines it, to the frame's face.
            for (var j = i + 1; j < zones.Count; j++)
            {
                end[j] -= v;
                for (var k = 0; k < pieces[j].Count; k++) pieces[j][k] = pieces[j][k] with { U0 = pieces[j][k].U0 - v, U1 = pieces[j][k].U1 - v };
                pieces[j].Add(new Piece(z.Place, z.Material, Math.Max(0, zones[j].D0), zones[j].D1, surface[j] - v, surface[j]));
            }
            // Its own band turns at the surface just inside it (the opening's edge when nothing is): on past the edge to it, or cut back.
            var e = i + 1 < zones.Count ? surface[i + 1] : 0;
            pieces[i].Add(new Piece(z.Place, z.Material, d0, d1, Math.Min(e - v, 0), e));
            end[i] = Math.Min(e - v, 0);
            surface[i] = e;
        }
        var ends = zones.Select((z, i) => (Math.Max(0, z.D0), z.D1, end[i])).ToList();
        return new Side([.. pieces.SelectMany(p => p)], ends, problems);
    }

    // ------------------------------------------------------------------ commands

    public static void Register(IModuleRegistry r)
    {
        r.Class(new(Class, "Opening closure", [], "#b79f7a", Kind: "resource"));
        r.Catalog("closureCatalogue", new JsonArray(BuiltIn.Select(b => (JsonNode)new JsonObject { ["id"] = b.Id, ["closure"] = b.Closure.ToJson() }).ToArray()));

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
            foreach (var user in ctx.Model.Entities.Where(x => x.Str(IdKey) == e.Id).ToList())
            {
                var attrs = user.CloneAttrs();
                attrs.Remove(IdKey);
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
            var changed = 0;
            foreach (var id in a["ids"] is JsonArray ids ? ids.Select(x => (string?)x).OfType<string>() : (string?)a["id"] is { } one ? [one] : [])
            {
                if (ctx.Model.Get(id) is not { Class: IfcClass.Door or IfcClass.Window or IfcClass.WallType } e) continue;
                var attrs = e.CloneAttrs();
                if (c == null) { attrs.Remove(Key); attrs.Remove(IdKey); }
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
        foreach (var e in ctx.Model.Entities.Where(x => x.Str(IdKey) == id).ToList())
        {
            var attrs = e.CloneAttrs();
            attrs[Key] = c.ToJson();
            ctx.Replace(e.With(attrs: attrs));
        }
    }

    internal static string Mm(double d) => (d * 1000).ToString("0.#", CultureInfo.InvariantCulture) + " mm";
}
