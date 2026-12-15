using System.IO.Compression;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Platform;

/// <summary>
/// Extensions installed from a file or a folder by the user (docs/plan-extension-sideload.md, decision 3512, stage E1): the same
/// <c>.lapinext</c> zip a store extension is, unsigned, so loaded only by the user's explicit act (<see cref="ExtensionEntry.Accepted"/>),
/// its zip's SHA-256 pinned at install and checked at every start (<see cref="ExtensionEntry.Sha256"/>). Every check of a store package
/// but the signature still holds (<see cref="ExtensionPackage.Check"/> unsigned: FILES.sha256, safe paths, no native code, the module,
/// its contract and requirements), and a few more: the store's ids and any id starting with <c>lapin.</c> are reserved, no programs of
/// its own (tools/ is the store's only), never in safe mode, never when the edition says <c>"sideload": false</c>, and the revocation
/// list by id or by SHA-256. A folder install (the author's developer mode as a button) is packed again from the folder at each start,
/// its hidden files (a name starting with a dot) left out, and has no pinned hash.
/// </summary>
public static class ExtensionSideload
{
    /// <summary>The ids Lapin keeps for its own extensions: never taken by one installed from a file.</summary>
    public const string ReservedPrefix = "lapin.";
    /// <summary>The catalogue's ids as the interface last handed them over (<c>catalogueIds</c> of installLocal), kept beside modules.json.</summary>
    public const string CatalogueIdsFile = "catalogue-ids.json";
    /// <summary>The kinds of problem a side-loaded extension's state may carry (<see cref="ExtensionState.ProblemKind"/>).</summary>
    public const string SafeKind = "safe", OffKind = "sideload-off", NotAcceptedKind = "not-accepted", ReplacedKind = "replaced", ReservedKind = "reserved";

    public const string SafeProblem = "Lapin started in safe mode: no extension is loaded.";
    public const string SafeSideloadProblem = "Lapin started in safe mode: extensions installed from a file stay off until you turn them on.";
    public const string OffProblem = "This edition of Lapin does not load extensions installed from a file (its product says \"sideload\": false).";
    public const string NotAcceptedProblem = "It was installed from a file but not accepted: install it again from its file and confirm that you trust its author.";
    public const string ReplacedProblem = "Its package was replaced after it was installed (its SHA-256 is not the one pinned when you installed it): it was not loaded. Install it again from its file if you trust it.";

