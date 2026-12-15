using System.Text.Json.Nodes;

namespace Lapin.Platform;

/// <summary>
/// The desktop host's <c>extensions.install</c>, <c>uninstall</c>, <c>enable</c>, <c>disable</c> and <c>modules</c> (docs/plan-extension-modules.md
/// §1.2, §4.3): a package is checked whole (<see cref="ExtensionPackage.Check"/>) before a byte of it is written, unpacked beside the
/// running version and named in modules.json; every change takes effect at the next start, when <see cref="ExtensionLoader"/> checks
/// it all again. Only this computer's own interface reaches these (the host refuses a guest); the browser engine has none.
/// </summary>
/// <param name="host">Where extensions live and the store keys.</param>
/// <param name="started">What this start loaded and refused.</param>
public sealed class ExtensionInstaller(ExtensionHostInfo host, IReadOnlyList<ExtensionState> started)
{
    public ExtensionHostInfo Host => host;
    public IReadOnlyList<ExtensionState> Started => started;

    RevocationList? _revoked = ExtensionRevocations.ReadStored(host.Root, host.Keys);
    /// <summary>The revocation list in force: the newest the engine verified, kept under the extensions' folder (§4.3).</summary>
    public RevocationList? Revoked => _revoked;

    /// <summary>A version the list in force withdraws is not installed: why.</summary>
    void RefuseRevoked(ExtensionManifest m)
    {
        if (_revoked?.Match(m.Id, m.Version, m.Sha256) is { } r)
            throw new ExtensionException($"„{m.Name}” {m.Version} is not installed: {ExtensionRevocations.Problem(r)}");
    }

    /// <summary>
    /// <c>{data?, sig?}</c>: the catalogue's revocation list and its signature file, each in base64, as the interface read them beside
    /// the index. The engine verifies the signature itself with the store keys it carries (never trusting the interface) and keeps
    /// the list when it is newer than the one kept; an older one is left. Without <c>data</c>: the list in force, as it is.
    /// Answers when the list in force was made, how many entries it has, whether the one given was taken (or was older), and the
    /// installed extension modules it withdraws (each turned off at the next start).
    /// </summary>
    public JsonObject Revocations(JsonObject p)
    {
        bool taken = false, older = false;
        if (Str(p, "data") is { Length: > 0 } data)
        {
            byte[] bytes, sig;
            try { bytes = Convert.FromBase64String(data); sig = Convert.FromBase64String(Str(p, "sig")); }
            catch (FormatException) { throw new ExtensionException("The revocation list is not base64."); }
            var outcome = ExtensionRevocations.Accept(host.Root, host.Keys, bytes, sig);
            _revoked = outcome.Current;
            taken = outcome.Taken;
            older = outcome.Older;
        }
        var o = ExtensionRevocations.Describe(_revoked);
        o["taken"] = taken;
        o["older"] = older;
        var withdrawn = new JsonArray();
        foreach (var e in ExtensionLoader.ReadList(host.Root))
        {
            var sha = e.Sha256 ?? started.FirstOrDefault(x => x.Id == e.Id && x.Version == e.Version)?.Manifest?.Sha256 ?? ExtensionLoader.KeptManifest(host.Root, e)?.Sha256;
            if (_revoked?.Match(e.Id, e.Version, sha) is { } r) withdrawn.Add((JsonNode)new JsonObject { ["id"] = e.Id, ["version"] = e.Version, ["reason"] = r.Reason, ["date"] = r.Date });
        }
        o["withdrawn"] = withdrawn;
        return o;
    }

    static string Str(JsonObject p, string key) => p[key] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";

