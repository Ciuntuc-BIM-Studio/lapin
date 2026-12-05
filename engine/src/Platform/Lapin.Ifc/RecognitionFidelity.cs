using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Model;
using Lapin.Platform;

namespace Lapin.Ifc;

/// <summary>
/// How recognition is checked against the file (docs/spec-ifc.md, Poarta de fidelitate): <see cref="Mode"/> "enforce" (the
/// default since decision 364: every recognised element measured against the file's own body, one that differs by more than
/// the tolerances comes in as the reference it would have been), "report" (measured, the import unchanged) or "off". <see cref="Mm"/>: the most
/// the bounding box and the base outline may be off, in millimetres; <see cref="Volume"/>: the most the volume may be off,
/// relative (0.005 is 0.5 %). <see cref="Joins"/>: an element that differs only in plan where it joins others (its end run on
/// into the wall it meets, or mitred where the file butts) passes when it and the elements it joins keep their volume together.
/// </summary>
public sealed record FidelityOptions(string Mode = FidelityOptions.Enforce, double Mm = 1.0, double Volume = 0.005, bool Joins = true)
{
    public const string Off = "off", Report = "report", Enforce = "enforce";
    public static readonly FidelityOptions Default = new();

    public bool On => Mode != Off;
    public bool Enforcing => Mode == Enforce;

    /// <summary>A mode as the user typed it: "off" and "report" as such, anything else the default enforce.</summary>
    public static string ModeOf(string? text) => text?.Trim().ToLowerInvariant() switch { Off => Off, Report => Report, _ => Enforce };
}

/// <summary>
/// One recognised element measured against the file's body: the native element's solid (as the views build it, its
/// openings cut) and the body the file gives it (its openings cut, as the reference would have been). <see cref="Volume"/>:
/// (native − file) / file, the volumes themselves in m³; <see cref="BoxMm"/>: the largest difference of the two bounding
/// boxes' sides, at <see cref="BoxSide"/> (top, base, plan); <see cref="OutlineMm"/>: the Hausdorff distance between the two
/// base outlines in plan. <see cref="JoinedTo"/>: the elements it is joined to (IfcRelConnectsPathElements);
/// <see cref="ByJoin"/>: it differs alone, in plan at its joins, and passes with them (<see cref="FidelityOptions.Joins"/>).
/// Not <see cref="Measured"/> when there was nothing to compare (no native body, no file body, an element absorbed into
/// another), with why in <see cref="Reason"/>.
/// </summary>
public sealed record FidelityCheck(string Id, string IfcClass, string Class, string? Name, bool Measured, bool Pass,
    double? Volume, double? BoxMm, string? BoxSide, double? OutlineMm, string? Reason, string? Cause, string Source = "ifc", bool Reverted = false,
    double? FileVolume = null, double? NativeVolume = null, IReadOnlyList<string>? JoinedTo = null, bool InPlanOnly = false, bool ByJoin = false,
    double? FacetMm = null, double? ShapeMm = null)
{
    public JsonObject ToJson()
    {
        var o = new JsonObject { ["id"] = Id, ["ifcClass"] = IfcClass, ["class"] = Class, ["name"] = Name, ["measured"] = Measured, ["pass"] = Pass };
        if (Volume is { } v) o["volume"] = Math.Round(v, 6);
        if (FileVolume is { } fv) o["fileM3"] = Math.Round(fv, 6);
        if (NativeVolume is { } nv) o["nativeM3"] = Math.Round(nv, 6);
        if (BoxMm is { } b) o["boxMm"] = Math.Round(b, 2);
        if (BoxSide != null) o["boxSide"] = BoxSide;
        if (OutlineMm is { } l) o["outlineMm"] = Math.Round(l, 2);
        if (Reason != null) o["reason"] = Reason;
        if (Cause != null) o["cause"] = Cause;
        if (JoinedTo is { Count: > 0 } j) o["joinedTo"] = new JsonArray([.. j.Select(x => (JsonNode)x)]);
        if (ByJoin) o["byJoin"] = true;
        if (FacetMm is { } fm) o["facetMm"] = Math.Round(fm, 2);
        if (ShapeMm is { } sm) o["shapeMm"] = Math.Round(sm, 2);
        if (Source != "ifc") o["source"] = Source;
        if (Reverted) o["reverted"] = true;
        return o;
    }
}

/// <summary>What the gate found for one import: every check, how many were made references again (enforce), and what it cost.</summary>
public sealed record FidelityReport(FidelityOptions Options, IReadOnlyList<FidelityCheck> Checks, int Reverted, double Milliseconds)
{
    public int Measured => Checks.Count(c => c.Measured);
    public int Failed => Checks.Count(c => c.Measured && !c.Pass);
    public int ByJoin => Checks.Count(c => c.Measured && c.ByJoin);

    /// <summary>Two reports as one (the file's elements, then those recognised from their triangles).</summary>
    public FidelityReport Then(FidelityReport? more) => more == null ? this
        : new(Options, [.. Checks, .. more.Checks], Reverted + more.Reverted, Milliseconds + more.Milliseconds);

    public JsonObject ToJson()
    {
        var byClass = new JsonObject();
        foreach (var g in Checks.Where(c => c.Measured).GroupBy(c => c.IfcClass).OrderByDescending(g => g.Count()))
            byClass[g.Key] = new JsonObject { ["measured"] = g.Count(), ["failed"] = g.Count(c => !c.Pass), ["byJoin"] = g.Count(c => c.ByJoin) };
        var measured = Checks.Where(c => c.Measured).ToList();
        return new JsonObject
        {
            ["mode"] = Options.Mode, ["mm"] = Options.Mm, ["volume"] = Options.Volume, ["joins"] = Options.Joins,
            ["measured"] = Measured, ["failed"] = Failed, ["byJoin"] = ByJoin, ["notMeasured"] = Checks.Count - Measured, ["reverted"] = Reverted,
            ["fileM3"] = Math.Round(measured.Sum(c => c.FileVolume ?? 0), 3), ["nativeM3"] = Math.Round(measured.Sum(c => c.NativeVolume ?? 0), 3),
            ["ms"] = Math.Round(Milliseconds, 1), ["byClass"] = byClass,
            ["elements"] = new JsonArray([.. Checks.Select(c => (JsonNode)c.ToJson())]),
        };
    }

    /// <summary>The line the import's notes carry.</summary>
    public string Note()
    {
        var head = $"Fidelity ({Options.Mode}, {Options.Mm:0.###} mm, {Options.Volume * 100:0.###} %): {Measured} recognised element(s) measured against the file's bodies";
        var joins = ByJoin > 0 ? $"{ByJoin} of them differing only where they join others, with them" : null;
        if (Failed == 0) return head + (joins != null ? $", all within ({joins})." : ", all within.");
        var causes = Checks.Where(c => c.Measured && !c.Pass).GroupBy(c => c.Cause ?? "other").OrderByDescending(g => g.Count()).Take(3)
            .Select(g => $"{g.Count()}: {g.Key}");
        var tail = Options.Enforcing ? $"; {Reverted} brought as references instead" : "; they stay native (report only)";
        return $"{head}, {Failed} differ ({string.Join("; ", causes)}){tail}{(joins != null ? $"; within: {joins}" : "")}.";
    }
}

