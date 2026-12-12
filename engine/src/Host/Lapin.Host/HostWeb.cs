using Microsoft.AspNetCore.Builder;

namespace Lapin.Host;

/// <summary>
/// The options every web server the engine starts is built with (its own port, the shared session's relay). ASP.NET's defaults
/// take the folder the program was started from as the content root and read appsettings.json there with reloadOnChange, which
/// puts a file watcher on that folder and every folder under it. A desktop started from a dock or a menu runs from the user's
/// home folder, so the engine walked the whole home folder, network and FUSE mounts included, and could hang before it was
/// ready (in-app report #290). The engine reads no appsettings and serves no files: its content root is the folder it is
/// installed in, and no configuration file is watched, so nothing is watched at all.
/// </summary>
public static class HostWeb
{
    /// <summary>The configuration switch ASP.NET reads before it adds its JSON files (false: they are read once, never watched).</summary>
    public const string NoReload = "--hostBuilder:reloadConfigOnChange=false";

    public static WebApplicationOptions Options(string[]? args = null) => new()
    {
        Args = [.. args ?? [], NoReload],
        ContentRootPath = AppContext.BaseDirectory,
    };
}
