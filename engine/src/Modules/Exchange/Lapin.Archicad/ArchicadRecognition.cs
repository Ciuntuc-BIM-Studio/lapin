using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Archicad;

/// <summary>
/// A receive's references made native from Archicad's own parameters (docs/plan-archicad.md §3, "Fidelity"): each wall, slab,
/// column, beam, door or window and zone built as the foreign element its details describe (<see cref="ArchicadForeign"/>), offered
/// to the product's recognisers (<see cref="IIfcRecognizer"/>: architecture's walls, slabs, openings and rooms; structure's columns
/// and beams), and measured against Archicad's body for it by the fidelity gate (<see cref="RecognitionFidelity"/>, enforced): what
/// differs by more than 1 mm or 0.5 % comes back the reference it was. A door or window is native only where its native body (the
/// configurator's) is Archicad's; else its wall is made with the opening bare and the door or window stands in it as its reference.
/// A column or beam of a profile or several segments is read from its body instead (<see cref="MeshRecognition"/>, its own section).
/// Recognised elements keep their GlobalIds, properties, classifications and <c>archicad</c> attribute.
/// </summary>
public static class ArchicadRecognition
{
    /// <summary>A wall's cut priority (architecture: walls 50): a recognised slab's and column's, so neither cuts what Archicad did not.</summary>
    const int WallCutPriority = 50;

    /// <summary>
    /// A recognised slab's cut priority when its top skin's building material ranks under every wall's (Archicad's intersection
    /// priorities, <c>connPriority</c>): the walls standing in it cut it, as Archicad's bodies show (measured on Casa Verde,
    /// decision 955: partitions of Brick − Structural, 720, standing 0.1 m into a slab whose top skin is Internal Cladding, 200).
    /// </summary>
    const int UnderWallsCutPriority = 40;

    public const string Differs = "differs from Archicad's body by more than 1 mm or 0.5 %";
    /// <summary>The Archicad types whose bodies Archicad intersects with each other by priority: their references cut as they stand (decision 1008).</summary>
    static readonly HashSet<string> CutsByBody = ["Wall", "Slab", "Column", "Beam", "Roof", "Shell", "ColumnSegment", "BeamSegment"];

    public const string FillDiffers = "a door or window Lapin's configurator does not make as Archicad's body is (its opening native, it a reference in it)";
    public const string NoModule = "no module of this product makes it";
    /// <summary>Structure's beam attribute (Beams.ThroughColumnsKey): the beam does not stop at the faces of the columns on its axis.</summary>
    const string ThroughColumnsKey = "throughColumns";

    public const string NotOffered = "a type Lapin does not make natively yet";

    /// <summary>
    /// The types offered natively, in the order they are offered: slabs first (so a wall is measured with the slabs about it
    /// native), then walls with their doors and windows, columns, beams, zones, roofs (A4).
    /// </summary>
    public static readonly string[] Offered = ["Slab", "Wall", "Column", "Beam", "Zone", "Roof", "Object", "Lamp", "CurtainWall", "Stair", "Railing", "Morph"];

    /// <summary>
    /// Why a stair stays a reference (A4, measured on the demo model's stair: 45 bodies, 715 faces): Lapin's stair configurator
    /// makes its own treads, risers and stringers, not Archicad's (its tread and riser thicknesses, nosings, offsets and
    /// structures), so no native stair would be within the gate; it comes as Archicad's body, as a door's leaf does.
    /// </summary>
    public const string StairKept = "a stair: Lapin's stair configurator does not make Archicad's treads, risers and structures as its body has them";

    /// <summary>Why a railing stays a reference where no module makes it (A4; a straight one is offered since decision 982).</summary>
    public const string RailingKept = "a railing: Archicad's posts, rails, balusters and panels are not read into Lapin's railings yet";

    /// <summary>Why a curtain wall stays a reference (A4): its frames' profiles and its panels are not read into Lapin's curtain walls yet.</summary>
    public const string CurtainWallKept = "a curtain wall: Archicad's frames and panels are not read into Lapin's curtain walls yet";

    static string KeptWhy(string type) => type switch
    {
        "Stair" => StairKept, "Railing" => RailingKept, "CurtainWall" => CurtainWallKept, _ => $"{NotOffered}: {Label(type)}",
    };

