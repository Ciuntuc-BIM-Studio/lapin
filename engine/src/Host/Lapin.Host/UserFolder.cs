namespace Lapin.Host;

/// <summary>
/// The user's folder on this computer (recovery journals, templates, extensions, point cloud indexes, host.json): the one the
/// desktop passes with <c>--user-dir</c> (its app data folder), else <c>%LOCALAPPDATA%\Lapin</c>. Always the user's own, never
/// the folder the engine is installed in (forum topic 406: under Program Files writing needs an administrator). When it cannot
/// be written (a broken permission, a folder a security tool locked), the engine starts with a folder in the temporary folder
/// for this run and says so on its error stream, which the desktop writes into lapin-host.log, rather than not starting.
/// </summary>
public static class UserFolder
{
    /// <summary>The folder used: the first of <paramref name="asked"/> (or <paramref name="localAppData"/>\Lapin when none was
    /// asked) and <paramref name="temp"/>\Lapin that can be written. None writable: the first, as before, and its errors later.</summary>
    public static string Resolve(string? asked, string localAppData, string temp, TextWriter? log = null)
    {
        var first = string.IsNullOrWhiteSpace(asked) ? Path.Combine(localAppData, "Lapin") : asked;
        var fallback = Path.Combine(temp, "Lapin");
        if (Writable(first, out var why)) return first;
        if (!string.Equals(Path.GetFullPath(first), Path.GetFullPath(fallback), StringComparison.OrdinalIgnoreCase) && Writable(fallback, out _))
        {
            log?.WriteLine($"lapin: the user folder {first} cannot be written ({why}); this run keeps its files in {fallback}");
            return fallback;
        }
        log?.WriteLine($"lapin: the user folder {first} cannot be written ({why})");
        return first;
    }

    /// <summary>Whether a file can be made (and removed) in <paramref name="dir"/>, made when missing.</summary>
    public static bool Writable(string dir, out string? why)
    {
        why = null;
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".write-check-{Environment.ProcessId}-{Guid.NewGuid():N}");
            File.WriteAllBytes(probe, []);
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException or NotSupportedException or ArgumentException)
        {
            why = e.Message;
            return false;
        }
    }
}
