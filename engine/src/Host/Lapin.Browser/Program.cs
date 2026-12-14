using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Loader;
using System.Runtime.Versioning;
using Lapin.Geometry;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Browser;

/// <summary>
/// The engine in a Web Worker: the page's worker script calls <see cref="Start"/>
/// once, then <see cref="Call"/> for each message of the protocol; the diff a
/// call causes is handed to <c>frame</c> before the reply comes back, as the
/// desktop's host sends it before the reply.
/// </summary>
[SupportedOSPlatform("browser")]
static partial class Engine
{
    static EngineDispatcher? _dispatcher;

    [JSImport("frame", "lapin-host")]
    internal static partial void Frame(byte[] frame);

    /// <summary>
    /// A lazy part's assembly (docs/plan-browser-engine.md, Lazy parts), fetched by the worker the first time the
    /// engine needs it; null when the name is not one of the build's lazy parts, or it could not be fetched.
    /// </summary>
    [JSImport("part", "lapin-host")]
    internal static partial byte[]? Part(string name);

    public static void Main() => AssemblyLoadContext.Default.Resolving += Resolve;

    /// <summary>
    /// An assembly the runtime looks for and did not load at start: one of the lazy parts (point clouds, the 3D exchange,
    /// XML, DXF's code pages), loaded from the bytes the worker fetches, synchronously, where the engine first touches it.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The lazy parts are trimmed with the engine, in the same pass: what they use is kept.")]
    static Assembly? Resolve(AssemblyLoadContext context, AssemblyName name)
    {
        if (name.Name is not { } n || Part(n) is not { } bytes) return null;
        return context.LoadFromStream(new MemoryStream(bytes));
    }

    /// <summary>The session of the product this build is for, its journal in the browser's own storage. Returns the product's id.</summary>
    [JSExport]
    internal static string Start()
    {
        Views.UseProduct(Product.Manifest);
        var session = new Session(ModuleCatalog.Create([.. Product.Modules(), new BrowserModule()]), Product.Manifest);
        var recovery = new Recovery(new BrowserJournalStore(), session);
        // No files of its own: projects come and go as bytes (project.openBytes, project.saveBytes).
        var files = new ProjectFiles(
            (_, _) => throw new CommandException("Pick the project to open: in the browser a project is opened from a file you choose."),
            (_, _, _, _, _) => throw new CommandException("In the browser a project is saved as a download (or to the file you chose)."));
        _dispatcher = new EngineDispatcher(session, files, recovery, new BrowserSupportDesk());
        // A module's background result (docs/overrides.md): applied at once between calls, else when the call running ends.
        session.DeliveryWaiting += () => { if (!_inCall) Deliveries(); };
        return Product.Manifest.Id;
    }

    static bool _inCall;

    /// <summary>One call of the protocol: its reply frame (its diff, if any, went to <c>frame</c> first).</summary>
    [JSExport]
    internal static byte[] Call(string message)
    {
        var d = _dispatcher ?? throw new InvalidOperationException("The engine has not started.");
        _inCall = true;
        byte[] reply;
        try
        {
            (reply, var diff) = d.Handle(message);
            foreach (var f in d.TakeCallerFrames()) Frame(f);
            if (diff != null) foreach (var part in d.Parts(diff)) if (d.TryDiffFrame(part, Lapin.Model.History.Me) is { } f) Frame(f);
        }
        finally { _inCall = false; }
        if (d.Session.DeliveriesWaiting) Deliveries();
        return reply;
    }

    /// <summary>
    /// One call of the protocol that may wait for the network (the history and the remote: a server reached through the page's
    /// fetch, Atrium docs/plan-cde-web.md §2.1 A): its frames, its diff's then its reply, go to <c>frame</c> when it ends. The worker
    /// sends nothing else meanwhile (its queue of calls), so the session does not change under a push or a pull.
    /// </summary>
    [JSExport]
    internal static async Task CallAsync(string message)
    {
        var d = _dispatcher ?? throw new InvalidOperationException("The engine has not started.");
        _inCall = true;
        byte[] reply;
        try
        {
            (reply, var diff) = await d.HandleAsync(message);
            foreach (var f in d.TakeCallerFrames()) Frame(f);
            if (diff != null) foreach (var part in d.Parts(diff)) if (d.TryDiffFrame(part, Lapin.Model.History.Me) is { } f) Frame(f);
        }
        finally { _inCall = false; }
        Frame(reply);
        if (d.Session.DeliveriesWaiting) Deliveries();
    }

    /// <summary>The deliveries waiting, each diff to the page as a call's goes (the worker has one thread: never inside a call).</summary>
    static void Deliveries()
    {
        if (_dispatcher is not { } d) return;
        foreach (var o in d.Session.TakeDeliveries())
            if (o.Diff != null) foreach (var part in d.Parts(o.Diff)) if (d.TryDiffFrame(part, Lapin.Model.History.Me) is { } f) Frame(f);
    }
}

/// <summary>
/// The help menu in the browser: a worker cannot wait for the network inside a
/// call, so a report comes back as the body to send (the same the desktop
/// posts) and the page posts it; the page opens the links itself.
/// </summary>
sealed class BrowserSupportDesk : ISupportDesk
{
    public System.Text.Json.Nodes.JsonObject Report(System.Text.Json.Nodes.JsonObject p) => new()
    {
        ["send"] = SupportReport.Body(p, Session.AppVersion, "browser", (string?)p["userAgent"] ?? "browser"),
    };

    public System.Text.Json.Nodes.JsonObject Messages(System.Text.Json.Nodes.JsonObject p)
    {
        var (endpoint, body) = SupportMessages.Request(p);
        return new() { ["endpoint"] = endpoint, ["send"] = body };
    }

    public void Open(string? link, System.Text.Json.Nodes.JsonObject p) => throw new CommandException("In the browser the page opens its links.");
}

/// <summary>
/// What the browser host adds to the product: the booleans. manifold is linked
/// into the engine's WebAssembly, so the desktop's own ManifoldBooleans runs as
/// it is; its probe (NativeLibrary.TryLoad) cannot see a library linked in, so
/// the host registers it.
/// </summary>
sealed class BrowserModule : ILapinModule
{
    public string Id => "browser";
    public string Name => "Browser";
    public void Register(IModuleRegistry r) => r.Service<ISolidBooleans>(new Lapin.Booleans.ManifoldBooleans());
}
