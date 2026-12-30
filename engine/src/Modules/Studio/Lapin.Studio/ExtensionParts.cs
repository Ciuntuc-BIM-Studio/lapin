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
        foreach (var b in t.Bodies)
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

        if (old == null)
        {
            var def = new JsonObject { ["ifcClass"] = cls, ["params"] = new JsonArray(), ["bodies"] = bodies };
            if (t.Description is { Length: > 0 } d) def["description"] = d;
            var attrs = new JsonObject { ["def"] = Parts.Check(def), [Key] = TagOf(source, t.Key, given) };
            if (t.Description is { Length: > 0 } desc) attrs["description"] = desc;
            if (Properties(t.PropertySet, t.Properties, null, cls) is { } ps) attrs["params"] = ps;
            var e = new Entity(ctx.NewId(), Parts.TypeClass, name, attrs, t.PredefinedType);
            ctx.Add(e);
            return (e, true, kept);
        }

        // Again: what still holds what the last import gave takes the new; what the user changed since is theirs.
        var was = Tag(old)!.Value.Given;
        var oldDef = Parts.DefOf(old) ?? [];
        var nowName = Str(was["name"]) == old.Name ? name : Keep(kept, "name", old.Name);
        var oldCls = Str(oldDef["ifcClass"]) ?? Proxy;
        var nowCls = Str(was["ifcClass"]) == oldCls ? cls : Keep(kept, "ifcClass", oldCls);
        var nowPre = Str(was["predefinedType"]) == old.PredefinedType ? t.PredefinedType : Keep(kept, "predefinedType", old.PredefinedType);
        var wasMats = was["materials"] as JsonObject ?? [];
        var oldBodies = (oldDef["bodies"] as JsonArray ?? []).OfType<JsonObject>().ToList();
        foreach (var body in bodies.OfType<JsonObject>())
        {
            var bodyName = (string)body["name"]!;
            if (oldBodies.FirstOrDefault(o => string.Equals(Str(o["name"]), bodyName, StringComparison.Ordinal)) is not { } before) continue;
            var had = Str(before["material"]);
            if (wasMats.ContainsKey(bodyName) && had != Str(wasMats[bodyName]))
            {
                kept.Add($"material:{bodyName}");
                if (had == null) body.Remove("material"); else body["material"] = had;
            }
        }
        var newDef = oldDef.DeepClone().AsObject();
        newDef["ifcClass"] = nowCls;
        newDef["bodies"] = bodies;
        newDef["params"] ??= new JsonArray();
        if (t.Description is { Length: > 0 } dd) newDef["description"] = dd;
        // The part updated as studio.updatePart does it: its placed parts follow, the class they are written as with it.
        Parts.Update(ctx, new JsonObject { ["def"] = newDef, ["name"] = nowName }, old);
        var updated = ctx.Model.Get(old.Id)!;
        var a = updated.CloneAttrs();
        a[Key] = TagOf(source, t.Key, given);
        if (t.Description is { Length: > 0 } d2) a["description"] = d2;
        if (Properties(t.PropertySet, t.Properties, a["params"] as JsonArray, nowCls) is { } props) a["params"] = props; else a.Remove("params");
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
