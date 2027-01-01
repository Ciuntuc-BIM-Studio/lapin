using System.Diagnostics;
using Lapin.Host;
using Lapin.Platform;
using Lapin.Protocol;

// The local engine. Started by the desktop shell (or by `pnpm dev`), or without a window to run a job (--run, HeadlessRun):
//   Lapin.Host --product <product.json> --modules-dir <dir> [--user-dir <dir>] [--port auto|N] [--parent-pid <pid>] [--python-dir <dir>]
// It listens on 127.0.0.1 only: without a port of its own (auto, 0 or none: the desktop app's) on the first free of
// 14912, 14913, … (EnginePort); with --port N on N, exactly. It prints one line the shell waits for:
//   LAPIN_HOST_READY {"port":14912,"window":"<token>"}
// The window token is for the shell's windows only (decision 4800): they connect to /ws?window=<token>, and only they give consent.

// Each phase of the start timed, said in one line once ready (StartupClock, in-app report #239).
var clock = new StartupClock();
// An error nothing caught is said in one line the desktop shows in its window (`lapin: error: …`), not only as a stack
// trace in lapin-host.log (forum topic 406).
AppDomain.CurrentDomain.UnhandledException += (_, e) =>
    Console.Error.WriteLine($"lapin: error: {(e.ExceptionObject is Exception x ? $"{x.GetType().Name}: {x.Message}" : e.ExceptionObject)}");

string Arg(string name, string? fallback = null)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback ?? throw new ArgumentException($"Missing {name}");
}

var product = ModuleLoader.ReadProduct(Arg("--product"));
clock.Mark("product");
var modules = ModuleLoader.Load(Arg("--modules-dir"), product.Modules);
clock.Mark("modules");

