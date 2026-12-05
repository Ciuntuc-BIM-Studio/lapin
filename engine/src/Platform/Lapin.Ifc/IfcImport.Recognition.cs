using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// The recognition of foreign elements (docs/spec-ifc.md, Recunoașterea): an
/// element without Lapin's intent is read into a <see cref="ForeignElement"/>
/// (its body as prisms, its openings and fills, its type, its layers) and
/// offered to the modules' <see cref="IIfcRecognizer"/>s; the first that makes
/// it natively wins, the others leave it to come as a reference.
/// </summary>
public static partial class IfcImport
{
    /// <summary>Lapin's own property set marking an element a component (decision 1015): its body becomes a model of the project's own.</summary>
    public const string ComponentSet = "Lapin_Component";

    sealed partial class Reader
    {
        RecognitionContext? recognition;
        IReadOnlyList<IIfcRecognizer> recognizers = [];
        int recognized, madeSeen;
        readonly Dictionary<string, int> recognizedByClass = [], referencesByClass = [];
        readonly HashSet<int> recognizedFills = [];
        Dictionary<int, StepEntity>? fillOf;            // opening → its door or window
        Dictionary<string, int>? fillIdOf;              // a door's or window's GlobalId → its file id
        Dictionary<int, List<StepEntity>>? openingsOf;  // element → its openings
        readonly HashSet<int> otherVoided = [];         // elements voided by anything but an IfcOpeningElement
        Dictionary<int, StepEntity>? typeOf;            // object → its type (IfcRelDefinesByType)
        Dictionary<int, StepEntity>? materialOf;        // object → what IfcRelAssociatesMaterial relates
        Dictionary<int, List<StepEntity>>? partsOf;     // element → the parts aggregated under it

        void PrepareRecognition()
        {
            recognizers = [.. s.Catalog.All<IIfcRecognizer>()];
            recognition = new RecognitionContext(s.Catalog) { GateEnforced = o.Gate.Enforcing };
            fillOf = [];
            fillIdOf = [];
            foreach (var r in f.OfType("IFCRELFILLSELEMENT")) if (f.Get(r[5]) is { } filler) { fillOf[Ref(r[4])] = filler; if (Str(filler[0]) is { } fg) fillIdOf[fg] = filler.Id; }
            openingsOf = [];
            foreach (var r in f.OfType("IFCRELVOIDSELEMENT"))
                if (f.Get(r[5]) is { } op)
                {
                    if (op.Type == "IFCOPENINGELEMENT") (openingsOf.TryGetValue(Ref(r[4]), out var l) ? l : openingsOf[Ref(r[4])] = []).Add(op);
                    else otherVoided.Add(Ref(r[4]));
                }
            typeOf = [];
            foreach (var r in f.OfType("IFCRELDEFINESBYTYPE")) if (f.Get(r[5]) is { } t) foreach (var obj in Refs(r[4])) typeOf[obj] = t;
            materialOf = [];
            foreach (var r in f.OfType("IFCRELASSOCIATESMATERIAL")) if (f.Get(r[5]) is { } m) foreach (var obj in Refs(r[4])) materialOf[obj] = m;
            partsOf = [];
            foreach (var r in f.OfType("IFCRELAGGREGATES"))
                if (f.Get(r[4]) is { } whole && whole.Type is not ("IFCPROJECT" or "IFCSITE" or "IFCBUILDING" or "IFCBUILDINGSTOREY"))
                    foreach (var part in Refs(r[5])) if (f.Entities.GetValueOrDefault(part) is { } pe) (partsOf.TryGetValue(whole.Id, out var l) ? l : partsOf[whole.Id] = []).Add(pe);
            // The file's connections between walls (and other path elements): the joins of what is recognised try them first.
            static Connection? At(string? c) => c switch { "ATSTART" => Connection.AtStart, "ATEND" => Connection.AtEnd, "ATPATH" => Connection.AtPath, _ => null };
            foreach (var r in f.OfType("IFCRELCONNECTSPATHELEMENTS"))
                if (f.Get(r[5]) is { } relating && f.Get(r[6]) is { } related && Str(relating[0]) is { } ga && Str(related[0]) is { } gb
                    && At(r.Args.Count > 10 ? Enum(r[10]) : null) is { } atA && At(r.Args.Count > 9 ? Enum(r[9]) : null) is { } atB)
                    recognition.Connections.Add(new ForeignConnection(ga, atA, gb, atB));
        }

        /// <summary>The element made natively by a module, with the file's name, class and property sets kept on it for the inspector.</summary>
        bool Recognize(IEdit edit, StepEntity e)
        {
            if (recognition == null) PrepareRecognition();
            if (recognizers.Count == 0 || e.Type is "IFCOPENINGELEMENT") return false;
            var gid = Str(e[0]) ?? "";
            if (!GlobalId.IsValid(gid)) return false;
            // What the recognisers skip while on it is said of it (RecognitionContext.SkippedWhy).
            recognition!.Current = gid;
            try { return Recognize(edit, e, gid); }
            finally { recognition.Current = null; }
        }

