using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// <see cref="IPartImports"/> (contract 1.5, decision 5015): an extension's part types made Studio parts with fixed bodies
/// (<see cref="PartMesh"/>) and its instances placed parts of them, through the same definition, placing, sharing and IFC writing
/// as any part. What ties them to the extension is <see cref="Key"/> on each: <c>{source, key, type?, given}</c>, <c>given</c> what the
/// last import set (name, IFC class, predefined type, each body's material), so a field the user has changed since is told apart and kept.
/// </summary>
public sealed class ExtensionParts : IPartImports
{
    public const string Key = "imported";
    const string Proxy = IfcClass.BuildingElementProxy;

    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>Who brought an entity in and under which key, when an extension did.</summary>
    static (string Source, string Key, JsonObject Given, string? Type)? Tag(Entity e) =>
        e.Attrs[Key] is JsonObject o && Str(o["source"]) is { } s && Str(o["key"]) is { } k
            ? (s, k, o["given"] as JsonObject ?? [], Str(o["type"])) : null;

    static JsonObject TagOf(string source, string key, JsonObject given, string? type = null)
    {
        var o = new JsonObject { ["source"] = source, ["key"] = key };
        if (type != null) o["type"] = type;
        o["given"] = given;
        return o;
    }

    public IReadOnlyList<ImportedPartType> Types(IModelView model, string source) =>
        [.. model.OfClass(Parts.TypeClass).Where(t => Tag(t)?.Source == source).OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(t =>
        {
            var def = Parts.DefOf(t);
            var mats = new Dictionary<string, string?>(StringComparer.Ordinal);
            var i = 0;
            foreach (var b in (def?["bodies"] as JsonArray ?? []).OfType<JsonObject>())
            {
                i++;
                var m = Str(b["material"]);
                mats[Parts.BodyName(b, i)] = m != null && model.Get(m) is { Class: IfcClass.Material } me ? me.Name : m;
            }
            return new ImportedPartType(Tag(t)!.Value.Key, t.Id, t.Name, Str(def?["ifcClass"]) ?? Proxy, t.PredefinedType, mats, Parts.Uses(model, t));
        })];

    public string? Check(PartBodyImport body) => Closed(body).Why;

    public PartImported Remap(ICommandContext ctx, string source, string key, PartRemap change)
    {
        var type = ctx.Model.OfClass(Parts.TypeClass).FirstOrDefault(t => Tag(t) is { } g && g.Source == source && g.Key == key)
            ?? throw new CommandException($"There is no part type „{key}” brought in by {source}.");
        var def = (Parts.DefOf(type) ?? throw new CommandException($"„{type.Name}” has no part definition.")).DeepClone().AsObject();
        var changed = new List<string>();
        if (change.IfcClass?.Trim() is { Length: > 0 } cls && cls != (Str(def["ifcClass"]) ?? Proxy)) { def["ifcClass"] = cls; changed.Add("ifcClass"); }
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
        {
            i++;
            var bodyName = Parts.BodyName(b, i);
            if (change.Materials?.TryGetValue(bodyName, out var mat) != true || string.IsNullOrWhiteSpace(mat)) continue;
            var m = Materials.Ensure(ctx, mat.Trim());
            if (Str(b["material"]) == m.Id) continue;
            b["material"] = m.Id;
            changed.Add($"material:{bodyName}");
        }
        var name = change.Name?.Trim() is { Length: > 0 } n && n != type.Name ? n : null;
        if (name != null) changed.Add("name");
        Parts.Update(ctx, new JsonObject { ["def"] = def, ["name"] = name }, type);
        if (change.PredefinedType is { } pre && pre != type.PredefinedType)
        {
            var now = ctx.Model.Get(type.Id)!;
            var p = pre.Trim().Length == 0 ? null : pre.Trim();
            ctx.Replace(new Entity(now.Id, now.Class, now.Name, now.CloneAttrs(), p));
            foreach (var x in ctx.Model.RelatedOf(type.Id, IfcClass.RelDefinesByType).Where(Parts.IsInstance).ToList())
                if (x.PredefinedType == type.PredefinedType) ctx.Replace(new Entity(x.Id, x.Class, x.Name, x.CloneAttrs(), p));
            changed.Add("predefinedType");
        }
        // What the extension set is its own, not the user's (decision 5359): kept in the tag, so a later import still updates what
        // its source changes, while a user's own edit since still wins.
        if (changed.Count > 0 && ctx.Model.Get(type.Id) is { } done && done.Attrs[Key] is JsonObject tag)
        {
            var doneDef = Parts.DefOf(done) ?? [];
            var remapped = (tag["remapped"] as JsonObject)?.DeepClone().AsObject() ?? [];
            var remappedMats = remapped["materials"] as JsonObject ?? [];
            foreach (var what in changed)
                switch (what)
                {
                    case "name": remapped["name"] = done.Name; break;
                    case "ifcClass": remapped["ifcClass"] = Str(doneDef["ifcClass"]) ?? Proxy; break;
                    case "predefinedType": remapped["predefinedType"] = done.PredefinedType; break;
                    default:
                        var bodyName = what["material:".Length..];
                        var k = 0;
                        foreach (var b in (doneDef["bodies"] as JsonArray ?? []).OfType<JsonObject>())
                            if (Parts.BodyName(b, ++k) == bodyName) remappedMats[bodyName] = Str(b["material"]);
                        break;
                }
            if (remappedMats.Count > 0) remapped["materials"] = remappedMats.DeepClone();
            var attrs = done.CloneAttrs();
            var newTag = tag.DeepClone().AsObject();
            newTag["remapped"] = remapped.DeepClone();
            attrs[Key] = newTag;
            ctx.Replace(done.With(attrs: attrs));
        }
        return new PartImported(key, type.Id, false, changed);
    }