// Without a window (docs/headless-run.md): --run <job.json | -> [--out <answer.json>] opens a project, runs the job's steps,
// answers and ends; no port, no recovery journal, nothing kept in a user folder (the run's own temporary one, removed after).
if (Array.IndexOf(args, "--run") >= 0)
{
    var scratch = Path.Combine(Path.GetTempPath(), $"lapin-run-{Guid.NewGuid():N}");
    Directory.CreateDirectory(scratch);
    try
    {
        Views.UseProduct(product);
        PointCloudLinks.CacheDir = Path.Combine(scratch, "PointClouds");
        Lapin.Package.PackageBases.Folder = Path.Combine(scratch, "bases");
        // A copy of the project opened (what a save carries over) is not needed: the job saves only with saveAs, from the session.
        Lapin.Package.PackageBases.MaxCopy = 0;
        var headless = new Session(ModuleCatalog.Create(modules), product);
        return await HeadlessRun.RunFile(headless, Arg("--run"), Arg("--out", "") is { Length: > 0 } outPath ? outPath : null);
    }
    finally
    {
        try { Directory.Delete(scratch, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
var port = EnginePort.Parse(Arg("--port", "auto"));
var parentPid = int.Parse(Arg("--parent-pid", "0"));
// The user's own data on this computer: the recovery journals and the project templates. The shell passes its app data folder.
// Never the folder the engine is installed in; one that cannot be written gives way to the temporary folder for this run (UserFolder).
var userDir = UserFolder.Resolve(Arg("--user-dir", ""), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Path.GetTempPath(), Console.Error);
Views.UseProduct(product);
// Point clouds' indexes (docs/point-clouds.md) in the user's folder too, never in a project.
PointCloudLinks.CacheDir ??= Path.Combine(userDir, "PointClouds");
// The user's own fonts, for every project on this computer (decision 1860).
Lapin.Drawing.Fonts.InstalledFonts.LibraryDirectory ??= Path.Combine(userDir, "fonts");
// The copies of the open projects' files (what a save carries over and a journal starts from, audit 15.11.2026 G1) beside the journals;
// those of Lapins that ended, which no journal starts from, go (before this session's first is taken).
Lapin.Package.PackageBases.Folder ??= Path.Combine(userDir, "recovery", "bases");
Lapin.Package.PackageBases.Sweep(new FileJournalStore(Path.Combine(userDir, "recovery")).Starts());
// The project file this Lapin has open, said to the other Lapins on this computer (in-app report #282).
OpenProjects.Folder ??= Path.Combine(userDir, "open");
clock.Mark("user folder");
// Extension modules (docs/plan-extension-modules.md §2.1): after the product's, each checked whole (the store's signature, every file's
// hash, its contract and requirements) and loaded into its own context; one that fails, or whose Register throws, is turned off with why,
// and the engine starts.
// Safe mode (report 172, decision 1273): the desktop's Restart in safe mode, LAPIN_SAFE=1 or two starts that did not finish
// start the engine with --safe: no extension module is loaded for this run, each says why, and those installed from a file are
// turned off until the user turns them on (decision 3512); nothing else of the installed ones changes.
var safeMode = Array.IndexOf(args, "--safe") >= 0;
var extensionHost = new ExtensionHostInfo(Path.Combine(userDir, "extensions"), StoreKeys.All,
    product.Modules.Append(CoreModule.ModuleId).ToHashSet(), ModuleLoader.Apis(Arg("--modules-dir"), product.Modules),
    Directory.Exists(Arg("--modules-dir")) ? Directory.EnumerateDirectories(Arg("--modules-dir")).Select(Path.GetFileName).OfType<string>().ToHashSet() : null)
{
    SafeMode = safeMode,
    // An edition may switch extensions installed from a file off (its product's "sideload": false; docs/plan-extension-sideload.md §3).
    SideloadAllowed = product.Sideload != false,
};
// The developer mode (decision 1006): only when LAPIN_DEV_EXTENSIONS names a folder, said loudly; never on by itself, nor in safe mode.
var devExtensions = !safeMode && Environment.GetEnvironmentVariable(ExtensionLoader.DevVariable) is { Length: > 0 } devFolder ? Path.GetFullPath(devFolder) : null;
if (devExtensions != null)
    Console.Error.WriteLine($"lapin: DEVELOPER MODE: {ExtensionLoader.DevVariable}={devExtensions}: its extension modules load WITHOUT the store's signature check. Never use it for anything but testing your own extension.");
if (safeMode) Console.Error.WriteLine("lapin: safe mode: extension modules not loaded for this run; those installed from a file are turned off.");
List<ExtensionState> extensions;
try { extensions = ExtensionLoader.Load(extensionHost, devExtensions); }
catch (Exception e) when (e is IOException or UnauthorizedAccessException)
{
    Console.Error.WriteLine($"lapin: extension modules not loaded: {e.Message}");
    extensions = [];
}
clock.Mark("extensions");
var catalog = ModuleCatalog.Create(modules, extensions.Where(x => x.Module != null).Select(x => x.Module!), (m, e) => ExtensionLoader.Failed(extensions, m, e));
// The modules an extension brought are marked, so the projects saved here name their extension (docs/plan-extension-modules.md §4.4).
foreach (var x in extensions.Where(x => x.Module != null && catalog.Modules.Any(m => m.Id == x.Module.Id))) catalog.MarkExtension(x.Module!.Id, x.Id, x.Version);
foreach (var x in extensions.Where(x => x.Problem != null && x.ProblemKind != ExtensionSideload.SafeKind)) Console.Error.WriteLine($"lapin: extension {x.Id} {x.Version} not loaded: {x.Problem}");
foreach (var x in extensions.Where(x => x.Dev && x.Problem == null)) Console.Error.WriteLine($"lapin: DEVELOPER MODE: extension {x.Id} {x.Version} {x.Status}, unsigned, from {devExtensions}");
clock.Mark("catalog");
var session = new Session(catalog, product);
// LAPIN_SEED_IDS=n: the session's new ids from a seed, one after the other (as a recovered import's), so two engines given the same
// commands make the same model, ids and all: what a benchmark compares bit for bit (docs/plan-boolean-cache.md). Never set by Lapin.
using var seededIds = Environment.GetEnvironmentVariable("LAPIN_SEED_IDS") is { } seedText && long.TryParse(seedText, out var seed) ? session.SeededIds(seed) : null;
using var recovery = new Recovery(userDir, session);
clock.Mark("session");

// The collector's slack and the heap's holes given back once the engine rests (decisions 1206, 4345; IdleTrim.cs).
using var idleTrim = IdleTrim.Enabled ? new IdleTrim() : null;
var hub = new EngineHub(session, PackageFiles.Create(), recovery, userDir) { Extensions = new ExtensionInstaller(extensionHost, extensions), Idle = idleTrim };
// The window token (decision 4800): named by a development run (LAPIN_WINDOW_TOKEN), else this run's own; taken out of the
// environment either way, so a program this engine starts (the Script panel's Python) never inherits it.
if (Environment.GetEnvironmentVariable("LAPIN_WINDOW_TOKEN") is { Length: >= 32 } windowToken) hub.WindowToken = windowToken;
Environment.SetEnvironmentVariable("LAPIN_WINDOW_TOKEN", null);
// The lapinbim package the Script panel's Python runs (docs/plan-python-scripting.md): named, else beside the modules (the app's resources/python), else the checkout's python/.
hub.ModulesDir = Arg("--modules-dir");
hub.Scripts.PackageDir = Arg("--python-dir", "") is { Length: > 0 } pythonDir ? pythonDir : ScriptHost.FindPackage(Arg("--modules-dir"));
clock.Mark("hub");

// The server on one port; built again for the next when another program took the port first (EnginePort.StartAsync).
WebApplication Build(int listenPort)
{
    var builder = WebApplication.CreateSlimBuilder(HostWeb.Options(args));
    builder.Logging.SetMinimumLevel(LogLevel.Warning);
    builder.WebHost.UseKestrel(o => o.Listen(System.Net.IPAddress.Loopback, listenPort));
    var web = builder.Build();
    web.UseWebSockets();
    // Who answers here, for a program looking for Lapin on 14912… (docs/python.md): what engine.hello answers. Only
    // asked by a loopback name and this port, so a page of another site whose name was pointed at 127.0.0.1 does not read
    // it, and never for a page of another site (no CORS headers either: a browser keeps the answer from it).
    web.MapGet("/health", (HttpContext ctx) =>
        EngineHub.AllowedHost(ctx.Request.Host.Host, ctx.Request.Host.Port, listenPort)
        && EngineHub.Classify(ctx.Request.Headers.Origin.ToString(), out _) == EngineHub.OriginKind.Own
            ? Results.Json(hub.Hello()) : Results.StatusCode(403));
    // A browser sign-in's answer (RFC 8252 §7.3: the server sends the browser back to this loopback address with the code, or an
    // error, and the state it was given; Lapin.Protocol.BrowserSignIn). Taken only for a sign-in this engine started; nothing of it logged.
    web.MapGet("/oauth/callback", (HttpContext ctx) =>
    {
        var q = ctx.Request.Query;
        string? One(string k) => q[k].Count == 1 ? q[k].ToString() : null;
        var (_, page) = Lapin.Protocol.BrowserSignIn.Arrive(One("state"), One("code"), One("error"), One("error_description"), One("iss"));
        ctx.Response.Headers.CacheControl = "no-store";
        ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
        ctx.Response.Headers["Content-Security-Policy"] = "default-src 'none'; style-src 'unsafe-inline'";
        return Results.Content(page, "text/html; charset=utf-8");
    });
    web.Map("/ws", async ctx =>
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        // Asked by this engine's own address only (DNS rebinding: another site's name pointed at 127.0.0.1 is refused).
        if (!EngineHub.AllowedHost(ctx.Request.Host.Host, ctx.Request.Host.Port, listenPort)) { ctx.Response.StatusCode = 403; return; }
        // The app's own pages (and programs, which send no Origin) as ever; an https site is let in paired with nothing
        // until the user lets it (docs/plan-web-connect.md); any other origin refused.
        var kind = EngineHub.Classify(ctx.Request.Headers.Origin.ToString(), out var site);
        if (kind == EngineHub.OriginKind.Refused) { ctx.Response.StatusCode = 403; return; }
        // The app's own window shows the window token in its address (decision 4800); anything else on this computer connects as a program.
        var window = site == null && hub.IsWindowToken(ctx.Request.Query["window"].Count == 1 ? ctx.Request.Query["window"].ToString() : null);
        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        await hub.Serve(ws, ctx.RequestAborted, site, window);
    });
    // A guest of a session shared on the local network (decision 1115): the window may only talk to this computer, so this
    // engine carries its frames, still sealed end to end, to the host's address. The app's own windows only, a relay's join
    // on a private address only (LanProxy).
    web.Map("/relay-proxy", async ctx =>
    {
        if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
        if (!EngineHub.AllowedHost(ctx.Request.Host.Host, ctx.Request.Host.Port, listenPort)
            || EngineHub.Classify(ctx.Request.Headers.Origin.ToString(), out _) != EngineHub.OriginKind.Own) { ctx.Response.StatusCode = 403; return; }
        var (target, refused) = await LanProxy.Check(ctx.Request.Query["to"].ToString());
        if (target == null) { ctx.Response.StatusCode = 400; await ctx.Response.WriteAsync(refused ?? ""); return; }
        using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
        await LanProxy.Pipe(ws, target, ctx.RequestAborted);
    });
    return web;
}

var started = await EnginePort.StartAsync(Build, port);
var app = started.App;
var bound = started.Port;
hub.Port = bound;
hub.Scripts.Port = bound;
app.Lifetime.ApplicationStopping.Register(hub.Scripts.Dispose);
app.Lifetime.ApplicationStopping.Register(OpenProjects.Release);
// The part documents' journals kept when they hold changes nobody loaded or saved (docs/plan-parts-editor-window.md §2.5).
app.Lifetime.ApplicationStopping.Register(hub.PartDocs.Shutdown);
// The browser sign-in's answer comes back here, on this engine's own port; the server's page opens in the system's browser.
Lapin.Protocol.BrowserSignIn.CallbackUrl = $"http://127.0.0.1:{bound}/oauth/callback";
Lapin.Protocol.BrowserSignIn.OpenBrowser = url =>
{
    if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("https" or "http")) return;
    Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
};
clock.Mark("server");
Console.Error.WriteLine(clock.Line() + "; slowest modules to register: "
    + string.Join(", ", catalog.RegisterMs.OrderByDescending(x => x.Value).Take(5).Select(x => $"{x.Key} {Math.Round(x.Value)}")));
// The port, and the window token for the shell that started this engine (its windows connect with ?window=…; decision 4800).
Console.WriteLine($"LAPIN_HOST_READY {{\"port\":{bound},\"window\":\"{hub.WindowToken}\"}}");
Console.Out.Flush();

// Where tools on this computer find the open engines (lapinbim, the MCP bridge; docs/python.md): a file per engine,
// removed when it stops, and host.json naming the latest started (what readers from before 14912 read).
var hostFiles = new EngineHostFiles(userDir, bound, product.Id);
hostFiles.Write();
app.Lifetime.ApplicationStopping.Register(hostFiles.Remove);

// Never outlive the window that started us, nor the disk image we run from
// (an ejected image leaves code that cannot load: a watchdog outside it ends us).
ExitGuard.Arm();
ExitGuard.Watch();
_ = Task.Run(async () =>
{
    while (true)
    {
        await Task.Delay(1500);
        if (parentPid <= 0) continue;
        try { if (Process.GetProcessById(parentPid).HasExited) break; }
        catch (ArgumentException) { break; }
        // A window that cannot be asked (Windows refusing to open it) is taken as still there; asked again next time (forum topic 672).
        catch (System.ComponentModel.Win32Exception) { }
        catch (InvalidOperationException) { break; }
    }
    // The window is gone: stop cleanly, but not for longer than a few seconds.
    var stop = app.StopAsync();
    if (await Task.WhenAny(stop, Task.Delay(5000)) != stop) Environment.Exit(0);
});

await app.WaitForShutdownAsync();

return 0;
