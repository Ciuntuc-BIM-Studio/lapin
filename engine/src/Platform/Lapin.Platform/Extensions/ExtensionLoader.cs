using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Platform;

/// <summary>
/// One line of <c>modules.json</c>: an installed extension module, the version to load, and whether it is on. Where it came from
/// (docs/plan-extension-sideload.md, decision 3512, E1): <c>source</c> "store" (Lapin Extensions, signed; a line without it, as every
/// line before E1, is one) or "sideload" (installed from a file by the user, unsigned), which loads only when <see cref="Accepted"/>
/// (the user's explicit act) and, from a package, only while its zip's SHA-256 is still <see cref="Sha256"/>, pinned at install. A
/// folder install (<see cref="Folder"/>, the author's developer mode as a button) is read again from <see cref="FolderPath"/> at each
/// start and has no pinned hash.
/// </summary>
public sealed record ExtensionEntry(string Id, string Version, bool Enabled = true, bool PendingRemoval = false,
    string Source = ExtensionEntry.StoreSource, string? Sha256 = null, bool Accepted = false, bool Folder = false, string? FolderPath = null)
{
    public const string StoreSource = "store", SideloadSource = "sideload";
    /// <summary>Installed from a file (or a folder) by the user, not from the store: never signed, never Verified.</summary>
    public bool Sideload => Source == SideloadSource;
}

/// <summary>An installed extension as this start found it: loaded, off, or refused with why.</summary>
public sealed class ExtensionState(ExtensionEntry entry)
{
    public ExtensionEntry Entry { get; } = entry;
    public string Id => Entry.Id;
    public string Version => Entry.Version;
    /// <summary>"loaded", "disabled" (the user's), "failed" (refused at this start: <see cref="Problem"/>).</summary>
    public string Status { get; internal set; } = "disabled";
    public string? Problem { get; internal set; }
    /// <summary>What kind of refusal <see cref="Problem"/> is: "revoked" (the catalogue withdrew this version, <see cref="Revocation"/>), else null.</summary>
    public string? ProblemKind { get; internal set; }
    /// <summary>The revocation list's entry that refused it at this start.</summary>
    public Revocation? Revocation { get; internal set; }
    public ExtensionManifest? Manifest { get; internal set; }
    /// <summary>Its engine module, while it is loaded (an interface half only has none).</summary>
    public ILapinModule? Module { get; internal set; }
    public string? ModuleId { get; internal set; }
    public string? Contract { get; internal set; }
    /// <summary>The interface half's texts, read from the bytes checked at this start (§3.1): its plug-in, its CSS, its phrase tables by language.</summary>
    public string? Js { get; internal set; }
    public string? Css { get; internal set; }
    public Dictionary<string, string> Phrases { get; } = [];
    public string? License { get; internal set; }
    /// <summary>Its engine assemblies' checked bytes, by simple name (engine/&lt;name&gt;.dll and its .pdb).</summary>
    internal IReadOnlyDictionary<string, (byte[] Dll, byte[]? Pdb)>? Assemblies { get; set; }

    /// <summary>Loaded by the developer mode from <see cref="ExtensionLoader.DevVariable"/>'s folder, without the store's signature.</summary>
    public bool Dev { get; internal set; }

    /// <summary>Installed from a file or a folder by the user (<see cref="ExtensionEntry.Sideload"/>): Not verified.</summary>
    public bool Sideload => Entry.Sideload;

    internal void Fail(string why, string? kind = null) { Status = "failed"; Problem = why; ProblemKind = kind; Module = null; Js = null; Css = null; Phrases.Clear(); Assemblies = null; }
}