        bool Recognize(IEdit edit, StepEntity e, string gid)
        {
            // The same element imported before: made again from the file (its openings, fills and usage go with it); one the user made stays.
            var again = false;
            if (edit.Model.Get(gid) is { } old && !seen.Contains(gid))
            {
                if (old.Attrs["imported"] == null) return false;
                edit.Remove(gid);
                again = true;
            }
            if (!Offered(e)) return false;
            var foreign = foreignReady.TryRemove(e.Id, out var ready) ? ready : ForeignOrNull(e, DefaultStorey(edit) ?? "");
            if (foreign == null) { recognition!.Skip("a body the file describes in a way that could not be read"); return false; }
            foreach (var r in recognizers)
            {
                string? id;
                // Said of it only by a recogniser that takes its class (the others decline every element they do not make).
                recognition!.Current = r.Takes(foreign.IfcClass) ? gid : null;
                try { id = r.Recognize(edit, foreign, recognition!); }
                // A recogniser's refusal is why the element stays a reference, whatever of it was skipped before.
                catch (CommandException ex) { recognition!.Skip(ex.Message); if (recognition.Current != null) recognition.SkippedWhy[gid] = ex.Message; continue; }
                if (id == null) continue;
                if (edit.Model.Get(id) is { } made)
                {
                    var attrs = made.CloneAttrs();
                    attrs["imported"] = new JsonObject
                    {
                        ["ifcClass"] = foreign.IfcClass, ["name"] = foreign.Name, ["objectType"] = foreign.ObjectType, ["typeName"] = foreign.TypeName,
                        ["properties"] = foreign.Properties.DeepClone(),
                        ["shape"] = model.Describe(e.Id),
                    };
                    // Lapin's own parameters back (decision 1016): the file's Lapin_Parameters, the element's and its type's, formulas
                    // with them; never over a parameter the element or its type has already.
                    MergeParams(attrs, LapinParams((definitions.GetValueOrDefault(e.Id) ?? []).Select(f.Entities.GetValueOrDefault).OfType<StepEntity>()));
                    edit.Replace(made.With(attrs: attrs));
                    if (typeOf?.GetValueOrDefault(e.Id) is { } fileType && fileType.Args.Count > 5 && LapinParams(Items(fileType[5])) is { Count: > 0 } typeParams
                        && edit.Model.RelatingOf(id, IfcClass.RelDefinesByType) is { } lapinType)
                    {
                        var ta = lapinType.CloneAttrs();
                        if (MergeParams(ta, typeParams)) edit.Replace(lapinType.With(attrs: ta));
                    }
                    seen.Add(id);
                }
                recognized++;
                if (again) updated++;
                recognizedByClass[foreign.IfcClass] = recognizedByClass.GetValueOrDefault(foreign.IfcClass) + 1;
                var extra = new List<(string Id, string Class)>();
                for (; madeSeen < recognition!.Made.Count; madeSeen++)
                    if (edit.Model.Get(recognition.Made[madeSeen]) is { } m && m.Id != id)
                    {
                        recognizedByClass[m.Class] = recognizedByClass.GetValueOrDefault(m.Class) + 1;
                        extra.Add((m.Id, m.Class));
                    }
                var fills = new List<int>();
                // Its doors and windows made with it; one the recogniser left out (its opening does not fit the wall) comes in as the
                // reference it is, not lost with the wall's body taken.
                foreach (var op in foreign.Openings)
                    if (op.Fill != null && fillIdOf != null && fillIdOf.TryGetValue(op.Fill.GlobalId, out var fid) && edit.Model.Get(op.Fill.GlobalId) != null) { recognizedFills.Add(fid); fills.Add(fid); }
                // A room is air: the gate measures bodies.
                if (o.Gate.On && foreign.IfcClass != IfcClass.Space) gated.Add(new Gated(e, id, foreign.IfcClass, foreign.Prisms.Any(p => p.Clipped), extra, fills));
                return true;
            }
            return false;
        }

        void FinishRecognition(IEdit edit)
        {
            if (recognition == null) return;
            foreach (var r in recognizers) r.Finish(edit, recognition);
            Gate(edit);
            foreach (var (reason, n) in recognition.Skipped.OrderByDescending(kv => kv.Value).Take(6))
                notes.Add($"{n} left as reference: {reason}.");
            foreach (var g in recognition.Notes.GroupBy(n => n).OrderByDescending(g => g.Count()).Take(6))
                notes.Add(g.Count() > 1 ? $"{g.Count()} × {g.Key}" : g.Key);
        }

        /// <summary>
        /// The types this import made mapped onto the project's as the user chose before (Manage → Map imported types), once the
        /// gate has measured what recognition made against the file: a mapping is the user's choice, not recognition's, and the
        /// elements it changes (another thickness) are the ones that passed.
        /// </summary>
        void MapTypes(IEdit edit)
        {
            if (recognition == null) return;
            if (TypeMappings.AfterImport(edit, s.Catalog, recognition.CreatedTypes, FileName) is > 0 and var mapped)
                notes.Add($"{mapped} imported type{(mapped == 1 ? "" : "s")} became the project's, as mapped before (Manage → Map imported types).");
            if (TypeMappings.Mappable(edit.Model, recognition.CreatedTypes) is > 0 and var mappable)
                notes.Add($"{mappable} type{(mappable == 1 ? "" : "s")} came with the file where the project has its own of the kind: Manage → Map imported types makes them the project's.");
        }

        // ─── The fidelity gate (docs/spec-ifc.md, Poarta de fidelitate) ─────────

        /// <summary>A recognised element waiting to be measured: the file's entity, the native id, what was made with it (its openings, doors and windows), the file's fills it took.</summary>
        sealed record Gated(StepEntity E, string Id, string IfcClass, bool Clipped, List<(string Id, string Class)> Extra, List<int> Fills)
        {
            /// <summary>Rebuilt from Lapin's intent (a placed part), not by a recogniser: counted with the elements.</summary>
            public bool Native { get; init; }
        }

        readonly List<Gated> gated = [];
        FidelityReport? fidelity;
        /// <summary>The elements the gate made references again (enforce), with the fills and finishes that went with them.</summary>
        public HashSet<string> Reverted { get; } = [];

        /// <summary>Whether a recogniser keeps this element the reference it came as (<see cref="RecognitionContext.Kept"/>).</summary>
        public bool Kept(string id) => recognition?.Kept.Contains(id) == true;

        /// <summary>The file's bodies of the gated elements (by file id), read in <see cref="Gate"/>; kept for <see cref="Measure"/> when the gate only reports.</summary>
        System.Collections.Concurrent.ConcurrentDictionary<int, List<MeshBuilder>>? gateBodies;
        System.Diagnostics.Stopwatch? gateTime;

        /// <summary>
        /// The gate, once the recognisers have finished (walls joined, finishes absorbed): every element recognised this import
        /// is to be measured against the body the file gives it, its openings cut, as the reference would have been. The file's
        /// bodies are read now. Under "enforce" the native ones are measured at the end of the reading (<see cref="Enforce"/>), and
        /// one that differs comes in as that reference, in the same step; reporting only, they are measured after the edit
        /// (<see cref="Measure"/>), from the geometry the session builds for the views anyway, so the gate costs little more than
        /// reading the file's bodies.
        /// </summary>
        void Gate(IEdit edit)
        {
            if (!o.Gate.On || gated.Count == 0) return;
            gateTime = System.Diagnostics.Stopwatch.StartNew();
            var booleans = s.Catalog.Get<ISolidBooleans>();
            // The file's bodies, read on every core (the file only).
            model.Warm();
            gateBodies = [];
            Parallel.ForEach(gated, g => gateBodies[g.E.Id] = Guarded(g.E, () => FileBody(g.E, booleans)) ?? []);
            gateTime.Stop();
        }

