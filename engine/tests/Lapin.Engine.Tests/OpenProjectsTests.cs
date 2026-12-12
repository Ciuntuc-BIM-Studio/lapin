using System.Text.Json.Nodes;
using Lapin.Host;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// In-app report #282 (Windows): one project file opened in two Lapin windows, with no word about it, so one window's save wrote
/// over the other's work. Each engine says the file it has open in the user's folder; another engine asked about that file
/// before opening it hears it is open, unless the Lapin that said so has ended.
/// </summary>
[Collection(Scaling.Serial)] // OpenProjects is the engine's own (one per process): no other test's engine runs meanwhile
public sealed class OpenProjectsTests : IDisposable
{
    readonly DirectoryInfo _dir = Directory.CreateTempSubdirectory("lapin-open-projects");
    readonly Func<int, long, bool> _alive = OpenProjects.Alive;

    public void Dispose()
    {
        OpenProjects.Release();
        OpenProjects.Folder = null;
        OpenProjects.Alive = _alive;
        try { _dir.Delete(recursive: true); } catch (IOException) { }
    }

    static JsonNode? Call(EngineDispatcher d, string method, JsonObject p)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString());
        var json = JsonNode.Parse(BinaryFrame.HeaderText(reply)) as JsonObject;
        Assert.Null(json?["error"]);
        return json?["result"];
    }

    [Fact]
    public void A_file_open_in_another_running_Lapin_is_said_and_one_whose_Lapin_ended_is_not()
    {
        var folder = Path.Combine(_dir.FullName, "open");
        OpenProjects.Folder = folder;
        var path = Path.Combine(_dir.FullName, "house.lapin");
        var f = new Fixture();
        var d = new EngineDispatcher(f.Session, PackageFiles.Create());
        Call(d, "project.save", new JsonObject { ["path"] = path });

        // This engine holds the file: its claim, and it does not warn itself.
        var claim = Assert.Single(Directory.GetFiles(folder));
        var held = (JsonObject)JsonNode.Parse(File.ReadAllText(claim))!;
        Assert.Equal(Path.GetFullPath(path), (string?)held["path"]);
        Assert.Equal(Environment.ProcessId, (int?)held["pid"]);
        Assert.Null(Call(d, "project.openElsewhere", new JsonObject { ["path"] = path }));

        // The same claim as another Lapin, still running, wrote it: said, with since when.
        held["pid"] = 424242;
        held["started"] = 1;
        File.WriteAllText(claim, held.ToJsonString());
        OpenProjects.Alive = (pid, started) => pid == 424242 && started == 1;
        var other = Call(d, "project.openElsewhere", new JsonObject { ["path"] = path });
        Assert.NotNull((string?)other?["since"]);
        // Another spelling of the same file is the same file.
        Assert.NotNull(Call(d, "project.openElsewhere", new JsonObject { ["path"] = Path.Combine(_dir.FullName, ".", "house.lapin") }));

        // That Lapin ended (or its process id went to another program): nothing said.
        OpenProjects.Alive = (_, _) => false;
        Assert.Null(Call(d, "project.openElsewhere", new JsonObject { ["path"] = path }));

        // A new project lets go of this engine's own claim only: the other Lapin's stays.
        OpenProjects.Alive = (pid, started) => pid == 424242 && started == 1;
        Call(d, "project.new", new JsonObject());
        Assert.Single(Directory.GetFiles(folder));

        // Opening it here (warned, and opened anyway) makes it this engine's; a new project lets go of it.
        Call(d, "project.open", new JsonObject { ["path"] = path });
        Assert.Equal(Environment.ProcessId, (int?)JsonNode.Parse(File.ReadAllText(claim))!["pid"]);
        Call(d, "project.new", new JsonObject());
        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void Without_a_folder_nothing_is_written_or_said()
    {
        OpenProjects.Folder = null;
        var path = Path.Combine(_dir.FullName, "plain.lapin");
        var d = new EngineDispatcher(new Fixture().Session, PackageFiles.Create());
        Call(d, "project.save", new JsonObject { ["path"] = path });
        Assert.Null(Call(d, "project.openElsewhere", new JsonObject { ["path"] = path }));
        Assert.False(Directory.Exists(Path.Combine(_dir.FullName, "open")));
    }
}