    sealed record Saved(Entity E, List<(string Class, string Relating)> By);

    static List<(string Class, string Relating)> Related(IModelView m, string id) =>
        [.. m.Relations.Where(x => x.Related.Contains(id)).Select(x => (x.Class, x.Relating))];

    public static ArchicadRecognitionReport Run(IEdit edit, IServices services, ArchicadModel a, IReadOnlyList<(string Id, ArchicadElement El)> offered,
        ArchicadStoreys storeys, Vec3 shift, FidelityOptions? fidelity = null)
    {
        var gate = fidelity ?? FidelityOptions.Default;
        var m = edit.Model;
        var recognizers = services.All<IIfcRecognizer>();
        var kept = new Dictionary<string, int>();
        void Keep(string why, int n = 1) => kept[why] = kept.GetValueOrDefault(why) + n;
        // Archicad's bodies are each wall's whole section cut square where it meets another: joins found end every layer so (decision 955).
        var ctx = new RecognitionContext(services) { GateEnforced = gate.Enforcing, JoinsAsBodies = true };
        var elOf = offered.GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().El);
        var meta = new Dictionary<string, (JsonNode? Meta, JsonNode? Props, JsonNode? Source, JsonNode? Classes)>();
        void Remember(Entity e) => meta[e.Id] = (e.Attrs[ArchicadReceive.Key]?.DeepClone(), e.Attrs["properties"]?.DeepClone(), e.Attrs["source"]?.DeepClone(), e.Attrs[Classifications.Key]?.DeepClone());
        void Stamp(string id, string how, string? why = null)
        {
            if (m.Get(id) is not { } e || e.Attrs[ArchicadReceive.Key] is not JsonObject mt) return;
            var attrs = e.CloneAttrs();
            var next = (JsonObject)mt.DeepClone();
            next["recognition"] = how;
            next["why"] = why;
            attrs[ArchicadReceive.Key] = next;
            // A reference of what Archicad intersects (walls, slabs, columns, beams, roofs, shells) cuts the native elements it overlaps
            // as its body stands (decision 1008): Archicad's bodies never overlap, so what one shares with a native element is what
            // Archicad took off it (a footing under a wall's insulation, a slab over its brick, each skin by its material's priority).
            if (how == "reference" && CutsByBody.Contains((string?)mt["type"] ?? "") && StoredBodies.Has(e))
            {
                attrs[StoredBodies.CutsKey] = true;
                CutOrder.MarkBodiesCut(edit);
            }
            else attrs.Remove(StoredBodies.CutsKey);
            edit.Replace(e.With(attrs: attrs));
        }
        double LevelOf(string storeyId) => m.Get(storeyId)?.Num("elevation") ?? 0;

        var gated = new List<(string Id, string Cls, List<MeshBuilder> Body, List<Saved> Saved)>();
        // The lowest intersection priority of the walls' building materials: a slab whose top skin ranks under it is cut by them.
        var wallPriorities = offered.Where(x => x.El.Type == "Wall").SelectMany(x => ArchicadForeign.SkinPriorities(a, x.El.Details)).ToList();
        // A column standing in a wall ranks with the walls, as Archicad merges them; elsewhere with columns, over the beams Archicad
        // cuts at it (decision 1010). Set when it is made, before the gate measures what stands about it.
        var wallBoxes = offered.Where(x => x.El.Type == "Wall").Select(x => Bounds(ArchicadRead.Meshes(x.El.Bodies, shift))).OfType<(Vec3 Min, Vec3 Max)>().ToList();
        bool InWall(ArchicadElement el) => Bounds(ArchicadRead.Meshes(el.Bodies, shift)) is { } cb && wallBoxes.Any(w => Meets(w, cb));
        void RankColumn(string id, ArchicadElement el)
        {
            if (m.Get(id) is not { Class: IfcClass.Column } column || StoredBodies.Has(column) || column.Attrs["cutPriority"] != null || !InWall(el)) return;
            var ca = column.CloneAttrs();
            ca["cutPriority"] = WallCutPriority;
            edit.Replace(column.With(attrs: ca));
        }
        int? lowestWall = wallPriorities.Count > 0 ? wallPriorities.Min() : null;
        var fromBodies = new List<string>();
        // The doors' and windows' own checks (decision 970, AC1), said in the report beside the gated elements'.
        var fillChecks = new List<FidelityCheck>();
        var count = 0;

