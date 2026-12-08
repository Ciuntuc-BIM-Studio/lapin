using Lapin.Host;

namespace Lapin.Engine.Tests;

/// <summary>
/// Forum topic 406 (Lapin on Windows 11 starting only as administrator): the engine keeps its files in the user's own folder,
/// never beside its program, and one that cannot be written gives way to the temporary folder for the run, said in the log.
/// </summary>
public sealed class UserFolderTests : IDisposable
{
    readonly string _root = Path.Combine(Path.GetTempPath(), $"lapin-userfolder-{Guid.NewGuid():N}");

    public UserFolderTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try { Directory.Delete(_root, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    [Fact]
    public void The_folder_the_desktop_passes_is_used_and_made()
    {
        var asked = Path.Combine(_root, "AppData", "ro.ciuntucbimstudio.lapin");
        var log = new StringWriter();
        Assert.Equal(asked, UserFolder.Resolve(asked, Path.Combine(_root, "Local"), Path.Combine(_root, "Temp"), log));
        Assert.True(Directory.Exists(asked));
        Assert.Empty(Directory.EnumerateFileSystemEntries(asked)); // the write check leaves nothing behind
        Assert.Equal("", log.ToString());
    }

    [Fact]
    public void Without_one_it_is_Lapin_in_the_users_local_app_data_never_the_programs_folder()
    {
        var local = Path.Combine(_root, "Local");
        var dir = UserFolder.Resolve("", local, Path.Combine(_root, "Temp"));
        Assert.Equal(Path.Combine(local, "Lapin"), dir);
        Assert.False(dir.StartsWith(AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void A_folder_that_cannot_be_written_gives_way_to_the_temporary_folder_and_says_so()
    {
        // A file where the folder should be: nothing can be made in it, as in a folder without rights.
        var blocked = Path.Combine(_root, "blocked");
        File.WriteAllText(blocked, "x");
        var temp = Path.Combine(_root, "Temp");
        var log = new StringWriter();
        var dir = UserFolder.Resolve(Path.Combine(blocked, "user"), Path.Combine(_root, "Local"), temp, log);
        Assert.Equal(Path.Combine(temp, "Lapin"), dir);
        Assert.True(UserFolder.Writable(dir, out _));
        Assert.StartsWith("lapin: the user folder ", log.ToString());
        Assert.Contains(Path.Combine(temp, "Lapin"), log.ToString());
    }

    [Fact]
    public void When_nothing_can_be_written_the_asked_folder_stays_and_the_log_says_why()
    {
        var blocked = Path.Combine(_root, "blocked");
        File.WriteAllText(blocked, "x");
        var log = new StringWriter();
        var asked = Path.Combine(blocked, "user");
        Assert.Equal(asked, UserFolder.Resolve(asked, _root, blocked, log));
        Assert.False(UserFolder.Writable(asked, out var why));
        Assert.False(string.IsNullOrEmpty(why));
        Assert.Contains("cannot be written", log.ToString());
    }
}