/// <summary>
/// The fidelity gate's measures (docs/spec-ifc.md, Poarta de fidelitate): a recognised element's native solid against the
/// body the file gives it, by volume, bounding box and base outline. Cheap: triangles only, booleans only where the cut
/// order takes something out of the native element (<see cref="CutAsNative"/>).
/// </summary>
public static class RecognitionFidelity
{
    /// <summary>A native element's geometry as the views build it (its producer, then the filters); null when it has none or its build fails.</summary>
    public static ElementGeometry? NativeGeometry(Entity e, IModelView model, IServices services)
    {
        if (services.Get<IGeometryProducers>()?.Geometry(e.Class) is not { } producer) return null;
        try
        {
            var g = producer(e, model, services);
            if (g != null) foreach (var f in services.All<IGeometryFilter>()) g = f.Apply(e, g, model, services) ?? g;
            return g;
        }
        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException or IndexOutOfRangeException or NullReferenceException) { return null; }
    }

    /// <summary>The elements one is joined to (IfcRelConnectsPathElements, either side).</summary>
    public static List<string> JoinedTo(IModelView model, string id) =>
        [.. model.RelationsOf(id, IfcClass.RelConnectsPathElements).SelectMany(r => r.Related.Prepend(r.Relating)).Where(x => x != id).Distinct()];

    /// <summary>
    /// The file's body cut as the native element is by the project's cut order (docs/spec-ifc.md, Poarta de fidelitate):
    /// the envelopes of the elements ranked over it that reach into it (a slab over a wall's head, a column through it; never
    /// one joined to it) taken out of each of its meshes. The model counts what two elements share once, in the one ranked
    /// higher, where the file's own bodies count it in both: measured so, the two are compared like with like. The body as
    /// it was when nothing reaches into it, or a mesh that cannot be made a solid.
    /// </summary>
    public static List<MeshBuilder> CutAsNative(Entity native, IModelView model, List<MeshBuilder> file, ICutters cutters, ISolidBooleans booleans)
    {
        var bodies = file.Where(x => x.T.Count > 0).ToList();
        if (bodies.Count == 0) return file;
        var (min, max) = Box(bodies);
        IReadOnlyList<Solid> by;
        try { by = cutters.For(native, model, (min, max)); }
        catch (Exception ex) when (ex is ModelException or InvalidOperationException or ArgumentException or CommandException) { return file; }
        if (by.Count == 0) return file;
        var o = new List<MeshBuilder>();
        foreach (var mesh in bodies)
        {
            var w = mesh.Welded();
            if (SolidFromMesh.Build(w.V, w.T) is not { } solid) return file;
            try
            {
                if (booleans.Difference(solid, by) is { } cut) o.Add(MeshBuilder.FromSolid(cut));
            }
            catch (InvalidOperationException) { return file; }
        }
        return o;
    }

    /// <summary>The types an import made that no element of the model is of any more (their elements made references again by the gate), gone with their layer sets.</summary>
    public static void DropUnusedTypes(IEdit edit, RecognitionContext ctx)
    {
        foreach (var t in ctx.CreatedTypes.ToList())
            if (edit.Model.Get(t) != null && !edit.Model.RelatedOf(t, IfcClass.RelDefinesByType).Any())
            {
                if (LayerSets.Of(edit.Model, t) is { } set) edit.Remove(set.Id);
                edit.Remove(t);
                ctx.CreatedTypes.Remove(t);
            }
    }

    /// <summary>A geometry's parts as triangle meshes (a mesh part's own triangles, a solid's faces triangulated).</summary>
    public static List<MeshBuilder> Meshes(ElementGeometry? g)
    {
        var o = new List<MeshBuilder>();
        foreach (var p in g?.Parts ?? [])
        {
            if (p.Mesh is { } m)
            {
                var b = new MeshBuilder();
                for (var i = 0; i + 2 < m.Xyz.Length; i += 3) b.V.Add(new Vec3(m.Xyz[i], m.Xyz[i + 1], m.Xyz[i + 2]));
                for (var i = 0; i + 2 < m.Tris.Length; i += 3) b.T.Add((m.Tris[i], m.Tris[i + 1], m.Tris[i + 2]));
                o.Add(b);
            }
            else if (p.Solid.Faces.Length > 0) o.Add(MeshBuilder.FromSolid(p.Solid));
        }
        return o;
    }

    /// <summary>The parts a door or window is measured by (decision 970), in this order.</summary>
    public static readonly string[] JoineryRoles = ["frame", "lining", "architrave", "board", "shutters", "sash", "leaf", "glass"];

    /// <summary>
    /// A door or window measured by its parts (docs/plan-bim-bridge.md AC1, the user's choice (b) of 02.12.2026): each of its frame,
    /// sash or leaf and glass, as the file's body was read (<paramref name="file"/>: each part with its role) and as the native
    /// element's parts are keyed, must stand where the file's does, its box within the gate's millimetres on every side; the
    /// finer profiles may differ, and the volume is said, not gated. A role one has and the other has not fails it. Handles and
    /// other hardware are left out of both.
    /// <para><paramref name="shape"/> (decision 1184, a curtain wall's door): where the parts pass, their bodies compared too, as the gate
    /// compares a whole element's (decision 1181): the measured parts of each, boolean differences both ways, within the gate's millimetres.</para>
    /// </summary>
    public static FidelityCheck CheckParts(string id, string ifcClass, string cls, string? name, IReadOnlyList<(string Role, MeshBuilder Mesh)> file, ElementGeometry? native,
        FidelityOptions o, string source = "ifc", ISolidBooleans? shape = null)
    {
        var fv = file.Where(x => x.Mesh.T.Count > 0).ToList();
        var np = (native?.Parts ?? []).Where(p => p.Solid.Faces.Length > 0).ToList();
        if (fv.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the file gives it no body", null, source);
        if (np.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the native element has no body", null, source);
        var fails = new List<string>();
        var worst = (D: 0.0, Role: (string?)null);
        foreach (var role in JoineryRoles)
        {
            var f = fv.Where(x => x.Role == role).Select(x => x.Mesh).ToList();
            var n = np.Where(p => p.Key == role).Select(p => MeshBuilder.FromSolid(p.Solid)).ToList();
            if (f.Count == 0 && n.Count == 0) continue;
            if (f.Count == 0 || n.Count == 0) { fails.Add(f.Count == 0 ? $"a {role} the file has not" : $"no {role} where the file has one"); continue; }
            var (a0, a1) = Box(f);
            var (b0, b1) = Box(n);
            var d = new[] { a0.X - b0.X, a0.Y - b0.Y, a0.Z - b0.Z, a1.X - b1.X, a1.Y - b1.Y, a1.Z - b1.Z }.Max(Math.Abs);
            if (d > worst.D) worst = (d, role);
            if (d * 1000 > o.Mm) fails.Add($"its {role} {d * 1000:0.#} mm off");
        }
        var measured = fv.Where(x => JoineryRoles.Contains(x.Role)).Select(x => x.Mesh.Welded()).ToList();
        var at = Box(measured).Min;
        var fileVolume = measured.Sum(m => Math.Abs(SignedVolume(m, at)));
        var nativeVolume = np.Where(p => JoineryRoles.Contains(p.Key)).Select(p => MeshBuilder.FromSolid(p.Solid)).Sum(m => Math.Abs(SignedVolume(m, at)));
        double? volume = measured.All(m => m.Closed()) && fileVolume > 1e-9 ? (nativeVolume - fileVolume) / fileVolume : null;
        double? shapeMm = null;
        if (fails.Count == 0 && shape != null)
        {
            var nativeMeasured = np.Where(p => JoineryRoles.Contains(p.Key)).Select(p => MeshBuilder.FromSolid(p.Solid)).ToList();
            if (ShapeApart(measured, nativeMeasured, at, shape, o.Mm / 2000) is { } apart)
            {
                shapeMm = apart * 1000;
                if (shapeMm > o.Mm) fails.Add($"its parts' shape {shapeMm:0.#} mm apart");
            }
        }
        var pass = fails.Count == 0;
        var said = volume is { } v ? $"volume {(v > 0 ? "+" : "")}{v * 100:0.##} % (its profiles' own; a door or window is measured by its parts)" : "measured by its parts";
        return new(id, ifcClass, cls, name, true, pass, volume, worst.D * 1000, pass ? null : worst.Role, null,
            pass ? said : string.Join("; ", fails), pass ? null : "a door or window whose parts stand otherwise than the file's (its frame, sash, leaf or glass)", source,
            FileVolume: fileVolume, NativeVolume: nativeVolume, ShapeMm: shapeMm);
    }

    /// <summary>
    /// A curtain wall measured by its parts (decision 979, as doors and windows are, decision 971): in the wall's frame (along
    /// <paramref name="dir"/>, across it, up), its whole box; each of the file's panels (its thinnest bodies) against the native panel
    /// standing where it does, box for box; each of the file's frames against the native member it lies in, the same across the wall
    /// and as wide. How members meet (which runs through) is the program's own and not compared; the volume is said, not gated.
    /// </summary>
    public static FidelityCheck CheckCurtain(string id, string ifcClass, string cls, string? name, IReadOnlyList<MeshBuilder> file, ElementGeometry? native, Vec2 dir, FidelityOptions o, string source = "ifc")
    {
        var fv = file.Where(m => m.T.Count > 0).ToList();
        var np = (native?.Parts ?? []).Where(p => p.Solid.Faces.Length > 0).ToList();
        if (fv.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the file gives it no body", null, source);
        if (np.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the native element has no body", null, source);
        var left = new Vec2(-dir.Y, dir.X);
        (double U0, double U1, double N0, double N1, double Z0, double Z1) Box(IEnumerable<Vec3> vs)
        {
            var l = vs.ToList();
            return (l.Min(v => Vec2.Dot(v.Xy, dir)), l.Max(v => Vec2.Dot(v.Xy, dir)), l.Min(v => Vec2.Dot(v.Xy, left)), l.Max(v => Vec2.Dot(v.Xy, left)), l.Min(v => v.Z), l.Max(v => v.Z));
        }
        double Off((double U0, double U1, double N0, double N1, double Z0, double Z1) a, (double U0, double U1, double N0, double N1, double Z0, double Z1) b) =>
            new[] { a.U0 - b.U0, a.U1 - b.U1, a.N0 - b.N0, a.N1 - b.N1, a.Z0 - b.Z0, a.Z1 - b.Z1 }.Max(Math.Abs);
        var fails = new List<string>();
        var worst = 0.0;
        void Note(double d, string what) { worst = Math.Max(worst, d); if (d * 1000 > o.Mm) fails.Add($"{what} {d * 1000:0.#} mm off"); }
        Note(Off(Box(fv.SelectMany(m => m.V)), Box(np.SelectMany(p => p.Solid.Vertices))), "its box");
        var fileBoxes = fv.Select(m => Box(m.V)).ToList();
        var thin = fileBoxes.Min(b => b.N1 - b.N0);
        var filePanels = fileBoxes.Where(b => b.N1 - b.N0 <= thin + 1e-4).OrderBy(b => b.U0 + b.U1).ThenBy(b => b.Z0 + b.Z1).ToList();
        var nativePanels = np.Where(p => (p.Key ?? "").StartsWith("panel", StringComparison.Ordinal)).Select(p => Box(p.Solid.Vertices)).OrderBy(b => b.U0 + b.U1).ThenBy(b => b.Z0 + b.Z1).ToList();
        if (filePanels.Count != nativePanels.Count) fails.Add($"{nativePanels.Count} panels where the file has {filePanels.Count}");
        else for (var i = 0; i < filePanels.Count; i++) Note(Off(filePanels[i], nativePanels[i]), "a panel");
        var nativeFrames = np.Where(p => !(p.Key ?? "").StartsWith("panel", StringComparison.Ordinal)).Select(p => Box(p.Solid.Vertices)).ToList();
        foreach (var f in fileBoxes.Where(b => b.N1 - b.N0 > thin + 1e-4))
        {
            var (cu, cz) = ((f.U0 + f.U1) / 2, (f.Z0 + f.Z1) / 2);
            var host = nativeFrames.Where(n => cu >= n.U0 - 1e-6 && cu <= n.U1 + 1e-6 && cz >= n.Z0 - 1e-6 && cz <= n.Z1 + 1e-6).ToList();
            if (host.Count == 0) { fails.Add("a frame where it has no member"); continue; }
            var upright = f.Z1 - f.Z0 > f.U1 - f.U0;
            var best = host.Min(n => Math.Max(Math.Max(Math.Abs(f.N0 - n.N0), Math.Abs(f.N1 - n.N1)),
                upright ? Math.Max(Math.Abs(f.U0 - n.U0), Math.Abs(f.U1 - n.U1)) : Math.Max(Math.Abs(f.Z0 - n.Z0), Math.Abs(f.Z1 - n.Z1))));
            Note(best, "a frame");
        }
        var welded = fv.Select(m => m.Welded()).ToList();
        var at = welded.SelectMany(m => m.V).Aggregate((a, b) => new Vec3(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)));
        var fileVolume = welded.Sum(m => Math.Abs(SignedVolume(m, at)));
        var nativeVolume = np.Select(p => MeshBuilder.FromSolid(p.Solid)).Sum(m => Math.Abs(SignedVolume(m, at)));
        var pass = fails.Count == 0;
        var said = $"measured by its parts (its box, its panels, its frames' sections and places; how its members meet is its program's own); volume {(fileVolume > 1e-9 ? $"{(nativeVolume - fileVolume) / fileVolume * 100:+0.##;-0.##;0} %" : "not read")}";
        return new(id, ifcClass, cls, name, true, pass, null, worst * 1000, pass ? null : "parts", null, pass ? said : string.Join("; ", fails.Distinct()),
            pass ? null : "a curtain wall whose panels or frames stand otherwise than the file's", source, FileVolume: fileVolume, NativeVolume: nativeVolume);
    }

    /// <summary>How many separate pieces a welded mesh is made of (triangles sharing a vertex are one piece).</summary>
    static int Components(MeshBuilder m)
    {
        var parent = Enumerable.Range(0, m.V.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        void Join(int a, int b) { var (ra, rb) = (Find(a), Find(b)); if (ra != rb) parent[ra] = rb; }
        foreach (var (a, b, c) in m.T) { Join(a, b); Join(b, c); }
        return m.T.Select(t => Find(t.A)).Distinct().Count();
    }

    /// <summary>
    /// A stair measured by its parts (decision 981, the user's choice of 02.12.2026, as doors and windows are): its structure (the file's
    /// largest body), its tread boards and its riser boards (the file's bodies thin along <paramref name="dir"/>), each role's box within
    /// the gate's millimetres, as many boards of each as the file has, the structure's volume within the gate's share (its profile:
    /// steps, waist, foot); the boards' volume said, not gated.
    /// </summary>
    public static FidelityCheck CheckStair(string id, string ifcClass, string cls, string? name, IReadOnlyList<MeshBuilder> file, ElementGeometry? native, Vec2 dir, FidelityOptions o, string source = "ifc")
    {
        var fv = file.Where(m => m.T.Count > 0).ToList();
        var np = (native?.Parts ?? []).Where(p => p.Solid.Faces.Length > 0).ToList();
        if (fv.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the file gives it no body", null, source);
        if (np.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the native element has no body", null, source);
        double Along(MeshBuilder m) => m.V.Max(v => Vec2.Dot(v.Xy, dir)) - m.V.Min(v => Vec2.Dot(v.Xy, dir));
        var structure = fv.MaxBy(m => m.V.Count)!;
        var rest = fv.Where(m => m != structure).ToList();
        var fileRisers = rest.Where(m => Along(m) < 0.03).ToList();
        var fileTreads = rest.Where(m => Along(m) >= 0.03).ToList();
        var roles = new (string Role, List<MeshBuilder> File, List<MeshBuilder> Native)[]
        {
            ("structure", [structure], [.. np.Where(p => (p.Key ?? "").StartsWith("flight", StringComparison.Ordinal)).Select(p => MeshBuilder.FromSolid(p.Solid))]),
            ("treads", fileTreads, [.. np.Where(p => p.Key == "finish").Select(p => MeshBuilder.FromSolid(p.Solid))]),
            ("risers", fileRisers, [.. np.Where(p => p.Key == "risers").Select(p => MeshBuilder.FromSolid(p.Solid))]),
        };
        var fails = new List<string>();
        var worst = (D: 0.0, Role: (string?)null);
        foreach (var (role, f, n) in roles)
        {
            if (f.Count == 0 && n.Count == 0) continue;
            if (f.Count == 0 || n.Count == 0) { fails.Add(f.Count == 0 ? $"{role} the file has not" : $"no {role} where the file has some"); continue; }
            var (a0, a1) = Box(f);
            var (b0, b1) = Box(n);
            var dd = new[] { a0.X - b0.X, a0.Y - b0.Y, a0.Z - b0.Z, a1.X - b1.X, a1.Y - b1.Y, a1.Z - b1.Z }.Max(Math.Abs);
            if (dd > worst.D) worst = (dd, role);
            if (dd * 1000 > o.Mm) fails.Add($"its {role} {dd * 1000:0.#} mm off");
        }
        // As many boards as the file's: the native boards are one solid each kind, counted by their separate pieces' tops.
        static int Pieces(IEnumerable<MeshBuilder> ms) => ms.Sum(m => Components(m.Welded()));
        if (fileTreads.Count > 0 && Pieces(roles[1].Native) is var nt && nt != fileTreads.Count) fails.Add($"{nt} treads where the file has {fileTreads.Count}");
        if (fileRisers.Count > 0 && Pieces(roles[2].Native) is var nr && nr != fileRisers.Count) fails.Add($"{nr} risers where the file has {fileRisers.Count}");
        var at = Box(fv).Min;
        var sw = structure.Welded();
        var fileStructure = Math.Abs(SignedVolume(sw, at));
        var nativeStructure = roles[0].Native.Sum(m => Math.Abs(SignedVolume(m, at)));
        double? sv = sw.Closed() && fileStructure > 1e-9 ? (nativeStructure - fileStructure) / fileStructure : null;
        if (sv is { } v && Math.Abs(v) > o.Volume) fails.Add($"its structure's volume {(v > 0 ? "+" : "")}{v * 100:0.##} %");
        var fileVolume = fv.Sum(m => Math.Abs(SignedVolume(m.Welded(), at)));
        var nativeVolume = np.Sum(p => Math.Abs(SignedVolume(MeshBuilder.FromSolid(p.Solid), at)));
        var pass = fails.Count == 0;
        var said = $"measured by its parts (its structure, treads and risers); structure volume {(sv is { } s2 ? $"{s2 * 100:+0.##;-0.##;0} %" : "not read")}, all {(fileVolume > 1e-9 ? $"{(nativeVolume - fileVolume) / fileVolume * 100:+0.##;-0.##;0} %" : "not read")}";
        return new(id, ifcClass, cls, name, true, pass, sv, worst.D * 1000, pass ? null : worst.Role, null, pass ? said : string.Join("; ", fails),
            pass ? null : "a stair whose structure, treads or risers stand otherwise than the file's", source, FileVolume: fileVolume, NativeVolume: nativeVolume);
    }

    /// <summary>
    /// A railing measured by its parts (decision 982, as stairs are): the file's bodies read along <paramref name="dir"/>
    /// (<see cref="RailingFits"/>) as its top rail, handrail, bottom rail, posts and balusters, each role's box within the gate's
    /// millimetres of the native part keyed the same, as many posts and balusters as the file has; brackets and other hardware left
    /// out, the volume said, not gated.
    /// </summary>
    public static FidelityCheck CheckRailing(string id, string ifcClass, string cls, string? name, IReadOnlyList<MeshBuilder> file, ElementGeometry? native, Vec2 dir, FidelityOptions o, string source = "ifc")
    {
        var fv = file.Where(m => m.T.Count > 0).ToList();
        var np = (native?.Parts ?? []).Where(p => p.Solid.Faces.Length > 0).ToList();
        if (fv.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the file gives it no body", null, source);
        if (np.Count == 0) return new(id, ifcClass, cls, name, false, true, null, null, null, null, "the native element has no body", null, source);
        var roles = RailingFits.Roles([.. fv.Select(m => (IReadOnlyList<Vec3>)m.V)], dir);
        if (roles == null) return new(id, ifcClass, cls, name, true, false, null, null, "parts", null, "its body does not read as a railing's parts", "a railing whose parts do not read", source);
        var fails = new List<string>();
        var worst = (D: 0.0, Role: (string?)null);
        foreach (var role in RailingFits.Measured)
        {
            var f = fv.Where((_, i) => roles[i] == role).ToList();
            var n = np.Where(p => p.Key == role).Select(p => MeshBuilder.FromSolid(p.Solid)).ToList();
            if (f.Count == 0 && n.Count == 0) continue;
            if (f.Count == 0 || n.Count == 0) { fails.Add(f.Count == 0 ? $"{role} the file has not" : $"no {role} where the file has some"); continue; }
            var (a0, a1) = Box(f);
            var (b0, b1) = Box(n);
            var dd = new[] { a0.X - b0.X, a0.Y - b0.Y, a0.Z - b0.Z, a1.X - b1.X, a1.Y - b1.Y, a1.Z - b1.Z }.Max(Math.Abs);
            if (dd > worst.D) worst = (dd, role);
            if (dd * 1000 > o.Mm) fails.Add($"its {role} {dd * 1000:0.#} mm off");
            if (role is "posts" or "balusters" or "rail:middle" && n.Sum(m => Components(m.Welded())) is var nc && nc != f.Count) fails.Add($"{nc} {role} where the file has {f.Count}");
        }
        var at = Box(fv).Min;
        var fileVolume = fv.Sum(m => Math.Abs(SignedVolume(m.Welded(), at)));
        var nativeVolume = np.Sum(p => Math.Abs(SignedVolume(MeshBuilder.FromSolid(p.Solid), at)));
        var pass = fails.Count == 0;
        var said = $"measured by its parts (its rails, posts and balusters; its brackets the program's own); volume {(fileVolume > 1e-9 ? $"{(nativeVolume - fileVolume) / fileVolume * 100:+0.##;-0.##;0} %" : "not read")}";
        return new(id, ifcClass, cls, name, true, pass, null, worst.D * 1000, pass ? null : worst.Role, null, pass ? said : string.Join("; ", fails),
            pass ? null : "a railing whose rails, posts or balusters stand otherwise than the file's", source, FileVolume: fileVolume, NativeVolume: nativeVolume);
    }

    /// <summary>The revolution a body is (its meshes together), when it is one (<see cref="Revolutions.Read"/>).</summary>
    public static Revolution? RevolutionOf(IReadOnlyList<MeshBuilder> body)
    {
        var v = new List<Vec3>();
        var t = new List<(int, int, int)>();
        foreach (var m in body) { var off = v.Count; v.AddRange(m.V); t.AddRange(m.T.Select(x => (x.A + off, x.B + off, x.C + off))); }
        return t.Count == 0 ? null : Revolutions.Read(v, t);
    }

    /// <summary>
    /// A solid turned about an axis (decisions 987, 990) measured as any element, in its axis's frame (both bodies turned so its axis
    /// stands upright): the file's facets and Lapin's chords two facetings of one turn, allowed in plan as a curved wall's
    /// (<see cref="ArcFacet"/>, decision 955); its volume within the gate's share.
    /// </summary>
    public static FidelityCheck CheckRevolution(string id, string ifcClass, string cls, string? name, IReadOnlyList<MeshBuilder> file, IReadOnlyList<MeshBuilder> native,
        Revolution rev, FidelityOptions o, string source = "ifc", ISolidBooleans? shape = null)
    {
        var turn = rev.ToUpright();
        List<MeshBuilder> Turned(IReadOnlyList<MeshBuilder> ms) => [.. ms.Select(m => { var b = new MeshBuilder(); foreach (var p in m.V) b.V.Add(turn(p)); b.T.AddRange(m.T); return b; })];
        var (f, n) = (Turned(file), Turned(native));
        return Check(id, ifcClass, cls, name, f, n, o, source: source, facet: ArcFacet(f, n, rev.Origin.Xy), shape: shape);
    }

    /// <summary>
    /// The native element measured against the file's body. <paramref name="clipped"/>: the file's body was cut by a boolean
    /// (a top under a roof or a slope), which says why the two differ when they do; <paramref name="joinedTo"/>: the elements it
    /// is joined to, for <see cref="Settle"/>.
    /// </summary>
    public static FidelityCheck Check(string id, string ifcClass, string cls, string? name, IReadOnlyList<MeshBuilder> file, IReadOnlyList<MeshBuilder> native,
        FidelityOptions o, bool clipped = false, string source = "ifc", IReadOnlyList<string>? joinedTo = null, double facet = 0, ISolidBooleans? shape = null)
    {
        FidelityCheck Unmeasured(string why) => new(id, ifcClass, cls, name, false, true, null, null, null, null, why, null, source);
        var fv = file.Where(m => m.T.Count > 0).ToList();
        var nv = native.Where(m => m.T.Count > 0).ToList();
        if (fv.Count == 0) return Unmeasured("the file gives it no body");
        if (nv.Count == 0) return Unmeasured("the native element has no body");
        var (fMin, fMax) = Box(fv);
        var (nMin, nMax) = Box(nv);
        // Volumes about a point near both (a georeferenced model's coordinates are large).
        var at = fMin;
        var welded = fv.Select(m => m.Welded()).ToList();
        var closed = welded.All(m => m.Closed());
        var fileVolume = welded.Sum(m => Math.Abs(SignedVolume(m, at)));
        var nativeVolume = nv.Sum(m => Math.Abs(SignedVolume(m, at)));
        double? volume = closed && fileVolume > 1e-9 ? (nativeVolume - fileVolume) / fileVolume : null;
        // The boxes: the side furthest apart.
        var sides = new (double D, string Side)[]
        {
            (Math.Abs(nMin.X - fMin.X), "plan"), (Math.Abs(nMax.X - fMax.X), "plan"), (Math.Abs(nMin.Y - fMin.Y), "plan"), (Math.Abs(nMax.Y - fMax.Y), "plan"),
            (Math.Abs(nMin.Z - fMin.Z), "base"), (Math.Abs(nMax.Z - fMax.Z), "top"),
        };
        var (boxD, boxSide) = sides.MaxBy(s => s.D);
        var boxMm = boxD * 1000;
        var fo = BaseOutline(welded, fMin.Z);
        var no = BaseOutline(nv.Select(m => m.Welded()).ToList(), nMin.Z);
        double? outlineMm = fo.Count > 0 && no.Count > 0 ? Hausdorff(fo, no) * 1000 : null;

        // Two facetings of one curve compared (facet: ArcFacet): in plan, that much more between them is the same arc.
        var planMm = o.Mm + Math.Max(0, facet) * 1000;
        double Allowed(string side) => side == "plan" ? planMm : o.Mm;
        var fails = new List<string>();
        if (volume is { } v && Math.Abs(v) > o.Volume) fails.Add($"volume {(v > 0 ? "+" : "")}{v * 100:0.##} %");
        var failing = sides.Where(s => s.D * 1000 > Allowed(s.Side)).OrderByDescending(s => s.D).ToList();
        if (failing.Count > 0)
        {
            (boxD, boxSide) = failing[0];
            boxMm = boxD * 1000;
            fails.Add($"box {boxMm:0.#} mm at the {boxSide}");
        }
        if (outlineMm is { } l && l > planMm) fails.Add($"base outline {l:0.#} mm");
        // The shape (decision 1181): what passes the volume, the box and the base outline is compared body to body, so a face
        // leaning, a step or a recess read in another place than the file's cannot pass. Only where the rest passes (one that
        // fails already fails, and the joins settle as before).
        double? shapeMm = null;
        string? shapeNote = null;
        if (fails.Count == 0 && shape != null && closed)
        {
            if (ShapeApart(welded, nv, at, shape, o.Mm / 2000) is { } apart)
            {
                shapeMm = apart * 1000;
                if (shapeMm > planMm) fails.Add($"shape {shapeMm:0.#} mm apart");
            }
            else shapeNote = "shape not compared: the bodies could not be made solids";
        }
        var pass = fails.Count == 0;
        string? reason = pass ? (volume == null ? "volume not compared: the file's body is not closed" : shapeNote) : string.Join("; ", fails);
        var topOff = Math.Abs(nMax.Z - fMax.Z) * 1000 > o.Mm;
        var baseOff = Math.Abs(nMin.Z - fMin.Z) * 1000 > o.Mm;
        var planOff = sides.Take(4).Any(s => s.D * 1000 > planMm) || outlineMm is { } ol && ol > planMm;
        string? cause = null;
        if (!pass)
        {
            var joined = joinedTo is { Count: > 0 };
            cause =
                baseOff && Math.Abs((nMin.Z - fMin.Z) - (nMax.Z - fMax.Z)) * 1000 <= o.Mm ? "it stands at another level (moved up or down whole: its base is not the file's)"
                : baseOff ? "its base and height are not the file's"
                : topOff ? (clipped ? "its top cut by a boolean in the file (sloped, under a roof), flat in Lapin"
                    : "its top at another height (sloped or stepped in the file, flat in Lapin, or raised or lowered to a roof)")
                : planOff ? (joined ? "in plan at its joins (Lapin's join runs its end on into the wall it meets, or mitres it, where the file's stops)"
                    : clipped ? "in plan: its ends cut by a boolean in the file (trimmed or mitred), squared in Lapin"
                    : "in plan: an end cut, a mitre or an outline read as a rectangle")
                : shapeMm is { } sm && sm > planMm && volume is { } vv && Math.Abs(vv) <= o.Volume
                    ? "the same box, base outline and volume, another shape (a face leaning, a step or a recess placed otherwise than the file's)"
                : "the same box and outline, another volume (openings sized otherwise, lintels, a sloped face or recesses)";
        }
        return new(id, ifcClass, cls, name, true, pass, volume, boxMm, boxMm > Allowed(boxSide) ? boxSide : null, outlineMm, reason, cause, source,
            FileVolume: fileVolume, NativeVolume: nativeVolume, JoinedTo: joinedTo, InPlanOnly: !pass && planOff && !topOff && !baseOff,
            FacetMm: facet > 0 ? facet * 1000 : null, ShapeMm: shapeMm);
    }

    /// <summary>
    /// How far apart two bodies are (decision 1181, the gate's shape check), in metres: the booleans' differences both ways
    /// (<see cref="ISolidBooleans.Apart"/>: what the native body has that the file's has not, and the other way), and of each
    /// difference's corners, edges' middles and triangles' centres the one furthest from the other body's surface. A point of one body that far
    /// outside the other is that far from it, so this never says more than the bodies' Hausdorff distance: a sliver where two faces
    /// lie a fraction of a millimetre apart measures that fraction, a face leaning the other way or a recess in another place its
    /// own depth. A piece of a difference thinner on average than <paramref name="thin"/> (half the gate's millimetres) is a sheet
    /// the booleans leave where two faces coincide to within rounding (0.01 mm in snowdon), however far it reaches, and is no shape;
    /// a wedge as deep as the gate's millimetres is half as thick on average, so none that deep goes unmeasured. Moved near the
    /// origin first (a georeferenced model's coordinates are large). Null when a body is not closed or the booleans fail on it.
    /// </summary>


    internal static double? ShapeApart(IReadOnlyList<MeshBuilder> file, IReadOnlyList<MeshBuilder> native, Vec3 at, ISolidBooleans booleans, double thin)
    {
        List<TriangleMesh>? Moved(IReadOnlyList<MeshBuilder> ms)
        {
            var o = new List<TriangleMesh>();
            foreach (var m in ms)
            {
                var w = m.Welded();
                if (w.T.Count == 0) continue;
                if (!w.Closed()) return null;
                o.Add(new TriangleMesh([.. w.V.Select(p => p - at)], w.T));
            }
            return o.Count == 0 ? null : o;
        }
        if (Moved(file) is not { } f || Moved(native) is not { } n) return null;
        (TriangleMesh AOnly, TriangleMesh BOnly)? apart;
        try { apart = booleans.Apart(n, f); }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IndexOutOfRangeException) { return null; }
        if (apart is not { } d) return null;
        return Math.Max(Farthest(d.AOnly, f, thin), Farthest(d.BOnly, n, thin));
    }

    /// <summary>
    /// A difference's separate pieces (triangles sharing a corner), each with its mean thickness: twice its volume over its area (a
    /// slab's thickness, a wedge's half its widest), so a sheet the booleans leave where two faces coincide tells itself from a piece.
    /// </summary>
    static List<(List<int> Triangles, double Thickness)> Pieces(TriangleMesh m)
    {
        var parent = Enumerable.Range(0, m.Vertices.Count).ToArray();
        int Find(int x) { while (parent[x] != x) x = parent[x] = parent[parent[x]]; return x; }
        foreach (var (a, b, c) in m.Triangles) { parent[Find(a)] = Find(b); parent[Find(b)] = Find(c); }
        var o = new List<(List<int>, double)>();
        foreach (var g in Enumerable.Range(0, m.Triangles.Count).GroupBy(i => Find(m.Triangles[i].A)))
        {
            var list = g.ToList();
            var at = m.Vertices[m.Triangles[list[0]].A];
            double v = 0, area = 0;
            foreach (var i in list)
            {
                var (a, b, c) = m.Triangles[i];
                var (pa, pb, pc) = (m.Vertices[a] - at, m.Vertices[b] - at, m.Vertices[c] - at);
                v += Vec3.Dot(pa, Vec3.Cross(pb, pc)) / 6;
                area += Vec3.Cross(pb - pa, pc - pa).Length / 2;
            }
            o.Add((list, area > 1e-12 ? 2 * Math.Abs(v) / area : 0));
        }
        return o;
    }

    /// <summary>Of a difference's corners, edges' middles and triangles' centres, the furthest from a body's surface (0 for an empty difference).</summary>
    static double Farthest(TriangleMesh piece, IReadOnlyList<TriangleMesh> body, double thin)
    {
        if (piece.Triangles.Count == 0) return 0;
        var pieces = Pieces(piece);
        var tris = new List<Tri>();
        foreach (var m in body)
            foreach (var (a, b, c) in m.Triangles)
                if (Tri.Make(m.Vertices[a], m.Vertices[b], m.Vertices[c]) is { IsDegenerate: false } t) tris.Add(t);
        if (tris.Count == 0) return 0;
        var tree = new TriangleTree(tris);
        var near = new List<Tri>();
        var points = new List<Vec3>();
        foreach (var (a, b, c) in pieces.Where(x => x.Thickness >= thin).SelectMany(x => x.Triangles).Select(i => piece.Triangles[i]))
        {
            points.Add(piece.Vertices[a]);
            var (pa, pb, pc) = (piece.Vertices[a], piece.Vertices[b], piece.Vertices[c]);
            points.Add((pa + pb + pc) * (1.0 / 3));
            points.Add((pa + pb) * 0.5);
            points.Add((pb + pc) * 0.5);
            points.Add((pc + pa) * 0.5);
        }
        double worst = 0;
        foreach (var p in points)
        {
            // Nearer than the worst so far is all that counts: the triangles within that reach, else within a reach four times
            // wider, and so on (a box query finds every triangle a sphere of that radius meets).
            var reach = Math.Max(worst, 1e-4);
            var best = double.MaxValue;
            for (var i = 0; i < 12; i++, reach *= 4)
            {
                near.Clear();
                tree.Query(p - new Vec3(reach, reach, reach), p + new Vec3(reach, reach, reach), Vec3.Zero, near);
                foreach (var t in near) best = Math.Min(best, (Collisions.ClosestOnTriangle(p, t) - p).Length);
                // Within the reach the nearest triangle is among those found: the distance is exact.
                if (best <= reach) break;
            }
            if (best > reach) { best = double.MaxValue; foreach (var t in tris) best = Math.Min(best, (Collisions.ClosestOnTriangle(p, t) - p).Length); }
            worst = Math.Max(worst, best);
        }
        return worst;
    }

    /// <summary>
    /// The allowance in plan for two facetings of one arc (decision 955, <see cref="ArcFacet"/>) for any native element whose
    /// outline in plan Lapin makes of its own chords: a curved element's path (a wall's, a beam's arc), else the arc its module
    /// says its outline follows (<see cref="IPlanArcs"/>: a round column's or pile's section). 0 for any other element, whose
    /// outline is measured as the gate has it. Every gate (IFC, triangles, Archicad) asks this one.
    /// </summary>
    public static double Facet(Entity native, IModelView model, IServices? services, IReadOnlyList<MeshBuilder> file, IReadOnlyList<MeshBuilder> nativeMeshes)
    {
        Vec2? centre = PathCurve.Of(native) is { IsArc: true } arc ? arc.Centre : null;
        if (centre == null && services != null)
            foreach (var a in services.All<IPlanArcs>())
                if (a.Centre(native, model) is { } c) { centre = c; break; }
        return centre is { } at ? ArcFacet(file, nativeMeshes, at) : 0;
    }

    /// <summary>
    /// How far two facetings of one arc in plan may stand apart (decision 955): a file that gives a curved element as flat facets
    /// (Archicad's 3D, an IFC faceted body) and Lapin, which makes the same arc of its own chords (<see cref="Chords"/>), each stray
    /// from the true arc, the file by up to its facets' sagitta, Lapin by <see cref="Chords.Tolerance"/>. The arc is the native
    /// element's (about <paramref name="centre"/>, its faces' radii those its base outline's corners lie on); each segment of the
    /// file's base outline is measured against the face arc it follows, and counted only when it strays from it by no more than
    /// its own sagitta there (a chord of that arc, wherever its corners are set: Archicad sets them outside the arc), so a body
    /// that is not the arc's faceting gets no allowance. The most a counted segment strays, plus Lapin's chord tolerance; 0 when
    /// no segment follows the arc.
    /// </summary>
    public static double ArcFacet(IReadOnlyList<MeshBuilder> file, IReadOnlyList<MeshBuilder> native, Vec2 centre)
    {
        var fv = file.Where(m => m.T.Count > 0).Select(m => m.Welded()).ToList();
        var nv = native.Where(m => m.T.Count > 0).Select(m => m.Welded()).ToList();
        if (fv.Count == 0 || nv.Count == 0) return 0;
        var fo = BaseOutline(fv, Box(fv).Min.Z);
        var no = BaseOutline(nv, Box(nv).Min.Z);
        // The faces' radii: where the native outline's corners lie (Lapin's chords have their corners on the arc).
        var radii = no.SelectMany(s => new[] { s.A, s.B }).Select(p => Math.Round((p - centre).Length, 4)).Distinct().ToList();
        var counts = radii.ToDictionary(r => r, r => no.Count(s => Math.Abs(Math.Round((s.A - centre).Length, 4) - r) < 1e-9 && Math.Abs(Math.Round((s.B - centre).Length, 4) - r) < 1e-9));
        radii = [.. radii.Where(r => counts[r] >= 2)];
        if (radii.Count == 0) return 0;
        double worst = 0;
        var any = false;
        foreach (var (a, b) in fo)
        {
            var half = (b - a).Length / 2;
            if (half < 1e-6) continue;
            double? best = null;
            foreach (var r in radii)
            {
                if (half >= r) continue;
                var sagitta = r - Math.Sqrt(r * r - half * half);
                var off = new[] { a, b, (a + b) * 0.5 }.Max(p => Math.Abs((p - centre).Length - r));
                if (off <= sagitta + Chords.Tolerance && (best == null || off < best)) best = off;
            }
            if (best is { } d) { any = true; worst = Math.Max(worst, d); }
        }
        return any ? worst + Chords.Tolerance : 0;
    }

    /// <summary>
    /// Joins settled (<see cref="FidelityOptions.Joins"/>): an element that failed only in plan, joined to others, passes when it
    /// and the elements it is joined to keep their volume together within the tolerance (a join moves volume from one to the
    /// other: one wall's end runs on, the other's stops short, or both are mitred where the file butts them). One that adds
    /// volume its neighbours do not give back (an end run into a wall that stays whole) still fails.
    /// </summary>
    public static List<FidelityCheck> Settle(IReadOnlyList<FidelityCheck> checks, FidelityOptions o)
    {
        var list = checks.ToList();
        if (!o.Joins) return list;
        var byId = new Dictionary<string, FidelityCheck>();
        foreach (var c in list) if (c.Measured && c.FileVolume != null && c.NativeVolume != null) byId.TryAdd(c.Id, c);
        for (var i = 0; i < list.Count; i++)
        {
            var c = list[i];
            if (c.Pass || !c.Measured || !c.InPlanOnly || c.JoinedTo is not { Count: > 0 } joined) continue;
            var ring = joined.Select(byId.GetValueOrDefault).OfType<FidelityCheck>().Prepend(c).DistinctBy(x => x.Id).ToList();
            if (ring.Count < 2) continue;
            double file = ring.Sum(x => x.FileVolume ?? 0), native = ring.Sum(x => x.NativeVolume ?? 0);
            if (file <= 1e-9) continue;
            var together = (native - file) / file;
            if (Math.Abs(together) > o.Volume) continue;
            list[i] = c with
            {
                Pass = true, ByJoin = true,
                Cause = $"in plan at its joins only: with the {ring.Count - 1} element(s) it joins, the volume holds ({(together >= 0 ? "+" : "")}{together * 100:0.###} %)",
            };
        }
        return list;
    }

    /// <summary>
    /// The box of what the meshes' triangles span: a vertex no triangle uses is no part of the body (a solid cut by a boolean keeps
    /// the corners it lost: a partition cut back 50 mm by a reference's body measured 50 mm long, decision 1010).
    /// </summary>
    static (Vec3 Min, Vec3 Max) Box(IEnumerable<MeshBuilder> meshes)
    {
        double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
        foreach (var m in meshes)
            foreach (var p in m.T.SelectMany(t => new[] { m.V[t.A], m.V[t.B], m.V[t.C] }))
            {
                x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); z0 = Math.Min(z0, p.Z);
                x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); z1 = Math.Max(z1, p.Z);
            }
        return (new Vec3(x0, y0, z0), new Vec3(x1, y1, z1));
    }

    static double SignedVolume(MeshBuilder m, Vec3 at)
    {
        double v = 0;
        foreach (var (a, b, c) in m.T)
            v += Vec3.Dot(m.V[a] - at, Vec3.Cross(m.V[b] - at, m.V[c] - at));
        return v / 6;
    }

    /// <summary>
    /// The outline of what stands lowest, in plan: the edges of the triangles lying within 2 mm of the lowest level that only
    /// one of them has (the base face's outline and its holes). An edge is first split at the corners of the others lying on it
    /// (a T-junction: two layers of one wall side by side, one ending short of the other), so where two pieces meet along a line
    /// their shared stretch cancels whatever their own corners are (decision 955: the line between two layers is no outline).
    /// </summary>
    static List<(Vec2 A, Vec2 B)> BaseOutline(IReadOnlyList<MeshBuilder> meshes, double z0)
    {
        const double tol = 2e-3;
        var raw = new List<(Vec2 A, Vec2 B)>();
        static (long, long) K(Vec2 p) => ((long)Math.Round(p.X * 1e4), (long)Math.Round(p.Y * 1e4));
        foreach (var m in meshes)
            foreach (var (a, b, c) in m.T)
            {
                var (pa, pb, pc) = (m.V[a], m.V[b], m.V[c]);
                if (Math.Abs(pa.Z - z0) > tol || Math.Abs(pb.Z - z0) > tol || Math.Abs(pc.Z - z0) > tol) continue;
                if (Math.Abs(Vec2.Cross(new Vec2(pb.X - pa.X, pb.Y - pa.Y), new Vec2(pc.X - pa.X, pc.Y - pa.Y))) < 1e-10) continue;
                foreach (var (p, q) in new[] { (pa, pb), (pb, pc), (pc, pa) })
                {
                    var (u, w) = (new Vec2(p.X, p.Y), new Vec2(q.X, q.Y));
                    if (K(u) != K(w)) raw.Add((u, w));
                }
            }
        // The corners (each once), to split the edges at those lying on them (only for bases of a few thousand edges: walls, slabs).
        var corners = new Dictionary<(long, long), Vec2>();
        foreach (var (u, w) in raw) { corners.TryAdd(K(u), u); corners.TryAdd(K(w), w); }
        var points = corners.Values.ToList();
        var edges = new Dictionary<(long, long, long, long), (Vec2 A, Vec2 B, int N)>();
        void Add(Vec2 u, Vec2 w)
        {
            var (ku, kw) = (K(u), K(w));
            if (ku == kw) return;
            var key = ku.CompareTo(kw) < 0 ? (ku.Item1, ku.Item2, kw.Item1, kw.Item2) : (kw.Item1, kw.Item2, ku.Item1, ku.Item2);
            edges[key] = edges.TryGetValue(key, out var x) ? x with { N = x.N + 1 } : (u, w, 1);
        }
        foreach (var (u, w) in raw)
        {
            if (raw.Count > 4000) { Add(u, w); continue; }
            var d = w - u;
            var len2 = Vec2.Dot(d, d);
            var on = new List<(double T, Vec2 P)>();
            foreach (var p in points)
            {
                var t = Vec2.Dot(p - u, d) / len2;
                if (t <= 1e-9 || t >= 1 - 1e-9) continue;
                if (Math.Abs(Vec2.Cross(d, p - u)) / Math.Sqrt(len2) > 1e-5) continue;
                on.Add((t, p));
            }
            if (on.Count == 0) { Add(u, w); continue; }
            var at = u;
            foreach (var (_, p) in on.OrderBy(x => x.T)) { Add(at, p); at = p; }
            Add(at, w);
        }
        return [.. edges.Values.Where(x => x.N % 2 == 1).Select(x => (x.A, x.B))];
    }

    /// <summary>The symmetric Hausdorff distance between two sets of segments, from points along each (every centimetre, at most a few thousand) to the other.</summary>
    static double Hausdorff(List<(Vec2 A, Vec2 B)> a, List<(Vec2 A, Vec2 B)> b) => Math.Max(Directed(a, b), Directed(b, a));

    static double Directed(List<(Vec2 A, Vec2 B)> from, List<(Vec2 A, Vec2 B)> to)
    {
        var total = from.Sum(s => (s.B - s.A).Length);
        var step = Math.Max(0.01, total / 4000);
        double worst = 0;
        foreach (var (p, q) in from)
        {
            var len = (q - p).Length;
            var n = Math.Max(1, (int)Math.Ceiling(len / step));
            for (var i = 0; i <= n; i++)
            {
                var x = p + (q - p) * ((double)i / n);
                var best = double.MaxValue;
                foreach (var (s, t) in to)
                {
                    best = Math.Min(best, SegmentDistance(x, s, t));
                    if (best <= worst) break;
                }
            worst = Math.Max(worst, best);
            }
        }
        return worst;
    }

    static double SegmentDistance(Vec2 p, Vec2 a, Vec2 b) => Polyline2.SegmentDistance(p, a, b);
}