    public PartImportResult Import(ICommandContext ctx, PartImport import)
    {
        var source = import.Source?.Trim() is { Length: > 0 } src ? src : throw new CommandException("An import names its source (the extension's module id).");
        foreach (var t in import.Types)
            if (t.PropertySet is { } ps && (ps.StartsWith("Pset_", StringComparison.OrdinalIgnoreCase) || ps.Trim().Length == 0))
                throw new CommandException($"„{ps}” cannot be an extension's property set: IFC keeps „Pset_” for its own sets.");
        var problems = new List<PartImportProblem>();
        var typesOut = new List<PartImported>();
        var instancesOut = new List<PartImported>();
        var model = ctx.Model;
        var oldTypes = model.OfClass(Parts.TypeClass).Where(t => Tag(t)?.Source == source).GroupBy(t => Tag(t)!.Value.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var made = new Dictionary<string, Entity>(StringComparer.Ordinal);
        var sets = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var t in import.Types)
        {
            if (string.IsNullOrWhiteSpace(t.Key)) { problems.Add(new("", $"„{t.Name}”: a type needs its key.")); continue; }
            if (made.ContainsKey(t.Key)) { problems.Add(new(t.Key, $"„{t.Name}”: the key „{t.Key}” is there twice.")); continue; }
            try
            {
                var (e, created, kept) = ImportType(ctx, source, t, oldTypes.GetValueOrDefault(t.Key), problems);
                if (e == null) continue;
                made[t.Key] = e;
                sets[t.Key] = t.PropertySet;
                typesOut.Add(new PartImported(t.Key, e.Id, created, kept));
            }
            catch (CommandException ex) { problems.Add(new(t.Key, $"„{t.Name}”: {ex.Message}")); }
        }

        var oldInstances = model.Entities.Where(e => Parts.IsInstance(e) && Tag(e)?.Source == source).GroupBy(e => Tag(e)!.Value.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        Entity? storey = null;
        Entity Storey() => storey ??= import.StoreyId is { Length: > 0 } sid ? Spatial.Require(ctx.Model, sid, IfcClass.BuildingStorey) : Spatial.EnsureStorey(ctx);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var x in import.Instances)
        {
            if (string.IsNullOrWhiteSpace(x.Key)) { problems.Add(new("", "An instance needs its key.")); continue; }
            if (!seen.Add(x.Key)) { problems.Add(new(x.Key, $"The instance key „{x.Key}” is there twice.")); continue; }
            if (!made.TryGetValue(x.TypeKey, out var type)) { problems.Add(new(x.Key, $"„{x.Name ?? x.Key}”: its type „{x.TypeKey}” was not brought in.")); continue; }
            if (x.At.Problem() is { } why) { problems.Add(new(x.Key, $"„{x.Name ?? x.Key}”: {why}.")); continue; }
            var (e, created, kept) = ImportInstance(ctx, source, x, type, sets.GetValueOrDefault(x.TypeKey), oldInstances.GetValueOrDefault(x.Key), Storey);
            instancesOut.Add(new PartImported(x.Key, e.Id, created, kept));
        }

        var removed = 0;
        if (import.RemoveMissing)
        {
            var typeIds = made.Values.Select(t => t.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (key, e) in oldInstances)
                if (!seen.Contains(key) && Parts.TypeOf(ctx.Model, e) is { } t && typeIds.Contains(t.Id))
                {
                    ctx.Remove(e.Id);
                    removed++;
                }
        }
        return new PartImportResult(typesOut, instancesOut, problems, removed);
    }

