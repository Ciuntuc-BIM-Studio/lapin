using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// The part's reference planes as Lapin reference planes in its part document (docs/plan-parts-editor-window.md §2.2, §4.2; stage P2,
/// decisions 5320–5322). A part document says which part it edits on its project entity (<see cref="DocKey"/>: the type and the placed
/// part at the origin). There each of the part's planes (<c>def.planes</c>, <see cref="PartPlanes"/>), and its three origin planes
/// (Ref. Level, Center (Front/Back), Center (Left/Right)), is a reference plane view bound to it (<see cref="PlaneKey"/>: the plane's
/// id, or xy / xz / yz), so every part view draws them (dashed, named, picked, as any reference plane), the 3D view shows and drags
/// them, and Pin, Rename and Delete work on them as on any element.
/// <para>Both ways, in the same undo step as the command (<see cref="IDrivenElements.After"/>): a plane view moved, renamed, pinned or
/// deleted by any command writes the definition (a moved plane's offset from its <c>from</c> plane; pinned is <c>locked</c>); a moved
/// labelled plane, a locked one, a plane turned off parallel, or an origin plane moved, renamed or deleted, is refused, and the whole
/// command with it. Then the views follow the definition for the placed part's values (a parameter changed moves its planes), keeping
/// their ids. Nothing of this happens in a project: only a part document's project entity carries <see cref="DocKey"/>.</para>
/// </summary>
public static class PartPlaneViews
{
    /// <summary>On a part document's project entity: <c>{typeId, instanceId}</c>.</summary>
    public const string DocKey = "partDocument";
    /// <summary>On a reference plane view of a part document: the part plane's id, or xy, xz, yz for an origin plane.</summary>
    public const string PlaneKey = "partPlane";
    /// <summary>On a labelled plane's view: the view it is measured from, and the label its dimension shows (drawn by <c>Views</c>).</summary>
    public const string DimFromKey = Views.DimFromKey;
    public const string DimTextKey = Views.DimTextKey;

    [ThreadStatic] static bool syncing;

    static readonly string[] PlaceKeys = ["x", "y", "z", "bearing", "tilt", "spin"];

    /// <summary>The part a part document edits, when the model is one: its type and its placed part.</summary>
    public static (Entity Type, Entity Instance)? DocumentPart(IModelView m)
    {
        if (m.OfClass(IfcClass.Project).FirstOrDefault()?.Attrs[DocKey] is not JsonObject doc) return null;
        if (m.Get((string?)doc["typeId"] ?? "") is not { } type || m.Get((string?)doc["instanceId"] ?? "") is not { } instance) return null;
        return Parts.DefOf(type) == null ? null : (type, instance);
    }

    /// <summary>A part plane's normal in the part's frame (the origin plane it is parallel to): +z, +y, +x.</summary>
    static Vec3 Normal(string kind) => kind switch { "xz" => new Vec3(0, 1, 0), "yz" => new Vec3(1, 0, 0), _ => Vec3.UnitZ };

    /// <summary>
    /// <c>studio.setupPartDocument {typeId, instanceId}</c>: the model marked as the part document of that part, its plane views made.
    /// Run once by the part document when it opens, before its history starts.
    /// </summary>
    static JsonNode? Setup(ICommandContext ctx, JsonObject a)
    {
        var project = ctx.Model.OfClass(IfcClass.Project).FirstOrDefault() ?? throw new CommandException("The model has no project.");
        var type = Parts.Require(ctx.Model, (string?)a["typeId"] ?? "");
        var instance = ctx.Model.Get((string?)a["instanceId"] ?? "") is { } i && Parts.IsInstance(i) ? i : throw new CommandException("There is no such placed part.");
        // A part document holds its one placed part: a project with more is never made one.
        if (ctx.Model.OfClass(Parts.InstanceClass).Count(Parts.IsInstance) > 1) throw new CommandException("Only a part document is set up so.");
        var attrs = project.CloneAttrs();
        attrs[DocKey] = new JsonObject { ["typeId"] = type.Id, ["instanceId"] = instance.Id };
        ctx.Replace(project.With(attrs: attrs));
        Follow(ctx, type, instance);
        return new JsonObject { ["planes"] = new JsonArray([.. Bound(ctx.Model).Select(v => (JsonNode)v.Id)]) };
    }

    static List<Entity> Bound(IModelView m) => [.. m.OfClass(Views.Class).Where(v => v.Str("kind") == RefPlanes.Kind && v.Str(PlaneKey) != null)];

