using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Host;

/// <summary>
/// The engine protocol (<see cref="EngineDispatcher"/>) over WebSockets: the
/// interface sends JSON text, the engine answers in binary frames, and pushes
/// the diff of every change to every interface it serves. Calls run one at a
/// time: the session is single-threaded by design.
/// <para>
/// Its clients are the computer's own interfaces (the window, its detached
/// views, the MCP bridge) and, while the project is shared
/// (docs/plan-multiplayer.md, <see cref="Sharing"/>), the guests: each a
/// participant with a name, a colour and a role, whose calls are theirs (their
/// own undo) and limited to what a guest may do. Presence (where each is,
/// what each has selected) goes round as text events, outside the history.
/// </para>
/// </summary>
public sealed partial class EngineHub
{
    readonly SemaphoreSlim _gate = new(1, 1);
    readonly List<Client> _clients = [];
    readonly EngineDispatcher _dispatcher;
    readonly Session _session;

    /// <param name="userDir">The user's folder on this computer (the desktop's app data folder): the project templates live in its <c>templates</c>, my furniture in its <c>furniture</c>.</param>
    public EngineHub(Session session, ProjectFiles files, Recovery? recovery = null, string? userDir = null)
    {
        _session = session;
        _dispatcher = new(session, files, recovery, new SupportDesk())
        {
            Templates = userDir == null ? null : new TemplateLibrary(Path.Combine(userDir, "templates")),
            Furniture = userDir == null ? null : new FurnitureLibrary(Path.Combine(userDir, "furniture")),
        };
        Sharing = new Sharing(this);
        // The Parts editor window's part documents (docs/plan-parts-editor-window.md §2.1): sessions of their own beside the project's,
        // their journals in the user folder's recovery/parts (apart from the projects', so the start screen never offers one as a project).
        PartDocs = new PartDocuments(session, PackageFiles.Create, userDir == null ? null : new FileJournalStore(Path.Combine(userDir, "recovery", "parts")))
        {
            Made = d => d.Session.DeliveryWaiting += () => _ = PartDeliveries(d),
        };
        PartDocs.ProjectChanged = TellPartWindowsProject;
        // Python in Lapin (docs/plan-python-scripting.md): where the edition has the scripting module.
        Scripts = new ScriptHost(session.Product.Modules.Contains("scripting"), userDir, o => TellLocal("script.output", o));
        // A notebook cell run again (docs/plan-python-notebook-2.md §1.3): what it made that was changed since, asked of the model in the queue of calls.
        Scripts.OutputsConflicts = async outputs =>
        {
            await _gate.WaitAsync();
            try
            {
                var spec = ScriptOutputs.Parse(outputs);
                return ScriptOutputs.Edited(_session.Model, spec.Source, spec.Cells.Where(c => !c.Append).Select(c => c.Id), _session.Catalog);
            }
            finally { _gate.Release(); }
        };
        // External programs' measures and watches, the selection told with what it is (docs/plan-external-geometry.md, L2–L3).
        Live = new LiveLinks(session);
        // Web apps on other sites (docs/plan-web-connect.md): the sites the user let in for good, in the user's folder.
        Web = new WebConnect(this, new ConnectedSites(userDir));
        session.History.AuthorName = id => Participant(id)?.Name;
        // A module's background result (docs/overrides.md) waits for the calls' queue like a call, then goes out as a diff.
        session.DeliveryWaiting += () => _ = Deliveries();
        // The render links' files after a save (docs/plan-render-bridge.md R2): their scenes built between calls, after the save's
        // reply, then written on another thread; each change of a link's state told to this computer's interfaces.
        if (_dispatcher.RenderLinks is { } render)
        {
            render.Between = work => _ = Task.Run(async () =>
            {
                await _gate.WaitAsync();
                try { work(); }
                catch (Exception ex) { Console.Error.WriteLine($"[engine] render link: {ex}"); }
                finally { _gate.Release(); }
            });
            render.Told = state => _ = TellLocal("render.linkState", state);
        }
    }

    /// <summary>
    /// The deliveries waiting, applied between calls (the session is single-threaded): each diff to every client, as a
    /// command's goes, and what became of each to the computer's own interfaces (an event, "delivery").
    /// </summary>
    public async Task Deliveries()
    {
        await _gate.WaitAsync();
        try
        {
            foreach (var o in _session.TakeDeliveries())
            {
                if (o.Diff != null) { Broadcast(o.Diff); AfterChange(o.Diff, null, byScript: false); }
                if (o.Status == "failed") Console.Error.WriteLine($"[engine] Delivery „{o.Label}” failed: {o.Error}");
                await TellLocal("delivery", new JsonObject { ["label"] = o.Label, ["status"] = o.Status, ["error"] = o.Error });
            }
        }
        catch (Exception ex) { Console.Error.WriteLine($"[engine] {ex}"); }
        finally { _gate.Release(); }
    }

    public Session Session => _session;
    public Sharing Sharing { get; }
    public ScriptHost Scripts { get; }
    public LiveLinks Live { get; }
    public WebConnect Web { get; }

    /// <summary>
    /// One connected interface: who it is, and how a frame reaches it. What the hub sends it waits in its own queue,
    /// sent in order by its own loop (<see cref="Post"/>), so a client that stops reading holds up only itself; one
    /// that falls too far behind is dropped (<see cref="Drop"/>), its frames with it.
    /// </summary>
    public abstract class Client
    {
        /// <summary>The most frames, and bytes, a client may have waiting before it is dropped.</summary>
        public const int MaxFrames = 4096;
        public const long MaxBytes = 1L << 30;

        readonly Channel<Func<Task>> _out = Channel.CreateUnbounded<Func<Task>>(new UnboundedChannelOptions { SingleReader = true });
        long _waitingBytes;
        int _waitingFrames;
        int _dropped;
        Task? _pump;

        public Caller Caller { get; set; } = Caller.Local;

        /// <summary>
        /// The app's own window (decision 4800): a connection that came with the window token (<see cref="WindowToken"/>) the shell
        /// that started this engine handed its windows. Only it may give consent: trust a script, install or turn on an extension,
        /// let a site or guests in (<see cref="ConsentMethods"/>). A program on this computer (an AI agent, the Script panel's Python,
        /// the MCP bridge) is never one.
        /// </summary>
        public bool Window { get; set; }

