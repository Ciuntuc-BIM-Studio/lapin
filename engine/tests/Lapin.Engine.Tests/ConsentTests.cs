using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Architecture;
using Lapin.Host;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// Consent is the window's (decision 4800, after Rust3D's "agents cannot give that consent"): only the app's own window, the
/// connection that came with the window token, may trust a project script, answer a script's question, install or turn on an
/// extension, let a site in, or start sharing. A program on this computer (an AI agent through lapinbim or the MCP bridge, the
/// Script panel's own Python) is refused with one sentence; it may still take consent back and read.
/// </summary>
public sealed class ConsentTests
{
    sealed class Recorder : EngineHub.Client
    {
        public override Task SendBinary(byte[] frame) => Task.CompletedTask;
        public override Task SendText(string text) => Task.CompletedTask;
        protected override void Drop() { }
    }

    static string Call(int id, string method, JsonObject? p = null) => new JsonObject { ["id"] = id, ["method"] = method, ["params"] = p ?? [] }.ToJsonString();

    static JsonElement Header(byte[]? frame) => BinaryFrame.Decode(frame!).Header.RootElement;

    static string? Error(byte[]? frame) => Header(frame).TryGetProperty("error", out var e) ? e.GetString() : null;

    static Fixture Scripting() => new(new ArchitectureModule(), new Lapin.Scripting.ScriptingModule());

    static readonly string Sha = ScriptHost.HashOf("print('hi')\n");

    [Fact]
    public async Task A_program_on_this_computer_cannot_give_consent_and_a_guest_is_told_it_is_the_hosts()
    {
        var hub = new EngineHub(Scripting().Session, PackageFiles.Create());
        var program = new Recorder();
        var guest = new Recorder { Caller = new Caller("guest-1", "owner") };
        hub.Add(program);
        hub.Add(guest);
        var id = 1;
        foreach (var m in EngineHub.ConsentMethods)
        {
            Assert.Equal(EngineHub.WindowOnly, Error(await hub.Handle(Call(id++, m, new JsonObject { ["sha256"] = Sha, ["id"] = "x" }), program)));
            Assert.Equal("Only the host can do that.", Error(await hub.Handle(Call(id++, m), guest)));
        }
        Assert.Equal("Only the person at the Lapin window can trust scripts, install extensions or let others in.", EngineHub.WindowOnly);
    }

    [Fact]
    public async Task The_window_trusts_a_script_and_the_scripts_own_python_cannot()
    {
        var dir = Directory.CreateTempSubdirectory("lapin-consent-").FullName;
        try
        {
            var hub = new EngineHub(Scripting().Session, PackageFiles.Create(), null, dir);
            bool Trusted(byte[]? frame) => Header(frame).GetProperty("result").GetProperty("trusted").GetBoolean();
            // The Script panel's Python, joined to its kernel with its token: still a program.
            var kernel = new Recorder();
            hub.Add(kernel);
            Assert.Null(Error(await hub.Handle(Call(1, "script.join", new JsonObject { ["token"] = hub.Scripts.NewKernelToken() }), kernel)));
            Assert.Equal(EngineHub.WindowOnly, Error(await hub.Handle(Call(2, "script.trust", new JsonObject { ["sha256"] = Sha }), kernel)));
            Assert.False(Trusted(await hub.Handle(Call(3, "script.trusted", new JsonObject { ["sha256"] = Sha }), kernel)));
            Assert.False(File.Exists(Path.Combine(dir, "scripting-trust.json")));
            // The window trusts it.
            var window = new Recorder { Window = true };
            hub.Add(window);
            Assert.True(Trusted(await hub.Handle(Call(4, "script.trust", new JsonObject { ["sha256"] = Sha }), window)));
            Assert.True(Trusted(await hub.Handle(Call(5, "script.trusted", new JsonObject { ["sha256"] = Sha }), kernel)));
            // Taking trust back is safe: any program on this computer may.
            Assert.False(Trusted(await hub.Handle(Call(6, "script.untrust", new JsonObject { ["sha256"] = Sha }), kernel)));
            Assert.False(Trusted(await hub.Handle(Call(7, "script.trusted", new JsonObject { ["sha256"] = Sha }), window)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Extensions_are_installed_and_turned_on_by_the_window_only_and_turned_off_by_anyone()
    {
        var hub = new EngineHub(Scripting().Session, PackageFiles.Create());
        var program = new Recorder();
        var window = new Recorder { Window = true };
        hub.Add(program);
        hub.Add(window);
        foreach (var m in new[] { "extensions.install", "extensions.installLocal", "extensions.enable" })
        {
            Assert.Equal(EngineHub.WindowOnly, Error(await hub.Handle(Call(1, m, new JsonObject { ["id"] = "x" }), program)));
            // Past the gate for the window: here, an engine without a user folder has no installer.
            Assert.Contains("desktop app only", Error(await hub.Handle(Call(2, m, new JsonObject { ["id"] = "x" }), window)));
        }
        // Reading, turning off and removing are not consent: they reach the installer for a program too.
        foreach (var m in new[] { "extensions.modules", "extensions.disable", "extensions.uninstall", "extensions.inspect" })
            Assert.Contains("desktop app only", Error(await hub.Handle(Call(3, m, new JsonObject { ["id"] = "x" }), program)));
    }

    [Fact]
    public async Task Sharing_is_started_by_the_window_and_stopped_by_anyone()
    {
        var hub = new EngineHub(Scripting().Session, PackageFiles.Create());
        var program = new Recorder();
        hub.Add(program);
        Assert.Equal(EngineHub.WindowOnly, Error(await hub.Handle(Call(1, "share.start", new JsonObject { ["relay"] = "ws://127.0.0.1:1/relay" }), program)));
        Assert.Equal(EngineHub.WindowOnly, Error(await hub.Handle(Call(2, "share.setRole", new JsonObject { ["id"] = "p1", ["role"] = "editor" }), program)));
        Assert.Null(Error(await hub.Handle(Call(3, "share.status"), program)));
        Assert.Null(Error(await hub.Handle(Call(4, "share.stop"), program)));
    }

    [Fact]
    public void The_window_token_is_this_runs_own_and_compared_whole()
    {
        var hub = new EngineHub(Scripting().Session, PackageFiles.Create());
        var other = new EngineHub(Scripting().Session, PackageFiles.Create());
        Assert.Equal(64, hub.WindowToken.Length);
        Assert.NotEqual(hub.WindowToken, other.WindowToken);
        Assert.True(hub.IsWindowToken(hub.WindowToken));
        Assert.False(hub.IsWindowToken(other.WindowToken));
        Assert.False(hub.IsWindowToken(hub.WindowToken[..^1]));
        Assert.False(hub.IsWindowToken(""));
        Assert.False(hub.IsWindowToken(null));
    }
}