        /// <summary>
        /// The gate enforced, at the end of the reading (every relationship and containment written, so the native elements are
        /// built as the views will build them): each recognised element measured against the file's body, and one that differs
        /// brought as the reference it would have been, in the same step.
        /// </summary>
        void Enforce(IEdit edit)
        {
            if (!o.Gate.Enforcing || gateBodies == null || gateTime == null) return;
            gateTime.Start();
            var booleans = s.Catalog.Get<ISolidBooleans>();
            // On every core: the native bodies built from the model as it stands, which nothing edits meanwhile.
            var checks = Checks(edit.Model, native => RecognitionFidelity.NativeGeometry(native, edit.Model, s.Catalog), parallel: true);
            var byGid = ByGid();
            var reverted = 0;
            var written = relations.Count;
            for (var i = 0; i < checks.Count; i++)
            {
                if (!checks[i].Measured || checks[i].Pass || !byGid.TryGetValue(checks[i].Id, out var g)) continue;
                Revert(edit, g, byGid, booleans);
                checks[i] = checks[i] with { Reverted = true };
                reverted++;
            }
            // The references' relationships (their storeys), and the types made for the elements alone, which go with them.
            foreach (var r in relations.Skip(written).ToList()) r(edit);
            WriteContainment(edit);
            if (reverted > 0) RecognitionFidelity.DropUnusedTypes(edit, recognition!);
            gateTime.Stop();
            fidelity = new FidelityReport(o.Gate, checks, reverted, gateTime.Elapsed.TotalMilliseconds);
            notes.Add(fidelity.Note());
        }

        /// <summary>
        /// The gate's report, after the edit (reporting only): each recognised element's geometry as the session built it for the
        /// views, against the file's body read in <see cref="Gate"/>.
        /// </summary>
        public void Measure(Session session)
        {
            if (gateBodies == null || gateTime == null || fidelity != null) return;
            gateTime.Start();
            // The session's own builds, one after the other (built already by the edit's diff: read from its cache).
            var built = new Dictionary<string, ElementGeometry?>();
            foreach (var g in gated) if (session.Model.Get(g.Id) != null) built[g.Id] = session.Geometry(g.Id);
            var checks = Checks(session.Model, native => built.GetValueOrDefault(native.Id), parallel: true);
            fidelity = new FidelityReport(o.Gate, checks, 0, gateTime.Elapsed.TotalMilliseconds);
            notes.Add(fidelity.Note());
        }

        Dictionary<string, Gated> ByGid()
        {
            var byGid = new Dictionary<string, Gated>();
            foreach (var g in gated) byGid.TryAdd(g.Id, g);
            return byGid;
        }

        /// <summary>
        /// Every gated element measured: the native geometry <paramref name="geometry"/> gives against the file's body (a wall's
        /// with the finishes it took as layers), the joins settled. One that differs is measured again with the file's body
        /// losing what the project's cut order takes out of the native one (a slab over a wall's head: <see cref="ICutters"/>),
        /// so both are compared after the same cuts; the booleans only where they can change the verdict.
        /// </summary>
        List<FidelityCheck> Checks(IModelView m, Func<Entity, ElementGeometry?> geometry, bool parallel)
        {
            var byGid = ByGid();
            var bodies = gateBodies!;
            var cutters = s.Catalog.Get<ICutters>();
            var booleans = s.Catalog.Get<ISolidBooleans>();
            var measured = new FidelityCheck[gated.Count];
            void One(int i)
            {
                var g = gated[i];
                var name = Str(g.E[2]);
                if (m.Get(g.Id) is not { } native)
                {
                    measured[i] = new(g.Id, g.IfcClass, "", name, false, true, null, null, null, null, "absorbed into another element (a finish made a layer of its wall)", null);
                    return;
                }
                var file = bodies.GetValueOrDefault(g.E.Id) ?? [];
                // A wall that took finishes as layers: their bodies are its own now.
                foreach (var a in Absorbed(native))
                    if (byGid.TryGetValue(a, out var fg)) file = [.. file, .. bodies.GetValueOrDefault(fg.E.Id) ?? []];
                var built = geometry(native);
                if (ByParts(g.IfcClass, native, file, built, name) is { } byParts) { measured[i] = byParts; return; }
                var mine = RecognitionFidelity.Meshes(built);
                var joinedTo = RecognitionFidelity.JoinedTo(m, g.Id);
                // A curved wall, a round column or pile from a faceted body: the file's facets and Lapin's chords two facetings of one arc (decision 955).
                var facet = RecognitionFidelity.Facet(native, m, s.Catalog, file, mine);
                var check = RecognitionFidelity.Check(g.Id, g.IfcClass, native.Class, name, file, mine, o.Gate, g.Clipped, joinedTo: joinedTo, facet: facet, shape: booleans);
                // The cut order only for what differs as it is (the booleans are the gate's dearest part): measured again against the file's body cut so.
                if (!check.Pass && check.Measured && cutters != null && booleans != null
                    && RecognitionFidelity.CutAsNative(native, m, file, cutters, booleans) is var cut && !ReferenceEquals(cut, file))
                    check = RecognitionFidelity.Check(g.Id, g.IfcClass, native.Class, name, cut, mine, o.Gate, g.Clipped, joinedTo: joinedTo, facet: facet, shape: booleans);
                measured[i] = check;
            }
            if (parallel) Parallel.For(0, gated.Count, One);
            else for (var i = 0; i < gated.Count; i++) One(i);
            return RecognitionFidelity.Settle(measured, o.Gate);
        }

