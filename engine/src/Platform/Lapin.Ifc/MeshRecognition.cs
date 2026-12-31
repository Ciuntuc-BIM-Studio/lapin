using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>What recognition from triangles made native, and why the rest stayed references (reason → how many).</summary>
public sealed record MeshRecognitionReport(int Recognized, IReadOnlyDictionary<string, int> ByClass, IReadOnlyDictionary<string, int> Skipped, FidelityReport? Fidelity = null)
{
    /// <summary>The doors and windows read by their parts (decision 1098), by id: each part of the reference's body with its role, for the gate by parts.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<(string Role, MeshBuilder Mesh)>> FillParts { get; init; } = new Dictionary<string, IReadOnlyList<(string Role, MeshBuilder Mesh)>>();

    /// <summary>The first reason given for each reference, by id (<see cref="RecognitionContext.SkippedWhy"/>): why it stayed one.</summary>
    public IReadOnlyDictionary<string, string> SkippedWhy { get; init; } = new Dictionary<string, string>();

    public static readonly MeshRecognitionReport None = new(0, new Dictionary<string, int>(), new Dictionary<string, int>());

    public JsonObject ToJson()
    {
        static JsonObject Counts(IReadOnlyDictionary<string, int> d)
        {
            var o = new JsonObject();
            foreach (var (k, v) in d.OrderByDescending(kv => kv.Value)) o[k] = v;
            return o;
        }
        return new() { ["recognized"] = Recognized, ["byClass"] = Counts(ByClass), ["skipped"] = Counts(Skipped), ["fidelity"] = Fidelity?.ToJson() };
    }
}

/// <summary>
/// Recognition from triangles (docs/spec-ifc.md, Recunoașterea din triunghiuri, decision 214): a reference whose body
/// is only triangles (a Fragments item, an IFC body no prism could be read from, one imported before) offered to the
/// same recognisers as an IFC file's elements. Its triangles are merged into planar faces; a prism among them is read
/// as IFC's would be. A wall with doors and windows is no prism: its envelope (the top cap swept down to the bottom
/// plane, every vertex inside it) is, and its openings are read from the faces inside it that face up or down — each
/// head over a sill or over the floor, between its jambs. A door or window reference standing in such an opening is
/// its fill, made native with the wall. What no recogniser takes comes back as the reference it was, in its group.
/// </summary>
public static class MeshRecognition
{
    /// <summary>A reference's attribute: the name of the type its file gives it (Revit's "W18x55"), which a recogniser names a native type after and keys it by.</summary>
    public const string TypeNameKey = "fileTypeName";

    /// <summary>
    /// A reference's attributes for what its program says of its build-up and line (decision 1097: Revit's through Speckle): its type's
    /// layers [{material, thickness, core}], a wall's exterior (or a floor's top) first; a straight wall's line [[x, y, z], [x, y, z]],
    /// run with its exterior on its right; a curved wall's arc {start, end, rise} (rise off the chord, left positive). Offered to the
    /// recognisers as the file's layers, axis and intent; the gate still measures the body.
    /// </summary>
    public const string LayersKey = "fileLayers", AxisKey = "fileAxis", ArcKey = "fileArc";

    /// <summary>
    /// A reference's attribute: what its maker says it is, as a recogniser's <see cref="ForeignElement.Intent"/> (decision 1402: a free
    /// leaning plate's roof plane, <c>{kind: "roof", contour, z, edges, layers}</c>), offered even where no prism reads its body; the
    /// gate still measures the body.
    /// </summary>
    public const string IntentKey = "fileIntent";

    static IReadOnlyList<(string Material, double Thickness, bool Core)>? FileLayers(Entity e) =>
        e.Attrs[LayersKey] is JsonArray a && a.Count > 0
            ? [.. a.OfType<JsonObject>().Select(l => ((string?)l["material"] ?? "Layer", Json.Number(l["thickness"]) ?? 0, l["core"] is JsonValue c && c.TryGetValue<bool>(out var b) && b))]
            : null;

    static Vec3? Point3(JsonNode? n) => n is JsonArray { Count: >= 3 } p && Json.Number(p[0]) is { } x && Json.Number(p[1]) is { } y && Json.Number(p[2]) is { } z ? new Vec3(x, y, z) : null;

    /// <summary>
    /// A curved wall's foreign element from its arc and its body (no prism reads it): its axis the arc's chord, its rise, its base and height
    /// the body's, its layers laid from the face nearest the axis's right (the body's least offset across the arc, left positive).
    /// </summary>
    static ForeignElement? CurvedWall(Entity e, string cls, string storey, IReadOnlyList<Vec3> body, JsonObject properties)
    {
        if (e.Attrs[ArcKey] is not JsonObject arc || Point3(arc["start"]) is not { } a || Point3(arc["end"]) is not { } b || Json.Number(arc["rise"]) is not { } rise || Math.Abs(rise) < 1e-6 || body.Count == 0) return null;
        var chord = b.Xy - a.Xy;
        var half = chord.Length / 2;
        if (half < 1e-6) return null;
        var s = Math.Abs(rise);
        var r = (half * half + s * s) / (2 * s);
        var centre = (a.Xy + b.Xy) * 0.5 + chord.Normalized().Perp * (rise - Math.Sign(rise) * r);
        // Left of the way along it: away from the centre when the arc bulges left, towards it when it bulges right.
        double Across(Vec3 p) => rise > 0 ? (p.Xy - centre).Length - r : r - (p.Xy - centre).Length;
        var (nMin, nMax) = (body.Min(Across), body.Max(Across));
        var (z0, z1) = (body.Min(p => p.Z), body.Max(p => p.Z));
        var thickness = nMax - nMin;
        var layers = FileLayers(e) is { } ls && Math.Abs(ls.Sum(l => l.Thickness) - thickness) < 0.002 ? ls : [("Masonry", Math.Round(thickness, 4), true)];
        return new ForeignElement(e.Id, cls, e.PredefinedType, e.Name, e.Str("objectType"), storey, [], null, [], e.Str(TypeNameKey), null, layers, null, properties,
            Axis: [new Vec3(a.X, a.Y, z0), new Vec3(b.X, b.Y, z0)], Usage: (false, nMin),
            Intent: new JsonObject { ["rise"] = rise, ["base"] = z0, ["height"] = z1 - z0 });
    }

    static readonly HashSet<string> Fillers = [IfcClass.Door, IfcClass.Window];

