using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Lapin.Platform;

/// <summary>
/// An extension's tools (decision 1011, contract 1.2): programs of its own, native, run as separate processes, never loaded into the
/// engine (docs/plan-extension-modules.md §1.1: Revit import carries a pinned rvt-rs, decision 1007). A package holds them at
/// <c>tools/&lt;rid&gt;/&lt;name&gt;</c> (<c>.exe</c> on Windows), one folder per platform; its manifest names each in <c>tools</c> and
/// asks for the permission <c>process</c>. Native code anywhere else is still refused. The tools come with the package's checks (the
/// store's signature over the zip, FILES.sha256); this class gives a module the path of its own tool for this computer, the file
/// checked against its package's hash at every ask, so a tool changed after the start never runs.
/// </summary>
public static class ExtensionTools
{
    /// <summary>The platforms a package may carry tools for, as .NET names them.</summary>
    public static readonly string[] Rids = ["osx-arm64", "osx-x64", "win-x64", "win-arm64", "linux-x64", "linux-arm64"];

    /// <summary>This computer's platform among <see cref="Rids"/>; null on any other.</summary>
    public static string? CurrentRid
    {
        get
        {
            var arch = RuntimeInformation.OSArchitecture switch { Architecture.Arm64 => "arm64", Architecture.X64 => "x64", _ => null };
            var os = OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsWindows() ? "win" : OperatingSystem.IsLinux() ? "linux" : null;
            return arch == null || os == null ? null : $"{os}-{arch}";
        }
    }

    /// <summary>A tool's name as a manifest gives it: a plain file name without extension.</summary>
    public static bool IsName(string s) => s.Length is > 0 and <= 64 && s.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && char.IsAsciiLetterOrDigit(s[0]);

    /// <summary>
    /// Where a package path is a declared tool: <c>tools/&lt;rid&gt;/&lt;name&gt;</c> or <c>&lt;name&gt;.exe</c> under a win- rid, with
    /// the name among <paramref name="declared"/>. False for any other path.
    /// </summary>
    public static bool IsToolPath(string path, IReadOnlyCollection<string> declared)
    {
        var parts = path.Split('/');
        if (parts.Length != 3 || parts[0] != "tools" || !Rids.Contains(parts[1])) return false;
        var file = parts[2];
        var name = parts[1].StartsWith("win-", StringComparison.Ordinal) && file.EndsWith(".exe", StringComparison.Ordinal) ? file[..^4] : file;
        return declared.Contains(name);
    }

    /// <summary>One extension's tools for this computer: name → its file's package path, SHA-256 and size, and where its bytes are.</summary>
    sealed record Entry(string Id, string Version, string? Folder, IReadOnlyDictionary<string, (string Path, string Sha256, long Size, byte[]? Bytes)> Tools);

    static readonly ConcurrentDictionary<string, Entry> ByModule = new(StringComparer.Ordinal);

    /// <summary>
    /// The loader's record of a let-in extension's tools for this computer (<see cref="ExtensionLoader"/>): from its unpacked folder
    /// when installed, from the checked bytes in the developer mode (written out on the first ask, to a folder of their own).
    /// </summary>
    internal static void Register(ExtensionPackage.Checked c, string? installedFolder)
    {
        var rid = CurrentRid;
        var tools = new Dictionary<string, (string, string, long, byte[]?)>(StringComparer.Ordinal);
        foreach (var name in c.Manifest.Tools)
        {
            if (rid == null) break;
            var path = $"tools/{rid}/{name}" + (rid.StartsWith("win-", StringComparison.Ordinal) ? ".exe" : "");
            if (!c.Files.TryGetValue(path, out var want)) continue;
            tools[name] = (path, want.Sha256, want.Size, installedFolder == null ? c.Entries.GetValueOrDefault(path) : null);
        }
        if (c.Module is { } m) ByModule[m.Id] = new Entry(c.Manifest.Id, c.Manifest.Version, installedFolder, tools);
    }

    /// <summary>Forgets every record (a test's fresh start).</summary>
    internal static void Clear() => ByModule.Clear();

    /// <summary>
    /// The path of the module <paramref name="moduleId"/>'s tool <paramref name="name"/> for this computer, ready to run (marked
    /// executable), its bytes checked against its package; null when the extension carries none for this platform (or the module is
    /// no extension). An <see cref="ExtensionException"/> when the file was changed or removed since it was installed.
    /// </summary>
    public static string? Find(string moduleId, string name)
    {
        if (!ByModule.TryGetValue(moduleId, out var e) || !e.Tools.TryGetValue(name, out var t)) return null;
        string file;
        if (e.Folder != null) file = Path.Combine(e.Folder, t.Path.Replace('/', Path.DirectorySeparatorChar));
        else
        {
            // The developer mode installs nothing: the tool goes to a folder of its own under the system's temporary one, named by its hash.
            var dir = Path.Combine(Path.GetTempPath(), "lapin-extension-tools", e.Id, e.Version, t.Sha256[..16]);
            file = Path.Combine(dir, Path.GetFileName(t.Path));
            if (!File.Exists(file) || Hash(file) != (t.Sha256, t.Size))
            {
                Directory.CreateDirectory(dir);
                var temp = file + ".part";
                File.WriteAllBytes(temp, t.Bytes ?? []);
                File.Move(temp, file, overwrite: true);
            }
        }
        if (!File.Exists(file)) throw new ExtensionException($"Its tool „{name}” is missing: install the extension again.");
        if (Hash(file) != (t.Sha256, t.Size)) throw new ExtensionException($"Its tool „{name}” was changed since it was installed: it was not run. Install the extension again.");
        if (!OperatingSystem.IsWindows())
        {
            const UnixFileMode Run = UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
            if ((File.GetUnixFileMode(file) & UnixFileMode.UserExecute) == 0) File.SetUnixFileMode(file, Run);
        }
        return file;
    }

    static (string, long) Hash(string file)
    {
        var b = File.ReadAllBytes(file);
        return (ExtensionPackage.Sha256Hex(b), b.LongLength);
    }
}