        // One element offered: its reference (and its fills' references) taken away, the foreign element offered, the result kept to gate.
        string? Offer(ForeignElement fe, string refId, IReadOnlyList<string> fillIds, ArchicadElement el)
        {
            var saved = new[] { refId }.Concat(fillIds).Select(m.Get).OfType<Entity>().Select(x => new Saved(x, Related(m, x.Id))).ToList();
            foreach (var s in saved) { Remember(s.E); edit.Remove(s.E.Id); }
            string? made = null;
            var before = ctx.Skipped.ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var r in recognizers.Where(r => r.Takes(fe.IfcClass)))
            {
                try { made = r.Recognize(edit, fe, ctx); }
                catch (CommandException ex) { ctx.Skip(ex.Message); made = null; }
                if (made != null) break;
            }
            if (made == null)
            {
                foreach (var s in saved) Restore(edit, s);
                var why = ctx.Skipped.Where(kv => kv.Value > before.GetValueOrDefault(kv.Key)).Select(kv => kv.Key).FirstOrDefault() ?? NoModule;
                Keep(why);
                Stamp(refId, "reference", why);
                return null;
            }
            // Made: what Archicad said of it kept, its group as it was.
            foreach (var s in saved)
                if (m.Get(s.E.Id) is { } now)
                    foreach (var (c, rel) in s.By) if (c != IfcClass.RelContainedInSpatialStructure && m.Get(rel) != null) edit.RelateAll(c, rel, [s.E.Id]);
            // A beam runs as Archicad's body does: through the columns it meets (Archicad's 3D shows where it ends, not Lapin's join).
            if (fe.IfcClass == IfcClass.Beam && m.Get(made) is { } beam)
            {
                var ba = beam.CloneAttrs();
                ba[ThroughColumnsKey] = true;
                edit.Replace(beam.With(attrs: ba));
            }
            if (gate.On) gated.Add((made, fe.IfcClass, ArchicadRead.Meshes(el.Bodies, shift), saved));
            return made;
        }

        string StoreyOf(string id) => Spatial.StoreyOf(m, id)?.Id ?? "";

        // Slabs first (so a wall is measured with the slabs about it native), then walls with their doors and windows, columns, beams, zones.
        var order = Offered;
        var offeredCount = 0;
        foreach (var type in order)
            foreach (var (id, el) in offered.Where(x => x.El.Type == type).ToList())
            {
                if (m.Get(id) is not { } refEntity || !StoredBodies.Has(refEntity) && el.Type != "Zone") continue;
                offeredCount++;
                var storeyId = StoreyOf(id);
                var level = LevelOf(storeyId);
                (ForeignElement? fe, string? why) built;
                var fillIds = new List<string>();
                switch (type)
                {
                    case "Wall":
                        var fills = new List<(ArchicadElement, string)>();
                        foreach (var f in offered.Where(x => ArchicadReceive.IsFill(x.El) && ArchicadReceive.HostOf(x.El) == el.Guid && m.Get(x.Id) != null))
                        {
                            fills.Add((f.El, f.Id));
                            fillIds.Add(f.Id);
                        }
                        // The wall's story, not where its fills were put: Archicad places a wall on its home story.
                        built = ArchicadForeign.Wall(a, el, id, storeyId, (a.Story(el.Floor)?.Level ?? level - shift.Z), fills, shift);
                        break;
                    case "Slab": built = ArchicadForeign.Slab(a, el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                    case "Column":
                        built = ArchicadForeign.Column(a, el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift);
                        if (built.fe == null && !ArchicadForeign.Basic(el.Details)) { fromBodies.Add(id); continue; }
                        break;
                    case "Beam":
                        built = ArchicadForeign.Beam(a, el, id, storeyId, shift);
                        if (built.fe == null && !ArchicadForeign.Basic(el.Details)) { fromBodies.Add(id); continue; }
                        break;
                    case "Roof": built = ArchicadForeign.Roof(a, el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                    // An object (AC2, decision 975): a piece of the product's furniture of a model made from its body, where a module makes one.
                    case "Object": built = ArchicadForeign.Object(a, el, id, storeyId, shift); break;
                    // A lamp is a library part as an object is (AC6): furniture of a model of its body, exported as Archicad's class.
                    case "Lamp": built = ArchicadForeign.Object(a, el, id, storeyId, shift); break;
                    // A curtain wall (AC3, decision 979): Lapin's of its grid, frames and panels.
                    case "CurtainWall": built = ArchicadForeign.CurtainWall(a, el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                    // A stair (AC3, decision 981): Lapin's straight concrete stair, clad as Archicad's.
                    case "Stair": built = ArchicadForeign.Stair(el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                    // A railing (AC3, decision 982): Lapin's built of its rails, posts and balusters.
                    case "Railing": built = ArchicadForeign.Railing(el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                    // A morph (AC2, decision 985): a Studio solid of the user's own, a plain box Studio's box.
                    case "Morph": built = ArchicadForeign.Morph(a, el, id, storeyId, shift); break;
                    default: built = ArchicadForeign.Zone(el, id, storeyId, a.Story(el.Floor)?.Level ?? level - shift.Z, shift); break;
                }
                if (built.fe is not { } fe)
                {
                    Keep(built.why!);
                    Stamp(id, "reference", built.why);
                    foreach (var f in fillIds) { Keep("in a wall that stays a reference"); Stamp(f, "reference", "in a wall that stays a reference"); }
                    continue;
                }
                var made = Offer(fe, id, fillIds, el);
                // A slab ranks as Archicad's intersection priorities rank it, before the gate measures the walls standing in it.
                if (made != null && type == "Slab" && m.Get(made) is { } slab)
                {
                    var top = ArchicadForeign.SkinPriorities(a, el.Details) is { Count: > 0 } sp ? sp[0] : (int?)null;
                    var sa = slab.CloneAttrs();
                    sa["cutPriority"] = top < lowestWall ? UnderWallsCutPriority : WallCutPriority;
                    edit.Replace(slab.With(attrs: sa));
                }
                if (made != null && type == "Column") RankColumn(made, el);
                if (made == null)
                {
                    foreach (var f in fillIds) { Keep("in a wall that stays a reference"); Stamp(f, "reference", "in a wall that stays a reference"); }
                    continue;
                }
                if (type != "Wall" || fillIds.Count == 0) continue;
                // Its doors and windows, each measured against Archicad's body for it: one that differs makes the wall again with its opening bare.
                var failed = new HashSet<string>();
                var fits = fe.Openings.Where(op => op.Fill?.Fit != null).ToDictionary(op => op.Fill!.GlobalId, op => op.Fill!.Fit!);
                foreach (var fid in fillIds)
                {
                    if (m.Get(fid) is not { } native || StoredBodies.Has(native) || !elOf.TryGetValue(fid, out var fx)) { failed.Add(fid); continue; }
                    var nativeGeometry = RecognitionFidelity.NativeGeometry(native, m, services);
                    // Read from its body (decision 970, AC1): measured part by part, its volume said (the user's choice (b)).
                    var check = fits.TryGetValue(fid, out var fit) && fit.Roles.Count == fx.Bodies.Count
                        ? RecognitionFidelity.CheckParts(fid, native.Class, native.Class, native.Name,
                            [.. fx.Bodies.Select((b, i) => (fit.Roles[i], ArchicadRead.Meshes([b], shift).FirstOrDefault() ?? new MeshBuilder()))], nativeGeometry, gate, source: "archicad")
                        : RecognitionFidelity.Check(fid, native.Class, native.Class, native.Name, ArchicadRead.Meshes(fx.Bodies, shift),
                            RecognitionFidelity.Meshes(nativeGeometry), gate, source: "archicad", shape: services.Get<ISolidBooleans>());
                    fillChecks.Add(check);
                    if (!(check.Measured && check.Pass)) failed.Add(fid);
                }
                if (failed.Count == 0) { count += fillIds.Count; continue; }
                // The wall taken back, made again with those openings bare, their doors and windows the references they were.
                var last = gated[^1];
                gated.RemoveAt(gated.Count - 1);
                edit.Remove(made);
                foreach (var fid in fillIds) if (m.Get(fid) != null) edit.Remove(fid);
                foreach (var s in last.Saved) Restore(edit, s);
                var bare = fe with { Openings = [.. fe.Openings.Select(op => op.Fill != null && failed.Contains(op.Fill.GlobalId) ? op with { Fill = null } : op)] };
                var keepFills = fillIds.Where(f => !failed.Contains(f)).ToList();
                var again = Offer(bare, id, keepFills, el);
                foreach (var f in failed)
                {
                    Keep(FillDiffers);
                    Stamp(f, "reference", FillDiffers);
                    // The door or window stands in its native opening: the opening is the wall's, the reference its fill.
                    if (again != null && m.Get(f) is { } fillRef && m.RelatedOf(again, IfcClass.RelVoidsElement).FirstOrDefault(o => o.Id == ArchicadForeign.Derived(f, "opening")) is { } opening)
                        Tag(edit, opening.Id, (JsonObject?)meta.GetValueOrDefault(f).Meta);
                }
                if (again == null) foreach (var f in keepFills) { Keep("in a wall that stays a reference"); Stamp(f, "reference", "in a wall that stays a reference"); }
                else count += keepFills.Count;
            }
        // What is left: each offered element Lapin makes no native element of, said by its type.
        foreach (var (id, el) in offered)
            if (!order.Contains(el.Type) && !ArchicadReceive.IsFill(el)) { Keep(KeptWhy(el.Type)); Stamp(id, "reference", KeptWhy(el.Type)); }
            else if (ArchicadReceive.IsFill(el) && m.Get(id) is { } fr && StoredBodies.Has(fr) && (fr.Attrs[ArchicadReceive.Key] as JsonObject)?["recognition"] == null)
            { Keep("a door or window without its host wall"); Stamp(id, "reference", "a door or window without its host wall"); }

        foreach (var r in recognizers) r.Finish(edit, ctx);

        // Archicad's building materials' intersection priorities (0–999) as the cut order's materials (0–100), and cutting by layers
        // (decision 1036): where a wall meets a floor, each skin and each layer cut as Archicad cuts them, before the gate measures.
        if (a.MaterialPriorities.Count > 0)
        {
            var byName = m.OfClass(IfcClass.Material).GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var table = new Dictionary<string, double>();
            foreach (var (guid, priority) in a.MaterialPriorities)
                if (a.BuildingMaterials.TryGetValue(guid, out var name) && byName.TryGetValue(name, out var mid)) table[mid] = Math.Round(Math.Clamp(priority, 0, 999) / 10.0);
            if (table.Count > 0) CutOrder.SetLayers(edit, true, table);
        }

        FidelityReport? report = null;
        // Columns and beams of a profile or several segments: their own sections, read from Archicad's body, before the gate (decision
        // 1010): read after it, one that had cut a wall as a reference's body stood native, cut by its rank, and the wall measured whole
        // no longer was.
        if (fromBodies.Count > 0)
        {
            foreach (var id in fromBodies) if (m.Get(id) is { } e) Remember(e);
            var r = MeshRecognition.Recognize(edit, services, fromBodies, gate, outlineSections: true);
            foreach (var (why, n) in r.Skipped) Keep($"{why} (read from its body)", n);
            if (r.Fidelity?.Checks.Count(c => c.Reverted) is > 0 and var rv) Keep($"{Differs} (read from its body)", rv);
            report = report == null ? r.Fidelity : report.Then(r.Fidelity);
            foreach (var id in fromBodies) if (m.Get(id) is { } e && StoredBodies.Has(e)) Stamp(id, "reference", "its section read from its body is no section Lapin has");
            foreach (var id in fromBodies) if (elOf.TryGetValue(id, out var fe)) RankColumn(id, fe);
        }

        // The gate: each native element measured against Archicad's body, joins settled, what differs taken back under "enforce".
        if (gated.Count > 0)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var checks = new FidelityCheck[gated.Count];
            var cutters = services.Get<ICutters>();
            var booleans = services.Get<ISolidBooleans>();
            // Measured by rank, the higher first (decision 1008): what cuts an element is settled before it is measured, so a slab or a
            // roof that stays a reference cuts the walls under it as Archicad's body does. A slab's rank is Archicad's (its top skin
            // against the walls'); here what may cut walls goes first whatever its own priority: roofs, slabs, beams and columns.
            var ranks = Enumerable.Range(0, gated.Count).GroupBy(i => gated[i].Cls is "IfcWall" or "IfcWallStandardCase" or "IfcCurtainWall" ? 0 : 1)
                .OrderByDescending(g => g.Key).Select(g => g.ToList()).ToList();
            FidelityCheck Measure(int gi)
            {
                var (id, cls, body, _) = gated[gi];
                if (m.Get(id) is not { } native) { return new(id, cls, "", null, false, true, null, null, null, null, "absorbed into another element", null, "archicad"); }
                var nativeMeshes = RecognitionFidelity.Meshes(RecognitionFidelity.NativeGeometry(native, m, services));
                // A curved wall, a round column: Archicad's facets and Lapin's chords are two facetings of one arc (decision 955).
                var facet = RecognitionFidelity.Facet(native, m, services, body, nativeMeshes);
                // A curtain wall by its parts (decision 979): its members meet as Archicad's or Lapin's own do, not compared.
                if (cls == "IfcCurtainWall" && Args.TryPoint(native.Attrs["start"]) is { } cs && Args.TryPoint(native.Attrs["end"]) is { } ce && (ce - cs).Length > 1e-6)
                    return RecognitionFidelity.CheckCurtain(id, cls, native.Class, native.Name, body, RecognitionFidelity.NativeGeometry(native, m, services), (ce - cs).Normalized(), gate, source: "archicad");
                else if (cls == IfcClass.Stair && Json.Number(native.Attrs["rotation"]) is { } rot)
                    return RecognitionFidelity.CheckStair(id, cls, native.Class, native.Name, body, RecognitionFidelity.NativeGeometry(native, m, services),
                        new Vec2(Math.Cos(rot * Math.PI / 180), Math.Sin(rot * Math.PI / 180)), gate, source: "archicad");
                // A morph turned about an axis (decisions 987, 990): measured in its axis's frame, its facets and Lapin's chords one turn.
                else if (native.Str("operation") == "revolve" && RecognitionFidelity.RevolutionOf(body) is { } rev)
                    return RecognitionFidelity.CheckRevolution(id, cls, native.Class, native.Name, body, nativeMeshes, rev, gate, source: "archicad", shape: booleans);
                else if (cls == "IfcRailing" && native.Attrs["points"] is System.Text.Json.Nodes.JsonArray { Count: 2 } rp && Args.TryPoint(rp[0]) is { } r0 && Args.TryPoint(rp[1]) is { } r1 && (r1 - r0).Length > 1e-6)
                    return RecognitionFidelity.CheckRailing(id, cls, native.Class, native.Name, body, RecognitionFidelity.NativeGeometry(native, m, services), (r1 - r0).Normalized(), gate, source: "archicad");
                else
                {
                    var check = RecognitionFidelity.Check(id, cls, native.Class, native.Name, body, nativeMeshes, gate,
                        source: "archicad", joinedTo: RecognitionFidelity.JoinedTo(m, id), facet: facet, shape: booleans);
                    // As the IFC gate does (docs/spec-ifc.md, the fidelity gate): one that differs measured again against Archicad's body cut
                    // as the project's cut order cuts the native element (a roof over a wall's skins, a slab over a wall's head), the model
                    // counting what two elements share once, in the one ranked higher (AC6).
                    if (!check.Pass && check.Measured && cutters != null && booleans != null
                        && RecognitionFidelity.CutAsNative(native, m, body, cutters, booleans) is var cut && !ReferenceEquals(cut, body))
                        check = RecognitionFidelity.Check(id, cls, native.Class, native.Name, cut, nativeMeshes, gate,
                            source: "archicad", joinedTo: RecognitionFidelity.JoinedTo(m, id), facet: facet, shape: booleans);
                    return check;
                }
            }
            var indexOf = Enumerable.Range(0, gated.Count).GroupBy(k => gated[k].Id).ToDictionary(g => g.Key, g => g.First());
            void Revert(int i)
            {
                var (id, _, _, saved) = gated[i];
                // A native wall joined to it by an end ran its line on to meet it (Lapin's join, at the other wall's axis): with the
                // join gone that end goes back to where its Archicad body ends, not left on in the reference (decision 1010: a
                // partition 50 mm into the wall it met, a sliver of it over that wall's top).
                foreach (var r in Joins.Of(m, id).ToList())
                {
                    var other = Joins.Other(r, id);
                    var end = (string?)r.Attrs?[r.Relating == other ? "relatingConnection" : "relatedConnection"];
                    if (end is not ("ATSTART" or "ATEND") || m.Get(other) is not { Class: IfcClass.Wall } w || !indexOf.TryGetValue(other, out var k) || checks[k] is not { Pass: true }) continue;
                    if (Args.TryPoint(w.Attrs["start"]) is not { } ws || Args.TryPoint(w.Attrs["end"]) is not { } we || (we - ws).Length < 1e-9) continue;
                    var dir = (we - ws).Normalized();
                    var along = gated[k].Body.SelectMany(x => x.T.SelectMany(t => new[] { x.V[t.A], x.V[t.B], x.V[t.C] })).Select(v => Vec2.Dot(v.Xy - ws, dir)).ToList();
                    if (along.Count == 0) continue;
                    var wa = w.CloneAttrs();
                    if (end == "ATSTART") { var q = ws + dir * along.Min(); wa["start"] = new JsonArray(Math.Round(q.X, 9), Math.Round(q.Y, 9)); }
                    else { var q = ws + dir * along.Max(); wa["end"] = new JsonArray(Math.Round(q.X, 9), Math.Round(q.Y, 9)); }
                    edit.Replace(w.With(attrs: wa));
                }
                edit.Remove(id);
                ForeignMesh.RemoveSketches(edit, id);
                foreach (var s in saved)
                {
                    if (m.Get(s.E.Id) != null) edit.Remove(s.E.Id);
                    Restore(edit, s);
                }
                var what = string.Join(", ", (checks[i].Reason ?? "").Split(';').Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"[-+−]?[0-9][0-9.,]*\s*(%|mm)?", "").Trim())
                    .Select(x => System.Text.RegularExpressions.Regex.Replace(x, @"\s+", " ")).Where(x => x.Length > 0).Distinct());
                var why = what.Length > 0 ? $"{Differs}: {what}" : Differs;
                Keep(why);
                foreach (var s in saved) Stamp(s.E.Id, "reference", why);
                checks[i] = checks[i] with { Reverted = true };
            }
            var reverted = new HashSet<int>();
            foreach (var group in ranks)
            {
                var measured = RecognitionFidelity.Settle([.. group.Select(Measure)], gate);
                for (var k = 0; k < group.Count; k++) checks[group[k]] = measured[k];
                foreach (var i in group)
                    if (gate.Enforcing && checks[i].Measured && !checks[i].Pass) { Revert(i); reverted.Add(i); }
            }
            // Settled (decision 1008): one that passed measured again where something it is joined to, or reaches into, went back
            // after it was measured (its join gone, its end where its line ends; a reference's body cutting it), and taken back too
            // when it no longer passes, until nothing more goes back: each element's verdict is the one the received model has.
            for (var round = 0; round < 6 && gate.Enforcing && reverted.Count > 0; round++)
            {
                var gone = reverted.Select(i => gated[i].Id).ToHashSet();
                var boxes = reverted.Select(i => Bounds(gated[i].Body)).OfType<(Vec3 Min, Vec3 Max)>().ToList();
                // The first round takes every native element again (what went back may have cut or joined it any way: a native wall's
                // join, a native slab's cut, gone with them), the later ones what touches what went back in the round before.
                var again = Enumerable.Range(0, gated.Count).Where(i => checks[i] is { Measured: true, Pass: true, Reverted: false } c
                    && (round == 0 || (c.JoinedTo ?? []).Any(gone.Contains) || Bounds(gated[i].Body) is { } b && boxes.Any(o => Meets(o, b)))).ToList();
                if (again.Count == 0) break;
                var measured = RecognitionFidelity.Settle([.. again.Select(Measure)], gate);
                reverted = [];
                for (var k = 0; k < again.Count; k++)
                {
                    checks[again[k]] = measured[k];
                    if (measured[k].Measured && !measured[k].Pass) { Revert(again[k]); reverted.Add(again[k]); }
                }
            }
            RecognitionFidelity.DropUnusedTypes(edit, ctx);
            var gateReport = new FidelityReport(gate, [.. checks], checks.Count(c => c.Reverted), sw.Elapsed.TotalMilliseconds);
            report = report == null ? gateReport : report.Then(gateReport);
        }
        if (fillChecks.Count > 0)
        {
            // A door or window that failed stands as the reference it was in its native opening (above): reverted.
            var fc = fillChecks.Select(c => c.Measured && !c.Pass && gate.Enforcing ? c with { Reverted = true } : c).ToList();
            var more = new FidelityReport(gate, fc, fc.Count(c => c.Reverted), 0);
            report = report == null ? more : report.Then(more);
        }
        TypeMappings.AfterImport(edit, services, ctx.CreatedTypes, null);

        // Native: provenance kept (the Archicad attribute, properties, classifications, source), cut priorities as Archicad's bodies show.
        var recognized = 0;
        var byClass = new Dictionary<string, int>();
        foreach (var (id, (mt, props, source, classes)) in meta)
        {
            if (m.Get(id) is not { } now || StoredBodies.Has(now) || mt is not JsonObject mo) continue;
            var attrs = now.CloneAttrs();
            var next = (JsonObject)mo.DeepClone();
            next["recognition"] = "native";
            next.Remove("why");
            attrs[ArchicadReceive.Key] = next;
            if (props != null) attrs["properties"] = props.DeepClone();
            if (source != null) attrs["source"] = source.DeepClone();
            if (classes != null) attrs[Classifications.Key] = classes.DeepClone();
            // A slab's rank is set when it is offered, a column's too (in a wall), before the gate: none is changed after it.
            edit.Replace(now.With(attrs: attrs));
            recognized++;
            byClass[now.Class] = byClass.GetValueOrDefault(now.Class) + 1;
            // Its openings: tagged with their wall's model, so a later receive that removes the wall finds them too.
            foreach (var op in m.RelatedOf(id, IfcClass.RelVoidsElement).ToList()) Tag(edit, op.Id, mo);
        }
        return new ArchicadRecognitionReport(recognized, offeredCount, byClass, kept, report) { CreatedTypes = new HashSet<string>(ctx.CreatedTypes) };
    }

    static (Vec3 Min, Vec3 Max)? Bounds(List<MeshBuilder> meshes)
    {
        var vs = meshes.SelectMany(x => x.V).ToList();
        return vs.Count == 0 ? null : (new Vec3(vs.Min(v => v.X), vs.Min(v => v.Y), vs.Min(v => v.Z)), new Vec3(vs.Max(v => v.X), vs.Max(v => v.Y), vs.Max(v => v.Z)));
    }

    static bool Meets((Vec3 Min, Vec3 Max) a, (Vec3 Min, Vec3 Max) b)
    {
        const double eps = 1e-6;
        return a.Min.X < b.Max.X - eps && a.Max.X > b.Min.X + eps && a.Min.Y < b.Max.Y - eps && a.Max.Y > b.Min.Y + eps && a.Min.Z < b.Max.Z - eps && a.Max.Z > b.Min.Z + eps;
    }

    static void Restore(IEdit edit, Saved s)
    {
        if (edit.Model.Get(s.E.Id) != null) edit.Remove(s.E.Id);
        edit.Add(s.E);
        foreach (var (c, r) in s.By) if (edit.Model.Get(r) != null) edit.RelateAll(c, r, [s.E.Id]);
    }

    /// <summary>An opening a native wall has marked with the model it came from (as its door's or wall's), so a receive finds it.</summary>
    static void Tag(IEdit edit, string id, JsonObject? from)
    {
        if (from == null || edit.Model.Get(id) is not { } e) return;
        var attrs = e.CloneAttrs();
        var t = (JsonObject)from.DeepClone();
        t["role"] = "opening";
        t["recognition"] = "native";
        t.Remove("why");
        attrs[ArchicadReceive.Key] = t;
        edit.Replace(e.With(attrs: attrs));
    }

    static string Label(string type) => System.Text.RegularExpressions.Regex.Replace(type, "(?<=[a-z])(?=[A-Z])", " ").ToLowerInvariant();
}
