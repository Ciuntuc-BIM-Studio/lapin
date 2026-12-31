using System.Text.Json.Nodes;
using Lapin.Drafting.Cad;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// A part's own sketches and bodies edited in the edit mode (decision 520, docs/plan-studio-parametric.md §9): a point dragged
/// (previewed, then committed), sketches added, renamed and removed, bodies pushed from them added, changed and removed. Every
/// command takes <c>partId</c>, the part or a placed part of it, is one undo step, and keeps the definition as every edit does
/// (<see cref="Commit"/>: solved with the defaults, every placed part's values building, or refused).
/// </summary>
public static partial class PartSketches
{
    /// <summary>The values a part's sketch is solved with for a preview: a placed part's own over the defaults, the defaults for the part.</summary>
    static Dictionary<string, double> ValuesFor(IModelView m, string? partId, JsonObject def) =>
        m.Get(partId ?? "") is { } e && Parts.IsInstance(e) ? Parts.Values(def, Parts.OwnOf(def, e)) : Parts.Values(def, null);

    static JsonArray ShapesJson(IReadOnlyList<(string Id, Shape Shape)> order, IReadOnlyDictionary<string, Shape> solved) =>
        new(order.Select(s => (JsonNode)ShapeJson(s.Id, solved.TryGetValue(s.Id, out var sv) ? sv : s.Shape)).ToArray());

    /// <summary>A drag's arguments: the shape of the sketch, its point part written the one way, where to.</summary>
    static (string Shape, string Part, Vec2 To) DragArgs(JsonObject sketch, JsonObject a)
    {
        var id = (string?)a["shape"];
        var shape = ShapesOf(sketch).FirstOrDefault(s => s.Id == id).Shape ?? throw new CommandException($"The sketch has no shape „{id}”.");
        if (SketchConstraints.Classify(shape, (string?)a["part"] ?? "") is not (SketchConstraints.RefKind.Point, var part))
            throw new CommandException("Drag a point: start, end, center or vertex:i.");
        var to = Args.TryPoint(a["to"]) ?? throw new CommandException("Where to: [u, v] on the sketch's plane.");
        return (id!, part, to);
    }

    /// <summary>
    /// {partId, sketchId, shape, part, to: [u, v], values?: "instance" | "defaults"} → {ok, reason?, shapes}: the sketch's shapes after
    /// the drag, solved with the placed part's values (or the defaults for the part itself); nothing kept. <c>values: "defaults"</c>
    /// solves with the part's defaults whatever <c>partId</c> names: what <c>partSketchDrag</c> keeps, so the sketch editor (which edits
    /// the part's definition, its stored shapes) previews exactly what is committed.
    /// </summary>
    public static JsonNode DragPreview(IQueryContext q, JsonObject a)
    {
        var m = q.Model;
        var (type, def) = PartOf(m, (string?)a["partId"]);
        var sketch = Find(def, (string?)a["sketchId"]) ?? throw new CommandException($"„{type.Name}” has no sketch „{(string?)a["sketchId"]}”.");
        var (shape, part, to) = DragArgs(sketch, a);
        var order = ShapesOf(sketch);
        var values = (string?)a["values"] switch
        {
            null or "instance" => ValuesFor(m, (string?)a["partId"], def),
            "defaults" => Parts.Values(def, null),
            var other => throw new CommandException($"values is „instance” or „defaults”, not „{other}”."),
        };
        var r = SketchConstraints.DragLocal(order, ConstraintsOf(sketch), values, shape, part, to);
        if (r.Error != null) return new JsonObject { ["ok"] = false, ["reason"] = r.Error, ["shapes"] = new JsonArray() };
        return new JsonObject { ["ok"] = true, ["shapes"] = ShapesJson(order, r.Shapes()) };
    }

    /// <summary>{partId, sketchId, shape, part, to: [u, v]} → {ok, shapes}: the drag kept, solved with the defaults; refused with why when the goal cannot be reached.</summary>
    public static JsonNode? Drag(ICommandContext ctx, JsonObject a)
    {
        var (type, def, sketch) = Target(ctx, a);
        var (shape, part, to) = DragArgs(sketch, a);
        var order = ShapesOf(sketch);
        var r = SketchConstraints.DragLocal(order, ConstraintsOf(sketch), Parts.Values(def, null), shape, part, to);
        if (r.Error != null) throw new CommandException(r.Error + " Nothing was changed.");
        sketch["shapes"] = ShapesJson(order, r.Shapes());
        Commit(ctx, type, def);
        return new JsonObject { ["ok"] = true, ["shapes"] = sketch["shapes"]!.DeepClone() };
    }

