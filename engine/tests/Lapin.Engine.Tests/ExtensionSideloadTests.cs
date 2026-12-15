using System.Text;
using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Engine.Tests;

/// <summary>
/// Extensions installed from a file (docs/plan-extension-sideload.md, decision 3512, stage E1): the fixture module of
/// <see cref="ExtensionLoaderTests"/> packed unsigned, written to a temporary file, inspected, installed by the user's act and loaded
/// at a start, and each refusal with its reason. Nothing is written outside the temporary folders.
/// </summary>
public sealed partial class ExtensionLoaderTests
{
    /// <summary>An unsigned package as an author builds it by hand: the fixture module, a claimed author, and a Python tool.</summary>
    static Package SidePack(string moduleId = "fixture", string version = "1.0.0", Action<SortedDictionary<string, byte[]>>? edit = null,
        Action<JsonObject>? manifest = null, bool python = true) =>
        Pack(moduleId, version, sign: false, edit: f =>
        {
            if (python) f["python/hello.py"] = Encoding.UTF8.GetBytes("print('hello')\n");
            edit?.Invoke(f);
        }, manifest: m =>
        {
            m["author"] = new JsonObject { ["name"] = "Ana Author" };
            if (python) m["python"] = new JsonArray(new JsonObject { ["file"] = "python/hello.py", ["label"] = "Hello", ["group"] = "Greetings" });
            manifest?.Invoke(m);
        });

