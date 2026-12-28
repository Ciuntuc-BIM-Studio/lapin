using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Geometry;
using Lapin.Ifc;
using Lapin.Model;
using Lapin.Package;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// The standing principles checked by running commands (audit 28.12.2026): every command a scenario runs through
/// <see cref="Run"/> is undone and done again and compared with what the model was; its diff is compared with what changed;
/// what the session built step by step is compared with the same model built afresh; and at the end the project is saved and
/// opened, exported to IFC and imported, and its elements deleted. A violation is noted, not thrown, so one run says them all.
/// </summary>
sealed class InvariantSweep
{
    readonly Func<ILapinModule[]> _modules;
    public Fixture F { get; }
    public List<string> Violations { get; } = [];
    Dictionary<string, string> _fresh;
    int _step;

    /// <summary>
    /// Attributes that may go on naming an element that was deleted, by design, each with its reason beside the scenario
    /// (a Studio solid keeps its sketch's id and says "its sketch is gone").
    /// </summary>
    public HashSet<string> Kept { get; } = [];

    /// <summary>Checks a scenario leaves out, each with its reason beside the scenario.</summary>
    public HashSet<string> Skip { get; } = [];

    /// <summary>
    /// How often a step's build is held against the model built afresh: every step, or every so many where loading the model
    /// is most of the scenario's time (a network solved again, a dome evaluated again). The end of the scenario, the saved
    /// project and every step undone are held against it in any case.
    /// </summary>
    public int FreshEvery { get; set; } = 1;

    readonly Dictionary<string, string> _start;

    public InvariantSweep(Func<ILapinModule[]> modules)
    {
        _modules = modules;
        F = new Fixture(modules());
        _start = Dump(Model);
        _fresh = Fresh(F).Geo;
    }

    public string Storey => F.Storey;
    public IModelView Model => F.Model;

    // ------------------------------------------------------------ the canonical dump

    /// <summary>
    /// A JSON value with its keys in order and its numbers as doubles rounded to a nanometre: what two models are compared by.
    /// Rounded, since a save writes numbers as text and a move there and back adds and takes away the same distance.
    /// </summary>
    public static string Canon(JsonNode? n)
    {
        var sb = new StringBuilder();
        Write(sb, n);
        return sb.ToString();

        static void Write(StringBuilder sb, JsonNode? n)
        {
            switch (n)
            {
                case null: sb.Append("null"); break;
                case JsonObject o:
                    sb.Append('{');
                    foreach (var (k, v) in o.OrderBy(p => p.Key, StringComparer.Ordinal)) { sb.Append('"').Append(k).Append("\":"); Write(sb, v); sb.Append(','); }
                    sb.Append('}');
                    break;
                case JsonArray a:
                    sb.Append('[');
                    foreach (var v in a) { Write(sb, v); sb.Append(','); }
                    sb.Append(']');
                    break;
                default:
                    if (n is JsonValue jv && !jv.TryGetValue<string>(out _) && !jv.TryGetValue<bool>(out _) && Json.Number(n) is { } d)
                        sb.Append(Num(d));
                    else sb.Append(n.ToJsonString());
                    break;
            }
        }
    }

    static string Num(double d) => (Math.Round(d, 9) + 0.0).ToString("R", CultureInfo.InvariantCulture);

    /// <summary>The model as text by id: every entity (class, name, predefined type, attributes) and relationship (class, ends in order, attributes).</summary>
    public static Dictionary<string, string> Dump(IModelView m)
    {
        var o = new Dictionary<string, string>();
        foreach (var e in m.Entities) o["E " + e.Id] = $"{e.Class}|{e.Name}|{e.PredefinedType}|{Canon(e.Attrs)}";
        foreach (var r in m.Relations) o["R " + r.Id] = $"{r.Class}|{r.Relating}>{string.Join(",", r.Related)}|{Canon(r.Attrs)}";
        return o;
    }

    /// <summary>What an element built, part by part: names, keys, bounds and volume, to a tenth of a millimetre.</summary>
    public static string Signature(ElementGeometry? g)
    {
        if (g == null) return "-";
        var sb = new StringBuilder();
        foreach (var p in g.Parts)
        {
            sb.Append(p.Name).Append('|').Append(p.Key).Append('|').Append(p.IdKey).Append('|');
            if (Measure.Bounds(p.Solid) is { } b)
                sb.Append(R(b.Min.X)).Append(',').Append(R(b.Min.Y)).Append(',').Append(R(b.Min.Z)).Append('>').Append(R(b.Max.X)).Append(',').Append(R(b.Max.Y)).Append(',').Append(R(b.Max.Z));
            sb.Append("|v").Append(R(Measure.Volume(p.Solid))).Append("|i").Append(p.Instances?.Count ?? 0).Append(';');
        }
        if (g.Lines is { Count: > 0 } l) sb.Append("lines").Append(l.Count).Append(':').Append(l.Sum(x => x.Count));
        return sb.ToString();

        static string R(double d) => (Math.Round(d, 4) + 0.0).ToString("0.####", CultureInfo.InvariantCulture);
    }

