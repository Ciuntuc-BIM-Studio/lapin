using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Studio;

/// <summary>
/// 3D to BIM (docs/plan-bimify.md, decision 1193; in-app idea #232, BricsCAD's BIMify): solids modelled freely (Studio solids,
/// meshes and other programs' bodies brought in as references) classed by their shape, the user confirming each class, and made
/// native walls, slabs, columns and beams where the recognisers an import uses rebuild them within the fidelity gate (1 mm,
/// 0.5 %); what differs stays the solid it was, classed. The class is what the IFC export writes (<c>exportAs</c>).
/// </summary>
public sealed partial class StudioModule
{
    /// <summary>
    /// The classes made native from a free solid: those the recognisers rebuild from a prism, a leaning plate as a roof of one plane
    /// (decision 1402), and doors and windows, placed in the wall they stand in (decision 1401).
    /// </summary>
    public static readonly string[] BimifyNative = [IfcClass.Wall, IfcClass.Slab, IfcClass.Roof, IfcClass.Column, IfcClass.Beam, IfcClass.Door, IfcClass.Window];

    /// <summary>A door's underside within this of its wall's base: lower, a window's sill (decision 1401).</summary>
    const double DoorSill = 0.05;

    static void RegisterBimify(IModuleRegistry r)
    {
        // What each selected solid or reference is, by its shape: {ids} → {items: [{id, name, kind, current, class, confidence, shape,
        // stands, thickness, lengths, fill, convertible, why}], skipped: {native, void, missing}}.
        r.Query("studio.classify", (q, a) =>
        {
            var items = new JsonArray();
            var skipped = new Dictionary<string, int>();
            var plates = new List<(string Id, List<Vec3> Points)>();
            var ids = Args.Ids(a).Distinct().ToList();
            // A group or a component selected is one unit (decision 1203): one row, its members not rows of their own.
            var inGroups = ids.Select(q.Model.Get).OfType<Entity>().Where(e => e.Class == Groups.Class).SelectMany(g => Groups.MembersOf(q.Model, g.Id)).ToHashSet();
            foreach (var id in ids)
            {
                if (inGroups.Contains(id)) continue;
                if (q.Model.Get(id) is not { } e) { skipped["missing"] = skipped.GetValueOrDefault("missing") + 1; continue; }
                if (e.Class == Groups.Class) { if (GroupRow(q, e) is { } row) items.Add((JsonNode)row); continue; }
                var kind = BimifyKind(e);
                if (kind == null) { skipped[IsVoid(e) ? "void" : "native"] = skipped.GetValueOrDefault(IsVoid(e) ? "void" : "native") + 1; continue; }
                var current = e.Str("exportAs") ?? e.Class;
                var solids = q.Geometry(id)?.Parts.Select(p => p.Solid).ToList() ?? [];
                // Cut away whole by what it stands in (a door's solid in a wall): read by its own body.
                if (solids.Count == 0 && kind == "solid") solids = Build(e, q.Model, q.Services, raw: true)?.Parts.Select(p => p.Solid).ToList() ?? [];
                var s = BimifyShapes.Suggest(solids);
                // Already classed (by its file, or by the user): its class stays the suggestion.
                var classed = current != IfcClass.BuildingElementProxy;
                var cls = classed ? current : s.Class;
                var why = ConvertRefusal(q.Model, e);
                if (!classed && s.Shape == BimifyShapes.Plate && s.Stands == "standing") plates.Add((id, [.. solids.SelectMany(x => x.Vertices)]));
                items.Add((JsonNode)new JsonObject
                {
                    ["id"] = id, ["name"] = e.Name, ["kind"] = kind, ["current"] = current, ["class"] = cls,
                    ["predefinedType"] = classed ? e.PredefinedType : null,
                    ["confidence"] = classed ? 1 : s.Confidence, ["shape"] = s.Shape, ["stands"] = s.Stands, ["classed"] = classed,
                    ["suggested"] = s.Class,
                    ["thickness"] = s.Box is { } b ? Math.Round(b.Thickness, 4) : null,
                    ["lengths"] = s.Box is { } b2 ? new JsonArray(Math.Round(Math.Max(b2.LengthU, b2.LengthW), 4), Math.Round(Math.Min(b2.LengthU, b2.LengthW), 4)) : null,
                    ["fill"] = s.Box?.Fill is { } f ? Math.Round(f, 3) : null,
                    ["convertible"] = why == null,
                    ["why"] = why,
                });
            }
            DoorsAndWindows(q, items, plates);
            var sk = new JsonObject();
            foreach (var (k, v) in skipped) sk[k] = v;
            return new JsonObject { ["items"] = items, ["skipped"] = sk, ["native"] = new JsonArray([.. BimifyNative.Select(x => (JsonNode)x)]) };
        });

        // The classes confirmed, and the solids made native where they fit: {items: [{id, class, predefinedType?, native?}], convert?: true}.
        // One undo step; every element keeps its id (its GlobalId), native or not.
        r.Command("bimify", "Classify and convert", Bimify);
    }

