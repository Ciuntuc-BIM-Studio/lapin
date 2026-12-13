using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace Lapin.Protocol;

/// <summary>
/// Which project file each Lapin on this computer has open (in-app report #282: one file opened in two windows, and the
/// second's save wrote over the first's work without a word). Each engine says the file it holds in the user's folder, one small
/// file per project (named by the hash of its full path) with its process id and the time that process started, so a holder
/// that ended (or a process id reused since) is never taken for one. Opening a file another running Lapin holds is warned
/// about before it opens. Off (no folder) in the browser, a headless run and the tests that do not ask for it.
/// </summary>
public static class OpenProjects
{
    /// <summary>The folder the claims are kept in (the user's folder's <c>open</c>); null: nothing claimed, nothing told.</summary>
    public static string? Folder { get; set; }

    /// <summary>Whether a process is still the one that wrote a claim: its id and the time it started (ms since 1970, UTC).
    /// Settable for tests.</summary>
    public static Func<int, long, bool> Alive { get; set; } = IsAlive;

    static readonly object Gate = new();
    static string? _claimed;

    /// <summary>This process's id and start time, read when a claim is first read or written, never when the type loads: every call
    /// reaches <see cref="Follow"/>, and in the browser (no folder) System.Diagnostics.Process throws PlatformNotSupportedException,
    /// which a static initializer would turn into a failed engine start.</summary>
    static readonly Lazy<(int Pid, long Start)> Own = new(() => (Environment.ProcessId, StartOfOwn() ?? 0));

    /// <summary>Another running Lapin that has <paramref name="path"/> open: since when; null when none does.</summary>
    public static DateTimeOffset? Elsewhere(string path)
    {
        if (Folder is not { } folder) return null;
        try
        {
            var file = FileOf(folder, path);
            if (!File.Exists(file)) return null;
            var claim = JsonNode.Parse(File.ReadAllText(file)) as JsonObject;
            if (claim is null || (int?)claim["pid"] is not { } pid) return null;
            var started = (long?)claim["started"] ?? 0;
            if (pid == Own.Value.Pid && started == Own.Value.Start) return null;
            if (!Alive(pid, started)) return null;
            return DateTimeOffset.TryParse((string?)claim["since"], out var since) ? since : DateTimeOffset.MinValue;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or FormatException or InvalidOperationException) { return null; }
    }

    /// <summary>Follows the project this engine has open (after every call): the file it now holds is claimed, the one before let go.</summary>
    public static void Follow(string? path)
    {
        if (Folder is not { } folder) return;
        lock (Gate)
        {
            if (string.Equals(path, _claimed, StringComparison.Ordinal)) return;
            Let(folder);
            if (path is null) return;
            try
            {
                Directory.CreateDirectory(folder);
                var claim = new JsonObject { ["path"] = Path.GetFullPath(path), ["pid"] = Own.Value.Pid, ["started"] = Own.Value.Start, ["since"] = DateTimeOffset.UtcNow.ToString("O") };
                File.WriteAllText(FileOf(folder, path), claim.ToJsonString());
                _claimed = path;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { _claimed = null; }
        }
    }

    /// <summary>Lets go of the file this engine holds (when it ends).</summary>
    public static void Release()
    {
        if (Folder is not { } folder) return;
        lock (Gate) Let(folder);
    }

    static void Let(string folder)
    {
        if (_claimed is not { } held) return;
        _claimed = null;
        try
        {
            var file = FileOf(folder, held);
            // Only our own claim: a Lapin that opened the file after us (warned) holds it now.
            if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject c && (int?)c["pid"] == Own.Value.Pid && (long?)c["started"] == Own.Value.Start) File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or ArgumentException or NotSupportedException) { }
    }

    /// <summary>The claim's file: the hash of the full path, case folded where the file system folds it (Windows, macOS).</summary>
    static string FileOf(string folder, string path)
    {
        var full = Path.GetFullPath(path);
        if (!OperatingSystem.IsLinux()) full = full.ToUpperInvariant();
        return Path.Combine(folder, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(full)))[..32] + ".json");
    }

    static long? StartOfOwn()
    {
        try { using var p = Process.GetCurrentProcess(); return StartOf(p); }
        catch (NotSupportedException) { return null; }
    }

    static long? StartOf(Process p)
    {
        try { return new DateTimeOffset(p.StartTime.ToUniversalTime()).ToUnixTimeMilliseconds(); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException or UnauthorizedAccessException) { return null; }
    }

    static bool IsAlive(int pid, long started)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            if (p.HasExited) return false;
            // A process id reused since: another program, not the Lapin that claimed the file. A start time not readable: taken as alive.
            return StartOf(p) is not { } s || started == 0 || Math.Abs(s - started) < 2000;
        }
        catch (ArgumentException) { return false; }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException) { return true; }
    }
}