        /// <summary>
        /// A curtain wall, a stair or a railing measured by its parts, as Archicad's are (decisions 979, 981, 982): the IFC import makes
        /// them only from an intent the file carries (<see cref="ForeignIntents"/>, decision 1028). The file's railing body read as its
        /// separate pieces (a program may write it as one mesh). Null for any other element, measured whole.
        /// </summary>
        FidelityCheck? ByParts(string ifcClass, Entity native, IReadOnlyList<MeshBuilder> file, ElementGeometry? built, string? name)
        {
            if (ifcClass == "IfcCurtainWall" && Args.TryPoint(native.Attrs["start"]) is { } cs && Args.TryPoint(native.Attrs["end"]) is { } ce && (ce - cs).Length > 1e-6)
                return RecognitionFidelity.CheckCurtain(native.Id, ifcClass, native.Class, name, file, built, (ce - cs).Normalized(), o.Gate);
            if (ifcClass == IfcClass.Stair && Lapin.Model.Json.Number(native.Attrs["rotation"]) is { } rot)
                return RecognitionFidelity.CheckStair(native.Id, ifcClass, native.Class, name, file, built, new Vec2(Math.Cos(rot * Math.PI / 180), Math.Sin(rot * Math.PI / 180)), o.Gate);
            if (ifcClass == "IfcRailing" && native.Attrs["points"] is JsonArray { Count: 2 } rp && Args.TryPoint(rp[0]) is { } r0 && Args.TryPoint(rp[1]) is { } r1 && (r1 - r0).Length > 1e-6)
                return RecognitionFidelity.CheckRailing(native.Id, ifcClass, native.Class, name, [.. file.SelectMany(Pieces)], built, (r1 - r0).Normalized(), o.Gate);
            return null;
        }

        /// <summary>A mesh's separate pieces (its triangles that share a corner, once welded), each a mesh of its own.</summary>
        static IEnumerable<MeshBuilder> Pieces(MeshBuilder mesh)
        {
            var w = mesh.Welded();
            var parent = Enumerable.Range(0, w.V.Count).ToArray();
            int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
            foreach (var (a, b, c) in w.T) { parent[Find(a)] = Find(b); parent[Find(b)] = Find(c); }
            foreach (var group in w.T.GroupBy(t => Find(t.A)))
            {
                var piece = new MeshBuilder();
                var index = new Dictionary<int, int>();
                int At(int v) { if (!index.TryGetValue(v, out var k)) { k = index[v] = piece.V.Count; piece.V.Add(w.V[v]); } return k; }
                foreach (var (a, b, c) in group) piece.T.Add((At(a), At(b), At(c)));
                yield return piece;
            }
        }

        /// <summary>The file's GlobalIds of the finishes a recognised wall took as layers.</summary>
        static IEnumerable<string> Absorbed(Entity native) =>
            (native.Attrs["imported"] as JsonObject)?["absorbed"] is JsonArray list ? list.Select(a => (string?)a?["id"]).OfType<string>() : [];

        /// <summary>The body the file gives an element, as its reference would have it (welded, its openings cut); its parts' when it has none of its own.</summary>
        List<MeshBuilder> FileBody(StepEntity e, ISolidBooleans? booleans)
        {
            static MeshBuilder Mesh(IReadOnlyList<Vec3> v, IReadOnlyList<(int A, int B, int C)> t)
            {
                var m = new MeshBuilder();
                m.V.AddRange(v); m.T.AddRange(t);
                return m;
            }
            var own = OwnBody(e, booleans).Select(p => Mesh(p.Vertices, p.Triangles)).ToList();
            if (own.Count > 0) return own;
            // A curtain wall's doors and windows (decision 1184, forum topic 380) are no panels or frames of it: its intent makes them, each in its cell.
            var parts = (partsOf?.GetValueOrDefault(e.Id) ?? []).Where(part => !(e.Type == "IFCCURTAINWALL" && part.Type is "IFCDOOR" or "IFCWINDOW"));
            return [.. parts.SelectMany(part => OwnBody(part, booleans)).Select(p => Mesh(p.Vertices, p.Triangles))];
        }