/// <summary>What the loader needs of the host: where extensions live, the keys it trusts and what the edition has.</summary>
/// <param name="Root"><c>&lt;user-dir&gt;/extensions</c>.</param>
/// <param name="Modules">The edition's module ids (engine and interface halves), "core" among them.</param>
/// <param name="Apis">Each of the edition's modules' api number (<see cref="ModuleLoader.Apis"/>).</param>
/// <param name="Reserved">Module ids no extension may take besides the edition's: Lapin's built-in modules (the module folders beside the engine).</param>
public sealed record ExtensionHostInfo(string Root, IReadOnlyList<StoreKey> Keys, IReadOnlySet<string> Modules, IReadOnlyDictionary<string, int> Apis, IReadOnlySet<string>? Reserved = null)
{
    /// <summary>
    /// Safe mode (report 172, decision 1273: the engine started with <c>--safe</c>): no extension loads at this start, each says why,
    /// and those installed from a file are turned off until the user turns them on (docs/plan-extension-sideload.md §3).
    /// </summary>
    public bool SafeMode { get; init; }
    /// <summary>Whether the edition loads extensions installed from a file: its product's <c>"sideload"</c>, true unless it says false.</summary>
    public bool SideloadAllowed { get; init; } = true;
}

/// <summary>
/// Extension modules (docs/plan-extension-modules.md §1.2, §2.1), installed under <c>&lt;user-dir&gt;/extensions/&lt;id&gt;/&lt;version&gt;/</c>
/// with <c>modules.json</c> beside them, which the engine owns. At each start of the desktop host, after the product's modules:
/// what was uninstalled or replaced is removed before anything loads; then each enabled extension is checked whole (the store's
/// signature, the zip's SHA-256, every unpacked file against FILES.sha256 and no file more, its contract, its requirements and their
/// api) and its assembly loaded into its own <see cref="ExtensionLoadContext"/>. Its <c>Register</c> runs in <see cref="ModuleCatalog.Create(IEnumerable{ILapinModule}, IEnumerable{ILapinModule}, Action{ILapinModule, Exception})"/>
/// against a recording registry. Whatever fails disables that one extension, with its reason, and the engine starts.
/// Install, update, uninstall, enable and disable take effect at the next start.
/// </summary>
public static class ExtensionLoader
{
    const string Untrimmed = "Extension modules are loaded by reflection, which only an untrimmed host (the desktop's) can do.";
    public const string ListFile = "modules.json";

    public static List<ExtensionEntry> ReadList(string root)
    {
        var path = Path.Combine(root, ListFile);
        var o = new List<ExtensionEntry>();
        if (!File.Exists(path)) return o;
        try
        {
            if (JsonNode.Parse(File.ReadAllText(path))?["modules"] is not JsonArray a) return o;
            foreach (var n in a.OfType<JsonObject>())
            {
                var id = (string?)n["id"] ?? "";
                var version = (string?)n["version"] ?? "";
                // A line naming no folder Lapin would make is never followed.
                if (!ExtensionPackage.IsId(id) || !ExtensionPackage.IsVersion(version) || o.Any(x => x.Id == id)) continue;
                static bool Flag(JsonNode? x) => x is JsonValue v && v.TryGetValue<bool>(out var b) && b;
                // A line without a source (every line before E1) is the store's; any source but "sideload" too, so it must be signed.
                var sideload = (n["source"] is JsonValue sv && sv.TryGetValue<string>(out var src) ? src : null) == ExtensionEntry.SideloadSource;
                var sha = n["sha256"] is JsonValue hv && hv.TryGetValue<string>(out var h) ? h : null;
                var folderPath = n["path"] is JsonValue pv && pv.TryGetValue<string>(out var fp) ? fp : null;
                var folder = sideload && Flag(n["folder"]);
                // A folder install names a folder by its full path; a package install, never one.
                if (folder && (folderPath is null || !Path.IsPathFullyQualified(folderPath))) continue;
                o.Add(new ExtensionEntry(id, version, n["enabled"] is JsonValue e && e.TryGetValue<bool>(out var en) ? en : true, Flag(n["pendingRemoval"]),
                    sideload ? ExtensionEntry.SideloadSource : ExtensionEntry.StoreSource, sideload && !folder ? sha : null, sideload && Flag(n["accepted"]), folder, folder ? folderPath : null));
            }
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException or FormatException) { }
        return o;
    }