    /// <summary>
    /// <c>{manifest, data, eulaAccepted?}</c>: the catalogue's manifest of the extension (as the catalogue lists it, its package's
    /// SHA-256, size and signature with it), the package zip in base64, and the licence agreement's version the user accepted.
    /// </summary>
    public JsonObject Install(JsonObject p)
    {
        if (p["manifest"] is not JsonObject manifestJson) throw new ExtensionException("Install needs the extension's manifest.");
        byte[] zip;
        try { zip = Convert.FromBase64String(Str(p, "data")); }
        catch (FormatException) { throw new ExtensionException("The package is not base64."); }
        var manifest = ExtensionManifest.Parse(manifestJson);
        RefuseRevoked(manifest);
        var c = ExtensionPackage.Check(zip, manifest, host.Keys);
        if (manifest.EulaVersion is { Length: > 0 } eula && Str(p, "eulaAccepted") != eula)
            throw new ExtensionException($"„{manifest.Name}” is installed only once its licence agreement ({eula}) is accepted.");

        Unpack(manifest.Id, manifest.Version, c, zip, manifestJson);
        var list = ExtensionLoader.ReadList(host.Root).Where(e => e.Id != manifest.Id).ToList();
        // From the store: a copy of the same id installed from a file is replaced by the store's.
        list.Add(new ExtensionEntry(manifest.Id, manifest.Version));
        ExtensionLoader.WriteList(host.Root, list);
        return new JsonObject { ["id"] = manifest.Id, ["version"] = manifest.Version, ["restart"] = true };
    }