    /// <summary>
    /// Standing plates read as doors or windows (decision 1401): one whose box lies mostly inside a wall, a native one or another
    /// standing plate selected that is larger, is a door when its underside is at the wall's base (within <see cref="DoorSill"/>),
    /// else a window; the user confirms it as any other row.
    /// </summary>
    static void DoorsAndWindows(IQueryContext q, JsonArray items, List<(string Id, List<Vec3> Points)> plates)
    {
        if (plates.Count == 0) return;
        static (Vec3 Min, Vec3 Max) Box(IEnumerable<Vec3> pts)
        {
            var l = pts.ToList();
            return (new Vec3(l.Min(p => p.X), l.Min(p => p.Y), l.Min(p => p.Z)), new Vec3(l.Max(p => p.X), l.Max(p => p.Y), l.Max(p => p.Z)));
        }
        static double Volume((Vec3 Min, Vec3 Max) b) => Math.Max(0, b.Max.X - b.Min.X) * Math.Max(0, b.Max.Y - b.Min.Y) * Math.Max(0, b.Max.Z - b.Min.Z);
        static (Vec3, Vec3) Common((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b) =>
            (new Vec3(Math.Max(a.Min.X, b.Min.X), Math.Max(a.Min.Y, b.Min.Y), Math.Max(a.Min.Z, b.Min.Z)), new Vec3(Math.Min(a.Max.X, b.Max.X), Math.Min(a.Max.Y, b.Max.Y), Math.Min(a.Max.Z, b.Max.Z)));
        var fills = q.Services.Get<IWallFills>();
        var boxes = plates.Where(p => p.Points.Count > 0).Select(p => (p.Id, Box: Box(p.Points), p.Points)).ToList();
        foreach (var (id, box, points) in boxes)
        {
            // Its wall: a larger standing plate selected holding most of it, else the native wall it stands in.
            double? baseZ = null;
            var hosts = boxes.Where(o => o.Id != id && Volume(o.Box) > 2 * Volume(box) && Volume(Common(box, o.Box)) >= 0.5 * Volume(box)).ToList();
            if (hosts.Count > 0) baseZ = hosts.MaxBy(o => Volume(Common(box, o.Box))).Box.Min.Z;
            else if (fills?.HostOf(q.Model, points, out _) is { } wallId && q.Geometry(wallId)?.Parts is { Count: > 0 } wp) baseZ = wp.SelectMany(x => x.Solid.Vertices).Min(v => v.Z);
            if (baseZ is not { } z || items.OfType<JsonObject>().FirstOrDefault(i => (string?)i["id"] == id) is not { } row) continue;
            var cls = box.Min.Z - z <= DoorSill ? IfcClass.Door : IfcClass.Window;
            row["class"] = cls;
            row["suggested"] = cls;
            row["confidence"] = Math.Max(0.8, (double?)row["confidence"] ?? 0);
            row["inWall"] = true;
        }
    }

    /// <summary>
    /// A group or a component as one unit (decision 1203; in-app question #237): its members' bodies read together; several solids making
    /// a block, or filling less than half of their box, suggested as furniture (a desk, a counter, a cabinet made of boxes); a plate or a
    /// bar they fill as its class (a wall, a column…).
    /// Classed, the group becomes one element of its class (<see cref="ClassedGroups"/>): never made native.
    /// </summary>
    static JsonObject? GroupRow(IQueryContext q, Entity g)
    {
        var members = Groups.MembersOf(q.Model, g.Id).ToList();
        var solids = members.SelectMany(id => q.Geometry(id)?.Parts.Select(p => p.Solid) ?? []).ToList();
        if (solids.Count == 0) return null;
        var s = BimifyShapes.Suggest(solids);
        var current = ClassedGroups.ClassOf(q.Model, g);
        var classed = current != null;
        // Several pieces making a block, or framing a box they fill little of (a desk's top on its sides reads as a long bar, but is
        // hollow): furniture, sure enough to be ticked (the user changes it where it is not). Pieces filling a plate or a bar (bricks
        // of a wall, lengths of a beam) are read as it.
        var furniture = solids.Count > 1 && (s.Shape == "block" || s.Box?.Fill < 0.5);
        var suggested = furniture ? "IfcFurniture" : s.Class;
        var component = Components.Of(g) != null;
        return new JsonObject
        {
            ["id"] = g.Id, ["name"] = g.Name, ["kind"] = component ? "component" : "group", ["current"] = current ?? Groups.Class, ["class"] = current ?? suggested,
            ["predefinedType"] = classed ? ClassedGroups.PredefinedOf(q.Model, g) : null,
            ["confidence"] = classed ? 1 : furniture ? Math.Max(s.Confidence, 0.6) : s.Confidence, ["shape"] = s.Shape, ["stands"] = s.Stands, ["classed"] = classed,
            ["suggested"] = suggested, ["members"] = members.Count,
            ["thickness"] = s.Box is { } b ? Math.Round(b.Thickness, 4) : null,
            ["lengths"] = s.Box is { } b2 ? new JsonArray(Math.Round(Math.Max(b2.LengthU, b2.LengthW), 4), Math.Round(Math.Min(b2.LengthU, b2.LengthW), 4)) : null,
            ["fill"] = s.Box?.Fill is { } f ? Math.Round(f, 3) : null,
            ["convertible"] = false,
            ["why"] = component ? "a component is classed as one element, every instance alike" : "a group is classed as one element",
        };
    }

    /// <summary>The roof plane a leaning plate is (<see cref="BimifyShapes.RoofIntent"/>), its one layer of the solid's material; null with why.</summary>
    static JsonObject? RoofOf(IModelView m, Entity e, IReadOnlyList<Solid> solids, out string? why)
    {
        var material = OwnMaterial(m, e) is { } mat ? m.Get(mat)?.Name ?? mat : "Roof";
        return BimifyShapes.RoofIntent(solids, material, out why);
    }

    /// <summary>What a 3D-to-BIM element is: a Studio solid (<c>solid</c>), a reference drawn from its body (<c>reference</c>); null for a native element or a void.</summary>
    internal static string? BimifyKind(Entity e)
    {
        if (e.Str("operation") != null) return IsVoid(e) ? null : "solid";
        if (StoredBodies.Has(e) && e.Str(Links.Key) == null && !ExternalBodies.IsOwned(e)) return "reference";
        return null;
    }

    /// <summary>Why a solid is classed but not made native whatever its class (null: it may be).</summary>
    internal static string? ConvertRefusal(IModelView m, Entity e)
    {
        if (e.Str("operation") is not { } op) return null;
        if (Parts.IsInstance(e)) return "a placed part stays its part";
        if (op is Thick.Box or Thick.BoxSlab || m.RelatingOf(e.Id, IfcClass.RelAggregates) is { Class: Boxes.AssemblyClass }) return "a box's walls, bottom and top stay the box's";
        if (IsOpenSurface(e)) return "an open surface holds no volume";
        if (m.RelationsOf(e.Id).Any(x => x.Class == IfcClass.RelInterferesElements)) return "it takes part in a boolean";
        return null;
    }

    static string Canonical(string? word)
    {
        var w = word?.Trim() ?? "";
        if (w.Length == 0) throw new CommandException("Give each element its class.");
        if (Words.TryGetValue(w, out var c)) return c;
        if (Offered.FirstOrDefault(o => string.Equals(o.Class, w, StringComparison.OrdinalIgnoreCase)).Class is { } known) return known;
        if (System.Text.RegularExpressions.Regex.IsMatch(w, "^Ifc[A-Za-z]+$")) return w;
        throw new CommandException($"„{w}” is not an IFC class.");
    }

    static JsonNode? Bimify(ICommandContext ctx, JsonObject a)
    {
        var items = (a["items"] as JsonArray)?.OfType<JsonObject>().ToList() ?? [];
        if (items.Count == 0) throw new CommandException("Select the solids to classify.");
        var convert = a["convert"] is not JsonValue cv || !cv.TryGetValue<bool>(out var cb) || cb;
        var kept = new JsonArray();
        void Keep(Entity e, string why) => kept.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["name"] = e.Name, ["why"] = why });
        var classified = 0;
        var byClass = new Dictionary<string, int>();
        // The solids to try as native: each as it is now (classed), its relationships, its storey and the sketch it alone drew from.
        var solids = new List<(Entity Classed, List<Relation> Rels, string Storey, List<string> Sketches)>();
        var references = new List<string>();
        var seen = new HashSet<string>();
        foreach (var item in items)
        {
            var id = (string?)item["id"] ?? "";
            if (!seen.Add(id)) continue;
            var e = ctx.Model.Get(id) ?? throw new CommandException($"There is no {id}.");
            var cls = Canonical((string?)item["class"]);
            var predefinedGiven = item.ContainsKey("predefinedType");
            var predefined = (string?)item["predefinedType"];
            // Each may say whether it is tried as native (its own tick in the dialog); else the call's convert says.
            var native = item["native"] is JsonValue nv && nv.TryGetValue<bool>(out var nb) ? nb : convert;
            // A group or a component: one element of its class (decision 1203), never made native.
            if (e.Class == Groups.Class)
            {
                var groupClass = ClassedGroups.Canonical((string?)item["class"]);
                ClassedGroups.Set(ctx, e, groupClass, predefinedGiven, predefined, false, null);
                if (groupClass != null) { classified++; byClass[groupClass] = byClass.GetValueOrDefault(groupClass) + 1; }
                continue;
            }
            switch (BimifyKind(e))
            {
                case "solid":
                {
                    var now = SetClass(ctx, e, true, cls, predefinedGiven, predefined);
                    classified++;
                    byClass[cls] = byClass.GetValueOrDefault(cls) + 1;
                    if (!native || !BimifyNative.Contains(cls)) break;
                    if (ConvertRefusal(ctx.Model, now) is { } why) { Keep(now, why); break; }
                    var m = ctx.Model;
                    var sketches = StudioPlacement.FromSketch(now) && StudioPlacement.OnPlan(m, now)
                        ? StudioPlacement.SketchIds(m, now).Distinct().ToList() : [];
                    if (sketches.Count > 0)
                    {
                        var used = Classes.SelectMany(m.OfClass).Where(x => x.Id != now.Id && StudioPlacement.FromSketch(x)).SelectMany(x => StudioPlacement.SketchIds(m, x)).ToHashSet();
                        sketches = [.. sketches.Where(s => !used.Contains(s) && m.Get(s) is { Class: IfcClass.Annotation })];
                    }
                    solids.Add((now, [.. m.Relations.Where(x => x.Touches(now.Id))], Spatial.StoreyOf(m, now.Id)?.Id ?? "", sketches));
                    break;
                }
                case "reference":
                {
                    var attrs = e.CloneAttrs();
                    if (cls == e.Class) attrs.Remove("exportAs"); else attrs["exportAs"] = cls;
                    var pre = predefinedGiven ? predefined?.Trim().ToUpperInvariant() is { Length: > 0 } p ? p : null : cls == (e.Str("exportAs") ?? e.Class) ? e.PredefinedType : null;
                    if (pre != null && !System.Text.RegularExpressions.Regex.IsMatch(pre, "^[A-Z0-9_]+$")) throw new CommandException($"„{pre}” is not a predefined type (capitals, digits and _).");
                    ctx.Replace(new Entity(e.Id, e.Class, e.Name, attrs, pre));
                    classified++;
                    byClass[cls] = byClass.GetValueOrDefault(cls) + 1;
                    if (native && BimifyNative.Contains(cls)) references.Add(e.Id);
                    break;
                }
                default:
                    Keep(e, IsVoid(e) ? "a void cuts, it is no element" : "a native element already");
                    break;
            }
        }
        // Each solid offered to the recognisers as a reference of its body (as the view drew it when the command began), in its class.
        var offered = new List<(Entity Classed, List<Relation> Rels, string Storey, List<string> Sketches)>();
        // A door's or window's own body, not cut by the wall it stands in (a wall cuts a Studio solid inside it away whole).
        var fillBodies = new Dictionary<string, List<Vec3>>();
        foreach (var s in solids)
        {
            var parts = ctx.Query.Geometry(s.Classed.Id)?.Parts.ToList() ?? [];
            if ((s.Classed.Str("exportAs") ?? s.Classed.Class) is IfcClass.Door or IfcClass.Window && Build(s.Classed, ctx.Model, ctx.Services, raw: true)?.Parts is { Count: > 0 } own)
            {
                parts = [.. own];
                fillBodies[s.Classed.Id] = [.. own.SelectMany(p => p.Solid.Vertices)];
            }
            if (parts.Count == 0 || s.Storey.Length == 0) { Keep(s.Classed, "it has no body"); continue; }
            var body = StoredBodies.Write(parts.Select(p => (p.Name, p.Color, (IReadOnlyList<Vec3>)p.Solid.Vertices, (IReadOnlyList<(int, int, int)>)Measure.Triangles(p.Solid).ToList())));
            var cls = s.Classed.Str("exportAs") ?? s.Classed.Class;
            // A roof: the plane its plate is, told to the roofs' recogniser (decision 1402).
            JsonObject? roof = null;
            if (cls == IfcClass.Roof && (roof = RoofOf(ctx.Model, s.Classed, [.. parts.Select(p => p.Solid)], out var roofWhy)) == null) { Keep(s.Classed, roofWhy!); continue; }
            ctx.Remove(s.Classed.Id);
            var offeredAttrs = new JsonObject { [StoredBodies.Key] = body };
            if (roof != null) offeredAttrs[MeshRecognition.IntentKey] = roof;
            // Its layer goes with it (decision 1400).
            if (s.Classed.Str(ClassLayers.ElementKey) is { Length: > 0 } layer) offeredAttrs[ClassLayers.ElementKey] = layer;
            ctx.Add(new Entity(s.Classed.Id, cls, s.Classed.Name, offeredAttrs, s.Classed.PredefinedType));
            Spatial.Contain(ctx, s.Storey, s.Classed.Id);
            offered.Add(s);
        }
        // A mesh's roof likewise, told for the recognition only.
        foreach (var id in references.ToList())
        {
            if (ctx.Model.Get(id) is not { } r || (r.Str("exportAs") ?? r.Class) != IfcClass.Roof) continue;
            if (RoofOf(ctx.Model, r, ctx.Query.Geometry(id)?.Parts.Select(p => p.Solid).ToList() ?? [], out var roofWhy) is not { } told) { references.Remove(id); Keep(r, roofWhy!); continue; }
            var ra = r.CloneAttrs();
            ra[MeshRecognition.IntentKey] = told;
            ctx.Replace(r.With(attrs: ra));
        }
        var ids = offered.Select(s => s.Classed.Id).Concat(references).ToList();
        var report = ids.Count > 0 ? MeshRecognition.Recognize(ctx, ctx.Services, ids, outlineSections: true) : MeshRecognitionReport.None;
        string Why(string id) =>
            report.Fidelity?.Checks.FirstOrDefault(c => c.Id == id && c.Reverted) is { } c ? $"it differs from the solid more than the gate allows: {c.Reason}"
            : report.SkippedWhy.GetValueOrDefault(id) ?? "no recogniser took it";
        var converted = new JsonArray();
        var wallFills = ctx.Services.Get<IWallFills>();
        static bool IsFill(string? cls) => cls is IfcClass.Door or IfcClass.Window;
        // The solid it was, classed, with why.
        void Restore((Entity Classed, List<Relation> Rels, string Storey, List<string> Sketches) s, string why)
        {
            var id = s.Classed.Id;
            if (ctx.Model.Get(id) != null) ctx.Remove(id);
            ctx.Add(s.Classed);
            Spatial.Contain(ctx, s.Storey, id);
            foreach (var x in s.Rels.Where(x => x.Class != IfcClass.RelContainedInSpatialStructure))
            {
                if (x.Class is IfcClass.RelDefinesByType or IfcClass.RelAggregates or Groups.Rel && x.Relating != id)
                {
                    if (ctx.Model.Get(x.Relating) != null) ctx.Relate(x.Class, x.Relating, id);
                    continue;
                }
                if (ctx.Model.Get(x.Relating) != null && x.Related.All(r2 => ctx.Model.Get(r2) != null)) ctx.AddRelation(x with { Id = ctx.NewId() });
            }
            Keep(s.Classed, why);
        }
        // Native: what an import notes of a file's element is not this one's; its groups and its layer as they were; the sketch it alone drew from goes.
        void Settle(string id, List<Relation> rels, List<string> sketches, string? layer)
        {
            if (ctx.Model.Get(id) is not { } native) return;
            var attrs = native.CloneAttrs();
            var changed = attrs.Remove("imported");
            if (layer != null && native.Str(ClassLayers.ElementKey) != layer) { attrs[ClassLayers.ElementKey] = layer; changed = true; }
            if (changed) ctx.Replace(native.With(attrs: attrs));
            foreach (var x in rels.Where(x => x.Related.Contains(id) && x.Class is IfcClass.RelAggregates or Groups.Rel && x.Relating != id))
                if (ctx.Model.Get(x.Relating) is { } owner && owner.Class != Boxes.AssemblyClass && !ctx.Model.Relations.Any(r => r.Class == x.Class && r.Relating == x.Relating && r.Related.Contains(id)))
                    ctx.Relate(x.Class, x.Relating, id);
            foreach (var sk in sketches) if (ctx.Model.Get(sk) != null) ctx.Remove(sk);
            converted.Add((JsonNode)id);
        }
        // A door or a window the walls' recognition did not take (no hole of its own in a wall offered with it): placed in the native
        // wall it stands in, a real opening of it (decision 1401); walls made native above first, so it finds them.
        string? PlaceFill(string id, string cls, out string? why)
        {
            why = "no module places doors and windows in walls";
            if (wallFills == null) return null;
            var body = fillBodies.GetValueOrDefault(id) ?? ctx.Query.Geometry(id)?.Parts.SelectMany(p => p.Solid.Vertices).ToList() ?? [];
            if (body.Count == 0) { why = "it has no body"; return null; }
            if (wallFills.HostOf(ctx.Model, body, out why) == null) return null;
            if (ctx.Model.Get(id) != null) ctx.Remove(id);
            return wallFills.Place(ctx, id, cls == IfcClass.Door, body, out why);
        }
        var fills = new List<(Entity Classed, List<Relation> Rels, string Storey, List<string> Sketches)>();
        foreach (var s in offered)
        {
            var id = s.Classed.Id;
            if (ctx.Model.Get(id) is { } native && !StoredBodies.Has(native)) { Settle(id, s.Rels, s.Sketches, null); continue; }
            if (IsFill(s.Classed.Str("exportAs") ?? s.Classed.Class)) { fills.Add(s); continue; }
            // Not made native, or measured off the solid: the solid it was, classed.
            Restore(s, Why(id));
        }
        foreach (var s in fills)
        {
            var id = s.Classed.Id;
            if (PlaceFill(id, s.Classed.Str("exportAs") ?? s.Classed.Class, out var why) != null) Settle(id, s.Rels, s.Sketches, s.Classed.Str(ClassLayers.ElementKey));
            else Restore(s, why ?? Why(id));
        }
        foreach (var id in references)
        {
            if (ctx.Model.Get(id) is { } now && !StoredBodies.Has(now)) { converted.Add((JsonNode)id); continue; }
            if (ctx.Model.Get(id) is not { } still) continue;
            if (still.Attrs[MeshRecognition.IntentKey] != null)
            {
                var sa = still.CloneAttrs();
                sa.Remove(MeshRecognition.IntentKey);
                ctx.Replace(still = still.With(attrs: sa));
            }
            var cls = still.Str("exportAs") ?? still.Class;
            if (IsFill(cls))
            {
                var rels = ctx.Model.Relations.Where(x => x.Touches(id)).ToList();
                var storey = Spatial.StoreyOf(ctx.Model, id)?.Id ?? "";
                if (PlaceFill(id, cls, out var fillWhy) != null) { Settle(id, rels, [], still.Str(ClassLayers.ElementKey)); continue; }
                if (ctx.Model.Get(id) == null) Restore((still, rels, storey, []), fillWhy ?? Why(id));
                else Keep(still, fillWhy ?? Why(id));
                continue;
            }
            Keep(still, Why(id));
        }
        var counts = new JsonObject();
        foreach (var (k, v) in byClass.OrderByDescending(x => x.Value)) counts[k] = v;
        var o = new JsonObject
        {
            ["classified"] = classified, ["byClass"] = counts, ["converted"] = converted, ["kept"] = kept,
            ["fidelity"] = report.Fidelity?.ToJson(),
        };
        // Each moved to its class's layer when asked (decision 1400; off by default: the user's layers may be by storey or trade).
        if (a["layers"] is JsonValue lv && lv.TryGetValue<bool>(out var layers) && layers)
            o["layers"] = ClassLayers.ToJson(ClassLayers.Apply(ctx, seen));
        return o;
    }
}