    public static void WriteList(string root, IEnumerable<ExtensionEntry> entries)
    {
        Directory.CreateDirectory(root);
        var a = new JsonArray();
        foreach (var e in entries)
        {
            var o = new JsonObject { ["id"] = e.Id, ["version"] = e.Version, ["enabled"] = e.Enabled };
            if (e.PendingRemoval) o["pendingRemoval"] = true;
            o["source"] = e.Source;
            if (e.Sideload)
            {
                o["accepted"] = e.Accepted;
                if (e.Sha256 != null) o["sha256"] = e.Sha256;
                if (e.Folder) { o["folder"] = true; o["path"] = e.FolderPath; }
            }
            a.Add((JsonNode)o);
        }
        AtomicFile.WriteText(Path.Combine(root, ListFile), new JsonObject { ["format"] = "lapin-extension-modules", ["version"] = 1, ["modules"] = a }.ToJsonString(new() { WriteIndented = true }) + "\n");
    }

    /// <summary>
    /// What is gone at this start, before anything loads: uninstalled extensions' folders and their lines, versions no line names
    /// (the one an update replaced), half-unpacked folders, and folders of extensions modules.json does not list.
    /// </summary>
    public static List<ExtensionEntry> Sweep(string root)
    {
        var entries = ReadList(root);
        if (!Directory.Exists(root)) return entries;
        var kept = entries.Where(e => !e.PendingRemoval).ToList();
        if (kept.Count != entries.Count) WriteList(root, kept);
        foreach (var dir in Directory.EnumerateDirectories(root))
        {
            var id = Path.GetFileName(dir);
            var entry = kept.FirstOrDefault(e => e.Id == id);
            if (entry == null) { TryDelete(dir); continue; }
            foreach (var v in Directory.EnumerateDirectories(dir))
                if (Path.GetFileName(v) != entry.Version) TryDelete(v);
        }
        return kept;
    }

    static void TryDelete(string dir)
    {
        try { Directory.Delete(dir, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"lapin: could not remove {dir}: {e.Message}"); }
    }

    /// <summary>The installed extensions, swept, checked and (those that pass) loaded. Their modules then go to <see cref="ModuleCatalog.Create(IEnumerable{ILapinModule}, IEnumerable{ILapinModule}, Action{ILapinModule, Exception})"/>.</summary>
    /// <param name="devFolder">The developer mode's folder (<see cref="DevVariable"/>), null without it: its packages are loaded unsigned, an installed extension of the same id not at all.</param>
    [RequiresUnreferencedCode(Untrimmed)]
    public static List<ExtensionState> Load(ExtensionHostInfo host, string? devFolder = null)
    {
        if (host.SafeMode) return ExtensionSideload.SafeStates(host);
        var o = new List<ExtensionState>();
        var moduleIds = new HashSet<string>(host.Modules);
        var dev = devFolder != null ? ReadDev(host, devFolder) : [];
        var entries = Sweep(host.Root).Where(e => !dev.Any(d => d.State.Id == e.Id)).ToList();
        // The newest revocation list the engine verified (§4.3), kept from an earlier start: offline, it is the one used.
        var revoked = entries.Count > 0 ? ExtensionRevocations.ReadStored(host.Root, host.Keys) : null;
        // The store's ids, which no extension installed from a file may take (the catalogue's as last handed over, and the store's installed ones).
        var storeIds = entries.Any(e => e.Sideload) ? ExtensionSideload.StoreIds(host.Root, entries) : [];
        foreach (var entry in entries)
        {
            var state = new ExtensionState(entry);
            o.Add(state);
            try
            {
                // Withdrawn by the catalogue: refused before anything of it is read but its kept manifest (its name and SHA-256).
                var kept = entry.Folder ? null : KeptManifest(host.Root, entry);
                // By id and version, or by the package's SHA-256: a side-loaded one's pinned at install.
                if (revoked?.Match(entry.Id, entry.Version, entry.Sha256 ?? kept?.Sha256) is { } withdrawn)
                {
                    state.Manifest = kept;
                    state.Revocation = withdrawn;
                    state.Fail(ExtensionRevocations.Problem(withdrawn), ExtensionRevocations.Kind);
                    continue;
                }
                var c = entry.Sideload ? ExtensionSideload.Verify(host, entry, state, storeIds) : Verify(host, entry, state);
                if (!entry.Enabled) { state.Status = "disabled"; continue; }
                Admit(host, state, c, moduleIds);
            }
            catch (ExtensionException e) { state.Fail(e.Message, e.Kind); }
            catch (Exception e) when (Loading(e)) { state.Fail($"It could not be loaded: {e.GetType().Name}: {e.Message}"); }
        }
        foreach (var (state, c) in dev)
        {
            o.Add(state);
            if (c == null) continue;
            try { Admit(host, state, c, moduleIds); }
            catch (ExtensionException e) { state.Fail(e.Message); }
            catch (Exception e) when (Loading(e)) { state.Fail($"It could not be loaded: {e.GetType().Name}: {e.Message}"); }
        }
        return o;
    }