        object? _stepKey;

        /// <summary>
        /// Whose an open step is when this client opens it or edits in it (<see cref="Session.Connection"/>): the client
        /// itself, or the Script panel's Python (<see cref="ScriptHost.KernelKey"/>) for every connection its process
        /// opened and joined with its token (<c>script.join</c>).
        /// </summary>
        public object StepKey { get => _stepKey ?? this; set => _stepKey = value; }
        /// <summary>
        /// The part document this connection is bound to (<c>session.bind</c>, docs/plan-parts-editor-window.md §2.1): its calls go there
        /// and it gets only that document's diffs. Null: the project's, as every connection was.
        /// </summary>
        public string? Document { get; set; }

        /// <summary>The participant it shows (null: a local window that has not said who it is, a detached view).</summary>
        public Participant? Participant { get; set; }
        /// <summary>A connection from a page of another site (docs/plan-web-connect.md): what the user let it do. Null: this computer's own.</summary>
        public WebAccess? Web { get; internal set; }

        /// <summary>The connection ended by the engine, saying why (a revoked site); a client without one is let go.</summary>
        public virtual Task Close(WebSocketCloseStatus status, string reason) { Drop(); return Task.CompletedTask; }
        public abstract Task SendBinary(byte[] frame);
        public abstract Task SendText(string text);

        /// <summary>The client fell behind: its connection is ended, and its own loop removes it.</summary>
        protected abstract void Drop();

        /// <summary>Whether it was dropped for falling behind.</summary>
        public bool Dropped => Volatile.Read(ref _dropped) != 0;

        /// <summary>A frame sent after those posted before it, without waiting for the peer to take it.</summary>
        public void Post(byte[] frame) => Post(() => SendBinary(frame), frame.Length);
        public void Post(string text) => Post(() => SendText(text), text.Length);

        void Post(Func<Task> send, long size)
        {
            if (Dropped) return;
            if (Interlocked.Increment(ref _waitingFrames) > MaxFrames || Interlocked.Add(ref _waitingBytes, size) > MaxBytes)
            {
                if (Interlocked.Exchange(ref _dropped, 1) == 0)
                {
                    Console.Error.WriteLine("[engine] A client fell behind and was let go.");
                    _out.Writer.TryComplete();
                    Drop();
                }
                return;
            }
            _out.Writer.TryWrite(async () =>
            {
                try { await Safe(send()); }
                finally { Interlocked.Decrement(ref _waitingFrames); Interlocked.Add(ref _waitingBytes, -size); }
            });
            if (_pump == null) lock (_out) _pump ??= Task.Run(Pump);
        }

        async Task Pump()
        {
            await foreach (var send in _out.Reader.ReadAllAsync()) await send();
        }

        /// <summary>The client gone: nothing more is posted to it; what is queued still goes, as far as it can.</summary>
        public void Complete() => _out.Writer.TryComplete();

        /// <summary>What is queued, sent (tests; a client that ends).</summary>
        public Task Flushed()
        {
            var done = new TaskCompletionSource();
            if (!_out.Writer.TryWrite(() => { done.TrySetResult(); return Task.CompletedTask; })) return Task.CompletedTask;
            if (_pump == null) lock (_out) _pump ??= Task.Run(Pump);
            return done.Task;
        }
    }

    /// <summary>A local interface on its WebSocket, one frame at a time (a reply and another client's broadcast may be due together).</summary>
    public sealed class SocketClient(WebSocket socket) : Client
    {
        readonly SemaphoreSlim _sending = new(1, 1);
        public override Task SendBinary(byte[] frame) => Send(frame, WebSocketMessageType.Binary);
        public override Task SendText(string text) => Send(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text);
        protected override void Drop() => socket.Abort();

        /// <summary>The close frame sent (after what is being sent), then the socket let go, whether or not the peer answers.</summary>
        public override async Task Close(WebSocketCloseStatus status, string reason)
        {
            await CloseOutput(status, reason);
            socket.Abort();
        }

