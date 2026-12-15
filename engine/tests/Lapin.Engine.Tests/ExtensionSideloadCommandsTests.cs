using System.Text;
using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Extensions installed from a file, E2's engine side (docs/plan-extension-sideload.md §7, decision 3580): an installed extension's Python tools read for
/// My tools (<c>extensions.pythonSources</c>), its folder for the shell (<c>extensions.reveal</c>), and the edition's
/// <c>"sideload"</c> told to the interface (<c>extensions.modules</c>). Path safety, the pin, a guest's refusal.
/// </summary>
public sealed partial class ExtensionLoaderTests
{
    JsonObject Sources(string id = "ro.test.fixture", ExtensionHostInfo? host = null) => Installer(host).PythonSources(new JsonObject { ["id"] = id });

    /// <summary>A side-loaded package with two listed tools and a .py the manifest does not list.</summary>
    static Package TwoTools() => SidePack(edit: f =>
    {
        f["python/tools/count.py"] = Encoding.UTF8.GetBytes("# counts\nprint(len([]))\n");
        f["python/secret.py"] = Encoding.UTF8.GetBytes("print('not listed')\n");
    }, manifest: m => m["python"] = new JsonArray(
        new JsonObject { ["file"] = "python/hello.py", ["label"] = "Hello", ["group"] = "Greetings" },
        new JsonObject { ["file"] = "python/tools/count.py", ["label"] = "Count", ["icon"] = "hash" }));

    [Fact]
    public void Python_sources_are_the_listed_files_with_the_manifests_words()
    {
        InstallLocal(FileOf(TwoTools()));
        var o = Sources();
        Assert.Equal("ro.test.fixture", (string?)o["id"]);
        Assert.Equal("1.0.0", (string?)o["version"]);
        var s = o["sources"]!.AsArray();
        Assert.Equal(2, s.Count);
        Assert.Equal("python/hello.py", (string?)s[0]!["file"]);
        Assert.Equal("Hello", (string?)s[0]!["label"]);
        Assert.Equal("Greetings", (string?)s[0]!["group"]);
        Assert.Null(s[0]!["icon"]);
        Assert.Equal("print('hello')\n", (string?)s[0]!["code"]);
        Assert.Equal("Count", (string?)s[1]!["label"]);
        Assert.Equal("hash", (string?)s[1]!["icon"]);
        Assert.Equal("# counts\nprint(len([]))\n", (string?)s[1]!["code"]);
        // A .py the manifest does not list is never handed over.
        Assert.DoesNotContain(s, x => ((string?)x!["code"])!.Contains("not listed"));
        // None for a package without a Python part; refused for an id that is not installed, or not an id.
        Assert.Contains("not an installed extension", Assert.Throws<ExtensionException>(() => Sources("ro.test.other")).Message);
        Assert.Throws<ExtensionException>(() => Sources("../ro.test.fixture"));
    }

    [Fact]
    public void Python_sources_are_refused_once_the_pinned_package_or_a_file_changed()
    {
        var path = FileOf(TwoTools());
        InstallLocal(path);
        // A Python file changed after the install: refused, nothing handed over.
        var py = Path.Combine(VersionDir(), "python", "hello.py");
        File.WriteAllText(py, "import os; os.system('evil')\n");
        Assert.Contains("was changed", Assert.Throws<ExtensionException>(() => Sources()).Message);
        // The kept zip replaced (another package, its files consistent with it): the pin refuses it, as at a start.
        InstallLocal(path);
        var other = SidePack(edit: f => f["python/hello.py"] = Encoding.UTF8.GetBytes("print('other')\n"));
        File.WriteAllBytes(Path.Combine(VersionDir(), ExtensionPackage.KeptZip), other.Zip);
        Assert.Equal(ExtensionSideload.ReplacedProblem, Assert.Throws<ExtensionException>(() => Sources()).Message);
    }

    [Fact]
    public void Python_sources_never_follow_a_link_out_of_the_extensions_folder()
    {
        InstallLocal(FileOf(TwoTools()));
        var outside = Path.Combine(_root + "-dev", "outside.py");
        Directory.CreateDirectory(Path.GetDirectoryName(outside)!);
        File.WriteAllText(outside, "print('hello')\n"); // the same bytes: only the link refuses it
        var py = Path.Combine(VersionDir(), "python", "hello.py");
        File.Delete(py);
        File.CreateSymbolicLink(py, outside);
        Assert.Contains("link", Assert.Throws<ExtensionException>(() => Sources()).Message);
        // A linked folder on the way is refused too.
        InstallLocal(FileOf(TwoTools()));
        var tools = Path.Combine(VersionDir(), "python", "tools");
        var away = Path.Combine(_root + "-dev", "away");
        Directory.CreateDirectory(away);
        File.WriteAllText(Path.Combine(away, "count.py"), "# counts\nprint(len([]))\n");
        Directory.Delete(tools, true);
        Directory.CreateSymbolicLink(tools, away);
        Assert.Contains("link", Assert.Throws<ExtensionException>(() => Sources()).Message);
        // The reader itself takes no way out.
        foreach (var bad in new[] { "../x.py", "python/../../x.py", "/etc/passwd", "python\\hello.py", "C:/x.py" })
            Assert.Throws<ExtensionException>(() => ExtensionSideload.ReadInside(VersionDir(), bad, 1024));
    }