    static bool Loading(Exception e) => e is IOException or UnauthorizedAccessException or BadImageFormatException or TypeLoadException or MissingMethodException
        or System.Reflection.ReflectionTypeLoadException or System.Reflection.TargetInvocationException or InvalidOperationException or InvalidCastException or FileLoadException;

    /// <summary>A checked extension let in: its module id one of a kind, its contract and requirements met, its module made.</summary>
    [RequiresUnreferencedCode(Untrimmed)]
    static void Admit(ExtensionHostInfo host, ExtensionState state, ExtensionPackage.Checked c, HashSet<string> moduleIds)
    {
        // Its module id (its id's last part) names its commands, its CSS and its interface module: one of a kind.
        var mid = c.Manifest.ModuleId;
        // A module Lapin has built in (the garden, an extension first, decision 1232): Lapin's own is the one used.
        if (host.Reserved?.Contains(mid) == true || host.Modules.Contains(mid)) throw new ExtensionException($"Its module „{mid}” has the id of a module Lapin has already (built in): Lapin's own is used, and this extension can be uninstalled.");
        if (!moduleIds.Add(mid)) throw new ExtensionException($"Its module „{mid}” has the id of a module Lapin has already (another extension's).");
        if (c.Module is { } m)
        {
            if (LapinContract.Problem(m.Contract) is { } contract) throw new ExtensionException(contract);
            foreach (var r in m.RequiredIds())
            {
                if (!host.Modules.Contains(r) && r != CoreModule.ModuleId) throw new ExtensionException($"It needs „{r}”, which this edition does not have.");
                if (LapinContract.ApiProblem(r, m.RangeOf(r), host.Apis.TryGetValue(r, out var api) ? api : null) is { } apiProblem) throw new ExtensionException(apiProblem);
            }
            state.Module = Instantiate(state, m);
            // Its tools for this computer (decision 1011): from its unpacked folder, or in the developer mode from the checked bytes.
            ExtensionTools.Register(c, state.Dev || state.Entry.Folder ? null : Path.Combine(host.Root, state.Id, state.Version));
        }
        state.Status = "loaded";
    }

    /// <summary>
    /// The environment variable of the developer mode (docs/plan-extension-modules.md §4.1, decision 1006): a folder of packed
    /// extensions (each a catalogue manifest <c>&lt;id&gt;-&lt;version&gt;.json</c> beside the <c>.lapinext</c> its <c>contents.file</c>
    /// names, as an extension's pack script writes them), loaded at this start without the store's signature, signed with a test
    /// key or not at all. Nothing of it is installed or kept. Never on unless the variable is set: the host reads it and says so
    /// loudly at start (Program.cs); an installed extension of the same id is left for that start.
    /// </summary>
    public const string DevVariable = "LAPIN_DEV_EXTENSIONS";