    // ------------------------------------------------------------ sketches

    /// <summary>{partId, name?, plane: xy | xz | yz, offset?: [x, y, z]} → {id}: a new, empty sketch of the part.</summary>
    public static JsonNode? AddSketch(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartOf(ctx.Model, (string?)a["partId"]);
        var plane = (string?)a["plane"] ?? "xy";
        if (!Parts.Planes.Contains(plane)) throw new CommandException($"A sketch's plane is {string.Join(", ", Parts.Planes)}.");
        var list = def["sketches"] as JsonArray ?? (JsonArray)(def["sketches"] = new JsonArray());
        var id = Next(list.OfType<JsonObject>().Select(s => (string?)s["id"]).OfType<string>(), "s");
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : $"Sketch {list.Count + 1}";
        var sketch = new JsonObject { ["id"] = id, ["name"] = name, ["plane"] = plane };
        if (a["offset"] is { } off)
        {
            if (off is not JsonArray { Count: 3 } oa) throw new CommandException("A sketch's offset is [x, y, z], numbers or formulas.");
            sketch["offset"] = oa.DeepClone();
        }
        sketch["shapes"] = new JsonArray();
        sketch["constraints"] = new JsonArray();
        list.Add((JsonNode)sketch);
        Commit(ctx, type, def);
        return new JsonObject { ["id"] = id };
    }

    /// <summary>{partId, sketchId, name}.</summary>
    public static JsonNode? RenameSketch(ICommandContext ctx, JsonObject a)
    {
        var (type, def, sketch) = Target(ctx, a);
        sketch["name"] = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : throw new CommandException("A sketch needs a name.");
        Commit(ctx, type, def);
        return null;
    }

    /// <summary>{partId, sketchId, name?, plane?, offset? ([x, y, z], numbers or formulas; null: on its origin plane)}: a sketch put elsewhere, its bodies with it.</summary>
    public static JsonNode? UpdateSketch(ICommandContext ctx, JsonObject a)
    {
        var (type, def, sketch) = Target(ctx, a);
        if (((string?)a["name"])?.Trim() is { Length: > 0 } n) sketch["name"] = n;
        if ((string?)a["plane"] is { } plane) sketch["plane"] = Parts.Planes.Contains(plane) ? plane : throw new CommandException($"A sketch's plane is {string.Join(", ", Parts.Planes)}.");
        if (a.ContainsKey("offset"))
        {
            if (a["offset"] == null) sketch.Remove("offset");
            else sketch["offset"] = a["offset"] is JsonArray { Count: 3 } off ? off.DeepClone() : throw new CommandException("A sketch's offset is [x, y, z], numbers or formulas.");
        }
        Commit(ctx, type, def);
        return null;
    }

    /// <summary>{partId, sketchId}: refused while a body is drawn from it (the message names them).</summary>
    public static JsonNode? RemoveSketch(ICommandContext ctx, JsonObject a)
    {
        var (type, def, sketch) = Target(ctx, a);
        var sid = (string?)sketch["id"];
        var users = Bodies(def).Where(b => (string?)b.Body["sketch"] == sid || b.Body["path"] is JsonObject p && PartPaths.Sketches(p).Contains(sid) || (b.Body["profiles"] as JsonArray ?? []).Any(x => x is JsonValue v && v.TryGetValue<string>(out var pid) && pid == sid)).Select(b => b.Name).ToList();
        if (users.Count > 0)
            throw new CommandException($"„{(string?)sketch["name"]}” is the outline of {string.Join(", ", users.Select(u => $"„{u}”"))}: remove those bodies or draw them from another sketch first.");
        var list = (JsonArray)def["sketches"]!;
        list.Remove(sketch);
        if (list.Count == 0) def.Remove("sketches");
        Commit(ctx, type, def);
        return null;
    }

    // ------------------------------------------------------------ bodies

