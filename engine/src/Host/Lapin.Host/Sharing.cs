using System.Buffers.Binary;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Lapin.Model;
using Lapin.Platform;
using Lapin.Protocol;

namespace Lapin.Host;

/// <summary>
/// The open project shared, as a game's listen server shares its match
/// (docs/plan-multiplayer.md): this engine stays the one that decides, the
/// project stays on this computer, and guests join through a relay with the
/// invitation: a link (the browser) or its code (the desktop's Join session).
/// The relay is Lapin's, the user's own (Preferences → Sharing), or, on this
/// local network, this engine's (<see cref="LanRelay"/>, opened only while
/// shared): the protocol is the same, only its address differs.
/// <para>
/// The relay only pairs and moves frames. Each guest's frames are encrypted
/// end to end (AES-256-GCM) with a key drawn from the invitation's secret,
/// which never reaches the relay, and two fresh salts of the connection, one
/// the guest's and one the host's, so no two connections share a key and a
/// relay that recorded a guest's frames cannot play them to the host again
/// under a new connection; every frame carries its direction and its count,
/// so none can be replayed or turned round within its connection. A guest is an editor or a
/// viewer, limited to what <see cref="EngineDispatcher.AllowedRemote"/> lets
/// through: nothing on this computer's disk. While shared, a project with a
/// file is saved every few minutes.
/// </para>
/// </summary>
public sealed class Sharing(EngineHub hub)
{
    /// <summary>The protocol's version: a guest of another one is refused with a word to update.</summary>
    public const int Protocol = 2;
    public const string DefaultRelay = "wss://lapin.ciuntucbimstudio.ro/relay";
    public const string DefaultJoinPage = "https://lapinbim.com/app/";
    static readonly string[] Colors = ["#d9480f", "#1971c2", "#2f9e44", "#ae3ec9", "#e8590c", "#0c8599", "#c2255c", "#5c940d", "#6741d9", "#f08c00"];

    readonly SemaphoreSlim _relaySending = new(1, 1);
    readonly Dictionary<uint, Guest> _guests = [];
    /// <summary>The participants who joined with this invitation, by token; changed from the relay's loop and from the host's calls, under its own lock.</summary>
    readonly Dictionary<string, Participant> _known = [];
    ClientWebSocket? _relay;
    /// <summary>The relay this engine serves itself while sharing on the local network; null otherwise (no port open).</summary>
    LanRelay? _lan;
    string _mode = "relay";
    CancellationTokenSource? _stop;
    string? _room;
    byte[]? _secret;
    string _relayUrl = DefaultRelay;
    string _role = "editor";
    int _count;

    /// <summary>The computer's own user, as the others see them.</summary>
    public Participant Host { get; } = new(History.Me, Environment.UserName is { Length: > 0 } u ? u : "Host", Colors[0], "owner");

    public bool Active => _relay?.State == WebSocketState.Open;

    public async Task<JsonNode?> Handle(string method, JsonObject p)
    {
        switch (method)
        {
            case "share.start": return await Start(p);
            case "share.stop": await Stop("The host stopped sharing."); return Status();
            case "share.status": return Status();
            case "share.setRole":
            {
                var who = Known((string?)p["id"]);
                who.Role = (string?)p["role"] == "viewer" ? "viewer" : "editor";
                foreach (var g in Guests().Where(g => g.Participant == who)) g.Caller = new Caller(who.Id, who.Role);
                await hub.BroadcastPresence();
                return Status();
            }
            case "share.kick":
            {
                var who = Known((string?)p["id"]);
                foreach (var g in Guests().Where(g => g.Participant == who)) await Close(g, "The host asked you to leave.");
                lock (_known) _known.Remove(who.Token);
                return Status();
            }
            default: throw new CommandException($"Unknown method „{method}”.");
        }
    }

    Participant Known(string? id)
    {
        lock (_known) return _known.Values.FirstOrDefault(x => x.Id == id) ?? throw new CommandException("There is no such participant.");
    }

    Guest[] Guests() { lock (_guests) return [.. _guests.Values]; }