    /// <summary>
    /// The developer mode's packages read and checked as an install checks them but for the signature (the zip's SHA-256 and size
    /// against its manifest when it gives them, every entry against FILES.sha256, safe paths, no native code). A package that fails
    /// is a refused state with why (no module); an unreadable folder, none.
    /// </summary>
    internal static List<(ExtensionState State, ExtensionPackage.Checked? Checked)> ReadDev(ExtensionHostInfo host, string folder)
    {
        var o = new List<(ExtensionState, ExtensionPackage.Checked?)>();
        if (!Directory.Exists(folder)) { Console.Error.WriteLine($"lapin: {DevVariable}: no folder {folder}"); return o; }
        foreach (var path in Directory.EnumerateFiles(folder, "*.json").Order(StringComparer.Ordinal))
        {
            JsonObject? j;
            try { j = JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }
            catch (Exception e) when (e is System.Text.Json.JsonException or IOException or UnauthorizedAccessException) { continue; }
            // Only a module's manifest naming its package beside it; any other JSON in the folder (a key, a report) is not one.
            if (j == null || (string?)j["kind"] != ExtensionPackage.Kind || j["contents"]?["file"] is not JsonValue fv || !fv.TryGetValue<string>(out var file)
                || ExtensionPackage.SafePath(file) is null || file.Contains('/')) continue;
            var id = (string?)j["id"] ?? "";
            var version = (string?)j["version"] ?? "";
            if (!ExtensionPackage.IsId(id) || !ExtensionPackage.IsVersion(version) || o.Any(x => x.Item1.Id == id)) continue;
            var state = new ExtensionState(new ExtensionEntry(id, version)) { Dev = true };
            try
            {
                var zipPath = Path.Combine(folder, file);
                if (!File.Exists(zipPath)) throw new ExtensionException($"Its package {file} is not beside its manifest.");
                var zip = File.ReadAllBytes(zipPath);
                // A manifest the pack script wrote before the catalogue signed it may not say the zip's SHA-256 and size yet.
                var signed = (JsonObject)j.DeepClone();
                if (signed["package"] is not JsonObject package) signed["package"] = package = [];
                if (package["sha256"] == null) package["sha256"] = ExtensionPackage.Sha256Hex(zip);
                if (package["size"] == null) package["size"] = zip.LongLength;
                var manifest = ExtensionManifest.Parse(signed);
                state.Manifest = manifest;
                var c = ExtensionPackage.Check(zip, manifest, host.Keys, unsigned: true);
                Fill(state, c.Entries, c);
                o.Add((state, c));
            }
            catch (ExtensionException e) { state.Fail(e.Message); o.Add((state, null)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { state.Fail($"It could not be read: {e.Message}"); o.Add((state, null)); }
        }
        return o;
    }

    /// <summary>
    /// An installed version checked whole, at every start: its kept zip against the store's signature in its kept manifest, its
    /// files list from that zip, and the unpacked folder against the list, file by file, with no file more. Its interface texts are
    /// read from the checked bytes.
    /// </summary>
    static ExtensionPackage.Checked Verify(ExtensionHostInfo host, ExtensionEntry entry, ExtensionState state)
    {
        var dir = Path.Combine(host.Root, entry.Id, entry.Version);
        if (!Directory.Exists(dir)) throw new ExtensionException("Its files are missing: install it again.");
        var manifestPath = Path.Combine(dir, ExtensionPackage.KeptManifest);
        var zipPath = Path.Combine(dir, ExtensionPackage.KeptZip);
        if (!File.Exists(manifestPath) || !File.Exists(zipPath)) throw new ExtensionException("Its package is missing: install it again.");
        ExtensionManifest manifest;
        try { manifest = ExtensionManifest.Parse(JsonNode.Parse(File.ReadAllText(manifestPath)) as JsonObject ?? throw new ExtensionException("Its manifest is damaged: install it again.")); }
        catch (System.Text.Json.JsonException) { throw new ExtensionException("Its manifest is damaged: install it again."); }
        state.Manifest = manifest;
        if (manifest.Id != entry.Id || manifest.Version != entry.Version) throw new ExtensionException("Its folder holds another extension or version.");
        var c = ExtensionPackage.Check(File.ReadAllBytes(zipPath), manifest, host.Keys);
        Fill(state, Unpacked(dir, c), c);
        return c;
    }

    /// <summary>An installed version's unpacked folder against its checked package's files list, file by file, with no file more: the bytes by path.</summary>
    internal static Dictionary<string, byte[]> Unpacked(string dir, ExtensionPackage.Checked c)
    {
        var bytes = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var root = Path.GetFullPath(dir);
        foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/');
            if (rel is ExtensionPackage.KeptZip or ExtensionPackage.KeptManifest or ExtensionPackage.FilesList) continue;
            if (!c.Files.TryGetValue(rel, out var want)) throw new ExtensionException($"Its folder holds „{rel}”, which is not in its package: it was not loaded.");
            var b = File.ReadAllBytes(f);
            if (b.LongLength != want.Size || ExtensionPackage.Sha256Hex(b) != want.Sha256) throw new ExtensionException($"Its file „{rel}” was changed: it was not loaded. Install it again.");
            bytes[rel] = b;
        }
        foreach (var rel in c.Files.Keys)
            if (!bytes.ContainsKey(rel)) throw new ExtensionException($"Its file „{rel}” is missing: install it again.");
        return bytes;
    }

    /// <summary>A checked package's texts and assemblies on its state, from its checked bytes by path.</summary>
    internal static void Fill(ExtensionState state, IReadOnlyDictionary<string, byte[]> bytes, ExtensionPackage.Checked c)
    {
        state.Contract = c.Module?.Contract;
        state.ModuleId = c.Module?.Id;
        state.Js = bytes.TryGetValue("ui/plugin.js", out var js) ? Encoding.UTF8.GetString(js) : null;
        state.Css = bytes.TryGetValue("ui/plugin.css", out var css) ? Encoding.UTF8.GetString(css) : null;
        foreach (var (k, v) in bytes)
            if (k.StartsWith("ui/i18n/", StringComparison.Ordinal) && k.EndsWith(".json", StringComparison.Ordinal) && k.Count(ch => ch == '/') == 2)
                state.Phrases[k["ui/i18n/".Length..^".json".Length]] = Encoding.UTF8.GetString(v);
        state.License = bytes.TryGetValue("LICENSE.txt", out var lic) ? Encoding.UTF8.GetString(lic) : null;
        state.Assemblies = bytes.Where(x => x.Key.StartsWith("engine/", StringComparison.Ordinal) && x.Key.Count(ch => ch == '/') == 1 && x.Key.EndsWith(".dll", StringComparison.Ordinal))
            .ToDictionary(x => x.Key["engine/".Length..^".dll".Length], x => (x.Value, bytes.GetValueOrDefault(x.Key[..^".dll".Length] + ".pdb")), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>The catalogue manifest kept beside an installed version, read as it is (not checked: Verify does that); null when it cannot be read.</summary>
    internal static ExtensionManifest? KeptManifest(string root, ExtensionEntry entry)
    {
        try
        {
            var path = Path.Combine(root, entry.Id, entry.Version, ExtensionPackage.KeptManifest);
            return File.Exists(path) && JsonNode.Parse(File.ReadAllText(path)) is JsonObject j ? ExtensionManifest.Parse(j) : null;
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ExtensionException or InvalidOperationException) { return null; }
    }

    [RequiresUnreferencedCode(Untrimmed)]
    static ILapinModule Instantiate(ExtensionState state, ModuleLoader.ModuleManifest m)
    {
        var simple = m.Assembly[..^".dll".Length];
        var ctx = new ExtensionLoadContext(state.Id, state.Assemblies!);
        var asm = ctx.LoadOwn(simple);
        var type = asm.GetTypes().FirstOrDefault(t => typeof(ILapinModule).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null)
                   ?? throw new ExtensionException($"{m.Assembly} has no engine module (ILapinModule) Lapin can make.");
        var module = (ILapinModule)Activator.CreateInstance(type)!;
        if (module.Id != m.Id) throw new ExtensionException($"{m.Assembly} says it is „{module.Id}”, its module.json says „{m.Id}”.");
        return module;
    }

    /// <summary>
    /// The extensions' modules registered by <see cref="ModuleCatalog"/>: one whose <c>Register</c> threw (an extension built
    /// against an API that changed) is turned off with why, and nothing of it stays in the catalog.
    /// </summary>
    public static void Failed(IEnumerable<ExtensionState> states, ILapinModule module, Exception e)
    {
        var s = states.FirstOrDefault(x => ReferenceEquals(x.Module, module));
        s?.Fail($"It could not start: {e.GetType().Name}: {e.Message}");
    }
}
