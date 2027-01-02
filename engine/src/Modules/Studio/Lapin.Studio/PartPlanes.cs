using System.Globalization;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A part's own reference planes (docs/plan-parts-editor-window.md §4.2, stage P2, decisions 5299 and 5320–5322): Revit's core of a
/// family. <c>def.planes</c> (optional; absent in every part saved before, so no upgrade) is a list of
/// <c>{name, plane: xy | xz | yz, offset: number | formula, from?: name, locked?: bool, role?}</c> in the part's frame: a plane parallel
/// to one of the three origin planes, set off along that plane's normal (z for xy, y for xz, x for yz) by <c>offset</c>, measured from
/// the plane <c>from</c> names (another of the part's planes, parallel to it), else from the origin plane.
/// <para>A sketch's or a body's <c>plane</c> may name one instead of an origin plane: it is drawn on that plane, and moves with it when
/// the plane's formula's parameters change. A plane's <c>offset</c> a formula of the parameters is a <b>labelled dimension</b>: the
/// distance from <c>from</c> (or the origin plane) to the plane, driven by the parameter (<c>W</c>), drawn and labelled in the part's
/// views; the plane follows the parameter and cannot be moved by hand. <c>locked</c> keeps a plane from moving at all.</para>
/// <para>Nothing reads a named plane but through here: <see cref="Flatten"/> gives the builders a definition on origin planes only
/// (the named plane's offset added to the sketch's or body's as a formula), so every body, step, path and panel builds as it did.</para>
/// </summary>
public static class PartPlanes
{
    /// <summary>The roles a plane may say it plays (Revit's Defines Origin and the family templates' names).</summary>
    public static readonly string[] Roles = ["left", "right", "front", "back", "top", "bottom", "centre"];

    /// <summary>The origin planes as the part's views name them (Revit's family templates): the level, the two centres.</summary>
    public static string OriginName(string kind) => kind switch { "xz" => "Center (Front/Back)", "yz" => "Center (Left/Right)", _ => "Ref. Level" };

    public static JsonArray PlanesOf(JsonObject? def) => def?["planes"] as JsonArray ?? [];

