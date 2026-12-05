using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Speckle;

/// <summary>
/// A receive's curtain walls, railings, stairs and roofs made Lapin's (docs/plan-speckle.md S4.1): what their bodies say read by the
/// bridge's readers shared with the Revit import (<see cref="BodyIntents"/>: a curtain wall's grid and sections from its mullions and
/// panels, a railing's line and parts from its pieces, a stair's risers and going from its run, a roof's contour and planes), offered
/// as the intent to the product's recognisers (<see cref="IIfcRecognizer"/>: architecture's curtain walls, railings, stairs and roofs) and
/// measured against the received bodies by the fidelity gate, by their parts as the IFC import and Archicad's receive measure them
/// (<see cref="RecognitionFidelity.CheckCurtain"/>, <see cref="RecognitionFidelity.CheckRailing"/>, <see cref="RecognitionFidelity.CheckStair"/>;
/// a roof whole). What differs by more than 1 mm or 0.5 % comes back the references it was.
/// <para>
/// A native element may stand for several objects: Revit sends a curtain wall with no body, its mullions and panels its parts, and a
/// railing with its top rail as a part of its own. It takes its host's applicationId and Speckle id (a curtain wall the id derived from
/// its host's, the same every time; a railing, stair or roof its own reference's), and lists the objects it stands for in its
/// <c>speckle</c> attribute (<see cref="SpeckleReceive.MembersKey"/>), so a later receive leaves it as it is while its host is unchanged.
/// </para>
/// </summary>
public static class SpeckleComposites
{
    const string CurtainClass = "IfcCurtainWall";

    /// <summary>One element to make: its native id, IFC class, the references it stands for (the main one first, or none), its host.</summary>
    public sealed record Group(string Id, string IfcClass, string HostApplicationId, string? HostObjectId, string? Name, string? TypeName, JsonObject Properties, List<Entity> Refs, Entity Main, bool HostIsObject);

    /// <summary>What the composites made: native elements by class, offered, the gate's checks, and why the rest stayed references.</summary>
    public sealed record Result(int Recognized, int Offered, Dictionary<string, int> ByClass, Dictionary<string, int> Kept, List<FidelityCheck> Checks, HashSet<string> Members);

    static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    static JsonObject? Meta(Entity e) => e.Attrs[SpeckleReceive.Key] as JsonObject;

    /// <summary>A reference's part kind in a curtain wall, from the class it came as.</summary>
    static string KindOf(Entity e) => SpeckleHints.ClassOf(e) switch
    {
        "IfcMember" => "member", "IfcPlate" => "panel", IfcClass.Door => "door", IfcClass.Window => "window", _ => "other",
    };