    // ------------------------------------------------------------ definitions (contract 1.6)

    /// <summary>What a definition given by an extension holds of a part's: the rest of a type's definition is Lapin's.</summary>
    static readonly string[] DefinitionKeys = ["params", "sketches", "bodies", "features", "sizes"];

    public PartEvaluation Evaluate(IServices services, JsonObject definition, IReadOnlyDictionary<string, double>? values = null)
    {
        PartBodies.Use(services);
        var def = Prepared(definition, (string?)definition["ifcClass"] ?? Proxy, (_, _, _) => null);
        if (values is { Count: > 0 })
        {
            // A value for a parameter the part lacks is refused, as studio.setPartValues refuses it: a key mistyped would measure the defaults.
            var keys = (def["params"] as JsonArray ?? []).OfType<JsonObject>().Select(p => (string?)p["key"]).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (values.Keys.FirstOrDefault(k => !keys.Contains(k)) is { } unknown) throw new CommandException($"The part has no parameter „{unknown}”.");
            // The values given as the part's defaults (a type parameter takes no instance's own), checked again so they hold.
            foreach (var p in (def["params"] as JsonArray ?? []).OfType<JsonObject>())
                if (values.FirstOrDefault(kv => kv.Key.Equals((string?)p["key"], StringComparison.OrdinalIgnoreCase)) is { Key: not null } hit)
                {
                    if (p["formula"] != null) throw new CommandException($"{hit.Key} is worked out by its formula: it takes no value.");
                    p["default"] = hit.Value;
                }
            def = Parts.Check(def);
        }
        var built = PartBodies.Build(def, Parts.Values(def, null));
        return new PartEvaluation([.. built.Items.Where(i => !i.IsCutter && !i.IsDriving).Select(i =>
        {
            var v = i.Solid.Vertices;
            return new PartEvaluatedBody(i.Name, Measure.Volume(i.Solid),
                new Vec3(v.Min(q => q.X), v.Min(q => q.Y), v.Min(q => q.Z)), new Vec3(v.Max(q => q.X), v.Max(q => q.Y), v.Max(q => q.Z)));
        })], built.Problems);
    }