    public static JsonObject? Find(JsonObject? def, string? name) =>
        name == null ? null : PlanesOf(def).OfType<JsonObject>().FirstOrDefault(p => string.Equals((string?)p["name"], name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The index of an offset's component a plane of the kind moves along: z for xy, y for xz, x for yz.</summary>
    public static int Axis(string kind) => kind switch { "xz" => 1, "yz" => 0, _ => 2 };

    /// <summary>Whether a sketch's or a body's plane is an origin plane or one of the part's.</summary>
    public static bool Accepts(JsonObject? def, string? plane) => plane == null || Parts.Planes.Contains(plane) || Find(def, plane) != null;

    /// <summary>What a sketch or a body may lie on, as a sentence.</summary>
    public static string Choices(JsonObject? def)
    {
        var named = PlanesOf(def).OfType<JsonObject>().Select(p => $"„{(string?)p["name"]}”").ToList();
        return named.Count == 0 ? string.Join(", ", Parts.Planes) : $"{string.Join(", ", Parts.Planes)} or one of the part's planes ({string.Join(", ", named)})";
    }

    /// <summary>The origin plane a sketch's or body's plane stands parallel to: itself for xy, xz, yz; a named plane's kind.</summary>
    public static string Kind(JsonObject? def, string? plane)
    {
        if (plane == null) return "xy";
        if (Parts.Planes.Contains(plane)) return plane;
        return (string?)Find(def, plane)?["plane"] ?? throw new CommandException($"The part has no plane „{plane}”.");
    }

    static string Num(double d) => d.ToString("R", CultureInfo.InvariantCulture);

    static string Term(JsonNode? n) => n switch
    {
        null => "0",
        JsonValue v when v.TryGetValue<string>(out var f) => Parts.Formula(f),
        _ => Json.Number(n) is { } d ? Num(d) : Parts.Formula(n.ToString()),
    };

    /// <summary>
    /// A named plane's distance from its origin plane as one formula of the parameters: its offset, plus its <c>from</c> plane's, and so
    /// on (a plane measured from itself, or round a ring, refused).
    /// </summary>
    public static string Formula(JsonObject? def, string name)
    {
        var parts = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var at = Find(def, name) ?? throw new CommandException($"The part has no plane „{name}”.");
        while (true)
        {
            var n = (string)at["name"]!;
            if (!seen.Add(n)) throw new CommandException($"The plane „{name}” is measured from itself round {string.Join(" → ", seen)}.");
            parts.Add(Term(at["offset"]));
            if ((string?)at["from"] is not { Length: > 0 } from) break;
            at = Find(def, from) ?? throw new CommandException($"The plane „{n}” is measured from „{from}”, which the part does not have.");
        }
        parts.RemoveAll(p => p == "0");
        return parts.Count switch { 0 => "0", 1 => parts[0], _ => string.Join(" + ", parts.Select(p => $"({p})")) };
    }

    /// <summary>A named plane's distance from its origin plane for some values.</summary>
    public static double Distance(JsonObject? def, string name, IReadOnlyDictionary<string, double> values) =>
        Parts.Eval(JsonValue.Create(Formula(def, name)), values, $"The plane „{name}”");

    /// <summary>
    /// Where a sketch or a body (<paramref name="item"/>: its <c>plane</c> and <c>offset</c>) lies for some values: the origin plane it is
    /// parallel to, and its offset in the part's frame, its named plane's distance added along that plane's normal.
    /// </summary>
    public static (string Kind, Vec3 Off) Place(JsonObject? def, JsonObject item, IReadOnlyDictionary<string, double> values, string what)
    {
        var plane = (string?)item["plane"] ?? "xy";
        var kind = Kind(def, plane);
        var off = Parts.Offset(item["offset"], values, what);
        if (Parts.Planes.Contains(plane)) return (kind, off);
        var d = Distance(def, plane, values);
        return (kind, Axis(kind) switch { 0 => off + new Vec3(d, 0, 0), 1 => off + new Vec3(0, d, 0), _ => off + new Vec3(0, 0, d) });
    }

    /// <summary>
    /// The definition the builders read: every sketch and body on a named plane put on its origin plane, the named plane's distance
    /// added to its offset as a formula (so it still follows the parameters); the definition itself when it names none.
    /// </summary>
    public static JsonObject Flatten(JsonObject def)
    {
        if (PlanesOf(def).Count == 0) return def;
        var o = (JsonObject)def.DeepClone();
        void On(JsonObject item)
        {
            if ((string?)item["plane"] is not { } plane || Parts.Planes.Contains(plane) || Find(def, plane) is not { } p) return;
            var kind = (string)p["plane"]!;
            var f = Formula(def, plane);
            var off = item["offset"] is JsonArray { Count: 3 } a ? a.Select(Term).ToArray() : ["0", "0", "0"];
            var i = Axis(kind);
            off[i] = off[i] == "0" ? f : $"({off[i]}) + ({f})";
            item["plane"] = kind;
            item["offset"] = new JsonArray([.. off.Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? (JsonNode)d : x)]);
        }
        foreach (var s in (o["sketches"] as JsonArray ?? []).OfType<JsonObject>()) On(s);
        foreach (var b in (o["bodies"] as JsonArray ?? []).OfType<JsonObject>()) On(b);
        return o;
    }

    // ------------------------------------------------------------ flexed (stage P3, decision 5329)

    /// <summary>
    /// What is wrong with the part's planes for some values, or null: two parallel planes (an origin plane among them) that stand
    /// apart with the part's defaults and meet or change sides with these values (Revit's Flex: a reference plane driven past another).
    /// The defaults give the order the part was drawn in; a plane whose distance does not read is told as such. The first pair found
    /// is told, with where each stands.
    /// </summary>
    public static string? Crossing(JsonObject def, IReadOnlyDictionary<string, double> values)
    {
        var planes = PlanesOf(def).OfType<JsonObject>().ToList();
        if (planes.Count == 0) return null;
        var defaults = PartParams.Resolve(def, null).Numbers;
        foreach (var kind in Parts.Planes)
        {
            var row = new List<(string Name, double Was, double Now)> { (OriginName(kind), 0, 0) };
            foreach (var p in planes.Where(p => (string?)p["plane"] == kind))
            {
                var name = (string)p["name"]!;
                double was, now;
                try { was = Distance(def, name, defaults); }
                catch (CommandException) { continue; }
                try { now = Distance(def, name, values); }
                catch (CommandException ex) { return ex.Message; }
                row.Add((name, was, now));
            }
            for (var i = 0; i < row.Count; i++)
                for (var j = i + 1; j < row.Count; j++)
                {
                    var (a, b) = (row[i], row[j]);
                    var was = a.Was - b.Was;
                    if (Math.Abs(was) < 1e-9) continue;
                    var now = a.Now - b.Now;
                    if (Math.Abs(now) < 1e-9) return $"With these values the plane „{b.Name}” meets „{a.Name}” (both at {Show(a.Now)} m).";
                    if (Math.Sign(now) != Math.Sign(was)) return $"With these values the plane „{b.Name}” crosses „{a.Name}”: „{b.Name}” at {Show(b.Now)} m, „{a.Name}” at {Show(a.Now)} m.";
                }
        }
        return null;
    }

    static string Show(double v) => Math.Round(v, 6).ToString("0.######", CultureInfo.InvariantCulture);

    // ------------------------------------------------------------ checked

    /// <summary>A definition's planes checked: names given once (not an origin plane's), kinds, offsets that read with the defaults, <c>from</c> parallel planes, no ring.</summary>
    internal static JsonArray Check(JsonNode? n, IReadOnlyDictionary<string, double> defaults)
    {
        var o = new JsonArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var x in n as JsonArray ?? [])
        {
            if (x is not JsonObject po) throw new CommandException("Each plane of a part is {name, plane: xy | xz | yz, offset}.");
            var name = ((string?)po["name"])?.Trim() is { Length: > 0 } nm ? nm : throw new CommandException("A plane of a part needs a name.");
            if (Parts.Planes.Contains(name, StringComparer.OrdinalIgnoreCase) || new[] { "xy", "xz", "yz" }.Any(k => string.Equals(OriginName(k), name, StringComparison.OrdinalIgnoreCase)))
                throw new CommandException($"„{name}” is an origin plane's name: give the plane another.");
            if (!names.Add(name)) throw new CommandException($"The plane „{name}” is there twice.");
            var kind = (string?)po["plane"] ?? "xy";
            if (!Parts.Planes.Contains(kind)) throw new CommandException($"„{name}” is parallel to xy, xz or yz.");
            // Its id (rp1, rp2…), kept through a rename: what the part document's reference plane views are bound by.
            var id = ((string?)po["id"])?.Trim() is { Length: > 0 } given && !ids.Contains(given) ? given : NextId(ids, n as JsonArray);
            ids.Add(id);
            var p = new JsonObject { ["id"] = id, ["name"] = name, ["plane"] = kind };
            p["offset"] = po["offset"] switch
            {
                null => 0,
                JsonValue v when v.TryGetValue<string>(out var s) && s.Trim().Length > 0 => Parts.Formula(s),
                JsonValue v when Json.Number(v) is { } d => d,
                _ => throw new CommandException($"„{name}”'s offset is a number or a formula."),
            };
            if (((string?)po["from"])?.Trim() is { Length: > 0 } from) p["from"] = from;
            if (po["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var locked) && locked) p["locked"] = true;
            if (((string?)po["role"])?.Trim() is { Length: > 0 } role)
                p["role"] = Roles.Contains(role) ? role : throw new CommandException($"A plane's role is {string.Join(", ", Roles)}.");
            o.Add((JsonNode)p);
        }
        var def = new JsonObject { ["planes"] = o.DeepClone() };
        foreach (var p in o.OfType<JsonObject>())
        {
            var name = (string)p["name"]!;
            if ((string?)p["from"] is { } from)
            {
                var f = Find(def, from) ?? throw new CommandException($"„{name}” is measured from „{from}”, which the part does not have.");
                if ((string?)f["plane"] != (string?)p["plane"]) throw new CommandException($"„{name}” is measured from „{from}”, which is not parallel to it.");
            }
            Distance(def, name, defaults);
        }
        return o;
    }

    static string NextId(HashSet<string> taken, JsonArray? given)
    {
        var all = new HashSet<string>(taken);
        foreach (var x in (given ?? []).OfType<JsonObject>()) if ((string?)x["id"] is { } g) all.Add(g);
        for (var i = 1; ; i++) if (!all.Contains($"rp{i}")) return $"rp{i}";
    }

    /// <summary>A plane by its id.</summary>
    public static JsonObject? ById(JsonObject? def, string? id) =>
        id == null ? null : PlanesOf(def).OfType<JsonObject>().FirstOrDefault(p => (string?)p["id"] == id);

    // ------------------------------------------------------------ commands

    static JsonObject PlaneArg(JsonObject def, JsonObject a, string key = "name") =>
        Find(def, (string?)a[key]) ?? throw new CommandException($"The part has no plane „{(string?)a[key]}”.");

    /// <summary>A sketch, a body or a plane of the part that stands on (or is measured from) <paramref name="name"/>.</summary>
    static List<string> UsersOf(JsonObject def, string name)
    {
        bool On(JsonObject x) => string.Equals((string?)x["plane"], name, StringComparison.OrdinalIgnoreCase);
        var o = new List<string>();
        o.AddRange(PartSketches.SketchesOf(def).OfType<JsonObject>().Where(On).Select(s => $"the sketch „{(string?)s["name"]}”"));
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>()) { i++; if (On(b)) o.Add($"the body „{Parts.BodyName(b, i)}”"); }
        o.AddRange(PlanesOf(def).OfType<JsonObject>().Where(p => string.Equals((string?)p["from"], name, StringComparison.OrdinalIgnoreCase)).Select(p => $"the plane „{(string?)p["name"]}”"));
        return o;
    }

    static string FreeName(JsonObject def, string kind)
    {
        var stem = kind switch { "xz" => "Plane Y", "yz" => "Plane X", _ => "Plane Z" };
        for (var i = 1; ; i++) if (Find(def, $"{stem}{i}") == null) return $"{stem}{i}";
    }

    /// <summary>{partId, plane: xy | xz | yz, offset?, from?, name?, role?, locked?} → {name}: a new reference plane of the part.</summary>
    static JsonNode? Add(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var kind = (string?)a["plane"] ?? "xy";
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : FreeName(def, Parts.Planes.Contains(kind) ? kind : "xy");
        if (Find(def, name) != null) throw new CommandException($"The part has a plane „{name}” already.");
        var p = new JsonObject { ["name"] = name, ["plane"] = kind, ["offset"] = a["offset"]?.DeepClone() ?? 0 };
        foreach (var k in new[] { "from", "role", "locked" }) if (a[k] != null) p[k] = a[k]!.DeepClone();
        var list = def["planes"] as JsonArray ?? (JsonArray)(def["planes"] = new JsonArray());
        list.Add((JsonNode)p);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["name"] = name };
    }