    /// <summary>The package written as a file on this computer, as the user would pick it.</summary>
    string FileOf(Package p, string name = "fixture.lapinext")
    {
        var dir = Path.Combine(_root + "-dev", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        File.WriteAllBytes(path, p.Zip);
        return path;
    }

    ExtensionInstaller Installer(ExtensionHostInfo? host = null, IReadOnlyList<ExtensionState>? started = null) => new(host ?? Host(), started ?? []);

    JsonObject InstallLocal(string path, bool accepted = true, ExtensionHostInfo? host = null, JsonArray? catalogueIds = null)
    {
        var p = new JsonObject { ["path"] = path };
        if (accepted) p["accepted"] = true;
        if (catalogueIds != null) p["catalogueIds"] = catalogueIds;
        return Installer(host).InstallLocal(p);
    }

    string ListPath => Path.Combine(_root, ExtensionLoader.ListFile);

    [Fact]
    public void A_package_from_a_file_is_inspected_and_nothing_is_kept()
    {
        var p = SidePack();
        var path = FileOf(p);
        var o = Installer().InspectLocal(new JsonObject { ["path"] = path });
        Assert.Equal("ro.test.fixture", (string?)o["id"]);
        Assert.Equal("Fixture fixture", (string?)o["name"]);
        Assert.Equal("1.0.0", (string?)o["version"]);
        Assert.Equal("Ana Author", (string?)o["author"]);
        Assert.Equal("LicenseRef-Test", (string?)o["license"]);
        Assert.Equal("Test licence.\n", (string?)o["licenseText"]);
        var tool = Assert.Single(o["parts"]!["python"]!.AsArray())!;
        Assert.Equal("python/hello.py", (string?)tool["file"]);
        Assert.Equal("Hello", (string?)tool["label"]);
        Assert.Equal("Greetings", (string?)tool["group"]);
        Assert.True((bool)o["parts"]!["ui"]!);
        Assert.True((bool)o["parts"]!["engine"]!);
        Assert.Equal("full", (string?)Assert.Single(o["permissions"]!.AsArray()));
        Assert.Equal("^1", (string?)o["requires"]!["planning"]);
        Assert.Equal("1.x", (string?)o["contract"]);
        Assert.Equal(ExtensionPackage.Sha256Hex(p.Zip), (string?)o["sha256"]);
        Assert.False((bool)o["verified"]!);
        Assert.Empty(o["problems"]!.AsArray());
        Assert.True((bool)o["installable"]!);
        Assert.True((bool)o["restart"]!);
        Assert.False(File.Exists(ListPath));
        Assert.False(Directory.Exists(VersionDir()));
    }

    [Fact]
    public void Without_accepted_nothing_is_installed_and_the_summary_comes_back()
    {
        var path = FileOf(SidePack());
        var o = InstallLocal(path, accepted: false);
        Assert.False((bool)o["installed"]!);
        Assert.Equal("ro.test.fixture", (string?)o["id"]);
        Assert.False(File.Exists(ListPath));
        Assert.Empty(Start().States);
        // A record not accepted (a modules.json written by hand) is not loaded either.
        InstallLocal(path);
        File.WriteAllText(ListPath, File.ReadAllText(ListPath).Replace("\"accepted\": true", "\"accepted\": false"));
        var s = Assert.Single(Start().States);
        Assert.Equal("failed", s.Status);
        Assert.Equal(ExtensionSideload.NotAcceptedKind, s.ProblemKind);
    }

    [Fact]
    public void An_accepted_package_is_pinned_and_loads_marked_not_verified()
    {
        var p = SidePack();
        var o = InstallLocal(FileOf(p));
        Assert.True((bool)o["installed"]!);
        Assert.True((bool)o["restart"]!);
        Assert.Equal("Hello", (string?)o["python"]![0]!["label"]);
        var e = Assert.Single(ExtensionLoader.ReadList(_root));
        Assert.Equal(ExtensionEntry.SideloadSource, e.Source);
        Assert.True(e.Accepted);
        Assert.Equal(ExtensionPackage.Sha256Hex(p.Zip), e.Sha256);
        Assert.True(File.Exists(Path.Combine(VersionDir(), "python", "hello.py")));
        var (states, catalog) = Start();
        var s = Assert.Single(states);
        Assert.Equal("loaded", s.Status);
        Assert.True(s.Sideload);
        Assert.NotNull(catalog.Command("fixture.ping"));
        var listed = Assert.Single(Installer(started: states).Modules([])["installed"]!.AsArray())!;
        Assert.Equal("sideload", (string?)listed["source"]);
        Assert.False((bool)listed["verified"]!);
        Assert.Equal("Ana Author", (string?)listed["author"]);
        Assert.False((bool)Installer(started: states).Modules([])["restart"]!);
        // A Python-only package needs no restart.
        var py = SidePack("pyonly", edit: f => { f.Remove("module.json"); f.Remove("engine/Ext.pyonly.dll"); f.Remove("ui/plugin.js"); f.Remove("ui/i18n/ro.json"); },
            manifest: m => { m.Remove("engine"); m.Remove("contract"); m.Remove("ui"); m.Remove("sdk"); });
        Assert.False((bool)InstallLocal(FileOf(py))["restart"]!);
        Assert.Equal("loaded", Start().States.Single(x => x.Id == "ro.test.pyonly").Status);
    }

    [Fact]
    public void A_package_replaced_after_install_is_not_loaded()
    {
        InstallLocal(FileOf(SidePack()));
        // Another package of the same id and version put in its place: every file consistent, only the pin differs.
        var other = SidePack(edit: f => f["LICENSE.txt"] = Encoding.UTF8.GetBytes("Another licence.\n"));
        File.WriteAllBytes(Path.Combine(VersionDir(), ExtensionPackage.KeptZip), other.Zip);
        File.WriteAllText(Path.Combine(VersionDir(), "LICENSE.txt"), "Another licence.\n");
        var (states, catalog) = Start();
        var s = Assert.Single(states);
        Assert.Equal("failed", s.Status);
        Assert.Equal(ExtensionSideload.ReplacedKind, s.ProblemKind);
        Assert.Contains("pinned", s.Problem);
        Assert.Null(catalog.Command("fixture.ping"));
    }

    [Fact]
    public void Native_code_and_tools_are_refused_from_a_file()
    {
        var native = SidePack(edit: f => f["engine/libevil.dylib"] = [0xCF, 0xFA, 0xED, 0xFE, 0, 0, 0, 0]);
        var path = FileOf(native);
        var o = Installer().InspectLocal(new JsonObject { ["path"] = path });
        Assert.False((bool)o["installable"]!);
        Assert.Contains("native code", (string?)o["problems"]![0]);
        Assert.Contains("native code", Assert.Throws<ExtensionException>(() => InstallLocal(path)).Message);
        // A PE without managed code under another name too.
        var pe = SidePack(edit: f => f["ui/helper.bin"] = [(byte)'M', (byte)'Z', 0, 0]);
        Assert.Contains("PE", Assert.Throws<ExtensionException>(() => InstallLocal(FileOf(pe))).Message);
        // Programs of its own are the store's only.
        var tools = SidePack(edit: f => f["tools/osx-arm64/helper"] = [1, 2, 3], manifest: m => { m["tools"] = new JsonArray("helper"); m["permissions"] = new JsonArray("full", "process"); });
        Assert.Contains("programs of its own", Assert.Throws<ExtensionException>(() => InstallLocal(FileOf(tools))).Message);
        // A Python tool the package does not hold.
        var missing = SidePack(edit: f => f.Remove("python/hello.py"));
        Assert.Contains("does not hold", Assert.Throws<ExtensionException>(() => InstallLocal(FileOf(missing))).Message);
        var wrong = SidePack(manifest: m => m["python"] = new JsonArray(new JsonObject { ["file"] = "../hello.py", ["label"] = "x" }));
        Assert.Contains("python must be a list", Assert.Throws<ExtensionException>(() => InstallLocal(FileOf(wrong))).Message);
        Assert.False(File.Exists(ListPath));
    }

    [Fact]
    public void A_store_id_or_a_lapin_id_cannot_be_taken_from_a_file()
    {
        var path = FileOf(SidePack());
        var e = Assert.Throws<ExtensionException>(() => InstallLocal(path, catalogueIds: new JsonArray("ro.test.fixture", "ro.test.other")));
        Assert.Contains("Lapin Extensions", e.Message);
        // The catalogue's ids are kept: the next inspect, offline, says the same.
        Assert.Contains("Lapin Extensions", (string?)Installer().InspectLocal(new JsonObject { ["path"] = path })["problems"]![0]);
        // Installed before the catalogue listed it: refused at the next start.
        File.Delete(Path.Combine(_root, ExtensionSideload.CatalogueIdsFile));
        InstallLocal(path);
        ExtensionSideload.RememberCatalogueIds(_root, ["ro.test.fixture"]);
        Assert.Equal(ExtensionSideload.ReservedKind, Assert.Single(Start().States).ProblemKind);
        // A store extension installed here reserves its id too.
        File.Delete(Path.Combine(_root, ExtensionSideload.CatalogueIdsFile));
        Install(Pack());
        Assert.Contains("Lapin Extensions", Assert.Throws<ExtensionException>(() => InstallLocal(path)).Message);

        var lapin = SidePack(manifest: m => m["id"] = "lapin.fixture");
        Assert.Contains("„lapin.”", Assert.Throws<ExtensionException>(() => InstallLocal(FileOf(lapin))).Message);
    }

    [Fact]
    public void Safe_mode_loads_nothing_says_why_and_turns_side_loaded_ones_off()
    {
        Install(Pack("stored"));
        InstallLocal(FileOf(SidePack()));
        var safe = Host() with { SafeMode = true };
        var states = ExtensionLoader.Load(safe);
        Assert.Equal(2, states.Count);
        Assert.All(states, s => { Assert.Equal("failed", s.Status); Assert.Equal(ExtensionSideload.SafeKind, s.ProblemKind); Assert.Null(s.Module); });
        Assert.Contains("stay off", states.Single(s => s.Sideload).Problem);
        Assert.False(ExtensionLoader.ReadList(_root).Single(e => e.Sideload).Enabled);
        Assert.True(ExtensionLoader.ReadList(_root).Single(e => !e.Sideload).Enabled);
        // The next start: the store's loads, the side-loaded one stays off until the user turns it on.
        var next = Start().States;
        Assert.Equal("loaded", next.Single(s => !s.Sideload).Status);
        Assert.Equal("disabled", next.Single(s => s.Sideload).Status);
        Installer().Enable(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Equal("loaded", Start().States.Single(s => s.Sideload).Status);
    }

    [Fact]
    public void An_edition_that_says_sideload_false_installs_and_loads_none()
    {
        var path = FileOf(SidePack());
        InstallLocal(path);
        var off = Host() with { SideloadAllowed = false };
        var s = Assert.Single(ExtensionLoader.Load(off));
        Assert.Equal(ExtensionSideload.OffKind, s.ProblemKind);
        Assert.Contains("\"sideload\": false", Assert.Throws<ExtensionException>(() => InstallLocal(path, host: off)).Message);
        // The product file says it; without the field, it is on.
        var dir = Path.Combine(_root + "-dev", "product");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "a.json"), """{"id":"a","name":"A","modules":[],"sideload":false}""");
        File.WriteAllText(Path.Combine(dir, "b.json"), """{"id":"b","name":"B","modules":[]}""");
        Assert.False(ModuleLoader.ReadProduct(Path.Combine(dir, "a.json")).Sideload);
        Assert.Null(ModuleLoader.ReadProduct(Path.Combine(dir, "b.json")).Sideload);
    }

