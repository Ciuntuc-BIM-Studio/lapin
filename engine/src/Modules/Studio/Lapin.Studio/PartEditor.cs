using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The Parts editor's commands (docs/plan-parts-editor.md §3, decision 1068): the part's own steps, its sizes, and the placed part it
/// is edited on. A step is picked on a placed part, in the world, and kept in the part's frame, so every object of the part has it.
/// </summary>
public static class PartEditor
{
    /// <summary>On a placed part made only to edit its part on.</summary>
    public const string Temporary = "partEditor";

    static JsonArray Steps(JsonObject def) => def["features"] as JsonArray ?? (JsonArray)(def["features"] = new JsonArray());

    static (Entity Type, JsonObject Def, JsonArray Steps, int Index) Target(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var steps = Steps(def);
        return Json.Number(a["index"]) is { } i && i >= 0 && i < steps.Count ? (type, def, steps, (int)i) : throw new CommandException($"„{type.Name}” has no such step.");
    }

    /// <summary>A step in the world taken into a placed part's frame.</summary>
    static void ToPart(JsonObject f, Entity e, IModelView m)
    {
        var at = Args.TryPoint(e.Attrs["at"]) ?? default;
        var origin = new Vec3(at.X, at.Y, Spatial.Elevation(m, e) + e.Num("z"));
        var t = e.Num("rotation") * Math.PI / 180;
        var (c, s) = (Math.Cos(t), Math.Sin(t));
        var mirror = e.Bool("mirror");
        Vec3 Dir(Vec3 d) { var x = d.X * c + d.Y * s; return new Vec3(mirror ? -x : x, -d.X * s + d.Y * c, d.Z); }
        foreach (var key in new[] { "point", "a", "b", "centre" }) if (Features.P(f[key]) is { } p) f[key] = Features.J(Dir(p - origin));
        foreach (var key in new[] { "normal", "axis", "step", "rowStep", "levelStep", "by" }) if (Features.P(f[key]) is { } d) f[key] = Features.J(Dir(d));
        if (f["edges"] is JsonArray edges)
            f["edges"] = new JsonArray([.. edges.OfType<JsonArray>().Select(x => (JsonNode)new JsonArray(Features.J(Dir(Features.P(x[0])!.Value - origin)), Features.J(Dir(Features.P(x[1])!.Value - origin))))]);
        // Turned over, it turns the other way.
        if (mirror && Json.Number(f["angle"]) is { } angle && (string?)f["op"] is "rotate" or "array") f["angle"] = -angle;
    }

    /// <summary>{partId: a placed part, feature} → {index}: a step done on the part, picked on that object; every object of the part follows.</summary>
    static JsonNode? AddStep(ICommandContext ctx, JsonObject a)
    {
        var e = ctx.Model.Get((string?)a["partId"] ?? "") is { } x && Parts.IsInstance(x) ? x : throw new CommandException("Pick the step on a placed part.");
        if (a["feature"] is not JsonObject given) throw new CommandException("Which step: {op, …}.");
        if (!Features.Ops.Contains((string?)given["op"] ?? "")) throw new CommandException($"„{(string?)given["op"]}” is not a step ({string.Join(", ", Features.Ops)}).");
        PartBodies.Use(ctx.Services);
        var (type, def) = PartSketches.PartOf(ctx.Model, e.Id);
        var values = Parts.Values(def, Parts.OwnOf(def, e));
        // A number given as a formula is picked with what it is now, and kept as the formula.
        var f = (JsonObject)given.DeepClone();
        var formulas = PartBodies.StepNumbers.Where(k => f[k] is JsonValue v && v.TryGetValue<string>(out _)).ToDictionary(k => k, k => f[k]!.DeepClone());
        foreach (var (k, v) in formulas) f[k] = Parts.Eval(v, values, "The step");
        f = StudioModule.Resolve(ctx, e, f);
        foreach (var (k, v) in formulas) f[k] = v;
        ToPart(f, e, ctx.Model);
        var built = PartBodies.Build(def, values);
        if (built.Items.Count == 0) throw new CommandException("The part has no body of its own to do it on.");
        var op = (string?)f["op"];
        // A picked face or edge is one body's: the step is done there, and follows its corners.
        PartBodies.Item? on = null;
        if (op is "chamfer" or "fillet")
        {
            var (p, q) = Features.P(f["a"]) is { } pa && Features.P(f["b"]) is { } pb ? (pa, pb) : f["edges"]?[0] is JsonArray first ? (Features.P(first[0])!.Value, Features.P(first[1])!.Value) : default;
            on = built.Items.FirstOrDefault(i => BrepPick.Find([i.Solid], p, q, 1e-4) is { } edge && BrepPick.SegDistance(edge.A, edge.B, (p + q) * 0.5) < 1e-3)
                ?? throw new CommandException("That edge is made by a step of this object only: the part does not have it.");
        }
        else if (op == "pushPull")
            on = (Features.P(f["point"]) is { } p && Features.P(f["normal"]) is { } n ? built.Items.FirstOrDefault(i => BrepPick.Face([i.Solid], p, n, 1e-3, inside: true) != null) : null)
                ?? throw new CommandException("That face is made by a step of this object only: the part does not have it.");
        if (on != null)
        {
            f["on"] = on.Name;
            if (PartAnchors.Make(f, built, on.Solid) is { } anchors) f["anchors"] = anchors;
        }
        var before = built.Problems.Count;
        var steps = Steps(def);
        steps.Add((JsonNode)f);
        if (PartBodies.Build(def, values) is { } after && after.Problems.Count > before) throw new CommandException(after.Problems[^1]);
        PartSketches.Commit(ctx, type, def);
        return new JsonObject { ["index"] = steps.Count - 1 };
    }