    /// <summary>
    /// {partId, name, rename?, offset?, from? (null: the origin plane), locked?, role? (null: none)}: a plane changed; renamed, what
    /// stands on it or is measured from it follows the new name. A locked plane's offset is refused until it is unlocked; a plane whose
    /// offset is a formula (a labelled dimension) moves by its parameters, so a number given for it is refused, naming them.
    /// </summary>
    static JsonNode? Update(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var p = PlaneArg(def, a);
        var name = (string)p["name"]!;
        if (a["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var locked)) { if (locked) p["locked"] = true; else p.Remove("locked"); }
        if (a.ContainsKey("offset") || a.ContainsKey("from"))
        {
            if (p["locked"] is JsonValue pl && pl.TryGetValue<bool>(out var isLocked) && isLocked && a["locked"] == null)
                throw new CommandException($"„{name}” is locked: unlock it to move it.");
            var formula = p["offset"] is JsonValue ov && ov.TryGetValue<string>(out var fs) ? fs : null;
            var asked = a["offset"];
            var number = asked is JsonValue av && !av.TryGetValue<string>(out _) && Json.Number(av) != null;
            if (formula != null && number && !(a["unlabel"] is JsonValue uv && uv.TryGetValue<bool>(out var un) && un))
                throw new CommandException($"„{name}” stands at {formula}: change {string.Join(", ", Expr.Names(formula))} in Parameters, or take the label off its dimension.");
            if (a.ContainsKey("offset")) p["offset"] = asked?.DeepClone() ?? 0;
            if (a.ContainsKey("from")) { if ((string?)a["from"] is { Length: > 0 } from) p["from"] = from; else p.Remove("from"); }
        }
        if (a.ContainsKey("role")) { if ((string?)a["role"] is { Length: > 0 } role) p["role"] = role; else p.Remove("role"); }
        if (((string?)a["rename"])?.Trim() is { Length: > 0 } to && !string.Equals(to, name, StringComparison.Ordinal))
        {
            if (!string.Equals(to, name, StringComparison.OrdinalIgnoreCase) && Find(def, to) != null) throw new CommandException($"The part has a plane „{to}” already.");
            Rename(def, name, to);
        }
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    static void Rename(JsonObject def, string from, string to)
    {
        bool Is(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && string.Equals(s, from, StringComparison.OrdinalIgnoreCase);
        foreach (var p in PlanesOf(def).OfType<JsonObject>())
        {
            if (Is(p["name"])) p["name"] = to;
            if (Is(p["from"])) p["from"] = to;
        }
        foreach (var s in PartSketches.SketchesOf(def).OfType<JsonObject>()) if (Is(s["plane"])) s["plane"] = to;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>()) if (Is(b["plane"])) b["plane"] = to;
    }

    /// <summary>{partId, name}: a plane removed; refused while anything stands on it or is measured from it (named), or while it is locked.</summary>
    static JsonNode? Remove(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var p = PlaneArg(def, a);
        var name = (string)p["name"]!;
        if (p["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var locked) && locked) throw new CommandException($"„{name}” is locked: unlock it to remove it.");
        if (UsersOf(def, name) is { Count: > 0 } users) throw new CommandException($"„{name}” holds {string.Join(", ", users)}: put them elsewhere first.");
        PlanesOf(def).Remove(p);
        if (PlanesOf(def).Count == 0) def.Remove("planes");
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    /// <summary>
    /// {partId, from (a plane's name, or xy / xz / yz for an origin plane), to (a plane's name), param, create?}: the dimension from
    /// <c>from</c> to <c>to</c> labelled with a parameter (Revit's label on a dimension between reference planes): <c>to</c> is measured
    /// from <c>from</c> by the parameter, on the side it stands now, and follows it from then on. A parameter the part lacks is made
    /// (a length, its default the distance now) when <c>create</c> is true, else refused. A locked <c>to</c> is refused. → {name, param, formula}.
    /// </summary>
    static JsonNode? Label(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var to = PlaneArg(def, a, "to");
        var name = (string)to["name"]!;
        var kind = (string)to["plane"]!;
        var fromName = (string?)a["from"] is { Length: > 0 } fn && !Parts.Planes.Contains(fn) && !string.Equals(fn, OriginName(kind), StringComparison.OrdinalIgnoreCase) ? fn : null;
        var fromPlane = fromName == null ? null : Find(def, fromName) ?? throw new CommandException($"The part has no plane „{fromName}”.");
        if (fromPlane != null && (string?)fromPlane["plane"] != kind) throw new CommandException($"„{fromName}” and „{name}” are not parallel: a dimension between them cannot be labelled.");
        if (fromPlane != null && string.Equals((string?)fromPlane["name"], name, StringComparison.OrdinalIgnoreCase)) throw new CommandException("A dimension needs two planes.");
        if (to["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var locked) && locked) throw new CommandException($"„{name}” is locked: unlock it to label its dimension.");
        var key = PartParams.ValidKey((string?)a["param"]);
        var values = Parts.Values(def, null);
        var here = Distance(def, name, values);
        var base0 = fromName == null ? 0 : Distance(def, fromName, values);
        // From changes to "from" must not make a ring: from may not stand (however far) on to.
        if (fromName != null)
        {
            var at = fromPlane;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (at != null && seen.Add((string)at["name"]!))
            {
                if (string.Equals((string)at["name"]!, name, StringComparison.OrdinalIgnoreCase)) throw new CommandException($"„{fromName}” is measured from „{name}”: label the dimension the other way.");
                at = Find(def, (string?)at["from"]);
            }
        }
        var gap = here - base0;
        var ps = def["params"] as JsonArray ?? (JsonArray)(def["params"] = new JsonArray());
        var param = ps.OfType<JsonObject>().FirstOrDefault(x => string.Equals((string?)x["key"], key, StringComparison.OrdinalIgnoreCase));
        if (param == null)
        {
            if (!(a["create"] is JsonValue cv && cv.TryGetValue<bool>(out var create) && create)) throw new CommandException($"The part has no parameter „{key}”.");
            param = new JsonObject { ["key"] = key, ["label"] = key, ["kind"] = "length", ["default"] = Math.Round(Math.Abs(gap), 9) };
            ps.Add((JsonNode)param);
        }
        key = (string)param["key"]!;
        var formula = gap < -1e-9 ? $"-{key}" : key;
        to["offset"] = formula;
        if (fromName != null) to["from"] = (string)fromPlane!["name"]!; else to.Remove("from");
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["name"] = name, ["param"] = key, ["formula"] = formula };
    }

    /// <summary>{partId, name}: a labelled plane's dimension unlabelled: the plane stays where the parameter has it now, as a number.</summary>
    static JsonNode? Unlabel(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var p = PlaneArg(def, a);
        if (p["offset"] is not JsonValue ov || !ov.TryGetValue<string>(out _)) return null;
        p["offset"] = Math.Round(Parts.Eval(p["offset"], Parts.Values(def, null), (string)p["name"]!), 9);
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    /// <summary>{partId} → {planes: [{name, plane, offset, from?, locked?, role?, at (its distance now, for the placed part's values), formula (its whole formula), label? (the parameter of its dimension)}]}.</summary>
    static JsonNode Tree(IQueryContext q, JsonObject a)
    {
        var e = q.Model.Get((string?)a["partId"] ?? "") ?? throw new CommandException("There is no such part.");
        var type = Parts.IsInstance(e) ? Parts.TypeOf(q.Model, e) : e;
        var def = Parts.DefOf(type);
        var values = Parts.IsInstance(e) && def != null ? PartParams.Resolve(def, Parts.OwnOf(def, e)).Numbers : def != null ? PartParams.Resolve(def, null).Numbers : [];
        return new JsonObject { ["planes"] = Describe(def, values) };
    }

    /// <summary>The part's planes as the editor shows them, for some values.</summary>
    public static JsonArray Describe(JsonObject? def, IReadOnlyDictionary<string, double> values)
    {
        var o = new JsonArray();
        foreach (var p in PlanesOf(def).OfType<JsonObject>())
        {
            var name = (string)p["name"]!;
            var x = (JsonObject)p.DeepClone();
            try { x["at"] = Math.Round(Distance(def, name, values), 9); x["formula"] = Formula(def, name); }
            catch (CommandException ex) { x["problem"] = ex.Message; }
            if (p["offset"] is JsonValue ov && ov.TryGetValue<string>(out var f) && Expr.Names(f) is { Count: 1 } names) x["label"] = names[0];
            o.Add((JsonNode)x);
        }
        return o;
    }

    public static void Register(IModuleRegistry r)
    {
        r.Command("addPartPlane", "Add reference plane to part", Add);
        r.Command("updatePartPlane", "Change part reference plane", Update);
        r.Command("removePartPlane", "Remove part reference plane", Remove);
        r.Command("labelPartPlanes", "Label dimension with parameter", Label);
        r.Command("unlabelPartPlane", "Take label off dimension", Unlabel);
        r.Query("partPlanes", Tree);
    }
}