    [Fact]
    public void A_package_revoked_by_its_hash_is_neither_installed_nor_loaded()
    {
        var p = SidePack();
        var path = FileOf(p);
        InstallLocal(path);
        Assert.Equal("loaded", Assert.Single(Start().States).Status);
        HandOver(Revoked("2026-12-15T10:00:00Z", Entry("ro.test.fixture", sha: ExtensionPackage.Sha256Hex(p.Zip), reason: "It sends the project away.")));
        var s = Assert.Single(Start().States);
        Assert.Equal(ExtensionRevocations.Kind, s.ProblemKind);
        Assert.Contains("It sends the project away.", s.Problem);
        Assert.Contains("It sends the project away.", Assert.Throws<ExtensionException>(() => InstallLocal(path)).Message);
    }

    [Fact]
    public async Task A_guest_and_the_browsers_engine_cannot_install_from_a_file()
    {
        static System.Text.Json.JsonElement Header(byte[] frame) => Lapin.Protocol.BinaryFrame.Decode(frame).Header.RootElement;
        var path = FileOf(SidePack());
        var hub = new Lapin.Host.EngineHub(new Fixture().Session, Lapin.Host.PackageFiles.Create()) { Extensions = Installer() };
        var guest = new HubGuest { Caller = new Lapin.Protocol.Caller("guest-1", "owner") };
        foreach (var m in new[] { "extensions.installLocal", "extensions.inspectLocal" })
        {
            var call = new JsonObject { ["id"] = 1, ["method"] = m, ["params"] = new JsonObject { ["path"] = path, ["accepted"] = true } }.ToJsonString();
            Assert.Equal("Only the host can do that.", Header((await hub.Handle(call, guest))!).GetProperty("error").GetString());
            // Not let through for a guest by the protocol either.
            Assert.NotNull(Lapin.Protocol.EngineDispatcher.AllowedRemote(m, new JsonObject(), "editor"));
            // The browser's engine (a dispatcher with no host before it): refused with why.
            var d = new Lapin.Protocol.EngineDispatcher(new Fixture().Session, Lapin.Host.PackageFiles.Create());
            Assert.Contains("desktop app only", (string?)JsonNode.Parse(Lapin.Protocol.BinaryFrame.HeaderText(d.Handle(call).Reply))!["error"]);
        }
        Assert.False(File.Exists(ListPath));
        // The host's own window installs it.
        var own = new JsonObject { ["id"] = 2, ["method"] = "extensions.installLocal", ["params"] = new JsonObject { ["path"] = path, ["accepted"] = true } }.ToJsonString();
        Assert.True(Header((await hub.Handle(own))!).GetProperty("result").GetProperty("installed").GetBoolean());
    }