    JsonObject Status()
    {
        var lan = _lan;
        // On the local network the code is the room and the secret alone: the guest types the address and the port beside it.
        var code = _room != null && _secret != null ? Code(_room, _secret, lan != null ? DefaultRelay : _relayUrl) : null;
        var page = Environment.GetEnvironmentVariable("LAPIN_JOIN_PAGE") ?? DefaultJoinPage;
        return new JsonObject
        {
            ["active"] = Active, ["mode"] = _mode, ["code"] = code,
            // A browser on Lapin's site (https) cannot open a ws:// address: the local network's invitation has no web link.
            ["link"] = code == null || lan != null ? null : $"{page}#join={code}",
            ["role"] = _role, ["host"] = Host.Name, ["relay"] = lan != null ? null : _relayUrl,
            ["lan"] = lan == null || _room == null || _secret == null ? null : new JsonObject
            {
                ["port"] = lan.Port,
                ["addresses"] = new JsonArray(lan.Addresses.Select(a => (JsonNode)new JsonObject
                {
                    ["address"] = a.Address, ["interface"] = a.Interface,
                    ["invitation"] = Code(_room, _secret, LanUrl(a.Address, lan.Port)),
                }).ToArray()),
            },
            ["guests"] = new JsonArray(Guests().Where(g => g.Participant != null).Select(g => (JsonNode)g.Participant!.ToJson()).ToArray()),
        };
    }

    /// <summary>The relay's address on the local network, as a guest there reaches it.</summary>
    public static string LanUrl(string address, int port) => $"ws://{address}:{port}/relay";

    /// <summary>
    /// The invitation's code: the room, then the secret (base64url); the
    /// relay's address after them only when it is not Lapin's own.
    /// </summary>
    public static string Code(string room, byte[] secret, string relay) =>
        $"{room}.{Base64Url(secret)}{(relay == DefaultRelay ? "" : "." + Base64Url(Encoding.UTF8.GetBytes(relay)))}";

    static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    async Task<JsonNode> Start(JsonObject p)
    {
        if (Active) return Status();
        if ((string?)p["name"] is { Length: > 0 } name) Host.Name = name.Trim();
        _role = (string?)p["role"] == "viewer" ? "viewer" : "editor";
        _mode = (string?)p["mode"] == "lan" ? "lan" : "relay";
        // The relay the user chose (Preferences → Sharing → Your own relay) wins; else LAPIN_RELAY (a server's or a test's); else Lapin's.
        _relayUrl = (string?)p["relay"] is { Length: > 0 } chosen ? chosen.Trim()
            : Environment.GetEnvironmentVariable("LAPIN_RELAY") is { Length: > 0 } env ? env : DefaultRelay;
        // A new invitation each time: the last one's guests cannot come back with it.
        _room = RandomRoom();
        _secret = RandomNumberGenerator.GetBytes(16);
        lock (_known) _known.Clear();
        if (_mode == "lan")
        {
            // This computer's own relay, on its local network's addresses, opened now and closed with the session.
            var port = (int?)p["port"] is { } asked and > 0 and <= 65535 ? asked : LanRelay.DefaultPort;
            // Every private address of this computer, unless the call names its own (a test: none, this computer only).
            IReadOnlyList<LanRelay.LanAddress>? only = p["addresses"] is JsonArray named
                ? [.. named.Select(x => (string?)x).Where(x => System.Net.IPAddress.TryParse(x, out var ip) && LanRelay.IsPrivate(ip)).Select(x => new LanRelay.LanAddress(x!, ""))]
                : null;
            try { _lan = await LanRelay.Start(_room, port, only); }
            catch { _room = null; _secret = null; throw; }
            _relayUrl = _lan.HostUrl;
        }
        var ws = new ClientWebSocket();
        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
        try
        {
            using var within = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await ws.ConnectAsync(new Uri($"{_relayUrl.TrimEnd('/')}/host?room={_room}"), within.Token);
        }
        catch (Exception ex) when (ex is WebSocketException or HttpRequestException or UriFormatException or OperationCanceledException)
        {
            ws.Dispose();
            var lan = _lan;
            _lan = null;
            if (lan != null) await lan.DisposeAsync();
            _room = null;
            _secret = null;
            throw new CommandException(Unreachable(_mode, _relayUrl, ex));
        }
        _relay = ws;
        _stop = new CancellationTokenSource();
        _ = Task.Run(() => Listen(ws, _stop.Token));
        _ = Task.Run(() => AutoSave(_stop.Token));
        await hub.BroadcastPresence();
        var status = Status();
        await hub.TellLocal("share", status);
        return status;
    }