    /// <summary>The store's ids: the catalogue's as last handed over, and those of the store's extensions installed here.</summary>
    public static HashSet<string> StoreIds(string root, IEnumerable<ExtensionEntry> entries)
    {
        var o = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in entries) if (!e.Sideload) o.Add(e.Id);
        try
        {
            var path = Path.Combine(root, CatalogueIdsFile);
            if (File.Exists(path) && JsonNode.Parse(File.ReadAllText(path))?["ids"] is JsonArray a)
                foreach (var n in a) if (n is JsonValue v && v.TryGetValue<string>(out var id) && ExtensionPackage.IsId(id)) o.Add(id);
        }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException) { }
        return o;
    }

    /// <summary>The catalogue's ids kept (replacing those kept before), so that a start offline still reserves them.</summary>
    public static void RememberCatalogueIds(string root, IEnumerable<string> ids)
    {
        var a = new JsonArray();
        foreach (var id in ids.Where(ExtensionPackage.IsId).Distinct().Order(StringComparer.Ordinal)) a.Add((JsonNode)JsonValue.Create(id)!);
        Directory.CreateDirectory(root);
        AtomicFile.WriteText(Path.Combine(root, CatalogueIdsFile), new JsonObject { ["format"] = "lapin-catalogue-ids", ["version"] = 1, ["ids"] = a }.ToJsonString() + "\n");
    }

    /// <summary>Why an extension installed from a file cannot have this id; null when it can.</summary>
    public static string? ReservedProblem(string id, IReadOnlySet<string> storeIds)
    {
        if (id.StartsWith(ReservedPrefix, StringComparison.Ordinal))
            return $"Its id „{id}” starts with „{ReservedPrefix}”, which only Lapin's own extensions use: an extension installed from a file cannot take it.";
        if (storeIds.Contains(id))
            return $"Its id „{id}” is the id of an extension in Lapin Extensions: an extension installed from a file cannot take it. Install that one from the store.";
        return null;
    }

    /// <summary>Why a checked package cannot be loaded from a file, beyond the store's checks: a reserved id, programs of its own.</summary>
    internal static void Refuse(ExtensionPackage.Checked c, IReadOnlySet<string> storeIds)
    {
        if (ReservedProblem(c.Manifest.Id, storeIds) is { } reserved) throw new ExtensionException(reserved, ReservedKind);
        if (c.Manifest.Tools.Length > 0 || c.Files.Keys.Any(k => k.StartsWith("tools/", StringComparison.Ordinal)))
            throw new ExtensionException($"„{c.Manifest.Id}” carries programs of its own (tools/): only an extension from Lapin Extensions may.");
    }

    /// <summary>
    /// A package's own manifest.json read from its zip, with the <c>package</c> the store would give it made from the zip itself
    /// (its SHA-256 and size, no signature): the manifest an unsigned check runs against, and the one kept beside the installed copy.
    /// </summary>
    public static (ExtensionManifest Manifest, JsonObject Json) ManifestOf(byte[] zip)
    {
        JsonObject o;
        try
        {
            using var archive = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read);
            var e = archive.GetEntry("manifest.json") ?? throw new ExtensionException("The package has no manifest.json.");
            if (e.Length > 1024 * 1024) throw new ExtensionException("The package's manifest.json is too large.");
            using var s = e.Open();
            using var r = new StreamReader(s, Encoding.UTF8);
            o = JsonNode.Parse(r.ReadToEnd()) as JsonObject ?? throw new ExtensionException("The package's manifest.json is not an object.");
        }
        catch (InvalidDataException) { throw new ExtensionException("The file is not a zip Lapin can read."); }
        catch (System.Text.Json.JsonException) { throw new ExtensionException("The package's manifest.json is not JSON."); }
        o.Remove("package");
        o["package"] = new JsonObject { ["sha256"] = ExtensionPackage.Sha256Hex(zip), ["size"] = zip.LongLength };
        try { return (ExtensionManifest.Parse(o), o); }
        catch (InvalidOperationException) { throw new ExtensionException("The package's manifest.json has a field of the wrong kind."); }
    }

    /// <summary>A package from a file checked as the store's are, but for the signature: its manifest and its checked files.</summary>
    public static (ExtensionPackage.Checked Checked, JsonObject Json) Check(byte[] zip, IReadOnlyList<StoreKey> keys)
    {
        var (manifest, json) = ManifestOf(zip);
        return (ExtensionPackage.Check(zip, manifest, keys, unsigned: true), json);
    }

    /// <summary>
    /// A folder of an extension (manifest.json at its top) packed as its <c>.lapinext</c> would be, in memory: every file but the hidden
    /// ones (a name starting with a dot, at any depth), with the folder's own FILES.sha256 when it has one (checked), else one made.
    /// </summary>
    public static byte[] PackFolder(string folder)
    {
        var root = Path.GetFullPath(folder);
        if (!File.Exists(Path.Combine(root, "manifest.json"))) throw new ExtensionException($"The folder „{root}” has no manifest.json.");
        var files = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        long total = 0;
        foreach (var f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            var rel = Path.GetRelativePath(root, f).Replace(Path.DirectorySeparatorChar, '/');
            if (rel.Split('/').Any(x => x.StartsWith('.'))) continue;
            total += new FileInfo(f).Length;
            if (total > ExtensionPackage.MaxPackage) throw new ExtensionException("The folder holds too much for an extension.");
            if (files.Count >= 4000) throw new ExtensionException("The folder holds too many files.");
            files[rel] = File.ReadAllBytes(f);
        }
        if (!files.ContainsKey(ExtensionPackage.FilesList))
        {
            var list = new StringBuilder();
            foreach (var (rel, bytes) in files) list.Append($"{ExtensionPackage.Sha256Hex(bytes)} {bytes.Length} {rel}\n");
            files[ExtensionPackage.FilesList] = Encoding.UTF8.GetBytes(list.ToString());
        }
        var ms = new MemoryStream();
        using (var z = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (rel, bytes) in files)
            {
                using var s = z.CreateEntry(rel, CompressionLevel.Fastest).Open();
                s.Write(bytes);
            }
        return ms.ToArray();
    }

    /// <summary>
    /// A side-loaded installed extension checked at a start: the edition takes side-loading, the user accepted it, its package is the
    /// one pinned (or its folder read again), every store check but the signature, the side-loading rules; its texts and assemblies filled.
    /// </summary>
    internal static ExtensionPackage.Checked Verify(ExtensionHostInfo host, ExtensionEntry entry, ExtensionState state, IReadOnlySet<string> storeIds)
    {
        if (!host.SideloadAllowed) throw new ExtensionException(OffProblem, OffKind);
        if (!entry.Accepted) throw new ExtensionException(NotAcceptedProblem, NotAcceptedKind);
        if (entry.Folder)
        {
            if (entry.FolderPath is not { } folder || !Directory.Exists(folder)) throw new ExtensionException($"Its folder „{entry.FolderPath}” is gone: install it again, or uninstall it.");
            var (fc, _) = Check(PackFolder(folder), host.Keys);
            state.Manifest = fc.Manifest;
            if (fc.Manifest.Id != entry.Id) throw new ExtensionException($"Its folder now holds another extension („{fc.Manifest.Id}”): install that one, or uninstall this one.");
            Refuse(fc, storeIds);
            ExtensionLoader.Fill(state, fc.Entries, fc);
            return fc;
        }
        var dir = Path.Combine(host.Root, entry.Id, entry.Version);
        var zipPath = Path.Combine(dir, ExtensionPackage.KeptZip);
        if (!File.Exists(zipPath)) throw new ExtensionException("Its package is missing: install it again from its file.");
        var zip = File.ReadAllBytes(zipPath);
        // The pin first: a zip replaced on disk is never read further.
        if (entry.Sha256 is null || ExtensionPackage.Sha256Hex(zip) != entry.Sha256) throw new ExtensionException(ReplacedProblem, ReplacedKind);
        var (c, _) = Check(zip, host.Keys);
        state.Manifest = c.Manifest;
        if (c.Manifest.Id != entry.Id || c.Manifest.Version != entry.Version) throw new ExtensionException("Its folder holds another extension or version.");
        Refuse(c, storeIds);
        ExtensionLoader.Fill(state, ExtensionLoader.Unpacked(dir, c), c);
        return c;
    }

    /// <summary>
    /// A file of an installed extension read from its folder (E2's engine side, decision 3580: a Python tool's text for My tools): <paramref name="rel"/> a safe
    /// package path (<see cref="ExtensionPackage.SafePath"/>: no "..", no drive, no backslash), every step of it beneath
    /// <paramref name="root"/> a plain folder or file (a symbolic link, or a Windows junction, is refused: it could lead out of the folder),
    /// the result inside <paramref name="root"/>, at most <paramref name="max"/> bytes.
    /// </summary>
    public static byte[] ReadInside(string root, string rel, long max)
    {
        if (ExtensionPackage.SafePath(rel) is null) throw new ExtensionException($"„{rel}” is not a path inside an extension Lapin reads.");
        var top = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var at = top;
        foreach (var part in rel.Split('/'))
        {
            at = Path.Combine(at, part);
            FileSystemInfo info = Directory.Exists(at) ? new DirectoryInfo(at) : new FileInfo(at);
            if (info.LinkTarget != null || (info.Exists && (info.Attributes & FileAttributes.ReparsePoint) != 0))
                throw new ExtensionException($"„{rel}” goes through a link in the extension's folder: Lapin reads only the folder's own files.");
            if (!info.Exists) throw new ExtensionException($"Its file „{rel}” is missing: install it again.");
        }
        var full = Path.GetFullPath(at);
        if (!full.StartsWith(top + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(full))
            throw new ExtensionException($"„{rel}” is not a file inside the extension's folder.");
        if (new FileInfo(full).Length > max) throw new ExtensionException($"Its file „{rel}” is too large ({max / 1024} KB at most).");
        return File.ReadAllBytes(full);
    }

    /// <summary>
    /// Safe mode's start: nothing loads and nothing is removed; each installed extension says why, and those installed from a file are
    /// turned off in modules.json, to stay off until the user turns them on (docs/plan-extension-sideload.md §3).
    /// </summary>
    internal static List<ExtensionState> SafeStates(ExtensionHostInfo host)
    {
        var entries = ExtensionLoader.ReadList(host.Root);
        var o = new List<ExtensionState>();
        var changed = false;
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var wasOn = e.Enabled && !e.PendingRemoval;
            if (e.Sideload && e.Enabled) { entries[i] = e = e with { Enabled = false }; changed = true; }
            var s = new ExtensionState(e) { Manifest = e.Folder ? null : ExtensionLoader.KeptManifest(host.Root, e) };
            if (wasOn) s.Fail(e.Sideload ? SafeSideloadProblem : SafeProblem, SafeKind);
            o.Add(s);
        }
        if (changed)
            try { ExtensionLoader.WriteList(host.Root, entries); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { Console.Error.WriteLine($"lapin: safe mode: could not turn off the extensions installed from a file: {x.Message}"); }
        return o;
    }
}