    /// <summary>The planes the document shows: the three origin planes, then the part's, each with its distance for these values.</summary>
    static List<(string Key, string Name, string Kind, double At, bool Locked, string? From, string? Label)> Wanted(JsonObject def, IReadOnlyDictionary<string, double>? values)
    {
        var o = new List<(string, string, string, double, bool, string?, string?)>();
        foreach (var k in Parts.Planes) o.Add((k, PartPlanes.OriginName(k), k, 0, true, null, null));
        foreach (var p in PartPlanes.PlanesOf(def).OfType<JsonObject>())
        {
            var name = (string)p["name"]!;
            var kind = (string?)p["plane"] ?? "xy";
            double at;
            try { at = values == null ? 0 : PartPlanes.Distance(def, name, values); } catch (CommandException) { at = double.NaN; }
            var locked = p["locked"] is JsonValue lv && lv.TryGetValue<bool>(out var l) && l;
            var label = p["offset"] is JsonValue ov && ov.TryGetValue<string>(out var f) ? f.TrimStart('-').Trim() : null;
            var from = (string?)p["from"] is { } fn ? (string?)PartPlanes.Find(def, fn)?["id"] : kind;
            o.Add(((string?)p["id"] ?? name, name, kind, at, locked, from, label));
        }
        return o;
    }

    /// <summary>The plane views made or moved to stand where the definition has them for the placed part's values; ids kept, the unwanted removed.</summary>
    static void Follow(ICommandContext ctx, Entity type, Entity instance)
    {
        var m = ctx.Model;
        var def = Parts.DefOf(type);
        if (def == null) return;
        Dictionary<string, double>? values = null;
        try { values = Parts.ValuesIn(m, def, instance); } catch (CommandException) { }
        var (place, _, _) = Parts.Placing(instance, m);
        var have = Bound(m).ToDictionary(v => v.Str(PlaneKey)!, StringComparer.Ordinal);
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        var wanted = Wanted(def, values);
        using var _ = Syncing();
        foreach (var w in wanted)
        {
            if (have.TryGetValue(w.Key, out var had)) ids[w.Key] = had.Id;
            else ids[w.Key] = ctx.NewId();
        }
        foreach (var w in wanted)
        {
            var n = Normal(w.Kind);
            var at = double.IsNaN(w.At) ? 0 : w.At;
            var attrs = have.TryGetValue(w.Key, out var had) ? had.CloneAttrs() : new JsonObject { ["kind"] = RefPlanes.Kind, ["scale"] = 20 };
            foreach (var (k, v) in RefPlanes.Attrs(place(n * at), n)) attrs[k] = v?.DeepClone();
            attrs[PlaneKey] = w.Key;
            if (w.Locked) attrs[Pins.Key] = true; else attrs.Remove(Pins.Key);
            if (w.Label is { Length: > 0 } label && w.From != null && ids.TryGetValue(w.From, out var fromId)) { attrs[DimFromKey] = fromId; attrs[DimTextKey] = label; }
            else { attrs.Remove(DimFromKey); attrs.Remove(DimTextKey); }
            if (had == null) ctx.Add(new Entity(ids[w.Key], Views.Class, w.Name, attrs));
            else if (had.Name != w.Name || !JsonNode.DeepEquals(had.Attrs, attrs)) ctx.Replace(had.With(name: w.Name, attrs: attrs));
        }
        foreach (var (key, v) in have)
            if (!wanted.Any(w => w.Key == key)) ctx.Remove(v.Id);
    }

    readonly struct Guard(bool was) : IDisposable { public void Dispose() => syncing = was; }
    static Guard Syncing() { var g = new Guard(syncing); syncing = true; return g; }