        /// <summary>The close frame sent with its status, waiting at most a second for a send under way.</summary>
        public async Task CloseOutput(WebSocketCloseStatus status, string reason)
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
            try
            {
                await _sending.WaitAsync(cts.Token);
                try { if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived) await socket.CloseOutputAsync(status, reason, cts.Token); }
                finally { _sending.Release(); }
            }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException or IOException) { }
        }

        async Task Send(byte[] bytes, WebSocketMessageType type)
        {
            await _sending.WaitAsync();
            try
            {
                // In pieces of a megabyte, one message (decision 1206): the socket rents a buffer of each piece's size from the shared
                // pool, which keeps it; a tower's 128 MB frame sent whole left a 128 MB array behind for good.
                for (var at = 0; socket.State == WebSocketState.Open;)
                {
                    var n = Math.Min(SendPiece, bytes.Length - at);
                    await socket.SendAsync(new ArraySegment<byte>(bytes, at, n), type, at + n >= bytes.Length, CancellationToken.None);
                    at += n;
                    if (at >= bytes.Length) break;
                }
            }
            finally { _sending.Release(); }
        }
    }

    /// <summary>The largest piece of a message sent at once (bytes).</summary>
    public const int SendPiece = 1 << 20;

    /// <summary>Whether a page of this origin is the app's own (a page on this computer's loopback, the desktop shell's): compared exactly, never by prefix.</summary>
    public static bool AllowedOrigin(string origin) => WebOrigins.Own(origin);

    /// <summary>Whether a request's Host names this computer's loopback (what /health answers to).</summary>
    public static bool LoopbackHost(string host) => host is "127.0.0.1" or "localhost" or "[::1]" or "::1";

    /// <summary>
    /// Whether a request's Host header is this engine's: a loopback name and the port it listens on. A page whose own name
    /// was pointed at 127.0.0.1 (DNS rebinding) sends its name, and is refused.
    /// </summary>
    public static bool AllowedHost(string host, int? port, int listening) => LoopbackHost(host) && port == listening;

    /// <summary>Who opens a connection, by its Origin header: this computer's own (no Origin: a program; or the app's page), a site that may ask to connect, or refused.</summary>
    public enum OriginKind { Own, Site, Refused }

    /// <summary>What a connection with this Origin header is (<see cref="OriginKind"/>); a site's origin as compared, in <paramref name="site"/>.</summary>
    public static OriginKind Classify(string? origin, out string? site)
    {
        site = null;
        if (string.IsNullOrEmpty(origin) || WebOrigins.Own(origin)) return OriginKind.Own;
        if (WebOrigins.Normalize(origin) is { } o && WebOrigins.Pairable(o)) { site = o; return OriginKind.Site; }
        return OriginKind.Refused;
    }

    /// <summary>
    /// The largest message the engine reads from a connection (docs/plan-web-connect.md): the app's own windows, a site the
    /// user let in (its models up to 100 MB), a site not let in yet (it may only say hello and ask). Over it: closed with 1009.
    /// </summary>
    public const long MaxOwnMessage = 512L << 20;
    public const long MaxSiteMessage = 100L << 20;
    public const long MaxUnpairedMessage = 64L << 10;

    /// <summary>The largest message <paramref name="c"/> may send now.</summary>
    public static long MaxMessage(Client c) => c.Web is null ? MaxOwnMessage : c.Web.Paired ? MaxSiteMessage : MaxUnpairedMessage;

    /// <summary>The port the engine listens on (0 before it does).</summary>
    public int Port { get; set; }

    /// <summary>The modules' folder the host was started with (the app's resources hold OIDN beside it: Denoiser.Find).</summary>
    public string? ModulesDir { get; set; }

    /// <summary>The installed extension modules (docs/plan-extension-modules.md): the desktop host's, from its user folder; null without one.</summary>
    public ExtensionInstaller? Extensions { get; init; }

    /// <summary>
    /// The window token (decision 4800): a secret of this run, told on the ready line (<c>LAPIN_HOST_READY {"port":…,"window":…}</c>) to
    /// the shell that started the engine and by it to its windows only, in the engine's address (<c>/ws?window=…</c>). Programs that
    /// find Lapin by its port or /health never get it. <c>LAPIN_WINDOW_TOKEN</c> names it for a development run (pnpm dev, the guide).
    /// </summary>
    public string WindowToken { get; set; } = NewWindowToken();

    /// <summary>A new window token: 32 random bytes, lowercase hex.</summary>
    public static string NewWindowToken() => Convert.ToHexStringLower(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>Whether <paramref name="token"/> is this run's window token (compared in constant time).</summary>
    public bool IsWindowToken(string? token)
    {
        var t = WindowToken;
        if (string.IsNullOrEmpty(t) || string.IsNullOrEmpty(token) || token.Length != t.Length) return false;
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(t), Encoding.ASCII.GetBytes(token));
    }

    /// <summary>
    /// The host's own calls that give consent (decision 4800, after Rust3D's "agents cannot give that consent"): only the person at the
    /// window gives them. Trusting a project script's code, a script's question answered, an extension installed or turned on, a site let
    /// in, a share started or a guest's role changed. Taking consent back (untrust, uninstall, disable, revoke, stop sharing, kick) and
    /// reading are not here: anyone on this computer may do them.
    /// </summary>
    public static readonly string[] ConsentMethods =
    [
        "script.trust", "script.answer",
        "extensions.install", "extensions.installLocal", "extensions.enable",
        "pair.answer", "sites.set",
        "share.start", "share.setRole",
    ];

    /// <summary>What a program that is not the window is told when it asks for one of <see cref="ConsentMethods"/>.</summary>
    public const string WindowOnly = "Only the person at the Lapin window can trust scripts, install extensions or let others in.";

    /// <summary>
    /// Who this is, for a program looking for Lapin on this computer (docs/python.md, How a program finds Lapin): the
    /// <c>engine.hello</c> call's answer and /health's. <c>engine</c> is always "lapin", so another program listening on
    /// 14913 is never taken for one. Read without the calls' queue: the project's path is a reference read at once.
    /// </summary>
    public JsonObject Hello() => new()
    {
        ["engine"] = "lapin", ["ok"] = true, ["product"] = _session.Product.Id, ["productName"] = _session.Product.Name,
        ["version"] = Session.AppVersion, ["pid"] = Environment.ProcessId, ["port"] = Port,
        ["project"] = _session.Path, ["modules"] = new JsonArray(_session.Product.Modules.Select(m => (JsonNode?)JsonValue.Create(m)).ToArray()),
    };

    /// <param name="site">The origin of a page of another site (<see cref="Classify"/>): the connection is let in, but paired with nothing until the user lets it (docs/plan-web-connect.md). Null: this computer's own.</param>
    /// <param name="window">Whether the connection came with the window token (<see cref="IsWindowToken"/>): the app's own window.</param>
    public async Task Serve(WebSocket ws, CancellationToken ct, string? site = null, bool window = false)
    {
        var client = new SocketClient(ws) { Window = window && site == null };
        if (site == null) Add(client);
        else
        {
            client.Web = new WebAccess(site);
            client.Caller = WebConnect.Unpaired;
            Web.Track(client);
        }
        try
        {
            var buffer = new byte[1 << 16];
            while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult r;
                var limit = MaxMessage(client);
                do
                {
                    r = await ws.ReceiveAsync(buffer, ct);
                    if (r.MessageType == WebSocketMessageType.Close) return;
                    // Never read past the limit: the connection is closed with 1009 and the engine goes on.
                    if (ms.Length + r.Count > limit)
                    {
                        Console.Error.WriteLine($"[engine] A message over {limit >> 20} MB (from {client.Web?.Origin ?? "this computer"}) was refused; the connection was closed.");
                        await client.CloseOutput(WebSocketCloseStatus.MessageTooBig, $"A message may be {limit} bytes at most.");
                        return;
                    }
                    ms.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);

                // One call that fails past its own answer never drops the connection (audit 15.11.2026, P20): logged, and the next call is read.
                byte[]? reply;
                try { reply = await Handle(Encoding.UTF8.GetString(ms.ToArray()), client); }
                catch (Exception ex) when (ex is not OperationCanceledException and not WebSocketException)
                {
                    Console.Error.WriteLine($"[engine] {ex}");
                    reply = null;
                }
                if (reply is { } frame) client.Post(frame);
            }
        }
        catch (OperationCanceledException) { }
        catch (WebSocketException) { }
        finally
        {
            await Remove(client);
        }
    }

    public void Add(Client c) { lock (_clients) _clients.Add(c); }

    /// <summary>A site's connection let in: among the clients that get the diffs and presence (once).</summary>
    internal void Admit(Client c) { lock (_clients) if (!_clients.Contains(c)) _clients.Add(c); }

    /// <summary>A connection ended by the engine (a revoked site): out of the clients at once, then closed with why.</summary>
    internal async Task Disconnect(Client c, WebSocketCloseStatus status, string reason)
    {
        bool had;
        lock (_clients) had = _clients.Remove(c);
        if (had && c.Participant != null) await BroadcastPresence();
        await c.Close(status, reason);
    }

    public async Task Remove(Client c)
    {
        bool had;
        lock (_clients) had = _clients.Remove(c);
        c.Complete();
        // A site's connection: off the list, out of the request it waits on.
        if (c.Web != null) await Web.Forget(c);
        // The questions it asked (lapin.ui.ask) taken away: the windows close their dialogs.
        Scripts.Forget(c);
        // Its measures and watches with it.
        Live.Forget(c);
        if (had && c.Participant != null) await BroadcastPresence();
        // A script's connection lost (its Python killed, stopped, crashed) with its step open: the step taken back, every window told.
        // A script's Python with several connections (one it opened itself) keeps its step until the last of them goes.
        var key = c.StepKey;
        // A script's step open in a part document: taken back there, its window told.
        foreach (var d in PartDocs.Open.ToList())
            if (d.Session.OwnsStep(key) && !Clients().Any(o => ReferenceEquals(o.StepKey, key)))
            {
                await _gate.WaitAsync();
                try { if (d.Session.RollbackFor(key) is { } back) BroadcastPart(d, back); }
                finally { _gate.Release(); }
            }
        if (_session.OwnsStep(key) && !Clients().Any(o => ReferenceEquals(o.StepKey, key)))
        {
            await _gate.WaitAsync();
            // A script's step taken back is a script's change: it sets off no project script (AfterChange).
            try { if (_session.RollbackFor(key) is { } back) { Broadcast(back); AfterChange(back, null, byScript: true); } }
            finally { _gate.Release(); }
            if (_session.DeliveriesWaiting) _ = Deliveries();
        }
    }

    Client[] Clients() { lock (_clients) return [.. _clients]; }

    /// <summary>A send that may fail because its peer is gone (its own loop ends it): the others still get theirs.</summary>
    internal static async Task Safe(Task send)
    {
        try { await send; }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or InvalidOperationException or OperationCanceledException) { }
    }

    /// <summary>The engine's memory given back once it rests (decision 1206); null: never (a test's hub, the browser's engine).</summary>
    public IdleTrim? Idle { get; set; }

    static readonly bool TimingsOn = Environment.GetEnvironmentVariable("LAPIN_CALL_TIMES") == "1";

    /// <summary>LAPIN_CALL_TIMES=1: each call's time in the engine (inside the queue), on stderr, for scripts/perf-long-session.mjs.</summary>
    static void Timing(string text, double ms)
    {
        string key = "?";
        try
        {
            if (System.Text.Json.Nodes.JsonNode.Parse(text) is System.Text.Json.Nodes.JsonObject o)
            {
                var m = (string?)o["method"] ?? "?";
                var p = o["params"] as System.Text.Json.Nodes.JsonObject;
                key = m == "doc.query" ? $"q:{(string?)p?["name"]}" : m == "doc.execute" ? $"x:{(string?)p?["command"]}" : m;
            }
        }
        catch (System.Text.Json.JsonException) { }
        Console.Error.WriteLine($"[timing] {key} {ms:0.0}");
    }

    /// <summary>A diff to every client, queued for each (<see cref="Client.Post"/>): no client's pace holds up the next call.</summary>
    void Broadcast(Diff diff)
    {
        // Each author's own undo and redo in their frame; one frame per author.
        foreach (var part in _dispatcher.Parts(diff))
        {
            var frames = new Dictionary<string, byte[]?>();
            foreach (var c in Clients())
            {
                // A part window (bound to a part document) never gets the project's diffs.
                if (c.Document != null) continue;
                var author = c.Caller.Author;
                if (!frames.TryGetValue(author, out var frame)) frames[author] = frame = _dispatcher.TryDiffFrame(part, author);
                if (frame != null) c.Post(frame);
            }
        }
    }

    /// <summary>One call from a local interface: its reply as a frame (null when it asks none). The diff it caused has been broadcast before.</summary>
    public Task<byte[]?> Handle(string text) => Handle(text, null);

    /// <summary>
    /// One call from <paramref name="client"/>: the session's own (share.*,
    /// presence.*) here, the rest through the dispatcher, as the client's
    /// caller. Null: nothing to answer (presence is fire and forget).
    /// </summary>
    public async Task<byte[]?> Handle(string text, Client? client)
    {
        Idle?.Touch();
        var caller = client?.Caller ?? Caller.Local;
        // The connection is who a script's open step belongs to (Session.Step.cs): the client, or the Python it is one of.
        if (client != null) caller = caller with { Connection = client.StepKey };
        // A site not let in yet (docs/plan-web-connect.md) may say hello and ask, nothing else (its messages are small: parsed here).
        if (client?.Web is { Paired: false } && Unpaired(text) is { } refused) return refused;
        if (Own(text) is { } own) return await HandleOwn(own, client, caller);
        // A call to a part document (its connection bound to one, or the call naming one): that document's dispatcher answers it.
        if (DocumentOf(text, client) is { } document) return await HandlePart(text, client, caller, document);
        // A call running is work however long it takes (an import): no trim until it ends, the rest counted from its end.
        using var working = Idle?.Begin();
        await _gate.WaitAsync();
        try
        {
            // A long call's progress (an import's stages) goes to the local interface that asked, as text events, while the call runs;
            // a batch's (a script's thousands of bars, decision 3402) to this computer's other windows too, marked as another's, so
            // the window shows what the script is doing.
            _dispatcher.Progress = client is SocketClient asking ? o => { asking.Post(new JsonObject { ["event"] = "progress", ["data"] = o }.ToJsonString()); ToOthers(asking, o); } : null;
            // And while it runs, a sign of life every few seconds (decision 3402): a script that waits for its answer can tell a long
            // call from an engine that stopped answering.
            using var alive = client is SocketClient waiting ? Heartbeat(waiting) : null;
            // Awaited inside the gate: a remote call (a push, a pull) holds the queue while it waits for the server, so nothing
            // changes the session under it; every other call ends at once.
            var clock = TimingsOn ? System.Diagnostics.Stopwatch.StartNew() : null;
            var (reply, diff) = await _dispatcher.HandleAsync(text, caller);
            if (clock != null) Timing(text, clock.Elapsed.TotalMilliseconds);
            _dispatcher.Progress = null;
            // A big snapshot's first parts, to the one who asked, before the reply that carries its last.
            foreach (var frame in _dispatcher.TakeCallerFrames()) client?.Post(frame);
            if (diff != null)
            {
                Broadcast(diff);
                AfterChange(diff, client, byScript: client != null && ReferenceEquals(client.StepKey, Scripts.KernelKey));
            }
            return reply;
        }
        finally
        {
            _gate.Release();
            // What waited for a script's step to end (a module's background result) goes now.
            if (!_session.StepOpen && _session.DeliveriesWaiting) _ = Deliveries();
        }
    }

    /// <summary>How often a call that runs tells its caller it still runs (the <c>heartbeat</c> event, decision 3402).</summary>
    public static TimeSpan HeartbeatEvery { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>A timer that posts <c>{"event": "heartbeat", "data": {"seconds": n}}</c> to <paramref name="c"/> until disposed.</summary>
    static Timer Heartbeat(Client c)
    {
        var started = Environment.TickCount64;
        return new Timer(_ => c.Post(new JsonObject { ["event"] = "heartbeat", ["data"] = new JsonObject { ["seconds"] = (Environment.TickCount64 - started) / 1000 } }.ToJsonString()),
            null, HeartbeatEvery, HeartbeatEvery);
    }

    /// <summary>A batch's progress to this computer's other windows (not a site's, not a guest's), marked <c>others</c>.</summary>
    void ToOthers(Client asking, JsonObject o)
    {
        if ((string?)o["stage"] != CoreModule.BatchStage) return;
        string? text = null;
        foreach (var c in Clients())
            if (!ReferenceEquals(c, asking) && c is SocketClient && c.Web == null && !c.Caller.Remote)
                c.Post(text ??= new JsonObject { ["event"] = "progress", ["data"] = new JsonObject { ["stage"] = o["stage"]?.DeepClone(), ["done"] = o["done"]?.DeepClone(), ["total"] = o["total"]?.DeepClone(), ["others"] = true } }.ToJsonString());
    }

    /// <summary>The refusal of a call a site not let in may not make (null: it may: hello, or asking to connect).</summary>
    static byte[]? Unpaired(string text)
    {
        JsonNode? id = null;
        try
        {
            if (JsonNode.Parse(text) is JsonObject o)
            {
                id = o["id"]?.DeepClone();
                if (o["method"] is JsonValue mv && mv.TryGetValue<string>(out var m) && WebConnect.UnpairedMethods.Contains(m)) return null;
            }
        }
        catch (System.Text.Json.JsonException) { }
        return BinaryFrame.Encode(new Reply(id, null, "This site is not connected to Lapin: ask the user with pair.request first."));
    }

    /// <summary>The families of the host's own calls, answered at once, past the queue of calls (a cancel stops the one running).</summary>
    static readonly string[] OwnPrefixes = ["share.", "presence.", "cancel.", "extensions.", "script.", "measure.", "pair.", "sites.", "support.report", "support.messages", "render.", "part.", "session.bind"];

    /// <summary>A share.*, presence.*, cancel.*, extensions.*, script.*, measure.*, pair.*, sites.*, support.report, support.messages or engine.hello call, parsed; null for any other.</summary>
    static JsonObject? Own(string text)
    {
        // Cheap test first: every other call goes on untouched.
        if (!OwnPrefixes.Any(x => text.Contains("\"" + x, StringComparison.Ordinal)) && !text.Contains("\"engine.hello\"", StringComparison.Ordinal)) return null;
        try
        {
            // A method that is not a string is not one of these: the dispatcher answers it.
            return JsonNode.Parse(text) is JsonObject o && o["method"] is JsonValue mv && mv.TryGetValue<string>(out var m)
                && (OwnPrefixes.Any(x => m.StartsWith(x, StringComparison.Ordinal)) || m == "engine.hello") ? o : null;
        }
        catch (System.Text.Json.JsonException) { return null; }
    }

    async Task<byte[]?> HandleOwn(JsonObject msg, Client? client, Caller caller)
    {
        var id = msg["id"]?.DeepClone();
        var method = (string)msg["method"]!;
        var p = msg["params"] as JsonObject ?? [];
        try
        {
            // A site (docs/plan-web-connect.md) reaches none of the host's own calls but hello, asking, and its presence: never
            // scripts, extensions, sharing, measures, the list of sites, nor anything of this computer's.
            if (client?.Web != null && !WebConnect.PairedOwnMethods.Contains(method)) throw new CommandException("A site cannot do that.");
            // Consent is the window's (decision 4800): a guest is told it is the host's, any other connection of this computer that it is
            // the window's. No client: a call of the engine's own (in process).
            if (client != null && !client.Window && ConsentMethods.Contains(method))
                throw new CommandException(caller.Remote ? "Only the host can do that." : WindowOnly);
            object? result;
            switch (method)
            {
                // Who this is (docs/python.md, How a program finds Lapin): answered at once, past the queue of calls, so a
                // program looking for Lapin is not held up by a long call. This computer's own clients only (the project's path);
                // a site gets the redacted answer.
                case "engine.hello":
                    if (client?.Web is { } site) { result = Web.Hello(site); break; }
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = Hello();
                    break;
                // A site asks the user to connect: answered now (the list has it, or it was refused a moment ago) or when the user answers.
                case "pair.request":
                    if (client == null) throw new CommandException("A site asks over its connection.");
                    var granted = await Web.Request(client, id, p);
                    if (granted == null) return null;
                    result = granted;
                    break;
                // The user's answer, and the list of sites (Preferences): this computer's own windows only.
                case "pair.answer" or "sites.list" or "sites.set" or "sites.revoke":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = method switch
                    {
                        "pair.answer" => await Web.Answer(p),
                        "sites.list" => Web.List(),
                        "sites.set" => await Web.Set(p),
                        _ => await Web.Revoke(p),
                    };
                    break;
                // The Parts editor window's part documents (docs/plan-parts-editor-window.md §2.1): this computer's own, never a guest's
                // (a guest edits a part in their own Lapin and loads it with doc.execute studio.loadPart).
                case "session.bind" or "part.open" or "part.list" or "part.save" or "part.load" or "part.loadPreview" or "part.close" or "part.recoverable" or "part.discardRecovery":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = await PartCall(method, p, client);
                    break;
                case "presence.update":
                    if (client?.Participant is { } me) { me.Presence = (JsonObject)p.DeepClone(); await BroadcastPresence(); }
                    return null;
                case "presence.hello":
                    // The window says who works at this computer: it shows as the host among the participants.
                    if (client != null && !caller.Remote)
                    {
                        client.Participant = Sharing.Host;
                        if ((string?)p["name"] is { Length: > 0 } name) Sharing.Host.Name = name.Trim();
                        await BroadcastPresence();
                    }
                    return null;
                case "cancel.long":
                    // The long call running (an IFC file being optimised, an SDNF import) stopped: this computer's own interface only.
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    _dispatcher.CancelLong();
                    result = new JsonObject { ["cancelled"] = true };
                    break;
                // Lapin Extensions (docs/plan-extensions.md): the catalogue and its packages read for this computer's interface, past the
                // queue of calls (a download holds up no edit); the interface checks each package's SHA-256. Never a guest's.
                case "extensions.fetch":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = new JsonObject { ["data"] = Convert.ToBase64String(await ExtensionFetch.Fetch((string?)p["url"] ?? "")) };
                    break;
                // Stage 2a: a paid extension's licence key POSTed to the store (checked, or its package given); the answer as it
                // came, its status with it. The key is in the call's body only, never logged. Never a guest's.
                case "extensions.post":
                {
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    var (status, type, body) = await ExtensionFetch.Post((string?)p["url"] ?? "", (string?)p["body"] ?? "{}");
                    result = new JsonObject { ["status"] = status, ["type"] = type, ["data"] = Convert.ToBase64String(body) };
                    break;
                }
                // A report and its replies (Help → Report an issue, Messages): posted to the Lapin server past the queue of calls and
                // outside the gate (audit 22.11.2026: a slow server held every window up to 30 s). Never a guest's.
                case "support.report":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = await Support.Report(p, Session.AppVersion);
                    break;
                case "support.messages":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = await Support.Messages(p);
                    break;
                // The path tracer's denoiser (docs/plan-render.md, S4): Intel Open Image Denoise beside the engine, where there is one.
                // Past the queue of calls (a 4K picture takes seconds; no edit waits for it). This computer's own interface only.
                case "render.denoiser":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = new JsonObject { ["oidn"] = Denoiser.Find(ModulesDir) != null };
                    break;
                case "render.denoise":
                {
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    var dir = Denoiser.Find(ModulesDir) ?? throw new CommandException("Open Image Denoise is not beside this engine (node scripts/fetch-oidn.mjs).");
                    result = await Task.Run(() => Denoiser.Run(dir, p));
                    break;
                }
                // Extension modules (docs/plan-extension-modules.md §1.2, §4.3): installed, removed, turned on and off for the next start,
                // and listed with what this start loaded; the catalogue's revocation list verified and kept (extensions.revoked). The host's
                // own, never a guest's; the desktop's only (the browser engine has none). installLocal and inspectLocal (decision 3512,
                // docs/plan-extension-sideload.md E1): a .lapinext or .zip file, or a folder, on this computer, installed by the user's own act.
                // pythonSources and reveal (decision 3580): an installed extension's Python tools for My tools, and its folder for the shell to show.
                case "extensions.pythonSources" or "extensions.reveal" or "extensions.installLocal" or "extensions.inspectLocal" or "extensions.install" or "extensions.inspect" or "extensions.uninstall" or "extensions.enable" or "extensions.disable" or "extensions.modules" or "extensions.revoked":
                {
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    var installer = Extensions ?? throw new CommandException("Extension modules are installed in the desktop app only.");
                    try
                    {
                        result = method switch
                        {
                            "extensions.install" => await Task.Run(() => installer.Install(p)),
                            "extensions.inspect" => await Task.Run(() => installer.Inspect(p)),
                            "extensions.installLocal" => await Task.Run(() => installer.InstallLocal(p)),
                            "extensions.inspectLocal" => await Task.Run(() => installer.InspectLocal(p)),
                            "extensions.pythonSources" => await Task.Run(() => installer.PythonSources(p)),
                            "extensions.reveal" => installer.Reveal(p),
                            "extensions.uninstall" => installer.Uninstall(p),
                            "extensions.enable" => installer.Enable(p),
                            "extensions.disable" => installer.Disable(p),
                            "extensions.revoked" => await Task.Run(() => installer.Revocations(p)),
                            _ => installer.Modules(p),
                        };
                    }
                    catch (ExtensionException e) { throw new CommandException(e.Message); }
                    catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new CommandException($"The extension could not be written: {e.Message}"); }
                    break;
                }
                case "extensions.source":
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = new JsonObject { ["index"] = ExtensionFetch.IndexFromEnvironment };
                    break;
                // Python (docs/plan-python-scripting.md, stage 2): the host's own, past the queue of calls (a Stop must reach a script
                // whose commands hold the queue); what the script does comes back through its own connection as ordinary calls.
                // Stage 3: a connection of the Script panel's own Python (lapinbim.Lapin() in a script) shows its kernel's token and joins its
                // run's step; any other token, or none, is refused and the connection stays its own (refused while a step is open, as ever).
                case "script.join":
                    if (caller.Remote || client == null) throw new CommandException("Only the host can do that.");
                    if (!Scripts.IsKernel((string?)p["token"])) throw new CommandException(ScriptHost.NotKernel);
                    client.StepKey = Scripts.KernelKey;
                    result = new JsonObject { ["joined"] = true };
                    break;
                // Stage 4: lapin.ui.ask. The question goes to this computer's windows; the asking connection is answered when one of them
                // answers, its other calls going on meanwhile (a Stop's rollback comes through it). Never a guest's, neither the asking nor the answer.
                case "script.ask":
                {
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    if (client == null) throw new CommandException("A question is asked over a connection.");
                    var answer = Scripts.Ask(p, client, ReferenceEquals(client.StepKey, Scripts.KernelKey));
                    if (id != null) _ = ReplyWhenAnswered(client, id, answer);
                    return null;
                }
                // External programs (docs/plan-external-geometry.md, L2–L3): measures and watches of the connection's own, a project
                // script's watch kept in the project (scripting.watch, one undo step). Never a guest's.
                case "measure.define" or "measure.get" or "measure.remove" or "measure.list" or "script.watch" or "script.unwatch":
                {
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    if (client == null) throw new CommandException("Measures and watches are a connection's.");
                    if (method is "script.watch" or "script.unwatch" && p["script"] is JsonValue sv && sv.TryGetValue<string>(out var script))
                    {
                        // A project script's watch is the project's: the command, one undo step, answered as this call.
                        var args = new JsonObject { ["name"] = script };
                        if (_session.Model.Get(script) is { Class: LiveLinks.ScriptClass }) args = new JsonObject { ["id"] = script };
                        if (method == "script.watch") { args["ids"] = p["ids"]?.DeepClone(); args["measures"] = p["measures"]?.DeepClone(); }
                        var call = new JsonObject { ["id"] = id?.DeepClone(), ["method"] = "doc.execute", ["params"] = new JsonObject { ["command"] = "scripting.watch", ["args"] = args } };
                        return await Handle(call.ToJsonString(), client);
                    }
                    await _gate.WaitAsync();
                    try
                    {
                        result = method switch
                        {
                            "measure.define" => Live.Define(client, p),
                            "measure.get" => Live.Get(client, (string?)p["name"]),
                            "measure.remove" => Live.Remove(client, (string?)p["name"]),
                            "measure.list" => Live.List(client),
                            "script.watch" => Live.AddWatch(client, p),
                            _ => Live.Unwatch(client, (string?)p["watch"]),
                        };
                    }
                    finally { _gate.Release(); }
                    break;
                }
                case var _ when method.StartsWith("script.", StringComparison.Ordinal):
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = await Scripts.Handle(method, p);
                    // The window's selection, told to every program on this computer with what it is (L2).
                    if (method == "script.selected") _ = TellSelection();
                    // With details: what each selected element is, as the selection event tells it.
                    if (method == "script.selection" && p["details"] is JsonValue dv && dv.TryGetValue<bool>(out var details) && details)
                    {
                        await _gate.WaitAsync();
                        try { result = Live.Selection(Scripts.Selection); }
                        finally { _gate.Release(); }
                    }
                    break;
                default:
                    if (caller.Remote) throw new CommandException("Only the host can do that.");
                    result = await Sharing.Handle(method, p);
                    break;
            }
            // A call without an id (the window's selection told as it changes) asks no answer.
            return id == null ? null : BinaryFrame.Encode(new Reply(id, result is JsonNode n ? n : result));
        }
        // A refusal the user reads: a script saved on a file it may not write, a bad argument (audit 15.11.2026, P20).
        catch (Exception ex) when (ex is CommandException or ModelException or WebSocketException or InvalidOperationException or HttpRequestException or IOException
                                   or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or FormatException or InvalidDataException)
        {
            return id == null ? null : BinaryFrame.Encode(Reply.Failed(id, ex));
        }
        // Anything else is an engine bug: answered all the same (the window must not lose its connection), and logged.
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Console.Error.WriteLine($"[engine] {ex}");
            return id == null ? null : BinaryFrame.Encode(new Reply(id, null, $"Internal engine error: {ex.Message}"));
        }
    }

    /// <summary>A script's question answered (or cancelled): its reply posted to the connection that asked.</summary>
    static async Task ReplyWhenAnswered(Client client, JsonNode id, Task<JsonObject> answer)
    {
        byte[] frame;
        try { frame = BinaryFrame.Encode(new Reply(id, await answer)); }
        catch (Exception ex) when (ex is CommandException or InvalidOperationException) { frame = BinaryFrame.Encode(Reply.Failed(id, ex)); }
        client.Post(frame);
    }

    // ------------------------------------------------------------ external programs (docs/plan-external-geometry.md, L2–L3)

    /// <summary>How long after the last change a project script watching it is run again (several quick edits run it once).</summary>
    public static TimeSpan RegenerateAfter { get; set; } = TimeSpan.FromMilliseconds(300);
    /// <summary>How long a script run again may take before it is stopped (and what it did taken back).</summary>
    public static TimeSpan RegenerateTimeout { get; set; } = TimeSpan.FromSeconds(60);

    readonly Dictionary<string, CancellationTokenSource> _regenerating = [];

    /// <summary>After a change (under the gate): measures and watches told to their connections, project scripts it hit run again.</summary>
    void AfterChange(Diff diff, Client? author, bool byScript)
    {
        List<LiveLinks.Note> notes;
        List<string> scripts;
        try { (notes, scripts) = Live.Changed(diff, author, byScript); }
        catch (Exception ex) { Console.Error.WriteLine($"[engine] Measures after a change: {ex}"); return; }
        var clients = Clients();
        foreach (var n in notes)
            if (n.Owner is Client c && clients.Contains(c)) c.Post(new JsonObject { ["event"] = n.Event, ["data"] = n.Data }.ToJsonString());
        if (Scripts.Enabled) foreach (var s in scripts) Regenerate(s);
    }

    /// <summary>A project script run again soon (<see cref="RegenerateAfter"/>), a run already waiting for it put off.</summary>
    void Regenerate(string scriptId)
    {
        var cts = new CancellationTokenSource();
        lock (_regenerating)
        {
            if (_regenerating.Remove(scriptId, out var before)) before.Cancel();
            _regenerating[scriptId] = cts;
        }
        _ = RegenerateSoon(scriptId, cts);
    }

    async Task RegenerateSoon(string scriptId, CancellationTokenSource cts)
    {
        try { await Task.Delay(RegenerateAfter, cts.Token); }
        catch (TaskCanceledException) { return; }
        lock (_regenerating) if (_regenerating.TryGetValue(scriptId, out var mine) && mine == cts) _regenerating.Remove(scriptId);
        for (var tries = 0; ; tries++)
        {
            string? code, name;
            await _gate.WaitAsync();
            try
            {
                if (_session.Model.Get(scriptId) is not { Class: LiveLinks.ScriptClass } s) return;
                (code, name) = (s.Str("code") ?? "", s.Name);
            }
            finally { _gate.Release(); }
            var stem = name.EndsWith(".py", StringComparison.OrdinalIgnoreCase) ? name[..^3] : name;
            // Never an untrusted project's code (decision 489, §7): the user runs it once from the Script panel and trusts it.
            if (!Scripts.IsTrusted(ScriptHost.HashOf(code)))
            {
                await ScriptNote("err", $"„{name}” was not run again: it is not trusted on this computer. Run it once from the Script panel and choose Trust.");
                return;
            }
            // A run going on (the user's, or another script's) first: tried again each second, a minute at most.
            if (Scripts.RunningId != null)
            {
                if (tries >= 60) { await ScriptNote("err", $"„{name}” was not run again: another script kept running."); return; }
                await Task.Delay(1000);
                continue;
            }
            try
            {
                var r = await Scripts.Handle("script.run", new JsonObject { ["code"] = code, ["name"] = $"{stem} regenerated" });
                if (r?["run"] is JsonValue rv && rv.TryGetValue<int>(out var run)) _ = StopAfter(run, name);
            }
            catch (CommandException ex) { await ScriptNote("err", $"„{name}” was not run again: {ex.Message}"); }
            return;
        }
    }

    async Task StopAfter(int run, string name)
    {
        await Task.Delay(RegenerateTimeout);
        if (Scripts.RunningId != run) return;
        await ScriptNote("err", $"„{name}” took more than {RegenerateTimeout.TotalSeconds:0} s to run again: it was stopped, and nothing it did is kept.");
        try { await Scripts.Handle("script.stop", []); } catch (CommandException) { }
    }

    /// <summary>A line of Lapin's own in the Script panel's output.</summary>
    Task ScriptNote(string level, string text) => TellLocal("script.output", new JsonObject { ["type"] = "note", ["level"] = level, ["text"] = text });

    /// <summary>The window's selection with what it is, to every connection of this computer (the event <c>selection</c>).</summary>
    async Task TellSelection()
    {
        JsonObject data;
        await _gate.WaitAsync();
        try { data = Live.Selection(Scripts.Selection); }
        catch (Exception ex) { Console.Error.WriteLine($"[engine] The selection: {ex}"); return; }
        finally { _gate.Release(); }
        await TellLocal("selection", data);
    }

    /// <summary>The participants now: the host and each guest connected, with where each is.</summary>
    public JsonObject PresenceJson()
    {
        var seen = new HashSet<Participant>();
        var list = new JsonArray();
        foreach (var c in Clients())
            if (c.Participant is { } p && seen.Add(p)) list.Add(p.ToJson());
        return new JsonObject { ["participants"] = list, ["sharing"] = Sharing.Active };
    }

    public Participant? Participant(string id) =>
        id == History.Me ? Sharing.Host : Clients().Select(c => c.Participant).FirstOrDefault(p => p?.Id == id);

    public Task BroadcastPresence()
    {
        var text = new JsonObject { ["event"] = "presence", ["data"] = PresenceJson() }.ToJsonString();
        foreach (var c in Clients()) c.Post(text);
        return Task.CompletedTask;
    }

    /// <summary>An event to the computer's own interfaces (the sharing's state, for the window's dialog and bar).</summary>
    public Task TellLocal(string name, JsonNode data)
    {
        var text = new JsonObject { ["event"] = name, ["data"] = data }.ToJsonString();
        foreach (var c in Clients().Where(c => !c.Caller.Remote)) c.Post(text);
        return Task.CompletedTask;
    }

    /// <summary>
    /// The help menu's reports and links, sent and opened from this computer. The hub answers support.report and
    /// support.messages itself, outside the gate (<see cref="HandleOwn"/>); these stay for a dispatcher driven on its own.
    /// </summary>
    sealed class SupportDesk : ISupportDesk
    {
        public JsonObject Report(JsonObject p) => Support.Report(p, Session.AppVersion).GetAwaiter().GetResult();
        public JsonObject Messages(JsonObject p) => Support.Messages(p).GetAwaiter().GetResult();
        public void Open(string? link, JsonObject p) => Support.Open(link, p);
    }
}

/// <summary>
/// Someone in a shared session: the host (the computer's own user) or a
/// guest. Their id is the author of their edits; their presence (the view
/// they look at, the cursor, the selection, the camera) is theirs to send.
/// </summary>
public sealed class Participant(string id, string name, string color, string role)
{
    public string Id { get; } = id;
    public string Name { get; set; } = name;
    public string Color { get; } = color;
    public string Role { get; set; } = role;
    /// <summary>What a guest who reconnects shows to be the same person (their undo, their colour).</summary>
    public string Token { get; init; } = "";
    public JsonObject Presence { get; set; } = [];

    public JsonObject ToJson() => new()
    {
        ["id"] = Id, ["name"] = Name, ["color"] = Color, ["role"] = Role, ["host"] = Id == History.Me,
        ["presence"] = Presence.DeepClone(),
    };
}