    /// <summary>{partId, index, set: {…}}: a step's numbers (each a number or a formula), whether it is off, its condition; null takes one away.</summary>
    static JsonNode? UpdateStep(ICommandContext ctx, JsonObject a)
    {
        var (type, def, steps, i) = Target(ctx, a);
        var f = (JsonObject)steps[i]!;
        foreach (var (key, v) in a["set"] as JsonObject ?? throw new CommandException("What changes: {set: {…}}?"))
        {
            if (key is "op" or "anchors" or "on") throw new CommandException($"A step's {key} is not changed: remove it and do it again.");
            if (v == null) f.Remove(key); else f[key] = v.DeepClone();
            // A pick given by hand stands where it says.
            if (key is "a" or "b" or "point" or "normal" or "edges") f.Remove("anchors");
        }
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    static JsonNode? MoveStep(ICommandContext ctx, JsonObject a)
    {
        var (type, def, steps, i) = Target(ctx, a);
        var to = Json.Number(a["to"]) is { } t && double.IsFinite(t) ? (int)Math.Clamp(Math.Round(t), 0, steps.Count - 1) : throw new CommandException("Where to: {to: index}.");
        var f = steps[i];
        steps.RemoveAt(i);
        steps.Insert(to, f);
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    static JsonNode? RemoveStep(ICommandContext ctx, JsonObject a)
    {
        var (type, def, steps, i) = Target(ctx, a);
        steps.RemoveAt(i);
        if (steps.Count == 0) def.Remove("features");
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    // ------------------------------------------------------------ sizes

    static JsonArray Sizes(JsonObject def) => def["sizes"] as JsonArray ?? (JsonArray)(def["sizes"] = new JsonArray());

    static JsonObject Size(JsonObject def, Entity type, string? name) =>
        Sizes(def).OfType<JsonObject>().FirstOrDefault(z => string.Equals((string?)z["name"], name, StringComparison.OrdinalIgnoreCase)) ?? throw new CommandException($"„{type.Name}” has no size „{name}”.");

    /// <summary>{partId, name, values?}: a size added; without values, what the placed part named has now.</summary>
    static JsonNode? AddSize(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var values = a["values"] as JsonObject ?? (ctx.Model.Get((string?)a["partId"] ?? "") is { } e && Parts.IsInstance(e) ? Parts.OwnOf(def, e) : null);
        Sizes(def).Add((JsonNode)new JsonObject { ["name"] = (string?)a["name"], ["values"] = values?.DeepClone() ?? new JsonObject() });
        PartSketches.Commit(ctx, type, def);
        return null;
    }

    static JsonNode? UpdateSize(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var size = Size(def, type, (string?)a["name"]);
        var had = (string)size["name"]!;
        if (a["values"] is JsonObject values)
        {
            var own = size["values"] as JsonObject ?? (JsonObject)(size["values"] = new JsonObject());
            foreach (var (k, v) in values)
            {
                if (own.Select(x => x.Key).FirstOrDefault(x => x.Equals(k, StringComparison.OrdinalIgnoreCase)) is { } was) own.Remove(was);
                if (v != null) own[k] = v.DeepClone();
            }
        }
        if (((string?)a["newName"])?.Trim() is { Length: > 0 } name && name != had)
        {
            size["name"] = name;
            Rename(ctx, type, had, name);
        }
        PartSketches.Commit(ctx, type, def);
        if (((string?)a["newName"])?.Trim() is { Length: > 0 } renamed && renamed != had) PartLoad.Note(ctx, type, PartLoad.Size, had, renamed);
        return null;
    }

    /// <summary>A size gone: the objects that had it keep what it gave them, as their own values.</summary>
    static JsonNode? RemoveSize(ICommandContext ctx, JsonObject a)
    {
        var (type, def) = PartSketches.PartOf(ctx.Model, (string?)a["partId"]);
        var size = Size(def, type, (string?)a["name"]);
        foreach (var e in Of(ctx.Model, type, (string)size["name"]!))
        {
            var attrs = e.CloneAttrs();
            attrs["values"] = Parts.OwnOf(Parts.DefOf(type), e)?.DeepClone();
            attrs.Remove("size");
            ctx.Replace(e.With(attrs: attrs));
        }
        var gone = (string)size["name"]!;
        Sizes(def).Remove(size);
        if (Sizes(def).Count == 0) def.Remove("sizes");
        PartSketches.Commit(ctx, type, def);
        PartLoad.Note(ctx, type, PartLoad.Size, gone, null);
        return null;
    }

    static List<Entity> Of(IModelView m, Entity type, string size) =>
        [.. m.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(e => Parts.IsInstance(e) && string.Equals(e.Str("size"), size, StringComparison.OrdinalIgnoreCase))];

    static void Rename(ICommandContext ctx, Entity type, string from, string to)
    {
        foreach (var e in Of(ctx.Model, type, from))
        {
            var attrs = e.CloneAttrs();
            attrs["size"] = to;
            ctx.Replace(e.With(attrs: attrs));
        }
    }

    /// <summary>{ids, size}: placed parts take a size by its name (null: none), their own values for what it sets dropped.</summary>
    static JsonNode? SetSize(ICommandContext ctx, JsonObject a)
    {
        var name = ((string?)a["size"])?.Trim() is { Length: > 0 } n ? n : null;
        PartBodies.Use(ctx.Services);
        foreach (var id in Args.Ids(a))
        {
            var e = ctx.Model.Get(id) is { } x && Parts.IsInstance(x) ? x : throw new CommandException("Not a placed part.");
            var type = Parts.TypeOf(ctx.Model, e) ?? throw new CommandException("Its part is gone.");
            var attrs = e.CloneAttrs();
            if (name == null) attrs.Remove("size");
            else
            {
                var size = Parts.SizeOf(Parts.DefOf(type), name) ?? throw new CommandException($"„{type.Name}” has no size „{name}”.");
                attrs["size"] = name;
                if (attrs["values"] is JsonObject own)
                {
                    foreach (var k in own.Select(v => v.Key).Where(k => size.Any(z => z.Key.Equals(k, StringComparison.OrdinalIgnoreCase))).ToList()) own.Remove(k);
                    if (own.Count == 0) attrs.Remove("values");
                }
            }
            ctx.Replace(e.With(attrs: attrs));
            if (Parts.SetOf(type.Id, Parts.DefOf(type)!, Parts.Values(Parts.DefOf(type)!, Parts.OwnOf(Parts.DefOf(type), ctx.Model.Get(id)!))).Error is { } error) throw new CommandException(error);
        }
        return null;
    }

    // ------------------------------------------------------------ what it is edited on

    static CommandEntry Catalogued(ICommandContext ctx, string name) =>
        (ctx.Services as ModuleCatalog)?.Command(name) ?? throw new CommandException($"The Parts editor needs {name}, not in this product.");

    /// <summary>{typeId, storeyId} → {id, temporary}: a placed part to edit the part on; none standing, one made for it, gone when the editor closes.</summary>
    static JsonNode? Open(ICommandContext ctx, JsonObject a)
    {
        var type = Parts.Require(ctx.Model, (string?)a["typeId"]);
        if (ctx.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).FirstOrDefault(Parts.IsInstance) is { } there)
            return new JsonObject { ["id"] = there.Id, ["temporary"] = there.Bool(Temporary) };
        var id = (string)Parts.Place(ctx, new JsonObject { ["storeyId"] = (string?)a["storeyId"], ["at"] = new JsonArray(0, 0) }, type)!["id"]!;
        var e = ctx.Model.Get(id)!;
        var attrs = e.CloneAttrs();
        attrs[Temporary] = true;
        // It stands at the origin, whatever is there: the part is edited whole, and cuts nothing.
        attrs[CutOrder.Out] = true;
        ctx.Replace(e.With(attrs: attrs));
        return new JsonObject { ["id"] = id, ["temporary"] = true };
    }

    /// <summary>{id}: the placed part made for the editor removed; any other is left.</summary>
    static JsonNode? Close(ICommandContext ctx, JsonObject a)
    {
        if (ctx.Model.Get((string?)a["id"] ?? "") is { } e && Parts.IsInstance(e) && e.Bool(Temporary))
            Catalogued(ctx, "element.delete").Handler(ctx, new JsonObject { ["ids"] = new JsonArray(e.Id) });
        return null;
    }

    public static void Register(IModuleRegistry r)
    {
        // The part's own steps: a feature as studio.addFeature takes it, picked on a placed part.
        r.Command("addPartStep", "Add a step to the part", AddStep);
        r.Command("updatePartStep", "Change a step of the part", UpdateStep);
        r.Command("movePartStep", "Move a step of the part", MoveStep);
        r.Command("removePartStep", "Remove a step of the part", RemoveStep);
        // Sizes: named sets of values a placed part may take.
        r.Command("addPartSize", "Add size", AddSize);
        r.Command("updatePartSize", "Change size", UpdateSize);
        r.Command("removePartSize", "Remove size", RemoveSize);
        r.Command("setPartSize", "Size", SetSize);
        r.Command("duplicatePart", "Duplicate part", (ctx, a) =>
            Catalogued(ctx, "types.duplicate").Handler(ctx, new JsonObject { ["id"] = Parts.Require(ctx.Model, (string?)a["id"]).Id, ["name"] = (string?)a["name"] }));
        r.Command("openPartEditor", "Open the Parts editor", Open);
        r.Command("closePartEditor", "Close the Parts editor", Close);
    }
}

/// <summary>A project saved with the Parts editor open on a part nobody placed: the object made for it is not the project's, nor the elements it holds.</summary>
public sealed class PartEditorUpgrade : IProjectUpgrade
{
    public (IReadOnlyList<Entity> Entities, IReadOnlyList<Relation> Relations) Upgrade(IReadOnlyList<Entity> entities, IReadOnlyList<Relation> relations)
    {
        var gone = new HashSet<string>();
        foreach (var e in entities.Where(e => Parts.IsInstance(e) && e.Bool(PartEditor.Temporary)))
        {
            gone.Add(e.Id);
            foreach (var (_, id) in e.Attrs[PartMembers.IdsAttr] as JsonObject ?? []) if ((string?)id is { } held) gone.Add(held);
        }
        if (gone.Count == 0) return (entities, relations);
        return ([.. entities.Where(e => !gone.Contains(e.Id))],
            [.. relations.Where(r => !gone.Contains(r.Relating) && !(r.Related.Count > 0 && r.Related.All(gone.Contains)))
                .Select(r => r.Related.Any(gone.Contains) ? new Relation(r.Id, r.Class, r.Relating, [.. r.Related.Where(x => !gone.Contains(x))]) : r)]);
    }
}
