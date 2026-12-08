using System.Text.Json.Nodes;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Engine.Tests;

/// <summary>
/// A module keeps its queries and commands to the host (<see cref="IModuleRegistry.HostOnly"/>, contract 1.1, decision 952): an
/// extension's connector to another service, whose account is the host's, says so itself instead of being named in
/// EngineDispatcher.HostOnlyQueries.
/// </summary>
public sealed class ModuleHostOnlyTests
{
    sealed class Connector(string id, Action<IModuleRegistry>? more = null) : ILapinModule
    {
        public string Id => id;
        public string Name => id;
        public void Register(IModuleRegistry r)
        {
            r.Query($"{id}.accounts", (_, _) => new JsonArray());
            r.Query($"{id}.open", (_, _) => new JsonObject { ["ok"] = true });
            r.Command($"{id}.receive", "Receive", (_, _) => null);
            r.Command($"{id}.tidy", "Tidy", (_, _) => null);
            more?.Invoke(r);
        }
    }

    static readonly Caller Guest = new("p1", "editor");

    static JsonObject Reply(EngineDispatcher d, string method, JsonObject p, Caller caller)
    {
        var (reply, _) = d.Handle(new JsonObject { ["id"] = 1, ["method"] = method, ["params"] = p }.ToJsonString(), caller);
        return JsonNode.Parse(BinaryFrame.HeaderText(reply))!.AsObject();
    }

    static JsonObject Query(string name) => new() { ["name"] = name, ["args"] = new JsonObject() };
    static JsonObject Execute(string command) => new() { ["command"] = command, ["args"] = new JsonObject() };

    [Fact]
    public void A_namespace_or_a_name_kept_to_the_host_is_refused_to_a_guest()
    {
        var catalog = ModuleCatalog.Create([], [new Connector("conn", r => { r.HostOnly("conn."); })], (_, e) => throw e);
        Assert.Equal("conn", catalog.HostOnlyNames["conn."]);
        Assert.True(EngineDispatcher.HostOnlyByModule("doc.query", Query("conn.accounts"), catalog));
        Assert.True(EngineDispatcher.HostOnlyByModule("doc.execute", Execute("conn.receive"), catalog));
        // A batch's step.
        var batch = new JsonObject { ["command"] = "edit.batch", ["args"] = new JsonObject { ["steps"] = new JsonArray(Execute("core.rename"), Execute("conn.receive")) } };
        Assert.True(EngineDispatcher.HostOnlyByModule("doc.execute", batch, catalog));
        // Another module's, and a name that only starts like the namespace, go through.
        Assert.False(EngineDispatcher.HostOnlyByModule("doc.query", Query("core.list"), catalog));
        Assert.False(EngineDispatcher.HostOnlyByModule("doc.query", Query("connx.accounts"), catalog));
        Assert.False(EngineDispatcher.HostOnlyByModule("session.info", [], catalog));

        // One name, not the namespace.
        var one = ModuleCatalog.Create([new Connector("conn", r => r.HostOnly("conn.open"))]);
        Assert.True(EngineDispatcher.HostOnlyByModule("doc.query", Query("conn.open"), one));
        Assert.False(EngineDispatcher.HostOnlyByModule("doc.query", Query("conn.accounts"), one));
        Assert.False(EngineDispatcher.HostOnlyByModule("doc.query", Query("conn.opened"), one));
        // Nothing said: nothing kept (core keeps names of its own, fonts.keep among them).
        Assert.DoesNotContain(ModuleCatalog.Create([new Connector("conn")]).HostOnlyNames, x => x.Value == "conn");
    }

    [Fact]
    public void The_dispatcher_refuses_a_guest_and_answers_the_host()
    {
        var catalog = ModuleCatalog.Create([], [new Connector("conn", r => r.HostOnly("conn."))], (_, e) => throw e);
        var session = new Session(catalog, new ProductManifest("test", "Test", ["core", "conn"]));
        var d = new EngineDispatcher(session, PackageFiles.Create());
        Assert.Equal("Only the host can do that.", (string?)Reply(d, "doc.query", Query("conn.open"), Guest)["error"]);
        Assert.Equal("Only the host can do that.", (string?)Reply(d, "doc.execute", Execute("conn.tidy"), Guest)["error"]);
        Assert.Null((string?)Reply(d, "doc.query", Query("conn.open"), Caller.Local)["error"]);
        Assert.True((bool)Reply(d, "doc.query", Query("conn.open"), Caller.Local)["result"]!["ok"]!);
    }

