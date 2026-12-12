using Lapin.Host;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #290 (Ubuntu, GNOME on Wayland): started from the dock, the engine never got ready. ASP.NET's defaults made the
/// folder it was started from ($HOME) its content root and watched appsettings.json there with reloadOnChange, which on Linux puts
/// an inotify watch on every folder under it, FUSE network mounts included. The engine's web servers watch nothing now.
/// </summary>
public sealed class HostWebTests
{
    static IEnumerable<FileConfigurationSource> Files(WebApplicationBuilder b) =>
        ((IConfigurationBuilder)b.Configuration).Sources.OfType<FileConfigurationSource>();

    [Fact]
    public void The_defaults_watched_the_folder_the_engine_was_started_from()
    {
        // What the engine did before: the reason for the hang, kept as the contrast the fix is measured against.
        var b = WebApplication.CreateSlimBuilder(["--port", "auto"]);
        Assert.Equal(Path.TrimEndingDirectorySeparator(Directory.GetCurrentDirectory()), Path.TrimEndingDirectorySeparator(b.Environment.ContentRootPath));
        Assert.Contains(Files(b), s => s.ReloadOnChange);
    }

    [Fact]
    public void The_engines_web_server_watches_no_file_and_is_rooted_where_it_is_installed()
    {
        var b = WebApplication.CreateSlimBuilder(HostWeb.Options(["--product", "p.json", "--port", "auto"]));
        Assert.Equal(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory), Path.TrimEndingDirectorySeparator(b.Environment.ContentRootPath));
        Assert.NotEmpty(Files(b));
        Assert.All(Files(b), s => Assert.False(s.ReloadOnChange));
        // The engine's own arguments are still read as they were.
        Assert.Equal("auto", b.Configuration["port"]);
    }

    [Fact]
    public void The_shared_sessions_relay_watches_nothing_either()
    {
        var b = WebApplication.CreateSlimBuilder(HostWeb.Options());
        Assert.All(Files(b), s => Assert.False(s.ReloadOnChange));
    }
}