    /// <summary>A definition's bodies with their names (given, or <c>Body n</c> by their place).</summary>
    static List<(string Name, JsonObject Body)> Bodies(JsonObject def) =>
        [.. (def["bodies"] as JsonArray ?? []).OfType<JsonObject>().Select((b, i) => (Parts.BodyName(b, i + 1), b))];

    /// <summary>A depth or a condition as given: a number, or a formula of the part's parameters (a yes or no is 1 or 0).</summary>
    static JsonNode Formula(JsonNode? n, IReadOnlyDictionary<string, double> defaults, string what)
    {
        JsonNode o = n switch
        {
            JsonValue v when v.TryGetValue<bool>(out var b) => JsonValue.Create(b ? 1 : 0),
            JsonValue v when v.TryGetValue<string>(out var s) && s.Trim().Length > 0 => JsonValue.Create(s.Trim()),
            JsonValue v when Json.Number(v) is { } x && double.IsFinite(x) => JsonValue.Create(x),
            _ => throw new CommandException($"{what} is a number or a formula of the part's parameters."),
        };
        Parts.Eval(o, defaults, what);
        return o;
    }

    /// <summary>How a body is made and what it does to those before it, as given (a null clears): the fields added by the Parts editor.</summary>
    static void Fields(JsonObject body, JsonObject a, IReadOnlyDictionary<string, double> defaults, string name)
    {
        foreach (var key in new[] { "op", "mode", "of", "axis", "material", "path", "profiles", "symmetric", "smooth", "match", "offset", "twistAbout" })
            if (a.ContainsKey(key)) { if (a[key] is { } v && !(v is JsonValue s && s.TryGetValue<string>(out var t) && t.Trim().Length == 0)) body[key] = v.DeepClone(); else body.Remove(key); }
        foreach (var key in PartBodies.BodyNumbers)
            if (a.ContainsKey(key)) { if (a[key] == null) body.Remove(key); else body[key] = Formula(a[key], defaults, $"„{name}”'s {key}"); }
        // A twist's centre (decision 4348): [u, v] on the sketch, each a number or a formula.
        if (body["twistAbout"] is { } about)
        {
            if (about is not JsonArray { Count: 2 } at) throw new CommandException($"„{name}”'s twistAbout is the point it turns about, [u, v] on its sketch.");
            body["twistAbout"] = new JsonArray(Formula(at[0], defaults, $"„{name}”'s twistAbout"), Formula(at[1], defaults, $"„{name}”'s twistAbout"));
        }
        // A board's grain and part type (decision 1573).
        StudioBoards.BodyFields(body, a);
        // A panel's face, alignment, shift, limits and insets (decision 3181).
        PartPanels.Fields(body, a, defaults, name);
    }

    static void Holes(JsonObject body, JsonNode? given)
    {
        if (given is JsonValue v && v.TryGetValue<string>(out var s) && s == PartBodies.AutoHoles) body["holes"] = s;
        else if (HoleIds(given) is { Count: > 0 } holes) body["holes"] = holes;
        else body.Remove("holes");
    }

    /// <summary>{partId, name, to}: a body made earlier or later (0 the first): what it joins or cuts must stay before it.</summary>
    public static JsonNode? MoveBody(ICommandContext ctx, JsonObject a)
    {
        var (type, def, body, _) = BodyTarget(ctx, a);
        var list = (JsonArray)def["bodies"]!;
        var to = Json.Number(a["to"]) is { } t && double.IsFinite(t) ? (int)Math.Clamp(Math.Round(t), 0, list.Count - 1) : throw new CommandException("Where to: {to: index}.");
        foreach (var (n, b) in Bodies(def)) b["name"] = n;
        list.Remove(body);
        list.Insert(to, body);
        Commit(ctx, type, def);
        return null;
    }

    static JsonArray? HoleIds(JsonNode? n) => n switch
    {
        null => null,
        JsonArray arr => new JsonArray([.. arr.Select(h => (JsonNode)((string?)h ?? throw new CommandException("A body's holes name shapes of its sketch.")))]),
        _ => throw new CommandException("A body's holes are [shape ids]."),
    };