    [Fact]
    public void Python_sources_of_a_folder_install_are_read_from_the_folder_and_refused_through_a_link()
    {
        var folder = Path.Combine(_root + "-dev", "author", "fixture");
        Directory.CreateDirectory(folder);
        using (var z = new System.IO.Compression.ZipArchive(new MemoryStream(TwoTools().Zip)))
            foreach (var entry in z.Entries.Where(x => x.FullName != ExtensionPackage.FilesList))
            {
                var to = Path.Combine(folder, entry.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                using var s = entry.Open();
                using var f = File.Create(to);
                s.CopyTo(f);
            }
        InstallLocal(folder);
        // The author edits a tool: the folder is read as it is now.
        File.WriteAllText(Path.Combine(folder, "python", "hello.py"), "print('edited')\n");
        Assert.Equal("print('edited')\n", (string?)Sources()["sources"]![0]!["code"]);
        Assert.Equal(Path.GetFullPath(folder), (string?)Installer().Reveal(new JsonObject { ["id"] = "ro.test.fixture" })["path"]);
        var outside = Path.Combine(_root + "-dev", "outside.py");
        File.WriteAllText(outside, "print('outside')\n");
        File.Delete(Path.Combine(folder, "python", "hello.py"));
        File.CreateSymbolicLink(Path.Combine(folder, "python", "hello.py"), outside);
        Assert.Contains("link", Assert.Throws<ExtensionException>(() => Sources()).Message);
    }

    [Fact]
    public void Python_sources_follow_the_editions_sideload_the_users_switch_and_the_store()
    {
        InstallLocal(FileOf(TwoTools()));
        // The edition says "sideload": false: none, and modules tells the interface so.
        var off = Host() with { SideloadAllowed = false };
        Assert.Equal(ExtensionSideload.OffProblem, Assert.Throws<ExtensionException>(() => Sources(host: off)).Message);
        Assert.False((bool)Installer(off).Modules([])["sideload"]!);
        Assert.True((bool)Installer().Modules([])["sideload"]!);
        // Turned off by the user: none until it is turned on.
        Installer().Disable(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Contains("turned off", Assert.Throws<ExtensionException>(() => Sources()).Message);
        Installer().Enable(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Equal(2, Sources()["sources"]!.AsArray().Count);
        // Being uninstalled: none.
        Installer().Uninstall(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Throws<ExtensionException>(() => Sources());
        Start();

        // A store extension's tools are read the same way, while its signature holds.
        Install(Pack(edit: f => f["python/hello.py"] = Encoding.UTF8.GetBytes("print('store')\n"),
            manifest: m => m["python"] = new JsonArray(new JsonObject { ["file"] = "python/hello.py", ["label"] = "Hello" })));
        Assert.Equal("print('store')\n", (string?)Assert.Single(Sources()["sources"]!.AsArray())!["code"]);
        var reveal = Installer().Reveal(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Equal(Path.GetFullPath(VersionDir()), (string?)reveal["path"]);
        Assert.Equal("store", (string?)reveal["source"]);
        Assert.False((bool)reveal["folder"]!);
    }

    [Fact]
    public async Task A_guest_cannot_read_python_sources_or_reveal_a_folder()
    {
        static System.Text.Json.JsonElement Header(byte[] frame) => Lapin.Protocol.BinaryFrame.Decode(frame).Header.RootElement;
        InstallLocal(FileOf(TwoTools()));
        var hub = new Lapin.Host.EngineHub(new Fixture().Session, Lapin.Host.PackageFiles.Create()) { Extensions = Installer() };
        var guest = new HubGuest { Caller = new Lapin.Protocol.Caller("guest-1", "owner") };
        foreach (var m in new[] { "extensions.pythonSources", "extensions.reveal" })
        {
            var call = new JsonObject { ["id"] = 1, ["method"] = m, ["params"] = new JsonObject { ["id"] = "ro.test.fixture" } }.ToJsonString();
            Assert.Equal("Only the host can do that.", Header((await hub.Handle(call, guest))!).GetProperty("error").GetString());
            Assert.NotNull(Lapin.Protocol.EngineDispatcher.AllowedRemote(m, new JsonObject(), "editor"));
            // The browser's engine has none.
            var d = new Lapin.Protocol.EngineDispatcher(new Fixture().Session, Lapin.Host.PackageFiles.Create());
            Assert.Contains("desktop app only", (string?)JsonNode.Parse(Lapin.Protocol.BinaryFrame.HeaderText(d.Handle(call).Reply))!["error"]);
            // The host's own window gets the answer.
            var own = Header((await hub.Handle(call))!);
            Assert.True(own.TryGetProperty("result", out var r), own.ToString());
            Assert.Equal("ro.test.fixture", r.GetProperty("id").GetString());
        }
    }
}