    [Fact]
    public void An_extension_keeps_only_its_own_names_and_a_failed_one_leaves_none()
    {
        var failed = new List<string>();
        var catalog = ModuleCatalog.Create([], [new Connector("conn", r => r.HostOnly("core."))], (m, e) => failed.Add($"{m.Id}: {e.Message}"));
        Assert.Contains("outside its own id", Assert.Single(failed));
        Assert.DoesNotContain(catalog.HostOnlyNames, x => x.Value == "conn");

        // An extension that fails after saying it leaves nothing kept (the recording registry's undo).
        failed.Clear();
        catalog = ModuleCatalog.Create([], [new Connector("conn", r => { r.HostOnly("conn."); r.Query("conn.accounts", (_, _) => null); })], (m, e) => failed.Add(e.Message));
        Assert.Contains("registered twice", Assert.Single(failed));
        Assert.DoesNotContain(catalog.HostOnlyNames, x => x.Value == "conn");
        Assert.False(catalog.IsHostOnly("conn.accounts"));

        // A product module may name what it keeps as it names its queries.
        Assert.True(ModuleCatalog.Create([new Connector("conn", r => r.HostOnly("conn.receive"))]).IsHostOnly("conn.receive"));
        Assert.Throws<InvalidOperationException>(() => ModuleCatalog.Create([new Connector("conn", r => r.HostOnly(" "))]));
    }

    [Fact]
    public void An_extensions_commands_are_refused_to_every_guest_an_editor_too()
    {
        // Decision 1005 (docs/plan-extension-modules.md §2.1): an extension's commands are the host's; its queries stay readable.
        var catalog = ModuleCatalog.Create([new Connector("builtin")], [new Connector("conn")], (_, e) => throw e);
        Assert.Equal(["conn"], catalog.ExtensionModules);
        Assert.True(catalog.IsExtensionCommand("conn.tidy"));
        Assert.False(catalog.IsExtensionCommand("builtin.tidy"));
        Assert.False(catalog.IsExtensionCommand("conn.accounts"));
        Assert.False(catalog.IsExtensionCommand("conn.none"));
        var batch = new JsonObject { ["command"] = "edit.batch", ["args"] = new JsonObject { ["steps"] = new JsonArray(Execute("builtin.tidy"), Execute("conn.tidy")) } };
        Assert.True(EngineDispatcher.ExtensionCommand("doc.execute", Execute("conn.tidy"), catalog));
        Assert.True(EngineDispatcher.ExtensionCommand("doc.execute", batch, catalog));
        Assert.False(EngineDispatcher.ExtensionCommand("doc.execute", Execute("builtin.tidy"), catalog));
        Assert.False(EngineDispatcher.ExtensionCommand("doc.query", Query("conn.tidy"), catalog));

        var session = new Session(catalog, new ProductManifest("test", "Test", ["core", "builtin", "conn"]));
        var d = new EngineDispatcher(session, PackageFiles.Create());
        foreach (var role in new[] { "editor", "owner" })
        {
            var guest = new Caller("p1", role);
            Assert.Equal(EngineDispatcher.ExtensionRefused, (string?)Reply(d, "doc.execute", Execute("conn.tidy"), guest)["error"]);
            Assert.Equal(EngineDispatcher.ExtensionRefused, (string?)Reply(d, "doc.execute", batch.DeepClone().AsObject(), guest)["error"]);
        }
        // A viewer is refused any edit before that.
        Assert.Equal("You joined to look: ask the host to let you edit.", (string?)Reply(d, "doc.execute", Execute("conn.tidy"), new Caller("p1", "viewer"))["error"]);
        Assert.Equal(EngineDispatcher.ExtensionRefused, (string?)Reply(d, "doc.execute", Execute("conn.tidy"), Guest)["error"]);
        // An editor guest runs a built-in module's command, and reads the extension's queries.
        Assert.Null(Reply(d, "doc.execute", Execute("builtin.tidy"), Guest)["error"]);
        Assert.Null(Reply(d, "doc.query", Query("conn.open"), Guest)["error"]);
        // The host runs it, alone or in a batch.
        Assert.Null(Reply(d, "doc.execute", Execute("conn.tidy"), Caller.Local)["error"]);
        Assert.Null(Reply(d, "doc.execute", batch.DeepClone().AsObject(), Caller.Local)["error"]);
    }

    [Fact]
    public void An_extensions_command_refuses_a_guests_call_however_it_is_reached()
    {
        // Behind the dispatcher: the handler itself, as a table import's row or another command would reach it.
        var catalog = ModuleCatalog.Create([new Connector("builtin")], [new Connector("conn")], (_, e) => throw e);
        var before = HostFiles.GuestCall;
        try
        {
            HostFiles.GuestCall = true;
            Assert.Equal(ModuleCatalog.GuestRefused, Assert.Throws<CommandException>(() => catalog.Command("conn.tidy")!.Handler(null!, [])).Message);
            Assert.Null(catalog.Command("builtin.tidy")!.Handler(null!, []));
            HostFiles.GuestCall = false;
            Assert.Null(catalog.Command("conn.tidy")!.Handler(null!, []));
        }
        finally { HostFiles.GuestCall = before; }
    }
}