    /// <summary>{partId, sketchId, shape?, holes?, depth, name?, when?} → {name}: a body pushed from a closed outline of the sketch.</summary>
    public static JsonNode? AddBody(ICommandContext ctx, JsonObject a)
    {
        var (type, def, sketch) = Target(ctx, a);
        var defaults = Parts.Values(def, null);
        var names = Bodies(def).Select(b => b.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var name = ((string?)a["name"])?.Trim() is { Length: > 0 } n ? n : null;
        if (name != null && names.Contains(name)) throw new CommandException($"The part has a body „{name}” already.");
        if (name == null)
            for (var k = names.Count + 1; name == null; k++)
                if (!names.Contains($"Body {k}")) name = $"Body {k}";
        var body = new JsonObject { ["name"] = name, ["sketch"] = (string?)sketch["id"] };
        if (((string?)a["shape"])?.Trim() is { Length: > 0 } shape) body["shape"] = shape;
        if (a["regions"] is JsonArray { Count: > 0 } regions) body["regions"] = regions.DeepClone();
        else Holes(body, a["holes"]);
        Fields(body, a, defaults, name);
        if (a["depth"] != null || ((string?)body["op"] ?? "extrude") == "extrude") body["depth"] = Formula(a["depth"], defaults, $"„{name}”'s depth");
        if (a["when"] != null) body["when"] = Formula(a["when"], defaults, $"„{name}”'s condition");
        var list = def["bodies"] as JsonArray ?? (JsonArray)(def["bodies"] = new JsonArray());
        list.Add((JsonNode)body);
        Commit(ctx, type, def);
        return new JsonObject { ["name"] = name };
    }

    static (Entity Type, JsonObject Def, JsonObject Body, string Name) BodyTarget(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartOf(ctx.Model, (string?)a["partId"]);
        var name = (string?)a["name"];
        var (found, body) = Bodies(def).FirstOrDefault(b => string.Equals(b.Name, name, StringComparison.OrdinalIgnoreCase));
        return body != null ? (type, def, body, found) : throw new CommandException($"„{type.Name}” has no body „{name}”.");
    }

    /// <summary>
    /// {partId, name, depth?, when?, newName?, shape?, holes?, sketchId?}: a body changed. <c>when</c>, <c>shape</c> or <c>holes</c>
    /// given as null are cleared (the sketch's first closed outline, no condition, no holes); <c>sketchId</c> draws it from another
    /// sketch (its outline and holes cleared unless given). A body of corners takes depth, when and a new name only.
    /// </summary>
    public static JsonNode? UpdateBody(ICommandContext ctx, JsonObject a)
    {
        var (type, def, body, name) = BodyTarget(ctx, a);
        var defaults = Parts.Values(def, null);
        if (((string?)a["newName"])?.Trim() is { Length: > 0 } newName && newName != name)
        {
            if (Bodies(def).Any(b => b.Body != body && string.Equals(b.Name, newName, StringComparison.OrdinalIgnoreCase)))
                throw new CommandException($"The part has a body „{newName}” already.");
            // What names it follows: the bodies that act on it, the steps done on it.
            foreach (var (_, b) in Bodies(def)) if (string.Equals((string?)b["of"], name, StringComparison.OrdinalIgnoreCase)) b["of"] = newName;
            // The panels made from it, or stopping at it (decision 3181).
            PartPanels.Renamed(def, name, newName);
            foreach (var f in (def["features"] as JsonArray ?? []).OfType<JsonObject>())
            {
                if (string.Equals((string?)f["on"], name, StringComparison.OrdinalIgnoreCase)) f["on"] = newName;
                PartAnchors.Rename(f["anchors"], name, newName);
                // The bodies a union unites (decision 4367).
                if (f["of"] is JsonArray of)
                    for (var i = 0; i < of.Count; i++) if (string.Equals((string?)of[i], name, StringComparison.OrdinalIgnoreCase)) of[i] = newName;
            }
            // A body's own steps may pick corners of any body (PR 279).
            foreach (var (_, b) in Bodies(def))
                foreach (var f in (b["steps"] as JsonArray ?? []).OfType<JsonObject>())
                {
                    if (string.Equals((string?)f["on"], name, StringComparison.OrdinalIgnoreCase)) f["on"] = newName;
                    PartAnchors.Rename(f["anchors"], name, newName);
                }
            body["name"] = name = newName;
        }
        if (a["depth"] != null) body["depth"] = Formula(a["depth"], defaults, $"„{name}”'s depth");
        Fields(body, a, defaults, name);
        if (a.ContainsKey("when"))
        {
            if (a["when"] == null) body.Remove("when");
            else body["when"] = Formula(a["when"], defaults, $"„{name}”'s condition");
        }
        var drawn = a.ContainsKey("shape") || a.ContainsKey("holes") || a["sketchId"] != null;
        if (drawn && body["sketch"] == null) throw new CommandException($"„{name}” is drawn by its corners: only its depth, condition and name change here.");
        if ((string?)a["sketchId"] is { } sid && sid != (string?)body["sketch"])
        {
            if (Find(def, sid) == null) throw new CommandException($"„{type.Name}” has no sketch „{sid}”.");
            body["sketch"] = sid;
            body.Remove("shape");
            body.Remove("holes");
        }
        if (a.ContainsKey("shape"))
        {
            if (((string?)a["shape"])?.Trim() is { Length: > 0 } shape) body["shape"] = shape; else body.Remove("shape");
        }
        if (a.ContainsKey("holes"))
            Holes(body, a["holes"]);
        Commit(ctx, type, def);
        return new JsonObject { ["name"] = name };
    }

    /// <summary>{partId, name}: refused for the part's last body.</summary>
    public static JsonNode? RemoveBody(ICommandContext ctx, JsonObject a)
    {
        var (type, def, body, name) = BodyTarget(ctx, a);
        var list = (JsonArray)def["bodies"]!;
        if (list.Count <= 1) throw new CommandException($"„{name}” is the part's last body: a part has one body at least.");
        if (Bodies(def).Where(b => string.Equals((string?)b.Body["of"], name, StringComparison.OrdinalIgnoreCase)).Select(b => b.Name).FirstOrDefault() is { } acts)
            throw new CommandException($"„{acts}” acts on „{name}”: change or remove it first.");
        // The bodies after it named by their place keep their names.
        var named = Bodies(def);
        foreach (var (n, b) in named) if (b != body && (string?)b["name"] is not { Length: > 0 }) b["name"] = n;
        if (PartPanels.IsDriving(body) && Bodies(def).FirstOrDefault(b => PartPanels.Is(b.Body) && PartPanels.FromOf(def, b.Body) == name).Name is { } made)
            throw new CommandException($"„{made}” is made from „{name}”: remove the panels made from it first, or switch it off.");
        // A panel removed: those stopping at it no longer do.
        PartPanels.Removed(def, name);
        // A union no longer names it; one left with a single body goes (decision 4367).
        if (def["features"] is JsonArray steps)
            foreach (var f in steps.OfType<JsonObject>().Where(f => (string?)f["op"] == PartBodies.Union && f["of"] is JsonArray).ToList())
            {
                var of = (JsonArray)f["of"]!;
                foreach (var x in of.Where(x => string.Equals((string?)x, name, StringComparison.OrdinalIgnoreCase)).ToList()) of.Remove(x);
                if (of.Count < 2) steps.Remove(f);
            }
        list.Remove(body);
        Commit(ctx, type, def);
        return null;
    }

    static void RegisterEdit(IModuleRegistry r)
    {
        // A point of a part's sketch dragged: previewed with a placed part's values (nothing kept), then kept with the defaults.
        // catalogue description: A point of a part's stored sketch dragged, nothing kept: {partId, sketchId, shape, part, to: [u, v], values?: instance | defaults} → {ok, reason?, shapes}.
        r.Query("partSketchDragPreview", DragPreview);
        // catalogue description: A point of a part's stored sketch dragged and kept, solved with the defaults, without opening a board: {partId, sketchId, shape, part, to: [u, v]}.
        r.Command("partSketchDrag", "Drag in part sketch", Drag);
        // A part's sketches: added (empty, on an origin plane), renamed, removed while no body is drawn from them.
        r.Command("addPartSketch", "New part sketch", AddSketch);
        r.Command("renamePartSketch", "Rename part sketch", RenameSketch);
        r.Command("updatePartSketch", "Change part sketch", UpdateSketch);
        r.Command("movePartBody", "Move body", MoveBody);
        r.Command("removePartSketch", "Remove part sketch", RemoveSketch);
        // A part's bodies pushed from its sketches' closed outlines.
        r.Command("addPartBody", "New body", AddBody);
        r.Command("updatePartBody", "Change body", UpdateBody);
        r.Command("removePartBody", "Remove body", RemoveBody);
    }
}