    /// <summary>
    /// An extension's definition as a part keeps it: its bodies' materials named made ids by <paramref name="material"/> (their
    /// colours dropped), checked as <c>studio.createPart</c> checks one, and its picked steps anchored (<see cref="Anchored"/>).
    /// </summary>
    static JsonObject Prepared(JsonObject definition, string cls, Func<string, string?, string?, string?> material)
    {
        var def = new JsonObject { ["ifcClass"] = cls };
        foreach (var key in DefinitionKeys) if (definition[key] is { } v) def[key] = v.DeepClone();
        var i = 0;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var bodyName = Parts.BodyName(b, ++i);
            var id = material(bodyName, Str(b["material"])?.Trim() is { Length: > 0 } m ? m : null, Str(b["colour"]));
            b.Remove("colour");
            if (id != null) b["material"] = id; else b.Remove("material");
        }
        return Anchored(Parts.Check(def));
    }

    /// <summary>
    /// A definition whose chamfers, fillets and push/pulls given by points (at the defaults, no <c>anchors</c>) are found on their
    /// body, built with the steps before them, and anchored to its corners as <c>studio.addPartStep</c> anchors a picked one; a step
    /// whose edge or face no body has is refused, naming it.
    /// </summary>
    static JsonObject Anchored(JsonObject def)
    {
        if (def["features"] is not JsonArray steps || !steps.OfType<JsonObject>().Any(Unanchored)) return def;
        var values = Parts.Values(def, null);
        for (var k = 0; k < steps.Count; k++)
        {
            if (steps[k] is not JsonObject f || !Unanchored(f)) continue;
            var before = (JsonObject)def.DeepClone();
            before["features"] = new JsonArray([.. steps.Take(k).Select(x => x?.DeepClone())]);
            var built = PartBodies.Build(before, values);
            var g = PartBodies.Evaluated(f, values, null, $"Step {k + 1}");
            var on = (string?)f["on"];
            var candidates = on != null ? built.Own(on) : built.Items.Where(x => !x.IsCutter && !x.IsDriving);
            PartBodies.Item? hit;
            if ((string?)f["op"] == "pushPull")
                hit = Features.P(g["point"]) is { } p && Features.P(g["normal"]) is { } n ? candidates.FirstOrDefault(x => BrepPick.Face([x.Solid], p, n, 1e-3, inside: true) != null) : null;
            else
            {
                var (p, q) = Features.P(g["a"]) is { } pa && Features.P(g["b"]) is { } pb ? (pa, pb) : g["edges"]?[0] is JsonArray first ? (Features.P(first[0]) ?? default, Features.P(first[1]) ?? default) : default;
                hit = candidates.FirstOrDefault(x => BrepPick.Find([x.Solid], p, q, 1e-4) is { } edge && BrepPick.SegDistance(edge.A, edge.B, (p + q) * 0.5) < 1e-3);
            }
            if (hit == null) throw new CommandException($"Step {k + 1} ({Features.Label(g)}): {((string?)f["op"] == "pushPull" ? "no body has its face" : "no body has its edge")}{(on != null ? $" „{on}”" : "")} with the defaults.");
            f["on"] = hit.Name;
            if (PartAnchors.Make(g, built, hit.Solid) is { } anchors) f["anchors"] = anchors;
        }
        return def;
    }

    /// <summary>What a body's material is while its definition is checked, before the material is made (never kept).</summary>
    const string PendingMaterial = "\u0001material:";

    static bool Unanchored(JsonObject f) => (string?)f["op"] is "chamfer" or "fillet" or "pushPull" && f["anchors"] == null;

    // ------------------------------------------------------------ types

    static (Entity? Type, bool Created, List<string> Kept) ImportType(ICommandContext ctx, string source, PartTypeImport t, Entity? old, List<PartImportProblem> problems)
    {
        var name = t.Name?.Trim() is { Length: > 0 } n ? n : t.Key;
        var cls = t.IfcClass?.Trim() is { Length: > 0 } c ? c : Proxy;
        var given = new JsonObject { ["name"] = name, ["ifcClass"] = cls, ["predefinedType"] = t.PredefinedType };
        var givenMaterials = new JsonObject();
        var bodies = new JsonArray();
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var failed = 0;
        // Contract 1.6: a parametric definition of its own bodies, checked and its picked steps anchored, all of it or nothing.
        JsonObject? parametric = null;
        if (t.Definition is { } definition && (definition["bodies"] as JsonArray)?.Count > 0)
        {
            try
            {
                PartBodies.Use(ctx.Services);
                // Its materials made only once it checks and builds: a definition kept out leaves none behind.
                var wanted = new List<(string Body, string Name, string? Colour)>();
                var def = Prepared(definition, cls, (bodyName, material, colour) =>
                {
                    if (material == null && colour is not { Length: 7 }) { givenMaterials[bodyName] = null; return null; }
                    wanted.Add((bodyName, material ?? $"Colour {colour}", colour));
                    return PendingMaterial + (wanted.Count - 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
                });
                foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>())
                    if (Str(b["material"]) is { } pending && pending.StartsWith(PendingMaterial, StringComparison.Ordinal)
                        && int.TryParse(pending.AsSpan(PendingMaterial.Length), System.Globalization.CultureInfo.InvariantCulture, out var w))
                    {
                        var mat = Materials.Ensure(ctx, wanted[w].Name, wanted[w].Colour);
                        b["material"] = mat.Id;
                        givenMaterials[wanted[w].Body] = mat.Id;
                    }
                parametric = def;
                foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>()) bodies.Add((JsonNode)b.DeepClone());
            }
            catch (CommandException ex) { problems.Add(new(t.Key, $"„{name}”: {ex.Message}")); return (null, false, []); }
        }
        foreach (var b in parametric != null ? [] : t.Bodies)
        {
            var bodyName = b.Name?.Trim() is { Length: > 0 } bn ? bn : $"Body {bodies.Count + 1}";
            for (var k = 2; !names.Add(bodyName); k++) bodyName = $"{b.Name} ({k})";
            var (triangles, why) = Closed(b);
            if (why != null) { problems.Add(new(t.Key, $"„{name}”, body „{bodyName}”: {why}.")); failed++; continue; }
            var mesh = StoredBodies.Write([(bodyName, b.Colour ?? "#b9b2a6", b.Vertices, triangles!)]);
            var body = new JsonObject { ["name"] = bodyName, ["op"] = PartMesh.Op, [PartMesh.Key] = mesh };
            var materialName = b.Material?.Trim() is { Length: > 0 } mn ? mn : b.Colour is { Length: 7 } col ? $"Colour {col}" : null;
            if (materialName != null)
            {
                var mat = Materials.Ensure(ctx, materialName, b.Colour);
                body["material"] = mat.Id;
                givenMaterials[bodyName] = mat.Id;
            }
            else givenMaterials[bodyName] = null;
            try { PartMesh.Check(body, bodyName); }
            catch (CommandException ex) { problems.Add(new(t.Key, $"„{name}”, body „{bodyName}”: {ex.Message}")); givenMaterials.Remove(bodyName); failed++; continue; }
            bodies.Add((JsonNode)body);
        }
        // All of it or nothing: a type with a body missing would be a wrong shape, so it stays out, with why.
        if (bodies.Count == 0) { problems.Add(new(t.Key, $"„{name}”: no body of it could be made, so it was not brought in.")); return (null, false, []); }
        if (failed > 0) { problems.Add(new(t.Key, $"„{name}”: {failed} of its {t.Bodies.Count} bodies could not be made, so it was not brought in.")); return (null, false, []); }
        given["materials"] = givenMaterials;
        var kept = new List<string>();

        // A definition's parameters, sketches, steps and sizes go with its bodies (with fixed bodies, its parameters alone, and
        // nothing of a definition an earlier import gave: its steps would be cut again on the fixed bodies).
        JsonObject Defined(JsonObject def)
        {
            if (parametric != null) foreach (var key in DefinitionKeys) { if (parametric[key] is { } v) def[key] = v.DeepClone(); else if (key != "bodies") def.Remove(key); }
            else
            {
                foreach (var key in DefinitionKeys) if (key is not ("bodies" or "params")) def.Remove(key);
                def["params"] = t.Definition?["params"] is JsonArray ps ? ps.DeepClone() : new JsonArray();
            }
            return def;
        }
        if (old == null)
        {
            var def = Defined(new JsonObject { ["ifcClass"] = cls, ["params"] = new JsonArray(), ["bodies"] = bodies });
            if (t.Description is { Length: > 0 } d) def["description"] = d;
            JsonObject checkedDef;
            try { checkedDef = Parts.Check(def); }
            catch (CommandException ex) { problems.Add(new(t.Key, $"„{name}”: {ex.Message}")); return (null, false, []); }
            var attrs = new JsonObject { ["def"] = checkedDef, [Key] = TagOf(source, t.Key, given) };
            if (t.Description is { Length: > 0 } desc) attrs["description"] = desc;
            if (Properties(t.PropertySet, t.Properties, null, cls) is { } ps) attrs["params"] = ps;
            var e = new Entity(ctx.NewId(), Parts.TypeClass, name, attrs, t.PredefinedType);
            ctx.Add(e);
            return (e, true, kept);
        }

        // Again: what still holds what the last import gave takes the new; what the user changed since is theirs. What the
        // extension's own Remap set (a translation profile) is neither: it stays while the source gives what it gave before, and
        // takes the new when the source changes it (decision 5359).
        var was = Tag(old)!.Value.Given;
        var remapped = old.Attrs[Key]?["remapped"] as JsonObject ?? [];
        var stillRemapped = new JsonObject();
        string? Follow(string what, JsonObject? remappedIn, string? current, string? lastGiven, string? newGiven)
        {
            if (current == lastGiven) return newGiven;
            if (remappedIn != null && remappedIn.ContainsKey(what) && Str(remappedIn[what]) == current)
            {
                if (newGiven != lastGiven) return newGiven;
                return current;
            }
            kept.Add(remappedIn == remapped ? what : $"material:{what}");
            return current;
        }
        var oldDef = Parts.DefOf(old) ?? [];
        var nowName = Follow("name", remapped, old.Name, Str(was["name"]), name) ?? name;
        var oldCls = Str(oldDef["ifcClass"]) ?? Proxy;
        var nowCls = Follow("ifcClass", remapped, oldCls, Str(was["ifcClass"]), cls) ?? cls;
        var nowPre = Follow("predefinedType", remapped, old.PredefinedType, Str(was["predefinedType"]), t.PredefinedType);
        foreach (var (what, v) in new[] { ("name", nowName), ("ifcClass", nowCls), ("predefinedType", nowPre) })
            if (!kept.Contains(what) && remapped.ContainsKey(what) && Str(remapped[what]) == v && v != Str(given[what])) stillRemapped[what] = v;
        var wasMats = was["materials"] as JsonObject ?? [];
        var remappedMats = remapped["materials"] as JsonObject;
        var stillMats = new JsonObject();
        var oldBodies = (oldDef["bodies"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        foreach (var body in bodies.OfType<JsonObject>())
        {
            var bodyName = (string)body["name"]!;
            if (oldBodies.FirstOrDefault(o => string.Equals(Str(o["name"]), bodyName, StringComparison.Ordinal)) is not { } before) continue;
            if (!wasMats.ContainsKey(bodyName)) continue;
            var had = Str(before["material"]);
            var now = Follow(bodyName, remappedMats, had, Str(wasMats[bodyName]), Str(body["material"]));
            if (now == Str(body["material"])) continue;
            if (now == null) body.Remove("material"); else body["material"] = now;
            if (!kept.Contains($"material:{bodyName}")) stillMats[bodyName] = now;
        }
        if (stillMats.Count > 0) stillRemapped["materials"] = stillMats;
        // The extension's own set checked before anything changes: a property that does not parse keeps the type as it was, not
        // its definition updated with its tag and properties left behind (audit P9).
        var props = Properties(t.PropertySet, t.Properties, old.Attrs["params"] as JsonArray, nowCls);
        var newDef = oldDef.DeepClone().AsObject();
        newDef["ifcClass"] = nowCls;
        newDef["bodies"] = bodies;
        Defined(newDef);
        if (t.Description is { Length: > 0 } dd) newDef["description"] = dd;
        // The part updated as studio.updatePart does it: its placed parts follow, the class they are written as with it.
        Parts.Update(ctx, new JsonObject { ["def"] = newDef, ["name"] = nowName }, old);
        var updated = ctx.Model.Get(old.Id)!;
        var a = updated.CloneAttrs();
        var newTag = TagOf(source, t.Key, given);
        if (stillRemapped.Count > 0) newTag["remapped"] = stillRemapped;
        a[Key] = newTag;
        if (t.Description is { Length: > 0 } d2) a["description"] = d2;
        if (props != null) a["params"] = props; else a.Remove("params");
        var replaced = new Entity(updated.Id, updated.Class, nowName, a, nowPre);
        ctx.Replace(replaced);
        // The placed parts of it carry its predefined type, unless the user gave one of their own.
        foreach (var x in ctx.Model.RelatedOf(old.Id, IfcClass.RelDefinesByType).Where(Parts.IsInstance).ToList())
            if (x.PredefinedType == old.PredefinedType && x.PredefinedType != nowPre)
                ctx.Replace(new Entity(x.Id, x.Class, x.Name, x.CloneAttrs(), nowPre));
        return (replaced, false, kept);
    }

    static T Keep<T>(List<string> kept, string what, T value) { kept.Add(what); return value; }

    /// <summary>
    /// The entity's parameters with the extension's set replaced by <paramref name="props"/> (texts), the user's own and every other
    /// set kept; null when there is none left.
    /// </summary>
    static JsonArray? Properties(string? set, IReadOnlyDictionary<string, string>? props, JsonArray? had, string ifcClass)
    {
        var list = new JsonArray();
        foreach (var p in (had ?? []).OfType<JsonObject>())
            if (set == null || !string.Equals(Params.SetOf(p), set, StringComparison.OrdinalIgnoreCase)) list.Add(p.DeepClone());
        if (set != null && props != null && props.Count > 0)
        {
            var given = new JsonArray();
            foreach (var (k, v) in props.Where(kv => !string.IsNullOrWhiteSpace(kv.Key)))
                given.Add((JsonNode)new JsonObject { ["name"] = k.Trim(), ["kind"] = "text", ["value"] = v ?? "", ["pset"] = set });
            foreach (var p in Params.ParseList(given, ifcClass)) list.Add(p!.DeepClone());
        }
        return list.Count == 0 ? null : list;
    }

    /// <summary>The body's triangles turned to face out, or why they close no solid (<see cref="MeshOrientation.Outward"/>).</summary>
    static (IReadOnlyList<(int, int, int)>? Triangles, string? Why) Closed(PartBodyImport b) => MeshOrientation.Outward(b.Vertices, b.Triangles);

    // ------------------------------------------------------------ instances

    static (Entity Instance, bool Created, List<string> Kept) ImportInstance(ICommandContext ctx, string source, PartInstanceImport x, Entity type, string? set, Entity? old, Func<Entity> storey)
    {
        var (o, rotation, mirror, tilt) = Pose(x.At);
        var name = x.Name?.Trim() is { Length: > 0 } n ? n : type.Name;
        var given = new JsonObject { ["name"] = name };
        var kept = new List<string>();
        Entity e;
        bool created;
        if (old == null)
        {
            var st = storey();
            var placed = Parts.Place(ctx, new JsonObject { ["typeId"] = type.Id, ["storeyId"] = st.Id, ["at"] = new JsonArray(o.X, o.Y) }, type)!;
            e = ctx.Model.Get((string)placed["id"]!)!;
            created = true;
        }
        else
        {
            e = old;
            created = false;
            // Typed by its type again, should anything have changed that (its GlobalId stays).
            if (Parts.TypeOf(ctx.Model, old)?.Id != type.Id)
            {
                ctx.Unrelate(IfcClass.RelDefinesByType, old.Id);
                ctx.Relate(IfcClass.RelDefinesByType, type.Id, old.Id);
            }
            if (Tag(old)!.Value.Given["name"] is { } wasName && Str(wasName) != old.Name) name = Keep(kept, "name", old.Name);
        }
        var a = e.CloneAttrs();
        a["at"] = new JsonArray(o.X, o.Y);
        a["z"] = o.Z - Spatial.Elevation(ctx.Model, e);
        a["rotation"] = rotation;
        if (mirror) a["mirror"] = true; else a.Remove("mirror");
        if (tilt is { } t) a[Parts.TiltKey] = new JsonArray(t.X.X, t.X.Y, t.X.Z, t.Y.X, t.Y.Y, t.Y.Z, t.Z.X, t.Z.Y, t.Z.Z); else a.Remove(Parts.TiltKey);
        a[Key] = TagOf(source, x.Key, given, Tag(type)?.Key);
        if (Properties(set, x.Properties, a["params"] as JsonArray, e.Str("exportAs") ?? e.Class) is { } ps) a["params"] = ps; else a.Remove("params");
        var now = new Entity(e.Id, e.Class, name, a, created ? type.PredefinedType : e.PredefinedType);
        ctx.Replace(now);
        return (now, created, kept);
    }

    /// <summary>
    /// A placement as a placed part keeps it: its origin, its turn about z (degrees), whether it is mirrored (its x turned over
    /// first), and its tilt when its z is not up (then the whole turn is the tilt and the rotation 0).
    /// </summary>
    internal static (Vec3 Origin, double Rotation, bool Mirror, (Vec3 X, Vec3 Y, Vec3 Z)? Tilt) Pose(PartPlacement p)
    {
        var mirror = Vec3.Dot(Vec3.Cross(p.X, p.Y), p.Z) < 0;
        var (x, y, z) = (mirror ? -p.X : p.X, p.Y, p.Z);
        if ((z - Vec3.UnitZ).Length < 1e-9)
        {
            var deg = Math.Atan2(x.Y, x.X) * 180 / Math.PI;
            return (p.Origin, Math.Round(((deg % 360) + 360) % 360, 9) % 360, mirror, null);
        }
        return (p.Origin, 0, mirror, (x, y, z));
    }
}