    /// <summary>A checked package unpacked beside the running version (a temporary folder moved into place), its zip and manifest kept with it.</summary>
    void Unpack(string id, string version, ExtensionPackage.Checked c, byte[] zip, JsonObject kept)
    {
        var idDir = Path.Combine(host.Root, id);
        var final = Path.Combine(idDir, version);
        var temp = Path.Combine(idDir, $"{version}.tmp-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temp);
        try
        {
            var root = Path.GetFullPath(temp) + Path.DirectorySeparatorChar;
            foreach (var (rel, bytes) in c.Entries)
            {
                var path = Path.GetFullPath(Path.Combine(temp, rel));
                // SafePath has refused every way out already; this is the last word.
                if (!path.StartsWith(root, StringComparison.Ordinal)) throw new ExtensionException($"„{rel}” would be written outside the extension's folder.");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllBytes(path, bytes);
            }
            File.WriteAllBytes(Path.Combine(temp, ExtensionPackage.KeptZip), zip);
            File.WriteAllText(Path.Combine(temp, ExtensionPackage.KeptManifest), kept.ToJsonString() + "\n");
            // The same version again (a damaged copy): its folder is replaced. Its assemblies were loaded from memory, so nothing holds it.
            if (Directory.Exists(final)) Directory.Delete(final, recursive: true);
            Directory.Move(temp, final);
        }
        catch
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, recursive: true); } catch (IOException) { }
            throw;
        }
    }

    /// <summary>
    /// <c>{manifest, data}</c>, checked as an install checks it, nothing written: what the install dialog shows before the user agrees
    /// (the licence text, the licence agreement's, the module, its contract and requirements).
    /// </summary>
    public JsonObject Inspect(JsonObject p)
    {
        if (p["manifest"] is not JsonObject manifestJson) throw new ExtensionException("Inspect needs the extension's manifest.");
        byte[] zip;
        try { zip = Convert.FromBase64String(Str(p, "data")); }
        catch (FormatException) { throw new ExtensionException("The package is not base64."); }
        var inspected = ExtensionManifest.Parse(manifestJson);
        RefuseRevoked(inspected);
        var c = ExtensionPackage.Check(zip, inspected, host.Keys);
        string? Text(string? rel) => rel != null && c.Entries.TryGetValue(rel, out var t) ? System.Text.Encoding.UTF8.GetString(t) : null;
        var o = new JsonObject
        {
            ["id"] = c.Manifest.Id,
            ["version"] = c.Manifest.Version,
            ["name"] = c.Manifest.Name,
            ["license"] = c.Manifest.License,
            ["licenseText"] = Text("LICENSE.txt"),
            ["engine"] = c.Module != null,
            ["ui"] = c.Entries.ContainsKey("ui/plugin.js"),
        };
        if (c.Manifest.EulaVersion != null) o["eula"] = new JsonObject { ["file"] = c.Manifest.EulaFile, ["version"] = c.Manifest.EulaVersion, ["text"] = Text(c.Manifest.EulaFile) };
        if (c.Module is { } m)
        {
            o["module"] = m.Id;
            o["contract"] = m.Contract;
            if (LapinContract.Problem(m.Contract) is { } problem) o["problem"] = problem;
            else if (m.RequiredIds().FirstOrDefault(r => r != CoreModule.ModuleId && !host.Modules.Contains(r)) is { } missing) o["problem"] = $"It needs „{missing}”, which this edition does not have.";
        }
        return o;
    }

    // ------------------------------------------------------------------ installed from a file (docs/plan-extension-sideload.md, E1)

    /// <summary>A package or folder named by the user: the zip (a folder packed in memory), its SHA-256 (none for a folder).</summary>
    sealed record Local(string Path, bool Folder, byte[] Zip, string? Sha256);

    static Local ReadLocal(JsonObject p)
    {
        var path = Str(p, "path");
        if (path.Length == 0 || !System.IO.Path.IsPathFullyQualified(path)) throw new ExtensionException("Install from file needs the full path of a .lapinext or .zip file, or of a folder.");
        path = System.IO.Path.GetFullPath(path);
        if (Directory.Exists(path)) return new Local(path, true, ExtensionSideload.PackFolder(path), null);
        if (!File.Exists(path)) throw new ExtensionException($"There is no file or folder at „{path}”.");
        var ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".lapinext" or ".zip")) throw new ExtensionException("Lapin installs an extension from a .lapinext or .zip file, or from a folder.");
        if (new FileInfo(path).Length > ExtensionPackage.MaxPackage) throw new ExtensionException("The file is too large for an extension.");
        var zip = File.ReadAllBytes(path);
        return new Local(path, false, zip, ExtensionPackage.Sha256Hex(zip));
    }

    /// <summary>The store's ids an install from a file may not take: kept, installed, and those the call hands over (<c>catalogueIds</c>, then kept).</summary>
    HashSet<string> StoreIds(JsonObject p)
    {
        if (p["catalogueIds"] is JsonArray given)
            ExtensionSideload.RememberCatalogueIds(host.Root, given.Select(n => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "").Where(s => s.Length > 0));
        return ExtensionSideload.StoreIds(host.Root, ExtensionLoader.ReadList(host.Root));
    }

    /// <summary>What refuses a checked package from a file beyond its own checks, in sentences: none, and it can be installed.</summary>
    List<string> Refusals(ExtensionPackage.Checked c, Local local, IReadOnlySet<string> storeIds)
    {
        var o = new List<string>();
        var m = c.Manifest;
        if (!host.SideloadAllowed) o.Add(ExtensionSideload.OffProblem);
        try { ExtensionSideload.Refuse(c, storeIds); }
        catch (ExtensionException e) { o.Add(e.Message); }
        if (_revoked?.Match(m.Id, m.Version, local.Sha256) is { } r) o.Add($"„{m.Name}” {m.Version} is not installed: {ExtensionRevocations.Problem(r)}");
        if (host.Reserved?.Contains(m.ModuleId) == true || host.Modules.Contains(m.ModuleId)) o.Add($"Its module „{m.ModuleId}” has the id of a module Lapin has already (built in).");
        if (c.Module is { } module)
        {
            if (LapinContract.Problem(module.Contract) is { } contract) o.Add(contract);
            foreach (var req in module.RequiredIds().Where(x => x != CoreModule.ModuleId))
            {
                if (!host.Modules.Contains(req)) { o.Add($"It needs „{req}”, which this edition does not have."); continue; }
                if (LapinContract.ApiProblem(req, module.RangeOf(req), host.Apis.TryGetValue(req, out var api) ? api : null) is { } apiProblem) o.Add(apiProblem);
            }
        }
        if (local.Folder && (local.Path + System.IO.Path.DirectorySeparatorChar).StartsWith(System.IO.Path.GetFullPath(host.Root) + System.IO.Path.DirectorySeparatorChar, StringComparison.Ordinal)) o.Add("A folder inside Lapin's own extensions folder cannot be installed.");
        return o;
    }

    /// <summary>
    /// <c>{path, catalogueIds?}</c>: what a .lapinext or .zip file, or a folder, holds, read and checked as installLocal would, nothing
    /// kept (a folder is packed in memory): its id, name, version, author (as claimed), licence and its text, the parts (python tools,
    /// interface, engine), permissions, requirements, contract, SHA-256, and the problems that would refuse it (none: it can be installed).
    /// </summary>
    public JsonObject InspectLocal(JsonObject p)
    {
        var local = ReadLocal(p);
        var storeIds = StoreIds(p);
        var problems = new List<string>();
        ExtensionManifest? m = null;
        ExtensionPackage.Checked? c = null;
        try { m = ExtensionSideload.ManifestOf(local.Zip).Manifest; }
        catch (ExtensionException e) { problems.Add(e.Message); }
        if (m != null)
        {
            try { c = ExtensionSideload.Check(local.Zip, host.Keys).Checked; }
            catch (ExtensionException e) { problems.Add(e.Message); }
        }
        if (c != null) problems.AddRange(Refusals(c, local, storeIds));
        else if (m != null && ExtensionSideload.ReservedProblem(m.Id, storeIds) is { } reserved) problems.Add(reserved);
        if (m != null && ExtensionLoader.ReadList(host.Root).FirstOrDefault(e => e.Id == m.Id) is { Sideload: false } store)
            problems.Add($"„{m.Id}” is installed from Lapin Extensions ({store.Version}): uninstall it first.");
        string? Text(string rel) => c != null && c.Entries.TryGetValue(rel, out var t) ? System.Text.Encoding.UTF8.GetString(t) : null;
        var python = new JsonArray();
        foreach (var t in m?.Python ?? []) python.Add((JsonNode)t.ToJson());
        var hasUi = c != null ? c.Entries.ContainsKey("ui/plugin.js") : m?.Json?["ui"] != null;
        var hasEngine = c != null ? c.Module != null : m?.EngineAssembly != null;
        var o = new JsonObject
        {
            ["id"] = m?.Id,
            ["name"] = m?.Name,
            ["version"] = m?.Version,
            ["author"] = m?.Author,
            ["license"] = m?.License,
            ["licenseText"] = Text("LICENSE.txt"),
            ["parts"] = new JsonObject { ["python"] = python, ["ui"] = hasUi, ["engine"] = hasEngine },
            ["permissions"] = new JsonArray([.. (m?.Permissions ?? []).Select(x => (JsonNode)JsonValue.Create(x)!)]),
            ["source"] = ExtensionEntry.SideloadSource,
            ["verified"] = false,
            ["folder"] = local.Folder,
            ["path"] = local.Path,
            ["sha256"] = local.Sha256,
            ["size"] = local.Folder ? null : local.Zip.LongLength,
            ["restart"] = hasUi || hasEngine,
        };
        if (c?.Module is { } module)
        {
            o["module"] = module.Id;
            o["contract"] = module.Contract;
            var requires = new JsonObject();
            foreach (var r in module.RequiredIds()) requires[r] = module.RangeOf(r);
            o["requires"] = requires;
        }
        else if (m?.Contract != null) o["contract"] = m.Contract;
        if (m?.Sdk != null) o["sdk"] = m.Sdk;
        o["problems"] = new JsonArray([.. problems.Distinct().Select(x => (JsonNode)JsonValue.Create(x)!)]);
        o["installable"] = problems.Count == 0;
        return o;
    }

    /// <summary>
    /// <c>{path, accepted, catalogueIds?}</c>: a .lapinext or .zip file, or a folder, installed by the user's explicit act. Without
    /// <c>accepted: true</c> nothing is kept and the answer is <see cref="InspectLocal"/>'s, with <c>installed: false</c>. Checked as an install
    /// from the store, but for the signature, and refused for any of <see cref="InspectLocal"/>'s problems; then a package is unpacked to
    /// <c>&lt;user-dir&gt;/extensions/&lt;id&gt;/&lt;version&gt;/</c> with its SHA-256 pinned, a folder recorded as it is (read again at each
    /// start), and modules.json names it (source "sideload", accepted). Its interface and engine parts take effect at the next start.
    /// </summary>
    public JsonObject InstallLocal(JsonObject p)
    {
        if (p["accepted"] is not JsonValue av || !av.TryGetValue<bool>(out var accepted) || !accepted)
        {
            var summary = InspectLocal(p);
            summary["installed"] = false;
            return summary;
        }
        var local = ReadLocal(p);
        var storeIds = StoreIds(p);
        var (c, kept) = ExtensionSideload.Check(local.Zip, host.Keys);
        var m = c.Manifest;
        if (Refusals(c, local, storeIds).FirstOrDefault() is { } refused) throw new ExtensionException(refused);
        var list = ExtensionLoader.ReadList(host.Root);
        if (list.FirstOrDefault(e => e.Id == m.Id) is { Sideload: false } store) throw new ExtensionException($"„{m.Id}” is installed from Lapin Extensions ({store.Version}): uninstall it first.");
        if (started.Any(x => x.Id == m.Id && x.Dev)) throw new ExtensionException($"„{m.Id}” is loaded by the developer mode ({ExtensionLoader.DevVariable}): start Lapin without it to install it.");
        ExtensionEntry entry;
        if (local.Folder) entry = new ExtensionEntry(m.Id, m.Version, Source: ExtensionEntry.SideloadSource, Accepted: true, Folder: true, FolderPath: local.Path);
        else
        {
            Unpack(m.Id, m.Version, c, local.Zip, kept);
            entry = new ExtensionEntry(m.Id, m.Version, Source: ExtensionEntry.SideloadSource, Sha256: local.Sha256, Accepted: true);
        }
        list = [.. list.Where(e => e.Id != m.Id), entry];
        ExtensionLoader.WriteList(host.Root, list);
        var python = new JsonArray();
        foreach (var t in m.Python ?? []) python.Add((JsonNode)t.ToJson());
        var restart = c.Module != null || c.Entries.ContainsKey("ui/plugin.js");
        return new JsonObject
        {
            ["installed"] = true, ["id"] = m.Id, ["version"] = m.Version, ["name"] = m.Name, ["source"] = ExtensionEntry.SideloadSource, ["verified"] = false,
            ["folder"] = local.Folder, ["sha256"] = local.Sha256, ["python"] = python, ["restart"] = restart,
        };
    }

    JsonObject Change(JsonObject p, Func<ExtensionEntry, ExtensionEntry> change)
    {
        var id = Str(p, "id");
        if (started.Any(x => x.Id == id && x.Dev)) throw new ExtensionException($"„{id}” is loaded by the developer mode ({ExtensionLoader.DevVariable}): start Lapin without it to change the installed one.");
        var list = ExtensionLoader.ReadList(host.Root);
        var i = list.FindIndex(e => e.Id == id);
        if (i < 0) throw new ExtensionException($"„{id}” is not an installed extension module.");
        list[i] = change(list[i]);
        ExtensionLoader.WriteList(host.Root, list);
        return new JsonObject { ["id"] = id, ["enabled"] = list[i].Enabled, ["pendingRemoval"] = list[i].PendingRemoval, ["restart"] = true };
    }

    /// <summary><c>{id}</c>: removed at the next start, before anything loads.</summary>
    public JsonObject Uninstall(JsonObject p) => Change(p, e => e with { PendingRemoval = true });
    /// <summary><c>{id}</c>: loaded from the next start (an uninstall not yet done is taken back).</summary>
    public JsonObject Enable(JsonObject p) => Change(p, e => e with { Enabled = true, PendingRemoval = false });
    /// <summary><c>{id}</c>: not loaded from the next start, kept installed.</summary>
    public JsonObject Disable(JsonObject p) => Change(p, e => e with { Enabled = false });

    /// <summary>The most a Python tool's file may hold to be handed to My tools.</summary>
    public const int MaxPythonSource = 1024 * 1024;

    /// <summary>An installed extension's line in modules.json, by the call's <c>id</c>; one being uninstalled is not.</summary>
    ExtensionEntry InstalledEntry(JsonObject p)
    {
        var id = Str(p, "id");
        if (!ExtensionPackage.IsId(id)) throw new ExtensionException("Name the extension by its id.");
        var e = ExtensionLoader.ReadList(host.Root).FirstOrDefault(x => x.Id == id);
        if (e is null || e.PendingRemoval) throw new ExtensionException($"„{id}” is not an installed extension.");
        return e;
    }

    /// <summary>
    /// <c>{id}</c> (docs/plan-extension-sideload.md §7, decision 3580): the Python tools of an installed extension, for My tools, as
    /// <c>{id, version, sources: [{file, label, icon?, group?, code}]}</c>, label, icon and group from its manifest's <c>python</c>.
    /// Only the files the manifest lists, read from its own folder (<see cref="ExtensionSideload.ReadInside"/>: no way out, no link),
    /// each as its package lists it; and only while what is installed still holds: a store extension's signature, a side-loaded
    /// package's pinned SHA-256 (else <see cref="ExtensionSideload.ReplacedProblem"/>), the edition's <c>"sideload"</c>, the user's
    /// acceptance, the reserved ids, the revocation list in force. A turned-off extension gives none.
    /// </summary>
    public JsonObject PythonSources(JsonObject p)
    {
        var e = InstalledEntry(p);
        if (!e.Enabled) throw new ExtensionException($"„{e.Id}” is turned off: turn it on to use its Python tools.");
        string root;
        ExtensionPackage.Checked c;
        if (e.Sideload)
        {
            if (!host.SideloadAllowed) throw new ExtensionException(ExtensionSideload.OffProblem);
            if (!e.Accepted) throw new ExtensionException(ExtensionSideload.NotAcceptedProblem);
            if (e.Folder)
            {
                if (e.FolderPath is not { } folder || !Directory.Exists(folder)) throw new ExtensionException($"Its folder „{e.FolderPath}” is gone: install it again, or uninstall it.");
                root = Path.GetFullPath(folder);
                c = ExtensionSideload.Check(ExtensionSideload.PackFolder(root), host.Keys).Checked;
                if (c.Manifest.Id != e.Id) throw new ExtensionException($"Its folder now holds another extension („{c.Manifest.Id}”): install that one, or uninstall this one.");
            }
            else
            {
                root = Path.Combine(host.Root, e.Id, e.Version);
                var zipPath = Path.Combine(root, ExtensionPackage.KeptZip);
                if (!File.Exists(zipPath)) throw new ExtensionException("Its package is missing: install it again from its file.");
                var zip = File.ReadAllBytes(zipPath);
                // The pin first, as at a start: a zip replaced on disk is never read further.
                if (e.Sha256 is null || ExtensionPackage.Sha256Hex(zip) != e.Sha256) throw new ExtensionException(ExtensionSideload.ReplacedProblem);
                c = ExtensionSideload.Check(zip, host.Keys).Checked;
                if (c.Manifest.Id != e.Id || c.Manifest.Version != e.Version) throw new ExtensionException("Its folder holds another extension or version.");
            }
            ExtensionSideload.Refuse(c, ExtensionSideload.StoreIds(host.Root, ExtensionLoader.ReadList(host.Root)));
        }
        else
        {
            root = Path.Combine(host.Root, e.Id, e.Version);
            var signed = ExtensionLoader.KeptManifest(host.Root, e) ?? throw new ExtensionException("Its manifest is missing or damaged: install it again.");
            var zipPath = Path.Combine(root, ExtensionPackage.KeptZip);
            if (!File.Exists(zipPath)) throw new ExtensionException("Its package is missing: install it again.");
            c = ExtensionPackage.Check(File.ReadAllBytes(zipPath), signed, host.Keys);
            if (c.Manifest.Id != e.Id || c.Manifest.Version != e.Version) throw new ExtensionException("Its folder holds another extension or version.");
        }
        var m = c.Manifest;
        if (_revoked?.Match(m.Id, m.Version, e.Sha256 ?? (e.Folder ? null : m.Sha256)) is { } r)
            throw new ExtensionException($"„{m.Name}” {m.Version}: {ExtensionRevocations.Problem(r)}");
        var strict = new System.Text.UTF8Encoding(false, throwOnInvalidBytes: true);
        var sources = new JsonArray();
        foreach (var t in m.Python ?? [])
        {
            if (!c.Files.TryGetValue(t.File, out var want)) throw new ExtensionException($"Its manifest names „{t.File}”, which its package does not hold.");
            var bytes = ExtensionSideload.ReadInside(root, t.File, MaxPythonSource);
            if (bytes.LongLength != want.Size || ExtensionPackage.Sha256Hex(bytes) != want.Sha256)
                throw new ExtensionException($"Its file „{t.File}” was changed after it was installed: install it again.");
            string code;
            try { code = strict.GetString(bytes); }
            catch (System.Text.DecoderFallbackException) { throw new ExtensionException($"Its file „{t.File}” is not UTF-8 text."); }
            var o = t.ToJson();
            o["code"] = code.StartsWith('﻿') ? code[1..] : code;
            sources.Add((JsonNode)o);
        }
        return new JsonObject { ["id"] = e.Id, ["version"] = m.Version, ["sources"] = sources };
    }

    /// <summary>
    /// <c>{id}</c> (decision 3580): where an installed extension lives on this computer, for the desktop shell to show in the file manager
    /// (the engine starts no program): <c>{id, path, folder, source}</c>, a folder install's own folder or the installed version's.
    /// </summary>
    public JsonObject Reveal(JsonObject p)
    {
        var e = InstalledEntry(p);
        var path = e.Folder ? e.FolderPath : Path.Combine(host.Root, e.Id, e.Version);
        if (path is null || !Directory.Exists(path)) throw new ExtensionException($"Its folder „{path}” is gone: install it again, or uninstall it.");
        return new JsonObject { ["id"] = e.Id, ["path"] = Path.GetFullPath(path), ["folder"] = e.Folder, ["source"] = e.Source };
    }

    /// <summary>
    /// The installed extension modules. <c>modules</c>: the interface halves of those this start loaded, as the interface loader
    /// takes them before boot (ui/src/platform/extensions/plugins.ts: <c>{id, version, sdk, js, css?, phrases?}</c>, phrases by
    /// language as the table's JSON text), read from the bytes checked at this start. <c>installed</c>: every one, as modules.json
    /// says now and as this start found it (status, why it was refused, whether a restart would change anything), for
    /// Extensions → Installed. And Lapin's contract version.
    /// </summary>
    public JsonObject Modules(JsonObject p)
    {
        var now = ExtensionLoader.ReadList(host.Root);
        var installed = new JsonArray();
        var plugins = new JsonArray();
        var restart = false;
        foreach (var id in started.Select(s => s.Id).Concat(now.Select(e => e.Id)).Distinct())
        {
            var s = started.FirstOrDefault(x => x.Id == id);
            var e = now.FirstOrDefault(x => x.Id == id);
            var o = new JsonObject
            {
                ["id"] = id,
                ["version"] = s?.Version ?? e?.Version,
                ["status"] = s?.Status ?? "pending",
                ["enabled"] = e?.Enabled ?? false,
                ["pendingRemoval"] = e == null || e.PendingRemoval,
            };
            // The developer mode's (LAPIN_DEV_EXTENSIONS): loaded from its folder at this start, unsigned; nothing installed changes it.
            if (s?.Dev == true)
            {
                o["dev"] = true;
                o["enabled"] = true;
                o["pendingRemoval"] = false;
            }
            // What the next start does differently from this one.
            // A folder install's version is its folder's at each start: a new one there is no change of the line.
            var changes = s?.Dev != true && (e == null || e.PendingRemoval || s == null || (e.Version != s.Version && !e.Folder) || e.Enabled != s.Entry.Enabled);
            if (changes) { o["restart"] = true; restart = true; }
            if (e != null && s != null && e.Version != s.Version && !e.Folder) o["nextVersion"] = e.Version;
            // Where it came from (decision 3512): the store's are Verified; one installed from a file or a folder is not.
            var entry = e ?? s?.Entry;
            o["source"] = entry?.Source ?? ExtensionEntry.StoreSource;
            o["verified"] = entry is { Sideload: false } && s?.Dev != true;
            if (entry is { Sideload: true })
            {
                if (entry.Folder) { o["folder"] = true; o["path"] = entry.FolderPath; }
                if (entry.Sha256 != null) o["sha256"] = entry.Sha256;
            }
            if (s?.Problem is { } problem) o["problem"] = problem;
            if (s?.ProblemKind is { } kind) o["problemKind"] = kind;
            // Installed since this start: its name from the manifest it was installed with (checked at the next start).
            var shown = s?.Manifest;
            if (shown == null && e is { Folder: false })
            {
                try { shown = JsonNode.Parse(File.ReadAllText(Path.Combine(host.Root, e.Id, e.Version, ExtensionPackage.KeptManifest))) is JsonObject j ? ExtensionManifest.Parse(j) : null; }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ExtensionException) { }
            }
            if (shown is { } m)
            {
                o["name"] = m.Name;
                o["license"] = m.License;
                o["permissions"] = new JsonArray([.. m.Permissions.Select(x => (JsonNode)JsonValue.Create(x)!)]);
                if (m.Author != null) o["author"] = m.Author;
                if (m.EulaVersion != null) o["eula"] = new JsonObject { ["file"] = m.EulaFile, ["version"] = m.EulaVersion };
            }
            // Withdrawn by the list in force: refused at this start already, or (a list taken since) at the next.
            var revocation = e != null
                ? _revoked?.Match(e.Id, e.Version, e.Sha256 ?? (s?.Version == e.Version ? s.Manifest?.Sha256 : null) ?? (e.Folder ? null : ExtensionLoader.KeptManifest(host.Root, e)?.Sha256))
                : s?.Revocation;
            if (revocation != null)
            {
                o["revoked"] = revocation.ToJson();
                if (s?.Status == "loaded" && e is { PendingRemoval: false }) { o["restart"] = true; restart = true; }
            }
            if (s?.ModuleId is { } moduleId) o["module"] = moduleId;
            if (s?.Contract is { } contract) o["contract"] = contract;
            installed.Add((JsonNode)o);
            if (s is { Status: "loaded", Js: { } js })
            {
                var phrases = new JsonObject();
                foreach (var (lang, text) in s.Phrases) phrases[lang] = text;
                var plugin = new JsonObject { ["id"] = s.Id, ["version"] = s.Version, ["sdk"] = s.Manifest?.Sdk ?? "", ["js"] = js, ["phrases"] = phrases };
                if (s.Css != null) plugin["css"] = s.Css;
                plugins.Add((JsonNode)plugin);
            }
        }
        // sideload: whether this edition installs and loads extensions from a file (its product's "sideload"; decision 3580: the
        // interface hides Install from file… when it is false).
        return new JsonObject { ["contract"] = LapinContract.Version, ["restart"] = restart, ["sideload"] = host.SideloadAllowed, ["modules"] = plugins, ["installed"] = installed };
    }
}