    /// <summary>After every command in a part document: what was done to its plane views written into the part, then the views made to follow it.</summary>
    static void Settle(ICommandContext ctx, IEdit edit)
    {
        if (syncing || DocumentPart(ctx.Model) is not var (type, instance)) return;
        var m = ctx.Model;
        var relevant = false;
        JsonObject? def = null;
        foreach (var c in edit.EntityChanges)
        {
            var e = c.After ?? c.Before!;
            if (c.Id == type.Id || c.Id == instance.Id) relevant = true;
            if (e.Class != Views.Class || e.Str(PlaneKey) is not { } key) continue;
            relevant = true;
            if (c.Before == null) continue;
            def ??= (JsonObject)Parts.DefOf(m.Get(type.Id))!.DeepClone();
            var origin = Parts.Planes.Contains(key);
            var plane = origin ? null : PartPlanes.ById(def, key);
            var label = origin ? PartPlanes.OriginName(key) : (string?)plane?["name"] ?? c.Before.Name;
            if (c.After == null)
            {
                if (origin) throw new CommandException($"„{label}” is one of the part's origin planes: it stays.");
                if (plane == null) continue;
                if (plane["locked"] is JsonValue dl && dl.TryGetValue<bool>(out var dlocked) && dlocked) throw new CommandException($"„{label}” is locked: unlock it to remove it.");
                if (Users(def, label) is { Count: > 0 } users) throw new CommandException($"„{label}” holds {string.Join(", ", users)}: put them elsewhere first.");
                PartPlanes.PlanesOf(def).Remove(plane);
                continue;
            }
            var before = c.Before;
            var after = c.After;
            if (origin)
            {
                if (after.Name != before.Name) throw new CommandException($"„{label}” is one of the part's origin planes: it keeps its name.");
                if (Moved(before, after)) throw new CommandException($"„{label}” is one of the part's origin planes: it does not move.");
                continue;
            }
            if (plane == null) continue;
            var pinnedBefore = Pins.Is(before);
            var pinnedNow = Pins.Is(after);
            if (Moved(before, after))
            {
                if (pinnedBefore) throw new CommandException($"„{label}” is locked: unlock it to move it.");
                var kind = (string)plane["plane"]!;
                var n = Normal(kind);
                var wp = RefPlanes.Of(after);
                if (Math.Abs(Math.Abs(Vec3.Dot(wp.Normal, n)) - 1) > 1e-9) throw new CommandException($"„{label}” stays parallel to {PartPlanes.OriginName(kind)}: it moves along its normal only.");
                if (plane["offset"] is JsonValue ov && ov.TryGetValue<string>(out var formula))
                    throw new CommandException($"„{label}” stands at {formula}: change {string.Join(", ", Expr.Names(formula))} in Parameters, or take the label off its dimension.");
                var (place, _, _) = Parts.Placing(m.Get(instance.Id)!, m);
                var at = Vec3.Dot(wp.Origin - place(default), n);
                var values = Parts.ValuesIn(m, def, m.Get(instance.Id)!);
                var from = (string?)plane["from"] is { } fn ? PartPlanes.Distance(def, fn, values) : 0;
                plane["offset"] = Math.Round(at - from, 9);
            }
            if (pinnedNow != pinnedBefore) { if (pinnedNow) plane["locked"] = true; else plane.Remove("locked"); }
            if (after.Name.Trim() is { Length: > 0 } to && to != before.Name && to != label)
            {
                if (PartPlanes.Find(def, to) is { } other && other != plane) throw new CommandException($"The part has a plane „{to}” already.");
                RenameIn(def, label, to);
            }
        }
        if (!relevant) return;
        if (def != null)
        {
            if (PartPlanes.PlanesOf(def).Count == 0) def.Remove("planes");
            using (Syncing()) PartSketches.Commit(ctx, m.Get(type.Id)!, def);
        }
        if (m.Get(type.Id) is { } t && m.Get(instance.Id) is { } i) Follow(ctx, t, i);
    }

    static bool Moved(Entity a, Entity b) => PlaceKeys.Any(k => Math.Abs(a.Num(k) - b.Num(k)) > 1e-9);

    static List<string> Users(JsonObject def, string name)
    {
        bool On(JsonObject x) => string.Equals((string?)x["plane"], name, StringComparison.OrdinalIgnoreCase);
        var o = new List<string>();
        o.AddRange(PartSketches.SketchesOf(def).OfType<JsonObject>().Where(On).Select(s => $"the sketch „{(string?)s["name"]}”"));
        o.AddRange(PartPlanes.PlanesOf(def).OfType<JsonObject>().Where(p => string.Equals((string?)p["from"], name, StringComparison.OrdinalIgnoreCase)).Select(p => $"the plane „{(string?)p["name"]}”"));
        return o;
    }

    static void RenameIn(JsonObject def, string from, string to)
    {
        bool Is(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) && string.Equals(s, from, StringComparison.OrdinalIgnoreCase);
        foreach (var p in PartPlanes.PlanesOf(def).OfType<JsonObject>()) { if (Is(p["name"])) p["name"] = to; if (Is(p["from"])) p["from"] = to; }
        foreach (var s in PartSketches.SketchesOf(def).OfType<JsonObject>()) if (Is(s["plane"])) s["plane"] = to;
        foreach (var b in (def["bodies"] as JsonArray ?? []).OfType<JsonObject>()) if (Is(b["plane"])) b["plane"] = to;
    }

    sealed class Drive : IDrivenElements
    {
        public bool Drives(IModelView m, Entity e) => false;
        public void Before(ICommandContext ctx, DrivenEdit edit, DrivenOutcome outcome) { }
        public void After(ICommandContext ctx, IEdit edit, string command) => Settle(ctx, edit);
    }

    public static void Register(IModuleRegistry r)
    {
        r.Service<IDrivenElements>(new Drive());
        r.Command("setupPartDocument", "Part document", Setup);
    }
}