    static bool IsCurtainPart(Entity e) => SpeckleHints.ClassOf(e) is "IfcMember" or "IfcPlate"
        && (e.Attrs["properties"]?["Speckle"]?["category"] is JsonValue c && c.TryGetValue<string>(out var cat) && cat.StartsWith("Curtain", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// The elements to make among the references offered: each curtain wall whose parts came in (every reference of the model under its
    /// host, not only those offered, so a receive that changed one panel offers the whole wall), each railing with its parts, each
    /// stair and roof. <paramref name="members"/>: the references any of them takes, left out of the other recognition.
    /// </summary>
    public static List<Group> Find(IModelView m, IReadOnlyList<(string Id, ReceivedElement El)> offered, HashSet<string> members)
    {
        var groups = new List<Group>();
        var keys = offered.Select(x => m.Get(x.Id) is { } e ? Str(Meta(e)?["key"]) : null).OfType<string>().Distinct().ToList();
        if (keys.Count == 0) return groups;
        var all = keys.SelectMany(k => SpeckleReceive.Existing(m, k)).Where(e => e.Class != StoredBodies.SharedClass && StoredBodies.Has(e)).ToList();
        var byHost = all.Where(e => Str(Meta(e)?["host"]) != null).GroupBy(e => Str(Meta(e)!["host"])!).ToDictionary(g => g.Key, g => g.ToList());
        var hostOf = offered.Where(x => x.El.Host?.ApplicationId != null).GroupBy(x => x.El.Host!.ApplicationId!).ToDictionary(g => g.Key, g => g.First().El.Host!);
        var byApp = all.Where(e => Str(Meta(e)?["applicationId"]) != null).GroupBy(e => Str(Meta(e)!["applicationId"])!).ToDictionary(g => g.Key, g => g.First());
        var key0 = keys[0];

        // Curtain walls: a host with no body whose parts are curtain panels and mullions.
        foreach (var (happ, host) in hostOf)
        {
            if (byApp.ContainsKey(happ) || !byHost.TryGetValue(happ, out var parts) || !parts.Any(IsCurtainPart)) continue;
            var id = SpeckleReceive.DerivedId(key0, "object\n" + happ);
            if (m.Get(id) != null) continue;
            groups.Add(new Group(id, CurtainClass, happ, host.ObjectId, host.Type ?? host.Name, host.Type, (JsonObject)host.Properties.DeepClone(), parts, parts[0], false));
            foreach (var p in parts) members.Add(p.Id);
        }
        // Railings (with their top rails and handrails), stairs and roofs (with any parts they have): the reference keeps its id.
        foreach (var (id, el) in offered)
        {
            if (el.IfcClass is not ("IfcRailing" or IfcClass.Stair or IfcClass.Roof) || el.Host != null && members.Contains(id) || m.Get(id) is not { } main || !StoredBodies.Has(main)) continue;
            var parts = el.ApplicationId is { } app && byHost.TryGetValue(app, out var ps) ? ps : [];
            groups.Add(new Group(id, el.IfcClass, el.ApplicationId ?? "", el.ObjectId, el.Name, main.Str(MeshRecognition.TypeNameKey), (JsonObject)el.Properties.DeepClone(), [main, .. parts], main, true));
            members.Add(id);
            foreach (var p in parts) members.Add(p.Id);
        }
        return groups;
    }

    /// <summary>Each group made native where a recogniser makes it and the gate passes it; else its references back as they were.</summary>
    public static Result Make(IEdit edit, IServices services, IReadOnlyList<Group> groups, FidelityOptions gate)
    {
        var m = edit.Model;
        var recognizers = services.All<IIfcRecognizer>();
        var ctx = new RecognitionContext(services) { GateEnforced = gate.Enforcing, OutlineSections = true };
        var kept = new Dictionary<string, int>();
        var byClass = new Dictionary<string, int>();
        var checks = new List<FidelityCheck>();
        var members = new HashSet<string>();
        var recognized = 0;
        void Keep(string why) => kept[why] = kept.GetValueOrDefault(why) + 1;
        void Stamp(IEnumerable<Entity> refs, string why)
        {
            foreach (var r in refs)
            {
                if (m.Get(r.Id) is not { } e || Meta(e) is not { } meta) continue;
                var attrs = e.CloneAttrs();
                var next = (JsonObject)meta.DeepClone();
                next["recognition"] = "reference";
                if (why.Length > 0) next["why"] = why;
                attrs[SpeckleReceive.Key] = next;
                edit.Replace(e.With(attrs: attrs));
            }
        }
        foreach (var g in groups)
        {
            var refs = g.Refs.Select(r => m.Get(r.Id)).OfType<Entity>().ToList();
            if (refs.Count == 0) continue;
            // Each reference's body (world metres, as it stands: an instance's too), one mesh each.
            var bodies = refs.Select(r => (E: r, Mesh: BodyIntents.Merged(RecognitionFidelity.Meshes(StoredBodies.Geometry(r, m, services))))).ToList();
            var (intent, why) = g.IfcClass switch
            {
                // A door in a cell by its pieces (its glass, its handles; decision 1184), under its own id and name.
                CurtainClass => BodyIntents.CurtainWall([.. bodies.Select(b => KindOf(b.E) == "door"
                    ? new CurtainPart("door", b.Mesh.V, b.E.Str(MeshRecognition.TypeNameKey) ?? b.E.Name, Id: b.E.Id, Name: b.E.Name, Pieces: [.. BodyIntents.Pieces(b.Mesh).Select(x => (IReadOnlyList<Vec3>)x.V)])
                    : new CurtainPart(KindOf(b.E), b.Mesh.V, b.E.Str(MeshRecognition.TypeNameKey) ?? b.E.Name))]),
                "IfcRailing" => BodyIntents.Railing([.. bodies.Select(b => b.Mesh)]),
                IfcClass.Stair => refs.Count > 1 ? (null, "a stair of several parts (runs and landings: a later stage)") : BodyIntents.Stair(bodies[0].Mesh),
                // Its layers bottom up, as Revit's type lists them top down (decision 1097): a flat roof is a deck under its covering.
                _ => refs.Count > 1 ? (null, "a roof of several parts (a later stage)") : BodyIntents.Roof(bodies[0].Mesh,
                    g.Main.Attrs[MeshRecognition.LayersKey] is JsonArray rl ? [.. rl.OfType<JsonObject>().Select(l => ((string?)l["material"], Json.Number(l["thickness"]) ?? 0)).Reverse()] : null),
            };
            var label = g.IfcClass switch { CurtainClass => "a curtain wall", "IfcRailing" => "a railing", IfcClass.Stair => "a stair", _ => "a roof" };
            if (intent == null)
            {
                Keep(why ?? $"{label} whose body does not read");
                Stamp(refs, why ?? "");
                continue;
            }
            var storey = Spatial.StoreyOf(m, g.Main.Id)?.Id ?? Spatial.StoreyOf(m, refs[0].Id)?.Id;
            if (storey == null) { Keep($"{label} without a storey"); continue; }
            var group = Groups.Of(m, g.Main.Id)?.Id ?? Groups.Of(m, refs[0].Id)?.Id;
            var saved = refs.Select(r => (E: r, By: m.Relations.Where(x => x.Related.Contains(r.Id)).Select(x => (x.Class, x.Relating)).ToList())).ToList();
            var mainMeta = (JsonObject)Meta(g.Main)!.DeepClone();
            foreach (var (e, _) in saved) edit.Remove(e.Id);
            void Restore()
            {
                foreach (var (e, by) in saved)
                {
                    if (m.Get(e.Id) != null) edit.Remove(e.Id);
                    edit.Add(e);
                    foreach (var (c, rel) in by) if (m.Get(rel) != null) edit.RelateAll(c, rel, [e.Id]);
                }
            }
            var fe = new ForeignElement(g.Id, g.IfcClass, null, g.Name, null, storey, [], null, [], g.TypeName, null, null, null, g.Properties, Intent: intent);
            string? made = null;
            var before = ctx.Skipped.ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var r in recognizers.Where(r => r.Takes(g.IfcClass)))
            {
                try { made = r.Recognize(edit, fe, ctx); }
                catch (CommandException ex) { ctx.Skip(ex.Message); made = null; }
                if (made != null) break;
            }
            if (made == null || m.Get(made) is not { } native)
            {
                Restore();
                var skip = ctx.Skipped.Where(kv => kv.Value > before.GetValueOrDefault(kv.Key)).Select(kv => kv.Key).FirstOrDefault() ?? $"{label}: no module of this product makes it";
                Keep(skip);
                Stamp(refs, skip);
                continue;
            }
            // The gate: by its parts, against the bodies received. A curtain wall's doors (decision 1184) each by theirs, as a door's are, and
            // their shape; the wall without them.
            var doorRefs = g.IfcClass == CurtainClass ? bodies.Where(b => KindOf(b.E) == "door").ToList() : [];
            var file = bodies.Where(b => !doorRefs.Contains(b)).Select(b => b.Mesh).ToList();
            var built = RecognitionFidelity.NativeGeometry(native, m, services);
            var doorChecks = new List<FidelityCheck>();
            var intentDoors = (intent["doors"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            foreach (var (dref, dmesh) in doorRefs)
            {
                var said = intentDoors.FirstOrDefault(d => (string?)d["id"] == dref.Id);
                var roles = (said?["roles"] as JsonArray)?.Select(x => (string?)x ?? "").ToList();
                var pieces = BodyIntents.Pieces(dmesh).ToList();
                if (m.Get(dref.Id) is not { Class: IfcClass.Door } nd || roles == null || roles.Count != pieces.Count)
                {
                    doorChecks.Add(new FidelityCheck(dref.Id, IfcClass.Door, IfcClass.Door, dref.Name, true, false, null, null, null, null, "its door was not made from its parts", "a curtain wall door not made", "triangles"));
                    continue;
                }
                doorChecks.Add(RecognitionFidelity.CheckParts(dref.Id, IfcClass.Door, nd.Class, nd.Name, [.. pieces.Select((x, k) => (roles[k], x))],
                    RecognitionFidelity.NativeGeometry(nd, m, services), gate, source: "triangles", shape: services.Get<ISolidBooleans>()));
            }
            FidelityCheck check;
            if (g.IfcClass == CurtainClass && Args.TryPoint(native.Attrs["start"]) is { } cs && Args.TryPoint(native.Attrs["end"]) is { } ce && (ce - cs).Length > 1e-6)
                check = RecognitionFidelity.CheckCurtain(made, g.IfcClass, native.Class, g.Name, file, built, (ce - cs).Normalized(), gate, source: "triangles");
            else if (g.IfcClass == IfcClass.Stair && Json.Number(native.Attrs["rotation"]) is { } rot)
                check = RecognitionFidelity.CheckStair(made, g.IfcClass, native.Class, g.Name, file, built, new Vec2(Math.Cos(rot * Math.PI / 180), Math.Sin(rot * Math.PI / 180)), gate, source: "triangles");
            else if (g.IfcClass == "IfcRailing" && native.Attrs["points"] is JsonArray { Count: >= 2 } rp && Args.TryPoint(rp[0]) is { } r0 && Args.TryPoint(rp[^1]) is { } r1 && (r1 - r0).Length > 1e-6)
                check = RecognitionFidelity.CheckRailing(made, g.IfcClass, native.Class, g.Name, [.. file.SelectMany(BodyIntents.Pieces)], built, (r1 - r0).Normalized(), gate, source: "triangles");
            else
                check = RecognitionFidelity.Check(made, g.IfcClass, native.Class, g.Name, file, RecognitionFidelity.Meshes(built), gate, source: "triangles", shape: services.Get<ISolidBooleans>());
            // A door that fails takes its curtain wall back with it (the wall and its doors are one element as Revit sends them).
            if (doorChecks.FirstOrDefault(c => c.Measured && !c.Pass) is { } badDoor && check.Pass)
                check = check with { Pass = false, Reason = $"its door {badDoor.Name}: {badDoor.Reason}", Cause = badDoor.Cause };
            if (gate.Enforcing && check.Measured && !check.Pass)
            {
                foreach (var d in m.RelatedOf(made, IfcClass.RelAggregates).Where(x => x.Class == IfcClass.Door).ToList()) edit.Remove(d.Id);
                edit.Remove(made);
                ForeignMesh.RemoveSketches(edit, made);
                Restore();
                var what = string.Join(", ", (check.Reason ?? "").Split(';').Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"[-+−]?[0-9][0-9.,]*\s*(%|mm)?", "").Trim())
                    .Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"\s+", " ")).Where(x => x.Length > 0).Distinct());
                var reason = what.Length > 0 ? $"{SpeckleRecognition.Differs}: {what}" : SpeckleRecognition.Differs;
                Keep(reason);
                Stamp(refs, reason);
                checks.Add(check with { Reverted = true });
                checks.AddRange(doorChecks.Select(c => c with { Reverted = true }));
                continue;
            }
            checks.Add(check);
            checks.AddRange(doorChecks);
            // Native: its host's provenance, the objects it stands for, its properties; in its group as they were.
            var attrs = native.CloneAttrs();
            var meta = mainMeta;
            meta["applicationId"] = g.HostApplicationId;
            meta["objectId"] = g.HostObjectId;
            if (!g.HostIsObject) { meta["type"] = "host"; meta.Remove("host"); }
            meta["recognition"] = "native";
            meta[SpeckleReceive.MembersKey] = new JsonArray([.. refs.Where(r => (r.Id != g.Main.Id || !g.HostIsObject) && !doorRefs.Any(d => d.E.Id == r.Id)).Select(r => (JsonNode)new JsonObject
            {
                ["applicationId"] = Str(Meta(r)?["applicationId"]), ["objectId"] = Str(Meta(r)?["objectId"]),
            })]);
            attrs[SpeckleReceive.Key] = meta;
            attrs["properties"] = g.Properties.DeepClone();
            if (g.Main.Attrs["source"] is { } src) attrs["source"] = src.DeepClone();
            edit.Replace(native.With(attrs: attrs));
            if (group != null && m.Get(group) != null) edit.RelateAll(Groups.Rel, group, [made]);
            recognized++;
            byClass[native.Class] = byClass.GetValueOrDefault(native.Class) + 1;
            // Its doors (decision 1184): each its own element under its reference's id, with its provenance (the wall it is a part of: a
            // later receive leaves it with its wall, or takes it with it), its properties and source.
            foreach (var (dref, _) in doorRefs)
            {
                if (m.Get(dref.Id) is not { Class: IfcClass.Door } nd || Meta(dref) is not { } dm) continue;
                var da = nd.CloneAttrs();
                var dmeta = (JsonObject)dm.DeepClone();
                dmeta["recognition"] = "native";
                dmeta.Remove("why");
                dmeta[SpeckleReceive.PartOfKey] = made;
                da[SpeckleReceive.Key] = dmeta;
                if (dref.Attrs["properties"] is { } dp) da["properties"] = dp.DeepClone();
                if (dref.Attrs["source"] is { } dsrc) da["source"] = dsrc.DeepClone();
                edit.Replace(nd.With(attrs: da));
                recognized++;
                byClass[IfcClass.Door] = byClass.GetValueOrDefault(IfcClass.Door) + 1;
            }
            foreach (var r in refs) members.Add(r.Id);
        }
        foreach (var r in recognizers) r.Finish(edit, ctx);
        if (checks.Any(c => c.Reverted)) RecognitionFidelity.DropUnusedTypes(edit, ctx);
        return new Result(recognized, groups.Count, byClass, kept, checks, members);
    }
}