    /// <summary>
    /// The references among <paramref name="ids"/> made native where a recogniser takes them (walls first, so their doors and windows go with them),
    /// each then measured against the triangles it was (<paramref name="fidelity"/>, docs/spec-ifc.md, Poarta de fidelitate; null: enforced, what differs coming back the reference it was).
    /// </summary>
    /// <param name="outlineSections">A column or beam of no parametric section made with its body's own (<see cref="RecognitionContext.OutlineSections"/>).</param>
    /// <param name="joinsAsBodies">The joins found end every layer where the join cuts the whole body (<see cref="RecognitionContext.JoinsAsBodies"/>): a source whose
    /// bodies are each wall's whole section cut where it meets another (Revit's through Speckle, decision 1097).</param>
    /// <param name="fillsByParts">A door's or window's frame, leaf or sash and glass read from its body's pieces in the wall's frame (<see cref="JoineryFits"/>,
    /// decision 1098), the configurator making it so; the caller measures it by its parts (<see cref="MeshRecognitionReport.FillParts"/>).</param>
    public static MeshRecognitionReport Recognize(IEdit edit, IServices services, IEnumerable<string> ids, FidelityOptions? fidelity = null, bool outlineSections = false, bool joinsAsBodies = false,
        bool fillsByParts = false)
    {
        var gate = fidelity ?? FidelityOptions.Default;
        var gated = new List<(string Id, string Class, List<MeshBuilder> Body, List<(Entity E, List<(string Class, string Relating)> By)> Saved)>();
        var recognizers = services.All<IIfcRecognizer>();
        // What no prism reads (an open-web joist), offered whole first to the module that makes it (decision 827).
        var bodies = services.All<IBodyRecognizer>();
        if (recognizers.Count == 0 && bodies.Count == 0) return MeshRecognitionReport.None;
        var ctx = new RecognitionContext(services) { OutlineSections = outlineSections, GateEnforced = gate.Enforcing, JoinsAsBodies = joinsAsBodies };
        var byClass = new Dictionary<string, int>();
        var count = 0;
        // Only what a recogniser takes (a wall, a slab, a column…) and the doors and windows the walls take with them: a federated
        // file's pipes and fittings are no prism a module makes anything of, and reading them was most of the import.
        // A body a program made (its owner read back from Lapin's intent) stays the program's: never made native from its triangles.
        var refs = ids.Select(edit.Model.Get).OfType<Entity>().Where(e => StoredBodies.Has(e) && e.Str(Links.Key) == null && !ExternalBodies.IsOwned(e) && Spatial.StoreyOf(edit.Model, e.Id) != null
            && (Fillers.Contains(ClassOf(e)) || recognizers.Any(r => r.Takes(ClassOf(e))) || bodies.Any(r => r.Takes(ClassOf(e))))).ToList();
        // Each body read first, in parallel (its triangles' solid and the shapes of its layers): the model is not written meanwhile, and
        // what is read is kept by the body (StoredBodies), so the session builds the references left from it without reading them again.
        // One at a time, a federated file's 4,820 elements took most of the import here.
        var prepared = new System.Collections.Concurrent.ConcurrentDictionary<string, Prepared>();
        Parallel.ForEach(refs, e => prepared[e.Id] = Prepare(e, edit.Model, services));
        // The doors and windows, by their boxes, for the walls' openings; walls first.
        var fillers = refs.Where(e => Fillers.Contains(ClassOf(e))).Select(e => (E: e, Box: prepared[e.Id].Box)).Where(x => x.Box != null).ToList();
        var taken = new HashSet<string>();
        var fillParts = new Dictionary<string, IReadOnlyList<(string Role, MeshBuilder Mesh)>>();
        foreach (var e in refs.OrderBy(e => ClassOf(e) is IfcClass.Wall or "IfcWallStandardCase" ? 0 : Fillers.Contains(ClassOf(e)) ? 2 : 1))
        {
            if (taken.Contains(e.Id) || edit.Model.Get(e.Id) is not { } current || !StoredBodies.Has(current)) continue;
            ctx.Current = current.Id;
            var pre = ReferenceEquals(current, e) && prepared.TryGetValue(e.Id, out var ready) ? ready : Prepare(current, edit.Model, services);
            if (pre.Geometry is not { Parts.Count: > 0 } g) { ctx.Skip("no body"); continue; }
            var storey = Spatial.StoreyOf(edit.Model, current.Id)!.Id;
            var cls = ClassOf(current);
            var (layers, read) = (pre.Layers, pre.Read);
            var prisms = new List<ShapePrism>();
            var openings = new List<ForeignOpening>();
            var fills = new List<Entity>();
            if (read.Count > 0 && read.All(x => x != null) && (read.Count == 1 || read.All(x => x!.Value.Top == null && x!.Value.Taper == null)) && Join([.. read.Select(x => x!.Value.Prism)]) is { } joined)
            {
                prisms.Add(joined);
                // A piece inside the wall over an opening (its lintel) lowers the opening's head to its underside.
                var undersides = g.Parts.Except(layers).SelectMany(p => p.Solid.Faces.Where(f => f.Normal.Z < -0.999).Select(f => f.Outer.Select(i => p.Solid.Vertices[i]).ToList())).ToList();
                // The wall's frame for its doors' and windows' parts (decision 1098): its program's line when it gives one along it, else its outline's axis.
                (Vec2 O, Vec2 D, double R, double L)? wallFrame = null;
                if (fillsByParts && Footprints.Plan(joined.Outer) is { Count: >= 3 } plan && Footprints.Axis(plan) is { } fa)
                {
                    var (o, d) = (fa.Start, (fa.End - fa.Start).Normalized());
                    if (current.Attrs[AxisKey] is JsonArray { Count: 2 } wa && Point3(wa[0]) is { } w0 && Point3(wa[1]) is { } w1 && (w1.Xy - w0.Xy).Length > 1e-3
                        && Math.Abs(Vec2.Cross((w1.Xy - w0.Xy).Normalized(), d)) < 0.05) (o, d) = (w0.Xy, (w1.Xy - w0.Xy).Normalized());
                    var across = plan.Select(q => Vec2.Dot(q - o, d.Perp)).ToList();
                    wallFrame = (o, d, across.Min(), across.Max());
                }
                // A notch open at the top (Stepped) is a recess as it is: no fill, no lintel over it, not joined with another layer's hole.
                var holes = read.SelectMany(x => x!.Value.Holes).ToList();
                // The openings its file voided it with (kept by the reference), and what fills each (report #384): a hole where one stands is
                // that opening, its GlobalId kept, and its fill the file's, wherever the door's or window's box stands (a door's frame
                // running past its hole, a glazed panel the full height of its wall: no box inside its hole, and its fill was lost).
                var kept = KeptOpenings(current);
                var keptUsed = new HashSet<string>();
                ForeignFill FillOf(Entity fe, double width, double height)
                {
                    // As large as its opening (its own box takes its frame's overlap and architraves too).
                    var ff = new ForeignFill(fe.Id, ClassOf(fe), fe.Name, width, height, null, null, null, Properties(fe));
                    // Read by its parts (decision 1098): each separate piece of its body, in the wall's frame, opening towards its left.
                    if (wallFrame is var (fo, fd, fr, fl) && prepared.TryGetValue(fe.Id, out var fp) && fp.Geometry is { Parts.Count: > 0 } fg)
                    {
                        var pieces = fg.Parts.SelectMany(part => BodyIntents.Pieces(BodyIntents.Merged(RecognitionFidelity.Meshes(new ElementGeometry([part]))))).ToList();
                        var door = ClassOf(fe) == IfcClass.Door;
                        if (JoineryFits.Read([.. pieces.Select(x => (IReadOnlyList<Vec3>)x.V)], fo, fd, fd.Perp, fr, door, fl) is { } fit && fit.Roles.Count == pieces.Count)
                        {
                            ff = ff with { OpensTowards = fd.Perp, Fit = fit };
                            fillParts[fe.Id] = [.. pieces.Select((x, i) => (fit.Roles[i], x))];
                        }
                    }
                    fills.Add(fe);
                    return ff;
                }
                foreach (var h in JoinHoles([.. holes.Where(h => !h.Notch)]).Where(h => !Pocket(h, undersides)).Select(h => UnderPieces(h, undersides)).Concat(holes.Where(h => h.Notch)))
                {
                    // Openings of the file's side by side that read as one hole (glazed panels the wall's height, one beside the next):
                    // each the opening its file drew, with its own fill.
                    var several = kept.Where(k => !keptUsed.Contains(k.Id) && k.Prism != null && Inside(k.Box, h.Box)).ToList();
                    if (several.Count >= 2)
                    {
                        foreach (var k in several)
                        {
                            keptUsed.Add(k.Id);
                            var own = fillers.FirstOrDefault(f => !taken.Contains(f.E.Id) && !fills.Contains(f.E) && k.Fillers.Contains(f.E.Id));
                            openings.Add(new ForeignOpening(edit.Model.Get(k.Id) == null ? k.Id : edit.NewId(), k.Name, [k.Prism!], own.E != null ? FillOf(own.E, k.Width, k.Prism!.Sweep.Z) : null));
                        }
                        continue;
                    }
                    // A notch the file voided with an opening it fills (a glazed panel up to the wall's top) is that opening, filled; one
                    // the file did not void stays a recess.
                    var file = kept.FirstOrDefault(k => !keptUsed.Contains(k.Id) && Inside(k.Box, h.Box));
                    if (file != null) keptUsed.Add(file.Id);
                    var fill = file != null && fillers.FirstOrDefault(f => !taken.Contains(f.E.Id) && !fills.Contains(f.E) && file.Fillers.Contains(f.E.Id)) is { E: not null } declared
                        ? declared
                        : h.Notch ? default
                        : fillers.FirstOrDefault(f => !taken.Contains(f.E.Id) && !fills.Contains(f.E) && Inside(f.Box!.Value, h.Box) && !kept.Any(k => k != file && k.Fillers.Contains(f.E.Id)));
                    var ff = fill.E != null ? FillOf(fill.E, h.Width, h.Height) : null;
                    openings.Add(new ForeignOpening(file != null && edit.Model.Get(file.Id) == null ? file.Id : edit.NewId(), file?.Name, [h.Prism], ff));
                }
                // An opening of the file's that left no hole in the triangles read (a glazed panel at the wall's end, the wall stopping
                // short of it) and that a door or window fills: that opening as the file drew it, so its fill stays its fill.
                foreach (var k in kept)
                    if (!keptUsed.Contains(k.Id) && k.Prism is { } kp
                        && fillers.FirstOrDefault(f => !taken.Contains(f.E.Id) && !fills.Contains(f.E) && k.Fillers.Contains(f.E.Id)) is { E: not null } declared)
                        openings.Add(new ForeignOpening(edit.Model.Get(k.Id) == null ? k.Id : edit.NewId(), k.Name, [kp], FillOf(declared.E, k.Width, kp.Sweep.Z)));
            }
            var all = g.Parts.SelectMany(p => p.Solid.Vertices).ToList();
            var whole = bodies.Count == 0 ? null : new ForeignBody(current.Id, cls, current.Name, current.Str(TypeNameKey), current.Str("objectType"), storey,
                [.. g.Parts.Select(p => p.Solid)], BodyLines.Read(current), Properties(current));
            var bodyRecognizers = whole == null ? [] : bodies.Where(r => r.Takes(cls) && r.Takes(whole)).ToList();
            // A curved wall its program describes by its arc (decision 1097): no prism reads it.
            var curved = cls is IfcClass.Wall or "IfcWallStandardCase" && openings.Count == 0 ? CurvedWall(current, cls, storey, all, Properties(current)) : null;
            var told = current.Attrs[IntentKey] as JsonObject;
            if (prisms.Count == 0 && bodyRecognizers.Count == 0 && curved == null && told == null) { ctx.Skip("its body is no prism"); continue; }
            var box = (new Vec3(all.Min(p => p.X), all.Min(p => p.Y), all.Min(p => p.Z)), new Vec3(all.Max(p => p.X), all.Max(p => p.Y), all.Max(p => p.Z)));
            // Its program's layers and line (decision 1097), when it gave them.
            var fileAxis = current.Attrs[AxisKey] is JsonArray { Count: 2 } ax && Point3(ax[0]) is { } ax0 && Point3(ax[1]) is { } ax1 ? new[] { ax0, ax1 } : null;
            var foreign = (prisms.Count == 0 && told == null ? null : new ForeignElement(current.Id, cls, current.PredefinedType, current.Name, current.Str("objectType"), storey, prisms, null, openings,
                current.Str(TypeNameKey), null, FileLayers(current), null, Properties(current), Axis: fileAxis, Box: box, Top: read.Count == 1 ? read[0]?.Top : null,
                Taper: read.Count == 1 ? read[0]?.Taper : null, Intent: (JsonObject?)told?.DeepClone()));
            // The reference and its fills go; a recogniser makes them anew with the same ids, or they come back as they were.
            var saved = new[] { current }.Concat(fills).Select(x => (E: x, By: Related(edit.Model, x.Id))).ToList();
            foreach (var (x, _) in saved) edit.Remove(x.Id);
            string? made = null;
            foreach (var r in bodyRecognizers)
            {
                try { made = r.Recognize(edit, whole!, ctx); }
                catch (CommandException ex) { ctx.Skip(ex.Message); made = null; }
                if (made != null) break;
            }
            // Its prisms first (as before); then, for a curved wall, its arc (what the prisms' attempt skipped not counted when it is made).
            var skippedBefore = curved != null ? new Dictionary<string, int>(ctx.Skipped) : null;
            foreach (var candidate in new[] { foreign, curved })
            {
                if (made != null || candidate == null) continue;
                if (candidate == curved && made == null && skippedBefore != null)
                {
                    ctx.Skipped.Clear();
                    foreach (var (k, v) in skippedBefore) ctx.Skipped[k] = v;
                }
                foreach (var r in recognizers)
                {
                    try { made = r.Recognize(edit, candidate, ctx); }
                    catch (CommandException ex) { ctx.Skip(ex.Message); made = null; }
                    if (made != null) break;
                }
            }
            // Measured once every wall is joined; what came back native (it and the fills made with it) kept to undo under "enforce".
            if (made != null && gate.On && edit.Model.Get(made) != null) gated.Add((made, cls, RecognitionFidelity.Meshes(g), [.. saved.Where(x => edit.Model.Get(x.E.Id) != null)]));
            foreach (var (x, by) in saved)
            {
                if (edit.Model.Get(x.Id) is { } now)
                {
                    // Made native: what the file said of it kept for the inspector, its group and the rest as they were.
                    var attrs = now.CloneAttrs();
                    attrs["imported"] = new JsonObject { ["ifcClass"] = ClassOf(x), ["name"] = x.Name, ["properties"] = Properties(x) };
                    // Its layer (decision 1400) as it was.
                    if (x.Str(ClassLayers.ElementKey) is { Length: > 0 } layer) attrs[ClassLayers.ElementKey] = layer;
                    edit.Replace(now.With(attrs: attrs));
                    foreach (var (c, r) in by) if (c != IfcClass.RelContainedInSpatialStructure && edit.Model.Get(r) != null) edit.RelateAll(c, r, [x.Id]);
                    taken.Add(x.Id);
                    count++;
                    byClass[ClassOf(x)] = byClass.GetValueOrDefault(ClassOf(x)) + 1;
                }
                else
                {
                    edit.Add(x);
                    foreach (var (c, r) in by) if (edit.Model.Get(r) != null) edit.RelateAll(c, r, [x.Id]);
                }
            }
        }
        ctx.Current = null;
        foreach (var r in recognizers) r.Finish(edit, ctx);
        FidelityReport? report = null;
        if (gated.Count > 0)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var checks = new List<FidelityCheck>();
            foreach (var (id, cls, body, _) in gated)
            {
                if (edit.Model.Get(id) is not { } native)
                {
                    checks.Add(new(id, cls, "", null, false, true, null, null, null, null, "absorbed into another element (a finish made a layer of its wall)", null, "triangles"));
                    continue;
                }
                var nativeMeshes = RecognitionFidelity.Meshes(RecognitionFidelity.NativeGeometry(native, edit.Model, services));
                // A curved wall, a round pile: the file's facets and Lapin's chords two facetings of one arc (decision 955).
                var facet = RecognitionFidelity.Facet(native, edit.Model, services, body, nativeMeshes);
                checks.Add(RecognitionFidelity.Check(id, cls, native.Class, native.Name, body, nativeMeshes, gate,
                    source: "triangles", joinedTo: RecognitionFidelity.JoinedTo(edit.Model, id), facet: facet, shape: services.Get<ISolidBooleans>()));
            }
            checks = RecognitionFidelity.Settle(checks, gate);
            var reverted = 0;
            for (var i = 0; i < checks.Count && gate.Enforcing; i++)
            {
                if (!checks[i].Measured || checks[i].Pass) continue;
                var (id, _, _, saved) = gated[i];
                // The reference it was, back as it was: the native element goes with its openings, doors and windows.
                edit.Remove(id);
                foreach (var (x, by) in saved)
                {
                    edit.Remove(x.Id);
                    edit.Add(x);
                    foreach (var (c, r) in by) if (edit.Model.Get(r) != null) edit.RelateAll(c, r, [x.Id]);
                    count--;
                    if ((byClass[ClassOf(x)] = byClass.GetValueOrDefault(ClassOf(x)) - 1) <= 0) byClass.Remove(ClassOf(x));
                }
                checks[i] = checks[i] with { Reverted = true };
                reverted++;
            }
            if (reverted > 0) RecognitionFidelity.DropUnusedTypes(edit, ctx);
            report = new FidelityReport(gate, checks, reverted, sw.Elapsed.TotalMilliseconds);
        }
        TypeMappings.AfterImport(edit, services, ctx.CreatedTypes, null);
        return new(count, byClass, ctx.Skipped, report) { FillParts = fillParts, SkippedWhy = ctx.SkippedWhy };
    }

    /// <summary>The class a reference stands for: its own, or the one it exports as.</summary>
    static string ClassOf(Entity e) => e.Str("exportAs") ?? e.Class;

    static JsonObject Properties(Entity e) => e.Attrs["properties"] is JsonObject p ? (JsonObject)p.DeepClone() : new JsonObject();

    static List<(int, int, int)> Triangles(IReadOnlyList<GeometryPart> parts)
    {
        var o = new List<(int, int, int)>();
        var off = 0;
        foreach (var p in parts)
        {
            o.AddRange(Measure.Triangles(p.Solid).Select(t => (t.Item1 + off, t.Item2 + off, t.Item3 + off)));
            off += p.Solid.Vertices.Length;
        }
        return o;
    }

    /// <summary>A reference's body as recognition reads it: its geometry, its box, its layers and each layer's shape.</summary>
    sealed record Prepared(ElementGeometry? Geometry, (Vec3 Min, Vec3 Max)? Box, List<GeometryPart> Layers, List<(ShapePrism Prism, List<Hole> Holes, List<Vec3>? Top, ForeignTaper? Taper)?> Read);

    static Prepared Prepare(Entity e, IModelView m, IServices services)
    {
        if (StoredBodies.Geometry(e, m, services) is not { Parts.Count: > 0 } g) return new(null, null, [], []);
        var v = g.Parts.SelectMany(p => p.Solid.Vertices).ToList();
        var box = (new Vec3(v.Min(p => p.X), v.Min(p => p.Y), v.Min(p => p.Z)), new Vec3(v.Max(p => p.X), v.Max(p => p.Y), v.Max(p => p.Z)));
        // Each part (a layer) read on its own, a prism or a wall's envelope with its openings; the layers then joined: stacked
        // (a slab's) into one taller prism, side by side (a wall's) into one wider, when they tile its outline exactly.
        var cls = ClassOf(e);
        var wallLike = cls is IfcClass.Wall or "IfcWallStandardCase";
        // A wall's layers are the parts standing its whole height; a piece inside it (a lintel over an opening) is left to the wall.
        var (pz0, pz1) = (g.Parts.Min(p => p.Solid.Vertices.Min(q => q.Z)), g.Parts.Max(p => p.Solid.Vertices.Max(q => q.Z)));
        var layers = wallLike ? [.. g.Parts.Where(p => p.Solid.Vertices.Min(q => q.Z) < pz0 + 2e-3 && p.Solid.Vertices.Max(q => q.Z) > pz1 - 2e-3)] : g.Parts.ToList();
        var read = layers.Select(p => PartShape(p.Solid, wallLike, cls == IfcClass.Slab, cls is IfcClass.Column or IfcClass.Pile or IfcClass.Footing)).ToList();
        return new(g, box, layers, read);
    }

    /// <summary>An opening a reference's file voided it with (<see cref="StoredBodies.OpeningsKey"/>): its GlobalId, name, box and the elements filling it.</summary>
    sealed record KeptOpening(string Id, string? Name, (Vec3 Min, Vec3 Max) Box, HashSet<string> Fillers, ShapePrism? Prism, double Width);

    static List<KeptOpening> KeptOpenings(Entity e)
    {
        var list = new List<KeptOpening>();
        foreach (var o in (e.Attrs[StoredBodies.OpeningsKey] as JsonArray ?? []).OfType<JsonObject>())
        {
            if ((string?)o["id"] is not { } id || o[StoredBodies.Key] is not JsonObject stored) continue;
            var parts = StoredBodies.PartsOf(stored).ToList();
            if (Measure.Bounds(parts.Select(p => p.Solid)) is not { } box) continue;
            var fillers = (o["fills"] as JsonArray ?? []).OfType<JsonObject>().Select(x => (string?)x["id"]).OfType<string>().ToHashSet();
            // Its body as an upright prism (an opening is a box through its wall, mostly), and its width: the longer side in plan.
            var prism = parts.Count == 1 ? Upright(parts[0].Solid) : null;
            var plan = prism?.Outer ?? [];
            var width = plan.Count < 2 ? 0 : plan.Select((q, i) => (q.Xy - plan[(i + 1) % plan.Count].Xy).Length).Max();
            list.Add(new KeptOpening(id, (string?)o["name"], box, fillers, prism, width));
        }
        return list;
    }

    /// <summary>Whether a door's or window's box stands in an opening's: its middle inside, give or take a frame.</summary>
    static bool Inside((Vec3 Min, Vec3 Max) fill, (Vec3 Min, Vec3 Max) hole)
    {
        var c = (fill.Min + fill.Max) * 0.5;
        const double slack = 0.15;
        return c.X >= hole.Min.X - slack && c.X <= hole.Max.X + slack && c.Y >= hole.Min.Y - slack && c.Y <= hole.Max.Y + slack && c.Z >= hole.Min.Z - slack && c.Z <= hole.Max.Z + slack;
    }

    /// <summary>An opening read from a wall's body; <paramref name="Notch"/>: one open at the top (a ledge, a beam seat: <see cref="Stepped"/>), a recess as it is.</summary>
    sealed record Hole(ShapePrism Prism, double Width, double Height, (Vec3 Min, Vec3 Max) Box, bool Notch = false);

    /// <summary>
    /// A part's shape: the one prism it is (a vertical one first), or a wall layer's envelope and its openings; a slab's by
    /// its top face (<paramref name="flat"/>), a column's by its bottom one (<paramref name="standing"/>).
    /// </summary>
    static (ShapePrism Prism, List<Hole> Holes, List<Vec3>? Top, ForeignTaper? Taper)? PartShape(Solid s, bool wall, bool flat = false, bool standing = false)
    {
        // A wall's layer is read standing: a vertical prism, else its envelope with its openings (a plaster layer with a window is
        // also a thin prism lying across the wall, which says nothing of where the wall stands), else its stepped or notched top,
        // else its taper (one long face leaning) with any of those.
        var prisms = IfcModel.PrismsOfSolid(s);
        if (prisms.FirstOrDefault(p => p.Vertical) is { } up) return (up, [], null, null);
        if (wall) return Plumb(s) is { } plumb ? (plumb.Prism, plumb.Holes, plumb.Top, null) : Tapered(s);
        // A column cut by a slope is also a prism lying on its side, which says nothing of where it stands.
        if (standing && (StandingOutline(s) ?? Upright(s)) is { } column) return (column, [], null, null);
        if (prisms.FirstOrDefault() is { } p) return (p, [], null, null);
        return flat && TopOutline(s) is { } top ? (top, [], null, null) : null;
    }

    /// <summary>A plumb wall's layer that is no prism: its envelope with its openings, else its stepped or notched top.</summary>
    static (ShapePrism Prism, List<Hole> Holes, List<Vec3>? Top)? Plumb(Solid s) =>
        Envelope(s) is { } env ? (env.Prism, env.Holes, null) : Stepped(s);

    /// <summary>
    /// A wall's layer that tapers (decision 1151: Revit's tapered walls, a retaining wall): its faces upright or level but one long
    /// face, which leans across the wall at one slope from the edge of its one bottom face (its footprint) up. Read as the wall it
    /// would be with that face upright (each vertex on it moved across, level, to where the face meets the bottom), as a prism, an
    /// envelope with its openings or a stepped or notched top (<see cref="Plumb"/>); its thickness at its top and the way the face
    /// leans kept as its taper. A tapered native wall has one top (plan-wall-lean-taper L2): a top that steps is read as that top
    /// with each lower stretch a recess open at the top, through the wall (<see cref="Hole.Notch"/>), from it up. Null for any other
    /// body: two leaning faces, one leaning along the wall (a sloped end) or from above its foot, a face that leans both ways.
    /// </summary>
    static (ShapePrism Prism, List<Hole> Holes, List<Vec3>? Top, ForeignTaper? Taper)? Tapered(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.1) return null;
        var slanted = s.Faces.Where(f => Math.Abs(f.Normal.Z) > 1e-3 && Math.Abs(f.Normal.Z) < 0.999).ToList();
        if (slanted.Count == 0) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        var bottoms = s.Faces.Where(f => f.Normal.Z < -0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z0) < tol)).ToList();
        if (bottoms.Count != 1 || bottoms[0].Holes.Length > 0) return null;
        var plan = Footprints.Plan(Loop(bottoms[0].Outer));
        if (plan.Count < 3 || Footprints.Axis(plan) is not { } fa || (fa.End - fa.Start).Length < 1e-3) return null;
        var d = (fa.End - fa.Start).Normalized();
        // One plane: the leaning face's (its triangles' normals alike, every vertex of them on it), running along the wall.
        var widest = slanted.MaxBy(f => VecMath.NewellNormal(Loop(f.Outer)).Length)!;
        var n = VecMath.NewellNormal(Loop(widest.Outer)).Normalized();
        var h = new Vec2(n.X, n.Y);
        if (h.Length < 1e-6) return null;
        // Straight across the wall (a taper leans across it, never along it): its triangles' rounding set aside.
        if (Math.Abs(Vec2.Dot(h.Normalized(), d)) > 2e-3) return null;
        var out1 = Vec2.Dot(h, d.Perp) > 0 ? d.Perp : d.Perp * -1;
        var c = Vec3.Dot(n, v[widest.Outer[0]]);
        if (slanted.Any(f => Vec3.Dot(f.Normal.Normalized(), n) < 0.999 || f.Outer.Any(i => Math.Abs(Vec3.Dot(n, v[i]) - c) > tol))) return null;
        // It rises from the footprint's edge on its side.
        double Across(Vec2 p) => Vec2.Dot(p, out1);
        var edge = plan.Max(Across);
        var foot = (c - n.Z * z0) / h.Length;
        if (Math.Abs(foot - edge) > tol) return null;
        // Each vertex on it moved, level, to where the face meets the bottom: the wall as it would stand were the face upright. Along
        // the one upright face it is also on (an end, square or skewed), so that face stays a plane; else straight across.
        var k = n.Z / h.Length;
        var uprights = new Dictionary<int, List<Vec2>>();
        foreach (var f in s.Faces.Where(f => Math.Abs(f.Normal.Z) < 1e-3))
        {
            // Its plane's normal from its whole outline (a triangle's is rounded); square to the face within a milliradian.
            var nn = VecMath.NewellNormal(Loop(f.Outer));
            var m = new Vec2(nn.X, nn.Y).Normalized();
            if (Math.Abs(Vec2.Dot(m, out1)) > 0.999) continue;
            if (Math.Abs(Vec2.Dot(m, out1)) < 1e-3) m = out1.Perp;
            foreach (var i in f.Outer.Concat(f.Holes.SelectMany(x => x)))
                if (!uprights.TryGetValue(i, out var ms)) uprights[i] = [m];
                else if (ms.All(x => Math.Abs(Vec2.Dot(x, m)) < 0.99999)) ms.Add(m);
        }
        var moved = v.Select((p, i) =>
        {
            if (Math.Abs(Vec3.Dot(n, p) - c) > tol) return p;
            var step = edge - Across(p.Xy);
            var t = uprights.TryGetValue(i, out var ms) && ms.Count == 1 ? ms[0].Perp : out1;
            var along = t * (step / Vec2.Dot(t, out1));
            return new Vec3(p.X + along.X, p.Y + along.Y, p.Z);
        }).ToArray();
        var upright = new Solid(moved, [.. s.Faces.Select(f => f with { Normal = Math.Abs(f.Normal.Z) > 1e-3 && Math.Abs(f.Normal.Z) < 0.999 ? new Vec3(out1.X, out1.Y, 0) : f.Normal })], s.Tag);
        // Its thickness at the top: where the face is there (or, notched away there, where its slope takes it).
        var atTop = v.Where(p => Math.Abs(Vec3.Dot(n, p) - c) <= tol && p.Z > z1 - tol).Select(p => Across(p.Xy)).ToList();
        var top = (atTop.Count > 0 ? atTop.Average() : edge - k * (z1 - z0)) - plan.Min(Across);
        if (!(top > 0.01)) return null;
        var taper = new ForeignTaper(Math.Round(top, 6), out1);
        if (IfcModel.PrismsOfSolid(upright).FirstOrDefault(p => p.Vertical) is { } prism) return (prism, [], null, taper);
        // An end that runs on over its foot (decision 1182, the user's choice of 05.12.2026): read as a plumb wall's is, the wall with
        // its whole upper outline and an opening from the floor where the foot is missing; the gate's shape check says whether it holds.
        if (Plumb(upright) is not { } read) return null;
        if (read.Top is not { Count: >= 2 }) return (read.Prism, read.Holes, null, taper);
        // Its top in steps: the highest, each top lower than it (open above, no opening's sill) a recess from there up through the
        // wall (a native tapered wall has one top), in place of the steps and the recesses beside them.
        var openings = read.Holes.Where(x => !x.Notch).ToList();
        var holes = new List<Hole>(openings);
        var mv = upright.Vertices;
        foreach (var f in upright.Faces.Where(f => f.Normal.Z > 0.999))
        {
            var ring = f.Outer.Select(i => mv[i]).ToList();
            var zt = ring[0].Z;
            if (z1 - zt <= tol || zt <= z0 + tol) continue;
            var (lo, hi) = (new Vec2(ring.Min(p => p.X), ring.Min(p => p.Y)), new Vec2(ring.Max(p => p.X), ring.Max(p => p.Y)));
            if (openings.Any(o => Math.Abs(o.Box.Min.Z - zt) < tol && Overlap(ring, o.Box.Min.Xy, o.Box.Max.Xy))) continue;
            var plan2 = Footprints.Plan(ring);
            if (plan2.Count < 3) continue;
            holes.Add(new Hole(new ShapePrism([.. plan2.Select(q => new Vec3(q.X, q.Y, zt))], [], new Vec3(0, 0, z1 - zt), false, "mesh"),
                Math.Max(hi.X - lo.X, hi.Y - lo.Y), z1 - zt, (new Vec3(lo.X, lo.Y, zt), new Vec3(hi.X, hi.Y, z1)), Notch: true));
        }
        return (read.Prism, holes, null, taper);
    }

    /// <summary>
    /// A body that is no prism but stands (a column cut at its top by a sloping beam or roof): its one bottom face swept up
    /// to its highest point, when every vertex stands over that face's edges (its sides rise straight; a tapered column or
    /// one with a corbel is another shape), no face looks down but the bottom, and what looks up is one plane (the slope).
    /// A top of several planes (a ridge, a pointed cap, a notch or step for a beam's seat) is no slope a native column is
    /// cut by: the body stays a reference.
    /// </summary>
    static ShapePrism? StandingOutline(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.01) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        var bottoms = s.Faces.Where(f => f.Normal.Z < -0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z0) < tol)).ToList();
        if (bottoms.Count != 1 || bottoms[0].Holes.Length > 0) return null;
        if (s.Faces.Any(f => f != bottoms[0] && f.Normal.Z < -1e-3)) return null;
        var tops = s.Faces.Where(f => f.Normal.Z > 1e-3).ToList();
        if (tops.Count == 0) return null;
        var (n, o) = (tops[0].Normal, v[tops[0].Outer[0]]);
        if (tops.Any(f => f.Outer.Any(i => Math.Abs(Vec3.Dot(v[i] - o, n)) > tol))) return null;
        var outline = Footprints.Plan(Loop(bottoms[0].Outer));
        if (outline.Count < 3 || !v.All(p => OnOutline(outline, new Vec2(p.X, p.Y), tol))) return null;
        return new ShapePrism([.. outline.Select(q => new Vec3(q.X, q.Y, z0))], [], new Vec3(0, 0, z1 - z0), false, "mesh");
    }

    /// <summary>
    /// An upright prism read by its vertices, whatever its sides' triangles (decision 1145: a round pier's side, its facets split
    /// into slivers whose normals lean by rounding, so no side reads as a vertical face): one level face at its bottom and one at
    /// its top, the top's outline the bottom's, and every vertex standing on that outline in plan (a ledge, a notch, a taper or a
    /// bulge has corners off it).
    /// </summary>
    static ShapePrism? Upright(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.01) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        var bottoms = s.Faces.Where(f => f.Normal.Z < -0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z0) < tol)).ToList();
        var tops = s.Faces.Where(f => f.Normal.Z > 0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z1) < tol)).ToList();
        if (bottoms.Count != 1 || tops.Count != 1 || bottoms[0].Holes.Length > 0 || tops[0].Holes.Length > 0) return null;
        var outline = Footprints.Plan(Loop(bottoms[0].Outer));
        var top = Footprints.Plan(Loop(tops[0].Outer));
        if (outline.Count < 3 || top.Count < 3) return null;
        // The same outline at the top: its corners on the bottom's and the bottom's on its own (not a twisted or a tapered body).
        if (!top.All(p => OnOutline(outline, p, tol)) || !outline.All(p => OnOutline(top, p, tol))) return null;
        if (!v.All(p => OnOutline(outline, new Vec2(p.X, p.Y), tol))) return null;
        return new ShapePrism([.. outline.Select(q => new Vec3(q.X, q.Y, z0))], [], new Vec3(0, 0, z1 - z0), false, "mesh");
    }

    /// <summary>Whether a point lies on the polygon's edges, within <paramref name="tol"/>.</summary>
    static bool OnOutline(IReadOnlyList<Vec2> poly, Vec2 p, double tol)
    {
        for (var i = 0; i < poly.Count; i++)
        {
            Vec2 a = poly[i], b = poly[(i + 1) % poly.Count];
            var ab = b - a;
            var t = Math.Clamp(Vec2.Dot(p - a, ab) / Math.Max(1e-12, Vec2.Dot(ab, ab)), 0, 1);
            if ((a + ab * t - p).Length <= tol) return true;
        }
        return false;
    }

    /// <summary>
    /// A body that is no prism but lies flat (a slab with chamfered or sloping edges, a landing): its one top face, with its
    /// holes, swept down to its lowest point, when every vertex stands under that face in plan and only the top and the
    /// bottom are level.
    /// </summary>
    static ShapePrism? TopOutline(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.01) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        var tops = s.Faces.Where(f => f.Normal.Z > 0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z1) < tol)).ToList();
        if (tops.Count != 1) return null;
        // Level faces only at the top and the bottom: a step in between is another shape.
        if (s.Faces.Any(f => Math.Abs(f.Normal.Z) > 0.999 && Loop(f.Outer).All(p => p.Z > z0 + tol && p.Z < z1 - tol))) return null;
        var outline = Footprints.Plan(Loop(tops[0].Outer));
        if (outline.Count < 3 || !v.All(p => InPolygon(outline, new Vec2(p.X, p.Y), tol))) return null;
        var holes = tops[0].Holes.Select(h => (IReadOnlyList<Vec3>)[.. Footprints.Plan(Loop(h)).Select(q => new Vec3(q.X, q.Y, z0))]).ToList();
        return new ShapePrism([.. outline.Select(q => new Vec3(q.X, q.Y, z0))], holes, new Vec3(0, 0, z1 - z0), false, "mesh");
    }

    /// <summary>A loop's area in plan (Newell's normal's z).</summary>
    static double Area(IReadOnlyList<Vec3> loop) => Math.Abs(VecMath.NewellNormal(loop).Z);

    /// <summary>
    /// The parts' prisms as one: alone, as it is; vertical ones on the same outline one over the other (a slab's layers), from
    /// the lowest to the highest; vertical ones at the same heights side by side (a wall's layers), their outlines' hull when
    /// they tile it exactly. Null when they are none of these.
    /// </summary>
    static ShapePrism? Join(List<ShapePrism> ps)
    {
        if (ps.Count == 1) return ps[0];
        if (!ps.All(p => p.Vertical && p.Holes.Count == 0)) return null;
        const double tol = 2e-3;
        var plans = ps.Select(p => Footprints.Plan(p.Outer)).ToList();
        bool SameOutline(List<Vec2> a, List<Vec2> b) => a.Count == b.Count && a.All(x => b.Any(y => (x - y).Length < tol));
        var (z0, z1) = (ps.Min(p => p.BaseZ), ps.Max(p => p.TopZ));
        if (plans.Skip(1).All(pl => SameOutline(pl, plans[0])))
        {
            // Stacked: the heights one after the other, with no gap.
            var ranges = ps.Select(p => (p.BaseZ, p.TopZ)).OrderBy(r => r.BaseZ).ToList();
            for (var i = 1; i < ranges.Count; i++) if (Math.Abs(ranges[i].BaseZ - ranges[i - 1].TopZ) > tol) return null;
            return new ShapePrism([.. plans[0].Select(q => new Vec3(q.X, q.Y, z0))], [], new Vec3(0, 0, z1 - z0), false, "mesh");
        }
        if (ps.All(p => Math.Abs(p.BaseZ - z0) < tol && Math.Abs(p.TopZ - z1) < tol))
        {
            var hull = Polygon2.ConvexHull(plans.SelectMany(pl => pl));
            if (hull is not { Length: >= 3 }) return null;
            var outline = hull.Select(q => new Vec3(q.X, q.Y, z0)).ToList();
            if (Math.Abs(Area(outline) - ps.Sum(p => Area(p.Outer))) > Math.Max(1e-3, Area(outline) * 1e-3)) return null;
            return new ShapePrism(outline, [], new Vec3(0, 0, z1 - z0), false, "mesh");
        }
        return null;
    }

    /// <summary>Two openings' boxes over the same stretch of a wall: along their longer side they overlap by half the narrower; across it they lie within a metre.</summary>
    static bool SameStretch((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b)
    {
        var alongX = Math.Max(a.Max.X - a.Min.X, b.Max.X - b.Min.X) >= Math.Max(a.Max.Y - a.Min.Y, b.Max.Y - b.Min.Y);
        double Lo(Vec3 v) => alongX ? v.X : v.Y;
        double Across(Vec3 v) => alongX ? v.Y : v.X;
        var overlap = Math.Min(Lo(a.Max), Lo(b.Max)) - Math.Max(Lo(a.Min), Lo(b.Min));
        var gap = Math.Max(Across(a.Min), Across(b.Min)) - Math.Min(Across(a.Max), Across(b.Max));
        return overlap > 0.5 * Math.Min(Lo(a.Max) - Lo(a.Min), Lo(b.Max) - Lo(b.Min)) && gap < 1;
    }

    /// <summary>A layer's hole a piece stands in (a lintel's seat in the core): the piece's underside at its bottom, across it. No opening.</summary>
    static bool Pocket(Hole h, List<List<Vec3>> undersides) => undersides.Any(u =>
    {
        if (Math.Abs(u[0].Z - h.Box.Min.Z) > 2e-3) return false;
        var (lo, hi) = (new Vec2(u.Min(p => p.X), u.Min(p => p.Y)), new Vec2(u.Max(p => p.X), u.Max(p => p.Y)));
        return lo.X < h.Box.Max.X - 1e-3 && hi.X > h.Box.Min.X + 1e-3 && lo.Y < h.Box.Max.Y - 1e-3 && hi.Y > h.Box.Min.Y + 1e-3;
    });

    /// <summary>An opening's head lowered to the underside of a piece over it (a lintel), when one lies across it within its height.</summary>
    static Hole UnderPieces(Hole h, List<List<Vec3>> undersides)
    {
        var head = h.Box.Max.Z;
        foreach (var u in undersides)
        {
            var z = u[0].Z;
            if (z <= h.Box.Min.Z + 1e-3 || z >= head - 1e-3) continue;
            var (lo, hi) = (new Vec2(u.Min(p => p.X), u.Min(p => p.Y)), new Vec2(u.Max(p => p.X), u.Max(p => p.Y)));
            if (lo.X < h.Box.Max.X - 1e-3 && hi.X > h.Box.Min.X + 1e-3 && lo.Y < h.Box.Max.Y - 1e-3 && hi.Y > h.Box.Min.Y + 1e-3) head = z;
        }
        if (head >= h.Box.Max.Z - 1e-6) return h;
        var sill = h.Box.Min.Z;
        return new Hole(h.Prism with { Sweep = new Vec3(0, 0, head - sill) }, h.Width, head - sill, (h.Box.Min, new Vec3(h.Box.Max.X, h.Box.Max.Y, head)));
    }

    /// <summary>
    /// The layers' openings as one each: those over the same stretch whose heights overlap joined across the wall, from the
    /// highest sill to the lowest head among them (a plaster layer goes round a little higher than the core's lintel).
    /// </summary>
    static List<Hole> JoinHoles(List<Hole> holes)
    {
        var o = new List<Hole>();
        foreach (var h in holes)
        {
            // Heights that overlap by half the lower one at least: the same opening, not a lintel's pocket next to it.
            // Over the same stretch of the wall (their longer side), however far apart across it (a plaster layer each side of the core).
            var i = o.FindIndex(x => Math.Min(x.Box.Max.Z, h.Box.Max.Z) - Math.Max(x.Box.Min.Z, h.Box.Min.Z) > 0.5 * Math.Min(x.Height, h.Height) && SameStretch(x.Box, h.Box));
            if (i < 0) { o.Add(h); continue; }
            var x = o[i];
            var hull = Polygon2.ConvexHull(Footprints.Plan(x.Prism.Outer).Concat(Footprints.Plan(h.Prism.Outer)));
            if (hull is not { Length: >= 3 }) continue;
            var (sill, head) = (Math.Max(x.Box.Min.Z, h.Box.Min.Z), Math.Min(x.Box.Max.Z, h.Box.Max.Z));
            var box = (new Vec3(Math.Min(x.Box.Min.X, h.Box.Min.X), Math.Min(x.Box.Min.Y, h.Box.Min.Y), sill), new Vec3(Math.Max(x.Box.Max.X, h.Box.Max.X), Math.Max(x.Box.Max.Y, h.Box.Max.Y), head));
            o[i] = new Hole(new ShapePrism([.. hull.Select(q => new Vec3(q.X, q.Y, sill))], [], new Vec3(0, 0, head - sill), false, "mesh"), Math.Min(x.Width, h.Width), head - sill, box);
        }
        return o;
    }

    /// <summary>
    /// A vertical wall's envelope and its openings: the top cap (one face, the highest) swept down to the lowest plane,
    /// when every vertex stands inside it; the openings from the horizontal faces strictly between: a head (facing down)
    /// over a sill (facing up, under it, along the same stretch) or over the bottom, as wide as the head, across the wall.
    /// </summary>
    static (ShapePrism Prism, List<Hole> Holes)? Envelope(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.1) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        var tops = s.Faces.Where(f => f.Normal.Z > 0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z1) < tol)).ToList();
        if (tops.Count != 1 || tops[0].Holes.Length > 0) return null;
        var cap = Footprints.Plan(Loop(tops[0].Outer));
        if (cap.Count < 3) return null;
        // Every vertex inside the cap in plan: nothing sticks out of the envelope.
        if (!v.All(p => InPolygon(cap, new Vec2(p.X, p.Y), tol))) return null;
        var prism = new ShapePrism([.. cap.Select(p => new Vec3(p.X, p.Y, z0))], [], new Vec3(0, 0, z1 - z0), false, "mesh");
        var holes = new List<Hole>();
        var inner = s.Faces.Where(f => Math.Abs(f.Normal.Z) > 0.999 && Loop(f.Outer).All(p => p.Z > z0 + tol && p.Z < z1 - tol)).ToList();
        foreach (var head in inner.Where(f => f.Normal.Z < 0))
        {
            var hp = Loop(head.Outer);
            var zh = hp[0].Z;
            var (lo, hi) = (new Vec2(hp.Min(p => p.X), hp.Min(p => p.Y)), new Vec2(hp.Max(p => p.X), hp.Max(p => p.Y)));
            // The sill under it over the same stretch, else the floor.
            var sill = inner.Where(f => f.Normal.Z > 0).Select(f => Loop(f.Outer)).Where(sp => sp[0].Z < zh - tol && Overlap(sp, lo, hi)).Select(sp => sp[0].Z).DefaultIfEmpty(z0).Max();
            var outline = Loop(head.Outer).Select(p => new Vec3(p.X, p.Y, sill)).ToList();
            var width = Math.Max(hi.X - lo.X, hi.Y - lo.Y);
            holes.Add(new Hole(new ShapePrism(outline, [], new Vec3(0, 0, zh - sill), false, "mesh"), width, zh - sill, (new Vec3(lo.X, lo.Y, sill), new Vec3(hi.X, hi.Y, zh))));
        }
        return (prism, holes);
    }

    /// <summary>
    /// A wall's layer whose top steps or is notched (decision 1146): its sides upright and its tops level, one bottom face (its
    /// footprint, which its tops tile in plan), its openings as <see cref="Envelope"/> reads them (a head over a sill or the
    /// floor). Along the footprint's axis its top is, over each stretch, the highest top there (<c>Top</c>: world points, a step
    /// two points at one place; the native wall's own <c>topProfile</c>). A top lower than that over a stretch beside a higher one
    /// (a ledge or a beam seat on one face, open at the top and maybe at an end) is a recess from it up to that top
    /// (<see cref="Hole.Notch"/>). An end whose upper part runs on past its foot (decision 1182): the wall is its tops' outline, the
    /// footprint inside it, and the stretch where the foot is missing an opening from the floor up to the head over it. Null for any
    /// other body.
    /// </summary>
    static (ShapePrism Prism, List<Hole> Holes, List<Vec3>? Top)? Stepped(Solid s)
    {
        const double tol = 2e-3;
        var v = s.Vertices;
        var (z0, z1) = (v.Min(p => p.Z), v.Max(p => p.Z));
        if (z1 - z0 < 0.1) return null;
        List<Vec3> Loop(int[] idx) => [.. idx.Select(i => v[i])];
        // Upright sides and level tops only (a slanted face, a tapered or sloped wall, is another shape).
        if (s.Faces.Any(f => Math.Abs(f.Normal.Z) > 1e-3 && Math.Abs(f.Normal.Z) < 0.999)) return null;
        var bottoms = s.Faces.Where(f => f.Normal.Z < -0.999 && Loop(f.Outer).All(p => Math.Abs(p.Z - z0) < tol)).ToList();
        if (bottoms.Count != 1 || bottoms[0].Holes.Length > 0) return null;
        var foot = Footprints.Plan(Loop(bottoms[0].Outer));
        if (foot.Count < 3) return null;
        var level = s.Faces.Where(f => Math.Abs(f.Normal.Z) > 0.999 && f != bottoms[0]).ToList();
        if (level.Any(f => f.Holes.Length > 0)) return null;
        // The openings: each head over the highest face looking up under it along the same stretch (its sill), else the floor.
        var ups = level.Where(f => f.Normal.Z > 0).ToList();
        var sills = new HashSet<Face>();
        var holes = new List<Hole>();
        foreach (var head in level.Where(f => f.Normal.Z < 0))
        {
            var hp = Loop(head.Outer);
            var zh = hp[0].Z;
            var (lo, hi) = (new Vec2(hp.Min(p => p.X), hp.Min(p => p.Y)), new Vec2(hp.Max(p => p.X), hp.Max(p => p.Y)));
            var sill = ups.Where(f => Loop(f.Outer) is var sp && sp[0].Z < zh - tol && Overlap(sp, lo, hi)).MaxBy(f => v[f.Outer[0]].Z);
            if (sill != null) sills.Add(sill);
            var zs = sill != null ? v[sill.Outer[0]].Z : z0;
            var outline = hp.Select(p => new Vec3(p.X, p.Y, zs)).ToList();
            holes.Add(new Hole(new ShapePrism(outline, [], new Vec3(0, 0, zh - zs), false, "mesh"), Math.Max(hi.X - lo.X, hi.Y - lo.Y), zh - zs, (new Vec3(lo.X, lo.Y, zs), new Vec3(hi.X, hi.Y, zh))));
        }
        // The tops: every other face looking up, open above; together they cover the footprint once.
        var tops = ups.Where(f => !sills.Contains(f)).Select(f => (Z: v[f.Outer[0]].Z, Ring: Footprints.Plan(Loop(f.Outer)))).ToList();
        if (tops.Count < 2) return null;
        // An end whose upper part runs on past its foot (decision 1182, as the envelope reads a plumb wall's): the wall is its tops'
        // outline, and where the foot is missing a head over the floor, an opening from the floor up to it, as any other.
        var plan = foot;
        if (!v.All(p => InPolygon(plan, new Vec2(p.X, p.Y), tol)))
        {
            if (Outline([.. tops.Select(t => t.Ring)]) is not { Count: >= 3 } outline || !foot.All(p => InPolygon(outline, p, tol))) return null;
            plan = outline;
        }
        if (!v.All(p => InPolygon(plan, new Vec2(p.X, p.Y), tol))) return null;
        if (Footprints.Axis(plan) is not { } fa || (fa.End - fa.Start).Length < 1e-3) return null;
        var area = Math.Abs(Polygon2.SignedArea(plan));
        if (Math.Abs(tops.Sum(t => Math.Abs(Polygon2.SignedArea(t.Ring))) - area) > 1e-3 * area) return null;
        // Along the footprint's axis: the stretches between the tops' ends, each as high as the highest top over it.
        var (o, d) = (fa.Start, (fa.End - fa.Start).Normalized());
        double U(Vec2 p) => Vec2.Dot(p - o, d);
        var spans = tops.Select(t => (t.Z, t.Ring, U0: t.Ring.Min(U), U1: t.Ring.Max(U))).ToList();
        var ends = new List<double>();
        foreach (var c in spans.SelectMany(t => new[] { t.U0, t.U1 }).Order()) if (ends.Count == 0 || c - ends[^1] > tol) ends.Add(c);
        var stretches = new List<(double A, double B, double H)>();
        for (var i = 0; i + 1 < ends.Count; i++)
        {
            var (a, b) = (ends[i], ends[i + 1]);
            var over = spans.Where(t => t.U0 < b - tol && t.U1 > a + tol).ToList();
            if (over.Count == 0) return null;
            var h = over.Max(t => t.Z);
            if (stretches.Count > 0 && Math.Abs(stretches[^1].H - h) < tol) stretches[^1] = (stretches[^1].A, b, stretches[^1].H);
            else stretches.Add((a, b, h));
        }
        // A top lower than its stretch's, beside a higher one: a recess open at the top, from it up to the stretch's top.
        foreach (var t in spans)
            foreach (var st in stretches)
            {
                if (t.U1 <= st.A + tol || t.U0 >= st.B - tol || st.H - t.Z <= tol) continue;
                var ring = Polygon2.ClipHalf(Polygon2.ClipHalf(t.Ring, p => U(p) - st.A), p => st.B - U(p));
                if (ring.Count < 3 || Math.Abs(Polygon2.SignedArea(ring)) < 1e-6) continue;
                var (lo, hi) = (new Vec2(ring.Min(p => p.X), ring.Min(p => p.Y)), new Vec2(ring.Max(p => p.X), ring.Max(p => p.Y)));
                holes.Add(new Hole(new ShapePrism([.. ring.Select(q => new Vec3(q.X, q.Y, t.Z))], [], new Vec3(0, 0, st.H - t.Z), false, "mesh"),
                    Math.Min(st.B, t.U1) - Math.Max(st.A, t.U0), st.H - t.Z, (new Vec3(lo.X, lo.Y, t.Z), new Vec3(hi.X, hi.Y, st.H)), Notch: true));
            }
        // One height all along (a ledge the whole length): no profile, the wall as high as its highest top.
        List<Vec3>? top = stretches.Count < 2 ? null
            : [.. stretches.SelectMany(st => new[] { new Vec3((o + d * st.A).X, (o + d * st.A).Y, st.H), new Vec3((o + d * st.B).X, (o + d * st.B).Y, st.H) })];
        if (top == null && holes.Count == 0) return null;
        return (new ShapePrism([.. plan.Select(q => new Vec3(q.X, q.Y, z0))], [], new Vec3(0, 0, z1 - z0), false, "mesh"), holes, top);
    }

    /// <summary>
    /// The one outline in plan of polygons that tile a region without overlapping (a wall's tops): their edges, each split where
    /// another's corner lies on it, those two polygons share cancelled, the rest chained. Null when they do not make one ring.
    /// </summary>
    static List<Vec2>? Outline(IReadOnlyList<List<Vec2>> rings)
    {
        static (long, long) K(Vec2 p) => ((long)Math.Round(p.X * 1e4), (long)Math.Round(p.Y * 1e4));
        var corners = new Dictionary<(long, long), Vec2>();
        foreach (var r in rings) foreach (var p in r) corners.TryAdd(K(p), p);
        var points = corners.Values.ToList();
        var edges = new List<(Vec2 A, Vec2 B)>();
        foreach (var raw in rings)
        {
            var r = Polygon2.SignedArea(raw) < 0 ? Enumerable.Reverse(raw).ToList() : raw;
            for (var i = 0; i < r.Count; i++)
            {
                var (u, w) = (r[i], r[(i + 1) % r.Count]);
                var d = w - u;
                var len2 = Vec2.Dot(d, d);
                if (len2 < 1e-12) continue;
                var on = points.Select(p => (T: Vec2.Dot(p - u, d) / len2, P: p))
                    .Where(x => x.T > 1e-9 && x.T < 1 - 1e-9 && Math.Abs(Vec2.Cross(d, x.P - u)) / Math.Sqrt(len2) <= 1e-5).OrderBy(x => x.T).ToList();
                var at = u;
                foreach (var (_, p) in on) { edges.Add((at, p)); at = p; }
                edges.Add((at, w));
            }
        }
        // A shared stretch runs once each way: both go.
        var count = new Dictionary<((long, long), (long, long)), int>();
        foreach (var (a, b) in edges) count[(K(a), K(b))] = count.GetValueOrDefault((K(a), K(b))) + 1;
        var left = edges.Where(e => K(e.A) != K(e.B) && !count.ContainsKey((K(e.B), K(e.A)))).ToList();
        if (left.Count < 3) return null;
        var next = new Dictionary<(long, long), (Vec2 A, Vec2 B)>();
        foreach (var e in left) if (!next.TryAdd(K(e.A), e)) return null;
        var ring = new List<Vec2>();
        var cur = left[0];
        for (var i = 0; i < left.Count; i++)
        {
            ring.Add(cur.A);
            if (!next.TryGetValue(K(cur.B), out cur)) return null;
            if (K(cur.A) == K(left[0].A)) return i == left.Count - 1 ? Footprints.Clean(ring) : null;
        }
        return null;
    }

    static bool Overlap(List<Vec3> f, Vec2 lo, Vec2 hi)
    {
        var (a, b) = (new Vec2(f.Min(p => p.X), f.Min(p => p.Y)), new Vec2(f.Max(p => p.X), f.Max(p => p.Y)));
        return a.X < hi.X - 1e-3 && b.X > lo.X + 1e-3 && a.Y < hi.Y - 1e-3 && b.Y > lo.Y + 1e-3;
    }

    /// <summary>Inside a polygon or on its edge (within <paramref name="tol"/>).</summary>
    static bool InPolygon(IReadOnlyList<Vec2> poly, Vec2 p, double tol) => Polygon2.Contains(poly, p, tol);

    /// <summary>
    /// What an entity is related by (its storey, group, type…), to relate it again: the model's index of it, in creation order as
    /// before, not every relationship sorted and searched for each element (docs/plan-performance.md, S1.5).
    /// </summary>
    static List<(string Class, string Relating)> Related(IModelView m, string id) =>
        [.. m.RelatedBy(id).Select(x => (x.Class, x.Relating))];
}