    /// <summary>Every entity's geometry in <paramref name="f"/>'s session as it stands (built step by step, or just loaded).</summary>
    public static Dictionary<string, string> Geo(Fixture f)
    {
        var o = new Dictionary<string, string>();
        foreach (var e in f.Model.Entities.ToList())
        {
            string s;
            try { s = Signature(f.Session.Geometry(e.Id)); }
            catch (Exception ex) { s = "threw " + ex.GetType().Name + ": " + ex.Message; }
            if (s != "-") o[e.Id] = s;
        }
        return o;
    }

    /// <summary>The same model in a session of its own, with nothing built before: what a project just opened builds.</summary>
    (Fixture F, Dictionary<string, string> Geo) Fresh(Fixture of)
    {
        // One session for them all (making the modules is most of a small model's time): a load starts it over, nothing built kept.
        var g = _scratch ??= new Fixture(_modules());
        Timed("load", () => g.Session.Load(of.Model.Entities.ToList(), of.Model.Relations.ToList(), null));
        return (g, Timed("build afresh", () => Geo(g)));
    }

    Fixture? _scratch;

    /// <summary>Where a scenario's time went, in milliseconds (the sweep stays in the suite only while it is quick).</summary>
    public Dictionary<string, long> Ms { get; } = [];

    T Timed<T>(string what, Func<T> run)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try { return run(); }
        finally { Ms[what] = Ms.GetValueOrDefault(what) + clock.ElapsedMilliseconds; }
    }

    void Note(string what) => Violations.Add(what);

    string Why(string label) => $"[{_step}] {label}";

    /// <summary>The differences between two texts by id, a few of them, said by the entity's class.</summary>
    void Compare(string label, Dictionary<string, string> want, Dictionary<string, string> got, int max = 4)
    {
        var n = 0;
        foreach (var k in want.Keys.Union(got.Keys).OrderBy(k => k, StringComparer.Ordinal))
        {
            var (a, b) = (want.GetValueOrDefault(k), got.GetValueOrDefault(k));
            if (a == b) continue;
            if (++n > max) continue;
            Note($"{Why(label)}: {k} {ClassOf(k)}\n      want {Cut(a)}\n      got  {Cut(b)}");
        }
        if (n > max) Note($"{Why(label)}: … and {n - max} more");
    }

    string ClassOf(string key)
    {
        var id = key.StartsWith("E ") || key.StartsWith("R ") ? key[2..] : key;
        return Model.Get(id)?.Class ?? Model.GetRelation(id)?.Class ?? "";
    }

    /// <summary>A long text shortened around where it starts to differ from nothing in particular: its first 700 characters.</summary>
    static string Cut(string? s) => s == null ? "(absent)" : s.Length > 700 ? s[..700] + "…" : s;

    static string FirstDifference(string a, string b)
    {
        var i = 0;
        while (i < a.Length && i < b.Length && a[i] == b[i]) i++;
        var from = Math.Max(0, i - 60);
        return $"at {i}: „{a[from..Math.Min(a.Length, i + 120)]}” ≠ „{b[from..Math.Min(b.Length, i + 120)]}”";
    }

    // ------------------------------------------------------------ a command, checked

    /// <summary>A command run as the interface runs it, then checked: its diff, the build, undo and redo.</summary>
    public JsonNode? Run(string command, JsonObject args)
    {
        _step++;
        var label = command;
        var before = Timed("dump", () => Dump(Model));
        var orderBefore = Model.Entities.Select(e => e.Id).ToList();
        var freshBefore = _fresh;
        var argsCopy = (JsonObject)args.DeepClone();
        JsonNode? result = null;
        var diff = Timed("commands", () => F.Session.Execute(command, args, out result));
        if (Canon(argsCopy) != Canon(args)) Note($"{Why(label)}: the command changed its arguments");
        var after = Dump(Model);
        var orderAfter = Model.Entities.Select(e => e.Id).ToList();
        var incremental = Timed("build step by step", () => Geo(F));
        var fresh = _step % FreshEvery == 0 ? Fresh(F).Geo : incremental;
        _fresh = fresh;

        // The build kept up to date step by step is the one a project just opened makes.
        if (!Skip.Contains("incremental")) Compare(label + ": built step by step ≠ built afresh", fresh, incremental);

        // The diff names what changed.
        var (nodes, gone) = (diff.Nodes.Select(n => n.Id).ToHashSet(), diff.RemovedNodes.ToHashSet());
        var (rels, relsGone) = (diff.Relations.Select(r => r.Id).ToHashSet(), diff.RemovedRelations.ToHashSet());
        foreach (var k in before.Keys.Union(after.Keys))
        {
            var (a, b) = (before.GetValueOrDefault(k), after.GetValueOrDefault(k));
            if (a == b) continue;
            var id = k[2..];
            var ok = k[0] == 'E' ? (b == null ? gone.Contains(id) : nodes.Contains(id)) : (b == null ? relsGone.Contains(id) : rels.Contains(id));
            if (!ok) Note($"{Why(label)}: the diff leaves out {(b == null ? "removed" : a == null ? "added" : "changed")} {k} {ClassOf(k)}");
        }
        var (render, renderGone) = (diff.Render.Select(r => r.NodeId).ToHashSet(), diff.RenderRemoved.ToHashSet());
        foreach (var id in freshBefore.Keys.Union(fresh.Keys))
        {
            var (a, b) = (freshBefore.GetValueOrDefault(id), fresh.GetValueOrDefault(id));
            if (a == b) continue;
            var ok = b == null ? renderGone.Contains(id) || gone.Contains(id) : render.Contains(id);
            if (!ok && !Skip.Contains("diffRender")) Note($"{Why(label)}: the diff's render leaves out {(b == null ? "removed" : a == null ? "added" : "changed")} {id} {ClassOf(id)}");
        }

        // Nothing left pointing at what the command removed, and every relationship's ends there.
        Timed("ends", () => { Dangling(label, before, after); Sound(Why(label)); return 0; });

        if (before.Count == after.Count && before.All(p => after.GetValueOrDefault(p.Key) == p.Value)) return result;

        // Undo is exact, redo gives the same again.
        Timed("undo", () => F.Session.Undo());
        Compare(label + ": undo", before, Dump(Model));
        if (!orderBefore.SequenceEqual(Model.Entities.Select(e => e.Id))) Note($"{Why(label)}: undo changed the order of the entities");
        if (!Skip.Contains("incremental")) Compare(label + ": after undo, built ≠ built afresh", freshBefore, Timed("build after undo", () => Geo(F)));
        Timed("redo", () => F.Session.Redo());
        Compare(label + ": redo", after, Dump(Model));
        if (!orderAfter.SequenceEqual(Model.Entities.Select(e => e.Id))) Note($"{Why(label)}: redo changed the order of the entities");
        if (!Skip.Contains("incremental")) Compare(label + ": after redo, built ≠ built afresh", fresh, Timed("build after redo", () => Geo(F)));
        return result;
    }

    public string Id(string command, JsonObject args, string key = "id") => (string)Run(command, args)![key]!;

    /// <summary>What a scenario could not run (a command that refused its arguments): said with the violations, so the sweep never passes on steps it skipped.</summary>
    public List<string> Refused { get; } = [];

    /// <summary>As <see cref="Run"/>, for a step the scenario goes on without: a refusal is noted, and null returned.</summary>
    public JsonNode? Try(string command, JsonObject args)
    {
        try { return Run(command, args); }
        catch (Exception ex) when (ex is CommandException or ModelException) { Refused.Add($"[{_step}] {command}: {ex.Message}"); return null; }
    }

    /// <summary>Whether what is left names something the step removed: a relationship's end, or an attribute holding its id.</summary>
    void Dangling(string label, Dictionary<string, string> before, Dictionary<string, string> after)
    {
        var removed = before.Keys.Where(k => k[0] == 'E' && !after.ContainsKey(k)).Select(k => k[2..]).ToHashSet();
        if (removed.Count == 0) return;
        foreach (var r in Model.Relations)
            foreach (var id in r.Related.Prepend(r.Relating))
                if (removed.Contains(id)) Note($"{Why(label)}: {r.Class} {r.Id} still names the removed {id} ({ClassIn(before, id)})");
        foreach (var e in Model.Entities)
            foreach (var (path, id) in Strings(e.Attrs, ""))
                if (removed.Contains(id) && !Kept.Contains(path)) Note($"{Why(label)}: {e.Class} {e.Id}.{path} still names the removed {id} ({ClassIn(before, id)})");
    }

    static string ClassIn(Dictionary<string, string> dump, string id) => dump.TryGetValue("E " + id, out var s) ? s[..s.IndexOf('|')] : "?";

    static IEnumerable<(string Path, string Value)> Strings(JsonNode? n, string path)
    {
        switch (n)
        {
            case JsonObject o:
                foreach (var (k, v) in o)
                {
                    // A key that is an id (a map by element).
                    yield return (path + "." + k + "(key)", k);
                    foreach (var x in Strings(v, path + "." + k)) yield return x;
                }
                break;
            case JsonArray a:
                for (var i = 0; i < a.Count; i++) foreach (var x in Strings(a[i], $"{path}[{i}]")) yield return x;
                break;
            case JsonValue v when v.TryGetValue<string>(out var s):
                yield return (path, s);
                break;
        }
    }

    // ------------------------------------------------------------ the whole project

    /// <summary>Every relationship's ends exist.</summary>
    public void Sound(string label)
    {
        foreach (var r in Model.Relations)
            foreach (var id in r.Related.Prepend(r.Relating))
                if (Model.Get(id) == null && Model.GetRelation(id) == null) Note($"{label}: {r.Class} {r.Id} names {id}, which is not in the model");
    }

    /// <summary>Saved and opened: the same model and the same build; saved again from there: the same again.</summary>
    public void SaveOpen()
    {
        _step++;
        var want = Dump(Model);
        var built = _fresh;
        using var ms = new MemoryStream();
        ProjectPackage.Write(F.Session, ms);
        var first = LapinPackage.Read(new MemoryStream(ms.ToArray()));
        var g = _scratch ??= new Fixture(_modules());
        g.Session.Load(first.Entities, first.Relations, null, first.Classes);
        Compare("save → open", want, Dump(g.Model));
        if (!Model.Entities.Select(e => e.Id).SequenceEqual(g.Model.Entities.Select(e => e.Id))) Note($"{Why("save → open")}: the order of the entities changed");
        if (!Model.Relations.Select(e => e.Id).SequenceEqual(g.Model.Relations.Select(e => e.Id))) Note($"{Why("save → open")}: the order of the relationships changed");
        Compare("save → open: the build", built, Geo(g));
        using var again = new MemoryStream();
        ProjectPackage.Write(g.Session, again);
        var second = LapinPackage.Read(new MemoryStream(again.ToArray()));
        g.Session.Load(second.Entities, second.Relations, null, second.Classes);
        Compare("save → open → save → open", want, Dump(g.Model));
    }

    /// <summary>
    /// Exported to IFC and imported into an empty project: each of <paramref name="ids"/> is there under its GlobalId, and its
    /// body within the fidelity gate's tolerance (1 mm on the bounds, 0.5 % of the volume).
    /// </summary>
    public void IfcRoundTrip(params string[] ids)
    {
        _step++;
        byte[] bytes;
        try { bytes = IfcExport.Bytes(F.Session, "sweep.ifc").Bytes; }
        catch (Exception ex) { Note($"{Why("IFC export")}: threw {ex.GetType().Name}: {ex.Message}"); return; }
        var g = new Fixture(_modules());
        try { IfcImport.Run(g.Session, bytes, "sweep.ifc", null, out _); }
        catch (Exception ex) { Note($"{Why("IFC import")}: threw {ex.GetType().Name}: {ex.Message}"); return; }
        foreach (var id in ids)
        {
            var e = Model.Get(id)!;
            if (g.Model.Get(id) is not { } back) { Note($"{Why("IFC round trip")}: {e.Class} {id} did not come back under its GlobalId"); continue; }
            // A Studio solid is written as the class it was given (exportAs), and comes back as a reference of that class.
            if (back.Class != e.Class && back.Class != e.Str("exportAs")) Note($"{Why("IFC round trip")}: {e.Class} {id} came back as {back.Class}");
            var (a, b) = (Box(F, id), Box(g, id));
            if (a == null) continue;
            if (b == null) { Note($"{Why("IFC round trip")}: {e.Class} {id} came back with no body"); continue; }
            var (p, q) = (a.Value, b.Value);
            var off = new[] { p.Min.X - q.Min.X, p.Min.Y - q.Min.Y, p.Min.Z - q.Min.Z, p.Max.X - q.Max.X, p.Max.Y - q.Max.Y, p.Max.Z - q.Max.Z }.Max(Math.Abs);
            if (off > 0.001) Note($"{Why("IFC round trip")}: {e.Class} {id} bounds differ by {off * 1000:0.##} mm ({Say(p)} → {Say(q)}){(StoredBodies.Has(back) ? ", kept as a reference" : "")}");
            if (Math.Abs(p.Volume - q.Volume) > Math.Max(1e-6, 0.005 * p.Volume)) Note($"{Why("IFC round trip")}: {e.Class} {id} volume {p.Volume:0.####} → {q.Volume:0.####} m³{(StoredBodies.Has(back) ? ", kept as a reference" : "")}");
        }

        static string Say((Vec3 Min, Vec3 Max, double Volume) b) => FormattableString.Invariant($"{b.Min.X:0.###},{b.Min.Y:0.###},{b.Min.Z:0.###}..{b.Max.X:0.###},{b.Max.Y:0.###},{b.Max.Z:0.###}");
    }

    /// <summary>
    /// An element's body as IFC carries it under its own GlobalId: without the parts written as elements of their own
    /// (<see cref="GeometryPart.Ifc"/>: a pipe's insulation is an IfcCovering beside it, which comes back as one).
    /// </summary>
    static (Vec3 Min, Vec3 Max, double Volume)? Box(Fixture f, string id)
    {
        if (f.Session.Geometry(id) is not { Parts.Count: > 0 } g) return null;
        var solids = g.Parts.Where(p => p.Ifc == null).Select(p => p.Solid).ToList();
        if (solids.Count == 0) return null;
        return Measure.Bounds(solids) is { } b ? (b.Min, b.Max, solids.Sum(Measure.Volume)) : null;
    }

    /// <summary>Each element deleted on its own (checked as any command: nothing left naming it, undo brings everything back), then put back.</summary>
    public void DeleteEach(params string[] ids)
    {
        foreach (var id in ids)
        {
            if (Model.Get(id) == null) continue;
            var before = Dump(Model);
            Run("element.delete", new JsonObject { ["ids"] = new JsonArray(id) });
            if (Model.Get(id) != null) { Note($"{Why("delete")}: {Model.Get(id)!.Class} {id} is still there"); continue; }
            Sound($"{Why("delete")}");
            F.Session.Undo();
            Compare("delete, then undo", before, Dump(Model));
            _fresh = FreshEvery == 1 ? Fresh(F).Geo : Geo(F);
        }
    }

    /// <summary>
    /// An edit made and made back (<paramref name="there"/>, <paramref name="back"/>): every entity and relationship keeps its id,
    /// and every element its parts' keys.
    /// </summary>
    public void ThereAndBack(string label, Action there, Action back)
    {
        var was = Dump(Model);
        var ids = was.Keys.ToHashSet();
        var keys = Keys();
        there();
        back();
        var now = Dump(Model).Keys.ToHashSet();
        foreach (var k in ids.Except(now)) Note($"{label}: there and back lost {k} {Cut(was[k])}");
        foreach (var k in now.Except(ids)) Note($"{label}: there and back made {k} {ClassOf(k)}");
        var after = Keys();
        foreach (var (id, had) in keys)
            if (after.GetValueOrDefault(id) is { } got && got != had) Note($"{label}: there and back changed the parts of {id} {ClassOf(id)}: {FirstDifference(had, got)}");
    }

    Dictionary<string, string> Keys()
    {
        var o = new Dictionary<string, string>();
        foreach (var e in Model.Entities.ToList())
            if (F.Session.Geometry(e.Id) is { } g) o[e.Id] = string.Join(";", g.Parts.Select(p => $"{p.Name}|{p.Key}|{p.IdKey}"));
        return o;
    }

    /// <summary>
    /// Every step of the scenario undone, back to the new project, then done again: the steps one after the other give what each
    /// gave alone (an id taken again by a later step, a relationship two steps wrote).
    /// </summary>
    public void UndoEverything()
    {
        _step++;
        var end = Dump(Model);
        var built = Fresh(F).Geo;
        var steps = 0;
        while (F.Session.History.CanUndoOf(History.Me) && steps < 10_000) { F.Session.Undo(); steps++; }
        Compare("every step undone", _start, Dump(Model));
        for (var i = 0; i < steps; i++) F.Session.Redo();
        Compare("every step done again", end, Dump(Model));
        if (!Skip.Contains("incremental")) Compare("every step done again: built ≠ built afresh", built, Geo(F));
    }

    public void Done() => Assert.True(Violations.Count == 0 && Refused.Count == 0,
        $"{Violations.Count} violation(s):\n  " + string.Join("\n  ", Violations) + (Refused.Count > 0 ? $"\n{Refused.Count} step(s) refused:\n  " + string.Join("\n  ", Refused) : ""));
}