    /// <summary>Why sharing did not start, in words that say what to do: Lapin's relay or one's own out of reach suggests the local network and one's own relay.</summary>
    public static string Unreachable(string mode, string relay, Exception ex)
    {
        var why = ex switch
        {
            OperationCanceledException => "it did not answer in time",
            UriFormatException => "that is not a relay's address (wss://…/relay)",
            _ when ex.Message.Contains("status code", StringComparison.OrdinalIgnoreCase) => "it is not running there (the server answered without it)",
            _ => ex.Message.TrimEnd('.'),
        };
        if (mode == "lan") return $"This computer's own sharing could not start: {why}.";
        var whose = relay == DefaultRelay ? "Lapin's relay" : $"The relay {relay}";
        return $"{whose} could not be reached: {why}. {UnreachableHint}";
    }

    /// <summary>What to do when a relay is out of reach (the interface puts its own buttons in this sentence's place).</summary>
    public const string UnreachableHint = "To work with people in the same office, share On this local network instead; to work between offices, set your own relay in Preferences → Sharing.";

    static string RandomRoom()
    {
        const string alphabet = "abcdefghijkmnpqrstuvwxyz23456789";
        return string.Concat(RandomNumberGenerator.GetBytes(12).Select(b => alphabet[b % alphabet.Length]));
    }