        /// <summary>
        /// A recognised element that failed the gate made the reference it would have been (enforce): the native element goes with
        /// what was made with it (its openings, doors and windows, its usage, its joins), then it, its fills and the finishes it
        /// took come in as references from the file, as if no recogniser had taken them.
        /// </summary>
        void Revert(IEdit edit, Gated g, Dictionary<string, Gated> byGid, ISolidBooleans? booleans)
        {
            var absorbed = edit.Model.Get(g.Id) is { } native ? Absorbed(native).ToList() : [];
            void Forget(Gated x)
            {
                Reverted.Add(x.Id);
                edit.Remove(x.Id);
                foreach (var (id, cls) in x.Extra)
                {
                    if (edit.Model.Get(id) != null) edit.Remove(id);
                    recognizedByClass[cls] = recognizedByClass.GetValueOrDefault(cls) - 1;
                }
                seen.Remove(x.Id);
                if (x.Native) elements--;
                else
                {
                    recognized--;
                    recognizedByClass[x.IfcClass] = recognizedByClass.GetValueOrDefault(x.IfcClass) - 1;
                }
                Reference(edit, x.E, booleans);
                // The parts it was made of (a drywall's boards, ArchiCAD's layers): left out while it was native, its body as a
                // reference, as a reference import brings them; not offered again to recognition from their triangles.
                foreach (var part in partsOf?.GetValueOrDefault(x.E.Id) ?? [])
                {
                    if (Str(part[0]) is not { } pg || edit.Model.Get(pg) != null) continue;
                    Reference(edit, part, booleans);
                    Reverted.Add(pg);
                }
                foreach (var fid in x.Fills)
                {
                    recognizedFills.Remove(fid);
                    if (f.Entities.GetValueOrDefault(fid) is { } filler) { Reference(edit, filler, booleans); if (Str(filler[0]) is { } fg) Reverted.Add(fg); }
                }
            }
            Forget(g);
            foreach (var a in absorbed) if (byGid.TryGetValue(a, out var finish)) Forget(finish);
            foreach (var k in recognizedByClass.Where(kv => kv.Value <= 0).Select(kv => kv.Key).ToList()) recognizedByClass.Remove(k);
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<int, ForeignElement> foreignReady = [];

        /// <summary>
        /// Whether any recogniser may make something of the element (<see cref="IIfcRecognizer.Takes"/>), read from its class alone; one
        /// the file marks a component is offered as furniture (<see cref="Foreign"/>). What none takes is not read for them at all: a file's
        /// pipes, ducts and proxies were read (prisms, openings, materials, bodies) only for every recogniser to decline them
        /// (docs/plan-performance.md, S1.5). They decline them as before: the elements made are the same.
        /// </summary>
        bool Offered(StepEntity e)
        {
            if (o.OfferEveryElement) return true;
            var cls = ClassName(e.Type);
            foreach (var r in recognizers) if (r.Takes(cls)) return true;
            if (!recognizers.Any(r => r.Takes("IfcFurniture"))) return false;
            return model.Properties(e.Id, name => name == ComponentSet, false).ContainsKey(ComponentSet);
        }

        /// <summary>
        /// The elements the recognisers will be offered read from the file on every core (their prisms,
        /// openings, fills, materials, parts): the heavy part of recognising, which reads only the file.
        /// The recognisers then make them one by one, in order.
        /// </summary>
        void PrepareForeign(IEdit edit, IReadOnlyList<StepEntity> candidates)
        {
            if (recognition == null) PrepareRecognition();
            if (recognizers.Count == 0 || candidates.Count < 8) return;
            model.Warm();
            var storey = DefaultStorey(edit) ?? "";
            var done = 0;
            Parallel.ForEach(candidates, e =>
            {
                if (e.Type is "IFCOPENINGELEMENT" || !GlobalId.IsValid(Str(e[0]) ?? "") || !Offered(e)) return;
                if (ForeignOrNull(e, storey) is { } read) foreignReady[e.Id] = read;
                var n = Interlocked.Increment(ref done);
                if (Due(n, candidates.Count)) Report("Reading the elements", n, candidates.Count);
            });
        }

        /// <summary>
        /// The element's body as a mesh to be placed (<see cref="ForeignMesh"/>) when the file marks it a component (<see cref="ComponentSet"/>):
        /// its triangles turned back by its placement's angle about the vertical into its own frame, centred there in plan, standing from
        /// its lowest point; placed where that centre lies, at that height, turned as its placement turns it. One piece per colour. Its
        /// key is its shape in that frame (to a tenth of a millimetre) and its source's name (the set's <c>Source</c>, else its type's),
        /// so elements of one shape share a model wherever they stand. Null for any other element, or one whose placement is not
        /// upright, or with no body.
        /// </summary>
        ForeignMesh? ComponentMesh(StepEntity e, string cls)
        {
            var props = model.Properties(e.Id);
            if (!props.TryGetValue(ComponentSet, out var set)) return null;
            if (e.Args.Count < 7 || e[5] == null) return null;
            var xf = model.Placement(e[5]);
            if (Math.Abs(xf.Z.Z - 1) > 1e-6) return null;
            var angle = Math.Atan2(xf.X.Y, xf.X.X);
            var (c, sn) = (Math.Cos(angle), Math.Sin(angle));
            var origin = new Vec2(xf.O.X, xf.O.Y);
            Vec3 Local(Vec3 v) { var q = new Vec2(v.X, v.Y) - origin; return new Vec3(q.X * c + q.Y * sn, -q.X * sn + q.Y * c, v.Z); }
            var body = model.Shape(e.Id).Body.Where(b => b.Mesh.T.Count > 0).ToList();
            if (body.Count == 0) return null;
            var local = body.Select(b => (Slot: b.Colour ?? "body", V: b.Mesh.V.Select(Local).ToList(), T: b.Mesh.T)).ToList();
            var all = local.SelectMany(p => p.V).ToList();
            double x0 = all.Min(v => v.X), x1 = all.Max(v => v.X), y0 = all.Min(v => v.Y), y1 = all.Max(v => v.Y), z0 = all.Min(v => v.Z);
            var (cx, cy) = ((x0 + x1) / 2, (y0 + y1) / 2);
            static double R6(double x) => Math.Round(x, 6);
            var pieces = local.GroupBy(p => p.Slot).Select(g =>
            {
                var verts = new List<Vec3>(); var tris = new List<(int, int, int)>();
                foreach (var p in g)
                {
                    var b0 = verts.Count;
                    verts.AddRange(p.V.Select(v => new Vec3(R6(v.X - cx), R6(v.Y - cy), R6(v.Z - z0))));
                    tris.AddRange(p.T.Select(t => (t.A + b0, t.B + b0, t.C + b0)));
                }
                return new ForeignMeshPiece(g.Key, verts, tris);
            }).ToList();
            var source = set.GetValueOrDefault("Source") is { Length: > 0 } src ? src : typeOf?.GetValueOrDefault(e.Id) is { } t ? Str(t[2]) : Str(e[4]);
            var sb = new System.Text.StringBuilder(source ?? "");
            foreach (var p in pieces)
            {
                sb.Append('|').Append(p.Slot);
                foreach (var v in p.Vertices) sb.Append(';').Append(Math.Round(v.X, 4)).Append(',').Append(Math.Round(v.Y, 4)).Append(',').Append(Math.Round(v.Z, 4));
                foreach (var tr in p.Triangles) sb.Append(':').Append(tr.A).Append(',').Append(tr.B).Append(',').Append(tr.C);
            }
            var key = Hashes.Sha256Hex(sb.ToString())[..24];
            var at = origin + new Vec2(cx * c - cy * sn, cx * sn + cy * c);
            return new ForeignMesh(pieces, at, z0, angle * 180 / Math.PI, key, cls, source);
        }

        /// <summary>
        /// Lapin's own parameters as its export writes them (<see cref="IfcExport.ParamsSetName"/>, decision 1016): each property a
        /// parameter of its kind (a length, an area, an angle in degrees, a number, yes or no, a text), in SI; one whose description
        /// starts with <see cref="IfcExport.FormulaPrefix"/> worked out by that formula (its value is then the formula's, not kept).
        /// </summary>
        JsonArray LapinParams(IEnumerable<StepEntity> sets)
        {
            var o = new JsonArray();
            foreach (var set in sets)
            {
                if (set.Type != "IFCPROPERTYSET" || Str(set[2]) != IfcExport.ParamsSetName) continue;
                foreach (var p in Items(set[4]))
                {
                    if (p.Type != "IFCPROPERTYSINGLEVALUE" || Str(p[0]) is not { Length: > 0 } name || o.OfType<JsonObject>().Any(x => Params.Same(x, null, name))) continue;
                    double Si(StepTyped t, string unitType) => Math.Round(Num(t.Value) * model.UnitOf(p[3], unitType), 9);
                    var (kind, value) = p[2] switch
                    {
                        StepTyped { Type: "IFCLENGTHMEASURE" or "IFCPOSITIVELENGTHMEASURE" } t => ("length", (JsonNode?)Si(t, "LENGTHUNIT")),
                        StepTyped { Type: "IFCAREAMEASURE" } t => ("area", (JsonNode?)Si(t, "AREAUNIT")),
                        StepTyped { Type: "IFCPLANEANGLEMEASURE" } t => ("angle", (JsonNode?)Math.Round(Si(t, "PLANEANGLEUNIT") * 180 / Math.PI, 9)),
                        StepTyped { Type: "IFCBOOLEAN" or "IFCLOGICAL", Value: StepEnum en } => ("bool", (JsonNode?)(en.Value == "T")),
                        StepTyped { Value: double or long } t => ("number", (JsonNode?)Num(t.Value)),
                        StepTyped { Value: string text } => ("text", (JsonNode?)text),
                        _ => ("", null),
                    };
                    if (kind == "" || value is null) continue;
                    var entry = new JsonObject { ["name"] = name, ["kind"] = kind };
                    if (Str(p[1]) is { } d && d.StartsWith(IfcExport.FormulaPrefix.Trim(), StringComparison.Ordinal) && d.TrimStart('=').Trim() is { Length: > 0 } formula)
                    {
                        try { entry[ParamFormulas.Key] = ParamFormulas.Check(formula); }
                        catch (CommandException) { entry["value"] = Params.Check(kind, value, null); entry["note"] = $"Formula not read: {formula}"; }
                    }
                    else
                    {
                        try { entry["value"] = Params.Check(kind, value, null); }
                        catch (CommandException) { continue; }
                    }
                    o.Add((JsonNode)entry);
                }
            }
            return o;
        }

        /// <summary>Parameters added to an entity's own (attrs["params"]), each only where it has none of that name; whether any was.</summary>
        static bool MergeParams(JsonObject attrs, JsonArray add)
        {
            if (add.Count == 0) return false;
            var list = attrs["params"] as JsonArray ?? [];
            var any = false;
            foreach (var p in add.OfType<JsonObject>().ToList())
            {
                if (list.OfType<JsonObject>().Any(x => Params.Same(x, null, (string?)p["name"] ?? ""))) continue;
                list.Add((JsonNode)p.DeepClone());
                any = true;
            }
            if (any) attrs["params"] = list;
            return any;
        }

        /// <summary>
        /// The intent the file's program wrote for the element (<see cref="ForeignIntents"/>, decision 1028), taken out of its property
        /// sets (it is the translator's, not the element's: <see cref="PropertiesJson"/> leaves it out); null when it has none or it
        /// does not read as a JSON object.
        /// </summary>
        JsonObject? SourceIntent(int product)
        {
            var sets = model.Properties(product, name => name == ForeignIntents.SetName, false);
            if (sets.GetValueOrDefault(ForeignIntents.SetName)?.GetValueOrDefault(ForeignIntents.Property) is not { Length: > 0 } text) return null;
            try { return JsonNode.Parse(text) as JsonObject; }
            catch (System.Text.Json.JsonException) { return null; }
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<int, bool> foreignFailed = [];

        /// <summary>The element read for the recognisers, or null when the file is malformed there (it is then tried as a reference, once).</summary>
        ForeignElement? ForeignOrNull(StepEntity e, string defaultStorey)
        {
            if (foreignFailed.ContainsKey(e.Id)) return null;
            try { return Foreign(e, defaultStorey); }
            catch (Exception ex) when (Unreadable(ex)) { foreignFailed[e.Id] = true; return null; }
        }

        ForeignElement Foreign(StepEntity e, string defaultStorey)
        {
            var cls = ClassName(e.Type);
            // An element its file marks as a component (Lapin's set Lapin_Component, decision 1015: a Revit family instance as the
            // Revit import writes it) is offered as a mesh to be placed, as Archicad's objects are (decision 975): Lapin's furniture of a
            // model of its body, the instances of one shape sharing it.
            if (ComponentMesh(e, cls) is { } component)
                return new ForeignElement(Str(e[0]) ?? "", "IfcFurniture", null, Str(e[2]), Str(e[4]), StoreyFor(e.Id) ?? defaultStorey, [], null, [],
                    typeOf?.GetValueOrDefault(e.Id) is { } ct ? Str(ct[2]) : null, typeOf?.GetValueOrDefault(e.Id) is { } ct2 ? Str(ct2[0]) : null, null, null, PropertiesJson(e.Id), Mesh: component);
            var prisms = model.Prisms(e.Id, out var why);
            var openings = new List<ForeignOpening>();
            foreach (var op in openingsOf?.GetValueOrDefault(e.Id) ?? [])
            {
                var opPrisms = model.Prisms(op.Id, out var unread);
                ForeignFill? fill = null;
                if (fillOf != null && fillOf.TryGetValue(op.Id, out var filler) && filler.Type is "IFCDOOR" or "IFCWINDOW" or "IFCDOORSTANDARDCASE" or "IFCWINDOWSTANDARDCASE" && Takes(filler))
                {
                    var style = typeOf?.GetValueOrDefault(filler.Id);
                    var (operation, userDefined) = Operation(filler, style);
                    double? h = filler[8] is null ? null : Length(filler[8]), w = filler[9] is null ? null : Length(filler[9]);
                    // The way its panels open: its placement's +Y (IFC's rule, which its left and right are seen along).
                    var y = model.Placement(filler[5]).Y;
                    Vec2? opens = new Vec2(y.X, y.Y) is { Length: > 1e-6 } yy ? yy.Normalized() : null;
                    fill = new ForeignFill(Str(filler[0]) ?? "", ClassName(filler.Type), Str(filler[2]), w is > 0 ? w : null, h is > 0 ? h : null, operation, style == null ? null : Str(style[2]), style == null ? null : Str(style[0]), PropertiesJson(filler.Id),
                        UserDefined: userDefined, Panels: Panels(filler, style), OpensTowards: opens, Constituents: Constituents(filler.Id, style?.Id));
                }
                openings.Add(new ForeignOpening(Str(op[0]) ?? "", Str(op[2]), opPrisms, fill, Partial: unread != null));
            }
            var type = typeOf?.GetValueOrDefault(e.Id);
            var (layers, material, usage) = MaterialOf(e.Id, type?.Id);
            var storey = StoreyFor(e.Id) ?? defaultStorey;
            // IfcSpace: LongName [7], CompositionType [8], PredefinedType [9].
            var space = e.Type == "IFCSPACE";
            var predefined = space ? (e.Args.Count > 9 ? Enum(e[9]) : null) : e.Args.Count > 8 && e.Type is not ("IFCDOOR" or "IFCWINDOW") ? Enum(e[8]) : null;
            // A space with no vertical prism (a B-rep whose floor did not read as one, only its FootPrint, no shape): its outline from its curve or its floor.
            var unswept = space && !prisms.Any(p => p.Vertical && p.Height > 1e-3);
            var axis = model.AxisCurve(e.Id);
            Vec2? origin = null, dir = null;
            if (axis is { Count: >= 2 } && new Vec2(axis[^1].X - axis[0].X, axis[^1].Y - axis[0].Y) is { Length: > 1e-3 } d)
            {
                origin = new Vec2(axis[0].X, axis[0].Y); dir = d.Normalized();
            }
            List<ForeignPart>? parts = null;
            foreach (var part in partsOf?.GetValueOrDefault(e.Id) ?? [])
            {
                var (pl, pm, _) = MaterialOf(part.Id, typeOf?.GetValueOrDefault(part.Id)?.Id);
                (parts ??= []).Add(new ForeignPart(Str(part[0]) ?? "", Str(part[2]), model.Prisms(part.Id, out _), pm ?? pl?.FirstOrDefault().Material,
                    origin is { } o1 && dir is { } d1 ? model.Extents(part.Id, o1, d1) : null,
                    origin is { } o3 && dir is { } d3 ? model.PartProfile(part.Id, o3, d3, s.Catalog.Get<ISolidBooleans>()) : null));
            }
            return new ForeignElement(Str(e[0]) ?? "", cls, predefined, Str(e[2]), Str(e[4]), storey, prisms, why, openings,
                type == null ? null : Str(type[2]), type == null ? null : Str(type[0]), layers, material, PropertiesJson(e.Id), Intent: SourceIntent(e.Id),
                Axis: axis, Box: prisms.Count == 0 || unswept ? model.Bounds(e.Id) : null, Usage: usage, Parts: parts,
                Extents: origin is { } o2 && dir is { } d2 ? model.Extents(e.Id, o2, d2) : null,
                LongName: space && e.Args.Count > 7 ? Str(e[7]) : null,
                Footprint: unswept ? model.FootprintLoops(e.Id) ?? Footprint(e.Id)
                    // A wall whose body is not one plain prism (a boolean cuts it, its ends trimmed or its top under a roof; several bodies, no prism): its footprint as cut, for its joins.
                    : cls is IfcClass.Wall or "IfcWallStandardCase" && !(prisms.Count == 1 && prisms[0].Vertical && !prisms[0].Clipped) ? Footprint(e.Id, s.Catalog.Get<ISolidBooleans>()) : null,
                OtherVoids: otherVoided.Contains(e.Id));
        }

        /// <summary>
        /// A body's outline in plan from its triangles, when it is no prism: the
        /// edges of its triangles lying at its lowest level (its floor; slivers
        /// of nearly collinear points too, so their edges pair up) that only one
        /// such triangle has, chained into loops (the outline and its holes);
        /// with <paramref name="booleans"/>, of the body as its booleans cut it.
        /// </summary>
        List<List<Vec2>>? Footprint(int product, ISolidBooleans? booleans = null)
        {
            var (body, _) = model.Shape(product, booleans);
            var edges = new Dictionary<(long, long, long, long), (Vec2 A, Vec2 B, int N)>();
            static (long, long) K(Vec2 p) => ((long)Math.Round(p.X * 1e5), (long)Math.Round(p.Y * 1e5));
            var low = double.MaxValue;
            foreach (var (mesh, _) in body) foreach (var v in mesh.V) low = Math.Min(low, v.Z);
            foreach (var (mesh, _) in body)
                foreach (var (a, b, c) in mesh.T)
                {
                    var (pa, pb, pc) = (mesh.V[a], mesh.V[b], mesh.V[c]);
                    if (Math.Max(pa.Z, Math.Max(pb.Z, pc.Z)) > low + 0.01) continue;
                    foreach (var (p, q) in new[] { (pa, pb), (pb, pc), (pc, pa) })
                    {
                        var (u, w) = (new Vec2(p.X, p.Y), new Vec2(q.X, q.Y));
                        var (ku, kw) = (K(u), K(w));
                        var key = ku.CompareTo(kw) < 0 ? (ku.Item1, ku.Item2, kw.Item1, kw.Item2) : (kw.Item1, kw.Item2, ku.Item1, ku.Item2);
                        edges[key] = edges.TryGetValue(key, out var x) ? x with { N = x.N + 1 } : (u, w, 1);
                    }
                }
            var open = edges.Values.Where(x => x.N == 1).Select(x => (x.A, x.B)).ToList();
            if (open.Count < 3) return null;
            var loops = new List<List<Vec2>>();
            while (open.Count > 0)
            {
                var (a0, b0) = open[0];
                open.RemoveAt(0);
                var loop = new List<Vec2> { a0 };
                var cur = b0;
                for (var guard = 0; guard < 100_000 && K(cur) != K(a0); guard++)
                {
                    var i = open.FindIndex(x => K(x.A) == K(cur) || K(x.B) == K(cur));
                    if (i < 0) break;
                    loop.Add(cur);
                    cur = K(open[i].A) == K(cur) ? open[i].B : open[i].A;
                    open.RemoveAt(i);
                }
                if (K(cur) == K(a0) && loop.Count >= 3) loops.Add(Footprints.Clean(loop));
            }
            return loops.Count > 0 ? [.. loops.OrderByDescending(l => Math.Abs(Polygon2.SignedArea(l)))] : null;
        }

        static bool Defined(string? v) => v is { Length: > 0 } and not "NOTDEFINED";

        /// <summary>
        /// How a door or window operates: its own OperationType/PartitioningType (IFC4 [11], with
        /// the user-defined text [12]), else its type's ([10], [12]), else an IFC2X3 style's
        /// (a door style's [8], a window style's [9]).
        /// </summary>
        (string? Operation, string? UserDefined) Operation(StepEntity filler, StepEntity? type)
        {
            if (filler.Args.Count > 12 && Enum(filler[11]) is { } own && Defined(own)) return (own, Str(filler[12]));
            if (type is { Type: "IFCDOORTYPE" or "IFCWINDOWTYPE" } && type.Args.Count > 12 && Enum(type[10]) is { } typed && Defined(typed)) return (typed, Str(type[12]));
            if (type is { Type: "IFCDOORSTYLE" } && Enum(type[8]) is { } ds && Defined(ds)) return (ds, null);
            if (type is { Type: "IFCWINDOWSTYLE" } && Enum(type[9]) is { } ws && Defined(ws)) return (ws, null);
            return (null, null);
        }

        /// <summary>A door's or window's panels as its type (or itself) describes them: IfcDoorPanelProperties, IfcWindowPanelProperties.</summary>
        List<IfcJoineryPanel>? Panels(StepEntity filler, StepEntity? type)
        {
            var sets = (type != null && type.Args.Count > 5 ? Items(type[5]) : []).Concat((definitions.GetValueOrDefault(filler.Id) ?? []).Select(f.Entities.GetValueOrDefault).OfType<StepEntity>());
            List<IfcJoineryPanel>? o = null;
            string[]? own = null;
            foreach (var p in sets)
            {
                if (p.Type == "IFCDOORPANELPROPERTIES" && Enum(p[5]) is { } dop)
                    (o ??= []).Add(new IfcJoineryPanel(dop, Enum(p[7]) ?? "NOTDEFINED", p[6] is null ? null : Num(p[6])));
                else if (p.Type == "IFCWINDOWPANELPROPERTIES" && Enum(p[4]) is { } wop)
                    (o ??= []).Add(new IfcJoineryPanel(wop, Enum(p[5]) ?? "NOTDEFINED", null));
                // Lapin's own terms for a door's panels (forum topic 34): a sash's window operation, a lift-and-slide leaf's.
                else if (p.Type == "IFCPROPERTYSET" && Str(p[2]) == IfcJoineryType.PropertySet)
                    foreach (var prop in Items(p[4]))
                        if (prop.Type == "IFCPROPERTYSINGLEVALUE" && Str(prop[0]) == "PanelOperations" && prop[2] is StepTyped { Value: string text })
                            own = text.Split(';', StringSplitOptions.TrimEntries);
            }
            if (o != null && own != null && own.Length == o.Count && own.All(x => x.Length > 0))
                o = [.. o.Select((x, i) => x with { Operation = own[i] })];
            return o;
        }

        /// <summary>The constituents of the material constituent set the file associates to an object (or its type): each its name and its material's; null without one.</summary>
        List<(string Name, string Material)>? Constituents(int id, int? typeId)
        {
            var mat = materialOf?.GetValueOrDefault(id) is { Type: "IFCMATERIALCONSTITUENTSET" } own ? own
                : typeId != null && materialOf?.GetValueOrDefault(typeId.Value) is { Type: "IFCMATERIALCONSTITUENTSET" } typed ? typed : null;
            if (mat == null) return null;
            var o = new List<(string, string)>();
            foreach (var c in Items(mat[2]))
                if (Str(c[0]) is { Length: > 0 } name && f.Get(c[2]) is { Type: "IFCMATERIAL" } m && Str(m[0]) is { Length: > 0 } material) o.Add((name, material));
            return o.Count > 0 ? o : null;
        }

        /// <summary>What the file associates as material to an object (or its type): a layer set (with its usage, when the object has one), or one material.</summary>
        (List<(string Material, double Thickness, bool Core)>? Layers, string? Material, (bool Negative, double Offset)? Usage) MaterialOf(int id, int? typeId)
        {
            var mat = materialOf?.GetValueOrDefault(id) ?? (typeId == null ? null : materialOf?.GetValueOrDefault(typeId.Value));
            if (mat == null) return (null, null, null);
            var set = mat.Type == "IFCMATERIALLAYERSETUSAGE" ? f.Get(mat[0]) : mat.Type == "IFCMATERIALLAYERSET" ? mat : null;
            if (set != null)
            {
                var layers = Items(set[0]).Select(l => (Str(f.Get(l[0])?[0]) ?? "Material", Length(l[1]), Str(l[5]) == "Core")).ToList();
                var usage = mat.Type == "IFCMATERIALLAYERSETUSAGE" ? (Enum(mat[2]) == "NEGATIVE", Length(mat[3])) : ((bool, double)?)null;
                return (layers, null, usage);
            }
            // A beam's or a column's (IfcOpenShell, Revit, Tekla): a profile set, through its usage (tapering or not) on the occurrence; its first profile's material.
            var profiles = mat.Type is "IFCMATERIALPROFILESETUSAGE" or "IFCMATERIALPROFILESETUSAGETAPERING" ? f.Get(mat[0]) : mat.Type == "IFCMATERIALPROFILESET" ? mat : null;
            if (profiles != null)
                return (null, Items(profiles[2]).Select(p => f.Get(p[2])).FirstOrDefault(m => m?.Type == "IFCMATERIAL") is { } pm ? Str(pm[0]) : null, null);
            if (mat.Type == "IFCMATERIAL") return (null, Str(mat[0]), null);
            if (mat.Type == "IFCMATERIALLIST" && Items(mat[0]).FirstOrDefault() is { } m0) return (null, Str(m0[0]), null);
            if (mat.Type == "IFCMATERIALCONSTITUENTSET" && Items(mat[2]).FirstOrDefault() is { } c0 && f.Get(c0[2]) is { } cm) return (null, Str(cm[0]), null);
            return (null, null, null);
        }
    }
}