    [Fact]
    public void An_old_modules_json_without_a_source_still_loads_a_store_extension()
    {
        Install(Pack());
        File.WriteAllText(ListPath, """{"format":"lapin-extension-modules","version":1,"modules":[{"id":"ro.test.fixture","version":"1.0.0","enabled":true}]}""");
        var e = Assert.Single(ExtensionLoader.ReadList(_root));
        Assert.Equal(ExtensionEntry.StoreSource, e.Source);
        Assert.False(e.Sideload);
        Assert.Equal("loaded", Assert.Single(Start().States).Status);
        // Written again, it says its source; a store line that claims nothing else still needs the store's signature.
        Installer().Disable(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Contains("\"source\": \"store\"", File.ReadAllText(ListPath));
    }

    [Fact]
    public void A_side_loaded_package_or_folder_is_uninstalled_as_a_store_one()
    {
        InstallLocal(FileOf(SidePack()));
        Assert.Equal("loaded", Assert.Single(Start().States).Status);
        Assert.True((bool)Installer().Uninstall(new JsonObject { ["id"] = "ro.test.fixture" })["pendingRemoval"]!);
        Assert.Empty(Start().States);
        Assert.False(Directory.Exists(Path.Combine(_root, "ro.test.fixture")));
        Assert.Empty(ExtensionLoader.ReadList(_root));

        // A folder: installed as it is, read again at each start, its files never removed by an uninstall.
        var folder = Path.Combine(_root + "-dev", "author", "fixture");
        Directory.CreateDirectory(folder);
        using (var z = new System.IO.Compression.ZipArchive(new MemoryStream(SidePack().Zip)))
            foreach (var entry in z.Entries.Where(x => x.FullName != ExtensionPackage.FilesList))
            {
                var to = Path.Combine(folder, entry.FullName);
                Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                using var s = entry.Open();
                using var f = File.Create(to);
                s.CopyTo(f);
            }
        File.WriteAllText(Path.Combine(folder, ".DS_Store"), "hidden");
        var o = InstallLocal(folder);
        Assert.True((bool)o["folder"]!);
        Assert.Null(o["sha256"]);
        var e = Assert.Single(ExtensionLoader.ReadList(_root));
        Assert.True(e.Folder);
        Assert.Equal(folder, e.FolderPath);
        Assert.Equal("loaded", Assert.Single(Start().States).Status);
        // The author changes a file: read again at the next start, no pin to break.
        File.WriteAllText(Path.Combine(folder, "LICENSE.txt"), "Changed.\n");
        var again = Assert.Single(Start().States);
        Assert.Equal("loaded", again.Status);
        Assert.Equal("Changed.\n", again.License);
        Installer().Uninstall(new JsonObject { ["id"] = "ro.test.fixture" });
        Assert.Empty(Start().States);
        Assert.True(File.Exists(Path.Combine(folder, "manifest.json")));
    }
}