    public async Task Stop(string why)
    {
        // The guests told first, while the relay still carries it.
        foreach (var g in Guests()) await Leave(g, why);
        var ws = _relay;
        _relay = null;
        _stop?.Cancel();
        lock (_guests) _guests.Clear();
        if (ws != null)
        {
            try
            {
                using var within = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                if (ws.State == WebSocketState.Open) await ws.CloseAsync(WebSocketCloseStatus.NormalClosure, null, within.Token);
            }
            catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or OperationCanceledException) { }
            ws.Dispose();
        }
        // The local network's port closed with the session.
        var lan = _lan;
        _lan = null;
        if (lan != null) await lan.DisposeAsync();
        _room = null;
        _secret = null;
        await hub.BroadcastPresence();
        await hub.TellLocal("share", Status());
    }

    /// <summary>The relay's frames, until it closes: guests coming, their frames, guests leaving.</summary>
    async Task Listen(ClientWebSocket ws, CancellationToken ct)
    {
        var buffer = new byte[1 << 16];
        try
        {
            while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
            {
                using var ms = new MemoryStream();
                WebSocketReceiveResult r;
                do
                {
                    r = await ws.ReceiveAsync(buffer, ct);
                    if (r.MessageType == WebSocketMessageType.Close) throw new WebSocketException("The relay closed.");
                    ms.Write(buffer, 0, r.Count);
                } while (!r.EndOfMessage);
                var frame = ms.ToArray();
                if (frame.Length < 5) continue;
                var gid = BinaryPrimitives.ReadUInt32BigEndian(frame.AsSpan(1));
                switch (frame[0])
                {
                    case 1: lock (_guests) _guests[gid] = new Guest(this, gid); break;
                    case 2:
                        Guest? gone;
                        lock (_guests) _guests.Remove(gid, out gone);
                        if (gone != null) await Leave(gone, null);
                        break;
                    case 3:
                        Guest? g;
                        lock (_guests) _guests.TryGetValue(gid, out g);
                        if (g == null) break;
                        // Whatever one guest's frame does wrong (a hello that is not one, a value of the wrong kind), only that guest goes.
                        try { await Receive(g, frame.AsMemory(5)); }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            Console.Error.WriteLine($"[share] A guest's frame was refused: {ex.Message}");
                            await Close(g, null);
                        }
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            if (!ct.IsCancellationRequested && ReferenceEquals(_relay, ws)) await Stop("The connection to the relay was lost.");
        }
    }

    /// <summary>
    /// One frame from a guest: first, in the clear, [0][protocol][its salt 16],
    /// answered in the clear with [0][the host's salt 16] (or [1][protocol]
    /// when the guest's is another); then, sealed with the key of both salts,
    /// its hello, then its calls. A guest of protocol 1 ([0][salt 16], its key
    /// from its salt alone) is only told to update.
    /// </summary>
    async Task Receive(Guest g, ReadOnlyMemory<byte> payload)
    {
        if (g.Crypto == null)
        {
            var span = payload.Span;
            if (span.Length == 17 && span[0] == 0)
            {
                g.Crypto = ShareCrypto.Legacy(_secret!, _room!, span[1..].ToArray(), host: true);
                g.Outdated = true;
                return;
            }
            if (span.Length != 18 || span[0] != 0) { await Close(g, null); return; }
            if (span[1] != Protocol)
            {
                await ToRelay(3, g.Id, new byte[] { 1, Protocol });
                await Close(g, null);
                return;
            }
            var hostSalt = RandomNumberGenerator.GetBytes(16);
            g.Crypto = new ShareCrypto(_secret!, _room!, span[2..].ToArray(), hostSalt, host: true);
            await ToRelay(3, g.Id, (byte[])[0, .. hostSalt]);
            return;
        }
        if (g.Crypto.Open(payload.Span) is not { } plain || plain.Length < 1 || plain[0] != 1) { await Close(g, null); return; }
        if (g.Outdated)
        {
            // Sealed with the old key, which a recorded session would also open: nothing it says is taken, it is only told to update.
            await g.SendText(new JsonObject { ["refused"] = Outdated }.ToJsonString());
            await Close(g, null);
            return;
        }
        var text = Encoding.UTF8.GetString(plain, 1, plain.Length - 1);
        if (g.Participant == null) { await Hello(g, text); return; }
        if (await hub.Handle(text, g) is { } reply) g.Post(reply);
    }

    /// <summary>A guest says who they are: welcomed as a participant (the same as before, when they come back with their token), or refused.</summary>
    async Task Hello(Guest g, string text)
    {
        var hello = (JsonNode.Parse(text) as JsonObject)?["hello"] as JsonObject;
        if (hello == null) { await Close(g, null); return; }
        if ((int?)hello["protocol"] != Protocol)
        {
            await g.SendText(new JsonObject { ["refused"] = Outdated }.ToJsonString());
            await Close(g, null);
            return;
        }
        var name = ((string?)hello["name"])?.Trim() is { Length: > 0 } n ? n[..Math.Min(n.Length, 40)] : "Guest";
        Participant who;
        lock (_known)
        {
            if ((string?)hello["token"] is not { } token || !_known.TryGetValue(token, out who!))
            {
                var number = ++_count;
                token = Base64Url(RandomNumberGenerator.GetBytes(16));
                who = new Participant($"p{number}", name, Colors[number % Colors.Length], _role) { Token = token };
                _known[token] = who;
            }
            else who.Name = name;
        }
        g.Participant = who;
        g.Caller = new Caller(who.Id, who.Role);
        // The welcome first in the guest's queue, then the diffs and presence that follow it.
        g.Post(new JsonObject
        {
            ["welcome"] = new JsonObject
            {
                ["id"] = who.Id, ["name"] = who.Name, ["color"] = who.Color, ["role"] = who.Role, ["token"] = who.Token,
                ["host"] = Host.Name, ["app"] = Session.AppVersion, ["product"] = hub.Session.Product.Id,
                ["modules"] = new JsonArray(hub.Session.Product.Modules.Select(m => (JsonNode)m).ToArray()),
            },
        }.ToJsonString());
        hub.Add(g);
        await hub.BroadcastPresence();
        await hub.TellLocal("share", Status());
    }

    static string Outdated => $"The host runs Lapin {Session.AppVersion}, another version: update Lapin (Help → Check for updates) and join again.";

    async Task Leave(Guest g, string? why)
    {
        if (why != null) { try { await g.SendText(new JsonObject { ["event"] = "ended", ["data"] = why }.ToJsonString()); } catch (WebSocketException) { } }
        await hub.Remove(g);
        await hub.TellLocal("share", Status());
    }

    async Task Close(Guest g, string? why)
    {
        if (why != null) await g.SendText(new JsonObject { ["event"] = "ended", ["data"] = why }.ToJsonString());
        await ToRelay(4, g.Id, ReadOnlyMemory<byte>.Empty);
    }

    async Task ToRelay(byte type, uint guest, ReadOnlyMemory<byte> payload)
    {
        if (_relay is not { State: WebSocketState.Open } ws) return;
        var frame = new byte[5 + payload.Length];
        frame[0] = type;
        BinaryPrimitives.WriteUInt32BigEndian(frame.AsSpan(1), guest);
        payload.CopyTo(frame.AsMemory(5));
        await _relaySending.WaitAsync();
        try { await ws.SendAsync(frame, WebSocketMessageType.Binary, true, CancellationToken.None); }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException) { }
        finally { _relaySending.Release(); }
    }

    /// <summary>While shared, a project with a file is saved every few minutes: the work of all is not left to the host's Save.</summary>
    async Task AutoSave(CancellationToken ct)
    {
        var every = TimeSpan.FromMinutes(int.TryParse(Environment.GetEnvironmentVariable("LAPIN_SHARE_AUTOSAVE_MIN"), out var m) && m > 0 ? m : 5);
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await Task.Delay(every, ct);
                if (hub.Session.Path is { Length: > 0 } && hub.Session.History.Dirty
                    && await hub.Handle("{\"id\":0,\"method\":\"project.save\",\"params\":{}}") is { } reply
                    && (string?)JsonNode.Parse(BinaryFrame.HeaderText(reply))?["error"] is { } error)
                {
                    // Saved nowhere: the host is told (the sharing's state, with why), not left to believe everyone's work is safe.
                    Console.Error.WriteLine($"[share] The autosave failed: {error}");
                    var status = Status();
                    status["autosaveError"] = $"The shared project could not be saved: {error}";
                    await hub.TellLocal("share", status);
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>A guest through the relay: an engine client whose frames are sealed for them.</summary>
    sealed class Guest(Sharing owner, uint id) : EngineHub.Client
    {
        public uint Id => id;
        public ShareCrypto? Crypto { get; set; }
        /// <summary>A guest of the old protocol: its one frame is answered with a word to update, nothing else.</summary>
        public bool Outdated { get; set; }
        public override Task SendBinary(byte[] frame) => Send(2, frame);
        public override Task SendText(string text) => Send(1, Encoding.UTF8.GetBytes(text));
        protected override void Drop() => _ = owner.Close(this, null);

        Task Send(byte kind, byte[] body) => Crypto == null ? Task.CompletedTask : owner.ToRelay(3, id, Crypto.Seal(kind, body));
    }
}

/// <summary>
/// One guest connection's encryption: AES-256-GCM, its key drawn (HKDF-SHA256)
/// from the invitation's secret, salted with the room, the guest's salt and
/// the host's salt (info "lapin-share-v2"): both sides' fresh randomness, so a
/// connection's frames open under no other.
/// A frame is [nonce 12: direction 4, count 8][ciphertext + tag 16]; its
/// plaintext [kind 1][body], kind 1 JSON text, 2 an engine frame. A frame out
/// of order, from the wrong side, or that does not open is refused.
/// </summary>
public sealed class ShareCrypto
{
    readonly AesGcm _aes;
    readonly uint _out;
    readonly uint _in;
    ulong _sent;
    ulong _received;
    readonly object _lock = new();

    public ShareCrypto(byte[] secret, string room, byte[] guestSalt, byte[] hostSalt, bool host)
        : this(HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, [.. Encoding.UTF8.GetBytes(room), .. guestSalt, .. hostSalt], Encoding.UTF8.GetBytes("lapin-share-v2")), host)
    {
        if (guestSalt.Length != 16 || hostSalt.Length != 16) throw new ArgumentException("A salt is 16 bytes.");
    }

    /// <summary>Protocol 1's key, from the guest's salt alone: kept only to tell such a guest to update.</summary>
    public static ShareCrypto Legacy(byte[] secret, string room, byte[] salt, bool host) =>
        new(HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 32, [.. Encoding.UTF8.GetBytes(room), .. salt], Encoding.UTF8.GetBytes("lapin-share-v1")), host);

    ShareCrypto(byte[] key, bool host)
    {
        _aes = new AesGcm(key, 16);
        (_out, _in) = host ? (1u, 0u) : (0u, 1u);
    }

    public byte[] Seal(byte kind, byte[] body)
    {
        var frame = new byte[12 + 1 + body.Length + 16];
        var nonce = frame.AsSpan(0, 12);
        lock (_lock)
        {
            BinaryPrimitives.WriteUInt32BigEndian(nonce, _out);
            BinaryPrimitives.WriteUInt64BigEndian(nonce[4..], ++_sent);
            var plain = new byte[1 + body.Length];
            plain[0] = kind;
            body.CopyTo(plain, 1);
            _aes.Encrypt(nonce, plain, frame.AsSpan(12, plain.Length), frame.AsSpan(12 + plain.Length, 16));
        }
        return frame;
    }

    public byte[]? Open(ReadOnlySpan<byte> frame)
    {
        if (frame.Length < 12 + 16 + 1) return null;
        var nonce = frame[..12];
        if (BinaryPrimitives.ReadUInt32BigEndian(nonce) != _in) return null;
        var count = BinaryPrimitives.ReadUInt64BigEndian(nonce[4..]);
        lock (_lock)
        {
            if (count <= _received) return null;
            var plain = new byte[frame.Length - 12 - 16];
            try { _aes.Decrypt(nonce, frame[12..^16], frame[^16..], plain); }
            catch (CryptographicException) { return null; }
            _received = count;
            return plain;
        }
    }
}
