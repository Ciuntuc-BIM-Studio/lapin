namespace Lapin.Geometry;

/// <summary>
/// The caches of docs/plan-boolean-cache.md turned off by name for a run: <c>LAPIN_NOCACHE=seams,flush,step,memo,cand</c> (any of
/// them, comma-separated). They change no output, so this is only for checking that, or for timing without them.
/// </summary>
public static class CacheSwitch
{
    static readonly string[] Names = (Environment.GetEnvironmentVariable("LAPIN_NOCACHE") ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>Whether the cache <paramref name="name"/> was turned off for this run.</summary>
    public static bool Off(string name) => Names.Contains(name);
}
